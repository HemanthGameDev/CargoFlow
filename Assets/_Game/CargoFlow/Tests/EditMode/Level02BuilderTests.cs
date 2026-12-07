using System.Collections.Generic;
using System.Linq;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using PlayMode = CargoFlow.Gameplay.PlayMode;

namespace CargoFlow.Tests
{
    /// <summary>Level 02 building and failing: the see-through preview of the real pieces, partial and wrong routes, the
    /// fall of a lost parcel, its pause, Stop, Try Again and Edit Route, and the result panel.</summary>
    public partial class Level02SceneTests
    {
        private static readonly GridPos C1 = new GridPos(1, 2), C2 = new GridPos(3, 2), C3 = new GridPos(3, 3), C4 = new GridPos(3, 4);
        private const float Floor = -0.04f;

        private BoardPresentationStyle Style => _board.GetComponent<BoardPresentationStyle>();

        private Transform Ghost()
        {
            GridPos? cell = _view.PreviewCell;
            Assert.IsTrue(cell.HasValue, "no ghost");
            return _board.Find("PlacementPreview/Ghost_" + cell.Value.X + "_" + cell.Value.Y);
        }

        private static void AllMaterialsAre(Transform piece, Material material)
        {
            Renderer[] renderers = piece.GetComponentsInChildren<Renderer>();
            Assert.Greater(renderers.Length, 3, "the whole model");
            foreach (Renderer renderer in renderers)
                foreach (Material used in renderer.sharedMaterials) Assert.AreSame(material, used, renderer.name);
        }

        private bool Marked(out float height)
        {
            Transform marker = _board.Find("PlayerHighlights/PointerMarker");
            height = marker.position.y;
            return marker.gameObject.activeSelf;
        }

        private void Put(PlanTool tool, GridPos cell, Side entry, Side exit)
        {
            Assert.AreEqual(TapOutcome.Placed, CornerPlacementTests.Place(_session, tool, cell, entry, exit), cell.ToString());
        }

        // ---------- Preview ----------

