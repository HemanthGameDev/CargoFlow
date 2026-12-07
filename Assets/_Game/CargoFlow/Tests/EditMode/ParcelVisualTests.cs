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
    public sealed class ParcelPrefabTests
    {
        private const string PrefabPath = "Assets/_Game/CargoFlow/Prefabs/PF_CF_Parcel.prefab";
        private const string ModelPath = "Assets/_Game/CargoFlow/Art/PARCEL/parcel_unity_ready.fbx";

        [Test]
        public void Prefab_UsesTheArtModel_WithoutColliders()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.That(prefab, Is.Not.Null);
            Assert.That(prefab.transform.childCount, Is.EqualTo(1));
            var model = PrefabUtility.GetCorrespondingObjectFromOriginalSource(prefab.transform.GetChild(0).gameObject);
            Assert.That(AssetDatabase.GetAssetPath(model), Is.EqualTo(ModelPath));
            Assert.That(prefab.GetComponentsInChildren<Collider>(true), Is.Empty);
            foreach (MeshRenderer renderer in prefab.GetComponentsInChildren<MeshRenderer>(true))
            {
                Assert.That(renderer.sharedMaterial, Is.Not.Null, renderer.name);
                Assert.That(AssetDatabase.GetAssetPath(renderer.sharedMaterial), Is.EqualTo(ModelPath), renderer.name);
            }
        }

        [Test]
        public void Prefab_PivotIsAtTheCentreOfItsBottom()
        {
            Scene scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var parcel = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
                Renderer[] renderers = parcel.GetComponentsInChildren<Renderer>();
                Bounds bounds = renderers[0].bounds;
                foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);

                Assert.That(bounds.min.y, Is.EqualTo(0f).Within(0.001f));
                Assert.That(bounds.center.x, Is.EqualTo(0f).Within(0.001f));
                Assert.That(bounds.center.z, Is.EqualTo(0f).Within(0.001f));
                Assert.That(bounds.size.x, Is.EqualTo(0.502f).Within(0.002f));
                Assert.That(bounds.size.y, Is.EqualTo(0.472f).Within(0.002f));
                Assert.That(bounds.size.z, Is.EqualTo(0.502f).Within(0.002f));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }

    /// <summary>Drives RunController tick by tick on Level 01 and checks only where the parcel object is drawn.</summary>
    public sealed class ParcelPresentationTests
    {
        private static readonly Quaternion Orientation = Quaternion.Euler(0f, 30f, 0f);

        private Scene _scene;
        private Transform _root;
        private Transform _parcel;
        private RunController _run;

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.ClosePreviewScene(_scene);
        }

        private void Build(Vector3? rest)
        {
            _scene = EditorSceneManager.NewPreviewScene();
            _root = Child("Root", null);
            SceneManager.MoveGameObjectToScene(_root.gameObject, _scene);
            Transform level = Child("Level", _root);
            _parcel = Child("Parcel_" + Level01PlanFactory.ParcelId, level);
            _parcel.SetPositionAndRotation(new Vector3(0f, 0f, 2f), Orientation);
            Transform dock = Child("Dock_" + Level01PlanFactory.DestinationId, level);
            if (rest.HasValue) Child("ParcelRest", dock).position = rest.Value;

            var session = new PlanSession(Level01PlanFactory.CreatePlan());
            var view = _root.gameObject.AddComponent<PlanBoardView>();
            view.Init(session, _root, null, null, null);
            session.SelectTool(PlanTool.Straight);
            for (int x = 1; x <= 3; x++) session.Tap(new GridPos(x, 2));

            var input = _root.gameObject.AddComponent<PlanInputController>(); // never initialised: no input actions
            _run = _root.gameObject.AddComponent<RunController>();
            _run.Init(session, view, input, _root, null, new[] { Level01PlanFactory.ParcelId });
        }

        private static Transform Child(string name, Transform parent)
        {
            var child = new GameObject(name).transform;
            if (parent != null) child.SetParent(parent, false);
            return child;
        }

        private void Advance(float ticks)
        {
            _run.Advance(RunController.TickSeconds * ticks);
        }

        private void RunToEnd()
        {
            for (int i = 0; i < 10 && !_run.ResultVisible; i++) Advance(1f);
            Assert.That(_run.Session.State, Is.EqualTo(RunState.Won));
        }

        private void AssertParcelAt(float x)
        {
            Assert.That(_parcel.position.x, Is.EqualTo(x).Within(0.0001f));
            Assert.That(_parcel.position.y, Is.EqualTo(0f).Within(0.0001f));
            Assert.That(_parcel.position.z, Is.EqualTo(2f).Within(0.0001f));
            Assert.That(Quaternion.Angle(_parcel.rotation, Orientation), Is.LessThan(0.01f));
        }

        [Test]
        public void DeliveredParcel_RestsAtTheDockRestPoint_WhileTheSimulationKeepsTheDockCell()
        {
            Build(new Vector3(3.945f, 0.5f, 2f)); // height of the rest point is ignored
            _run.StartRun();
            RunToEnd();

            AssertParcelAt(3.945f);
            ParcelState state = _run.Session.CurrentState.Parcels[0];
            Assert.That(state.Delivered, Is.True);
            Assert.That(state.Position, Is.EqualTo(new GridPos(4, 2)));
            Assert.That(_run.Session.Ticks, Is.EqualTo(4));
        }

        [Test]
        public void DeliveredParcel_WithoutARestPoint_RestsOnTheCellCentre()
        {
            Build(null);
            _run.StartRun();
            RunToEnd();
            AssertParcelAt(4f);
        }

        [Test]
        public void Pause_Holds_Stop_Restores_And_RunAgain_StartsFromTheSource()
        {
            Build(new Vector3(3.945f, 0f, 2f));
            _run.StartRun();
            AssertParcelAt(0f);
            Advance(0.5f);
            AssertParcelAt(0.5f);

            _run.TogglePause();
            Advance(1f);
            AssertParcelAt(0.5f);
            _run.TogglePause();
            Advance(0.5f);
            AssertParcelAt(1f);

            _run.StopToPlan();
            AssertParcelAt(0f);

            _run.StartRun();
            RunToEnd();
            _run.RunAgain();
            AssertParcelAt(0f);
            RunToEnd();
            AssertParcelAt(3.945f);
        }
    }
}
