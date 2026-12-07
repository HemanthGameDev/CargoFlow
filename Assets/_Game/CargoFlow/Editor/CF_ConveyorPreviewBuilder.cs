using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using CargoFlow.Simulation;
using CargoFlow.Visuals;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CargoFlow.EditorTools
{
    /// <summary>
    /// Preview only. Creates a prefab variant of the approved conveyor FBX and a scene that compares three mounting
    /// heights, the four exit directions and a three-tile chain, then logs measurements taken from the imported model.
    /// Never overwrites either output, never saves the production scene (it is only read through an isolated preview
    /// scene), and leaves the scenes you have open as they are.
    /// </summary>
    public static class CF_ConveyorPreviewBuilder
    {
        private const string MenuPath = "Tools/Cargo Flow/Build Conveyor Preview (FBX)";
        private const string Root = "Assets/_Game/CargoFlow";
        private const string FbxPath = Root + "/Art/Generated/Preview/FlatBeltV001/CF_StraightBelt_Tile_v001_BakeAxisTest.fbx";
        private const string BeltMaterialPath = Root + "/Materials/MAT_CF_Belt_Scroll.mat";
        private const string ProductionScenePath = Root + "/Scenes/CargoFlowPrototype.unity";
        private const string PrefabFolder = Root + "/Prefabs";
        private const string PrefabPath = PrefabFolder + "/PF_CF_StraightBelt.prefab";
        private const string PreviewScenePath = Root + "/Scenes/Dev/ConveyorBoardPreview.unity";

        private const float TilesPerSecond = 1.538f;
        private const float MountOnSlab = -0.040f;      // A: feet on the buildable slab
        private const float MountAtSupport = -0.146f;   // B1 and B2: belt deck at the common support height
        private const float TableTop = -0.32f;          // direction tests stand on the table
        private const float StationPitch = 7f;
        private const float DirectionRowZ = -3.2f;

        private static readonly string[] Parts =
        {
            "CF_BeltTop", "CF_Chassis", "CF_EndHousing_East", "CF_EndHousing_West",
            "CF_Port_East", "CF_Port_West", "CF_Rail_Left", "CF_Rail_Right"
        };

        [MenuItem(MenuPath)]
        public static void Build()
        {
            string problem = Validate();
            if (problem != null)
            {
                Debug.LogWarning("[CF Preview] Nothing was created. " + problem);
                if (!Application.isBatchMode) EditorUtility.DisplayDialog("Conveyor preview", "Nothing was created.\n\n" + problem, "OK");
                return;
            }

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            var beltMaterial = AssetDatabase.LoadAssetAtPath<Material>(BeltMaterialPath);
            Scene previousActive = SceneManager.GetActiveScene();
            Scene preview = default(Scene);
            Scene source = default(Scene);
            bool createdPrefab = false;
            bool saved = false;

            try
            {
                preview = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                SceneManager.SetActiveScene(preview);

                GameObject prefab = CreatePrefab(model, beltMaterial);
                createdPrefab = true;

                source = EditorSceneManager.OpenPreviewScene(ProductionScenePath);
                Transform production = source.GetRootGameObjects().Select(g => g.transform)
                    .FirstOrDefault(t => t.name == "CargoFlowPrototype");
                if (production == null) throw new InvalidOperationException("CargoFlowPrototype root not found in " + ProductionScenePath);

                var report = new StringBuilder();
                MeasurePrefab(prefab);
                BuildPreview(production, prefab, beltMaterial, report);

                if (!EditorSceneManager.SaveScene(preview, PreviewScenePath))
                    throw new IOException("Could not save " + PreviewScenePath);
                saved = true;
                Debug.Log(report.ToString());
                Debug.Log("[CF Preview] DONE. Created " + PrefabPath + " and " + PreviewScenePath +
                          ". Open the preview scene from the Project window and press Play.");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Debug.LogError("[CF Preview] FAILED. " + (createdPrefab && !saved ? "Removing the prefab created by this run." : ""));
                if (createdPrefab && !saved) AssetDatabase.DeleteAsset(PrefabPath);
            }
            finally
            {
                if (source.IsValid()) EditorSceneManager.ClosePreviewScene(source);
                if (previousActive.IsValid() && previousActive.isLoaded) SceneManager.SetActiveScene(previousActive);
                if (preview.IsValid() && preview.isLoaded) EditorSceneManager.CloseScene(preview, true);
            }
        }

        // Returns null when it is safe to build. Runs before anything is created.
        private static string Validate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "Exit Play Mode first.";
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return "Unity is compiling or importing; try again shortly.";
            if (PrefabStageUtility.GetCurrentPrefabStage() != null) return "Leave Prefab Mode first.";
            if (File.Exists(PrefabPath)) return PrefabPath + " already exists. It is never overwritten.";
            if (File.Exists(PreviewScenePath)) return PreviewScenePath + " already exists. It is never overwritten.";
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path))
                    return "An untitled scene is open. Save or close it first.";
            if (!File.Exists(ProductionScenePath)) return "Missing " + ProductionScenePath;
            if (!AssetDatabase.IsValidFolder(Root + "/Scenes/Dev")) return "Missing folder " + Root + "/Scenes/Dev";
            if (AssetDatabase.LoadAssetAtPath<Material>(BeltMaterialPath) == null) return "Missing " + BeltMaterialPath;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (model == null) return "Missing " + FbxPath;
            foreach (string part in Parts)
                if (Find(model.transform, part) == null) return "The FBX has no object named " + part + ".";
            var deck = Find(model.transform, "CF_BeltTop").GetComponent<MeshRenderer>();
            if (deck == null || deck.sharedMaterials.Length != 1) return "CF_BeltTop must have a MeshRenderer with exactly one material slot.";
            return null;
        }

        // Saving an instance of a model prefab as a new asset creates a prefab variant of the FBX.
        private static GameObject CreatePrefab(GameObject model, Material beltMaterial)
        {
            if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder(Root, "Prefabs");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                var deck = Find(instance.transform, "CF_BeltTop").GetComponent<MeshRenderer>();
                deck.sharedMaterial = beltMaterial;
                PrefabUtility.RecordPrefabInstancePropertyModifications(deck);
                bool ok;
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath, out ok);
                if (!ok || prefab == null) throw new IOException("Could not save " + PrefabPath);
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        // ---------- Measurements ----------

        private static void MeasurePrefab(GameObject prefab)
        {
            var tile = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            tile.transform.position = Vector3.zero;
            var log = new StringBuilder("[CF Preview] [MEASURED IN UNITY] prefab instance at the origin, prefab root rotation as imported\n");
            log.AppendLine("Prefab type: " + PrefabUtility.GetPrefabAssetType(prefab));
            log.AppendLine("--- Hierarchy (local position / local euler / local scale / components)");
            Describe(tile.transform, 0, log);

            log.AppendLine("--- Renderers (world bounds min..max, mesh local bounds size, materials by slot)");
            foreach (MeshRenderer r in tile.GetComponentsInChildren<MeshRenderer>(true))
            {
                Mesh mesh = r.GetComponent<MeshFilter>().sharedMesh;
                log.AppendLine(r.name + ": " + Range(r.bounds) + " | mesh local size " + V(mesh.bounds.size) +
                               " | " + string.Join(", ", r.sharedMaterials.Select((m, i) => "[" + i + "] " + (m == null ? "NONE" : m.name))));
            }

            Bounds all = Union(tile.GetComponentsInChildren<MeshRenderer>(true));
            Bounds deck = Find(tile.transform, "CF_BeltTop").GetComponent<MeshRenderer>().bounds;
            log.AppendLine("--- Summary: measured vs raw FBX-derived estimate");
            Compare(log, "Belt-top height", deck.max.y, 0.146f);
            Compare(log, "Lowest mesh point", all.min.y, 0f);
            Compare(log, "Highest mesh point", all.max.y, 0.165f);
            Compare(log, "Footprint X", all.size.x, 1f);
            Compare(log, "Footprint Z", all.size.z, 1f);
            Compare(log, "Footprint centre X", all.center.x, 0f);
            Compare(log, "Footprint centre Z", all.center.z, 0f);
            Vector3 east = Find(tile.transform, "CF_Port_East").position;
            Vector3 west = Find(tile.transform, "CF_Port_West").position;
            log.AppendLine("CF_Port_East world " + V(east) + "  (estimate (0.500, 0.146, 0.000))  " + Verdict(Vector3.Distance(east, new Vector3(0.5f, 0.146f, 0f))));
            log.AppendLine("CF_Port_West world " + V(west) + "  (estimate (-0.500, 0.146, 0.000))  " + Verdict(Vector3.Distance(west, new Vector3(-0.5f, 0.146f, 0f))));
            Animator[] animators = tile.GetComponentsInChildren<Animator>(true);
            log.AppendLine("Animator: " + (animators.Length == 0 ? "none" : "PRESENT on " + string.Join(", ", animators.Select(a => a.name))));
            log.AppendLine("Colliders: " + tile.GetComponentsInChildren<Collider>(true).Length);
            Debug.Log(log.ToString());
            Object.DestroyImmediate(tile);
        }

        private static void Describe(Transform t, int depth, StringBuilder log)
        {
            log.AppendLine(new string(' ', depth * 2) + t.name + "  p=" + V(t.localPosition) + " r=" + V(t.localEulerAngles) +
                           " s=" + V(t.localScale) + "  {" +
                           string.Join(", ", t.GetComponents<Component>().Where(c => !(c is Transform)).Select(c => c.GetType().Name)) + "}");
            foreach (Transform child in t) Describe(child, depth + 1, log);
        }

        // ---------- Preview scene ----------

        private static void BuildPreview(Transform production, GameObject prefab, Material beltMaterial, StringBuilder report)
        {
            // Matches the production scene's flat ambient (see CargoFlowPrototypeBuilder).
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.58f, 0.52f);

            // The root is deliberately not called "CargoFlowPrototype", so Plan Mode does not start here.
            Transform root = Group("ConveyorBoardPreview", null, Vector3.zero);

            Transform table = Copy(production, "Environment/Table", root);
            table.position = new Vector3(StationPitch + 2f, -0.47f, 0.4f);
            table.localScale = new Vector3(22f, 0.3f, 11f);

            Transform lightCopy = Copy(production, "Directional Light", root);
            RenderSettings.sun = lightCopy.GetComponent<Light>();
            Transform cameraCopy = Copy(production, "Main Camera", root);
            cameraCopy.position = new Vector3(StationPitch + 2f, 0f, 0.4f) - cameraCopy.forward * 20f;
            cameraCopy.GetComponent<Camera>().orthographicSize = 6.4f;

            report.AppendLine("[CF Preview] [MEASURED IN UNITY] preview scene checks");
            Station(root, production, prefab, 0, "A", "A   root Y -0.040   feet on slab", MountOnSlab, false, report);
            Station(root, production, prefab, 1, "B1", "B1   root Y -0.146   slab visible", MountAtSupport, false, report);
            Station(root, production, prefab, 2, "B2", "B2   root Y -0.146   slab hidden", MountAtSupport, true, report);
            DirectionTests(root, production, prefab, report);

            var driverObject = Group("BeltScrollDriver (select me in Play Mode)", root, Vector3.zero);
            var driver = new SerializedObject(driverObject.gameObject.AddComponent<CF_BeltScrollDriver>());
            driver.FindProperty("sharedBeltMaterial").objectReferenceValue = beltMaterial;
            driver.FindProperty("perGroupRenderers").arraySize = 0;
            driver.FindProperty("tilesPerSecond").floatValue = TilesPerSecond;
            driver.FindProperty("travelDirection").floatValue = 1f;
            driver.FindProperty("resetPhaseOnStop").boolValue = true;
            driver.FindProperty("initialState").enumValueIndex = (int)CF_BeltScrollDriver.BeltScrollState.Running;
            driver.ApplyModifiedPropertiesWithoutUndo();
            report.AppendLine("Driver: one, shared material " + beltMaterial.name + ", " + TilesPerSecond + " tiles/s, direction 1, starts Running.");
        }

        // One copy of the real board with a three-tile chain on the buildable cells (1,2) (2,2) (3,2).
        private static void Station(Transform root, Transform production, GameObject prefab, int index, string id,
            string title, float mountY, bool hideSlabs, StringBuilder report)
        {
            Transform station = Group("Station_" + id, root, Vector3.zero);
            Transform environment = Copy(production, "Environment", station);
            Object.DestroyImmediate(environment.Find("Table").gameObject);
            Transform board = Copy(production, "Board", station);
            Transform level = Copy(production, "Level", station);

            var tiles = new List<GameObject>();
            var slabs = new List<Renderer>();
            for (int x = 1; x <= 3; x++)
            {
                tiles.Add(Tile(prefab, station, "Tile_" + x + "_2", new Vector3(x, mountY, 2f), 0f));
                var slab = board.Find("Cells/Cell_" + x + "_2").GetComponent<Renderer>();
                if (hideSlabs) slab.enabled = false; // renderer only: the GameObject stays active
                slabs.Add(slab);
            }

            // Reference parcel resting on the middle tile at the unchanged gameplay height.
            Transform parcel = level.Find("Parcel_PARCEL_001");
            Transform reference = Object.Instantiate(parcel.gameObject, level).transform;
            reference.name = "ParcelReference_on_Tile_2_2";
            reference.position = parcel.position + new Vector3(2f, 0f, 0f);

            // Bounds are read before the station is moved, so they are in real board coordinates.
            CheckStation(report, id, tiles, slabs, board, environment, reference);

            station.position = new Vector3(index * StationPitch, 0f, 0f);
            Label(root, title, new Vector3(index * StationPitch + 2f, 0.5f, 5.3f), 0.09f);
        }

        private static void CheckStation(StringBuilder report, string id, List<GameObject> tiles, List<Renderer> slabs,
            Transform board, Transform environment, Transform parcel)
        {
            Bounds deck = Part(tiles[1], "CF_BeltTop");
            Bounds chassis = Part(tiles[1], "CF_Chassis");
            Bounds all = Union(tiles[1].GetComponentsInChildren<MeshRenderer>());
            Bounds parcelBounds = Union(parcel.GetComponentsInChildren<MeshRenderer>());
            Bounds slab = slabs[1].bounds;
            float trayTop = environment.Find("TrayBase").GetComponent<Renderer>().bounds.max.y;
            float sourceTop = board.Find("Cells/Cell_0_2").GetComponent<Renderer>().bounds.max.y;
            float dockTop = board.Find("Cells/Cell_4_2").GetComponent<Renderer>().bounds.max.y;

            report.AppendLine("=== Station " + id + " (slab renderer " + (slabs[1].enabled ? "visible" : "HIDDEN") + ")");
            report.AppendLine("  tile y " + F(all.min.y) + ".." + F(all.max.y) + "  deck top " + F(deck.max.y) +
                              "  chassis y " + F(chassis.min.y) + ".." + F(chassis.max.y));
            report.AppendLine("  slab y " + F(slab.min.y) + ".." + F(slab.max.y) + "  tray top " + F(trayTop) +
                              "  source top " + F(sourceTop) + "  dock cell top " + F(dockTop));
            report.AppendLine("  parcel bottom " + F(parcelBounds.min.y) + "  deck minus parcel bottom " + F(deck.max.y - parcelBounds.min.y) +
                              " (positive = parcel sinks into belt)");
            report.AppendLine("  step from source top to deck " + F(deck.max.y - sourceTop));
            float above = slabs[1].enabled ? slab.max.y : trayTop;
            float visible = Mathf.Clamp01((chassis.max.y - above) / chassis.size.y);
            report.AppendLine("  chassis height above the " + (slabs[1].enabled ? "slab" : "tray base") + ": " + (visible * 100f).ToString("0") +
                              "%  (below that surface it is hidden or intersecting)");
            report.AppendLine("  lowest mesh minus tray top " + F(all.min.y - trayTop) + " (negative = buried in tray base)");

            for (int i = 0; i < tiles.Count - 1; i++)
            {
                Bounds a = Union(tiles[i].GetComponentsInChildren<MeshRenderer>());
                Bounds b = Union(tiles[i + 1].GetComponentsInChildren<MeshRenderer>());
                Bounds da = Part(tiles[i], "CF_BeltTop");
                Bounds db = Part(tiles[i + 1], "CF_BeltTop");
                report.AppendLine("  joint " + (i + 1) + "-" + (i + 2) + ": tile gap " + F(b.min.x - a.max.x) + "  deck gap " +
                                  F(db.min.x - da.max.x) + "  deck top difference " + F(db.max.y - da.max.y));
            }

            foreach (string side in new[] { "CF_Rail_Left", "CF_Rail_Right" })
            {
                Bounds rail = Part(tiles[1], side);
                bool positive = rail.center.z > tiles[1].transform.position.z;
                Bounds run = rail;
                foreach (string end in new[] { "CF_EndHousing_East", "CF_EndHousing_West" })
                {
                    Bounds h = Part(tiles[1], end);
                    run.Encapsulate(new Vector3(h.min.x, rail.center.y, rail.center.z));
                    run.Encapsulate(new Vector3(h.max.x, rail.center.y, rail.center.z));
                }
                float inner = positive ? rail.min.z : rail.max.z;
                float clearance = positive ? inner - parcelBounds.max.z : parcelBounds.min.z - inner;
                report.AppendLine("  " + side + " + end posts span x " + F(run.min.x) + ".." + F(run.max.x) +
                                  "  rail top " + F(rail.max.y) + "  parcel side clearance " + F(clearance));
            }
            GrooveDepth(report, tiles[1]);
        }

        // Depth of the rounded deck end below the flat top; two neighbouring ends form the V-groove.
        private static void GrooveDepth(StringBuilder report, GameObject tile)
        {
            Transform t = Find(tile.transform, "CF_BeltTop");
            Vector3[] vertices = t.GetComponent<MeshFilter>().sharedMesh.vertices;
            if (vertices.Length == 0) { report.AppendLine("  V-groove: mesh vertices not readable, not measured"); return; }
            Vector3[] world = vertices.Select(v => t.TransformPoint(v)).ToArray();
            float top = world.Max(v => v.y);
            float endX = world.Max(v => v.x);
            float endTop = world.Where(v => v.x > endX - 0.0005f).Max(v => v.y);
            float flatEnd = world.Where(v => v.y > top - 0.0005f).Max(v => v.x);
            report.AppendLine("  V-groove: depth " + F(top - endTop) + ", width " + F(2f * (endX - flatEnd)));
        }

        // Four single tiles in front of the boards, one per exit side, checked against PlanBoardView.SideVector.
        private static void DirectionTests(Transform root, Transform production, GameObject prefab, StringBuilder report)
        {
            Transform row = Group("DirectionTests", root, Vector3.zero);
            Material arrow = production.Find("Board/Cells/Cell_0_2").GetComponent<Renderer>().sharedMaterial;
            MethodInfo sideVector = Type.GetType("CargoFlow.Gameplay.PlanBoardView, CargoFlow.Gameplay")
                ?.GetMethod("SideVector", BindingFlags.NonPublic | BindingFlags.Static);

            report.AppendLine("=== Direction tests (yaw = ((int)Exit - 1) * 90, Travel Direction 1)");
            if (sideVector == null) report.AppendLine("  WARNING: PlanBoardView.SideVector not found; directions not validated.");

            Side[] sides = { Side.East, Side.South, Side.West, Side.North };
            for (int i = 0; i < sides.Length; i++)
            {
                Side side = sides[i];
                float yaw = (((int)side + 3) % 4) * 90f; // East 0, South 90, West 180, North 270
                var position = new Vector3(1f + i * 5f, TableTop, DirectionRowZ);
                GameObject tile = Tile(prefab, row, "Exit_" + side + "_yaw" + yaw, position, yaw);
                Label(row, side + "   yaw " + yaw, position + new Vector3(0f, 0.6f, 0.95f), 0.07f);
                if (sideVector == null) continue;

                var expected = (Vector3)sideVector.Invoke(null, new object[] { side });
                // Static terracotta arrow beside the tile, pointing where the chevrons must travel.
                Vector3 across = Vector3.Cross(Vector3.up, expected);
                Vector3 basePoint = position + new Vector3(0f, 0.03f, 0f) + across * 0.75f;
                Bar(row, "ArrowShaft_" + side, basePoint, expected, new Vector3(0.06f, 0.04f, 0.6f), arrow);
                Bar(row, "ArrowHead_" + side, basePoint + expected * 0.36f, Quaternion.Euler(0f, 45f, 0f) * expected,
                    new Vector3(0.16f, 0.041f, 0.16f), arrow);

                Vector3 port = Find(tile.transform, "CF_Port_East").position - position;
                port.y = 0f;
                float portDot = Vector3.Dot(port.normalized, expected);
                Vector3 uAxis;
                string chevrons = TryGetUDirection(tile, out uAxis)
                    ? "chevron travel (+U on deck) " + V(uAxis) + " dot " + F(Vector3.Dot(uAxis, expected)) + " " +
                      (Vector3.Dot(uAxis, expected) > 0.99f ? "PASS" : "FAIL")
                    : "chevron travel not measurable; check by eye";
                report.AppendLine("  " + side + " yaw " + yaw + ": expected " + V(expected) + " | East port dot " + F(portDot) + " " +
                                  (portDot > 0.99f ? "PASS" : "FAIL") + " | " + chevrons);
            }
        }

        // The shader samples u - phase, so the pattern travels towards increasing U. This measures where U increases
        // on the flat deck, in world space.
        private static bool TryGetUDirection(GameObject tile, out Vector3 direction)
        {
            direction = Vector3.zero;
            Transform t = Find(tile.transform, "CF_BeltTop");
            Mesh mesh = t.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] vertices = mesh.vertices;
            Vector2[] uv = mesh.uv;
            if (vertices.Length == 0 || uv.Length != vertices.Length) return false;
            Vector3[] world = vertices.Select(v => t.TransformPoint(v)).ToArray();
            float top = world.Max(v => v.y);
            int[] deck = Enumerable.Range(0, world.Length).Where(i => world[i].y > top - 0.0005f).ToArray();
            if (deck.Length < 3) return false;
            Vector3 mean = deck.Aggregate(Vector3.zero, (s, i) => s + world[i]) / deck.Length;
            float meanU = deck.Average(i => uv[i].x);
            Vector3 sum = deck.Aggregate(Vector3.zero, (s, i) => s + (world[i] - mean) * (uv[i].x - meanU));
            sum.y = 0f;
            if (sum.sqrMagnitude < 1e-10f) return false;
            direction = sum.normalized;
            return true;
        }

        // ---------- Helpers ----------

        private static GameObject Tile(GameObject prefab, Transform parent, string name, Vector3 position, float yaw)
        {
            var tile = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            tile.name = name;
            tile.transform.position = position;
            tile.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.rotation;
            return tile;
        }

        private static Transform Group(string name, Transform parent, Vector3 position)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = position;
            return go.transform;
        }

        // Copies an object of the production scene under a preview object; the original is only read.
        private static Transform Copy(Transform production, string path, Transform parent)
        {
            Transform original = production.Find(path);
            if (original == null) throw new InvalidOperationException("Production object not found: " + path);
            GameObject copy = Object.Instantiate(original.gameObject, parent);
            copy.name = original.name;
            return copy.transform;
        }

        private static void Bar(Transform parent, string name, Vector3 position, Vector3 forward, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.LookRotation(forward);
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static void Label(Transform parent, string text, Vector3 position, float size)
        {
            Transform t = Group("Label " + text, parent, position);
            t.rotation = Quaternion.Euler(50f, 0f, 0f); // faces the fixed camera
            var mesh = t.gameObject.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh.font = font;
            mesh.text = text;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.fontSize = 64;
            mesh.characterSize = size * 0.6f;
            mesh.color = new Color(0.12f, 0.12f, 0.14f);
            t.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }

        private static Transform Find(Transform root, string name)
        {
            return root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
        }

        private static Bounds Part(GameObject tile, string name)
        {
            return Find(tile.transform, name).GetComponent<MeshRenderer>().bounds;
        }

        private static Bounds Union(MeshRenderer[] renderers)
        {
            Bounds b = renderers[0].bounds;
            foreach (MeshRenderer r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        private static void Compare(StringBuilder log, string what, float measured, float estimate)
        {
            log.AppendLine(what + ": measured " + F(measured) + "  (estimate " + F(estimate) + ")  " + Verdict(Mathf.Abs(measured - estimate)));
        }

        private static string Verdict(float error) { return error <= 0.002f ? "MATCH" : "DIFFERS"; }
        private static string F(float v) { return (Mathf.Abs(v) < 0.00005f ? 0f : v).ToString("0.0000"); }
        private static string V(Vector3 v) { return "(" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + ")"; }
        private static string Range(Bounds b) { return "x " + F(b.min.x) + ".." + F(b.max.x) + "  y " + F(b.min.y) + ".." + F(b.max.y) + "  z " + F(b.min.z) + ".." + F(b.max.z); }
    }
}
