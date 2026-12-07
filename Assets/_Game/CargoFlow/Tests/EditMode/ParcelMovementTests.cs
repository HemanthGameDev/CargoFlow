using System.Collections.Generic;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CargoFlow.Tests
{
    public sealed class ParcelPathTests
    {
        private static readonly GridPos Cell = new GridPos(2, 2);

        private static BeltCell Straight(GridPos cell, Side exit)
        {
            return new BeltCell(cell, PieceKind.Straight, exit.Opposite(), exit);
        }

        [TestCase(Side.West, Side.North)]
        [TestCase(Side.North, Side.East)]
        [TestCase(Side.East, Side.South)]
        [TestCase(Side.South, Side.West)]
        [TestCase(Side.North, Side.West)]
        [TestCase(Side.East, Side.North)]
        [TestCase(Side.South, Side.East)]
        [TestCase(Side.West, Side.South)]
        public void EveryDirectedCorner_IsAContinuousArc_BetweenItsNeighbours(Side entry, Side exit)
        {
            GridPos before = Cell.Step(entry);
            GridPos after = Cell.Step(exit);
            var layout = new BoardLayout(5, 5, new[]
            {
                Straight(before, entry.Opposite()),
                new BeltCell(Cell, PieceKind.Corner, entry, exit),
                Straight(after, exit)
            }, null, null);

            ParcelPath into = ParcelPath.ForMove(layout, before, Cell, false, null);
            ParcelPath outOf = ParcelPath.ForMove(layout, Cell, after, false, null);
            var centre = new Vector2(Cell.X, Cell.Y);
            Vector2 pivot = centre + (ParcelPath.Direction(entry) + ParcelPath.Direction(exit)) * 0.5f;

            Assert.That(into.Length, Is.EqualTo(0.5f + Mathf.PI / 8f).Within(0.0001f));
            Assert.That(outOf.Length, Is.EqualTo(0.5f + Mathf.PI / 8f).Within(0.0001f));

            // starts and ends at the straight cells' centres, heading with those belts
            AssertPose(into.At(0f), new Vector2(before.X, before.Y), -ParcelPath.Direction(entry));
            AssertPose(outOf.At(outOf.Length), new Vector2(after.X, after.Y), ParcelPath.Direction(exit));

            // both moves meet half way round the arc, which is also where the parcel rests
            PathPose rest = ParcelPath.Rest(layout, Cell, false, null, Vector2.zero);
            Assert.That(Vector2.Distance(rest.Position, pivot), Is.EqualTo(0.5f).Within(0.0001f));
            AssertPose(into.At(into.Length), rest.Position, rest.Heading);
            AssertPose(outOf.At(0f), rest.Position, rest.Heading);
            Assert.That(rest.Heading, Is.EqualTo((ParcelPath.Direction(exit) - ParcelPath.Direction(entry)).normalized)
                .Using<Vector2>((a, b) => Vector2.Distance(a, b) < 0.0001f ? 0 : 1));

            // continuous position and heading all the way, and a true arc inside the corner cell
            foreach (ParcelPath path in new[] { into, outOf })
            {
                const int steps = 200;
                PathPose last = path.At(0f);
                for (int i = 1; i <= steps; i++)
                {
                    PathPose pose = path.At(path.Length * i / steps);
                    Assert.That(Vector2.Distance(pose.Position, last.Position), Is.LessThan(path.Length / steps + 0.0001f));
                    Assert.That(Vector2.Angle(pose.Heading, last.Heading), Is.LessThan(0.6f));
                    if (Mathf.Abs(pose.Position.x - centre.x) < 0.499f && Mathf.Abs(pose.Position.y - centre.y) < 0.499f)
                        Assert.That(Vector2.Distance(pose.Position, pivot), Is.EqualTo(0.5f).Within(0.0001f));
                    last = pose;
                }
            }
        }

        private static void AssertPose(PathPose pose, Vector2 position, Vector2 heading)
        {
            Assert.That(Vector2.Distance(pose.Position, position), Is.LessThan(0.0001f), "position " + pose.Position.ToString("F4"));
            Assert.That(Vector2.Angle(pose.Heading, heading), Is.LessThan(0.01f), "heading " + pose.Heading.ToString("F4"));
        }

        // The parcel is a 0.502 square turned along its heading; the rails are circles about the corner's pivot.
        [Test]
        public void CornerArc_KeepsTheParcelBetweenTheImportedRails()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/CargoFlow/Prefabs/PF_CF_Corner90.prefab");
            float inner = RailRadius(prefab, "CF_CornerRail_Inner", true);
            float outer = RailRadius(prefab, "CF_CornerRail_Outer", false);
            const float half = 0.251f;

            Assert.That((inner + outer) * 0.5f, Is.EqualTo(ParcelPath.CornerRadius).Within(0.002f), "art centre line");
            Assert.That(ParcelPath.CornerRadius - half, Is.GreaterThan(inner + 0.1f));
            float swept = new Vector2(ParcelPath.CornerRadius + half, half).magnitude;
            Assert.That(swept, Is.LessThan(outer - 0.1f));
        }

        // Largest radius of the inner rail, or smallest radius of the outer one, about the authored pivot (-0.5, +0.5).
        private static float RailRadius(GameObject prefab, string name, bool largest)
        {
            foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.name != name) continue;
                Matrix4x4 toRoot = Matrix4x4.TRS(Vector3.zero, prefab.transform.rotation, prefab.transform.localScale) *
                                   prefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                float result = largest ? 0f : float.MaxValue;
                foreach (Vector3 vertex in filter.sharedMesh.vertices)
                {
                    Vector3 p = toRoot.MultiplyPoint3x4(vertex);
                    float radius = new Vector2(p.x + 0.5f, p.z - 0.5f).magnitude;
                    result = largest ? Mathf.Max(result, radius) : Mathf.Min(result, radius);
                }
                return result;
            }
            Assert.Fail("No mesh " + name);
            return 0f;
        }
    }

    public sealed class MotionProfileTests
    {
        [Test]
        public void StraightAfterStraight_IsExactlyConstant()
        {
            MotionProfile first = MotionProfile.Create(1f, null, false);
            MotionProfile next = MotionProfile.Create(1f, first.EndSpeed, false);
            for (int i = 0; i <= 20; i++)
            {
                Assert.That(first.DistanceAt(i / 20f), Is.EqualTo(i / 20f).Within(0.00001f));
                Assert.That(next.DistanceAt(i / 20f), Is.EqualTo(i / 20f).Within(0.00001f));
            }
        }

        [TestCase(0.945f, 1f)]
        [TestCase(1f, 0.874f)]
        [TestCase(0.8927f, 1.018f)]
        public void SettlingDelivery_NeverSpeedsUp_AndBrakesToRest(float length, float start)
        {
            MotionProfile profile = MotionProfile.Settle(length, start);
            const int n = 1000;
            float step = profile.Duration / n;
            float previous = start;
            for (int i = 1; i <= n; i++)
            {
                float speed = (profile.DistanceAt(i * step) - profile.DistanceAt((i - 1) * step)) / step;
                Assert.That(speed, Is.LessThanOrEqualTo(previous + 0.001f));
                Assert.That(previous - speed, Is.LessThan(0.02f));
                previous = speed;
            }
            Assert.That(previous, Is.LessThan(0.02f));
            Assert.That(profile.DistanceAt(profile.Duration), Is.EqualTo(length).Within(0.0001f));
            Assert.That(profile.Duration, Is.InRange(1f, 1.35f));
        }

        [TestCase(0.8927f, 1f, false)]
        [TestCase(0.7854f, 0.874f, false)]
        [TestCase(1f, 0.77f, false)]
        [TestCase(0.945f, 1f, true)]
        [TestCase(1f, 1f, true)]
        public void CoversItsLength_StartingAtTheCarriedSpeed_WithoutJumps(float length, float start, bool arrives)
        {
            MotionProfile profile = MotionProfile.Create(length, start, arrives);
            const int n = 1000;
            float previousSpeed = start;
            for (int i = 1; i <= n; i++)
            {
                float speed = (profile.DistanceAt(i / (float)n) - profile.DistanceAt((i - 1) / (float)n)) * n;
                Assert.That(speed, Is.GreaterThanOrEqualTo(-0.001f), "never backwards");
                Assert.That(speed, Is.LessThan(1.2f), "never much faster than a cell per tick");
                Assert.That(Mathf.Abs(speed - previousSpeed), Is.LessThan(0.02f), "no jump at u=" + i / (float)n);
                previousSpeed = speed;
            }
            Assert.That(profile.DistanceAt(1f), Is.EqualTo(length).Within(0.0001f));
            if (arrives) Assert.That(previousSpeed, Is.LessThan(0.02f), "at rest on arrival");
            else Assert.That(previousSpeed, Is.EqualTo(profile.EndSpeed).Within(0.01f));
        }
    }

    /// <summary>RunController on a 5x5 board whose route from the source can use any pieces. Time is advanced exactly.</summary>
    public sealed class ParcelRouteTests
    {
        private const float Tick = RunController.TickSeconds;
        private const float CruiseSpeed = 1f / Tick; // metres per second on straight cells
        private static readonly Quaternion Authored = Quaternion.identity;

        private Scene _scene;
        private Transform _parcel;
        private RunController _run;
        private PlanSession _session;

        [TearDown]
        public void TearDown() { EditorSceneManager.ClosePreviewScene(_scene); }

        private struct Piece
        {
            public GridPos Cell; public PieceKind Kind; public Side Entry, Exit;
            public Piece(int x, int y, PieceKind kind, Side entry, Side exit) { Cell = new GridPos(x, y); Kind = kind; Entry = entry; Exit = exit; }
        }

        private static Piece S(int x, int y, Side entry) { return new Piece(x, y, PieceKind.Straight, entry, entry.Opposite()); }
        private static Piece C(int x, int y, Side entry, Side exit) { return new Piece(x, y, PieceKind.Corner, entry, exit); }

        private static Piece[] Straights { get { return new[] { S(1, 2, Side.West), S(2, 2, Side.West), S(3, 2, Side.West) }; } }

        // east, corner north, corner east, east, corner south, corner east, into the dock
        private static Piece[] Winding
        {
            get
            {
                return new[]
                {
                    C(1, 2, Side.West, Side.North), C(1, 3, Side.South, Side.East), S(2, 3, Side.West),
                    C(3, 3, Side.West, Side.South), C(3, 2, Side.North, Side.East)
                };
            }
        }

        private void Build(Piece[] pieces, GridPos? dockCell = null, Side dockEntry = Side.West, Vector2? rest = null)
        {
            GridPos dock = dockCell ?? new GridPos(4, 2);
            _scene = EditorSceneManager.NewPreviewScene();
            var root = new GameObject("Root").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, _scene);
            Transform level = Child("Level", root);
            _parcel = Child("Parcel_" + Level01PlanFactory.ParcelId, level);
            _parcel.SetPositionAndRotation(new Vector3(0f, 0f, 2f), Authored);
            Transform dockObject = Child("Dock_" + Level01PlanFactory.DestinationId, level);
            if (rest.HasValue) Child("ParcelRest", dockObject).position = new Vector3(rest.Value.x, 0f, rest.Value.y);

            var cells = new List<GridPos>();
            foreach (Piece p in pieces) cells.Add(p.Cell);
            var setup = new PlanSetup(5, 5,
                new[] { new SourceConfig(Level01PlanFactory.SourceCell, Side.East) },
                new[] { new DockConfig(dock, Level01PlanFactory.DestinationId, dockEntry) },
                null, null, cells, 9, 9);
            var plan = new BuildPlan(setup);
            foreach (Piece p in pieces) Assert.That(plan.TryPlace(p.Cell, p.Kind, p.Entry, p.Exit), Is.EqualTo(PlanResult.Ok));
            _session = new PlanSession(plan);

            var view = root.gameObject.AddComponent<PlanBoardView>();
            view.Init(_session, root, null, null, null);
            var input = root.gameObject.AddComponent<PlanInputController>(); // never initialised: no input actions
            _run = root.gameObject.AddComponent<RunController>();
            _run.Init(_session, view, input, root, null, new[] { Level01PlanFactory.ParcelId });
        }

        private static Transform Child(string name, Transform parent)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private struct Sample { public Vector3 Position; public float Yaw; }

        private Sample Now() { return new Sample { Position = _parcel.position, Yaw = _parcel.eulerAngles.y }; }

        private List<Sample> Record(float step)
        {
            var samples = new List<Sample> { Now() };
            for (int i = 0; i < 5000 && !_run.ResultVisible; i++)
            {
                _run.Advance(step);
                samples.Add(Now());
            }
            Assert.That(_run.ResultVisible, Is.True);
            return samples;
        }

        private static List<float> Speeds(List<Sample> samples, float step)
        {
            var speeds = new List<float>();
            for (int i = 1; i < samples.Count; i++)
                speeds.Add(Vector3.Distance(samples[i].Position, samples[i - 1].Position) / step);
            return speeds;
        }

        [Test]
        public void ThreeStraightCells_AreCrossedAtConstantSpeed_UntilTheFinalBrake()
        {
            Build(Straights, rest: new Vector2(3.945f, 2f));
            _run.StartRun();
            float step = Tick / 39f; // about 60 frames per second
            List<Sample> samples = Record(step);
            List<float> speeds = Speeds(samples, step);

            // one speed from the source, across all three cell boundaries, into the last move (which brakes late)
            for (int i = 0; i < 3 * 39 + 20; i++)
                Assert.That(speeds[i], Is.EqualTo(CruiseSpeed).Within(0.01f), "frame " + i);
            // then it only slows, to rest at the delivery point
            for (int i = 3 * 39 + 20; i < speeds.Count; i++) Assert.That(speeds[i], Is.LessThanOrEqualTo(speeds[i - 1] + 0.01f));
            Assert.That(speeds[speeds.Count - 2], Is.LessThan(CruiseSpeed * 0.25f));
            foreach (Sample s in samples)
            {
                Assert.That(s.Position.y, Is.EqualTo(0f).Within(0.0001f));
                Assert.That(s.Position.z, Is.EqualTo(2f).Within(0.0001f));
                Assert.That(Mathf.DeltaAngle(s.Yaw, 0f), Is.EqualTo(0f).Within(0.01f));
            }
            Assert.That(samples[samples.Count - 1].Position.x, Is.EqualTo(3.945f).Within(0.0001f));
            Assert.That(_run.Session.Ticks, Is.EqualTo(4));
        }

        [Test]
        public void StraightCornerStraight_TurnsWithTheBelt()
        {
            Build(new[] { S(1, 2, Side.West), C(2, 2, Side.West, Side.North), S(2, 3, Side.South) },
                new GridPos(2, 4), Side.South);
            _run.StartRun();
            float step = Tick / 130f;
            List<Sample> samples = Record(step);
            AssertSmooth(samples, step);

            Sample end = samples[samples.Count - 1];
            Assert.That(Vector3.Distance(end.Position, new Vector3(2f, 0f, 4f)), Is.LessThan(0.0001f));
            Assert.That(Mathf.DeltaAngle(end.Yaw, -90f), Is.EqualTo(0f).Within(0.01f), "turned left, from east to north");
            // never cuts the inside of the corner: every sample in the corner cell is on the arc about (1.5, 2.5)
            foreach (Sample s in samples)
                if (s.Position.x > 1.501f && s.Position.z < 2.499f)
                    Assert.That(Vector2.Distance(new Vector2(s.Position.x, s.Position.z), new Vector2(1.5f, 2.5f)),
                        Is.EqualTo(0.5f).Within(0.0005f));
        }

        [Test]
        public void CornerAfterCorner_StaysContinuous_AndOnTheBelt()
        {
            Build(Winding);
            _run.StartRun();
            float step = Tick / 130f;
            List<Sample> samples = Record(step);
            AssertSmooth(samples, step);
            Assert.That(_run.Session.State, Is.EqualTo(RunState.Won));
            Assert.That(_run.Session.Ticks, Is.EqualTo(6));
            Assert.That(Vector3.Distance(_parcel.position, new Vector3(4f, 0f, 2f)), Is.LessThan(0.0001f));
            Assert.That(Quaternion.Angle(_parcel.rotation, Authored), Is.LessThan(0.01f), "heading east again");
        }

        // No jumps in position, speed or rotation anywhere before the final brake; never close to stopping.
        private void AssertSmooth(List<Sample> samples, float step)
        {
            List<float> speeds = Speeds(samples, step);
            int brakeFrom = speeds.Count - 60;
            float slowest = float.MaxValue, fastest = 0f;
            for (int i = 0; i < speeds.Count; i++)
            {
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(samples[i + 1].Yaw, samples[i].Yaw)),
                    Is.LessThan(CruiseSpeed * 1.1f * step / 0.5f * Mathf.Rad2Deg), "rotation jump at " + i);
                Assert.That(samples[i + 1].Position.y, Is.EqualTo(0f).Within(0.0001f));
                if (i >= brakeFrom) continue;
                slowest = Mathf.Min(slowest, speeds[i]);
                fastest = Mathf.Max(fastest, speeds[i]);
                if (i > 0) Assert.That(Mathf.Abs(speeds[i] - speeds[i - 1]), Is.LessThan(0.05f), "speed jump at " + i);
            }
            TestContext.WriteLine("speed range " + slowest.ToString("F3") + " .. " + fastest.ToString("F3") + " m/s, cruise " + CruiseSpeed.ToString("F3"));
            Assert.That(slowest, Is.GreaterThan(CruiseSpeed * 0.75f));
            Assert.That(fastest, Is.LessThan(CruiseSpeed * 1.1f));
        }

        [Test]
        public void PauseOnTheArc_FreezesPoseExactly_AndResumesWithoutAJump()
        {
            Build(Winding);
            _run.StartRun();
            _run.Advance(Tick);
            _run.Advance(Tick * 0.4f); // part way from the first corner to the second
            Vector3 position = _parcel.position;
            Quaternion rotation = _parcel.rotation;

            _run.TogglePause();
            _run.Advance(5f);
            Assert.That(_parcel.position, Is.EqualTo(position));
            Assert.That(_parcel.rotation, Is.EqualTo(rotation));

            _run.TogglePause();
            _run.Advance(0f);
            Assert.That(Vector3.Distance(_parcel.position, position), Is.LessThan(0.00001f));
            Assert.That(Quaternion.Angle(_parcel.rotation, rotation), Is.LessThan(0.01f));
            _run.Advance(0.001f);
            Assert.That(Vector3.Distance(_parcel.position, position), Is.LessThan(0.003f));
        }

        [Test]
        public void StopAndRunAgain_RestoreTheStart_AndRepeatTheSameMotion()
        {
            Build(Winding);
            Quaternion authored = _parcel.rotation;
            _run.StartRun();
            float step = Tick / 17f;
            List<Sample> first = Record(step);

            _run.StopToPlan();
            Assert.That(_parcel.position, Is.EqualTo(new Vector3(0f, 0f, 2f)));
            Assert.That(Quaternion.Angle(_parcel.rotation, authored), Is.LessThan(0.01f));

            _run.StartRun();
            _run.Advance(Tick * 1.6f); // stop mid turn
            _run.RunAgain();
            Assert.That(_parcel.position, Is.EqualTo(new Vector3(0f, 0f, 2f)));
            Assert.That(Quaternion.Angle(_parcel.rotation, authored), Is.LessThan(0.01f));

            List<Sample> again = Record(step);
            Assert.That(again.Count, Is.EqualTo(first.Count));
            for (int i = 0; i < again.Count; i++)
                Assert.That(Vector3.Distance(again[i].Position, first[i].Position), Is.LessThan(0.0001f), "frame " + i);
        }

        [Test]
        public void Failure_StopsTheParcelOnTheArcWhereTheSimulationLeftIt()
        {
            Build(new[] { C(1, 2, Side.West, Side.North) });
            _run.StartRun();
            Record(Tick / 20f);

            Assert.That(_run.Session.State, Is.EqualTo(RunState.Failed));
            Assert.That(_run.Session.CurrentState.Parcels[0].Position, Is.EqualTo(new GridPos(1, 2)));
            var onArc = new Vector2(0.5f, 2.5f) + new Vector2(1f, -1f).normalized * 0.5f;
            Assert.That(Vector2.Distance(new Vector2(_parcel.position.x, _parcel.position.z), onArc), Is.LessThan(0.0001f));
            Assert.That(Mathf.DeltaAngle(_parcel.eulerAngles.y, -45f), Is.EqualTo(0f).Within(0.01f));
            Vector3 stopped = _parcel.position;
            _run.Advance(1f);
            Assert.That(_parcel.position, Is.EqualTo(stopped));
        }

        [Test]
        public void ALongFrame_AdvancesAtMostOneTick_AndLeftOverTimeIsKept()
        {
            Build(Straights);
            _run.StartRun();
            _run.Advance(10f);
            Assert.That(_run.Session.Ticks, Is.EqualTo(2), "one more tick, not fifteen");

            _run.RunAgain();
            for (int i = 0; i < 10; i++) _run.Advance(Tick * 0.3f); // 3 ticks of time in uneven pieces
            Assert.That(_parcel.position.x, Is.EqualTo(3f).Within(0.001f), "nothing lost at boundaries");
        }

        [Test]
        public void FrameRate_ChangesNeitherTheSimulationNorTheTickPositions()
        {
            var results = new List<string>();
            foreach (int frames in new[] { 5, 39, 143 })
            {
                Build(Winding);
                _run.StartRun();
                var trace = "";
                _run.Advance(0.001f); // sample just after each boundary, clear of floating point rounding on it
                for (int tick = 0; tick < 6; tick++)
                {
                    trace += StateHasher.Hash(_run.Session.CurrentState) + "@" +
                             _parcel.position.x.ToString("F1") + "," + _parcel.position.z.ToString("F1") + ";";
                    for (int f = 0; f < frames; f++) _run.Advance(Tick / frames);
                }
                results.Add(trace);
                if (frames != 143) EditorSceneManager.ClosePreviewScene(_scene);
            }
            Assert.That(results[1], Is.EqualTo(results[0]));
            Assert.That(results[2], Is.EqualTo(results[0]));
        }
    }
}
