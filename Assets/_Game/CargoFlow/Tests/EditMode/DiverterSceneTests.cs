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
    /// <summary>The diverter's prefab and moving mechanism, and the saved technical test scene: preview and editing, the
    /// belt, the parcel waiting for the blade, both ways through, the failures, clearance and the HUD.</summary>
    public class DiverterSceneTests
    {
        private const string ScenePath = "Assets/_Game/CargoFlow/Scenes/Dev/CargoFlowDiverterTest.unity";
        private const string PrefabPath = "Assets/_Game/CargoFlow/Prefabs/PF_CF_Diverter.prefab";
        private const string SourcePath = "Assets/_Game/CargoFlow/Art/CF_Diverter_v001/CF_Diverter_v001.fbx";
        private const string Deck = "Conveyor_Belt";
        private static readonly GridPos Feed = DiverterTestBench.FeedCell, D = DiverterTestBench.DiverterCell;
        private static readonly GridPos North = DiverterTestBench.LeftCell, South = DiverterTestBench.RightCell;

        private Scene _scene;
        private Transform _board, _parcel, _art;
        private PlanSession _session;
        private PlanBoardView _view;
        private RunController _run;
        private CF_BeltScrollDriver _driver;
        private MachineIndicators _lamps;
        private LevelDefinition _level;
        private readonly List<GameObject> _made = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _made) Object.DestroyImmediate(go);
            _made.Clear();
            if (_scene.IsValid()) EditorSceneManager.ClosePreviewScene(_scene);
            _scene = default(Scene);
        }

        private void Open(DiverterBenchCase which)
        {
            _scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            _board = _scene.GetRootGameObjects().Single(r => r.activeSelf && r.name == "CargoFlowPrototype").transform;
            _parcel = _board.Find("Level/Parcel_PARCEL_001");
            _art = _parcel.Find("PF_CF_Parcel");
            _level = DiverterTestBench.Definition(which);
            _session = new PlanSession(_level.CreatePlan());
            _view = _board.gameObject.AddComponent<PlanBoardView>();
            _view.Init(_session, _board, null, null, null, _board.GetComponent<ConveyorVisualSet>(),
                _board.GetComponent<BoardPresentationStyle>());
            var input = _board.gameObject.AddComponent<PlanInputController>();
            var driver = new GameObject("TestBeltDriver"); // no material: nothing is written into the shared one
            SceneManager.MoveGameObjectToScene(driver, _scene);
            _driver = driver.AddComponent<CF_BeltScrollDriver>();
            _run = _board.gameObject.AddComponent<RunController>();
            _run.Init(_session, _view, input, _board, null, new[] { _level.ParcelId }, _driver, _level);
            _parcel.GetComponent<SourceEmergence>().Init(_run);
            _lamps = _board.GetComponent<MachineIndicators>();
            _lamps.Init(_run);
        }

        private void Put(PlanTool tool, GridPos cell, Side entry, Side exit)
        {
            Assert.AreEqual(TapOutcome.Placed, CornerPlacementTests.Place(_session, tool, cell, entry, exit), cell.ToString());
        }

        private void Build(DiverterBenchCase which)
        {
            Open(which);
            Put(PlanTool.Straight, Feed, Side.West, Side.East);
            Put(PlanTool.Diverter, D, Side.West, Side.East);
        }

        private Transform Belt(GridPos cell) { return _board.Find("PlayerBelts/Belt_" + cell.X + "_" + cell.Y); }

        private DiverterVisual Placed() { return _view.DiverterOn(D); }

        private static Transform Named(Transform root, string name)
        {
            return root.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);
        }

        private static Vector3[] World(Transform part)
        {
            return part.GetComponent<MeshFilter>().sharedMesh.vertices.Select(v => part.TransformPoint(v)).ToArray();
        }

        private DiverterVisual Alone()
        {
            _scene = EditorSceneManager.NewPreviewScene();
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), _scene);
            return go.GetComponent<DiverterVisual>();
        }

        // ---------- The asset ----------

        [Test]
        public void Prefab_HasThreeOpenPorts_TheOtherPiecesDeckAndFootprint_AndEveryPartReferenced()
        {
            DiverterVisual d = Alone();
            Transform root = d.transform;
            var ports = root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("PORT_")).ToArray();
            CollectionAssert.AreEquivalent(new[] { "PORT_South_Input", "PORT_West_Output", "PORT_East_Output" },
                ports.Select(p => p.name).ToArray(), "no North port");
            Assert.Less(Vector3.Distance(new Vector3(0f, 0.146f, -0.5f), Named(root, "PORT_South_Input").position), 0.002f);
            Assert.Less(Vector3.Distance(new Vector3(-0.5f, 0.146f, 0f), Named(root, "PORT_West_Output").position), 0.002f);
            Assert.Less(Vector3.Distance(new Vector3(0.5f, 0.146f, 0f), Named(root, "PORT_East_Output").position), 0.002f);

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            Bounds all = renderers[0].bounds;
            foreach (Renderer r in renderers) all.Encapsulate(r.bounds);
            Assert.AreEqual(0f, all.min.y, 0.001f);
            Assert.AreEqual(1f, all.size.x, 0.002f);
            Assert.AreEqual(1f, all.size.z, 0.002f);
            Assert.AreEqual(0.146f, d.BeltDeck.bounds.max.y, 0.001f);
            Assert.Greater(d.SideRails.GetComponent<Renderer>().bounds.min.z, 0.4f, "the rail closes the North side");

            foreach (Object part in new Object[]
                     {
                         d.MovingAssembly, d.GuideBlade, d.Pivot, d.ConnectingArm, d.ActuatorRod, d.PositionIndicator,
                         d.StaticBase, d.ActuatorHousing, d.BeltDeck, d.SideRails, d.PortHousings
                     })
                Assert.IsTrue(part != null);
            Assert.AreEqual("Guide_Blade", d.GuideBlade.name);
            Assert.AreEqual("Actuator_Rod", d.ActuatorRod.name);
            Assert.Less(Vector3.Distance(new Vector3(0f, 0.146f, 0.405f), d.Pivot.position), 0.001f, "the authored pivot");
            foreach (Transform part in new[] { d.GuideBlade, d.ConnectingArm, d.ActuatorRod, d.PositionIndicator.transform })
                Assert.Less(Vector3.Distance(d.Pivot.position, part.position), 0.0001f, part.name + " shares the pivot");
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                Assert.IsTrue(t.lossyScale.x > 0f && t.lossyScale.y > 0f && t.lossyScale.z > 0f, "no negative scale: " + t.name);
        }

        [Test]
        public void TheBeltDeckIsARegroupedCopy_TheSourceModelIsAsImported()
        {
            DiverterVisual d = Alone();
            Mesh copy = d.BeltDeck.GetComponent<MeshFilter>().sharedMesh;
            Mesh source = AssetDatabase.LoadAllAssetsAtPath(SourcePath).OfType<Mesh>().Single(m => m.name == Deck);
            Assert.AreEqual(2, source.subMeshCount);
            Assert.AreEqual(4, copy.subMeshCount, "way in, left, right, hub");
            CollectionAssert.AreEqual(source.vertices, copy.vertices, "not remodelled");
            CollectionAssert.AreEqual(source.uv, copy.uv);
            Assert.AreEqual(source.triangles.Length, copy.triangles.Length);
            CollectionAssert.AreEqual(new[] { "MAT_CF_Belt_Scroll", "MAT_CF_Belt_Scroll", "MAT_CF_Belt_Scroll", "MAT_CF_Belt_Plain" },
                d.BeltDeck.sharedMaterials.Select(m => m.name).ToArray(), "the shared belt materials");
        }

        [Test]
        public void SavedTestScene_IsDressedForTheBench()
        {
            Open(DiverterBenchCase.BothDeliver);
            Assert.IsNotNull(_board.GetComponent<DiverterTestBench>());
            Assert.IsNull(_board.GetComponent<LevelSelection>(), "not a level");
            Assert.AreEqual("PF_CF_Diverter", _board.GetComponent<ConveyorVisualSet>().DiverterPrefab.name);
            foreach (string name in new[] { "Dock_DEPOT_A", "Dock_DEPOT_A_B" }) Assert.IsNotNull(_board.Find("Level/" + name + "/ParcelRest"));
            Assert.AreEqual(2, _scene.GetRootGameObjects().Count(r => r.activeSelf && r.name.StartsWith("CF_DestinationReceiver")));
            CollectionAssert.DoesNotContain(EditorBuildSettings.scenes.Select(s => s.path).ToArray(), ScenePath);
        }

        // ---------- The mechanism ----------

        // Where the blade's far tip stands, as authored in the source file for its two keyed positions.
        [TestCase(DiverterPosition.Neutral, -0.015f, -0.012f)]
        [TestCase(DiverterPosition.Left, 0.261f, 0.082f)]
        [TestCase(DiverterPosition.Right, -0.285f, 0.103f)]
        public void TheBlade_StandsWhereItWasAuthored(DiverterPosition position, float x, float z)
        {
            DiverterVisual d = Alone();
            d.SetTarget(position);
            d.Advance(2f);
            Assert.AreEqual(DiverterVisual.AngleOf(position), d.Angle, 0.0001f);
            Vector3 tip = World(d.GuideBlade).OrderBy(v => v.z).First();
            Assert.AreEqual(x, tip.x, 0.012f);
            Assert.AreEqual(z, tip.z, 0.002f);
            if (position == DiverterPosition.Left) Assert.Greater(tip.x, 0.2f, "its tip to the East, closing the East way: West is open");
            if (position == DiverterPosition.Right) Assert.Less(tip.x, -0.2f);
        }

        [Test]
        public void ASwing_IsSmooth_NeverOvershoots_AndTakesTheAuthoredTime()
        {
            DiverterVisual d = Alone();
            foreach (DiverterPosition target in new[] { DiverterPosition.Left, DiverterPosition.Right, DiverterPosition.Left, DiverterPosition.Neutral })
            {
                float from = d.Angle, to = DiverterVisual.AngleOf(target), time = 0f, last = from;
                Vector3[] blade = World(d.GuideBlade);
                d.SetTarget(target);
                Assert.AreEqual(from, d.Angle, "no jump on being told");
                while (d.IsMoving)
                {
                    d.Advance(0.01f);
                    time += 0.01f;
                    Assert.That(d.Angle, Is.InRange(Mathf.Min(from, to) - 0.001f, Mathf.Max(from, to) + 0.001f), "no overshoot");
                    Assert.GreaterOrEqual((d.Angle - last) * Mathf.Sign(to - from), -0.001f, "one way only");
                    Assert.Less(Mathf.Abs(d.Angle - last), 4f, "no jump");
                    Vector3[] now = World(d.GuideBlade);
                    for (int i = 0; i < now.Length; i += 7) Assert.Less(Vector3.Distance(blade[i], now[i]), 0.03f);
                    blade = now;
                    last = d.Angle;
                    Assert.Less(time, 2f);
                }
                Assert.AreEqual(to, d.Angle);
                Assert.AreEqual(DiverterVisual.SwingSeconds * Mathf.Abs(to - from) / 42f, time, 0.011f);
            }
        }

        [Test]
        public void TheArmFollowsTheBlade_TheRodStaysSeatedAndJoined_AndNothingFixedMoves()
        {
            DiverterVisual d = Alone();
            Transform[] fixedParts = d.StaticBase.GetComponentsInChildren<Transform>(true);
            Matrix4x4[] before = fixedParts.Select(t => t.localToWorldMatrix).ToArray();
            Quaternion blade = d.GuideBlade.localRotation, arm = d.ConnectingArm.localRotation;
            Vector3 rodAt = d.ActuatorRod.localPosition;
            Vector3 joint = d.MovingAssembly.InverseTransformPoint(d.ConnectingArm.TransformPoint(
                d.ConnectingArm.InverseTransformPoint(d.MovingAssembly.TransformPoint(DiverterVisual.RodJoint))));
            Assert.Less(Vector3.Distance(joint, DiverterVisual.RodJoint), 1e-5f);
            Vector3 onArm = d.ConnectingArm.InverseTransformPoint(d.MovingAssembly.TransformPoint(DiverterVisual.RodJoint));

            foreach (DiverterPosition target in new[] { DiverterPosition.Left, DiverterPosition.Right })
            {
                d.SetTarget(target);
                while (d.IsMoving)
                {
                    d.Advance(0.02f);
                    Assert.AreEqual(Quaternion.Angle(blade, d.GuideBlade.localRotation),
                        Quaternion.Angle(arm, d.ConnectingArm.localRotation), 0.01f, "one linkage");
                    CheckRod(d, d.MovingAssembly.InverseTransformPoint(d.ConnectingArm.TransformPoint(onArm)));
                }
                Assert.Greater(Vector3.Distance(rodAt, d.ActuatorRod.localPosition), 0.01f, "the rod has moved");
                rodAt = d.ActuatorRod.localPosition;
            }
            for (int i = 0; i < fixedParts.Length; i++) Assert.AreEqual(before[i], fixedParts[i].localToWorldMatrix, fixedParts[i].name);

            d.ResetToNeutral();
            Assert.AreEqual(blade, d.GuideBlade.localRotation);
            Assert.AreEqual(arm, d.ConnectingArm.localRotation);
            Assert.Less(Vector3.Distance(Vector3.zero, d.ActuatorRod.localPosition), 1e-6f);
            Assert.Less(Quaternion.Angle(Quaternion.identity, d.ActuatorRod.localRotation), 0.001f);
        }

        // The rod's two ends, from its own mesh: the far one stays at the cylinder (its sleeve is x 0.099 to 0.131, radius
        // 0.02 about the seat; as authored the end shows a little behind it, at 0.146, and the swing takes it 2 mm further)
        // and the near one runs just past the point on the arm it drives.
        private static void CheckRod(DiverterVisual d, Vector3 joint)
        {
            Vector3[] mesh = d.ActuatorRod.GetComponent<MeshFilter>().sharedMesh.vertices;
            float low = mesh.Min(v => v.x), high = mesh.Max(v => v.x);
            Vector3 tip = End(d, mesh.Where(v => v.x < low + 0.001f)), back = End(d, mesh.Where(v => v.x > high - 0.001f));
            Vector3 along = (joint - DiverterVisual.RodSeat).normalized;
            Assert.Less(Vector3.Distance(tip, joint + along * DiverterVisual.RodOvershoot), 0.001f, "joined to the arm");
            Assert.AreEqual(0.096f, Vector3.Distance(tip, back), 0.0005f, "never stretched");
            Assert.That(back.x, Is.InRange(0.099f, 0.1485f), "still in the cylinder at " + d.Angle);
            Assert.Less(new Vector2(back.y - DiverterVisual.RodSeat.y, back.z - DiverterVisual.RodSeat.z).magnitude, 0.021f,
                "inside the sleeve at " + d.Angle);
        }

        private static Vector3 End(DiverterVisual d, IEnumerable<Vector3> ring)
        {
            Vector3[] points = ring.Distinct().ToArray();
            Vector3 middle = new Vector3(points[0].x, (points.Min(p => p.y) + points.Max(p => p.y)) * 0.5f,
                (points.Min(p => p.z) + points.Max(p => p.z)) * 0.5f);
            return d.MovingAssembly.InverseTransformPoint(d.ActuatorRod.TransformPoint(middle));
        }

        [Test]
        public void TheLamp_ShowsRestTravelAndSide()
        {
            DiverterVisual d = Alone();
            Assert.IsFalse(d.PositionIndicator.HasPropertyBlock());
            d.SetTarget(DiverterPosition.Left);
            Color moving = Lamp(d);
            d.Advance(1f);
            Color left = Lamp(d);
            d.SetTarget(DiverterPosition.Right);
            Assert.AreEqual(moving, Lamp(d));
            d.Advance(2f);
            Color right = Lamp(d);
            Assert.AreNotEqual(moving, left);
            Assert.AreNotEqual(left, right);
            d.ResetToNeutral();
            Assert.IsFalse(d.PositionIndicator.HasPropertyBlock(), "as authored again");
        }

        private static Color Lamp(DiverterVisual d)
        {
            var block = new MaterialPropertyBlock();
            d.PositionIndicator.GetPropertyBlock(block);
            return block.GetColor("_BaseColor");
        }

        // ---------- Placement ----------

        [TestCase(Side.South)]
        [TestCase(Side.West)]
        [TestCase(Side.North)]
        [TestCase(Side.East)]
        public void GhostAndPlacedDiverter_HaveTheirPortsWhereTheRotationSays(Side entry)
        {
            Open(DiverterBenchCase.BothDeliver);
            _session.SelectTool(PlanTool.Diverter);
            CornerPlacementTests.Aim(_session, PlanTool.Diverter, entry, entry.Opposite());
            _view.SetPointedCell(D);
            Transform ghost = _board.Find("PlacementPreview/Ghost_3_2");
            AssertPorts(ghost, entry);
            Material good = _board.GetComponent<BoardPresentationStyle>().GhostMaterial;
            foreach (Renderer renderer in ghost.GetComponentsInChildren<Renderer>())
                foreach (Material used in renderer.sharedMaterials) Assert.AreSame(good, used, renderer.name);

            Assert.AreEqual(TapOutcome.Placed, _session.Tap(D));
            AssertPorts(Belt(D), entry);
            Assert.AreEqual(DiverterPosition.Neutral, Placed().Target);
            Assert.AreEqual(0f, Placed().Angle);
        }

        private void AssertPorts(Transform piece, Side entry)
        {
            foreach (var port in new[]
                     {
                         new { Name = "PORT_South_Input", Side = entry },
                         new { Name = "PORT_West_Output", Side = BranchResolver.LeftOf(entry) },
                         new { Name = "PORT_East_Output", Side = BranchResolver.RightOf(entry) }
                     })
            {
                Vector2 way = ParcelPath.Direction(port.Side);
                var expected = new Vector3(D.X + way.x * 0.5f, 0f, D.Y + way.y * 0.5f);
                Assert.Less(Vector3.Distance(expected, Named(piece, port.Name).position), 0.002f, port.Name + " entered " + entry);
            }
            Assert.AreEqual(0f, Named(piece, Deck).GetComponent<Renderer>().bounds.max.y, 0.001f, "deck at belt height");
        }

        [Test]
        public void APlacedDiverter_IsReselectedTurnedRemovedAndRestored_OnTheBoard()
        {
            Build(DiverterBenchCase.BothDeliver);
            Assert.AreEqual(TapOutcome.Selected, _session.Tap(D));
            _session.Rotate();
            AssertPorts(Belt(D), Side.North);
            _session.Undo(); // removes the selected piece
            Assert.IsNull(Belt(D));
            Assert.AreEqual(1, _session.Plan.GetRemaining(PieceKind.Diverter));
            _session.Undo();
            AssertPorts(Belt(D), Side.North);
            _session.Reset();
            Assert.IsNull(Belt(D));
            Assert.IsNull(Belt(Feed));
        }

        // ---------- Belt ----------

        private bool Active(Renderer deck, int slot)
        {
            string name = deck.sharedMaterials[slot].name;
            Assert.IsTrue(name == "MAT_CF_Belt_Scroll" || name == "MAT_CF_Belt_Plain", name);
            return name == "MAT_CF_Belt_Scroll";
        }

        private void AssertArms(bool left, bool right)
        {
            Renderer deck = Placed().BeltDeck;
            Assert.IsTrue(Active(deck, DiverterVisual.InSlot));
            Assert.AreEqual(left, Active(deck, DiverterVisual.LeftSlot), "left arm");
            Assert.AreEqual(right, Active(deck, DiverterVisual.RightSlot), "right arm");
            Assert.IsFalse(Active(deck, DiverterVisual.HubSlot));
        }

        [Test]
        public void TheArms_ShowThePlan_ThenTheOfferedWays_ThenOnlyTheChosenOne_ThenThePlanAgain()
        {
            Build(DiverterBenchCase.BothDeliver);
            AssertArms(true, true);
            RunUntil(() => _run.Choice != null);
            AssertArms(true, true);
            Assert.IsTrue(_run.ChooseBranch(South.Y < D.Y ? Side.South : Side.North));
            AssertArms(false, true);
            _run.StopToPlan();
            AssertArms(true, true);
        }

        [Test]
        public void AnUnconnectedSide_IsNeverShownActiveInARun()
        {
            Build(DiverterBenchCase.OnlyLeftConnected);
            _run.StartRun();
            RunUntil(() => _run.IsSwitching, start: false);
            AssertArms(true, false);
        }

        [Test]
        public void WithNothingConnected_NeitherArmIsShownActiveInARun()
        {
            Build(DiverterBenchCase.NothingConnected);
            AssertArms(true, true); // while planning both cells are still free to build on
            _run.StartRun();
            AssertArms(false, false);
            _run.StopToPlan();
            AssertArms(true, true);
        }

        private static IEnumerable<TestCaseData> Neighbours()
        {
            foreach (string kind in new[] { "straight", "corner" })
                for (int i = 0; i < 4; i++)
                    yield return new TestCaseData((Side)i, kind);
        }

        [TestCaseSource(nameof(Neighbours))]
        public void Chevrons_RunInAndOut_AndKeepSpacingAndPhaseAcrossThePorts(Side entry, string kind)
        {
            Open(DiverterBenchCase.BothDeliver);
            var cells = new List<GridPos>();
            for (int x = 0; x < 5; x++)
                for (int y = 0; y < 5; y++) cells.Add(new GridPos(x, y));
            var session = new PlanSession(new BuildPlan(new PlanSetup(5, 5, null, null, null, null, cells, 8, 8, false, diverterCount: 1)));
            var go = new GameObject("OpenBoard");
            SceneManager.MoveGameObjectToScene(go, _scene);
            _made.Add(go);
            var view = go.AddComponent<PlanBoardView>();
            view.Init(session, go.transform, null, null, null, _board.GetComponent<ConveyorVisualSet>(),
                _board.GetComponent<BoardPresentationStyle>());
            var middle = new GridPos(2, 2);
            System.Action<PlanTool, GridPos, Side, Side> put = (tool, cell, a, b) =>
                Assert.AreEqual(TapOutcome.Placed, CornerPlacementTests.Place(session, tool, cell, a, b), cell.ToString());
            put(PlanTool.Diverter, middle, entry, entry.Opposite());
            bool turned = kind == "corner";
            Side feederEntry = turned ? (Side)(((int)entry + 1) & 3) : entry;
            put(turned ? PlanTool.Corner : PlanTool.Straight, middle.Step(entry), feederEntry, entry.Opposite());
            Side[] ways = BranchResolver.Branches(PieceKind.Diverter, entry);
            foreach (Side way in ways)
                put(turned ? PlanTool.Corner : PlanTool.Straight, middle.Step(way), way.Opposite(),
                    turned ? (Side)(((int)way + 1) & 3) : way);

            Renderer deck = view.DiverterOn(middle).BeltDeck;
            var centre = new Vector2(middle.X, middle.Y);
            foreach (Side port in ways.Concat(new[] { entry }))
            {
                Vector2 outward = ParcelPath.Direction(port);
                Vector2 travel = port == entry ? -outward : outward;
                var across = new Vector2(-travel.y, travel.x);
                Transform belt = go.transform.Find("PlayerBelts/Belt_" + middle.Step(port).X + "_" + middle.Step(port).Y);
                Renderer other = belt.GetComponentsInChildren<Renderer>().Single(r => r.name == "CF_BeltTop" || r.name == "CF_CornerBeltTop");
                foreach (float reach in new[] { 0.45f, 0.47f })
                {
                    Vector2 at = centre + outward * reach;
                    float along = (Level04SceneTests.UvAt(deck, at + travel * 0.02f).x -
                                   Level04SceneTests.UvAt(deck, at - travel * 0.02f).x) / 0.04f;
                    Assert.AreEqual(1f, along, 0.02f, port + ": U rises one per metre the way the parcel goes, at " + reach);
                }
                Vector2 edge = centre + outward * 0.5f;
                Vector2 mine = Level04SceneTests.UvAt(deck, edge - outward * 0.0004f),
                    theirs = Level04SceneTests.UvAt(other, edge + outward * 0.0004f);
                float step = port == entry ? 0.0008f : -0.0008f;
                float gap = Level04SceneTests.PhaseGap(mine.x, theirs.x + step);
                Assert.AreEqual(0.5f, mine.y, 0.01f, "centred on the lane");
                Assert.Less(gap, 0.004f, port + " phase on the centre line");
                TestContext.WriteLine(entry + " " + kind + " " + port + " gap " + (gap * 1000f).ToString("F1") + " mm");
            }
        }

        // ---------- Running ----------

        private void RunUntil(System.Func<bool> done, bool start = true)
        {
            if (start) _run.StartRun();
            for (int i = 0; i < 1500 && !done(); i++) _run.Advance(0.008f);
            Assert.IsTrue(done());
        }

        // Plays to the result, answering with `way` if asked, and checks every drawn step.
        private Trace Finish(Side? way)
        {
            var trace = new Trace();
            Vector3 at = _art.position;
            Quaternion facing = _art.rotation;
            float angle = 0f;
            for (int i = 0; i < 3000 && !_run.ResultVisible; i++)
            {
                if (_run.Choice != null)
                {
                    Assert.IsNotNull(way, "unexpected question");
                    trace.Asked = true;
                    Assert.AreEqual(0f, Placed().Angle, "the blade waits at rest to be told");
                    Assert.AreEqual(D.X - 0.5f, _parcel.position.x, 0.001f, "waiting short of the blade");
                    Assert.IsTrue(_driver.IsPaused);
                    Assert.IsTrue(_run.ChooseBranch(way.Value));
                }
                bool was = _run.IsSwitching;
                Vector3 held = _parcel.position;
                Quaternion heldFacing = _parcel.rotation;
                _run.Advance(0.008f);
                if (was && _run.IsSwitching)
                {
                    trace.SwitchFrames++;
                    Assert.AreEqual(held, _parcel.position, "the parcel stands while the blade travels");
                    Assert.AreEqual(heldFacing, _parcel.rotation);
                    Assert.IsTrue(_driver.IsPaused, "and so does the belt");
                }
                if (_run.IsSwitching)
                {
                    Assert.LessOrEqual(_parcel.position.x, D.X - 0.499f, "short of the diverter's blade");
                    Assert.IsTrue(Placed().IsMoving);
                }
                DiverterVisual d = Placed();
                if (_parcel.position.x > D.X - 0.45f && !_run.ParcelLost && d.Target != DiverterPosition.Neutral)
                    Assert.IsFalse(d.IsMoving, "never on the diverter while the blade travels");
                Assert.Less(Mathf.Abs(d.Angle - angle), 4f, "the blade never jumps");
                angle = d.Angle;
                Assert.Less(Vector3.Distance(at, _art.position), 0.05f, "jump at " + _art.position.ToString("F3"));
                Assert.Less(Quaternion.Angle(facing, _art.rotation), 12f, "snaps round at " + _art.position.ToString("F3"));
                at = _art.position;
                facing = _art.rotation;
            }
            Assert.IsTrue(_run.ResultVisible);
            return trace;
        }

        private class Trace
        {
            public bool Asked;
            public int SwitchFrames;
        }

        [Test]
        public void NothingMovesBeforeRun()
        {
            Build(DiverterBenchCase.BothDeliver);
            Vector3 at = _parcel.position;
            _run.Advance(1f);
            Assert.AreEqual(at, _parcel.position);
            Assert.AreEqual(0f, Placed().Angle);
            Assert.IsFalse(_run.IsSwitching);
        }

        [TestCase(DiverterBenchCase.OnlyLeftConnected, null, DiverterPosition.Left, true)]
        [TestCase(DiverterBenchCase.OnlyRightConnected, null, DiverterPosition.Right, true)]
        [TestCase(DiverterBenchCase.BothConnectedLeftDelivers, null, DiverterPosition.Left, true)]
        [TestCase(DiverterBenchCase.BothConnectedRightDelivers, null, DiverterPosition.Right, true)]
        [TestCase(DiverterBenchCase.BothDeliver, Side.North, DiverterPosition.Left, true)]
        [TestCase(DiverterBenchCase.BothDeliver, Side.South, DiverterPosition.Right, true)]
        [TestCase(DiverterBenchCase.BothDeadEnds, Side.North, DiverterPosition.Left, false)]
        [TestCase(DiverterBenchCase.BothDeadEnds, Side.South, DiverterPosition.Right, false)]
        public void TheParcel_WaitsForTheBlade_ThenGoesThroughSmoothly(DiverterBenchCase which, Side? way,
            DiverterPosition position, bool delivers)
        {
            Build(which);
            _run.StartRun();
            Trace trace = Finish(way);
            Assert.AreEqual(way.HasValue, trace.Asked);
            Assert.Greater(trace.SwitchFrames, 40, "the swing is seen");
            Assert.AreEqual(position, Placed().Target);
            Assert.AreEqual(DiverterVisual.AngleOf(position), Placed().Angle);
            if (delivers)
            {
                Assert.AreEqual(RunState.Won, _run.Session.State);
                GridPos dock = position == DiverterPosition.Left ? DiverterTestBench.LeftDockCell : DiverterTestBench.RightDockCell;
                Assert.Less(Vector3.Distance(new Vector3(dock.X - 0.055f, 0f, dock.Y), _parcel.position), 0.002f, "at rest in that receiver");
                Assert.IsTrue(_lamps.ReceiverActive || position == DiverterPosition.Right);
            }
            else
            {
                Assert.AreEqual(RunState.Failed, _run.Session.State);
                Assert.AreEqual(position == DiverterPosition.Left ? North : South, _run.Session.LastResult.Cell.Value);
                Assert.IsTrue(_run.ParcelLost);
            }
        }

        [TestCase(DiverterBenchCase.BothDeliver, Side.North)]
        [TestCase(DiverterBenchCase.BothDeliver, Side.South)]
        public void OnTheDiverter_TheParcelFollowsTheQuarterCircle_FacingAlongIt(DiverterBenchCase which, Side way)
        {
            Build(which);
            RunUntil(() => _run.Choice != null);
            Assert.IsTrue(_run.ChooseBranch(way));
            float turn = way == Side.North ? 1f : -1f;
            var pivot = new Vector2(D.X - 0.5f, D.Y + 0.5f * turn);
            int samples = 0;
            for (int i = 0; i < 400 && !_run.ResultVisible; i++)
            {
                _run.Advance(0.008f);
                var p = new Vector2(_parcel.position.x, _parcel.position.z);
                if (p.x <= D.X - 0.499f || Mathf.Abs(p.y - D.Y) >= 0.49f) continue;
                samples++;
                Assert.AreEqual(0.5f, Vector2.Distance(p, pivot), 0.002f, "on the arc at " + p.ToString("F3"));
            }
            Assert.Greater(samples, 30);
        }

        [Test]
        public void NothingConnected_TheBladeStaysAtRest_AndTheParcelStopsAgainstIt()
        {
            Build(DiverterBenchCase.NothingConnected);
            _run.StartRun();
            Trace trace = Finish(null);
            Assert.AreEqual(0, trace.SwitchFrames);
            Assert.AreEqual(DiverterPosition.Neutral, Placed().Target);
            Assert.AreEqual(RunState.Failed, _run.Session.State);
            Assert.AreEqual(D, _run.Session.LastResult.Cell.Value);
            Assert.IsTrue(_run.ParcelLost);
            Bounds lying = ArtBounds();
            Assert.AreEqual(D.X - 0.02f, lying.max.x, 0.004f, "its front just short of the blade's tip");
            Assert.AreEqual(D.Y, lying.center.z, 0.02f, "no way was invented");
            Assert.AreEqual(0f, lying.min.y, 0.003f, "upright on the belt");
        }

        [Test]
        public void PauseMidSwitch_FreezesBladeRodAndParcel_ResumeFinishes_StopRestores()
        {
            Build(DiverterBenchCase.BothDeliver);
            RunUntil(() => _run.Choice != null);
            Assert.IsTrue(_run.ChooseBranch(Side.North));
            Assert.IsTrue(_run.IsSwitching);
            for (int i = 0; i < 20; i++) _run.Advance(0.01f);
            DiverterVisual d = Placed();
            Assert.That(d.Angle, Is.InRange(-35f, -5f), "half way");
            _run.TogglePause();
            float angle = d.Angle;
            Vector3 rod = d.ActuatorRod.localPosition, parcel = _parcel.position;
            Quaternion blade = d.GuideBlade.localRotation;
            for (int i = 0; i < 100; i++) _run.Advance(0.05f);
            Assert.AreEqual(angle, d.Angle);
            Assert.AreEqual(rod, d.ActuatorRod.localPosition);
            Assert.AreEqual(blade, d.GuideBlade.localRotation);
            Assert.AreEqual(parcel, _parcel.position);
            Assert.IsTrue(_driver.IsPaused);

            _run.TogglePause();
            Assert.IsTrue(_driver.IsPaused, "the belt waits for the blade");
            _run.Advance(0.01f);
            Assert.Less(d.Angle, angle);
            RunUntil(() => !_run.IsSwitching, start: false);
            Assert.AreEqual(DiverterVisual.LeftAngle, d.Angle);
            Assert.IsTrue(_driver.IsRunning);

            _run.StopToPlan();
            d = Placed();
            Assert.AreEqual(0f, d.Angle);
            Assert.AreEqual(DiverterPosition.Neutral, d.Target);
            Assert.AreEqual(new Vector3(0f, 0f, 2f), _parcel.position);
            Assert.AreEqual(2, _session.Plan.PlacedCount);
        }

        [Test]
        public void TryAgain_RepeatsTheRoute_AndEditRoute_KeepsThePiecesAndInventory()
        {
            Build(DiverterBenchCase.OnlyRightConnected);
            for (int attempt = 0; attempt < 2; attempt++)
            {
                if (attempt == 0) _run.StartRun(); else _run.RunAgain();
                Assert.AreEqual(0f, Placed().Angle, "starts from rest");
                Finish(null);
                Assert.AreEqual(DiverterVisual.RightAngle, Placed().Angle);
                Assert.AreEqual(RunState.Won, _run.Session.State);
            }
            _run.StopToPlan();
            Assert.AreEqual(PlayMode.Plan, _run.Mode);
            Assert.AreEqual(2, _session.Plan.PlacedCount);
            Assert.AreEqual(0, _session.Plan.GetRemaining(PieceKind.Diverter));
            Assert.AreEqual(0f, Placed().Angle);
        }

        // ---------- Clearance ----------

        private static IEnumerable<TestCaseData> Routes()
        {
            yield return new TestCaseData(DiverterBenchCase.BothDeliver, Side.North);
            yield return new TestCaseData(DiverterBenchCase.BothDeliver, Side.South);
            yield return new TestCaseData(DiverterBenchCase.BothDeadEnds, Side.North);
            yield return new TestCaseData(DiverterBenchCase.BothDeadEnds, Side.South);
            yield return new TestCaseData(DiverterBenchCase.NothingConnected, Side.North);
        }

        [TestCaseSource(nameof(Routes))]
        public void TheParcel_CutsNoBladeActuatorRailBeltMachineOrRim(DiverterBenchCase which, Side way)
        {
            Build(which);
            var obstacles = new List<Vector3>();
            foreach (GameObject root in _scene.GetRootGameObjects().Where(r => r.activeSelf && r.transform != _board))
                if (root.name.Contains("Scanner") || root.name.Contains("Receiver") || root.name.Contains("SOURCE"))
                    Level04SceneTests.AddTriangles(root.transform, obstacles);
            foreach (Transform part in _board.Find("Environment"))
                if (part.name.StartsWith("Rim_") && part.gameObject.activeSelf) Level04SceneTests.AddTriangles(part, obstacles);
            Bounds box = LocalArt();
            box.Expand(-0.006f);
            _run.StartRun();
            Level04SceneTests.AddTriangles(_board.Find("PlayerBelts"), obstacles);
            Transform assembly = Placed().MovingAssembly;
            var still = new List<Vector3>();
            Level04SceneTests.AddTriangles(assembly, still);
            // the moving parts are taken out of the fixed list and read afresh at every step
            var fixedOnes = new List<Vector3>();
            var moving = new HashSet<Vector3>(still);
            for (int t = 0; t < obstacles.Count; t += 3)
                if (!(moving.Contains(obstacles[t]) && moving.Contains(obstacles[t + 1]) && moving.Contains(obstacles[t + 2])))
                    fixedOnes.AddRange(new[] { obstacles[t], obstacles[t + 1], obstacles[t + 2] });
            Assert.Less(fixedOnes.Count, obstacles.Count);

            float closest = float.PositiveInfinity;
            for (int i = 0; i < 3000 && !_run.ResultVisible; i++)
            {
                if (_run.Choice != null) Assert.IsTrue(_run.ChooseBranch(way));
                _run.Advance(0.012f);
                Matrix4x4 toParcel = _art.worldToLocalMatrix;
                Bounds now = ArtBounds();
                Assert.GreaterOrEqual(now.min.y, -0.043f);
                var parts = new List<Vector3>();
                Level04SceneTests.AddTriangles(assembly, parts);
                closest = Mathf.Min(closest, Gap(_art, LocalArt(), assembly));
                foreach (List<Vector3> set in new[] { fixedOnes, parts })
                    for (int t = 0; t < set.Count; t += 3)
                    {
                        var near = new Bounds(set[t], Vector3.zero);
                        near.Encapsulate(set[t + 1]);
                        near.Encapsulate(set[t + 2]);
                        if (!now.Intersects(near)) continue;
                        if (Level04SceneTests.Overlaps(box, toParcel.MultiplyPoint3x4(set[t]), toParcel.MultiplyPoint3x4(set[t + 1]),
                                toParcel.MultiplyPoint3x4(set[t + 2])))
                            Assert.Fail((set == parts ? "cuts the mechanism" : "cuts geometry") + " near " + set[t].ToString("F3") +
                                        " with the parcel at " + _art.position.ToString("F3"));
                    }
            }
            Assert.IsTrue(_run.ResultVisible);
            TestContext.WriteLine(which + " " + way + ": " + _run.Session.State + ", closest to the moving parts " +
                                  (closest * 1000f).ToString("F1") + " mm");
        }

        // Smallest distance from a vertex of the moving parts to the parcel's own box.
        private static float Gap(Transform parcel, Bounds local, Transform assembly)
        {
            float best = float.PositiveInfinity;
            foreach (MeshFilter filter in assembly.GetComponentsInChildren<MeshFilter>())
                foreach (Vector3 v in filter.sharedMesh.vertices)
                {
                    Vector3 p = parcel.InverseTransformPoint(filter.transform.TransformPoint(v));
                    best = Mathf.Min(best, parcel.TransformVector(p - local.ClosestPoint(p)).magnitude);
                }
            return best;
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

        // ---------- HUD ----------

        [TestCase(1080, 1920)]
        [TestCase(1080, 2400)]
        [TestCase(1920, 1080)]
        [TestCase(2400, 1080)]
        [TestCase(1536, 2048)]
        public void Hud_HasADiverterTool_AndAsksLeftOrRight(int width, int height)
        {
            Build(DiverterBenchCase.BothDeliver);
            PlanHud hud = PlanHud.Create(_session, _run, _level.Title, _level.Subtitle, true);
            _made.Add(hud.gameObject);
            _session.SelectTool(PlanTool.Diverter);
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

            Level04SceneTests.AssertFits(safe, "Tray/PlanRow/", scale, minimum,
                "StraightButton", "CornerButton", "JunctionButton", "RotateButton", "UndoButton", "ResetButton", "RunButton");
            HudAssert.Tile(hud, PlanTool.Diverter, "JunctionButton", "DIVERTER", 0);
            HudAssert.Enters(hud, PlanTool.Diverter, Side.West);

            RunUntil(() => _run.Choice != null);
            Canvas.ForceUpdateCanvases();
            Level04SceneTests.AssertFits(safe, "Tray/RunRow/", scale, minimum, "LeftButton", "RightButton", "PauseButton", "StopButton");
            Transform row = safe.Find("Tray/RunRow");
            Assert.IsFalse(row.Find("AheadButton").gameObject.activeSelf);
            StringAssert.Contains("LEFT\nNorth", row.Find("LeftButton").GetComponentInChildren<Text>().text);
            StringAssert.Contains("\nSouth", row.Find("RightButton").GetComponentInChildren<Text>().text);
            row.Find("RightButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(_run.IsSwitching, "the button moves the blade");
            Assert.AreEqual(DiverterPosition.Right, Placed().Target);
            StringAssert.Contains("switching RIGHT", safe.Find("Tray/Status").GetComponent<Text>().text);
        }

        // ---------- Sorting (SortTwoTypes: A, B, A; the receiver for A on the LEFT, for B on the RIGHT) ----------

        // The tags standing over the diverter, by type: where each one is.
        private Dictionary<string, Vector3> SortMarks()
        {
            var marks = new Dictionary<string, Vector3>();
            Transform root = Belt(D).Find(PlanBoardView.SortMarksName);
            Assert.IsNotNull(root, "a sorting diverter shows its rule");
            foreach (PackageTag tag in root.GetComponentsInChildren<PackageTag>()) marks.Add(tag.TypeId, tag.transform.position);
            return marks;
        }

        [Test]
        public void SortingDiverter_ShowsEachTypeBesideTheWayItGoes_AndFollowsTheRule()
        {
            Build(DiverterBenchCase.SortTwoTypes);
            Dictionary<string, Vector3> marks = SortMarks();
            Assert.AreEqual(2, marks.Count);
            foreach (Vector3 at in marks.Values)
            {
                Assert.Greater(at.z, D.Y + 0.05f, "both start on the LEFT (North) side");
                Assert.Greater(at.x, D.X + 0.1f, "on the closed side, out of the parcels' way");
                Assert.Less(Mathf.Abs(at.x - D.X), 0.5f);
                Assert.Less(Mathf.Abs(at.z - D.Y), 0.5f);
            }

            _session.Tap(D); // select the diverter
            Assert.AreEqual(PlanResult.Ok, _session.FlipSort(PackageCatalogue.B));
            marks = SortMarks();
            Assert.Greater(marks[PackageCatalogue.A].z, D.Y + 0.05f, "A still LEFT");
            Assert.Less(marks[PackageCatalogue.B].z, D.Y - 0.05f, "B now RIGHT (South)");
        }

        [Test]
        public void AnUntypedBench_HasNoSortMarks()
        {
            Build(DiverterBenchCase.BothDeliver);
            Assert.IsNull(Belt(D).Find(PlanBoardView.SortMarksName));
        }

        [TestCase(1920, 1080)]
        [TestCase(2400, 1080)]
        [TestCase(1080, 1920)]
        public void Hud_WithTheSortingDiverterSelected_OffersOneButtonPerType_InPlaceOfTheBelts(int width, int height)
        {
            Build(DiverterBenchCase.SortTwoTypes);
            PlanHud hud = PlanHud.Create(_session, _run, _level.Title, _level.Subtitle, true);
            _made.Add(hud.gameObject);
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
            Transform row = safe.Find("Tray/PlanRow");
            Assert.IsFalse(row.Find("SortRow").gameObject.activeSelf, "nothing to sort until the diverter is selected");

            _session.Tap(D);
            Canvas.ForceUpdateCanvases();
            Assert.IsTrue(row.Find("SortRow").gameObject.activeSelf);
            Assert.IsFalse(row.Find("StraightButton").gameObject.activeSelf, "the belts give way to the rule");
            float minimum = PlanInputController.TouchPixels(0f, width, height) - 0.5f;
            Level04SceneTests.AssertFits(safe, "Tray/PlanRow/", scale, minimum, "RotateButton", "UndoButton", "ResetButton", "RunButton");
            Level04SceneTests.AssertFits(safe, "Tray/PlanRow/SortRow/", scale, minimum, "Sort_A", "Sort_B");
            Text b = row.Find("SortRow/Sort_B").GetComponentInChildren<Text>();
            Assert.AreEqual("TYPE B\n\u25C0 LEFT", b.text);

            row.Find("SortRow/Sort_B").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(PlanHud.SortLabel(PackageCatalogue.B, SortTurn.Right), b.text);
            Assert.AreEqual(SortTurn.Right, _session.Plan.GetPiece(D).Sort.TurnFor(PackageCatalogue.B));

            _session.ClearSelection();
            Assert.IsFalse(row.Find("SortRow").gameObject.activeSelf);
            Assert.IsTrue(row.Find("StraightButton").gameObject.activeSelf);
        }

        [Test]
        public void SortingRun_InTheScene_DeliversEveryParcelToItsTypesReceiver()
        {
            Build(DiverterBenchCase.SortTwoTypes);
            _session.Tap(D);
            _session.FlipSort(PackageCatalogue.B);
            _session.ClearSelection();
            var targets = new List<DiverterPosition>();
            RunUntil(() =>
            {
                DiverterVisual blade = Placed();
                if (targets.Count == 0 || targets[targets.Count - 1] != blade.Target) targets.Add(blade.Target);
                return _run.Session.State == RunState.Won || _run.Session.State == RunState.Failed;
            });
            Assert.AreEqual(RunState.Won, _run.Session.State, RunFeedback.Describe(_run.Session.LastResult));
            CollectionAssert.IsSubsetOf(new[] { DiverterPosition.Left, DiverterPosition.Right }, targets);
            int last = targets.LastIndexOf(DiverterPosition.Left), right = targets.IndexOf(DiverterPosition.Right);
            Assert.Greater(last, right, "the blade swings back to LEFT for the second A");
        }
    }
}
