using System;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using NUnit.Framework;

namespace CargoFlow.Tests
{
    public class GridMapperTests
    {
        private static bool Map(float x, float z, int w, int h, out GridPos cell)
        {
            return GridMapper.TryWorldToCell(x, z, w, h, out cell);
        }

        [Test]
        public void CellCentres_MapToTheirOwnCell()
        {
            for (int x = 0; x < 5; x++)
                for (int y = 0; y < 5; y++)
                {
                    GridPos cell;
                    Assert.IsTrue(Map(x, y, 5, 5, out cell));
                    Assert.AreEqual(new GridPos(x, y), cell);
                }
        }

        [Test]
        public void WorldX_IsGridX_AndWorldZ_IsGridY()
        {
            GridPos cell;
            Assert.IsTrue(Map(3f, 1f, 5, 5, out cell));
            Assert.AreEqual(3, cell.X);
            Assert.AreEqual(1, cell.Y);
        }

        [Test]
        public void CellBoundaries_AreHalfOpen()
        {
            GridPos cell;
            Assert.IsTrue(Map(0.49f, 0f, 5, 5, out cell)); Assert.AreEqual(0, cell.X);
            Assert.IsTrue(Map(0.5f, 0f, 5, 5, out cell)); Assert.AreEqual(1, cell.X, "0.5 belongs to the next cell");
            Assert.IsTrue(Map(-0.5f, 0f, 5, 5, out cell)); Assert.AreEqual(0, cell.X, "-0.5 is the first cell's low edge");
            Assert.IsTrue(Map(4.49f, 0f, 5, 5, out cell)); Assert.AreEqual(4, cell.X);
        }

        [Test]
        public void OutsideTheBoard_IsRejected()
        {
            GridPos cell;
            Assert.IsFalse(Map(-0.51f, 2f, 5, 5, out cell));
            Assert.IsFalse(Map(4.5f, 2f, 5, 5, out cell), "high edge is exclusive");
            Assert.IsFalse(Map(2f, -0.51f, 5, 5, out cell));
            Assert.IsFalse(Map(2f, 4.5f, 5, 5, out cell));
            Assert.IsFalse(Map(100f, 100f, 5, 5, out cell));
        }

        [Test]
        public void NaNAndInfinity_AreRejected()
        {
            GridPos cell;
            Assert.IsFalse(Map(float.NaN, 1f, 5, 5, out cell));
            Assert.IsFalse(Map(1f, float.NaN, 5, 5, out cell));
            Assert.IsFalse(Map(float.PositiveInfinity, 1f, 5, 5, out cell));
            Assert.IsFalse(Map(1f, float.NegativeInfinity, 5, 5, out cell));
        }

        [Test]
        public void NonSquareBoards_UseSeparateWidthAndHeight()
        {
            GridPos cell;
            Assert.IsTrue(Map(6f, 2f, 7, 3, out cell));
            Assert.IsFalse(Map(2f, 3f, 7, 3, out cell));
        }

        [Test]
        public void CellCentre_RoundTripsThroughTheMapper()
        {
            float wx, wz;
            GridMapper.CellCenter(new GridPos(3, 2), out wx, out wz);
            Assert.AreEqual(3f, wx);
            Assert.AreEqual(2f, wz);
            GridPos cell;
            Assert.IsTrue(Map(wx, wz, 5, 5, out cell));
            Assert.AreEqual(new GridPos(3, 2), cell);
        }
    }

    public class PlanSessionTests
    {
        private static readonly GridPos B1 = new GridPos(1, 2);
        private static readonly GridPos B2 = new GridPos(2, 2);
        private static readonly GridPos B3 = new GridPos(3, 2);

        private static PlanSession NewSession(int straight = 3)
        {
            return new PlanSession(PlanningLevel01Fixture.CreatePlan(straight));
        }

        [Test]
        public void NewSession_StartsWithNoToolAndAnIntroMessage()
        {
            var s = NewSession();
            Assert.AreEqual(PlanTool.None, s.SelectedTool);
            Assert.AreEqual(PlanFeedback.Intro, s.Message);
            Assert.AreEqual(0, s.PlanRevision);
        }

        [Test]
        public void NullPlan_IsRejected()
        {
            Assert.Throws<ArgumentNullException>(() => new PlanSession(null));
        }

