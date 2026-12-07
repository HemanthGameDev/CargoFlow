using System;

namespace CargoFlow.Simulation.Planning
{
    public enum PlanTool
    {
        None = 0,
        Straight = 1,
        Corner = 2,
        TJunction = 3,
        CrossJunction = 4,
        Diverter = 5,
        Merger = 6
    }

    /// <summary>What a player action in Plan Mode was, for presentation feedback (sound, animation). Not part of the plan.</summary>
    public enum PlanAction
    {
        Place = 0,
        RotatePiece = 1,
        RotateTool = 2,
        Remove = 3,
        Undo = 4,
        Reset = 5,
        Select = 6,
        Deselect = 7,
        SelectTool = 8,
        TapRefused = 9,
        /// <summary>A package type of the selected diverter was sent the other way.</summary>
        Sort = 10
    }

    public enum TapOutcome
    {
        /// <summary>A piece was placed.</summary>
        Placed = 0,
        /// <summary>The tap did not land on a board cell.</summary>
        OffBoard = 1,
        /// <summary>No tool is selected, so nothing was attempted.</summary>
        NoToolSelected = 2,
        /// <summary>The plan refused the placement; see <see cref="PlanSession.LastResult"/>.</summary>
        Rejected = 3,
        /// <summary>A placed piece was tapped and is now the one being edited.</summary>
        Selected = 4,
        /// <summary>The tap only ended the editing of a placed piece.</summary>
        Deselected = 5
    }

    /// <summary>
    /// Player-facing planning state on top of a <see cref="BuildPlan"/>: the selected tool, the selected placed piece,
    /// taps, rotate, undo, reset and a one-line status message. Pure C#, no Unity types, so views and HUDs stay thin and
    /// this logic stays testable.
    ///
    /// On a level that offers rotation there are two modes. With no placed piece selected, taps place the selected tool's
    /// piece. Tapping a placed piece selects it: Rotate then turns that piece and Undo removes that piece, until it is
    /// tapped again, another cell is tapped, or a tool is chosen. The selection is not part of the plan or its history.
    ///
    /// <see cref="Changed"/> fires after every user action, including rejected ones (the message changes).
    /// <see cref="PlanRevision"/> increases only when the BuildPlan itself changed, so views can skip needless rebuilds.
    /// </summary>
    public sealed class PlanSession
    {
        /// <summary>Orientation given to a tapped Straight belt: parcels enter from the West and leave East (Level 01 layout).</summary>
        public const Side StraightEntry = Side.West;
        public const Side StraightExit = Side.East;

        /// <summary>Directed ways a corner can lie: four quarter turns, each travelled either way.</summary>
        public const int CornerOrientations = 8;

        private readonly BuildPlan _plan;
        private PlanTool _tool;
        private int _straightTurn; // quarter turns clockwise from West -> East
        private int _cornerTurn;   // 0..7, see CornerSides
        private int _junctionTurn; // quarter turns clockwise from an entry on the South
        private int _crossTurn;    // the same for the cross-junction
        private int _diverterTurn; // and for the diverter
        private int _mergerTurn;   // quarter turns clockwise from an output on the South
        private GridPos? _selected; // the placed piece being edited

        public event Action Changed;

        /// <summary>Raised once per player action, before <see cref="Changed"/>: what was done, on which cell (if any),
        /// and whether the plan accepted it. Presentation only; it carries nothing the plan does not already hold.</summary>
        public event Action<PlanAction, GridPos?, PlanResult> Acted;

        /// <summary>How many undos (and resets) one plan may use; null is unlimited. Refilled after each run.</summary>
        public int? UndoLimit { get; set; }

        public int UndosUsed { get; private set; }

        /// <summary>Extra undos given for this plan (a reward the player chose to earn); gone after the next run.</summary>
        public int BonusUndos { get; private set; }

        /// <summary>Undos still allowed for this plan, or null when unlimited.</summary>
        public int? UndosLeft => UndoLimit.HasValue ? System.Math.Max(0, UndoLimit.Value + BonusUndos - UndosUsed) : (int?)null;

