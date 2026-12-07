using System.Collections.Generic;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using NUnit.Framework;

namespace CargoFlow.Tests
{
    /// <summary>Selecting, rotating and removing placed pieces, and what Undo does in each mode. Pure plan logic.</summary>
    public class PlacementEditingTests
    {
        private static readonly GridPos A = new GridPos(1, 2), B = new GridPos(3, 2), C = new GridPos(3, 3), D = new GridPos(3, 4);
        private static readonly GridPos Scanner = new GridPos(2, 2), Empty = new GridPos(1, 3);

        private static PlanSession Level02() { return new PlanSession(new BuildPlan(Level02_FirstTurn.CreateSetup())); }

        private static void Put(PlanSession session, PlanTool tool, GridPos cell, Side entry, Side exit)
        {
            Assert.AreEqual(TapOutcome.Placed, CornerPlacementTests.Place(session, tool, cell, entry, exit), cell.ToString());
        }

        // Straight at A, corner at B, straight at C, as in the removal example.
        private static PlanSession Three()
        {
            PlanSession session = Level02();
            Put(session, PlanTool.Straight, A, Side.West, Side.East);
            Put(session, PlanTool.Corner, B, Side.West, Side.North);
            Put(session, PlanTool.Straight, C, Side.South, Side.North);
            return session;
        }

        private static string Piece(PlanSession session, GridPos cell)
        {
            PlacedPiece piece = session.Plan.GetPiece(cell);
            return piece == null ? "-" : piece.Kind + " " + piece.Entry + ">" + piece.Exit;
        }

        private static void Inventory(PlanSession session, int straight, int corner)
        {
            Assert.AreEqual(straight, session.Plan.GetRemaining(PieceKind.Straight), "straight");
            Assert.AreEqual(corner, session.Plan.GetRemaining(PieceKind.Corner), "corner");
        }

        [Test]
        public void TappingAPlacedPiece_SelectsIt_AndChangesNothingElse()
        {
            PlanSession session = Three();
            int revision = session.PlanRevision, depth = session.Plan.UndoDepth;
            foreach (PlanTool tool in new[] { PlanTool.None, PlanTool.Straight, PlanTool.Corner })
            {
                session.SelectTool(tool);
                Assert.AreEqual(TapOutcome.Selected, session.Tap(B));
                Assert.AreEqual(B, session.SelectedPiece);
                Assert.AreEqual(tool, session.SelectedTool, "the tool is remembered");
                StringAssert.StartsWith("Corner selected", session.Message);
            }
            Assert.AreEqual(revision, session.PlanRevision);
            Assert.AreEqual(depth, session.Plan.UndoDepth);
            Inventory(session, 0, 1);
        }

        [Test]
        public void SelectionMovesBetweenPieces_AndEnds_WithoutEverPlacing()
        {
            PlanSession session = Three();
            session.SelectTool(PlanTool.Corner);
            session.Tap(A);
            Assert.AreEqual(TapOutcome.Selected, session.Tap(C));
            Assert.AreEqual(C, session.SelectedPiece);
            Assert.AreEqual(TapOutcome.Deselected, session.Tap(C), "tapped again");
            Assert.IsNull(session.SelectedPiece);

            foreach (GridPos? away in new GridPos?[] { D, Empty, Scanner, new GridPos(4, 4), null })
            {
                session.Tap(A);
                Assert.AreEqual(TapOutcome.Deselected, session.Tap(away), away.ToString());
                Assert.IsNull(session.SelectedPiece);
            }
            Assert.AreEqual(3, session.Plan.PlacedCount, "leaving a piece places nothing");
            Assert.AreEqual(TapOutcome.Placed, session.Tap(D), "the next tap places");

            session.Tap(A);
            session.ToggleTool(PlanTool.Corner);
            Assert.IsNull(session.SelectedPiece);
            Assert.AreEqual(PlanTool.Corner, session.SelectedTool, "the tool button returns to placing, it does not switch off");
        }

        [Test]
        public void TheScannersBelt_CannotBeSelected()
        {
            PlanSession session = Level02();
            Assert.AreEqual(TapOutcome.NoToolSelected, session.Tap(Scanner));
            session.SelectTool(PlanTool.Straight);
            Assert.AreEqual(TapOutcome.Rejected, session.Tap(Scanner));
            Assert.IsNull(session.SelectedPiece);
            Inventory(session, 2, 2);
        }

