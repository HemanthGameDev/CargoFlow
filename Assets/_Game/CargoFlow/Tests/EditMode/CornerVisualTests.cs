using System.Collections.Generic;
using System.Text.RegularExpressions;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CargoFlow.Tests
{
    public class CornerBeltPlacementTests
    {
        [TestCase(Side.West, Side.North, 0f, false)]
        [TestCase(Side.North, Side.East, 90f, false)]
        [TestCase(Side.East, Side.South, 180f, false)]
        [TestCase(Side.South, Side.West, 270f, false)]
        [TestCase(Side.North, Side.West, 0f, true)]
        [TestCase(Side.East, Side.North, 90f, true)]
        [TestCase(Side.South, Side.East, 180f, true)]
        [TestCase(Side.West, Side.South, 270f, true)]
        public void EveryDirectedCorner_HasItsYawAndChevronDirection(Side entry, Side exit, float yaw, bool reversed)
        {
            float actualYaw;
            bool actualReversed;
            Assert.IsTrue(CornerBeltVisual.TryGetPlacement(entry, exit, out actualYaw, out actualReversed));
            Assert.AreEqual(yaw, actualYaw);
            Assert.AreEqual(reversed, actualReversed);
        }

        [TestCase(Side.North, Side.North)]
        [TestCase(Side.East, Side.East)]
        [TestCase(Side.South, Side.South)]
        [TestCase(Side.West, Side.West)]
        [TestCase(Side.North, Side.South)]
        [TestCase(Side.East, Side.West)]
        [TestCase(Side.South, Side.North)]
        [TestCase(Side.West, Side.East)]
        [TestCase((Side)4, Side.North)]
        [TestCase(Side.North, (Side)(-1))]
        public void NonCornerConnections_AreRejected(Side entry, Side exit)
        {
            float yaw;
            bool reversed;
            Assert.IsFalse(CornerBeltVisual.TryGetPlacement(entry, exit, out yaw, out reversed));
            Assert.AreEqual(0f, yaw);
            Assert.IsFalse(reversed);
        }
    }

    /// <summary>Builds PlanBoardView in an isolated preview scene with the real conveyor prefabs.</summary>
    public class CornerBoardViewTests
    {
        private const string Prefabs = "Assets/_Game/CargoFlow/Prefabs/";
        private static readonly GridPos Cell = new GridPos(2, 2);

        private Scene _scene;

        [SetUp]
        public void SetUp() { _scene = EditorSceneManager.NewPreviewScene(); }

        [TearDown]
        public void TearDown() { EditorSceneManager.ClosePreviewScene(_scene); }

        private static GameObject Straight { get { return Load("PF_CF_StraightBelt"); } }
        private static GameObject Corner { get { return Load("PF_CF_Corner90"); } }

        private static GameObject Load(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + name + ".prefab");
            Assert.IsNotNull(prefab, name);
            return prefab;
        }

        private static PlanSession Session()
        {
            var cells = new List<GridPos>();
            for (int x = 0; x < 5; x++)
                for (int y = 0; y < 5; y++) cells.Add(new GridPos(x, y));
            return new PlanSession(new BuildPlan(new PlanSetup(5, 5, null, null, null, null, cells, 5, 5)));
        }

        private GameObject NewRoot(string name)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, _scene);
            return go;
        }

        private Transform Build(PlanSession session, GameObject straight, GameObject corner, bool withVisualSet = true)
        {
            GameObject root = NewRoot("Board");
            ConveyorVisualSet visuals = null;
            if (withVisualSet)
            {
                visuals = root.AddComponent<ConveyorVisualSet>();
                var serialized = new SerializedObject(visuals);
                serialized.FindProperty("straightBeltPrefab").objectReferenceValue = straight;
                serialized.FindProperty("cornerBeltPrefab").objectReferenceValue = corner;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            root.AddComponent<PlanBoardView>().Init(session, root.transform, null, null, null, visuals);
            return root.transform.Find("PlayerBelts");
        }

        private static Transform Find(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        private static Vector3 SideVector(Side side)
        {
            GridPos step = new GridPos(0, 0).Step(side);
            return new Vector3(step.X, 0f, step.Y);
        }

        private static void AssertNear(Vector3 expected, Vector3 actual, string message)
        {
            Assert.Less(Vector3.Distance(expected, actual), 0.001f, message + ": expected " + expected.ToString("F4") + ", was " + actual.ToString("F4"));
        }

        private static Vector4 TilingOverride(Renderer deck)
        {
            var block = new MaterialPropertyBlock();
            deck.GetPropertyBlock(block);
            return block.GetVector("_BaseMap_ST");
        }

        // Mean U, as the shader sees it, of the flat deck vertices lying on one cell edge.
        private static float ShownU(Renderer deck, Vector3 cellCentre, Side side)
        {
            Mesh mesh = deck.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] vertices = mesh.vertices;
            Vector2[] uv = mesh.uv;
            Vector4 st = deck.HasPropertyBlock() ? TilingOverride(deck) : new Vector4(1f, 1f, 0f, 0f);
            float sum = 0f;
            int count = 0;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 world = deck.transform.TransformPoint(vertices[i]);
                if (world.y < -0.0005f || Vector3.Dot(world - cellCentre, SideVector(side)) < 0.4995f) continue;
                if (uv[i].x < 0.05f) continue; // single-texel fill vertices, not part of the chevron surface
                sum += uv[i].x * st.x + st.z;
                count++;
            }
            Assert.Greater(count, 0, "no deck vertices on the " + side + " edge");
            return sum / count;
        }

        [TestCase(Side.West, Side.North)]
        [TestCase(Side.North, Side.East)]
        [TestCase(Side.East, Side.South)]
        [TestCase(Side.South, Side.West)]
        [TestCase(Side.North, Side.West)]
        [TestCase(Side.East, Side.North)]
        [TestCase(Side.South, Side.East)]
        [TestCase(Side.West, Side.South)]
        public void CornerPrefab_LinesUpWithThePlansSides(Side entry, Side exit)
        {
            PlanSession session = Session();
            Assert.AreEqual(PlanResult.Ok, session.Plan.TryPlace(Cell, PieceKind.Corner, entry, exit));
            Transform tile = Build(session, Straight, Corner).Find("Belt_2_2/PF_CF_Corner90");
            Assert.IsNotNull(tile);

            float yaw;
            bool reversed;
            CornerBeltVisual.TryGetPlacement(entry, exit, out yaw, out reversed);

            var centre = new Vector3(Cell.X, 0f, Cell.Y);
            // The port names are the model's. The wrapper makes "PORT_Entry_West" West at zero yaw.
            Vector3 authoredEntry = Find(tile, "PORT_Entry_West").position;
            Vector3 authoredExit = Find(tile, "PORT_Exit_North").position;
            AssertNear(centre + SideVector(reversed ? exit : entry) * 0.5f, authoredEntry, "PORT_Entry_West");
            AssertNear(centre + SideVector(reversed ? entry : exit) * 0.5f, authoredExit, "PORT_Exit_North");

            var deck = Find(tile, "CF_CornerBeltTop").GetComponent<Renderer>();
            Assert.AreEqual(0f, deck.bounds.max.y, 0.0005f, "deck height");
            Assert.AreEqual("MAT_CF_Belt_Scroll", deck.sharedMaterial.name);
            Assert.IsTrue(deck.HasPropertyBlock()); // every corner is phase-shifted; the mirror is the sign of U's tiling
            Assert.AreEqual(reversed ? -1f : 1f, TilingOverride(deck).x);
            // The shader scrolls the pattern towards increasing U, so U must rise from the entry edge to the exit edge.
            Assert.Greater(ShownU(deck, centre, exit) - ShownU(deck, centre, entry), 0.5f);

            Bounds bounds = deck.bounds;
            foreach (Renderer renderer in tile.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(renderer.bounds);
            Assert.LessOrEqual(bounds.size.x, 1.001f);
            Assert.LessOrEqual(bounds.size.z, 1.001f);
            AssertNear(new Vector3(Cell.X, 0f, Cell.Y), new Vector3(bounds.center.x, 0f, bounds.center.z), "footprint centre");
            Assert.AreEqual(-0.146f, bounds.min.y, 0.001f, "feet");
        }

        [Test]
        public void CornerWrapper_HasAnUnrotatedRootAndNoNegativeScale()
        {
            Transform root = Corner.transform;
            Assert.AreEqual(Quaternion.identity, root.rotation);
            Assert.AreEqual(Vector3.zero, root.position);
            Transform model = root.Find("CornerModel");
            Assert.IsNotNull(model);
            Assert.AreEqual("Assets/_Game/CargoFlow/Art/ConveyorCorner-90/CF_ConveyorCorner_90_v001.fbx",
                AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromOriginalSource(model.gameObject)));
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                Assert.Greater(t.localScale.x, 0f, t.name);
                Assert.Greater(t.localScale.y, 0f, t.name);
                Assert.Greater(t.localScale.z, 0f, t.name);
            }
        }

        [Test]
        public void WithoutACornerPrefab_CornersStayProcedural_AndStraightsUseTheirPrefab()
        {
            PlanSession session = Session();
            session.Plan.TryPlace(new GridPos(1, 2), PieceKind.Straight, Side.West, Side.East);
            session.Plan.TryPlace(Cell, PieceKind.Corner, Side.West, Side.North);
            Transform belts = Build(session, Straight, null);
            Assert.IsNotNull(belts.Find("Belt_2_2/Centre"));
            Assert.IsNull(belts.Find("Belt_2_2/PF_CF_Corner90"));
            Assert.IsNotNull(belts.Find("Belt_1_2/PF_CF_StraightBelt"));
        }

        [Test]
        public void WithoutAVisualSet_EveryPieceStaysProcedural()
        {
            PlanSession session = Session();
            session.Plan.TryPlace(new GridPos(1, 2), PieceKind.Straight, Side.West, Side.East);
            session.Plan.TryPlace(Cell, PieceKind.Corner, Side.West, Side.North);
            Transform belts = Build(session, null, null, false);
            Assert.IsNotNull(belts.Find("Belt_1_2/Centre"));
            Assert.IsNotNull(belts.Find("Belt_2_2/Centre"));
        }

        [Test]
        public void ACornerPrefabWithoutItsDeck_IsReportedOnce_AndCornersStayProcedural()
        {
            LogAssert.Expect(LogType.Warning, new Regex("no renderer named CF_CornerBeltTop"));
            PlanSession session = Session();
            session.Plan.TryPlace(Cell, PieceKind.Corner, Side.West, Side.North);
            session.Plan.TryPlace(new GridPos(3, 3), PieceKind.Corner, Side.West, Side.South);
            Transform belts = Build(session, Straight, NewRoot("NotACorner"));
            Assert.IsNotNull(belts.Find("Belt_2_2/Centre"));
            Assert.IsNotNull(belts.Find("Belt_3_3/Centre"));
        }

        [TestCase(Side.West, Side.East, 0f)]
        [TestCase(Side.North, Side.South, 90f)]
        [TestCase(Side.East, Side.West, 180f)]
        [TestCase(Side.South, Side.North, 270f)]
        public void StraightRendering_IsUnchanged(Side entry, Side exit, float yaw)
        {
            PlanSession session = Session();
            session.Plan.TryPlace(Cell, PieceKind.Straight, entry, exit);
            Transform tile = Build(session, Straight, Corner).Find("Belt_2_2/PF_CF_StraightBelt");
            Assert.IsNotNull(tile);
            Assert.Less(Quaternion.Angle(Quaternion.Euler(0f, yaw, 0f), tile.rotation), 0.1f);
            AssertNear(new Vector3(Cell.X, -0.146f, Cell.Y), tile.position, "root");
            var deck = Find(tile, "CF_BeltTop").GetComponent<Renderer>();
            Assert.AreEqual(0f, deck.bounds.max.y, 0.0005f);
            Assert.IsFalse(deck.HasPropertyBlock());
        }

        [Test]
        public void DrawingAndRebuilding_LeaveTheCornerDataUnchanged()
        {
            PlanSession session = Session();
            session.Plan.TryPlace(new GridPos(1, 1), PieceKind.Corner, Side.West, Side.South);
            session.Plan.TryPlace(Cell, PieceKind.Corner, Side.East, Side.South);
            Transform belts = Build(session, Straight, Corner);

            Assert.AreEqual(PlanResult.Ok, session.Undo()); // rebuilds the view
            Assert.AreEqual(1, belts.childCount);
            PlacedPiece piece = session.Plan.GetPiece(new GridPos(1, 1));
            Assert.AreEqual(PieceKind.Corner, piece.Kind);
            Assert.AreEqual(Side.West, piece.Entry);
            Assert.AreEqual(Side.South, piece.Exit);
            BeltCell cell = session.Plan.ToLayout().GetBelt(new GridPos(1, 1));
            Assert.AreEqual(Side.West, cell.Entry);
            Assert.AreEqual(Side.South, cell.Exit);

            session.Reset();
            Assert.AreEqual(0, belts.childCount);
        }

        [Test]
        public void ReversingChevrons_DoesNotEditTheSharedMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/CargoFlow/Materials/MAT_CF_Belt_Scroll.mat");
            Vector2 scale = material.GetTextureScale("_BaseMap");
            Vector2 offset = material.GetTextureOffset("_BaseMap");
            PlanSession session = Session();
            session.Plan.TryPlace(Cell, PieceKind.Corner, Side.West, Side.South);
            Transform belts = Build(session, Straight, Corner);
            var deck = Find(belts, "CF_CornerBeltTop").GetComponent<Renderer>();
            Assert.AreSame(material, deck.sharedMaterial);
            float shift = BeltPhase.Shift(0.0, PieceKind.Corner);
            Assert.AreEqual(new Vector4(-1f, 1f, 1f + shift, 0f), TilingOverride(deck));
            Assert.AreEqual(scale, material.GetTextureScale("_BaseMap"));
            Assert.AreEqual(offset, material.GetTextureOffset("_BaseMap"));
        }
    }
}
