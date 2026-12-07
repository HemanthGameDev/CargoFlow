using UnityEngine;

namespace CargoFlow.Gameplay
{
    /// <summary>Which of a merger's inputs is being let through.</summary>
    public enum MergerGate
    {
        /// <summary>Both gates closed: nobody passes.</summary>
        None = 0,
        /// <summary>The first input: West when the output is South.</summary>
        First = 1,
        /// <summary>The second input: East when the output is South.</summary>
        Second = 2
    }

    /// <summary>
    /// Moves a merger's two stop gates and lights its belt. Visual only: which parcel comes on is decided by the
    /// simulation (MergeArbiter); this is told which gate to open, swings the gates over time and says how long that
    /// still takes. It has no clock of its own, so whoever drives it (RunController) pauses it by not advancing it. No
    /// physics, no Animator.
    ///
    /// Each gate is a bar across part of its input, turning about its own pivot on the closed side: level when closed, as
    /// the model is exported, and lifted 82 degrees about the pivot's X axis when open, the angle in the asset's export
    /// script. The two are never both off their closed pose: a gate starts to lift only when the other has closed.
    /// The lamp on each gate's actuator shows the model's green while that gate is fully open and its amber otherwise.
    ///
    /// The belt deck has four material slots: the first input, the second, the output and the sides. Only shared
    /// materials and per-slot property blocks are used.
    /// </summary>
    public sealed class MergerVisual : MonoBehaviour
    {
        /// <summary>Degrees about a pivot's local X axis from the closed pose to the open one.</summary>
        public const float OpenAngle = -82f;
        /// <summary>
        /// Seconds for one gate to open or close. The source file's demonstration loop takes 17 frames at 24 fps (0.71 s),
        /// longer than a simulation tick; at this speed one gate can close and the other open inside one tick, so a parcel
        /// the way is free for is not made to wait for the mechanism.
        /// </summary>
        public const float SwingSeconds = 0.3f;

        public const int FirstSlot = 0, SecondSlot = 1, OutSlot = 2, SideSlot = 3;
        private const int LampMaterial = 2; // the actuators' lamp is their third material

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");

        [Header("Gates")]
        [SerializeField] private Transform firstPivot;
        [SerializeField] private Transform firstGate;
        [SerializeField] private Renderer firstActuator;
        [SerializeField] private Transform secondPivot;
        [SerializeField] private Transform secondGate;
        [SerializeField] private Renderer secondActuator;
        [Tooltip("The model's lamp materials: green for an open gate, amber for a closed one.")]
        [SerializeField] private Material openLamp;
        [SerializeField] private Material closedLamp;

        [Header("Fixed parts")]
        [SerializeField] private Transform staticBase;
        [SerializeField] private Renderer beltDeck;
        [SerializeField] private Renderer mergeSurface;
        [SerializeField] private Transform firstRail;
        [SerializeField] private Transform secondRail;
        [SerializeField] private Transform outputRails;
        [SerializeField] private Transform portHousings;

        private Quaternion[] _closed;
        private readonly float[] _open = new float[2]; // 0 closed .. 1 open, in time

        public Transform FirstPivot => firstPivot;
        public Transform FirstGate => firstGate;
        public Renderer FirstActuator => firstActuator;
        public Transform SecondPivot => secondPivot;
        public Transform SecondGate => secondGate;
        public Renderer SecondActuator => secondActuator;
        public Material OpenLamp => openLamp;
        public Material ClosedLamp => closedLamp;
        public Transform StaticBase => staticBase;
        public Renderer BeltDeck => beltDeck;
        public Renderer MergeSurface => mergeSurface;
        public Transform FirstRail => firstRail;
        public Transform SecondRail => secondRail;
        public Transform OutputRails => outputRails;
        public Transform PortHousings => portHousings;

        /// <summary>The gate last asked to be open.</summary>
        public MergerGate Target { get; private set; }
        public bool IsMoving => SecondsToTarget > 0f;
        /// <summary>Seconds until the mechanism stands as asked.</summary>
        public float SecondsToTarget => SecondsUntil(Target);

        /// <summary>Degrees the gate's pivot is turned from closed.</summary>
        public float AngleOf(MergerGate gate)
        {
            return gate == MergerGate.None ? 0f : OpenAngle * Mathf.SmoothStep(0f, 1f, _open[(int)gate - 1]);
        }

        public bool IsOpen(MergerGate gate) { return gate != MergerGate.None && _open[(int)gate - 1] >= 1f; }
        public bool IsClosed(MergerGate gate) { return gate == MergerGate.None || _open[(int)gate - 1] <= 0f; }

