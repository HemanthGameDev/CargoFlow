using CargoFlow.Gameplay.Feel;
using CargoFlow.Gameplay.UI;
using NUnit.Framework;
using Unity.Cinemachine;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;

namespace CargoFlow.Tests
{
    /// <summary>The Cinemachine and spline camera work: the menu's two framed views and the level's opening ride.</summary>
    public sealed class CameraShotTests
    {
        [Test]
        public void IntroRoute_StartsBesideTheDepot_RisesOverTheBoard_AndEndsOnThePlayView()
        {
            var depot = new Vector3(6f, 0f, 2f);
            var centre = new Vector3(3f, 0f, 2f);
            var final = new Vector3(3f, 9f, -5.5f);
            Spline route = LevelIntroCamera.RouteTo(depot, centre, final);

            Vector3 start = (Vector3)SplineUtility.EvaluatePosition(route, 0f);
            Vector3 end = (Vector3)SplineUtility.EvaluatePosition(route, 1f);
            Vector3 middle = (Vector3)SplineUtility.EvaluatePosition(route, 0.5f);

            Assert.Less(Vector3.Distance(end, final), 1e-3f, "the ride lands exactly where the play view is");
            Assert.Greater(Vector3.Distance(start, centre), Vector3.Distance(depot, centre), "it opens beyond the depot, looking in");
            Assert.Less(Vector3.Distance(new Vector3(start.x, 0f, start.z), new Vector3(depot.x, 0f, depot.z)), 3f, "close by the depot door");
            Assert.Greater(start.y, depot.y, "above the floor");
            Assert.Greater(middle.y, Mathf.Lerp(start.y, final.y, 0.5f), "it lifts over the board on the way");
        }

        [Test]
        public void IntroRoute_HandlesADepotAtTheCentre()
        {
            Spline route = LevelIntroCamera.RouteTo(Vector3.zero, Vector3.zero, new Vector3(0f, 8f, -5f));
            float3 start = SplineUtility.EvaluatePosition(route, 0f);
            Assert.IsFalse(math.any(math.isnan(start)), "no direction to come from still gives a route");
        }

        [Test]
        public void MenuDiorama_HasATitleAndALevelsCamera_AndTheParcelsRideASpline()
        {
            var root = new GameObject(MenuDiorama.RootName);
            try
            {
                var eye = new GameObject("Camera").AddComponent<Camera>();
                eye.transform.SetParent(root.transform, false);
                MenuDiorama diorama = MenuDiorama.Find();
                Assert.IsNotNull(diorama);

                Assert.IsNotNull(eye.GetComponent<CinemachineBrain>(), "the brain moves the real camera");
                var title = root.transform.Find(MenuDiorama.TitleCameraName).GetComponent<CinemachineCamera>();
                var levels = root.transform.Find(MenuDiorama.LevelsCameraName).GetComponent<CinemachineCamera>();
                Assert.IsNotNull(title.GetComponent<CinemachineBasicMultiChannelPerlin>(), "a gentle handheld drift");
                Assert.Greater(title.Priority.Value, levels.Priority.Value, "the title view first");

                diorama.ShowLevels(true, false);
                Assert.IsTrue(diorama.OnLevels);
                Assert.Greater(levels.Priority.Value, title.Priority.Value, "level select takes the view");
                diorama.ShowLevels(false, false);
                Assert.Greater(title.Priority.Value, levels.Priority.Value, "and back");

                Assert.IsNotNull(diorama.Path, "the parcel route");
                Assert.AreEqual(MenuDiorama.PathName, diorama.Path.name);
                Vector3 from = diorama.Path.EvaluatePosition(0f), to = diorama.Path.EvaluatePosition(1f);
                Assert.Greater(to.x - from.x, 3f, "from the source to the receiver");
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
