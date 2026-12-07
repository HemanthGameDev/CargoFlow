using System.Collections.Generic;
using System.Reflection;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using CargoFlow.Visuals;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using PlayMode = CargoFlow.Gameplay.PlayMode;

namespace CargoFlow.Tests
{
    /// <summary>
    /// The saved development scene with its installed source machine: the parcel stands still until Run, and the three
    /// machine lamps follow where the one parcel is drawn.
    /// </summary>
    public class SourcePlanAndLampTests
    {
        private const string DevScene = "Assets/_Game/CargoFlow/Scenes/Dev/CargoFlowPrototype_LifecycleTest.unity";
        private const string SourceFbx = "Assets/_Game/CargoFlow/Art/PARCEL SOURCE MACHINE/PARCEL SOURCE MACHINE.fbx";
        private const float Staged = 0.63f;
        private const float CellEdge = 0.5f; // the source cell is the loading region

        private Scene _scene;
        private Transform _board, _machine, _parcel, _art;
        private Renderer _sourceBulb, _scannerBulb, _receiverBulb;
        private SourceEmergence _emergence;
        private MachineIndicators _lamps;
        private CF_BeltScrollDriver _belt;
        private PlanSession _session;
        private RunController _run;

        [SetUp]
        public void SetUp()
        {
            _scene = EditorSceneManager.OpenPreviewScene(DevScene);
            var roots = new Dictionary<string, Transform>();
            foreach (GameObject root in _scene.GetRootGameObjects())
                if (root.activeSelf) roots[root.name] = root.transform;
            _board = roots["CargoFlowPrototype"];
            _machine = roots["PARCEL SOURCE MACHINE"];
            _parcel = _board.Find("Level/Parcel_PARCEL_001");
            _art = _parcel.Find("PF_CF_Parcel");
            _emergence = _parcel.GetComponent<SourceEmergence>();
            _lamps = _board.GetComponent<MachineIndicators>();
            _sourceBulb = Bulb(_machine, "CF_Source_StatusBeacon_Bulb");
            _scannerBulb = Bulb(roots["PF_CF_ParcelScanner_v002"], "Scanner_TopBeacon");
            _receiverBulb = Bulb(roots["CF_DestinationReceiver_v001"], "CF_Dest_StatusBeacon_Bulb");
        }

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.ClosePreviewScene(_scene);
        }

        private static Renderer Bulb(Transform machine, string name)
        {
            foreach (Renderer renderer in machine.GetComponentsInChildren<Renderer>())
                if (renderer.name == name) return renderer;
            Assert.Fail(machine.name + " has no " + name);
            return null;
        }

        private void Wire(int belts)
        {
            _session = new PlanSession(Level01PlanFactory.CreatePlan());
            var view = _board.gameObject.AddComponent<PlanBoardView>();
            view.Init(_session, _board, null, null, null);
            _session.SelectTool(PlanTool.Straight);
            for (int x = 1; x <= belts; x++) _session.Tap(new GridPos(x, 2));
            var input = _board.gameObject.AddComponent<PlanInputController>();
            // a driver of its own with no material, so that the test writes nothing into the shared belt material
            var driver = new GameObject("TestBeltDriver");
            SceneManager.MoveGameObjectToScene(driver, _scene);
            _belt = driver.AddComponent<CF_BeltScrollDriver>();
            _run = _board.gameObject.AddComponent<RunController>();
            _run.Init(_session, view, input, _board, null, new[] { Level01PlanFactory.ParcelId }, _belt);
            _emergence.Init(_run);
            _lamps.Init(_run);
        }

        private void Advance(float seconds)
        {
            for (float t = 0f; t < seconds - 0.001f; t += 0.01f) _run.Advance(0.01f);
        }

        private float ArtRear()
        {
            float rear = float.PositiveInfinity;
            foreach (Renderer renderer in _art.GetComponentsInChildren<Renderer>()) rear = Mathf.Min(rear, renderer.bounds.min.x);
            return rear;
        }

