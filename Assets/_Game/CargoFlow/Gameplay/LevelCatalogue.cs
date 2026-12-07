using System;
using System.Collections.Generic;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// The levels in the order a player meets them, with the scene each is played in, and the rules of the journey: the
    /// first level is always open, and each later one opens once the one before it has been delivered (any star).
    /// Stars come from a lookup (RatingStore.Best in the game) so the rules can be tested without saved data.
    /// </summary>
    public static class LevelCatalogue
    {
        /// <summary>The scene with the level map, where the game starts and a player returns to.</summary>
        public const string HomeScene = "CargoFlowHome";
        public const int MaxStars = 3;

        public sealed class Entry
        {
            public Entry(int number, LevelId level, string id, string name, string scene, int chapter = 1)
            {
                Chapter = chapter;
                Number = number;
                Level = level;
                Id = id;
                Name = name;
                Scene = scene;
            }

            /// <summary>1-based, as the map shows it.</summary>
            public int Number { get; }
            public LevelId Level { get; }
            /// <summary>The level's stable ID, the key its stars are saved under.</summary>
            public string Id { get; }
            /// <summary>A short name for the map.</summary>
            public string Name { get; }
            public string Scene { get; }
            /// <summary>1 Learn the Ropes, 2 On the Job, 3 Rough Floors.</summary>
            public int Chapter { get; }
        }

        /// <summary>The chapters' names, by chapter number (1-based).</summary>
        public static readonly string[] ChapterNames = { "", "Learn the Ropes", "On the Job", "Rough Floors", "The Big Floor" };

        public static string ChapterName(int chapter)
        {
            return chapter > 0 && chapter < ChapterNames.Length ? ChapterNames[chapter] : "Chapter " + chapter;
        }

        private static readonly Entry[] Order =
        {
            new Entry(1, LevelId.Level01, "Level01_FirstDelivery", "First Delivery", "CargoFlowPrototype_LifecycleTest"),
            new Entry(2, LevelId.Level02FirstTurn, Level02_FirstTurn.LevelId, "The First Turn", "CargoFlowCornerLevel"),
            new Entry(3, LevelId.Level03ChooseYourRoute, Level03_ChooseYourRoute.LevelId, "Choose Your Route", "CargoFlowTJunctionLevel"),
            new Entry(4, LevelId.Level04TheCrossroad, Level04_TheCrossroad.LevelId, "The Crossroad", "CargoFlowCrossJunctionLevel"),
            new Entry(5, LevelId.Level05TwoDoors, Level05_TwoDoors.LevelId, "Two Doors", "CargoFlowLevel05_TwoDoors"),
            new Entry(6, LevelId.Level06SideRoad, Level06_SideRoad.LevelId, "Side Road", "CargoFlowLevel06_SideRoad"),
            new Entry(7, LevelId.Level07SortItOut, Level07_SortItOut.LevelId, "Sort It Out", "CargoFlowLevel07_SortItOut"),
            new Entry(8, LevelId.Level08RushHour, Level08_RushHour.LevelId, "Rush Hour", "CargoFlowLevel08_RushHour"),
            Authored(9, LevelId.Level09LongHaul),
            Authored(10, LevelId.Level10SplitShift),
            Authored(11, LevelId.Level11TwoLines),
            Authored(12, LevelId.Level12TopShelf),
            Authored(13, LevelId.Level13ThreeOfAKind),
            Authored(14, LevelId.Level14CratesInTheWay),
            Authored(15, LevelId.Level15Stockroom),
            Authored(16, LevelId.Level16RushOrder),
            Authored(17, LevelId.Level17NightShift),
            Authored(18, LevelId.Level18WideOpen),
            Authored(19, LevelId.Level19LongWayRound),
            Authored(20, LevelId.Level20SortTheFloor),
            Authored(21, LevelId.Level21MeetingPoint),
            Authored(22, LevelId.Level22ThreeBays),
            Authored(23, LevelId.Level23DetourAhead),
            Authored(24, LevelId.Level24BothEnds),
            Authored(25, LevelId.Level25FullHouse),
        };

        private static Entry Authored(int number, LevelId level)
        {
            LevelSpec spec = AuthoredLevels.Spec(level);
            return new Entry(number, level, spec.Id, spec.Name, spec.Scene, spec.Chapter);
        }

        /// <summary>The level's number on the map, or 0 for one not in the journey.</summary>
        public static int NumberOf(string levelId)
        {
            int i = IndexOf(levelId);
            return i >= 0 ? Order[i].Number : 0;
        }

        public static IReadOnlyList<Entry> Levels => Order;

        public static int Count => Order.Length;

        /// <summary>Where a level stands in the journey, or -1 for one that is not in it (a test bench).</summary>
        public static int IndexOf(string levelId)
        {
            for (int i = 0; i < Order.Length; i++)
                if (string.Equals(Order[i].Id, levelId, StringComparison.Ordinal)) return i;
            return -1;
        }

        /// <summary>The level after this one, or null after the last one and for a level not in the journey.</summary>
        public static Entry Next(string levelId)
        {
            int i = IndexOf(levelId);
            return i >= 0 && i + 1 < Order.Length ? Order[i + 1] : null;
        }

        public static bool IsUnlocked(int index, Func<string, int> stars)
        {
            if (index < 0 || index >= Order.Length) return false;
            return index == 0 || Stars(index - 1, stars) > 0;
        }

        public static int Stars(int index, Func<string, int> stars)
        {
            if (stars == null || index < 0 || index >= Order.Length) return 0;
            int got = stars(Order[index].Id);
            return got < 0 ? 0 : got > MaxStars ? MaxStars : got;
        }

        /// <summary>The level to play next: the first open one not yet delivered, or the last one once all are.</summary>
        public static int Current(Func<string, int> stars)
        {
            for (int i = 0; i < Order.Length; i++)
                if (IsUnlocked(i, stars) && Stars(i, stars) == 0) return i;
            return Order.Length - 1;
        }

        public static int TotalStars(Func<string, int> stars)
        {
            int total = 0;
            for (int i = 0; i < Order.Length; i++) total += Stars(i, stars);
            return total;
        }
    }
}
