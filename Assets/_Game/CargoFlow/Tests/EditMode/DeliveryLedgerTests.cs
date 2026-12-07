using System.Collections.Generic;
using System.Linq;
using CargoFlow.Gameplay;
using CargoFlow.Gameplay.Feel;
using CargoFlow.Gameplay.UI;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Run;
using NUnit.Framework;
using UnityEngine;

namespace CargoFlow.Tests
{
    /// <summary>
    /// Milestone M1: the delivery ledger (what became of every parcel), the published score rules, and the ledger chips
    /// on the result cards. Uses the line board of SourceQueueTests: source (0,1) facing East, straights (1..3,1), a dock
    /// on (4,1) entered from the West; manifest A, B, A delivered on ticks 4, 6 and 8.
    /// </summary>
    public class DeliveryLedgerTests
    {
        private static readonly GridPos S = new GridPos(0, 1), Dock = new GridPos(4, 1);

        private static BoardLayout Line(int capacity = 3, Side entry = Side.West, bool withBelts = true, string[] accepts = null)
        {
            var belts = new List<BeltCell>();
            if (withBelts)
                for (int x = 1; x <= 3; x++) belts.Add(new BeltCell(new GridPos(x, 1), PieceKind.Straight, Side.West, Side.East));
            return new BoardLayout(5, 3, belts, new[] { new SourceConfig(S, Side.East) },
                new[] { new DockConfig(Dock, "DEPOT_A", entry, capacity, accepts) });
        }

        private static ManifestEntry[] Aba(string second = "DEPOT_A")
        {
            return new[]
            {
                new ManifestEntry(3, "PARCEL_003", "A", "DEPOT_A"),
                new ManifestEntry(1, "PARCEL_009", "A", "DEPOT_A"),
                new ManifestEntry(2, "PARCEL_004", "B", second)
            };
        }

        private static RunSession Play(BoardLayout layout, ManifestEntry[] manifest, int max = 40)
        {
            var run = new RunSession(Manifest.CreateStart(layout, manifest));
            for (int i = 0; i < max && run.State == RunState.Running; i++) run.Step();
            return run;
        }

        private static LedgerResult[] Results(DeliveryLedger ledger) { return ledger.Entries.Select(e => e.Result).ToArray(); }

        // ---------- The ledger ----------

        [Test]
        public void AWonRun_RecordsEveryParcelDelivered_InManifestOrder_WithItsTickAndDock()
        {
            RunSession run = Play(Line(), Aba());
            Assert.AreEqual(RunState.Won, run.State);
            DeliveryLedger ledger = run.Ledger;
            Assert.AreEqual(new[] { "PARCEL_009", "PARCEL_004", "PARCEL_003" }, ledger.Entries.Select(e => e.ParcelId).ToArray());
            Assert.AreEqual(new[] { 1, 2, 3 }, ledger.Entries.Select(e => e.Sequence).ToArray());
            Assert.AreEqual(new[] { "A", "B", "A" }, ledger.Entries.Select(e => e.PackageTypeId).ToArray());
            Assert.AreEqual(new[] { 4, 6, 8 }, ledger.Entries.Select(e => e.Tick).ToArray());
            Assert.IsTrue(ledger.Entries.All(e => e.Succeeded && e.ActualDock == "DEPOT_A" && e.AssignedDock == "DEPOT_A"));
            Assert.AreEqual(3, ledger.DeliveredCount);
            Assert.IsTrue(ledger.AllDelivered);
        }

        [Test]
        public void BeforeTheFirstTick_NothingIsDelivered_AndQueuedParcelsAreNotReleased()
        {
            var run = new RunSession(Manifest.CreateStart(Line(), Aba()));
            Assert.AreEqual(new[] { LedgerResult.NotDelivered, LedgerResult.NotReleased, LedgerResult.NotReleased }, Results(run.Ledger));
            Assert.AreEqual(0, run.Ledger.DeliveredCount);
            Assert.IsFalse(run.Ledger.AllDelivered);
        }

