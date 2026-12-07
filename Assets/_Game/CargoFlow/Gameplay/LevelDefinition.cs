using System;
using CargoFlow.Gameplay.Tutorial;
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
        Level08RushHour = 7,
        Level09LongHaul = 8,
        Level10SplitShift = 9,
        Level11TwoLines = 10,
        Level12TopShelf = 11,
        Level13ThreeOfAKind = 12,
        Level14CratesInTheWay = 13,
        Level15Stockroom = 14,
        Level16RushOrder = 15,
        Level17NightShift = 16,
        Level18WideOpen = 17,
        Level19LongWayRound = 18,
        Level20SortTheFloor = 19,
        Level21MeetingPoint = 20,
        Level22ThreeBays = 21,
        Level23DetourAhead = 22,
        Level24BothEnds = 23,
        Level25FullHouse = 24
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

        /// <summary>How many undos a plan may use on this level; null is unlimited (chapter 3 limits them).</summary>
        public int? UndoLimit { get; internal set; }

        /// <summary>Seconds to plan before the shift starts by itself; null is no clock.</summary>
        public int? PlanSeconds { get; internal set; }

        /// <summary>Where the level's new piece goes, for its hand-guided lesson; null on a level that brings in nothing new.</summary>
        public LessonHint? Lesson { get; private set; }

        /// <summary>Sets <see cref="Lesson"/>; returns this definition.</summary>
        public LevelDefinition WithLesson(LessonHint hint)
        {
            Lesson = hint;
            return this;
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
                default: return AuthoredLevels.Definition(id);
            }
        }
    }
}
