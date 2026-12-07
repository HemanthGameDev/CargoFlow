using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Level 06, Side Road: the first merger. 5x5, two sources facing each other across the top row, (0,3) sending East
    /// and (4,3) sending West, one parcel each. The scanner stands on a fixed North-to-South belt at (2,2) and a fixed
    /// straight at (3,0) runs into the one receiver at (4,0), entered from the West, which takes both parcels.
    ///
    /// The player has three straights, one corner and one merger. Intended route: straights (1,3) and (3,3) towards the
    /// middle, the merger on (2,3) with its output South (its two inputs are then West and East), a straight (2,1) and a
    /// corner (2,0) out to the East. Without the merger only one line can reach the scanner; the parcels arrive at the
    /// merger together and it lets them through one after the other.
    /// </summary>
    public static class Level06_SideRoad
    {
        public const string LevelId = "Level06_SideRoad";
        public const string LevelTitle = "LEVEL 06 — SIDE ROAD";
        public const string Description = "Join both lines with the merger and deliver both parcels.";
        public const string WestParcel = "PARCEL_001", EastParcel = "PARCEL_002";
        public const string DestinationId = "DEPOT_A";
        public const string WestSourceId = "WEST", EastSourceId = "EAST";

        public static readonly GridPos WestSourceCell = new GridPos(0, 3);
        public static readonly GridPos EastSourceCell = new GridPos(4, 3);
        public static readonly GridPos MergerCell = new GridPos(2, 3);
        public static readonly GridPos ScannerCell = new GridPos(2, 2);
        public static readonly GridPos DockCell = new GridPos(4, 0);

        public static PlanSetup CreateSetup()
        {
            return new PlanSetup(5, 5,
                new[]
                {
                    new SourceConfig(WestSourceCell, Side.East, WestSourceId),
                    new SourceConfig(EastSourceCell, Side.West, EastSourceId)
                },
                new[] { new DockConfig(DockCell, DestinationId, Side.West, 2) },
                new[]
                {
                    new BeltCell(ScannerCell, PieceKind.Straight, Side.North, Side.South),
                    new BeltCell(new GridPos(3, 0), PieceKind.Straight, Side.West, Side.East)
                },
                null,
                new[]
                {
                    new GridPos(1, 3), MergerCell, new GridPos(3, 3), new GridPos(2, 1), new GridPos(2, 0),
                    new GridPos(1, 2), new GridPos(3, 2), new GridPos(1, 1), new GridPos(3, 1)
                },
                3, 1, false, mergerCount: 1);
        }

        public static BoardState CreateStartState(BoardLayout layout)
        {
            return Manifest.CreateStart(layout, new[]
            {
                new ManifestEntry(1, WestParcel, null, DestinationId, WestSourceId),
                new ManifestEntry(2, EastParcel, null, DestinationId, EastSourceId)
            });
        }

        public static LevelDefinition Definition()
        {
            return new LevelDefinition(LevelId, LevelTitle, Description, WestParcel, DestinationId,
                CreateSetup, CreateStartState, true, new[] { WestParcel, EastParcel })
                .WithLesson(new Tutorial.LessonHint(PieceKind.Merger, new GridPos(2, 3), Side.North, Side.South));
        }
    }
}
