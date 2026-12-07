using System.Collections.Generic;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using UnityEngine;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Draws the player's BuildPlan on the greybox board: the ConveyorVisualSet prefabs for straight and corner pieces
    /// (procedural geometry for a kind with no usable prefab), and a cream frame on each buildable cell that can
    /// currently accept the selected tool. The level's fixed belts are drawn the same way. With a BoardPresentationStyle
    /// (continuous floor) the markers are finer: corner ticks on empty buildable cells, frames while a tool is ready, and
    /// a marker under the pointer; all hidden in a run.
    ///
    /// On a level that offers corners, cells are marked only by four L-shaped corner brackets, never an outline: thin ones
    /// on empty buildable cells, bolder ones on the previewed or pointed cell, and brighter ones on the placed piece being
    /// edited, which is also tinted. The selected tool is previewed as the real piece, turned as it would be placed, drawn
    /// see-through and still in the targeted cell: teal where a tap would place it, red where it would not. Nothing shows
    /// where a route should go.
    ///
    /// The plan is the only source of truth; belts are rebuilt whenever PlanSession.PlanRevision or the selected piece
    /// changes, so the visuals cannot drift from the plan.
    /// World mapping: grid (x, y) is at world (x, 0, y), matching CargoFlowPrototypeBuilder.
    /// </summary>
    public sealed class PlanBoardView : MonoBehaviour
    {
        private const float SlotTop = -0.04f;   // top surface of a buildable (recessed) cell
        private const float BeltHeight = 0.1f;
        private const string DeckName = "CF_BeltTop";
        private const string CornerDeckName = "CF_CornerBeltTop";
        private const string JunctionDeckName = "CF_TJ_BeltDeck";
        private const string DiverterDeckName = "Conveyor_Belt";
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");

        private PlanSession _session;
        private GameObject _straightPrefab;     // null: straight pieces are drawn procedurally
        private GameObject _cornerPrefab;       // null: corner pieces are drawn procedurally
        private GameObject _junctionPrefab;     // null: junctions are drawn procedurally
        private GameObject _crossPrefab;        // null: cross-junctions are drawn procedurally
        private GameObject _diverterPrefab;     // null: diverters are drawn procedurally
        private GameObject _mergerPrefab;       // null: mergers are drawn procedurally
        private readonly List<GridPos> _mergerCells = new List<GridPos>();
        private float _deckWorldHeight;
        private Transform _beltRoot;
        private Material _beltMaterial;
        private Material _arrowMaterial;
        private readonly Dictionary<GridPos, GameObject> _highlights = new Dictionary<GridPos, GameObject>();
        private readonly Dictionary<GridPos, GameObject> _ticks = new Dictionary<GridPos, GameObject>(); // styled boards only
        private BoardPresentationStyle _style;
        private GameObject _pointerMarker;
        private GridPos? _focus;            // bracket levels: the cell the bolder brackets go around
        private GridPos? _pointed;
        private Transform _previewRoot;     // corner levels only
        private GameObject _ghost;
        private GridPos? _ghostCell;
        private bool _ghostValid;
        private string _ghostKey;
        private GridPos? _target;           // the empty cell last pointed at; kept while the pointer is on the HUD
        private GridPos? _justPlaced;       // the pointer is still on the piece it has just placed
        private string _toolShown;
        private const float MarkerOverBelt = 0.075f, MarkerOverMachine = 0.82f; // lifts that keep the frame in view
        private const float SelectionLift = 0.08f;
        private const float SelectionTint = 0.45f; // how far the edited piece's colours move towards the selection colour
        private GameObject _selectionMarker;       // corner levels only
        private GridPos? _selectionShown;          // the selection the belts were last built with

        /// <summary>The cell the next piece is previewed in, if any.</summary>
        public GridPos? PreviewCell => _ghostCell;
        /// <summary>Whether a tap on the previewed cell would place the piece.</summary>
        public bool PreviewValid => _ghostCell.HasValue && _ghostValid;
        // Bracket marks, previews and piece editing belong to the levels that offer corners.
        private bool Brackets => _previewRoot != null && _style != null;

        /// <summary>The scene object drawing the belt on this cell (player-placed or fixed), or null. Valid until the next
        /// plan change rebuilds the belts; presentation effects only.</summary>
        /// <summary>The object every placed piece is drawn under (rebuilt when the plan changes).</summary>
        public Transform PieceRoot => _beltRoot;

        public Transform PieceObject(GridPos cell)
        {
            return _beltRoot != null ? _beltRoot.Find("Belt_" + cell.X + "_" + cell.Y) : null;
        }

        /// <summary>World height of the floor belts are laid on.</summary>
        public float FloorHeight => _style != null ? _style.FloorHeight : SlotTop;
        private int _builtRevision = -1;
        private bool _runMode;

        /// <summary>While a run is active the plan cannot be edited, so selectable-cell frames are hidden.</summary>
        public void SetRunMode(bool runMode)
        {
            _runMode = runMode;
            UpdateHighlights();
            if (!runMode)
            {
                ShowFlow(null, null);
                foreach (GridPos cell in MergerCells())
                {
                    MergerVisual merger = MergerOn(cell);
                    if (merger != null) merger.ResetToClosed();
                }
            }
        }

        /// <summary>
        /// Points each cross-junction's and diverter's arms along the run: the way in and the way taken; or while the
        /// player is asked, the ways on offer. A junction the run has not decided, or no run at all, shows the plan's.
        /// With no run every diverter's blade is at rest; during one the run moves it.
        /// </summary>
        public void ShowFlow(BoardLayout run, BranchChoice pending)
        {
            if (_crossPrefab == null && _diverterPrefab == null && _mergerPrefab == null) return;
            Dictionary<GridPos, double> distances = null;
            PlanSetup setup = _session.Plan.Setup;
            for (int x = 0; x < setup.Width; x++)
            {
                for (int y = 0; y < setup.Height; y++)
                {
                    var cell = new GridPos(x, y);
                    BeltCell piece = _session.Plan.GetBelt(cell);
                    if (piece == null || piece.Kind != PieceKind.CrossJunction && piece.Kind != PieceKind.Diverter &&
                        piece.Kind != PieceKind.Merger) continue;
                    Transform belt = _beltRoot.Find("Belt_" + x + "_" + y);
                    if (belt == null) continue;
                    if (piece.Kind == PieceKind.Merger)
                    {
                        MergerVisual merger = belt.GetComponentInChildren<MergerVisual>();
                        if (merger == null) continue;
                        if (distances == null) distances = BeltPhase.EntryDistances(_session.Plan);
                        ShowMergerBelt(merger.BeltDeck, piece, distances, run != null);
                        continue;
                    }
                    BeltCell now = run != null ? run.GetBelt(cell) : null;
                    System.Func<Side, ArmFlow> flow;
                    if (now != null && now.HasExit) flow = side => side == now.Exit ? ArmFlow.Out : ArmFlow.Idle;
                    else if (pending != null && pending.Junction == cell)
                        flow = side => pending.Offers(side) ? ArmFlow.Out : ArmFlow.Idle;
                    else if (run != null && piece.Kind == PieceKind.Diverter) // in a run only a connected way can be taken
                        flow = side => BranchResolver.IsConnected(run, cell, side) ? ArmFlow.Out : ArmFlow.Idle;
                    else flow = side => PlannedFlow(cell, side);

                    if (piece.Kind == PieceKind.Diverter)
                    {
                        DiverterVisual diverter = belt.GetComponentInChildren<DiverterVisual>();
                        if (diverter == null) continue;
                        if (distances == null) distances = BeltPhase.EntryDistances(_session.Plan);
                        ShowDiverterBelt(diverter, piece.Entry, flow, distances[cell]);
                        if (run == null) diverter.ResetToNeutral();
                        continue;
                    }
                    Renderer deck = FindDeck(belt, CrossroadVisual.DeckName);
                    if (deck == null) continue;
                    if (distances == null) distances = BeltPhase.EntryDistances(_session.Plan);
                    CrossroadVisual.Apply(deck, piece.Entry, flow, distances[cell]);
                }
            }
        }

        /// <summary>The mechanism of the merger drawn on a cell, or null.</summary>
        public MergerVisual MergerOn(GridPos cell)
        {
            Transform belt = _beltRoot.Find("Belt_" + cell.X + "_" + cell.Y);
            return belt != null ? belt.GetComponentInChildren<MergerVisual>() : null;
        }

        /// <summary>The cells with a merger on them, the player's or the level's own. The list is reused.</summary>
        public IReadOnlyList<GridPos> MergerCells()
        {
            _mergerCells.Clear();
            PlanSetup setup = _session.Plan.Setup;
            for (int x = 0; x < setup.Width; x++)
                for (int y = 0; y < setup.Height; y++)
                {
                    BeltCell piece = _session.Plan.GetBelt(new GridPos(x, y));
                    if (piece != null && piece.Kind == PieceKind.Merger) _mergerCells.Add(new GridPos(x, y));
                }
            return _mergerCells;
        }

        // The output always runs. An input runs if something feeds it, or while planning if something still could.
        private void ShowMergerBelt(Renderer deck, BeltCell piece, Dictionary<GridPos, double> distances, bool running)
        {
            Side first = BeltCell.FirstInput(piece.Exit), second = BeltCell.SecondInput(piece.Exit);
            double entry = 0.0;
            if (distances != null) distances.TryGetValue(piece.Position, out entry);
            double one, two;
            bool runsOne = InputRuns(piece.Position, first, distances, entry, running, out one);
            bool runsTwo = InputRuns(piece.Position, second, distances, entry, running, out two);
            MergerVisual.ShowBelt(deck, runsOne, runsTwo, one, two, entry);
        }

        private bool InputRuns(GridPos cell, Side side, Dictionary<GridPos, double> distances, double fallback, bool running,
            out double distance)
        {
            distance = fallback;
            GridPos next = cell.Step(side);
            PlanSetup setup = _session.Plan.Setup;
            if (!setup.InBounds(next)) return false;
            BeltCell belt = _session.Plan.GetBelt(next);
            if (belt != null)
            {
                if (!belt.IsOutput(side.Opposite())) return false;
                // the arm continues the pattern of whichever run feeds it
                double before;
                if (distances != null && distances.TryGetValue(next, out before))
                    distance = before + BeltPhase.Length(belt, side.Opposite());
                return true;
            }
            SourceConfig source = setup.GetSource(next);
            if (source != null) return source.Output == side.Opposite();
            return !running && setup.IsBuildable(next);
        }

        /// <summary>The mechanism of the diverter drawn on a cell, or null.</summary>
        public DiverterVisual DiverterOn(GridPos cell)
        {
            Transform belt = _beltRoot.Find("Belt_" + cell.X + "_" + cell.Y);
            return belt != null ? belt.GetComponentInChildren<DiverterVisual>() : null;
        }

        private static void ShowDiverterBelt(DiverterVisual diverter, Side entry, System.Func<Side, ArmFlow> flow,
            double entryDistance)
        {
            DiverterVisual.ShowBelt(diverter.BeltDeck, flow(BranchResolver.LeftOf(entry)) == ArmFlow.Out,
                flow(BranchResolver.RightOf(entry)) == ArmFlow.Out, entryDistance);
        }

        // While planning an arm points out where something could take a parcel from it: a belt or dock entered from the
        // junction, or a cell that is still free to build on.
        private ArmFlow PlannedFlow(GridPos cell, Side side)
        {
            GridPos next = cell.Step(side);
            PlanSetup setup = _session.Plan.Setup;
            if (!setup.InBounds(next)) return ArmFlow.Idle;
            BeltCell belt = _session.Plan.GetBelt(next);
            if (belt != null) return belt.Accepts(side.Opposite()) ? ArmFlow.Out : ArmFlow.Idle;
            DockConfig dock = setup.GetDock(next);
            if (dock != null) return dock.Entry == side.Opposite() ? ArmFlow.Out : ArmFlow.Idle;
            return setup.IsBuildable(next) ? ArmFlow.Out : ArmFlow.Idle;
        }

        /// <summary>The cell under the pointer or last touched; null when there is none.</summary>
        public void SetPointedCell(GridPos? cell)
        {
            bool moved = !System.Nullable.Equals(_pointed, cell);
            _pointed = cell;
            if (moved)
            {
                _justPlaced = null;
                if (cell.HasValue) _target = cell;
                UpdateHighlights(); // the preview is rebuilt only when the pointer changes cell
            }
            else UpdatePointer();
        }

        /// <summary>How far the top of the belt drawn on a cell stands above the deck: its rails and end housings.</summary>
        public float BeltTop(GridPos cell)
        {
            Transform belt = _beltRoot.Find("Belt_" + cell.X + "_" + cell.Y);
            float top = _deckWorldHeight;
            if (belt != null)
                foreach (Renderer renderer in belt.GetComponentsInChildren<Renderer>())
                    top = Mathf.Max(top, renderer.bounds.max.y);
            return top - _deckWorldHeight;
        }

        public void Init(PlanSession session, Transform boardRoot, Material beltMaterial, Material arrowMaterial,
            Material highlightMaterial, ConveyorVisualSet visuals = null, BoardPresentationStyle style = null)
        {
            _style = style;
            _markMaterial = LabelMaterial(boardRoot) ?? arrowMaterial;
            if (_style != null && _style.MarkerMaterial != null) highlightMaterial = _style.MarkerMaterial;
            _session = session;
            _beltMaterial = beltMaterial;
            _arrowMaterial = arrowMaterial;
            UseVisuals(visuals);

            _beltRoot = new GameObject("PlayerBelts").transform;
            _beltRoot.SetParent(boardRoot, false);
            var highlightRoot = new GameObject("PlayerHighlights").transform;
            highlightRoot.SetParent(boardRoot, false);
            if (session.OffersCorners)
            {
                _previewRoot = new GameObject("PlacementPreview").transform;
                _previewRoot.SetParent(boardRoot, false);
            }

            PlanSetup setup = session.Plan.Setup;
            for (int x = 0; x < setup.Width; x++)
            {
                for (int y = 0; y < setup.Height; y++)
                {
                    var cell = new GridPos(x, y);
                    if (!setup.IsBuildable(cell)) continue;
                    if (!Brackets) _highlights[cell] = CreateHighlight(highlightRoot, cell, highlightMaterial, _style != null ? 0.03f : 0.05f);
                    if (_style != null) _ticks[cell] = CreateTicks(highlightRoot, cell, highlightMaterial);
                }
            }

            if (Brackets)
            {
                _pointerMarker = CreateBrackets(highlightRoot, "PointerMarker", highlightMaterial, 0.45f, 0.19f, 0.045f, 0.012f);
                Material chosen = _style.SelectionMaterial != null ? _style.SelectionMaterial : highlightMaterial;
                _selectionMarker = CreateBrackets(highlightRoot, "SelectionMarker", chosen, 0.46f, 0.22f, 0.06f, 0.012f);
            }
            else if (_style != null) _pointerMarker = CreatePointerMarker(highlightRoot, highlightMaterial);
            AddDockSigns(boardRoot, setup);

            _session.Changed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (_session != null) _session.Changed -= Refresh;
        }

        private void Refresh()
        {
            bool reselected = !System.Nullable.Equals(_selectionShown, _session.SelectedPiece);
            _selectionShown = _session.SelectedPiece;
            if (reselected && _builtRevision == _session.PlanRevision) RebuildBelts();
            if (_builtRevision != _session.PlanRevision)
            {
                RebuildBelts();
                _builtRevision = _session.PlanRevision;
                _ghostKey = null;
                _target = null;
                _justPlaced = _pointed.HasValue && _session.Plan.GetPiece(_pointed.Value) != null ? _pointed : null;
            }
            // turning or changing the tool must stay visible, so a target that can show nothing is let go
            string tool = _session.SelectedTool == PlanTool.None ? "none" : _session.SelectedTool + " " + _session.OrientationText(_session.SelectedTool);
            if (tool != _toolShown && _target.HasValue && !CanShowPiece(_target.Value)) _target = null;
            _toolShown = tool;
            UpdateHighlights();
        }

        // The kind the selected tool would place now, if there is a tool, a piece of its kind left and no run.
        private bool ToolReady(out PieceKind kind)
        {
            kind = PlanSession.KindOf(_session.SelectedTool);
            return !_runMode && _session.SelectedTool != PlanTool.None && _session.Plan.GetRemaining(kind) > 0;
        }

        private void UpdateHighlights()
        {
            UpdatePreview();
            UpdatePointer();
            UpdateSelectionMarker();
            PieceKind kind;
            bool toolReady = ToolReady(out kind);
            foreach (var entry in _highlights)
                entry.Value.SetActive(toolReady && IsFree(entry.Key));
            foreach (var entry in _ticks)
                entry.Value.SetActive(!_runMode && (Brackets || !toolReady) && IsFree(entry.Key));
        }

        private void UpdateSelectionMarker()
        {
            if (_selectionMarker == null) return;
            GridPos? chosen = _session.SelectedPiece;
            _selectionMarker.SetActive(!_runMode && chosen.HasValue);
            if (!chosen.HasValue) return;
            float wx, wz;
            GridMapper.CellCenter(chosen.Value, out wx, out wz);
            _selectionMarker.transform.position = new Vector3(wx, SelectionLift, wz);
        }

        // Nothing placed there, and no preview or bolder bracket standing on it.
        private bool IsFree(GridPos cell)
        {
            if (_session.Plan.GetPiece(cell) != null || System.Nullable.Equals(_ghostCell, cell)) return false;
            return !(Brackets && _pointerMarker.activeSelf && System.Nullable.Equals(_focus, cell));
        }

        // The cell the bolder brackets go around: the previewed one, or else the one pointed at if there is anything to say
        // about it. The piece being edited has brackets of its own.
        private GridPos? FocusCell()
        {
            if (_runMode) return null;
            if (_ghostCell.HasValue) return _ghostCell;
            if (!_pointed.HasValue || !_session.Plan.Setup.InBounds(_pointed.Value)) return null;
            GridPos cell = _pointed.Value;
            if (System.Nullable.Equals(_session.SelectedPiece, cell)) return null;
            if (_session.Plan.GetPiece(cell) != null) return cell; // it can be selected
            if (_session.SelectedPiece.HasValue || _session.SelectedTool == PlanTool.None)
                return _session.Plan.Setup.IsBuildable(cell) ? cell : (GridPos?)null;
            return cell;
        }

        private void UpdatePointer()
        {
            if (_pointerMarker == null) return;
            bool show = !_runMode && _pointed.HasValue && _session.SelectedTool != PlanTool.None &&
                        _session.Plan.Setup.InBounds(_pointed.Value);
            GridPos at = _pointed ?? default(GridPos);
            float lift = 0f;
            bool takes = false;
            if (!Brackets)
            {
                show = show && _session.Plan.GetPiece(at) == null;
                takes = show && Accepts(at);
            }
            else
            {
                _focus = FocusCell();
                show = _focus.HasValue && !System.Nullable.Equals(_justPlaced, _focus);
                if (show)
                {
                    at = _focus.Value;
                    bool ghost = System.Nullable.Equals(_ghostCell, at);
                    // teal where a tap places or selects; otherwise the cell takes nothing, marked above what holds it
                    takes = ghost ? _ghostValid : _session.Plan.GetPiece(at) != null ||
                        (_session.Plan.Setup.IsBuildable(at) && (_session.SelectedTool == PlanTool.None || _session.SelectedPiece.HasValue || Accepts(at)));
                    if (ghost || _session.Plan.GetBelt(at) != null) lift = MarkerOverBelt;
                    else if (_session.Plan.Setup.GetSource(at) != null || _session.Plan.Setup.GetDock(at) != null) lift = MarkerOverMachine;
                }
            }
            _pointerMarker.SetActive(show);
            if (!show) return;

            float wx, wz;
            GridMapper.CellCenter(at, out wx, out wz);
            _pointerMarker.transform.position = new Vector3(wx, lift, wz);
            Material material = takes || _style.BlockedMaterial == null ? _style.MarkerMaterial : _style.BlockedMaterial;
            if (material == null) return;
            foreach (Renderer bar in _pointerMarker.GetComponentsInChildren<Renderer>(true)) bar.sharedMaterial = material;
        }

        // Whether a tap on the cell would place the selected tool's piece, turned as it is now.
        private bool Accepts(GridPos cell)
        {
            if (_session.SelectedTool == PlanTool.None) return false;
            Side entry, exit;
            _session.GetOrientation(_session.SelectedTool, out entry, out exit);
            return _session.Plan.CheckPlace(cell, PlanSession.KindOf(_session.SelectedTool), entry, exit) == PlanResult.Ok;
        }

        // A piece can be drawn on a cell only where nothing else already stands.
        private bool CanShowPiece(GridPos cell)
        {
            PlanSetup setup = _session.Plan.Setup;
            return setup.InBounds(cell) && _session.Plan.GetBelt(cell) == null && !setup.IsBlocked(cell) &&
                   setup.GetSource(cell) == null && setup.GetDock(cell) == null;
        }

        // Where the preview waits before any cell has been pointed at (a touch screen has no hover): the empty buildable
        // cell nearest the middle of the board.
        private GridPos? WaitingCell()
        {
            PlanSetup setup = _session.Plan.Setup;
            GridPos? best = null;
            float nearest = float.PositiveInfinity;
            for (int x = 0; x < setup.Width; x++)
            {
                for (int y = 0; y < setup.Height; y++)
                {
                    var cell = new GridPos(x, y);
                    if (!setup.IsBuildable(cell) || !CanShowPiece(cell)) continue;
                    float away = new Vector2(x - (setup.Width - 1) * 0.5f, y - (setup.Height - 1) * 0.5f).sqrMagnitude;
                    if (away >= nearest) continue;
                    nearest = away;
                    best = cell;
                }
            }
            return best;
        }

        // The selected tool's piece, as a tap would lay it. Only on levels that offer corners.
        private void UpdatePreview()
        {
            if (_previewRoot == null) return;

            PieceKind kind = PlanSession.KindOf(_session.SelectedTool);
            GridPos? at = null;
            // no preview while a placed piece is being edited: the real piece is what changes
            if (!_runMode && _session.SelectedTool != PlanTool.None && !_session.SelectedPiece.HasValue)
            {
                PieceKind ready;
                at = _target.HasValue ? _target : ToolReady(out ready) ? WaitingCell() : null;
                if (at.HasValue && !CanShowPiece(at.Value)) at = null;
            }

            Side entry = default(Side), exit = default(Side);
            bool valid = false;
            string key = null;
            if (at.HasValue)
            {
                _session.GetOrientation(_session.SelectedTool, out entry, out exit);
                valid = Accepts(at.Value);
                key = at.Value + " " + kind + " " + entry + ">" + exit + " " + valid +
                      (kind == PieceKind.CrossJunction || kind == PieceKind.Diverter || kind == PieceKind.Merger
                          ? " " + _session.PlanRevision : string.Empty); // arms follow neighbours
            }
            if (key != null && key == _ghostKey && _ghost != null) return;

            if (_ghost != null)
            {
                _ghost.SetActive(false); // Destroy only takes effect at the end of the frame
                _ghost.name = "Discarded"; // until then it must not be found as the new preview
                Discard(_ghost);
                _ghost = null;
            }
            _ghostKey = key;
            _ghostCell = at;
            _ghostValid = valid;
            if (!at.HasValue) return;

            _ghost = new GameObject("Ghost_" + at.Value.X + "_" + at.Value.Y);
            _ghost.transform.SetParent(_previewRoot, false);
            BuildBelt(_ghost.transform, at.Value, kind, entry, exit, null);
            Material material = _style == null ? null : valid ? _style.GhostMaterial : _style.GhostBlockedMaterial;
            if (material != null) Fade(_ghost.transform, material);
        }

        // Redraws a piece see-through and tinted. Each part keeps its own texture and colour underneath, so the real
        // shape and the belt's chevrons stay readable; the ghost material does not scroll.
        private static void Fade(Transform piece, Material ghost)
        {
            Color tint = ghost.HasProperty(BaseColorId) ? ghost.GetColor(BaseColorId) : Color.white;
            foreach (Renderer renderer in piece.GetComponentsInChildren<Renderer>(true))
            {
                var set = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(set);
                Vector4 mirrored = set.isEmpty ? Vector4.zero : set.GetVector(BaseMapStId); // a corner travelled backwards
                renderer.SetPropertyBlock(null);

                Material[] originals = renderer.sharedMaterials;
                var faded = new Material[originals.Length];
                for (int i = 0; i < originals.Length; i++)
                {
                    faded[i] = ghost;
                    Material original = originals[i];
                    var slot = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(slot, i); // a cross-junction's arms carry their own pattern
                    Vector4 arm = slot.isEmpty ? Vector4.zero : slot.GetVector(BaseMapStId);
                    Vector4 pattern = arm != Vector4.zero ? arm : mirrored;
                    Color own = original != null && original.HasProperty(BaseColorId) ? original.GetColor(BaseColorId) : Color.white;
                    Color shown = Color.Lerp(own, tint, 0.5f);
                    shown.a = tint.a;

                    var block = new MaterialPropertyBlock();
                    block.SetColor(BaseColorId, shown);
                    Texture texture = original != null && original.HasProperty(BaseMapId) ? original.GetTexture(BaseMapId) : null;
                    if (texture != null)
                    {
                        Vector2 scale = original.GetTextureScale(BaseMapId), offset = original.GetTextureOffset(BaseMapId);
                        block.SetTexture(BaseMapId, texture);
                        block.SetVector(BaseMapStId, pattern != Vector4.zero ? pattern : new Vector4(scale.x, scale.y, offset.x, offset.y));
                    }
                    renderer.SetPropertyBlock(block, i);
                }
                renderer.sharedMaterials = faded;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void RebuildBelts()
        {
            for (int i = _beltRoot.childCount - 1; i >= 0; i--)
            {
                GameObject old = _beltRoot.GetChild(i).gameObject;
                old.name = "Discarded"; // in Play Mode it stays until the end of the frame and must not be found
                old.SetActive(false);
                Discard(old);
            }

            PlanSetup setup = _session.Plan.Setup;
            // where each belt starts along its connected run, so the chevrons continue from tile to tile
            Dictionary<GridPos, double> distances = BeltPhase.EntryDistances(_session.Plan);
            for (int x = 0; x < setup.Width; x++)
            {
                for (int y = 0; y < setup.Height; y++)
                {
                    var cell = new GridPos(x, y);
                    BeltCell piece = _session.Plan.GetBelt(cell); // the player's or the level's own
                    if (piece == null) continue;
                    var belt = new GameObject("Belt_" + cell.X + "_" + cell.Y).transform;
                    belt.SetParent(_beltRoot, false);
                    BuildBelt(belt, cell, piece.Kind, piece.Entry, piece.Exit, distances[cell]);
                    if (System.Nullable.Equals(_session.SelectedPiece, cell)) Highlight(belt);
                    if (piece.Sorts) AddSortMarks(belt, cell, piece); // after the highlight, which would repaint them
                }
            }
        }

        public const string SortMarksName = "SortMarks";
        private Material _markMaterial; // the parcels' label material, which their own tags are drawn with

        private static Material LabelMaterial(Transform boardRoot)
        {
            if (boardRoot == null) return null;
            foreach (Renderer renderer in boardRoot.GetComponentsInChildren<Renderer>(true))
                if (renderer.name == PackageTag.LabelRendererName && renderer.sharedMaterial != null) return renderer.sharedMaterial;
            return null;
        }
        public const string DockSignsName = "DockSigns";
        private const float DockSignScale = 2.4f, DockSignLift = 0.1f, DockSignSpacing = 0.42f;

        // A receiver that takes only some package types wears their tags on its roof, big enough to read from the play
        // view, so the player can see which door each letter belongs to before anything runs. Visual only.
        private void AddDockSigns(Transform boardRoot, PlanSetup setup)
        {
            if (_markMaterial == null) return;
            Transform root = null;
            foreach (DockConfig dock in setup.Docks)
            {
                if (dock.AcceptedTypes.Count == 0) continue;
                if (root == null)
                {
                    root = new GameObject(DockSignsName).transform;
                    root.SetParent(boardRoot, false);
                }
                GridMapper.CellCenter(dock.Position, out float x, out float z);
                float top = RoofHeight(boardRoot, x, z);
                for (int i = 0; i < dock.AcceptedTypes.Count; i++)
                {
                    PackageType type = PackageCatalogue.Standard.Find(dock.AcceptedTypes[i]);
                    if (type == null) continue;
                    PackageTag sign = PackageTag.CreateMark(root, type, _markMaterial);
                    float along = (i - (dock.AcceptedTypes.Count - 1) * 0.5f) * DockSignSpacing;
                    sign.transform.position = new Vector3(x + along, top + DockSignLift, z);
                    sign.transform.localScale = Vector3.one * DockSignScale;
                    sign.name = "DockSign_" + dock.Position.X + "_" + dock.Position.Y + "_" + type.Id;
                }
            }
        }

        // The top of the machine standing on a cell: the highest renderer of the scene's own objects centred on it.
        private float RoofHeight(Transform boardRoot, float x, float z)
        {
            float top = _deckWorldHeight + 0.6f;
            foreach (GameObject sceneRoot in boardRoot.gameObject.scene.GetRootGameObjects())
            {
                if (!sceneRoot.activeInHierarchy) continue;
                foreach (Renderer renderer in sceneRoot.GetComponentsInChildren<Renderer>())
                {
                    Bounds b = renderer.bounds;
                    if (b.size.x > 1.6f || b.size.z > 1.6f) continue; // the room and the floor, not a machine
                    if (Mathf.Abs(b.center.x - x) > 0.55f || Mathf.Abs(b.center.z - z) > 0.55f) continue;
                    top = Mathf.Max(top, b.max.y);
                }
            }
            return top;
        }

        private const float SortMarkScale = 1.3f, SortMarkReach = 0.30f, SortMarkAside = 0.34f, SortMarkSpacing = 0.25f,
            SortMarkLift = 0.02f;

        // A sorting diverter carries its rule where it can be seen all the time: beside each way out, the tags of the package
        // types it sends that way. They stand in the tile's corners on the closed side, away from the parcels' path, and
        // float just above the tile's highest part. Visual only: the rule is the plan's.
        private void AddSortMarks(Transform belt, GridPos cell, BeltCell piece)
        {
            if (_markMaterial == null) return;
            float top = _deckWorldHeight;
            foreach (Renderer renderer in belt.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, renderer.bounds.max.y);
            var root = new GameObject(SortMarksName).transform;
            root.SetParent(belt, false);

            GridMapper.CellCenter(cell, out float x, out float z);
            Vector2 centre = new Vector2(x, z), ahead = ParcelPath.Direction(piece.Entry.Opposite());
            foreach (Side side in new[] { BranchResolver.LeftOf(piece.Entry), BranchResolver.RightOf(piece.Entry) })
            {
                var types = new List<PackageType>();
                foreach (string id in piece.Sort.Types)
                {
                    PackageType type = PackageCatalogue.Standard.Find(id);
                    if (type != null && piece.SortedExit(id) == side) types.Add(type);
                }
                Vector2 way = ParcelPath.Direction(side);
                for (int i = 0; i < types.Count; i++)
                {
                    // more than one type out of the same side: a short row along that arm
                    float along = SortMarkReach + (i - (types.Count - 1) * 0.5f) * SortMarkSpacing;
                    Vector2 at = centre + way * along + ahead * SortMarkAside;
                    PackageTag mark = PackageTag.CreateMark(root, types[i], _markMaterial);
                    mark.transform.position = new Vector3(at.x, top + SortMarkLift, at.y);
                    mark.transform.localScale = Vector3.one * SortMarkScale;
                }
            }
        }

        // Tints the piece being edited. Only property blocks on this one tile: shared materials, their scrolling and the
        // deck's pattern offset are untouched. The tile is rebuilt, clean, when the selection changes.
        private void Highlight(Transform piece)
        {
            Material selection = _style == null ? null : _style.SelectionMaterial;
            if (selection == null || !selection.HasProperty(BaseColorId)) return;
            Color tint = selection.GetColor(BaseColorId);
            foreach (Renderer renderer in piece.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null || !materials[i].HasProperty(BaseColorId)) continue;
                    Color shown = Color.Lerp(materials[i].GetColor(BaseColorId), tint, SelectionTint);
                    shown.a = 1f;
                    var block = new MaterialPropertyBlock();
                    if (materials.Length == 1)
                    {
                        renderer.GetPropertyBlock(block); // keeps the deck's pattern offset
                        block.SetColor(BaseColorId, shown);
                        renderer.SetPropertyBlock(block);
                    }
                    else
                    {
                        renderer.GetPropertyBlock(block, i); // keeps the slot's pattern
                        block.SetColor(BaseColorId, shown);
                        renderer.SetPropertyBlock(block, i);
                    }
                }
            }
        }

        // A piece uses the prefab of its kind when there is one. The procedural belt is two half-segments (centre to the entry
        // edge, centre to the exit edge), a centre block, and an arrow towards the exit, so it draws any piece.
        // A preview has no place in a run of belts: with no entry distance its pattern is left unshifted.
        private void BuildBelt(Transform belt, GridPos cell, PieceKind kind, Side entry, Side exit, double? entryDistance)
        {
            float wx, wz;
            GridMapper.CellCenter(cell, out wx, out wz);
            var centre = new Vector3(wx, SlotTop + BeltHeight * 0.5f, wz);
            float shift = entryDistance.HasValue ? BeltPhase.Shift(entryDistance.Value, kind) : 0f;

            if (kind == PieceKind.TJunction && _junctionPrefab != null)
            {
                // the art is entered from the South at zero yaw; its deck shows the way in and both ways out
                float junctionYaw = (((int)entry - (int)Side.South + 4) % 4) * 90f;
                BeltPhase.ApplyToDeck(AddTile(belt, _junctionPrefab, JunctionDeckName, wx, wz, junctionYaw), false, shift);
                return;
            }

            if (kind == PieceKind.CrossJunction && _crossPrefab != null)
            {
                float crossYaw = (((int)entry - (int)Side.South + 4) % 4) * 90f;
                Renderer crossDeck = AddTile(belt, _crossPrefab, CrossroadVisual.DeckName, wx, wz, crossYaw);
                CrossroadVisual.Apply(crossDeck, entry, side => PlannedFlow(cell, side), entryDistance ?? 0.0);
                return;
            }

            if (kind == PieceKind.Diverter && _diverterPrefab != null)
            {
                float diverterYaw = (((int)entry - (int)Side.South + 4) % 4) * 90f;
                Renderer diverterDeck = AddTile(belt, _diverterPrefab, DiverterDeckName, wx, wz, diverterYaw);
                ShowDiverterBelt(diverterDeck.GetComponentInParent<DiverterVisual>(true), entry,
                    side => PlannedFlow(cell, side), entryDistance ?? 0.0);
                return;
            }

            if (kind == PieceKind.Merger && _mergerPrefab != null)
            {
                // the art leaves South at zero yaw
                float mergerYaw = (((int)exit - (int)Side.South + 4) % 4) * 90f;
                Renderer mergerDeck = AddTile(belt, _mergerPrefab, DiverterDeckName, wx, wz, mergerYaw);
                ShowMergerBelt(mergerDeck, new BeltCell(cell, kind, entry, exit),
                    entryDistance.HasValue ? BeltPhase.EntryDistances(_session.Plan) : null, false);
                return;
            }

            if (kind == PieceKind.Straight && _straightPrefab != null)
            {
                Renderer straightDeck = AddStraightPrefab(belt, wx, wz, exit);
                BeltPhase.ApplyToDeck(straightDeck, false, shift);
                return;
            }

            float cornerYaw;
            bool reverseChevrons;
            if (kind == PieceKind.Corner && _cornerPrefab != null &&
                CornerBeltVisual.TryGetPlacement(entry, exit, out cornerYaw, out reverseChevrons))
            {
                Renderer deck = AddTile(belt, _cornerPrefab, CornerDeckName, wx, wz, cornerYaw);
                BeltPhase.ApplyToDeck(deck, reverseChevrons, shift);
                return;
            }

            AddBox("Centre", belt, centre, new Vector3(0.56f, BeltHeight, 0.56f), _beltMaterial);
            if (BeltCell.IsJunctionKind(kind) && exit == entry.Opposite())
            {
                // no branch chosen: the entry and the branches, with no arrow
                AddSegment(belt, centre, entry, "Entry");
                AddSegment(belt, centre, (Side)(((int)entry + 1) & 3), "BranchA");
                AddSegment(belt, centre, (Side)(((int)entry + 3) & 3), "BranchB");
                if (kind == PieceKind.CrossJunction) AddSegment(belt, centre, exit, "BranchC");
                return;
            }
            if (kind == PieceKind.Merger)
            {
                AddSegment(belt, centre, BeltCell.FirstInput(exit), "InputA");
                AddSegment(belt, centre, BeltCell.SecondInput(exit), "InputB");
            }
            else AddSegment(belt, centre, entry, "Entry");
            AddSegment(belt, centre, exit, "Exit");

            Vector3 way = SideVector(exit);
            Vector3 arrowY = new Vector3(0f, BeltHeight * 0.5f + 0.015f, 0f);
            AddBox("ArrowShaft", belt, centre + way * 0.12f + arrowY, AlongAxis(exit, 0.3f, 0.06f, 0.03f), _arrowMaterial);
            Transform head = AddBox("ArrowHead", belt, centre + way * 0.3f + arrowY, new Vector3(0.16f, 0.03f, 0.16f), _arrowMaterial);
            head.rotation = Quaternion.Euler(0f, 45f, 0f);
        }

        // Decides once whether each prefab can be used, so an unusable one is reported once and not on every rebuild.
        private void UseVisuals(ConveyorVisualSet visuals)
        {
            _straightPrefab = null;
            _cornerPrefab = null;
            _junctionPrefab = null;
            _crossPrefab = null;
            _diverterPrefab = null;
            _mergerPrefab = null;
            if (visuals == null) return;

            _deckWorldHeight = visuals.DeckWorldHeight;
            if (visuals.StraightBeltPrefab == null)
                Debug.LogWarning("[Cargo Flow] ConveyorVisualSet has no straight belt prefab; using procedural belts.");
            else
                _straightPrefab = Usable(visuals.StraightBeltPrefab, DeckName);

            // The corner is optional: leaving it empty is not worth a warning.
            if (visuals.CornerBeltPrefab != null)
                _cornerPrefab = Usable(visuals.CornerBeltPrefab, CornerDeckName);
            if (visuals.TJunctionPrefab != null)
                _junctionPrefab = Usable(visuals.TJunctionPrefab, JunctionDeckName);
            if (visuals.CrossJunctionPrefab != null)
                _crossPrefab = Usable(visuals.CrossJunctionPrefab, CrossroadVisual.DeckName);
            if (visuals.DiverterPrefab != null && visuals.DiverterPrefab.GetComponent<DiverterVisual>() != null)
                _diverterPrefab = Usable(visuals.DiverterPrefab, DiverterDeckName);
            if (visuals.MergerPrefab != null && visuals.MergerPrefab.GetComponent<MergerVisual>() != null)
                _mergerPrefab = Usable(visuals.MergerPrefab, DiverterDeckName);
        }

        private static GameObject Usable(GameObject prefab, string deckName)
        {
            if (FindDeck(prefab.transform, deckName) != null) return prefab;
            Debug.LogWarning("[Cargo Flow] Prefab '" + prefab.name + "' has no renderer named " + deckName + "; using procedural belts.");
            return null;
        }

        // The straight prefab travels +X at zero yaw.
        private Renderer AddStraightPrefab(Transform belt, float wx, float wz, Side exit)
        {
            float yaw = (((int)exit + 3) % 4) * 90f; // East 0, South 90, West 180, North 270
            return AddTile(belt, _straightPrefab, DeckName, wx, wz, yaw);
        }

        // The prefab's own rotations are kept. The height is not a fixed offset: the tile is moved until the measured
        // world top of its deck is at the configured height, whatever the parents do. Returns the deck renderer.
        private Renderer AddTile(Transform belt, GameObject prefab, string deckName, float wx, float wz, float yaw)
        {
            GameObject tile = Instantiate(prefab, belt);
            tile.name = prefab.name;
            tile.transform.SetPositionAndRotation(new Vector3(wx, _deckWorldHeight, wz),
                Quaternion.Euler(0f, yaw, 0f) * prefab.transform.rotation);
            Renderer deck = FindDeck(tile.transform, deckName);
            tile.transform.position += Vector3.up * (_deckWorldHeight - deck.bounds.max.y);
            return deck;
        }

        private static Renderer FindDeck(Transform tile, string deckName)
        {
            foreach (Renderer renderer in tile.GetComponentsInChildren<Renderer>(true))
                if (renderer.name == deckName) return renderer;
            return null;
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
            Discard(go.GetComponent<Collider>()); // visuals only: the plan, not physics, decides everything
            go.transform.SetParent(parent, false);
            go.transform.position = worldPosition;
            go.transform.localScale = scale;
            if (material != null) go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }

        // EditMode tests build the view outside Play Mode, where Destroy is not allowed.
        private static void Discard(Object target)
        {
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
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

        // Four small corner marks: where a belt may go, without drawing a grid. Bracket levels mark the cell's own corners.
        private GameObject CreateTicks(Transform parent, GridPos cell, Material material)
        {
            float wx, wz;
            GridMapper.CellCenter(cell, out wx, out wz);
            string name = "Ticks_" + cell.X + "_" + cell.Y;
            if (Brackets)
            {
                GameObject brackets = CreateBrackets(parent, name, material, 0.45f, 0.17f, 0.025f, 0.004f);
                brackets.transform.position = new Vector3(wx, 0f, wz);
                brackets.SetActive(true);
                return brackets;
            }

            var marks = new GameObject(name).transform;
            marks.SetParent(parent, false);
            const float reach = 0.4f, length = 0.12f, width = 0.025f;
            float y = SlotTop + 0.004f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    AddBox("Along", marks, new Vector3(wx + sx * (reach - length * 0.5f), y, wz + sz * reach),
                        new Vector3(length, 0.008f, width), material);
                    AddBox("Across", marks, new Vector3(wx + sx * reach, y, wz + sz * (reach - length * 0.5f)),
                        new Vector3(width, 0.008f, length), material);
                }
            }
            return marks.gameObject;
        }

        // Four separate L shapes, one at each corner of a square reaching `reach` from its centre; built around the
        // origin, hidden. Each L is two bars that meet without overlapping, so nothing flickers.
        private static GameObject CreateBrackets(Transform parent, string name, Material material, float reach, float arm,
            float width, float rise)
        {
            var marks = new GameObject(name).transform;
            marks.SetParent(parent, false);
            float y = SlotTop + rise;
            float outer = reach + width * 0.5f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    AddBox("Along", marks, new Vector3(sx * (outer - arm * 0.5f), y, sz * reach),
                        new Vector3(arm, 0.008f, width), material);
                    AddBox("Across", marks, new Vector3(sx * reach, y, sz * (outer - width - (arm - width) * 0.5f)),
                        new Vector3(width, 0.008f, arm - width), material);
                }
            }
            marks.gameObject.SetActive(false);
            return marks.gameObject;
        }

        // A bold inner frame, built around the origin and moved to the pointed cell.
        private static GameObject CreatePointerMarker(Transform parent, Material material)
        {
            var marker = new GameObject("PointerMarker").transform;
            marker.SetParent(parent, false);
            float y = SlotTop + 0.012f;
            AddBox("N", marker, new Vector3(0f, y, 0.345f), new Vector3(0.75f, 0.024f, 0.06f), material);
            AddBox("S", marker, new Vector3(0f, y, -0.345f), new Vector3(0.75f, 0.024f, 0.06f), material);
            AddBox("E", marker, new Vector3(0.345f, y, 0f), new Vector3(0.06f, 0.024f, 0.63f), material);
            AddBox("W", marker, new Vector3(-0.345f, y, 0f), new Vector3(0.06f, 0.024f, 0.63f), material);
            marker.gameObject.SetActive(false);
            return marker.gameObject;
        }

        private static GameObject CreateHighlight(Transform parent, GridPos cell, Material material, float width)
        {
            float wx, wz;
            GridMapper.CellCenter(cell, out wx, out wz);
            var frame = new GameObject("Highlight_" + cell.X + "_" + cell.Y).transform;
            frame.SetParent(parent, false);

            float y = SlotTop + 0.01f;
            float side = 0.9f - 2f * width;
            AddBox("N", frame, new Vector3(wx, y, wz + 0.425f), new Vector3(0.9f, 0.02f, width), material);
            AddBox("S", frame, new Vector3(wx, y, wz - 0.425f), new Vector3(0.9f, 0.02f, width), material);
            AddBox("E", frame, new Vector3(wx + 0.425f, y, wz), new Vector3(width, 0.02f, side), material);
            AddBox("W", frame, new Vector3(wx - 0.425f, y, wz), new Vector3(width, 0.02f, side), material);
            frame.gameObject.SetActive(false);
            return frame.gameObject;
        }
    }
}
