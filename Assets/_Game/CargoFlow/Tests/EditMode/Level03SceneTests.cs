using System.Collections.Generic;
using System.Linq;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using CargoFlow.Visuals;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using PlayMode = CargoFlow.Gameplay.PlayMode;

namespace CargoFlow.Tests
{
    /// <summary>The saved Level 03 scene: the junction's art and ports in all four rotations, its preview and selection,
    /// the chosen branch while running, parcel movement and clearance, the dead ends, and the HUD.</summary>
    public class Level03SceneTests
    {
        private const string ScenePath = "Assets/_Game/CargoFlow/Scenes/Dev/CargoFlowTJunctionLevel.unity";
        private static readonly GridPos S1 = new GridPos(1, 2), J = new GridPos(3, 2), N1 = new GridPos(3, 3), N2 = new GridPos(3, 4), South = new GridPos(3, 1);
        private const float Floor = -0.04f;

        private Scene _scene;
        private Transform _board, _parcel, _art;
        private PlanSession _session;
        private PlanBoardView _view;
        private RunController _run;
        private MachineIndicators _lamps;
        private readonly List<GameObject> _made = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            _scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            _board = _scene.GetRootGameObjects().Single(r => r.activeSelf && r.name == "CargoFlowPrototype").transform;
            _parcel = _board.Find("Level/Parcel_PARCEL_001");
            _art = _parcel.Find("PF_CF_Parcel");