        /// <summary>Back from a run: the next plan gets its full number of undos again.</summary>
        public void RefillUndos()
        {
            if (UndosUsed == 0 && BonusUndos == 0) return;
            UndosUsed = 0;
            BonusUndos = 0;
            RaiseChanged();
        }

        /// <summary>One more undo for this plan. Does nothing on a level without an undo limit.</summary>
        public void GrantUndo()
        {
            if (!UndoLimit.HasValue) return;
            BonusUndos++;
            Message = "One more undo! " + UndosLeftText(UndosLeft.Value);
            RaiseChanged();
        }

        public static string UndosLeftText(int left)
        {
            return left == 0 ? "No undos left." : left == 1 ? "1 undo left." : left + " undos left.";
        }

        public PlanSession(BuildPlan plan)
        {
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            Message = OffersJunctions || OffersCrossJunctions || OffersDiverters || OffersMergers ? PlanFeedback.JunctionIntro : OffersCorners ? PlanFeedback.CornerIntro : PlanFeedback.Intro;
        }

        public BuildPlan Plan => _plan;
        public PlanTool SelectedTool => _tool;
        public int PlanRevision { get; private set; }
        public string Message { get; private set; }
        public PlanResult LastResult { get; private set; }
        /// <summary>The level hands out corner belts, so the corner and rotate controls are offered.</summary>
        public bool OffersCorners => _plan.Setup.CornerCount > 0;

        /// <summary>The level hands out T-junctions, so their control is offered.</summary>
        public bool OffersJunctions => _plan.Setup.TJunctionCount > 0;

        /// <summary>The level hands out cross-junctions, so their control is offered.</summary>
        public bool OffersCrossJunctions => _plan.Setup.CrossJunctionCount > 0;

        /// <summary>The level hands out diverters, so their control is offered.</summary>
        public bool OffersDiverters => _plan.Setup.DiverterCount > 0;

        /// <summary>The level hands out mergers, so their control is offered.</summary>
        public bool OffersMergers => _plan.Setup.MergerCount > 0;

        /// <summary>
        /// The level hands out more than plain straight belts (corners, junctions, diverters or mergers), so it gets the
        /// full tool set: a control per piece, ROTATE, and placed pieces that can be selected and edited. A level with
        /// diverters or mergers but no corners needs these as much as one with corners.
        /// </summary>
        public bool OffersShapes => OffersCorners || OffersJunctions || OffersCrossJunctions || OffersDiverters || OffersMergers;

        /// <summary>Placed pieces can be selected and edited: on the levels that have a Rotate control.</summary>
        public bool EditsPlacedPieces => OffersShapes;
        /// <summary>The cell of the placed piece being edited, or null.</summary>
        public GridPos? SelectedPiece => _selected;

        /// <summary>The package types the level's parcels have, in display order; empty if they have none.</summary>
        public System.Collections.Generic.IReadOnlyList<string> PackageTypes => _plan.Setup.PackageTypes;

        /// <summary>The sorting rule of the selected placed piece, or null if none is selected or it does not sort.</summary>
        public SortRule SelectedSort => _selected.HasValue ? _plan.GetPiece(_selected.Value)?.Sort : null;

        /// <summary>
        /// Sends one package type of the selected sorting diverter out of its other side. Undoable. Refused (NotSortable)
        /// when no sorting diverter is selected or the level has no such type.
        /// </summary>
        public PlanResult FlipSort(string packageTypeId)
        {
            SortRule rule = SelectedSort;
            SortTurn? now = rule != null ? rule.TurnFor(packageTypeId) : null;
            if (!now.HasValue)
            {
                LastResult = PlanResult.NotSortable;
                Message = PlanFeedback.Describe(LastResult);
            }
            else
            {
                SortTurn next = now.Value == SortTurn.Left ? SortTurn.Right : SortTurn.Left;
                LastResult = _plan.TrySetSort(_selected.Value, packageTypeId, next);
                if (LastResult == PlanResult.Ok)
                {
                    PlanRevision++;
                    Message = PlanFeedback.Sorted(packageTypeId, next);
                }
                else Message = PlanFeedback.Describe(LastResult);
            }
            Acted?.Invoke(PlanAction.Sort, _selected, LastResult);
            RaiseChanged();
            return LastResult;
        }

