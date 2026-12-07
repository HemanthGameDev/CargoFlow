using System.Collections.Generic;
using System.IO;
using System.Linq;
using CargoFlow.Gameplay;
using CargoFlow.Gameplay.Tutorial;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using NUnit.Framework;

namespace CargoFlow.Tests
{
    /// <summary>
    /// Every level can be solved the way a player solves it: only through the planning session's controls (pick a tool,
    /// ROTATE it, tap a cell, tap a placed diverter and flip a type's way), never by writing the plan directly. This is
    /// what caught Levels 12 and 13 (diverters/mergers but no corners): the player had no way to set a sorting rule.
    /// Also: RUN is only invited once the route really delivers (<see cref="RouteProbe"/>), and every level scene draws
    /// mergers with the owner's CF_Merger_v001 art.
    /// </summary>
    public sealed class LevelPlayabilityTests
    {
        private static IEnumerable<LevelId> SolvableLevels()
        {
            yield return LevelId.Level05TwoDoors;
            yield return LevelId.Level06SideRoad;
            yield return LevelId.Level07SortItOut;
            yield return LevelId.Level08RushHour;
            foreach (LevelSpec spec in AuthoredLevels.Specs) yield return spec.Level;
        }

        private static BuildPlan Solved(LevelId id)
        {
            switch (id)
            {
                case LevelId.Level05TwoDoors: return ChapterLevelsTests.TwoDoors();
                case LevelId.Level06SideRoad: return ChapterLevelsTests.SideRoad();
                case LevelId.Level07SortItOut: return ChapterLevelsTests.SortItOut();
                case LevelId.Level08RushHour: return ChapterLevelsTests.RushHour();
                default: return AuthoredLevels.Spec(id).SolvedPlan();
            }
        }

        private static RunSession Run(LevelDefinition level, BuildPlan plan)
        {
            var run = new RunSession(level.CreateStartState(plan.ToLayout()));
            for (int i = 0; i < 400 && run.State == RunState.Running; i++) run.Step();
            return run;
        }

        private static bool Matches(PieceKind kind, Side entry, Side exit, PlacedPiece want)
        {
            if (kind == PieceKind.Merger) return exit == want.Exit;
            if (BeltCell.IsJunctionKind(kind)) return entry == want.Entry;
            return entry == want.Entry && exit == want.Exit;
        }

        private static IEnumerable<GridPos> Cells(PlanSetup setup)
        {
            for (int x = 0; x < setup.Width; x++)
                for (int y = 0; y < setup.Height; y++)
                    yield return new GridPos(x, y);
        }

        /// <summary>Rebuilds a solved plan through the session's player controls only. Returns why it could not.</summary>
        private static string PlayIn(PlanSession session, BuildPlan solved)
        {
            PlanSetup setup = solved.Setup;
            var pending = new List<GridPos>();
            foreach (GridPos cell in Cells(setup))
            {
                PlacedPiece want = solved.GetPiece(cell), have = session.Plan.GetPiece(cell);
                if (want == null) continue;
                if (have != null && have.Kind == want.Kind && have.Entry == want.Entry && have.Exit == want.Exit) continue; // already laid
                pending.Add(cell);
            }

            // a piece may only join once its neighbour is down, so go round until nothing more can be laid
            for (int pass = 0; pass < 6 && pending.Count > 0; pass++)
            {
                foreach (GridPos cell in pending.ToArray())
                {
                    PlacedPiece want = solved.GetPiece(cell);
                    PlanTool tool = PieceLesson.ToolOf(want.Kind);
                    session.SelectTool(tool);
                    Side entry, exit;
                    session.GetOrientation(tool, out entry, out exit);
                    for (int turns = 0; turns < 8 && !Matches(want.Kind, entry, exit, want); turns++)
                    {
                        session.RotateTool();
                        session.GetOrientation(tool, out entry, out exit);
                    }
                    if (!Matches(want.Kind, entry, exit, want)) return want.Kind + " cannot be turned to " + want.Entry + "->" + want.Exit;
                    if (session.Tap(cell) == TapOutcome.Placed) pending.Remove(cell);
                }
            }
            if (pending.Count > 0) return "could not lay " + string.Join(", ", pending) + ": " + session.Message;

            session.SelectTool(PlanTool.None);
            foreach (GridPos cell in Cells(setup))
            {
                PlacedPiece want = solved.GetPiece(cell);
                if (want == null || want.Sort == null) continue;
                foreach (string type in session.PackageTypes)
                {
                    SortTurn? target = want.Sort.TurnFor(type);
                    if (!target.HasValue || session.Plan.GetPiece(cell).Sort.TurnFor(type) == target) continue;
                    if (session.SelectedPiece != cell && session.Tap(cell) != TapOutcome.Selected)
                        return "the diverter on " + cell + " cannot be selected: " + session.Message;
                    if (session.FlipSort(type) != PlanResult.Ok) return "type " + type + " cannot be flipped: " + session.Message;
                }
                session.ClearSelection();
            }
            return null;
        }

