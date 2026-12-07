using System.Collections.Generic;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using NUnit.Framework;

namespace CargoFlow.Tests
{
    /// <summary>The corner tool and rotation, placement validity, inventory, Undo and Reset, and Level 02 as data.</summary>
    public class CornerPlacementTests
    {
        private static readonly GridPos Straight1 = new GridPos(1, 2), Corner1 = new GridPos(3, 2),
            Straight2 = new GridPos(3, 3), Corner2 = new GridPos(3, 4), Scanner = new GridPos(2, 2);

        private static readonly GridPos[] Buildable = { Straight1, Corner1, Straight2, Corner2 };

        private static PlanSession Level02() { return new PlanSession(new BuildPlan(Level02_FirstTurn.CreateSetup())); }

        // Level 02's board with the optional connection rule switched on; no level uses the rule at present.
        private static PlanSession Checked()
        {
            PlanSetup level = Level02_FirstTurn.CreateSetup();
            return new PlanSession(new BuildPlan(new PlanSetup(5, 5, level.Sources, level.Docks, level.FixedBelts, null,
                Buildable, 2, 2, checkConnections: true)));
        }

        // A board with no connection rules, for the orientations themselves.
        private static PlanSession Free(int straights = 9, int corners = 9)
        {
            var cells = new List<GridPos>();
            for (int x = 0; x < 5; x++)
                for (int y = 0; y < 5; y++) cells.Add(new GridPos(x, y));
            return new PlanSession(new BuildPlan(new PlanSetup(5, 5, null, null, null, null, cells, straights, corners)));
        }

        // Selects the tool and turns it until it shows these sides.
        internal static void Aim(PlanSession session, PlanTool tool, Side entry, Side exit)
        {
            session.SelectTool(tool);
            for (int i = 0; i < PlanSession.CornerOrientations; i++)
            {
                Side a, b;
                session.GetOrientation(tool, out a, out b);
                if (a == entry && b == exit) return;
                session.RotateTool();
            }
            Assert.Fail(tool + " cannot be turned to " + entry + " -> " + exit);
        }

        internal static TapOutcome Place(PlanSession session, PlanTool tool, GridPos cell, Side entry, Side exit)
        {
            Aim(session, tool, entry, exit);
            return session.Tap(cell);
        }

        internal static void Solve(PlanSession session)
        {
            Assert.AreEqual(TapOutcome.Placed, Place(session, PlanTool.Straight, Straight1, Side.West, Side.East));
            Assert.AreEqual(TapOutcome.Placed, Place(session, PlanTool.Corner, Corner1, Side.West, Side.North));
            Assert.AreEqual(TapOutcome.Placed, Place(session, PlanTool.Straight, Straight2, Side.South, Side.North));
            Assert.AreEqual(TapOutcome.Placed, Place(session, PlanTool.Corner, Corner2, Side.South, Side.East));
        }

        private static void AssertPiece(PlanSession session, GridPos cell, PieceKind kind, Side entry, Side exit)
        {
            PlacedPiece piece = session.Plan.GetPiece(cell);
            Assert.IsNotNull(piece, cell.ToString());
            Assert.AreEqual(kind, piece.Kind, cell.ToString());
            Assert.AreEqual(entry, piece.Entry, cell.ToString());
            Assert.AreEqual(exit, piece.Exit, cell.ToString());
        }

        private static void AssertInventory(PlanSession session, int straights, int corners)
        {
            Assert.AreEqual(straights, session.Plan.GetRemaining(PieceKind.Straight), "straights");
            Assert.AreEqual(corners, session.Plan.GetRemaining(PieceKind.Corner), "corners");
        }

        // ---------- Selection and rotation ----------

        [Test]
        public void Corner_CanBeSelectedToggledAndSwapped()
        {
            PlanSession session = Level02();
            Assert.IsTrue(session.OffersCorners);
            Assert.AreEqual(PlanFeedback.CornerIntro, session.Message);
            session.ToggleTool(PlanTool.Corner);
            Assert.AreEqual(PlanTool.Corner, session.SelectedTool);
            StringAssert.Contains("Corner selected: in West, out North", session.Message);
            session.ToggleTool(PlanTool.Straight);
            Assert.AreEqual(PlanTool.Straight, session.SelectedTool);
            StringAssert.Contains("Straight selected: in West, out East", session.Message);
            session.ToggleTool(PlanTool.Straight);
            Assert.AreEqual(PlanTool.None, session.SelectedTool);
            Assert.AreEqual(0, session.PlanRevision);
        }