        [Test]
        public void ToggleTool_SelectsThenDeselects()
        {
            var s = NewSession();
            s.ToggleTool(PlanTool.Straight);
            Assert.AreEqual(PlanTool.Straight, s.SelectedTool);
            s.ToggleTool(PlanTool.Straight);
            Assert.AreEqual(PlanTool.None, s.SelectedTool);
        }

        [Test]
        public void TapWithoutTool_DoesNothingToThePlan()
        {
            var s = NewSession();

            Assert.AreEqual(TapOutcome.NoToolSelected, s.Tap(B1));

            Assert.AreEqual(0, s.Plan.PlacedCount);
            Assert.AreEqual(3, s.Plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(0, s.PlanRevision);
            Assert.AreEqual(0, s.Plan.UndoDepth);
        }

        [Test]
        public void TapOffBoard_DoesNothingToThePlan()
        {
            var s = NewSession();
            s.ToggleTool(PlanTool.Straight);

            Assert.AreEqual(TapOutcome.OffBoard, s.Tap(null));

            Assert.AreEqual(0, s.Plan.PlacedCount);
            Assert.AreEqual(3, s.Plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(0, s.PlanRevision);
        }

        [Test]
        public void TapValidCellWithStraightTool_PlacesWestToEastBelt()
        {
            var s = NewSession();
            s.ToggleTool(PlanTool.Straight);

            Assert.AreEqual(TapOutcome.Placed, s.Tap(B1));

            var piece = s.Plan.GetPiece(B1);
            Assert.IsNotNull(piece);
            Assert.AreEqual(PieceKind.Straight, piece.Kind);
            Assert.AreEqual(Side.West, piece.Entry);
            Assert.AreEqual(Side.East, piece.Exit);
            Assert.AreEqual(2, s.Plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(1, s.PlanRevision);
            StringAssert.Contains("2 left", s.Message);
        }

        [Test]
        public void RejectedTaps_ChangeNeitherPlanInventoryHistoryNorRevision()
        {
            var s = NewSession();
            s.ToggleTool(PlanTool.Straight);
            s.Tap(B1);
            int revision = s.PlanRevision;
            int depth = s.Plan.UndoDepth;

            Assert.AreEqual(TapOutcome.Rejected, s.Tap(B1));
            Assert.AreEqual(PlanResult.Occupied, s.LastResult);
            Assert.AreEqual(TapOutcome.Rejected, s.Tap(new GridPos(1, 1)));
            Assert.AreEqual(PlanResult.NotBuildable, s.LastResult);
            Assert.AreEqual(TapOutcome.Rejected, s.Tap(new GridPos(0, 2)));
            Assert.AreEqual(PlanResult.Blocked, s.LastResult, "source cell");
            Assert.AreEqual(TapOutcome.Rejected, s.Tap(new GridPos(4, 2)));
            Assert.AreEqual(PlanResult.Blocked, s.LastResult, "dock cell");

            Assert.AreEqual(2, s.Plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(1, s.Plan.PlacedCount);
            Assert.AreEqual(depth, s.Plan.UndoDepth);
            Assert.AreEqual(revision, s.PlanRevision);
        }

        [Test]
        public void TapWithEmptyInventory_IsRejectedAndInventoryStaysZero()
        {
            var s = NewSession(straight: 1);
            s.ToggleTool(PlanTool.Straight);
            s.Tap(B1);

            Assert.AreEqual(TapOutcome.Rejected, s.Tap(B2));

            Assert.AreEqual(PlanResult.NoInventory, s.LastResult);
            Assert.AreEqual(0, s.Plan.GetRemaining(PieceKind.Straight));
            Assert.IsNull(s.Plan.GetPiece(B2));
            Assert.AreEqual(PlanFeedback.Describe(PlanResult.NoInventory), s.Message);
        }

        [Test]
        public void Undo_RemovesLastBeltAndRestoresInventory()
        {
            var s = NewSession();
            s.ToggleTool(PlanTool.Straight);
            s.Tap(B1);
            s.Tap(B2);

            Assert.AreEqual(PlanResult.Ok, s.Undo());

            Assert.IsNull(s.Plan.GetPiece(B2));
            Assert.IsNotNull(s.Plan.GetPiece(B1));
            Assert.AreEqual(2, s.Plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(3, s.PlanRevision);
        }

        [Test]
        public void Undo_WithNothingToUndo_ChangesNothing()
        {
            var s = NewSession();

            Assert.AreEqual(PlanResult.NothingToUndo, s.Undo());

            Assert.AreEqual(0, s.PlanRevision);
            Assert.AreEqual(3, s.Plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(PlanFeedback.Describe(PlanResult.NothingToUndo), s.Message);
        }

        [Test]
        public void Reset_ClearsBeltsHistoryAndRestoresInventory_KeepingTheSelectedTool()
        {
            var s = NewSession();
            s.ToggleTool(PlanTool.Straight);
            s.Tap(B1);
            s.Tap(B2);
            int revision = s.PlanRevision;

            s.Reset();

            Assert.AreEqual(0, s.Plan.PlacedCount);
            Assert.AreEqual(3, s.Plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(0, s.Plan.UndoDepth);
            Assert.AreEqual(PlanTool.Straight, s.SelectedTool);
            Assert.AreEqual(revision + 1, s.PlanRevision);
        }

        [Test]
        public void Reset_OnAnUntouchedPlan_ChangesNothing()
        {
            var s = NewSession();

            s.Reset();

            Assert.AreEqual(0, s.PlanRevision);
            Assert.AreEqual("Nothing to reset.", s.Message);
        }

        [Test]
        public void Changed_FiresOnEveryUserAction_EvenRejectedOnes()
        {
            var s = NewSession();
            int fired = 0;
            s.Changed += () => fired++;

            s.ToggleTool(PlanTool.Straight);   // 1
            s.Tap(new GridPos(1, 1));          // 2 rejected
            s.Tap(B1);                         // 3 placed
            s.Undo();                          // 4
            s.Undo();                          // 5 nothing to undo
            s.Reset();                         // 6 nothing to reset

            Assert.AreEqual(6, fired);
        }

        [Test]
        public void ThreeTappedBelts_FormTheLevel01Route_AndDeliverInFourTicks()
        {
            var s = NewSession();
            s.ToggleTool(PlanTool.Straight);
            s.Tap(B1); s.Tap(B2); s.Tap(B3);
            Assert.AreEqual(0, s.Plan.GetRemaining(PieceKind.Straight));

            var state = PlanningLevel01Fixture.CreateParcelState(s.Plan.ToLayout());
            TickResult result = null;
            for (int i = 0; i < 4; i++) { result = TickResolver.Resolve(state); state = result.State; }

            Assert.AreEqual(OutcomeKind.Won, result.Outcome);
            Assert.AreEqual(4, state.Tick);
        }

        [Test]
        public void EveryPlanResult_HasAPlayerFacingMessage()
        {
            foreach (PlanResult result in Enum.GetValues(typeof(PlanResult)))
                Assert.IsFalse(string.IsNullOrEmpty(PlanFeedback.Describe(result)), result.ToString());
        }

        // ---- Runtime Level 01 data used by the Plan Mode prototype ----

        [Test]
        public void Level01PlanFactory_HasLevel01Setup()
        {
            var plan = Level01PlanFactory.CreatePlan();
            var setup = plan.Setup;

            Assert.AreEqual(5, setup.Width);
            Assert.AreEqual(5, setup.Height);
            Assert.AreEqual(3, plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(0, plan.GetRemaining(PieceKind.Corner));
            Assert.IsTrue(setup.IsBuildable(B1));
            Assert.IsTrue(setup.IsBuildable(B2));
            Assert.IsTrue(setup.IsBuildable(B3));
            Assert.IsFalse(setup.IsBuildable(new GridPos(0, 0)));
            Assert.AreEqual(new GridPos(0, 2), setup.Sources[0].Position);
            Assert.AreEqual(Side.East, setup.Sources[0].Output);
            Assert.AreEqual(new GridPos(4, 2), setup.Docks[0].Position);
            Assert.AreEqual("DEPOT_A", setup.Docks[0].DestinationId);
            Assert.AreEqual(Side.West, setup.Docks[0].Entry);
        }

        [Test]
        public void Level01PlanFactory_PlanBuiltThroughASession_DeliversInFourTicks()
        {
            var s = new PlanSession(Level01PlanFactory.CreatePlan());
            s.ToggleTool(PlanTool.Straight);
            s.Tap(B1); s.Tap(B2); s.Tap(B3);

            var state = Level01PlanFactory.CreateStartState(s.Plan.ToLayout());
            TickResult result = null;
            for (int i = 0; i < 4; i++) { result = TickResolver.Resolve(state); state = result.State; }

            Assert.AreEqual(OutcomeKind.Won, result.Outcome);
            Assert.AreEqual(4, state.Tick);
        }
    }
}
