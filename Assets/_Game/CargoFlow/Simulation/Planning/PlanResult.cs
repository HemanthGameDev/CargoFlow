namespace CargoFlow.Simulation.Planning
{
    /// <summary>Outcome of a planning action. Anything other than Ok leaves the plan, inventory and undo history unchanged.</summary>
    public enum PlanResult
    {
        Ok = 0,
        /// <summary>The cell is outside the board.</summary>
        OutOfBounds = 1,
        /// <summary>The cell holds a wall, source, dock or fixed belt.</summary>
        Blocked = 2,
        /// <summary>The cell is free but the level does not allow building there.</summary>
        NotBuildable = 3,
        /// <summary>A player-placed piece is already on the cell.</summary>
        Occupied = 4,
        /// <summary>No pieces of the requested kind remain.</summary>
        NoInventory = 5,
        /// <summary>The kind or entry/exit sides do not describe a valid Straight or Corner piece.</summary>
        InvalidOrientation = 6,
        /// <summary>There is no player-placed piece on the cell.</summary>
        NoPiece = 7,
        /// <summary>The undo history is empty.</summary>
        NothingToUndo = 8,
        /// <summary>On a level that checks connections: one of the piece's ports, or a neighbour's, would not join.</summary>
        BadConnection = 9,
        /// <summary>The piece is not a diverter that sorts packages, or the level has no such package type.</summary>
        NotSortable = 10,
        /// <summary>The level allows only a few undos and they are used up for this plan.</summary>
        NoUndosLeft = 11
    }
}