        [Test]
        public void EightRotations_GiveAllEightDirectedCorners_EachTurningTheShapeNinetyDegrees()
        {
            var expected = new[]
            {
                new[] { Side.West, Side.North }, new[] { Side.North, Side.East }, new[] { Side.East, Side.South }, new[] { Side.South, Side.West },
                new[] { Side.North, Side.West }, new[] { Side.East, Side.North }, new[] { Side.South, Side.East }, new[] { Side.West, Side.South }
            };
            PlanSession session = Level02();
            session.SelectTool(PlanTool.Corner);
            var seen = new HashSet<string>();
            for (int i = 0; i <= 8; i++)
            {
                Side entry, exit;
                session.GetOrientation(PlanTool.Corner, out entry, out exit);
                Assert.AreEqual(expected[i % 8][0], entry, "press " + i);
                Assert.AreEqual(expected[i % 8][1], exit, "press " + i);
                Assert.IsTrue(PlacedPiece.IsValid(PieceKind.Corner, entry, exit));
                seen.Add(entry + ">" + exit);
                float yaw;
                bool reversed;
                Assert.IsTrue(CornerBeltVisual.TryGetPlacement(entry, exit, out yaw, out reversed));

                session.RotateTool();
                Side nextEntry, nextExit;
                session.GetOrientation(PlanTool.Corner, out nextEntry, out nextExit);
                CollectionAssert.AreEquivalent(new[] { entry.RotateClockwise(), exit.RotateClockwise() },
                    new[] { nextEntry, nextExit }, "the shape turns a quarter clockwise on press " + i);
            }
            Assert.AreEqual(8, seen.Count);
        }

        [Test]
        public void Straight_RotatesThroughFourDirections_AndEachToolKeepsItsOwn()
        {
            PlanSession session = Level02();
            session.SelectTool(PlanTool.Straight);
            var expected = new[] { Side.West, Side.North, Side.East, Side.South, Side.West };
            for (int i = 0; i < expected.Length; i++)
            {
                Side entry, exit;
                session.GetOrientation(PlanTool.Straight, out entry, out exit);
                Assert.AreEqual(expected[i], entry);
                Assert.AreEqual(expected[i].Opposite(), exit);
                session.RotateTool();
            }
            session.SelectTool(PlanTool.Corner);
            session.RotateTool();
            session.RotateTool();
            Assert.AreEqual("in East, out South", session.OrientationText(PlanTool.Corner));
            Assert.AreEqual("in North, out South", session.OrientationText(PlanTool.Straight));
        }

        [Test]
        public void Rotating_IsNotAPlanEdit()
        {
            PlanSession session = Level02();
            int changes = 0;
            session.Changed += () => changes++;
            session.RotateTool();
            StringAssert.Contains("Select a belt first", session.Message);
            session.SelectTool(PlanTool.Corner);
            session.RotateTool();
            Assert.AreEqual(3, changes);
            Assert.AreEqual(0, session.PlanRevision);
            Assert.IsFalse(session.Plan.CanUndo);
        }

        [TestCase(Side.West, Side.North)]
        [TestCase(Side.North, Side.East)]
        [TestCase(Side.East, Side.South)]
        [TestCase(Side.South, Side.West)]
        [TestCase(Side.North, Side.West)]
        [TestCase(Side.East, Side.North)]
        [TestCase(Side.South, Side.East)]
        [TestCase(Side.West, Side.South)]
        public void EveryDirectedCorner_IsPlacedAsShown_AndUndoRemovesIt(Side entry, Side exit)
        {
            PlanSession session = Free();
            var cell = new GridPos(2, 2);
            Assert.AreEqual(TapOutcome.Placed, Place(session, PlanTool.Corner, cell, entry, exit));
            AssertPiece(session, cell, PieceKind.Corner, entry, exit);
            AssertInventory(session, 9, 8);
            BeltCell belt = session.Plan.ToLayout().GetBelt(cell);
            Assert.AreEqual(entry, belt.Entry);
            Assert.AreEqual(exit, belt.Exit);
            Assert.AreEqual(PlanResult.Ok, session.Undo());
            Assert.IsNull(session.Plan.GetPiece(cell));
            AssertInventory(session, 9, 9);
            Assert.AreEqual(entry + ">" + exit, Shown(session), "undo leaves the tool turned as it was");
        }

        private static string Shown(PlanSession session)
        {
            Side entry, exit;
            session.GetOrientation(PlanTool.Corner, out entry, out exit);
            return entry + ">" + exit;
        }