        public static PieceKind KindOf(PlanTool tool)
        {
            switch (tool)
            {
                case PlanTool.Corner: return PieceKind.Corner;
                case PlanTool.TJunction: return PieceKind.TJunction;
                case PlanTool.CrossJunction: return PieceKind.CrossJunction;
                case PlanTool.Diverter: return PieceKind.Diverter;
                case PlanTool.Merger: return PieceKind.Merger;
                default: return PieceKind.Straight;
            }
        }

        /// <summary>
        /// The sides a corner has after this many presses of Rotate from West -> North. Every press turns the shape
        /// 90 degrees clockwise; after a full turn the same four shapes come round travelled the other way.
        /// </summary>
        public static void CornerSides(int turn, out Side entry, out Side exit)
        {
            turn = ((turn % CornerOrientations) + CornerOrientations) % CornerOrientations;
            Side a = (Side)(((int)Side.West + turn) & 3);
            Side b = (Side)(((int)Side.North + turn) & 3);
            bool reversed = turn >= 4;
            entry = reversed ? b : a;
            exit = reversed ? a : b;
        }

        /// <summary>
        /// The sides a piece has after one press of Rotate: its shape turned 90 degrees clockwise, in the same order the
        /// tool turns. A corner goes through all eight directed ways, a straight through four.
        /// </summary>
        public static void NextOrientation(PieceKind kind, Side entry, Side exit, out Side nextEntry, out Side nextExit)
        {
            if (kind == PieceKind.Corner)
            {
                for (int turn = 0; turn < CornerOrientations; turn++)
                {
                    Side a, b;
                    CornerSides(turn, out a, out b);
                    if (a != entry || b != exit) continue;
                    CornerSides(turn + 1, out nextEntry, out nextExit);
                    return;
                }
            }
            nextEntry = entry.RotateClockwise();
            nextExit = exit.RotateClockwise();
        }

        /// <summary>The orientation the next piece of this tool will be placed with. Each tool keeps its own.</summary>
        public void GetOrientation(PlanTool tool, out Side entry, out Side exit)
        {
            if (tool == PlanTool.Corner)
            {
                CornerSides(_cornerTurn, out entry, out exit);
                return;
            }
            if (tool == PlanTool.TJunction || tool == PlanTool.CrossJunction || tool == PlanTool.Diverter)
            {
                int turn = tool == PlanTool.TJunction ? _junctionTurn : tool == PlanTool.Diverter ? _diverterTurn : _crossTurn;
                entry = (Side)(((int)Side.South + turn) & 3);
                exit = entry.Opposite(); // no branch chosen
                return;
            }
            if (tool == PlanTool.Merger)
            {
                exit = (Side)(((int)Side.South + _mergerTurn) & 3);
                entry = exit.Opposite(); // the closed side
                return;
            }
            entry = (Side)(((int)StraightEntry + _straightTurn) & 3);
            exit = entry.Opposite();
        }

        /// <summary>The Rotate control: turns the selected placed piece if there is one, otherwise the tool's next piece.</summary>
        public void Rotate()
        {
            if (!_selected.HasValue)
            {
                RotateTool();
                return;
            }

            PlacedPiece piece = _plan.GetPiece(_selected.Value);
            Side entry, exit;
            NextOrientation(piece.Kind, piece.Entry, piece.Exit, out entry, out exit);
            LastResult = _plan.TryReorient(_selected.Value, entry, exit);
            if (LastResult == PlanResult.Ok)
            {
                PlanRevision++;
                Message = PlanFeedback.Name(piece.Kind) + " turned: " + PlanFeedback.Ports(piece.Kind, entry, exit) + ".";
            }
            else Message = PlanFeedback.Describe(LastResult, piece.Kind);
            Acted?.Invoke(PlanAction.RotatePiece, _selected, LastResult);
            RaiseChanged();
        }

