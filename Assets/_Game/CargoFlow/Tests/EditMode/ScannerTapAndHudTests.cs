using System.Collections.Generic;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CargoFlow.Tests
{
    /// <summary>
    /// The saved development scene: tapping the scanner where it is drawn, the minimum touch depth, and the responsive
    /// HUD's layout on portrait and landscape screens.
    /// </summary>
    public class ScannerTapAndHudTests
    {
        private const string DevScene = "Assets/_Game/CargoFlow/Scenes/Dev/CargoFlowPrototype_LifecycleTest.unity";
        private static readonly GridPos ScannerCell = new GridPos(2, 2);
        private static readonly GridPos BehindScanner = new GridPos(2, 3);

        private Scene _scene;
        private Camera _camera;
        private BoardCameraFraming _framing;
        private BoardPresentationStyle _style;
        private CellHitTarget _scanner;
        private Transform _clock;
        private RenderTexture _target;
        private readonly List<GameObject> _made = new List<GameObject>();
        private readonly List<Vector3> _triangles = new List<Vector3>(); // the scanner's real surface, in world space

        [SetUp]
        public void SetUp()
        {
            _scene = EditorSceneManager.OpenPreviewScene(DevScene);
            var targets = new List<CellHitTarget>();
            foreach (GameObject root in _scene.GetRootGameObjects())
            {
                if (!root.activeSelf) continue; // the disabled rollback machines are not part of the game
                targets.AddRange(root.GetComponentsInChildren<CellHitTarget>());
                var framing = root.GetComponentInChildren<BoardCameraFraming>();
                if (framing != null) _framing = framing;
                if (root.name == "CargoFlowPrototype") _style = root.GetComponent<BoardPresentationStyle>();
                foreach (Transform t in root.GetComponentsInChildren<Transform>())
                    if (t.name == "CF_Depot_WallClock") _clock = t;
            }
            Assert.AreEqual(1, targets.Count, "only the scanner has a hit target");
            _scanner = targets[0];
            Assert.AreEqual(96, _scanner.ShellCount, "one baked shell per solid piece of the scanner");
            Assert.AreEqual("PF_CF_ParcelScanner_v002", _scanner.name);
            _camera = _framing.GetComponent<Camera>();
            _triangles.Clear();
            foreach (MeshFilter filter in _scanner.GetComponentsInChildren<MeshFilter>())
            {
                Vector3[] vertices = filter.sharedMesh.vertices;
                foreach (int index in filter.sharedMesh.triangles)
                    _triangles.Add(filter.transform.TransformPoint(vertices[index]));
            }
            Assert.Greater(_triangles.Count, 1000);
        }

        [TearDown]
        public void TearDown()
        {
            if (_camera != null) _camera.targetTexture = null;
            if (_target != null) Object.DestroyImmediate(_target);
            foreach (GameObject go in _made) Object.DestroyImmediate(go);
            _made.Clear();
            EditorSceneManager.ClosePreviewScene(_scene);
        }

        private void Screen(int width, int height)
        {
            _camera.targetTexture = null;
            if (_target != null) Object.DestroyImmediate(_target);
            _target = new RenderTexture(width, height, 16);
            _camera.targetTexture = _target;
            _framing.Frame(width, height, new Rect(0f, 0f, width, height));
        }

        private PlanInputController Input(float minimumDepth)
        {
            var go = new GameObject("Input");
            SceneManager.MoveGameObjectToScene(go, _scene);
            var input = go.AddComponent<PlanInputController>();
            input.Init(new PlanSession(Level01PlanFactory.CreatePlan()), _camera, _style.FloorHeight);
            input.SetTouchAids(new[] { _scanner }, minimumDepth);
            return input;
        }

        private Vector2 OnScreen(float x, float z)
        {
            return _camera.WorldToScreenPoint(new Vector3(x, _style.FloorHeight, z));
        }

        private bool DrawnAsScanner(Vector2 screen)
        {
            Ray ray = _camera.ScreenPointToRay(screen);
            for (int i = 0; i < _triangles.Count; i += 3)
            {
                Vector3 e1 = _triangles[i + 1] - _triangles[i], e2 = _triangles[i + 2] - _triangles[i];
                Vector3 p = Vector3.Cross(ray.direction, e2);
                float det = Vector3.Dot(e1, p);
                if (det > -1e-9f && det < 1e-9f) continue;
                Vector3 s = ray.origin - _triangles[i];
                float u = Vector3.Dot(s, p) / det;
                if (u < 0f || u > 1f) continue;
                Vector3 q = Vector3.Cross(s, e1);
                float v = Vector3.Dot(ray.direction, q) / det;
                if (v >= 0f && u + v <= 1f && Vector3.Dot(e2, q) / det > 0f) return true;
            }
            return false;
        }

        private IEnumerable<Vector2> ScannerPixels(int step, int grow)
        {
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = -min;
            foreach (Vector3 p in _triangles)
            {
                Vector2 s = _camera.WorldToScreenPoint(p);
                min = Vector2.Min(min, s);
                max = Vector2.Max(max, s);
            }
            for (float x = min.x - grow; x <= max.x + grow; x += step)
                for (float y = min.y - grow; y <= max.y + grow; y += step)
                    yield return new Vector2(x, y);
        }

        [TestCase(1080, 1920)]
        [TestCase(1080, 2400)]
        [TestCase(1920, 1080)]
        public void EveryVisiblePartOfTheScanner_SelectsItsCell_AndTheTargetStaysTight(int width, int height)
        {
            Screen(width, height);
            PlanInputController input = Input(0f);
            PlanInputController floorOnly = Input(0f);
            floorOnly.SetTouchAids(null, 0f);
            int drawn = 0, selected = 0, stolen = 0;
            foreach (Vector2 s in ScannerPixels(6, 18))
            {
                GridPos cell, floor;
                bool hit = input.TryScreenToCell(s, out cell);
                if (DrawnAsScanner(s))
                {
                    drawn++;
                    if (hit && cell == ScannerCell) selected++;
                }
                else if (hit && cell == ScannerCell && floorOnly.TryScreenToCell(s, out floor) && floor != ScannerCell)
                {
                    stolen++; // floor of another cell, visible beside the scanner, taken by the target
                }
            }
            Assert.Greater(drawn, 100);
            Assert.AreEqual(drawn, selected);
            Assert.Less(stolen, drawn * 0.08f, "target is looser than the machine: " + stolen + " of " + drawn);
        }

        [TestCase(1080, 1920)]
        [TestCase(1080, 2400)]
        [TestCase(1920, 1080)]
        public void CellCentres_SelectTheirOwnCell_ExceptTheOneTheScannerCovers(int width, int height)
        {
            Screen(width, height);
            PlanInputController input = Input(PlanInputController.TouchPixels(0f, width, height));
            for (int x = 0; x < 5; x++)
            {
                for (int y = 0; y < 5; y++)
                {
                    var expected = new GridPos(x, y);
                    Vector2 centre = OnScreen(x, y);
                    if (expected == BehindScanner)
                    {
                        Assert.IsTrue(DrawnAsScanner(centre), "(2,3)'s centre is expected to be behind the scanner");
                        expected = ScannerCell;
                    }
                    GridPos cell;
                    Assert.IsTrue(input.TryScreenToCell(centre, out cell));
                    Assert.AreEqual(expected, cell, "centre of " + x + "," + y);
                }
            }
        }

        [TestCase(1080, 1920)]
        [TestCase(1920, 1080)]
        public void CellsAroundTheScanner_KeepTheirVisibleFloor(int width, int height)
        {
            Screen(width, height);
            PlanInputController input = Input(0f);
            for (int x = 1; x <= 3; x++)
            {
                for (int y = 1; y <= 3; y++)
                {
                    var own = new GridPos(x, y);
                    if (own == ScannerCell) continue;
                    int visible = 0, kept = 0, total = 0;
                    for (int i = 0; i < 15; i++)
                    {
                        for (int j = 0; j < 15; j++)
                        {
                            Vector2 s = OnScreen(x - 0.47f + i * 0.067f, y - 0.47f + j * 0.067f);
                            total++;
                            if (DrawnAsScanner(s)) continue;
                            visible++;
                            GridPos cell;
                            if (input.TryScreenToCell(s, out cell) && cell == own) kept++;
                        }
                    }
                    Assert.Greater(kept, visible * 0.93f, x + "," + y + " kept " + kept + " of " + visible);
                    Assert.Greater(kept, total * (own == BehindScanner ? 0.4f : 0.85f), x + "," + y + " " + kept + "/" + total);
                }
            }
        }

        [Test]
        public void TouchDepthAid_ExtendsOnlyBuildableCells_OnlyIntoCellsThatCannotBeBuiltOn()
        {
            Screen(1080, 1920);
            float minimum = PlanInputController.TouchPixels(0f, 1080, 1920);
            Assert.AreEqual(129.6f, minimum, 0.01f);
            Assert.AreEqual(144f, PlanInputController.TouchPixels(480f, 1080, 1920), 0.01f);
            PlanInputController input = Input(minimum);
            PlanInputController plain = Input(0f);

            float depth = Mathf.Abs(OnScreen(1f, 2.5f).y - OnScreen(1f, 1.5f).y);
            Assert.Less(depth, minimum);
            float reach = (minimum - depth) * 0.5f;
            Vector2 edge = OnScreen(1f, 1.5f);
            GridPos cell;
            Assert.IsTrue(input.TryScreenToCell(edge - new Vector2(0f, reach - 1f), out cell));
            Assert.AreEqual(new GridPos(1, 2), cell, "just beyond the edge");
            Assert.IsTrue(input.TryScreenToCell(edge - new Vector2(0f, reach + 3f), out cell));
            Assert.AreEqual(new GridPos(1, 1), cell, "further out belongs to the neighbour again");

            // buildable cells never lose a pixel to each other, and nothing changes more than the reach from them
            int moved = 0;
            for (float x = 0.6f; x <= 3.4f; x += 0.05f)
            {
                for (float z = 1.0f; z <= 3.0f; z += 0.05f)
                {
                    Vector2 s = OnScreen(x, z);
                    GridPos with, without;
                    input.TryScreenToCell(s, out with);
                    plain.TryScreenToCell(s, out without);
                    if (with == without) continue;
                    moved++;
                    Assert.AreEqual(2, with.Y, "only toward a buildable cell");
                    Assert.AreNotEqual(2, without.Y, "never away from a buildable cell");
                    Assert.Less(Mathf.Abs(z - 2f) - 0.5f, 0.12f, "only a sliver beyond the edge");
                }
            }
            Assert.Greater(moved, 0);
        }

        // ---------- HUD ----------

        private PlanHud Hud(bool responsive)
        {
            var run = new GameObject("Run");
            _made.Add(run);
            PlanHud hud = PlanHud.Create(new PlanSession(Level01PlanFactory.CreatePlan()),
                run.AddComponent<RunController>(), "LEVEL 01  -  First Delivery", "PLAN", responsive);
            _made.Add(hud.gameObject);
            return hud;
        }

        // Lays the canvas out for a screen of this size, independent of the Editor's Game view.
        private static void LayOut(PlanHud hud, int width, int height)
        {
            hud.ApplyLayout(width, height);
            hud.GetComponent<CanvasScaler>().enabled = false;
            hud.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var root = (RectTransform)hud.transform;
            float scale = PlanHud.ResponsiveScale(width, height);
            root.localScale = Vector3.one;
            root.position = Vector3.zero;
            root.pivot = Vector2.zero;
            root.sizeDelta = new Vector2(width / scale, height / scale);
            var safe = (RectTransform)root.Find("SafeArea");
            safe.anchorMin = Vector2.zero;
            safe.anchorMax = Vector2.one;
            safe.offsetMin = Vector2.zero;
            safe.offsetMax = Vector2.zero;
            Canvas.ForceUpdateCanvases();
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
        public void NoPanel_CoversTheBoardOrMachines_AndControlsStayLargeEnough(int width, int height)
        {
            Screen(width, height);
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = -min;
            foreach (Vector3 p in BoardFraming.Corners(_framing.MustSee))
            {
                Vector2 s = _camera.WorldToScreenPoint(p);
                min = Vector2.Min(min, s);
                max = Vector2.Max(max, s);
            }
            Rect content = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            Assert.IsTrue(content.xMin >= 0f && content.yMin >= 0f && content.xMax <= width && content.yMax <= height);

            PlanHud hud = Hud(true);
            LayOut(hud, width, height);
            foreach (string panel in new[] { "Header", "Tray", "ResultPanel" })
            {
                Rect r = Pixels(hud, panel, width, height);
                Assert.IsFalse(r.Overlaps(content), panel + " " + r + " covers the board " + content);
                Assert.IsTrue(r.xMin >= -0.5f && r.yMin >= -0.5f && r.xMax <= width + 0.5f && r.yMax <= height + 0.5f);
            }
            Assert.IsFalse(Pixels(hud, "Header", width, height).Overlaps(Pixels(hud, "Tray", width, height)));

            // 48 dp on a screen 400 dp across its short side; tablets have more dp, so they are only larger
            float minimum = PlanInputController.TouchPixels(0f, width, height) - 0.5f;
            if (width == 1536) minimum = 96f;
            foreach (string button in new[]
            {
                "Tray/PlanRow/StraightButton", "Tray/PlanRow/UndoButton", "Tray/PlanRow/ResetButton",
                "Tray/PlanRow/RunButton", "Tray/RunRow/PauseButton", "Tray/RunRow/StopButton",
                "ResultPanel/EditRouteButton", "ResultPanel/RunAgainButton"
            })
            {
                Rect r = Pixels(hud, button, width, height);
                Assert.GreaterOrEqual(r.height, minimum, button);
                Assert.GreaterOrEqual(r.width, minimum, button);
            }

            // the wall clock on the three target shapes: whole, and not behind the header or the column
            if (width == 1536) return; // tablets: the clock sits above the frame; only the board rules apply
            Bounds clock = _clock.GetComponent<Renderer>().bounds;
            Rect header = Pixels(hud, "Header", width, height);
            for (int i = 0; i < 8; i++)
            {
                Vector2 s = _camera.WorldToScreenPoint(new Vector3(
                    (i & 1) == 0 ? clock.min.x : clock.max.x,
                    (i & 2) == 0 ? clock.min.y : clock.max.y,
                    (i & 4) == 0 ? clock.min.z : clock.max.z));
                Assert.IsTrue(s.x >= 0f && s.x <= width && s.y >= 0f && s.y <= height, "clock off screen " + s);
                Assert.IsFalse(header.Contains(s), "clock behind the header " + s);
            }
        }

        [Test]
        public void WithoutTheResponsiveFlag_TheHudKeepsItsEarlierLayout()
        {
            PlanHud hud = Hud(false);
            hud.ApplyLayout(1920, 1080);
            var safe = hud.transform.Find("SafeArea");
            Assert.AreEqual(220f, ((RectTransform)safe.Find("Header")).sizeDelta.y);
            Assert.AreEqual(420f, ((RectTransform)safe.Find("Tray")).sizeDelta.y);
            Assert.AreEqual(600f, ((RectTransform)safe.Find("ResultPanel")).sizeDelta.y);
            Assert.AreEqual(new Vector2(1080f, 1920f), hud.GetComponent<CanvasScaler>().referenceResolution);
            Assert.AreEqual(0.5f, hud.GetComponent<CanvasScaler>().matchWidthOrHeight);
        }

        [Test]
        public void FreeArea_RespectsTheSafeArea()
        {
            var notched = new Rect(0f, 60f, 1080f, 2220f);
            Rect free = PlanHud.FreeArea(1080, 2400, notched);
            float scale = PlanHud.ResponsiveScale(1080, 2400);
            Assert.AreEqual(60f + 420f * scale, free.yMin, 0.01f);
            Assert.AreEqual(2280f - 150f * scale, free.yMax, 0.01f);
            free = PlanHud.FreeArea(2400, 1080, new Rect(90f, 0f, 2220f, 1080f));
            Assert.AreEqual(90f, free.xMin, 0.01f);
            Assert.AreEqual(2310f - 440f, free.xMax, 0.01f);
        }
    }
}
