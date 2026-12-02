using CargoFlow.Simulation.Planning;

namespace CargoFlow.Simulation.Run
{
    /// <summary>Player-facing explanations for run outcomes. Text only; it never depends on colour.</summary>
    public static class RunFeedback
    {
        public static string Title(OutcomeKind outcome)
        {
            switch (outcome)
            {
                case OutcomeKind.Won: return "ALL DELIVERED!";
                case OutcomeKind.RouteError: return "ROUTE ERROR";
                case OutcomeKind.WrongDock: return "WRONG DOCK";
                case OutcomeKind.DockFull: return "DOCK FULL";
                default: return "RUNNING";
            }
        }

        public static string DescribeWin(BoardState finalState)
        {
            int count = finalState.Parcels.Count;
            return (count == 1 ? finalState.Parcels[0].Id + " reached " + finalState.Parcels[0].DestinationId : "All " + count + " parcels reached their docks")
                   + " in " + finalState.Tick + " ticks.";
        }

        /// <summary>Explains a failed tick: which parcel, which cell, and what to try. Returns an empty string for non-failures.</summary>
        public static string Describe(TickResult result)
        {
            if (result == null || !result.Cell.HasValue) return string.Empty;

            string id = result.ParcelId;
            GridPos cell = result.Cell.Value;
            BoardLayout layout = result.State.Layout;

            switch (result.Outcome)
            {
                case OutcomeKind.RouteError:
                    return DescribeRouteError(layout, id, cell, result.Target);

                case OutcomeKind.WrongDock:
                {
                    DockConfig dock = layout.GetDock(result.Target.Value);
                    ParcelState parcel = FindParcel(result.State, id);
                    return id + " is bound for " + parcel.DestinationId + " but its belt leads to dock " + dock.DestinationId +
                           " at " + result.Target.Value + ". Re-route it to its own dock.";
                }

                case OutcomeKind.DockFull:
                {
                    DockConfig dock = layout.GetDock(result.Target.Value);
                    return "Dock " + dock.DestinationId + " at " + result.Target.Value + " already holds a parcel, so " + id +
                           " cannot enter. Each dock accepts one parcel.";
                }

                default:
                    return string.Empty;
            }
        }

        private static string DescribeRouteError(BoardLayout layout, string id, GridPos cell, GridPos? targetOrNull)
        {
            if (!targetOrNull.HasValue)
                return id + " is stuck at " + cell + ": there is nothing on that cell to carry it onward.";

            GridPos target = targetOrNull.Value;
            if (!layout.InBounds(target))
                return id + " would leave the board after " + cell + ". Turn the belt so it stays on the board.";

            Side arrivingFrom = SideOfTargetFacing(target, cell);
            DockConfig dock = layout.GetDock(target);
            if (dock != null)
                return "Dock " + dock.DestinationId + " at " + target + " only accepts parcels from its " + dock.Entry +
                       " side, but " + id + " arrives from the " + arrivingFrom + ".";

            BeltCell belt = layout.GetBelt(target);
            if (belt != null)
                return "The belt at " + target + " accepts parcels only from its " + belt.Entry + " side, but " + id +
                       " arrives from the " + arrivingFrom + " after " + cell + ".";

            if (layout.GetSource(target) != null)
                return id + " ran into the source at " + target + ", which parcels cannot enter.";

            return "There is no belt at " + target + " to carry " + id + " on from " + cell + ". Place a belt there.";
        }

        // The side of `target` on which the adjacent cell `from` lies, i.e. the side the parcel enters through.
        private static Side SideOfTargetFacing(GridPos target, GridPos from)
        {
            if (from.X > target.X) return Side.East;
            if (from.X < target.X) return Side.West;
            return from.Y > target.Y ? Side.North : Side.South;
        }

        private static ParcelState FindParcel(BoardState state, string id)
        {
            foreach (ParcelState p in state.Parcels)
                if (p.Id == id) return p;
            return state.Parcels[0];
        }
    }
}
