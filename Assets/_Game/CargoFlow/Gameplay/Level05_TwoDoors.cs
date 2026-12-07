using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Level 05, Two Doors: the first diverter. 5x5, source (0,2) East, the scanner on a fixed West-to-East belt at (2,2)
    /// and two receivers on the East wall, both entered from the West: the upper one (4,3) takes type A, the lower one
    /// (4,1) type B. The parcel is a B. A fixed corner already leads from (3,3) into the A receiver.
    ///
    /// The player has one straight, one corner and one diverter for (1,2), (3,2) and (3,1) (and two spare cells).
    /// Intended route: straight (1,2), diverter (3,2) entered from the West, corner (3,1) North to East into the B
    /// receiver. One corner cannot make both turns down to the B door, so the diverter has to: with both ways connected
    /// the run sends the parcel down the one that delivers it. The diverter here has no sorting rule (that comes in
    /// Level 07); the letters on the receivers show which door is the right one.
    /// </summary>
    public static class Level05_TwoDoors
    {
        public const string LevelId = "Level05_TwoDoors";
        public const string LevelTitle = "LEVEL 05 — TWO DOORS";
        public const string Description = "Build a diverter and send the B parcel to the B door.";
        public const string ParcelId = "PARCEL_001";
        public const string DestinationId = "DEPOT_A";

        public static readonly GridPos SourceCell = new GridPos(0, 2);
        public static readonly GridPos FeedCell = new GridPos(1, 2);
        public static readonly GridPos ScannerCell = new GridPos(2, 2);
        public static readonly GridPos DiverterCell = new GridPos(3, 2);
        public static readonly GridPos UpperTurnCell = new GridPos(3, 3);
        public static readonly GridPos LowerTurnCell = new GridPos(3, 1);
        public static readonly GridPos UpperDockCell = new GridPos(4, 3);
        public static readonly GridPos LowerDockCell = new GridPos(4, 1);

        public static PlanSetup CreateSetup()
        {
            return new PlanSetup(5, 5,
                new[] { new SourceConfig(SourceCell, Side.East) },
                new[]
                {
                    new DockConfig(UpperDockCell, DestinationId, Side.West, 1, new[] { PackageCatalogue.A }),
                    new DockConfig(LowerDockCell, DestinationId, Side.West, 1, new[] { PackageCatalogue.B })
                },
                new[]
                {
                    new BeltCell(ScannerCell, PieceKind.Straight, Side.West, Side.East),
                    new BeltCell(UpperTurnCell, PieceKind.Corner, Side.South, Side.East)
                },
                null,
                new[] { FeedCell, DiverterCell, LowerTurnCell, new GridPos(1, 1), new GridPos(1, 3) },
                1, 1, false, diverterCount: 1);
        }

        public static BoardState CreateStartState(BoardLayout layout)
        {
            return Manifest.CreateStart(layout, new[] { new ManifestEntry(1, ParcelId, PackageCatalogue.B, DestinationId) });
        }

        public static LevelDefinition Definition()
        {
            return new LevelDefinition(LevelId, LevelTitle, Description, ParcelId, DestinationId,
                CreateSetup, CreateStartState, true)
                .WithLesson(new Tutorial.LessonHint(PieceKind.Diverter, DiverterCell, Side.West, Side.East));
        }
    }
}
