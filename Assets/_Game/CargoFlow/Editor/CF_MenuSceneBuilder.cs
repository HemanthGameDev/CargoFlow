using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CargoFlow.EditorTools
{
    /// <summary>
    /// Builds the main-menu scene from the Level 01 factory: the same room, machines, light and ambient, with the gameplay
    /// parts taken out, three belts laid from the source through the scanner to the receiver, and a parcel model kept as a
    /// template. At runtime HomeMenu finds these by name and runs parcels along the line behind the menu.
    /// Menu: CargoFlow ▸ Menus ▸ Rebuild Home Scene. Rebuilding replaces the Home scene file; the level scene is only read.
    /// </summary>
    public static class CF_MenuSceneBuilder
    {
        public const string SourceScene = "Assets/_Game/CargoFlow/Scenes/Dev/CargoFlowPrototype_LifecycleTest.unity";
        public const string HomeScene = "Assets/_Game/CargoFlow/Scenes/CargoFlowHome.unity";

        // names HomeMenu / MenuDiorama look for
        public const string DioramaRoot = "MenuDiorama", MenuRoot = "CargoFlowHome", ParcelTemplate = "ParcelTemplate", Belts = "Belts";

        private static readonly string[] GameplayComponents =
        {
            "ConveyorVisualSet", "BoardPresentationStyle", "MachineIndicators", "BoardCameraFraming", "CellHitTarget",
            "SourceEmergence", "LevelSelection"
        };

        [MenuItem("CargoFlow/Menus/Rebuild Home Scene")]
        public static void RebuildMenu() { Debug.Log("[Cargo Flow] " + Rebuild()); }

        public static string Rebuild()
        {
            if (EditorApplication.isPlaying) return "Stop Play Mode first.";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(HomeScene) != null && !AssetDatabase.DeleteAsset(HomeScene))
                return "Could not replace " + HomeScene;
            if (!AssetDatabase.CopyAsset(SourceScene, HomeScene)) return "Could not copy " + SourceScene;

            Scene active = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.OpenScene(HomeScene, OpenSceneMode.Additive);
            try
            {
                Strip(scene);
                bool saved = EditorSceneManager.SaveScene(scene);
                PutFirstInBuild();
                return "Home scene rebuilt (saved=" + saved + ")";
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (active.IsValid()) SceneManager.SetActiveScene(active);
            }
        }

        private static void Strip(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            GameObject board = roots.Single(r => r.name == "CargoFlowPrototype");

            // read the belt prefab and deck height before the visual set is removed
            Component visuals = board.GetComponents<Component>().First(c => c != null && c.GetType().Name == "ConveyorVisualSet");
            var serialized = new SerializedObject(visuals);
            var straight = (GameObject)serialized.FindProperty("straightBeltPrefab").objectReferenceValue;
            float deckHeight = serialized.FindProperty("deckWorldHeight").floatValue;

            foreach (GameObject root in roots)
                foreach (Component c in root.GetComponentsInChildren<Component>(true))
                    if (c != null && Array.IndexOf(GameplayComponents, c.GetType().Name) >= 0) Object.DestroyImmediate(c);

            foreach (GameObject root in roots)
                if (root.name.StartsWith("Rollback_", StringComparison.Ordinal)) Object.DestroyImmediate(root);

            board.name = DioramaRoot;
            Transform parcel = board.transform.Find("Level/Parcel_PARCEL_001");
            Transform art = parcel != null ? parcel.Find("PF_CF_Parcel") : null;
            if (art != null)
            {
                art.SetParent(board.transform, true);
                art.name = ParcelTemplate;
                art.gameObject.SetActive(false);
            }
            if (parcel != null) Object.DestroyImmediate(parcel.gameObject);

            var belts = new GameObject(Belts).transform;
            belts.SetParent(board.transform, false);
            for (int x = 1; x <= 3 && straight != null; x++)
            {
                var tile = (GameObject)PrefabUtility.InstantiatePrefab(straight, scene);
                tile.transform.SetParent(belts, false);
                tile.transform.SetPositionAndRotation(new Vector3(x, deckHeight, 2f), straight.transform.rotation);
                Renderer deck = tile.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name == "CF_BeltTop");
                if (deck != null) tile.transform.position += Vector3.up * (deckHeight - deck.bounds.max.y);
            }

            var menu = new GameObject(MenuRoot);
            SceneManager.MoveGameObjectToScene(menu, scene);
        }

        private static void PutFirstInBuild()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != HomeScene).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(HomeScene, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