        /// <summary>Ends the editing of a placed piece, if one is selected.</summary>
        public void ClearSelection()
        {
            if (!_selected.HasValue) return;
            GridPos? was = _selected;
            _selected = null;
            Message = PlanFeedback.Deselected;
            Acted?.Invoke(PlanAction.Deselect, was, PlanResult.Ok);
            RaiseChanged();
        }

        /// <summary>Turns the selected tool's next piece 90 degrees. Not a plan edit: there is nothing to undo.</summary>
        public void RotateTool()
        {
            if (_tool == PlanTool.None)
            {
                Message = "Select a belt first, then rotate it.";
            }
            else
            {
                if (_tool == PlanTool.Corner) _cornerTurn = (_cornerTurn + 1) % CornerOrientations;
                else if (_tool == PlanTool.TJunction) _junctionTurn = (_junctionTurn + 1) % 4;
                else if (_tool == PlanTool.CrossJunction) _crossTurn = (_crossTurn + 1) % 4;
                else if (_tool == PlanTool.Diverter) _diverterTurn = (_diverterTurn + 1) % 4;
                else if (_tool == PlanTool.Merger) _mergerTurn = (_mergerTurn + 1) % 4;
                else _straightTurn = (_straightTurn + 1) % 4;
                Message = PlanFeedback.Name(KindOf(_tool)) + " turned: " + OrientationText(_tool) + ".";
            }
            Acted?.Invoke(PlanAction.RotateTool, null, _tool == PlanTool.None ? PlanResult.InvalidOrientation : PlanResult.Ok);
            RaiseChanged();
        }

        public string OrientationText(PlanTool tool)
        {
            Side entry, exit;
            GetOrientation(tool, out entry, out exit);
            return PlanFeedback.Ports(KindOf(tool), entry, exit);
        }

        public void SelectTool(PlanTool tool)
        {
            _selected = null;
            _tool = tool;
            if (tool == PlanTool.None) Message = "Tool deselected.";
            else if (OffersShapes) Message = PlanFeedback.Name(KindOf(tool)) + " selected: " + OrientationText(tool) + ". Tap a highlighted cell.";
            else Message = KindOf(tool) + " belt selected. Tap a highlighted cell.";
            Acted?.Invoke(PlanAction.SelectTool, null, PlanResult.Ok);
            RaiseChanged();
        }

        /// <summary>Shows a line from outside the planning actions, such as why a run cannot start.</summary>
        public void Report(string message)
        {
            Message = message ?? string.Empty;
            RaiseChanged();
        }

        /// <summary>Selects the tool, or deselects it if it is already selected. While a placed piece is being edited the
        /// tool is not shown as selected, so this only returns to placing with it.</summary>
        public void ToggleTool(PlanTool tool)
        {
            SelectTool(_tool == tool && !_selected.HasValue ? PlanTool.None : tool);
        }

        /// <summary>Handles a tap. Pass null when the tap was not on a board cell.</summary>
        public TapOutcome Tap(GridPos? cell)
        {
            TapOutcome edit;
            if (EditsPlacedPieces && TapSelection(cell, out edit))
            {
                Acted?.Invoke(edit == TapOutcome.Selected ? PlanAction.Select : PlanAction.Deselect, cell, PlanResult.Ok);
                RaiseChanged();
                return edit;
            }

            TapOutcome outcome;
            if (!cell.HasValue)
            {
                outcome = TapOutcome.OffBoard;
                Message = "Tap a cell on the board.";
            }
            else if (_tool == PlanTool.None)
            {
                outcome = TapOutcome.NoToolSelected;
                Message = OffersShapes ? "Pick a piece first." : "Select the Straight belt first.";
            }
            else
            {
                PieceKind kind = KindOf(_tool);
                Side entry, exit;
                GetOrientation(_tool, out entry, out exit);
                LastResult = _plan.TryPlace(cell.Value, kind, entry, exit);
                if (LastResult == PlanResult.Ok)
                {
                    PlanRevision++;
                    outcome = TapOutcome.Placed;
                    Message = PlanFeedback.Piece(kind) + " placed. " + _plan.GetRemaining(kind) + " left.";
                }
                else
                {
                    outcome = TapOutcome.Rejected;
                    Message = PlanFeedback.Describe(LastResult, kind);
                }
            }

            if (outcome == TapOutcome.Placed) Acted?.Invoke(PlanAction.Place, cell, PlanResult.Ok);
            else Acted?.Invoke(PlanAction.TapRefused, cell, outcome == TapOutcome.Rejected ? LastResult : PlanResult.OutOfBounds);
            RaiseChanged();
            return outcome;
        }

