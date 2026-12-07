using System.Collections.Generic;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using NUnit.Framework;

namespace CargoFlow.Tests
{
    /// <summary>
    /// Per-package Diverter sorting: during Plan each package type is sent LEFT or RIGHT, and during the run every parcel
    /// is routed by its own type, so one diverter sends different parcels different ways in the same run.
    /// Uses the SortTwoTypes case of the Diverter test bench: source (0,2) East, straight (1,2), scanner (2,2), diverter
    /// (3,2) entered from the West (LEFT = North, RIGHT = South), receiver for A at (4,3), for B at (4,1); manifest A, B, A.
    /// </summary>
    public class DiverterSortTests
    {
        private const string A = PackageCatalogue.A, B = PackageCatalogue.B;
        private static readonly GridPos Diverter = DiverterTestBench.DiverterCell;

        // ---------- the rule itself ----------

        [Test]
        public void SortRule_AllTo_CoversEveryType_AndWithChangesOnlyOne()
        {
            SortRule rule = SortRule.AllTo(new[] { B, A }, SortTurn.Left);
            Assert.AreEqual(new[] { A, B }, rule.Types); // ordinal order, however it was listed
            Assert.AreEqual(SortTurn.Left, rule.TurnFor(A));
            Assert.AreEqual(SortTurn.Left, rule.TurnFor(B));
            Assert.IsNull(rule.TurnFor("C"));
            Assert.IsNull(rule.TurnFor(null));

            SortRule changed = rule.With(B, SortTurn.Right);
            Assert.AreEqual(SortTurn.Left, changed.TurnFor(A));
            Assert.AreEqual(SortTurn.Right, changed.TurnFor(B));
            Assert.AreEqual(SortTurn.Left, rule.TurnFor(B), "a rule never changes");
            Assert.AreSame(changed, changed.With(B, SortTurn.Right), "sending a type the way it already goes changes nothing");
            Assert.IsTrue(changed.SameAs(SortRule.AllTo(new[] { A, B }, SortTurn.Right).With(A, SortTurn.Left)));
        }

        [Test]
        public void SortRule_RefusesEmptyDuplicateAndUnknownTypes()
        {
            Assert.Throws<System.ArgumentException>(() => SortRule.AllTo(new string[0], SortTurn.Left));
            Assert.Throws<System.ArgumentException>(() => SortRule.AllTo(new[] { A, A }, SortTurn.Left));
            Assert.Throws<System.ArgumentException>(() => SortRule.AllTo(new[] { " " }, SortTurn.Left));
            Assert.Throws<System.ArgumentException>(() => SortRule.AllTo(new[] { A }, SortTurn.Left).With(B, SortTurn.Right));
        }

        [Test]
        public void SortedExit_IsLeftOrRightOfTheEntry_AndOnlyADiverterSorts()
        {
            SortRule rule = SortRule.AllTo(new[] { A, B }, SortTurn.Left).With(B, SortTurn.Right);
            var cell = new BeltCell(Diverter, PieceKind.Diverter, Side.West, Side.East, false, rule);
            Assert.IsTrue(cell.Sorts);
            Assert.IsFalse(cell.HasExit, "a sorting diverter starts with its blade nowhere in particular");
            Assert.AreEqual(Side.North, cell.SortedExit(A));
            Assert.AreEqual(Side.South, cell.SortedExit(B));
            Assert.IsNull(cell.SortedExit("C"));
            Assert.IsNull(cell.SortedExit(null));

            BeltCell pointed = cell.Pointing(Side.South);
            Assert.AreEqual(Side.South, pointed.Exit);
            Assert.AreSame(rule, pointed.Sort);
            Assert.AreSame(pointed, pointed.Pointing(Side.South));
            Assert.Throws<System.ArgumentException>(() => cell.Pointing(Side.East));
            Assert.Throws<System.ArgumentException>(() =>
                new BeltCell(Diverter, PieceKind.TJunction, Side.West, Side.East, false, rule));
        }

        // ---------- one tick ----------

        [Test]
        public void OneDiverter_SendsEachParcelByItsOwnType()
        {
            SortRule rule = SortRule.AllTo(new[] { A, B }, SortTurn.Left).With(B, SortTurn.Right);
            BoardLayout layout = new BoardLayout(5, 5,
                new[] { new BeltCell(Diverter, PieceKind.Diverter, Side.West, Side.East, false, rule) },
                new SourceConfig[0], new DockConfig[0]);
            foreach (var expected in new[] { new KeyValuePair<string, GridPos>(A, new GridPos(3, 3)),
                         new KeyValuePair<string, GridPos>(B, new GridPos(3, 1)) })
            {
                var parcel = new ParcelState("P1", "D", Diverter, packageTypeId: expected.Key);
                TickResult result = TickResolver.Resolve(new BoardState(layout, new[] { parcel }));
                // nothing is built beyond the diverter, so the parcel fails on the cell it was sent to: that cell is the way
                Assert.AreEqual(OutcomeKind.RouteError, result.Outcome);
                Assert.AreEqual(expected.Value, result.Target.Value, expected.Key);
            }
        }

