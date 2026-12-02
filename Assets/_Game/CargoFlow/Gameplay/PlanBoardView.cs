using System.Collections.Generic;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using UnityEngine;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Draws the player's BuildPlan on the greybox board: procedural belt geometry for every placed piece, and a cream
    /// frame on each buildable cell that can currently accept the selected tool. The plan is the only source of truth;
    /// belts are rebuilt whenever PlanSession.PlanRevision changes, so the visuals cannot drift from the plan.
    /// World mapping: grid (x, y) is at world (x, 0, y), matching CargoFlowPrototypeBuilder.
    /// </summary>
    public sealed class PlanBoardView : MonoBehaviour
    {
        private const float SlotTop = -0.04f;   // top surface of a buildable (recessed) cell
        private const float BeltHeight = 0.1f;

        private PlanSession _session;
        private Transform _beltRoot;
        private Material _beltMaterial;
        private Material _arrowMaterial;
        private readonly Dictionary<GridPos, GameObject> _highlights = new Dictionary<GridPos, GameObject>();
        private int _builtRevision = -1;
        private bool _runMode;

        /// <summary>While a run is active the plan cannot be edited, so selectable-cell frames are hidden.</summary>
        public void SetRunMode(bool runMode)
        {
            _runMode = runMode;
            UpdateHighlights();
        }

        public void Init(PlanSession session, Transform boardRoot, Material beltMaterial, Material arrowMaterial, Material highlightMaterial)
        {
            _session = session;
            _beltMaterial = beltMaterial;
            _arrowMaterial = arrowMaterial;

            _beltRoot = new GameObject("PlayerBelts").transform;
            _beltRoot.SetParent(boardRoot, false);
            var highlightRoot = new GameObject("PlayerHighlights").transform;
            highlightRoot.SetParent(boardRoot, false);

            PlanSetup setup = session.Plan.Setup;
            for (int x = 0; x < setup.Width; x++)
            {
                for (int y = 0; y < setup.Height; y++)
                {
                    var cell = new GridPos(x, y);
                    if (setup.IsBuildable(cell))
                        _highlights[cell] = CreateHighlight(highlightRoot, cell, highlightMaterial);
                }
            }

            _session.Changed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (_session != null) _session.Changed -= Refresh;
        }

        private void Refresh()
        {
            if (_builtRevision != _session.PlanRevision)
            {
                RebuildBelts();
                _builtRevision = _session.PlanRevision;
            }
            UpdateHighlights();
        }

        private void UpdateHighlights()
        {
            bool toolReady = !_runMode && _session.SelectedTool == PlanTool.Straight &&
                             _session.Plan.GetRemaining(PieceKind.Straight) > 0;
            foreach (var entry in _highlights)
                entry.Value.SetActive(toolReady && _session.Plan.GetPiece(entry.Key) == null);
        }

        private void RebuildBelts()
        {
            for (int i = _beltRoot.childCount - 1; i >= 0; i--)
                Destroy(_beltRoot.GetChild(i).gameObject);

            PlanSetup setup = _session.Plan.Setup;
            for (int x = 0; x < setup.Width; x++)
            {
                for (int y = 0; y < setup.Height; y++)
                {
                    var cell = new GridPos(x, y);
                    PlacedPiece piece = _session.Plan.GetPiece(cell);
                    if (piece != null) BuildBelt(cell, piece);
                }
            }
        }

        // A belt is two half-segments (centre to the entry edge, centre to the exit edge), a centre block, and an
        // arrow towards the exit. That draws Straight and Corner pieces alike.
        private void BuildBelt(GridPos cell, PlacedPiece piece)
        {
            float wx, wz;
            GridMapper.CellCenter(cell, out wx, out wz);
            var centre = new Vector3(wx, SlotTop + BeltHeight * 0.5f, wz);

            var belt = new GameObject("Belt_" + cell.X + "_" + cell.Y).transform;
            belt.SetParent(_beltRoot, false);

            AddBox("Centre", belt, centre, new Vector3(0.56f, BeltHeight, 0.56f), _beltMaterial);
            AddSegment(belt, centre, piece.Entry, "Entry");
            AddSegment(belt, centre, piece.Exit, "Exit");

            Vector3 exit = SideVector(piece.Exit);
            Vector3 arrowY = new Vector3(0f, BeltHeight * 0.5f + 0.015f, 0f);
            AddBox("ArrowShaft", belt, centre + exit * 0.12f + arrowY, AlongAxis(piece.Exit, 0.3f, 0.06f, 0.03f), _arrowMaterial);
            Transform head = AddBox("ArrowHead", belt, centre + exit * 0.3f + arrowY, new Vector3(0.16f, 0.03f, 0.16f), _arrowMaterial);
            head.rotation = Quaternion.Euler(0f, 45f, 0f);
        }

        private void AddSegment(Transform belt, Vector3 centre, Side side, string name)
        {
            Vector3 offset = SideVector(side) * 0.25f;
            AddBox(name, belt, centre + offset, AlongAxis(side, 0.5f, 0.56f, BeltHeight), _beltMaterial);
        }

        private static Transform AddBox(string name, Transform parent, Vector3 worldPosition, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>()); // visuals only: the plan, not physics, decides everything
            go.transform.SetParent(parent, false);
            go.transform.position = worldPosition;
            go.transform.localScale = scale;
            if (material != null) go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }

        // Box scale whose long axis follows the side direction (X for East/West, Z for North/South).
        private static Vector3 AlongAxis(Side side, float length, float cross, float height)
        {
            bool alongX = side == Side.East || side == Side.West;
            return alongX ? new Vector3(length, height, cross) : new Vector3(cross, height, length);
        }

        private static Vector3 SideVector(Side side)
        {
            switch (side)
            {
                case Side.North: return Vector3.forward;
                case Side.East: return Vector3.right;
                case Side.South: return Vector3.back;
                default: return Vector3.left;
            }
        }

        private static GameObject CreateHighlight(Transform parent, GridPos cell, Material material)
        {
            float wx, wz;
            GridMapper.CellCenter(cell, out wx, out wz);
            var frame = new GameObject("Highlight_" + cell.X + "_" + cell.Y).transform;
            frame.SetParent(parent, false);

            float y = SlotTop + 0.01f;
            AddBox("N", frame, new Vector3(wx, y, wz + 0.425f), new Vector3(0.9f, 0.02f, 0.05f), material);
            AddBox("S", frame, new Vector3(wx, y, wz - 0.425f), new Vector3(0.9f, 0.02f, 0.05f), material);
            AddBox("E", frame, new Vector3(wx + 0.425f, y, wz), new Vector3(0.05f, 0.02f, 0.8f), material);
            AddBox("W", frame, new Vector3(wx - 0.425f, y, wz), new Vector3(0.05f, 0.02f, 0.8f), material);
            frame.gameObject.SetActive(false);
            return frame.gameObject;
        }
    }
}
