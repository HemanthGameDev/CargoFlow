using System.Linq;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using NUnit.Framework;

namespace CargoFlow.Tests
{
    /// <summary>The diverter in the pure simulation and plan: ports, rotations, editing and inventory, and which way a run
    /// sends a parcel on every arrangement of the technical test board.</summary>
    public class DiverterTests
    {
        private static readonly GridPos Feed = DiverterTestBench.FeedCell, D = DiverterTestBench.DiverterCell;
        private static readonly GridPos Left = DiverterTestBench.LeftCell, Right = DiverterTestBench.RightCell;

        private static PlanSession Bench(DiverterBenchCase which)
        {
            return new PlanSession(new BuildPlan(DiverterTestBench.CreateSetup(which)));
        }

        private static PlanSession Built(DiverterBenchCase which)
        {
            PlanSession s = Bench(which);
            Put(s, PlanTool.Straight, Feed, Side.West, Side.East);
            Put(s, PlanTool.Diverter, D, Side.West, Side.East);
            return s;
        }

        private static void Put(PlanSession s, PlanTool tool, GridPos cell, Side entry, Side exit)
        {
            Assert.AreEqual(TapOutcome.Placed, CornerPlacementTests.Place(s, tool, cell, entry, exit), cell.ToString());
        }

        private static RunSession Play(PlanSession s)
        {
            var run = new RunSession(DiverterTestBench.CreateStartState(s.Plan.ToLayout()));
            Continue(run);
            return run;
        }

        private static void Continue(RunSession run)
        {
            for (int i = 0; i < 40 && run.State == RunState.Running; i++) run.Step();
        }

        private static Side ExitOf(RunSession run) { return run.CurrentState.Layout.GetBelt(D).Exit; }

        // ---------- The piece ----------

        [TestCase(Side.South, Side.West, Side.East, Side.North)]
        [TestCase(Side.West, Side.North, Side.South, Side.East)]
        [TestCase(Side.North, Side.East, Side.West, Side.South)]
        [TestCase(Side.East, Side.South, Side.North, Side.West)]
        public void EachRotation_HasOneWayIn_LeftAndRightOut_AndTheFarSideClosed(Side entry, Side left, Side right, Side closed)
        {
            var piece = new BeltCell(D, PieceKind.Diverter, entry, entry.Opposite());
            Assert.IsTrue(piece.IsJunction);
            Assert.IsFalse(piece.HasExit);
            Assert.AreEqual(left, BranchResolver.LeftOf(entry));
            Assert.AreEqual(right, BranchResolver.RightOf(entry));
            CollectionAssert.AreEqual(new[] { left, right }, BranchResolver.Branches(PieceKind.Diverter, entry));
            Assert.IsTrue(piece.IsOutput(left) && piece.IsOutput(right));
            Assert.IsFalse(piece.IsOutput(closed), "no straight through");
            Assert.IsFalse(piece.IsOutput(entry), "no U-turn");
            Assert.AreEqual(left, piece.Choose(left).Exit);
            Assert.AreEqual(right, piece.Choose(right).Exit);
            Assert.Throws<System.ArgumentException>(() => piece.Choose(closed));
            Assert.Throws<System.ArgumentException>(() => piece.Choose(entry));
            Assert.IsTrue(PlacedPiece.IsValid(PieceKind.Diverter, entry, closed));
            Assert.IsFalse(PlacedPiece.IsValid(PieceKind.Diverter, entry, left), "a way out is chosen only by a run");
        }

        [Test]
        public void ConnectionRules_RefuseAnythingTouchingTheClosedSide()
        {
            var cells = new[] { new GridPos(1, 1) };
            var source = new[] { new SourceConfig(new GridPos(0, 1), Side.East) };
            var againstTheBack = new[] { new BeltCell(new GridPos(2, 1), PieceKind.Straight, Side.West, Side.East) };
            var plan = new BuildPlan(new PlanSetup(3, 3, source, null, againstTheBack, null, cells, 0, 0, true, diverterCount: 1));
            Assert.AreEqual(PlanResult.BadConnection, plan.TryPlace(new GridPos(1, 1), PieceKind.Diverter, Side.West, Side.East));
            Assert.AreEqual(1, plan.GetRemaining(PieceKind.Diverter));
        }

        // ---------- Planning ----------

        [Test]
        public void SelectRotatePlaceReselectEditUndoAndReset_KeepTheInventoryRight()
        {
            PlanSession s = Bench(DiverterBenchCase.BothDeliver);
            Assert.IsTrue(s.OffersDiverters);
            Assert.IsFalse(s.OffersJunctions || s.OffersCrossJunctions);
            s.ToggleTool(PlanTool.Diverter);
            Assert.AreEqual(PieceKind.Diverter, PlanSession.KindOf(s.SelectedTool));
            StringAssert.Contains("Diverter", s.Message);
            Side entry, exit;
            var seen = new System.Collections.Generic.List<Side>();
            for (int i = 0; i < 4; i++)
            {
                s.GetOrientation(PlanTool.Diverter, out entry, out exit);
                Assert.AreEqual(entry.Opposite(), exit);
                seen.Add(entry);
                s.Rotate();
            }
            CollectionAssert.AreEquivalent(new[] { Side.North, Side.East, Side.South, Side.West }, seen);

            Put(s, PlanTool.Diverter, D, Side.West, Side.East);
            Assert.AreEqual(0, s.Plan.GetRemaining(PieceKind.Diverter));
            s.SelectTool(PlanTool.Diverter);
            Assert.AreEqual(TapOutcome.Rejected, s.Tap(Feed));
            StringAssert.Contains("No Diverters left", s.Message);

            Assert.AreEqual(TapOutcome.Selected, s.Tap(D));
            s.Rotate();
            Assert.AreEqual(Side.North, s.Plan.GetPiece(D).Entry);
            Assert.AreEqual(0, s.Plan.GetRemaining(PieceKind.Diverter), "turning costs nothing");
            Assert.AreEqual(PlanResult.Ok, s.Plan.TryUndo());
            Assert.AreEqual(Side.West, s.Plan.GetPiece(D).Entry);

            s.ClearSelection();
            Assert.AreEqual(TapOutcome.Selected, s.Tap(D));
            Assert.AreEqual(PlanResult.Ok, s.Undo(), "undo removes the selected piece");
            Assert.IsNull(s.Plan.GetPiece(D));
            Assert.AreEqual(1, s.Plan.GetRemaining(PieceKind.Diverter));
            Assert.AreEqual(PlanResult.Ok, s.Undo());
            Assert.IsNotNull(s.Plan.GetPiece(D));

            s.Reset();
            Assert.AreEqual(0, s.Plan.PlacedCount);
            Assert.AreEqual(1, s.Plan.GetRemaining(PieceKind.Diverter));
            Assert.AreEqual(1, s.Plan.GetRemaining(PieceKind.Straight));
        }

