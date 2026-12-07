namespace CargoFlow.Simulation.Planning
{
    /// <summary>
    /// Whether a belt's two ports can join what surrounds it. Only breaks that are already certain are refused: a port
    /// facing the board edge, a cell that can never hold a belt, or a neighbour that does not answer it; and a neighbour
    /// whose own port would run into this belt's side. A cell that is still empty and buildable can answer later.
    /// This judges one placement; whether a whole route delivers is for the simulation alone (see RouteCheck).
    /// </summary>
    public static class PortRules
    {
        // What a neighbouring cell does across the edge it shares with the new belt.
        private enum Neighbour
        {
            Open,    // empty and buildable: anything may still come
            Closed,  // nothing there touches this edge, now or later
            Feeds,   // sends parcels across it into the new belt
            Accepts  // takes parcels across it from the new belt
        }

        public static bool Joins(BuildPlan plan, GridPos cell, Side entry, Side exit)
        {
            return Joins(plan, cell, exit == entry.Opposite() ? PieceKind.Straight : PieceKind.Corner, entry, exit);
        }

        /// <summary>As above for any kind. A junction needs its entry to join and at least one branch able to; the other
        /// branches may be left unused, but nothing may feed into them or touch a closed side.</summary>
        public static bool Joins(BuildPlan plan, GridPos cell, PieceKind kind, Side entry, Side exit)
        {
            bool cross = kind == PieceKind.CrossJunction;
            bool junction = BeltCell.IsJunctionKind(kind);
            int branches = 0;
            for (int i = 0; i < 4; i++)
            {
                var side = (Side)i;
                Neighbour next = Look(plan, cell.Step(side), side.Opposite());
                if (kind == PieceKind.Merger)
                {
                    // one output, an input on each side of it, the far side closed; at least one input able to join
                    if (side == exit)
                    {
                        if (next != Neighbour.Accepts && next != Neighbour.Open) return false;
                    }
                    else if (side.IsAdjacentTo(exit))
                    {
                        if (next == Neighbour.Accepts) return false;
                        if (next != Neighbour.Closed) branches++;
                    }
                    else if (next == Neighbour.Feeds || next == Neighbour.Accepts) return false;
                    continue;
                }
                if (side == entry)
                {
                    if (next != Neighbour.Feeds && next != Neighbour.Open) return false;
                }
                else if (junction && (cross || side.IsAdjacentTo(entry)))
                {
                    if (next == Neighbour.Feeds) return false;
                    if (next != Neighbour.Closed) branches++;
                }
                else if (!junction && side == exit)
                {
                    if (next != Neighbour.Accepts && next != Neighbour.Open) return false;
                }
                else if (next == Neighbour.Feeds || next == Neighbour.Accepts)
                {
                    return false;
                }
            }
            return !junction && kind != PieceKind.Merger || branches > 0;
        }

        // `facing` is the side of the neighbour that touches the new belt.
        private static Neighbour Look(BuildPlan plan, GridPos cell, Side facing)
        {
            PlanSetup setup = plan.Setup;
            if (!setup.InBounds(cell)) return Neighbour.Closed;

            BeltCell belt = plan.GetBelt(cell);
            if (belt != null)
            {
                if (belt.IsOutput(facing)) return Neighbour.Feeds;
                return belt.Accepts(facing) ? Neighbour.Accepts : Neighbour.Closed;
            }
            SourceConfig source = setup.GetSource(cell);
            if (source != null) return source.Output == facing ? Neighbour.Feeds : Neighbour.Closed;
            DockConfig dock = setup.GetDock(cell);
            if (dock != null) return dock.Entry == facing ? Neighbour.Accepts : Neighbour.Closed;

            return setup.IsBuildable(cell) ? Neighbour.Open : Neighbour.Closed;
        }
    }
}