        // ---------- whole runs on the bench ----------

        [Test]
        public void ARuleOfALeftBRight_DeliversABA_EachToItsOwnReceiver()
        {
            PlanSession session = Built();
            Assert.AreEqual(PlanResult.Ok, Sort(session, B, SortTurn.Right));

            RunSession run = Start(session);
            var exits = new List<Side>();
            while (run.State == RunState.Running && run.Ticks < 60)
            {
                run.Step();
                BeltCell diverter = run.CurrentState.Layout.GetBelt(Diverter);
                if (diverter.HasExit && (exits.Count == 0 || exits[exits.Count - 1] != diverter.Exit)) exits.Add(diverter.Exit);
            }

            Assert.AreEqual(RunState.Won, run.State, run.LastResult.Outcome + " " + RunFeedback.Describe(run.LastResult));
            Assert.AreEqual(DiverterTestBench.LeftDockCell, Find(run.CurrentState, "PARCEL_001").Position);
            Assert.AreEqual(DiverterTestBench.RightDockCell, Find(run.CurrentState, "PARCEL_002").Position);
            Assert.AreEqual(DiverterTestBench.LeftDockCell, Find(run.CurrentState, "PARCEL_003").Position);
            Assert.AreEqual(new[] { Side.North, Side.South, Side.North }, exits, "the blade swings for every parcel");
        }

        [Test]
        public void TheStartingRule_SendsEverythingLeft_SoTheBParcelReachesTheWrongReceiver()
        {
            RunSession run = Start(Built());
            while (run.State == RunState.Running && run.Ticks < 60) run.Step();

            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreEqual(OutcomeKind.WrongDock, run.LastResult.Outcome);
            Assert.AreEqual(DockRejection.WrongPackageType, run.LastResult.Rejection);
            Assert.AreEqual("PARCEL_002", run.LastResult.ParcelId);
            Assert.AreEqual(DiverterTestBench.LeftDockCell, run.LastResult.Target.Value);
        }

        [Test]
        public void TheBlade_PointsForTheParcelOnTheDiverter_BeforeItLeaves()
        {
            PlanSession session = Built();
            Sort(session, B, SortTurn.Right);
            RunSession run = Start(session);
            while (run.State == RunState.Running && Find(run.CurrentState, "PARCEL_002").Position != Diverter) run.Step();
            Assert.AreEqual(RunState.Running, run.State);
            Assert.AreEqual(Side.South, run.CurrentState.Layout.GetBelt(Diverter).Exit, "B goes RIGHT");
        }

        [Test]
        public void AParcelTheRuleDoesNotCover_StopsOnTheDiverter_WithAnExplanation()
        {
            PlanSession session = Built();
            BoardLayout layout = session.Plan.ToLayout();
            var start = Manifest.CreateStart(layout, new[]
            {
                new ManifestEntry(1, "PARCEL_001", PackageCatalogue.C, DiverterTestBench.DestinationId)
            });
            var run = new RunSession(start);
            while (run.State == RunState.Running && run.Ticks < 30) run.Step();

            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreEqual(OutcomeKind.RouteError, run.LastResult.Outcome);
            Assert.AreEqual(Diverter, run.LastResult.Cell.Value);
            Assert.IsFalse(run.LastResult.Target.HasValue);
            StringAssert.Contains("has no rule for type C", RunFeedback.Describe(run.LastResult));
        }

        [Test]
        public void TheSameRun_TwiceOver_EndsInTheSameState()
        {
            PlanSession session = Built();
            Sort(session, B, SortTurn.Right);
            RunSession first = Start(session), second = Start(session);
            while (first.State == RunState.Running) first.Step();
            while (second.State == RunState.Running) second.Step();
            Assert.AreEqual(first.Ticks, second.Ticks);
            Assert.AreEqual(StateHasher.CycleKey(first.CurrentState), StateHasher.CycleKey(second.CurrentState));
        }

        // ---------- Plan ----------

        [Test]
        public void ADiverterPlacedOnATypedLevel_StartsWithEveryTypeLeft_AndAnUntypedLevelGivesNoRule()
        {
            PlacedPiece typed = Built().Plan.GetPiece(Diverter);
            Assert.IsNotNull(typed.Sort);
            Assert.AreEqual(new[] { A, B }, typed.Sort.Types);
            Assert.AreEqual(SortTurn.Left, typed.Sort.TurnFor(A));
            Assert.AreEqual(SortTurn.Left, typed.Sort.TurnFor(B));

            var plain = new PlanSession(new BuildPlan(DiverterTestBench.CreateSetup(DiverterBenchCase.BothDeliver)));
            CornerPlacementTests.Aim(plain, PlanTool.Diverter, Side.West, Side.East);
            Assert.AreEqual(TapOutcome.Placed, plain.Tap(Diverter));
            Assert.IsNull(plain.Plan.GetPiece(Diverter).Sort);
            Assert.IsFalse(plain.Plan.GetBelt(Diverter).Sorts, "an untyped level keeps the passive diverter");
        }

