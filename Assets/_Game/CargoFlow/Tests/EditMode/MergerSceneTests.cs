using System.Collections.Generic;
using System.Linq;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using CargoFlow.Visuals;
using NUnit.Framework;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using PlayMode = CargoFlow.Gameplay.PlayMode;

namespace CargoFlow.Tests
{
    /// <summary>The merger's prefab and its two gates, and the saved technical test scene: preview and editing, the belt,
    /// two real parcels through both inputs, waiting and failing, clearance and the conveyor palette.</summary>
    public class MergerSceneTests
    {
        private const string ScenePath = "Assets/_Game/CargoFlow/Scenes/Dev/CargoFlowMergerTest.unity";
        private const string PrefabPath = "Assets/_Game/CargoFlow/Prefabs/PF_CF_Merger.prefab";
        private const string SourcePath = "Assets/_Game/CargoFlow/Art/CF_Merger_v001/CF_Merger_v001.fbx";
        private const string Deck = "Conveyor_Belt";
        private const float Frame = 0.008f;
        private static readonly GridPos M = MergerTestBench.MergerCell, WestFeed = MergerTestBench.WestFeedCell;
        private static readonly GridPos EastFeed = MergerTestBench.EastFeedCell, Out = MergerTestBench.OutCell;
        private const string WestId = MergerTestBench.WestParcel, EastId = MergerTestBench.EastParcel;

