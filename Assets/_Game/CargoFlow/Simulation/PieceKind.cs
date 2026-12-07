namespace CargoFlow.Simulation
{
    /// <summary>Conveyor piece types supported by the simulation. Sorter is intentionally absent.</summary>
    public enum PieceKind
    {
        Straight = 0,
        Corner = 1,
        /// <summary>A passive splitter: one input, an output on each side of it, and the side opposite the input closed.</summary>
        TJunction = 2,
        /// <summary>A passive four-way intersection: one input, and an output on each of the other three sides.</summary>
        CrossJunction = 3,
        /// <summary>A splitter with a moving guide blade: one input, an output on each side of it, the side opposite
        /// closed. It routes exactly as a T-junction does; the difference is that its blade has to be moved.</summary>
        Diverter = 4,
        /// <summary>Two inputs, on either side of the one output, and the side opposite the output closed. One parcel
        /// is admitted at a time (see MergeArbiter).</summary>
        Merger = 5
    }
}
