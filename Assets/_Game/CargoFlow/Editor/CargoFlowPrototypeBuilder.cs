using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CargoFlow.EditorTools
{
    /// <summary>
    /// Builds the Level 01 greybox as a static 3D scene: 5x5 board, source (0,2), dock DEPOT_A (4,2), buildable cells
    /// (1,2) (2,2) (3,2), one parcel placeholder, fixed orthographic 3/4 camera and soft directional light.
    /// The scene is presentation only: no scripts, no physics, no gameplay. Grid cell (x, y) maps to world (x, 0, y).
    /// </summary>
    public static class CargoFlowPrototypeBuilder
    {
        private const string MenuPath = "Tools/Cargo Flow/Build 3D Prototype";
        private const string CargoFlowRoot = "Assets/_Game/CargoFlow";
        private const string ScenesFolder = CargoFlowRoot + "/Scenes";
        private const string MaterialsFolder = CargoFlowRoot + "/Materials";
        private const string ScenePath = ScenesFolder + "/CargoFlowPrototype.unity";
        private const string LitShaderName = "Universal Render Pipeline/Lit";
        private const string DialogTitle = "Cargo Flow prototype";

        // Level 01 greybox data (presentation only; the simulation has its own copy in the tests).
        private const int GridSize = 5;
        private const int SourceX = 0, SourceY = 2;
        private const int DockX = 4, DockY = 2;
        private static readonly int[] BuildableX = { 1, 2, 3 };
        private const int BuildableY = 2;

        // Palette.
        private static readonly Color CreamColor = Hex("#F2E8D5");
        private static readonly Color SageColor = Hex("#8FA67A");
        private static readonly Color TealColor = Hex("#3F6F73");
        private static readonly Color CardboardColor = Hex("#B98B5A");
        private static readonly Color TerracottaColor = Hex("#C86F4A");

        private static Material _cream, _sage, _teal, _cardboard, _terracotta;

        /// <summary>Grid cell to world position. Grid X maps to world X, grid Y maps to world Z.</summary>
        public static Vector3 CellToWorld(int x, int y, float height = 0f)
        {
            return new Vector3(x, height, y);
        }

        [MenuItem(MenuPath)]
        public static void Build()
        {
            string problem;
            if (!TryValidate(out problem))
            {
                Notify("Build aborted. Nothing was created or changed.\n\n" + problem, true);
                return;
            }

            EnsureFolder(CargoFlowRoot, "Scenes");
            EnsureFolder(CargoFlowRoot, "Materials");
            CreateMaterials();

            Scene scene = SceneManager.GetActiveScene();
            BuildSceneContents();

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                Notify("The scene was generated but could not be saved to " + ScenePath +
                       ". It is still open as an unsaved scene; use File > Save As.", true);
                return;
            }

            AssetDatabase.SaveAssets();
            Notify("Saved " + ScenePath + " with 5 materials in " + MaterialsFolder + ".", false);
        }

        // ---------- Safety checks (run before anything is created) ----------

        private static bool TryValidate(out string problem)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                problem = "Exit Play mode first.";
                return false;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                problem = "Unity is compiling or importing. Try again in a moment.";
                return false;
            }
            if (PrefabStageUtility.GetCurrentPrefabStage() != null)
            {
                problem = "A prefab is open in Prefab Mode. Return to the scene view first.";
                return false;
            }
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null || File.Exists(ScenePath))
            {
                problem = ScenePath + " already exists. Delete or rename it yourself if you want to regenerate; " +
                          "the builder never overwrites it.";
                return false;
            }

            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                problem = "There is no valid active scene.";
                return false;
            }
            if (!string.IsNullOrEmpty(scene.path))
            {
                problem = "The active scene is already saved at '" + scene.path + "'. Create a new empty scene " +
                          "(File > New Scene, choose an empty template) and run the command again.";
                return false;
            }
            if (scene.rootCount != 0)
            {
                problem = "The untitled scene already contains " + scene.rootCount + " root object(s). Use an empty " +
                          "scene, or delete the default objects yourself, then run the command again.";
                return false;
            }
            if (Shader.Find(LitShaderName) == null)
            {
                problem = "Shader '" + LitShaderName + "' was not found. Is the Universal Render Pipeline package present?";
                return false;
            }

            problem = null;
            return true;
        }

        // ---------- Assets ----------

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name))
                AssetDatabase.CreateFolder(parent, name);
        }

        private static void CreateMaterials()
        {
            _cream = GetOrCreateMaterial("Cream", CreamColor, 0.15f);
            _sage = GetOrCreateMaterial("Sage", SageColor, 0.2f);
            _teal = GetOrCreateMaterial("Teal", TealColor, 0.25f);
            _cardboard = GetOrCreateMaterial("Cardboard", CardboardColor, 0.1f);
            _terracotta = GetOrCreateMaterial("Terracotta", TerracottaColor, 0.2f);
        }

        // Reuses an existing material asset (for example from an interrupted earlier run) instead of overwriting it.
        private static Material GetOrCreateMaterial(string name, Color color, float smoothness)
        {
            string path = MaterialsFolder + "/CF_" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            var material = new Material(Shader.Find(LitShaderName)) { name = "CF_" + name };
            material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // ---------- Scene ----------

        private static void BuildSceneContents()
        {
            var root = new GameObject("CargoFlowPrototype").transform;
            var environment = NewGroup("Environment", root);
            var board = NewGroup("Board", root);
            var cells = NewGroup("Cells", board);
            var level = NewGroup("Level", root);

            BuildEnvironment(environment);
            BuildCells(cells);
            BuildSource(level);
            BuildDock(level);
            BuildParcel(level);
            BuildCamera(root);
            BuildLighting(root);
        }

        private static void BuildEnvironment(Transform parent)
        {
            float center = (GridSize - 1) * 0.5f; // 2 for a 5x5 board

            // Workshop table under everything, then the tray bottom (shows through the gaps between cells).
            Box("Table", parent, new Vector3(center, -0.47f, center), new Vector3(10f, 0.3f, 10f), _cream);
            Box("TrayBase", parent, new Vector3(center, -0.22f, center), new Vector3(5.2f, 0.2f, 5.2f), _cardboard);

            // Tray rim: north and south bars span the corners, east and west bars fit between them.
            float edge = GridSize * 0.5f + 0.15f;
            Box("Rim_North", parent, new Vector3(center, 0.03f, center + edge), new Vector3(5.6f, 0.3f, 0.3f), _cardboard);
            Box("Rim_South", parent, new Vector3(center, 0.03f, center - edge), new Vector3(5.6f, 0.3f, 0.3f), _cardboard);
            Box("Rim_East", parent, new Vector3(center + edge, 0.03f, center), new Vector3(0.3f, 0.3f, 5.0f), _cardboard);
            Box("Rim_West", parent, new Vector3(center - edge, 0.03f, center), new Vector3(0.3f, 0.3f, 5.0f), _cardboard);
        }

        private static void BuildCells(Transform parent)
        {
            for (int x = 0; x < GridSize; x++)
            {
                for (int y = 0; y < GridSize; y++)
                {
                    bool isSource = x == SourceX && y == SourceY;
                    bool isDock = x == DockX && y == DockY;
                    bool isBuildable = IsBuildable(x, y);

                    Material material = isSource || isDock ? _terracotta : isBuildable ? _sage : _teal;
                    // Buildable cells sit slightly recessed so they read as slots, not just a colour change.
                    float top = isBuildable ? -0.04f : 0f;
                    Vector3 position = CellToWorld(x, y, top - 0.06f);
                    Box("Cell_" + x + "_" + y, parent, position, new Vector3(0.94f, 0.12f, 0.94f), material);
                }
            }
        }

        private static bool IsBuildable(int x, int y)
        {
            if (y != BuildableY) return false;
            foreach (int bx in BuildableX)
                if (bx == x) return true;
            return false;
        }

        private static void BuildSource(Transform parent)
        {
            var source = NewGroup("Source_A", parent);
            source.position = CellToWorld(SourceX, SourceY);
            // Output marker on the east edge: a small cream diamond pointing along +X (grid East).
            var marker = Box("OutputMarker_East", source, source.position + new Vector3(0.34f, 0.02f, 0f),
                new Vector3(0.14f, 0.04f, 0.14f), _cream);
            marker.rotation = Quaternion.Euler(0f, 45f, 0f);
        }

        private static void BuildDock(Transform parent)
        {
            var dock = NewGroup("Dock_DEPOT_A", parent);
            dock.position = CellToWorld(DockX, DockY);
            Vector3 c = dock.position;

            Box("Mat", dock, c + new Vector3(0f, 0.015f, 0f), new Vector3(0.7f, 0.03f, 0.7f), _cream);
            // Three cardboard walls; the west side stays open because the dock accepts parcels from the West.
            Box("Wall_North", dock, c + new Vector3(0f, 0.14f, 0.41f), new Vector3(0.9f, 0.28f, 0.08f), _cardboard);
            Box("Wall_South", dock, c + new Vector3(0f, 0.14f, -0.41f), new Vector3(0.9f, 0.28f, 0.08f), _cardboard);
            Box("Wall_East", dock, c + new Vector3(0.41f, 0.14f, 0f), new Vector3(0.08f, 0.28f, 0.9f), _cardboard);
        }

        private static void BuildParcel(Transform parent)
        {
            var parcel = NewGroup("Parcel_PARCEL_001", parent);
            parcel.position = CellToWorld(SourceX, SourceY);
            Vector3 c = parcel.position;

            Box("Box", parcel, c + new Vector3(0f, 0.23f, 0f), new Vector3(0.46f, 0.46f, 0.46f), _cardboard);
            Box("Label", parcel, c + new Vector3(0f, 0.462f, 0f), new Vector3(0.2f, 0.012f, 0.14f), _cream);
            Box("Strap", parcel, c + new Vector3(0f, 0.466f, 0f), new Vector3(0.06f, 0.012f, 0.46f), _terracotta);
        }

        private static void BuildCamera(Transform parent)
        {
            float center = (GridSize - 1) * 0.5f;
            Vector3 target = CellToWorld(Mathf.RoundToInt(center), Mathf.RoundToInt(center));

            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            go.transform.SetParent(parent, false);
            var camera = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();

            camera.orthographic = true;
            camera.orthographicSize = 5.2f; // keeps the whole board visible in a 9:16 portrait frame
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 60f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Hex("#EDE0C8");

            // Fixed 3/4 top-down view: 50 degrees down, no yaw, so grid X runs left-to-right and grid Y runs up the screen.
            go.transform.rotation = Quaternion.Euler(50f, 0f, 0f);
            go.transform.position = target - go.transform.forward * 20f;
        }

        private static void BuildLighting(Transform parent)
        {
            var go = new GameObject("Directional Light");
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.95f, 0.86f);
            light.intensity = 1.1f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.55f;

            // Restrained flat ambient fill (stored in the scene, not in ProjectSettings).
            RenderSettings.sun = light;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.58f, 0.52f);
        }

        // ---------- Helpers ----------

        private static Transform NewGroup(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        // Primitive cube without a collider: the prototype scene has no physics.
        private static Transform Box(string name, Transform parent, Vector3 worldPosition, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = worldPosition;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }

        private static Color Hex(string html)
        {
            Color color;
            return ColorUtility.TryParseHtmlString(html, out color) ? color : Color.magenta;
        }

        private static void Notify(string message, bool isProblem)
        {
            if (isProblem) Debug.LogWarning("[Cargo Flow] " + message);
            else Debug.Log("[Cargo Flow] " + message);
            if (!Application.isBatchMode) EditorUtility.DisplayDialog(DialogTitle, message, "OK");
        }
    }
}
