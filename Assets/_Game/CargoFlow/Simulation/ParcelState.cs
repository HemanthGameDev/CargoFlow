using System;

namespace CargoFlow.Simulation
{
    /// <summary>Where a parcel is in its life.</summary>
    public enum ParcelStatus
    {
        /// <summary>Waiting in a source's queue: it occupies no cell, blocks nothing and forms no movement intention.</summary>
        Queued = 0,
        /// <summary>On the board: it occupies its cell and moves.</summary>
        OnBoard = 1,
        /// <summary>Taken by a dock.</summary>
        Delivered = 2
    }

    /// <summary>Immutable parcel snapshot. A delivered parcel rests on its dock cell and no longer occupies it for movement.
    /// A queued parcel keeps the cell of the source whose queue it waits in, but that is only the name of the queue.</summary>
    public sealed class ParcelState
    {
        public string Id { get; }
        public string DestinationId { get; }
        /// <summary>What kind of package it is, as a stable type ID; null for a parcel that has none. Fixed for the
        /// parcel's life: it says nothing about colour or art.</summary>
        public string PackageTypeId { get; }
        public GridPos Position { get; }
        public bool Delivered { get; }
        /// <summary>True while the parcel waits in its source's queue (see ParcelStatus.Queued).</summary>
        public bool Queued { get; }
        /// <summary>Its place in the manifest, from 1; 0 for a parcel that has no manifest. The release order of a source's
        /// queue is this number and nothing else: not the ID, not the order the parcels were listed.</summary>
        public int Sequence { get; }
        public ParcelStatus Status => Queued ? ParcelStatus.Queued : Delivered ? ParcelStatus.Delivered : ParcelStatus.OnBoard;

        /// <summary>The side of its cell the parcel came in by; null where it started.</summary>
        public Side? EnteredBy { get; }
        /// <summary>The tick on which it came onto its cell; 0 where it started.</summary>
        public int ArrivedTick { get; }

        public ParcelState(string id, string destinationId, GridPos position, bool delivered = false,
            Side? enteredBy = null, int arrivedTick = 0, string packageTypeId = null, int sequence = 0, bool queued = false)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Parcel ID is required.", nameof(id));
            if (string.IsNullOrEmpty(destinationId)) throw new ArgumentException("Destination ID is required.", nameof(destinationId));
            if (packageTypeId != null && packageTypeId.Trim().Length == 0)
                throw new ArgumentException("A package type ID is either given or null.", nameof(packageTypeId));
            if (sequence < 0) throw new ArgumentOutOfRangeException(nameof(sequence));
            if (queued && sequence == 0) throw new ArgumentException("A queued parcel needs its manifest sequence.", nameof(sequence));
            if (queued && delivered) throw new ArgumentException("A parcel cannot be both queued and delivered.", nameof(queued));
            Id = id;
            Sequence = sequence;
            Queued = queued;
            DestinationId = destinationId;
            PackageTypeId = packageTypeId;
            Position = position;
            Delivered = delivered;
            EnteredBy = enteredBy;
            ArrivedTick = arrivedTick;
        }

        public ParcelState MovedTo(GridPos position, bool delivered, Side? enteredBy = null, int arrivedTick = 0)
        {
            return new ParcelState(Id, DestinationId, position, delivered, enteredBy, arrivedTick, PackageTypeId, Sequence);
        }

        /// <summary>The same parcel taken out of its queue onto the board, on the source cell it waited at.</summary>
        public ParcelState Released(int arrivedTick)
        {
            return new ParcelState(Id, DestinationId, Position, false, null, arrivedTick, PackageTypeId, Sequence);
        }
    }
}
