using System.Collections.Generic;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;

namespace CargoFlow.Tests
{
    /// <summary>
    /// Level 01 planning data, kept in test code only: 5x5, source (0,2) East, dock (4,2) DEPOT_A accepting West,
    /// buildable (1,2) (2,2) (3,2). Optionally adds a wall at (2,3) and a Corner inventory for rotation tests.
    /// </summary>
    internal static class PlanningLevel01Fixture
    {
        public static readonly GridPos Wall = new GridPos(2, 3);

        public static PlanSetup CreateSetup(int straight = 3, int corner = 0)
        {
            return new PlanSetup(5, 5,
                new[] { new SourceConfig(new GridPos(0, 2), Side.East) },
                new[] { new DockConfig(new GridPos(4, 2), Level01Fixture.DestinationId, Side.West) },
                null,
                new[] { Wall },
                new[] { new GridPos(1, 2), new GridPos(2, 2), new GridPos(3, 2) },
                straight, corner);
        }

        public static BuildPlan CreatePlan(int straight = 3, int corner = 0)
        {
            return new BuildPlan(CreateSetup(straight, corner));
        }

        public static BoardState CreateParcelState(BoardLayout layout)
        {
            return new BoardState(layout, new List<ParcelState>
            {
                new ParcelState(Level01Fixture.ParcelId, Level01Fixture.DestinationId, new GridPos(0, 2))
            });
        }
    }
}
