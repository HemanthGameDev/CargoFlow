using System;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;

namespace CargoFlow.Gameplay
{
    /// <summary>The levels the prototype can load.</summary>
    public enum LevelId
    {
        Level01 = 0,
        Level02FirstTurn = 1,
        Level03ChooseYourRoute = 2,
        Level04TheCrossroad = 3,
        Level05TwoDoors = 4,
        Level06SideRoad = 5,
        Level07SortItOut = 6,
        Level08RushHour = 7
    }

    /// <summary>
    /// What Plan Mode needs to know about one level: its texts, its plan data, its start state and one rule of play.
    /// Built from the hard-coded level factories; a data asset can replace them later without changing the users.
    /// </summary>
    public sealed class LevelDefinition
    {
        public string Id { get; }
        public string Title { get; }
        public string Subtitle { get; }
        public string ParcelId { get; }
        /// <summary>Every parcel on the board; only a test board has more than the one.</summary>
        public System.Collections.Generic.IReadOnlyList<string> ParcelIds { get; }
        public string DestinationId { get; }
        /// <summary>A parcel the simulation cannot move on is drawn falling off its belt before the result is shown.</summary>
        public bool DropsLostParcels { get; }

        private readonly Func<PlanSetup> _setup;
        private readonly Func<BoardLayout, BoardState> _start;

        public LevelDefinition(string id, string title, string subtitle, string parcelId, string destinationId,
            Func<PlanSetup> setup, Func<BoardLayout, BoardState> start, bool dropsLostParcels, string[] parcelIds = null)
        {
            Id = id;
            Title = title;
            Subtitle = subtitle;
            ParcelId = parcelId;
            ParcelIds = parcelIds ?? new[] { parcelId };
            DestinationId = destinationId;
            _setup = setup;
            _start = start;
            DropsLostParcels = dropsLostParcels;
        }

        public BuildPlan CreatePlan() { return new BuildPlan(_setup()); }

        public BoardState CreateStartState(BoardLayout layout) { return _start(layout); }

        public static LevelDefinition Of(LevelId id)
        {
            switch (id)
            {
                case LevelId.Level01: return Level01PlanFactory.Definition();
                case LevelId.Level02FirstTurn: return Level02_FirstTurn.Definition();
                case LevelId.Level03ChooseYourRoute: return Level03_ChooseYourRoute.Definition();
                case LevelId.Level04TheCrossroad: return Level04_TheCrossroad.Definition();
                case LevelId.Level05TwoDoors: return Level05_TwoDoors.Definition();
                case LevelId.Level06SideRoad: return Level06_SideRoad.Definition();
                case LevelId.Level07SortItOut: return Level07_SortItOut.Definition();
                case LevelId.Level08RushHour: return Level08_RushHour.Definition();
                default: throw new ArgumentOutOfRangeException(nameof(id));
            }
        }
    }
}
