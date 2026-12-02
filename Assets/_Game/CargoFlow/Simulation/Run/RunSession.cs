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
        Stopped = 4
    }

    public enum StepRejection
    {
        None = 0,
        Paused = 1,
        Stopped = 2,
        AlreadyWon = 3,
        AlreadyFailed = 4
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

        /// <summary>False if the session refused to step; nothing changed.</summary>
        public bool Accepted { get; }
        public StepRejection Rejection { get; }
        /// <summary>The resolver's result for an accepted step; null if rejected.</summary>
        public TickResult Result { get; }
        /// <summary>The state the step started from.</summary>
        public BoardState Previous { get; }
        /// <summary>Parcels that changed cell this step (empty if they all waited or the step failed).</summary>
        public IReadOnlyList<ParcelMove> Moves { get; }

        internal StepReport(bool accepted, StepRejection rejection, TickResult result, BoardState previous, IReadOnlyList<ParcelMove> moves)
        {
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
    /// Won, Failed and Stopped are terminal. Stop restores the initial state. Pause and Resume only toggle Running/Paused.
    /// </summary>
    public sealed class RunSession
    {
        public RunSession(BoardState initialState)
        {
            if (initialState == null) throw new ArgumentNullException(nameof(initialState));
            InitialState = initialState;
            CurrentState = initialState;
            State = RunState.Running;
        }

        /// <summary>The state the run started from. Never changes.</summary>
        public BoardState InitialState { get; }
        public BoardState CurrentState { get; private set; }
        public RunState State { get; private set; }
        /// <summary>The most recent accepted tick result, or null before the first step and after Stop.</summary>
        public TickResult LastResult { get; private set; }
        public int Ticks => CurrentState.Tick;

        public StepReport Step()
        {
            switch (State)
            {
                case RunState.Paused: return StepReport.Rejected(StepRejection.Paused, CurrentState);
                case RunState.Stopped: return StepReport.Rejected(StepRejection.Stopped, CurrentState);
                case RunState.Won: return StepReport.Rejected(StepRejection.AlreadyWon, CurrentState);
                case RunState.Failed: return StepReport.Rejected(StepRejection.AlreadyFailed, CurrentState);
            }

            BoardState before = CurrentState;
            TickResult result = TickResolver.Resolve(before);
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
                default: // RouteError, WrongDock, DockFull: the resolver returns the unchanged tick-start state
                    State = RunState.Failed;
                    break;
            }
            return new StepReport(true, StepRejection.None, result, before, moves);
        }

        /// <summary>Running to Paused. Returns false (no change) in any other state.</summary>
        public bool Pause()
        {
            if (State != RunState.Running) return false;
            State = RunState.Paused;
            return true;
        }

        /// <summary>Paused to Running. Returns false (no change) in any other state.</summary>
        public bool Resume()
        {
            if (State != RunState.Paused) return false;
            State = RunState.Running;
            return true;
        }

        /// <summary>Ends the run from any state, restoring the initial simulation state. Returns false if already stopped.</summary>
        public bool Stop()
        {
            if (State == RunState.Stopped) return false;
            State = RunState.Stopped;
            CurrentState = InitialState;
            LastResult = null;
            return true;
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
