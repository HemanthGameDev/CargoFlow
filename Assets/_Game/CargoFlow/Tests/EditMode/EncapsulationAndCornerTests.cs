using System;
using System.Collections.Generic;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using NUnit.Framework;

namespace CargoFlow.Tests
{
    public class EncapsulationAndCornerTests
    {
        private static readonly GridPos B1 = new GridPos(1, 2);

        // Asserts the public view is not the backing array and rejects every mutation attempt.
        private static void AssertGenuinelyReadOnly<T>(IReadOnlyList<T> view) where T : class
        {
            Assert.IsNotInstanceOf<T[]>(view, "view must not be castable to the backing array");
            Assert.Greater(view.Count, 0, "test needs a non-empty collection");

            var asList = view as IList<T>;
            if (asList == null) return; // not even a mutable interface: read-only by construction

            Assert.IsTrue(asList.IsReadOnly);
            Assert.Throws<NotSupportedException>(() => asList[0] = null, "indexer set");
            Assert.Throws<NotSupportedException>(() => asList.Add(null), "Add");
            Assert.Throws<NotSupportedException>(() => asList.RemoveAt(0), "RemoveAt");
            Assert.Throws<NotSupportedException>(() => asList.Clear(), "Clear");

            var nonGeneric = view as System.Collections.IList;
            if (nonGeneric != null)
            {
                Assert.IsTrue(nonGeneric.IsReadOnly);
                Assert.Throws<NotSupportedException>(() => nonGeneric[0] = null, "non-generic indexer set");
            }
        }

        // ---- Encapsulation ----

        [Test]
        public void PlanSetup_SourcesDocksAndFixedBelts_AreGenuinelyReadOnly()
        {
            var setup = new PlanSetup(5, 5,
                new[] { new SourceConfig(new GridPos(0, 2), Side.East) },
                new[] { new DockConfig(new GridPos(4, 2), "DEPOT_A", Side.West) },
                new[] { new BeltCell(new GridPos(2, 2), PieceKind.Straight, Side.West, Side.East) },
                null, new[] { B1 }, 1, 0);

            AssertGenuinelyReadOnly(setup.Sources);
            AssertGenuinelyReadOnly(setup.Docks);
            AssertGenuinelyReadOnly(setup.FixedBelts);

            // Attempts above must not have changed anything.
            Assert.AreEqual(new GridPos(0, 2), setup.Sources[0].Position);
            Assert.AreEqual("DEPOT_A", setup.Docks[0].DestinationId);
            Assert.AreEqual(new GridPos(2, 2), setup.FixedBelts[0].Position);
            Assert.AreEqual(1, setup.Sources.Count);
        }

        [Test]
        public void PlanSetup_CopiesInputCollections_SoLaterCallerChangesHaveNoEffect()
        {
            var sources = new[] { new SourceConfig(new GridPos(0, 2), Side.East) };
            var setup = new PlanSetup(5, 5, sources,
                new[] { new DockConfig(new GridPos(4, 2), "DEPOT_A", Side.West) }, null, null, new[] { B1 }, 1, 0);

            sources[0] = new SourceConfig(new GridPos(0, 0), Side.North);

            Assert.AreEqual(new GridPos(0, 2), setup.Sources[0].Position);
        }

        [Test]
        public void BoardState_Parcels_IsGenuinelyReadOnly()
        {
            var state = new BoardState(Level01Fixture.CreateLayout(), new[]
            {
                new ParcelState("PARCEL_001", "DEPOT_A", new GridPos(0, 2)),
                new ParcelState("PARCEL_002", "DEPOT_A", new GridPos(1, 2))
            });

            AssertGenuinelyReadOnly(state.Parcels);

            Assert.AreEqual(2, state.Parcels.Count);
            Assert.AreEqual("PARCEL_001", state.Parcels[0].Id);
            Assert.AreEqual(new GridPos(0, 2), state.Parcels[0].Position);
        }

