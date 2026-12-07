using System.Collections.Generic;
using System.Linq;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using NUnit.Framework;

namespace CargoFlow.Tests
{
    /// <summary>The merger in the pure simulation and plan: ports, rotations, editing and inventory, who is admitted when,
    /// and what a run does on every arrangement of the technical test board.</summary>
    public class MergerTests
    {
        private static readonly GridPos M = MergerTestBench.MergerCell, WestFeed = MergerTestBench.WestFeedCell;
        private static readonly GridPos EastFeed = MergerTestBench.EastFeedCell, Out = MergerTestBench.OutCell;
        private const string WestId = MergerTestBench.WestParcel, EastId = MergerTestBench.EastParcel;

        private static PlanSession Bench(MergerBenchCase which)
        {
            return new PlanSession(new BuildPlan(MergerTestBench.CreateSetup(which)));
        }

        private static PlanSession Built(MergerBenchCase which)
        {
            PlanSession s = Bench(which);
            if (MergerTestBench.HasWest(which)) Put(s, PlanTool.Straight, WestFeed, Side.West, Side.East);
            Put(s, PlanTool.Merger, M, Side.North, Side.South);
            return s;
        }

        private static void Put(PlanSession s, PlanTool tool, GridPos cell, Side entry, Side exit)
        {
            Assert.AreEqual(TapOutcome.Placed, CornerPlacementTests.Place(s, tool, cell, entry, exit), cell + " " + s.Message);
        }

        private static RunSession Start(MergerBenchCase which, PlanSession s)
        {
            return new RunSession(MergerTestBench.CreateStartState(which, s.Plan.ToLayout()));
        }

        private static ParcelState Of(BoardState state, string id) { return state.Parcels.Single(p => p.Id == id); }

        // Runs to the end and records, for every accepted tick, where each parcel stands after it.
        private static List<BoardState> Play(RunSession run)
        {
            var states = new List<BoardState> { run.CurrentState };
            for (int i = 0; i < 60 && run.State == RunState.Running; i++)
                if (run.Step().Accepted && run.State != RunState.Failed) states.Add(run.CurrentState);
            return states;
        }

        // The tick after which the parcel first stands on the cell; -1 if it never does.
        private static int Reached(List<BoardState> states, string id, GridPos cell)
        {
            foreach (BoardState state in states)
                if (state.Parcels.Any(p => p.Id == id && p.Position == cell)) return state.Tick;
            return -1;
        }

        private static void AssertNeverTogether(List<BoardState> states)
        {
            foreach (BoardState state in states)
            {
                var cells = state.Parcels.Where(p => !p.Delivered).Select(p => p.Position).ToArray();
                Assert.AreEqual(cells.Length, cells.Distinct().Count(), "two parcels on one cell at tick " + state.Tick);
            }
        }

        // ---------- The piece ----------

        [TestCase(Side.South, Side.West, Side.East, Side.North)]
        [TestCase(Side.West, Side.North, Side.South, Side.East)]
        [TestCase(Side.North, Side.East, Side.West, Side.South)]
        [TestCase(Side.East, Side.South, Side.North, Side.West)]
        public void EachRotation_HasTwoWaysIn_OneOut_AndTheFarSideClosed(Side output, Side first, Side second, Side closed)
        {
            var piece = new BeltCell(M, PieceKind.Merger, closed, output);
            Assert.IsTrue(piece.HasExit);
            Assert.IsFalse(piece.IsJunction);
            Assert.AreEqual(first, BeltCell.FirstInput(output));
            Assert.AreEqual(second, BeltCell.SecondInput(output));
            foreach (Side side in new[] { Side.North, Side.East, Side.South, Side.West })
            {
                Assert.AreEqual(side == first || side == second, piece.Accepts(side), "accepts " + side);
                Assert.AreEqual(side == output, piece.IsOutput(side), "sends " + side);
            }
            Assert.IsTrue(PlacedPiece.IsValid(PieceKind.Merger, closed, output));
            Assert.IsFalse(PlacedPiece.IsValid(PieceKind.Merger, first, output));
            Assert.Throws<System.ArgumentException>(() => new BeltCell(M, PieceKind.Merger, first, output));
        }

