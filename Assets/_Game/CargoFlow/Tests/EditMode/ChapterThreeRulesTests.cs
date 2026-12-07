using System.Collections.Generic;
using System.Linq;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using NUnit.Framework;
using UnityEngine;

namespace CargoFlow.Tests
{
    /// <summary>The rules chapter 3 adds: few undos, a planning clock and crates in the way.</summary>
    public class ChapterThreeRulesTests
    {
        private static PlanSession Session(int? undoLimit)
        {
            var cells = new List<GridPos>();
            for (int x = 0; x < 5; x++)
                for (int y = 0; y < 5; y++) cells.Add(new GridPos(x, y));
            var session = new PlanSession(new BuildPlan(new PlanSetup(5, 5, null, null, null, null, cells, 25, 25)))
            {
                UndoLimit = undoLimit
            };
            session.SelectTool(PlanTool.Straight);
            return session;
        }

        private static void Lay(PlanSession session, int x, int y)
        {
            session.SelectTool(PlanTool.Straight);
            session.Tap(new GridPos(x, y));
        }

        // ---------- undo limit ----------

        [Test]
        public void Unlimited_UndoKeepsWorking_AndShowsNoCount()
        {
            PlanSession session = Session(null);
            for (int i = 0; i < 5; i++) Lay(session, i, 0);
            for (int i = 0; i < 5; i++) Assert.AreEqual(PlanResult.Ok, session.Undo());
            Assert.IsNull(session.UndosLeft);
            Assert.AreEqual(0, session.UndosUsed);
        }

        [Test]
        public void Limited_UndoCountsDown_ThenIsRefused_AndThePlanIsKept()
        {
            PlanSession session = Session(2);
            for (int i = 0; i < 4; i++) Lay(session, i, 0);
            Assert.AreEqual(4, session.Plan.PlacedCount);

            Assert.AreEqual(PlanResult.Ok, session.Undo());
            Assert.AreEqual(1, session.UndosLeft);
            StringAssert.Contains("1 undo left", session.Message);
            Assert.AreEqual(PlanResult.Ok, session.Undo());
            Assert.AreEqual(0, session.UndosLeft);

            Assert.AreEqual(PlanResult.NoUndosLeft, session.Undo());
            Assert.AreEqual(2, session.Plan.PlacedCount, "a refused undo changes nothing");
            StringAssert.Contains("No undos left", session.Message);
        }

        [Test]
        public void Limited_FailedUndo_CostsNothing()
        {
            PlanSession session = Session(1);
            Assert.AreNotEqual(PlanResult.Ok, session.Undo(), "nothing to undo");
            Assert.AreEqual(1, session.UndosLeft);
        }

        [Test]
        public void Limited_ResetCostsOne_AndIsRefusedAtZero()
        {
            PlanSession session = Session(1);
            Lay(session, 0, 0);
            Lay(session, 1, 0);
            session.Reset();
            Assert.AreEqual(0, session.Plan.PlacedCount);
            Assert.AreEqual(0, session.UndosLeft);

            Lay(session, 2, 2);
            session.Reset();
            Assert.AreEqual(1, session.Plan.PlacedCount, "no undos left: the plan stays");
            StringAssert.Contains("No undos left", session.Message);
        }

        [Test]
        public void Limited_ResetOfAnEmptyPlan_CostsNothing()
        {
            PlanSession session = Session(1);
            session.Reset();
            Assert.AreEqual(1, session.UndosLeft);
        }

        [Test]
        public void Refill_GivesEveryUndoBack_ForTheNextAttempt()
        {
            PlanSession session = Session(2);
            Lay(session, 0, 0);
            Lay(session, 1, 0);
            session.Undo();
            session.Undo();
            Assert.AreEqual(0, session.UndosLeft);
            session.RefillUndos();
            Assert.AreEqual(2, session.UndosLeft);
        }

        [Test]
        public void UndosLeftText_ReadsNaturally()
        {
            Assert.AreEqual("No undos left.", PlanSession.UndosLeftText(0));
            Assert.AreEqual("1 undo left.", PlanSession.UndosLeftText(1));
            Assert.AreEqual("3 undos left.", PlanSession.UndosLeftText(3));
        }

