using System.Collections.Generic;
using CargoFlow.Simulation;
using NUnit.Framework;

namespace CargoFlow.Tests
{
    public class TickResolverTests
    {
        private static ParcelState Find(BoardState state, string id)
        {
            foreach (var p in state.Parcels)
                if (p.Id == id) return p;
            Assert.Fail("Parcel " + id + " not found.");
            return null;
        }

        // 1. Level 01 delivers in exactly four ticks.
        [Test]
        public void Level01_DeliversParcelInExactlyFourTicks()
        {
            var state = Level01Fixture.CreateState();
            var expected = new[] { new GridPos(1, 2), new GridPos(2, 2), new GridPos(3, 2), new GridPos(4, 2) };

            for (int tick = 1; tick <= 4; tick++)
            {
                var result = TickResolver.Resolve(state);
                state = result.State;
                var parcel = Find(state, Level01Fixture.ParcelId);

                Assert.AreEqual(tick, state.Tick, "tick counter after tick " + tick);
                Assert.AreEqual(expected[tick - 1], parcel.Position, "position after tick " + tick);
                if (tick < 4)
                {
                    Assert.AreEqual(OutcomeKind.Running, result.Outcome, "outcome after tick " + tick);
                    Assert.IsFalse(parcel.Delivered, "delivered after tick " + tick);
                }
                else
                {
                    Assert.AreEqual(OutcomeKind.Won, result.Outcome);
                    Assert.IsTrue(parcel.Delivered);
                }
            }
        }

        [Test]
        public void Resolve_DoesNotMutateInputState()
        {
            var before = Level01Fixture.CreateState();
            ulong hashBefore = StateHasher.Hash(before);

            var result = TickResolver.Resolve(before);

            Assert.AreNotSame(before, result.State);
            Assert.AreEqual(0, before.Tick);
            Assert.AreEqual(new GridPos(0, 2), Find(before, Level01Fixture.ParcelId).Position);
            Assert.AreEqual(hashBefore, StateHasher.Hash(before));
            Assert.AreEqual(1, result.State.Tick);
        }

        // 2. Identical input -> identical state hash; hash is a stable algorithm, not GetHashCode.
        [Test]
        public void IdenticalInput_ProducesSameStateHashEveryTick()
        {
            var a = Level01Fixture.CreateState();
            var b = Level01Fixture.CreateState();
            var seen = new HashSet<ulong>();

            for (int tick = 0; tick <= 4; tick++)
            {
                ulong ha = StateHasher.Hash(a);
                Assert.AreEqual(ha, StateHasher.Hash(b), "hash at tick " + tick);
                Assert.IsTrue(seen.Add(ha), "hash at tick " + tick + " should differ from earlier ticks");
                if (tick < 4)
                {
                    a = TickResolver.Resolve(a).State;
                    b = TickResolver.Resolve(b).State;
                }
            }
        }

        [Test]
        public void StateHasher_InitialLevel01Hash_MatchesGoldenValue()
        {
            // Golden value computed independently from the documented FNV-1a field order.
            Assert.AreEqual(5053138389503773964UL, StateHasher.Hash(Level01Fixture.CreateState()));
        }

        // 3. Missing belt -> RouteError naming parcel and cell.
        [Test]
        public void MissingBelt_ReturnsRouteError()
        {
            var layout = Level01Fixture.Layout(Level01Fixture.StraightEast(1), Level01Fixture.StraightEast(3)); // (2,2) missing
            var state = TickResolver.Resolve(Level01Fixture.CreateState(layout)).State; // parcel now at (1,2)
            Assert.AreEqual(new GridPos(1, 2), Find(state, Level01Fixture.ParcelId).Position);

            var result = TickResolver.Resolve(state);

            Assert.AreEqual(OutcomeKind.RouteError, result.Outcome);
            Assert.AreEqual(Level01Fixture.ParcelId, result.ParcelId);
            Assert.AreEqual(new GridPos(1, 2), result.Cell);
            Assert.AreEqual(new GridPos(2, 2), result.Target);
            Assert.AreSame(state, result.State, "failed tick must not advance state");
        }

        // 4. Entering a belt through a non-entry side -> RouteError.
        [Test]
        public void InvalidBeltEntrySide_ReturnsRouteError()
        {
            // (2,2) is a vertical belt (entry North, exit South); the parcel arrives from the West.
            var vertical = new BeltCell(new GridPos(2, 2), PieceKind.Straight, Side.North, Side.South);
            var layout = Level01Fixture.Layout(Level01Fixture.StraightEast(1), vertical, Level01Fixture.StraightEast(3));
            var state = TickResolver.Resolve(Level01Fixture.CreateState(layout)).State;

            var result = TickResolver.Resolve(state);

            Assert.AreEqual(OutcomeKind.RouteError, result.Outcome);
            Assert.AreEqual(Level01Fixture.ParcelId, result.ParcelId);
            Assert.AreEqual(new GridPos(1, 2), result.Cell);
            Assert.AreEqual(new GridPos(2, 2), result.Target);
        }