        [Test]
        public void FlipSort_OnTheSelectedDiverter_IsOneUndoableStep()
        {
            PlanSession session = Built();
            var acted = new List<PlanAction>();
            session.Acted += (action, cell, result) => acted.Add(action);
            session.Tap(Diverter); // select it
            Assert.AreEqual(PlanFeedback.SorterSelected, session.Message);
            int depth = session.Plan.UndoDepth, revision = session.PlanRevision;

            Assert.AreEqual(PlanResult.Ok, session.FlipSort(B));
            Assert.AreEqual(SortTurn.Right, session.SelectedSort.TurnFor(B));
            Assert.AreEqual(depth + 1, session.Plan.UndoDepth);
            Assert.Greater(session.PlanRevision, revision);
            Assert.AreEqual("Diverter: type B goes RIGHT.", session.Message);
            Assert.Contains(PlanAction.Sort, acted);

            session.ClearSelection();
            session.Undo(); // nothing selected: reverses the last action
            Assert.AreEqual(SortTurn.Left, session.Plan.GetPiece(Diverter).Sort.TurnFor(B));
            Assert.IsNotNull(session.Plan.GetPiece(Diverter), "undoing the rule does not remove the piece");
        }

        [Test]
        public void FlipSort_WithNothingSortableSelected_IsRefused_AndChangesNothing()
        {
            PlanSession session = Built();
            int depth = session.Plan.UndoDepth;
            Assert.AreEqual(PlanResult.NotSortable, session.FlipSort(A)); // nothing selected
            session.Tap(DiverterTestBench.FeedCell);                    // the straight
            Assert.AreEqual(PlanResult.NotSortable, session.FlipSort(A));
            session.Tap(Diverter);
            Assert.AreEqual(PlanResult.NotSortable, session.FlipSort("C"));
            Assert.AreEqual(depth, session.Plan.UndoDepth);
            Assert.AreEqual(PlanFeedback.Describe(PlanResult.NotSortable), session.Message);
        }

        [Test]
        public void RotatingTheDiverter_KeepsItsRule_RelativeToTheNewEntry()
        {
            PlanSession session = Built();
            Sort(session, B, SortTurn.Right);
            session.Tap(Diverter);
            session.Rotate(); // entry West -> North
            BeltCell turned = session.Plan.GetBelt(Diverter);
            Assert.AreEqual(Side.North, turned.Entry);
            Assert.AreEqual(Side.East, turned.SortedExit(A), "LEFT of a parcel heading South is East");
            Assert.AreEqual(Side.West, turned.SortedExit(B));
        }

        [Test]
        public void ResetAndRemove_ForgetTheRule()
        {
            PlanSession session = Built();
            Sort(session, B, SortTurn.Right);
            session.Reset();
            CornerPlacementTests.Aim(session, PlanTool.Diverter, Side.West, Side.East);
            session.Tap(Diverter);
            Assert.AreEqual(SortTurn.Left, session.Plan.GetPiece(Diverter).Sort.TurnFor(B));
        }

        // ---------- helpers ----------

        // The SortTwoTypes bench with the straight and the diverter (entered from the West) built.
        private static PlanSession Built()
        {
            var session = new PlanSession(new BuildPlan(DiverterTestBench.CreateSetup(DiverterBenchCase.SortTwoTypes)));
            CornerPlacementTests.Aim(session, PlanTool.Straight, Side.West, Side.East);
            Assert.AreEqual(TapOutcome.Placed, session.Tap(DiverterTestBench.FeedCell));
            CornerPlacementTests.Aim(session, PlanTool.Diverter, Side.West, Side.East);
            Assert.AreEqual(TapOutcome.Placed, session.Tap(Diverter));
            session.SelectTool(PlanTool.None);
            return session;
        }

        private static PlanResult Sort(PlanSession session, string type, SortTurn turn)
        {
            return session.Plan.TrySetSort(Diverter, type, turn);
        }

        private static RunSession Start(PlanSession session)
        {
            return new RunSession(DiverterTestBench.CreateSortStartState(session.Plan.ToLayout()));
        }

        private static ParcelState Find(BoardState state, string id)
        {
            foreach (ParcelState p in state.Parcels)
                if (p.Id == id) return p;
            Assert.Fail("no parcel " + id);
            return null;
        }
    }
}
