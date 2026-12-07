using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Level 08, Rush Hour: merge, then sort. 5x5, two sources facing each other across the top row as in Level 06,
    /// (0,3) sending East (A then B) and (4,3) sending West (B then A). The scanner stands on a fixed North-to-South belt
    /// at (2,2). Two receivers stand on the row y = 1: type A on the West wall (0,1), entered from the East, and type B
    /// on the East wall (4,1), entered from the West; two parcels each.
    ///
    /// The player has four straights, a corner, one merger and one diverter with a sorting rule (every type starts LEFT;
    /// the corner is not needed, but a board with corners is one whose pieces can be picked up and turned). Intended
    /// route: straights (1,3) and (3,3), the merger on (2,3) with its output South, the diverter on (2,1) entered from the
    /// North (LEFT is then East, RIGHT West), straights (1,1) West and (3,1) East into the receivers, and the rule
    /// changed to send A RIGHT.
    /// </summary>
    public static class Level08_RushHour
    {
        public const string LevelId = "Level08_RushHour";
        public const string LevelTitle = "LEVEL 08 — RUSH HOUR";
        public const string Description = "Merge both lines, then sort A and B.";
        public const string DestinationId = "DEPOT_A";
        public const string WestSourceId = "WEST", EastSourceId = "EAST";
        public static readonly string[] ParcelIds = { "PARCEL_001", "PARCEL_002", "PARCEL_003", "PARCEL_004" };

        public static readonly GridPos WestSourceCell = new GridPos(0, 3);
        public static readonly GridPos EastSourceCell = new GridPos(4, 3);
        public static readonly GridPos MergerCell = new GridPos(2, 3);
        public static readonly GridPos ScannerCell = new GridPos(2, 2);
        public static readonly GridPos DiverterCell = new GridPos(2, 1);
        public static readonly GridPos ADockCell = new GridPos(0, 1);
        public static readonly GridPos BDockCell = new GridPos(4, 1);

        public static PlanSetup CreateSetup()
        {
            return new PlanSetup(5, 5,
                new[]
                {
                    new SourceConfig(WestSourceCell, Side.East, WestSourceId),
                    new SourceConfig(EastSourceCell, Side.West, EastSourceId)
                },
                new[]
                {
                    new DockConfig(ADockCell, DestinationId, Side.East, 2, new[] { PackageCatalogue.A }),
                    new DockConfig(BDockCell, DestinationId, Side.West, 2, new[] { PackageCatalogue.B })
                },
                new[] { new BeltCell(ScannerCell, PieceKind.Straight, Side.North, Side.South) },
                null,
                new[]
                {
                    new GridPos(1, 3), MergerCell, new GridPos(3, 3), DiverterCell, new GridPos(1, 1), new GridPos(3, 1),
                    new GridPos(1, 2), new GridPos(3, 2), new GridPos(1, 0), new GridPos(2, 0), new GridPos(3, 0)
                },
                4, 1, false, diverterCount: 1, mergerCount: 1,
                packageTypes: new[] { PackageCatalogue.A, PackageCatalogue.B });
        }

        public static BoardState CreateStartState(BoardLayout layout)
        {
            return Manifest.CreateStart(layout, new[]
            {
                new ManifestEntry(1, ParcelIds[0], PackageCatalogue.A, DestinationId, WestSourceId),
                new ManifestEntry(2, ParcelIds[1], PackageCatalogue.B, DestinationId, EastSourceId),
                new ManifestEntry(3, ParcelIds[2], PackageCatalogue.B, DestinationId, WestSourceId),
                new ManifestEntry(4, ParcelIds[3], PackageCatalogue.A, DestinationId, EastSourceId)
            });
        }

        public static LevelDefinition Definition()
        {
            return new LevelDefinition(LevelId, LevelTitle, Description, ParcelIds[0], DestinationId,
                CreateSetup, CreateStartState, true, ParcelIds);
        }
    }
}
