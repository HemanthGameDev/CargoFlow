using System;
using System.Collections.Generic;

namespace CargoFlow.Simulation
{
    /// <summary>Immutable full simulation state: layout, tick counter and parcels sorted by ordinal Parcel ID.</summary>
    public sealed class BoardState
    {
        private readonly ParcelState[] _parcels;

        public BoardLayout Layout { get; }
        public int Tick { get; }
        // Read-only wrapper: the backing array stays private and cannot be recovered by casting.
        private readonly System.Collections.ObjectModel.ReadOnlyCollection<ParcelState> _parcelsView;

        public IReadOnlyList<ParcelState> Parcels => _parcelsView;

        private static readonly IReadOnlyDictionary<GridPos, Side> NoAdmissions =
            new System.Collections.ObjectModel.ReadOnlyDictionary<GridPos, Side>(new Dictionary<GridPos, Side>());

        /// <summary>For each merger that has admitted a parcel, the input it admitted last.</summary>
        public IReadOnlyDictionary<GridPos, Side> LastAdmitted { get; }

        public BoardState(BoardLayout layout, IEnumerable<ParcelState> parcels, int tick = 0,
            IReadOnlyDictionary<GridPos, Side> lastAdmitted = null)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            if (parcels == null) throw new ArgumentNullException(nameof(parcels));
            Layout = layout;
            Tick = tick;
            if (lastAdmitted == null || lastAdmitted.Count == 0) LastAdmitted = NoAdmissions;
            else
            {
                var copy = new Dictionary<GridPos, Side>();
                foreach (var pair in lastAdmitted) copy[pair.Key] = pair.Value;
                LastAdmitted = new System.Collections.ObjectModel.ReadOnlyDictionary<GridPos, Side>(copy);
            }

            var list = new List<ParcelState>(parcels);
            foreach (var p in list)
                if (p == null) throw new ArgumentException("parcels contains a null element.", nameof(parcels));
            // Design brief: every level has one to three parcels, so a gameplay state with none is invalid.
            if (list.Count == 0)
                throw new ArgumentException("A board state needs at least one parcel.", nameof(parcels));
            list.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            for (int i = 1; i < list.Count; i++)
                if (list[i].Id == list[i - 1].Id)
                    throw new ArgumentException("Duplicate parcel ID '" + list[i].Id + "'.", nameof(parcels));
            foreach (var p in list)
                if (!layout.InBounds(p.Position))
                    throw new ArgumentException("Parcel '" + p.Id + "' is outside the board.", nameof(parcels));
            var seen = new HashSet<(GridPos, int)>();
            foreach (var p in list)
            {
                if (!p.Queued) continue;
                if (layout.GetSource(p.Position) == null)
                    throw new ArgumentException("Queued parcel '" + p.Id + "' does not wait at a source.", nameof(parcels));
                if (!seen.Add((p.Position, p.Sequence)))
                    throw new ArgumentException("Two queued parcels at " + p.Position + " share sequence " + p.Sequence + ".", nameof(parcels));
            }
            _parcels = list.ToArray();
            _parcelsView = Array.AsReadOnly(_parcels);
        }

        /// <summary>True while any parcel waits in a source's queue.</summary>
        public bool HasQueued()
        {
            foreach (var p in _parcels)
                if (p.Queued) return true;
            return false;
        }

        /// <summary>True when every parcel is delivered. A queued parcel is not delivered, so a board with a queue is never done.</summary>
        public bool AllDelivered()
        {
            foreach (var p in _parcels)
                if (!p.Delivered) return false;
            return true;
        }
    }
}
