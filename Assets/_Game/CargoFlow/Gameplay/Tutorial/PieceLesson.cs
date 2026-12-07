using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;

namespace CargoFlow.Gameplay.Tutorial
{
    /// <summary>Where a level's new piece goes in its intended solution, and the sorting rule it needs, if any.</summary>
    public readonly struct LessonHint
    {
        public LessonHint(PieceKind kind, GridPos cell, Side entry, Side exit, string sortType = null, SortTurn sortTo = SortTurn.Left)
        {
            Kind = kind;
            Cell = cell;
            Entry = entry;
            Exit = exit;
            SortType = sortType;
            SortTo = sortTo;
        }

        public PieceKind Kind { get; }
        public GridPos Cell { get; }
        public Side Entry { get; }
        public Side Exit { get; }
        /// <summary>The package type whose way must be changed on the new piece (a sorting diverter), or null.</summary>
        public string SortType { get; }
        public SortTurn SortTo { get; }
    }

    public enum LessonStage
    {
        /// <summary>Point at the new piece's tool.</summary>
        PickPiece,
        /// <summary>The piece in hand faces the wrong way: point at ROTATE.</summary>
        TurnPiece,
        /// <summary>Point at the spot where it goes.</summary>
        PlacePiece,
        /// <summary>A sorting piece is down: point at it, so its rule can be changed.</summary>
        SelectSorter,
        /// <summary>The sorting piece is selected: point at the type whose way must change.</summary>
        SetSort,
        /// <summary>The new piece is in place: lay the rest without a hand.</summary>
        FinishRoute,
        /// <summary>Every piece is down: point at RUN.</summary>
        PressRun,
        Watch,
        TryAgain,
        Done
    }

    /// <summary>
    /// The hand-guided lesson of a level that brings in a new piece (the first chapter): pick it, turn it, put it on
    /// its spot, set its rule if it sorts, then finish the route and RUN. Like <see cref="TutorialGuide"/> it only reads
    /// the plan and the run, never acts, and if the player goes their own way it stops pointing rather than getting stuck.
    /// </summary>
    public sealed class PieceLesson
    {
        private readonly PlanSession _session;
        private readonly System.Func<bool> _routeReady;
        private bool _allPlaced;

        /// <param name="routeReady">
        /// Says whether the plan would deliver every parcel (<see cref="RouteProbe"/>). When given, the lesson points at RUN
        /// only then, never merely because the tray is empty. Without it, an empty tray counts as ready.
        /// </param>
        public PieceLesson(PlanSession session, LessonHint hint, System.Func<bool> routeReady = null)
        {
            _session = session;
            Hint = hint;
            _routeReady = routeReady;
        }

        // RUN is pointed at only when the route is properly finished.
        private LessonStage RouteStage(BuildPlan plan)
        {
            _allPlaced = PiecesLeft(plan) == 0;
            bool ready = _routeReady != null ? _routeReady() : _allPlaced;
            return ready ? LessonStage.PressRun : LessonStage.FinishRoute;
        }

        public LessonHint Hint { get; }
        public LessonStage Stage { get; private set; } = LessonStage.PickPiece;

        public static PlanTool ToolOf(PieceKind kind)
        {
            switch (kind)
            {
                case PieceKind.Corner: return PlanTool.Corner;
                case PieceKind.TJunction: return PlanTool.TJunction;
                case PieceKind.CrossJunction: return PlanTool.CrossJunction;
                case PieceKind.Diverter: return PlanTool.Diverter;
                case PieceKind.Merger: return PlanTool.Merger;
                default: return PlanTool.Straight;
            }
        }

        /// <summary>The HUD button for the new piece's tool.</summary>
        public static string ToolButton(PieceKind kind)
        {
            switch (kind)
            {
                case PieceKind.Corner: return "CornerButton";
                case PieceKind.TJunction: return "JunctionButton";
                case PieceKind.CrossJunction: return "CrossButton";
                case PieceKind.Diverter: return "DiverterButton";
                case PieceKind.Merger: return "MergerButton";
                default: return "StraightButton";
            }
        }

