using CargoFlow.Simulation;
using CargoFlow.Simulation.Run;
using NUnit.Framework;

namespace CargoFlow.Tests
{
    /// <summary>
    /// The two "never finishes" failures of the design brief: deadlock (no active parcel can move and the board is not
    /// complete) and cycle (the complete logical state repeats before every parcel is delivered).
    /// </summary>
    public class RunNoProgressTests
    {
        // A closed ring on a 4x4 board, fed from a source at (0,1):
        //   source (0,1) East -> merger (1,1) [inputs West and East, out North] -> corner (1,2) S->E -> corner (2,2) W->S
        //   -> corner (2,1) N->W -> back into the merger from the East. The dock at (3,3) can never be reached.
        private static readonly GridPos Source = new GridPos(0, 1), Merger = new GridPos(1, 1);
        private static readonly GridPos TopLeft = new GridPos(1, 2), TopRight = new GridPos(2, 2), BottomRight = new GridPos(2, 1);

        private static BoardLayout Ring()
        {
            return new BoardLayout(4, 4,
                new[]
                {
                    new BeltCell(Merger, PieceKind.Merger, Side.South, Side.North),
                    new BeltCell(TopLeft, PieceKind.Corner, Side.South, Side.East),
                    new BeltCell(TopRight, PieceKind.Corner, Side.West, Side.South),
                    new BeltCell(BottomRight, PieceKind.Corner, Side.North, Side.West),
                },
                new[] { new SourceConfig(Source, Side.East) },
                new[] { new DockConfig(new GridPos(3, 3), "DEPOT_A", Side.West) });
        }

        [Test]
        public void AParcelGoingRoundAClosedRing_FailsAsACycle_NotForever()
        {
            var run = new RunSession(new BoardState(Ring(), new[] { new ParcelState("P1", "DEPOT_A", Source) }));
            for (int i = 0; i < 40 && run.State == RunState.Running; i++) run.Step();

            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreEqual(OutcomeKind.Cycle, run.LastResult.Outcome);
            Assert.AreEqual("P1", run.LastResult.ParcelId);
            Assert.Less(run.Ticks, 20, "a ring of four cells repeats within a few laps");
            StringAssert.Contains("round in circles", RunFeedback.Describe(run.LastResult));
            Assert.AreEqual("ENDLESS LOOP", RunFeedback.Title(OutcomeKind.Cycle));
        }

        [Test]
        public void TheCycleFailure_LeavesTheTickStartStateInPlace()
        {
            var run = new RunSession(new BoardState(Ring(), new[] { new ParcelState("P1", "DEPOT_A", Source) }));
            BoardState lastRunning = run.CurrentState;
            while (run.State == RunState.Running)
            {
                lastRunning = run.CurrentState;
                run.Step();
            }
            Assert.AreSame(lastRunning, run.CurrentState);
            Assert.AreSame(lastRunning, run.LastResult.State);
        }

        [Test]
        public void AFullRingWhereEveryParcelWaits_FailsAsADeadlock_OnTheFirstTick()
        {
            var parcels = new[]
            {
                new ParcelState("P1", "DEPOT_A", Merger, enteredBy: Side.East),
                new ParcelState("P2", "DEPOT_A", TopLeft),
                new ParcelState("P3", "DEPOT_A", TopRight),
                new ParcelState("P4", "DEPOT_A", BottomRight),
            };
            var start = new BoardState(Ring(), parcels);
            var run = new RunSession(start);
            StepReport report = run.Step();

            Assert.IsTrue(report.Accepted);
            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreEqual(OutcomeKind.Deadlock, run.LastResult.Outcome);
            Assert.AreEqual("P1", run.LastResult.ParcelId);          // lowest ID still on the board
            Assert.AreEqual(Merger, run.LastResult.Cell.Value);
            Assert.AreEqual(TopLeft, run.LastResult.Target.Value);   // where it was waiting to go
            Assert.AreSame(start, run.CurrentState);
            Assert.AreEqual("TRAFFIC JAM", RunFeedback.Title(OutcomeKind.Deadlock));
            StringAssert.Contains("will never clear", RunFeedback.Describe(run.LastResult));
        }

        [Test]
        public void ParcelsWaitingBehindAMovingParcel_AreNotADeadlock()
        {
            // two parcels queued nose to tail on the ring with free cells ahead: the front one moves, so the tick progressed
            var parcels = new[]
            {
                new ParcelState("P1", "DEPOT_A", TopLeft),
                new ParcelState("P2", "DEPOT_A", Merger, enteredBy: Side.West),
            };
            var run = new RunSession(new BoardState(Ring(), parcels));
            run.Step();
            Assert.AreEqual(RunState.Running, run.State, run.LastResult.Outcome.ToString());
        }

        [Test]
        public void CycleKey_SeesAJunctionsSetting_ThatTheStateHashLeavesOut()
        {
            var cell = new GridPos(1, 1);
            var open = new BeltCell(cell, PieceKind.TJunction, Side.South, Side.North); // way out not chosen yet
            Assert.IsFalse(open.HasExit);
            BeltCell set = open.Choose(Side.East);
            BoardLayout a = new BoardLayout(3, 3, new[] { open }, new SourceConfig[0], new DockConfig[0]);
            BoardLayout b = new BoardLayout(3, 3, new[] { set }, new SourceConfig[0], new DockConfig[0]);
            var parcel = new[] { new ParcelState("P1", "D", new GridPos(0, 0)) };

            Assert.AreEqual(StateHasher.Hash(new BoardState(a, parcel)), StateHasher.Hash(new BoardState(b, parcel)));
            Assert.AreNotEqual(StateHasher.CycleKey(new BoardState(a, parcel)), StateHasher.CycleKey(new BoardState(b, parcel)));
        }
    }
}