        // ---------- Validation ----------

        [TestCase(0, 0, PlanResult.NotBuildable)]
        [TestCase(2, 3, PlanResult.NotBuildable)]
        [TestCase(4, 2, PlanResult.NotBuildable)]  // where Level 01 had its dock
        [TestCase(0, 2, PlanResult.Blocked)]       // source
        [TestCase(2, 2, PlanResult.Blocked)]       // scanner on its fixed belt
        [TestCase(4, 4, PlanResult.Blocked)]       // destination
        [TestCase(5, 2, PlanResult.OutOfBounds)]
        public void Level02_RefusesCellsThatTakeNoPiece(int x, int y, PlanResult expected)
        {
            foreach (PlanTool tool in new[] { PlanTool.Straight, PlanTool.Corner })
            {
                PlanSession session = Level02();
                session.SelectTool(tool);
                Assert.AreEqual(TapOutcome.Rejected, session.Tap(new GridPos(x, y)));
                Assert.AreEqual(expected, session.LastResult);
                Assert.AreEqual(0, session.PlanRevision);
                AssertInventory(session, 2, 2);
            }
        }

        [Test]
        public void Level02_AcceptsEveryOrientation_OnEveryBuildableCell()
        {
            int checkedCount = 0;
            BuildPlan plan = Level02().Plan;
            foreach (GridPos cell in Buildable)
                foreach (PieceKind kind in new[] { PieceKind.Straight, PieceKind.Corner })
                    for (int a = 0; a < 4; a++)
                        for (int b = 0; b < 4; b++)
                        {
                            if (!PlacedPiece.IsValid(kind, (Side)a, (Side)b)) continue;
                            Assert.AreEqual(PlanResult.Ok, plan.CheckPlace(cell, kind, (Side)a, (Side)b), cell + " " + kind);
                            checkedCount++;
                        }
            Assert.AreEqual(4 * (4 + 8), checkedCount);
            Assert.AreEqual(0, plan.PlacedCount, "checking changes nothing");
        }

        [Test]
        public void Level02_PlacesAWrongOrientation_AndSpendsThePiece()
        {
            PlanSession session = Level02();
            Assert.AreEqual(TapOutcome.Placed, Place(session, PlanTool.Corner, Corner1, Side.North, Side.West));
            AssertPiece(session, Corner1, PieceKind.Corner, Side.North, Side.West);
            AssertInventory(session, 2, 1);
            session.Undo();
            AssertInventory(session, 2, 2);
        }

        [Test]
        public void TheConnectionRule_WhenSwitchedOn_AcceptsOnlyPortsThatCanJoin()
        {
            var accepted = new List<string>();
            BuildPlan plan = Checked().Plan;
            foreach (GridPos cell in Buildable)
                foreach (PieceKind kind in new[] { PieceKind.Straight, PieceKind.Corner })
                    for (int a = 0; a < 4; a++)
                        for (int b = 0; b < 4; b++)
                        {
                            if (!PlacedPiece.IsValid(kind, (Side)a, (Side)b)) continue;
                            PlanResult result = plan.CheckPlace(cell, kind, (Side)a, (Side)b);
                            if (result == PlanResult.Ok) accepted.Add(cell + " " + kind + " " + (Side)a + ">" + (Side)b);
                            else Assert.AreEqual(PlanResult.BadConnection, result);
                        }
            CollectionAssert.AreEquivalent(new[]
            {
                "(1,2) Straight West>East",
                "(3,2) Corner West>North",
                "(3,3) Straight South>North",
                "(3,3) Straight North>South", // nothing next to it is built yet, so nothing contradicts it
                "(3,4) Corner South>East"
            }, accepted);
        }

        [Test]
        public void TheConnectionRule_WhenSwitchedOn_RefusesAPieceThatContradictsANeighbour()
        {
            PlanSession session = Checked();
            Assert.AreEqual(TapOutcome.Placed, Place(session, PlanTool.Straight, Straight2, Side.North, Side.South));
            Assert.AreEqual(TapOutcome.Rejected, Place(session, PlanTool.Corner, Corner1, Side.West, Side.North));
            Assert.AreEqual(PlanResult.BadConnection, session.LastResult);
            StringAssert.Contains("would not connect", session.Message);
            session.Undo();
            Assert.AreEqual(TapOutcome.Placed, Place(session, PlanTool.Corner, Corner1, Side.West, Side.North));
        }

