using System;

namespace CargoFlow.Simulation
{
    /// <summary>
    /// A directional conveyor cell. A parcel may only enter through Entry and leaves through Exit.
    ///
    /// A junction has more than one possible output: a T-junction the sides beside its entry, a cross-junction those and
    /// the side opposite. A diverter has the outputs of a T-junction. Until one is chosen for a run (see Run.BranchResolver) its Exit names the side opposite the
    /// entry and it leads nowhere. On a cross-junction that side is also a real way out, so a chosen straight-through is
    /// told apart by a flag.
    ///
    /// A merger is the other way round: one output, Exit, and an input on each side of it. Its Entry names the closed side
    /// opposite the output; parcels come in by either of the other two (see Accepts).
    ///
    /// A diverter may carry a sorting rule (Sort): then each parcel leaves by the side its package type is assigned to
    /// (SortedExit), judged afresh for every parcel. Exit then only records which way the blade points, set by the run for
    /// the parcel on or entering the diverter (Pointing); the simulation never routes a typed parcel by it.
    /// </summary>
    public sealed class BeltCell
    {
        public GridPos Position { get; }
        public PieceKind Kind { get; }
        public Side Entry { get; }
        public Side Exit { get; }

        private readonly bool _straightThrough; // a cross-junction that has been told to send parcels straight on

        /// <summary>A diverter's sorting rule, or null: a piece without one routes as a passive junction.</summary>
        public SortRule Sort { get; }

        public BeltCell(GridPos position, PieceKind kind, Side entry, Side exit, bool straightThrough = false,
            SortRule sort = null)
        {
            if (kind == PieceKind.Straight && exit != entry.Opposite())
                throw new ArgumentException("A straight belt's exit must be opposite its entry.", nameof(exit));
            if (kind == PieceKind.Corner && !exit.IsAdjacentTo(entry))
                throw new ArgumentException("A corner belt's exit must be adjacent to its entry.", nameof(exit));
            if (IsJunctionKind(kind) && exit == entry)
                throw new ArgumentException("A junction cannot send a parcel back out of its entry.", nameof(exit));
            if (kind == PieceKind.Merger && exit != entry.Opposite())
                throw new ArgumentException("A merger's closed side is opposite its output.", nameof(exit));
            if (straightThrough && (kind != PieceKind.CrossJunction || exit != entry.Opposite()))
                throw new ArgumentException("Only a cross-junction is told to go straight on.", nameof(straightThrough));
            if (sort != null && kind != PieceKind.Diverter)
                throw new ArgumentException("Only a diverter sorts packages.", nameof(sort));

            Position = position;
            Kind = kind;
            Entry = entry;
            Exit = exit;
            _straightThrough = straightThrough;
            Sort = sort;
        }

        /// <summary>A diverter with a sorting rule.</summary>
        public bool Sorts => Sort != null;

        /// <summary>
        /// The side a sorting diverter sends a parcel of this package type out of, or null if its rule does not cover the
        /// type (an untyped parcel included) or this piece does not sort.
        /// </summary>
        public Side? SortedExit(string packageTypeId)
        {
            if (Sort == null) return null;
            SortTurn? turn = Sort.TurnFor(packageTypeId);
            if (!turn.HasValue) return null;
            return turn.Value == SortTurn.Left ? (Side)(((int)Entry + 1) & 3) : (Side)(((int)Entry + 3) & 3);
        }

        /// <summary>This sorting diverter with its blade pointing out of one of its two branches.</summary>
        public BeltCell Pointing(Side exit)
        {
            if (!Sorts || !exit.IsAdjacentTo(Entry))
                throw new ArgumentException("Not a branch of a sorting diverter: " + exit + ".", nameof(exit));
            return exit == Exit ? this : new BeltCell(Position, Kind, Entry, exit, false, Sort);
        }

        public bool IsJunction => IsJunctionKind(Kind);

        /// <summary>Whether parcels can come in by this side: the entry, or either input of a merger.</summary>
        public bool Accepts(Side side)
        {
            return Kind == PieceKind.Merger ? side.IsAdjacentTo(Exit) : side == Entry;
        }

        /// <summary>A merger's two inputs, for an output. With the output South they are the West and the East side.</summary>
        public static Side FirstInput(Side exit) { return (Side)(((int)exit + 1) & 3); }
        public static Side SecondInput(Side exit) { return (Side)(((int)exit + 3) & 3); }

        /// <summary>A piece with more than one possible output.</summary>
        public static bool IsJunctionKind(PieceKind kind)
        {
            return kind == PieceKind.TJunction || kind == PieceKind.CrossJunction || kind == PieceKind.Diverter;
        }

        /// <summary>False only for a junction with no branch chosen.</summary>
        public bool HasExit => !IsJunction || Exit != Entry.Opposite() || _straightThrough;

        /// <summary>Whether parcels can leave by this side: the exit, or any branch of an unchosen junction.</summary>
        public bool IsOutput(Side side)
        {
            if (HasExit) return side == Exit;
            return Kind == PieceKind.CrossJunction ? side != Entry : side.IsAdjacentTo(Entry);
        }

        /// <summary>This junction sending its parcels out of one of its outputs.</summary>
        public BeltCell Choose(Side exit)
        {
            if (!IsJunction || HasExit || !IsOutput(exit))
                throw new ArgumentException("Not a branch of an unchosen junction: " + exit + ".", nameof(exit));
            return new BeltCell(Position, Kind, Entry, exit, Kind == PieceKind.CrossJunction && exit == Entry.Opposite(), Sort);
        }
    }
}