        private static bool Green(Renderer bulb)
        {
            var block = new MaterialPropertyBlock();
            bulb.GetPropertyBlock(block);
            Color colour = block.GetColor("_BaseColor"), glow = block.GetColor("_EmissionColor");
            Assert.AreNotEqual(colour.g > colour.r, colour.r > colour.g, bulb.name + " shows neither lamp colour");
            Assert.AreEqual(colour.g > colour.r, glow.g > glow.r, bulb.name + " glow disagrees with its colour");
            return colour.g > colour.r;
        }

        private string Lamps()
        {
            string shown = (Green(_sourceBulb) ? "G" : "R") + (Green(_scannerBulb) ? "G" : "R") + (Green(_receiverBulb) ? "G" : "R");
            Assert.AreEqual(shown, (_lamps.SourceActive ? "G" : "R") + (_lamps.ScannerActive ? "G" : "R") + (_lamps.ReceiverActive ? "G" : "R"));
            return shown;
        }

        private void AssertStagedAtSource(string lamps = "GRR")
        {
            Assert.AreEqual(new Vector3(0f, 0f, 2f), _parcel.position);
            Assert.AreEqual(Quaternion.identity, _parcel.rotation);
            Assert.AreEqual(Staged, _art.position.x, 1e-4f);
            Assert.AreEqual(2f, _art.position.z, 1e-4f);
            Assert.AreEqual(0f, _art.position.y, 1e-4f);
            Assert.AreEqual(Quaternion.identity, _art.rotation);
            Assert.AreEqual(lamps, Lamps());
        }

        [Test]
        public void SavedScene_PointsAtTheInstalledMachineAndItsOwnBulb()
        {
            Assert.AreEqual(SourceFbx, PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(_machine.gameObject));
            var saved = new SerializedObject(_lamps);
            Assert.AreSame(_machine, saved.FindProperty("sourceMachine").objectReferenceValue);
            Assert.AreSame(_sourceBulb, saved.FindProperty("sourceBulb").objectReferenceValue);
            BoardCameraFraming framing = null;
            foreach (GameObject root in _scene.GetRootGameObjects())
                if (framing == null) framing = root.GetComponentInChildren<BoardCameraFraming>();
            CollectionAssert.Contains(framing.MustSee, _machine);
            foreach (Transform seen in framing.MustSee) Assert.IsTrue(seen != null, "an empty Must See entry");
        }

        [Test]
        public void Plan_ParcelAndBeltsStandStill_ForFiveSeconds_LampsGreenRedRed()
        {
            Wire(3);
            AssertStagedAtSource();
            Vector3 position = _art.position;
            for (int i = 0; i < 100; i++)
            {
                _run.Advance(0.05f);
                Assert.AreEqual(position, _art.position);
                AssertStagedAtSource();
                Assert.IsTrue(_belt.IsStopped);
                Assert.AreEqual(0f, _belt.CurrentPhase);
            }
            Assert.IsFalse(_run.enabled);
            // nothing in the staging runs on a clock of its own
            foreach (string clock in new[] { "Update", "LateUpdate", "FixedUpdate", "Start" })
                Assert.IsNull(typeof(SourceEmergence).GetMethod(clock,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic), clock);
        }