        /// <summary>Works out what to point at now. Call whenever the plan or the run may have changed.</summary>
        public LessonStage Evaluate(PlayMode mode, RunState runState, bool resultVisible)
        {
            if (Stage == LessonStage.Done) return Stage;
            if (mode == PlayMode.Run)
            {
                if (resultVisible && runState == RunState.Won) return Stage = LessonStage.Done;
                return Stage = resultVisible ? LessonStage.TryAgain : LessonStage.Watch;
            }

            BuildPlan plan = _session.Plan;
            PlacedPiece onSpot = plan.GetPiece(Hint.Cell);
            if (onSpot != null && onSpot.Kind == Hint.Kind)
            {
                if (Hint.SortType != null && onSpot.Sort != null && onSpot.Sort.TurnFor(Hint.SortType) != Hint.SortTo)
                    return Stage = _session.SelectedPiece == Hint.Cell ? LessonStage.SetSort : LessonStage.SelectSorter;
                return Stage = RouteStage(plan);
            }

            // the piece went somewhere else, or the spot is taken: the player is finding their own way
            if (plan.GetRemaining(Hint.Kind) <= 0 || onSpot != null)
                return Stage = RouteStage(plan);

            PlanTool tool = ToolOf(Hint.Kind);
            if (_session.SelectedTool != tool) return Stage = LessonStage.PickPiece;
            _session.GetOrientation(tool, out Side entry, out Side exit);
            if (entry != Hint.Entry || exit != Hint.Exit) return Stage = LessonStage.TurnPiece;
            return Stage = LessonStage.PlacePiece;
        }

        private static int PiecesLeft(BuildPlan plan)
        {
            int left = 0;
            foreach (PieceKind kind in new[] { PieceKind.Straight, PieceKind.Corner, PieceKind.TJunction, PieceKind.CrossJunction,
                         PieceKind.Diverter, PieceKind.Merger })
                left += plan.GetRemaining(kind);
            return left;
        }

        /// <summary>The cell the hand points at, or null.</summary>
        public GridPos? TargetCell =>
            Stage == LessonStage.PlacePiece || Stage == LessonStage.SelectSorter ? Hint.Cell : (GridPos?)null;

        /// <summary>The HUD button the hand points at (a path under the HUD), or null.</summary>
        public string TargetButton
        {
            get
            {
                switch (Stage)
                {
                    case LessonStage.PickPiece: return "SafeArea/Tray/PlanRow/" + ToolButton(Hint.Kind);
                    case LessonStage.TurnPiece: return "SafeArea/Tray/PlanRow/RotateButton";
                    case LessonStage.SetSort: return "SafeArea/Tray/PlanRow/SortRow/Sort_" + Hint.SortType;
                    case LessonStage.PressRun: return "SafeArea/Tray/PlanRow/RunButton";
                    default: return null;
                }
            }
        }

        public string Caption(LessonStage stage)
        {
            string name = PlanHud.ToolName(Hint.Kind);
            switch (stage)
            {
                case LessonStage.PickPiece: return "New piece: the " + name + "! Pick it up";
                case LessonStage.TurnPiece: return "Tap ROTATE until it faces the right way";
                case LessonStage.PlacePiece: return "Lay your " + name + " on the glowing spot";
                case LessonStage.SelectSorter: return "Tap your " + name + " to set where each type goes";
                case LessonStage.SetSort: return "Send type " + Hint.SortType + " " + (Hint.SortTo == SortTurn.Right ? "RIGHT" : "LEFT");
                case LessonStage.FinishRoute: return _allPlaced ? "Almost! Check where each belt points" : "Great! Now finish the route";
                case LessonStage.PressRun: return "All set. Press RUN!";
                case LessonStage.Watch: return "Watch it go...";
                case LessonStage.TryAgain: return "Not quite! Tap EDIT ROUTE and try again";
                case LessonStage.Done: return "You've got the " + name + "!";
                default: return string.Empty;
            }
        }

        /// <summary>Progress dots: pick, place, run, watch.</summary>
        public static int DotIndex(LessonStage stage)
        {
            switch (stage)
            {
                case LessonStage.PickPiece:
                case LessonStage.TurnPiece: return 0;
                case LessonStage.PlacePiece:
                case LessonStage.SelectSorter:
                case LessonStage.SetSort:
                case LessonStage.FinishRoute: return 1;
                case LessonStage.PressRun: return 2;
                case LessonStage.Watch:
                case LessonStage.TryAgain: return 3;
                default: return 4;
            }
        }
    }
}
