using System.Collections.Generic;
using System.Linq;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using NUnit.Framework;

namespace CargoFlow.Tests
{
    /// <summary>Chapters 2 and 3, written as data: every level is solvable by its own solution and fails without it.</summary>
    public class AuthoredLevelsTests
    {
        public static IEnumerable<LevelId> Authored => AuthoredLevels.Specs.Select(s => s.Level);

        private static RunSession Run(LevelDefinition level, BuildPlan plan)
        {
            var run = new RunSession(level.CreateStartState(plan.ToLayout()));
            for (int i = 0; i < 300 && run.State == RunState.Running; i++) run.Step();
            Assert.AreNotEqual(RunState.AwaitingChoice, run.State, "nobody should be asked");
            Assert.AreNotEqual(RunState.Running, run.State, "the run ends");
            return run;
        }

        [TestCaseSource(nameof(Authored))]
        public void Level_IsWonByItsSolution_AndEveryParcelReachesADepotThatTakesIt(LevelId id)
        {
            LevelSpec spec = AuthoredLevels.Spec(id);
            LevelDefinition level = LevelDefinition.Of(id);
            RunSession run = Run(level, spec.SolvedPlan());
            Assert.AreEqual(RunState.Won, run.State, id + ": " + run.LastResult?.Outcome + " " + run.LastResult?.Rejection + " at " + run.LastResult?.Cell + " -> " + run.LastResult?.Target + " parcel " + run.LastResult?.ParcelId);
            Assert.IsTrue(run.Ledger.AllDelivered);
            Assert.AreEqual(spec.Manifest.Length, run.Ledger.Total);
        }

        [TestCaseSource(nameof(Authored))]
        public void Level_IsNotWonWithNothingBuilt(LevelId id)
        {
            LevelDefinition level = LevelDefinition.Of(id);
            Assert.AreEqual(RunState.Failed, Run(level, level.CreatePlan()).State);
        }

        [TestCaseSource(nameof(Authored))]
        public void Level_SolutionUsesEveryPieceInTheTray_SoAllThreeStarsCanBeEarned(LevelId id)
        {
            BuildPlan plan = AuthoredLevels.Spec(id).SolvedPlan();
            foreach (PieceKind kind in System.Enum.GetValues(typeof(PieceKind)))
                Assert.AreEqual(0, plan.GetRemaining(kind), id + " leaves a " + kind);
        }

        [TestCaseSource(nameof(Authored))]
        public void Level_WithSorting_FailsIfTheRulesAreLeftAlone(LevelId id)
        {
            LevelSpec spec = AuthoredLevels.Spec(id);
            if (spec.Sorts.Length == 0) Assert.Pass("no sorting");
            var plan = new BuildPlan(spec.CreateSetup());
            foreach (SolutionStep step in spec.Solution) plan.TryPlace(step.Cell, step.Kind, step.Entry, step.Exit);
            Assert.AreEqual(RunState.Failed, Run(LevelDefinition.Of(id), plan).State, "the sorting is the puzzle");
        }

        [Test]
        public void Catalogue_HasFourChapters_InOrder_WithUniqueIdsAndScenes()
        {
            IReadOnlyList<LevelCatalogue.Entry> levels = LevelCatalogue.Levels;
            Assert.AreEqual(25, levels.Count);
            for (int i = 0; i < levels.Count; i++)
            {
                Assert.AreEqual(i + 1, levels[i].Number);
                Assert.AreEqual(levels[i].Id, LevelDefinition.Of(levels[i].Level).Id, "catalogue and definition agree");
                if (i > 0) Assert.GreaterOrEqual(levels[i].Chapter, levels[i - 1].Chapter, "chapters never go back");
            }
            Assert.AreEqual(8, levels.Count(e => e.Chapter == 1), "chapter 1: one new piece per level");
            Assert.AreEqual(5, levels.Count(e => e.Chapter == 2));
            Assert.AreEqual(4, levels.Count(e => e.Chapter == 3));
            Assert.AreEqual(8, levels.Count(e => e.Chapter == 4));
            Assert.AreEqual(levels.Count, levels.Select(e => e.Id).Distinct().Count());
            Assert.AreEqual(levels.Count, levels.Select(e => e.Scene).Distinct().Count());
            Assert.AreEqual("Rough Floors", LevelCatalogue.ChapterName(3));
            Assert.AreEqual("The Big Floor", LevelCatalogue.ChapterName(4));
        }

