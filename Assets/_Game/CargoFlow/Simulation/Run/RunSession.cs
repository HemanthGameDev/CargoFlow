using System;
using System.Collections.Generic;

namespace CargoFlow.Simulation.Run
{
    public enum RunState
    {
        /// <summary>Steps are accepted.</summary>
        Running = 0,
        /// <summary>Steps are rejected until Resume.</summary>
        Paused = 1,
        /// <summary>Every parcel was delivered. Terminal: no further steps.</summary>
        Won = 2,
        /// <summary>A tick reported RouteError, WrongDock or DockFull. Terminal: no further steps.</summary>
        Failed = 3,
        /// <summary>The run was stopped and the initial state restored. Terminal: no further steps.</summary>
        Stopped = 4,
        /// <summary>A parcel waits on a junction whose branches cannot be told apart, until ChooseBranch.</summary>
        AwaitingChoice = 5
    }

    public enum StepRejection
    {
        None = 0,
        Paused = 1,
        Stopped = 2,
        AlreadyWon = 3,
        AlreadyFailed = 4,
        AwaitingChoice = 5
    }

    /// <summary>One parcel's logical move during an accepted tick. Views interpolate between From and To; they never write state.</summary>
    public readonly struct ParcelMove
    {
        public readonly string ParcelId;
        public readonly GridPos From;
        public readonly GridPos To;
        public readonly bool Delivered;

        public ParcelMove(string parcelId, GridPos from, GridPos to, bool delivered)
        {
            ParcelId = parcelId;
            From = from;
            To = to;
            Delivered = delivered;
        }
    }

    /// <summary>What happened when a step was requested.</summary>
    public sealed class StepReport
    {
        private static readonly IReadOnlyList<ParcelMove> NoMoves = Array.AsReadOnly(new ParcelMove[0]);
        private static readonly IReadOnlyList<string> NoReleases = Array.AsReadOnly(new string[0]);

        /// <summary>False if the session refused to step; nothing changed.</summary>
        public bool Accepted { get; }
        public StepRejection Rejection { get; }
        /// <summary>The resolver's result for an accepted step; null if rejected.</summary>
        public TickResult Result { get; }
        /// <summary>The state the step started from.</summary>
        public BoardState Previous { get; }
        /// <summary>Parcels that changed cell this step (empty if they all waited or the step failed).</summary>
        public IReadOnlyList<ParcelMove> Moves { get; }
        /// <summary>The IDs of the parcels released from a source queue onto the board this step, in ordinal ID order.</summary>
        public IReadOnlyList<string> Released { get; }

        internal StepReport(bool accepted, StepRejection rejection, TickResult result, BoardState previous, IReadOnlyList<ParcelMove> moves,
            IReadOnlyList<string> released = null)
        {
            Released = released ?? NoReleases;
            Accepted = accepted;
            Rejection = rejection;
            Result = result;
            Previous = previous;
            Moves = moves ?? NoMoves;
        }

        internal static StepReport Rejected(StepRejection rejection, BoardState current)
        {
            return new StepReport(false, rejection, null, current, null);
        }
    }

    /// <summary>
    /// One run of the deterministic simulation from an initial BoardState. Calls TickResolver exactly once per accepted
    /// Step; time, animation and input are the caller's concern. Pure C#: it knows nothing about BuildPlan (the caller
    /// converts the plan to a BoardLayout and builds the initial state) so a run can never modify the plan.
    ///
    /// A passive junction is given its exit here, in this run's own state, as a parcel comes up to it (BranchResolver).
    /// Where that cannot be done without picking arbitrarily, the parcel moves onto the junction and the run waits for
    /// ChooseBranch. The choice lasts for the run; Stop forgets it.
    ///
    /// A diverter with a sorting rule is never chosen once for the run: before every tick its blade is pointed the way
    /// the rule sends the parcel standing on it or, if it is empty, the parcel about to enter it. TickResolver routes by
    /// the rule itself, so the blade is the visible record of that decision, not its cause.
    ///
    /// Won, Failed and Stopped are terminal. Stop restores the initial state. Pause and Resume only suspend a run that is
    /// Running or AwaitingChoice.
    /// </summary>
    public sealed class RunSession
    {
        public RunSession(BoardState initialState)
        {
            if (initialState == null) throw new ArgumentNullException(nameof(initialState));
            InitialState = initialState;
            CurrentState = initialState;
            State = RunState.Running;
            _seen.Add(StateHasher.CycleKey(initialState));
        }

        // Every board this run has been in, to recognise one that comes back (a cycle).
        private readonly HashSet<ulong> _seen = new HashSet<ulong>();

