using System.Collections.Generic;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using UnityEngine;

namespace CargoFlow.Gameplay
{
    /// <summary>What is connected to the diverter's two ways out on the technical test board.</summary>
    public enum DiverterBenchCase
    {
        OnlyLeftConnected = 0,
        OnlyRightConnected = 1,
        BothConnectedLeftDelivers = 2,
        BothConnectedRightDelivers = 3,
        BothDeliver = 4,
        BothDeadEnds = 5,
        NothingConnected = 6,
        /// <summary>Sorting: a manifest of A, B, A; the receiver on the LEFT takes type A (two of them), the one on the
        /// RIGHT type B. Solved by the diverter rule A LEFT, B RIGHT.</summary>
        SortTwoTypes = 7
    }

    /// <summary>
    /// The developer test board for the diverter, on the scene root of Scenes/Dev/CargoFlowDiverterTest. It is NOT a
    /// level: it is not in LevelId, has no progression and is not meant for players. Pick the case in the Inspector and
    /// press Play.
    ///
    /// 5x5. Source (0,2) East, the scanner on a fixed belt at (2,2), a receiver at (4,3) and another at (4,1), both
    /// taking the parcel from the West. Build a straight on (1,2) and the diverter, entered from the West, on (3,2): its
    /// LEFT is then North and its RIGHT South. The case decides which fixed belts stand on (3,3) and (3,1).
    /// SortTwoTypes feeds typed parcels from a queue to typed receivers, so the diverter is placed with a sorting rule.
    /// </summary>
    public sealed class DiverterTestBench : MonoBehaviour
    {
        [SerializeField] private DiverterBenchCase testCase = DiverterBenchCase.BothDeliver;

        public const string ParcelId = "PARCEL_001";
        public const string DestinationId = "DEPOT_A";
        public static readonly string[] SortParcelIds = { "PARCEL_001", "PARCEL_002", "PARCEL_003" };

        public static readonly GridPos SourceCell = new GridPos(0, 2);
        public static readonly GridPos FeedCell = new GridPos(1, 2);
        public static readonly GridPos ScannerCell = new GridPos(2, 2);
        public static readonly GridPos DiverterCell = new GridPos(3, 2);
        public static readonly GridPos LeftCell = new GridPos(3, 3);
        public static readonly GridPos RightCell = new GridPos(3, 1);
        public static readonly GridPos LeftDockCell = new GridPos(4, 3);
        public static readonly GridPos RightDockCell = new GridPos(4, 1);

        public DiverterBenchCase Case
        {
            get => testCase;
            set => testCase = value;
        }

        public LevelDefinition Definition() { return Definition(testCase); }

        public static LevelDefinition Definition(DiverterBenchCase which)
        {
            bool sorting = which == DiverterBenchCase.SortTwoTypes;
            return new LevelDefinition("Dev_DiverterBench_" + which, "DIVERTER TEST BENCH",
                sorting ? "Developer test: send type A LEFT and type B RIGHT." : "Developer test: " + which + ".",
                ParcelId, DestinationId, () => CreateSetup(which),
                sorting ? (System.Func<BoardLayout, BoardState>)CreateSortStartState : CreateStartState, true,
                sorting ? SortParcelIds : null);
        }

        public static PlanSetup CreateSetup(DiverterBenchCase which)
        {
            var belts = new List<BeltCell> { new BeltCell(ScannerCell, PieceKind.Straight, Side.West, Side.East) };
            var toLeftDock = new BeltCell(LeftCell, PieceKind.Corner, Side.South, Side.East);
            var leftDeadEnd = new BeltCell(LeftCell, PieceKind.Straight, Side.South, Side.North);
            var toRightDock = new BeltCell(RightCell, PieceKind.Corner, Side.North, Side.East);
            var rightDeadEnd = new BeltCell(RightCell, PieceKind.Straight, Side.North, Side.South);
            switch (which)
            {
                case DiverterBenchCase.OnlyLeftConnected: belts.Add(toLeftDock); break;
                case DiverterBenchCase.OnlyRightConnected: belts.Add(toRightDock); break;
                case DiverterBenchCase.BothConnectedLeftDelivers: belts.Add(toLeftDock); belts.Add(rightDeadEnd); break;
                case DiverterBenchCase.BothConnectedRightDelivers: belts.Add(leftDeadEnd); belts.Add(toRightDock); break;
                case DiverterBenchCase.BothDeliver: belts.Add(toLeftDock); belts.Add(toRightDock); break;
                case DiverterBenchCase.BothDeadEnds: belts.Add(leftDeadEnd); belts.Add(rightDeadEnd); break;
                case DiverterBenchCase.SortTwoTypes: belts.Add(toLeftDock); belts.Add(toRightDock); break;
            }
            var buildable = new List<GridPos> { FeedCell, DiverterCell };
            foreach (GridPos cell in new[] { LeftCell, RightCell })
                if (!belts.Exists(belt => belt.Position == cell)) buildable.Add(cell);
            if (which == DiverterBenchCase.SortTwoTypes)
                return new PlanSetup(5, 5,
                    new[] { new SourceConfig(SourceCell, Side.East) },
                    new[]
                    {
                        new DockConfig(LeftDockCell, DestinationId, Side.West, 2, new[] { PackageCatalogue.A }),
                        new DockConfig(RightDockCell, DestinationId, Side.West, 1, new[] { PackageCatalogue.B })
                    },
                    belts, null, buildable, 1, 1, false, diverterCount: 1,
                    packageTypes: new[] { PackageCatalogue.A, PackageCatalogue.B });
            return new PlanSetup(5, 5,
                new[] { new SourceConfig(SourceCell, Side.East) },
                new[]
                {
                    new DockConfig(LeftDockCell, DestinationId, Side.West),
                    new DockConfig(RightDockCell, DestinationId, Side.West)
                },
                belts, null, buildable, 1, 1, false, diverterCount: 1);
        }

        public static BoardState CreateStartState(BoardLayout layout)
        {
            return new BoardState(layout, new[] { new ParcelState(ParcelId, DestinationId, SourceCell) });
        }

        /// <summary>The SortTwoTypes manifest: A, B, A from the one source, released in that order.</summary>
        public static BoardState CreateSortStartState(BoardLayout layout)
        {
            return Manifest.CreateStart(layout, new[]
            {
                new ManifestEntry(1, SortParcelIds[0], PackageCatalogue.A, DestinationId),
                new ManifestEntry(2, SortParcelIds[1], PackageCatalogue.B, DestinationId),
                new ManifestEntry(3, SortParcelIds[2], PackageCatalogue.A, DestinationId)
            });
        }
    }
}
