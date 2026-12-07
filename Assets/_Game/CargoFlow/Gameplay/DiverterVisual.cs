using System;
using UnityEngine;

namespace CargoFlow.Gameplay
{
    /// <summary>Where a diverter's guide blade is sent.</summary>
    public enum DiverterPosition
    {
        /// <summary>The authored rest pose: down the middle, no route chosen.</summary>
        Neutral = 0,
        /// <summary>The blade guides a parcel out to the left of its way in (West when entered from the South).</summary>
        Left = 1,
        /// <summary>The blade guides a parcel out to the right of its way in.</summary>
        Right = 2
    }

    /// <summary>
    /// Moves a diverter's mechanism and lights its belt. Visual only: which way a parcel goes is decided by the
    /// simulation; this is told, swings the blade over time and reports when it has arrived. It has no clock of its own,
    /// so whoever drives it (RunController) pauses it by not advancing it. No physics, no Animator.
    ///
    /// The blade, its pivot, the connecting arm and the lamp turn together about the vertical through the pivot, which is
    /// their common origin, to the two positions authored in the source file: 42 degrees either side of rest, 10 frames at
    /// 24 fps from rest. The actuator rod is not turned with them, which would swing it out of its cylinder: it stays
    /// seated in the cylinder's sleeve and aims at, and reaches, the point on the arm where it was authored to meet it.
    ///
    /// The belt deck has four material slots: the way in, the left arm, the right arm and the hub. Only shared materials
    /// and per-slot property blocks are used.
    /// </summary>
    public sealed class DiverterVisual : MonoBehaviour
    {
        /// <summary>Degrees about the world vertical, from rest, with the art entered from the South.</summary>
        public const float LeftAngle = -42f, RightAngle = 42f;
        /// <summary>Seconds from rest to either side; twice that from one side to the other.</summary>
        public const float SwingSeconds = 10f / 24f;

        public const int InSlot = 0, LeftSlot = 1, RightSlot = 2, HubSlot = 3;
        /// <summary>U of the deck where the way in and either way out reach the edge of the tile, as authored.</summary>
        public const float EntryEdgeU = 0.04f, ExitEdgeU = 0.38f;

        // The actuator, in the moving assembly's own space (all moving parts share its origin, the pivot): where the rod
        // meets the arm at rest, the point inside the cylinder's sleeve it turns about, and how far its tip runs past
        // the meeting point. Measured from the mesh.
        public static readonly Vector3 RodJoint = new Vector3(0.062f, 0.023f, 0.082f);
        public static readonly Vector3 RodSeat = new Vector3(0.115f, 0.023f, 0.082f);
        public const float RodOvershoot = 0.012f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");

        private static readonly Color MovingLamp = new Color32(0xF2, 0xA9, 0x3B, 0xFF);
        private static readonly Color LeftLamp = new Color32(0x3A, 0xA7, 0xE0, 0xFF);
        private static readonly Color RightLamp = new Color32(0x2B, 0xE8, 0x6B, 0xFF);

        [Header("Moving mechanism")]
        [SerializeField] private Transform movingAssembly;
        [SerializeField] private Transform guideBlade;
        [SerializeField] private Transform pivot;
        [SerializeField] private Transform connectingArm;
        [SerializeField] private Transform actuatorRod;
        [SerializeField] private Renderer positionIndicator;

        [Header("Fixed parts")]
        [SerializeField] private Transform staticBase;
        [SerializeField] private Transform actuatorHousing;
        [SerializeField] private Renderer beltDeck;
        [SerializeField] private Transform sideRails;
        [SerializeField] private Transform portHousings;

        private Transform[] _turning;
        private Quaternion[] _rest;
        private Vector3 _restRodPosition;
        private Quaternion _restRodRotation;
        private float _from, _to, _elapsed, _duration;

        public Transform MovingAssembly => movingAssembly;
        public Transform GuideBlade => guideBlade;
        public Transform Pivot => pivot;
        public Transform ConnectingArm => connectingArm;
        public Transform ActuatorRod => actuatorRod;
        public Renderer PositionIndicator => positionIndicator;
        public Transform StaticBase => staticBase;
        public Transform ActuatorHousing => actuatorHousing;
        public Renderer BeltDeck => beltDeck;
        public Transform SideRails => sideRails;
        public Transform PortHousings => portHousings;

        /// <summary>The position last asked for.</summary>
        public DiverterPosition Target { get; private set; }
        /// <summary>Degrees from rest the mechanism stands at now.</summary>
        public float Angle { get; private set; }
        public bool IsMoving => _elapsed < _duration;

        public static float AngleOf(DiverterPosition position)
        {
            return position == DiverterPosition.Left ? LeftAngle : position == DiverterPosition.Right ? RightAngle : 0f;
        }