        [Test]
        public void RotatingASelectedStraight_GoesThroughAllFour()
        {
            PlanSession session = Level02();
            Put(session, PlanTool.Straight, A, Side.West, Side.East);
            session.SelectTool(PlanTool.Corner);
            session.Tap(A);
            foreach (string next in new[] { "North>South", "East>West", "South>North", "West>East" })
            {
                session.Rotate();
                Assert.AreEqual("Straight " + next, Piece(session, A));
                Assert.AreEqual(A, session.SelectedPiece, "stays selected");
            }
            Inventory(session, 1, 2);
            Side entry, exit;
            session.GetOrientation(PlanTool.Corner, out entry, out exit);
            Assert.AreEqual("West>North", entry + ">" + exit, "the tool's own orientation did not turn");
        }

        [Test]
        public void RotatingASelectedCorner_FollowsTheToolsOrderThroughAllEight()
        {
            PlanSession session = Level02();
            Put(session, PlanTool.Corner, B, Side.West, Side.North);
            session.Tap(B);
            var seen = new HashSet<string>();
            for (int turn = 1; turn <= 8; turn++)
            {
                session.Rotate();
                Side entry, exit;
                PlanSession.CornerSides(turn, out entry, out exit);
                Assert.AreEqual("Corner " + entry + ">" + exit, Piece(session, B), "press " + turn);
                seen.Add(Piece(session, B));
            }
            Assert.AreEqual(8, seen.Count);
            Assert.AreEqual("Corner West>North", Piece(session, B));
            Inventory(session, 2, 1);
        }

        [Test]
        public void RotateWithNothingSelected_TurnsOnlyTheNextPiece()
        {
            PlanSession session = Three();
            session.SelectTool(PlanTool.Corner);
            int revision = session.PlanRevision;
            session.Rotate();
            Assert.AreEqual(revision, session.PlanRevision);
            Assert.AreEqual("Corner West>North", Piece(session, B));
            StringAssert.StartsWith("Corner turned", session.Message);
        }

        [Test]
        public void RotatingAPiece_ChangesWhetherTheRouteDelivers()
        {
            PlanSession session = Level02();
            CornerPlacementTests.Solve(session);
            session.Tap(B);
            session.Rotate();
            TickResult failure;
            Assert.IsFalse(RouteCheck.Delivers(Level02_FirstTurn.CreateStartState(session.Plan.ToLayout()), out failure));
            for (int i = 0; i < 7; i++) session.Rotate();
            Assert.IsTrue(RouteCheck.Delivers(Level02_FirstTurn.CreateStartState(session.Plan.ToLayout()), out failure));
        }

        [Test]
        public void ARotationTheLevelRefuses_ChangesNothing_AndSaysWhy()
        {
            PlanSetup level = Level02_FirstTurn.CreateSetup();
            var session = new PlanSession(new BuildPlan(new PlanSetup(5, 5, level.Sources, level.Docks, level.FixedBelts, null,
                new[] { A, B, C, D }, 2, 2, checkConnections: true)));
            Put(session, PlanTool.Straight, A, Side.West, Side.East);
            session.Tap(A);
            int depth = session.Plan.UndoDepth;
            session.Rotate();
            Assert.AreEqual(PlanResult.BadConnection, session.LastResult);
            Assert.AreEqual("Straight West>East", Piece(session, A));
            Assert.AreEqual(depth, session.Plan.UndoDepth);
            StringAssert.Contains("would not connect", session.Message);
        }

        [Test]
        public void UndoWithNothingSelected_RemovesTheLastPlacement()
        {
            PlanSession session = Three();
            session.Undo();
            Assert.AreEqual("-", Piece(session, C));
            Assert.AreEqual("Corner West>North", Piece(session, B));
            Inventory(session, 1, 1);
        }

