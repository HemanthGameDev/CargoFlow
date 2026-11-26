using System;

namespace CargoFlow.Simulation
{
    /// <summary>A directional conveyor cell. A parcel may only enter through Entry and leaves through Exit.</summary>
    public sealed class BeltCell
    {
        public GridPos Position { get; }
        public PieceKind Kind { get; }
        public Side Entry { get; }
        public Side Exit { get; }

        public BeltCell(GridPos position, PieceKind kind, Side entry, Side exit)
        {
            if (kind == PieceKind.Straight && exit != entry.Opposite())
                throw new ArgumentException("A straight belt's exit must be opposite its entry.", nameof(exit));
            if (kind == PieceKind.Corner && !exit.IsAdjacentTo(entry))
                throw new ArgumentException("A corner belt's exit must be adjacent to its entry.", nameof(exit));

            Position = position;
            Kind = kind;
            Entry = entry;
            Exit = exit;
        }
    }
}
