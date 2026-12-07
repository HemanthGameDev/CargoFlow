using System;
using System.Collections.Generic;
using System.Linq;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;

namespace CargoFlow.Gameplay
{
    /// <summary>One placement of the intended solution (for tests, the validator and hints).</summary>
    public readonly struct SolutionStep
    {
        public SolutionStep(PieceKind kind, int x, int y, Side entry, Side exit)
        {
            Kind = kind;
            Cell = new GridPos(x, y);
            Entry = entry;
            Exit = exit;
        }

        public PieceKind Kind { get; }
        public GridPos Cell { get; }
        public Side Entry { get; }
        public Side Exit { get; }
    }

    /// <summary>A sorting rule change of the intended solution.</summary>
    public readonly struct SolutionSort
    {
        public SolutionSort(int x, int y, string type, SortTurn turn)
        {
            Cell = new GridPos(x, y);
            Type = type;
            Turn = turn;
        }

        public GridPos Cell { get; }
        public string Type { get; }
        public SortTurn Turn { get; }
    }

    /// <summary>What stands on an obstacle cell. Every look follows the same rule (not buildable, stops a parcel).</summary>
    public enum ObstacleLook
    {
        /// <summary>Stock boxes on a pallet (copies of the level's own parcel model).</summary>
        Crates = 0,
        /// <summary>A striped safety barrier on A-frame legs (Blender model CF_Obstacle_Barrier_v001).</summary>
        Barrier = 1,
        /// <summary>Three oil drums on a pallet (CF_Obstacle_Drums_v001).</summary>
        Drums = 2,
        /// <summary>Traffic cones with a striped bar (CF_Obstacle_Cones_v001).</summary>
        Cones = 3
    }

    /// <summary>
    /// A level written as data: the board, the pieces in the tray, the manifest, the chapter's rules (crates, a limited
    /// number of undos, a planning clock) and the intended solution, which the tests play through the real simulation.
    /// Every empty cell that is not a crate can be built on, so a level is a puzzle of pieces, not of highlighted cells.
    /// </summary>
    public sealed class LevelSpec
    {
        public LevelId Level;
        public string Id, Name, Goal, Scene;
        public int Chapter;
        public SourceConfig[] Sources;
        public DockConfig[] Docks;
        public BeltCell[] Fixed = new BeltCell[0];
        /// <summary>The fixed belt the scanner stands on, if any.</summary>
        public GridPos? Scanner;
        public GridPos[] Crates = new GridPos[0];
        /// <summary>More obstacles, with other looks; the same rule as crates.</summary>
        public GridPos[] Barriers = new GridPos[0], Drums = new GridPos[0], Cones = new GridPos[0];
        /// <summary>The board's size in cells. Chapter 4 uses the whole floor of the room: 7 wide.</summary>
        public int Width = Size, Height = Size;
        public int Straights, Corners, TJunctions, Crosses, Diverters, Mergers;
        public string[] Types;
        public ManifestEntry[] Manifest;
        public SolutionStep[] Solution;
        public SolutionSort[] Sorts = new SolutionSort[0];
        /// <summary>How many undos a plan may use; null is unlimited.</summary>
        public int? UndoLimit;
        /// <summary>Seconds to plan before the shift starts by itself; null is no clock.</summary>
        public int? PlanSeconds;

        public const int Size = 5;

        /// <summary>Every obstacle cell, whatever it looks like.</summary>
        public IEnumerable<GridPos> Obstacles => Crates.Concat(Barriers).Concat(Drums).Concat(Cones);

        /// <summary>What stands on this obstacle cell (crates for any cell not listed elsewhere).</summary>
        public ObstacleLook LookOf(GridPos cell)
        {
            if (Barriers.Contains(cell)) return ObstacleLook.Barrier;
            if (Drums.Contains(cell)) return ObstacleLook.Drums;
            if (Cones.Contains(cell)) return ObstacleLook.Cones;
            return ObstacleLook.Crates;
        }

