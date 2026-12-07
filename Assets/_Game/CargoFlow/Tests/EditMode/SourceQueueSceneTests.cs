using System.Collections.Generic;
using System.Linq;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using CargoFlow.Visuals;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using PlayMode = CargoFlow.Gameplay.PlayMode;

namespace CargoFlow.Tests
{
    /// <summary>
    /// The source queue on the real scene: the saved technical test scene (Scenes/Dev/CargoFlowMergerTest) opened as a preview
    /// scene with the QueueABA and QueueABASingleDepot cases. The scene file is not changed: the two extra parcels are made
    /// at run time from the one the scene has.
    /// </summary>
    public class SourceQueueSceneTests
    {
        private const string ScenePath = "Assets/_Game/CargoFlow/Scenes/Dev/CargoFlowMergerTest.unity";
        private const float Frame = 0.008f;
        private const string First = "PARCEL_001", Second = "PARCEL_004", Third = "PARCEL_003"; // sequence 1, 2, 3

        private Scene _scene;
        private Transform _board;
        private PlanSession _session;
        private PlanBoardView _view;
        private RunController _run;
        private MachineIndicators _lamps;
        private LevelDefinition _level;

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid()) EditorSceneManager.ClosePreviewScene(_scene);
            _scene = default(Scene);
        }

        private void Build(MergerBenchCase which)
        {
            _scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            _board = _scene.GetRootGameObjects().Single(r => r.activeSelf && r.name == "CargoFlowPrototype").transform;
            var bench = _board.GetComponent<MergerTestBench>();
            bench.Case = which;
            bench.Arrange();
            _level = bench.Definition();
            _session = new PlanSession(_level.CreatePlan());
            _view = _board.gameObject.AddComponent<PlanBoardView>();
            _view.Init(_session, _board, null, null, null, _board.GetComponent<ConveyorVisualSet>(),
                _board.GetComponent<BoardPresentationStyle>());
            var input = _board.gameObject.AddComponent<PlanInputController>();
            var driver = new GameObject("TestBeltDriver"); // no material: nothing is written into the shared one
            SceneManager.MoveGameObjectToScene(driver, _scene);
            _run = _board.gameObject.AddComponent<RunController>();
            _run.Init(_session, _view, input, _board, null, _level.ParcelIds, driver.AddComponent<CF_BeltScrollDriver>(), _level);
            foreach (SourceEmergence emergence in _board.GetComponentsInChildren<SourceEmergence>()) emergence.Init(_run);
            _lamps = _board.GetComponent<MachineIndicators>();
            _lamps.Init(_run);
            Assert.AreEqual(TapOutcome.Placed, CornerPlacementTests.Place(_session, PlanTool.Straight, MergerTestBench.WestFeedCell, Side.West, Side.East));
            Assert.AreEqual(TapOutcome.Placed, CornerPlacementTests.Place(_session, PlanTool.Merger, MergerTestBench.MergerCell, Side.North, Side.South));
        }

        private Transform Parcel(string id) { return _board.Find("Level/Parcel_" + id); }

        private static Renderer[] Art(Transform parcel) { return parcel.GetComponentsInChildren<Renderer>(true); }

        private bool Visible(string id) { return Art(Parcel(id)).Any(r => r.enabled && r.gameObject.activeInHierarchy); }

        private bool Hidden(string id) { return Art(Parcel(id)).All(r => !r.enabled || !r.gameObject.activeInHierarchy); }

        private void Until(System.Func<bool> done, string what, int max = 6000)
        {
            for (int i = 0; i < max && !done(); i++) _run.Advance(Frame);
            Assert.IsTrue(done(), "never: " + what + " (tick " + _run.Session.Ticks + ", " + _run.Session.State + ")");
        }

        private static Vector2 Flat(Transform t) { return new Vector2(t.position.x, t.position.z); }

        private static readonly Vector2 SourceCell = new Vector2(0f, 2f);

        // ---------- Plan Mode ----------

        [Test]
        public void InPlan_TheFirstParcelIsShown_TheQueuedAreHidden_EachWithItsOwnTag()
        {
            Build(MergerBenchCase.QueueABASingleDepot);
            Assert.IsTrue(Visible(First));
            Assert.IsTrue(Hidden(Second), "queued");
            Assert.IsTrue(Hidden(Third), "queued");
            Assert.AreEqual("A", Parcel(First).GetComponentInChildren<PackageTag>(true).TypeId);
            Assert.AreEqual("B", Parcel(Second).GetComponentInChildren<PackageTag>(true).TypeId);
            Assert.AreEqual("A", Parcel(Third).GetComponentInChildren<PackageTag>(true).TypeId);
            foreach (string id in new[] { First, Second, Third })
                Assert.AreEqual(1, _board.Find("Level").Cast<Transform>().Count(c => c.name == "Parcel_" + id), "one object for " + id);
            Assert.AreEqual(SourceCell, Flat(Parcel(Second)), "the hidden ones wait at the source");
        }

        [Test]
        public void TheCopiesAreTheApprovedParcel_NotANewOne()
        {
            Build(MergerBenchCase.QueueABASingleDepot);
            Transform original = Parcel(First), copy = Parcel(Second);
            Assert.AreEqual(original.parent, copy.parent);
            Assert.AreEqual(Art(original).Length, Art(copy).Length, "the same renderers");
            Assert.AreEqual(Art(original).Select(r => r.sharedMaterial).ToArray(), Art(copy).Select(r => r.sharedMaterial).ToArray(),
                "the shared materials, not copies of them");
            Assert.AreEqual(original.Find("PF_CF_Parcel").localScale, copy.Find("PF_CF_Parcel").localScale);
        }

        [Test]
        public void ALegacyLevel_HasNoCopies()
        {
            _scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            _board = _scene.GetRootGameObjects().Single(r => r.activeSelf && r.name == "CargoFlowPrototype").transform;
            int before = _board.Find("Level").childCount;
            var bench = _board.GetComponent<MergerTestBench>();
            bench.Case = MergerBenchCase.WestOnly;
            bench.Arrange();
            LevelDefinition level = bench.Definition();
            _session = new PlanSession(level.CreatePlan());
            _view = _board.gameObject.AddComponent<PlanBoardView>();
            _view.Init(_session, _board, null, null, null, _board.GetComponent<ConveyorVisualSet>(), _board.GetComponent<BoardPresentationStyle>());
            _run = _board.gameObject.AddComponent<RunController>();
            _run.Init(_session, _view, _board.gameObject.AddComponent<PlanInputController>(), _board, null, level.ParcelIds, null, level);
            Assert.AreEqual(before, _board.Find("Level").childCount, "no object was added for a level without a manifest");
        }

        // ---------- Run ----------

        [Test]
        public void TheReleasedParcelIsShownOnTheSource_WhenItsTickBegins_AndTheNextStaysHidden()
        {
            Build(MergerBenchCase.QueueABASingleDepot);
            _run.StartRun();
            Assert.IsTrue(Hidden(Second), "tick 1: the source is occupied");
            Until(() => _run.Session.Ticks >= 2, "tick 2");
            Assert.IsTrue(Visible(Second), "released at the start of tick 2");
            Assert.AreEqual(SourceCell, Flat(Parcel(Second)), "on the source's cell");
            Assert.IsTrue(Hidden(Third), "one at a time");
            Assert.AreEqual("B", Parcel(Second).GetComponentInChildren<PackageTag>().TypeId);
            Assert.Greater(Parcel(First).position.x, 0.4f, "the first has moved on");
        }

        [Test]
        public void ParcelsAppearInTheManifestOrder_AndAllThreeAreDelivered_WithTheirOwnIdentity()
        {
            Build(MergerBenchCase.QueueABASingleDepot);
            _run.StartRun();
            var appeared = new List<string>();
            for (int i = 0; i < 8000 && !_run.ResultVisible; i++)
            {
                _run.Advance(Frame);
                foreach (string id in new[] { First, Second, Third })
                    if (Visible(id) && !appeared.Contains(id)) appeared.Add(id);
            }
            Assert.AreEqual(new[] { First, Second, Third }, appeared.ToArray(), "A, B, A");
            Assert.AreEqual(RunState.Won, _run.Session.State);
            Assert.IsTrue(_run.ResultVisible);
            Assert.IsTrue(_run.Session.CurrentState.Parcels.All(p => p.Delivered));
            // the last parcel rests where the receiver puts it
            Transform rest = _board.Find("Level").Cast<Transform>().First(c => c.name.StartsWith("Dock_DEPOT_A")).Find("ParcelRest");
            Assert.Less(Vector2.Distance(Flat(Parcel(Third)), new Vector2(rest.position.x, rest.position.z)), 0.02f);
            Assert.AreEqual("A", Parcel(Third).GetComponentInChildren<PackageTag>().TypeId);
        }

        [Test]
        public void TheSecondParcelIsRefusedAtTheDepotItWasNotAssignedTo_WithTheRightMessage()
        {
            Build(MergerBenchCase.QueueABA);
            _run.StartRun();
            Until(() => _run.ResultVisible, "the result");
            Assert.AreEqual(RunState.Failed, _run.Session.State);
            Assert.AreEqual(OutcomeKind.WrongDock, _run.Session.LastResult.Outcome);
            Assert.AreEqual("PARCEL_004", _run.Session.LastResult.ParcelId);
            string title, body;
            Assert.IsTrue(PlanHud.DockRefusal(_run.Session, out title, out body));
            Assert.AreEqual(PlanHud.WrongDestinationTitle, title);
            Assert.AreEqual("This parcel was assigned to another depot.", body);
            Assert.IsTrue(_run.Session.CurrentState.Parcels.Single(p => p.Id == First).Delivered);
        }

        // ---------- Source bulb ----------

        [Test]
        public void TheSourceBulb_IsGreenWhileAParcelIsLoadedOrQueued_AndRedWhenTheLastHasLeft()
        {
            Build(MergerBenchCase.QueueABASingleDepot);
            Assert.IsTrue(_lamps.SourceActive, "plan: the first parcel is loaded");
            _run.StartRun();
            var seenRed = false;
            for (int i = 0; i < 8000 && !_run.ResultVisible; i++)
            {
                _run.Advance(Frame);
                BoardState s = _run.Session.CurrentState;
                bool onSource = s.Parcels.Any(p => !p.Delivered && p.Position == MergerTestBench.WestSource(MergerBenchCase.QueueABASingleDepot).Position);
                if (onSource) Assert.IsTrue(_lamps.SourceActive, "a parcel is on or queued at the source, tick " + s.Tick);
                if (!_lamps.SourceActive)
                {
                    seenRed = true;
                    Assert.IsFalse(s.HasQueued(), "red only once nothing is queued");
                    Assert.IsFalse(s.Parcels.Any(p => p.Status == ParcelStatus.OnBoard && p.Position == MergerTestBench.WestSource(MergerBenchCase.QueueABASingleDepot).Position));
                }
                else if (seenRed) Assert.Fail("the bulb came on again after the last parcel left");
            }
            Assert.IsTrue(seenRed, "it went red after the last parcel");
            Assert.IsFalse(_lamps.SourceActive, "and stays red at the end");
            _run.StopToPlan();
            Assert.IsTrue(_lamps.SourceActive, "Stop: the first parcel is loaded again");
        }

        [Test]
        public void TheSourceBulb_StaysGreenWhileTheFirstLeavesAndTheSecondIsWaiting()
        {
            Build(MergerBenchCase.QueueABASingleDepot);
            _run.StartRun();
            // the first parcel has left the source cell entirely while the second is still only queued (before tick 2 begins)
            for (int i = 0; i < 400 && _run.Session.Ticks < 1; i++) _run.Advance(Frame);
            Until(() => _run.Session.Ticks >= 2 || Parcel(First).position.x > 0.9f, "the first has left");
            Assert.IsTrue(_lamps.SourceActive);
        }

        [Test]
        public void Pause_KeepsEveryParcelAndTheBulbStill_AndResumeContinues()
        {
            Build(MergerBenchCase.QueueABASingleDepot);
            _run.StartRun();
            Until(() => _run.Session.Ticks >= 3, "tick 3");
            _run.TogglePause();
            Assert.AreEqual(RunState.Paused, _run.Session.State);
            ulong hash = StateHasher.Hash(_run.Session.CurrentState);
            Vector3[] where = new[] { First, Second, Third }.Select(id => Parcel(id).position).ToArray();
            bool lamp = _lamps.SourceActive;
            bool[] shown = new[] { First, Second, Third }.Select(Visible).ToArray();
            for (int i = 0; i < 300; i++) _run.Advance(Frame);
            Assert.AreEqual(hash, StateHasher.Hash(_run.Session.CurrentState));
            Assert.AreEqual(where, new[] { First, Second, Third }.Select(id => Parcel(id).position).ToArray(), "nothing moved");
            Assert.AreEqual(shown, new[] { First, Second, Third }.Select(Visible).ToArray());
            Assert.AreEqual(lamp, _lamps.SourceActive);
            _run.TogglePause();
            Until(() => _run.ResultVisible, "the end");
            Assert.AreEqual(RunState.Won, _run.Session.State);
        }

        // ---------- Stop, Try Again, Run Again ----------

        [Test]
        public void StopToPlan_RestoresTheQueue_TheFirstParcelAtTheSource_AndHidesTheRest()
        {
            Build(MergerBenchCase.QueueABASingleDepot);
            _run.StartRun();
            Until(() => _run.Session.Ticks >= 5, "tick 5");
            Assert.IsTrue(Visible(Third), "released by now");
            _run.StopToPlan();
            Assert.AreEqual(PlayMode.Plan, _run.Mode);
            Assert.IsTrue(Visible(First));
            Assert.AreEqual(SourceCell, Flat(Parcel(First)));
            Assert.IsTrue(Hidden(Second));
            Assert.IsTrue(Hidden(Third));
            Assert.AreEqual(2, _run.Session.CurrentState.Parcels.Count(p => p.Queued));
            Assert.AreSame(_run.Session.InitialState, _run.Session.CurrentState);
            Assert.AreEqual("B", Parcel(Second).GetComponentInChildren<PackageTag>(true).TypeId, "identities restored");
            Assert.IsTrue(_lamps.SourceActive);
        }

        [Test]
        public void TryAgain_KeepsTheLayoutAndInventory_ResetsTheQueue_AndMakesNoNewParcelObjects()
        {
            Build(MergerBenchCase.QueueABA);
            int pieces = _session.Plan.PlacedCount;
            int straights = _session.Plan.GetRemaining(PieceKind.Straight), mergers = _session.Plan.GetRemaining(PieceKind.Merger);
            PlacedPiece merger = _session.Plan.GetPiece(MergerTestBench.MergerCell);
            int objects = _board.Find("Level").childCount;
            _run.StartRun();
            Until(() => _run.ResultVisible, "the refusal");
            Assert.AreEqual(RunState.Failed, _run.Session.State);
            int refusedAt = _run.Session.Ticks;
            _run.RunAgain();
            Assert.AreEqual(PlayMode.Run, _run.Mode);
            Assert.AreEqual(RunState.Running, _run.Session.State);
            Assert.AreEqual(1, _run.Session.Ticks);
            Assert.AreEqual(pieces, _session.Plan.PlacedCount);
            Assert.AreEqual(straights, _session.Plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(mergers, _session.Plan.GetRemaining(PieceKind.Merger));
            Assert.AreEqual(merger.Entry, _session.Plan.GetPiece(MergerTestBench.MergerCell).Entry);
            Assert.AreEqual(merger.Exit, _session.Plan.GetPiece(MergerTestBench.MergerCell).Exit);
            Assert.AreEqual(objects, _board.Find("Level").childCount, "no parcel object was added");
            Assert.AreEqual(2, _run.Session.CurrentState.Parcels.Count(p => p.Queued));
            Assert.IsTrue(Hidden(Second));
            Assert.IsTrue(Hidden(Third));
            Assert.IsTrue(Visible(First));
            // and the same run again: the second parcel is released on the same tick and refused on the same tick
            Until(() => _run.ResultVisible, "the refusal again");
            Assert.AreEqual("PARCEL_004", _run.Session.LastResult.ParcelId);
            Assert.AreEqual(refusedAt, _run.Session.Ticks, "the same tick as the first time");
            Assert.AreEqual(6, refusedAt, "released on tick 2, sets off on 3, reaches the receiver on 6 and is refused on 7");
        }
    }
}