        [Test]
        public void ALevelWithoutConnectionChecks_PlacesAsBefore()
        {
            Assert.IsFalse(Level01PlanFactory.CreateSetup().ChecksConnections);
            PlanSession session = Free();
            Assert.AreEqual(TapOutcome.Placed, Place(session, PlanTool.Straight, new GridPos(0, 0), Side.East, Side.West));
        }

        [Test]
        public void TappingAPlacedPiece_SelectsIt_AndReplacesNothing()
        {
            PlanSession session = Level02();
            Place(session, PlanTool.Corner, Corner1, Side.West, Side.North);
            session.SelectTool(PlanTool.Straight);
            Assert.AreEqual(TapOutcome.Selected, session.Tap(Corner1));
            Assert.AreEqual(Corner1, session.SelectedPiece);
            Assert.AreEqual(PlanResult.Occupied, session.Plan.CheckPlace(Corner1, PieceKind.Straight, Side.West, Side.East));
            AssertPiece(session, Corner1, PieceKind.Corner, Side.West, Side.North);
            AssertInventory(session, 2, 1);
        }

        // ---------- Inventory, Undo, Reset ----------

        [Test]
        public void Inventory_CountsDown_AndNeverGoesBelowZero()
        {
            PlanSession session = Free(1, 1);
            Assert.AreEqual(TapOutcome.Placed, Place(session, PlanTool.Corner, new GridPos(1, 1), Side.West, Side.North));
            StringAssert.Contains("Corner belt placed. 0 left.", session.Message);
            Assert.AreEqual(TapOutcome.Rejected, session.Tap(new GridPos(3, 3)));
            Assert.AreEqual(PlanResult.NoInventory, session.LastResult);
            StringAssert.StartsWith("No Corner belts left", session.Message);
            AssertInventory(session, 1, 0);
        }

        [Test]
        public void Undo_RestoresEveryCellOrientationAndCount_OneStepAtATime()
        {
            PlanSession session = Level02();
            Solve(session);
            AssertInventory(session, 0, 0);
            AssertPiece(session, Corner2, PieceKind.Corner, Side.South, Side.East);

            session.Undo(); // the rotated second corner
            Assert.IsNull(session.Plan.GetPiece(Corner2));
            AssertInventory(session, 0, 1);
            AssertPiece(session, Straight2, PieceKind.Straight, Side.South, Side.North);
            session.Undo();
            Assert.IsNull(session.Plan.GetPiece(Straight2));
            AssertInventory(session, 1, 1);
            AssertPiece(session, Corner1, PieceKind.Corner, Side.West, Side.North);
            session.Undo();
            AssertInventory(session, 1, 2);
            session.Undo();
            AssertInventory(session, 2, 2);
            Assert.AreEqual(0, session.Plan.PlacedCount);
            Assert.AreEqual(PlanResult.NothingToUndo, session.Undo());
            AssertInventory(session, 2, 2);
            Assert.AreEqual(PieceKind.Straight, session.Plan.GetBelt(Scanner).Kind, "the level's own belt stays");
        }

        [Test]
        public void Reset_RestoresTheLevelAndTheWholeInventory()
        {
            PlanSession session = Level02();
            Solve(session);
            session.Reset();
            AssertInventory(session, 2, 2);
            Assert.AreEqual(0, session.Plan.PlacedCount);
            Assert.IsFalse(session.Plan.CanUndo);
            BoardLayout layout = session.Plan.ToLayout();
            Assert.IsNotNull(layout.GetBelt(Scanner));
            foreach (GridPos cell in Buildable) Assert.IsNull(layout.GetBelt(cell));
            Solve(session);
        }

        // ---------- Level definitions and the route ----------

