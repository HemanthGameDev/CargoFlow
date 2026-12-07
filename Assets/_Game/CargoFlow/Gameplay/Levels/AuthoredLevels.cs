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

        public PlanSetup CreateSetup()
        {
            var taken = new HashSet<GridPos>(Sources.Select(s => s.Position).Concat(Docks.Select(d => d.Position))
                .Concat(Fixed.Select(b => b.Position)).Concat(Crates));
            var buildable = new List<GridPos>();
            for (int x = 0; x < Size; x++)
                for (int y = 0; y < Size; y++)
                    if (!taken.Contains(new GridPos(x, y))) buildable.Add(new GridPos(x, y));
            return new PlanSetup(Size, Size, Sources, Docks, Fixed, Crates, buildable, Straights, Corners, false,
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
    /// Chapters 2 and 3, written as data. Chapter 1 (levels 1–8) teaches one piece per level and keeps its own classes.
    /// Chapter 2 "On the Job" puts the pieces together; chapter 3 "Rough Floors" adds crates in the way, a few undos only,
    /// and a planning clock on some levels.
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
