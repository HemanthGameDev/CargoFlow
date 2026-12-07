using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Level 07, Sort It Out: the diverter sorts by package. 5x5, source (0,2) East releasing A, B, B, A in that order,
    /// the scanner on a fixed West-to-East belt at (2,2), a receiver for type A in the far corner (4,4) and one for type
    /// B in the near corner (4,0), both entered from the West and taking two parcels each.
    ///
    /// The player has three straights, two corners and one diverter, which on this level carries a sorting rule (every
    /// type starts LEFT). Intended route: straight (1,2), the diverter on (3,2) entered from the West (LEFT is then North,
    /// RIGHT South), straight (3,3) and corner (3,4) up to A, straight (3,1) and corner (3,0) down to B, and the rule
    /// changed to send B RIGHT.
    /// </summary>
    public static class Level07_SortItOut
    {
        public const string LevelId = "Level07_SortItOut";
        public const string LevelTitle = "LEVEL 07 — SORT IT OUT";
        public const string Description = "Sort with the diverter: A to A, B to B.";
        public const string DestinationId = "DEPOT_A";
        public static readonly string[] ParcelIds = { "PARCEL_001", "PARCEL_002", "PARCEL_003", "PARCEL_004" };

        public static readonly GridPos SourceCell = new GridPos(0, 2);
        public static readonly GridPos ScannerCell = new GridPos(2, 2);
        public static readonly GridPos DiverterCell = new GridPos(3, 2);
        public static readonly GridPos ADockCell = new GridPos(4, 4);
        public static readonly GridPos BDockCell = new GridPos(4, 0);

        public static PlanSetup CreateSetup()
        {
            return new PlanSetup(5, 5,
                new[] { new SourceConfig(SourceCell, Side.East) },
                new[]
                {
                    new DockConfig(ADockCell, DestinationId, Side.West, 2, new[] { PackageCatalogue.A }),
                    new DockConfig(BDockCell, DestinationId, Side.West, 2, new[] { PackageCatalogue.B })
                },
                new[] { new BeltCell(ScannerCell, PieceKind.Straight, Side.West, Side.East) },
                null,
                new[]
                {
                    new GridPos(1, 2), DiverterCell, new GridPos(3, 3), new GridPos(3, 4), new GridPos(3, 1), new GridPos(3, 0),
                    new GridPos(1, 1), new GridPos(1, 3), new GridPos(2, 1), new GridPos(2, 3)
                },
                3, 2, false, diverterCount: 1, packageTypes: new[] { PackageCatalogue.A, PackageCatalogue.B });
        }

        public static BoardState CreateStartState(BoardLayout layout)
        {
            return Manifest.CreateStart(layout, new[]
            {
                new ManifestEntry(1, ParcelIds[0], PackageCatalogue.A, DestinationId),
                new ManifestEntry(2, ParcelIds[1], PackageCatalogue.B, DestinationId),
                new ManifestEntry(3, ParcelIds[2], PackageCatalogue.B, DestinationId),
                new ManifestEntry(4, ParcelIds[3], PackageCatalogue.A, DestinationId)
            });
        }

        public static LevelDefinition Definition()
        {
            return new LevelDefinition(LevelId, LevelTitle, Description, ParcelIds[0], DestinationId,
                CreateSetup, CreateStartState, true, ParcelIds)
                .WithLesson(new Tutorial.LessonHint(PieceKind.Diverter, DiverterCell, Side.West, Side.East, PackageCatalogue.B, SortTurn.Right));
        }
    }
}
