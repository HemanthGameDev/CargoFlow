using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Level 04, The Crossroad. 5x5, with the source (0,2) East and the scanner on a fixed West-to-East belt at (2,2) as
    /// before, and dock DEPOT_A on (4,0) accepting from West. Two short belts are part of the level and lead nowhere:
    /// north from (3,3) and east from (4,2).
    ///
    /// The player may build on (1,2), (3,2), (3,1), (3,0) with two straights, one corner and one cross-junction.
    /// Intended route: straight (1,2), cross-junction (3,2) entered from the West, straight (3,1) down its right-hand
    /// side, corner (3,0) out to the East. With the junction on (3,2) both fixed belts hang off it, straight ahead and to
    /// the left, so an unfinished right-hand side asks which way to go. The route turns twice and there is one corner, so
    /// the junction has to make one of the turns.
    /// </summary>
    public static class Level04_TheCrossroad
    {
        public const string LevelId = "Level04_TheCrossroad";
        public const string LevelTitle = "LEVEL 04 — THE CROSSROAD";
        public const string Description = "Guide the parcel through the four-way junction and deliver it.";
        public const string ParcelId = "PARCEL_001";
        public const string DestinationId = "DEPOT_A";

        public static readonly GridPos SourceCell = new GridPos(0, 2);
        public static readonly GridPos ScannerCell = new GridPos(2, 2);
        public static readonly GridPos DockCell = new GridPos(4, 0);
        public static readonly GridPos NorthStubCell = new GridPos(3, 3);
        public static readonly GridPos EastStubCell = new GridPos(4, 2);

        public static PlanSetup CreateSetup()
        {
            return new PlanSetup(5, 5,
                new[] { new SourceConfig(SourceCell, Side.East) },
                new[] { new DockConfig(DockCell, DestinationId, Side.West) },
                new[]
                {
                    new BeltCell(ScannerCell, PieceKind.Straight, Side.West, Side.East),
                    new BeltCell(NorthStubCell, PieceKind.Straight, Side.South, Side.North),
                    new BeltCell(EastStubCell, PieceKind.Straight, Side.West, Side.East)
                },
                null,
                new[] { new GridPos(1, 2), new GridPos(3, 2), new GridPos(3, 1), new GridPos(3, 0) },
                2, 1, false, 0, 1);
        }

        public static BoardState CreateStartState(BoardLayout layout)
        {
            return new BoardState(layout, new[] { new ParcelState(ParcelId, DestinationId, SourceCell) });
        }

        public static LevelDefinition Definition()
        {
            return new LevelDefinition(LevelId, LevelTitle, Description, ParcelId, DestinationId,
                CreateSetup, CreateStartState, true)
                .WithLesson(new Tutorial.LessonHint(PieceKind.CrossJunction, new GridPos(3, 2), Side.West, Side.East));
        }
    }
}
