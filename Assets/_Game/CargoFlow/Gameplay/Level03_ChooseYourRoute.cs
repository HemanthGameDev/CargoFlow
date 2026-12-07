using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Level 03, Choose Your Route. 5x5, with the machines where Level 02 has them: source (0,2) East, the scanner on a
    /// fixed West-to-East belt at (2,2), dock DEPOT_A (4,4) accepting from West.
    ///
    /// The player may build on (1,2), (3,1), (3,2), (3,3), (3,4) with three straights, one corner and one T-junction.
    /// Intended route: straight (1,2), junction (3,2) entered from the West, straight (3,3) up its North branch, corner
    /// (3,4) out to the East. The South branch (3,1) leads nowhere. With one corner, the second turn needs the junction.
    /// </summary>
    public static class Level03_ChooseYourRoute
    {
        public const string LevelId = "Level03_ChooseYourRoute";
        public const string LevelTitle = "LEVEL 03 — CHOOSE YOUR ROUTE";
        public const string Description = "Build a route through the splitter and deliver the parcel.";
        public const string ParcelId = "PARCEL_001";
        public const string DestinationId = "DEPOT_A";

        public static readonly GridPos SourceCell = new GridPos(0, 2);
        public static readonly GridPos ScannerCell = new GridPos(2, 2);
        public static readonly GridPos DockCell = new GridPos(4, 4);

        public static PlanSetup CreateSetup()
        {
            return new PlanSetup(5, 5,
                new[] { new SourceConfig(SourceCell, Side.East) },
                new[] { new DockConfig(DockCell, DestinationId, Side.West) },
                new[] { new BeltCell(ScannerCell, PieceKind.Straight, Side.West, Side.East) },
                null,
                new[] { new GridPos(1, 2), new GridPos(3, 1), new GridPos(3, 2), new GridPos(3, 3), new GridPos(3, 4) },
                3, 1, false, 1);
        }

        public static BoardState CreateStartState(BoardLayout layout)
        {
            return new BoardState(layout, new[] { new ParcelState(ParcelId, DestinationId, SourceCell) });
        }

        public static LevelDefinition Definition()
        {
            return new LevelDefinition(LevelId, LevelTitle, Description, ParcelId, DestinationId,
                CreateSetup, CreateStartState, true)
                .WithLesson(new Tutorial.LessonHint(PieceKind.TJunction, new GridPos(3, 2), Side.West, Side.East));
        }
    }
}