        private Scene _scene;
        private Transform _board;
        private PlanSession _session;
        private PlanBoardView _view;
        private RunController _run;
        private CF_BeltScrollDriver _driver;
        private MachineIndicators _lamps;
        private LevelDefinition _level;
        private readonly Dictionary<string, Transform> _parcel = new Dictionary<string, Transform>();
        private readonly Dictionary<string, Transform> _art = new Dictionary<string, Transform>();
        private readonly List<GameObject> _made = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _made) Object.DestroyImmediate(go);
            _made.Clear();
            _parcel.Clear();
            _art.Clear();
            if (_scene.IsValid()) EditorSceneManager.ClosePreviewScene(_scene);
            _scene = default(Scene);
        }

        private void Open(MergerBenchCase which)
        {
            _scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            _board = _scene.GetRootGameObjects().Single(r => r.activeSelf && r.name == "CargoFlowPrototype").transform;
            var bench = _board.GetComponent<MergerTestBench>();
            bench.Case = which;
            bench.Arrange();
            _level = bench.Definition();
            _session = new PlanSession(_level.CreatePlan());
            _view = _board.gameObject.AddComponent<PlanBoardView>();
            _view.Init(_session, _board, null, null, null, _board.GetComponent<ConveyorVisualSet>(),
                _board.GetComponent<BoardPresentationStyle>());
            var input = _board.gameObject.AddComponent<PlanInputController>();
            var driver = new GameObject("TestBeltDriver"); // no material: nothing is written into the shared one
            SceneManager.MoveGameObjectToScene(driver, _scene);
            _driver = driver.AddComponent<CF_BeltScrollDriver>();
            _run = _board.gameObject.AddComponent<RunController>();
            _run.Init(_session, _view, input, _board, null, _level.ParcelIds, _driver, _level);
            foreach (string id in _level.ParcelIds)
            {
                _parcel[id] = _board.Find("Level/Parcel_" + id);
                _art[id] = _parcel[id].Find("PF_CF_Parcel");
                _parcel[id].GetComponent<SourceEmergence>().Init(_run);
            }
            _lamps = _board.GetComponent<MachineIndicators>();
            _lamps.Init(_run);
        }

        private void Put(PlanTool tool, GridPos cell, Side entry, Side exit)
        {
            Assert.AreEqual(TapOutcome.Placed, CornerPlacementTests.Place(_session, tool, cell, entry, exit), cell.ToString());
        }

        private void Build(MergerBenchCase which)
        {
            Open(which);
            if (MergerTestBench.HasWest(which)) Put(PlanTool.Straight, WestFeed, Side.West, Side.East);
            Put(PlanTool.Merger, M, Side.North, Side.South);
        }

        private Transform Belt(GridPos cell) { return _board.Find("PlayerBelts/Belt_" + cell.X + "_" + cell.Y); }

        private MergerVisual Gates() { return _view.MergerOn(M); }

        private static Transform Named(Transform root, string name)
        {
            return root.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);
        }

        private MergerVisual Alone()
        {
            _scene = EditorSceneManager.NewPreviewScene();
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), _scene);
            return go.GetComponent<MergerVisual>();
        }

        // The imported model's meshes are not readable the ordinary way.
        private static void Read(Mesh mesh, out Vector3[] vertices, out Vector2[] uv, out int[][] triangles)
        {
            using (Mesh.MeshDataArray array = MeshUtility.AcquireReadOnlyMeshData(mesh))
            {
                Mesh.MeshData data = array[0];
                var v = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp);
                data.GetVertices(v);
                vertices = v.ToArray();
                var t = new NativeArray<Vector2>(data.vertexCount, Allocator.Temp);
                data.GetUVs(0, t);
                uv = t.ToArray();
                triangles = new int[data.subMeshCount][];
                for (int s = 0; s < data.subMeshCount; s++)
                {
                    var ix = new NativeArray<int>(data.GetSubMesh(s).indexCount, Allocator.Temp);
                    data.GetIndices(ix, s);
                    triangles[s] = ix.ToArray();
                }
            }
        }

        private static void Triangles(Transform root, List<Vector3> into)
        {
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>())
            {
                Vector3[] v;
                Vector2[] uv;
                int[][] t;
                Read(filter.sharedMesh, out v, out uv, out t);
                foreach (int[] sub in t)
                    foreach (int index in sub) into.Add(filter.transform.TransformPoint(v[index]));
            }
        }

        // Triangles that stand still, sorted by the board cells they reach into, so that a parcel is only tried against
        // those around it.
        private class Solid
        {
            private readonly Dictionary<Vector2Int, List<int>> _cells = new Dictionary<Vector2Int, List<int>>();
            public readonly List<Vector3> Points = new List<Vector3>();
            private readonly List<Bounds> _bounds = new List<Bounds>();

            public void Add(Vector3 a, Vector3 b, Vector3 c)
            {
                var box = new Bounds(a, Vector3.zero);
                box.Encapsulate(b);
                box.Encapsulate(c);
                if (box.max.y < 0.0025f) return; // under the deck the parcels ride on
                int index = _bounds.Count;
                _bounds.Add(box);
                Points.Add(a);
                Points.Add(b);
                Points.Add(c);
                foreach (Vector2Int cell in Cells(box))
                {
                    List<int> list;
                    if (!_cells.TryGetValue(cell, out list)) _cells[cell] = list = new List<int>();
                    list.Add(index);
                }
            }

            private static IEnumerable<Vector2Int> Cells(Bounds box)
            {
                for (int x = Mathf.RoundToInt(box.min.x); x <= Mathf.RoundToInt(box.max.x); x++)
                    for (int z = Mathf.RoundToInt(box.min.z); z <= Mathf.RoundToInt(box.max.z); z++)
                        yield return new Vector2Int(x, z);
            }

            // The first vertex of a triangle that cuts the box, given in the parcel's own space; null if none does.
            public Vector3? Cut(Bounds around, Bounds box, Matrix4x4 toParcel)
            {
                foreach (Vector2Int cell in Cells(around))
                {
                    List<int> list;
                    if (!_cells.TryGetValue(cell, out list)) continue;
                    foreach (int i in list)
                        if (around.Intersects(_bounds[i]) && Level04SceneTests.Overlaps(box, toParcel.MultiplyPoint3x4(Points[i * 3]),
                                toParcel.MultiplyPoint3x4(Points[i * 3 + 1]), toParcel.MultiplyPoint3x4(Points[i * 3 + 2])))
                            return Points[i * 3];
                }
                return null;
            }
        }

        // A gate bar's triangles in its own space, read once.
        private static Vector3[] LocalTriangles(Transform part)
        {
            var world = new List<Vector3>();
            Triangles(part, world);
            return world.Select(v => part.InverseTransformPoint(v)).ToArray();
        }

        private static Bounds BoundsOf(Transform root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        private static void Near(Vector3 expected, Vector3 actual, float within, string what)
        {
            Assert.Less(Vector3.Distance(expected, actual), within, what + " " + actual.ToString("F4"));
        }

        // ---------- The asset ----------

        [Test]
        public void Prefab_HasTwoInputsOneOutput_TheOtherPiecesDeckAndFootprint_AndEveryPartReferenced()
        {
            MergerVisual m = Alone();
            Transform root = m.transform;
            var ports = root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("PORT_")).ToArray();
            CollectionAssert.AreEquivalent(new[] { "PORT_West_Input", "PORT_East_Input", "PORT_South_Output" },
                ports.Select(p => p.name).ToArray(), "no North port");
            Near(new Vector3(-0.5f, 0.146f, 0f), Named(root, "PORT_West_Input").position, 0.002f, "West");
            Near(new Vector3(0.5f, 0.146f, 0f), Named(root, "PORT_East_Input").position, 0.002f, "East");
            Near(new Vector3(0f, 0.146f, -0.5f), Named(root, "PORT_South_Output").position, 0.002f, "South");
            Bounds all = BoundsOf(root);
            Assert.AreEqual(0f, all.min.y, 0.001f);
            Assert.AreEqual(1f, all.size.x, 0.002f);
            Assert.AreEqual(1f, all.size.z, 0.002f);
            Assert.AreEqual(0.146f, m.BeltDeck.bounds.max.y, 0.001f);
            Mesh deck = m.BeltDeck.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] output = deck.GetTriangles(MergerVisual.OutSlot)
                .Select(i => m.BeltDeck.transform.TransformPoint(deck.vertices[i])).ToArray();
            Assert.AreEqual(0.802f, output.Max(p => p.x) - output.Min(p => p.x), 0.005f, "the output is as wide as the other belts");
            Assert.AreEqual(-0.5f, output.Min(p => p.z), 0.002f);
            foreach (Object part in new Object[]
                     {
                         m.FirstPivot, m.FirstGate, m.FirstActuator, m.SecondPivot, m.SecondGate, m.SecondActuator, m.OpenLamp,
                         m.ClosedLamp, m.StaticBase, m.BeltDeck, m.MergeSurface, m.FirstRail, m.SecondRail, m.OutputRails,
                         m.PortHousings
                     })
                Assert.IsTrue(part != null);
            Assert.AreEqual("West_Gate_Pivot", m.FirstPivot.name);
            Assert.AreEqual("East_Gate_Pivot", m.SecondPivot.name);
            Assert.AreSame(m.FirstPivot, m.FirstGate.parent);
            Assert.AreSame(m.SecondPivot, m.SecondGate.parent);
            Near(new Vector3(-0.365f, 0.208f, 0.415f), m.FirstPivot.position, 0.002f, "West pivot");
            Near(new Vector3(0.365f, 0.208f, 0.415f), m.SecondPivot.position, 0.002f, "East pivot");
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                Assert.IsTrue(t.lossyScale.x > 0f && t.lossyScale.y > 0f && t.lossyScale.z > 0f, "no negative scale: " + t.name);
        }

        [Test]
        public void TheBeltDeckIsARegroupedCopy_TheSourceModelIsAsImported()
        {
            MergerVisual m = Alone();
            Mesh copy = m.BeltDeck.GetComponent<MeshFilter>().sharedMesh;
            Mesh source = AssetDatabase.LoadAllAssetsAtPath(SourcePath).OfType<Mesh>().Single(x => x.name == Deck);
            Vector3[] v;
            Vector2[] uv;
            int[][] t;
            Read(source, out v, out uv, out t);
            Assert.AreEqual(2, t.Length);
            Assert.AreEqual(4, copy.subMeshCount, "first input, second, output, hub");
            CollectionAssert.AreEqual(v, copy.vertices, "not remodelled");
            CollectionAssert.AreEqual(uv, copy.uv);
            Assert.AreEqual(t.Sum(s => s.Length), copy.triangles.Length);
            CollectionAssert.AreEqual(new[] { "MAT_CF_Belt_Scroll", "MAT_CF_Belt_Scroll", "MAT_CF_Belt_Scroll", "MAT_CF_Belt_Plain" },
                m.BeltDeck.sharedMaterials.Select(x => x.name).ToArray(), "the shared belt materials");
        }

        [Test]
        public void SavedTestScene_IsDressedForTheBench_AndIsNotInTheBuild()
        {
            Open(MergerBenchCase.Simultaneous);
            Assert.IsNull(_board.GetComponent<LevelSelection>(), "not a level");
            Assert.IsNull(_board.GetComponent<DiverterTestBench>());
            Assert.AreEqual("PF_CF_Merger", _board.GetComponent<ConveyorVisualSet>().MergerPrefab.name);
            GameObject[] roots = _scene.GetRootGameObjects().Where(r => r.activeSelf).ToArray();
            Assert.AreEqual(2, roots.Count(r => r.name.StartsWith("PARCEL SOURCE MACHINE")));
            Assert.AreEqual(1, roots.Count(r => r.name.StartsWith("CF_DestinationReceiver")));
            Assert.AreEqual(0, roots.Count(r => r.name.Contains("Scanner")));
            MergerTestBench bench = _board.GetComponent<MergerTestBench>();
            Assert.AreNotSame(bench.West.Machine, bench.East.Machine);
            Assert.AreNotSame(bench.West.Parcel, bench.East.Parcel);
            Assert.AreEqual(180f, bench.East.Machine.eulerAngles.y, 0.01f, "the East source faces West");
            Near(new Vector3(0.63f, 0f, 2f), bench.West.Anchor.position, 0.001f, "West mouth");
            Near(new Vector3(3.37f, 0f, 2f), bench.East.Anchor.position, 0.001f, "East mouth");
            CollectionAssert.DoesNotContain(EditorBuildSettings.scenes.Select(s => s.path).ToArray(), ScenePath);
        }

        // ---------- The gates ----------

        [Test]
        public void ClosedTheGateLiesAcrossItsInput_OpenItIsLiftedClear()
        {
            MergerVisual m = Alone();
            foreach (MergerGate gate in new[] { MergerGate.First, MergerGate.Second })
            {
                Renderer bar = (gate == MergerGate.First ? m.FirstGate : m.SecondGate).GetComponent<Renderer>();
                float side = gate == MergerGate.First ? -1f : 1f;
                Bounds shut = bar.bounds;
                Assert.AreEqual(0.190f, shut.min.y, 0.003f);
                Assert.AreEqual(0.226f, shut.max.y, 0.003f);
                Assert.AreEqual(0.130f, shut.min.z, 0.003f);
                Assert.AreEqual(side * 0.365f, shut.center.x, 0.003f);
                m.SetTarget(gate);
                m.Advance(2f);
                Assert.IsTrue(m.IsOpen(gate));
                Assert.AreEqual(MergerVisual.OpenAngle, m.AngleOf(gate), 0.0001f);
                Bounds up = bar.bounds;
                Assert.AreEqual(0.493f, up.max.y, 0.004f);
                Assert.AreEqual(0.358f, up.min.z, 0.004f, "clear of a parcel, which reaches 0.251");
                Assert.GreaterOrEqual(up.min.y, 0.18f, "never below where it lay");
                m.ResetToClosed();
                Near(shut.center, bar.bounds.center, 0.0001f, "as authored again");
            }
        }

        [Test]
        public void TheGates_SwingSmoothly_NeverTogether_AndNothingElseMoves()
        {
            MergerVisual m = Alone();
            Transform[] still = m.StaticBase.GetComponentsInChildren<Transform>(true)
                .Concat(new[] { m.FirstActuator.transform, m.SecondActuator.transform }).ToArray();
            Matrix4x4[] before = still.Select(t => t.localToWorldMatrix).ToArray();
            Quaternion rest1 = m.FirstPivot.localRotation, rest2 = m.SecondPivot.localRotation;
            var plan = new[] { MergerGate.First, MergerGate.Second, MergerGate.First, MergerGate.None, MergerGate.Second };
            MergerGate from = MergerGate.None;
            foreach (MergerGate target in plan)
            {
                float a = m.AngleOf(MergerGate.First), b = m.AngleOf(MergerGate.Second), time = 0f;
                m.SetTarget(target);
                Assert.AreEqual(a, m.AngleOf(MergerGate.First), "no jump on being told");
                while (m.IsMoving)
                {
                    m.Advance(0.005f);
                    time += 0.005f;
                    float a2 = m.AngleOf(MergerGate.First), b2 = m.AngleOf(MergerGate.Second);
                    Assert.IsTrue(m.IsClosed(MergerGate.First) || m.IsClosed(MergerGate.Second), "never both off closed");
                    Assert.That(a2, Is.InRange(MergerVisual.OpenAngle, 0f), "no overshoot");
                    Assert.That(b2, Is.InRange(MergerVisual.OpenAngle, 0f));
                    Assert.Less(Mathf.Abs(a2 - a), 3f, "no jump");
                    Assert.Less(Mathf.Abs(b2 - b), 3f);
                    a = a2;
                    b = b2;
                    Assert.Less(time, 2f);
                }
                int swings = (from != MergerGate.None ? 1 : 0) + (target != MergerGate.None ? 1 : 0);
                Assert.AreEqual(swings * MergerVisual.SwingSeconds, time, 0.011f, from + " to " + target);
                from = target;
            }
            for (int i = 0; i < still.Length; i++) Assert.AreEqual(before[i], still[i].localToWorldMatrix, still[i].name);
            m.ResetToClosed();
            Assert.Less(Quaternion.Angle(rest1, m.FirstPivot.localRotation), 0.001f);
            Assert.Less(Quaternion.Angle(rest2, m.SecondPivot.localRotation), 0.001f);
            Assert.AreEqual(MergerGate.None, m.Target);
            Assert.IsFalse(m.IsMoving);
        }

        [Test]
        public void EachActuatorsLamp_IsGreenOnlyWhileItsGateIsFullyOpen()
        {
            MergerVisual m = Alone();
            Color green = m.OpenLamp.GetColor("_BaseColor"), amber = m.ClosedLamp.GetColor("_BaseColor");
            Assert.Greater(Mathf.Abs(green.r - amber.r), 0.5f);
            m.ResetToClosed();
            Shows(amber, m.FirstActuator);
            Shows(amber, m.SecondActuator);
            m.SetTarget(MergerGate.Second);
            m.Advance(0.15f);
            Shows(amber, m.SecondActuator, "still on its way");
            m.Advance(0.2f);
            Shows(green, m.SecondActuator);
            Shows(amber, m.FirstActuator);
        }

        private static void Shows(Color expected, Renderer actuator, string what = null)
        {
            Color c = Lamp(actuator);
            Assert.Less(Mathf.Abs(c.r - expected.r) + Mathf.Abs(c.g - expected.g) + Mathf.Abs(c.b - expected.b), 0.01f,
                what + " " + c);
        }

        private static Color Lamp(Renderer actuator)
        {
            var block = new MaterialPropertyBlock();
            actuator.GetPropertyBlock(block, 2);
            return block.GetColor("_BaseColor");
        }

        // ---------- Placement ----------

        [TestCase(Side.South)]
        [TestCase(Side.West)]
        [TestCase(Side.North)]
        [TestCase(Side.East)]
        public void GhostAndPlacedMerger_HaveTheirPortsWhereTheRotationSays(Side output)
        {
            Open(MergerBenchCase.Simultaneous);
            CornerPlacementTests.Aim(_session, PlanTool.Merger, output.Opposite(), output);
            _view.SetPointedCell(M);
            Transform ghost = _board.Find("PlacementPreview/Ghost_2_2");
            Assert.IsNotNull(ghost);
            AssertPorts(ghost, output);
            TapOutcome outcome = _session.Tap(M);
            Assert.AreEqual(_view.PreviewValid || outcome == TapOutcome.Placed ? TapOutcome.Placed : TapOutcome.Rejected, outcome);
            Assert.AreEqual(TapOutcome.Placed, outcome);
            AssertPorts(Belt(M), output);
            Assert.AreEqual(MergerGate.None, Gates().Target);
            Assert.AreEqual(0f, Gates().AngleOf(MergerGate.First));
            Assert.AreEqual(0f, Gates().AngleOf(MergerGate.Second));
        }

        private static void AssertPorts(Transform piece, Side output)
        {
            foreach (var port in new[]
                     {
                         new { Name = "PORT_West_Input", Side = BeltCell.FirstInput(output) },
                         new { Name = "PORT_East_Input", Side = BeltCell.SecondInput(output) },
                         new { Name = "PORT_South_Output", Side = output }
                     })
            {
                Vector2 way = ParcelPath.Direction(port.Side) * 0.5f;
                Vector3 at = Named(piece, port.Name).position;
                Assert.AreEqual(M.X + way.x, at.x, 0.002f, port.Name);
                Assert.AreEqual(M.Y + way.y, at.z, 0.002f, port.Name);
                Assert.AreEqual(0f, at.y, 0.002f, "level with the other decks");
            }
        }

        // ---------- Chevrons ----------

        [Test]
        public void TheChevrons_RunOnFromBothFeeds_AndIntoTheOutput()
        {
            Build(MergerBenchCase.Simultaneous);
            Renderer deck = Gates().BeltDeck;
            foreach (var join in new[]
                     {
                         new { Next = WestFeed, At = new Vector2(M.X - 0.5f, M.Y), Way = new Vector2(1f, 0f), Name = "West" },
                         new { Next = EastFeed, At = new Vector2(M.X + 0.5f, M.Y), Way = new Vector2(-1f, 0f), Name = "East" },
                         new { Next = Out, At = new Vector2(M.X, M.Y - 0.5f), Way = new Vector2(0f, -1f), Name = "output" }
                     })
            {
                bool leaving = join.Name == "output";
                Vector2 onMerger = join.At + (leaving ? -join.Way : join.Way) * 0.003f;
                Vector2 onNext = join.At + (leaving ? join.Way : -join.Way) * 0.003f;
                Renderer other = Belt(join.Next).GetComponentsInChildren<Renderer>()
                    .Single(r => r.name == "CF_BeltTop" || r.name == "CF_CornerBeltTop");
                float here = Level04SceneTests.UvAt(deck, onMerger).x, there = Level04SceneTests.UvAt(other, onNext).x;
                float step = (leaving ? 1f : -1f) * 0.006f;
                Assert.Less(Level04SceneTests.PhaseGap(here + step, there), 0.002f, join.Name);
                float further = Level04SceneTests.UvAt(deck, onMerger + join.Way * 0.1f * (leaving ? -1f : 1f)).x;
                Assert.Greater((further - here) * (leaving ? -1f : 1f), 0.08f, "U grows the way the parcel goes: " + join.Name);
            }
        }

        [Test]
        public void AnInputNothingCanFeed_IsPlainBelt()
        {
            Build(MergerBenchCase.EastDisconnected);
            Material[] planned = Gates().BeltDeck.sharedMaterials;
            Assert.AreEqual("MAT_CF_Belt_Scroll", planned[MergerVisual.FirstSlot].name);
            Assert.AreEqual("MAT_CF_Belt_Scroll", planned[MergerVisual.SecondSlot].name, "a free cell: it still could be fed");
            _run.StartRun();
            Material[] running = Gates().BeltDeck.sharedMaterials;
            Assert.AreEqual("MAT_CF_Belt_Plain", running[MergerVisual.SecondSlot].name, "nothing feeds it in this run");
            Assert.AreEqual("MAT_CF_Belt_Scroll", running[MergerVisual.FirstSlot].name);
            _run.StopToPlan();
            Assert.AreEqual("MAT_CF_Belt_Scroll", Gates().BeltDeck.sharedMaterials[MergerVisual.SecondSlot].name);
        }

        // ---------- Runs with the real parcels ----------

        private class Trace
        {
            public readonly List<string> Order = new List<string>(); // as they come onto the merger
            public float Closest = float.PositiveInfinity;          // between the two parcels' boxes
            public bool Waited;
        }

        private bool Shown(string id) { return _art[id].GetComponentsInChildren<Renderer>().Any(r => r.enabled); }

        private bool Past(string id, Vector3 at)
        {
            // inside the span of a gate: the bar stands 0.343 to 0.387 from the merger's centre
            float x = Mathf.Abs(at.x - M.X);
            return Mathf.Abs(at.z - M.Y) < 0.4f && x < 0.387f + 0.251f && x > 0.343f - 0.251f;
        }

        // Plays to the result and checks every drawn frame: no jump, no snap round, parcels never inside each other or the
        // merger's parts, gates never both off closed, and no parcel in a gate's way unless that gate is wholly open.
        private Trace Finish()
        {
            var trace = new Trace();
            var at = _level.ParcelIds.ToDictionary(id => id, id => _art[id].position);
            var facing = _level.ParcelIds.ToDictionary(id => id, id => _art[id].rotation);
            Bounds box = LocalArt(_art[_level.ParcelIds[0]]);
            Bounds tight = box;
            tight.Expand(-0.006f);
            var obstacles = new Solid();
            var fixedParts = new List<Vector3>();
            foreach (GameObject root in _scene.GetRootGameObjects().Where(r => r.activeSelf && r.transform != _board))
                if (root.name.Contains("Receiver") || root.name.Contains("SOURCE")) Level04SceneTests.AddTriangles(root.transform, fixedParts);
            MergerVisual merger = Gates();
            foreach (Transform part in new[] { merger.StaticBase, merger.FirstActuator.transform, merger.SecondActuator.transform })
                Triangles(part, fixedParts);
            for (int t = 0; t < fixedParts.Count; t += 3) obstacles.Add(fixedParts[t], fixedParts[t + 1], fixedParts[t + 2]);
            Transform[] bars = { merger.FirstGate, merger.SecondGate };
            Vector3[][] barShapes = { LocalTriangles(bars[0]), LocalTriangles(bars[1]) };
            var art0 = _level.ParcelIds.ToDictionary(id => id, id => _art[id].GetComponentsInChildren<Renderer>());

            for (int i = 0; i < 3000 && !_run.ResultVisible; i++)
            {
                _run.Advance(Frame);
                MergerVisual m = Gates();
                Assert.IsTrue(m.IsClosed(MergerGate.First) || m.IsClosed(MergerGate.Second), "one gate at a time");
                var gates = new Solid();
                for (int g = 0; g < 2; g++)
                {
                    Vector3[] w = barShapes[g].Select(v => bars[g].TransformPoint(v)).ToArray();
                    for (int t = 0; t < w.Length; t += 3) gates.Add(w[t], w[t + 1], w[t + 2]);
                }
                int onMerger = 0;
                foreach (string id in _level.ParcelIds)
                {
                    Transform art = _art[id];
                    Vector3 p = art.position;
                    Assert.Less(Vector3.Distance(at[id], p), 0.05f, id + " jumps at " + p.ToString("F3"));
                    Assert.Less(Quaternion.Angle(facing[id], art.rotation), 12f, id + " snaps round at " + p.ToString("F3"));
                    bool moved = Vector3.Distance(at[id], p) > 1e-5f;
                    at[id] = p;
                    facing[id] = art.rotation;
                    if (!Shown(id) || _run.ParcelLost && _run.IsLost(_parcel[id])) continue;
                    Assert.AreEqual(0f, p.y, 0.001f, id + " on the deck");
                    if (Mathf.Abs(p.x - M.X) < 0.49f && Mathf.Abs(p.z - M.Y) < 0.49f)
                    {
                        onMerger++;
                        if (!trace.Order.Contains(id)) trace.Order.Add(id);
                    }
                    if (moved && Past(id, p) && Mathf.Abs(p.x - M.X) > 0.15f && _run.Session.State != RunState.Failed)
                    {
                        MergerGate way = p.x < M.X ? MergerGate.First : MergerGate.Second;
                        Assert.IsTrue(m.IsOpen(way), id + " passes a gate that is not open, at " + p.ToString("F3") + " " + m.AngleOf(way));
                    }
                    if ((Vector2.Distance(new Vector2(p.x, p.z), new Vector2(WestFeed.X, WestFeed.Y)) < 0.002f ||
                         Vector2.Distance(new Vector2(p.x, p.z), new Vector2(EastFeed.X, EastFeed.Y)) < 0.002f) && !moved)
                        trace.Waited = true;
                    if (!moved && i % 20 != 0) continue; // a parcel that stands is looked at now and then, for the gates
                    Matrix4x4 toParcel = art.worldToLocalMatrix;
                    Renderer[] drawn = art0[id];
                    Bounds now = drawn[0].bounds;
                    foreach (Renderer r in drawn) now.Encapsulate(r.bounds);
                    Vector3? hit = gates.Cut(now, tight, toParcel);
                    Assert.IsNull(hit, id + " cuts a gate with the parcel at " + p.ToString("F3"));
                    hit = obstacles.Cut(now, tight, toParcel);
                    Assert.IsNull(hit, id + " cuts geometry near " + (hit.HasValue ? hit.Value.ToString("F3") : "") +
                                       " with the parcel at " + p.ToString("F3"));
                }
                Assert.LessOrEqual(onMerger, 1, "one parcel on the merger");
                string[] seen = _level.ParcelIds.Where(Shown).ToArray();
                if (seen.Length == 2) trace.Closest = Mathf.Min(trace.Closest, Separation(_art[seen[0]], _art[seen[1]], box));
            }
            Assert.IsTrue(_run.ResultVisible);
            return trace;
        }

        // Widest gap between two upright boxes along any of their own axes; negative where they overlap.
        private static float Separation(Transform a, Transform b, Bounds local)
        {
            Vector2[] one = Footprint(a, local), two = Footprint(b, local);
            float best = float.NegativeInfinity;
            foreach (Transform t in new[] { a, b })
                foreach (Vector3 axis3 in new[] { t.right, t.forward })
                {
                    Vector2 axis = new Vector2(axis3.x, axis3.z).normalized;
                    float lowA = one.Min(p => Vector2.Dot(p, axis)), highA = one.Max(p => Vector2.Dot(p, axis));
                    float lowB = two.Min(p => Vector2.Dot(p, axis)), highB = two.Max(p => Vector2.Dot(p, axis));
                    best = Mathf.Max(best, Mathf.Max(lowB - highA, lowA - highB));
                }
            return best;
        }

        private static Vector2[] Footprint(Transform t, Bounds local)
        {
            var corners = new Vector2[4];
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = t.TransformPoint(new Vector3(i < 2 ? local.min.x : local.max.x, local.center.y,
                    i % 2 == 0 ? local.min.z : local.max.z));
                corners[i] = new Vector2(p.x, p.z);
            }
            return corners;
        }

        private static Bounds LocalArt(Transform art)
        {
            var bounds = new Bounds();
            bool first = true;
            foreach (MeshFilter filter in art.GetComponentsInChildren<MeshFilter>())
                foreach (Vector3 v in filter.sharedMesh.vertices)
                {
                    Vector3 p = art.InverseTransformPoint(filter.transform.TransformPoint(v));
                    if (first) bounds = new Bounds(p, Vector3.zero); else bounds.Encapsulate(p);
                    first = false;
                }
            return bounds;
        }

        [TestCase(MergerBenchCase.WestOnly, WestId, null, false)]
        [TestCase(MergerBenchCase.EastOnly, EastId, null, false)]
        [TestCase(MergerBenchCase.WestFirst, WestId, EastId, false)]
        [TestCase(MergerBenchCase.EastFirst, EastId, WestId, false)]
        [TestCase(MergerBenchCase.Simultaneous, WestId, EastId, true)]
        [TestCase(MergerBenchCase.WaitsForOutput, WestId, EastId, true)]
        public void TheParcels_PassTheirGatesOneAtATime_AndAreAllDelivered(MergerBenchCase which, string first,
            string second, bool waits)
        {
            Build(which);
            _run.StartRun();
            Trace trace = Finish();
            Assert.AreEqual(RunState.Won, _run.Session.State, _run.Session.LastResult.ToString());
            CollectionAssert.AreEqual(second == null ? new[] { first } : new[] { first, second }, trace.Order.ToArray());
            if (waits) Assert.IsTrue(trace.Waited, "the second one stood on its feed");
            if (second != null)
            {
                Assert.Greater(trace.Closest, 0.05f, "never touching");
                Assert.IsTrue(_run.IsCollected(first), "the receiver took the first one in");
                Assert.IsFalse(Shown(first));
            }
            string last = second ?? first;
            Assert.IsTrue(Shown(last));
            Near(new Vector3(2.945f, 0f, 0f), _art[last].position, 0.002f, "at rest in the receiver");
            Assert.IsTrue(_lamps.ReceiverActive);
            for (int i = 0; i < 100; i++) _run.Advance(Frame);
            Assert.AreEqual(0f, Gates().AngleOf(MergerGate.First), "both closed again");
            Assert.AreEqual(0f, Gates().AngleOf(MergerGate.Second));
            TestContext.WriteLine(which + ": closest the two parcels came " + (trace.Closest * 1000f).ToString("F0") + " mm");
        }

        [TestCase(MergerBenchCase.OutputDeadEnd, WestId)]
        [TestCase(MergerBenchCase.EastDisconnected, EastId)]
        [TestCase(MergerBenchCase.NoOutput, WestId)]
        public void AParcelWithNowhereToGo_FallsAsItDoesElsewhere(MergerBenchCase which, string lost)
        {
            Build(which);
            _run.StartRun();
            Finish();
            Assert.AreEqual(RunState.Failed, _run.Session.State);
            Assert.AreEqual(lost, _run.Session.LastResult.ParcelId);
            Assert.IsTrue(_run.ParcelLost);
            Assert.IsTrue(_run.IsLost(_parcel[lost]));
            Assert.Less(BoundsOf(_art[lost]).min.y, -0.03f, "it has dropped to the floor");
            foreach (string id in _level.ParcelIds)
                if (id != lost) Assert.IsFalse(_run.IsLost(_parcel[id]));
            _run.StopToPlan();
            foreach (string id in _level.ParcelIds)
            {
                Assert.IsTrue(Shown(id));
                Assert.AreEqual(0f, _art[id].position.y, 0.001f);
            }
        }

        [Test]
        public void Pause_FreezesGatesAndParcels_AndResumeCarriesOn()
        {
            Build(MergerBenchCase.Simultaneous);
            _run.StartRun();
            // on to the middle of the swap from the West gate to the East one
            for (int i = 0; i < 2000 && !(Gates().Target == MergerGate.Second && !Gates().IsOpen(MergerGate.Second) &&
                                          !Gates().IsClosed(MergerGate.First)); i++) _run.Advance(Frame);
            Assert.IsTrue(Gates().IsMoving);
            _run.TogglePause();
            float a = Gates().AngleOf(MergerGate.First), b = Gates().AngleOf(MergerGate.Second);
            Assert.Less(a, -1f, "caught part way");
            Vector3[] at = _level.ParcelIds.Select(id => _art[id].position).ToArray();
            for (int i = 0; i < 300; i++) _run.Advance(Frame);
            Assert.AreEqual(a, Gates().AngleOf(MergerGate.First));
            Assert.AreEqual(b, Gates().AngleOf(MergerGate.Second));
            CollectionAssert.AreEqual(at, _level.ParcelIds.Select(id => _art[id].position).ToArray());
            _run.TogglePause();
            _run.Advance(Frame);
            Assert.AreNotEqual(a, Gates().AngleOf(MergerGate.First));
            Finish();
            Assert.AreEqual(RunState.Won, _run.Session.State);
        }

        [Test]
        public void Stop_ClosesBothGates_PutsBothParcelsBack_AndRunAgainRepeats()
        {
            Build(MergerBenchCase.Simultaneous);
            Vector3[] start = _level.ParcelIds.Select(id => _art[id].position).ToArray();
            _run.StartRun();
            for (int i = 0; i < 2000 && !Gates().IsOpen(MergerGate.Second); i++) _run.Advance(Frame);
            _run.StopToPlan();
            Assert.AreEqual(PlayMode.Plan, _run.Mode);
            Assert.AreEqual(MergerGate.None, Gates().Target);
            Assert.AreEqual(0f, Gates().AngleOf(MergerGate.First));
            Assert.AreEqual(0f, Gates().AngleOf(MergerGate.Second));
            for (int i = 0; i < 2; i++) Near(start[i], _art[_level.ParcelIds[i]].position, 0.001f, "back in its mouth");
            Assert.AreEqual(2, _session.Plan.PlacedCount);

            for (int attempt = 0; attempt < 2; attempt++)
            {
                if (attempt == 0) _run.StartRun(); else _run.RunAgain();
                Assert.AreEqual(0f, Gates().AngleOf(MergerGate.First));
                Assert.IsTrue(_level.ParcelIds.All(Shown), "both drawn again");
                Trace trace = Finish();
                CollectionAssert.AreEqual(new[] { WestId, EastId }, trace.Order.ToArray(), "the same order every run");
            }
            _run.StopToPlan();
            Assert.IsTrue(_level.ParcelIds.All(Shown));
        }

        [Test]
        public void EachSourcesLamp_FollowsItsOwnParcel()
        {
            Build(MergerBenchCase.Simultaneous);
            MergerTestBench bench = _board.GetComponent<MergerTestBench>();
            foreach (Transform machine in new[] { bench.West.Machine, bench.East.Machine })
            {
                Renderer bulb = Named(machine, "CF_Source_StatusBeacon_Bulb").GetComponent<Renderer>();
                Assert.IsTrue(bulb.HasPropertyBlock(), machine.name);
            }
        }

        // ---------- The conveyor palette ----------

        private static readonly string[] Six =
            { "StraightButton", "CornerButton", "JunctionButton", "CrossButton", "DiverterButton", "MergerButton" };

        [TestCase(1920, 1080)]
        [TestCase(2400, 1080)]
        [TestCase(2048, 1536)]
        [TestCase(1080, 1920)]
        public void Hud_OffersAllSixConveyors_WithoutOverlap(int width, int height)
        {
            Open(MergerBenchCase.Simultaneous);
            PlanHud hud = PlanHud.Create(_session, _run, _level.Title, _level.Subtitle, true);
            _made.Add(hud.gameObject);
            _session.SelectTool(PlanTool.Merger);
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
            // landscape is the target; the portrait fallback only has to hold together
            float minimum = width > height ? PlanInputController.TouchPixels(0f, width, height) - 0.5f : 60f;
            Level04SceneTests.AssertFits(safe, "Tray/PlanRow/", scale, minimum,
                Six.Concat(new[] { "RotateButton", "UndoButton", "ResetButton", "RunButton" }).ToArray());
            var names = new[] { "STRAIGHT", "CORNER", "T-SPLIT", "CROSS", "DIVERTER", "MERGER" };
            var counts = new[] { 2, 2, 1, 1, 1, 1 };
            var kinds = new[] { PlanTool.Straight, PlanTool.Corner, PlanTool.TJunction, PlanTool.CrossJunction, PlanTool.Diverter, PlanTool.Merger };
            for (int i = 0; i < 6; i++)
            {
                Transform button = safe.Find("Tray/PlanRow/" + Six[i]);
                HudAssert.Tile(hud, kinds[i], Six[i], names[i], counts[i]);
                Assert.AreEqual(i == 5, HudAssert.Selected(hud, Six[i]), Six[i] + " selected");
                Assert.IsTrue(button.GetComponent<Button>().interactable);
            }
            HudAssert.Leaves(hud, PlanTool.Merger, Side.South);
            safe.Find("Tray/PlanRow/RotateButton").GetComponent<Button>().onClick.Invoke();
            HudAssert.Leaves(hud, PlanTool.Merger, Side.West);

            PlanTool[] tools =
                { PlanTool.Straight, PlanTool.Corner, PlanTool.TJunction, PlanTool.CrossJunction, PlanTool.Diverter, PlanTool.Merger };
            for (int i = 0; i < 6; i++)
            {
                _session.ClearSelection();
                if (_session.SelectedTool == tools[i]) _session.ToggleTool(tools[i]);
                safe.Find("Tray/PlanRow/" + Six[i]).GetComponent<Button>().onClick.Invoke();
                Assert.AreEqual(tools[i], _session.SelectedTool, Six[i]);
            }
        }

        [Test]
        public void EveryOneOfTheSix_CanBePlacedReselectedAndTakenBack()
        {
            Open(MergerBenchCase.Simultaneous);
            var cells = new[] { WestFeed, new GridPos(1, 1), M, new GridPos(3, 1), new GridPos(1, 3), new GridPos(3, 3) };
            var tools = new[] { PlanTool.Straight, PlanTool.Corner, PlanTool.Merger, PlanTool.TJunction, PlanTool.CrossJunction, PlanTool.Diverter };
            for (int i = 0; i < tools.Length; i++)
            {
                _session.SelectTool(tools[i]);
                _view.SetPointedCell(cells[i]);
                Assert.IsNotNull(_view.PreviewCell, tools[i] + " ghost");
                bool placed = false;
                for (int turn = 0; turn < PlanSession.CornerOrientations && !placed; turn++)
                {
                    placed = _session.Tap(cells[i]) == TapOutcome.Placed;
                    if (!placed) _session.RotateTool();
                }
                Assert.IsTrue(placed, tools[i].ToString());
                Assert.IsNotNull(Belt(cells[i]));
            }
            Assert.AreEqual(6, _session.Plan.PlacedCount);
            _session.ClearSelection();
            Assert.AreEqual(TapOutcome.Selected, _session.Tap(cells[5]));
            Assert.AreEqual(PlanResult.Ok, _session.Undo());
            Assert.AreEqual(5, _session.Plan.PlacedCount);
            _session.Reset();
            Assert.AreEqual(0, _session.Plan.PlacedCount);
            Assert.AreEqual(2, _session.Plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(1, _session.Plan.GetRemaining(PieceKind.Merger));
        }
    }
}
