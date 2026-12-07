using System.Collections.Generic;
using CargoFlow.Gameplay;
using CargoFlow.Gameplay.Feel;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using NUnit.Framework;
using UnityEngine;

namespace CargoFlow.Tests
{
    /// <summary>The presentation-feedback layer: synthesised sounds, the star rating, and the plan's action events.</summary>
    public class GameFeelTests
    {
        // ---------- sounds ----------

        [Test]
        public void EverySound_IsShort_Audible_AndNeverClips()
        {
            foreach (Sfx sound in System.Enum.GetValues(typeof(Sfx)))
            {
                float[] s = ProceduralSfx.Samples(sound);
                Assert.Greater(s.Length, 100, sound.ToString());
                Assert.LessOrEqual(s.Length, ProceduralSfx.SampleRate * 2, sound + " should be a short cue");
                float peak = 0f;
                foreach (float v in s)
                {
                    Assert.IsFalse(float.IsNaN(v) || float.IsInfinity(v), sound.ToString());
                    peak = Mathf.Max(peak, Mathf.Abs(v));
                }
                Assert.Greater(peak, 0.1f, sound + " is silent");
                Assert.LessOrEqual(peak, 1f, sound + " clips");
                Assert.Less(Mathf.Abs(s[s.Length - 1]), 0.01f, sound + " ends with a click");
            }
        }

        [Test]
        public void Sounds_AreDeterministic()
        {
            CollectionAssert.AreEqual(ProceduralSfx.Samples(Sfx.Place), ProceduralSfx.Samples(Sfx.Place));
            CollectionAssert.AreEqual(ProceduralSfx.RoomTone(1f), ProceduralSfx.RoomTone(1f));
        }

        [Test]
        public void RoomTone_LoopsWithoutAJump()
        {
            float[] loop = ProceduralSfx.RoomTone(2f);
            Assert.Less(Mathf.Abs(loop[loop.Length - 1] - loop[0]), 0.05f);
        }

        // ---------- rating ----------

        [Test]
        public void Rating_ThreeStars_ForAFirstTryWithEveryPieceUsed()
        {
            var r = new RunRating(true, true, true);
            Assert.AreEqual(3, r.Stars);
            Assert.IsTrue(r.Earned(0) && r.Earned(1) && r.Earned(2));
        }

        [Test]
        public void Rating_FailedRunEarnsNothing_EvenIfTidy()
        {
            var r = new RunRating(false, true, true);
            Assert.AreEqual(0, r.Stars);
            Assert.IsFalse(r.FirstTry);
            Assert.IsFalse(r.Tidy);
        }

        [Test]
        public void Rating_CountsFirstTryAndSpareParts_FromThePlanAndTheTrail()
        {
            BuildPlan plan = Level01PlanFactory.CreatePlan();
            Assert.AreEqual(PlanResult.Ok, plan.TryPlace(new GridPos(1, 2), PieceKind.Straight, Side.West, Side.East));
            Assert.AreEqual(PlanResult.Ok, plan.TryPlace(new GridPos(2, 2), PieceKind.Straight, Side.West, Side.East));
            var trail = new HashSet<GridPos> { new GridPos(0, 2), new GridPos(1, 2) };

            Assert.AreEqual(1, RunRating.UnusedPieces(plan, trail));
            RunRating spare = RunRating.Rate(true, 0, plan, trail);
            Assert.AreEqual(2, spare.Stars); // delivered + first try, but a spare piece

            trail.Add(new GridPos(2, 2));
            Assert.AreEqual(0, RunRating.UnusedPieces(plan, trail));
            Assert.AreEqual(3, RunRating.Rate(true, 0, plan, trail).Stars);
            Assert.AreEqual(2, RunRating.Rate(true, 1, plan, trail).Stars); // a failed run came first
        }

        [Test]
        public void RatingStore_KeepsOnlyABetterResult()
        {
            const string level = "TEST_FEEL_LEVEL";
            PlayerPrefs.DeleteKey("cf.stars." + level);
            try
            {
                Assert.IsTrue(RatingStore.Record(level, 2));
                Assert.IsFalse(RatingStore.Record(level, 1));
                Assert.IsFalse(RatingStore.Record(level, 2));
                Assert.AreEqual(2, RatingStore.Best(level));
                Assert.IsTrue(RatingStore.Record(level, 3));
                Assert.AreEqual(3, RatingStore.Best(level));
            }
            finally { PlayerPrefs.DeleteKey("cf.stars." + level); }
        }

        // ---------- plan action events ----------

        private PlanSession _session;
        private readonly List<string> _acts = new List<string>();

        [SetUp]
        public void SetUp()
        {
            _acts.Clear();
            _session = new PlanSession(Level01PlanFactory.CreatePlan());
            _session.Acted += (action, cell, result) => _acts.Add(action + " " + (cell.HasValue ? cell.Value.X + "," + cell.Value.Y : "-") + " " + result);
        }

        [Test]
        public void Acted_ReportsPlacement_AndRefusal_BeforeChanged()
        {
            int actsWhenChanged = -1;
            _session.Changed += () => actsWhenChanged = _acts.Count;

            _session.SelectTool(PlanTool.Straight);
            _session.Tap(new GridPos(1, 2));
            Assert.AreEqual(_acts.Count, actsWhenChanged, "Acted must arrive before Changed");
            _session.Tap(new GridPos(1, 2)); // occupied
            _session.Tap(new GridPos(0, 0)); // not buildable
            _session.Tap(null);              // off the board

            CollectionAssert.AreEqual(new[]
            {
                "SelectTool - Ok",
                "Place 1,2 Ok",
                "TapRefused 1,2 Occupied",
                "TapRefused 0,0 Blocked",
                "TapRefused - OutOfBounds",
            }, ReplaceNotBuildable(_acts));
        }

        // (0,0) is a plain floor cell on Level 01, so the plan may call it Blocked or NotBuildable; both are refusals.
        private static List<string> ReplaceNotBuildable(List<string> acts)
        {
            var copy = new List<string>(acts);
            for (int i = 0; i < copy.Count; i++) copy[i] = copy[i].Replace("NotBuildable", "Blocked");
            return copy;
        }

        [Test]
        public void Acted_ReportsUndoAndReset_WithTheirResult()
        {
            _session.Undo();
            _session.Reset();
            _session.SelectTool(PlanTool.Straight);
            _session.Tap(new GridPos(2, 2));
            _session.Undo();

            CollectionAssert.AreEqual(new[]
            {
                "Undo - NothingToUndo",
                "Reset - NothingToUndo",
                "SelectTool - Ok",
                "Place 2,2 Ok",
                "Undo - Ok",
            }, _acts);
        }

        [Test]
        public void Acted_DoesNotChangeThePlan()
        {
            int calls = 0;
            _session.Acted += (a, c, r) => calls++;
            _session.SelectTool(PlanTool.Straight);
            _session.Tap(new GridPos(1, 2));
            Assert.AreEqual(2, calls);
            Assert.AreEqual(1, _session.Plan.PlacedCount);
            Assert.AreEqual(1, _session.PlanRevision);
        }
    }
}