        public void Wire(Transform assembly, Transform blade, Transform pivotPart, Transform arm, Transform rod,
            Renderer indicator, Transform chassis, Transform housing, Renderer deck, Transform rails, Transform ports)
        {
            movingAssembly = assembly;
            guideBlade = blade;
            pivot = pivotPart;
            connectingArm = arm;
            actuatorRod = rod;
            positionIndicator = indicator;
            staticBase = chassis;
            actuatorHousing = housing;
            beltDeck = deck;
            sideRails = rails;
            portHousings = ports;
        }

        /// <summary>Starts a swing from wherever the blade is now. Asking for the position it is already going to changes
        /// nothing.</summary>
        public void SetTarget(DiverterPosition position)
        {
            if (position == Target) return;
            Target = position;
            _from = Angle;
            _to = AngleOf(position);
            _elapsed = 0f;
            _duration = SwingSeconds * Mathf.Abs(_to - _from) / RightAngle;
            Show(Angle);
        }

        /// <summary>Moves a swing on, and returns the seconds it did not need.</summary>
        public float Advance(float seconds)
        {
            if (!IsMoving) return seconds;
            float used = Mathf.Min(seconds, _duration - _elapsed);
            _elapsed += used;
            if (_duration - _elapsed < 1e-5f) _elapsed = _duration;
            Show(IsMoving ? Mathf.Lerp(_from, _to, Mathf.SmoothStep(0f, 1f, _elapsed / _duration)) : _to);
            return seconds - used;
        }

        /// <summary>Back to the authored rest pose at once.</summary>
        public void ResetToNeutral()
        {
            Target = DiverterPosition.Neutral;
            _from = _to = _elapsed = _duration = 0f;
            Show(0f);
        }

        // Every pose is worked out from the authored one, so nothing drifts however often the blade moves.
        private void Show(float angle)
        {
            Capture();
            Angle = angle;
            Vector3 up = movingAssembly.InverseTransformDirection(Vector3.up);
            Quaternion turn = Quaternion.AngleAxis(angle, up);
            for (int i = 0; i < _turning.Length; i++) _turning[i].localRotation = turn * _rest[i];

            Vector3 joint = turn * RodJoint;
            Vector3 along = (joint - RodSeat).normalized;
            Vector3 restAlong = (RodJoint - RodSeat).normalized;
            Quaternion aim = Quaternion.FromToRotation(restAlong, along);
            Vector3 tip = joint + along * RodOvershoot, restTip = RodJoint + restAlong * RodOvershoot;
            actuatorRod.localRotation = aim * _restRodRotation;
            actuatorRod.localPosition = tip + aim * (_restRodPosition - restTip);
            ShowLamp();
        }

        private void Capture()
        {
            if (_turning != null) return;
            _turning = new[] { guideBlade, pivot, connectingArm, positionIndicator.transform };
            _rest = Array.ConvertAll(_turning, part => part.localRotation);
            _restRodPosition = actuatorRod.localPosition;
            _restRodRotation = actuatorRod.localRotation;
        }

        // At rest the lamp is as authored; amber while the blade travels; then a colour for the side it stands on.
        private void ShowLamp()
        {
            if (Target == DiverterPosition.Neutral && !IsMoving)
            {
                positionIndicator.SetPropertyBlock(null);
                return;
            }
            Color colour = IsMoving ? MovingLamp : Target == DiverterPosition.Left ? LeftLamp : RightLamp;
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, colour);
            block.SetColor(EmissionId, colour);
            positionIndicator.SetPropertyBlock(block);
        }

        // ---------- Belt ----------

        /// <summary>U shift of an arm, so its chevrons continue the run the diverter is part of. In [0, Period).</summary>
        public static float Shift(double entryDistance, bool wayIn)
        {
            double shift = wayIn ? entryDistance - EntryEdgeU : entryDistance + BeltPhase.CornerLength - ExitEdgeU;
            shift -= Math.Floor(shift / BeltPhase.Period) * BeltPhase.Period;
            return (float)shift;
        }

        /// <summary>
        /// Shows the way in running towards the hub, and each way out running away from it or as plain belt. The
        /// scrolling material is read from the way in's slot and the plain one from the hub's.
        /// </summary>
        public static void ShowBelt(Renderer deck, bool left, bool right, double entryDistance)
        {
            Material[] materials = deck.sharedMaterials;
            if (materials.Length != 4) return;
            Material scroll = materials[InSlot], plain = materials[HubSlot];
            materials[LeftSlot] = left ? scroll : plain;
            materials[RightSlot] = right ? scroll : plain;
            deck.sharedMaterials = materials;
            for (int slot = InSlot; slot <= RightSlot; slot++)
            {
                if (slot == LeftSlot && !left || slot == RightSlot && !right)
                {
                    deck.SetPropertyBlock(null, slot);
                    continue;
                }
                var block = new MaterialPropertyBlock();
                block.SetVector(BaseMapStId, new Vector4(1f, 1f, Shift(entryDistance, slot == InSlot), 0f));
                deck.SetPropertyBlock(block, slot);
            }
        }
    }
}
