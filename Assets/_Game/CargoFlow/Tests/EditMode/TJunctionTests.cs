using System;
using System.Collections.Generic;
using System.Linq;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using NUnit.Framework;

namespace CargoFlow.Tests
{
    /// <summary>The T-junction in the pure simulation and plan: ports, rotations, connections, which branch a run takes,
    /// inventory and editing, and every layout of Level 03.</summary>
    public class TJunctionTests
    {
        private static readonly GridPos S1 = new GridPos(1, 2), J = new GridPos(3, 2), N1 = new GridPos(3, 3), N2 = new GridPos(3, 4), South = new GridPos(3, 1);

        private static PlanSession Level03() { return new PlanSession(new BuildPlan(Level03_ChooseYourRoute.CreateSetup())); }

        private static void Put(PlanSession s, PlanTool tool, GridPos cell, Side entry, Side exit)
        {
            Assert.AreEqual(TapOutcome.Placed, CornerPlacementTests.Place(s, tool, cell, entry, exit), cell.ToString());
        }

        private static void Junction(PlanSession s, GridPos cell, Side entry) { Put(s, PlanTool.TJunction, cell, entry, entry.Opposite()); }

        private static BoardState Start(PlanSession s) { return Level03_ChooseYourRoute.CreateStartState(s.Plan.ToLayout()); }

        private static RunSession Play(BoardState start)
        {
            var run = new RunSession(start);
            Continue(run);
            return run;
        }

        private static void Continue(RunSession run)
        {
            for (int i = 0; i < 40 && run.State == RunState.Running; i++) run.Step();
        }

        private static RunSession Play(PlanSession s) { return Play(Start(s)); }

        private static void Solve(PlanSession s)
        {
            Put(s, PlanTool.Straight, S1, Side.West, Side.East);
            Junction(s, J, Side.West);
            Put(s, PlanTool.Straight, N1, Side.South, Side.North);
            Put(s, PlanTool.Corner, N2, Side.South, Side.East);
        }

        [TestCase(Side.South, Side.West, Side.East)]
        [TestCase(Side.West, Side.North, Side.South)]
        [TestCase(Side.North, Side.East, Side.West)]
        [TestCase(Side.East, Side.South, Side.North)]
        public void EachRotation_TakesOneSide_OffersTheTwoBesideIt_AndClosesTheOpposite(Side entry, Side a, Side b)
        {
            var belt = new BeltCell(J, PieceKind.TJunction, entry, entry.Opposite());
            Assert.IsFalse(belt.HasExit);
            CollectionAssert.AreEquivalent(new[] { a, b }, Enumerable.Range(0, 4).Select(i => (Side)i).Where(belt.IsOutput));
            foreach (Side exit in new[] { a, b })
            {
                var chosen = new BeltCell(J, PieceKind.TJunction, entry, exit);
                Assert.IsTrue(chosen.HasExit);
                CollectionAssert.AreEqual(new[] { exit }, Enumerable.Range(0, 4).Select(i => (Side)i).Where(chosen.IsOutput));
            }
            Assert.Throws<ArgumentException>(() => new BeltCell(J, PieceKind.TJunction, entry, entry));
            Assert.IsTrue(PlacedPiece.IsValid(PieceKind.TJunction, entry, entry.Opposite()));
            Assert.IsFalse(PlacedPiece.IsValid(PieceKind.TJunction, entry, a), "a plan never stores a chosen branch");
        }

        [Test]
        public void Rotate_TurnsTheWholeModuleAQuarter_ForTheToolAndForAPlacedPiece()
        {
            PlanSession s = Level03();
            s.SelectTool(PlanTool.TJunction);
            var expected = new[] { Side.South, Side.West, Side.North, Side.East, Side.South };
            foreach (Side side in expected)
            {
                Side entry, exit;
                s.GetOrientation(PlanTool.TJunction, out entry, out exit);
                Assert.AreEqual(side, entry);
                Assert.AreEqual(side.Opposite(), exit);
                s.Rotate();
            }
            Junction(s, J, Side.South);
            Assert.AreEqual(TapOutcome.Selected, s.Tap(J));
            foreach (Side side in expected.Skip(1))
            {
                s.Rotate();
                Assert.AreEqual(side, s.Plan.GetPiece(J).Entry);
                Assert.AreEqual(0, s.Plan.GetRemaining(PieceKind.TJunction), "rotating spends nothing");
            }
        }