        public PlanSetup CreateSetup()
        {
            GridPos[] obstacles = Obstacles.ToArray();
            var taken = new HashSet<GridPos>(Sources.Select(s => s.Position).Concat(Docks.Select(d => d.Position))
                .Concat(Fixed.Select(b => b.Position)).Concat(obstacles));
            var buildable = new List<GridPos>();
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                    if (!taken.Contains(new GridPos(x, y))) buildable.Add(new GridPos(x, y));
            return new PlanSetup(Width, Height, Sources, Docks, Fixed, obstacles, buildable, Straights, Corners, false,
                TJunctions, Crosses, Diverters, Mergers, Types);
        }

        public BoardState CreateStartState(BoardLayout layout) { return CargoFlow.Simulation.Manifest.CreateStart(layout, Manifest); }

        public string Title => "LEVEL " + LevelCatalogue.NumberOf(Id).ToString("00") + " — " + Name.ToUpperInvariant();

        public LevelDefinition Definition()
        {
            string[] ids = Manifest.OrderBy(m => m.Sequence).Select(m => m.ParcelId).ToArray();
            var definition = new LevelDefinition(Id, Title, Goal, ids[0], Docks[0].DestinationId, CreateSetup, CreateStartState,
                true, ids);
            definition.UndoLimit = UndoLimit;
            definition.PlanSeconds = PlanSeconds;
            return definition;
        }

        /// <summary>The intended solution as a plan (the tests run it).</summary>
        public BuildPlan SolvedPlan()
        {
            var plan = new BuildPlan(CreateSetup());
            foreach (SolutionStep step in Solution)
            {
                PlanResult r = plan.TryPlace(step.Cell, step.Kind, step.Entry, step.Exit);
                if (r != PlanResult.Ok) throw new InvalidOperationException(Id + ": " + step.Kind + " on " + step.Cell + " " + r);
            }
            foreach (SolutionSort sort in Sorts)
            {
                PlanResult r = plan.TrySetSort(sort.Cell, sort.Type, sort.Turn);
                if (r != PlanResult.Ok) throw new InvalidOperationException(Id + ": sort " + sort.Type + " on " + sort.Cell + " " + r);
            }
            return plan;
        }
    }

    /// <summary>
    /// Chapters 2 to 4, written as data. Chapter 1 (levels 1–8) teaches one piece per level and keeps its own classes.
    /// Chapter 2 "On the Job" puts the pieces together; chapter 3 "Rough Floors" adds crates in the way, a few undos only,
    /// and a planning clock on some levels; chapter 4 "The Big Floor" opens the whole floor of the room (7 x 5) with
    /// barriers, oil drums and cones in the way.
    /// </summary>
    public static class AuthoredLevels
    {
        private const string Depot = "DEPOT_A";
        private static readonly string A = PackageCatalogue.A, B = PackageCatalogue.B, C = PackageCatalogue.C;

        private static SolutionStep S(int x, int y, Side entry, Side exit) { return new SolutionStep(PieceKind.Straight, x, y, entry, exit); }
        private static SolutionStep K(int x, int y, Side entry, Side exit) { return new SolutionStep(PieceKind.Corner, x, y, entry, exit); }
        private static SolutionStep D(int x, int y, Side entry) { return new SolutionStep(PieceKind.Diverter, x, y, entry, entry.Opposite()); }
        private static SolutionStep M(int x, int y, Side output) { return new SolutionStep(PieceKind.Merger, x, y, output.Opposite(), output); }
        private static GridPos P(int x, int y) { return new GridPos(x, y); }

        private static ManifestEntry[] Parcels(params (string type, string source)[] items)
        {
            var list = new ManifestEntry[items.Length];
            for (int i = 0; i < items.Length; i++)
                list[i] = new ManifestEntry(i + 1, "PARCEL_" + (i + 1).ToString("000"), items[i].type, Depot, items[i].source);
            return list;
        }

