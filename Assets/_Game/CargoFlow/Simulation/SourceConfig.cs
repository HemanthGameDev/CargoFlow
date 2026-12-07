namespace CargoFlow.Simulation
{
    /// <summary>Fixed parcel source. Parcels start on this cell (or queue for it) and leave through Output.</summary>
    public sealed class SourceConfig
    {
        public GridPos Position { get; }
        public Side Output { get; }
        /// <summary>A stable ID for manifests to name this source by; null for a source nothing names.</summary>
        public string Id { get; }

        public SourceConfig(GridPos position, Side output, string id = null)
        {
            Id = id;
            Position = position;
            Output = output;
        }
    }
}
