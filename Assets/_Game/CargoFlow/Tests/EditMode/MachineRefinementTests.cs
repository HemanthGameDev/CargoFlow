using CargoFlow.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CargoFlow.Tests
{
    /// <summary>
    /// The refined scanner in the saved development scene, and the curve by which a parcel staged in the source's output
    /// joins its route. SourcePlanAndLampTests covers how that behaves in a run.
    /// </summary>
    public class MachineRefinementTests
    {
        private const string DevScene = "Assets/_Game/CargoFlow/Scenes/Dev/CargoFlowPrototype_LifecycleTest.unity";
        private const float Staged = 0.63f;

        private Scene _scene;
        private Transform _board;

        [SetUp]
        public void SetUp()
        {
            _scene = EditorSceneManager.OpenPreviewScene(DevScene);
            foreach (GameObject root in _scene.GetRootGameObjects())
                if (root.name == "CargoFlowPrototype") _board = root.transform;
        }

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.ClosePreviewScene(_scene);
        }

        [TestCase(0f)]
        [TestCase(0.2f)]
        [TestCase(Staged)]
        [TestCase(0.9f)]
        public void Lead_SetsOffAtOnce_OnlySpeedsUp_AndEndsAtRouteSpeed(float staged)
        {
            Assert.AreEqual(staged, SourceEmergence.LeadAt(0f, staged), 1e-5f);
            Assert.AreEqual(0f, SourceEmergence.LeadAt(1f, staged), 1e-5f);
            Assert.AreEqual(0f, SourceEmergence.LeadAt(2.5f, staged), 1e-5f);
            double first = Drawn(0.001f, staged) - staged;
            Assert.Greater(first, 0.00004, "it must move with the belt from the first moment");
            double step = first;
            for (int i = 2; i <= 1000; i++)
            {
                double next = Drawn(i * 0.001f, staged) - Drawn((i - 1) * 0.001f, staged);
                Assert.GreaterOrEqual(next, step - 2e-6, "slows down at " + i * 0.001f);
                Assert.Less(next, 0.00101, "faster than the route at " + i * 0.001f);
                step = next;
            }
            Assert.AreEqual(0.001, step, 3e-5, "route speed at the next cell");
        }

        private static double Drawn(float travelled, float staged)
        {
            return (double)travelled + SourceEmergence.LeadAt(travelled, staged);
        }

        [Test]
        public void SavedScene_HasOneParcel_StagingPointInTheSourceOutput()
        {
            Assert.IsNotNull(_board.Find("Level/Parcel_PARCEL_001").GetComponent<SourceEmergence>());
            int parcels = 0;
            foreach (GameObject root in _scene.GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == "CF_HeroParcel_Root" && t.gameObject.activeInHierarchy) parcels++;
            Assert.AreEqual(1, parcels);
            Assert.AreEqual(new Vector3(Staged, 0f, 2f), _board.Find("Level/Source_A/ParcelEmergence").position);
        }

        [Test]
        public void ScannerHitShells_MatchItsPresentMeshes()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/CargoFlow/Prefabs/PF_CF_ParcelScanner_v002.prefab");
            var copy = (GameObject)PrefabUtility.InstantiatePrefab(prefab, _scene);
            var hit = copy.GetComponent<CellHitTarget>();
            string saved = EditorJsonUtility.ToJson(hit);
            hit.Bake();
            Assert.AreEqual(saved, EditorJsonUtility.ToJson(hit), "run Bake Hit Shells From Meshes on the prefab");
            Object.DestroyImmediate(copy);
        }

        [Test]
        public void Scanner_StaysOutOfTheBelt_AndStillReachesTheFloor()
        {
            Transform scanner = null;
            foreach (GameObject root in _scene.GetRootGameObjects())
                if (root.name == "PF_CF_ParcelScanner_v002") scanner = root.transform;
            Assert.IsNotNull(scanner);
            float lowest = float.PositiveInfinity;
            foreach (MeshFilter filter in scanner.GetComponentsInChildren<MeshFilter>())
            {
                foreach (Vector3 vertex in filter.sharedMesh.vertices)
                {
                    Vector3 p = filter.transform.TransformPoint(vertex);
                    float across = Mathf.Abs(p.z - 2f);
                    lowest = Mathf.Min(lowest, p.y);
                    // the belt fills |across| < 0.5: its deck at y 0, its rails up to 0.019 from 0.405 outwards
                    if (across < 0.5f) Assert.GreaterOrEqual(p.y, -0.0005f, filter.name + " under the deck");
                    if (across > 0.4035f && across < 0.5f) Assert.Greater(p.y, 0.019f, filter.name + " in a rail");
                }
            }
            Assert.AreEqual(-0.04f, lowest, 0.001f);
        }
    }
}
