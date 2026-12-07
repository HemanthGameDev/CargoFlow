using System;
using System.Collections.Generic;

namespace CargoFlow.Simulation
{
    /// <summary>
    /// Advances a BoardState by one discrete tick. Pure and deterministic: the input is never mutated.
    /// 1. Occupancy is snapshotted from the tick-start state (undelivered parcels only).
    /// 2. Each undelivered parcel, in ordinal ID order, forms a move intention or the first failure is reported.
    /// 3. Where parcels wait at both inputs of a merger, MergeArbiter picks the one that may try; then ClaimResolver accepts or rejects intentions (tick-start occupancy blocks; lowest ordinal ID wins a claim).
    /// 4. Accepted moves are applied together; rejected parcels wait.
    /// Source queues: a queued parcel occupies no cell and forms no intention. Where a source cell is not occupied by an undelivered
    /// parcel at the start of the tick, the queued parcel with the lowest Sequence there is released: at the end of that tick it
    /// stands on the source cell, and it makes its first move on the next tick. One parcel at most is released per source per tick.
    /// The run is Won only when every parcel is delivered, so a queue that has not been emptied never wins.
    /// Sorting: a parcel on a diverter with a sorting rule leaves by the side its package type is assigned to; one the rule
    /// does not cover has no way out (RouteError on the diverter).
    /// Failures: RouteError, WrongDock (the dock is not for the parcel: see DockConfig.Judge) and DockFull (matching dock already holds as many
    /// delivered parcels as its capacity, which is one unless the level says otherwise). If any parcel fails, the first failure (ordinal ID order) is reported and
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
                if (!p.Delivered && !p.Queued) occupied.Add(p.Position);

            // How many parcels each dock has taken: the delivered ones resting on its cell.
            var usedDocks = new Dictionary<GridPos, int>();
            foreach (var p in parcels)
                if (p.Delivered) usedDocks[p.Position] = (usedDocks.TryGetValue(p.Position, out int n) ? n : 0) + 1;

            var intentions = new List<MoveIntention>();
            var intentionParcelIndex = new List<int>();
            var intentionDelivers = new List<bool>();
            var intentionEntry = new List<Side>();

            for (int i = 0; i < parcels.Count; i++)
            {
                var parcel = parcels[i];
                if (parcel.Delivered || parcel.Queued) continue;

                Side? exit = ExitSide(layout, parcel.Position, parcel);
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
                        return Fail(state, OutcomeKind.RouteError, parcel, target, DockRejection.WrongEntrySide);
                    DockRejection refusal = dock.Judge(parcel);
                    if (refusal != DockRejection.None)
                        return Fail(state, OutcomeKind.WrongDock, parcel, target, refusal);
                    if (usedDocks.TryGetValue(target, out int taken) && taken >= dock.Capacity)
                        return Fail(state, OutcomeKind.DockFull, parcel, target, DockRejection.Full);
                    delivers = true;
                }
                else if (belt == null || !belt.Accepts(enteringSide))
                {
                    // Out of bounds, empty, source, or entering a belt through a non-entry side.
                    return Fail(state, OutcomeKind.RouteError, parcel, target);
                }

                intentions.Add(new MoveIntention(parcel.Id, target));
                intentionParcelIndex.Add(i);
                intentionDelivers.Add(delivers);
                intentionEntry.Add(enteringSide);
            }

            // The lowest-sequence queued parcel of every source that is clear at the start of this tick.
            Dictionary<GridPos, int> releases = null;
            for (int i = 0; i < parcels.Count; i++)
            {
                var parcel = parcels[i];
                if (!parcel.Queued || occupied.Contains(parcel.Position)) continue;
                if (releases == null) releases = new Dictionary<GridPos, int>();
                if (!releases.TryGetValue(parcel.Position, out int best) || parcel.Sequence < parcels[best].Sequence)
                    releases[parcel.Position] = i;
            }

            if (intentions.Count == 0 && releases == null)
            {
                if (state.AllDelivered()) return new TickResult(state, OutcomeKind.Won);
                // Unreachable on a valid board: every parcel on it moves or fails, and a queue behind a clear source releases.
                foreach (var p in parcels)
                    if (!p.Delivered) return Fail(state, OutcomeKind.RouteError, p, null);
            }

            // A merger lets only one of the parcels waiting at it try.
            var waiting = new Dictionary<GridPos, List<MergeClaim>>();
            for (int k = 0; k < intentions.Count; k++)
            {
                GridPos target = intentions[k].Target;
                var belt = layout.GetBelt(target);
                if (belt == null || belt.Kind != PieceKind.Merger) continue;
                if (!waiting.TryGetValue(target, out var claims)) waiting[target] = claims = new List<MergeClaim>(2);
                claims.Add(new MergeClaim(intentions[k].ParcelId, target, intentionEntry[k],
                    parcels[intentionParcelIndex[k]].ArrivedTick));
            }
            foreach (var pair in waiting)
            {
                if (pair.Value.Count < 2) continue;
                string winner = MergeArbiter.Choose(pair.Value, layout.GetBelt(pair.Key).Exit,
                    MergeArbiter.LastAt(state, pair.Key)).ParcelId;
                for (int k = intentions.Count - 1; k >= 0; k--)
                {
                    if (intentions[k].Target != pair.Key || intentions[k].ParcelId == winner) continue;
                    intentions.RemoveAt(k);
                    intentionParcelIndex.RemoveAt(k);
                    intentionDelivers.RemoveAt(k);
                    intentionEntry.RemoveAt(k);
                }
            }

            bool[] accepted = ClaimResolver.Resolve(intentions, occupied);
            Dictionary<GridPos, Side> admitted = null;

            var newParcels = new ParcelState[parcels.Count];
            for (int i = 0; i < parcels.Count; i++) newParcels[i] = parcels[i];
            for (int k = 0; k < intentions.Count; k++)
            {
                if (!accepted[k]) continue;
                int idx = intentionParcelIndex[k];
                GridPos target = intentions[k].Target;
                newParcels[idx] = parcels[idx].MovedTo(target, intentionDelivers[k], intentionEntry[k], state.Tick + 1);
                if (!waiting.ContainsKey(target)) continue;
                if (admitted == null)
                {
                    admitted = new Dictionary<GridPos, Side>();
                    foreach (var pair in state.LastAdmitted) admitted[pair.Key] = pair.Value;
                }
                admitted[target] = intentionEntry[k];
            }

            if (releases != null)
                foreach (var pair in releases)
                    newParcels[pair.Value] = parcels[pair.Value].Released(state.Tick + 1);

            var next = new BoardState(layout, newParcels, state.Tick + 1,
                (IReadOnlyDictionary<GridPos, Side>)admitted ?? state.LastAdmitted);
            return new TickResult(next, next.AllDelivered() ? OutcomeKind.Won : OutcomeKind.Running);
        }

        /// <summary>The side the parcel on <paramref name="pos"/> leaves by, or null if its cell sends it nowhere.</summary>
        internal static Side? ExitSide(BoardLayout layout, GridPos pos, ParcelState parcel)
        {
            var belt = layout.GetBelt(pos);
            if (belt != null && belt.Sorts) return belt.SortedExit(parcel?.PackageTypeId);
            if (belt != null) return belt.HasExit ? belt.Exit : (Side?)null;
            var source = layout.GetSource(pos);
            if (source != null) return source.Output;
            return null;
        }

        private static TickResult Fail(BoardState state, OutcomeKind kind, ParcelState parcel, GridPos? target,
            DockRejection rejection = DockRejection.None)
        {
            return new TickResult(state, kind, parcel.Id, parcel.Position, target, rejection);
        }
    }
}
