using System.Collections.Generic;
using CargoFlow.Simulation;

namespace CargoFlow.Tests
{
    /// <summary>Level 01 greybox data, kept in test code only: 5x5, source (0,2) East, straights (1..3,2), DEPOT_A dock at (4,2).</summary>
    internal static class Level01Fixture
    {
        public const string ParcelId = "PARCEL_001";
        public const string DestinationId = "DEPOT_A";

        public static BoardLayout CreateLayout()
        {
            return Layout(StraightEast(1), StraightEast(2), StraightEast(3));
        }

        public static BoardLayout Layout(params BeltCell[] belts)
        {
            return new BoardLayout(5, 5,
                belts,
                new[] { new SourceConfig(new GridPos(0, 2), Side.East) },
                new[] { new DockConfig(new GridPos(4, 2), DestinationId, Side.West) });
        }

        public static BeltCell StraightEast(int x)
        {
            return new BeltCell(new GridPos(x, 2), PieceKind.Straight, Side.West, Side.East);
        }

        public static BoardState CreateState()
        {
            return CreateState(CreateLayout());
        }

        public static BoardState CreateState(BoardLayout layout)
        {
            return new BoardState(layout,
                new List<ParcelState> { new ParcelState(ParcelId, DestinationId, new GridPos(0, 2)) });
        }
    }
}
