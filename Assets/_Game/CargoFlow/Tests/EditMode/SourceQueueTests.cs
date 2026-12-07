using System.Collections.Generic;
using System.Linq;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using NUnit.Framework;

namespace CargoFlow.Tests
{
    /// <summary>
    /// The ordered source queue in the pure simulation: manifest order, release rule and tick, the win condition, occupancy
    /// with several parcels, identity, hashing and Stop. Everything is stepped through TickResolver and RunSession.
    ///
    /// The line board: source S (0,1) facing East, straights on (1,1) (2,1) (3,1), a dock on (4,1) entered from the West.
    /// With a manifest of three parcels the run is, tick by tick: 1 P1 sets off; 2 P2 is released onto S, P1 moves on;
    /// 3 P2 sets off; 4 P3 is released, P1 is delivered; 6 P2 is delivered; 8 P3 is delivered and the run is won.
    /// </summary>
    public class SourceQueueTests
    {
        private static readonly GridPos S = new GridPos(0, 1), Dock = new GridPos(4, 1);

        private static BoardLayout Line(int capacity = 3, string depot = "DEPOT_A", bool withBelts = true)
        {
            var belts = new List<BeltCell>();
            if (withBelts)
                for (int x = 1; x <= 3; x++) belts.Add(new BeltCell(new GridPos(x, 1), PieceKind.Straight, Side.West, Side.East));
            return new BoardLayout(5, 3, belts, new[] { new SourceConfig(S, Side.East) },
                new[] { new DockConfig(Dock, depot, Side.West, capacity) });
        }

        // A, B, A, to the one depot unless said otherwise; the IDs do not follow the order, the sequence does.
        private static ManifestEntry[] Aba(string second = "DEPOT_A")
        {
            return new[]
            {
                new ManifestEntry(3, "PARCEL_003", "A", "DEPOT_A"),
                new ManifestEntry(1, "PARCEL_009", "A", "DEPOT_A"),
                new ManifestEntry(2, "PARCEL_004", "B", second)
            };
        }

        private static BoardState Start(BoardLayout layout = null, ManifestEntry[] manifest = null)
        {
            return Manifest.CreateStart(layout ?? Line(), manifest ?? Aba());
        }

        private static ParcelState Of(BoardState state, string id) { return state.Parcels.Single(p => p.Id == id); }

        private static List<TickResult> Play(BoardState start, int max = 40)
        {
            var results = new List<TickResult>();
            BoardState state = start;
            for (int i = 0; i < max; i++)
            {
                TickResult r = TickResolver.Resolve(state);
                results.Add(r);
                state = r.State;
                if (r.Outcome != OutcomeKind.Running) break;
            }
            return results;
        }

        // ---------- The manifest and the start state ----------

        [Test]
        public void TheStartState_StagesTheFirstParcelAndQueuesTheRest_InManifestOrder()
        {
            BoardState start = Start();
            Assert.AreEqual(ParcelStatus.OnBoard, Of(start, "PARCEL_009").Status, "sequence 1 is staged");
            Assert.AreEqual(ParcelStatus.Queued, Of(start, "PARCEL_004").Status);
            Assert.AreEqual(ParcelStatus.Queued, Of(start, "PARCEL_003").Status);
            var inOrder = new[] { "PARCEL_009", "PARCEL_004", "PARCEL_003" };
            Assert.AreEqual(new[] { 1, 2, 3 }, inOrder.Select(id => Of(start, id).Sequence).ToArray());
            Assert.AreEqual(new[] { "A", "B", "A" }, inOrder.Select(id => Of(start, id).PackageTypeId).ToArray());
            Assert.IsTrue(start.HasQueued());
            Assert.IsFalse(start.AllDelivered());
        }

