using System;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using NUnit.Framework;

namespace CargoFlow.Tests
{
    public class PlanningTests
    {
        private static readonly GridPos B1 = new GridPos(1, 2);
        private static readonly GridPos B2 = new GridPos(2, 2);
        private static readonly GridPos B3 = new GridPos(3, 2);

        private static PlanResult PlaceEast(BuildPlan plan, GridPos pos)
        {
            return plan.TryPlace(pos, PieceKind.Straight, Side.West, Side.East);
        }

        private static void AssertOrientation(PlacedPiece piece, PieceKind kind, Side entry, Side exit)
        {
            Assert.IsNotNull(piece);
            Assert.AreEqual(kind, piece.Kind);
            Assert.AreEqual(entry, piece.Entry);
            Assert.AreEqual(exit, piece.Exit);
        }

        // 1
        [Test]
        public void Place_OnBuildableCell_Succeeds()
        {
            var plan = PlanningLevel01Fixture.CreatePlan();

            Assert.AreEqual(PlanResult.Ok, PlaceEast(plan, B1));

            AssertOrientation(plan.GetPiece(B1), PieceKind.Straight, Side.West, Side.East);
            Assert.AreEqual(1, plan.PlacedCount);
            Assert.AreEqual(2, plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(1, plan.UndoDepth);
        }

        // 2
        [Test]
        public void Place_OutsideBuildableCells_IsRejectedWithSpecificReason()
        {
            var plan = PlanningLevel01Fixture.CreatePlan();

            Assert.AreEqual(PlanResult.NotBuildable, PlaceEast(plan, new GridPos(1, 1)), "free but not buildable");
            Assert.AreEqual(PlanResult.Blocked, PlaceEast(plan, PlanningLevel01Fixture.Wall), "wall");
            Assert.AreEqual(PlanResult.Blocked, PlaceEast(plan, new GridPos(0, 2)), "source");
            Assert.AreEqual(PlanResult.Blocked, PlaceEast(plan, new GridPos(4, 2)), "dock");
            Assert.AreEqual(PlanResult.OutOfBounds, PlaceEast(plan, new GridPos(5, 2)), "past the edge");
            Assert.AreEqual(PlanResult.OutOfBounds, PlaceEast(plan, new GridPos(-1, 0)), "negative");

            Assert.AreEqual(0, plan.PlacedCount);
            Assert.AreEqual(3, plan.GetRemaining(PieceKind.Straight));
        }

        // 3
        [Test]
        public void Place_OnOccupiedCell_IsRejected_AndKeepsOriginalPiece()
        {
            var plan = PlanningLevel01Fixture.CreatePlan(straight: 3, corner: 1);
            PlaceEast(plan, B1);

            Assert.AreEqual(PlanResult.Occupied, plan.TryPlace(B1, PieceKind.Corner, Side.West, Side.North));

            AssertOrientation(plan.GetPiece(B1), PieceKind.Straight, Side.West, Side.East);
            Assert.AreEqual(1, plan.GetRemaining(PieceKind.Corner));
            Assert.AreEqual(2, plan.GetRemaining(PieceKind.Straight));
        }

        // 4
        [Test]
        public void Place_WithEmptyInventory_IsRejected_AndInventoryStaysAtZero()
        {
            var plan = PlanningLevel01Fixture.CreatePlan(straight: 1, corner: 0);
            PlaceEast(plan, B1);

            Assert.AreEqual(PlanResult.NoInventory, PlaceEast(plan, B2), "straights exhausted");
            Assert.AreEqual(PlanResult.NoInventory, plan.TryPlace(B2, PieceKind.Corner, Side.West, Side.North), "no corners at all");

            Assert.AreEqual(0, plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(0, plan.GetRemaining(PieceKind.Corner));
            Assert.IsNull(plan.GetPiece(B2));
        }

        [Test]
        public void Place_InvalidOrientation_IsRejected()
        {
            var plan = PlanningLevel01Fixture.CreatePlan(straight: 3, corner: 3);

            Assert.AreEqual(PlanResult.InvalidOrientation, plan.TryPlace(B1, PieceKind.Straight, Side.West, Side.North), "straight with adjacent sides");
            Assert.AreEqual(PlanResult.InvalidOrientation, plan.TryPlace(B1, PieceKind.Corner, Side.West, Side.East), "corner with opposite sides");
            Assert.AreEqual(PlanResult.InvalidOrientation, plan.TryPlace(B1, PieceKind.Corner, Side.West, Side.West), "corner with equal sides");
            Assert.AreEqual(PlanResult.InvalidOrientation, plan.TryPlace(B1, (PieceKind)99, Side.West, Side.East), "undefined kind");
            Assert.AreEqual(PlanResult.InvalidOrientation, plan.TryPlace(B1, PieceKind.Straight, (Side)7, Side.East), "undefined side");

            Assert.AreEqual(0, plan.PlacedCount);
            Assert.AreEqual(3, plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(3, plan.GetRemaining(PieceKind.Corner));
        }

        // 5
        [Test]
        public void Rotate_Straight_TurnsClockwiseKeepingOppositeSides()
        {
            var plan = PlanningLevel01Fixture.CreatePlan();
            PlaceEast(plan, B1); // West -> East

            Assert.AreEqual(PlanResult.Ok, plan.TryRotate(B1));
            AssertOrientation(plan.GetPiece(B1), PieceKind.Straight, Side.North, Side.South);

            Assert.AreEqual(PlanResult.Ok, plan.TryRotate(B1));
            AssertOrientation(plan.GetPiece(B1), PieceKind.Straight, Side.East, Side.West);
        }

        // 6
        [Test]
        public void Rotate_Corner_TurnsClockwiseKeepingAdjacentSides()
        {
            var plan = PlanningLevel01Fixture.CreatePlan(straight: 0, corner: 1);
            plan.TryPlace(B1, PieceKind.Corner, Side.West, Side.North);

            plan.TryRotate(B1);
            AssertOrientation(plan.GetPiece(B1), PieceKind.Corner, Side.North, Side.East);

            plan.TryRotate(B1);
            AssertOrientation(plan.GetPiece(B1), PieceKind.Corner, Side.East, Side.South);
        }

        // 7
        [Test]
        public void Rotate_FourTimes_RestoresOriginalOrientation()
        {
            var plan = PlanningLevel01Fixture.CreatePlan(straight: 1, corner: 1);
            plan.TryPlace(B1, PieceKind.Straight, Side.West, Side.East);
            plan.TryPlace(B2, PieceKind.Corner, Side.West, Side.South); // the other turn direction

            for (int i = 0; i < 4; i++)
            {
                plan.TryRotate(B1);
                plan.TryRotate(B2);
            }

            AssertOrientation(plan.GetPiece(B1), PieceKind.Straight, Side.West, Side.East);
            AssertOrientation(plan.GetPiece(B2), PieceKind.Corner, Side.West, Side.South);
            Assert.AreEqual(0, plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(0, plan.GetRemaining(PieceKind.Corner));
        }

        // 8
        [Test]
        public void Remove_ReturnsCorrectPieceToInventory()
        {
            var plan = PlanningLevel01Fixture.CreatePlan(straight: 3, corner: 2);
            PlaceEast(plan, B1);
            plan.TryPlace(B2, PieceKind.Corner, Side.West, Side.North);
            Assert.AreEqual(2, plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(1, plan.GetRemaining(PieceKind.Corner));

            Assert.AreEqual(PlanResult.Ok, plan.TryRemove(B2));

            Assert.IsNull(plan.GetPiece(B2));
            Assert.AreEqual(2, plan.GetRemaining(PieceKind.Corner), "corner returned");
            Assert.AreEqual(2, plan.GetRemaining(PieceKind.Straight), "straight untouched");
            Assert.AreEqual(1, plan.PlacedCount);
        }

        // 9
        [Test]
        public void Undo_Placement_RemovesPieceAndRestoresInventory()
        {
            var plan = PlanningLevel01Fixture.CreatePlan();
            PlaceEast(plan, B1);

            Assert.AreEqual(PlanResult.Ok, plan.TryUndo());

            Assert.IsNull(plan.GetPiece(B1));
            Assert.AreEqual(3, plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(0, plan.UndoDepth);
        }

        // 10
        [Test]
        public void Undo_Rotation_RestoresPreviousOrientation()
        {
            var plan = PlanningLevel01Fixture.CreatePlan();
            PlaceEast(plan, B1);
            plan.TryRotate(B1);
            plan.TryRotate(B1);
            AssertOrientation(plan.GetPiece(B1), PieceKind.Straight, Side.East, Side.West);

            plan.TryUndo();
            AssertOrientation(plan.GetPiece(B1), PieceKind.Straight, Side.North, Side.South);
            plan.TryUndo();
            AssertOrientation(plan.GetPiece(B1), PieceKind.Straight, Side.West, Side.East);

            Assert.AreEqual(1, plan.UndoDepth, "placement still undoable");
            Assert.AreEqual(2, plan.GetRemaining(PieceKind.Straight), "rotation undo does not touch inventory");
        }

        // 11
        [Test]
        public void Undo_Removal_RestoresPieceWithOrientation_AndConsumesInventory()
        {
            var plan = PlanningLevel01Fixture.CreatePlan();
            PlaceEast(plan, B1);
            plan.TryRotate(B1); // North -> South
            plan.TryRemove(B1);
            Assert.AreEqual(3, plan.GetRemaining(PieceKind.Straight));

            plan.TryUndo();

            AssertOrientation(plan.GetPiece(B1), PieceKind.Straight, Side.North, Side.South);
            Assert.AreEqual(2, plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(2, plan.UndoDepth, "place and rotate remain");
        }

        // 12
        [Test]
        public void FailedActions_DoNotEnterHistory_OrChangeInventory()
        {
            var plan = PlanningLevel01Fixture.CreatePlan(straight: 1, corner: 0);
            PlaceEast(plan, B1);
            Assert.AreEqual(1, plan.UndoDepth);

            Assert.AreNotEqual(PlanResult.Ok, PlaceEast(plan, B1), "occupied");
            Assert.AreNotEqual(PlanResult.Ok, PlaceEast(plan, B2), "no inventory");
            Assert.AreNotEqual(PlanResult.Ok, PlaceEast(plan, new GridPos(1, 1)), "not buildable");
            Assert.AreNotEqual(PlanResult.Ok, plan.TryPlace(B2, PieceKind.Straight, Side.West, Side.North), "invalid orientation");
            Assert.AreNotEqual(PlanResult.Ok, plan.TryRotate(B2), "nothing to rotate");
            Assert.AreNotEqual(PlanResult.Ok, plan.TryRemove(B2), "nothing to remove");
            Assert.AreNotEqual(PlanResult.Ok, plan.TryRemove(new GridPos(9, 9)), "out of bounds");

            Assert.AreEqual(1, plan.UndoDepth);
            Assert.AreEqual(0, plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(1, plan.PlacedCount);
        }

        [Test]
        public void Undo_WithEmptyHistory_ReportsNothingToUndo()
        {
            var plan = PlanningLevel01Fixture.CreatePlan();

            Assert.AreEqual(PlanResult.NothingToUndo, plan.TryUndo());
            Assert.IsFalse(plan.CanUndo);
            Assert.AreEqual(3, plan.GetRemaining(PieceKind.Straight));
        }

        [Test]
        public void Undo_MixedSequence_UnwindsInReverseOrder()
        {
            var plan = PlanningLevel01Fixture.CreatePlan();
            PlaceEast(plan, B1);
            PlaceEast(plan, B2);
            plan.TryRotate(B1);
            plan.TryRemove(B2);
            PlaceEast(plan, B3);

            while (plan.CanUndo) plan.TryUndo();

            Assert.AreEqual(0, plan.PlacedCount);
            Assert.AreEqual(3, plan.GetRemaining(PieceKind.Straight));
        }

        // 13
        [Test]
        public void Reset_RemovesPlacements_RestoresInventory_ClearsHistory()
        {
            var plan = PlanningLevel01Fixture.CreatePlan(straight: 3, corner: 1);
            PlaceEast(plan, B1);
            plan.TryPlace(B2, PieceKind.Corner, Side.West, Side.North);
            plan.TryRotate(B1);
            Assert.AreEqual(3, plan.UndoDepth);

            plan.Reset();

            Assert.AreEqual(0, plan.PlacedCount);
            Assert.IsNull(plan.GetPiece(B1));
            Assert.IsNull(plan.GetPiece(B2));
            Assert.AreEqual(3, plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(1, plan.GetRemaining(PieceKind.Corner));
            Assert.AreEqual(0, plan.UndoDepth);
            Assert.AreEqual(PlanResult.NothingToUndo, plan.TryUndo());
        }

        // 14
        [Test]
        public void Reset_PreservesSourcesDocksAndWalls()
        {
            var plan = PlanningLevel01Fixture.CreatePlan();
            PlaceEast(plan, B1);

            plan.Reset();
            var layout = plan.ToLayout();

            var source = layout.GetSource(new GridPos(0, 2));
            Assert.IsNotNull(source);
            Assert.AreEqual(Side.East, source.Output);
            var dock = layout.GetDock(new GridPos(4, 2));
            Assert.IsNotNull(dock);
            Assert.AreEqual(Level01Fixture.DestinationId, dock.DestinationId);
            Assert.AreEqual(Side.West, dock.Entry);
            Assert.IsNull(layout.GetBelt(B1), "player belt removed");
            Assert.AreEqual(PlanResult.Blocked, plan.TryPlace(PlanningLevel01Fixture.Wall, PieceKind.Straight, Side.West, Side.East), "wall still blocks");
            Assert.AreEqual(PlanResult.Ok, PlaceEast(plan, B1), "plan is usable after reset");
        }

        // 15
        [Test]
        public void Level01Plan_ConvertedToLayout_DeliversInExactlyFourTicks()
        {
            var plan = PlanningLevel01Fixture.CreatePlan();
            Assert.AreEqual(PlanResult.Ok, PlaceEast(plan, B1));
            Assert.AreEqual(PlanResult.Ok, PlaceEast(plan, B2));
            Assert.AreEqual(PlanResult.Ok, PlaceEast(plan, B3));
            var state = PlanningLevel01Fixture.CreateParcelState(plan.ToLayout());

            TickResult result = null;
            for (int tick = 1; tick <= 4; tick++)
            {
                result = TickResolver.Resolve(state);
                state = result.State;
                if (tick < 4) Assert.AreEqual(OutcomeKind.Running, result.Outcome, "tick " + tick);
            }

            Assert.AreEqual(OutcomeKind.Won, result.Outcome);
            Assert.AreEqual(4, state.Tick);
            Assert.IsTrue(state.Parcels[0].Delivered);
        }

        [Test]
        public void Level01Plan_BuiltByRotatingPlacedPieces_AlsoDeliversInFourTicks()
        {
            var plan = PlanningLevel01Fixture.CreatePlan();
            foreach (var cell in new[] { B1, B2, B3 })
            {
                plan.TryPlace(cell, PieceKind.Straight, Side.North, Side.South);
                plan.TryRotate(cell);
                plan.TryRotate(cell);
                plan.TryRotate(cell); // N->S rotated three times clockwise = W->E
            }
            var state = PlanningLevel01Fixture.CreateParcelState(plan.ToLayout());

            TickResult result = null;
            for (int i = 0; i < 4; i++) { result = TickResolver.Resolve(state); state = result.State; }

            Assert.AreEqual(OutcomeKind.Won, result.Outcome);
            Assert.AreEqual(4, state.Tick);
        }

        [Test]
        public void IncompletePlan_ConvertedToLayout_ReportsRouteError()
        {
            var plan = PlanningLevel01Fixture.CreatePlan();
            PlaceEast(plan, B1);
            PlaceEast(plan, B3); // gap at (2,2)
            var state = TickResolver.Resolve(PlanningLevel01Fixture.CreateParcelState(plan.ToLayout())).State;

            var result = TickResolver.Resolve(state);

            Assert.AreEqual(OutcomeKind.RouteError, result.Outcome);
            Assert.AreEqual(B2, result.Target);
        }

        [Test]
        public void ToLayout_IsAnIndependentSnapshot()
        {
            var plan = PlanningLevel01Fixture.CreatePlan();
            PlaceEast(plan, B1);
            var snapshot = plan.ToLayout();

            plan.TryRemove(B1);

            Assert.IsNotNull(snapshot.GetBelt(B1), "earlier layout unaffected");
            Assert.IsNull(plan.ToLayout().GetBelt(B1));
        }

        [Test]
        public void ToLayout_IncludesFixedBelts_AndFixedBeltsCannotBeRemovedOrRotated()
        {
            var fixedBelt = new BeltCell(new GridPos(2, 2), PieceKind.Straight, Side.West, Side.East);
            var setup = new PlanSetup(5, 5,
                new[] { new SourceConfig(new GridPos(0, 2), Side.East) },
                new[] { new DockConfig(new GridPos(4, 2), "DEPOT_A", Side.West) },
                new[] { fixedBelt }, null, new[] { B1, B3 }, 2, 0);
            var plan = new BuildPlan(setup);

            Assert.IsNotNull(plan.ToLayout().GetBelt(B2));
            Assert.AreEqual(PlanResult.NoPiece, plan.TryRemove(B2));
            Assert.AreEqual(PlanResult.NoPiece, plan.TryRotate(B2));
            Assert.AreEqual(PlanResult.Blocked, PlaceEast(plan, B2));
        }

        [Test]
        public void PlanSetup_InvalidData_IsRejected()
        {
            var source = new[] { new SourceConfig(new GridPos(0, 2), Side.East) };
            var dock = new[] { new DockConfig(new GridPos(4, 2), "DEPOT_A", Side.West) };
            var cell = new[] { B1 };

            Assert.Throws<ArgumentOutOfRangeException>(() => new PlanSetup(5, 5, source, dock, null, null, cell, -1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlanSetup(5, 5, source, dock, null, null, cell, 0, -1));
            Assert.Throws<ArgumentException>(() => new PlanSetup(5, 5, source, dock, null, null, new[] { new GridPos(9, 9) }, 1, 0), "buildable out of bounds");
            Assert.Throws<ArgumentException>(() => new PlanSetup(5, 5, source, dock, null, null, new[] { new GridPos(0, 2) }, 1, 0), "buildable on source");
            Assert.Throws<ArgumentException>(() => new PlanSetup(5, 5, source, dock, null, new[] { new GridPos(4, 2) }, cell, 1, 0), "wall on dock");
            Assert.Throws<ArgumentException>(() => new PlanSetup(5, 5, source, dock, null, cell, cell, 1, 0), "blocked and buildable");
            Assert.Throws<ArgumentException>(() => new PlanSetup(5, 5, source, dock, null, null, new[] { B1, B1 }, 1, 0), "duplicate buildable");
            Assert.Throws<ArgumentException>(() => new PlanSetup(5, 5, new SourceConfig[] { null }, dock, null, null, cell, 1, 0), "null element");
            Assert.Throws<ArgumentNullException>(() => new BuildPlan(null));
        }
    }
}