        [Test]
        public void Run_SetsOffAtOnce_AndLampsFollowTheParcel()
        {
            Wire(3);
            _run.StartRun();
            Assert.IsTrue(_belt.IsRunning);
            AssertStagedAtSource(); // no jump on the Run tap itself
            _run.Advance(0.065f);   // a tenth of a tick: the parcel is under way together with the belt
            Assert.Greater(_art.position.x, Staged + 0.01f);
            Assert.Greater(_parcel.position.x, 0.05f);

            string scanner = "R";
            float drawn = _art.position.x;
            bool sourceWentRed = false;
            for (int i = 0; i < 400 && !_run.ResultVisible; i++)
            {
                _run.Advance(0.01f);
                Assert.GreaterOrEqual(_art.position.x, drawn - 1e-5f);
                Assert.Less(_art.position.x - drawn, 0.05f, "jump");
                drawn = _art.position.x;

                string lamps = Lamps();
                bool inside = ArtRear() < CellEdge - 0.001f;
                Assert.AreEqual(inside, lamps[0] == 'G', "source lamp with the parcel's rear at " + ArtRear());
                sourceWentRed |= lamps[0] == 'R';
                if (scanner[scanner.Length - 1] != lamps[1]) scanner += lamps[1];
                if (!_run.ResultVisible) Assert.AreEqual('R', lamps[2], "receiver before the parcel has arrived");
            }
            Assert.IsTrue(sourceWentRed);
            Assert.AreEqual("RGR", scanner);
            Assert.AreEqual(RunState.Won, _run.Session.State);
            Assert.AreEqual(4, _run.Session.CurrentState.Tick);
            Assert.AreEqual("RRG", Lamps());
            Assert.AreEqual(_parcel.position.x, _art.position.x, 1e-4f);
        }

        [Test]
        public void RunWithNoRoute_LeavesTheParcelWhereItStood()
        {
            Wire(0);
            _run.StartRun();
            Advance(2f);
            Assert.AreEqual(PlayMode.Run, _run.Mode);
            Assert.AreEqual(RunState.Failed, _run.Session.State);
            AssertStagedAtSource();
            Assert.IsTrue(_belt.IsPaused);
            Assert.AreEqual(0f, _belt.CurrentPhase);
        }

        [TestCase(0.1f, "GRR")]  // rear still in the source
        [TestCase(1.3f, "RGR")]  // in the scanner
        public void Pause_HoldsParcelBeltAndLamps(float after, string lamps)
        {
            Wire(3);
            _run.StartRun();
            Advance(after);
            _run.TogglePause();
            Assert.IsTrue(_belt.IsPaused);
            Vector3 root = _parcel.position, art = _art.position;
            Assert.AreEqual(lamps, Lamps());
            Advance(5f);
            Assert.AreEqual(root, _parcel.position);
            Assert.AreEqual(art, _art.position);
            Assert.AreEqual(lamps, Lamps());
            _run.TogglePause();
            Assert.IsTrue(_belt.IsRunning);
            Advance(0.2f);
            Assert.Greater(_art.position.x, art.x);
        }

        [TestCase(0.2f)]
        [TestCase(1.3f)]
        [TestCase(4f)]   // after delivery
        public void StopAndRunAgain_RestoreTheStart(float after)
        {
            Wire(3);
            _run.StartRun();
            Advance(after);
            _run.StopToPlan();
            AssertStagedAtSource();
            Assert.IsTrue(_belt.IsStopped);
            Assert.AreEqual(0f, _belt.CurrentPhase);
            Advance(2f);
            AssertStagedAtSource();

            _run.StartRun();
            Advance(after);
            _run.RunAgain();
            AssertStagedAtSource();
            Assert.IsTrue(_belt.IsRunning);
            Advance(4f);
            Assert.AreEqual(RunState.Won, _run.Session.State);
            Assert.AreEqual("RRG", Lamps());
        }

        [Test]
        public void OnlyTheThreeBulbsAreRecoloured()
        {
            Wire(3);
            _run.StartRun();
            Advance(1.3f);
            var recoloured = new List<Renderer>();
            var block = new MaterialPropertyBlock();
            foreach (GameObject root in _scene.GetRootGameObjects())
                foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
                {
                    renderer.GetPropertyBlock(block);
                    if (block.HasColor("_EmissionColor")) recoloured.Add(renderer);
                }
            CollectionAssert.AreEquivalent(new[] { _sourceBulb, _scannerBulb, _receiverBulb }, recoloured);
        }
    }
}
