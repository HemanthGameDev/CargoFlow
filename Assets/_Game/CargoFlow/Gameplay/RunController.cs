using System;
using System.Collections.Generic;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using UnityEngine;

namespace CargoFlow.Gameplay
{
    public enum PlayMode
    {
        Plan = 0,
        Run = 1
    }

    /// <summary>
    /// Drives a RunSession in real time and animates the parcels. The simulation is the only authority: one logical tick
    /// is requested every TickSeconds, and a parcel is slid between the two cell centres of a move the simulation has
    /// ALREADY accepted. The animation only moves Transforms; it never touches simulation state. While paused the clock
    /// stops, which freezes both the tick schedule and the slide. No physics, no Rigidbody.
    ///
    /// Update runs only while a run is animating (the component is disabled otherwise).
    /// Limitation: once the deciding tick has been accepted (Won or Failed) the session is terminal, so Pause is no
    /// longer offered; the last slide simply finishes.
    /// </summary>
    public sealed class RunController : MonoBehaviour
    {
        public const float TickSeconds = 0.65f;

        private PlanSession _plan;
        private PlanBoardView _view;
        private PlanInputController _input;
        private Transform _markerParent;
        private Material _markerMaterial;

        private readonly Dictionary<string, Transform> _parcels = new Dictionary<string, Transform>();
        private readonly Dictionary<string, float> _parcelHeight = new Dictionary<string, float>();
        private readonly List<GameObject> _markers = new List<GameObject>();

        private RunSession _run;
        private IReadOnlyList<ParcelMove> _moves;
        private bool _animating;
        private float _segmentTime;

        public event Action Changed;

        public PlayMode Mode { get; private set; }
        public RunSession Session => _run;
        /// <summary>True once the run has ended (won or failed) and its animation has finished.</summary>
        public bool ResultVisible { get; private set; }

        public void Init(PlanSession plan, PlanBoardView view, PlanInputController input,
            Transform sceneRoot, Material markerMaterial, IEnumerable<string> parcelIds)
        {
            _plan = plan;
            _view = view;
            _input = input;
            _markerParent = sceneRoot;
            _markerMaterial = markerMaterial;

            foreach (string id in parcelIds)
            {
                Transform t = sceneRoot.Find("Level/Parcel_" + id);
                if (t == null)
                {
                    Debug.LogWarning("[Cargo Flow] No scene object 'Level/Parcel_" + id + "'; that parcel will not be animated.");
                    continue;
                }
                _parcels[id] = t;
                _parcelHeight[id] = t.position.y;
            }
            enabled = false;
        }

        // ---------- Commands (called by the HUD) ----------

        /// <summary>Converts the current plan to a layout, builds the Level 01 start state, and begins the first tick.</summary>
        public void StartRun()
        {
            if (Mode == PlayMode.Run) return;

            // The plan is only read here (ToLayout is an independent snapshot) and is never modified by the run.
            BoardLayout layout = _plan.Plan.ToLayout();
            BoardState start = Level01PlanFactory.CreateStartState(layout);
            _run = new RunSession(start);

            Mode = PlayMode.Run;
            ResultVisible = false;
            ClearMarkers();
            _view.SetRunMode(true);
            _input.SetActive(false);
            SnapParcelsTo(start);

            enabled = true;
            BeginTick();
            RaiseChanged();
        }

        public void TogglePause()
        {
            if (_run == null) return;
            if (_run.State == RunState.Running) _run.Pause();
            else if (_run.State == RunState.Paused) _run.Resume();
            RaiseChanged();
        }

        /// <summary>Ends the run, puts every parcel back on its start cell and returns to Plan Mode. The plan is untouched.</summary>
        public void StopToPlan()
        {
            if (Mode != PlayMode.Run) return;

            _run.Stop(); // restores the initial simulation state
            SnapParcelsTo(_run.CurrentState);

            ClearMarkers();
            _animating = false;
            enabled = false;
            ResultVisible = false;
            Mode = PlayMode.Plan;
            _view.SetRunMode(false);
            _input.SetActive(true);
            RaiseChanged();
        }

