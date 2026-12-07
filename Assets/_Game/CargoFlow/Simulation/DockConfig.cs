using System;
using System.Collections.Generic;

namespace CargoFlow.Simulation
{
    /// <summary>Why a dock would not take a parcel. None: nothing stood in the way.</summary>
    public enum DockRejection
    {
        None = 0,
        /// <summary>The parcel came to a side other than the dock's entry.</summary>
        WrongEntrySide = 1,
        /// <summary>The parcel is assigned to another destination.</summary>
        WrongDestination = 2,
        /// <summary>The dock lists the package types it takes and the parcel's is not among them, or it has none.</summary>
        WrongPackageType = 3,
        /// <summary>The dock already holds as many parcels as its capacity.</summary>
        Full = 4
    }

    /// <summary>
    /// Destination dock. Takes parcels that are assigned to its destination ID and come in through Entry: one, unless it is
    /// given a larger Capacity. A dock given a list of accepted package types takes only parcels of those types as well;
    /// without a list the type plays no part.
    /// </summary>
    public sealed class DockConfig
    {
        public GridPos Position { get; }
        public string DestinationId { get; }
        public Side Entry { get; }

        /// <summary>How many parcels the dock takes in a run.</summary>
        public int Capacity { get; }

        /// <summary>The package types the dock is limited to; empty if it is not limited.</summary>
        public IReadOnlyList<string> AcceptedTypes { get; }

        /// <summary>Whether the parcel belongs here: assigned to this dock and of a type it takes. The side it comes in by
        /// and the room left are judged by TickResolver.</summary>
        public bool Accepts(ParcelState parcel) { return Judge(parcel) == DockRejection.None; }

        /// <summary>As Accepts, saying what is wrong. A parcel assigned elsewhere is reported as that, whatever its
        /// type.</summary>
        public DockRejection Judge(ParcelState parcel)
        {
            if (parcel == null) throw new ArgumentNullException(nameof(parcel));
            if (parcel.DestinationId != DestinationId) return DockRejection.WrongDestination;
            if (AcceptedTypes.Count == 0) return DockRejection.None;
            for (int i = 0; i < AcceptedTypes.Count; i++)
                if (AcceptedTypes[i] == parcel.PackageTypeId) return DockRejection.None;
            return DockRejection.WrongPackageType;
        }

        public DockConfig(GridPos position, string destinationId, Side entry, int capacity = 1,
            IEnumerable<string> acceptedTypes = null)
        {
            var types = new List<string>();
            if (acceptedTypes != null)
                foreach (string type in acceptedTypes)
                {
                    if (type == null || type.Trim().Length == 0)
                        throw new ArgumentException("An accepted package type needs an ID.", nameof(acceptedTypes));
                    if (types.Contains(type))
                        throw new ArgumentException("Package type '" + type + "' is listed more than once.", nameof(acceptedTypes));
                    types.Add(type);
                }
            AcceptedTypes = types.AsReadOnly();
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity), "A dock takes at least one parcel.");
            if (string.IsNullOrEmpty(destinationId))
                throw new ArgumentException("Destination ID is required.", nameof(destinationId));
            Position = position;
            DestinationId = destinationId;
            Entry = entry;
            Capacity = capacity;
        }
    }
}
