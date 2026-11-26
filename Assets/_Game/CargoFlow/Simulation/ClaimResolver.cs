using System;
using System.Collections.Generic;

namespace CargoFlow.Simulation
{
    /// <summary>A parcel's wish to move into a target cell this tick.</summary>
    public readonly struct MoveIntention
    {
        public readonly string ParcelId;
        public readonly GridPos Target;

        public MoveIntention(string parcelId, GridPos target)
        {
            if (string.IsNullOrEmpty(parcelId)) throw new ArgumentException("Parcel ID is required.", nameof(parcelId));
            ParcelId = parcelId;
            Target = target;
        }
    }

    /// <summary>
    /// Decides which movement intentions are accepted. A target occupied at tick start is never accepted (even if its
    /// occupant is leaving). Among several claims on one empty target, the lowest ordinal Parcel ID wins; losers wait.
    /// Distinct IDs: the result does not depend on the order of the input list. Equal IDs (invalid in a real
    /// BoardState, possible only in synthetic input) are ordered by input index, earlier first.
    ///
    /// Note: with single-entry Straight/Corner belts and docks, valid boards cannot produce two claims on one cell
    /// (a cell is only enterable from its one entry-side neighbour, which holds at most one parcel). This arbitration
    /// exists for future pieces (e.g. merges) and is tested directly with synthetic intentions.
    /// </summary>
    public static class ClaimResolver
    {
        /// <summary>Returns a flag per input intention: true if the move is accepted, false if the parcel waits.</summary>
        public static bool[] Resolve(IReadOnlyList<MoveIntention> intentions, ISet<GridPos> occupiedAtTickStart)
        {
            if (intentions == null) throw new ArgumentNullException(nameof(intentions));
            if (occupiedAtTickStart == null) throw new ArgumentNullException(nameof(occupiedAtTickStart));

            var accepted = new bool[intentions.Count];
            var order = new int[intentions.Count];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            // Ordinal ID first; equal IDs (only possible with synthetic input) fall back to input index, so the
            // result never depends on the sort algorithm's stability.
            Array.Sort(order, (a, b) =>
            {
                int byId = string.CompareOrdinal(intentions[a].ParcelId, intentions[b].ParcelId);
                return byId != 0 ? byId : a.CompareTo(b);
            });

            var claimed = new HashSet<GridPos>();
            foreach (int i in order)
            {
                GridPos target = intentions[i].Target;
                if (occupiedAtTickStart.Contains(target)) continue;
                if (!claimed.Add(target)) continue;
                accepted[i] = true;
            }
            return accepted;
        }
    }
}