        private float SecondsUntil(MergerGate gate)
        {
            float first = gate == MergerGate.First ? 1f - _open[0] : _open[0];
            float second = gate == MergerGate.Second ? 1f - _open[1] : _open[1];
            return (first + second) * SwingSeconds; // they move one after the other
        }

        public void Wire(Transform pivotOne, Transform gateOne, Renderer actuatorOne, Transform pivotTwo, Transform gateTwo,
            Renderer actuatorTwo, Material open, Material closed, Transform chassis, Renderer deck, Renderer surface,
            Transform railOne, Transform railTwo, Transform rails, Transform ports)
        {
            firstPivot = pivotOne;
            firstGate = gateOne;
            firstActuator = actuatorOne;
            secondPivot = pivotTwo;
            secondGate = gateTwo;
            secondActuator = actuatorTwo;
            openLamp = open;
            closedLamp = closed;
            staticBase = chassis;
            beltDeck = deck;
            mergeSurface = surface;
            firstRail = railOne;
            secondRail = railTwo;
            outputRails = rails;
            portHousings = ports;
        }

        /// <summary>Asks for one gate to be open, or for neither. The gates get there as Advance is called.</summary>
        public void SetTarget(MergerGate gate)
        {
            Target = gate;
            Show();
        }

        /// <summary>Moves the gates on: whatever has to close does so before the asked gate starts to open.</summary>
        public void Advance(float seconds)
        {
            if (seconds <= 0f || !IsMoving) return;
            float budget = seconds / SwingSeconds;
            for (int i = 0; i < 2; i++)
            {
                if ((int)Target == i + 1 || _open[i] <= 0f) continue;
                float used = Mathf.Min(budget, _open[i]);
                _open[i] = Snap(_open[i] - used);
                budget -= used;
            }
            if (Target != MergerGate.None && _open[2 - (int)Target] <= 0f)
            {
                int i = (int)Target - 1;
                _open[i] = Snap(_open[i] + Mathf.Min(budget, 1f - _open[i]));
            }
            Show();
        }

        /// <summary>Both gates closed at once, as the model is.</summary>
        public void ResetToClosed()
        {
            Target = MergerGate.None;
            _open[0] = _open[1] = 0f;
            Show();
        }

        private static float Snap(float value)
        {
            return value < 1e-4f ? 0f : value > 1f - 1e-4f ? 1f : value;
        }

        // Every pose is worked out from the closed one, so nothing drifts however often the gates move.
        private void Show()
        {
            if (_closed == null) _closed = new[] { firstPivot.localRotation, secondPivot.localRotation };
            firstPivot.localRotation = Quaternion.Euler(AngleOf(MergerGate.First), 0f, 0f) * _closed[0];
            secondPivot.localRotation = Quaternion.Euler(AngleOf(MergerGate.Second), 0f, 0f) * _closed[1];
            ShowLamp(firstActuator, IsOpen(MergerGate.First));
            ShowLamp(secondActuator, IsOpen(MergerGate.Second));
        }

        private void ShowLamp(Renderer actuator, bool open)
        {
            Material colour = open ? openLamp : closedLamp;
            if (actuator == null || colour == null) return;
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, colour.GetColor(BaseColorId));
            block.SetColor(EmissionId, colour.GetColor(EmissionId));
            actuator.SetPropertyBlock(block, LampMaterial);
        }

        // ---------- Belt ----------

        /// <summary>
        /// Shows each input running in or as plain belt, and the output running away. The deck's U runs as a diverter's
        /// does: DiverterVisual.EntryEdgeU where an input leaves the tile edge, ExitEdgeU at the output's. Distances are
        /// along the connected run, to the edge each arm meets.
        /// </summary>
        public static void ShowBelt(Renderer deck, bool first, bool second, double firstDistance, double secondDistance,
            double entryDistance)
        {
            Material[] materials = deck.sharedMaterials;
            if (materials.Length != 4) return;
            Material scroll = materials[OutSlot], plain = materials[SideSlot];
            materials[FirstSlot] = first ? scroll : plain;
            materials[SecondSlot] = second ? scroll : plain;
            deck.sharedMaterials = materials;
            for (int slot = FirstSlot; slot <= OutSlot; slot++)
            {
                if (slot == FirstSlot && !first || slot == SecondSlot && !second)
                {
                    deck.SetPropertyBlock(null, slot);
                    continue;
                }
                float shift = slot == OutSlot ? DiverterVisual.Shift(entryDistance, false)
                    : DiverterVisual.Shift(slot == FirstSlot ? firstDistance : secondDistance, true);
                var block = new MaterialPropertyBlock();
                block.SetVector(BaseMapStId, new Vector4(1f, 1f, shift, 0f));
                deck.SetPropertyBlock(block, slot);
            }
        }
    }
}