        [Test]
        public void AParcelForAnotherDestination_IsRecordedAsWrongDestination_AtTheDockItReached()
        {
            RunSession run = Play(Line(), Aba("DEPOT_B"));
            Assert.AreEqual(RunState.Failed, run.State);
            DeliveryLedger ledger = run.Ledger;
            Assert.AreEqual(new[] { LedgerResult.Delivered, LedgerResult.WrongDestination, LedgerResult.NotDelivered }, Results(ledger));
            LedgerEntry wrong = ledger.Find("PARCEL_004").Value;
            Assert.AreEqual("DEPOT_B", wrong.AssignedDock);
            Assert.AreEqual("DEPOT_A", wrong.ActualDock);
            Assert.AreEqual(6, wrong.Tick, "the tick on which it was refused");
            Assert.IsTrue(wrong.CausedFailure);
            Assert.IsFalse(ledger.AllDelivered);
        }

        [Test]
        public void AFullDock_IsRecordedAsDockFull()
        {
            RunSession run = Play(Line(capacity: 2), Aba());
            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreEqual(new[] { LedgerResult.Delivered, LedgerResult.Delivered, LedgerResult.DockFull }, Results(run.Ledger));
            Assert.AreEqual("DEPOT_A", run.Ledger.Find("PARCEL_003").Value.ActualDock);
        }

        [Test]
        public void ATypeTheDockDoesNotTake_IsRecordedAsWrongType()
        {
            RunSession run = Play(Line(accepts: new[] { "A" }), Aba());
            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreEqual(new[] { LedgerResult.Delivered, LedgerResult.WrongType, LedgerResult.NotDelivered }, Results(run.Ledger));
        }

        [Test]
        public void ArrivingFromTheWrongSide_IsRecordedAsWrongSide()
        {
            RunSession run = Play(Line(entry: Side.North), Aba());
            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreEqual(LedgerResult.WrongSide, run.Ledger.Entries[0].Result);
            Assert.AreEqual("DEPOT_A", run.Ledger.Entries[0].ActualDock);
        }

        [Test]
        public void AParcelWithNowhereToGo_IsRecordedAsLost_AndTheQueueAsNotReleased()
        {
            RunSession run = Play(Line(withBelts: false), Aba());
            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreEqual(new[] { LedgerResult.Lost, LedgerResult.NotReleased, LedgerResult.NotReleased }, Results(run.Ledger));
            Assert.IsNull(run.Ledger.Entries[0].ActualDock);
        }

        [Test]
        public void DeadlockAndCycle_BlameTheNamedParcel()
        {
            BoardState start = Manifest.CreateStart(Line(), Aba());
            var jam = new TickResult(start, OutcomeKind.Deadlock, "PARCEL_009", S, new GridPos(1, 1));
            var loop = new TickResult(start, OutcomeKind.Cycle, "PARCEL_009", S);
            Assert.AreEqual(LedgerResult.Jammed, DeliveryLedger.Of(start, jam).Find("PARCEL_009").Value.Result);
            Assert.AreEqual(LedgerResult.Looping, DeliveryLedger.Of(start, loop).Find("PARCEL_009").Value.Result);
            Assert.AreEqual(LedgerResult.NotReleased, DeliveryLedger.Of(start, loop).Find("PARCEL_004").Value.Result);
        }

        [Test]
        public void WonExactlyWhenEveryEntryIsDelivered()
        {
            var cases = new[]
            {
                Play(Line(), Aba()), Play(Line(), Aba("DEPOT_B")), Play(Line(capacity: 2), Aba()),
                Play(Line(accepts: new[] { "A" }), Aba()), Play(Line(withBelts: false), Aba())
            };
            foreach (RunSession run in cases)
                Assert.AreEqual(run.State == RunState.Won, run.Ledger.AllDelivered, "won <=> every parcel delivered");
        }

        [Test]
        public void ReadingTheLedger_ChangesNothing_AndStopForgetsIt()
        {
            var run = new RunSession(Manifest.CreateStart(Line(), Aba()));
            run.Step();
            run.Step();
            ulong before = StateHasher.CycleKey(run.CurrentState);
            DeliveryLedger first = run.Ledger, second = run.Ledger;
            Assert.AreEqual(before, StateHasher.CycleKey(run.CurrentState));
            Assert.AreEqual(Results(first), Results(second));
            run.Stop();
            Assert.AreEqual(new[] { LedgerResult.NotDelivered, LedgerResult.NotReleased, LedgerResult.NotReleased }, Results(run.Ledger));
        }