        [Test]
        public void BoardState_CopiesInputParcels_SoLaterCallerChangesHaveNoEffect()
        {
            var input = new[]
            {
                new ParcelState("PARCEL_001", "DEPOT_A", new GridPos(0, 2)),
                new ParcelState("PARCEL_002", "DEPOT_A", new GridPos(1, 2))
            };
            var state = new BoardState(Level01Fixture.CreateLayout(), input);

            input[0] = new ParcelState("PARCEL_999", "DEPOT_A", new GridPos(3, 2));

            Assert.AreEqual("PARCEL_001", state.Parcels[0].Id);
        }

        [Test]
        public void TickResolver_StillWorksThroughReadOnlyParcelView()
        {
            var state = Level01Fixture.CreateState();
            for (int i = 0; i < 4; i++) state = TickResolver.Resolve(state).State;

            Assert.AreEqual(4, state.Tick);
            Assert.IsTrue(state.Parcels[0].Delivered);
        }

        // ---- PlanSetup queries ----

        [Test]
        public void PlanSetup_IsBuildableAndIsBlocked_ReportCellsCorrectly()
        {
            var setup = new PlanSetup(5, 5,
                new[] { new SourceConfig(new GridPos(0, 2), Side.East) },
                new[] { new DockConfig(new GridPos(4, 2), "DEPOT_A", Side.West) },
                new[] { new BeltCell(new GridPos(2, 2), PieceKind.Straight, Side.West, Side.East) },
                new[] { new GridPos(2, 3) },
                new[] { B1, new GridPos(3, 2) }, 2, 0);

            Assert.IsTrue(setup.IsBuildable(B1));
            Assert.IsTrue(setup.IsBuildable(new GridPos(3, 2)));
            Assert.IsFalse(setup.IsBuildable(new GridPos(1, 1)), "free but not buildable");
            Assert.IsFalse(setup.IsBuildable(new GridPos(9, 9)), "outside the board");

            Assert.IsTrue(setup.IsBlocked(new GridPos(2, 3)), "wall");
            Assert.IsTrue(setup.IsBlocked(new GridPos(0, 2)), "source");
            Assert.IsTrue(setup.IsBlocked(new GridPos(4, 2)), "dock");
            Assert.IsTrue(setup.IsBlocked(new GridPos(2, 2)), "fixed belt");
            Assert.IsFalse(setup.IsBlocked(B1), "buildable cell");
            Assert.IsFalse(setup.IsBlocked(new GridPos(1, 1)), "free cell");
            Assert.IsFalse(setup.IsBlocked(new GridPos(9, 9)), "outside the board");
        }

        // ---- All eight directed corner orientations ----

        // One chirality turns clockwise from entry (W->N, N->E, E->S, S->W); the other counter-clockwise
        // (W->S, N->W, E->N, S->E). Each list is the clockwise-rotation cycle starting at W.
        private static readonly Side[][] ClockwiseChirality =
        {
            new[] { Side.West, Side.North }, new[] { Side.North, Side.East },
            new[] { Side.East, Side.South }, new[] { Side.South, Side.West }
        };

        private static readonly Side[][] CounterClockwiseChirality =
        {
            new[] { Side.West, Side.South }, new[] { Side.North, Side.West },
            new[] { Side.East, Side.North }, new[] { Side.South, Side.East }
        };

        private static void AssertCornerCycle(Side[][] cycle)
        {
            for (int start = 0; start < 4; start++)
            {
                var plan = PlanningLevel01Fixture.CreatePlan(straight: 0, corner: 1);
                Side entry = cycle[start][0], exit = cycle[start][1];

                Assert.IsTrue(PlacedPiece.IsValid(PieceKind.Corner, entry, exit), "valid: " + entry + "->" + exit);
                Assert.AreEqual(PlanResult.Ok, plan.TryPlace(B1, PieceKind.Corner, entry, exit), "placeable: " + entry + "->" + exit);

                // Four clockwise rotations step through the cycle and land back on the start.
                for (int step = 1; step <= 4; step++)
                {
                    Assert.AreEqual(PlanResult.Ok, plan.TryRotate(B1));
                    var piece = plan.GetPiece(B1);
                    Side[] expected = cycle[(start + step) % 4];
                    Assert.AreEqual(expected[0], piece.Entry, "entry after " + step + " rotations from " + entry + "->" + exit);
                    Assert.AreEqual(expected[1], piece.Exit, "exit after " + step + " rotations from " + entry + "->" + exit);
                    Assert.IsTrue(PlacedPiece.IsValid(PieceKind.Corner, piece.Entry, piece.Exit), "still a valid corner");
                    Assert.IsTrue(piece.Exit.IsAdjacentTo(piece.Entry));
                }

                Assert.AreEqual(entry, plan.GetPiece(B1).Entry, "restored entry");
                Assert.AreEqual(exit, plan.GetPiece(B1).Exit, "restored exit");
            }
        }

