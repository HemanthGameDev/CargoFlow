using System.Collections.Generic;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CargoFlow.Tests
{
    /// <summary>
    /// The development scene as saved (opened as a preview scene): perspective camera framing on several screen shapes,
    /// cell selection through that camera, and the continuous floor.
    /// </summary>
    public class PerspectiveBoardTests
    {
        private const string DevScene = "Assets/_Game/CargoFlow/Scenes/Dev/CargoFlowPrototype_LifecycleTest.unity";

        private Scene _scene;
        private Transform _board;
        private Camera _camera;
        private BoardCameraFraming _framing;
        private BoardPresentationStyle _style;
        private RenderTexture _target;

        [SetUp]
        public void SetUp()
        {
            _scene = EditorSceneManager.OpenPreviewScene(DevScene);
            foreach (GameObject root in _scene.GetRootGameObjects())
            {
                if (root.name == "CargoFlowPrototype") _board = root.transform;
                var framing = root.GetComponentInChildren<BoardCameraFraming>();
                if (framing != null) _framing = framing;
            }
            Assert.IsNotNull(_board);
            Assert.IsNotNull(_framing, "the development camera has no framing component");
            _camera = _framing.GetComponent<Camera>();
            _style = _board.GetComponent<BoardPresentationStyle>();
            Assert.IsNotNull(_style);
        }

        [TearDown]
        public void TearDown()
        {
            if (_camera != null) _camera.targetTexture = null;
            if (_target != null) Object.DestroyImmediate(_target);
            EditorSceneManager.ClosePreviewScene(_scene);
        }

        private void Screen(int width, int height)
        {
            _camera.targetTexture = null;
            if (_target != null) Object.DestroyImmediate(_target);
            _target = new RenderTexture(width, height, 16);
            _camera.targetTexture = _target; // gives the camera this pixel size
            _framing.Frame(width, height, new Rect(0f, 0f, width, height));
        }

        private PlanInputController Input(out PlanSession session)
        {
            var go = new GameObject("Input");
            SceneManager.MoveGameObjectToScene(go, _scene);
            session = new PlanSession(Level01PlanFactory.CreatePlan());
            var input = go.AddComponent<PlanInputController>();
            input.Init(session, _camera, _style.FloorHeight);
            return input;
        }

        private Vector2 OnScreen(float x, float z)
        {
            return _camera.WorldToScreenPoint(new Vector3(x, _style.FloorHeight, z));
        }

        [Test]
        public void TheSavedCameraIsPerspective_AtTheChosenAngle()
        {
            Assert.IsFalse(_camera.orthographic);
            Assert.AreEqual(38f, _camera.fieldOfView, 0.01f);
            Assert.AreEqual(45f, _camera.transform.eulerAngles.x, 0.01f);
            Assert.AreEqual(5f, _camera.transform.eulerAngles.y, 0.01f);
        }

        [TestCase(1080, 1920)]
        [TestCase(1080, 2400)]
        [TestCase(1920, 1080)]
        [TestCase(1536, 2048)]
        [TestCase(2400, 1080)]
        public void BoardFrameAndMachines_FitBetweenHeaderAndTray_WithoutChangingTheAngle(int width, int height)
        {
            Screen(width, height);
            Rect area = _framing.PlayArea(width, height, new Rect(0f, 0f, width, height));
            List<Vector3> points = BoardFraming.Corners(_framing.MustSee);
            Assert.GreaterOrEqual(_framing.MustSee.Count, 7);
            var min = new Vector2(1f, 1f);
            var max = Vector2.zero;
            foreach (Vector3 p in points)
            {
                Vector3 v = _camera.WorldToViewportPoint(p);
                Assert.Greater(v.z, _camera.nearClipPlane);
                Assert.Less(v.z, _camera.farClipPlane);
                min = Vector2.Min(min, v);
                max = Vector2.Max(max, v);
            }
            Assert.GreaterOrEqual(min.x, area.xMin - 0.001f);
            Assert.GreaterOrEqual(min.y, area.yMin - 0.001f);
            Assert.LessOrEqual(max.x, area.xMax + 0.001f);
            Assert.LessOrEqual(max.y, area.yMax + 0.001f);
            // not merely inside: the content reaches both edges of the area in the direction that limits it
            Assert.That(Mathf.Max((max.x - min.x) / area.width, (max.y - min.y) / area.height), Is.GreaterThan(0.995f));
            Assert.AreEqual(45f, _camera.transform.eulerAngles.x, 0.01f);
            Assert.AreEqual(5f, _camera.transform.eulerAngles.y, 0.01f);
        }

        [TestCase(1080, 1920)]
        [TestCase(1080, 2400)]
        [TestCase(1920, 1080)]
        public void All25Cells_AreSelectedAtTheirCentres_AndUpToTheirEdges(int width, int height)
        {
            Screen(width, height);
            PlanSession session;
            PlanInputController input = Input(out session);
            Rect area = _framing.PlayArea(width, height, new Rect(0f, 0f, width, height));
            float[] offsets = { -0.49f, 0f, 0.49f };
            for (int x = 0; x < 5; x++)
            {
                for (int y = 0; y < 5; y++)
                {
                    foreach (float dx in offsets)
                    {
                        foreach (float dy in offsets)
                        {
                            Vector2 screen = OnScreen(x + dx, y + dy);
                            Assert.IsTrue(area.Contains(new Vector2(screen.x / width, screen.y / height)), "hidden by the HUD");
                            GridPos cell;
                            Assert.IsTrue(input.TryScreenToCell(screen, out cell), x + "," + y);
                            Assert.AreEqual(new GridPos(x, y), cell, "offset " + dx + "," + dy);
                        }
                    }
                }
            }
        }

        [Test]
        public void AcrossACellEdge_TheNeighbourIsSelected_AndOutsideTheBoardNothingIs()
        {
            Screen(1080, 1920);
            PlanSession session;
            PlanInputController input = Input(out session);
            GridPos cell;
            for (int i = 0; i < 5; i++)
            {
                for (int edge = 0; edge < 4; edge++)
                {
                    Assert.IsTrue(input.TryScreenToCell(OnScreen(edge + 0.49f, i), out cell));
                    Assert.AreEqual(new GridPos(edge, i), cell);
                    Assert.IsTrue(input.TryScreenToCell(OnScreen(edge + 0.51f, i), out cell));
                    Assert.AreEqual(new GridPos(edge + 1, i), cell);
                    Assert.IsTrue(input.TryScreenToCell(OnScreen(i, edge + 0.49f), out cell));
                    Assert.AreEqual(new GridPos(i, edge), cell);
                    Assert.IsTrue(input.TryScreenToCell(OnScreen(i, edge + 0.51f), out cell));
                    Assert.AreEqual(new GridPos(i, edge + 1), cell);
                }
                Assert.IsFalse(input.TryScreenToCell(OnScreen(-0.52f, i), out cell));
                Assert.IsFalse(input.TryScreenToCell(OnScreen(4.52f, i), out cell));
                Assert.IsFalse(input.TryScreenToCell(OnScreen(i, -0.52f), out cell));
                Assert.IsFalse(input.TryScreenToCell(OnScreen(i, 4.52f), out cell));
            }
        }

        [Test]
        public void TheFloorIsOneSurface_AndTheCellObjectsRemain()
        {
            // The board's own slab is hidden; the factory's concrete is lifted to the belt deck and covers the board.
            Transform floor = _board.Find("Board/FloorSurface");
            Assert.IsNotNull(floor);
            Assert.IsFalse(floor.GetComponent<Renderer>().enabled, "the raised board slab read as a square on the floor");
            Renderer slab = null;
            foreach (GameObject root in _scene.GetRootGameObjects())
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
                    if (r.name == "CF_Depot_FloorSlab") slab = r;
            Assert.IsNotNull(slab);
            Bounds b = slab.bounds;
            Assert.AreEqual(_style.FloorHeight, b.max.y, 0.001f);
            Assert.Less(b.min.x, -0.5f); Assert.Less(b.min.z, -0.5f);
            Assert.Greater(b.max.x, 4.5f); Assert.Greater(b.max.z, 4.5f);
            Transform cells = _board.Find("Board/Cells");
            Assert.AreEqual(25, cells.childCount);
            foreach (Transform c in cells)
                Assert.IsFalse(c.GetComponent<Renderer>().enabled, c.name); // no greybox slabs, not even the old source plinth
            Assert.IsNotNull(cells.Find("Cell_0_0").GetComponent<Renderer>().sharedMaterial); // still the material source
        }

        [Test]
        public void SourceMachineTop_AndFactory_AreActive()
        {
            var found = new Dictionary<string, bool>();
            foreach (GameObject root in _scene.GetRootGameObjects())
            {
                if (!root.activeSelf) continue; // the disabled rollback machines are not part of the game
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                    found[r.name] = r.enabled && r.gameObject.activeInHierarchy;
            }
            foreach (string name in new[]
            {
                "CF_Source_OverheadFrame", "CF_Source_Skylight", "CF_Source_ActuatorYoke", "CF_Source_LaunchArrow",
                "CF_Source_StatusBeacon_Bulb", "CF_Depot_FloorSlab", "CF_Depot_Walls"
            })
                Assert.IsTrue(found.ContainsKey(name) && found[name], name);
        }

        [Test]
        public void Markers_ShowOnlyWhatIsRelevant_AndNothingInARun()
        {
            var root = new GameObject("MarkerBoard");
            SceneManager.MoveGameObjectToScene(root, _scene);
            var session = new PlanSession(Level01PlanFactory.CreatePlan());
            var view = root.AddComponent<PlanBoardView>();
            view.Init(session, root.transform, null, null, null, null, _style);
            Transform marks = root.transform.Find("PlayerHighlights");
            Transform pointer = marks.Find("PointerMarker");

            Assert.IsTrue(marks.Find("Ticks_1_2").gameObject.activeSelf);
            Assert.IsNull(marks.Find("Ticks_0_0"), "blocked cells carry no marker");
            Assert.IsFalse(marks.Find("Highlight_1_2").gameObject.activeSelf);
            view.SetPointedCell(new GridPos(1, 2));
            Assert.IsFalse(pointer.gameObject.activeSelf, "no tool selected");

            session.SelectTool(PlanTool.Straight);
            Assert.IsFalse(marks.Find("Ticks_1_2").gameObject.activeSelf);
            Assert.IsTrue(marks.Find("Highlight_1_2").gameObject.activeSelf);
            Assert.IsTrue(pointer.gameObject.activeSelf);
            Assert.AreSame(_style.MarkerMaterial, pointer.GetComponentInChildren<Renderer>().sharedMaterial);

            view.SetPointedCell(new GridPos(0, 0));
            Assert.AreSame(_style.BlockedMaterial, pointer.GetComponentInChildren<Renderer>().sharedMaterial);
            view.SetPointedCell(null);
            Assert.IsFalse(pointer.gameObject.activeSelf);

            view.SetPointedCell(new GridPos(1, 2));
            session.Tap(new GridPos(1, 2));
            Assert.IsFalse(pointer.gameObject.activeSelf, "the cell now holds a belt");
            Assert.IsFalse(marks.Find("Highlight_1_2").gameObject.activeSelf);

            view.SetPointedCell(new GridPos(2, 2));
            view.SetRunMode(true);
            foreach (Transform mark in marks) Assert.IsFalse(mark.gameObject.activeSelf, mark.name);
            view.SetRunMode(false);
            Assert.IsTrue(pointer.gameObject.activeSelf);
        }

        [Test]
        public void WithoutAStyle_TheBoardKeepsItsEarlierMarkers()
        {
            var root = new GameObject("PlainBoard");
            SceneManager.MoveGameObjectToScene(root, _scene);
            var view = root.AddComponent<PlanBoardView>();
            view.Init(new PlanSession(Level01PlanFactory.CreatePlan()), root.transform, null, null, null);
            Transform marks = root.transform.Find("PlayerHighlights");
            Assert.AreEqual(3, marks.childCount);
            view.SetPointedCell(new GridPos(1, 2));
            Assert.AreEqual(3, marks.childCount);
        }

        [Test]
        public void HudScale_MatchesCanvasScalersBlend()
        {
            Assert.AreEqual(1f, PlanHud.ScaleFactor(1080f, 1920f, 0.5f), 1e-5f);
            Assert.AreEqual(1f, PlanHud.ScaleFactor(1920f, 1080f, 0.5f), 1e-5f);
            Assert.AreEqual(Mathf.Sqrt(1.25f), PlanHud.ScaleFactor(1080f, 2400f, 0.5f), 1e-5f);
            Assert.AreEqual(0.5625f, PlanHud.ScaleFactor(1920f, 1080f, 1f), 1e-5f);
        }
    }
}
