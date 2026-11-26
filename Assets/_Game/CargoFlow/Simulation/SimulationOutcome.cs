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
        /// <summary>A parcel entered a dock whose destination does not match. The returned state is the unchanged tick-start state.</summary>
        WrongDock = 3,
        /// <summary>A parcel with the matching destination reached a dock that already holds a delivered parcel (one parcel per dock). The returned state is the unchanged tick-start state.</summary>
        DockFull = 4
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

        public TickResult(BoardState state, OutcomeKind outcome, string parcelId = null, GridPos? cell = null, GridPos? target = null)
        {
            State = state;
            Outcome = outcome;
            ParcelId = parcelId;
            Cell = cell;
            Target = target;
        }
    }
}