        [Test]
        public void TheManifestEntriesKeepTheirData_AndAreChecked()
        {
            var e = new ManifestEntry(2, "P", "B", "DEPOT_B", "SRC");
            Assert.AreEqual(2, e.Sequence);
            Assert.AreEqual("P", e.ParcelId);
            Assert.AreEqual("B", e.PackageTypeId);
            Assert.AreEqual("DEPOT_B", e.DestinationId);
            Assert.AreEqual("SRC", e.SourceId);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new ManifestEntry(0, "P", "A", "D"));
            Assert.Throws<System.ArgumentException>(() => Manifest.CreateStart(Line(),
                new[] { new ManifestEntry(1, "P1", "A", "D"), new ManifestEntry(1, "P2", "A", "D") }), "a sequence used twice");
            Assert.Throws<System.ArgumentException>(() => new ParcelState("P", "D", S, queued: true), "queued without a sequence");
        }

        [Test]
        public void ASequenceIsNotTheParcelID_OrTheListingOrder()
        {
            // listed 3, 1, 2 with IDs 003, 009, 004: none of them is the order
            BoardState state = Start();
            var order = new List<string>();
            foreach (TickResult r in Play(state))
            {
                foreach (ParcelState p in r.State.Parcels)
                    if (!p.Queued && state.Parcels.Single(q => q.Id == p.Id).Queued) order.Add(p.Id);
                state = r.State;
            }
            Assert.AreEqual(new[] { "PARCEL_004", "PARCEL_003" }, order.ToArray(), "released by sequence 2, then 3");
        }

        [Test]
        public void TwoSourcesKeepSeparateQueues_AndTheManifestNamesThemByID()
        {
            var layout = new BoardLayout(5, 5, null,
                new[] { new SourceConfig(new GridPos(0, 1), Side.East, "WEST"), new SourceConfig(new GridPos(0, 3), Side.East, "NORTH") },
                new[] { new DockConfig(new GridPos(4, 1), "D", Side.West) });
            BoardState start = Manifest.CreateStart(layout, new[]
            {
                new ManifestEntry(1, "A1", "A", "D", "WEST"), new ManifestEntry(2, "A2", "A", "D", "WEST"),
                new ManifestEntry(3, "B1", "B", "D", "NORTH"), new ManifestEntry(4, "B2", "B", "D", "NORTH")
            });
            Assert.AreEqual(new[] { false, true, false, true }, new[] { "A1", "A2", "B1", "B2" }.Select(id => Of(start, id).Queued).ToArray());
            Assert.AreEqual(new GridPos(0, 3), Of(start, "B2").Position);
            Assert.Throws<System.ArgumentException>(() => Manifest.CreateStart(layout, new[] { new ManifestEntry(1, "X", "A", "D", "NOPE") }));
        }

        [Test]
        public void AQueuedParcelMustWaitAtASource_AndTwoCannotShareASequenceThere()
        {
            Assert.Throws<System.ArgumentException>(() => new BoardState(Line(),
                new[] { new ParcelState("P", "DEPOT_A", new GridPos(1, 1), sequence: 1, queued: true) }));
            Assert.Throws<System.ArgumentException>(() => new BoardState(Line(), new[]
            {
                new ParcelState("P", "DEPOT_A", S, sequence: 2, queued: true), new ParcelState("Q", "DEPOT_A", S, sequence: 2, queued: true)
            }));
        }

        // ---------- Release ----------

        [Test]
        public void NothingIsReleasedWhileTheSourceIsOccupied_AndTheNextIsReleasedOnTheTickAfterItClears()
        {
            var results = Play(Start());
            // tick 1: P1 stands on the source at the start, so nothing is released
            Assert.IsTrue(Of(results[0].State, "PARCEL_004").Queued, "tick 1");
            Assert.AreEqual(new GridPos(1, 1), Of(results[0].State, "PARCEL_009").Position);
            // tick 2: the source was clear at its start: P2 is on it at the end, and has not moved
            ParcelState p2 = Of(results[1].State, "PARCEL_004");
            Assert.IsFalse(p2.Queued, "tick 2");
            Assert.AreEqual(S, p2.Position, "it is on the source and stays there for this tick");
            Assert.AreEqual(2, p2.ArrivedTick);
            Assert.IsTrue(Of(results[1].State, "PARCEL_003").Queued, "only one at a time");
            // tick 3: P2 sets off; the source is occupied at the start of the tick, so P3 stays queued
            Assert.AreEqual(new GridPos(1, 1), Of(results[2].State, "PARCEL_004").Position);
            Assert.IsTrue(Of(results[2].State, "PARCEL_003").Queued, "tick 3");
            // tick 4: clear at its start, so P3 is released
            Assert.IsFalse(Of(results[3].State, "PARCEL_003").Queued, "tick 4");
            Assert.AreEqual(S, Of(results[3].State, "PARCEL_003").Position);
        }