        // 5. Two claimants on one empty cell: lower ordinal ID wins, loser waits (no failure).
        // Valid Straight/Corner boards cannot produce this: a belt or dock accepts entry only through its single
        // entry side, and the neighbour on that side holds at most one parcel. So the arbitration helper is tested
        // directly with synthetic intentions; no invalid board state is constructed.
        [Test]
        public void ClaimResolver_TwoClaimsOnOneEmptyCell_LowerOrdinalIdWins_LoserWaits()
        {
            var cell = new GridPos(2, 2);
            var intentions = new[]
            {
                new MoveIntention("PARCEL_B", cell),
                new MoveIntention("PARCEL_A", cell)
            };

            bool[] accepted = ClaimResolver.Resolve(intentions, new HashSet<GridPos>());

            Assert.IsFalse(accepted[0], "PARCEL_B must wait");
            Assert.IsTrue(accepted[1], "PARCEL_A (lower ordinal ID) wins");
        }

        [Test]
        public void ClaimResolver_UsesOrdinalNotCultureOrdering()
        {
            var cell = new GridPos(1, 1);
            // Ordinal: "PARCEL_10" < "PARCEL_9" ('1' < '9'), so PARCEL_10 wins.
            var intentions = new[]
            {
                new MoveIntention("PARCEL_9", cell),
                new MoveIntention("PARCEL_10", cell)
            };

            bool[] accepted = ClaimResolver.Resolve(intentions, new HashSet<GridPos>());

            Assert.IsFalse(accepted[0]);
            Assert.IsTrue(accepted[1]);
        }

        [Test]
        public void ClaimResolver_TargetOccupiedAtTickStart_IsNeverAccepted()
        {
            var cell = new GridPos(2, 2);
            var intentions = new[] { new MoveIntention("PARCEL_A", cell), new MoveIntention("PARCEL_B", new GridPos(3, 2)) };

            bool[] accepted = ClaimResolver.Resolve(intentions, new HashSet<GridPos> { cell });

            Assert.IsFalse(accepted[0], "occupied at tick start");
            Assert.IsTrue(accepted[1], "unrelated empty target is unaffected");
        }

        // 6. Waiting behind another parcel is not a failure, and tick-start occupancy blocks entry.
        [Test]
        public void ParcelBehindAnother_WaitsWithoutFailing_ThenAdvances()
        {
            var state = new BoardState(Level01Fixture.CreateLayout(), new[]
            {
                new ParcelState("PARCEL_A", Level01Fixture.DestinationId, new GridPos(2, 2)),
                new ParcelState("PARCEL_B", Level01Fixture.DestinationId, new GridPos(1, 2))
            });

            // Tick 1: A leaves (2,2) but B may not enter it, because it was occupied at tick start.
            var t1 = TickResolver.Resolve(state);
            Assert.AreEqual(OutcomeKind.Running, t1.Outcome);
            Assert.AreEqual(new GridPos(3, 2), Find(t1.State, "PARCEL_A").Position);
            Assert.AreEqual(new GridPos(1, 2), Find(t1.State, "PARCEL_B").Position);

            // Tick 2: (2,2) was empty at tick start, so B advances; A is delivered.
            var t2 = TickResolver.Resolve(t1.State);
            Assert.AreEqual(OutcomeKind.Running, t2.Outcome);
            Assert.IsTrue(Find(t2.State, "PARCEL_A").Delivered);
            Assert.AreEqual(new GridPos(2, 2), Find(t2.State, "PARCEL_B").Position);
        }

        [Test]
        public void CornerBelt_TurnsParcelAndDelivers()
        {
            // Source (0,0) East -> corner (1,0) West->North -> straight (1,1) South->North -> dock (1,2) entered from South.
            var layout = new BoardLayout(5, 5,
                new[]
                {
                    new BeltCell(new GridPos(1, 0), PieceKind.Corner, Side.West, Side.North),
                    new BeltCell(new GridPos(1, 1), PieceKind.Straight, Side.South, Side.North)
                },
                new[] { new SourceConfig(new GridPos(0, 0), Side.East) },
                new[] { new DockConfig(new GridPos(1, 2), "DEPOT_A", Side.South) });
            var state = new BoardState(layout, new[] { new ParcelState("PARCEL_001", "DEPOT_A", new GridPos(0, 0)) });

            TickResult result = null;
            for (int i = 0; i < 3; i++)
            {
                result = TickResolver.Resolve(state);
                state = result.State;
            }

            Assert.AreEqual(OutcomeKind.Won, result.Outcome);
            Assert.AreEqual(3, state.Tick);
        }

        [Test]
        public void WrongDock_ReturnsWrongDock()
        {
            var state = new BoardState(Level01Fixture.CreateLayout(),
                new[] { new ParcelState("PARCEL_001", "DEPOT_B", new GridPos(3, 2)) });

            var result = TickResolver.Resolve(state);

            Assert.AreEqual(OutcomeKind.WrongDock, result.Outcome);
            Assert.AreEqual("PARCEL_001", result.ParcelId);
            Assert.AreEqual(new GridPos(4, 2), result.Target);
            Assert.IsFalse(Find(result.State, "PARCEL_001").Delivered);
        }
    }
}