        /// <summary>The state the run started from. Never changes.</summary>
        public BoardState InitialState { get; }
        public BoardState CurrentState { get; private set; }
        public RunState State { get; private set; }
        /// <summary>The junction being waited at, also while that wait is paused; otherwise null.</summary>
        public BranchChoice PendingChoice { get; private set; }
        /// <summary>The most recent accepted tick result, or null before the first step and after Stop.</summary>
        public TickResult LastResult { get; private set; }
        public int Ticks => CurrentState.Tick;

        /// <summary>What has become of every parcel so far: after a Won or Failed run, the run's full record. Built on
        /// demand from CurrentState and LastResult; it never changes the run.</summary>
        public DeliveryLedger Ledger => DeliveryLedger.Of(CurrentState, LastResult);

        public StepReport Step()
        {
            switch (State)
            {
                case RunState.Paused: return StepReport.Rejected(StepRejection.Paused, CurrentState);
                case RunState.Stopped: return StepReport.Rejected(StepRejection.Stopped, CurrentState);
                case RunState.Won: return StepReport.Rejected(StepRejection.AlreadyWon, CurrentState);
                case RunState.Failed: return StepReport.Rejected(StepRejection.AlreadyFailed, CurrentState);
                case RunState.AwaitingChoice: return StepReport.Rejected(StepRejection.AwaitingChoice, CurrentState);
            }

            if (!ChooseBranches())
            {
                State = RunState.AwaitingChoice;
                return StepReport.Rejected(StepRejection.AwaitingChoice, CurrentState);
            }
            BoardState before = CurrentState;
            TickResult result = NoProgressCheck(before, TickResolver.Resolve(before));
            LastResult = result;
            CurrentState = result.State;

            IReadOnlyList<ParcelMove> moves = null;
            switch (result.Outcome)
            {
                case OutcomeKind.Running:
                    moves = ComputeMoves(before, result.State);
                    break;
                case OutcomeKind.Won:
                    State = RunState.Won;
                    moves = ComputeMoves(before, result.State);
                    break;
                default: // RouteError, WrongDock, DockFull, Deadlock, Cycle: the unchanged tick-start state
                    State = RunState.Failed;
                    break;
            }
            return new StepReport(true, StepRejection.None, result, before, moves, result.Outcome == OutcomeKind.Running || result.Outcome == OutcomeKind.Won ? ComputeReleases(before, result.State) : null);
        }

        // A tick that changed nothing can never be followed by one that does: deadlock. A tick that brought the board back
        // to a state it has been in before will repeat for ever: cycle. Both stop the run with the tick-start state.
        private TickResult NoProgressCheck(BoardState before, TickResult result)
        {
            if (result.Outcome != OutcomeKind.Running) return result;
            ulong after = StateHasher.CycleKey(result.State);
            bool stuck = after == StateHasher.CycleKey(before);
            if (!stuck && _seen.Add(after)) return result;

            ParcelState blamed = null;
            foreach (ParcelState p in before.Parcels)
                if (!p.Delivered && !p.Queued && (blamed == null || string.CompareOrdinal(p.Id, blamed.Id) < 0)) blamed = p;
            if (blamed == null) return result; // nothing on the board: cannot happen while parcels remain
            return new TickResult(before, stuck ? OutcomeKind.Deadlock : OutcomeKind.Cycle, blamed.Id, blamed.Position,
                stuck ? Ahead(before.Layout, blamed) : (GridPos?)null);
        }

        // The cell a parcel is heading for, if its cell sends it anywhere.
        private static GridPos? Ahead(BoardLayout layout, ParcelState parcel)
        {
            Side? exit = TickResolver.ExitSide(layout, parcel.Position, parcel);
            return exit.HasValue ? parcel.Position.Step(exit.Value) : (GridPos?)null;
        }

        /// <summary>
        /// Sends the waiting parcel out of one side of its junction and lets the run go on. Returns false (no change)
        /// unless the run is AwaitingChoice and the side is one of those being asked about.
        /// </summary>
        public bool ChooseBranch(Side side)
        {
            if (State != RunState.AwaitingChoice || !PendingChoice.Offers(side)) return false;
            CurrentState = BranchResolver.WithExit(CurrentState, PendingChoice.Junction, side);
            PendingChoice = null;
            State = RunState.Running;
            return true;
        }