        [Test]
        public void ConnectionRules_RefuseABeltFeedingTheClosedSide_AndAcceptASingleInput()
        {
            var cell = new GridPos(1, 1);
            var source = new[] { new SourceConfig(new GridPos(0, 1), Side.East) };
            var intoTheBack = new[] { new BeltCell(new GridPos(1, 2), PieceKind.Straight, Side.North, Side.South) };
            var refused = new BuildPlan(new PlanSetup(3, 3, source, null, intoTheBack, null, new[] { cell }, 0, 0, true,
                mergerCount: 1));
            Assert.AreEqual(PlanResult.BadConnection, refused.TryPlace(cell, PieceKind.Merger, Side.North, Side.South));
            Assert.AreEqual(1, refused.GetRemaining(PieceKind.Merger));

            var alone = new BuildPlan(new PlanSetup(3, 3, source, null, null, null,
                new[] { cell, new GridPos(1, 0) }, 0, 0, true, mergerCount: 1));
            Assert.AreEqual(PlanResult.Ok, alone.TryPlace(cell, PieceKind.Merger, Side.North, Side.South));
        }

        // ---------- Planning ----------

        [Test]
        public void SelectRotatePlaceReselectEditUndoAndReset_KeepTheInventoryRight()
        {
            PlanSession s = Bench(MergerBenchCase.Simultaneous);
            Assert.IsTrue(s.OffersMergers && s.OffersCorners && s.OffersJunctions && s.OffersCrossJunctions && s.OffersDiverters);
            s.ToggleTool(PlanTool.Merger);
            Assert.AreEqual(PieceKind.Merger, PlanSession.KindOf(s.SelectedTool));
            StringAssert.Contains("Merger", s.Message);
            Side entry, exit;
            var outputs = new List<Side>();
            for (int i = 0; i < 4; i++)
            {
                s.GetOrientation(PlanTool.Merger, out entry, out exit);
                Assert.AreEqual(exit.Opposite(), entry);
                outputs.Add(exit);
                s.Rotate();
            }
            CollectionAssert.AreEqual(new[] { Side.South, Side.West, Side.North, Side.East }, outputs, "clockwise from South");

            Put(s, PlanTool.Merger, M, Side.North, Side.South);
            Assert.AreEqual(0, s.Plan.GetRemaining(PieceKind.Merger));
            s.SelectTool(PlanTool.Merger);
            Assert.AreEqual(TapOutcome.Rejected, s.Tap(WestFeed));
            StringAssert.Contains("No Mergers left", s.Message);

            Assert.AreEqual(TapOutcome.Selected, s.Tap(M));
            s.Rotate();
            Assert.AreNotEqual(Side.South, s.Plan.GetPiece(M).Exit);
            Assert.AreEqual(0, s.Plan.GetRemaining(PieceKind.Merger), "turning costs nothing");
            Assert.AreEqual(PlanResult.Ok, s.Plan.TryUndo());
            Assert.AreEqual(Side.South, s.Plan.GetPiece(M).Exit);

            s.ClearSelection();
            Assert.AreEqual(TapOutcome.Selected, s.Tap(M));
            Assert.AreEqual(PlanResult.Ok, s.Undo(), "undo removes the selected piece");
            Assert.IsNull(s.Plan.GetPiece(M));
            Assert.AreEqual(1, s.Plan.GetRemaining(PieceKind.Merger));
            Assert.AreEqual(PlanResult.Ok, s.Undo());
            Assert.IsNotNull(s.Plan.GetPiece(M));

            s.Reset();
            Assert.AreEqual(0, s.Plan.PlacedCount);
            Assert.AreEqual(1, s.Plan.GetRemaining(PieceKind.Merger));
        }

        // ---------- Arbitration ----------

        private static MergeClaim Claim(string id, Side input, int arrived) { return new MergeClaim(id, M, input, arrived); }

        [Test]
        public void TheLongestWaiting_ComesFirst_WhateverCameLast()
        {
            var claims = new[] { Claim("A", Side.West, 5), Claim("B", Side.East, 3) };
            foreach (Side? last in new Side?[] { null, Side.West, Side.East })
                Assert.AreEqual("B", MergeArbiter.Choose(claims, Side.South, last).ParcelId);
        }

        [TestCase(Side.South, null, Side.West)]
        [TestCase(Side.South, Side.West, Side.East)]
        [TestCase(Side.South, Side.East, Side.West)]
        [TestCase(Side.East, null, Side.South)]
        [TestCase(Side.East, Side.South, Side.North)]
        public void OnATie_TheInputsAlternate_StartingWithTheFirst(Side output, Side? last, Side expected)
        {
            var one = Claim("A", BeltCell.FirstInput(output), 4);
            var two = Claim("B", BeltCell.SecondInput(output), 4);
            Assert.AreEqual(expected, MergeArbiter.Choose(new[] { one, two }, output, last).Input);
            Assert.AreEqual(expected, MergeArbiter.Choose(new[] { two, one }, output, last).Input, "order plays no part");
        }

