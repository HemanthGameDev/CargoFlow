using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using PlayMode = CargoFlow.Gameplay.PlayMode;

namespace CargoFlow.Tests
{
    /// <summary>Level 02 after a lost parcel: the single failure, what Try Again and Edit Route keep, editing afterwards,
    /// pausing on a straight, and the refusal of a broken source setup.</summary>
    public partial class Level02SceneTests
    {
        private PlanHud Hud()
        {
            PlanHud hud = PlanHud.Create(_session, _run, Level02_FirstTurn.LevelTitle, Level02_FirstTurn.Description, true);
            _made.Add(hud.gameObject);
            return hud;
        }

        private static void Press(PlanHud hud, string path)
        {
            hud.transform.Find("SafeArea/" + path).GetComponent<Button>().onClick.Invoke();
        }

        private void AssertInventory(int straights, int corners)
        {
            Assert.AreEqual(straights, _session.Plan.GetRemaining(PieceKind.Straight), "straights");
            Assert.AreEqual(corners, _session.Plan.GetRemaining(PieceKind.Corner), "corners");
        }

        [Test]
        public void OneStraight_CarriesTheParcelThroughTheScanner_ToTheEndOfSupport()
        {
            Wire();
            Put(PlanTool.Straight, C1, Side.West, Side.East);
            Fall fall = RunUntilResult();
            // the scanner stands on a fixed belt, so the supported route goes on past the one piece the player laid
            AssertLost(fall, new GridPos(2, 2), C2, C1, new GridPos(2, 2));
            Assert.AreEqual(Floor, ArtWorldBounds().min.y, 0.002f);
            Assert.Greater(ArtWorldBounds().min.x, 2.4f);
        }

        [Test]
        public void TheFailure_HappensOnce_AndNothingMovesOrStepsAfterwards()
        {
            Wire();
            Put(PlanTool.Straight, C1, Side.West, Side.East);
            int results = 0;
            bool shown = false;
            _run.Changed += () =>
            {
                if (_run.ResultVisible && !shown) results++;
                shown = _run.ResultVisible;
            };
            RunUntilResult();
            int ticks = _run.Session.Ticks;
            Vector3 lay = _art.position;
            int presented = 0, changed = 0;
            _run.Presented += () => presented++;
            _run.Changed += () => changed++;
            Advance(5f);
            Assert.AreEqual(1, results);
            Assert.AreEqual(0, changed);
            Assert.AreEqual(0, presented);
            Assert.AreEqual(lay, _art.position);
            Assert.IsFalse(_run.Session.Step().Accepted);
            Assert.AreEqual(ticks, _run.Session.Ticks);
            Assert.IsFalse(_run.CanPause);
            Assert.IsTrue(_belt.IsPaused);
        }

        [Test]
        public void TryAgain_KeepsEveryPieceAndTheInventory_AndStartsWithTheLampsReset()
        {
            Wire();
            PlanHud hud = Hud();
            Put(PlanTool.Straight, C1, Side.West, Side.East);
            Put(PlanTool.Corner, C2, Side.West, Side.South);
            RunUntilResult();
            Press(hud, "ResultPanel/RunAgainButton");
            Assert.AreEqual(RunState.Running, _run.Session.State);
            Assert.IsFalse(_run.ParcelLost);
            Assert.AreEqual("GRR", Lamps(), "reset: the parcel is in the source mouth again and no lamp is carried over");
            Assert.AreEqual(0.63f, _art.position.x, 1e-3f);
            Assert.AreEqual(2, _session.Plan.PlacedCount);
            Assert.AreEqual(Side.South, _session.Plan.GetPiece(C2).Exit);
            AssertInventory(1, 1);
        }

        [Test]
        public void AfterEditRoute_UndoReversesTheLastPlacement()
        {
            Wire();
            PlanHud hud = Hud();
            Put(PlanTool.Straight, C1, Side.West, Side.East);
            Put(PlanTool.Corner, C2, Side.West, Side.North);
            RunUntilResult();
            Press(hud, "ResultPanel/EditRouteButton");
            Assert.AreEqual(PlayMode.Plan, _run.Mode);
            Assert.IsNull(_session.SelectedPiece);
            AssertInventory(1, 1);
            Press(hud, "Tray/PlanRow/UndoButton");
            Assert.IsNull(_session.Plan.GetPiece(C2));
            Assert.IsNotNull(_session.Plan.GetPiece(C1));
            AssertInventory(1, 2);
        }

        [Test]
        public void AfterEditRoute_AnyPieceCanBeSelected_RotatedOrRemoved()
        {
            Wire();
            PlanHud hud = Hud();
            Put(PlanTool.Straight, C1, Side.West, Side.East);
            Put(PlanTool.Corner, C2, Side.West, Side.South);
            RunUntilResult();
            Press(hud, "ResultPanel/EditRouteButton");

            Assert.AreEqual(TapOutcome.Selected, _session.Tap(C2));
            Side exit = _session.Plan.GetPiece(C2).Exit;
            _session.Rotate();
            Assert.AreNotEqual(exit, _session.Plan.GetPiece(C2).Exit);
            AssertInventory(1, 1);

            Assert.AreEqual(TapOutcome.Selected, _session.Tap(C1));
            _session.Undo();
            Assert.IsNull(_session.Plan.GetPiece(C1), "the selected piece, not the last one");
            Assert.IsNotNull(_session.Plan.GetPiece(C2));
            AssertInventory(2, 1);
        }

        [Test]
        public void PauseOnAStraight_HoldsTheParcel_AndResumeCarriesOn()
        {
            Wire();
            CornerPlacementTests.Solve(_session);
            _run.StartRun();
            Advance(0.9f);
            Assert.AreEqual(0f, Quaternion.Angle(Quaternion.identity, _parcel.rotation), 0.01f, "on the straight run");
            _run.TogglePause();
            Vector3 held = _parcel.position;
            int ticks = _run.Session.Ticks;
            Assert.IsTrue(_belt.IsPaused);
            Advance(3f);
            Assert.AreEqual(held, _parcel.position);
            Assert.AreEqual(ticks, _run.Session.Ticks);
            _run.TogglePause();
            _run.Advance(0.01f);
            Assert.Greater(_parcel.position.x, held.x);
            Assert.Less(Vector3.Distance(held, _parcel.position), 0.05f);
        }

        [Test]
        public void ALevelWithNoParcelAtItsSource_IsNotRun_AndSaysWhy()
        {
            Wire();
            var broken = new LevelDefinition("Broken", "Broken", "", Level02_FirstTurn.ParcelId, Level02_FirstTurn.DestinationId,
                Level02_FirstTurn.CreateSetup,
                layout => new BoardState(layout, new[] { new ParcelState(Level02_FirstTurn.ParcelId, Level02_FirstTurn.DestinationId, C1) }),
                true);
            var other = _board.gameObject.AddComponent<RunController>();
            other.Init(_session, _view, _board.GetComponent<PlanInputController>(), _board, null,
                new[] { Level02_FirstTurn.ParcelId }, null, broken);
            other.StartRun();
            Assert.AreEqual(PlayMode.Plan, other.Mode);
            Assert.IsNull(other.Session);
            Assert.AreEqual(RunController.NoParcelAtSource, _session.Message);
        }
    }
}