        [Test]
        public void EveryParcelIsReleasedExactlyOnce_AndNeverOntoAnOccupiedSource()
        {
            BoardState state = Start();
            var releasedAt = new Dictionary<string, int>();
            foreach (TickResult r in Play(Start()))
            {
                bool occupiedAtStart = state.Parcels.Any(p => !p.Queued && !p.Delivered && p.Position == S);
                int released = 0;
                foreach (ParcelState p in r.State.Parcels)
                {
                    if (state.Parcels.Single(q => q.Id == p.Id).Queued && !p.Queued)
                    {
                        released++;
                        Assert.IsFalse(releasedAt.ContainsKey(p.Id), p.Id + " released twice");
                        releasedAt[p.Id] = r.State.Tick;
                    }
                }
                Assert.LessOrEqual(released, 1, "one release at a time, tick " + r.State.Tick);
                if (occupiedAtStart) Assert.AreEqual(0, released, "released onto an occupied source, tick " + r.State.Tick);
                state = r.State;
            }
            Assert.AreEqual(2, releasedAt["PARCEL_004"]);
            Assert.AreEqual(4, releasedAt["PARCEL_003"]);
            Assert.AreEqual(2, releasedAt.Count);
        }

        [Test]
        public void AQueuedParcelOccupiesNoCell_AndFormsNoIntention()
        {
            // a source that leads nowhere: a queued parcel with an intention would be a RouteError; one without is simply released
            BoardLayout dead = Line(withBelts: false);
            var allQueued = new BoardState(dead, new[]
            {
                new ParcelState("P1", "DEPOT_A", S, sequence: 2, queued: true), new ParcelState("P2", "DEPOT_A", S, sequence: 1, queued: true)
            });
            TickResult r = TickResolver.Resolve(allQueued);
            Assert.AreEqual(OutcomeKind.Running, r.Outcome, "nothing moves and nothing fails");
            Assert.IsFalse(Of(r.State, "P2").Queued, "sequence 1 is released");
            Assert.IsTrue(Of(r.State, "P1").Queued);
            // the released one then fails on its own account, not the queue's
            TickResult next = TickResolver.Resolve(r.State);
            Assert.AreEqual(OutcomeKind.RouteError, next.Outcome);
            Assert.AreEqual("P2", next.ParcelId);
        }

        [Test]
        public void AQueuedParcelDoesNotBlockTheOneOnTheSource()
        {
            BoardState start = Start();
            Assert.AreEqual(3, start.Parcels.Count(p => p.Position == S), "all three carry the source's cell");
            TickResult r = TickResolver.Resolve(start);
            Assert.AreEqual(new GridPos(1, 1), Of(r.State, "PARCEL_009").Position, "the staged parcel sets off at once");
        }

        // ---------- The win ----------

