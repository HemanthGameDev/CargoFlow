using System;
using System.Collections.Generic;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CargoFlow.Tests
{
    /// <summary>
    /// Chevron continuity, checked on the imported deck meshes as PlanBoardView places and shifts them: at every point of
    /// a run, the U the shader sees must equal the distance travelled along the run, up to whole chevron periods.
    /// </summary>
    public class BeltPhaseTests
    {
        private struct Step
        {
            public GridPos Cell;
            public Side Entry, Exit;
            public PieceKind Kind { get { return Exit == Entry.Opposite() ? PieceKind.Straight : PieceKind.Corner; } }
        }

        private Scene _scene;

        [SetUp]
        public void SetUp() { _scene = EditorSceneManager.NewPreviewScene(); }

        [TearDown]
        public void TearDown() { EditorSceneManager.ClosePreviewScene(_scene); }

        private static Step S(int x, int y, Side entry, Side exit)
        {
            return new Step { Cell = new GridPos(x, y), Entry = entry, Exit = exit };
        }

        private static Step[] Route(string name)
        {
            const Side N = Side.North, E = Side.East, So = Side.South, W = Side.West;
            switch (name)
            {
                case "straight-corner-straight": return new[] { S(0, 2, W, E), S(1, 2, W, N), S(1, 3, So, N) };
                case "corner-corner": return new[] { S(0, 2, W, E), S(1, 2, W, N), S(1, 3, So, E), S(2, 3, W, E) };
                case "four corners": return new[] { S(0, 1, W, N), S(0, 2, So, E), S(1, 2, W, N), S(1, 3, So, E), S(2, 3, W, E) };
                case "mixed": return new[] { S(0, 2, W, E), S(1, 2, W, N), S(1, 3, So, E), S(2, 3, W, E), S(3, 3, W, So), S(3, 2, N, E), S(4, 2, W, E) };
                default: return new[] { S(4, 1, E, N), S(4, 2, So, W), S(3, 2, E, N), S(3, 3, So, W), S(2, 3, E, So), S(2, 2, N, W), S(1, 2, E, W) };
            }
        }

        private static PlanSession Session()
        {
            var cells = new List<GridPos>();
            for (int x = 0; x < 5; x++)
                for (int y = 0; y < 5; y++) cells.Add(new GridPos(x, y));
            return new PlanSession(new BuildPlan(new PlanSetup(5, 5, null, null, null, null, cells, 25, 25)));
        }

        private Transform Build(PlanSession session)
        {
            var root = new GameObject("Board");
            SceneManager.MoveGameObjectToScene(root, _scene);
            var visuals = root.AddComponent<ConveyorVisualSet>();
            var serialized = new SerializedObject(visuals);
            serialized.FindProperty("straightBeltPrefab").objectReferenceValue = Prefab("PF_CF_StraightBelt");
            serialized.FindProperty("cornerBeltPrefab").objectReferenceValue = Prefab("PF_CF_Corner90");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            root.AddComponent<PlanBoardView>().Init(session, root.transform, null, null, null, visuals);
            return root.transform.Find("PlayerBelts");
        }

        private static GameObject Prefab(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/CargoFlow/Prefabs/" + name + ".prefab");
            Assert.IsNotNull(prefab, name);
            return prefab;
        }

        private static void Place(PlanSession session, Step step)
        {
            Assert.AreEqual(PlanResult.Ok, session.Plan.TryPlace(step.Cell, step.Kind, step.Entry, step.Exit));
        }

        private static Renderer Deck(Transform belts, GridPos cell)
        {
            Transform belt = belts.Find("Belt_" + cell.X + "_" + cell.Y);
            Assert.IsNotNull(belt, cell.ToString());
            foreach (Renderer r in belt.GetComponentsInChildren<Renderer>())
                if (r.name == "CF_BeltTop" || r.name == "CF_CornerBeltTop") return r;
            Assert.Fail("no deck at " + cell);
            return null;
        }

        private static Vector3 Dir(Side side)
        {
            GridPos step = new GridPos(0, 0).Step(side);
            return new Vector3(step.X, 0f, step.Y);
        }

        // Distance from the step's entry edge, along its centre line, of the cross-section holding a world point.
        private static float Along(Step step, Vector3 point)
        {
            Vector3 local = point - new Vector3(step.Cell.X, 0f, step.Cell.Y);
            local.y = 0f;
            if (step.Kind == PieceKind.Straight) return Vector3.Dot(local, Dir(step.Exit)) + 0.5f;
            Vector3 fromPivot = local - (Dir(step.Entry) + Dir(step.Exit)) * 0.5f;
            return Vector3.Angle(-Dir(step.Exit), fromPivot) * Mathf.Deg2Rad * 0.5f;
        }

        private static float ShownU(Renderer deck, Vector2 uv)
        {
            if (!deck.HasPropertyBlock()) return uv.x;
            var block = new MaterialPropertyBlock();
            deck.GetPropertyBlock(block);
            Vector4 st = block.GetVector("_BaseMap_ST");
            return uv.x * st.x + st.z;
        }

        private static float PhaseError(float shownU, double distance)
        {
            return Mathf.Abs(Mathf.Repeat((float)(shownU - distance) + (float)BeltPhase.Period / 2f, (float)BeltPhase.Period) -
                             (float)BeltPhase.Period / 2f);
        }

        // Every up-facing deck vertex of every step must sit on one continuous pattern. Returns the vertices checked.
        private static int AssertContinuous(Transform belts, Step[] route)
        {
            double distance = 0.0;
            int checkedVertices = 0;
            foreach (Step step in route)
            {
                Renderer deck = Deck(belts, step.Cell);
                Mesh mesh = deck.GetComponent<MeshFilter>().sharedMesh;
                Vector3[] vertices = mesh.vertices, normals = mesh.normals;
                Vector2[] uv = mesh.uv;
                float worst = 0f;
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 world = deck.transform.TransformPoint(vertices[i]);
                    if (world.y < -0.0005f || deck.transform.TransformDirection(normals[i]).normalized.y < 0.9f) continue;
                    worst = Mathf.Max(worst, PhaseError(ShownU(deck, uv[i]), distance + Along(step, world)));
                    checkedVertices++;
                }
                Assert.Less(worst, 0.001f, step.Cell + " " + step.Entry + "->" + step.Exit + " is " + worst + " m out of step");
                distance += BeltPhase.Length(step.Kind);
            }
            return checkedVertices;
        }

        [TestCase("straight-corner-straight")]
        [TestCase("corner-corner")]
        [TestCase("four corners")]
        [TestCase("mixed")]
        [TestCase("reversed pairs")]
        public void ARun_CarriesOnePatternThroughEveryTile(string name)
        {
            Step[] route = Route(name);
            PlanSession session = Session();
            for (int i = route.Length - 1; i >= 0; i--) Place(session, route[i]); // built from the far end backwards
            Assert.Greater(AssertContinuous(Build(session), route), route.Length * 3);
        }

        [TestCase(Side.West, Side.North)]
        [TestCase(Side.North, Side.East)]
        [TestCase(Side.East, Side.South)]
        [TestCase(Side.South, Side.West)]
        [TestCase(Side.North, Side.West)]
        [TestCase(Side.East, Side.North)]
        [TestCase(Side.South, Side.East)]
        [TestCase(Side.West, Side.South)]
        public void EveryDirectedCorner_ContinuesFromAndIntoStraights(Side entry, Side exit)
        {
            var centre = new GridPos(2, 2);
            GridPos before = centre.Step(entry), after = centre.Step(exit);
            Step[] route =
            {
                S(before.X, before.Y, entry, entry.Opposite()),
                S(centre.X, centre.Y, entry, exit),
                S(after.X, after.Y, exit.Opposite(), exit)
            };
            PlanSession session = Session();
            foreach (Step step in route) Place(session, step);
            AssertContinuous(Build(session), route);
        }

        [Test]
        public void ThePatternFollowsTheRun_WhenPiecesAreAddedUpstream()
        {
            Step[] route = Route("mixed");
            PlanSession session = Session();
            Transform belts = Build(session);
            int[] order = { 3, 6, 1, 5, 0, 4, 2 };
            foreach (int i in order)
            {
                Place(session, route[i]);
                session.SelectTool(PlanTool.Straight); // any session change; the view rebuilds on the plan revision
            }
            PlanSession fresh = Session();
            foreach (Step step in route) Place(fresh, step);
            AssertContinuous(Build(fresh), route);
        }

        [Test]
        public void EntryDistances_AccumulateStraightAndArcLengths_PerConnectedRun()
        {
            PlanSession session = Session();
            foreach (Step step in Route("corner-corner")) Place(session, step);
            Place(session, S(4, 0, Side.West, Side.East));   // not connected
            Place(session, S(4, 3, Side.East, Side.West));   // adjacent, but travelling the other way
            Dictionary<GridPos, double> d = BeltPhase.EntryDistances(session.Plan);
            double corner = Math.PI / 4.0;
            Assert.AreEqual(0.0, d[new GridPos(0, 2)], 1e-9);
            Assert.AreEqual(1.0, d[new GridPos(1, 2)], 1e-9);
            Assert.AreEqual(1.0 + corner, d[new GridPos(1, 3)], 1e-9);
            Assert.AreEqual(1.0 + 2.0 * corner, d[new GridPos(2, 3)], 1e-9);
            Assert.AreEqual(0.0, d[new GridPos(4, 0)], 1e-9);
            Assert.AreEqual(0.0, d[new GridPos(4, 3)], 1e-9);
        }

        [Test]
        public void AClosedLoop_IsWalkedOnce_FromItsFirstCell()
        {
            PlanSession session = Session();
            Place(session, S(1, 1, Side.North, Side.East));
            Place(session, S(2, 1, Side.West, Side.North));
            Place(session, S(2, 2, Side.South, Side.West));
            Place(session, S(1, 2, Side.East, Side.South));
            Dictionary<GridPos, double> d = BeltPhase.EntryDistances(session.Plan);
            Assert.AreEqual(4, d.Count);
            Assert.AreEqual(0.0, d[new GridPos(1, 1)], 1e-9);
            Assert.AreEqual(3.0 * Math.PI / 4.0, d[new GridPos(1, 2)], 1e-9);
        }

        [Test]
        public void StraightRuns_NeedNoPropertyBlock_AndNeitherDoesAStraightBeforeACorner()
        {
            PlanSession session = Session();
            foreach (Step step in Route("straight-corner-straight")) Place(session, step);
            for (int x = 0; x < 5; x++) Place(session, S(x, 0, Side.West, Side.East));
            Transform belts = Build(session);
            for (int x = 0; x < 5; x++) Assert.IsFalse(Deck(belts, new GridPos(x, 0)).HasPropertyBlock(), "x=" + x);
            Assert.IsFalse(Deck(belts, new GridPos(0, 2)).HasPropertyBlock());
            Assert.IsTrue(Deck(belts, new GridPos(1, 2)).HasPropertyBlock());
            Assert.IsTrue(Deck(belts, new GridPos(1, 3)).HasPropertyBlock());
        }

        [Test]
        public void EveryDeckKeepsTheOneSharedMaterial_Unedited()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/CargoFlow/Materials/MAT_CF_Belt_Scroll.mat");
            Vector2 scale = material.GetTextureScale("_BaseMap"), offset = material.GetTextureOffset("_BaseMap");
            Step[] route = Route("mixed");
            PlanSession session = Session();
            foreach (Step step in route) Place(session, step);
            Transform belts = Build(session);
            foreach (Step step in route) Assert.AreSame(material, Deck(belts, step.Cell).sharedMaterial);
            Assert.AreEqual(scale, material.GetTextureScale("_BaseMap"));
            Assert.AreEqual(offset, material.GetTextureOffset("_BaseMap"));
        }
    }
}
