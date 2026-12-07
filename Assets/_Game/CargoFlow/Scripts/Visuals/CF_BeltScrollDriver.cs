using System;
using UnityEngine;

namespace CargoFlow.Visuals
{
    /// <summary>
    /// Deterministic conveyor belt UV scroll controller for Cargo Flow.
    /// Supports full Run, Pause, Resume, and Stop lifecycle with zero GC allocations,
    /// zero phase snap-back on Pause/Resume, and 100% tile-to-tile phase sync.
    ///
    /// - Run():    Starts scrolling West -> East (+X). From Stopped starts at phase 0;
    ///             from Paused seamlessly resumes from the frozen phase.
    /// - Pause():  Freezes belt at the exact current UV phase (matches simulation pause).
    /// - Resume(): Continues scrolling smoothly from the exact paused UV phase.
    /// - Stop():   Halts scrolling and resets UV phase cleanly to 0.0 (Plan / Idle mode).
    /// </summary>
    public class CF_BeltScrollDriver : MonoBehaviour
    {
        public enum BeltScrollState
        {
            Stopped = 0,
            Running = 1,
            Paused = 2
        }

        [Header("Target Belt Material (CargoFlow/URP/CozyConveyorBelt)")]
        [Tooltip("Assign your shared MAT_CF_Belt so all straight tiles stay 100% phase-locked.")]
        [SerializeField] private Material sharedBeltMaterial;

        [Tooltip("Optional: leave empty to drive the shared material globally. Populate only if this driver controls an isolated group of tiles via MaterialPropertyBlock.")]
        [SerializeField] private Renderer[] perGroupRenderers;

        [Header("Motion Settings")]
        [Tooltip("Tile lengths scrolled per second (match your deterministic parcel speed).")]
        [SerializeField] private float tilesPerSecond = 0.75f;

        [Tooltip("+1 = West to East (+X), -1 = Reverse (-X).")]
        [SerializeField] private float travelDirection = 1f;

        [Tooltip("Smooth ramp-up duration when entering Run or Resume (0 = instant).")]
        [SerializeField] private float startEaseDuration = 0.08f;

        [Tooltip("If true, Stop() resets chevrons back to neutral phase 0.0 for Plan mode.")]
        [SerializeField] private bool resetPhaseOnStop = true;

        [Tooltip("Start in Stopped (Plan) or Running immediately when entering Play Mode.")]
        [SerializeField] private BeltScrollState initialState = BeltScrollState.Stopped;

        private static readonly int ScrollStateId = Shader.PropertyToID("_ScrollState");
        private static readonly int ScrollPhaseId = Shader.PropertyToID("_ScrollPhase");
        private static readonly int ScrollDirId = Shader.PropertyToID("_ScrollDirection");
        private static readonly int AutoPreviewId = Shader.PropertyToID("_AutoPreviewScroll");

        private BeltScrollState _state = BeltScrollState.Stopped;
        private float _accumulatedPhase;
        private float _speedFactor;
        private MaterialPropertyBlock _mpb;

        public BeltScrollState CurrentState => _state;
        public float CurrentPhase => _accumulatedPhase;
        public float EffectiveTilesPerSecond => tilesPerSecond * _speedFactor;
        public bool IsRunning => _state == BeltScrollState.Running;
        public bool IsPaused => _state == BeltScrollState.Paused;
        public bool IsStopped => _state == BeltScrollState.Stopped;

        public event Action<BeltScrollState> OnStateChanged;

        private void Awake()
        {
            if (perGroupRenderers != null && perGroupRenderers.Length > 0)
            {
                _mpb = new MaterialPropertyBlock();
            }
        }

        private void OnEnable()
        {
            if (sharedBeltMaterial != null)
            {
                // Disable Editor auto-preview at runtime so C# owns phase deterministically
                sharedBeltMaterial.SetFloat(AutoPreviewId, 0f);
            }

            switch (initialState)
            {
                case BeltScrollState.Running:
                    Run();
                    break;
                case BeltScrollState.Paused:
                    _state = BeltScrollState.Paused;
                    _speedFactor = 0f;
                    PushShaderProperties();
                    break;
                default:
                    Stop();
                    break;
            }
        }

        private void Update()
        {
            if (_state != BeltScrollState.Running)
                return;

            // Smooth ease-in on Run/Resume (or instant if startEaseDuration == 0)
            if (startEaseDuration <= 0.001f)
            {
                _speedFactor = 1f;
            }
            else if (_speedFactor < 1f)
            {
                _speedFactor = Mathf.MoveTowards(_speedFactor, 1f, Time.deltaTime / startEaseDuration);
            }

            _accumulatedPhase = (_accumulatedPhase + tilesPerSecond * _speedFactor * Time.deltaTime) % 1f;
            if (_accumulatedPhase < 0f)
                _accumulatedPhase += 1f;

            PushShaderProperties();
        }

