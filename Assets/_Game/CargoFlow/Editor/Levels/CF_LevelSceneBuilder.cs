using System;
using System.Collections.Generic;
using System.Linq;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CargoFlow.EditorTools
{
    /// <summary>
    /// Builds the scenes of the levels from 05 on (chapter 1's last four and every level written as data in
    /// <see cref="AuthoredLevels"/>) from their level data, starting each from a copy of the
    /// diverter test room (factory, light, scanner, one source machine, two receivers, the framed camera). The machines
    /// are moved, turned, copied or removed to stand where the level's sources, docks and scanner belt are; every parcel
    /// in the manifest gets its own scene object waiting at its source; the bench component is replaced by a
    /// LevelSelection. The machines' models are not changed, only placed. The test room is only read.
    /// Menu: CargoFlow ▸ Levels ▸ Build Level Scenes (05 onwards), or one chapter. Rebuilding replaces those scene files
    /// and puts them in the build. Boards wider than the room's 5 x 5 are fitted by <see cref="FitBoard"/>.
    /// </summary>
    public static class CF_LevelSceneBuilder
    {
        public const string BaseScene = "Assets/_Game/CargoFlow/Scenes/Dev/CargoFlowDiverterTest.unity";
        public const string Folder = "Assets/_Game/CargoFlow/Scenes/Levels";

        private const string SourceMachine = "PARCEL SOURCE MACHINE", Scanner = "PF_CF_ParcelScanner_v002";
        private const string Receiver = "CF_DestinationReceiver_v001", ReceiverB = "CF_DestinationReceiver_v001_B";
        private const float ReceiverInset = 0.01f;  // the receiver model stands this far towards its open side
        private const float Emergence = 0.63f;      // how far ahead of a source's centre a waiting parcel is drawn

        /// <summary>The levels this builder makes, with the scene each is played in.</summary>
        public static readonly LevelId[] Levels =
            new[] { LevelId.Level05TwoDoors, LevelId.Level06SideRoad, LevelId.Level07SortItOut, LevelId.Level08RushHour }
                .Concat(AuthoredLevels.Specs.Select(s => s.Level)).ToArray();

        public static string ScenePath(LevelId level)
        {
            LevelCatalogue.Entry entry = LevelCatalogue.Levels.First(e => e.Level == level);
            return Folder + "/" + entry.Scene + ".unity";
        }

        [MenuItem("CargoFlow/Levels/Build Level Scenes (05 onwards)")]
        public static void BuildMenu() { Debug.Log("[Cargo Flow] " + BuildAll()); }

        /// <summary>Builds only the levels written as data (chapters 2 and 3), leaving 05–08 as they are.</summary>
        public static string BuildAuthored()
        {
            if (EditorApplication.isPlaying) return "Stop Play Mode first.";
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game/CargoFlow/Scenes", "Levels");
            var report = new List<string>();
            foreach (LevelSpec spec in AuthoredLevels.Specs) report.Add(Build(spec.Level));
            AddToBuild();
            return string.Join("; ", report);
        }

        [MenuItem("CargoFlow/Levels/Build Chapter 4 Scenes (The Big Floor)")]
        public static void BuildChapterFourMenu() { Debug.Log("[Cargo Flow] " + BuildChapter(4)); }

        /// <summary>Builds only one chapter's authored levels, leaving every other scene as it is.</summary>
        public static string BuildChapter(int chapter)
        {
            if (EditorApplication.isPlaying) return "Stop Play Mode first.";
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game/CargoFlow/Scenes", "Levels");
            var report = new List<string>();
            foreach (LevelSpec spec in AuthoredLevels.Specs.Where(s => s.Chapter == chapter)) report.Add(Build(spec.Level));
            AddToBuild();
            return string.Join("; ", report);
        }

        public static string BuildAll()
        {
            if (EditorApplication.isPlaying) return "Stop Play Mode first.";
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game/CargoFlow/Scenes", "Levels");
            var report = new List<string>();
            foreach (LevelId level in Levels) report.Add(Build(level));
            AddToBuild();
            return string.Join("; ", report);
        }

        public static string Build(LevelId level)
        {
            string path = ScenePath(level);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null && !AssetDatabase.DeleteAsset(path))
                return "Could not replace " + path;
            if (!AssetDatabase.CopyAsset(BaseScene, path)) return "Could not copy " + BaseScene;

            Scene active = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene); // copies are made in the scene being built
                Dress(scene, level);
                bool saved = EditorSceneManager.SaveScene(scene);
                return level + (saved ? " built" : " NOT saved");
            }
            finally
            {
                if (active.IsValid()) SceneManager.SetActiveScene(active);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void Dress(Scene scene, LevelId level)
        {
            LevelDefinition definition = LevelDefinition.Of(level);
            PlanSetup setup = definition.CreatePlan().Setup;
            BoardState start = definition.CreateStartState(definition.CreatePlan().ToLayout());

            GameObject[] roots = scene.GetRootGameObjects();
            GameObject board = roots.Single(r => r.name == "CargoFlowPrototype");
            Transform markers = board.transform.Find("Level");
            FitBoard(board.transform, roots, setup.Width, setup.Height);

            // mergers wear the owner's merger model (the test room has no merger, so its slot is empty)
            UseMergerArt(board);

            // the board plays this level, not a bench case
            Object.DestroyImmediate(board.GetComponent<DiverterTestBench>());
            var selection = board.AddComponent<LevelSelection>();
            var serialized = new SerializedObject(selection);
            serialized.FindProperty("level").intValue = (int)level;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // the room's own machines, found before any is copied or removed
            GameObject machine = roots.Single(r => r.name == SourceMachine);
            Transform scanner = roots.Single(r => r.name == Scanner).transform;
            var receivers = new List<Transform> { roots.Single(r => r.name == Receiver).transform, roots.Single(r => r.name == ReceiverB).transform };

            // ---- sources: the machine, its marker and anchor, then a parcel object for each manifest entry ----
            Transform sourceMarker = markers.Find("Source_A");
            Transform parcelTemplate = markers.Find("Parcel_PARCEL_001");
            var sourceMachines = new List<Transform>();
            var sourceMarkers = new Dictionary<GridPos, Transform>();
            for (int i = 0; i < setup.Sources.Count; i++)
            {
                SourceConfig source = setup.Sources[i];
                Transform m = i == 0 ? machine.transform : Object.Instantiate(machine).transform;
                m.name = i == 0 ? SourceMachine : SourceMachine + " (" + Letter(i) + ")";
                Transform marker = i == 0 ? sourceMarker : Object.Instantiate(sourceMarker, markers).transform;
                marker.name = "Source_" + Letter(i);
                PlaceSource(m, marker, source);
                sourceMachines.Add(m);
                sourceMarkers[source.Position] = marker;
            }

            parcelTemplate.name = "ParcelTemplate";
            foreach (ParcelState parcel in start.Parcels.OrderBy(p => p.Sequence))
            {
                Transform copy = Object.Instantiate(parcelTemplate, markers);
                copy.name = "Parcel_" + parcel.Id;
                Transform marker = sourceMarkers[parcel.Position];
                copy.SetPositionAndRotation(new Vector3(marker.position.x, parcelTemplate.position.y, marker.position.z), marker.rotation);
                var emergence = new SerializedObject(copy.GetComponent<SourceEmergence>());
                emergence.FindProperty("art").objectReferenceValue = copy.Find("PF_CF_Parcel");
                emergence.FindProperty("source").objectReferenceValue = marker;
                emergence.FindProperty("anchor").objectReferenceValue = marker.Find("ParcelEmergence");
                emergence.ApplyModifiedPropertiesWithoutUndo();
            }
            Object.DestroyImmediate(parcelTemplate.gameObject);

            // ---- docks: a receiver and a marker for each ----
            var dockMarkers = new List<Transform> { markers.Find("Dock_DEPOT_A"), markers.Find("Dock_DEPOT_A_B") };
            var named = new Dictionary<string, int>();
            for (int i = 0; i < Math.Max(setup.Docks.Count, receivers.Count); i++)
            {
                if (i >= setup.Docks.Count)
                {
                    Object.DestroyImmediate(receivers[i].gameObject);
                    Object.DestroyImmediate(dockMarkers[i].gameObject);
                    continue;
                }
                if (i >= receivers.Count)
                {
                    receivers.Add(Object.Instantiate(receivers[0].gameObject).transform);
                    dockMarkers.Add(Object.Instantiate(dockMarkers[0], markers));
                }
                DockConfig dock = setup.Docks[i];
                named.TryGetValue(dock.DestinationId, out int seen);
                named[dock.DestinationId] = seen + 1;
                receivers[i].name = i == 0 ? Receiver : Receiver + "_" + Letter(i);
                dockMarkers[i].name = "Dock_" + dock.DestinationId + (seen == 0 ? string.Empty : "_" + Letter(seen));
                PlaceDock(receivers[i], dockMarkers[i], dock);
            }
            receivers.RemoveRange(setup.Docks.Count, receivers.Count - setup.Docks.Count);

            // ---- the scanner on its fixed belt, turned to the belt's way ----
            BeltCell scanned = setup.FixedBelts.FirstOrDefault(b => b.Kind == PieceKind.Straight && IsScannerCell(level, b.Position));
            if (scanned != null)
            {
                bool northSouth = scanned.Entry == Side.North || scanned.Entry == Side.South;
                scanner.SetPositionAndRotation(new Vector3(scanned.Position.X, scanner.position.y, scanned.Position.Y),
                    Quaternion.Euler(0f, northSouth ? 90f : 0f, 0f));
            }
            else scanner.gameObject.SetActive(false);

            // ---- the lamps of every machine, and the camera keeps them all in view ----
            var indicators = new SerializedObject(board.GetComponent<MachineIndicators>());
            indicators.FindProperty("sourceMachine").objectReferenceValue = sourceMachines[0];
            indicators.FindProperty("receiver").objectReferenceValue = receivers[0];
            indicators.FindProperty("scanner").objectReferenceValue = scanned != null ? scanner : null;
            SetArray(indicators.FindProperty("otherSources"), sourceMachines.Skip(1));
            SetArray(indicators.FindProperty("otherReceivers"), receivers.Skip(1));
            // the source bulb set in the room is the first machine's own; copies find theirs by name
            indicators.ApplyModifiedPropertiesWithoutUndo();

            var framing = Object.FindObjectsByType<BoardCameraFraming>(FindObjectsSortMode.None).FirstOrDefault(f => f.gameObject.scene == scene);
            if (framing != null)
            {
                var frame = new SerializedObject(framing);
                SerializedProperty mustSee = frame.FindProperty("mustSee");
                var seen = new List<Transform>();
                for (int i = 0; i < mustSee.arraySize; i++)
                {
                    var t = mustSee.GetArrayElementAtIndex(i).objectReferenceValue as Transform;
                    if (t != null && !seen.Contains(t)) seen.Add(t);
                }
                foreach (Transform t in sourceMachines.Concat(receivers)) if (!seen.Contains(t)) seen.Add(t);
                SetArray(mustSee, seen);
                frame.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>The merger prefab built from the owner's CF_Merger_v001.fbx (used unchanged).</summary>
        public const string MergerPrefabPath = "Assets/_Game/CargoFlow/Prefabs/PF_CF_Merger.prefab";

        /// <summary>
        /// Puts the merger art on the board's <see cref="ConveyorVisualSet"/> when its slot is empty, so mergers are drawn
        /// with CF_Merger_v001 instead of the procedural stand-in. Returns true when the slot was changed.
        /// </summary>
        public static bool UseMergerArt(GameObject board)
        {
            var visuals = board != null ? board.GetComponent<ConveyorVisualSet>() : null;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MergerPrefabPath);
            if (visuals == null || prefab == null || visuals.MergerPrefab == prefab) return false;
            var set = new SerializedObject(visuals);
            set.FindProperty("mergerPrefab").objectReferenceValue = prefab;
            set.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        /// <summary>
        /// Gives every level scene that is already built the merger art, without rebuilding it (only that one slot
        /// changes). Menu: CargoFlow ▸ Levels ▸ Use Merger Art In Level Scenes.
        /// </summary>
        [MenuItem("CargoFlow/Levels/Use Merger Art In Level Scenes")]
        public static void UseMergerArtMenu() { Debug.Log("[Cargo Flow] " + UseMergerArtInLevelScenes()); }

        public static string UseMergerArtInLevelScenes()
        {
            if (EditorApplication.isPlaying) return "Stop Play Mode first.";
            var report = new List<string>();
            Scene active = SceneManager.GetActiveScene();
            foreach (LevelId level in Levels)
            {
                string path = ScenePath(level);
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) { report.Add(level + " missing"); continue; }
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    GameObject board = scene.GetRootGameObjects().FirstOrDefault(r => r.name == "CargoFlowPrototype");
                    if (!UseMergerArt(board)) { report.Add(level + " unchanged"); continue; }
                    EditorSceneManager.MarkSceneDirty(scene);
                    report.Add(level + (EditorSceneManager.SaveScene(scene) ? " merger art" : " NOT saved"));
                }
                finally
                {
                    if (active.IsValid() && scene != active) EditorSceneManager.CloseScene(scene, true);
                }
            }
            return string.Join("; ", report);
        }

        /// <summary>The test room is made for a 5 x 5 board.</summary>
        public const int RoomBoard = 5;

        /// <summary>
        /// Sizes the board to the level: a floor tile per cell, the floor surface, the (hidden) tray and rims the camera
        /// frames, and the table under it; a wider board moves the room so the board stays in the middle of its floor.
        /// A 5 x 5 level is left exactly as the test room has it.
        /// </summary>
        public static void FitBoard(Transform board, GameObject[] roots, int width, int height)
        {
            if (width == RoomBoard && height == RoomBoard) return;
            float cx = (width - 1) * 0.5f, cz = (height - 1) * 0.5f;

            Transform cells = board.Find("Board/Cells");
            Transform template = cells.Find("Cell_0_0");
            var keep = new HashSet<Transform>();
            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    string name = "Cell_" + x + "_" + y;
                    Transform cell = cells.Find(name);
                    if (cell == null)
                    {
                        cell = Object.Instantiate(template.gameObject, cells).transform;
                        cell.name = name;
                    }
                    cell.localPosition = new Vector3(x, template.localPosition.y, y);
                    keep.Add(cell);
                }
            }
            foreach (Transform cell in cells.Cast<Transform>().ToList())
                if (!keep.Contains(cell)) Object.DestroyImmediate(cell.gameObject);

            Transform floor = board.Find("Board/FloorSurface");
            if (floor != null)
            {
                floor.localPosition = new Vector3(cx, floor.localPosition.y, cz);
                floor.localScale = new Vector3(width, floor.localScale.y, height);
            }

            Transform environment = board.Find("Environment");
            Fit(environment.Find("Table"), cx, cz, width + 5f, height + 5f);
            Fit(environment.Find("TrayBase"), cx, cz, width + 0.2f, height + 0.2f);
            Place(environment.Find("Rim_North"), cx, height - 1 + 0.65f, width + 0.6f, null);
            Place(environment.Find("Rim_South"), cx, -0.65f, width + 0.6f, null);
            Place(environment.Find("Rim_East"), width - 1 + 0.65f, cz, null, height);
            Place(environment.Find("Rim_West"), -0.65f, cz, null, height);

            // the room (walls, windows, shelves) is centred on the bigger board
            var shift = new Vector3(cx - (RoomBoard - 1) * 0.5f, 0f, cz - (RoomBoard - 1) * 0.5f);
            foreach (GameObject root in roots.Where(r => r.name == "factory_v2")) root.transform.position += shift;
        }

        private static void Fit(Transform t, float x, float z, float sizeX, float sizeZ)
        {
            if (t == null) return;
            t.localPosition = new Vector3(x, t.localPosition.y, z);
            t.localScale = new Vector3(sizeX, t.localScale.y, sizeZ);
        }

        private static void Place(Transform t, float x, float z, float? sizeX, float? sizeZ)
        {
            if (t == null) return;
            t.localPosition = new Vector3(x, t.localPosition.y, z);
            t.localScale = new Vector3(sizeX ?? t.localScale.x, t.localScale.y, sizeZ ?? t.localScale.z);
        }

        // the scanner stands on the level's documented scanner cell
        private static bool IsScannerCell(LevelId level, GridPos cell)
        {
            switch (level)
            {
                case LevelId.Level05TwoDoors: return cell == Level05_TwoDoors.ScannerCell;
                case LevelId.Level06SideRoad: return cell == Level06_SideRoad.ScannerCell;
                case LevelId.Level07SortItOut: return cell == Level07_SortItOut.ScannerCell;
                case LevelId.Level08RushHour: return cell == Level08_RushHour.ScannerCell;
                default: return AuthoredLevels.Spec(level)?.Scanner == cell;
            }
        }

        /// <summary>The turn a source machine (modelled sending East) needs to send its parcels out of this side.</summary>
        public static Quaternion SourceTurn(Side output) { return Quaternion.Euler(0f, ((int)output - (int)Side.East) * 90f, 0f); }

        /// <summary>The turn a receiver (modelled open to the West) needs to be entered by this side.</summary>
        public static Quaternion ReceiverTurn(Side entry) { return Quaternion.Euler(0f, ((int)entry + 1) % 4 * 90f, 0f); }

        private static void PlaceSource(Transform machine, Transform marker, SourceConfig source)
        {
            var cell = new Vector3(source.Position.X, 0f, source.Position.Y);
            Quaternion turn = SourceTurn(source.Output);
            machine.SetPositionAndRotation(new Vector3(cell.x, machine.position.y, cell.z), turn);
            marker.SetPositionAndRotation(cell, turn);
            Transform anchor = marker.Find("ParcelEmergence");
            if (anchor != null) anchor.position = new Vector3(cell.x, anchor.position.y, cell.z) + turn * Vector3.right * Emergence;
        }

        private static void PlaceDock(Transform receiver, Transform marker, DockConfig dock)
        {
            var cell = new Vector3(dock.Position.X, 0f, dock.Position.Y);
            Quaternion turn = ReceiverTurn(dock.Entry);
            receiver.SetPositionAndRotation(new Vector3(cell.x, receiver.position.y, cell.z) + turn * Vector3.left * ReceiverInset, turn);
            marker.SetPositionAndRotation(cell, turn);
        }

        private static void SetArray(SerializedProperty array, IEnumerable<Transform> items)
        {
            List<Transform> list = items.ToList();
            array.arraySize = list.Count;
            for (int i = 0; i < list.Count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
        }

        private static string Letter(int index) { return ((char)('A' + index)).ToString(); }

        private static void AddToBuild()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            int after = scenes.FindLastIndex(s => s.path.EndsWith("CargoFlowCrossJunctionLevel.unity", StringComparison.Ordinal));
            foreach (LevelId level in Levels)
            {
                string path = ScenePath(level);
                if (scenes.Any(s => s.path == path)) { after = scenes.FindIndex(s => s.path == path); continue; }
                after = after < 0 ? scenes.Count : after + 1;
                scenes.Insert(Math.Min(after, scenes.Count), new EditorBuildSettingsScene(path, true));
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