        [TestCaseSource(nameof(SolvableLevels))]
        public void Level_CanBeWon_UsingOnlyThePlayersControls(LevelId id)
        {
            LevelDefinition level = LevelDefinition.Of(id);
            var session = new PlanSession(level.CreatePlan()) { UndoLimit = level.UndoLimit };
            string problem = PlayIn(session, Solved(id));
            Assert.IsNull(problem, id + ": " + problem);
            RunSession run = Run(level, session.Plan);
            Assert.AreEqual(RunState.Won, run.State, id + ": " + run.LastResult?.Outcome + " " + run.LastResult?.Rejection + " at " + run.LastResult?.Cell);
        }

        [TestCaseSource(nameof(SolvableLevels))]
        public void Level_WithShapedPieces_GetsTheFullToolSet(LevelId id)
        {
            var session = new PlanSession(LevelDefinition.Of(id).CreatePlan());
            Assert.IsTrue(session.OffersShapes, id + " hands out more than straights");
            Assert.IsTrue(session.EditsPlacedPieces, id + ": placed pieces (and diverter rules) can be edited");
        }

        [Test]
        public void StraightOnlyLevel_KeepsTheSimpleToolSet()
        {
            var session = new PlanSession(Level01PlanFactory.CreatePlan());
            Assert.IsFalse(session.OffersShapes);
            Assert.IsFalse(session.EditsPlacedPieces);
        }

        [TestCaseSource(nameof(SolvableLevels))]
        public void RouteProbe_IsReadyForTheSolution_NotForNothingOrAHalfRoute(LevelId id)
        {
            LevelDefinition level = LevelDefinition.Of(id);
            Assert.IsTrue(RouteProbe.Delivers(level, Solved(id)), id + ": the intended solution delivers");
            Assert.IsFalse(RouteProbe.Delivers(level, level.CreatePlan()), id + ": nothing built");
        }

        [Test]
        public void RouteProbe_FollowsThePlan_AsItChanges()
        {
            LevelDefinition level = LevelDefinition.Of(LevelId.Level12TopShelf);
            var session = new PlanSession(level.CreatePlan());
            var probe = new RouteProbe(session, level);
            Assert.IsFalse(probe.Ready);
            Assert.IsNull(PlayIn(session, Solved(LevelId.Level12TopShelf)));
            Assert.IsTrue(probe.Ready, "built and sorted: ready to run");
            session.Undo(); // the last action was the B rule
            Assert.IsFalse(probe.Ready, "without the B rule, B goes to the A depot");
        }

        [Test]
        public void Lesson_PointsAtRun_OnlyWhenTheRouteDelivers()
        {
            LevelDefinition level = LevelDefinition.Of(LevelId.Level07SortItOut);
            var session = new PlanSession(level.CreatePlan());
            bool ready = false;
            var lesson = new PieceLesson(session, level.Lesson.Value, () => ready);
            BuildPlan solved = ChapterLevelsTests.SortItOut(sortB: false); // every piece laid, B not yet sent RIGHT
            Assert.IsNull(PlayIn(session, solved));
            Assert.AreEqual(LessonStage.SelectSorter, lesson.Evaluate(PlayMode.Plan, RunState.Running, false));

            // the hint is satisfied but the route still fails: no hand on RUN
            Assert.IsNull(PlayIn(session, ChapterLevelsTests.SortItOut()));
            ready = false;
            Assert.AreEqual(LessonStage.FinishRoute, lesson.Evaluate(PlayMode.Plan, RunState.Running, false));
            StringAssert.Contains("Check where each belt points", lesson.Caption(LessonStage.FinishRoute));
            ready = true;
            Assert.AreEqual(LessonStage.PressRun, lesson.Evaluate(PlayMode.Plan, RunState.Running, false));
        }

        private const string MergerPrefabGuid = "3a53d88db927e7747957f2c6ad3ea41d"; // PF_CF_Merger (CF_Merger_v001.fbx)

        private static IEnumerable<LevelId> SceneLevels()
        {
            return LevelCatalogue.Levels.Where(e => (int)e.Level >= (int)LevelId.Level05TwoDoors).Select(e => e.Level);
        }

        [TestCaseSource(nameof(SceneLevels))]
        public void LevelScene_DrawsMergersWithTheMergerArt(LevelId id)
        {
            string path = "Assets/_Game/CargoFlow/Scenes/Levels/" + LevelCatalogue.Levels.First(e => e.Level == id).Scene + ".unity";
            Assert.IsTrue(File.Exists(path), path);
            string scene = File.ReadAllText(path);
            StringAssert.Contains("mergerPrefab: {fileID: ", scene);
            StringAssert.Contains("guid: " + MergerPrefabGuid, scene, id + " uses PF_CF_Merger, not the procedural stand-in");
        }
    }
}