        [Test]
        public void ChapterFour_UsesTheWholeFloor_WithBarriersDrumsAndCones_AndFewUndos()
        {
            List<LevelSpec> four = AuthoredLevels.Specs.Where(s => s.Chapter == 4).ToList();
            Assert.AreEqual(8, four.Count);
            var looks = new HashSet<ObstacleLook>();
            foreach (LevelSpec spec in four)
            {
                Assert.AreEqual(7, spec.Width, spec.Id + " is 7 wide");
                Assert.AreEqual(5, spec.Height, spec.Id);
                Assert.IsTrue(spec.UndoLimit.HasValue, spec.Id);
                PlanSetup setup = spec.CreateSetup();
                Assert.AreEqual(7, setup.Width);
                Assert.IsNotEmpty(spec.Obstacles.ToList(), spec.Id);
                foreach (GridPos cell in spec.Obstacles)
                {
                    Assert.IsTrue(setup.IsObstacle(cell), spec.Id + " " + cell);
                    Assert.IsFalse(setup.IsBuildable(cell));
                    looks.Add(spec.LookOf(cell));
                }
                Assert.AreEqual(spec.Obstacles.Count(), spec.Obstacles.Distinct().Count(), spec.Id + ": one look per cell");
                // everything on the board, nothing off it
                foreach (GridPos cell in spec.Obstacles.Concat(spec.Solution.Select(st => st.Cell)))
                    Assert.IsTrue(cell.X >= 0 && cell.X < 7 && cell.Y >= 0 && cell.Y < 5, spec.Id + " " + cell);
            }
            CollectionAssert.IsSupersetOf(looks, new[] { ObstacleLook.Barrier, ObstacleLook.Drums, ObstacleLook.Cones, ObstacleLook.Crates });
            Assert.GreaterOrEqual(four.Count(s => s.PlanSeconds.HasValue), 5, "most have a clock");
        }

        [Test]
        public void LookOf_NamesEachObstacle_AndCratesByDefault()
        {
            LevelSpec spec = AuthoredLevels.Spec(LevelId.Level25FullHouse);
            Assert.AreEqual(ObstacleLook.Crates, spec.LookOf(new GridPos(4, 3)));
            Assert.AreEqual(ObstacleLook.Drums, spec.LookOf(new GridPos(1, 1)));
            Assert.AreEqual(ObstacleLook.Barrier, spec.LookOf(new GridPos(2, 1)));
            Assert.AreEqual(ObstacleLook.Cones, spec.LookOf(new GridPos(0, 2)));
        }

        [Test]
        public void ChapterThree_HasCrates_AndLimitedUndos()
        {
            foreach (LevelSpec spec in AuthoredLevels.Specs.Where(s => s.Chapter == 3))
            {
                Assert.IsNotEmpty(spec.Crates, spec.Id);
                Assert.IsTrue(spec.UndoLimit.HasValue, spec.Id);
                PlanSetup setup = spec.CreateSetup();
                foreach (GridPos crate in spec.Crates)
                {
                    Assert.IsTrue(setup.IsObstacle(crate), spec.Id + " " + crate);
                    Assert.IsFalse(setup.IsBuildable(crate));
                }
            }
            Assert.IsTrue(AuthoredLevels.Specs.Any(s => s.PlanSeconds.HasValue), "some levels have a planning clock");
            Assert.IsFalse(AuthoredLevels.Specs.Where(s => s.Chapter < 3).Any(s => s.PlanSeconds.HasValue || s.UndoLimit.HasValue),
                "no clock or undo limit before chapter 3");
        }

        [Test]
        public void TitlesCarryTheMapNumber()
        {
            Assert.AreEqual("LEVEL 09 — LONG HAUL", AuthoredLevels.Spec(LevelId.Level09LongHaul).Title);
            Assert.AreEqual("LEVEL 9", Gameplay.PlanHud.ShortTitle(AuthoredLevels.Spec(LevelId.Level09LongHaul).Title));
        }
    }
}