        [Test]
        public void Level02_IsDefinedAsDesigned()
        {
            LevelDefinition level = LevelDefinition.Of(LevelId.Level02FirstTurn);
            Assert.AreEqual("Level02_FirstTurn", level.Id);
            Assert.AreEqual("LEVEL 02 — THE FIRST TURN", level.Title);
            Assert.AreEqual("Route the parcel through the scanner, make two turns and deliver it.", level.Subtitle);
            Assert.IsTrue(level.DropsLostParcels);
            PlanSetup setup = level.CreatePlan().Setup;
            Assert.AreEqual(5, setup.Width);
            Assert.AreEqual(5, setup.Height);
            Assert.AreEqual(2, setup.StraightCount);
            Assert.AreEqual(2, setup.CornerCount);
            Assert.IsFalse(setup.ChecksConnections, "wrong turns are for RUN to find");
            Assert.AreEqual(new GridPos(0, 2), setup.Sources[0].Position);
            Assert.AreEqual(Side.East, setup.Sources[0].Output);
            Assert.AreEqual(new GridPos(4, 4), setup.Docks[0].Position);
            Assert.AreEqual(Side.West, setup.Docks[0].Entry);
            Assert.AreEqual("DEPOT_A", setup.Docks[0].DestinationId);
            Assert.AreEqual(1, setup.FixedBelts.Count);
            Assert.AreEqual(Scanner, setup.FixedBelts[0].Position);
            Assert.AreEqual(Side.West, setup.FixedBelts[0].Entry);
            Assert.AreEqual(Side.East, setup.FixedBelts[0].Exit);
            int buildable = 0;
            for (int x = 0; x < 5; x++)
                for (int y = 0; y < 5; y++)
                    if (setup.IsBuildable(new GridPos(x, y))) buildable++;
            Assert.AreEqual(4, buildable);
            foreach (GridPos cell in Buildable) Assert.IsTrue(setup.IsBuildable(cell));
        }

        [Test]
        public void Level01_IsUnchanged()
        {
            LevelDefinition level = LevelDefinition.Of(LevelId.Level01);
            Assert.AreEqual(Level01PlanFactory.LevelTitle, level.Title);
            Assert.AreEqual("Lay belts from the machine to the depot.", level.Subtitle);
            Assert.IsFalse(level.DropsLostParcels);
            var session = new PlanSession(level.CreatePlan());
            Assert.IsFalse(session.OffersCorners);
            Assert.AreEqual(PlanFeedback.Intro, session.Message);
            Assert.AreEqual(3, session.Plan.Setup.StraightCount);
            Assert.AreEqual(0, session.Plan.Setup.CornerCount);
            Assert.AreEqual(0, session.Plan.Setup.FixedBelts.Count);
            Assert.AreEqual(new GridPos(4, 2), session.Plan.Setup.Docks[0].Position);
            session.SelectTool(PlanTool.Straight);
            Assert.AreEqual("Straight belt selected. Tap a highlighted cell.", session.Message);
            for (int x = 1; x <= 3; x++) Assert.AreEqual(TapOutcome.Placed, session.Tap(new GridPos(x, 2)));
            TickResult failure;
            Assert.IsTrue(RouteCheck.Delivers(level.CreateStartState(session.Plan.ToLayout()), out failure));
        }

        [Test]
        public void Level02_SolvedRoute_VisitsEveryCellInOrder_AndWins()
        {
            PlanSession session = Level02();
            Solve(session);
            var run = new RunSession(Level02_FirstTurn.CreateStartState(session.Plan.ToLayout()));
            var visited = new List<GridPos>();
            while (run.State == RunState.Running)
                foreach (ParcelMove move in run.Step().Moves) visited.Add(move.To);
            Assert.AreEqual(RunState.Won, run.State);
            CollectionAssert.AreEqual(new[] { Straight1, Scanner, Corner1, Straight2, Corner2, new GridPos(4, 4) }, visited);
            Assert.AreEqual(6, run.Ticks);
        }

        [TestCase(1, 2)]
        [TestCase(3, 2)]
        [TestCase(3, 3)]
        [TestCase(3, 4)]
        public void Level02_WithAnyPieceMissing_IsNotARoute(int x, int y)
        {
            var missing = new GridPos(x, y);
            PlanSession session = Level02();
            Solve(session);
            Assert.AreEqual(PlanResult.Ok, session.Plan.TryRemove(missing));
            TickResult failure;
            Assert.IsFalse(RouteCheck.Delivers(Level02_FirstTurn.CreateStartState(session.Plan.ToLayout()), out failure));
            Assert.AreEqual(OutcomeKind.RouteError, failure.Outcome);
            Assert.AreEqual(missing, failure.Target);
        }

        [Test]
        public void BeltPhase_RunsThroughTheFixedBeltAndBothCorners()
        {
            PlanSession session = Level02();
            Solve(session);
            Dictionary<GridPos, double> distances = BeltPhase.EntryDistances(session.Plan);
            Assert.AreEqual(5, distances.Count);
            Assert.AreEqual(0.0, distances[Straight1], 1e-9);
            Assert.AreEqual(1.0, distances[Scanner], 1e-9);
            Assert.AreEqual(2.0, distances[Corner1], 1e-9);
            Assert.AreEqual(2.0 + BeltPhase.CornerLength, distances[Straight2], 1e-9);
            Assert.AreEqual(3.0 + BeltPhase.CornerLength, distances[Corner2], 1e-9);
        }
    }
}