        [Test]
        public void TheRunIsWonOnlyWhenEveryParcelIsDelivered_AndNeverBefore()
        {
            var results = Play(Start());
            Assert.AreEqual(8, results.Count);
            for (int i = 0; i < results.Count - 1; i++)
                Assert.AreEqual(OutcomeKind.Running, results[i].Outcome, "tick " + (i + 1) + " is not a win");
            TickResult last = results.Last();
            Assert.AreEqual(OutcomeKind.Won, last.Outcome);
            Assert.IsTrue(last.State.AllDelivered());
            Assert.IsFalse(last.State.HasQueued());
            Assert.IsTrue(last.State.Parcels.All(p => p.Status == ParcelStatus.Delivered));
            Assert.AreEqual(8, last.State.Tick);
            // deliveries: P1 on tick 4, P2 on 6, P3 on 8
            Assert.AreEqual(4, results.FindIndex(r => Of(r.State, "PARCEL_009").Delivered) + 1);
            Assert.AreEqual(6, results.FindIndex(r => Of(r.State, "PARCEL_004").Delivered) + 1);
            Assert.AreEqual(8, results.FindIndex(r => Of(r.State, "PARCEL_003").Delivered) + 1);
        }

        [Test]
        public void ATickWithNothingToMove_ButAQueuedParcelBehind_IsNotAWin()
        {
            // P1 is already delivered; P2 and P3 are queued; no parcel has an intention. This used to read as Won.
            var state = new BoardState(Line(), new[]
            {
                new ParcelState("P1", "DEPOT_A", Dock, true, sequence: 1),
                new ParcelState("P2", "DEPOT_A", S, sequence: 2, queued: true), new ParcelState("P3", "DEPOT_A", S, sequence: 3, queued: true)
            });
            TickResult r = TickResolver.Resolve(state);
            Assert.AreEqual(OutcomeKind.Running, r.Outcome);
            Assert.IsFalse(Of(r.State, "P2").Queued);
            Assert.IsTrue(Of(r.State, "P3").Queued);
        }

        [Test]
        public void AllDeliveredAtTheStart_IsStillWon_ForALegacyBoard()
        {
            var state = new BoardState(Line(), new[] { new ParcelState("P1", "DEPOT_A", Dock, true) });
            Assert.AreEqual(OutcomeKind.Won, TickResolver.Resolve(state).Outcome);
        }

        [Test]
        public void AFailureBeforeTheQueueIsEmpty_IsAFailure_NotAWin()
        {
            // the belt on the source's mouth points back at it: the staged parcel cannot enter it
            var wrongWay = new BoardLayout(5, 3, new[] { new BeltCell(new GridPos(1, 1), PieceKind.Straight, Side.East, Side.West) },
                new[] { new SourceConfig(S, Side.East) }, new[] { new DockConfig(Dock, "DEPOT_A", Side.West, 3) });
            var results = Play(Start(wrongWay));
            Assert.AreEqual(OutcomeKind.RouteError, results.Last().Outcome);
            Assert.IsTrue(Of(results.Last().State, "PARCEL_004").Queued, "the queue was not touched by the failure");
        }

        // ---------- Occupancy, identity, outcomes ----------

        [Test]
        public void SeveralParcelsAreActiveAtOnce_OnSeparateCells_Throughout()
        {
            int most = 0;
            foreach (TickResult r in Play(Start()))
            {
                var active = r.State.Parcels.Where(p => p.Status == ParcelStatus.OnBoard).ToArray();
                most = System.Math.Max(most, active.Length);
                Assert.AreEqual(active.Length, active.Select(p => p.Position).Distinct().Count(), "two on one cell, tick " + r.State.Tick);
            }
            Assert.GreaterOrEqual(most, 2, "parcels do overlap in time");
        }

        [Test]
        public void EachParcelKeepsItsOwnType_Destination_AndSequence_ThroughReleaseAndDelivery()
        {
            BoardState start = Start();
            foreach (TickResult r in Play(start))
                foreach (ParcelState p in r.State.Parcels)
                {
                    ParcelState was = Of(start, p.Id);
                    Assert.AreEqual(was.PackageTypeId, p.PackageTypeId, p.Id);
                    Assert.AreEqual(was.DestinationId, p.DestinationId, p.Id);
                    Assert.AreEqual(was.Sequence, p.Sequence, p.Id);
                }
        }

