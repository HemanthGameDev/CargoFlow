using System;

namespace CargoFlow.Simulation.Planning
{
    public enum PlanTool
    {
        None = 0,
        Straight = 1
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
        Rejected = 3
    }

    /// <summary>
    /// Player-facing planning state on top of a <see cref="BuildPlan"/>: the selected tool, taps, undo, reset and a
    /// one-line status message. Pure C#, no Unity types, so views and HUDs stay thin and this logic stays testable.
    ///
    /// <see cref="Changed"/> fires after every user action, including rejected ones (the message changes).
    /// <see cref="PlanRevision"/> increases only when the BuildPlan itself changed, so views can skip needless rebuilds.
    /// </summary>
    public sealed class PlanSession
    {
        /// <summary>Orientation given to a tapped Straight belt: parcels enter from the West and leave East (Level 01 layout).</summary>
        public const Side StraightEntry = Side.West;
        public const Side StraightExit = Side.East;

        private readonly BuildPlan _plan;
        private PlanTool _tool;

        public event Action Changed;

        public PlanSession(BuildPlan plan)
        {
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            Message = PlanFeedback.Intro;
        }

        public BuildPlan Plan => _plan;
        public PlanTool SelectedTool => _tool;
        public int PlanRevision { get; private set; }
        public string Message { get; private set; }
        public PlanResult LastResult { get; private set; }

        public void SelectTool(PlanTool tool)
        {
            _tool = tool;
            Message = tool == PlanTool.Straight ? "Straight belt selected. Tap a highlighted cell." : "Tool deselected.";
            RaiseChanged();
        }

        /// <summary>Selects the tool, or deselects it if it is already selected.</summary>
        public void ToggleTool(PlanTool tool)
        {
            SelectTool(_tool == tool ? PlanTool.None : tool);
        }

        /// <summary>Handles a tap. Pass null when the tap was not on a board cell.</summary>
        public TapOutcome Tap(GridPos? cell)
        {
            TapOutcome outcome;
            if (!cell.HasValue)
            {
                outcome = TapOutcome.OffBoard;
                Message = "Tap a cell on the board.";
            }
            else if (_tool == PlanTool.None)
            {
                outcome = TapOutcome.NoToolSelected;
                Message = "Select the Straight belt first.";
            }
            else
            {
                LastResult = _plan.TryPlace(cell.Value, PieceKind.Straight, StraightEntry, StraightExit);
                if (LastResult == PlanResult.Ok)
                {
                    PlanRevision++;
                    outcome = TapOutcome.Placed;
                    Message = "Straight belt placed. " + _plan.GetRemaining(PieceKind.Straight) + " left.";
                }
                else
                {
                    outcome = TapOutcome.Rejected;
                    Message = PlanFeedback.Describe(LastResult);
                }
            }

            RaiseChanged();
            return outcome;
        }

        public PlanResult Undo()
        {
            LastResult = _plan.TryUndo();
            if (LastResult == PlanResult.Ok)
            {
                PlanRevision++;
                Message = "Undid the last move.";
            }
            else
            {
                Message = PlanFeedback.Describe(LastResult);
            }
            RaiseChanged();
            return LastResult;
        }

        /// <summary>Removes every placed belt and restores the inventory. Keeps the selected tool.</summary>
        public void Reset()
        {
            if (_plan.PlacedCount == 0 && !_plan.CanUndo)
            {
                Message = "Nothing to reset.";
            }
            else
            {
                _plan.Reset();
                PlanRevision++;
                Message = "Plan reset.";
            }
            RaiseChanged();
        }

        private void RaiseChanged()
        {
            Changed?.Invoke();
        }
    }
}
