using System.Collections.Generic;
using System.Linq;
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
    /// <summary>The saved Level 04 scene: the cross-junction's art and ports, its route-aware arms in all four rotations,
    /// preview and selection, the three-way choice, parcel movement and clearance, the dead ends, and the HUD.</summary>
    public class Level04SceneTests
    {
        private const string ScenePath = "Assets/_Game/CargoFlow/Scenes/Dev/CargoFlowCrossJunctionLevel.unity";
        private const string PrefabPath = "Assets/_Game/CargoFlow/Prefabs/PF_CF_CrossJunction.prefab";
        private const string Deck = "CF_CJ_BeltDeck";
        private static readonly GridPos S1 = new GridPos(1, 2), X = new GridPos(3, 2), South = new GridPos(3, 1), Last = new GridPos(3, 0);
        private static readonly GridPos North = new GridPos(3, 3), East = new GridPos(4, 2);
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
            Put(_session, tool, cell, entry, exit);
        }

        private static void Put(PlanSession session, PlanTool tool, GridPos cell, Side entry, Side exit)
        {
            Assert.AreEqual(TapOutcome.Placed, CornerPlacementTests.Place(session, tool, cell, entry, exit), cell.ToString());
        }

        private void Cross(GridPos cell, Side entry) { Put(PlanTool.CrossJunction, cell, entry, entry.Opposite()); }

        private void Solve()
        {
            Put(PlanTool.Straight, S1, Side.West, Side.East);
            Cross(X, Side.West);
            Put(PlanTool.Straight, South, Side.North, Side.South);
            Put(PlanTool.Corner, Last, Side.North, Side.East);
        }

        private Transform Belt(GridPos cell) { return _board.Find("PlayerBelts/Belt_" + cell.X + "_" + cell.Y); }

        private static Transform Named(Transform root, string name)
        {
            return root.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);
        }

        private static Renderer CrossDeck(Transform root) { return Named(root, Deck).GetComponent<Renderer>(); }

        private static ArmFlow FlowOf(Renderer deck, Side side)
        {
            var arms = new int[4];
            int hub;
            Assert.IsTrue(CrossroadVisual.TryGetSlots(deck, arms, out hub));
            Material material = deck.sharedMaterials[arms[(int)side]];
            if (material.name == "MAT_CF_Belt_Plain") return ArmFlow.Idle;
            Assert.AreEqual("MAT_CF_Belt_Scroll", material.name, "the shared belt material, never a copy");
            var block = new MaterialPropertyBlock();
            deck.GetPropertyBlock(block, arms[(int)side]);
            return block.GetVector("_BaseMap_ST").x < 0f ? ArmFlow.In : ArmFlow.Out;
        }

        // "North:Out East:Idle ..." for every side
        private static void AssertFlows(Renderer deck, Side entry, params Side[] outputs)
        {
            for (int i = 0; i < 4; i++)
            {
                var side = (Side)i;
                ArmFlow expected = side == entry ? ArmFlow.In : outputs.Contains(side) ? ArmFlow.Out : ArmFlow.Idle;
                Assert.AreEqual(expected, FlowOf(deck, side), side + " of a junction entered " + entry);
            }
        }

        private static void AssertPorts(Transform piece, GridPos cell, Side entry)
        {
            var ports = piece.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("PORT_")).ToArray();
            Assert.AreEqual(4, ports.Length, "four ports and no fifth");
            for (int i = 0; i < 4; i++)
            {
                Vector2 way = ParcelPath.Direction((Side)i);
                var expected = new Vector3(cell.X + way.x * 0.5f, 0f, cell.Y + way.y * 0.5f);
                Assert.AreEqual(1, ports.Count(p => Vector3.Distance(expected, p.position) < 0.002f), (Side)i + " entered " + entry);
            }
            // the art turns as a whole: its South port is the way in
            Vector2 stem = ParcelPath.Direction(entry);
            Assert.Less(Vector3.Distance(new Vector3(cell.X + stem.x * 0.5f, 0f, cell.Y + stem.y * 0.5f), Named(piece, "PORT_South").position), 0.002f);
            Bounds deck = CrossDeck(piece).bounds;
            Assert.AreEqual(0f, deck.max.y, 0.001f, "deck at belt height");
            Assert.AreEqual(1f, deck.size.x, 0.002f);
            Assert.AreEqual(1f, deck.size.z, 0.002f);
        }

        // ---------- The asset ----------

        [Test]
        public void Prefab_HasFourPortsOnTheTileEdges_DeckHeightAndFootprintOfTheOtherPieces()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab);
            var ports = prefab.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("PORT_")).ToArray();
            Assert.AreEqual(4, ports.Length);
            foreach (string name in new[] { "North", "East", "South", "West" })
            {
                var side = (Side)System.Enum.Parse(typeof(Side), name);
                Vector2 way = ParcelPath.Direction(side);
                Vector3 at = ports.Single(p => p.name == "PORT_" + name).position;
                Assert.Less(Vector3.Distance(new Vector3(way.x * 0.5f, 0.146f, way.y * 0.5f), at), 0.002f, name + " at " + at.ToString("F3"));
            }
            Renderer[] renderers = prefab.GetComponentsInChildren<Renderer>(true);
            Bounds all = renderers[0].bounds;
            foreach (Renderer r in renderers) all.Encapsulate(r.bounds);
            Assert.AreEqual(0f, all.min.y, 0.001f, "stands on its pivot");
            Assert.AreEqual(1f, all.size.x, 0.002f);
            Assert.AreEqual(1f, all.size.z, 0.002f);
            Renderer deck = CrossDeck(prefab.transform);
            Assert.AreEqual(0.146f, deck.bounds.max.y, 0.001f);
            var arms = new int[4];
            int hub;
            Assert.IsTrue(CrossroadVisual.TryGetSlots(deck, arms, out hub));
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3, 4 }, arms.Concat(new[] { hub }).ToArray());
            Assert.AreEqual("MAT_CF_Belt_Plain", deck.sharedMaterials[hub].name, "neutral centre");
        }

        [Test]
        public void SavedScene_IsDressedForLevel04()
        {
            Assert.AreEqual(LevelId.Level04TheCrossroad, _board.GetComponent<LevelSelection>().Level);
            Assert.AreEqual("PF_CF_CrossJunction", _board.GetComponent<ConveyorVisualSet>().CrossJunctionPrefab.name);
            Assert.AreEqual(3, _board.Find("PlayerBelts").childCount, "the scanner's belt and the two fixed spurs");
            Transform receiver = _scene.GetRootGameObjects().Single(r => r.activeSelf && r.name == "CF_DestinationReceiver_v001").transform;
            Assert.AreEqual(0f, receiver.position.z, 0.001f, "on the cell (4,0)");
            Assert.AreEqual(receiver.position.z, _board.Find("Level/Dock_DEPOT_A/ParcelRest").position.z, 0.001f,
                "a delivered parcel rests in the receiver");
            foreach (Transform mark in _board.Find("PlayerHighlights"))
                StringAssert.DoesNotStartWith("Highlight_", mark.name);
        }

        // ---------- Placement ----------

        [TestCase(Side.South)]
        [TestCase(Side.West)]
        [TestCase(Side.North)]
        [TestCase(Side.East)]
        public void GhostAndPlacedCross_HaveTheirPortsWhereTheRotationSays(Side entry)
        {
            _session.SelectTool(PlanTool.CrossJunction);
            CornerPlacementTests.Aim(_session, PlanTool.CrossJunction, entry, entry.Opposite());
            _view.SetPointedCell(X);
            Transform ghost = _board.Find("PlacementPreview/Ghost_3_2");
            AssertPorts(ghost, X, entry);
            Material good = _board.GetComponent<BoardPresentationStyle>().GhostMaterial;
            foreach (Renderer renderer in ghost.GetComponentsInChildren<Renderer>())
                foreach (Material used in renderer.sharedMaterials) Assert.AreSame(good, used, renderer.name);
            Cross(X, entry);
            AssertPorts(Belt(X), X, entry);
            Assert.AreEqual(ArmFlow.In, FlowOf(CrossDeck(Belt(X)), entry));
        }

        [Test]
        public void ASelectedCross_RotatesAsAWhole_ItsArmsFollow_AndUndoRemovesIt()
        {
            Cross(X, Side.South);
            _session.Tap(X);
            _session.Rotate();
            AssertPorts(Belt(X), X, Side.West);
            Assert.AreEqual(ArmFlow.In, FlowOf(CrossDeck(Belt(X)), Side.West));
            Assert.IsTrue(_board.Find("PlayerHighlights/SelectionMarker").gameObject.activeSelf);
            // tinting the selected piece keeps each arm's own pattern
            Assert.AreNotEqual(ArmFlow.Idle, FlowOf(CrossDeck(Belt(X)), Side.East));
            _session.Undo();
            Assert.IsNull(Belt(X));
            Assert.AreEqual(1, _session.Plan.GetRemaining(PieceKind.CrossJunction));
        }

        [Test]
        public void WhilePlanning_ArmsPointOnlyWhereSomethingCouldTakeTheParcel()
        {
            Cross(X, Side.West);
            AssertFlows(CrossDeck(Belt(X)), Side.West, Side.North, Side.East, Side.South);
            _session.ClearSelection();
            Put(PlanTool.Straight, South, Side.South, Side.North); // runs into the junction
            AssertFlows(CrossDeck(Belt(X)), Side.West, Side.North, Side.East);
            _session.Reset();
            Cross(Last, Side.North);
            AssertFlows(CrossDeck(Belt(Last)), Side.North, Side.East); // the dock; nothing off the board or on bare floor
        }

        [Test]
        public void WhileRunning_ArmsShowTheWayTaken_AndGoBackOnStop()
        {
            Solve();
            Renderer deck = CrossDeck(Belt(X));
            _run.StartRun();
            AssertFlows(deck, Side.West, Side.North, Side.East, Side.South);
            for (int i = 0; i < 400 && !(_parcel.position.x > 2.9f); i++) _run.Advance(0.01f);
            AssertFlows(CrossDeck(Belt(X)), Side.West, Side.South);
            _run.StopToPlan();
            AssertFlows(CrossDeck(Belt(X)), Side.West, Side.North, Side.East, Side.South);
        }

        [Test]
        public void AtAChoice_TheOfferedArmsPointOut_ThenOnlyTheChosenOne()
        {
            Put(PlanTool.Straight, S1, Side.West, Side.East);
            Cross(X, Side.West);
            RunToChoice();
            AssertFlows(CrossDeck(Belt(X)), Side.West, Side.North, Side.East);
            Assert.IsTrue(_run.ChooseBranch(Side.North));
            _run.Advance(0.01f);
            AssertFlows(CrossDeck(Belt(X)), Side.West, Side.North);
        }

        // ---------- Chevrons: U runs along the direction of travel, and the pattern repeats every third ----------

        // The U under a world point as drawn: from the highest triangle there, with that part's property block applied.
        internal static Vector2 UvAt(Renderer deck, Vector2 point)
        {
            Mesh mesh = deck.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] v = mesh.vertices;
            Vector2[] uv = mesh.uv;
            bool found = false;
            float height = 0f;
            int part = 0;
            var under = default(Vector2);
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                int[] t = mesh.GetTriangles(sub);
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
                    if (found && y <= height) continue;
                    found = true;
                    height = y;
                    part = sub;
                    under = uv[t[i]] * p + uv[t[i + 1]] * q + uv[t[i + 2]] * r;
                }
            }
            Assert.IsTrue(found, "no deck under " + point.ToString("F4") + " on " + deck.name);
            var block = new MaterialPropertyBlock();
            if (mesh.subMeshCount > 1) deck.GetPropertyBlock(block, part);
            if (block.isEmpty) deck.GetPropertyBlock(block);
            if (!block.isEmpty)
            {
                Vector4 st = block.GetVector("_BaseMap_ST");
                if (st != Vector4.zero) under = new Vector2(under.x * st.x + st.z, under.y * st.y + st.w);
            }
            return under;
        }

        internal static float PhaseGap(float a, float b)
        {
            float gap = Mathf.Repeat((a - b) * 3f, 1f);
            return Mathf.Min(gap, 1f - gap) / 3f; // metres
        }

        private PlanBoardView OpenBoard(out PlanSession session, out Transform root)
        {
            var cells = new List<GridPos>();
            for (int x = 0; x < 5; x++)
                for (int y = 0; y < 5; y++) cells.Add(new GridPos(x, y));
            session = new PlanSession(new BuildPlan(new PlanSetup(5, 5, null, null, null, null, cells, 8, 8, false, 1, 1)));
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
            return belt.GetComponentsInChildren<Renderer>().Single(r =>
                r.name == Deck || r.name == "CF_TJ_BeltDeck" || r.name == "CF_BeltTop" || r.name == "CF_CornerBeltTop");
        }

        private static IEnumerable<TestCaseData> Neighbours()
        {
            foreach (string kind in new[] { "straight", "corner", "junction" })
                for (int i = 0; i < 4; i++)
                    yield return new TestCaseData((Side)i, kind);
        }

        [TestCaseSource(nameof(Neighbours))]
        public void InAndOutArms_PointTheRightWay_AndKeepSpacingAndPhaseAcrossThePorts(Side entry, string kind)
        {
            PlanSession session;
            Transform root;
            OpenBoard(out session, out root);
            var junction = new GridPos(2, 2);
            Put(session, PlanTool.CrossJunction, junction, entry, entry.Opposite());
            GridPos feeder = junction.Step(entry);
            bool turned = kind == "corner";
            Side feederEntry = turned ? (Side)(((int)entry + 1) & 3) : entry;
            Put(session, turned ? PlanTool.Corner : PlanTool.Straight, feeder, feederEntry, entry.Opposite());
            Side[] ways = BranchResolver.Branches(PieceKind.CrossJunction, entry);
            for (int i = 0; i < 3; i++)
            {
                Side way = ways[i];
                // one of the three ways out can be a T-junction, which there is one of
                if (kind == "junction" && i == 1) Put(session, PlanTool.TJunction, junction.Step(way), way.Opposite(), way);
                else Put(session, turned ? PlanTool.Corner : PlanTool.Straight, junction.Step(way), way.Opposite(),
                    turned ? (Side)(((int)way + 1) & 3) : way);
            }

            Renderer deck = TopDeck(root, junction);
            AssertFlows(deck, entry, ways);
            var centre = new Vector2(junction.X, junction.Y);
            var report = new System.Text.StringBuilder(entry + " " + kind);
            foreach (Side port in ways.Concat(new[] { entry }))
            {
                Vector2 outward = ParcelPath.Direction(port);
                Vector2 travel = port == entry ? -outward : outward;
                var across = new Vector2(-travel.y, travel.x);
                Renderer other = TopDeck(root, junction.Step(port));
                float worst = 0f;
                // along the whole arm, from the hub to the edge: one U per metre the way the parcel goes, no stretching
                foreach (float reach in new[] { 0.25f, 0.36f, 0.47f })
                {
                    Vector2 at = centre + outward * reach;
                    float along = (UvAt(deck, at + travel * 0.02f).x - UvAt(deck, at - travel * 0.02f).x) / 0.04f;
                    float sideways = (UvAt(deck, at + across * 0.02f).x - UvAt(deck, at - across * 0.02f).x) / 0.04f;
                    Assert.AreEqual(1f, along, 0.02f, port + ": U rises one per metre the way the parcel goes, at " + reach);
                    Assert.AreEqual(0f, sideways, 0.02f, port + ": and square across it");
                }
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
                    else if (kind == "straight") Assert.Less(gap, 0.012f, port + " phase " + offset);
                }
                Assert.Less(worst, 0.004f, port + " phase on the centre line");
                report.Append(" | " + port + " gap " + (worst * 1000f).ToString("F1") + " mm");
            }
            TestContext.WriteLine(report.ToString());
        }

        // ---------- Running ----------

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
        public void TheDesignedRoute_CarriesTheParcelRoundTheCross_ToTheReceiver()
        {
            Solve();
            _run.StartRun();
            bool turning = false;
            for (int i = 0; i < 1500 && !_run.ResultVisible; i++)
            {
                _run.Advance(0.008f);
                Assert.IsNull(_run.Choice, "one way reaches the receiver: nothing is asked");
                Vector3 p = _parcel.position;
                if (p.x > 2.55f && p.x < 2.98f && p.z > 1.55f && p.z < 1.98f)
                {
                    turning = true;
                    Assert.AreEqual(0.5f, Vector2.Distance(new Vector2(p.x, p.z), new Vector2(2.5f, 1.5f)), 0.01f, "on the right turn's arc");
                }
            }
            Assert.IsTrue(turning);
            Assert.AreEqual(RunState.Won, _run.Session.State);
            Assert.IsTrue(_lamps.ReceiverActive);
        }

        private void ThreeDeadWays()
        {
            Put(PlanTool.Straight, S1, Side.West, Side.East);
            Cross(X, Side.West);
            Put(PlanTool.Straight, South, Side.North, Side.South);
        }

        [TestCase(Side.North)]
        [TestCase(Side.East)]
        [TestCase(Side.South)]
        public void TheChosenWay_IsTakenSmoothly_AndEndsInAFall(Side way)
        {
            ThreeDeadWays();
            RunToChoice();
            Assert.Less(Vector3.Distance(new Vector3(3f, 0f, 2f), _parcel.position), 0.001f, "waits in the middle");
            Assert.IsFalse(_lamps.SourceActive || _lamps.ReceiverActive);
            Assert.IsFalse(_run.ChooseBranch(Side.West), "no U-turn");
            Assert.IsTrue(_run.ChooseBranch(way));
            bool straight = way == Side.East;
            for (int i = 0; i < 20; i++)
            {
                _run.Advance(0.01f);
                if (straight) Assert.AreEqual(2f, _parcel.position.z, 0.001f, "straight over the crossing");
            }
            Finish();
            Assert.AreEqual(RunState.Failed, _run.Session.State);
            Assert.AreEqual(way == Side.North ? North : way == Side.East ? East : South, _run.Session.LastResult.Cell.Value);
            Assert.IsTrue(_run.ParcelLost);
            Bounds lying = ArtBounds();
            TestContext.WriteLine(way + ": lies " + lying.min.ToString("F3") + " .. " + lying.max.ToString("F3"));
            if (way == Side.North) Assert.Greater(lying.min.z, 3.4f);
            if (way == Side.East) // the spur runs off the board's east edge; the greybox rim is hidden, so it reaches the floor
            {
                Assert.AreEqual(Floor, lying.min.y, 0.002f);
                Assert.Greater(lying.max.x, 4.5f);
            }
            if (way == Side.South) Assert.Less(lying.max.z, 0.6f);
        }

        private void NothingConnected()
        {
            Put(PlanTool.Straight, S1, Side.West, Side.East);
            Put(PlanTool.Corner, X, Side.West, Side.South);
            Cross(South, Side.North); // left (4,1), ahead (3,0) and right (2,1) are all bare
        }

        [Test]
        public void NothingConnected_TheParcelRunsOnStraight_AndFallsToTheFloor()
        {
            NothingConnected();
            _run.StartRun();
            Vector3 at = _art.position;
            for (int i = 0; i < 1500 && !_run.ResultVisible; i++)
            {
                _run.Advance(0.008f);
                Assert.IsNull(_run.Choice);
                Assert.Less(Vector3.Distance(at, _art.position), 0.05f, "jump at " + _art.position.ToString("F3"));
                at = _art.position;
                if (_art.position.z < 1.4f) Assert.AreEqual(3f, _art.position.x, 0.02f, "straight on, no turn");
            }
            Assert.IsTrue(_run.ParcelLost);
            Assert.AreEqual(South, _run.Session.LastResult.Cell.Value);
            Bounds lying = ArtBounds();
            Assert.AreEqual(Floor, lying.min.y, 0.002f);
            Assert.Less(lying.max.z, 0.6f, "off the junction");
            _run.StopToPlan(); // EDIT ROUTE
            Assert.AreEqual(3, _session.Plan.PlacedCount);
        }

        [Test]
        public void ABeltAcrossTheWayAhead_DoesNotConnect_AndTheParcelRunsIntoIt()
        {
            NothingConnected();
            Put(PlanTool.Straight, Last, Side.West, Side.East);
            _run.StartRun();
            for (int i = 0; i < 1500 && !_run.ResultVisible; i++)
            {
                _run.Advance(0.01f);
                Assert.IsNull(_run.Choice);
            }
            Assert.IsTrue(_run.ResultVisible);
            Assert.AreEqual(RunState.Failed, _run.Session.State);
            Assert.AreEqual(South, _run.Session.LastResult.Cell.Value);
            Assert.AreEqual(South, _run.Session.CurrentState.Parcels[0].Position, "never moved onto it");
        }

        [Test]
        public void AtTheChoice_PauseResumeStop_RunAgain_TryAgain_AndEditRoute()
        {
            ThreeDeadWays();
            PlanHud hud = PlanHud.Create(_session, _run, Level04_TheCrossroad.LevelTitle, Level04_TheCrossroad.Description, true);
            _made.Add(hud.gameObject);
            Transform row = hud.transform.Find("SafeArea/Tray/RunRow");
            Button left = row.Find("LeftButton").GetComponent<Button>(), ahead = row.Find("AheadButton").GetComponent<Button>(),
                right = row.Find("RightButton").GetComponent<Button>();
            _run.StartRun();
            Assert.IsFalse(left.gameObject.activeSelf || ahead.gameObject.activeSelf || right.gameObject.activeSelf, "only when needed");
            _run.StopToPlan();

            RunToChoice();
            Assert.IsTrue(left.gameObject.activeSelf && ahead.gameObject.activeSelf && right.gameObject.activeSelf);
            StringAssert.Contains("LEFT\nNorth", left.GetComponentInChildren<Text>().text);
            StringAssert.Contains("STRAIGHT\nEast", ahead.GetComponentInChildren<Text>().text);
            StringAssert.Contains("\nSouth", right.GetComponentInChildren<Text>().text);
            _run.TogglePause();
            Assert.IsFalse(left.interactable || ahead.interactable || right.interactable);
            Assert.IsFalse(_run.ChooseBranch(Side.North));
            _run.TogglePause();
            Assert.IsTrue(ahead.interactable);

            _run.StopToPlan();
            Assert.IsFalse(ahead.gameObject.activeSelf);
            Assert.AreEqual(new Vector3(0f, 0f, 2f), _parcel.position);
            Assert.AreEqual(3, _session.Plan.PlacedCount);

            RunToChoice();
            _run.RunAgain();
            Assert.IsNull(_run.Choice);
            for (int i = 0; i < 1000 && _run.Choice == null; i++) _run.Advance(0.01f);
            ahead.onClick.Invoke();
            Assert.IsFalse(ahead.gameObject.activeSelf, "gone once accepted");
            Finish();
            Assert.AreEqual(East, _run.Session.LastResult.Cell.Value);

            _run.RunAgain(); // TRY AGAIN: asked afresh
            Assert.IsFalse(_run.ParcelLost);
            for (int i = 0; i < 1000 && _run.Choice == null; i++) _run.Advance(0.01f);
            right.onClick.Invoke();
            Finish();
            Assert.AreEqual(South, _run.Session.LastResult.Cell.Value);
            _run.StopToPlan(); // EDIT ROUTE
            Assert.AreEqual(PlayMode.Plan, _run.Mode);
            Assert.AreEqual(3, _session.Plan.PlacedCount);
            _session.Reset();
            Assert.AreEqual(2, _session.Plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(1, _session.Plan.GetRemaining(PieceKind.CrossJunction));
        }

        // ---------- Clearance ----------

        private static IEnumerable<TestCaseData> Routes()
        {
            foreach (string name in new[] { "solved", "solvedWithCornerFirst", "chooseNorth", "chooseEast", "chooseSouth", "nothing" })
                yield return new TestCaseData(name);
            // the junction on each cell the parcel can be brought to, turned each way
            foreach (string cell in new[] { "first", "middle", "south", "last" })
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
                    case "first": Cross(S1, entry); break;
                    case "middle": Cross(X, entry); break;
                    case "south": Put(PlanTool.Corner, X, Side.West, Side.South); Cross(South, entry); break;
                    case "last":
                        Put(PlanTool.Corner, X, Side.West, Side.South);
                        Put(PlanTool.Straight, South, Side.North, Side.South);
                        Cross(Last, entry);
                        break;
                }
            }
            else
            {
                switch (name)
                {
                    case "solved": Solve(); break;
                    case "solvedWithCornerFirst":
                        Put(PlanTool.Straight, S1, Side.West, Side.East);
                        Put(PlanTool.Corner, X, Side.West, Side.South);
                        Put(PlanTool.Straight, South, Side.North, Side.South);
                        Cross(Last, Side.North);
                        break;
                    case "nothing": NothingConnected(); break;
                    default: ThreeDeadWays(); break;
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
            for (int i = 0; i < 1500 && !_run.ResultVisible; i++)
            {
                if (_run.Choice != null)
                {
                    Side way = name == "chooseNorth" ? Side.North : name == "chooseSouth" ? Side.South
                        : name == "chooseEast" ? Side.East : _run.Choice.Options[0];
                    Assert.IsTrue(_run.ChooseBranch(way), way.ToString());
                }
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
            TestContext.WriteLine(name + ": " + _run.Session.State);
            if (name.StartsWith("solved")) Assert.AreEqual(RunState.Won, _run.Session.State);
            else if (parts.Length == 1) Assert.AreEqual(RunState.Failed, _run.Session.State);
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

        private Bounds ArtBounds()
        {
            Renderer[] renderers = _art.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        internal static void AddTriangles(Transform root, List<Vector3> into)
        {
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>())
            {
                Vector3[] vertices = filter.sharedMesh.vertices;
                foreach (int index in filter.sharedMesh.triangles) into.Add(filter.transform.TransformPoint(vertices[index]));
            }
        }

        // Separating axes: a triangle against an axis-aligned box.
        internal static bool Overlaps(Bounds box, Vector3 a, Vector3 b, Vector3 c)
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

        internal static Rect OnScreen(Transform safe, string path, float scale)
        {
            var corners = new Vector3[4];
            ((RectTransform)safe.Find(path)).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x * scale, corners[0].y * scale, corners[2].x * scale, corners[2].y * scale);
        }

        [TestCase(1080, 1920)]
        [TestCase(1080, 2400)]
        [TestCase(1920, 1080)]
        [TestCase(2400, 1080)]
        [TestCase(1536, 2048)]
        public void Hud_FitsTheCrossControl_AndTheThreeWays_WithoutOverlap(int width, int height)
        {
            ThreeDeadWays();
            PlanHud hud = PlanHud.Create(_session, _run, Level04_TheCrossroad.LevelTitle, Level04_TheCrossroad.Description, true);
            _made.Add(hud.gameObject);
            _session.SelectTool(PlanTool.CrossJunction);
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

            AssertFits(safe, "Tray/PlanRow/", scale, minimum,
                "StraightButton", "CornerButton", "JunctionButton", "RotateButton", "UndoButton", "ResetButton", "RunButton");
            HudAssert.Tile(hud, PlanTool.CrossJunction, "JunctionButton", "CROSS", 0);
            HudAssert.Enters(hud, PlanTool.CrossJunction, Side.West);

            RunToChoice();
            Canvas.ForceUpdateCanvases();
            AssertFits(safe, "Tray/RunRow/", scale, minimum, "LeftButton", "AheadButton", "RightButton", "PauseButton", "StopButton");
            Rect free = PlanHud.FreeArea(width, height, new Rect(0, 0, width, height));
            foreach (string name in new[] { "LeftButton", "AheadButton", "RightButton" })
                Assert.IsFalse(OnScreen(safe, "Tray/RunRow/" + name, scale).Overlaps(free), name + " stays off the board's area");
        }

        internal static void AssertFits(Transform safe, string row, float scale, float minimum, params string[] names)
        {
            var placed = new List<Rect>();
            foreach (string name in names)
            {
                Rect r = OnScreen(safe, row + name, scale);
                Assert.GreaterOrEqual(r.height, minimum, name);
                Assert.GreaterOrEqual(r.width, minimum, name);
                foreach (Rect other in placed) Assert.IsFalse(r.Overlaps(other), name + " overlaps another button");
                placed.Add(r);
            }
        }
    }
}