        // ---------- Score rules ----------

        [Test]
        public void ACleanWin_ScoresDeliveriesCompletionAndTheCleanBonus()
        {
            ScoreBreakdown score = ScoreRules.Score(Play(Line(), Aba()).Ledger, 0, 0);
            Assert.AreEqual(300, score.Deliveries);
            Assert.AreEqual(500, score.Completion);
            Assert.AreEqual(300, score.CleanSolve);
            Assert.AreEqual(0, score.Mistakes);
            Assert.AreEqual(1100, score.Total);
        }

        [Test]
        public void EachFailedRun_CostsPointsAndTheCleanBonus()
        {
            ScoreBreakdown score = ScoreRules.Score(Play(Line(), Aba()).Ledger, 2, 0);
            Assert.AreEqual(0, score.CleanSolve);
            Assert.AreEqual(-300, score.Mistakes);
            Assert.AreEqual(2, score.MistakeCount);
            Assert.AreEqual(300 + 500 - 300, score.Total);
        }

        [Test]
        public void TheScore_NeverGoesBelowZero()
        {
            Assert.AreEqual(0, ScoreRules.Score(Play(Line(), Aba()).Ledger, 20, 0).Total);
        }

        [Test]
        public void SparePiecesAndTimeBonus_AreCapped()
        {
            DeliveryLedger won = Play(Line(), Aba()).Ledger;
            Assert.AreEqual(5 * ScoreRules.PerSparePiece, ScoreRules.Score(won, 0, 9).Efficiency);
            Assert.AreEqual(ScoreRules.MaxTimeBonus, ScoreRules.Score(won, 0, 0, 1000).TimeBonus);
            Assert.AreEqual(20, ScoreRules.Score(won, 0, 0, 10).TimeBonus);
            Assert.AreEqual(0, ScoreRules.Score(won, 0, 0, -5).TimeBonus);
            Assert.AreEqual(0, ScoreRules.Score(won, 0, 0).TimeBonus, "no time bonus outside challenge levels");
        }

        [Test]
        public void AFailedRun_ScoresNothing()
        {
            ScoreBreakdown score = ScoreRules.Score(Play(Line(), Aba("DEPOT_B")).Ledger, 0, 3);
            Assert.AreEqual(0, score.Total);
        }

        [Test]
        public void UnplacedPieces_CountsWhatIsLeftInTheTray()
        {
            var plan = LevelDefinition.Of(LevelId.Level01).CreatePlan();
            Assert.AreEqual(3, RunRating.UnplacedPieces(plan), "Level 01 hands out three straights");
        }

        [Test]
        public void TheScoreLine_UsesThousandsSeparators()
        {
            Assert.AreEqual("SCORE 0", GameFeelDirector.ScoreLine(0));
            Assert.AreEqual("SCORE 1,240", GameFeelDirector.ScoreLine(1240));
        }

        // ---------- The chips ----------

        [Test]
        public void TheStrip_ShowsOneChipPerParcel_WithAShapeForWhatHappened()
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var rect = (RectTransform)canvas.transform;
                rect.sizeDelta = new Vector2(800f, 200f);
                LedgerStrip strip = LedgerStrip.Create(rect, "Ledger", Vector2.zero, Vector2.one);

                strip.Show(Play(Line(), Aba("DEPOT_B")).Ledger);
                Assert.AreEqual(3, strip.ChipCount);
                Assert.IsNotNull(strip.transform.Find("Chips/Chip0/Badge/Delivered"));
                Assert.IsNotNull(strip.transform.Find("Chips/Chip1/Badge/Failed"));
                Assert.IsNotNull(strip.transform.Find("Chips/Chip2/Badge/Pending"));
                Assert.AreEqual("B", strip.transform.Find("Chips/Chip1/Letter").GetComponent<UnityEngine.UI.Text>().text);

                strip.Show(Play(Line(), Aba()).Ledger);
                Assert.AreEqual(3, strip.ChipCount, "a second result replaces the chips");
                Assert.IsNotNull(strip.transform.Find("Chips/Chip2/Badge/Delivered"));
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }
    }
}
