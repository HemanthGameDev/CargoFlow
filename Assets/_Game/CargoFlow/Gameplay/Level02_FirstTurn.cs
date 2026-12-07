using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Level 02, The First Turn. 5x5. Source (0,2) East; the scanner stands on a fixed West-to-East belt at (2,2); dock
    /// DEPOT_A (4,4) accepts from West. The player builds (1,2) (3,2) (3,3) (3,4) with two straights and two corners:
    /// East through the scanner, North at (3,2), East again at (3,4).
    /// </summary>
    public static class Level02_FirstTurn
    {
        public const string LevelId = "Level02_FirstTurn";
        public const string LevelTitle = "LEVEL 02 \u2014 THE FIRST TURN";
        public const string Description = "Route the parcel through the scanner, make two turns and deliver it.";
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
                new[] { new GridPos(1, 2), new GridPos(3, 2), new GridPos(3, 3), new GridPos(3, 4) },
                2, 2);
        }

        public static BoardState CreateStartState(BoardLayout layout)
        {
            return new BoardState(layout, new[] { new ParcelState(ParcelId, DestinationId, SourceCell) });
        }

        public static LevelDefinition Definition()
        {
            return new LevelDefinition(LevelId, LevelTitle, Description, ParcelId, DestinationId,
                CreateSetup, CreateStartState, true)
                .WithLesson(new Tutorial.LessonHint(PieceKind.Corner, new GridPos(3, 2), Side.West, Side.North));
        }
    }
}