        // True if the tap was about selecting: it hit a placed piece, or it ends the editing of one.
        private bool TapSelection(GridPos? cell, out TapOutcome outcome)
        {
            PlacedPiece piece = cell.HasValue ? _plan.GetPiece(cell.Value) : null;
            if (piece != null && !System.Nullable.Equals(_selected, cell))
            {
                _selected = cell;
                Message = piece.Sort != null ? PlanFeedback.SorterSelected
                    : PlanFeedback.Name(piece.Kind) + " picked: ROTATE or REMOVE.";
                outcome = TapOutcome.Selected;
                return true;
            }

            outcome = TapOutcome.Deselected;
            if (!_selected.HasValue) return false;
            _selected = null;
            Message = PlanFeedback.Deselected;
            return true;
        }

        /// <summary>
        /// With a placed piece selected, removes that piece (itself an action that can be undone). Otherwise reverses the
        /// last action.
        /// </summary>
        public PlanResult Undo()
        {
            GridPos? chosen = _selected;
            if (UndosLeft == 0)
            {
                LastResult = PlanResult.NoUndosLeft;
                Message = PlanFeedback.Describe(LastResult);
                Acted?.Invoke(chosen.HasValue ? PlanAction.Remove : PlanAction.Undo, chosen, LastResult);
                RaiseChanged();
                return LastResult;
            }
            string removed = chosen.HasValue ? PlanFeedback.Piece(_plan.GetPiece(chosen.Value).Kind) : null;
            LastResult = chosen.HasValue ? _plan.TryRemove(chosen.Value) : _plan.TryUndo();
            if (LastResult == PlanResult.Ok)
            {
                _selected = null;
                PlanRevision++;
                if (UndoLimit.HasValue) UndosUsed++;
                Message = removed != null ? removed + " removed." : "Undid the last move.";
                if (UndosLeft.HasValue) Message += " " + UndosLeftText(UndosLeft.Value);
            }
            else
            {
                Message = PlanFeedback.Describe(LastResult);
            }
            Acted?.Invoke(chosen.HasValue ? PlanAction.Remove : PlanAction.Undo, chosen, LastResult);
            RaiseChanged();
            return LastResult;
        }

        /// <summary>Removes every placed belt and restores the inventory. Keeps the selected tool.</summary>
        public void Reset()
        {
            _selected = null;
            bool nothing = _plan.PlacedCount == 0 && !_plan.CanUndo;
            if (!nothing && UndosLeft == 0)
            {
                // on a level with few undos, starting over takes one as well
                Message = PlanFeedback.Describe(PlanResult.NoUndosLeft);
                Acted?.Invoke(PlanAction.Reset, null, PlanResult.NoUndosLeft);
                RaiseChanged();
                return;
            }
            if (nothing)
            {
                Message = "Nothing to reset.";
            }
            else
            {
                _plan.Reset();
                PlanRevision++;
                if (UndoLimit.HasValue) UndosUsed++;
                Message = "Plan reset.";
                if (UndosLeft.HasValue) Message += " " + UndosLeftText(UndosLeft.Value);
            }
            Acted?.Invoke(PlanAction.Reset, null, nothing ? PlanResult.NothingToUndo : PlanResult.Ok);
            RaiseChanged();
        }

        private void RaiseChanged()
        {
            Changed?.Invoke();
        }
    }
}