        [Test]
        public void Corner_ClockwiseChirality_AllFourOrientationsValid_AndFourRotationsRestore()
        {
            AssertCornerCycle(ClockwiseChirality);
        }

        [Test]
        public void Corner_CounterClockwiseChirality_AllFourOrientationsValid_AndFourRotationsRestore()
        {
            AssertCornerCycle(CounterClockwiseChirality);
        }

        [Test]
        public void Corner_EightOrientations_AreDistinct_AndEverythingElseIsInvalid()
        {
            var seen = new HashSet<string>();
            foreach (var o in ClockwiseChirality) seen.Add(o[0] + ">" + o[1]);
            foreach (var o in CounterClockwiseChirality) seen.Add(o[0] + ">" + o[1]);
            Assert.AreEqual(8, seen.Count);

            int valid = 0;
            foreach (Side entry in Enum.GetValues(typeof(Side)))
                foreach (Side exit in Enum.GetValues(typeof(Side)))
                {
                    bool isValid = PlacedPiece.IsValid(PieceKind.Corner, entry, exit);
                    Assert.AreEqual(seen.Contains(entry + ">" + exit), isValid, entry + ">" + exit);
                    if (isValid) valid++;
                }
            Assert.AreEqual(8, valid, "16 side pairs: 8 adjacent corners; equal and opposite pairs invalid");
        }

        // ---- Corner removal and undo ----

        [Test]
        public void Corner_PlaceRemoveUndoRemoval_RestoresOrientationAndInventory()
        {
            var plan = PlanningLevel01Fixture.CreatePlan(straight: 3, corner: 2);
            plan.TryPlace(B1, PieceKind.Corner, Side.West, Side.South); // counter-clockwise chirality
            Assert.AreEqual(1, plan.GetRemaining(PieceKind.Corner));

            Assert.AreEqual(PlanResult.Ok, plan.TryRemove(B1));
            Assert.IsNull(plan.GetPiece(B1));
            Assert.AreEqual(2, plan.GetRemaining(PieceKind.Corner), "corner returned on removal");

            Assert.AreEqual(PlanResult.Ok, plan.TryUndo());

            var piece = plan.GetPiece(B1);
            Assert.IsNotNull(piece);
            Assert.AreEqual(PieceKind.Corner, piece.Kind);
            Assert.AreEqual(Side.West, piece.Entry);
            Assert.AreEqual(Side.South, piece.Exit);
            Assert.AreEqual(1, plan.GetRemaining(PieceKind.Corner), "corner consumed again");
            Assert.AreEqual(3, plan.GetRemaining(PieceKind.Straight), "straights untouched");
            Assert.AreEqual(1, plan.UndoDepth, "only the placement remains in history");
        }

        [Test]
        public void Corner_RotatedThenRemovedThenUndone_KeepsRotatedOrientation()
        {
            var plan = PlanningLevel01Fixture.CreatePlan(straight: 0, corner: 1);
            plan.TryPlace(B1, PieceKind.Corner, Side.West, Side.North);
            plan.TryRotate(B1); // North -> East
            plan.TryRemove(B1);

            plan.TryUndo();

            Assert.AreEqual(Side.North, plan.GetPiece(B1).Entry);
            Assert.AreEqual(Side.East, plan.GetPiece(B1).Exit);
            Assert.AreEqual(0, plan.GetRemaining(PieceKind.Corner));
        }
    }
}