            LevelDefinition level = LevelDefinition.Of(_board.GetComponent<LevelSelection>().Level);
            _session = new PlanSession(level.CreatePlan());
            _view = _board.gameObject.AddComponent<PlanBoardView>();
            _view.Init(_session, _board, null, null, null, _board.GetComponent<ConveyorVisualSet>(),
                _board.GetComponent<BoardPresentationStyle>());
            var input = _board.gameObject.AddComponent<PlanInputController>();
            var driver = new GameObject("TestBeltDriver"); // no material: nothing is written into the shared one
            SceneManager.MoveGameObjectToScene(driver, _scene);
            _run = _board.gameObject.AddComponent<RunController>();
            _run.Init(_session, _view, input, _board, null, new[] { level.ParcelId }, driver.AddComponent<CF_BeltScrollDriver>(), level);
            _parcel.GetComponent<SourceEmergence>().Init(_run);
            _lamps = _board.GetComponent<MachineIndicators>();
            _lamps.Init(_run);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _made) Object.DestroyImmediate(go);
            _made.Clear();
            EditorSceneManager.ClosePreviewScene(_scene);
        }

        private void Put(PlanTool tool, GridPos cell, Side entry, Side exit)
        {
            Assert.AreEqual(TapOutcome.Placed, CornerPlacementTests.Place(_session, tool, cell, entry, exit), cell.ToString());
        }

        private void Junction(GridPos cell, Side entry) { Put(PlanTool.TJunction, cell, entry, entry.Opposite()); }

        private void Solve()
        {
            Put(PlanTool.Straight, S1, Side.West, Side.East);
            Junction(J, Side.West);
            Put(PlanTool.Straight, N1, Side.South, Side.North);
            Put(PlanTool.Corner, N2, Side.South, Side.East);
        }

        private Transform Belt(GridPos cell) { return _board.Find("PlayerBelts/Belt_" + cell.X + "_" + cell.Y); }

        private static Transform Named(Transform root, string name)
        {
            return root.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);
        }

        private static Renderer Deck(Transform root, string name) { return Named(root, name).GetComponent<Renderer>(); }

        // The port markers of the art stand in the middle of the cell edges the rotation says they should, at deck height.
        private static void AssertPorts(Transform piece, GridPos cell, Side entry)
        {
            var sides = new Dictionary<string, Side>
            {
                { "PORT_South_Input", entry },
                { "PORT_West_Output", (Side)(((int)entry + 1) & 3) },
                { "PORT_East_Output", (Side)(((int)entry + 3) & 3) }
            };
            foreach (KeyValuePair<string, Side> port in sides)
            {
                Vector2 way = ParcelPath.Direction(port.Value);
                var expected = new Vector3(cell.X + way.x * 0.5f, 0f, cell.Y + way.y * 0.5f);
                Assert.Less(Vector3.Distance(expected, Named(piece, port.Key).position), 0.002f, port.Key + " entered " + entry);
            }
            Vector2 closed = ParcelPath.Direction(entry.Opposite());
            Vector3 rail = Deck(piece, "CF_TJ_ClosedNorthRail").bounds.center;
            Assert.Greater(Vector2.Dot(new Vector2(rail.x - cell.X, rail.z - cell.Y), closed), 0.4f, "rail on the closed side");
            Assert.AreEqual(0f, Deck(piece, "CF_TJ_BeltDeck").bounds.max.y, 0.001f);
        }

        [Test]
        public void SavedScene_IsDressedForLevel03_WithTheJunctionPrefab()
        {
            Assert.AreEqual(LevelId.Level03ChooseYourRoute, _board.GetComponent<LevelSelection>().Level);
            Assert.AreEqual("PF_CF_TJunctionSplitter", _board.GetComponent<ConveyorVisualSet>().TJunctionPrefab.name);
            Assert.AreEqual(1, _board.Find("PlayerBelts").childCount, "only the scanner's belt");
            foreach (Transform mark in _board.Find("PlayerHighlights"))
                StringAssert.DoesNotStartWith("Highlight_", mark.name);
        }

        [TestCase(Side.South)]
        [TestCase(Side.West)]
        [TestCase(Side.North)]
        [TestCase(Side.East)]
        public void GhostAndPlacedJunction_HaveTheirPortsWhereTheRotationSays(Side entry)
        {
            _session.SelectTool(PlanTool.TJunction);
            CornerPlacementTests.Aim(_session, PlanTool.TJunction, entry, entry.Opposite());
            _view.SetPointedCell(J);
            Transform ghost = _board.Find("PlacementPreview/Ghost_3_2");
            AssertPorts(ghost, J, entry);
            Material good = _board.GetComponent<BoardPresentationStyle>().GhostMaterial;
            foreach (Renderer renderer in ghost.GetComponentsInChildren<Renderer>())
                foreach (Material used in renderer.sharedMaterials) Assert.AreSame(good, used, renderer.name);
            Junction(J, entry);
            AssertPorts(Belt(J), J, entry);
            Assert.AreEqual("MAT_CF_Belt_Scroll", Deck(Belt(J), "CF_TJ_BeltDeck").sharedMaterial.name, "scrolls with the other belts");
        }

        [Test]
        public void ASelectedJunction_RotatesAsAWhole_AndIsRemovedByUndo()
        {
            Junction(J, Side.South);
            _session.Tap(J);
            _session.Rotate();
            AssertPorts(Belt(J), J, Side.West);
            Assert.IsTrue(_board.Find("PlayerHighlights/SelectionMarker").gameObject.activeSelf);
            Assert.IsNull(_view.PreviewCell);
            _session.Undo();
            Assert.IsNull(Belt(J));
            Assert.AreEqual(1, _session.Plan.GetRemaining(PieceKind.TJunction));
        }

        [Test]
        public void Running_KeepsTheForkArtAsPlanned_OnTheSharedBelt()
        {
            Solve();
            Renderer deck = Deck(Belt(J), "CF_TJ_BeltDeck");
            var before = new MaterialPropertyBlock();
            deck.GetPropertyBlock(before);
            Material material = deck.sharedMaterial;
            _run.StartRun();
            for (int i = 0; i < 300; i++) _run.Advance(0.01f);
            var during = new MaterialPropertyBlock();
            Deck(Belt(J), "CF_TJ_BeltDeck").GetPropertyBlock(during);
            Assert.AreSame(material, Deck(Belt(J), "CF_TJ_BeltDeck").sharedMaterial, "no material instance");
            Assert.AreEqual(before.GetVector("_BaseMap_ST"), during.GetVector("_BaseMap_ST"));
        }

        private void RunToResult()
        {
            _run.StartRun();
            Assert.AreEqual(PlayMode.Run, _run.Mode);
            Vector3 at = _art.position;
            for (int i = 0; i < 1500 && !_run.ResultVisible; i++)
            {
                _run.Advance(0.01f);
                Assert.Less(Vector3.Distance(at, _art.position), 0.05f, "jump at " + _art.position.ToString("F3"));
                at = _art.position;
            }
            Assert.IsTrue(_run.ResultVisible);
        }

        [Test]
        public void TheDesignedRoute_CarriesTheParcelRoundTheBranch_ToTheReceiver()
        {
            Solve();
            _run.StartRun();
            bool turning = false;
            for (int i = 0; i < 1000 && !_run.ResultVisible; i++)
            {
                _run.Advance(0.008f);
                Vector3 p = _parcel.position;
                if (p.x > 2.55f && p.x < 2.98f && p.z > 2.02f && p.z < 2.45f)
                {
                    turning = true;
                    Assert.AreEqual(0.5f, Vector2.Distance(new Vector2(p.x, p.z), new Vector2(2.5f, 2.5f)), 0.01f, "on the branch's arc");
                }
            }
            Assert.IsTrue(turning);
            Assert.AreEqual(RunState.Won, _run.Session.State);
            Assert.IsTrue(_lamps.ReceiverActive);
        }

        [Test]
        public void PauseInTheJunction_StopAndRunAgain()
        {
            Solve();
            _run.StartRun();
            for (int i = 0; i < 600 && !(_parcel.position.z > 2.1f); i++) _run.Advance(0.01f);
            _run.TogglePause();
            Vector3 held = _parcel.position;
            for (int i = 0; i < 200; i++) _run.Advance(0.01f);
            Assert.AreEqual(held, _parcel.position);
            _run.TogglePause();
            _run.Advance(0.01f);
            Assert.Less(Vector3.Distance(held, _parcel.position), 0.05f);
            _run.StopToPlan();
            Assert.AreEqual(new Vector3(0f, 0f, 2f), _parcel.position);
            _run.StartRun();
            _run.RunAgain();
            for (int i = 0; i < 1000 && !_run.ResultVisible; i++) _run.Advance(0.01f);
            Assert.AreEqual(RunState.Won, _run.Session.State);
        }

        [Test]
        public void NothingConnected_TheParcelRunsOutOfJunction_AndFallsOverTheClosedSide()
        {
            Put(PlanTool.Straight, S1, Side.West, Side.East);
            Junction(J, Side.West); // closed East, open floor beyond
            _run.StartRun();
            Vector3 at = _art.position;
            for (int i = 0; i < 1500 && !_run.ResultVisible; i++)
            {
                _run.Advance(0.008f);
                Assert.Less(Vector3.Distance(at, _art.position), 0.05f, "jump at " + _art.position.ToString("F3"));
                at = _art.position;
                Assert.Less(Mathf.Abs(_art.position.z - 2f), 0.01f, "neither branch is taken");
                Bounds b = ArtBounds();
                if (b.max.x > 3.405f && b.max.x < 3.49f && _art.up.y > 0.999f)
                    Assert.GreaterOrEqual(b.min.y, 0.017f, "up on the rail, not through it");
            }
            Assert.IsTrue(_run.ParcelLost);
            Bounds lying = ArtBounds();
            Assert.AreEqual(Floor, lying.min.y, 0.002f);
            Assert.Greater(lying.min.x, 3.49f, "off the junction");
            Assert.AreEqual(J, _run.Session.LastResult.Cell.Value);
            _run.StopToPlan();
            Assert.AreEqual(2, _session.Plan.PlacedCount);
        }

        [Test]
        public void NothingConnected_WithTheScannerBeyondTheClosedSide_TheParcelStopsAtTheRail()
        {
            Junction(S1, Side.West); // closed East, towards the scanner
            RunToResult();
            Assert.IsTrue(_run.ParcelLost);
            Assert.AreEqual(1.401f, ArtBounds().max.x, 0.006f);
            Assert.AreEqual(0f, Vector3.Angle(Vector3.up, _art.up), 0.1f);
        }

        private void TwoStubs()
        {
            Put(PlanTool.Straight, S1, Side.West, Side.East);
            Junction(J, Side.West);
            Put(PlanTool.Straight, N1, Side.South, Side.North);
            Put(PlanTool.Straight, South, Side.North, Side.South);
        }

        private void RunToChoice()
        {
            _run.StartRun();
            Assert.AreEqual(PlayMode.Run, _run.Mode);
            Vector3 at = _art.position;
            for (int i = 0; i < 1500 && _run.Choice == null && !_run.ResultVisible; i++)
            {
                _run.Advance(0.01f);
                Assert.Less(Vector3.Distance(at, _art.position), 0.05f, "jump at " + _art.position.ToString("F3"));
                at = _art.position;
            }
            Assert.IsNotNull(_run.Choice);
        }

        private void Finish()
        {
            Vector3 at = _art.position;
            Quaternion facing = _art.rotation;
            for (int i = 0; i < 1500 && !_run.ResultVisible; i++)
            {
                _run.Advance(0.01f);
                Assert.Less(Vector3.Distance(at, _art.position), 0.05f, "jump at " + _art.position.ToString("F3"));
                Assert.Less(Quaternion.Angle(facing, _art.rotation), 12f, "snaps round at " + _art.position.ToString("F3"));
                at = _art.position;
                facing = _art.rotation;
            }
            Assert.IsTrue(_run.ResultVisible);
        }

        [Test]
        public void TwoDeadBranches_RunUpToTheJunction_AndWaitThere_WithTheBeltStill()
        {
            TwoStubs();
            RunToChoice();
            Assert.AreEqual(RunState.AwaitingChoice, _run.Session.State);
            Assert.Less(Vector3.Distance(new Vector3(3f, 0f, 2f), _parcel.position), 0.001f, "the middle of the junction");
            Assert.IsFalse(_run.ResultVisible);
            Assert.IsFalse(_run.ParcelLost);
            var belt = _scene.GetRootGameObjects().Single(r => r.name == "TestBeltDriver").GetComponent<CF_BeltScrollDriver>();
            Assert.IsFalse(belt.IsRunning);
            Assert.IsFalse(_lamps.SourceActive || _lamps.ReceiverActive, "source and receiver red while waiting");
            Vector3 held = _parcel.position;
            for (int i = 0; i < 300; i++) _run.Advance(0.02f);
            Assert.AreEqual(held, _parcel.position);
            Assert.AreEqual(3, _run.Session.Ticks);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TheChosenBranch_IsTakenSmoothly_AndEndsInAFall(bool left)
        {
            TwoStubs();
            RunToChoice();
            Assert.IsFalse(_run.ChooseBranch(Side.East));
            Assert.IsTrue(_run.ChooseBranch(left ? _run.Choice.Left : _run.Choice.Right));
            Assert.IsNull(_run.Choice);
            Finish();
            Assert.AreEqual(RunState.Failed, _run.Session.State);
            Assert.AreEqual(left ? N1 : South, _run.Session.LastResult.Cell.Value);
            Bounds lying = ArtBounds();
            Assert.AreEqual(Floor, lying.min.y, 0.002f);
            if (left) Assert.Greater(lying.min.z, 3.4f); else Assert.Less(lying.max.z, 0.6f);
        }

        [Test]
        public void AtTheChoice_PauseResumeStop_RunAgain_TryAgain_AndEditRoute()
        {
            TwoStubs();
            PlanHud hud = PlanHud.Create(_session, _run, Level03_ChooseYourRoute.LevelTitle, Level03_ChooseYourRoute.Description, true);
            _made.Add(hud.gameObject);
            Transform row = hud.transform.Find("SafeArea/Tray/RunRow");
            Button left = row.Find("LeftButton").GetComponent<Button>(), right = row.Find("RightButton").GetComponent<Button>();
            _run.StartRun();
            Assert.IsFalse(left.gameObject.activeSelf, "only when needed");
            _run.StopToPlan();

            RunToChoice();
            Assert.IsTrue(left.gameObject.activeSelf && right.gameObject.activeSelf && left.interactable);
            StringAssert.Contains("LEFT\nNorth", left.GetComponentInChildren<Text>().text);
            StringAssert.Contains("\nSouth", right.GetComponentInChildren<Text>().text);
            _run.TogglePause();
            Assert.IsTrue(_run.IsPaused);
            Assert.IsFalse(left.interactable);
            Assert.IsFalse(_run.ChooseBranch(Side.North));
            _run.TogglePause();
            Assert.AreEqual(RunState.AwaitingChoice, _run.Session.State);
            Assert.IsTrue(left.interactable);

            _run.StopToPlan();
            Assert.IsFalse(left.gameObject.activeSelf);
            Assert.AreEqual(new Vector3(0f, 0f, 2f), _parcel.position);
            Assert.AreEqual(4, _session.Plan.PlacedCount);

            RunToChoice();
            _run.RunAgain();
            Assert.IsNull(_run.Choice);
            for (int i = 0; i < 1000 && _run.Choice == null; i++) _run.Advance(0.01f);
            right.onClick.Invoke();
            Assert.IsFalse(right.gameObject.activeSelf);
            Finish();
            Assert.AreEqual(South, _run.Session.LastResult.Cell.Value);

            _run.RunAgain(); // TRY AGAIN: asked afresh
            Assert.IsFalse(_run.ParcelLost);
            for (int i = 0; i < 1000 && _run.Choice == null; i++) _run.Advance(0.01f);
            left.onClick.Invoke();
            Finish();
            Assert.AreEqual(N1, _run.Session.LastResult.Cell.Value);
            _run.StopToPlan(); // EDIT ROUTE
            Assert.AreEqual(PlayMode.Plan, _run.Mode);
            Assert.AreEqual(4, _session.Plan.PlacedCount);
            _session.Reset();
            Assert.AreEqual(3, _session.Plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(1, _session.Plan.GetRemaining(PieceKind.TJunction));
        }

        // Custom docks, which Level 03 itself does not have: one on the junction's right-hand (South) cell as well.
        [Test]
        public void TwoReachableReceivers_AreAChoice_NotAGuess()
        {
            var at = new GridPos(1, 1);
            var layout = new BoardLayout(3, 3, new[] { new BeltCell(at, PieceKind.TJunction, Side.West, Side.East) },
                new[] { new SourceConfig(new GridPos(0, 1), Side.East) },
                new[] { new DockConfig(new GridPos(1, 2), "A", Side.South), new DockConfig(new GridPos(1, 0), "A", Side.North) });
            var run = new RunSession(new BoardState(layout, new[] { new ParcelState("P", "A", new GridPos(0, 1)) }));
            for (int i = 0; i < 10 && run.State == RunState.Running; i++) run.Step();
            Assert.AreEqual(RunState.AwaitingChoice, run.State);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ADeadEndBranch_DropsTheParcelOffItsEnd(bool north)
        {
            Put(PlanTool.Straight, S1, Side.West, Side.East);
            Junction(J, Side.West);
            if (north) Put(PlanTool.Straight, N1, Side.South, Side.North);
            else Put(PlanTool.Straight, South, Side.North, Side.South);
            RunToResult();
            Assert.AreEqual(RunState.Failed, _run.Session.State);
            Assert.AreEqual(north ? N1 : South, _run.Session.LastResult.Cell.Value);
            Bounds lying = ArtBounds();
            Assert.AreEqual(Floor, lying.min.y, 0.002f);
            if (north) Assert.Greater(lying.min.z, 3.4f); else Assert.Less(lying.max.z, 0.6f);
        }

        // ---------- The deck's chevrons: U runs along the direction of travel, and the pattern repeats every third ----------

        // The deck's U and V under a world point, as drawn: from the highest triangle there, with any property block applied.
        private static Vector2 UvAt(Renderer deck, Vector2 point)
        {
            Mesh mesh = deck.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] v = mesh.vertices;
            Vector2[] uv = mesh.uv;
            int[] t = mesh.triangles;
            bool found = false;
            float height = 0f;
            var under = default(Vector2);
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = deck.transform.TransformPoint(v[t[i]]), b = deck.transform.TransformPoint(v[t[i + 1]]),
                    c = deck.transform.TransformPoint(v[t[i + 2]]);
                float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(d) < 1e-9f) continue;
                float p = ((b.z - c.z) * (point.x - c.x) + (c.x - b.x) * (point.y - c.z)) / d;
                float q = ((c.z - a.z) * (point.x - c.x) + (a.x - c.x) * (point.y - c.z)) / d;
                float r = 1f - p - q;
                if (p < -0.001f || q < -0.001f || r < -0.001f) continue;
                float y = a.y * p + b.y * q + c.y * r;
                if (found && y <= height) continue; // the surface on top is the one seen
                found = true;
                height = y;
                under = uv[t[i]] * p + uv[t[i + 1]] * q + uv[t[i + 2]] * r;
            }
            if (found)
            {
                Vector2 at = under;
                var block = new MaterialPropertyBlock();
                deck.GetPropertyBlock(block);
                if (!block.isEmpty)
                {
                    Vector4 st = block.GetVector("_BaseMap_ST");
                    if (st != Vector4.zero) at = new Vector2(at.x * st.x + st.z, at.y * st.y + st.w);
                }
                return at;
            }
            Assert.Fail("no deck under " + point.ToString("F4") + " on " + deck.name);
            return default(Vector2);
        }

        private static float PhaseGap(float a, float b)
        {
            float gap = Mathf.Repeat((a - b) * 3f, 1f);
            return Mathf.Min(gap, 1f - gap) / 3f; // metres
        }

        private PlanBoardView OpenBoard(out PlanSession session, out Transform root)
        {
            var cells = new List<GridPos>();
            for (int x = 0; x < 5; x++)
                for (int y = 0; y < 5; y++) cells.Add(new GridPos(x, y));
            session = new PlanSession(new BuildPlan(new PlanSetup(5, 5, null, null, null, null, cells, 8, 4, false, 1)));
            var go = new GameObject("OpenBoard");
            SceneManager.MoveGameObjectToScene(go, _scene);
            _made.Add(go);
            var view = go.AddComponent<PlanBoardView>();
            view.Init(session, go.transform, null, null, null, _board.GetComponent<ConveyorVisualSet>(),
                _board.GetComponent<BoardPresentationStyle>());
            root = go.transform;
            return view;
        }

        private static Renderer TopDeck(Transform root, GridPos cell)
        {
            Transform belt = root.Find("PlayerBelts/Belt_" + cell.X + "_" + cell.Y);
            return belt.GetComponentsInChildren<Renderer>().Single(r => r.name == "CF_TJ_BeltDeck" || r.name == "CF_BeltTop" || r.name == "CF_CornerBeltTop");
        }

        [TestCase(Side.South, false)]
        [TestCase(Side.West, false)]
        [TestCase(Side.North, false)]
        [TestCase(Side.East, false)]
        [TestCase(Side.South, true)]
        [TestCase(Side.West, true)]
        [TestCase(Side.North, true)]
        [TestCase(Side.East, true)]
        public void AllThreeFlows_PointTheRightWay_AndKeepSpacingAndPhaseAcrossThePorts(Side entry, bool corners)
        {
            PlanSession session;
            Transform root;
            OpenBoard(out session, out root);
            var junction = new GridPos(2, 2);
            Side left = BranchResolver.LeftOf(entry), right = BranchResolver.RightOf(entry);
            Side feederEntry = corners ? (Side)(((int)entry + 1) & 3) : entry;
            Put(session, PlanTool.TJunction, junction, entry, entry.Opposite());
            GridPos feeder = junction.Step(entry);
            Put(session, corners ? PlanTool.Corner : PlanTool.Straight, feeder, feederEntry, entry.Opposite());
            foreach (Side way in new[] { left, right })
                Put(session, corners ? PlanTool.Corner : PlanTool.Straight, junction.Step(way), way.Opposite(),
                    corners ? (Side)(((int)way + 1) & 3) : way);

            Renderer deck = TopDeck(root, junction);
            Assert.AreEqual("MAT_CF_Belt_Scroll", deck.sharedMaterial.name);
            var centre = new Vector2(junction.X, junction.Y);
            var report = new System.Text.StringBuilder(entry + (corners ? " corners" : " straights"));
            foreach (Side port in new[] { entry, left, right })
            {
                Vector2 outward = ParcelPath.Direction(port);
                Vector2 travel = port == entry ? -outward : outward;
                var across = new Vector2(-travel.y, travel.x);
                Vector2 at = centre + outward * 0.47f;
                float along = (UvAt(deck, at + travel * 0.02f).x - UvAt(deck, at - travel * 0.02f).x) / 0.04f;
                float sideways = (UvAt(deck, at + across * 0.02f).x - UvAt(deck, at - across * 0.02f).x) / 0.04f;
                Assert.AreEqual(1f, along, 0.05f, port + ": U rises one per metre the way the parcel goes");
                Assert.Less(Mathf.Abs(sideways), 0.12f, port + ": and square across it");
                Renderer other = TopDeck(root, junction.Step(port));
                float worst = 0f;
                foreach (float offset in new[] { 0f, -0.1f, 0.1f })
                {
                    Vector2 edge = centre + outward * 0.5f + across * offset;
                    Vector2 mine = UvAt(deck, edge - outward * 0.0004f), theirs = UvAt(other, edge + outward * 0.0004f);
                    float step = port == entry ? 0.0008f : -0.0008f; // U also runs on over the gap between the two samples
                    float gap = PhaseGap(mine.x, theirs.x + step);
                    if (offset == 0f)
                    {
                        Assert.AreEqual(0.5f, mine.y, 0.01f, "centred on the lane");
                        worst = gap;
                    }
                    else if (!corners) Assert.Less(gap, 0.012f, port + " phase " + offset);
                }
                Assert.Less(worst, 0.004f, port + " phase on the centre line");
                report.Append(" | " + port + " dU " + along.ToString("F3") + " gap " + (worst * 1000f).ToString("F1") + " mm");
            }
            TestContext.WriteLine(report.ToString());

            // the two halves of the fork agree along the line between them
            Vector2 stem = -ParcelPath.Direction(entry);
            var beside = new Vector2(-stem.y, stem.x);
            for (float d = -0.48f; d < 0.39f; d += 0.03f)
            {
                Vector2 a = UvAt(deck, centre + stem * d + beside * 0.0005f), b = UvAt(deck, centre + stem * d - beside * 0.0005f);
                Assert.AreEqual(a.x, b.x, 0.004f, "seam U at " + d);
                Assert.AreEqual(a.y, b.y, 0.004f, "seam V at " + d);
            }
        }

        private static void Put(PlanSession session, PlanTool tool, GridPos cell, Side entry, Side exit)
        {
            Assert.AreEqual(TapOutcome.Placed, CornerPlacementTests.Place(session, tool, cell, entry, exit), cell.ToString());
        }

        private Bounds ArtBounds()
        {
            Renderer[] renderers = _art.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        private static IEnumerable<TestCaseData> Routes()
        {
            foreach (string name in new[] { "solved", "solvedWithCornerFirst", "bothOneDelivers", "chooseLeft", "chooseRight",
                "northEnd", "southEnd", "enteredByABranch", "enteredByTheClosedSide" })
                yield return new TestCaseData(name);
            // the junction on each cell the parcel can be brought to, turned each way, with nothing beyond it
            foreach (string cell in new[] { "first", "branch", "north", "south", "top" })
                for (int turn = 0; turn < 4; turn++)
                    yield return new TestCaseData(cell + " " + (Side)turn);
        }

        [TestCaseSource(nameof(Routes))]
        public void TheParcel_CutsNoMachineBeltOrRim(string name)
        {
            string[] parts = name.Split(' ');
            if (parts.Length == 2)
            {
                Side entry = (Side)System.Enum.Parse(typeof(Side), parts[1]);
                if (parts[0] != "first") Put(PlanTool.Straight, S1, Side.West, Side.East);
                switch (parts[0])
                {
                    case "first": Junction(S1, entry); break;
                    case "branch": Junction(J, entry); break;
                    case "north": Put(PlanTool.Corner, J, Side.West, Side.North); Junction(N1, entry); break;
                    case "south": Put(PlanTool.Corner, J, Side.West, Side.South); Junction(South, entry); break;
                    case "top":
                        Put(PlanTool.Corner, J, Side.West, Side.North);
                        Put(PlanTool.Straight, N1, Side.South, Side.North);
                        Junction(N2, entry);
                        break;
                }
            }
            else
            {
                Put(PlanTool.Straight, S1, Side.West, Side.East);
                switch (name)
                {
                    case "solved":
                    case "bothOneDelivers":
                        Junction(J, Side.West);
                        Put(PlanTool.Straight, N1, Side.South, Side.North);
                        Put(PlanTool.Corner, N2, Side.South, Side.East);
                        if (name == "bothOneDelivers") Put(PlanTool.Straight, South, Side.North, Side.South);
                        break;
                    case "solvedWithCornerFirst":
                        Put(PlanTool.Corner, J, Side.West, Side.North);
                        Put(PlanTool.Straight, N1, Side.South, Side.North);
                        Junction(N2, Side.South);
                        break;
                    case "chooseLeft":
                    case "chooseRight":
                        Junction(J, Side.West);
                        Put(PlanTool.Straight, N1, Side.South, Side.North);
                        Put(PlanTool.Straight, South, Side.North, Side.South);
                        break;
                    case "northEnd": Junction(J, Side.West); Put(PlanTool.Straight, N1, Side.South, Side.North); break;
                    case "southEnd": Junction(J, Side.West); Put(PlanTool.Straight, South, Side.North, Side.South); break;
                    case "enteredByABranch": Junction(J, Side.North); break;
                    case "enteredByTheClosedSide": Junction(J, Side.East); break;
                }
            }

            var obstacles = new List<Vector3>();
            foreach (GameObject root in _scene.GetRootGameObjects().Where(r => r.activeSelf && r.transform != _board))
                if (root.name.Contains("Scanner") || root.name.Contains("Receiver") || root.name.Contains("SOURCE"))
                    AddTriangles(root.transform, obstacles);
            foreach (Transform part in _board.Find("Environment"))
                if (part.name.StartsWith("Rim_") && part.gameObject.activeSelf) AddTriangles(part, obstacles);

            Bounds box = LocalArt();
            box.Expand(-0.006f);
            _run.StartRun();
            Assert.AreEqual(PlayMode.Run, _run.Mode);
            AddTriangles(_board.Find("PlayerBelts"), obstacles);
            for (int i = 0; i < 1000 && !_run.ResultVisible; i++)
            {
                if (_run.Choice != null) Assert.IsTrue(_run.ChooseBranch(name == "chooseRight" ? _run.Choice.Right : _run.Choice.Left));
                _run.Advance(0.012f);
                Assert.GreaterOrEqual(ArtBounds().min.y, Floor - 0.003f);
                Matrix4x4 toParcel = _art.worldToLocalMatrix;
                Bounds now = ArtBounds();
                for (int t = 0; t < obstacles.Count; t += 3)
                {
                    var near = new Bounds(obstacles[t], Vector3.zero);
                    near.Encapsulate(obstacles[t + 1]);
                    near.Encapsulate(obstacles[t + 2]);
                    if (!now.Intersects(near)) continue;
                    if (Overlaps(box, toParcel.MultiplyPoint3x4(obstacles[t]), toParcel.MultiplyPoint3x4(obstacles[t + 1]),
                            toParcel.MultiplyPoint3x4(obstacles[t + 2])))
                        Assert.Fail("cuts geometry near " + obstacles[t].ToString("F3") + " with the parcel at " + _art.position.ToString("F3"));
                }
            }
            Assert.IsTrue(_run.ResultVisible);
            bool wins = name.StartsWith("solved") || name == "bothOneDelivers" || name == "top South"; // the second solution
            Assert.AreEqual(wins ? RunState.Won : RunState.Failed, _run.Session.State);
        }

        private Bounds LocalArt()
        {
            var art = new Bounds();
            bool first = true;
            foreach (MeshFilter filter in _art.GetComponentsInChildren<MeshFilter>())
                foreach (Vector3 v in filter.sharedMesh.vertices)
                {
                    Vector3 p = _art.InverseTransformPoint(filter.transform.TransformPoint(v));
                    if (first) art = new Bounds(p, Vector3.zero); else art.Encapsulate(p);
                    first = false;
                }
            return art;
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

        [TestCase(1080, 1920)]
        [TestCase(1080, 2400)]
        [TestCase(1920, 1080)]
        [TestCase(2400, 1080)]
        [TestCase(1536, 2048)]
        public void Hud_FitsTheJunctionButton_WithoutOverlap(int width, int height)
        {
            PlanHud hud = PlanHud.Create(_session, _run, Level03_ChooseYourRoute.LevelTitle, Level03_ChooseYourRoute.Description, true);
            _made.Add(hud.gameObject);
            _session.SelectTool(PlanTool.TJunction);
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
            var placed = new List<Rect>();
            foreach (string name in new[] { "StraightButton", "CornerButton", "JunctionButton", "RotateButton", "UndoButton", "ResetButton", "RunButton" })
            {
                var corners = new Vector3[4];
                ((RectTransform)safe.Find("Tray/PlanRow/" + name)).GetWorldCorners(corners);
                Rect r = Rect.MinMaxRect(corners[0].x * scale, corners[0].y * scale, corners[2].x * scale, corners[2].y * scale);
                Assert.GreaterOrEqual(r.height, minimum, name);
                Assert.GreaterOrEqual(r.width, minimum, name);
                foreach (Rect other in placed) Assert.IsFalse(r.Overlaps(other), name + " overlaps another button");
                placed.Add(r);
            }
            HudAssert.Tile(hud, PlanTool.TJunction, "JunctionButton", "T-SPLIT", 1);
            HudAssert.Enters(hud, PlanTool.TJunction, Side.South);
        }
    }
}
