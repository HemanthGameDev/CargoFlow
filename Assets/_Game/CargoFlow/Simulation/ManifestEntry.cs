using System;
using System.Collections.Generic;

namespace CargoFlow.Simulation
{
    /// <summary>One parcel of a level's manifest: where it is in the release order, what it is and where it goes.</summary>
    public sealed class ManifestEntry
    {
        public int Sequence { get; }
        public string ParcelId { get; }
        public string PackageTypeId { get; }
        public string DestinationId { get; }
        /// <summary>The source it is released from; null for the board's first source (the one with the lowest cell index).</summary>
        public string SourceId { get; }

        public ManifestEntry(int sequence, string parcelId, string packageTypeId, string destinationId, string sourceId = null)
        {
            if (sequence < 1) throw new ArgumentOutOfRangeException(nameof(sequence), "Sequence numbers start at 1.");
            if (string.IsNullOrEmpty(parcelId)) throw new ArgumentException("Parcel ID is required.", nameof(parcelId));
            if (string.IsNullOrEmpty(destinationId)) throw new ArgumentException("Destination ID is required.", nameof(destinationId));
            Sequence = sequence;
            ParcelId = parcelId;
            PackageTypeId = packageTypeId;
            DestinationId = destinationId;
            SourceId = sourceId;
        }
    }

    /// <summary>Builds the start state of a manifest: for each source, its lowest-sequence parcel is staged on the source and
    /// the rest wait in the queue.</summary>
    public static class Manifest
    {
        public static BoardState CreateStart(BoardLayout layout, IEnumerable<ManifestEntry> entries)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            if (entries == null) throw new ArgumentNullException(nameof(entries));
            var list = new List<ManifestEntry>(entries);
            if (list.Count == 0) throw new ArgumentException("A manifest needs at least one entry.", nameof(entries));

            var seenSequence = new HashSet<int>();
            foreach (var e in list)
                if (!seenSequence.Add(e.Sequence)) throw new ArgumentException("Sequence " + e.Sequence + " is used twice.", nameof(entries));

            // the first source in cell order is the primary one
            SourceConfig primary = null;
            for (int y = 0; y < layout.Height && primary == null; y++)
                for (int x = 0; x < layout.Width && primary == null; x++)
                    primary = layout.GetSource(new GridPos(x, y));
            if (primary == null) throw new ArgumentException("The layout has no source.", nameof(layout));

            var firstAt = new Dictionary<GridPos, int>();
            var sources = new List<SourceConfig>(list.Count);
            foreach (var e in list)
            {
                SourceConfig source = e.SourceId == null ? primary : FindSource(layout, e.SourceId);
                sources.Add(source);
                if (!firstAt.TryGetValue(source.Position, out int lowest) || e.Sequence < lowest) firstAt[source.Position] = e.Sequence;
            }
            var parcels = new List<ParcelState>(list.Count);
            for (int i = 0; i < list.Count; i++)
            {
                ManifestEntry e = list[i];
                bool staged = firstAt[sources[i].Position] == e.Sequence;
                parcels.Add(new ParcelState(e.ParcelId, e.DestinationId, sources[i].Position, packageTypeId: e.PackageTypeId,
                    sequence: e.Sequence, queued: !staged));
            }
            return new BoardState(layout, parcels);
        }

        private static SourceConfig FindSource(BoardLayout layout, string id)
        {
            for (int x = 0; x < layout.Width; x++)
                for (int y = 0; y < layout.Height; y++)
                {
                    SourceConfig s = layout.GetSource(new GridPos(x, y));
                    if (s != null && s.Id == id) return s;
                }
            throw new ArgumentException("The layout has no source '" + id + "'.");
        }
    }
}
