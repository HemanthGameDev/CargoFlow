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
    /// <summary>The cross-junction in the pure simulation and plan: ports, rotations, connections, which way a run takes,
    /// inventory and editing, and every layout of Level 04.</summary>
    public class CrossJunctionTests
    {
        private static readonly GridPos S1 = new GridPos(1, 2), X = new GridPos(3, 2), South = new GridPos(3, 1), Last = new GridPos(3, 0);
        private static readonly GridPos Centre = new GridPos(1, 1);

        private static PlanSession Level04() { return new PlanSession(new BuildPlan(Level04_TheCrossroad.CreateSetup())); }

        private static void Put(PlanSession s, PlanTool tool, GridPos cell, Side entry, Side exit)
        {
            Assert.AreEqual(TapOutcome.Placed, CornerPlacementTests.Place(s, tool, cell, entry, exit), cell.ToString());
        }

        private static void Cross(PlanSession s, GridPos cell, Side entry) { Put(s, PlanTool.CrossJunction, cell, entry, entry.Opposite()); }

        private static BoardState Start(PlanSession s) { return Level04_TheCrossroad.CreateStartState(s.Plan.ToLayout()); }

        private static void Continue(RunSession run)
        {
            for (int i = 0; i < 40 && run.State == RunState.Running; i++) run.Step();
        }

        private static RunSession Play(BoardState start)
        {
            var run = new RunSession(start);
            Continue(run);
            return run;
        }

        private static RunSession Play(PlanSession s) { return Play(Start(s)); }

        private static void Solve(PlanSession s)
        {
            Put(s, PlanTool.Straight, S1, Side.West, Side.East);
            Cross(s, X, Side.West);
            Put(s, PlanTool.Straight, South, Side.North, Side.South);
            Put(s, PlanTool.Corner, Last, Side.North, Side.East);
        }

        // ---------- The piece ----------

        [TestCase(Side.South)]
        [TestCase(Side.West)]
        [TestCase(Side.North)]
        [TestCase(Side.East)]
        public void EachRotation_TakesOneSide_AndOffersTheOtherThree_StraightAheadIncluded(Side entry)
        {
            var piece = new BeltCell(X, PieceKind.CrossJunction, entry, entry.Opposite());
            Assert.IsFalse(piece.HasExit);
            Side[] outputs = Enumerable.Range(0, 4).Select(i => (Side)i).Where(s => s != entry).ToArray();
            CollectionAssert.AreEquivalent(outputs, Enumerable.Range(0, 4).Select(i => (Side)i).Where(piece.IsOutput));
            CollectionAssert.AreEquivalent(outputs, BranchResolver.Branches(PieceKind.CrossJunction, entry));
            foreach (Side exit in outputs)
            {
                BeltCell chosen = piece.Choose(exit);
                Assert.IsTrue(chosen.HasExit, exit.ToString());
                Assert.AreEqual(exit, chosen.Exit);
                CollectionAssert.AreEqual(new[] { exit }, Enumerable.Range(0, 4).Select(i => (Side)i).Where(chosen.IsOutput));
                Assert.Throws<ArgumentException>(() => chosen.Choose(exit), "chosen once");
            }
            Assert.Throws<ArgumentException>(() => piece.Choose(entry), "no U-turn");
            Assert.Throws<ArgumentException>(() => new BeltCell(X, PieceKind.CrossJunction, entry, entry));
            Assert.IsTrue(PlacedPiece.IsValid(PieceKind.CrossJunction, entry, entry.Opposite()));
            foreach (Side other in outputs.Where(s => s != entry.Opposite()))
                Assert.IsFalse(PlacedPiece.IsValid(PieceKind.CrossJunction, entry, other), "a plan never stores a chosen way");
            Assert.AreEqual("LEFT", BranchResolver.NameOf(entry, BranchResolver.LeftOf(entry)));
            Assert.AreEqual("STRAIGHT", BranchResolver.NameOf(entry, entry.Opposite()));
            Assert.AreEqual("RIGHT", BranchResolver.NameOf(entry, BranchResolver.RightOf(entry)));
            Assert.Throws<ArgumentException>(() => BranchResolver.NameOf(entry, entry));
        }

        [Test]
        public void Rotate_TurnsAQuarter_ForTheToolAndForAPlacedPiece()
        {
            PlanSession s = Level04();
            Assert.IsTrue(s.OffersCrossJunctions);
            Assert.IsFalse(s.OffersJunctions);
            s.SelectTool(PlanTool.CrossJunction);
            var turns = new[] { Side.South, Side.West, Side.North, Side.East, Side.South };
            foreach (Side side in turns)
            {
                Side entry, exit;
                s.GetOrientation(PlanTool.CrossJunction, out entry, out exit);
                Assert.AreEqual(side, entry);
                Assert.AreEqual(side.Opposite(), exit);
                s.Rotate();
            }
            Cross(s, X, Side.South);
            Assert.AreEqual(TapOutcome.Selected, s.Tap(X));
            foreach (Side side in turns.Skip(1))
            {
                s.Rotate();
                Assert.AreEqual(side, s.Plan.GetPiece(X).Entry);
                Assert.AreEqual(0, s.Plan.GetRemaining(PieceKind.CrossJunction), "rotating spends nothing");
            }
            s.ClearSelection();
            s.Undo();
            Assert.AreEqual(Side.East, s.Plan.GetPiece(X).Entry, "Undo takes back the last turn");
        }

        [Test]
        public void Inventory_IsSpentByPlacing_AndReturnedByUndoRemovalAndReset()
        {
            PlanSession s = Level04();
            Assert.AreEqual(2, s.Plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(1, s.Plan.GetRemaining(PieceKind.Corner));
            Assert.AreEqual(1, s.Plan.GetRemaining(PieceKind.CrossJunction));
            Assert.AreEqual(0, s.Plan.GetRemaining(PieceKind.TJunction));
            Cross(s, X, Side.West);
            Assert.AreEqual(0, s.Plan.GetRemaining(PieceKind.CrossJunction));
            Assert.AreEqual(TapOutcome.Rejected, s.Tap(South));
            Assert.AreEqual(PlanResult.NoInventory, s.LastResult);
            StringAssert.Contains("Cross-junction", s.Message);
            s.Undo();
            Assert.AreEqual(1, s.Plan.GetRemaining(PieceKind.CrossJunction));
            Cross(s, X, Side.West);
            Put(s, PlanTool.Straight, S1, Side.West, Side.East);
            Assert.AreEqual(TapOutcome.Selected, s.Tap(X));
            s.Undo(); // removes the selected junction, not the last piece
            Assert.IsNull(s.Plan.GetPiece(X));
            Assert.IsNotNull(s.Plan.GetPiece(S1));
            Assert.AreEqual(1, s.Plan.GetRemaining(PieceKind.CrossJunction));
            s.Undo(); // the removal
            Assert.AreEqual(PieceKind.CrossJunction, s.Plan.GetPiece(X).Kind);
            s.Reset();
            Assert.AreEqual(0, s.Plan.PlacedCount);
            Assert.AreEqual(1, s.Plan.GetRemaining(PieceKind.CrossJunction));
            Assert.AreEqual(2, s.Plan.GetRemaining(PieceKind.Straight));
        }

        [Test]
        public void ConnectionRule_NeedsTheEntryAndOneWayOut_AndNothingFeedingAnOutput()
        {
            var setup = new PlanSetup(3, 3, new[] { new SourceConfig(new GridPos(0, 1), Side.East) },
                new[] { new DockConfig(new GridPos(1, 2), "A", Side.South) }, null, null, new[] { Centre }, 0, 0, true, 0, 1);
            var plan = new BuildPlan(setup);
            Assert.AreEqual(PlanResult.Ok, plan.CheckPlace(Centre, PieceKind.CrossJunction, Side.West, Side.East));
            Assert.AreEqual(PlanResult.BadConnection, plan.CheckPlace(Centre, PieceKind.CrossJunction, Side.South, Side.North),
                "the source runs into an output");
        }

        // ---------- Which way a parcel goes ----------

        private enum Beyond { Nothing, Stub, WrongWay, Dock }

        // A 3x3 board: the cross in the middle, the source on the side it is entered from, and on each way out, as a
        // parcel sees it, nothing, a belt that takes it and leads off the board, a belt running into the junction, or a dock.
        private static BoardState Board(Side entry, Beyond left, Beyond straight, Beyond right)
        {
            var belts = new List<BeltCell> { new BeltCell(Centre, PieceKind.CrossJunction, entry, entry.Opposite()) };
            var docks = new List<DockConfig>();
            Side[] ways = BranchResolver.Branches(PieceKind.CrossJunction, entry);
            var beyond = new[] { left, straight, right };
            for (int i = 0; i < 3; i++)
            {
                GridPos at = Centre.Step(ways[i]);
                if (beyond[i] == Beyond.Stub) belts.Add(new BeltCell(at, PieceKind.Straight, ways[i].Opposite(), ways[i]));
                if (beyond[i] == Beyond.WrongWay) belts.Add(new BeltCell(at, PieceKind.Straight, ways[i], ways[i].Opposite()));
                if (beyond[i] == Beyond.Dock) docks.Add(new DockConfig(at, "A", ways[i].Opposite()));
            }
            GridPos source = Centre.Step(entry);
            var layout = new BoardLayout(3, 3, belts, new[] { new SourceConfig(source, entry.Opposite()) }, docks);
            return new BoardState(layout, new[] { new ParcelState("P", "A", source) });
        }

        private static IEnumerable<TestCaseData> Entries()
        {
            for (int i = 0; i < 4; i++) yield return new TestCaseData((Side)i);
        }

        [TestCaseSource(nameof(Entries))]
        public void OneConnectedWay_IsFollowed_EvenToADeadEnd(Side entry)
        {
            Side[] ways = BranchResolver.Branches(PieceKind.CrossJunction, entry);
            for (int i = 0; i < 3; i++)
            {
                BoardState start = Board(entry, i == 0 ? Beyond.Stub : Beyond.Nothing,
                    i == 1 ? Beyond.Stub : Beyond.Nothing, i == 2 ? Beyond.Stub : Beyond.WrongWay);
                BranchChoice choice = BranchResolver.Decide(start, Centre);
                Assert.AreEqual(BranchOutcome.OnlyConnection, choice.Outcome);
                Assert.AreEqual(ways[i], choice.Chosen);
                RunSession run = Play(start);
                Assert.AreEqual(RunState.Failed, run.State);
                Assert.AreEqual(Centre.Step(ways[i]), run.LastResult.Cell, "falls off the end of that belt");
            }
        }

        [TestCaseSource(nameof(Entries))]
        public void NothingConnected_NoWayIsInvented(Side entry)
        {
            foreach (Beyond beyond in new[] { Beyond.Nothing, Beyond.WrongWay })
            {
                BoardState start = Board(entry, beyond, beyond, beyond);
                BranchChoice choice = BranchResolver.Decide(start, Centre);
                Assert.AreEqual(BranchOutcome.NoConnection, choice.Outcome);
                Assert.IsNull(choice.Chosen);
                RunSession run = Play(start);
                Assert.AreEqual(RunState.Failed, run.State);
                Assert.AreEqual(Centre, run.LastResult.Cell);
                Assert.IsNull(run.LastResult.Target);
                Assert.AreEqual(Centre, run.CurrentState.Parcels[0].Position, "no teleport, no U-turn");
            }
        }

        [TestCaseSource(nameof(Entries))]
        public void TheOnlyWayThatReachesTheReceiver_IsTaken_WithoutAsking(Side entry)
        {
            Side[] ways = BranchResolver.Branches(PieceKind.CrossJunction, entry);
            for (int i = 0; i < 3; i++)
            {
                BoardState start = Board(entry, i == 0 ? Beyond.Dock : Beyond.Stub, i == 1 ? Beyond.Dock : Beyond.Stub,
                    i == 2 ? Beyond.Dock : Beyond.Stub);
                BranchChoice choice = BranchResolver.Decide(start, Centre);
                Assert.AreEqual(BranchOutcome.Delivers, choice.Outcome);
                Assert.AreEqual(ways[i], choice.Chosen);
                RunSession run = Play(start);
                Assert.AreEqual(RunState.Won, run.State);
                Assert.AreEqual(Centre.Step(ways[i]), run.CurrentState.Parcels[0].Position);
            }
        }

        [TestCaseSource(nameof(Entries))]
        public void SeveralDeadWays_ArePutToThePlayer_AndEachCanBeTaken(Side entry)
        {
            BoardState start = Board(entry, Beyond.Stub, Beyond.Stub, Beyond.Stub);
            RunSession first = Play(start);
            Assert.AreEqual(RunState.AwaitingChoice, first.State);
            CollectionAssert.AreEqual(BranchResolver.Branches(PieceKind.CrossJunction, entry), first.PendingChoice.Options);
            Assert.AreEqual("No way reaches the receiver. Choose LEFT, STRAIGHT or RIGHT.", first.PendingChoice.Explanation);
            foreach (Side way in first.PendingChoice.Options)
            {
                RunSession run = Play(start);
                Assert.IsFalse(run.ChooseBranch(entry), "no U-turn");
                Assert.IsTrue(run.ChooseBranch(way));
                Assert.IsFalse(run.ChooseBranch(way), "asked once");
                Continue(run);
                Assert.AreEqual(RunState.Failed, run.State);
                Assert.AreEqual(Centre.Step(way), run.LastResult.Cell);
                Assert.AreEqual(way, run.CurrentState.Layout.GetBelt(Centre).Exit);
                Assert.IsTrue(run.CurrentState.Layout.GetBelt(Centre).HasExit);
                Assert.IsFalse(run.InitialState.Layout.GetBelt(Centre).HasExit, "for this run only");
            }
        }

        [TestCaseSource(nameof(Entries))]
        public void SeveralWaysToTheReceiver_AreAsked_AmongThoseOnly(Side entry)
        {
            var beyond = new[] { Beyond.Dock, Beyond.Dock, Beyond.Dock };
            for (int dead = -1; dead < 3; dead++)
            {
                var mix = (Beyond[])beyond.Clone();
                if (dead >= 0) mix[dead] = Beyond.Stub;
                BoardState start = Board(entry, mix[0], mix[1], mix[2]);
                RunSession run = Play(start);
                Assert.AreEqual(RunState.AwaitingChoice, run.State);
                Side[] ways = BranchResolver.Branches(PieceKind.CrossJunction, entry);
                CollectionAssert.AreEqual(ways.Where((w, i) => i != dead).ToArray(), run.PendingChoice.Options);
                StringAssert.StartsWith("Several ways reach the receiver.", run.PendingChoice.Explanation);
                if (dead >= 0) Assert.IsFalse(run.ChooseBranch(ways[dead]), "a dead way is not offered");
                Side way = run.PendingChoice.Options[0];
                Assert.IsTrue(run.ChooseBranch(way));
                Continue(run);
                Assert.AreEqual(RunState.Won, run.State);
                Assert.AreEqual(Centre.Step(way), run.CurrentState.Parcels[0].Position);
            }
        }

        [Test]
        public void PauseResumeAndStop_WhileWaiting()
        {
            RunSession run = Play(Board(Side.West, Beyond.Stub, Beyond.Stub, Beyond.Nothing));
            Assert.AreEqual("No way reaches the receiver. Choose LEFT or STRAIGHT.", run.PendingChoice.Explanation);
            Assert.IsFalse(run.ChooseBranch(Side.South), "not connected, so not offered");
            Assert.IsTrue(run.Pause());
            Assert.IsFalse(run.ChooseBranch(Side.East), "not while paused");
            Assert.IsTrue(run.Resume());
            Assert.AreEqual(RunState.AwaitingChoice, run.State);
            Assert.IsTrue(run.Stop());
            Assert.IsNull(run.PendingChoice);
            Assert.AreSame(run.InitialState, run.CurrentState);
        }

        [Test]
        public void RunDistances_GoOnFromEveryWayOut_ByTheLengthTravelled()
        {
            PlanSession s = Level04();
            Solve(s);
            Dictionary<GridPos, double> d = BeltPhase.EntryDistances(s.Plan);
            Assert.AreEqual(d[X] + BeltPhase.StraightLength, d[Level04_TheCrossroad.EastStubCell], 1e-9, "straight on");
            Assert.AreEqual(d[X] + BeltPhase.CornerLength, d[South], 1e-9, "turning right");
            Assert.AreEqual(d[X] + BeltPhase.CornerLength, d[Level04_TheCrossroad.NorthStubCell], 1e-9, "turning left");
        }

        // ---------- Level 04 ----------

        [Test]
        public void TheDesignedRoute_Delivers_RoundTheRightHandSide_WithoutAsking()
        {
            PlanSession s = Level04();
            Solve(s);
            RunSession run = Play(s);
            Assert.AreEqual(RunState.Won, run.State);
            Assert.AreEqual(6, run.Ticks);
            Assert.AreEqual(Side.South, run.CurrentState.Layout.GetBelt(X).Exit);
            Assert.IsFalse(s.Plan.GetBelt(X).HasExit);
        }

        [Test]
        public void AnUnfinishedRoute_AsksAmongTheConnectedWays_ThenLosesTheParcelThere()
        {
            PlanSession s = Level04();
            Put(s, PlanTool.Straight, S1, Side.West, Side.East);
            Cross(s, X, Side.West);
            RunSession run = Play(s);
            Assert.AreEqual(RunState.AwaitingChoice, run.State);
            CollectionAssert.AreEqual(new[] { Side.North, Side.East }, run.PendingChoice.Options);
            Put(s, PlanTool.Straight, South, Side.North, Side.South);
            run = Play(s);
            CollectionAssert.AreEqual(new[] { Side.North, Side.East, Side.South }, run.PendingChoice.Options);
            Assert.IsTrue(run.ChooseBranch(Side.East));
            Continue(run);
            Assert.AreEqual(Level04_TheCrossroad.EastStubCell, run.LastResult.Cell);
        }

        // Every way of filling the four cells from the inventory.
        [Test]
        public void EveryLayout_EndsOrAsks_AndEveryWinnerUsesTheCross()
        {
            var cells = new[] { S1, X, South, Last };
            var choices = new List<Tuple<PlanTool, Side, Side>> { null };
            for (int a = 0; a < 4; a++)
            {
                choices.Add(Tuple.Create(PlanTool.Straight, (Side)a, ((Side)a).Opposite()));
                choices.Add(Tuple.Create(PlanTool.CrossJunction, (Side)a, ((Side)a).Opposite()));
                for (int b = 0; b < 4; b++)
                    if (((Side)b).IsAdjacentTo((Side)a)) choices.Add(Tuple.Create(PlanTool.Corner, (Side)a, (Side)b));
            }
            var winners = new List<string>();
            var plan = new BuildPlan(Level04_TheCrossroad.CreateSetup());
            int tried = 0, asked = 0;
            Action<int> fill = null;
            fill = index =>
            {
                if (index == cells.Length)
                {
                    tried++;
                    RunSession run = Play(Level04_TheCrossroad.CreateStartState(plan.ToLayout()));
                    Assert.AreNotEqual(RunState.Running, run.State, "every run ends or asks");
                    if (run.State == RunState.AwaitingChoice)
                    {
                        asked++;
                        Assert.GreaterOrEqual(run.PendingChoice.Options.Count, 2);
                        foreach (Side side in run.PendingChoice.Options)
                        {
                            RunSession again = Play(Level04_TheCrossroad.CreateStartState(plan.ToLayout()));
                            Assert.IsTrue(again.ChooseBranch(side));
                            Continue(again);
                            Assert.AreEqual(RunState.Failed, again.State, "one receiver: a way that reaches it is never a question");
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
            TestContext.WriteLine(tried + " layouts, " + asked + " ask; winners: " + string.Join(" | ", winners));
            Assert.Greater(asked, 0);
            CollectionAssert.AreEquivalent(new[]
            {
                "Straight/West CrossJunction/West Straight/North Corner/North",
                "Straight/West Corner/West Straight/North CrossJunction/North"
            }, winners);
        }

        [Test]
        public void EarlierLevels_HandOutNoCross_AndLevel04IsSelected()
        {
            Assert.AreEqual(0, Level01PlanFactory.Definition().CreatePlan().Setup.CrossJunctionCount);
            Assert.AreEqual(0, Level02_FirstTurn.CreateSetup().CrossJunctionCount);
            Assert.AreEqual(0, Level03_ChooseYourRoute.CreateSetup().CrossJunctionCount);
            LevelDefinition level = LevelDefinition.Of(LevelId.Level04TheCrossroad);
            Assert.AreEqual("LEVEL 04 — THE CROSSROAD", level.Title);
            Assert.AreEqual("Guide the parcel through the four-way junction and deliver it.", level.Subtitle);
            Assert.IsTrue(level.DropsLostParcels);
        }
    }
}
