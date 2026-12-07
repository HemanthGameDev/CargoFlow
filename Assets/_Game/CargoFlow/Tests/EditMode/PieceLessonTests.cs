using CargoFlow.Gameplay;
using CargoFlow.Gameplay.Tutorial;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using NUnit.Framework;

namespace CargoFlow.Tests
{
    /// <summary>The first chapter's hand-guided lessons: one per new piece, each following the player and never stuck.</summary>
    public class PieceLessonTests
    {
        private static LessonStage Plan(PieceLesson lesson) { return lesson.Evaluate(PlayMode.Plan, RunState.Stopped, false); }

        [TestCase(LevelId.Level02FirstTurn, PieceKind.Corner)]
        [TestCase(LevelId.Level03ChooseYourRoute, PieceKind.TJunction)]
        [TestCase(LevelId.Level04TheCrossroad, PieceKind.CrossJunction)]
        [TestCase(LevelId.Level05TwoDoors, PieceKind.Diverter)]
        [TestCase(LevelId.Level06SideRoad, PieceKind.Merger)]
        [TestCase(LevelId.Level07SortItOut, PieceKind.Diverter)]
        public void EveryPieceLevel_HasALesson_ForItsNewPiece_OnABuildableSpot(LevelId id, PieceKind kind)
        {
            LevelDefinition level = LevelDefinition.Of(id);
            Assert.IsTrue(level.Lesson.HasValue, id + " teaches its piece");
            LessonHint hint = level.Lesson.Value;
            Assert.AreEqual(kind, hint.Kind);
            BuildPlan plan = level.CreatePlan();
            Assert.IsTrue(plan.Setup.IsBuildable(hint.Cell), "the hand points at a spot the piece can go");
            Assert.AreEqual(PlanResult.Ok, plan.TryPlace(hint.Cell, hint.Kind, hint.Entry, hint.Exit), "and it fits there that way round");
        }

        [Test]
        public void Level01And08_TeachNoNewPiece()
        {
            Assert.IsFalse(LevelDefinition.Of(LevelId.Level01).Lesson.HasValue);
            Assert.IsFalse(LevelDefinition.Of(LevelId.Level08RushHour).Lesson.HasValue);
        }

        [Test]
        public void CornerLesson_PointsAtTheTool_ThenRotate_ThenTheSpot_ThenLetsThePlayerFinish()
        {
            LevelDefinition level = LevelDefinition.Of(LevelId.Level02FirstTurn);
            var session = new PlanSession(level.CreatePlan());
            var lesson = new PieceLesson(session, level.Lesson.Value);

            Assert.AreEqual(LessonStage.PickPiece, Plan(lesson));
            StringAssert.EndsWith("CornerButton", lesson.TargetButton);

            session.SelectTool(PlanTool.Corner);
            if (Plan(lesson) == LessonStage.PlacePiece) session.RotateTool(); // turn it away from the right way first
            Assert.AreEqual(LessonStage.TurnPiece, Plan(lesson), "facing another way, the hand points at ROTATE");
            StringAssert.EndsWith("RotateButton", lesson.TargetButton);

            for (int i = 0; i < PlanSession.CornerOrientations && Plan(lesson) == LessonStage.TurnPiece; i++) session.RotateTool();
            Assert.AreEqual(LessonStage.PlacePiece, Plan(lesson));
            Assert.AreEqual(level.Lesson.Value.Cell, lesson.TargetCell);
            Assert.IsNull(lesson.TargetButton);

            Assert.AreEqual(TapOutcome.Placed, session.Tap(level.Lesson.Value.Cell));
            Assert.AreEqual(LessonStage.FinishRoute, Plan(lesson));
            Assert.IsNull(lesson.TargetCell, "no hand while the player lays the rest");
        }