        /// <summary>
        /// Begin scrolling forward. Starts cleanly from phase 0 if Stopped,
        /// or continues seamlessly if called while Paused.
        /// </summary>
        [ContextMenu("Belt Action/Run")]
        public void Run()
        {
            if (_state == BeltScrollState.Running)
                return;

            if (_state == BeltScrollState.Stopped)
            {
                _accumulatedPhase = 0f;
            }

            _speedFactor = startEaseDuration <= 0.001f ? 1f : 0f;
            SetState(BeltScrollState.Running);
        }

        /// <summary>
        /// Freeze scrolling at the exact current UV phase (zero snap-back).
        /// Only pauses when currently Running.
        /// </summary>
        [ContextMenu("Belt Action/Pause")]
        public void Pause()
        {
            if (_state != BeltScrollState.Running)
                return;

            _speedFactor = 0f;
            SetState(BeltScrollState.Paused);
        }

        /// <summary>
        /// Resume scrolling smoothly from the exact paused UV phase.
        /// Ignored when Stopped (prevents accidentally starting during Plan mode).
        /// </summary>
        [ContextMenu("Belt Action/Resume")]
        public void Resume()
        {
            if (_state != BeltScrollState.Paused)
                return;

            _speedFactor = startEaseDuration <= 0.001f ? 1f : 0f;
            SetState(BeltScrollState.Running);
        }

        /// <summary>
        /// Stop scrolling completely and reset phase to 0.0 (if resetPhaseOnStop is enabled)
        /// for clean Plan-mode chevron alignment.
        /// </summary>
        [ContextMenu("Belt Action/Stop")]
        public void Stop()
        {
            _speedFactor = 0f;
            if (resetPhaseOnStop)
            {
                _accumulatedPhase = 0f;
            }

            SetState(BeltScrollState.Stopped);
        }

        /// <summary>Sync scroll speed directly to your simulation's cells-per-second rate.</summary>
        public void SetSpeed(float cellsPerSecond)
        {
            tilesPerSecond = Mathf.Max(0f, cellsPerSecond);
        }

        /// <summary>Set travel direction (+1 = West->East / +X, -1 = Reverse / -X).</summary>
        public void SetDirection(float sign)
        {
            travelDirection = sign >= 0f ? 1f : -1f;
            PushShaderProperties();
        }

        /// <summary>
        /// Optional deterministic hook: lock belt visuals directly to a simulation tick/progress value.
        /// </summary>
        public void SetPhaseDeterministic(float normalizedPhase)
        {
            _accumulatedPhase = normalizedPhase % 1f;
            if (_accumulatedPhase < 0f)
                _accumulatedPhase += 1f;
            PushShaderProperties();
        }

        private void SetState(BeltScrollState nextState)
        {
            bool changed = _state != nextState;
            _state = nextState;
            PushShaderProperties();

            if (changed)
            {
                OnStateChanged?.Invoke(_state);
            }
        }

        private void PushShaderProperties()
        {
            float dir = travelDirection >= 0f ? 1f : -1f;
            float stateFloat = (float)_state;

            if (perGroupRenderers != null && perGroupRenderers.Length > 0)
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();

                for (int i = 0; i < perGroupRenderers.Length; i++)
                {
                    Renderer r = perGroupRenderers[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetFloat(AutoPreviewId, 0f);
                    _mpb.SetFloat(ScrollStateId, stateFloat);
                    _mpb.SetFloat(ScrollPhaseId, _accumulatedPhase);
                    _mpb.SetFloat(ScrollDirId, dir);
                    r.SetPropertyBlock(_mpb);
                }
            }
            else if (sharedBeltMaterial != null)
            {
                sharedBeltMaterial.SetFloat(ScrollStateId, stateFloat);
                sharedBeltMaterial.SetFloat(ScrollPhaseId, _accumulatedPhase);
                sharedBeltMaterial.SetFloat(ScrollDirId, dir);
            }
        }

        private void OnDisable()
        {
            // Leave shared material cleanly in Stopped rest state when exiting Play Mode
            if (sharedBeltMaterial != null && (perGroupRenderers == null || perGroupRenderers.Length == 0))
            {
                sharedBeltMaterial.SetFloat(ScrollStateId, 0f);
                sharedBeltMaterial.SetFloat(ScrollPhaseId, 0f);
            }
        }
    }
}