        [Test]
        public void GhostMaterials_AreSeeThrough_TealAndRed()
        {
            Wire(Style);
            Material good = Style.GhostMaterial, bad = Style.GhostBlockedMaterial;
            foreach (Material material in new[] { good, bad })
            {
                Assert.IsNotNull(material);
                Assert.AreEqual("Universal Render Pipeline/Lit", material.shader.name);
                Assert.AreEqual(3000, material.renderQueue);
                Assert.IsTrue(material.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"));
                Assert.Less(material.GetColor("_BaseColor").a, 0.85f);
                Assert.Greater(material.GetColor("_BaseColor").a, 0.35f);
            }
            Color teal = good.GetColor("_BaseColor"), red = bad.GetColor("_BaseColor");
            Assert.Greater(teal.g, teal.r);
            Assert.Greater(red.r, red.g);
        }

        [Test]
        public void EmptyBoard_ShowsNoArrowsAndNoGhost()
        {
            Wire(Style);
            Assert.AreEqual(0, _board.Find("PlacementPreview").childCount);
            foreach (Transform t in _board.GetComponentsInChildren<Transform>(true))
                Assert.IsFalse(t.name.StartsWith("Orientation_") || t.name.StartsWith("Head"), t.name);
        }

        [Test]
        public void SelectingATool_ShowsTheRealPieceAsAGhost_AtDeckHeight()
        {
            Wire(Style);
            ConveyorVisualSet visuals = _board.GetComponent<ConveyorVisualSet>();
            foreach (PlanTool tool in new[] { PlanTool.Straight, PlanTool.Corner })
            {
                _session.SelectTool(tool);
                Assert.AreEqual(C1, _view.PreviewCell, "waits on the free cell nearest the middle");
                Assert.IsTrue(_view.PreviewValid);
                Assert.AreEqual(1, _board.Find("PlacementPreview").childCount);
                Transform piece = Ghost().GetChild(0);
                GameObject prefab = tool == PlanTool.Straight ? visuals.StraightBeltPrefab : visuals.CornerBeltPrefab;
                Assert.AreEqual(prefab.name, piece.name);
                Assert.AreEqual(prefab.GetComponentsInChildren<MeshFilter>().Length, piece.GetComponentsInChildren<MeshFilter>().Length);
                Assert.AreEqual(Vector3.one, Ghost().lossyScale);
                AllMaterialsAre(piece, Style.GhostMaterial);
                Renderer deck = piece.GetComponentsInChildren<Renderer>().Single(r => r.name.EndsWith("BeltTop"));
                Assert.AreEqual(0f, deck.bounds.max.y, 0.0005f);
                Assert.AreEqual(1f, piece.position.x, 1e-4f);
                Assert.AreEqual(2f, piece.position.z, 1e-4f);
                var block = new MaterialPropertyBlock();
                deck.GetPropertyBlock(block, 0);
                Assert.IsNotNull(block.GetTexture("_BaseMap"), "the chevrons stay visible");
            }
            _session.SelectTool(PlanTool.None);
            Assert.IsNull(_view.PreviewCell);
            Assert.AreEqual(0, _board.Find("PlacementPreview").childCount);
        }

        [Test]
        public void Rotate_TurnsTheGhostThroughEveryOrientation()
        {
            Wire(Style);
            _view.SetPointedCell(C2);
            _session.SelectTool(PlanTool.Corner);
            var seen = new HashSet<string>();
            for (int i = 0; i < 8; i++)
            {
                Side entry, exit;
                _session.GetOrientation(PlanTool.Corner, out entry, out exit);
                float yaw;
                bool reversed;
                CornerBeltVisual.TryGetPlacement(entry, exit, out yaw, out reversed);
                Transform piece = Ghost().GetChild(0);
                Assert.AreEqual(0f, Mathf.DeltaAngle(yaw, piece.eulerAngles.y), 0.01f, entry + ">" + exit);
                Renderer deck = piece.GetComponentsInChildren<Renderer>().Single(r => r.name == "CF_CornerBeltTop");
                var block = new MaterialPropertyBlock();
                deck.GetPropertyBlock(block, 0);
                Assert.AreEqual(reversed ? -1f : 1f, Mathf.Sign(block.GetVector("_BaseMap_ST").x), entry + ">" + exit);
                Assert.IsTrue(_view.PreviewValid, "wrong turns are allowed");
                seen.Add(entry + ">" + exit);
                _session.RotateTool();
            }
            Assert.AreEqual(8, seen.Count);

            _session.SelectTool(PlanTool.Straight);
            for (int i = 0; i < 4; i++)
            {
                Side entry, exit;
                _session.GetOrientation(PlanTool.Straight, out entry, out exit);
                Assert.AreEqual(0f, Mathf.DeltaAngle(((int)exit + 3) % 4 * 90f, Ghost().GetChild(0).eulerAngles.y), 0.01f);
                _session.RotateTool();
            }
        }

        [Test]
        public void Ghost_FollowsThePointer_IsRedWhereNothingCanGo_AndNeverStandsInAnything()
        {
            Wire(Style);
            _session.SelectTool(PlanTool.Straight);
            _view.SetPointedCell(C3);
            Assert.AreEqual(C3, _view.PreviewCell);
            float height;
            Assert.IsTrue(Marked(out height), "brackets round the previewed cell");
            Assert.AreEqual(0.075f, height, 1e-4f, "above the previewed belt");
            Assert.AreSame(Style.MarkerMaterial, _board.Find("PlayerHighlights/PointerMarker").GetComponentInChildren<Renderer>().sharedMaterial);

            _view.SetPointedCell(new GridPos(1, 3)); // bare floor that takes nothing
            Assert.AreEqual(new GridPos(1, 3), _view.PreviewCell);
            Assert.IsFalse(_view.PreviewValid);
            AllMaterialsAre(Ghost().GetChild(0), Style.GhostBlockedMaterial);

            foreach (GridPos taken in new[] { new GridPos(0, 2), new GridPos(2, 2), new GridPos(4, 4) })
            {
                _view.SetPointedCell(taken);
                Assert.IsNull(_view.PreviewCell, "no model inside a machine or the scanner's belt");
                Assert.IsTrue(Marked(out height));
                Assert.Greater(height, 0.05f, "the frame is lifted clear of what is there");
                Assert.AreSame(Style.BlockedMaterial, _board.Find("PlayerHighlights/PointerMarker").GetComponentInChildren<Renderer>().sharedMaterial);
            }
        }

        [Test]
        public void Ghost_StaysOnTheTouchedCell_WhileRotateIsPressed()
        {
            Wire(Style);
            _session.SelectTool(PlanTool.Corner);
            _view.SetPointedCell(C4);
            _view.SetPointedCell(null); // the finger is on the HUD
            _session.RotateTool();
            Assert.AreEqual(C4, _view.PreviewCell);
        }

        [Test]
        public void Tap_PlacesTheRealPiece_WhichKeepsItsOrientation_WhileTheGhostTurnsOn()
        {
            Wire(Style);
            _session.SelectTool(PlanTool.Corner);
            _view.SetPointedCell(C2);
            _session.Tap(C2);
            Transform placed = Tile(3, 2);
            Assert.AreEqual("PF_CF_Corner90", placed.name);
            foreach (Renderer renderer in placed.GetComponentsInChildren<Renderer>())
                foreach (Material material in renderer.sharedMaterials)
                {
                    Assert.AreNotSame(Style.GhostMaterial, material);
                    Assert.AreNotSame(Style.GhostBlockedMaterial, material);
                }
            Assert.AreEqual(1, _session.Plan.GetRemaining(PieceKind.Corner));
            Assert.AreEqual(C1, _view.PreviewCell, "the next piece waits on a free cell");
            float height;
            Assert.IsTrue(Marked(out height));
            Assert.AreEqual(C1.X, _board.Find("PlayerHighlights/PointerMarker").position.x, 1e-4f, "no mark on the piece just placed");
            Quaternion held = placed.rotation;
            _session.RotateTool();
            Assert.AreEqual(held, Tile(3, 2).rotation);
            Assert.AreEqual(Side.North, _session.Plan.GetPiece(C2).Exit);

            _session.Undo();
            Assert.AreEqual(2, _session.Plan.GetRemaining(PieceKind.Corner));
            Assert.IsNull(_board.Find("PlayerBelts/Belt_3_2"));
            _session.Reset();
            CornerPlacementTests.Solve(_session);
            Assert.IsNull(_view.PreviewCell, "no free cell is left");
            _session.Reset();
            Assert.AreEqual(1, _board.Find("PlayerBelts").childCount);
            Assert.AreEqual(2, _session.Plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(2, _session.Plan.GetRemaining(PieceKind.Corner));
            Assert.IsNotNull(_view.PreviewCell);
        }

        [Test]
        public void WithNothingLeft_ThePointedFreeCellShowsARedGhost()
        {
            Wire(Style);
            Put(PlanTool.Corner, C1, Side.West, Side.North);
            Put(PlanTool.Corner, C2, Side.West, Side.North);
            Assert.IsNull(_view.PreviewCell);
            _view.SetPointedCell(C3);
            Assert.AreEqual(C3, _view.PreviewCell);
            Assert.IsFalse(_view.PreviewValid);
        }

        [Test]
        public void Running_HidesTheGhost()
        {
            Wire(Style);
            _session.SelectTool(PlanTool.Straight);
            _run.StartRun();
            Assert.IsNull(_view.PreviewCell);
            _run.StopToPlan();
            Assert.IsNotNull(_view.PreviewCell);
        }

        // ---------- Partial and wrong routes ----------

        private struct Fall
        {
            public List<GridPos> Visited;
            public GridPos Cell, Target;
        }

        // Runs until the result, checking that the parcel never jumps.
        private Fall RunUntilResult()
        {
            _run.StartRun();
            Assert.AreEqual(PlayMode.Run, _run.Mode, "any plan can be run");
            var fall = new Fall { Visited = new List<GridPos>() };
            GridPos last = new GridPos(0, 2);
            Vector3 at = _art.position;
            Quaternion turned = _art.rotation;
            for (int i = 0; i < 1500 && !_run.ResultVisible; i++)
            {
                _run.Advance(0.01f);
                Assert.Less(Vector3.Distance(at, _art.position), 0.05f, "jump at " + _art.position.ToString("F3"));
                Assert.Less(Quaternion.Angle(turned, _art.rotation), 9f, "snap at " + _art.position.ToString("F3"));
                at = _art.position;
                turned = _art.rotation;
                GridPos cell = _run.Session.CurrentState.Parcels[0].Position;
                if (cell != last) fall.Visited.Add(cell);
                last = cell;
            }
            Assert.IsTrue(_run.ResultVisible, "the run ends");
            if (_run.Session.State == RunState.Failed)
            {
                fall.Cell = _run.Session.LastResult.Cell.Value;
                fall.Target = _run.Session.LastResult.Target.Value;
            }
            return fall;
        }

        private Bounds ArtWorldBounds()
        {
            Renderer[] renderers = _art.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        private void AssertLost(Fall fall, GridPos cell, GridPos target, params GridPos[] visited)
        {
            Assert.AreEqual(RunState.Failed, _run.Session.State);
            Assert.AreEqual(cell, fall.Cell);
            Assert.AreEqual(target, fall.Target);
            CollectionAssert.AreEqual(visited, fall.Visited);
            Assert.IsTrue(_run.ParcelLost);
            Assert.AreEqual(90f, Vector3.Angle(Vector3.up, _art.up), 0.5f, "lying on its front");
            Assert.IsTrue(_art.gameObject.activeInHierarchy);
            Assert.IsFalse(_lamps.ReceiverActive);
            Assert.IsFalse(_lamps.SourceActive);
            Assert.IsTrue(_belt.IsPaused);
        }

        [Test]
        public void EmptyBoard_TheParcelLeavesTheSourceAndDropsToTheFloor()
        {
            Wire();
            _run.StartRun();
            Assert.IsTrue(_run.IsFalling);
            Assert.AreEqual(0.63f, _art.position.x, 1e-3f, "from where it waits");
            _run.StopToPlan();
            Fall fall = RunUntilResult();
            AssertLost(fall, new GridPos(0, 2), C1);
            Bounds lying = ArtWorldBounds();
            Assert.AreEqual(Floor, lying.min.y, 0.002f);
            Assert.Greater(lying.min.x, 0.5f, "clear of the machine");
            Assert.Less(lying.max.x, 1.5f, "on the cell that had no belt");
        }

        [Test]
        public void TwoPieces_RunToTheLastBelt_ThenFallOffItsEdge()
        {
            Wire();
            Put(PlanTool.Straight, C1, Side.West, Side.East);
            Put(PlanTool.Corner, C2, Side.West, Side.North);
            _run.StartRun();
            bool atEdge = false;
            for (int i = 0; i < 800 && !_run.ResultVisible; i++)
            {
                _run.Advance(0.01f);
                if (_run.Drop == null) Assert.Less(_art.position.z, 2.2f, "does not move past the corner's middle early");
                else if (!atEdge && _art.position.z >= 2.49f)
                {
                    atEdge = true;
                    Assert.AreEqual(3f, _art.position.x, 0.01f, "leaves by the middle of the north edge");
                    Assert.AreEqual(0f, _art.position.y, 0.003f, "still on the deck at the edge");
                    Assert.AreEqual(0f, Vector3.Angle(Vector3.up, _art.up), 4f, "not yet tipped");
                }
            }
            Assert.IsTrue(atEdge);
            Assert.AreEqual(C2, _run.Session.LastResult.Cell.Value);
            Assert.AreEqual(C3, _run.Session.LastResult.Target.Value);
            Assert.AreEqual(3, _run.Session.Ticks, "source belt, scanner, corner");
            Assert.AreEqual(Floor, ArtWorldBounds().min.y, 0.002f);
            Assert.AreEqual(3f, ArtWorldBounds().center.x, 0.01f);
        }

        [Test]
        public void ThreePieces_RunThroughAllOfThem()
        {
            Wire();
            Put(PlanTool.Straight, C1, Side.West, Side.East);
            Put(PlanTool.Corner, C2, Side.West, Side.North);
            Put(PlanTool.Straight, C3, Side.South, Side.North);
            Fall fall = RunUntilResult();
            AssertLost(fall, C3, C4, C1, new GridPos(2, 2), C2, C3);
            Assert.Greater(ArtWorldBounds().min.z, 3.4f);
            Assert.AreEqual(Floor, ArtWorldBounds().min.y, 0.002f);
        }

        [TestCase(Side.South, 3, 1)]
        [TestCase(Side.North, 3, 3)]
        public void ACornerSendsTheParcelWhereItsOwnGeometryLeads(Side exit, int x, int y)
        {
            Wire();
            Put(PlanTool.Straight, C1, Side.West, Side.East);
            Put(PlanTool.Corner, C2, Side.West, exit);
            Fall fall = RunUntilResult();
            AssertLost(fall, C2, new GridPos(x, y), C1, new GridPos(2, 2), C2);
            Assert.AreEqual(3f, ArtWorldBounds().center.x, 0.01f);
            if (y < 2) Assert.Less(ArtWorldBounds().center.z, 1.5f);
            else Assert.Greater(ArtWorldBounds().center.z, 2.5f);
        }

        [Test]
        public void DisconnectedPieces_AreNeverJumpedTo()
        {
            Wire();
            Put(PlanTool.Straight, C1, Side.West, Side.East);
            Put(PlanTool.Corner, C4, Side.South, Side.East); // right for the end of the route, but nothing leads to it
            Fall fall = RunUntilResult();
            AssertLost(fall, new GridPos(2, 2), C2, C1, new GridPos(2, 2));
            Assert.Less(ArtWorldBounds().max.x, 3.5f);
            Assert.Less(ArtWorldBounds().max.z, 2.5f);
        }

        [TestCase(Side.West, Side.East, 0.019f)]   // across the way: it trips on the rail
        [TestCase(Side.North, Side.South, 0f)]     // straight at it: open at deck height
        public void ABeltThatDoesNotTakeTheParcel_StopsIt_OnTop(Side entry, Side exit, float rests)
        {
            Wire();
            Put(PlanTool.Straight, C1, Side.West, Side.East);
            Put(PlanTool.Corner, C2, Side.West, Side.North);
            Put(PlanTool.Straight, C3, entry, exit);
            Fall fall = RunUntilResult();
            AssertLost(fall, C2, C3, C1, new GridPos(2, 2), C2);
            Assert.IsTrue(_run.Drop.Blocked);
            Assert.AreEqual(rests, ArtWorldBounds().min.y, 0.002f);
            Assert.Greater(ArtWorldBounds().center.z, 2.5f);
        }

        [TestCase(Side.South, Side.North, 0.019f)] // across the way, under the source's mouth
        [TestCase(Side.North, Side.South, 0.019f)]
        public void ABeltAcrossTheSourcesMouth_LiesUnderTheWaitingParcel(Side entry, Side exit, float top)
        {
            Wire();
            Put(PlanTool.Straight, C1, entry, exit);
            Assert.AreEqual(top, _art.position.y, 0.002f, "stands on the rail, not through it");
            Assert.AreEqual(0.63f, _art.position.x, 1e-3f);
            Fall fall = RunUntilResult();
            AssertLost(fall, new GridPos(0, 2), C1);
            Assert.AreEqual(top, ArtWorldBounds().min.y, 0.002f);
            _run.StopToPlan();
            _session.Undo();
            Assert.AreEqual(0f, _art.position.y, 1e-4f);
        }

        // The rim cannot be reached with Level 02's two straights, so its motion is checked on its own: a parcel run into
        // a 0.18 high obstacle comes to rest on top of it, and nothing of it below the top ever crosses the obstacle's face.
        [Test]
        public void AFallIntoATallObstacle_NeverPassesThroughIt()
        {
            var layout = new BoardLayout(5, 5, new[] { new BeltCell(C4, PieceKind.Straight, Side.South, Side.North) }, null, null);
            var edge = new Vector2(3f, 4.5f);
            ParcelDrop drop = ParcelDrop.IntoObstacle(ParcelPath.ToEdge(layout, C4), edge, Vector2.up, 0.251f, 1.54f, 0f, 0.18f);
            var box = new Vector3(0.251f, 0.472f, 0.251f);
            DropPose pose = default(DropPose);
            for (float t = 0f; t <= drop.Duration; t += 0.005f)
            {
                pose = drop.At(t);
                for (int x = -1; x <= 1; x += 2)
                    for (int z = -1; z <= 1; z += 2)
                        for (int k = 0; k <= 20; k++) // up each vertical edge
                        {
                            Vector3 p = pose.Position + pose.Tilt * new Vector3(x * box.x, box.y * k / 20f, z * box.z);
                            Assert.IsFalse(p.z > edge.y + 0.001f && p.y < 0.179f, "through the face at " + t + " " + p.ToString("F3"));
                        }
            }
            Assert.AreEqual(90f, Quaternion.Angle(Quaternion.identity, pose.Tilt), 0.01f);
            Assert.Greater((pose.Position + pose.Tilt * new Vector3(0f, 0.472f, 0.251f)).z, edge.y + 0.2f, "lies over the top");
        }

        // ---------- Every way Level 02 can go wrong ----------

        private sealed class Choice
        {
            public PieceKind Kind;
            public Side Entry, Exit;
        }

        private static List<Choice> Choices()
        {
            var choices = new List<Choice> { null };
            foreach (PieceKind kind in new[] { PieceKind.Straight, PieceKind.Corner })
                for (int a = 0; a < 4; a++)
                    for (int b = 0; b < 4; b++)
                        if (PlacedPiece.IsValid(kind, (Side)a, (Side)b)) choices.Add(new Choice { Kind = kind, Entry = (Side)a, Exit = (Side)b });
            return choices;
        }

        // One buildable layout for each different thing the parcel can end up doing, and the number of layouts that win.
        private static Dictionary<string, Choice[]> Situations(out int winners)
        {
            var cells = new[] { C1, C2, C3, C4 };
            List<Choice> choices = Choices();
            var found = new Dictionary<string, Choice[]>();
            winners = 0;
            int n = choices.Count;
            for (int code = 0; code < n * n * n * n; code++)
            {
                var pieces = new[] { choices[code % n], choices[code / n % n], choices[code / n / n % n], choices[code / n / n / n] };
                if (pieces.Count(p => p != null && p.Kind == PieceKind.Straight) > 2) continue;
                if (pieces.Count(p => p != null && p.Kind == PieceKind.Corner) > 2) continue;
                var plan = new BuildPlan(Level02_FirstTurn.CreateSetup());
                for (int i = 0; i < 4; i++)
                    if (pieces[i] != null) plan.TryPlace(cells[i], pieces[i].Kind, pieces[i].Entry, pieces[i].Exit);
                var run = new RunSession(Level02_FirstTurn.CreateStartState(plan.ToLayout()));
                var way = new System.Text.StringBuilder();
                for (int step = 0; run.State == RunState.Running && step < 30; step++)
                {
                    foreach (ParcelMove move in run.Step().Moves)
                    {
                        BeltCell belt = run.CurrentState.Layout.GetBelt(move.To);
                        way.Append(move.To).Append(belt == null ? "" : belt.Kind + " " + belt.Entry + belt.Exit).Append(';');
                    }
                }
                if (run.State == RunState.Won) { winners++; continue; }
                Assert.AreEqual(RunState.Failed, run.State, "a run always ends");
                Assert.AreEqual(OutcomeKind.RouteError, run.LastResult.Outcome);
                GridPos target = run.LastResult.Target.Value;
                BeltCell blocking = run.CurrentState.Layout.InBounds(target) ? run.CurrentState.Layout.GetBelt(target) : null;
                way.Append('>').Append(target).Append(blocking == null ? "" : blocking.Kind + " " + blocking.Entry + blocking.Exit);
                if (!found.ContainsKey(way.ToString())) found[way.ToString()] = pieces;
            }
            return found;
        }

        [Test]
        public void OnlyTheDesignedRouteWins()
        {
            int winners;
            Situations(out winners);
            Assert.AreEqual(1, winners);
        }

        [Test, Timeout(600000)]
        public void EveryWayOfLosingTheParcel_FallsWithoutCuttingAnything_OrSinkingThroughTheFloor()
        {
            Wire();
            int winners;
            Dictionary<string, Choice[]> situations = Situations(out winners);
            var cells = new[] { C1, C2, C3, C4 };
            var fixedThings = new List<Vector3>();
            AddTriangles(_scanner, fixedThings);
            AddTriangles(_receiver, fixedThings);
            AddTriangles(_scene.GetRootGameObjects().Single(r => r.name == "PARCEL SOURCE MACHINE").transform, fixedThings);
            foreach (Transform side in _board.Find("Environment"))
                if (side.name.StartsWith("Rim_") && side.gameObject.activeSelf) AddTriangles(side, fixedThings);
            Bounds box = LocalArt();
            box.Expand(-0.004f);
            var problems = new List<string>();
            List<Bounds> fixedBounds = TriangleBounds(fixedThings);

            foreach (KeyValuePair<string, Choice[]> situation in situations)
            {
                _run.StopToPlan();
                _session.Reset();
                for (int i = 0; i < 4; i++)
                {
                    Choice piece = situation.Value[i];
                    if (piece != null) Put(piece.Kind == PieceKind.Corner ? PlanTool.Corner : PlanTool.Straight, cells[i], piece.Entry, piece.Exit);
                }
                var belts = new List<Vector3>();
                AddTriangles(_board.Find("PlayerBelts"), belts);
                List<Bounds> beltBounds = TriangleBounds(belts);

                _run.StartRun();
                Vector3 at = _art.position;
                string problem = null;
                for (int i = 0; i < 1500 && !_run.ResultVisible && problem == null; i++)
                {
                    _run.Advance(0.012f);
                    if (Vector3.Distance(at, _art.position) > 0.06f) problem = "jumps";
                    at = _art.position;
                    Bounds now = ArtWorldBounds();
                    if (now.min.y < Floor - 0.003f) problem = "sinks to " + now.min.y.ToString("F3");
                    Matrix4x4 toParcel = _art.worldToLocalMatrix;
                    if (problem == null) problem = Cut(box, toParcel, now, fixedThings, fixedBounds);
                    if (problem == null) problem = Cut(box, toParcel, now, belts, beltBounds);
                    if (problem != null) problem += " with the parcel at " + at.ToString("F3");
                }
                if (problem == null && !_run.ResultVisible) problem = "never ends";
                if (problem == null && _run.Session.State != RunState.Failed) problem = "did not fail";
                if (problem != null) problems.Add(situation.Key + " : " + problem);
            }
            TestContext.WriteLine(situations.Count + " different failures");
            Assert.Greater(situations.Count, 20);
            Assert.IsEmpty(problems, problems.Count + " of " + situations.Count + "\n" + string.Join("\n", problems));
        }

        private static List<Bounds> TriangleBounds(List<Vector3> corners)
        {
            var all = new List<Bounds>(corners.Count / 3);
            for (int t = 0; t < corners.Count; t += 3)
            {
                var bounds = new Bounds(corners[t], Vector3.zero);
                bounds.Encapsulate(corners[t + 1]);
                bounds.Encapsulate(corners[t + 2]);
                all.Add(bounds);
            }
            return all;
        }

        // Only triangles near the parcel are put through the exact test.
        private static string Cut(Bounds box, Matrix4x4 toParcel, Bounds parcel, List<Vector3> corners, List<Bounds> bounds)
        {
            for (int i = 0; i < bounds.Count; i++)
            {
                if (!parcel.Intersects(bounds[i])) continue;
                Vector3 a = corners[i * 3], b = corners[i * 3 + 1], c = corners[i * 3 + 2];
                if (Overlaps(box, toParcel.MultiplyPoint3x4(a), toParcel.MultiplyPoint3x4(b), toParcel.MultiplyPoint3x4(c)))
                    return "cuts geometry near " + ((a + b + c) / 3f).ToString("F3");
            }
            return null;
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

        // ---------- The fall's lifecycle ----------

        private void TwoPiecesAndFalling(float into)
        {
            Wire();
            Put(PlanTool.Straight, C1, Side.West, Side.East);
            Put(PlanTool.Corner, C2, Side.West, Side.North);
            _run.StartRun();
            for (int i = 0; i < 800 && !_run.IsFalling; i++) _run.Advance(0.01f);
            Assert.IsTrue(_run.IsFalling);
            Advance(into);
            Assert.IsTrue(_run.IsFalling);
            Assert.IsFalse(_run.ResultVisible, "no panel before the parcel has landed");
            Assert.IsTrue(_belt.IsRunning);
        }

        [Test]
        public void Pause_FreezesTheFall_AndResumeCarriesOn()
        {
            TwoPiecesAndFalling(0.45f);
            Vector3 held = _art.position;
            Quaternion tipped = _art.rotation;
            Assert.Greater(Vector3.Angle(Vector3.up, _art.up), 3f, "in mid fall");
            Assert.IsTrue(_run.CanPause);
            _run.TogglePause();
            Assert.IsTrue(_run.IsPaused);
            Assert.IsTrue(_belt.IsPaused);
            Advance(3f);
            Assert.AreEqual(held, _art.position);
            Assert.AreEqual(tipped, _art.rotation);
            Assert.IsFalse(_run.ResultVisible);
            _run.TogglePause();
            _run.Advance(0.01f);
            Assert.AreNotEqual(tipped, _art.rotation);
            Assert.Less(Vector3.Distance(held, _art.position), 0.05f);
            Advance(2f);
            Assert.IsTrue(_run.ResultVisible);
            Assert.IsFalse(_run.CanPause);
        }

        [TestCase(0.2f)]
        [TestCase(0.6f)]
        public void Stop_DuringTheFall_ResetsToTheSource_AndKeepsTheRoute(float into)
        {
            TwoPiecesAndFalling(into);
            _run.StopToPlan();
            AssertBackAtTheSource();
        }

        private void AssertBackAtTheSource()
        {
            Assert.AreEqual(PlayMode.Plan, _run.Mode);
            Assert.IsFalse(_run.ParcelLost);
            Assert.AreEqual(new Vector3(0f, 0f, 2f), _parcel.position);
            Assert.AreEqual(Quaternion.identity, _parcel.rotation);
            Assert.AreEqual(0.63f, _art.position.x, 1e-3f);
            Assert.AreEqual("GRR", Lamps());
            Assert.IsTrue(_belt.IsStopped);
            Assert.AreEqual(2, _session.Plan.PlacedCount);
            Assert.AreEqual(1, _session.Plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(1, _session.Plan.GetRemaining(PieceKind.Corner));
            Assert.AreEqual(Side.North, _session.Plan.GetPiece(C2).Exit);
        }

        [Test]
        public void ResultPanel_TryAgainRepeatsTheAttempt_AndEditRouteReturnsToThePlan()
        {
            Wire();
            PlanHud hud = PlanHud.Create(_session, _run, Level02_FirstTurn.LevelTitle, Level02_FirstTurn.Description, true);
            _made.Add(hud.gameObject);
            Transform panel = hud.transform.Find("SafeArea/ResultPanel");
            Put(PlanTool.Straight, C1, Side.West, Side.East);
            Put(PlanTool.Corner, C2, Side.West, Side.North);

            RunUntilResult();
            Assert.IsTrue(panel.gameObject.activeSelf);
            Assert.AreEqual("PARCEL LOST!", panel.Find("ResultTitle").GetComponent<Text>().text);
            Assert.AreEqual("Your conveyor route is incomplete.", panel.Find("ResultBody").GetComponent<Text>().text);
            Assert.AreEqual("TRY AGAIN", panel.Find("RunAgainButton/Label").GetComponent<Text>().text);
            Assert.AreEqual("EDIT ROUTE", panel.Find("EditRouteButton/Label").GetComponent<Text>().text);
            Vector3 lay = _art.position;
            Quaternion how = _art.rotation;
            Advance(2f);
            Assert.AreEqual(lay, _art.position, "stays where it fell");

            panel.Find("RunAgainButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(panel.gameObject.activeSelf);
            Assert.AreEqual(PlayMode.Run, _run.Mode);
            Assert.AreEqual(1, _run.Session.Ticks, "from the start: one tick in");
            Assert.AreEqual(0.63f, _art.position.x, 1e-3f);
            Assert.AreEqual(2, _session.Plan.PlacedCount);
            Advance(6f);
            Assert.Less(Vector3.Distance(lay, _art.position), 1e-4f);
            Assert.Less(Quaternion.Angle(how, _art.rotation), 0.05f);

            panel.Find("EditRouteButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(panel.gameObject.activeSelf);
            AssertBackAtTheSource();
        }

        [Test]
        public void WhileFalling_TheHudOffersPauseAndResume()
        {
            Wire();
            PlanHud hud = PlanHud.Create(_session, _run, Level02_FirstTurn.LevelTitle, Level02_FirstTurn.Description, true);
            _made.Add(hud.gameObject);
            _run.StartRun();
            Button pause = hud.transform.Find("SafeArea/Tray/RunRow/PauseButton").GetComponent<Button>();
            Assert.IsTrue(pause.interactable);
            pause.onClick.Invoke();
            Assert.AreEqual("RESUME", pause.GetComponentInChildren<Text>().text);
            pause.onClick.Invoke();
            Assert.AreEqual("PAUSE", pause.GetComponentInChildren<Text>().text);
        }

        [Test]
        public void Level01_StillShowsItsRouteErrorAtOnce_WithoutAFall()
        {
            Scene other = EditorSceneManager.OpenPreviewScene(Level01Scene);
            try
            {
                Transform board = Roots(other)["CargoFlowPrototype"];
                var session = new PlanSession(Level01PlanFactory.CreatePlan());
                var view = board.gameObject.AddComponent<PlanBoardView>();
                view.Init(session, board, null, null, null, board.GetComponent<ConveyorVisualSet>(), board.GetComponent<BoardPresentationStyle>());
                var input = board.gameObject.AddComponent<PlanInputController>();
                var run = board.gameObject.AddComponent<RunController>();
                run.Init(session, view, input, board, null, new[] { Level01PlanFactory.ParcelId });
                session.SelectTool(PlanTool.Straight);
                Assert.IsNull(board.Find("PlacementPreview"), "no ghost on Level 01");
                PlanHud hud = PlanHud.Create(session, run, "one", "two", true);
                _made.Add(hud.gameObject);
                run.StartRun();
                Assert.IsTrue(run.ResultVisible);
                Assert.IsFalse(run.ParcelLost);
                Assert.IsFalse(run.CanPause);
                Assert.AreEqual("ROUTE ERROR", hud.transform.Find("SafeArea/ResultPanel/ResultTitle").GetComponent<Text>().text);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(other);
            }
        }
    }
}
