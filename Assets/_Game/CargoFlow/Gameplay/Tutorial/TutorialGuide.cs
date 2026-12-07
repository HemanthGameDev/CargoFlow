using System.Collections.Generic;
using System.Linq;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;

namespace CargoFlow.Gameplay.Tutorial
{
    public enum TutorialStep
    {
        /// <summary>The opening card: what the game is about, LET'S GO or SKIP.</summary>
        Welcome,
        /// <summary>Point at the belt tile until a belt is in hand.</summary>
        PickBelt,
        /// <summary>Point at the next empty cell of the route.</summary>
        LayBelts,
        /// <summary>The route is complete: point at RUN.</summary>
        PressRun,
        /// <summary>The belts are running: just watch.</summary>
        Watch,
        /// <summary>The run ended without the delivery: go back and fill the gap.</summary>
        TryAgain,
        /// <summary>Delivered. The walkthrough is over.</summary>
        Done
    }

    /// <summary>
    /// The first-level walkthrough as a small state machine that only reads the plan and the run. Each step waits for the
    /// player to really do the thing (doc 08 §8): it never acts for them, never blocks Undo or Reset, and if the player
    /// does something else it simply points at whatever is needed now, so it cannot get stuck.
    /// </summary>
    public sealed class TutorialGuide
    {
        private readonly PlanSession _session;
        private readonly GridPos[] _route;
        private bool _started;

        public TutorialGuide(PlanSession session)
        {
            _session = session;
            _route = RouteOf(session.Plan.Setup);
        }

        public TutorialStep Step { get; private set; } = TutorialStep.Welcome;

        /// <summary>The cell to tap next while laying belts, else null.</summary>
        public GridPos? TargetCell { get; private set; }

        /// <summary>Route cells still empty.</summary>
        public int CellsLeft => _route.Count(c => _session.Plan.GetPiece(c) == null);

        public int RouteLength => _route.Length;

        /// <summary>The cells to build on, nearest the source first: the order the hand points at them.</summary>
        public static GridPos[] RouteOf(PlanSetup setup)
        {
            GridPos from = setup.Sources.Count > 0 ? setup.Sources[0].Position : new GridPos(0, 0);
            var cells = new List<GridPos>();
            for (int x = 0; x < setup.Width; x++)
                for (int y = 0; y < setup.Height; y++)
                    if (setup.IsBuildable(new GridPos(x, y))) cells.Add(new GridPos(x, y));
            return cells
                .OrderBy(c => System.Math.Abs(c.X - from.X) + System.Math.Abs(c.Y - from.Y))
                .ThenBy(c => c.X).ThenBy(c => c.Y)
                .ToArray();
        }

        /// <summary>LET'S GO on the opening card.</summary>
        public void Begin()
        {
            _started = true;
        }

        /// <summary>Works out what to point at now. Call whenever the plan or the run may have changed.</summary>
        public TutorialStep Evaluate(PlayMode mode, RunState runState, bool resultVisible)
        {
            TargetCell = null;
            if (Step == TutorialStep.Done) return Step;
            if (!_started) return Step = TutorialStep.Welcome;

            if (mode == PlayMode.Run)
            {
                if (resultVisible && runState == RunState.Won) return Step = TutorialStep.Done;
                if (resultVisible) return Step = TutorialStep.TryAgain;
                return Step = TutorialStep.Watch;
            }

            GridPos? next = null;
            foreach (GridPos cell in _route)
            {
                if (_session.Plan.GetPiece(cell) != null) continue;
                next = cell;
                break;
            }
            if (!next.HasValue) return Step = TutorialStep.PressRun;
            if (_session.SelectedTool != PlanTool.Straight || _session.Plan.GetRemaining(PieceKind.Straight) <= 0)
                return Step = TutorialStep.PickBelt;
            TargetCell = next;
            return Step = TutorialStep.LayBelts;
        }

        /// <summary>The short line shown for a step.</summary>
        public string Caption(TutorialStep step)
        {
            switch (step)
            {
                case TutorialStep.PickBelt: return "Pick up a belt";
                case TutorialStep.LayBelts:
                    int left = CellsLeft;
                    return left == RouteLength ? "Tap the glowing spot to lay it"
                        : left == 1 ? "One more - close the gap!" : "Nice! Keep going - " + left + " to go";
                case TutorialStep.PressRun: return "The path is ready. Press RUN!";
                case TutorialStep.Watch: return "Watch it roll...";
                case TutorialStep.TryAgain: return "Not quite! Fill every glowing spot, then RUN again";
                case TutorialStep.Done: return "Delivered! Plan the belts, then RUN. That's Cargo Flow.";
                default: return string.Empty;
            }
        }

        /// <summary>The steps counted on the caption's progress dots (pick, lay, run, watch).</summary>
        public static int DotIndex(TutorialStep step)
        {
            switch (step)
            {
                case TutorialStep.PickBelt: return 0;
                case TutorialStep.LayBelts: return 1;
                case TutorialStep.PressRun: return 2;
                case TutorialStep.Watch:
                case TutorialStep.TryAgain: return 3;
                case TutorialStep.Done: return 4;
                default: return -1;
            }
        }

        /// <summary>The pieces a level offers that the player has not had a card for yet, in journey order.</summary>
        public static List<PieceKind> NewPieces(PlanSetup setup, System.Func<PieceKind, bool> seen)
        {
            var list = new List<PieceKind>();
            foreach (PieceKind kind in TutorialProgress.Introduced)
                if (Count(setup, kind) > 0 && !seen(kind)) list.Add(kind);
            return list;
        }

        private static int Count(PlanSetup setup, PieceKind kind)
        {
            switch (kind)
            {
                case PieceKind.Corner: return setup.CornerCount;
                case PieceKind.TJunction: return setup.TJunctionCount;
                case PieceKind.CrossJunction: return setup.CrossJunctionCount;
                case PieceKind.Diverter: return setup.DiverterCount;
                case PieceKind.Merger: return setup.MergerCount;
                default: return setup.StraightCount;
            }
        }

        /// <summary>One line on what a new piece does, for its card.</summary>
        /// <summary>The words on the sorting card.</summary>
        public const string SortingTip = "Place your diverter, tap it, then tap TYPE A or TYPE B to choose which way each type goes.";

        /// <summary>True when this level's diverters sort by package type (it has types to sort and a diverter to sort them).</summary>
        public static bool Sorts(PlanSetup setup)
        {
            return setup != null && setup.DiverterCount > 0 && setup.PackageTypes != null && setup.PackageTypes.Count > 0;
        }

        public static string PieceTip(PieceKind kind)
        {
            switch (kind)
            {
                case PieceKind.Corner: return "Bends the belt. Tap ROTATE to turn it before you lay it.";
                case PieceKind.TJunction: return "One way in, two ways out. When a parcel arrives, you choose LEFT or RIGHT.";
                case PieceKind.CrossJunction: return "One way in, three ways out: LEFT, AHEAD or RIGHT - your call as it arrives.";
                case PieceKind.Diverter: return "A splitter with a blade. Flip it LEFT or RIGHT and the parcels follow.";
                case PieceKind.Merger: return "Two belts join into one. Parcels take turns at the gate.";
                default: return "A plain belt: carries parcels straight on.";
            }
        }
    }
}
