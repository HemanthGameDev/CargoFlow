using System;
using System.Collections.Generic;
using CargoFlow.Simulation;
using NUnit.Framework;

namespace CargoFlow.Tests
{
    public class HardeningTests
    {
        private static readonly GridPos Cell = new GridPos(2, 2);

        private static ParcelState Find(BoardState state, string id)
        {
            foreach (var p in state.Parcels)
                if (p.Id == id) return p;
            Assert.Fail("Parcel " + id + " not found.");
            return null;
        }

        // ---- 1. ClaimResolver determinism ----

        [Test]
        public void ClaimResolver_EqualIds_EarlierInputIndexWins_Repeatably()
        {
            // 20 equal IDs would expose an unstable sort (introsort is used above 16 elements).
            var intentions = new List<MoveIntention>();
            for (int i = 0; i < 20; i++) intentions.Add(new MoveIntention("PARCEL_X", Cell));

            for (int run = 0; run < 5; run++)
            {
                bool[] accepted = ClaimResolver.Resolve(intentions, new HashSet<GridPos>());
                Assert.IsTrue(accepted[0], "first input wins");
                for (int i = 1; i < accepted.Length; i++)
                    Assert.IsFalse(accepted[i], "input " + i + " must wait");
            }
        }

        [Test]
        public void ClaimResolver_DistinctIds_WinnerIndependentOfInputOrder()
        {
            var a = new MoveIntention("PARCEL_A", Cell);
            var b = new MoveIntention("PARCEL_B", Cell);
            var c = new MoveIntention("PARCEL_C", Cell);
            var orders = new[]
            {
                new[] { a, b, c }, new[] { a, c, b }, new[] { b, a, c },
                new[] { b, c, a }, new[] { c, a, b }, new[] { c, b, a }
            };

            foreach (var order in orders)
            {
                bool[] accepted = ClaimResolver.Resolve(order, new HashSet<GridPos>());
                for (int i = 0; i < order.Length; i++)
                    Assert.AreEqual(order[i].ParcelId == "PARCEL_A", accepted[i], order[i].ParcelId);
            }
        }

        [Test]
        public void ClaimResolver_EqualIdsOnDifferentTargets_BothAccepted()
        {
            var intentions = new[]
            {
                new MoveIntention("PARCEL_X", new GridPos(1, 1)),
                new MoveIntention("PARCEL_X", new GridPos(2, 1))
            };

            bool[] accepted = ClaimResolver.Resolve(intentions, new HashSet<GridPos>());

            Assert.IsTrue(accepted[0]);
            Assert.IsTrue(accepted[1]);
        }

        [Test]
        public void MoveIntention_NullOrEmptyParcelId_Throws()
        {
            Assert.Throws<ArgumentException>(() => new MoveIntention(null, Cell));
            Assert.Throws<ArgumentException>(() => new MoveIntention("", Cell));
        }

