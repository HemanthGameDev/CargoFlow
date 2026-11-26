using System;

namespace CargoFlow.Simulation
{
    /// <summary>Destination dock. Accepts one parcel whose destination ID matches, entering through Entry.</summary>
    public sealed class DockConfig
    {
        public GridPos Position { get; }
        public string DestinationId { get; }
        public Side Entry { get; }

        public DockConfig(GridPos position, string destinationId, Side entry)
        {
            if (string.IsNullOrEmpty(destinationId))
                throw new ArgumentException("Destination ID is required.", nameof(destinationId));
            Position = position;
            DestinationId = destinationId;
            Entry = entry;
        }
    }
}