        [Test]
        public void TheSecondParcelForAnotherDepot_IsRefusedWhenItArrives_AfterTheFirstWasDelivered()
        {
            var results = Play(Start(manifest: Aba("DEPOT_B")));
            TickResult last = results.Last();
            Assert.AreEqual(OutcomeKind.WrongDock, last.Outcome);
            Assert.AreEqual(DockRejection.WrongDestination, last.Rejection);
            Assert.AreEqual("PARCEL_004", last.ParcelId);
            Assert.IsTrue(Of(last.State, "PARCEL_009").Delivered, "the first was delivered to its own depot");
            Assert.AreEqual(ParcelStatus.OnBoard, Of(last.State, "PARCEL_003").Status, "the last was released at tick 4 and stands behind it");
            Assert.AreEqual(5, last.State.Tick, "the refusal is on tick 6, and the state it returns is that of the start of the tick");
        }

        [Test]
        public void ADockThatIsFull_StopsTheQueueWithDockFull()
        {
            var results = Play(Start(Line(capacity: 2)));
            Assert.AreEqual(OutcomeKind.DockFull, results.Last().Outcome);
            Assert.AreEqual("PARCEL_003", results.Last().ParcelId);
        }

        [Test]
        public void TheQueueAndAMergerTogether_SerializeWithoutOverlap_AndDeliverEverything()
        {
            // the merger board: a West source with a queue of two, an East source with one; the merger lets one through at a time
            var belts = new List<BeltCell>
            {
                new BeltCell(new GridPos(1, 2), PieceKind.Straight, Side.West, Side.East),
                new BeltCell(new GridPos(2, 2), PieceKind.Merger, Side.North, Side.South),
                new BeltCell(new GridPos(3, 2), PieceKind.Straight, Side.East, Side.West),
                new BeltCell(new GridPos(2, 1), PieceKind.Straight, Side.North, Side.South),
                new BeltCell(new GridPos(2, 0), PieceKind.Corner, Side.North, Side.East)
            };
            var layout = new BoardLayout(5, 5, belts,
                new[] { new SourceConfig(new GridPos(0, 2), Side.East, "WEST"), new SourceConfig(new GridPos(4, 2), Side.West, "EAST") },
                new[] { new DockConfig(new GridPos(3, 0), "DEPOT_A", Side.West, 3) });
            BoardState start = Manifest.CreateStart(layout, new[]
            {
                new ManifestEntry(1, "W1", "A", "DEPOT_A", "WEST"), new ManifestEntry(2, "W2", "B", "DEPOT_A", "WEST"),
                new ManifestEntry(3, "E1", "A", "DEPOT_A", "EAST")
            });
            var results = Play(start, 60);
            Assert.AreEqual(OutcomeKind.Won, results.Last().Outcome);
            foreach (TickResult r in results)
            {
                var cells = r.State.Parcels.Where(p => p.Status == ParcelStatus.OnBoard).Select(p => p.Position).ToArray();
                Assert.AreEqual(cells.Length, cells.Distinct().Count(), "overlap at tick " + r.State.Tick);
            }
            Assert.IsTrue(results.Last().State.Parcels.All(p => p.Delivered));
        }

        // ---------- Hashing and determinism ----------

        [Test]
        public void TheHash_CoversStatusAndSequence_ButNotALegacyBoard()
        {
            BoardState start = Start();
            BoardState after = TickResolver.Resolve(TickResolver.Resolve(start).State).State; // P2 released
            Assert.AreNotEqual(StateHasher.Hash(start), StateHasher.Hash(after));
            // the same parcel with one thing different: queued or released, or another place in the order
            BoardLayout layout = Line();
            var queued = new BoardState(layout, new[] { new ParcelState("P", "D", S, sequence: 1, queued: true) });
            var released = new BoardState(layout, new[] { new ParcelState("P", "D", S, sequence: 1) });
            var otherOrder = new BoardState(layout, new[] { new ParcelState("P", "D", S, sequence: 2, queued: true) });
            Assert.AreNotEqual(StateHasher.Hash(queued), StateHasher.Hash(released));
            Assert.AreNotEqual(StateHasher.Hash(queued), StateHasher.Hash(otherOrder));
            // a parcel with no manifest adds nothing
            var legacy = new BoardState(layout, new[] { new ParcelState("P", "D", S) });
            Assert.AreEqual(StateHasher.Hash(legacy), StateHasher.Hash(new BoardState(layout, new[] { new ParcelState("P", "D", S, sequence: 0) })));
            Assert.AreNotEqual(StateHasher.Hash(legacy), StateHasher.Hash(released));
        }