        [Test]
        public void Inventory_IsSpentByPlacing_AndReturnedByUndoRemovalAndReset()
        {
            PlanSession s = Level03();
            Assert.AreEqual(3, s.Plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(1, s.Plan.GetRemaining(PieceKind.Corner));
            Assert.AreEqual(1, s.Plan.GetRemaining(PieceKind.TJunction));
            Junction(s, J, Side.West);
            Assert.AreEqual(0, s.Plan.GetRemaining(PieceKind.TJunction));
            Assert.AreEqual(TapOutcome.Rejected, s.Tap(N1));
            Assert.AreEqual(PlanResult.NoInventory, s.LastResult);
            s.Undo();
            Assert.AreEqual(1, s.Plan.GetRemaining(PieceKind.TJunction));
            Junction(s, J, Side.West);
            Put(s, PlanTool.Straight, S1, Side.West, Side.East);
            Assert.AreEqual(TapOutcome.Selected, s.Tap(J));
            Assert.AreEqual(0, s.Plan.GetRemaining(PieceKind.TJunction), "selecting spends nothing");
            s.Undo(); // removes the selected junction, not the last piece
            Assert.IsNull(s.Plan.GetPiece(J));
            Assert.IsNotNull(s.Plan.GetPiece(S1));
            Assert.AreEqual(1, s.Plan.GetRemaining(PieceKind.TJunction));
            s.Undo(); // the removal
            Assert.AreEqual(PieceKind.TJunction, s.Plan.GetPiece(J).Kind);
            s.Reset();
            Assert.AreEqual(0, s.Plan.PlacedCount);
            Assert.AreEqual(1, s.Plan.GetRemaining(PieceKind.TJunction));
            Assert.AreEqual(3, s.Plan.GetRemaining(PieceKind.Straight));
        }

        [Test]
        public void UndoOfARotation_RestoresTheEarlierWayRound()
        {
            PlanSession s = Level03();
            Junction(s, J, Side.South);
            s.Tap(J);
            s.Rotate();
            s.ClearSelection();
            s.Undo();
            Assert.AreEqual(Side.South, s.Plan.GetPiece(J).Entry);
        }

        [Test]
        public void ConnectionRule_NeedsTheEntryAndOneBranch_AndNothingAgainstTheClosedSide()
        {
            var setup = new PlanSetup(3, 3, new[] { new SourceConfig(new GridPos(0, 1), Side.East) },
                new[] { new DockConfig(new GridPos(1, 2), "A", Side.South) }, null, null,
                new[] { new GridPos(1, 1), new GridPos(1, 0), new GridPos(2, 1) }, 2, 0, true, 1);
            var plan = new BuildPlan(setup);
            var at = new GridPos(1, 1);
            Assert.AreEqual(PlanResult.Ok, plan.CheckPlace(at, PieceKind.TJunction, Side.West, Side.East), "North delivers, South open");
            Assert.AreEqual(PlanResult.BadConnection, plan.CheckPlace(at, PieceKind.TJunction, Side.South, Side.North), "source runs into a branch");
            Assert.AreEqual(PlanResult.BadConnection, plan.CheckPlace(at, PieceKind.TJunction, Side.East, Side.West), "source runs into the closed side");
        }

        [Test]
        public void NothingConnected_NoBranchIsTaken_AndTheRunEndsOnTheJunction()
        {
            PlanSession s = Level03();
            Put(s, PlanTool.Straight, S1, Side.West, Side.East);
            Junction(s, J, Side.West);
            RunSession run = Play(s);
            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreEqual(J, run.LastResult.Cell);
            Assert.IsNull(run.LastResult.Target);
            Assert.AreEqual(J, run.CurrentState.Parcels[0].Position);
        }

        [Test]
        public void AClosedSide_IsNeverCrossed_EvenWithABeltBeyondItThatWouldTake()
        {
            PlanSession s = Level03();
            Put(s, PlanTool.Straight, S1, Side.West, Side.East);
            Junction(s, N1, Side.South); // closed North, with a belt beyond that would accept from the junction
            Put(s, PlanTool.Corner, J, Side.West, Side.North);
            Put(s, PlanTool.Straight, N2, Side.South, Side.North);
            RunSession run = Play(s);
            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreEqual(N1, run.LastResult.Cell);
            Assert.AreEqual(N1, run.CurrentState.Parcels[0].Position);
        }

        // Left of a parcel coming from the West is North.
        [TestCase(true)]
        [TestCase(false)]
        public void OneConnectedBranch_IsFollowed_WithoutAsking_ToWhereItEnds(bool left)
        {
            PlanSession s = Level03();
            Put(s, PlanTool.Straight, S1, Side.West, Side.East);
            Junction(s, J, Side.West);
            GridPos cell = left ? N1 : South;
            Side way = left ? Side.North : Side.South;
            Put(s, PlanTool.Straight, cell, way.Opposite(), way);
            BranchChoice choice = BranchResolver.Decide(Start(s), J);
            Assert.AreEqual(BranchOutcome.OnlyConnection, choice.Outcome);
            Assert.AreEqual(way, choice.Chosen);
            Assert.AreEqual(left ? choice.Left : choice.Right, way);
            RunSession run = Play(s);
            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreEqual(cell, run.LastResult.Cell, "falls off the end of that branch");
        }

        [Test]
        public void ABeltThatDoesNotTakeFromTheJunction_DoesNotConnectItsBranch()
        {
            PlanSession s = Level03();
            Put(s, PlanTool.Straight, S1, Side.West, Side.East);
            Junction(s, J, Side.West);
            Put(s, PlanTool.Straight, N1, Side.North, Side.South); // runs into the junction
            Put(s, PlanTool.Straight, South, Side.North, Side.South);
            RunSession run = Play(s);
            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreEqual(South, run.LastResult.Cell);
        }

        [Test]
        public void BothConnected_TheOneThatDeliversIsTaken_WithoutAsking()
        {
            PlanSession s = Level03();
            Solve(s);
            Put(s, PlanTool.Straight, South, Side.North, Side.South);
            BranchChoice choice = BranchResolver.Decide(Start(s), J);
            Assert.AreEqual(BranchOutcome.Delivers, choice.Outcome);
            Assert.AreEqual(Side.North, choice.Chosen);
            Assert.AreEqual(RunState.Won, Play(s).State);
        }

        private static PlanSession TwoStubs()
        {
            PlanSession s = Level03();
            Put(s, PlanTool.Straight, S1, Side.West, Side.East);
            Junction(s, J, Side.West);
            Put(s, PlanTool.Straight, N1, Side.South, Side.North);
            Put(s, PlanTool.Straight, South, Side.North, Side.South);
            return s;
        }

        [Test]
        public void BothConnected_NeitherDelivering_TheParcelWaitsOnTheJunction_ForAChoice()
        {
            PlanSession s = TwoStubs();
            RunSession run = Play(s);
            Assert.AreEqual(RunState.AwaitingChoice, run.State);
            Assert.AreEqual(J, run.CurrentState.Parcels[0].Position);
            Assert.AreEqual(1, run.CurrentState.Parcels.Count, "never split");
            Assert.AreEqual(3, run.Ticks);
            Assert.AreEqual(BranchResolver.NeitherDelivers, run.PendingChoice.Explanation);
            Assert.AreEqual(Side.North, run.PendingChoice.Left);
            Assert.AreEqual(Side.South, run.PendingChoice.Right);
            for (int i = 0; i < 5; i++) Assert.AreEqual(StepRejection.AwaitingChoice, run.Step().Rejection);
            Assert.AreEqual(3, run.Ticks, "waiting takes no tick");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TheChosenSide_IsFollowed_ToItsDeadEnd_AndThePlanIsUntouched(bool left)
        {
            PlanSession s = TwoStubs();
            int revision = s.PlanRevision;
            RunSession run = Play(s);
            Side side = left ? run.PendingChoice.Left : run.PendingChoice.Right;
            Assert.IsFalse(run.ChooseBranch(Side.West), "not the way in");
            Assert.IsFalse(run.ChooseBranch(Side.East), "not the closed side");
            Assert.IsTrue(run.ChooseBranch(side));
            Assert.IsFalse(run.ChooseBranch(side), "asked once");
            Assert.IsNull(run.PendingChoice);
            Continue(run);
            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreEqual(left ? N1 : South, run.LastResult.Cell);
            Assert.AreEqual(side, run.CurrentState.Layout.GetBelt(J).Exit, "the choice lasts for the run");
            Assert.IsFalse(run.InitialState.Layout.GetBelt(J).HasExit);
            Assert.IsFalse(s.Plan.GetBelt(J).HasExit);
            Assert.AreEqual(revision, s.PlanRevision);
        }

        [Test]
        public void PauseAndStop_WhileWaiting()
        {
            RunSession run = Play(TwoStubs());
            Assert.IsTrue(run.Pause());
            Assert.AreEqual(RunState.Paused, run.State);
            Assert.IsNotNull(run.PendingChoice);
            Assert.IsFalse(run.ChooseBranch(Side.North), "not while paused");
            Assert.IsTrue(run.Resume());
            Assert.AreEqual(RunState.AwaitingChoice, run.State);
            Assert.IsTrue(run.Stop());
            Assert.IsNull(run.PendingChoice);
            Assert.AreSame(run.InitialState, run.CurrentState);
            Assert.IsFalse(run.ChooseBranch(Side.North));
        }

        // A board small enough to put a dock on either branch: source (0,1), junction (1,1), North is left, South right.
        private static BoardState Fork(bool northDock, bool southDock)
        {
            var at = new GridPos(1, 1);
            var belts = new List<BeltCell> { new BeltCell(at, PieceKind.TJunction, Side.West, Side.East) };
            var docks = new List<DockConfig>();
            if (northDock) docks.Add(new DockConfig(new GridPos(1, 2), "A", Side.South));
            else belts.Add(new BeltCell(new GridPos(1, 2), PieceKind.Straight, Side.South, Side.North));
            if (southDock) docks.Add(new DockConfig(new GridPos(1, 0), "A", Side.North));
            else belts.Add(new BeltCell(new GridPos(1, 0), PieceKind.Straight, Side.North, Side.South));
            var layout = new BoardLayout(3, 3, belts, new[] { new SourceConfig(new GridPos(0, 1), Side.East) }, docks);
            return new BoardState(layout, new[] { new ParcelState("P", "A", new GridPos(0, 1)) });
        }

        [TestCase(true)]
        [TestCase(false)]
        public void OnlyOneBranchReachingADock_IsTaken_WhicheverSide(bool north)
        {
            RunSession run = Play(Fork(north, !north));
            Assert.AreEqual(RunState.Won, run.State);
            Assert.AreEqual(new GridPos(1, north ? 2 : 0), run.CurrentState.Parcels[0].Position);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void BothBranchesReachingADock_ArePutToThePlayer(bool left)
        {
            RunSession run = Play(Fork(true, true));
            Assert.AreEqual(RunState.AwaitingChoice, run.State);
            Assert.AreEqual(BranchResolver.BothDeliver, run.PendingChoice.Explanation);
            Assert.IsTrue(run.ChooseBranch(left ? run.PendingChoice.Left : run.PendingChoice.Right));
            Continue(run);
            Assert.AreEqual(RunState.Won, run.State);
            Assert.AreEqual(new GridPos(1, left ? 2 : 0), run.CurrentState.Parcels[0].Position);
        }

        [Test]
        public void TheBranch_IsFixedAsTheParcelComesUpToTheJunction_NotBefore()
        {
            PlanSession s = Level03();
            Solve(s);
            var run = new RunSession(Start(s));
            run.Step();
            run.Step();
            Assert.IsFalse(run.CurrentState.Layout.GetBelt(J).HasExit, "parcel on the scanner");
            run.Step();
            Assert.AreEqual(J, run.CurrentState.Parcels[0].Position);
            Assert.AreEqual(Side.North, run.CurrentState.Layout.GetBelt(J).Exit);
        }

        [Test]
        public void ACornerCanLeadIntoAJunction_AndAJunctionIntoACorner()
        {
            var layout = new BoardLayout(3, 3, new[]
                {
                    new BeltCell(new GridPos(1, 0), PieceKind.Corner, Side.West, Side.North),
                    new BeltCell(new GridPos(1, 1), PieceKind.TJunction, Side.South, Side.North),
                    new BeltCell(new GridPos(2, 1), PieceKind.Corner, Side.West, Side.North)
                }, new[] { new SourceConfig(new GridPos(0, 0), Side.East) },
                new[] { new DockConfig(new GridPos(2, 2), "A", Side.South) });
            RunSession run = Play(new BoardState(layout, new[] { new ParcelState("P", "A", new GridPos(0, 0)) }));
            Assert.AreEqual(RunState.Won, run.State);
        }

        [Test]
        public void AJunctionTheParcelNeverReaches_IsNeverAskedAbout()
        {
            PlanSession s = Level03();
            Junction(s, J, Side.West); // nothing on (1,2): the parcel is lost at the source
            Put(s, PlanTool.Straight, N1, Side.South, Side.North);
            Put(s, PlanTool.Straight, South, Side.North, Side.South);
            RunSession run = Play(s);
            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreEqual(new GridPos(0, 2), run.LastResult.Cell);
        }

        [Test]
        public void AJunctionTurnedAway_IsNotEntered()
        {
            PlanSession s = Level03();
            Put(s, PlanTool.Straight, S1, Side.West, Side.East);
            Junction(s, J, Side.South);
            RunSession run = Play(s);
            Assert.AreEqual(J, run.LastResult.Target);
        }

        [Test]
        public void TheDesignedRoute_Delivers_ThroughTheLeftBranch()
        {
            PlanSession s = Level03();
            Solve(s);
            RunSession run = Play(s);
            Assert.AreEqual(RunState.Won, run.State);
            Assert.AreEqual(6, run.Ticks);
            Assert.AreEqual(Side.North, run.CurrentState.Layout.GetBelt(J).Exit);
            Assert.IsFalse(s.Plan.GetBelt(J).HasExit, "taking a branch does not change the plan");
        }

        // Every way of filling the five cells from the inventory.
        [Test]
        public void OnlyTwoLayoutsWin_BothThroughTheJunction_AndNoneIsAmbiguousForTwoDeliveries()
        {
            var cells = new[] { S1, South, J, N1, N2 };
            var choices = new List<Tuple<PlanTool, Side, Side>> { null };
            for (int a = 0; a < 4; a++)
            {
                choices.Add(Tuple.Create(PlanTool.Straight, (Side)a, ((Side)a).Opposite()));
                choices.Add(Tuple.Create(PlanTool.TJunction, (Side)a, ((Side)a).Opposite()));
                for (int b = 0; b < 4; b++)
                    if (((Side)b).IsAdjacentTo((Side)a)) choices.Add(Tuple.Create(PlanTool.Corner, (Side)a, (Side)b));
            }
            var winners = new List<string>();
            var layout = new int[5];
            var left = new Dictionary<PlanTool, int> { { PlanTool.Straight, 3 }, { PlanTool.Corner, 1 }, { PlanTool.TJunction, 1 } };
            var plan = new BuildPlan(Level03_ChooseYourRoute.CreateSetup());
            int tried = 0, asked = 0;
            Action<int> fill = null;
            fill = index =>
            {
                if (index == cells.Length)
                {
                    tried++;
                    RunSession run = Play(Level03_ChooseYourRoute.CreateStartState(plan.ToLayout()));
                    Assert.AreNotEqual(RunState.Running, run.State, "every run ends or asks");
                    if (run.State == RunState.AwaitingChoice)
                    {
                        asked++;
                        Assert.AreEqual(BranchResolver.NeitherDelivers, run.PendingChoice.Explanation, "one receiver");
                        foreach (Side side in new[] { run.PendingChoice.Left, run.PendingChoice.Right })
                        {
                            var again = Play(Level03_ChooseYourRoute.CreateStartState(plan.ToLayout()));
                            Assert.IsTrue(again.ChooseBranch(side));
                            Continue(again);
                            Assert.AreEqual(RunState.Failed, again.State);
                        }
                        return;
                    }
                    if (run.State == RunState.Won)
                        winners.Add(string.Join(" ", cells.Select(c => plan.GetPiece(c) == null ? "-" : plan.GetPiece(c).Kind + "/" + plan.GetPiece(c).Entry)));
                    return;
                }
                foreach (Tuple<PlanTool, Side, Side> choice in choices)
                {
                    if (choice == null) { fill(index + 1); continue; }
                    PieceKind kind = PlanSession.KindOf(choice.Item1);
                    if (plan.TryPlace(cells[index], kind, choice.Item2, choice.Item3) != PlanResult.Ok) continue;
                    fill(index + 1);
                    plan.TryUndo();
                }
            };
            fill(0);
            Assert.Greater(asked, 0, "there are layouts that put the choice to the player");
            TestContext.WriteLine(tried + " layouts, " + asked + " ask; winners: " + string.Join(" | ", winners));
            foreach (string winner in winners) StringAssert.Contains("TJunction", winner);
            // (1,2) (3,1) (3,2) (3,3) (3,4); the unused South cell may be empty or hold a spare piece
            var distinct = winners.Select(w => { var p = w.Split(' '); return p[0] + " " + p[2] + " " + p[3] + " " + p[4]; }).Distinct().ToList();
            CollectionAssert.AreEquivalent(new[]
            {
                "Straight/West TJunction/West Straight/South Corner/South",
                "Straight/West Corner/West Straight/South TJunction/South"
            }, distinct);
        }

        [Test]
        public void EarlierLevels_HandOutNoJunction()
        {
            Assert.AreEqual(0, Level01PlanFactory.Definition().CreatePlan().Setup.TJunctionCount);
            Assert.AreEqual(0, Level02_FirstTurn.CreateSetup().TJunctionCount);
            Assert.IsFalse(new PlanSession(Level02_FirstTurn.Definition().CreatePlan()).OffersJunctions);
        }
    }
}