        // A merger with both inputs already waiting, tried with either record of who came last and either naming.
        [TestCase(null, WestId, EastId, Side.West)]
        [TestCase(null, EastId, WestId, Side.West)]
        [TestCase(Side.West, WestId, EastId, Side.East)]
        [TestCase(Side.East, WestId, EastId, Side.West)]
        public void TheResolver_AdmitsOne_RemembersIt_AndPaysNoHeedToIds(Side? last, string westId, string eastId, Side admitted)
        {
            BoardLayout layout = Built(MergerBenchCase.Simultaneous).Plan.ToLayout();
            var parcels = new[]
            {
                new ParcelState(westId, MergerTestBench.DestinationId, WestFeed, false, Side.West, 1),
                new ParcelState(eastId, MergerTestBench.DestinationId, EastFeed, false, Side.East, 1)
            };
            var record = last.HasValue ? new Dictionary<GridPos, Side> { { M, last.Value } } : null;
            var state = new BoardState(layout, parcels, 1, record);
            MergeClaim? foretold = MergeArbiter.Next(state, M);
            Assert.AreEqual(admitted, foretold.Value.Input);

            TickResult result = TickResolver.Resolve(state);
            ParcelState[] on = result.State.Parcels.Where(p => p.Position == M).ToArray();
            Assert.AreEqual(1, on.Length, "one at a time");
            Assert.AreEqual(foretold.Value.ParcelId, on[0].Id);
            Assert.AreEqual(admitted, on[0].EnteredBy);
            Assert.AreEqual(admitted, result.State.LastAdmitted[M]);
            Assert.IsNull(MergeArbiter.Next(result.State, M), "occupied");
        }

        [Test]
        public void NeitherSideCanBeStarved_AStreamAlternates()
        {
            // both feeds refilled with a new arrival on the same tick, again and again
            BoardLayout layout = Built(MergerBenchCase.Simultaneous).Plan.ToLayout();
            Side? last = null;
            var order = new List<Side>();
            for (int round = 0; round < 6; round++)
            {
                var state = new BoardState(layout, new[]
                {
                    new ParcelState(WestId, MergerTestBench.DestinationId, WestFeed, false, Side.West, round),
                    new ParcelState(EastId, MergerTestBench.DestinationId, EastFeed, false, Side.East, round)
                }, round, last.HasValue ? new Dictionary<GridPos, Side> { { M, last.Value } } : null);
                last = TickResolver.Resolve(state).State.LastAdmitted[M];
                order.Add(last.Value);
            }
            CollectionAssert.AreEqual(new[] { Side.West, Side.East, Side.West, Side.East, Side.West, Side.East }, order);
        }

        // ---------- Runs on the test board ----------

        [TestCase(MergerBenchCase.WestOnly, 5)]
        [TestCase(MergerBenchCase.EastOnly, 5)]
        public void OneInputAlone_Delivers(MergerBenchCase which, int ticks)
        {
            RunSession run = Start(which, Built(which));
            List<BoardState> states = Play(run);
            Assert.AreEqual(RunState.Won, run.State, run.LastResult.ToString());
            Assert.AreEqual(ticks, run.CurrentState.Tick);
            Assert.AreEqual(2, Reached(states, run.CurrentState.Parcels[0].Id, M));
        }

        // case, when West comes onto the merger, when East does, ticks to win
        [TestCase(MergerBenchCase.WestFirst, 2, 4, 7)]
        [TestCase(MergerBenchCase.EastFirst, 4, 2, 7)]
        [TestCase(MergerBenchCase.Simultaneous, 2, 4, 7)]
        [TestCase(MergerBenchCase.WaitsForOutput, 2, 4, 7)]
        public void TwoStreams_ShareTheOutput_OneAtATime(MergerBenchCase which, int west, int east, int ticks)
        {
            PlanSession s = Built(which);
            RunSession run = Start(which, s);
            List<BoardState> states = Play(run);
            Assert.AreEqual(RunState.Won, run.State, run.LastResult.ToString());
            Assert.AreEqual(ticks, run.CurrentState.Tick);
            Assert.AreEqual(west, Reached(states, WestId, M), "West");
            Assert.AreEqual(east, Reached(states, EastId, M), "East");
            Assert.IsTrue(run.CurrentState.Parcels.All(p => p.Delivered && p.Position == MergerTestBench.DockCell));
            AssertNeverTogether(states);

            // the same every time
            run.Stop();
            Assert.AreEqual(0, run.CurrentState.LastAdmitted.Count, "a new run has no memory");
            RunSession again = Start(which, s);
            Assert.AreEqual(StateHasher.Hash(states.Last()), StateHasher.Hash(Play(again).Last()));
        }

