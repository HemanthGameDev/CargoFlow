using System.Collections.Generic;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CargoFlow.Tests
{
    /// <summary>
    /// Level 01 with the real parcel prefab and machine models placed as in the development scene, in an isolated preview
    /// scene. Checks both the reported states and the colours actually set on the bulb renderers.
    /// </summary>
    public sealed class MachineIndicatorTests
    {
        private const float Tick = RunController.TickSeconds;
        private const string Art = "Assets/_Game/CargoFlow/Art/";
        private const string Prefabs = "Assets/_Game/CargoFlow/Prefabs/";
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int Emission = Shader.PropertyToID("_EmissionColor");

        private Scene _scene;
        private RunController _run;
        private PlanSession _session;
        private MachineIndicators _lamps;
        private Transform _parcel;
        private Renderer _sourceBulb, _scannerBulb, _receiverBulb;
        private Material[] _authored;

        [SetUp]
        public void SetUp()
        {
            _scene = EditorSceneManager.NewPreviewScene();
            var root = new GameObject("Root").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, _scene);
            Transform level = Child("Level", root);
            _parcel = Child("Parcel_" + Level01PlanFactory.ParcelId, level);
            _parcel.position = new Vector3(0f, 0f, 2f);
            Place("Assets/_Game/CargoFlow/Prefabs/PF_CF_Parcel.prefab", _parcel, _parcel.position);
            Transform dock = Child("Dock_" + Level01PlanFactory.DestinationId, level);
            Child("ParcelRest", dock).position = new Vector3(3.945f, 0f, 2f);

            Transform source = Place(Art + "PARCEL SOURCE MACHINE/PARCEL SOURCE MACHINE.fbx", root, new Vector3(0f, 0f, 2f));
            Transform scanner = Place(Prefabs + "PF_CF_ParcelScanner_v002.prefab", root, new Vector3(2f, 0.048f, 2f));
            Transform receiver = Place(Art + "DestinationReceiver/CF_DestinationReceiver_v001.fbx", root, new Vector3(3.99f, 0f, 2.02f));
            _sourceBulb = Find(source, "CF_Source_StatusBeacon_Bulb");
            _scannerBulb = Find(scanner, "Scanner_TopBeacon");
            _receiverBulb = Find(receiver, "CF_Dest_StatusBeacon_Bulb");
            _authored = new[] { _sourceBulb.sharedMaterial, _scannerBulb.sharedMaterial, _receiverBulb.sharedMaterial };

            _session = new PlanSession(Level01PlanFactory.CreatePlan());
            var view = root.gameObject.AddComponent<PlanBoardView>();
            view.Init(_session, root, null, null, null);
            _session.SelectTool(PlanTool.Straight);
            for (int x = 1; x <= 3; x++) _session.Tap(new GridPos(x, 2));
            var input = root.gameObject.AddComponent<PlanInputController>();
            _run = root.gameObject.AddComponent<RunController>();
            _run.Init(_session, view, input, root, null, new[] { Level01PlanFactory.ParcelId });

            _lamps = root.gameObject.AddComponent<MachineIndicators>();
            var settings = new SerializedObject(_lamps);
            settings.FindProperty("sourceMachine").objectReferenceValue = source;
            settings.FindProperty("scanner").objectReferenceValue = scanner;
            settings.FindProperty("receiver").objectReferenceValue = receiver;
            settings.ApplyModifiedPropertiesWithoutUndo();
            _lamps.Init(_run);
        }

        [TearDown]
        public void TearDown() { EditorSceneManager.ClosePreviewScene(_scene); }

        private static Transform Child(string name, Transform parent)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private Transform Place(string path, Transform parent, Vector3 position)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(asset, Is.Not.Null, path);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, _scene);
            instance.transform.SetParent(parent, false);
            instance.transform.position = position;
            return instance.transform;
        }

        private static Renderer Find(Transform root, string name)
        {
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                if (r.name == name) return r;
            Assert.Fail("No renderer " + name);
            return null;
        }

        // "R" or "G" as actually set on the renderer, checked against the reported state.
        private static string Shown(Renderer bulb, bool reported)
        {
            var block = new MaterialPropertyBlock();
            bulb.GetPropertyBlock(block);
            Color colour = block.GetColor(BaseColor);
            Color glow = block.GetColor(Emission);
            bool green = colour.g > colour.r;
            Assert.That(green, Is.EqualTo(reported), bulb.name);
            Assert.That(glow.g > glow.r, Is.EqualTo(green), bulb.name + " glow");
            return green ? "G" : "R";
        }

        // source, scanner, receiver
        private string Lamps()
        {
            return Shown(_sourceBulb, _lamps.SourceActive) + Shown(_scannerBulb, _lamps.ScannerActive) +
                   Shown(_receiverBulb, _lamps.ReceiverActive);
        }

        // Advances in small steps to the given time since StartRun, tracking it in _time.
        private float _time;

        private void AdvanceTo(float seconds)
        {
            while (_time < seconds - 0.00001f)
            {
                float step = Mathf.Min(0.005f, seconds - _time);
                _run.Advance(step);
                _time += step;
            }
        }

        private void Run() { _run.StartRun(); _time = 0f; }

        [Test]
        public void PlanMode_ShowsAParcelWaitingInTheSource_AndPressingRunChangesNothing()
        {
            Assert.That(Lamps(), Is.EqualTo("GRR"));
            Run();
            Assert.That(_run.Session.Ticks, Is.EqualTo(1), "the first move is already accepted");
            Assert.That(Lamps(), Is.EqualTo("GRR"), "but the parcel has not visibly left");
        }

        [Test]
        public void Source_TurnsRed_WhenTheLastOfTheParcelLeavesItsCell()
        {
            Run();
            // rear face leaves the source cell when the centre passes x = 0.5 + 0.251
            while (_parcel.position.x < 0.74f) AdvanceTo(_time + 0.005f);
            Assert.That(_lamps.SourceActive, Is.True, "x=" + _parcel.position.x);
            while (_parcel.position.x < 0.76f) AdvanceTo(_time + 0.005f);
            Assert.That(Lamps(), Is.EqualTo("RRR"), "x=" + _parcel.position.x);
        }

        [Test]
        public void Scanner_IsGreenExactlyWhileTheParcelOverlapsIt()
        {
            Bounds volume = _lamps.ScanVolume;
            Assert.That(volume.min.x, Is.EqualTo(1.772f).Within(0.01f));
            Assert.That(volume.max.x, Is.EqualTo(2.228f).Within(0.01f));
            Run();
            int greens = 0, changes = 0;
            bool last = false;
            for (int i = 0; i < 700 && !_run.ResultVisible; i++)
            {
                AdvanceTo(_time + 0.005f);
                float x = _parcel.position.x;
                bool overlaps = x + 0.251f > volume.min.x + 0.002f && x - 0.251f < volume.max.x - 0.002f;
                bool clear = x + 0.251f < volume.min.x - 0.002f || x - 0.251f > volume.max.x + 0.002f;
                if (overlaps) Assert.That(_lamps.ScannerActive, Is.True, "x=" + x);
                if (clear) Assert.That(_lamps.ScannerActive, Is.False, "x=" + x);
                Shown(_scannerBulb, _lamps.ScannerActive);
                if (_lamps.ScannerActive) greens++;
                if (_lamps.ScannerActive != last) changes++;
                last = _lamps.ScannerActive;
            }
            Assert.That(changes, Is.EqualTo(2), "one entry and one exit");
            Assert.That(greens * 0.005f, Is.EqualTo(0.636f).Within(0.03f));
        }

        [Test]
        public void Scanner_StaysGreenThroughPause_AndResets()
        {
            Run();
            AdvanceTo(Tick * 2f); // centre of the scanner's cell
            Assert.That(Lamps(), Is.EqualTo("RGR"));
            _run.TogglePause();
            _run.Advance(10f);
            Assert.That(Lamps(), Is.EqualTo("RGR"));
            _run.TogglePause();
            _run.Advance(0.005f);
            Assert.That(Lamps(), Is.EqualTo("RGR"));
            _run.StopToPlan();
            Assert.That(Lamps(), Is.EqualTo("GRR"));
        }

        [Test]
        public void Receiver_TurnsGreenOnlyOnceTheDeliveredParcelHasArrived_AndClearsOnReset()
        {
            Run();
            AdvanceTo(Tick * 3f + 0.01f);
            Assert.That(_run.Session.CurrentState.Parcels[0].Delivered, Is.True, "delivered by the simulation");
            while (!_run.ResultVisible)
            {
                Assert.That(_lamps.ReceiverActive, Is.False, "still travelling at x=" + _parcel.position.x);
                AdvanceTo(_time + 0.005f);
            }
            Assert.That(_run.Session.State, Is.EqualTo(RunState.Won));
            Assert.That(Lamps(), Is.EqualTo("RRG"));

            _run.RunAgain();
            Assert.That(Lamps(), Is.EqualTo("GRR"));
            for (int i = 0; i < 20 && !_run.ResultVisible; i++) _run.Advance(Tick);
            Assert.That(Lamps(), Is.EqualTo("RRG"));
            _run.StopToPlan();
            Assert.That(Lamps(), Is.EqualTo("GRR"));
        }

        [Test]
        public void FailedRun_LeavesTheLampsMatchingWhereTheParcelStopped()
        {
            _session.Reset();
            Run();
            _run.Advance(Tick);
            Assert.That(_run.Session.State, Is.EqualTo(RunState.Failed));
            Assert.That(Lamps(), Is.EqualTo("GRR"), "never left the source");
        }

        [Test]
        public void OnlyTheBulbsAreRecoloured_WithoutTouchingOrCopyingMaterials()
        {
            Run();
            for (int i = 0; i < 20 && !_run.ResultVisible; i++) _run.Advance(Tick);
            Assert.That(new[] { _sourceBulb.sharedMaterial, _scannerBulb.sharedMaterial, _receiverBulb.sharedMaterial },
                Is.EqualTo(_authored));
            var recoloured = new List<string>();
            foreach (GameObject root in _scene.GetRootGameObjects())
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                    if (r.HasPropertyBlock()) recoloured.Add(r.name);
            Assert.That(recoloured, Is.EquivalentTo(new[]
                { "CF_Source_StatusBeacon_Bulb", "Scanner_TopBeacon", "CF_Dest_StatusBeacon_Bulb" }));
            foreach (GameObject root in _scene.GetRootGameObjects())
                Assert.That(root.GetComponentsInChildren<Light>(true), Is.Empty);
        }

        // The playable level holds one parcel; this checks the rule with two on one source, as the simulation allows.
        [Test]
        public void Source_StaysOccupied_WhileAnotherParcelIsStillWaitingInIt()
        {
            var source = new GridPos(0, 2);
            var layout = Level01Fixture.CreateLayout();
            var session = new RunSession(new BoardState(layout, new[]
            {
                new ParcelState("A", Level01Fixture.DestinationId, source),
                new ParcelState("B", Level01Fixture.DestinationId, source)
            }));
            session.Step();
            var shown = new List<ShownParcel>();
            foreach (ParcelState p in session.CurrentState.Parcels)
                shown.Add(new ShownParcel { Id = p.Id, Cell = p.Position, Delivered = p.Delivered });
            Assert.That(session.CurrentState.Parcels[0].Position, Is.EqualTo(new GridPos(1, 2)), "A left");
            Assert.That(MachineStatus.SourceHasParcel(shown, source), Is.True, "B still waits");
            shown.RemoveAt(1);
            Assert.That(MachineStatus.SourceHasParcel(shown, source), Is.False);
        }
    }
}
