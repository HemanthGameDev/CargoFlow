using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Adapts the corner belt tile to a corner piece of the plan. The plan's Entry and Exit sides are the authority; this
    /// only chooses how the art is turned and which way its chevrons read. Visual data only.
    ///
    /// At zero yaw the corner prefab connects West and North, and its deck UVs (chevrons) travel West to North.
    ///
    ///     Entry   Exit    Yaw   Chevrons
    ///     West    North     0   authored
    ///     North   East     90   authored
    ///     East    South   180   authored
    ///     South   West    270   authored
    ///     North   West      0   reversed
    ///     East    North    90   reversed
    ///     South   East    180   reversed
    ///     West    South   270   reversed
    ///
    /// Reversed chevrons mirror U on that one renderer; BeltPhase.ApplyToDeck does that and also lines the pattern up
    /// with the neighbouring tiles.
    /// </summary>
    public static class CornerBeltVisual
    {
        /// <summary>False, with zero outputs, unless the sides are two defined, perpendicular sides.</summary>
        public static bool TryGetPlacement(Side entry, Side exit, out float yaw, out bool reverseChevrons)
        {
            yaw = 0f;
            reverseChevrons = false;
            if (!PlacedPiece.IsValid(PieceKind.Corner, entry, exit)) return false;

            // The authored art turns clockwise on the compass (West -> North). The other turn is the same art travelled
            // backwards, with the prefab's North end serving as the entry.
            reverseChevrons = exit != entry.RotateClockwise();
            Side authoredEntry = reverseChevrons ? Side.North : Side.West;
            yaw = (((int)entry - (int)authoredEntry + 4) % 4) * 90f;
            return true;
        }
    }
}
