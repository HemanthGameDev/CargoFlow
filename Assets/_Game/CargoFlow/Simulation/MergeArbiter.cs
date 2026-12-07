using System.Collections.Generic;

namespace CargoFlow.Simulation
{
    /// <summary>One parcel waiting to come onto a merger.</summary>
    public readonly struct MergeClaim
    {
        public readonly string ParcelId;
        public readonly GridPos Merger;
        /// <summary>The input it would come in by.</summary>
        public readonly Side Input;
        /// <summary>The tick on which it came onto the cell it is waiting on.</summary>
        public readonly int ArrivedTick;

        public MergeClaim(string parcelId, GridPos merger, Side input, int arrivedTick)
        {
            ParcelId = parcelId;
            Merger = merger;
            Input = input;
            ArrivedTick = arrivedTick;
        }
    }

    /// <summary>
    /// Which of the parcels waiting at a merger comes on next. A merger takes a parcel only on a tick that starts with
    /// its cell empty, and only one.
    ///   First come, first served: the parcel that has been waiting at its input longest (the earlier ArrivedTick).
    ///   Both came on the same tick: the input other than the one admitted last; if the merger has admitted none yet, its
    ///   first input (BeltCell.FirstInput: West, with the output South).
    /// Nothing is random, parcel IDs play no part, and a waiting parcel is older than any that comes later, so neither
    /// input can be starved. TickResolver is the only thing that moves a parcel; Next lets a view ask it in advance which
    /// gate the coming tick will need.
    /// </summary>
    public static class MergeArbiter
    {
        /// <summary>The winner among claims on one merger. Each input has at most one claim.</summary>
        public static MergeClaim Choose(IReadOnlyList<MergeClaim> claims, Side exit, Side? lastAdmitted)
        {
            Side preferred = BeltCell.FirstInput(exit);
            if (lastAdmitted.HasValue)
                preferred = lastAdmitted.Value == preferred ? BeltCell.SecondInput(exit) : preferred;
            MergeClaim best = claims[0];
            for (int i = 1; i < claims.Count; i++)
            {
                MergeClaim claim = claims[i];
                if (claim.ArrivedTick < best.ArrivedTick || claim.ArrivedTick == best.ArrivedTick && claim.Input == preferred)
                    best = claim;
            }
            return best;
        }

        /// <summary>
        /// The parcel the next tick will bring onto the merger on this cell: null if the cell is occupied or nothing is
        /// waiting at it.
        /// </summary>
        public static MergeClaim? Next(BoardState state, GridPos cell)
        {
            BeltCell merger = state.Layout.GetBelt(cell);
            if (merger == null || merger.Kind != PieceKind.Merger) return null;
            var claims = new List<MergeClaim>(2);
            foreach (ParcelState parcel in state.Parcels)
            {
                if (parcel.Delivered || parcel.Queued) continue;
                if (parcel.Position == cell) return null;
                Side? exit = TickResolver.ExitSide(state.Layout, parcel.Position, parcel);
                if (!exit.HasValue || parcel.Position.Step(exit.Value) != cell || !merger.Accepts(exit.Value.Opposite())) continue;
                claims.Add(new MergeClaim(parcel.Id, cell, exit.Value.Opposite(), parcel.ArrivedTick));
            }
            if (claims.Count == 0) return null;
            return Choose(claims, merger.Exit, LastAt(state, cell));
        }

        internal static Side? LastAt(BoardState state, GridPos cell)
        {
            Side last;
            return state.LastAdmitted.TryGetValue(cell, out last) ? last : (Side?)null;
        }
    }
}