        [TestCase(MergerBenchCase.Simultaneous, 1, 2)]  // both come up on tick 1: East waits through ticks 2 and 3
        [TestCase(MergerBenchCase.WaitsForOutput, 2, 1)] // East comes up as West goes on: it waits one tick
        public void TheSecondParcel_WaitsOnItsOwnFeed(MergerBenchCase which, int arrives, int waits)
        {
            List<BoardState> states = Play(Start(which, Built(which)));
            Assert.AreEqual(arrives, Reached(states, EastId, EastFeed));
            for (int tick = arrives; tick <= arrives + waits; tick++)
                Assert.AreEqual(EastFeed, Of(states[tick], EastId).Position, "tick " + tick);
            Assert.AreEqual(M, Of(states[arrives + waits + 1], EastId).Position);
        }

        [Test]
        public void ADeadEndBehindTheMerger_LosesTheFirstParcel_AndTheOtherIsStillWaiting()
        {
            RunSession run = Start(MergerBenchCase.OutputDeadEnd, Built(MergerBenchCase.OutputDeadEnd));
            Play(run);
            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreEqual(WestId, run.LastResult.ParcelId);
            Assert.AreEqual(Out, run.LastResult.Cell.Value);
            Assert.AreEqual(EastFeed, Of(run.CurrentState, EastId).Position);
        }

        [Test]
        public void ADisconnectedEastSide_DoesNotStopTheWestOne()
        {
            RunSession run = Start(MergerBenchCase.EastDisconnected, Built(MergerBenchCase.EastDisconnected));
            Play(run);
            Assert.IsTrue(Of(run.CurrentState, WestId).Delivered, "West got through");
            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreEqual(EastId, run.LastResult.ParcelId);
            Assert.AreEqual(EastFeed, run.LastResult.Target.Value);
        }

        [Test]
        public void NoOutput_NoPathIsInvented()
        {
            RunSession run = Start(MergerBenchCase.NoOutput, Built(MergerBenchCase.NoOutput));
            Play(run);
            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreEqual(M, run.LastResult.Cell.Value);
            Assert.AreEqual(Out, run.LastResult.Target.Value);
        }

        [Test]
        public void NeitherInputConnected_TheParcelsNeverReachTheMerger()
        {
            // turned to send East, its inputs are South and North: neither feed meets one
            PlanSession s = Bench(MergerBenchCase.Simultaneous);
            Put(s, PlanTool.Straight, WestFeed, Side.West, Side.East);
            Put(s, PlanTool.Merger, M, Side.West, Side.East);
            BoardLayout layout = s.Plan.ToLayout();
            RunSession run = new RunSession(MergerTestBench.CreateStartState(MergerBenchCase.Simultaneous, layout));
            List<BoardState> states = Play(run);
            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreEqual(-1, Reached(states, WestId, M));
            Assert.AreEqual(-1, Reached(states, EastId, M));
        }

        [Test]
        public void AReceiverTakesOnlyItsCapacity()
        {
            Assert.AreEqual(1, new DockConfig(M, "X", Side.West).Capacity, "every level's receivers take one");
            RunSession run = Start(MergerBenchCase.Simultaneous, Built(MergerBenchCase.Simultaneous));
            Play(run);
            Assert.AreEqual(2, run.CurrentState.Parcels.Count(p => p.Delivered));
            Assert.AreEqual(2, run.CurrentState.Layout.GetDock(MergerTestBench.DockCell).Capacity);
        }

        [Test]
        public void TheBenchIsNotALevel_AndHandsOutAllSixConveyors()
        {
            // every LevelId is a chapter level on the map, and no bench scene is one of them
            CollectionAssert.AreEqual(Enumerable.Range(0, LevelCatalogue.Count).ToArray(), System.Enum.GetValues(typeof(LevelId)).Cast<int>().ToArray());
            Assert.IsFalse(LevelCatalogue.Levels.Any(l => l.Scene == "CargoFlowDiverterTest" || l.Scene == "CargoFlowMergerTest"), "the test benches are not levels");
            foreach (MergerBenchCase which in System.Enum.GetValues(typeof(MergerBenchCase)))
            {
                PlanSetup setup = MergerTestBench.CreateSetup(which);
                Assert.IsTrue(setup.StraightCount > 0 && setup.CornerCount > 0 && setup.TJunctionCount > 0 &&
                    setup.CrossJunctionCount > 0 && setup.DiverterCount > 0 && setup.MergerCount == 1, which.ToString());
                Assert.IsTrue(setup.IsBuildable(M));
                Built(which); // the intended pieces can be laid
            }
        }
    }
}