        [Test]
        public void UndoWithAPieceSelected_RemovesThatPiece_NotTheLastOne()
        {
            PlanSession session = Three();
            session.Tap(A);
            Assert.AreEqual(PlanResult.Ok, session.Undo());
            Assert.AreEqual("-", Piece(session, A));
            Assert.AreEqual("Corner West>North", Piece(session, B));
            Assert.AreEqual("Straight South>North", Piece(session, C));
            Assert.IsNull(session.SelectedPiece);
            Assert.AreEqual("Straight belt removed.", session.Message);
            Inventory(session, 1, 1);

            session.Undo(); // nothing selected: the removal was the last action
            Assert.AreEqual("Straight West>East", Piece(session, A));
            Inventory(session, 0, 1);
            session.Tap(B);
            session.Undo();
            Assert.AreEqual("-", Piece(session, B));
            Inventory(session, 0, 2);
            while (session.Plan.CanUndo) session.Undo();
            Assert.AreEqual(0, session.Plan.PlacedCount);
            Inventory(session, 2, 2);
        }

        [Test]
        public void UndoAfterLeavingARotatedPiece_RestoresEachOrientationInTurn()
        {
            PlanSession session = Three();
            session.Tap(B);
            session.Rotate();
            session.Rotate();
            session.Tap(B); // leave it
            session.Undo();
            Assert.AreEqual("Corner North>East", Piece(session, B));
            session.Undo();
            Assert.AreEqual("Corner West>North", Piece(session, B));
            Inventory(session, 0, 1);
            session.Undo();
            Assert.AreEqual("-", Piece(session, C), "then the placements");
        }

        [Test]
        public void Reset_ClearsTheSelection_AndRestoresTheLevel()
        {
            PlanSession session = Three();
            session.Tap(B);
            session.Rotate();
            session.Reset();
            Assert.IsNull(session.SelectedPiece);
            Assert.AreEqual(0, session.Plan.PlacedCount);
            Assert.IsFalse(session.Plan.CanUndo);
            Inventory(session, 2, 2);
        }

        [Test]
        public void AnyMixOfActions_KeepsInventoryExact_AndUnwindsToTheEmptyLevel()
        {
            var cells = new[] { A, B, C, D, Scanner, Empty };
            for (int seed = 0; seed < 40; seed++)
            {
                var random = new System.Random(seed);
                PlanSession session = Level02();
                for (int step = 0; step < 120; step++)
                {
                    switch (random.Next(6))
                    {
                        case 0: session.ToggleTool((PlanTool)random.Next(1, 3)); break;
                        case 1: case 2: session.Tap(cells[random.Next(cells.Length)]); break;
                        case 3: session.Rotate(); break;
                        case 4: session.Undo(); break;
                        default: if (random.Next(10) == 0) session.Reset(); break;
                    }
                    int straight = 0, corner = 0;
                    foreach (GridPos cell in cells)
                    {
                        PlacedPiece piece = session.Plan.GetPiece(cell);
                        if (piece == null) continue;
                        Assert.IsTrue(PlacedPiece.IsValid(piece.Kind, piece.Entry, piece.Exit));
                        if (piece.Kind == PieceKind.Corner) corner++; else straight++;
                    }
                    Inventory(session, 2 - straight, 2 - corner);
                    Assert.IsTrue(straight <= 2 && corner <= 2, "seed " + seed);
                    if (session.SelectedPiece.HasValue) Assert.IsNotNull(session.Plan.GetPiece(session.SelectedPiece.Value), "seed " + seed);
                }
                session.ClearSelection();
                while (session.Plan.CanUndo) session.Undo();
                Assert.AreEqual(0, session.Plan.PlacedCount, "seed " + seed);
                Inventory(session, 2, 2);
            }
        }

        [Test]
        public void Level01_HasNoPieceSelection()
        {
            var session = new PlanSession(Level01PlanFactory.CreatePlan());
            session.SelectTool(PlanTool.Straight);
            session.Tap(A);
            Assert.IsFalse(session.EditsPlacedPieces);
            Assert.AreEqual(TapOutcome.Rejected, session.Tap(A));
            Assert.AreEqual(PlanResult.Occupied, session.LastResult);
            Assert.IsNull(session.SelectedPiece);
            session.Undo();
            Assert.AreEqual(0, session.Plan.PlacedCount);
        }
    }
}
