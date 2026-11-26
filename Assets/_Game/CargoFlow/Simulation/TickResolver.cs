using System;
using System.Collections.Generic;

namespace CargoFlow.Simulation
{
    /// <summary>
    /// Advances a BoardState by one discrete tick. Pure and deterministic: the input is never mutated.
    /// 1. Occupancy is snapshotted from the tick-start state (undelivered parcels only).
    /// 2. Each undelivered parcel, in ordinal ID order, forms a move intention or the first failure is reported.
    /// 3. ClaimResolver accepts or rejects intentions (tick-start occupancy blocks; lowest ordinal ID wins a claim).
    /// 4. Accepted moves are applied together; rejected parcels wait.
    /// Failures: RouteError, WrongDock (dock destination mismatch) and DockFull (matching dock already holds a delivered
    /// parcel; each dock accepts one parcel). If any parcel fails, the first failure (ordinal ID order) is reported and
    /// the tick-start state is returned unchanged.
    /// </summary>
    public static class TickResolver
    {
        public static TickResult Resolve(BoardState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));

            var layout = state.Layout;
            var parcels = state.Parcels;

            var occupied = new HashSet<GridPos>();
            foreach (var p in parcels)
                if (!p.Delivered) occupied.Add(p.Position);

            // One parcel per dock: a dock is used once a delivered parcel rests on its cell.
            var usedDocks = new HashSet<GridPos>();
            foreach (var p in parcels)
                if (p.Delivered) usedDocks.Add(p.Position);

            var intentions = new List<MoveIntention>();
            var intentionParcelIndex = new List<int>();
            var intentionDelivers = new List<bool>();

            for (int i = 0; i < parcels.Count; i++)
            {
                var parcel = parcels[i];
                if (parcel.Delivered) continue;

                Side? exit = ExitSide(layout, parcel.Position);
                if (exit == null)
                    return Fail(state, OutcomeKind.RouteError, parcel, null);

                GridPos target = parcel.Position.Step(exit.Value);
                Side enteringSide = exit.Value.Opposite();

                var dock = layout.GetDock(target);
                var belt = layout.GetBelt(target);
                bool delivers = false;
                if (dock != null)
                {
                    if (dock.Entry != enteringSide)
                        return Fail(state, OutcomeKind.RouteError, parcel, target);
                    if (dock.DestinationId != parcel.DestinationId)
                        return Fail(state, OutcomeKind.WrongDock, parcel, target);
                    if (usedDocks.Contains(target))
                        return Fail(state, OutcomeKind.DockFull, parcel, target);
                    delivers = true;
                }
                else if (belt == null || belt.Entry != enteringSide)
                {
                    // Out of bounds, empty, source, or entering a belt through a non-entry side.
                    return Fail(state, OutcomeKind.RouteError, parcel, target);
                }

                intentions.Add(new MoveIntention(parcel.Id, target));
                intentionParcelIndex.Add(i);
                intentionDelivers.Add(delivers);
            }

            if (intentions.Count == 0)
                return new TickResult(state, OutcomeKind.Won);

            bool[] accepted = ClaimResolver.Resolve(intentions, occupied);

            var newParcels = new ParcelState[parcels.Count];
            for (int i = 0; i < parcels.Count; i++) newParcels[i] = parcels[i];
            for (int k = 0; k < intentions.Count; k++)
            {
                if (!accepted[k]) continue;
                int idx = intentionParcelIndex[k];
                newParcels[idx] = parcels[idx].MovedTo(intentions[k].Target, intentionDelivers[k]);
            }

            var next = new BoardState(layout, newParcels, state.Tick + 1);
            return new TickResult(next, next.AllDelivered() ? OutcomeKind.Won : OutcomeKind.Running);
        }

        private static Side? ExitSide(BoardLayout layout, GridPos pos)
        {
            var belt = layout.GetBelt(pos);
            if (belt != null) return belt.Exit;
            var source = layout.GetSource(pos);
            if (source != null) return source.Output;
            return null;
        }

        private static TickResult Fail(BoardState state, OutcomeKind kind, ParcelState parcel, GridPos? target)
        {
            return new TickResult(state, kind, parcel.Id, parcel.Position, target);
        }
    }
}