        [Test]
        public void TwoIdenticalRuns_ReleaseDeliverAndHashTheSame()
        {
            List<TickResult> one = Play(Start()), two = Play(Start());
            Assert.AreEqual(one.Count, two.Count);
            for (int i = 0; i < one.Count; i++)
            {
                Assert.AreEqual(one[i].Outcome, two[i].Outcome, "tick " + (i + 1));
                Assert.AreEqual(StateHasher.Hash(one[i].State), StateHasher.Hash(two[i].State), "tick " + (i + 1));
            }
            // the manifest listed in another order starts the same run
            List<TickResult> three = Play(Start(manifest: Aba().Reverse().ToArray()));
            Assert.AreEqual(one.Count, three.Count);
            for (int i = 0; i < one.Count; i++) Assert.AreEqual(StateHasher.Hash(one[i].State), StateHasher.Hash(three[i].State));
        }

        // ---------- RunSession ----------

        [Test]
        public void TheRunReportsEachRelease_AndStopRestoresTheQueue()
        {
            var run = new RunSession(Start());
            var released = new List<string>();
            for (int i = 0; i < 4; i++) released.AddRange(run.Step().Released);
            Assert.AreEqual(new[] { "PARCEL_004", "PARCEL_003" }, released.ToArray());
            Assert.IsFalse(run.CurrentState.Parcels.Any(p => p.Queued));
            Assert.IsTrue(run.Stop());
            Assert.AreSame(run.InitialState, run.CurrentState);
            Assert.AreEqual(2, run.CurrentState.Parcels.Count(p => p.Queued));
            Assert.AreEqual(ParcelStatus.OnBoard, Of(run.CurrentState, "PARCEL_009").Status);
        }

        [Test]
        public void PauseAndResume_KeepTheQueueAsItWas()
        {
            var run = new RunSession(Start());
            run.Step();
            run.Step(); // P2 released
            ulong before = StateHasher.Hash(run.CurrentState);
            Assert.IsTrue(run.Pause());
            Assert.IsFalse(run.Step().Accepted);
            Assert.AreEqual(before, StateHasher.Hash(run.CurrentState));
            Assert.IsTrue(run.Resume());
            Assert.AreEqual(before, StateHasher.Hash(run.CurrentState));
            Assert.IsTrue(run.Step().Accepted);
        }

        [Test]
        public void TheRunWinsThroughRunSession_AndRouteCheckAgrees()
        {
            var run = new RunSession(Start());
            for (int i = 0; i < 20 && run.State == RunState.Running; i++) run.Step();
            Assert.AreEqual(RunState.Won, run.State);
            TickResult failure;
            Assert.IsTrue(RouteCheck.Delivers(Start(), out failure));
            Assert.IsFalse(RouteCheck.Delivers(Start(manifest: Aba("DEPOT_B")), out failure));
            Assert.AreEqual(OutcomeKind.WrongDock, failure.Outcome);
        }

        [Test]
        public void ALegacyBoardHasNoQueue_AndPlaysAsBefore()
        {
            var state = new BoardState(Line(), new[] { new ParcelState("P1", "DEPOT_A", S) });
            Assert.IsFalse(state.HasQueued());
            var results = Play(state);
            Assert.AreEqual(OutcomeKind.Won, results.Last().Outcome);
            Assert.AreEqual(4, results.Count, "S to the dock in four ticks, as it always was");
            Assert.AreEqual(ParcelStatus.Delivered, Of(results.Last().State, "P1").Status);
        }
    }
}