        [Test]
        public void ChapterThreeLevels_CarryTheirUndoLimitIntoTheirDefinition()
        {
            LevelDefinition level = LevelDefinition.Of(LevelId.Level15Stockroom);
            Assert.AreEqual(2, level.UndoLimit);
            Assert.AreEqual(60, level.PlanSeconds);
            Assert.IsNull(LevelDefinition.Of(LevelId.Level01).UndoLimit, "chapter 1 has no limit");
            Assert.IsNull(LevelDefinition.Of(LevelId.Level01).PlanSeconds);
        }

        [Test]
        public void LoadingSign_NamesTheChapter_AndWarnsOfTheClockOrTheUndos()
        {
            string Kicker(LevelId id)
            {
                Gameplay.UI.SceneFlow.Describe(LevelCatalogue.Levels.First(e => e.Level == id).Scene, out string kicker, out _);
                return kicker;
            }
            Assert.AreEqual("LEVEL 1  ·  CHAPTER 1", Kicker(LevelId.Level01));
            Assert.AreEqual("LEVEL 2", Kicker(LevelId.Level02FirstTurn));
            Assert.AreEqual("LEVEL 9  ·  CHAPTER 2", Kicker(LevelId.Level09LongHaul));
            Assert.AreEqual("LEVEL 14  ·  CHAPTER 3  ·  3 UNDOS", Kicker(LevelId.Level14CratesInTheWay));
            Assert.AreEqual("LEVEL 15  ·  1:00 ON THE CLOCK", Kicker(LevelId.Level15Stockroom));
        }

        // ---------- planning clock ----------

        [Test]
        public void Clock_CountsOnlyWhenTold_AndRunsOutOnce()
        {
            var clock = new PlanClock(3f);
            Assert.IsFalse(clock.Advance(5f, false), "paused");
            Assert.AreEqual(3f, clock.Remaining);
            Assert.IsFalse(clock.Advance(1f, true));
            Assert.AreEqual(2f, clock.Remaining, 1e-4f);
            Assert.IsTrue(clock.Advance(2.5f, true), "runs out on this call");
            Assert.IsTrue(clock.Expired);
            Assert.AreEqual(0f, clock.Remaining);
            Assert.IsFalse(clock.Advance(1f, true), "only once");
        }

        [Test]
        public void Clock_IgnoresNegativeTime_AndResetsFull()
        {
            var clock = new PlanClock(10f);
            clock.Advance(-4f, true);
            Assert.AreEqual(10f, clock.Remaining);
            clock.Advance(10f, true);
            clock.Reset();
            Assert.IsFalse(clock.Expired);
            Assert.AreEqual(10f, clock.Remaining);
        }

        [Test]
        public void Clock_FormatsMinutesAndSeconds_RoundingUp()
        {
            Assert.AreEqual("1:00", PlanClock.Format(60f));
            Assert.AreEqual("1:05", PlanClock.Format(64.2f));
            Assert.AreEqual("0:09", PlanClock.Format(8.01f));
            Assert.AreEqual("0:00", PlanClock.Format(0f));
            Assert.AreEqual("0:00", PlanClock.Format(-3f));
        }

        // ---------- crates ----------

        [Test]
        public void Crates_CannotBeBuiltOn()
        {
            PlanSetup setup = AuthoredLevels.Spec(LevelId.Level14CratesInTheWay).CreateSetup();
            var session = new PlanSession(new BuildPlan(setup));
            GridPos crate = new GridPos(2, 0);
            Assert.IsTrue(setup.IsObstacle(crate));
            session.SelectTool(PlanTool.Straight);
            session.Tap(crate);
            Assert.IsNull(session.Plan.GetPiece(crate));
        }

        [Test]
        public void Crates_StopAParcel_LikeAWall()
        {
            // a straight line from the source runs into the crates: the run fails, nothing is delivered through them
            LevelSpec spec = AuthoredLevels.Spec(LevelId.Level14CratesInTheWay);
            LevelDefinition level = LevelDefinition.Of(spec.Level);
            var run = new RunSession(level.CreateStartState(level.CreatePlan().ToLayout()));
            for (int i = 0; i < 300 && run.State == RunState.Running; i++) run.Step();
            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreEqual(0, run.Ledger.DeliveredCount);
        }

