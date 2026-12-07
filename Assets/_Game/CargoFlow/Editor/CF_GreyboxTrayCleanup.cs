using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CargoFlow.EditorTools
{
    /// <summary>
    /// Hides the greybox leftovers in the factory-floor scenes: the cardboard tray (base and four rim bars, the square
    /// border on the floor) and the terracotta source plinth under the Source Machine. Objects are deactivated, not
    /// deleted, so the change is reversible and code that reads materials from them keeps working. Only scenes whose
    /// root has a BoardPresentationStyle (the continuous-floor presentation) are touched.
    /// </summary>
    public static class CF_GreyboxTrayCleanup
    {
        public static readonly string[] FactoryScenes =
        {
            "Assets/_Game/CargoFlow/Scenes/Dev/CargoFlowPrototype_LifecycleTest.unity",
            "Assets/_Game/CargoFlow/Scenes/Dev/CargoFlowCornerLevel.unity",
            "Assets/_Game/CargoFlow/Scenes/Dev/CargoFlowTJunctionLevel.unity",
            "Assets/_Game/CargoFlow/Scenes/Dev/CargoFlowCrossJunctionLevel.unity",
            "Assets/_Game/CargoFlow/Scenes/Dev/CargoFlowDiverterTest.unity",
            "Assets/_Game/CargoFlow/Scenes/Dev/CargoFlowMergerTest.unity",
        };

        private static readonly string[] TrayParts = { "TrayBase", "Rim_North", "Rim_South", "Rim_East", "Rim_West" };

        [MenuItem("CargoFlow/Presentation/Hide Greybox Tray In Factory Scenes")]
        private static void HideInAllFactoryScenes()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string active = SceneManager.GetActiveScene().path;
            int changed = 0;
            foreach (string path in FactoryScenes)
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                if (Apply(scene))
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    changed++;
                }
            }
            if (!string.IsNullOrEmpty(active)) EditorSceneManager.OpenScene(active, OpenSceneMode.Single);
            Debug.Log("[Cargo Flow] Greybox tray hidden in " + changed + " factory scene(s).");
        }

        /// <summary>Returns true if anything in the scene changed.</summary>
        public static bool Apply(Scene scene)
        {
            bool changed = false;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name != "CargoFlowPrototype" || root.GetComponent("BoardPresentationStyle") == null) continue;
                Transform environment = root.transform.Find("Environment");
                if (environment != null)
                {
                    foreach (string part in TrayParts)
                    {
                        Transform t = environment.Find(part);
                        if (t == null || !t.gameObject.activeSelf) continue;
                        t.gameObject.SetActive(false);
                        changed = true;
                    }
                }
                Transform cells = root.transform.Find("Board/Cells");
                if (cells != null)
                {
                    foreach (Transform cell in cells)
                    {
                        var renderer = cell.GetComponent<Renderer>();
                        if (renderer == null || !renderer.enabled) continue;
                        renderer.enabled = false; // the GameObject stays: its material feeds the failure markers
                        changed = true;
                    }
                }
                changed |= MergeFloors(scene, root);
            }
            return changed;
        }

        // The board's own FloorSurface slab sat above the factory's concrete and read as a raised square. Lift the
        // factory so its slab top is the belt deck height, then hide the board slab: one continuous floor.
        private static bool MergeFloors(Scene scene, GameObject boardRoot)
        {
            Transform surface = boardRoot.transform.Find("Board/FloorSurface");
            var surfaceRenderer = surface != null ? surface.GetComponent<Renderer>() : null;
            var style = boardRoot.GetComponent("BoardPresentationStyle");
            if (surfaceRenderer == null || style == null) return false;
            float deck = new SerializedObject(style).FindProperty("floorHeight").floatValue;

            bool changed = false;
            foreach (GameObject other in scene.GetRootGameObjects())
            {
                Transform slab = FindDeep(other.transform, "CF_Depot_FloorSlab");
                var slabRenderer = slab != null ? slab.GetComponent<Renderer>() : null;
                if (slabRenderer == null) continue;
                float lift = deck - slabRenderer.bounds.max.y;
                if (Mathf.Abs(lift) > 0.0005f)
                {
                    other.transform.position += new Vector3(0f, lift, 0f);
                    changed = true;
                }
                if (surfaceRenderer.enabled)
                {
                    surfaceRenderer.enabled = false;
                    changed = true;
                }
                // The slab's joint lines cut the play area into big squares; draw them in the concrete material instead.
                // This is a scene override on the instance; the factory asset keeps its joints.
                Material[] materials = slabRenderer.sharedMaterials;
                Material concrete = null;
                foreach (Material m in materials)
                    if (m != null && m.name.Contains("FloorConcrete")) concrete = m;
                for (int i = 0; i < materials.Length && concrete != null; i++)
                {
                    if (materials[i] == null || !materials[i].name.Contains("FloorJoint")) continue;
                    materials[i] = concrete;
                    changed = true;
                }
                slabRenderer.sharedMaterials = materials;
                break;
            }
            return changed;
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            foreach (Transform child in parent)
            {
                Transform found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
