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

namespace CargoFlow.Tests
{
    /// <summary>The package tag on the real parcel art, on the saved merger test scene with its two parcels, and the
    /// four levels' parcels left as they were.</summary>
    public class PackageTagSceneTests
    {
        private const string MergerScene = "Assets/_Game/CargoFlow/Scenes/Dev/CargoFlowMergerTest.unity";
        private const string PrefabPath = "Assets/_Game/CargoFlow/Prefabs/PF_CF_Parcel.prefab";
        private const string LabelName = "CF_Parcel_Label_Top";
        private const string WestId = MergerTestBench.WestParcel, EastId = MergerTestBench.EastParcel;

        private Scene _scene;
        private Transform _board;
        private PlanSession _session;
        private RunController _run;

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid()) EditorSceneManager.ClosePreviewScene(_scene);
            _scene = default(Scene);
        }

        private void Open(string path)
        {
            Load(path);
            var chosen = _board.GetComponent<LevelSelection>();
            Start(chosen != null ? LevelDefinition.Of(chosen.Level) : Level01PlanFactory.Definition());
        }

        // The merger bench with two parcels, which are given these types; the receiver takes these, or anything.
        private void Merger(string west, string east, params string[] accepts)
        {
            Load(MergerScene);
            var bench = _board.GetComponent<MergerTestBench>();
            bench.Case = MergerBenchCase.Simultaneous;
            bench.SetPackages(west, east, accepts); // on the preview copy only; nothing is saved
            bench.Arrange();
            Start(bench.Definition());
        }

        private void Load(string path)
        {
            _scene = EditorSceneManager.OpenPreviewScene(path);
            _board = _scene.GetRootGameObjects().Single(r => r.activeSelf && r.name == "CargoFlowPrototype").transform;
        }

        private void Start(LevelDefinition level)
        {
            _session = new PlanSession(level.CreatePlan());
            var view = _board.gameObject.AddComponent<PlanBoardView>();
            view.Init(_session, _board, null, null, null, _board.GetComponent<ConveyorVisualSet>(),
                _board.GetComponent<BoardPresentationStyle>());
            var input = _board.gameObject.AddComponent<PlanInputController>();
            var driver = new GameObject("TestBeltDriver"); // no material: nothing is written into the shared one
            SceneManager.MoveGameObjectToScene(driver, _scene);
            _run = _board.gameObject.AddComponent<RunController>();
            _run.Init(_session, view, input, _board, null, level.ParcelIds, driver.AddComponent<CF_BeltScrollDriver>(), level);
            foreach (string id in level.ParcelIds)
            {
                var emergence = Parcel(id).GetComponent<SourceEmergence>();
                if (emergence != null) emergence.Init(_run);
            }
        }

        private void BuildMerger()
        {
            Assert.AreEqual(TapOutcome.Placed, CornerPlacementTests.Place(_session, PlanTool.Straight,
                MergerTestBench.WestFeedCell, Side.West, Side.East));
            Assert.AreEqual(TapOutcome.Placed, CornerPlacementTests.Place(_session, PlanTool.Merger,
                MergerTestBench.MergerCell, Side.North, Side.South));
        }

        private void RunToEnd()
        {
            for (int i = 0; i < 80 && !_run.ResultVisible; i++) _run.Advance(RunController.TickSeconds * 0.5f);
            Assert.IsTrue(_run.ResultVisible);
        }

        private Transform Parcel(string id) { return _board.Find("Level/Parcel_" + id); }

        private PackageTag Tag(string id) { return Parcel(id).GetComponentsInChildren<PackageTag>(true).SingleOrDefault(); }

        private static Color Painted(PackageTag tag, int slot)
        {
            var block = new MaterialPropertyBlock();
            tag.GetComponent<Renderer>().GetPropertyBlock(block, slot);
            return block.GetColor("_BaseColor");
        }

        private static Material LabelMaterial()
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponentsInChildren<Renderer>(true)
                .Single(r => r.name == LabelName).sharedMaterial;
        }

        private void AssertShows(string id, string type)
        {
            PackageType expected = PackageCatalogue.Standard.Find(type);
            PackageTag tag = Tag(id);
            Assert.IsNotNull(tag, id);
            Assert.AreEqual(type, tag.TypeId, id);
            Assert.AreEqual(expected.Letter, tag.Letter);
            Assert.AreEqual(expected.Glyph, tag.Glyph);
            Assert.AreEqual("CF_PackageTag_" + expected.Letter + "_" + expected.Glyph,
                tag.GetComponent<MeshFilter>().sharedMesh.name);
            Assert.Less(Vector4.Distance(expected.Colour, Painted(tag, PackageTag.PlateSlot)), 0.001f, "plate colour");
            Assert.Less(Vector4.Distance(PackageTag.MarkColour, Painted(tag, PackageTag.MarkSlot)), 0.001f, "mark colour");
            Assert.AreSame(Parcel(id).Find("PF_CF_Parcel"), tag.transform.parent, "on the art, so it moves with it");
        }

        [Test]
        public void EachParcelWearsItsOwnTypesTag()
        {
            Merger("B", "C");
            AssertShows(WestId, "B");
            AssertShows(EastId, "C");
            Assert.AreNotSame(Tag(WestId).GetComponent<MeshFilter>().sharedMesh, Tag(EastId).GetComponent<MeshFilter>().sharedMesh);
        }

        [Test]
        public void TwoOfAType_ShareOneMesh_AndNoMaterialIsMadeOrChanged()
        {
            Material label = LabelMaterial();
            Color colour = label.GetColor("_BaseColor");
            Texture map = label.GetTexture("_BaseMap");
            bool dirty = EditorUtility.IsDirty(label);

            Merger("A", "A");
            AssertShows(WestId, "A");
            AssertShows(EastId, "A");
            Assert.AreSame(Tag(WestId).GetComponent<MeshFilter>().sharedMesh, Tag(EastId).GetComponent<MeshFilter>().sharedMesh);
            foreach (string id in new[] { WestId, EastId })
            {
                CollectionAssert.AreEqual(new[] { label, label }, Tag(id).GetComponent<Renderer>().sharedMaterials);
                Renderer shipping = Parcel(id).GetComponentsInChildren<Renderer>().Single(r => r.name == LabelName);
                Assert.AreSame(label, shipping.sharedMaterial);
                Assert.IsFalse(shipping.HasPropertyBlock(), "the shipping label is untouched");
            }
            Assert.AreEqual(colour, label.GetColor("_BaseColor"));
            Assert.AreSame(map, label.GetTexture("_BaseMap"));
            Assert.AreEqual(dirty, EditorUtility.IsDirty(label));
        }

        [Test]
        public void TheTagLiesOnTheLid_ClearOfTheStrapsAndTheShippingLabel_FacingUp()
        {
            Merger("A", "B");
            foreach (string id in new[] { WestId, EastId })
            {
                PackageTag tag = Tag(id);
                Mesh mesh = tag.GetComponent<MeshFilter>().sharedMesh;
                Bounds bounds = mesh.bounds;
                Vector3 at = tag.transform.localPosition;
                Assert.Greater(at.y + bounds.min.y, 0.464f, "above lid, tape and label");
                Assert.Less(at.y + bounds.max.y, 0.472f, "below the corner protectors");
                Assert.Less(at.x + bounds.max.x, 0.015f, "beside the shipping label");
                Assert.Greater(at.x + bounds.min.x, -0.24f);
                Assert.Less(Mathf.Max(-(at.z + bounds.min.z), at.z + bounds.max.z), 0.136f, "between the straps");
                Assert.Less(mesh.triangles.Length / 3, 80, "light");
                Vector3[] v = mesh.vertices;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    int[] t = mesh.GetTriangles(s);
                    for (int i = 0; i < t.Length; i += 3)
                        Assert.Greater(Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).y, 0f, "faces the camera");
                }
                Assert.IsEmpty(tag.GetComponents<Collider>());
            }
        }

        [Test]
        public void TagsStayWithTheirParcels_ThroughARunStopAndRunAgain()
        {
            Merger("A", "B", "A", "B");
            BuildMerger();
            var meshes = new[] { Tag(WestId), Tag(EastId) };
            for (int round = 0; round < 2; round++)
            {
                if (round == 0) _run.StartRun(); else _run.RunAgain();
                RunToEnd();
                Assert.AreEqual(RunState.Won, _run.Session.State, "round " + round);
                CollectionAssert.AreEqual(new[] { "A", "B" },
                    _run.Session.CurrentState.Parcels.Select(p => p.PackageTypeId).ToArray());
                AssertShows(WestId, "A");
                AssertShows(EastId, "B");
                AssertRidesOnTheArt(WestId);
            }
            _run.StopToPlan();
            AssertShows(WestId, "A");
            AssertShows(EastId, "B");
            Assert.AreSame(meshes[0], Tag(WestId), "the same tag, not another each run");
            AssertRidesOnTheArt(WestId);
        }

        [TestCase(0f)]
        [TestCase(90f)]
        [TestCase(180f)]
        [TestCase(270f)]
        [TestCase(45f)]
        [TestCase(137f)]
        public void TheTagReadsUpright_WhicheverWayTheParcelHeads(float yaw)
        {
            Merger("A", "B");
            foreach (string id in new[] { WestId, EastId })
            {
                Transform art = Parcel(id).Find("PF_CF_Parcel");
                Quaternion before = art.rotation;
                art.rotation = Quaternion.Euler(0f, yaw, 0f);
                PackageTag tag = Tag(id);
                tag.Refresh(Vector3.right);
                Assert.Less(Vector3.Angle(Vector3.right, tag.transform.right), 0.01f, id + " letter reads left to right on screen");
                Assert.Less(Vector3.Angle(Vector3.forward, tag.transform.forward), 0.01f, id + " letter's top is the screen's up");
                Assert.Less(Vector3.Angle(Vector3.up, tag.transform.up), 0.01f, id + " flat on the lid");
                Assert.Less(Vector3.Distance(art.TransformPoint(PackageTag.Centre), tag.transform.position), 0.0001f, id + " still on its place on the lid");
                art.rotation = before;
            }
        }

        [Test]
        public void ATiltedParcelCarriesItsTag_AndALookStraightDownKeepsTheParcelsTurn()
        {
            Merger("A", "B");
            Transform art = Parcel(WestId).Find("PF_CF_Parcel");
            art.rotation = Quaternion.Euler(25f, 60f, -15f);
            PackageTag tag = Tag(WestId);
            tag.Refresh(Vector3.right);
            Assert.Less(Vector3.Angle(art.up, tag.transform.up), 0.01f, "flat on the tilted lid");
            Assert.Less(Vector3.Angle(Vector3.ProjectOnPlane(Vector3.right, art.up), tag.transform.right), 0.01f);

            Quaternion turned = Quaternion.Euler(0f, 60f, 0f);
            Assert.AreEqual(turned, PackageTag.UprightRotation(Vector3.up, Vector3.up, turned), "no screen-right: leave it");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TheUprightPlateFitsTheLid_AtEitherQuarterTurn_ClearOfTheLabelAndTheStraps(bool quarterTurn)
        {
            // the plate is kept upright for the camera, so on the parcel it is seen as it is or turned a quarter
            float halfX = (quarterTurn ? PackageTag.Depth : PackageTag.Width) * 0.5f;
            float halfZ = (quarterTurn ? PackageTag.Width : PackageTag.Depth) * 0.5f;
            Assert.Less(PackageTag.Centre.x + halfX, 0.015f, "short of the shipping label");
            Assert.Greater(PackageTag.Centre.x - halfX, -0.24f, "on the lid");
            Assert.Less(Mathf.Abs(PackageTag.Centre.z) + halfZ, 0.135f, "between the straps");
            // the letter (-0.091..-0.009) and the shape (0.014..0.098), measured from the plate's middle, keep their size
            Assert.Less(0.098f, PackageTag.Width * 0.5f);
            Assert.Less(0.091f, PackageTag.Width * 0.5f);
        }

        // wherever the art has been carried, staged or turned, the tag is at its place on the lid
        private void AssertRidesOnTheArt(string id)
        {
            Transform art = Parcel(id).Find("PF_CF_Parcel");
            Assert.Less(Vector3.Distance(art.TransformPoint(PackageTag.Centre), Tag(id).transform.position), 0.0001f, id);
        }

        [Test]
        public void ARejectedTypeEndsTheRun_AndNothingShowsItDelivered()
        {
            Merger("A", "B", "A");
            BuildMerger();
            _run.StartRun();
            RunToEnd();
            Assert.AreEqual(RunState.Failed, _run.Session.State);
            Assert.AreEqual(OutcomeKind.WrongDock, _run.Session.LastResult.Outcome);
            Assert.AreEqual(DockRejection.WrongPackageType, _run.Session.LastResult.Rejection);
            Assert.AreEqual(EastId, _run.Session.LastResult.ParcelId);
            Assert.IsFalse(_run.Session.CurrentState.Parcels.Single(p => p.Id == EastId).Delivered);
            _run.StopToPlan();
            AssertShows(EastId, "B");
        }

        [Test]
        public void BindingAgainReplacesTheTag_AndAnUnknownTypeOrNoneLeavesNone()
        {
            Merger("A", "B");
            Transform parcel = Parcel(WestId);
            PackageTag.Bind(parcel, "C", PackageCatalogue.Standard);
            AssertShows(WestId, "C");
            Assert.IsNull(PackageTag.Bind(parcel, null, PackageCatalogue.Standard));
            Assert.IsNull(Tag(WestId));
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("not in the catalogue"));
            Assert.IsNull(PackageTag.Bind(parcel, "Z", PackageCatalogue.Standard));
            Assert.IsNull(Tag(WestId));
        }

        [Test]
        public void AnUntypedBenchParcelLooksAsItAlwaysHas()
        {
            Merger("", "");
            int parts = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponentsInChildren<Renderer>(true).Length;
            foreach (string id in new[] { WestId, EastId })
            {
                Assert.IsNull(Tag(id), id);
                Assert.AreEqual(parts, Parcel(id).Find("PF_CF_Parcel").GetComponentsInChildren<Renderer>(true).Length, id);
            }
        }

        [TestCase("Assets/_Game/CargoFlow/Scenes/CargoFlowPrototype.unity")]
        [TestCase("Assets/_Game/CargoFlow/Scenes/Dev/CargoFlowCornerLevel.unity")]
        [TestCase("Assets/_Game/CargoFlow/Scenes/Dev/CargoFlowTJunctionLevel.unity")]
        [TestCase("Assets/_Game/CargoFlow/Scenes/Dev/CargoFlowCrossJunctionLevel.unity")]
        public void TheLevelsParcelsGetNoTag(string path)
        {
            Open(path);
            Assert.IsEmpty(_board.GetComponentsInChildren<PackageTag>(true));
        }
    }
}