        [Test]
        public void Dresser_BuildsOneStackPerCrate_WithBoxesOnAPallet()
        {
            var board = new GameObject("Board").transform;
            try
            {
                PlanSetup setup = AuthoredLevels.Spec(LevelId.Level15Stockroom).CreateSetup();
                Transform root = ObstacleDresser.Dress(board, setup, 0f);
                Assert.IsNotNull(root);
                Assert.AreEqual(4, root.childCount);
                Transform stack = root.Find("Crates_2_3");
                Assert.IsNotNull(stack);
                Assert.IsNotNull(stack.Find("Pallet"));
                int boxes = 0;
                foreach (Transform child in stack) if (child.name == "Box") boxes++;
                Assert.AreEqual(3, boxes);
                GridMapper.CellCenter(new GridPos(2, 3), out float x, out float z);
                Assert.AreEqual(x, stack.position.x, 1e-4f);
                Assert.AreEqual(z, stack.position.z, 1e-4f);
                Assert.IsNull(stack.GetComponentInChildren<Collider>(), "decoration only: no colliders to catch taps");
            }
            finally
            {
                Object.DestroyImmediate(board.gameObject);
            }
        }

        [Test]
        public void Dresser_PlacesTheBlenderModels_PaintedInThePalette_WithoutColliders()
        {
            var board = new GameObject("Board").transform;
            try
            {
                LevelSpec spec = AuthoredLevels.Spec(LevelId.Level25FullHouse);
                Transform root = ObstacleDresser.Dress(board, spec.CreateSetup(), 0f, spec.LookOf);
                Assert.AreEqual(spec.Obstacles.Count(), root.childCount);
                Transform drums = root.Find("Drums_1_1"), barrier = root.Find("Barrier_2_1"), cones = root.Find("Cones_0_2");
                Assert.IsNotNull(drums, "the oil drums model");
                Assert.IsNotNull(barrier, "the barrier model");
                Assert.IsNotNull(cones, "the cones model");
                Assert.IsNotNull(root.Find("Crates_4_3"), "crates stay crates");
                GridMapper.CellCenter(new GridPos(2, 1), out float x, out float z);
                Assert.AreEqual(x, barrier.position.x, 1e-4f);
                Assert.AreEqual(z, barrier.position.z, 1e-4f);
                Assert.IsNull(root.GetComponentInChildren<Collider>(), "decoration only");
                foreach (Renderer r in barrier.GetComponentsInChildren<Renderer>())
                    foreach (Material m in r.sharedMaterials)
                        StringAssert.StartsWith("CF_Obstacle_", m.name, "painted with the game's own material, not the imported one");
            }
            finally
            {
                Object.DestroyImmediate(board.gameObject);
            }
        }

        [Test]
        public void Palette_ReadsTheModelsMaterialNames()
        {
            Assert.AreEqual((Color)new Color32(0xF2, 0xC2, 0x30, 0xFF), ObstacleDresser.Paint("CF_Obs_Yellow"));
            Assert.AreEqual((Color)new Color32(0x23, 0x39, 0x3B, 0xFF), ObstacleDresser.Paint("CF_Obs_Ink (Instance)"));
            Assert.AreEqual(Color.white, ObstacleDresser.Paint("Something else"));
            Assert.IsNull(ObstacleDresser.ModelName(ObstacleLook.Crates));
            foreach (ObstacleLook look in new[] { ObstacleLook.Barrier, ObstacleLook.Drums, ObstacleLook.Cones })
                Assert.IsNotNull(Resources.Load<GameObject>(ObstacleDresser.ModelFolder + ObstacleDresser.ModelName(look)), look + " model is in Resources");
        }

        [Test]
        public void Dresser_DoesNothing_WithoutCrates()
        {
            var board = new GameObject("Board").transform;
            try
            {
                Assert.IsNull(ObstacleDresser.Dress(board, AuthoredLevels.Spec(LevelId.Level09LongHaul).CreateSetup(), 0f));
                Assert.AreEqual(0, board.childCount);
            }
            finally
            {
                Object.DestroyImmediate(board.gameObject);
            }
        }
    }
}