        [Test]
        public void ClaimResolver_NullArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => ClaimResolver.Resolve(null, new HashSet<GridPos>()));
            Assert.Throws<ArgumentNullException>(() => ClaimResolver.Resolve(new MoveIntention[0], null));
        }

        // ---- 2. Constructor validation ----

        [Test]
        public void BoardLayout_NullElements_ThrowArgumentExceptionNamingCollection()
        {
            var belt = new BeltCell(new GridPos(1, 1), PieceKind.Straight, Side.West, Side.East);
            var source = new SourceConfig(new GridPos(0, 1), Side.East);
            var dock = new DockConfig(new GridPos(2, 1), "DEPOT_A", Side.West);

            var e1 = Assert.Throws<ArgumentException>(() =>
                new BoardLayout(5, 5, new BeltCell[] { belt, null }, new[] { source }, new[] { dock }));
            StringAssert.Contains("belts", e1.Message);

            var e2 = Assert.Throws<ArgumentException>(() =>
                new BoardLayout(5, 5, new[] { belt }, new SourceConfig[] { null }, new[] { dock }));
            StringAssert.Contains("sources", e2.Message);

            var e3 = Assert.Throws<ArgumentException>(() =>
                new BoardLayout(5, 5, new[] { belt }, new[] { source }, new DockConfig[] { null }));
            StringAssert.Contains("docks", e3.Message);
        }

        [Test]
        public void BoardLayout_NullCollections_StillAllowed()
        {
            Assert.DoesNotThrow(() => new BoardLayout(3, 3, null, null, null));
        }

        [Test]
        public void BoardState_NullArguments_StillThrowArgumentNull()
        {
            var layout = Level01Fixture.CreateLayout();
            Assert.Throws<ArgumentNullException>(() => new BoardState(null, new[] { new ParcelState("P", "D", new GridPos(0, 2)) }));
            Assert.Throws<ArgumentNullException>(() => new BoardState(layout, null));
        }

        [Test]
        public void BoardState_NullParcelElement_ThrowsArgumentException()
        {
            var layout = Level01Fixture.CreateLayout();
            var ex = Assert.Throws<ArgumentException>(() =>
                new BoardState(layout, new ParcelState[] { new ParcelState("P", "D", new GridPos(0, 2)), null }));
            StringAssert.Contains("parcels", ex.Message);
        }

        [Test]
        public void BoardState_DuplicateParcelIds_RemainInvalid()
        {
            var layout = Level01Fixture.CreateLayout();
            Assert.Throws<ArgumentException>(() => new BoardState(layout, new[]
            {
                new ParcelState("PARCEL_001", "DEPOT_A", new GridPos(0, 2)),
                new ParcelState("PARCEL_001", "DEPOT_A", new GridPos(1, 2))
            }));
        }

        // ---- 3. Empty parcel list ----

        [Test]
        public void BoardState_EmptyParcelList_IsRejected()
        {
            var layout = Level01Fixture.CreateLayout();
            var ex = Assert.Throws<ArgumentException>(() => new BoardState(layout, new ParcelState[0]));
            StringAssert.Contains("at least one parcel", ex.Message);
        }

        // ---- 4. One parcel per dock ----

        private static BoardLayout Level01Layout() { return Level01Fixture.CreateLayout(); }

        [Test]
        public void SecondParcelToUsedDock_ReturnsDockFull_AndIsNotDelivered()
        {
            // Both parcels target DEPOT_A, whose single dock is at (4,2).
            var state = new BoardState(Level01Layout(), new[]
            {
                new ParcelState("PARCEL_001", "DEPOT_A", new GridPos(3, 2)),
                new ParcelState("PARCEL_002", "DEPOT_A", new GridPos(2, 2))
            });

            var t1 = TickResolver.Resolve(state); // 001 delivered; 002 waits (tick-start occupancy)
            Assert.AreEqual(OutcomeKind.Running, t1.Outcome);
            Assert.IsTrue(Find(t1.State, "PARCEL_001").Delivered);
            Assert.AreEqual(new GridPos(2, 2), Find(t1.State, "PARCEL_002").Position);

            var t2 = TickResolver.Resolve(t1.State); // 002 advances to (3,2)
            Assert.AreEqual(OutcomeKind.Running, t2.Outcome);
            Assert.AreEqual(new GridPos(3, 2), Find(t2.State, "PARCEL_002").Position);

            var t3 = TickResolver.Resolve(t2.State); // dock already used
            Assert.AreEqual(OutcomeKind.DockFull, t3.Outcome);
            Assert.AreEqual("PARCEL_002", t3.ParcelId);
            Assert.AreEqual(new GridPos(3, 2), t3.Cell);
            Assert.AreEqual(new GridPos(4, 2), t3.Target);
            Assert.AreSame(t2.State, t3.State, "failed tick must not advance state");
            Assert.IsFalse(Find(t3.State, "PARCEL_002").Delivered);
        }

        [Test]
        public void ParcelAtTickStartAlreadyDeliveredToDock_BlocksSecondImmediately()
        {
            var state = new BoardState(Level01Layout(), new[]
            {
                new ParcelState("PARCEL_001", "DEPOT_A", new GridPos(4, 2), delivered: true),
                new ParcelState("PARCEL_002", "DEPOT_A", new GridPos(3, 2))
            });

            var result = TickResolver.Resolve(state);

            Assert.AreEqual(OutcomeKind.DockFull, result.Outcome);
            Assert.AreEqual("PARCEL_002", result.ParcelId);
        }

        [Test]
        public void WrongDestinationAtUsedDock_StillReportsWrongDock()
        {
            var state = new BoardState(Level01Layout(), new[]
            {
                new ParcelState("PARCEL_001", "DEPOT_A", new GridPos(4, 2), delivered: true),
                new ParcelState("PARCEL_002", "DEPOT_B", new GridPos(3, 2))
            });

            Assert.AreEqual(OutcomeKind.WrongDock, TickResolver.Resolve(state).Outcome);
        }

        [Test]
        public void TwoParcelsToTwoDifferentDocks_BothDeliver()
        {
            var layout = new BoardLayout(5, 5,
                new[]
                {
                    new BeltCell(new GridPos(1, 2), PieceKind.Straight, Side.West, Side.East),
                    new BeltCell(new GridPos(2, 2), PieceKind.Straight, Side.West, Side.East),
                    new BeltCell(new GridPos(3, 2), PieceKind.Straight, Side.West, Side.East),
                    new BeltCell(new GridPos(1, 3), PieceKind.Straight, Side.West, Side.East),
                    new BeltCell(new GridPos(2, 3), PieceKind.Straight, Side.West, Side.East),
                    new BeltCell(new GridPos(3, 3), PieceKind.Straight, Side.West, Side.East)
                },
                new[] { new SourceConfig(new GridPos(0, 2), Side.East), new SourceConfig(new GridPos(0, 3), Side.East) },
                new[]
                {
                    new DockConfig(new GridPos(4, 2), "DEPOT_A", Side.West),
                    new DockConfig(new GridPos(4, 3), "DEPOT_B", Side.West)
                });
            var state = new BoardState(layout, new[]
            {
                new ParcelState("PARCEL_001", "DEPOT_A", new GridPos(0, 2)),
                new ParcelState("PARCEL_002", "DEPOT_B", new GridPos(0, 3))
            });

            TickResult result = null;
            for (int i = 0; i < 4; i++)
            {
                result = TickResolver.Resolve(state);
                state = result.State;
            }

            Assert.AreEqual(OutcomeKind.Won, result.Outcome);
            Assert.AreEqual(4, state.Tick);
            Assert.IsTrue(Find(state, "PARCEL_001").Delivered);
            Assert.IsTrue(Find(state, "PARCEL_002").Delivered);
        }
    }
}
