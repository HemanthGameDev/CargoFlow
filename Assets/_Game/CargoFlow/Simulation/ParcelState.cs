using System;

namespace CargoFlow.Simulation
{
    /// <summary>Immutable parcel snapshot. A delivered parcel rests on its dock cell and no longer occupies it for movement.</summary>
    public sealed class ParcelState
    {
        public string Id { get; }
        public string DestinationId { get; }
        public GridPos Position { get; }
        public bool Delivered { get; }

        public ParcelState(string id, string destinationId, GridPos position, bool delivered = false)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Parcel ID is required.", nameof(id));
            if (string.IsNullOrEmpty(destinationId)) throw new ArgumentException("Destination ID is required.", nameof(destinationId));
            Id = id;
            DestinationId = destinationId;
            Position = position;
            Delivered = delivered;
        }

        public ParcelState MovedTo(GridPos position, bool delivered)
        {
            return new ParcelState(Id, DestinationId, position, delivered);
        }
    }
}