        public void RunAgain()
        {
            StopToPlan();
            StartRun();
        }

        // ---------- Timing ----------

        private void Update()
        {
            if (_run == null || !_animating) return;
            if (_run.State == RunState.Paused) return; // frozen: no clock, no slide

            _segmentTime += Time.deltaTime;
            float t = Mathf.Clamp01(_segmentTime / TickSeconds);
            ApplyMoves(t * t * (3f - 2f * t)); // smoothstep, visual only

            if (_segmentTime >= TickSeconds) FinishSegment();
        }

        private void BeginTick()
        {
            StepReport report = _run.Step();
            if (!report.Accepted) return;

            _moves = report.Moves;
            _segmentTime = 0f;

            if (_run.State == RunState.Failed)
            {
                // A failed tick moves nothing: stop at once and explain.
                _animating = false;
                ShowFailureMarkers(_run.LastResult);
                ResultVisible = true;
                enabled = false;
            }
            else
            {
                _animating = true; // Running or Won: slide this tick's accepted moves (an all-waiting tick just takes its time)
            }
            RaiseChanged();
        }

        private void FinishSegment()
        {
            SnapParcelsTo(_run.CurrentState);
            _animating = false;

            if (_run.State == RunState.Won)
            {
                ResultVisible = true;
                enabled = false;
                RaiseChanged();
            }
            else if (_run.State == RunState.Running)
            {
                BeginTick();
            }
        }

        // ---------- Visuals (read-only with respect to the simulation) ----------

        private void SnapParcelsTo(BoardState state)
        {
            foreach (ParcelState p in state.Parcels)
                PlaceParcel(p.Id, p.Position.X, p.Position.Y);
        }

        private void ApplyMoves(float t)
        {
            foreach (ParcelMove move in _moves)
            {
                float x = Mathf.Lerp(move.From.X, move.To.X, t);
                float z = Mathf.Lerp(move.From.Y, move.To.Y, t);
                PlaceParcel(move.ParcelId, x, z);
            }
        }

        private void PlaceParcel(string id, float worldX, float worldZ)
        {
            Transform t;
            if (_parcels.TryGetValue(id, out t))
                t.position = new Vector3(worldX, _parcelHeight[id], worldZ);
        }

        private void ShowFailureMarkers(TickResult result)
        {
            if (result.Cell.HasValue) AddMarker(result.Cell.Value);
            if (result.Target.HasValue && _plan.Plan.Setup.InBounds(result.Target.Value)) AddMarker(result.Target.Value);
        }

        // A terracotta frame hovering above the cell, drawn from four thin boxes.
        private void AddMarker(GridPos cell)
        {
            var frame = new GameObject("FailureMarker_" + cell.X + "_" + cell.Y).transform;
            frame.SetParent(_markerParent, false);
            const float y = 0.12f;
            AddBar(frame, new Vector3(cell.X, y, cell.Y + 0.46f), new Vector3(0.98f, 0.04f, 0.06f));
            AddBar(frame, new Vector3(cell.X, y, cell.Y - 0.46f), new Vector3(0.98f, 0.04f, 0.06f));
            AddBar(frame, new Vector3(cell.X + 0.46f, y, cell.Y), new Vector3(0.06f, 0.04f, 0.86f));
            AddBar(frame, new Vector3(cell.X - 0.46f, y, cell.Y), new Vector3(0.06f, 0.04f, 0.86f));
            _markers.Add(frame.gameObject);
        }

        private void AddBar(Transform parent, Vector3 position, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = scale;
            if (_markerMaterial != null) go.GetComponent<MeshRenderer>().sharedMaterial = _markerMaterial;
        }

        private void ClearMarkers()
        {
            foreach (GameObject marker in _markers)
                if (marker != null) Destroy(marker);
            _markers.Clear();
        }

        private void RaiseChanged()
        {
            Changed?.Invoke();
        }
    }
}