        // Fixes the exit of every unchosen junction a parcel is on or about to enter, and points every sorting diverter for
        // the parcel on it or about to enter it. False if a parcel is on an unchosen junction and only the player can say
        // which way. An ambiguous junction that is only being approached is left alone, so the parcel moves onto it first.
        private bool ChooseBranches()
        {
            var onBoard = new HashSet<GridPos>();
            foreach (ParcelState parcel in CurrentState.Parcels)
                if (!parcel.Delivered && !parcel.Queued) onBoard.Add(parcel.Position);

            foreach (ParcelState parcel in CurrentState.Parcels)
            {
                if (parcel.Delivered || parcel.Queued) continue;
                BoardLayout layout = CurrentState.Layout;
                BeltCell here = layout.GetBelt(parcel.Position);
                if (here != null && here.Sorts)
                {
                    Side? sorted = here.SortedExit(parcel.PackageTypeId);
                    if (!sorted.HasValue) continue; // the rule does not cover it: the tick ends the run here
                    PointDiverter(parcel.Position, here, sorted.Value);
                    ApproachFrom(parcel, sorted.Value, onBoard);
                    continue;
                }
                if (here != null && !here.HasExit)
                {
                    BranchChoice choice = BranchResolver.Decide(CurrentState, parcel.Position);
                    if (choice.Outcome == BranchOutcome.Ambiguous)
                    {
                        PendingChoice = choice;
                        return false;
                    }
                    CurrentState = choice.State;
                    continue;
                }
                SourceConfig source = layout.GetSource(parcel.Position);
                if (here == null && source == null) continue;
                ApproachFrom(parcel, here != null ? here.Exit : source.Output, onBoard);
            }
            return true;
        }

        // Readies the piece a parcel leaving its cell by this side is about to enter: an unchosen junction is decided if it
        // can be, an empty sorting diverter is pointed for this parcel.
        private void ApproachFrom(ParcelState parcel, Side leaving, HashSet<GridPos> onBoard)
        {
            GridPos next = parcel.Position.Step(leaving);
            BeltCell ahead = CurrentState.Layout.GetBelt(next);
            if (ahead == null || !ahead.Accepts(leaving.Opposite())) return;
            if (ahead.Sorts)
            {
                Side? sorted = ahead.SortedExit(parcel.PackageTypeId);
                if (sorted.HasValue && !onBoard.Contains(next)) PointDiverter(next, ahead, sorted.Value);
                return;
            }
            if (!ahead.HasExit) CurrentState = BranchResolver.Decide(CurrentState, next).State; // unchanged if undecidable
        }

        private void PointDiverter(GridPos cell, BeltCell diverter, Side exit)
        {
            if (diverter.HasExit && diverter.Exit == exit) return;
            CurrentState = BranchResolver.WithBelt(CurrentState, cell, diverter.Pointing(exit));
        }

        /// <summary>Running or AwaitingChoice to Paused. Returns false (no change) in any other state.</summary>
        public bool Pause()
        {
            if (State != RunState.Running && State != RunState.AwaitingChoice) return false;
            State = RunState.Paused;
            return true;
        }

        /// <summary>Paused to what was paused. Returns false (no change) in any other state.</summary>
        public bool Resume()
        {
            if (State != RunState.Paused) return false;
            State = PendingChoice != null ? RunState.AwaitingChoice : RunState.Running;
            return true;
        }

        /// <summary>Ends the run from any state, restoring the initial simulation state. Returns false if already stopped.</summary>
        public bool Stop()
        {
            if (State == RunState.Stopped) return false;
            State = RunState.Stopped;
            CurrentState = InitialState;
            LastResult = null;
            PendingChoice = null;
            return true;
        }

        private static IReadOnlyList<string> ComputeReleases(BoardState before, BoardState after)
        {
            List<string> released = null;
            for (int i = 0; i < before.Parcels.Count; i++)
            {
                if (!before.Parcels[i].Queued || after.Parcels[i].Queued) continue;
                if (released == null) released = new List<string>();
                released.Add(before.Parcels[i].Id);
            }
            return released == null ? null : released.AsReadOnly();
        }

        private static IReadOnlyList<ParcelMove> ComputeMoves(BoardState before, BoardState after)
        {
            // Both states hold the same parcels in the same ordinal-ID order.
            List<ParcelMove> moves = null;
            for (int i = 0; i < before.Parcels.Count; i++)
            {
                ParcelState a = before.Parcels[i];
                ParcelState b = after.Parcels[i];
                if (a.Position == b.Position) continue;
                if (moves == null) moves = new List<ParcelMove>();
                moves.Add(new ParcelMove(a.Id, a.Position, b.Position, b.Delivered));
            }
            return moves == null ? null : moves.AsReadOnly();
        }
    }
}
