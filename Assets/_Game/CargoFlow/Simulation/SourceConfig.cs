namespace CargoFlow.Simulation
{
    /// <summary>Fixed parcel source. Parcels start on this cell and leave through Output.</summary>
    public sealed class SourceConfig
    {
        public GridPos Position { get; }
        public Side Output { get; }

        public SourceConfig(GridPos position, Side output)
        {
            Position = position;
            Output = output;
        }
    }
}
