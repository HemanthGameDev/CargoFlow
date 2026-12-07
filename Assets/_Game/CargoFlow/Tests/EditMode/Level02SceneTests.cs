using System.Collections.Generic;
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
using UnityEngine.UI;
using PlayMode = CargoFlow.Gameplay.PlayMode;

namespace CargoFlow.Tests
{
    /// <summary>
    /// The saved Level 02 scene: what it holds, the belts it draws, the solved run through both corners with the machine
    /// lamps, parcel clearance, and the corner HUD. Previews and lost parcels are in Level02BuilderTests.cs.
    /// </summary>
    public partial class Level02SceneTests
    {
        private const string Level02Scene = "Assets/_Game/CargoFlow/Scenes/Dev/CargoFlowCornerLevel.unity";
        private const string Level01Scene = "Assets/_Game/CargoFlow/Scenes/Dev/CargoFlowPrototype_LifecycleTest.unity";

        private Scene _scene;
        private Transform _board, _scanner, _receiver, _parcel, _art;
        private PlanSession _session;
        private PlanBoardView _view;
        private RunController _run;
        private MachineIndicators _lamps;
        private CF_BeltScrollDriver _belt;
        private readonly List<GameObject> _made = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            _scene = EditorSceneManager.OpenPreviewScene(Level02Scene);
            Dictionary<string, Transform> roots = Roots(_scene);
            _board = roots["CargoFlowPrototype"];
            _scanner = roots["PF_CF_ParcelScanner_v002"];
            _receiver = roots["CF_DestinationReceiver_v001"];
            _parcel = _board.Find("Level/Parcel_PARCEL_001");
            _art = _parcel.Find("PF_CF_Parcel");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _made) Object.DestroyImmediate(go);
            _made.Clear();
            EditorSceneManager.ClosePreviewScene(_scene);
        }

        private static Dictionary<string, Transform> Roots(Scene scene)
        {
            var roots = new Dictionary<string, Transform>();
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.activeSelf) roots[root.name] = root.transform;
            return roots;
        }

        private void Wire(BoardPresentationStyle style = null)
        {
            LevelDefinition level = LevelDefinition.Of(_board.GetComponent<LevelSelection>().Level);
            _session = new PlanSession(level.CreatePlan());
            _view = _board.gameObject.AddComponent<PlanBoardView>();
            _view.Init(_session, _board, null, null, null, _board.GetComponent<ConveyorVisualSet>(), style);
            var input = _board.gameObject.AddComponent<PlanInputController>();
            // a driver of its own with no material, so that the test writes nothing into the shared belt material
            var driver = new GameObject("TestBeltDriver");
            SceneManager.MoveGameObjectToScene(driver, _scene);
            _belt = driver.AddComponent<CF_BeltScrollDriver>();
            _run = _board.gameObject.AddComponent<RunController>();
            _run.Init(_session, _view, input, _board, null, new[] { level.ParcelId }, _belt, level);
            _parcel.GetComponent<SourceEmergence>().Init(_run);
            _lamps = _board.GetComponent<MachineIndicators>();
            _lamps.Init(_run);
        }

        private void Advance(float seconds)
        {
            for (float t = 0f; t < seconds - 0.001f; t += 0.01f) _run.Advance(0.01f);
        }

        private string Lamps()
        {
            return (_lamps.SourceActive ? "G" : "R") + (_lamps.ScannerActive ? "G" : "R") + (_lamps.ReceiverActive ? "G" : "R");
        }

        private Transform Tile(int x, int y)
        {
            Transform belt = _board.Find("PlayerBelts/Belt_" + x + "_" + y);
            Assert.IsNotNull(belt, "no belt drawn at " + x + "," + y);
            return belt.GetChild(0);
        }

        [Test]
        public void SavedScene_IsDressedForLevel02()
        {
            Assert.AreEqual(LevelId.Level02FirstTurn, _board.GetComponent<LevelSelection>().Level);
            Assert.AreEqual(new Vector3(3.99f, 0f, 4f), _receiver.position);
            Assert.AreEqual(new Vector3(3.945f, 0f, 4f), _board.Find("Level/Dock_DEPOT_A/ParcelRest").position);
            Assert.AreEqual(new Vector3(2f, 0.048f, 2f), _scanner.position);
            Assert.AreEqual("Assets/_Game/CargoFlow/Prefabs/PF_CF_ParcelScanner_v002.prefab",
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(_scanner.gameObject));
            ConveyorVisualSet visuals = _board.GetComponent<ConveyorVisualSet>();
            Assert.AreEqual("PF_CF_StraightBelt", visuals.StraightBeltPrefab.name);
            Assert.AreEqual("PF_CF_Corner90", visuals.CornerBeltPrefab.name);
        }

        [Test]
        public void Level01Scene_IsStillLevel01()
        {
            Scene other = EditorSceneManager.OpenPreviewScene(Level01Scene);
            try
            {
                Dictionary<string, Transform> roots = Roots(other);
                Assert.IsNull(roots["CargoFlowPrototype"].GetComponent<LevelSelection>());
                Assert.AreEqual(new Vector3(3.99f, 0f, 2.02f), roots["CF_DestinationReceiver_v001"].position);
                Assert.AreEqual(2f, roots["CargoFlowPrototype"].Find("Level/Dock_DEPOT_A").position.z);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(other);
            }
        }

        [Test]
        public void EmptyBoard_DrawsOnlyTheScannersBelt()
        {
            Wire();
            Transform belts = _board.Find("PlayerBelts");
            Assert.AreEqual(1, belts.childCount);
            Assert.AreEqual("PF_CF_StraightBelt", Tile(2, 2).name);
        }

        [Test]
        public void SolvedBoard_DrawsTheRealPieces_WithDecksLevel_AndBothCornersMountedForTheirDirection()
        {
            Wire();
            CornerPlacementTests.Solve(_session);
            Assert.AreEqual(5, _board.Find("PlayerBelts").childCount);
            Assert.AreEqual("PF_CF_StraightBelt", Tile(1, 2).name);
            Assert.AreEqual("PF_CF_StraightBelt", Tile(3, 3).name);
            Assert.AreEqual(270f, Mathf.Repeat(Tile(3, 3).eulerAngles.y, 360f), 0.01f, "the straight travels north");
            foreach (var corner in new[] { new { Y = 2, Entry = Side.West, Exit = Side.North }, new { Y = 4, Entry = Side.South, Exit = Side.East } })
            {
                Transform tile = Tile(3, corner.Y);
                Assert.AreEqual("PF_CF_Corner90", tile.name);
                float yaw;
                bool reversed;
                CornerBeltVisual.TryGetPlacement(corner.Entry, corner.Exit, out yaw, out reversed);
                Assert.AreEqual(corner.Y == 4, reversed, "the second corner is travelled against its art");
                foreach (Renderer renderer in tile.GetComponentsInChildren<Renderer>())
                {
                    if (renderer.name != "CF_CornerBeltTop") continue;
                    var block = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(block);
                    Assert.AreEqual(reversed ? -1f : 1f, block.GetVector("_BaseMap_ST").x);
                }
            }
            foreach (Renderer renderer in _board.Find("PlayerBelts").GetComponentsInChildren<Renderer>())
                if (renderer.name == "CF_BeltTop" || renderer.name == "CF_CornerBeltTop")
                    Assert.AreEqual(0f, renderer.bounds.max.y, 0.0005f, renderer.name);
        }

        [Test]
        public void Run_CarriesTheParcelThroughScannerAndBothCorners_ToTheReceiver()
        {
            Wire();
            CornerPlacementTests.Solve(_session);
            Assert.AreEqual(0.63f, _art.position.x, 1e-4f);
            Assert.AreEqual("GRR", Lamps());
            _run.StartRun();
            Assert.AreEqual(PlayMode.Run, _run.Mode);

            string timeline = "GRR";
            Vector3 last = _art.position;
            Quaternion turned = _art.rotation;
            bool arc1 = false, arc2 = false;
            for (int i = 0; i < 700 && !_run.ResultVisible; i++)
            {
                _run.Advance(0.01f);
                Vector3 p = _art.position;
                Assert.Less(Vector3.Distance(last, p), 0.05f, "jump at " + p);
                Assert.Less(Quaternion.Angle(turned, _art.rotation), 4f, "snap turn at " + p);
                Assert.AreEqual(0f, p.y, 1e-4f);
                // on a corner arc the parcel stays half a cell from the corner it turns about
                if (p.x > 2.55f && p.x < 3f && p.z > 2.05f && p.z < 2.45f)
                {
                    arc1 = true;
                    Assert.AreEqual(0.5f, Vector2.Distance(new Vector2(p.x, p.z), new Vector2(2.5f, 2.5f)), 0.001f);
                }
                if (p.z > 3.55f && p.z < 3.95f && p.x < 3.45f)
                {
                    arc2 = true;
                    Assert.AreEqual(0.5f, Vector2.Distance(new Vector2(p.x, p.z), new Vector2(3.5f, 3.5f)), 0.001f);
                }
                last = p;
                turned = _art.rotation;
                if (!timeline.EndsWith(Lamps())) timeline += " " + Lamps();
            }
            Assert.IsTrue(arc1, "first corner");
            Assert.IsTrue(arc2, "second corner");
            Assert.AreEqual(RunState.Won, _run.Session.State);
            Assert.AreEqual(6, _run.Session.CurrentState.Tick);
            Assert.AreEqual("GRR RRR RGR RRR RRG", timeline);
            Assert.AreEqual(3.945f, _parcel.position.x, 1e-3f);
            Assert.AreEqual(4f, _parcel.position.z, 1e-3f);
            Assert.AreEqual(0f, Quaternion.Angle(Quaternion.identity, _parcel.rotation), 0.1f, "delivered facing east");
        }

        [TestCase(1.95f)] // on the first corner
        [TestCase(3.25f)] // on the second
        public void PauseResumeStopAndRunAgain_ThroughACorner(float after)
        {
            Wire();
            CornerPlacementTests.Solve(_session);
            _run.StartRun();
            Advance(after);
            _run.TogglePause();
            Vector3 held = _parcel.position;
            Quaternion rotation = _parcel.rotation;
            Assert.Greater(Quaternion.Angle(Quaternion.identity, rotation), 5f, "mid turn");
            Assert.Less(Quaternion.Angle(Quaternion.identity, rotation), 85f, "mid turn");
            Advance(3f);
            Assert.AreEqual(held, _parcel.position);
            Assert.AreEqual(rotation, _parcel.rotation);
            _run.TogglePause();
            _run.Advance(0.01f);
            Assert.Less(Vector3.Distance(held, _parcel.position), 0.05f);

            _run.StopToPlan();
            Assert.AreEqual(PlayMode.Plan, _run.Mode);
            Assert.AreEqual(new Vector3(0f, 0f, 2f), _parcel.position);
            Assert.AreEqual(Quaternion.identity, _parcel.rotation);
            Assert.AreEqual("GRR", Lamps());
            Assert.AreEqual(4, _session.Plan.PlacedCount, "Stop keeps the route");

            _run.StartRun();
            Advance(after);
            _run.RunAgain();
            Assert.AreEqual(new Vector3(0f, 0f, 2f), _parcel.position);
            Advance(5f);
            Assert.AreEqual(RunState.Won, _run.Session.State);
            Assert.AreEqual("RRG", Lamps());
        }

        [Test]
        public void ParcelNeverCutsTheMachines_AlongTheWholeRoute()
        {
            Wire();
            CornerPlacementTests.Solve(_session);
            var obstacles = new List<Vector3>();
            AddTriangles(_scanner, obstacles);
            AddTriangles(_receiver, obstacles);
            AddTriangles(_board.Find("PlayerBelts"), obstacles);
            Bounds art = new Bounds();
            bool first = true;
            foreach (MeshFilter filter in _art.GetComponentsInChildren<MeshFilter>())
                foreach (Vector3 v in filter.sharedMesh.vertices)
                {
                    Vector3 p = _art.InverseTransformPoint(filter.transform.TransformPoint(v));
                    if (first) art = new Bounds(p, Vector3.zero); else art.Encapsulate(p);
                    first = false;
                }
            art.Expand(-0.002f);

            _run.StartRun();
            for (int i = 0; i < 1000 && !_run.ResultVisible; i++)
            {
                _run.Advance(0.008f);
                Matrix4x4 toParcel = _art.worldToLocalMatrix;
                Vector3 at = _art.position;
                for (int t = 0; t < obstacles.Count; t += 3)
                {
                    if ((obstacles[t] - at).sqrMagnitude > 2f) continue;
                    if (Overlaps(art, toParcel.MultiplyPoint3x4(obstacles[t]), toParcel.MultiplyPoint3x4(obstacles[t + 1]),
                            toParcel.MultiplyPoint3x4(obstacles[t + 2])))
                        Assert.Fail("parcel cuts geometry at " + at.ToString("F3"));
                }
            }
            Assert.AreEqual(RunState.Won, _run.Session.State);
        }

        private static void AddTriangles(Transform root, List<Vector3> into)
        {
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>())
            {
                Vector3[] vertices = filter.sharedMesh.vertices;
                foreach (int index in filter.sharedMesh.triangles) into.Add(filter.transform.TransformPoint(vertices[index]));
            }
        }

        // Separating axes: a triangle against an axis-aligned box.
        private static bool Overlaps(Bounds box, Vector3 a, Vector3 b, Vector3 c)
        {
            a -= box.center;
            b -= box.center;
            c -= box.center;
            Vector3 h = box.extents;
            Vector3[] edges = { b - a, c - b, a - c };
            var axes = new List<Vector3> { Vector3.right, Vector3.up, Vector3.forward, Vector3.Cross(edges[0], edges[1]) };
            foreach (Vector3 e in edges)
            {
                axes.Add(Vector3.Cross(e, Vector3.right));
                axes.Add(Vector3.Cross(e, Vector3.up));
                axes.Add(Vector3.Cross(e, Vector3.forward));
            }
            foreach (Vector3 axis in axes)
            {
                if (axis.sqrMagnitude < 1e-14f) continue;
                float p = Vector3.Dot(a, axis), q = Vector3.Dot(b, axis), r = Vector3.Dot(c, axis);
                float reach = h.x * Mathf.Abs(axis.x) + h.y * Mathf.Abs(axis.y) + h.z * Mathf.Abs(axis.z);
                if (Mathf.Min(p, Mathf.Min(q, r)) > reach || Mathf.Max(p, Mathf.Max(q, r)) < -reach) return false;
            }
            return true;
        }

        // ---------- HUD ----------

        private PlanHud Hud(PlanSession session)
        {
            var go = new GameObject("Run");
            _made.Add(go);
            PlanHud hud = PlanHud.Create(session, go.AddComponent<RunController>(), Level02_FirstTurn.LevelTitle,
                Level02_FirstTurn.Description, true);
            _made.Add(hud.gameObject);
            return hud;
        }

        private static Rect Pixels(PlanHud hud, string path, int width, int height)
        {
            var corners = new Vector3[4];
            ((RectTransform)hud.transform.Find("SafeArea/" + path)).GetWorldCorners(corners);
            float s = PlanHud.ResponsiveScale(width, height);
            return Rect.MinMaxRect(corners[0].x * s, corners[0].y * s, corners[2].x * s, corners[2].y * s);
        }

        [TestCase(1080, 1920)]
        [TestCase(1080, 2400)]
        [TestCase(1920, 1080)]
        [TestCase(2400, 1080)]
        [TestCase(1536, 2048)]
        public void CornerHud_ButtonsFit_StayLargeEnough_AndDoNotOverlap(int width, int height)
        {
            var session = new PlanSession(new BuildPlan(Level02_FirstTurn.CreateSetup()));
            session.SelectTool(PlanTool.Corner);
            PlanHud hud = Hud(session);
            hud.ApplyLayout(width, height);
            hud.GetComponent<CanvasScaler>().enabled = false;
            hud.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var root = (RectTransform)hud.transform;
            root.localScale = Vector3.one;
            root.position = Vector3.zero;
            root.pivot = Vector2.zero;
            float scale = PlanHud.ResponsiveScale(width, height);
            root.sizeDelta = new Vector2(width / scale, height / scale);
            var safe = (RectTransform)root.Find("SafeArea");
            safe.anchorMin = Vector2.zero;
            safe.anchorMax = Vector2.one;
            safe.offsetMin = safe.offsetMax = Vector2.zero;
            Canvas.ForceUpdateCanvases();

            float minimum = width == 1536 ? 96f : PlanInputController.TouchPixels(0f, width, height) - 0.5f;
            string[] names = { "StraightButton", "CornerButton", "RotateButton", "UndoButton", "ResetButton", "RunButton" };
            Rect tray = Pixels(hud, "Tray", width, height);
            Rect status = Pixels(hud, "Tray/Status", width, height);
            var placed = new List<Rect>();
            foreach (string name in names)
            {
                Rect r = Pixels(hud, "Tray/PlanRow/" + name, width, height);
                Assert.GreaterOrEqual(r.height, minimum, name);
                Assert.GreaterOrEqual(r.width, minimum, name);
                Assert.IsTrue(r.xMin >= tray.xMin - 0.5f && r.xMax <= tray.xMax + 0.5f &&
                              r.yMin >= tray.yMin - 0.5f && r.yMax <= tray.yMax + 0.5f, name + " leaves the tray");
                Assert.IsFalse(r.Overlaps(status), name + " covers the status line");
                foreach (Rect other in placed) Assert.IsFalse(r.Overlaps(other), name + " overlaps another button");
                placed.Add(r);
            }
        }

        [Test]
        public void CornerHud_ShowsInventorySelectionAndOrientation()
        {
            var session = new PlanSession(new BuildPlan(Level02_FirstTurn.CreateSetup()));
            PlanHud hud = Hud(session);
            Transform row = hud.transform.Find("SafeArea/Tray/PlanRow");
            System.Func<string, string> label = name => row.Find(name + "/Label").GetComponent<Text>().text;
            Assert.AreEqual(Level02_FirstTurn.LevelTitle, hud.transform.Find("SafeArea/Header/Title").GetComponent<Text>().text);
            HudAssert.Tile(hud, PlanTool.Straight, "StraightButton", "STRAIGHT", 2);
            HudAssert.Tile(hud, PlanTool.Corner, "CornerButton", "CORNER", 2);
            Assert.IsFalse(row.Find("RotateButton").gameObject.activeSelf);

            row.Find("CornerButton").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual("CORNER", label("CornerButton"));
            Assert.IsTrue(row.Find("CornerButton").GetComponent<Outline>().enabled);
            Assert.IsFalse(row.Find("StraightButton").GetComponent<Outline>().enabled);
            Assert.IsTrue(row.Find("RotateButton").gameObject.activeSelf);
            Assert.AreEqual("ROTATE", label("RotateButton"));
            HudAssert.Enters(hud, PlanTool.Corner, Side.West);
            HudAssert.Leaves(hud, PlanTool.Corner, Side.North);

            row.Find("RotateButton").GetComponent<Button>().onClick.Invoke();
            HudAssert.Enters(hud, PlanTool.Corner, Side.North);
            HudAssert.Leaves(hud, PlanTool.Corner, Side.East);
            for (int i = 0; i < 7; i++) row.Find("RotateButton").GetComponent<Button>().onClick.Invoke();
            session.Tap(new GridPos(3, 2));
            Assert.AreEqual(PlanHud.CountText(1), hud.ToolCount(PlanTool.Corner));
            Assert.IsTrue(HudAssert.Selected(hud, "CornerButton"));
            row.Find("UndoButton").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(PlanHud.CountText(2), hud.ToolCount(PlanTool.Corner));
            Assert.IsTrue(HudAssert.Selected(hud, "CornerButton"));
        }

        [Test]
        public void Level01Hud_HasNoCornerControls()
        {
            PlanHud hud = Hud(new PlanSession(Level01PlanFactory.CreatePlan()));
            Transform row = hud.transform.Find("SafeArea/Tray/PlanRow");
            Assert.IsNull(row.Find("CornerButton"));
            Assert.IsNull(row.Find("RotateButton"));
            HudAssert.Tile(hud, PlanTool.Straight, "StraightButton", "STRAIGHT", 3);
        }
    }
}
