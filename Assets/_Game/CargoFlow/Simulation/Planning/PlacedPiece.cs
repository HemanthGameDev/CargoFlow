namespace CargoFlow.Simulation.Planning
{
    /// <summary>Immutable description of a player-placed belt: kind plus entry and exit sides, and a diverter's sorting rule.</summary>
    public sealed class PlacedPiece
    {
        public PieceKind Kind { get; }
        public Side Entry { get; }
        public Side Exit { get; }
        /// <summary>A diverter's sorting rule, or null. Its turns are relative to the entry, so rotating keeps it.</summary>
        public SortRule Sort { get; }

        /// <summary>Callers must have checked <see cref="IsValid"/>.</summary>
        internal PlacedPiece(PieceKind kind, Side entry, Side exit, SortRule sort = null)
        {
            Kind = kind;
            Entry = entry;
            Exit = exit;
            Sort = kind == PieceKind.Diverter ? sort : null;
        }

        /// <summary>The same piece with another sorting rule.</summary>
        internal PlacedPiece WithSort(SortRule sort) { return new PlacedPiece(Kind, Entry, Exit, sort); }

        /// <summary>The same piece turned to other sides, keeping its rule.</summary>
        internal PlacedPiece Turned(Side entry, Side exit) { return new PlacedPiece(Kind, entry, exit, Sort); }

        /// <summary>Straight: exit opposite entry. Corner: exit adjacent to entry. Junctions: exit names the side opposite
        /// the entry, because a branch is only chosen for a run. All enum values must be defined.</summary>
        public static bool IsValid(PieceKind kind, Side entry, Side exit)
        {
            if ((int)entry < 0 || (int)entry > 3 || (int)exit < 0 || (int)exit > 3) return false;
            switch (kind)
            {
                case PieceKind.Straight: return exit == entry.Opposite();
                case PieceKind.Corner: return exit.IsAdjacentTo(entry);
                case PieceKind.TJunction:
                case PieceKind.CrossJunction:
                case PieceKind.Diverter:
                case PieceKind.Merger: return exit == entry.Opposite();
                default: return false;
            }
        }

        /// <summary>This piece turned 90 degrees clockwise. Both sides rotate together, so validity is preserved.</summary>
        public PlacedPiece RotatedClockwise()
        {
            return new PlacedPiece(Kind, Entry.RotateClockwise(), Exit.RotateClockwise(), Sort);
        }

        public BeltCell ToBeltCell(GridPos position)
        {
            return new BeltCell(position, Kind, Entry, Exit, false, Sort);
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