        [Test]
        public void SortingLesson_AsksToSelectTheDiverter_ThenToFlipTheType()
        {
            LevelDefinition level = LevelDefinition.Of(LevelId.Level07SortItOut);
            LessonHint hint = level.Lesson.Value;
            var session = new PlanSession(level.CreatePlan());
            var lesson = new PieceLesson(session, hint);
            session.SelectTool(PlanTool.Diverter);
            for (int i = 0; i < 4 && Plan(lesson) == LessonStage.TurnPiece; i++) session.RotateTool();
            Assert.AreEqual(LessonStage.PlacePiece, Plan(lesson));
            session.Tap(hint.Cell);
            session.SelectTool(PlanTool.None);

            Assert.AreEqual(LessonStage.SelectSorter, Plan(lesson));
            Assert.AreEqual(hint.Cell, lesson.TargetCell);
            session.Tap(hint.Cell);
            Assert.AreEqual(LessonStage.SetSort, Plan(lesson));
            StringAssert.EndsWith("SortRow/Sort_B", lesson.TargetButton);
            Assert.AreEqual(PlanResult.Ok, session.FlipSort("B"));
            Assert.AreEqual(LessonStage.FinishRoute, Plan(lesson));
        }

        [Test]
        public void PieceLaidElsewhere_StopsPointing_InsteadOfGettingStuck()
        {
            LevelDefinition level = LevelDefinition.Of(LevelId.Level03ChooseYourRoute);
            LessonHint hint = level.Lesson.Value;
            var session = new PlanSession(level.CreatePlan());
            var lesson = new PieceLesson(session, hint);
            BuildPlan plan = session.Plan;
            GridPos elsewhere = default(GridPos);
            bool found = false;
            for (int x = 0; x < plan.Setup.Width && !found; x++)
            for (int y = 0; y < plan.Setup.Height && !found; y++)
            {
                var cell = new GridPos(x, y);
                if (cell == hint.Cell || !plan.Setup.IsBuildable(cell)) continue;
                if (plan.TryPlace(cell, hint.Kind, hint.Entry, hint.Exit) == PlanResult.Ok) { elsewhere = cell; found = true; }
            }
            Assert.IsTrue(found);
            Assert.AreEqual(0, plan.GetRemaining(hint.Kind));
            Assert.AreEqual(LessonStage.FinishRoute, Plan(lesson));
            Assert.IsNull(lesson.TargetCell);
            Assert.IsNull(lesson.TargetButton);
        }

        [Test]
        public void Run_WatchThenTryAgainOrDone()
        {
            LevelDefinition level = LevelDefinition.Of(LevelId.Level02FirstTurn);
            var lesson = new PieceLesson(new PlanSession(level.CreatePlan()), level.Lesson.Value);
            Assert.AreEqual(LessonStage.Watch, lesson.Evaluate(PlayMode.Run, RunState.Running, false));
            Assert.AreEqual(LessonStage.TryAgain, lesson.Evaluate(PlayMode.Run, RunState.Failed, true));
            Assert.AreEqual(LessonStage.Done, lesson.Evaluate(PlayMode.Run, RunState.Won, true));
            Assert.AreEqual(LessonStage.Done, lesson.Evaluate(PlayMode.Plan, RunState.Stopped, false), "done stays done");
        }

        [Test]
        public void EveryStage_HasACaption()
        {
            LevelDefinition level = LevelDefinition.Of(LevelId.Level07SortItOut);
            var lesson = new PieceLesson(new PlanSession(level.CreatePlan()), level.Lesson.Value);
            foreach (LessonStage stage in System.Enum.GetValues(typeof(LessonStage)))
                Assert.IsNotEmpty(lesson.Caption(stage), stage.ToString());
        }

        [Test]
        public void Spotlight_TakesInTheWholeTarget()
        {
            var target = new UnityEngine.Rect(100f, 100f, 200f, 120f);
            float radius = TutorialOverlay.SpotRadius(target);
            Assert.Greater(radius, 100f, "wider than half the target");
            Assert.IsNotNull(TutorialOverlay.SpotSprite);
        }
    }
}