        // ---------- Routing ----------

        [TestCase(DiverterBenchCase.OnlyLeftConnected, Side.North)]
        [TestCase(DiverterBenchCase.OnlyRightConnected, Side.South)]
        [TestCase(DiverterBenchCase.BothConnectedLeftDelivers, Side.North)]
        [TestCase(DiverterBenchCase.BothConnectedRightDelivers, Side.South)]
        public void OneUsableWay_IsTakenWithoutAsking(DiverterBenchCase which, Side expected)
        {
            for (int repeat = 0; repeat < 3; repeat++)
            {
                RunSession run = Play(Built(which));
                Assert.AreEqual(RunState.Won, run.State, "the same every time");
                Assert.AreEqual(expected, ExitOf(run));
                Assert.IsNull(run.PendingChoice);
            }
        }

        [TestCase(DiverterBenchCase.BothDeliver, RunState.Won, BranchResolver.BothDeliver)]
        [TestCase(DiverterBenchCase.BothDeadEnds, RunState.Failed, BranchResolver.NeitherDelivers)]
        public void TwoWaysThatCannotBeToldApart_AreAsked_LeftOrRightOnly(DiverterBenchCase which, RunState end, string question)
        {
            PlanSession s = Built(which);
            foreach (Side way in new[] { Side.North, Side.South })
            {
                RunSession run = Play(s);
                Assert.AreEqual(RunState.AwaitingChoice, run.State);
                Assert.AreEqual(D, run.PendingChoice.Junction);
                CollectionAssert.AreEqual(new[] { Side.North, Side.South }, run.PendingChoice.Options);
                Assert.AreEqual(question, run.PendingChoice.Explanation);
                Assert.IsFalse(run.ChooseBranch(Side.West), "no U-turn");
                Assert.IsFalse(run.ChooseBranch(Side.East), "the far side is closed");
                Assert.IsTrue(run.ChooseBranch(way));
                Continue(run);
                Assert.AreEqual(end, run.State, way.ToString());
                Assert.AreEqual(way, ExitOf(run));
                Assert.AreEqual(Side.East, s.Plan.GetPiece(D).Exit, "the choice belongs to the run, not the plan");
                Assert.IsFalse(s.Plan.ToLayout().GetBelt(D).HasExit);
                Assert.IsTrue(run.Stop());
                Assert.IsFalse(run.CurrentState.Layout.GetBelt(D).HasExit);
            }
        }

        [Test]
        public void NothingConnected_NoWayIsInvented_AndTheRunFailsOnTheDiverter()
        {
            RunSession run = Play(Built(DiverterBenchCase.NothingConnected));
            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreEqual(D, run.LastResult.Cell.Value);
            Assert.AreEqual(D, run.CurrentState.Parcels[0].Position);
            Assert.IsFalse(run.CurrentState.Layout.GetBelt(D).HasExit);
            Assert.IsNull(run.PendingChoice);
        }

        [Test]
        public void ADiverterTurnedAway_IsNotEntered()
        {
            PlanSession s = Bench(DiverterBenchCase.BothDeliver);
            Put(s, PlanTool.Straight, Feed, Side.West, Side.East);
            Put(s, PlanTool.Diverter, D, Side.South, Side.North);
            RunSession run = Play(s);
            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreNotEqual(D, run.CurrentState.Parcels[0].Position);
        }

        [Test]
        public void TheBenchIsNotALevel()
        {
            // every LevelId is a chapter level on the map, and no bench scene is one of them
            CollectionAssert.AreEqual(Enumerable.Range(0, LevelCatalogue.Count).ToArray(), System.Enum.GetValues(typeof(LevelId)).Cast<int>().ToArray());
            Assert.IsFalse(LevelCatalogue.Levels.Any(l => l.Scene == "CargoFlowDiverterTest" || l.Scene == "CargoFlowMergerTest"), "the test benches are not levels");
            foreach (DiverterBenchCase which in System.Enum.GetValues(typeof(DiverterBenchCase)))
            {
                PlanSetup setup = DiverterTestBench.CreateSetup(which);
                Assert.AreEqual(1, setup.DiverterCount);
                Assert.IsTrue(setup.IsBuildable(D) && setup.IsBuildable(Feed));
                Assert.AreEqual(!setup.IsBuildable(Left), setup.GetFixedBelt(Left) != null);
                Assert.AreEqual(!setup.IsBuildable(Right), setup.GetFixedBelt(Right) != null);
            }
        }
    }
}
