namespace CargoFlow.Simulation
{
    public enum OutcomeKind
    {
        /// <summary>The tick completed and parcels remain undelivered. Waiting is normal.</summary>
        Running = 0,
        /// <summary>Every parcel has been delivered to its matching dock.</summary>
        Won = 1,
        /// <summary>A parcel has no valid continuation. The returned state is the unchanged tick-start state.</summary>
        RouteError = 2,
        /// <summary>A parcel entered a dock that is not for it: another destination, or a package type the dock does not take
        /// (TickResult.Rejection says which). The returned state is the unchanged tick-start state.</summary>
        WrongDock = 3,
        /// <summary>A parcel with the matching destination reached a dock that already holds a delivered parcel (one parcel per dock). The returned state is the unchanged tick-start state.</summary>
        DockFull = 4,
        /// <summary>No parcel moved, none was released and none was delivered, and parcels remain: nothing can ever move
        /// again. ParcelId/Cell name the first waiting parcel, Target the cell it is waiting for. The returned state is the
        /// unchanged tick-start state.</summary>
        Deadlock = 5,
        /// <summary>The whole board (parcels, queues, merger turns and junction settings) came back to a state it was in
        /// earlier in the run, so it would repeat forever. ParcelId/Cell name the first parcel still on the board. The
        /// returned state is the unchanged tick-start state.</summary>
        Cycle = 6
    }

    /// <summary>
    /// Result of one tick. For failures, ParcelId, Cell (the parcel's cell) and Target (the cell it tried to enter,
    /// null if the parcel's own cell has no exit) identify the cause.
    /// </summary>
    public sealed class TickResult
    {
        public BoardState State { get; }
        public OutcomeKind Outcome { get; }
        public string ParcelId { get; }
        public GridPos? Cell { get; }
        public GridPos? Target { get; }

        /// <summary>For a failure at a dock, why the dock did not take the parcel; None for every other result.</summary>
        public DockRejection Rejection { get; }

        public TickResult(BoardState state, OutcomeKind outcome, string parcelId = null, GridPos? cell = null, GridPos? target = null,
            DockRejection rejection = DockRejection.None)
        {
            Rejection = rejection;
            State = state;
            Outcome = outcome;
            ParcelId = parcelId;
            Cell = cell;
            Target = target;
        }
    }
}
