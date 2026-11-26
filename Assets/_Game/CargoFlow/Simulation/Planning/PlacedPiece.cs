namespace CargoFlow.Simulation.Planning
{
    /// <summary>Immutable description of a player-placed belt: kind plus entry and exit sides.</summary>
    public sealed class PlacedPiece
    {
        public PieceKind Kind { get; }
        public Side Entry { get; }
        public Side Exit { get; }

        /// <summary>Callers must have checked <see cref="IsValid"/>.</summary>
        internal PlacedPiece(PieceKind kind, Side entry, Side exit)
        {
            Kind = kind;
            Entry = entry;
            Exit = exit;
        }

        /// <summary>Straight: exit opposite entry. Corner: exit adjacent to entry. All enum values must be defined.</summary>
        public static bool IsValid(PieceKind kind, Side entry, Side exit)
        {
            if ((int)entry < 0 || (int)entry > 3 || (int)exit < 0 || (int)exit > 3) return false;
            switch (kind)
            {
                case PieceKind.Straight: return exit == entry.Opposite();
                case PieceKind.Corner: return exit.IsAdjacentTo(entry);
                default: return false;
            }
        }

        /// <summary>This piece turned 90 degrees clockwise. Both sides rotate together, so validity is preserved.</summary>
        public PlacedPiece RotatedClockwise()
        {
            return new PlacedPiece(Kind, Entry.RotateClockwise(), Exit.RotateClockwise());
        }

        public BeltCell ToBeltCell(GridPos position)
        {
            return new BeltCell(position, Kind, Entry, Exit);
        }
    }

    public static class SideRotationExtensions
    {
        /// <summary>North -> East -> South -> West -> North.</summary>
        public static Side RotateClockwise(this Side side)
        {
            return (Side)(((int)side + 1) & 3);
        }
    }
}
