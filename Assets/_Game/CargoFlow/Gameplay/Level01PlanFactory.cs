using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Hard-coded Level 01 data for the Plan Mode prototype: 5x5, source (0,2) East, dock DEPOT_A (4,2) accepting West,
    /// buildable (1,2) (2,2) (3,2), three Straight belts. Temporary: replaced by level definitions loaded from data later.
    /// Kept out of the simulation assembly on purpose.
    /// </summary>
    public static class Level01PlanFactory
    {
        public const string LevelTitle = "LEVEL 01  -  First Delivery";
        public const string ParcelId = "PARCEL_001";
        public const string DestinationId = "DEPOT_A";

        public static readonly GridPos SourceCell = new GridPos(0, 2);

        public static PlanSetup CreateSetup()
        {
            return new PlanSetup(5, 5,
                new[] { new SourceConfig(SourceCell, Side.East) },
                new[] { new DockConfig(new GridPos(4, 2), DestinationId, Side.West) },
                null,
                null,
                new[] { new GridPos(1, 2), new GridPos(2, 2), new GridPos(3, 2) },
                3, 0);
        }

        public static BuildPlan CreatePlan()
        {
            return new BuildPlan(CreateSetup());
        }

        public static LevelDefinition Definition()
        {
            return new LevelDefinition("Level01_FirstDelivery", LevelTitle,
                "Lay belts from the machine to the depot.",
                ParcelId, DestinationId, CreateSetup, CreateStartState, false);
        }

        /// <summary>The parcel's starting state on a layout produced by the plan, for running the simulation.</summary>
        public static BoardState CreateStartState(BoardLayout layout)
        {
            return new BoardState(layout, new[] { new ParcelState(ParcelId, DestinationId, SourceCell) });
        }
    }
}
