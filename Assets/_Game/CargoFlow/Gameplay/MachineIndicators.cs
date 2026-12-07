using System.Collections.Generic;
using CargoFlow.Simulation;
using UnityEngine;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Colours the existing lamp bulbs of the source machine, parcel scanner and destination receiver red or green from
    /// what RunController is showing (see MachineStatus). Only the three bulb renderers are changed, through a property
    /// block, so materials are neither copied nor edited and no lights are added. Visual only.
    ///
    /// Every reference is optional. Empty ones are looked up by object name when Play starts; a scene without a machine
    /// simply has no lamp for it. The source and dock cells are read from where those machines stand; the scanner's
    /// detection volume is the box around its own meshes.
    /// </summary>
    public sealed class MachineIndicators : MonoBehaviour
    {
        private const string SourceName = "PARCEL SOURCE MACHINE", SourceBulbName = "CF_Source_StatusBeacon_Bulb";
        private const string ScannerName = "CF_ParcelScanner_v001", ScannerBulbName = "Scanner_TopBeacon";
        private const string ReceiverName = "CF_DestinationReceiver_v001", ReceiverBulbName = "CF_Dest_StatusBeacon_Bulb";

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Header("Machines (empty: found by name)")]
        [SerializeField] private Transform sourceMachine;
        [SerializeField] private Transform scanner;
        [SerializeField] private Transform receiver;
        [Tooltip("The source machine's lamp renderer. Empty: found under the source machine by name.")]
        [SerializeField] private Renderer sourceBulb;

        [Tooltip("Further receivers on a board with more than one dock; each gets a lamp of its own.")]
        [SerializeField] private Transform[] otherReceivers;

        [Tooltip("Further source machines on a board with more than one source; each gets a lamp of its own.")]
        [SerializeField] private Transform[] otherSources;

        [Header("Lamp colours")]
        [SerializeField] private Color idleColour = new Color(0.85f, 0.08f, 0.05f);
        [SerializeField] private Color idleGlow = new Color(0.55f, 0.02f, 0.01f);
        [SerializeField] private Color activeColour = new Color(0.15f, 0.9f, 0.25f);
        [SerializeField] private Color activeGlow = new Color(0.05f, 1f, 0.16f);

        private sealed class Lamp
        {
            public Renderer Bulb;
            public bool Emissive;
            public bool? Shown;
        }

        private readonly List<ShownParcel> _parcels = new List<ShownParcel>();
        private RunController _run;
        private Lamp _source, _scanner, _receiver;
        private readonly List<Lamp> _otherLamps = new List<Lamp>();
        private readonly List<GridPos> _otherCells = new List<GridPos>();
        private readonly List<Lamp> _sourceLamps = new List<Lamp>();
        private readonly List<GridPos> _sourceCells = new List<GridPos>();
        private GridPos _sourceCell, _dockCell;
        private Bounds _scanVolume;
        private MaterialPropertyBlock _block;

        /// <summary>Last evaluated states (true: green). False where the scene has no such lamp.</summary>
        public bool SourceActive => _source != null && _source.Shown == true;
        public bool ScannerActive => _scanner != null && _scanner.Shown == true;
        public bool ReceiverActive => _receiver != null && _receiver.Shown == true;
        public Bounds ScanVolume => _scanVolume;

        public void Init(RunController run)
        {
            _block = new MaterialPropertyBlock();
            sourceMachine = Resolve(sourceMachine, SourceName);
            scanner = Resolve(scanner, ScannerName);
            receiver = Resolve(receiver, ReceiverName);

            _source = sourceBulb != null ? MakeLamp(sourceBulb) : MakeLamp(sourceMachine, SourceBulbName);
            _scanner = MakeLamp(scanner, ScannerBulbName);
            _receiver = MakeLamp(receiver, ReceiverBulbName);
            _otherLamps.Clear();
            _otherCells.Clear();
            foreach (Transform other in otherReceivers ?? new Transform[0])
            {
                Lamp lamp = MakeLamp(other, ReceiverBulbName);
                if (lamp == null) continue;
                _otherLamps.Add(lamp);
                _otherCells.Add(CellOf(other));
            }
            _sourceLamps.Clear();
            _sourceCells.Clear();
            foreach (Transform other in otherSources ?? new Transform[0])
            {
                if (other == null || !other.gameObject.activeInHierarchy) continue;
                Lamp lamp = MakeLamp(other, SourceBulbName);
                if (lamp == null) continue;
                _sourceLamps.Add(lamp);
                _sourceCells.Add(CellOf(other));
            }
            if (sourceMachine != null) _sourceCell = CellOf(sourceMachine);
            if (receiver != null) _dockCell = CellOf(receiver);
            if (scanner != null) _scanVolume = MeshBounds(scanner);

            _run = run;
            _run.Presented += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (_run != null) _run.Presented -= Refresh;
        }

        private void Refresh()
        {
            _run.CollectShownParcels(_parcels);
            if (_source != null) Show(_source, MachineStatus.SourceHasParcel(_parcels, _sourceCell));
            if (_scanner != null) Show(_scanner, MachineStatus.ScannerHasParcel(_parcels, _scanVolume));
            if (_receiver != null) Show(_receiver, MachineStatus.ReceiverHasParcel(_parcels, _dockCell));
            for (int i = 0; i < _sourceLamps.Count; i++)
                Show(_sourceLamps[i], MachineStatus.SourceHasParcel(_parcels, _sourceCells[i]));
            for (int i = 0; i < _otherLamps.Count; i++)
                Show(_otherLamps[i], MachineStatus.ReceiverHasParcel(_parcels, _otherCells[i]));
        }

        private void Show(Lamp lamp, bool active)
        {
            if (lamp.Shown == active || lamp.Bulb == null) return;
            lamp.Shown = active;
            lamp.Bulb.GetPropertyBlock(_block);
            _block.SetColor(BaseColorId, active ? activeColour : idleColour);
            if (lamp.Emissive) _block.SetColor(EmissionColorId, active ? activeGlow : idleGlow);
            lamp.Bulb.SetPropertyBlock(_block);
        }

        private static Transform Resolve(Transform assigned, string name)
        {
            if (assigned != null) return assigned;
            GameObject found = GameObject.Find(name);
            return found != null ? found.transform : null;
        }

        private static Lamp MakeLamp(Transform machine, string bulbName)
        {
            if (machine == null) return null;
            foreach (Renderer renderer in machine.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.name == bulbName) return MakeLamp(renderer);
            }
            Debug.LogWarning("[Cargo Flow] '" + machine.name + "' has no renderer named " + bulbName + "; it gets no status lamp.");
            return null;
        }

        private static Lamp MakeLamp(Renderer bulb)
        {
            Material material = bulb.sharedMaterial;
            return new Lamp
            {
                Bulb = bulb,
                Emissive = material != null && material.HasProperty(EmissionColorId) && material.IsKeywordEnabled("_EMISSION")
            };
        }

        private static GridPos CellOf(Transform machine)
        {
            return new GridPos(Mathf.RoundToInt(machine.position.x), Mathf.RoundToInt(machine.position.z));
        }

        private static Bounds MeshBounds(Transform root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(root.position, Vector3.zero);
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }
    }
}