        private static readonly LevelSpec[] All =
        {
            // ---------------- Chapter 2: On the Job ----------------
            new LevelSpec
            {
                Level = LevelId.Level09LongHaul, Id = "Level09_LongHaul", Name = "Long Haul", Chapter = 2,
                Scene = "CargoFlowLevel09_LongHaul",
                Goal = "Snake the belt through the scanner to the far depot.",
                Sources = new[] { new SourceConfig(P(0, 0), Side.East) },
                Docks = new[] { new DockConfig(P(4, 4), Depot, Side.West, 2) },
                Fixed = new[] { new BeltCell(P(2, 2), PieceKind.Straight, Side.South, Side.North) },
                Scanner = P(2, 2),
                Straights = 4, Corners = 2,
                Manifest = Parcels((null, null), (null, null)),
                Solution = new[]
                {
                    S(1, 0, Side.West, Side.East), K(2, 0, Side.West, Side.North), S(2, 1, Side.South, Side.North),
                    S(2, 3, Side.South, Side.North), K(2, 4, Side.South, Side.East), S(3, 4, Side.West, Side.East)
                }
            },
            new LevelSpec
            {
                Level = LevelId.Level10SplitShift, Id = "Level10_SplitShift", Name = "Split Shift", Chapter = 2,
                Scene = "CargoFlowLevel10_SplitShift",
                Goal = "A goes up to the A depot, B down to the B depot.",
                Sources = new[] { new SourceConfig(P(2, 0), Side.North) },
                Docks = new[]
                {
                    new DockConfig(P(0, 4), Depot, Side.East, 2, new[] { A }),
                    new DockConfig(P(4, 0), Depot, Side.West, 2, new[] { B })
                },
                Fixed = new[] { new BeltCell(P(2, 1), PieceKind.Straight, Side.South, Side.North) },
                Scanner = P(2, 1),
                Straights = 2, Corners = 4, Diverters = 1, Types = new[] { A, B },
                Manifest = Parcels((A, null), (B, null), (B, null), (A, null)),
                Solution = new[]
                {
                    D(2, 2, Side.South),
                    K(1, 2, Side.East, Side.North), S(1, 3, Side.South, Side.North), K(1, 4, Side.South, Side.West),
                    K(3, 2, Side.West, Side.South), S(3, 1, Side.North, Side.South), K(3, 0, Side.North, Side.East)
                },
                Sorts = new[] { new SolutionSort(2, 2, B, SortTurn.Right) }
            },
            new LevelSpec
            {
                Level = LevelId.Level11TwoLines, Id = "Level11_TwoLines", Name = "Two Lines", Chapter = 2,
                Scene = "CargoFlowLevel11_TwoLines",
                Goal = "Join both lines with the merger and bring every parcel home.",
                Sources = new[] { new SourceConfig(P(0, 4), Side.East, "WEST"), new SourceConfig(P(4, 4), Side.West, "EAST") },
                Docks = new[] { new DockConfig(P(4, 1), Depot, Side.West, 4) },
                Fixed = new[] { new BeltCell(P(2, 2), PieceKind.Straight, Side.North, Side.South) },
                Scanner = P(2, 2),
                Straights = 4, Corners = 1, Mergers = 1,
                Manifest = Parcels((null, "WEST"), (null, "EAST"), (null, "WEST"), (null, "EAST")),
                Solution = new[]
                {
                    S(1, 4, Side.West, Side.East), S(3, 4, Side.East, Side.West), M(2, 4, Side.South),
                    S(2, 3, Side.North, Side.South), K(2, 1, Side.North, Side.East), S(3, 1, Side.West, Side.East)
                }
            },
            new LevelSpec
            {
                Level = LevelId.Level12TopShelf, Id = "Level12_TopShelf", Name = "Top Shelf", Chapter = 2,
                Scene = "CargoFlowLevel12_TopShelf",
                Goal = "Merge both lines, then sort A and B along the top shelf.",
                Sources = new[] { new SourceConfig(P(0, 3), Side.East, "WEST"), new SourceConfig(P(4, 3), Side.West, "EAST") },
                Docks = new[]
                {
                    new DockConfig(P(0, 4), Depot, Side.East, 2, new[] { A }),
                    new DockConfig(P(4, 4), Depot, Side.West, 2, new[] { B })
                },
                Straights = 4, Diverters = 1, Mergers = 1, Types = new[] { A, B },
                Manifest = Parcels((A, "WEST"), (B, "EAST"), (B, "WEST"), (A, "EAST")),
                Solution = new[]
                {
                    S(1, 3, Side.West, Side.East), S(3, 3, Side.East, Side.West), M(2, 3, Side.North),
                    D(2, 4, Side.South), S(1, 4, Side.East, Side.West), S(3, 4, Side.West, Side.East)
                },
                Sorts = new[] { new SolutionSort(2, 4, B, SortTurn.Right) }
            },
            new LevelSpec
            {
                Level = LevelId.Level13ThreeOfAKind, Id = "Level13_ThreeOfAKind", Name = "Three of a Kind", Chapter = 2,
                Scene = "CargoFlowLevel13_ThreeOfAKind",
                Goal = "Three types, three depots: two diverters sort them all.",
                Sources = new[] { new SourceConfig(P(0, 2), Side.East) },
                Docks = new[]
                {
                    new DockConfig(P(2, 4), Depot, Side.South, 2, new[] { A }),
                    new DockConfig(P(4, 1), Depot, Side.West, 2, new[] { B }),
                    new DockConfig(P(0, 1), Depot, Side.East, 2, new[] { C })
                },
                Fixed = new[] { new BeltCell(P(1, 2), PieceKind.Straight, Side.West, Side.East) },
                Scanner = P(1, 2),
                Straights = 3, Diverters = 2, Types = new[] { A, B, C },
                Manifest = Parcels((A, null), (B, null), (C, null), (B, null), (A, null), (C, null)),
                Solution = new[]
                {
                    D(2, 2, Side.West), S(2, 3, Side.South, Side.North),
                    D(2, 1, Side.North), S(3, 1, Side.West, Side.East), S(1, 1, Side.East, Side.West)
                },
                Sorts = new[]
                {
                    new SolutionSort(2, 2, B, SortTurn.Right), new SolutionSort(2, 2, C, SortTurn.Right),
                    new SolutionSort(2, 1, C, SortTurn.Right)
                }
            },

            // ---------------- Chapter 3: Rough Floors ----------------
            new LevelSpec
            {
                Level = LevelId.Level14CratesInTheWay, Id = "Level14_CratesInTheWay", Name = "Crates in the Way", Chapter = 3,
                Scene = "CargoFlowLevel14_CratesInTheWay",
                Goal = "Crates block the short way. Go round them - only 3 undos!",
                Sources = new[] { new SourceConfig(P(0, 0), Side.East) },
                Docks = new[] { new DockConfig(P(4, 0), Depot, Side.West, 2) },
                Crates = new[] { P(2, 0), P(2, 1) },
                Straights = 3, Corners = 4,
                Manifest = Parcels((null, null), (null, null)),
                Solution = new[]
                {
                    K(1, 0, Side.West, Side.North), S(1, 1, Side.South, Side.North), K(1, 2, Side.South, Side.East),
                    S(2, 2, Side.West, Side.East), K(3, 2, Side.West, Side.South), S(3, 1, Side.North, Side.South),
                    K(3, 0, Side.North, Side.East)
                },
                UndoLimit = 3
            },
            new LevelSpec
            {
                Level = LevelId.Level15Stockroom, Id = "Level15_Stockroom", Name = "Stockroom", Chapter = 3,
                Scene = "CargoFlowLevel15_Stockroom",
                Goal = "Sort past the crates before the shift starts. 2 undos.",
                Sources = new[] { new SourceConfig(P(0, 4), Side.East) },
                Docks = new[]
                {
                    new DockConfig(P(4, 1), Depot, Side.West, 2, new[] { A }),
                    new DockConfig(P(0, 1), Depot, Side.East, 2, new[] { B })
                },
                Fixed = new[] { new BeltCell(P(1, 2), PieceKind.Straight, Side.North, Side.South) },
                Scanner = P(1, 2),
                Crates = new[] { P(2, 3), P(3, 3), P(2, 2), P(3, 0) },
                Straights = 3, Corners = 1, Diverters = 1, Types = new[] { A, B },
                Manifest = Parcels((A, null), (B, null), (A, null), (B, null)),
                Solution = new[]
                {
                    K(1, 4, Side.West, Side.South), S(1, 3, Side.North, Side.South), D(1, 1, Side.North),
                    S(2, 1, Side.West, Side.East), S(3, 1, Side.West, Side.East)
                },
                Sorts = new[] { new SolutionSort(1, 1, B, SortTurn.Right) },
                UndoLimit = 2, PlanSeconds = 60
            },
            new LevelSpec
            {
                Level = LevelId.Level16RushOrder, Id = "Level16_RushOrder", Name = "Rush Order", Chapter = 3,
                Scene = "CargoFlowLevel16_RushOrder",
                Goal = "Three types against the clock. 3 undos.",
                Sources = new[] { new SourceConfig(P(4, 2), Side.West) },
                Docks = new[]
                {
                    new DockConfig(P(2, 0), Depot, Side.North, 2, new[] { A }),
                    new DockConfig(P(0, 3), Depot, Side.East, 2, new[] { B }),
                    new DockConfig(P(4, 3), Depot, Side.West, 2, new[] { C })
                },
                Fixed = new[] { new BeltCell(P(3, 2), PieceKind.Straight, Side.East, Side.West) },
                Scanner = P(3, 2),
                Crates = new[] { P(1, 2), P(3, 1), P(1, 1) },
                Straights = 3, Diverters = 2, Types = new[] { A, B, C },
                Manifest = Parcels((A, null), (C, null), (B, null), (A, null), (B, null), (C, null)),
                Solution = new[]
                {
                    D(2, 2, Side.East), S(2, 1, Side.North, Side.South),
                    D(2, 3, Side.South), S(1, 3, Side.East, Side.West), S(3, 3, Side.West, Side.East)
                },
                Sorts = new[]
                {
                    new SolutionSort(2, 2, B, SortTurn.Right), new SolutionSort(2, 2, C, SortTurn.Right),
                    new SolutionSort(2, 3, C, SortTurn.Right)
                },
                UndoLimit = 3, PlanSeconds = 75
            },
            new LevelSpec
            {
                Level = LevelId.Level17NightShift, Id = "Level17_NightShift", Name = "Night Shift", Chapter = 3,
                Scene = "CargoFlowLevel17_NightShift",
                Goal = "Merge, scan and sort three types round the crates. 2 undos.",
                Sources = new[] { new SourceConfig(P(0, 4), Side.East, "WEST"), new SourceConfig(P(4, 4), Side.West, "EAST") },
                Docks = new[]
                {
                    new DockConfig(P(4, 1), Depot, Side.West, 2, new[] { A }),
                    new DockConfig(P(1, 0), Depot, Side.North, 2, new[] { B }),
                    new DockConfig(P(1, 3), Depot, Side.South, 2, new[] { C })
                },
                Fixed = new[] { new BeltCell(P(2, 2), PieceKind.Straight, Side.North, Side.South) },
                Scanner = P(2, 2),
                Crates = new[] { P(3, 2), P(3, 0), P(0, 2) },
                Straights = 5, Diverters = 2, Mergers = 1, Types = new[] { A, B, C },
                Manifest = Parcels((A, "WEST"), (B, "EAST"), (C, "WEST"), (A, "EAST"), (B, "WEST"), (C, "EAST")),
                Solution = new[]
                {
                    S(1, 4, Side.West, Side.East), S(3, 4, Side.East, Side.West), M(2, 4, Side.South),
                    S(2, 3, Side.North, Side.South), D(2, 1, Side.North), S(3, 1, Side.West, Side.East),
                    D(1, 1, Side.East), S(1, 2, Side.South, Side.North)
                },
                Sorts = new[]
                {
                    new SolutionSort(2, 1, B, SortTurn.Right), new SolutionSort(2, 1, C, SortTurn.Right),
                    new SolutionSort(1, 1, C, SortTurn.Right)
                },
                UndoLimit = 2, PlanSeconds = 90
            },

            // ---------------- Chapter 4: The Big Floor (7 x 5, the whole floor of the room) ----------------
            new LevelSpec
            {
                Level = LevelId.Level18WideOpen, Id = "Level18_WideOpen", Name = "Wide Open", Chapter = 4, Width = 7,
                Scene = "CargoFlowLevel18_WideOpen",
                Goal = "The whole floor is yours. Go round the barriers. 3 undos.",
                Sources = new[] { new SourceConfig(P(0, 2), Side.East) },
                Docks = new[] { new DockConfig(P(6, 2), Depot, Side.West, 3) },
                Barriers = new[] { P(3, 2), P(3, 1) },
                Cones = new[] { P(3, 0) },
                Straights = 3, Corners = 4,
                Manifest = Parcels((null, null), (null, null), (null, null)),
                Solution = new[]
                {
                    S(1, 2, Side.West, Side.East), K(2, 2, Side.West, Side.North), K(2, 3, Side.South, Side.East),
                    S(3, 3, Side.West, Side.East), K(4, 3, Side.West, Side.South), K(4, 2, Side.North, Side.East),
                    S(5, 2, Side.West, Side.East)
                },
                UndoLimit = 3
            },
            new LevelSpec
            {
                Level = LevelId.Level19LongWayRound, Id = "Level19_LongWayRound", Name = "Long Way Round", Chapter = 4, Width = 7,
                Scene = "CargoFlowLevel19_LongWayRound",
                Goal = "A wall of drums. Find the gap before the clock runs out. 2 undos.",
                Sources = new[] { new SourceConfig(P(0, 4), Side.East) },
                Docks = new[] { new DockConfig(P(6, 0), Depot, Side.West, 2) },
                Drums = new[] { P(3, 1), P(3, 2), P(3, 3), P(3, 4) },
                Crates = new[] { P(5, 3) },
                Straights = 7, Corners = 2,
                Manifest = Parcels((null, null), (null, null)),
                Solution = new[]
                {
                    K(1, 4, Side.West, Side.South), S(1, 3, Side.North, Side.South), S(1, 2, Side.North, Side.South),
                    S(1, 1, Side.North, Side.South), K(1, 0, Side.North, Side.East), S(2, 0, Side.West, Side.East),
                    S(3, 0, Side.West, Side.East), S(4, 0, Side.West, Side.East), S(5, 0, Side.West, Side.East)
                },
                UndoLimit = 2, PlanSeconds = 60
            },
            new LevelSpec
            {
                Level = LevelId.Level20SortTheFloor, Id = "Level20_SortTheFloor", Name = "Sort the Floor", Chapter = 4, Width = 7,
                Scene = "CargoFlowLevel20_SortTheFloor",
                Goal = "Scan, then send A up and B down. 3 undos.",
                Sources = new[] { new SourceConfig(P(0, 2), Side.East) },
                Docks = new[]
                {
                    new DockConfig(P(4, 4), Depot, Side.South, 2, new[] { A }),
                    new DockConfig(P(4, 0), Depot, Side.North, 2, new[] { B })
                },
                Fixed = new[] { new BeltCell(P(1, 2), PieceKind.Straight, Side.West, Side.East) },
                Scanner = P(1, 2),
                Barriers = new[] { P(5, 2) },
                Cones = new[] { P(2, 3), P(2, 1) },
                Drums = new[] { P(6, 2) },
                Straights = 4, Diverters = 1, Types = new[] { A, B },
                Manifest = Parcels((A, null), (B, null), (B, null), (A, null)),
                Solution = new[]
                {
                    S(2, 2, Side.West, Side.East), S(3, 2, Side.West, Side.East), D(4, 2, Side.West),
                    S(4, 3, Side.South, Side.North), S(4, 1, Side.North, Side.South)
                },
                Sorts = new[] { new SolutionSort(4, 2, B, SortTurn.Right) },
                UndoLimit = 3
            },
            new LevelSpec
            {
                Level = LevelId.Level21MeetingPoint, Id = "Level21_MeetingPoint", Name = "Meeting Point", Chapter = 4, Width = 7,
                Scene = "CargoFlowLevel21_MeetingPoint",
                Goal = "Merge both lines and bring them round the barrier. 2 undos.",
                Sources = new[] { new SourceConfig(P(0, 4), Side.East, "WEST"), new SourceConfig(P(6, 4), Side.West, "EAST") },
                Docks = new[] { new DockConfig(P(3, 0), Depot, Side.East, 4) },
                Barriers = new[] { P(3, 1) },
                Drums = new[] { P(1, 1) },
                Crates = new[] { P(5, 1) },
                Straights = 6, Corners = 3, Mergers = 1,
                Manifest = Parcels((null, "WEST"), (null, "EAST"), (null, "WEST"), (null, "EAST")),
                Solution = new[]
                {
                    S(1, 4, Side.West, Side.East), S(2, 4, Side.West, Side.East), S(5, 4, Side.East, Side.West),
                    S(4, 4, Side.East, Side.West), M(3, 4, Side.South), S(3, 3, Side.North, Side.South),
                    K(3, 2, Side.North, Side.East), K(4, 2, Side.West, Side.South), S(4, 1, Side.North, Side.South),
                    K(4, 0, Side.North, Side.West)
                },
                UndoLimit = 2, PlanSeconds = 75
            },
            new LevelSpec
            {
                Level = LevelId.Level22ThreeBays, Id = "Level22_ThreeBays", Name = "Three Bays", Chapter = 4, Width = 7,
                Scene = "CargoFlowLevel22_ThreeBays",
                Goal = "Three types, three bays, two sorters. 3 undos.",
                Sources = new[] { new SourceConfig(P(0, 2), Side.East) },
                Docks = new[]
                {
                    new DockConfig(P(3, 4), Depot, Side.South, 2, new[] { A }),
                    new DockConfig(P(1, 0), Depot, Side.North, 2, new[] { B }),
                    new DockConfig(P(6, 1), Depot, Side.West, 2, new[] { C })
                },
                Fixed = new[] { new BeltCell(P(1, 2), PieceKind.Straight, Side.West, Side.East) },
                Scanner = P(1, 2),
                Cones = new[] { P(4, 2), P(2, 3) },
                Drums = new[] { P(5, 3) },
                Barriers = new[] { P(4, 0) },
                Straights = 5, Corners = 1, Diverters = 2, Types = new[] { A, B, C },
                Manifest = Parcels((A, null), (B, null), (C, null), (C, null), (B, null), (A, null)),
                Solution = new[]
                {
                    S(2, 2, Side.West, Side.East), D(3, 2, Side.West), S(3, 3, Side.South, Side.North),
                    D(3, 1, Side.North), S(4, 1, Side.West, Side.East), S(5, 1, Side.West, Side.East),
                    S(2, 1, Side.East, Side.West), K(1, 1, Side.East, Side.South)
                },
                Sorts = new[]
                {
                    new SolutionSort(3, 2, B, SortTurn.Right), new SolutionSort(3, 2, C, SortTurn.Right),
                    new SolutionSort(3, 1, B, SortTurn.Right)
                },
                UndoLimit = 3, PlanSeconds = 90
            },
            new LevelSpec
            {
                Level = LevelId.Level23DetourAhead, Id = "Level23_DetourAhead", Name = "Detour Ahead", Chapter = 4, Width = 7,
                Scene = "CargoFlowLevel23_DetourAhead",
                Goal = "Weave between barriers and drums to the far corner. 2 undos.",
                Sources = new[] { new SourceConfig(P(0, 0), Side.East) },
                Docks = new[] { new DockConfig(P(6, 4), Depot, Side.South, 2) },
                Barriers = new[] { P(2, 0), P(2, 1), P(2, 2) },
                Drums = new[] { P(4, 4), P(4, 3), P(4, 2) },
                Cones = new[] { P(6, 1) },
                Straights = 6, Corners = 7,
                Manifest = Parcels((null, null), (null, null)),
                Solution = new[]
                {
                    K(1, 0, Side.West, Side.North), S(1, 1, Side.South, Side.North), S(1, 2, Side.South, Side.North),
                    K(1, 3, Side.South, Side.East), S(2, 3, Side.West, Side.East), K(3, 3, Side.West, Side.South),
                    S(3, 2, Side.North, Side.South), K(3, 1, Side.North, Side.East), S(4, 1, Side.West, Side.East),
                    K(5, 1, Side.West, Side.North), S(5, 2, Side.South, Side.North), K(5, 3, Side.South, Side.East),
                    K(6, 3, Side.West, Side.North)
                },
                UndoLimit = 2, PlanSeconds = 75
            },
            new LevelSpec
            {
                Level = LevelId.Level24BothEnds, Id = "Level24_BothEnds", Name = "Both Ends", Chapter = 4, Width = 7,
                Scene = "CargoFlowLevel24_BothEnds",
                Goal = "Merge, scan and send A east and B west. 2 undos.",
                Sources = new[] { new SourceConfig(P(0, 3), Side.East, "WEST"), new SourceConfig(P(6, 3), Side.West, "EAST") },
                Docks = new[]
                {
                    new DockConfig(P(6, 1), Depot, Side.West, 2, new[] { A }),
                    new DockConfig(P(0, 1), Depot, Side.East, 2, new[] { B })
                },
                Fixed = new[] { new BeltCell(P(3, 2), PieceKind.Straight, Side.North, Side.South) },
                Scanner = P(3, 2),
                Barriers = new[] { P(3, 0) },
                Cones = new[] { P(3, 4) },
                Drums = new[] { P(1, 0), P(5, 0) },
                Straights = 8, Diverters = 1, Mergers = 1, Types = new[] { A, B },
                Manifest = Parcels((A, "WEST"), (B, "EAST"), (B, "WEST"), (A, "EAST")),
                Solution = new[]
                {
                    S(1, 3, Side.West, Side.East), S(2, 3, Side.West, Side.East), S(5, 3, Side.East, Side.West),
                    S(4, 3, Side.East, Side.West), M(3, 3, Side.South), D(3, 1, Side.North),
                    S(4, 1, Side.West, Side.East), S(5, 1, Side.West, Side.East),
                    S(2, 1, Side.East, Side.West), S(1, 1, Side.East, Side.West)
                },
                Sorts = new[] { new SolutionSort(3, 1, B, SortTurn.Right) },
                UndoLimit = 2, PlanSeconds = 90
            },
            new LevelSpec
            {
                Level = LevelId.Level25FullHouse, Id = "Level25_FullHouse", Name = "Full House", Chapter = 4, Width = 7,
                Scene = "CargoFlowLevel25_FullHouse",
                Goal = "Two lines, three types, every trick on the floor. 2 undos.",
                Sources = new[] { new SourceConfig(P(0, 0), Side.East, "WEST"), new SourceConfig(P(6, 0), Side.West, "EAST") },
                Docks = new[]
                {
                    new DockConfig(P(6, 2), Depot, Side.West, 2, new[] { A }),
                    new DockConfig(P(0, 3), Depot, Side.East, 2, new[] { B }),
                    new DockConfig(P(3, 4), Depot, Side.South, 2, new[] { C })
                },
                Fixed = new[] { new BeltCell(P(3, 1), PieceKind.Straight, Side.South, Side.North) },
                Scanner = P(3, 1),
                Crates = new[] { P(4, 3), P(5, 4) },
                Drums = new[] { P(1, 1), P(5, 1) },
                Barriers = new[] { P(2, 1) },
                Cones = new[] { P(0, 2) },
                Straights = 7, Corners = 2, Diverters = 2, Mergers = 1, Types = new[] { A, B, C },
                Manifest = Parcels((A, "WEST"), (B, "EAST"), (C, "WEST"), (A, "EAST"), (B, "WEST"), (C, "EAST")),
                Solution = new[]
                {
                    S(1, 0, Side.West, Side.East), S(2, 0, Side.West, Side.East), S(5, 0, Side.East, Side.West),
                    S(4, 0, Side.East, Side.West), M(3, 0, Side.North), D(3, 2, Side.South),
                    S(4, 2, Side.West, Side.East), S(5, 2, Side.West, Side.East), K(2, 2, Side.East, Side.North),
                    D(2, 3, Side.South), S(1, 3, Side.East, Side.West), K(3, 3, Side.West, Side.North)
                },
                Sorts = new[] { new SolutionSort(3, 2, A, SortTurn.Right), new SolutionSort(2, 3, C, SortTurn.Right) },
                UndoLimit = 2, PlanSeconds = 120
            },
        };

        public static IReadOnlyList<LevelSpec> Specs => All;

        public static LevelSpec Spec(LevelId level) { return All.FirstOrDefault(s => s.Level == level); }

        public static LevelSpec Spec(string id) { return All.FirstOrDefault(s => s.Id == id); }

        public static LevelDefinition Definition(LevelId level)
        {
            LevelSpec spec = Spec(level);
            if (spec == null) throw new ArgumentOutOfRangeException(nameof(level));
            return spec.Definition();
        }
    }
}
