using System.Collections.Generic;
using System.Linq;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using CargoFlow.Visuals;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using PlayMode = CargoFlow.Gameplay.PlayMode;

namespace CargoFlow.Tests
{
    /// <summary>Level 02's corner bracket marks and the editing of placed pieces as drawn in the saved scene.</summary>
    public partial class Level02SceneTests
    {
        private Transform Marks => _board.Find("PlayerHighlights");

        private Transform SelectionMarker => Marks.Find("SelectionMarker");

        private static Renderer Deck(Transform tile)
        {
            return tile.GetComponentsInChildren<Renderer>().Single(r => r.name.EndsWith("BeltTop"));
        }

        private static bool Tinted(Transform tile)
        {
            var block = new MaterialPropertyBlock();
            Renderer deck = Deck(tile);
            deck.GetPropertyBlock(block);
            return block.HasColor("_BaseColor");
        }

        // Four separate L shapes: two short bars at each corner of a square of this reach, with the sides left open.
        private static void AssertFourBrackets(Transform marks, float reach)
        {
            Renderer[] bars = marks.GetComponentsInChildren<Renderer>(true);
            Assert.AreEqual(8, bars.Length);
            var corners = new Dictionary<string, int>();
            foreach (Renderer bar in bars)
            {
                Vector3 at = bar.transform.position - marks.position, size = bar.transform.lossyScale;
                Assert.Less(Mathf.Max(size.x, size.z), 0.3f * 2f * reach, "no side is closed");
                Assert.Greater(Mathf.Abs(at.x), 0.2f);
                Assert.Greater(Mathf.Abs(at.z), 0.2f);
                Assert.LessOrEqual(Mathf.Abs(at.x) + size.x * 0.5f, 0.5f, "inside its own cell");
                Assert.LessOrEqual(Mathf.Abs(at.z) + size.z * 0.5f, 0.5f, "inside its own cell");
                string corner = Mathf.Sign(at.x) + " " + Mathf.Sign(at.z);
                int count;
                corners.TryGetValue(corner, out count);
                corners[corner] = count + 1;
            }
            CollectionAssert.AreEqual(new[] { 2, 2, 2, 2 }, corners.Values);
            for (int i = 0; i < bars.Length; i++)
                for (int j = i + 1; j < bars.Length; j++)
                {
                    Bounds a = bars[i].bounds, b = bars[j].bounds;
                    a.Expand(-0.001f);
                    Assert.IsFalse(a.Intersects(b), "bars do not overlap, so they cannot flicker");
                }
        }

        [Test]
        public void BuildableCells_AreMarkedOnlyByFourCornerBrackets()
        {
            Wire(Style);
            var buildable = new[] { C1, C2, C3, C4 };
            foreach (PlanTool tool in new[] { PlanTool.None, PlanTool.Straight, PlanTool.Corner })
            {
                _session.SelectTool(tool);
                Assert.IsFalse(Marks.Cast<Transform>().Any(t => t.name.StartsWith("Highlight_")), "no outlines exist");
                CollectionAssert.AreEquivalent(buildable.Select(c => "Ticks_" + c.X + "_" + c.Y),
                    Marks.Cast<Transform>().Where(t => t.name.StartsWith("Ticks_")).Select(t => t.name));
                foreach (GridPos cell in buildable)
                {
                    Transform ticks = Marks.Find("Ticks_" + cell.X + "_" + cell.Y);
                    bool focused = _view.PreviewCell == cell;
                    Assert.AreEqual(!focused, ticks.gameObject.activeSelf, tool + " " + cell);
                    Assert.AreEqual(new Vector3(cell.X, 0f, cell.Y), ticks.position);
                    AssertFourBrackets(ticks, 0.45f);
                    Assert.AreSame(Style.MarkerMaterial, ticks.GetComponentInChildren<Renderer>(true).sharedMaterial);
                }
                if (tool == PlanTool.None) continue;
                Transform focus = Marks.Find("PointerMarker");
                Assert.IsTrue(focus.gameObject.activeSelf, "the previewed cell has the bolder brackets");
                Assert.AreEqual(C1.X, focus.position.x, 1e-4f);
                AssertFourBrackets(focus, 0.45f);
            }
            Assert.IsFalse(SelectionMarker.gameObject.activeSelf);
            _run.StartRun();
            Assert.IsFalse(Marks.GetComponentsInChildren<Renderer>().Any(), "nothing is marked in a run");
        }

        [Test]
        public void TheGhost_AddsNoBeltDriver_AndLeavesTheSharedBeltMaterialAlone()
        {
            Wire(Style);
            ConveyorVisualSet visuals = _board.GetComponent<ConveyorVisualSet>();
            Material shared = Deck(Tile(2, 2)).sharedMaterial;
            Color colour = shared.GetColor("_BaseColor");
            Vector2 scale = shared.GetTextureScale("_BaseMap"), offset = shared.GetTextureOffset("_BaseMap");
            foreach (PlanTool tool in new[] { PlanTool.Straight, PlanTool.Corner })
            {
                _session.SelectTool(tool);
                _view.SetPointedCell(C2);
                Assert.IsEmpty(_board.Find("PlacementPreview").GetComponentsInChildren<CF_BeltScrollDriver>(true));
                Assert.IsEmpty(Ghost().GetComponentsInChildren<MonoBehaviour>(true));
                foreach (Renderer renderer in Ghost().GetComponentsInChildren<Renderer>())
                    foreach (Material material in renderer.sharedMaterials) Assert.AreSame(Style.GhostMaterial, material);
            }
            Assert.AreEqual(colour, shared.GetColor("_BaseColor"));
            Assert.AreEqual(scale, shared.GetTextureScale("_BaseMap"));
            Assert.AreEqual(offset, shared.GetTextureOffset("_BaseMap"));
        }

        [Test]
        public void ASelectedPiece_IsBracketedAndTinted_WithNoCopyOverIt()
        {
            Wire(Style);
            Put(PlanTool.Straight, C1, Side.West, Side.East);
            Put(PlanTool.Corner, C2, Side.West, Side.North);
            _session.SelectTool(PlanTool.Straight);
            Material[] before = Tile(1, 2).GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials).ToArray();

            foreach (GridPos cell in new[] { C1, C2, C1 })
            {
                _view.SetPointedCell(cell);
                _session.Tap(cell);
                GridPos other = cell == C1 ? C2 : C1;
                Assert.IsNull(_view.PreviewCell);
                Assert.AreEqual(0, _board.Find("PlacementPreview").childCount, "no ghost over the real piece");
                Assert.IsTrue(SelectionMarker.gameObject.activeSelf);
                Assert.AreEqual(new Vector3(cell.X, 0.08f, cell.Y), SelectionMarker.position);
                AssertFourBrackets(SelectionMarker, 0.46f);
                float belt = _view.BeltTop(cell);
                foreach (Renderer bar in SelectionMarker.GetComponentsInChildren<Renderer>())
                {
                    Assert.Greater(bar.bounds.min.y, belt + 0.005f, "above the rails");
                    Assert.AreSame(Style.SelectionMaterial, bar.sharedMaterial);
                }
                Assert.IsTrue(Tinted(Tile(cell.X, cell.Y)));
                Assert.IsFalse(Tinted(Tile(other.X, other.Y)), "only the selected piece");
                Assert.IsFalse(Tinted(Tile(2, 2)));
                Assert.IsFalse(Marks.Find("PointerMarker").gameObject.activeSelf, "one set of brackets on it");
                Assert.AreEqual(2, _board.Find("PlayerBelts").childCount - 1);
            }
            CollectionAssert.AreEqual(before, Tile(1, 2).GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials).ToArray(),
                "the tint makes no material instances");

            _view.SetPointedCell(C3);
            _session.Tap(C3);
            Assert.IsFalse(SelectionMarker.gameObject.activeSelf);
            Assert.IsFalse(Tinted(Tile(1, 2)));
            Assert.AreEqual(C3, _view.PreviewCell, "back to placing, with the preview where the finger was");
        }

        [Test]
        public void RotatingTheSelectedPiece_TurnsTheRealModel_InStepWithItsPorts()
        {
            Wire(Style);
            Put(PlanTool.Straight, C1, Side.West, Side.East);
            Put(PlanTool.Corner, C2, Side.West, Side.North);
            _session.Tap(C2);
            for (int i = 0; i < 8; i++)
            {
                _session.Rotate();
                PlacedPiece piece = _session.Plan.GetPiece(C2);
                float yaw;
                bool reversed;
                CornerBeltVisual.TryGetPlacement(piece.Entry, piece.Exit, out yaw, out reversed);
                Transform tile = Tile(3, 2);
                Assert.AreEqual("PF_CF_Corner90", tile.name);
                Assert.AreEqual(0f, Mathf.DeltaAngle(yaw, tile.eulerAngles.y), 0.01f);
                Assert.AreEqual(0f, Deck(tile).bounds.max.y, 0.0005f);
                var block = new MaterialPropertyBlock();
                Deck(tile).GetPropertyBlock(block);
                float shift = BeltPhase.Shift(BeltPhase.EntryDistances(_session.Plan)[C2], PieceKind.Corner);
                Vector2 scale = Deck(tile).sharedMaterial.GetTextureScale("_BaseMap");
                Vector4 st = block.GetVector("_BaseMap_ST");
                if (reversed || shift != 0f)
                {
                    Assert.AreEqual(reversed ? -scale.x : scale.x, st.x, 1e-4f, "chevrons read the way it travels");
                    Assert.AreEqual((reversed ? 1f : 0f) + shift, st.z, 1e-4f, "and stay in step with the belt before it");
                }
                Assert.IsTrue(Tinted(tile));
            }
            _session.Tap(C1);
            for (int i = 0; i < 4; i++)
            {
                _session.Rotate();
                Side exit = _session.Plan.GetPiece(C1).Exit;
                Assert.AreEqual(0f, Mathf.DeltaAngle(((int)exit + 3) % 4 * 90f, Tile(1, 2).eulerAngles.y), 0.01f);
                Assert.AreEqual(0f, Deck(Tile(1, 2)).bounds.max.y, 0.0005f);
                bool takes = exit == Side.East || exit == Side.West;
                Assert.AreEqual(takes ? 0f : 0.019f, _art.position.y, 0.002f, "the waiting parcel stands on a rail laid across");
            }
        }

        [Test]
        public void ARouteBuiltWrong_CanBeEditedIntoTheWinningOne()
        {
            Wire(Style);
            Put(PlanTool.Straight, C1, Side.North, Side.South);
            Put(PlanTool.Corner, C2, Side.East, Side.South);
            Put(PlanTool.Straight, C3, Side.West, Side.East);
            Put(PlanTool.Corner, C4, Side.West, Side.North);
            var wanted = new Dictionary<GridPos, string>
            {
                { C1, "West>East" }, { C2, "West>North" }, { C3, "South>North" }, { C4, "South>East" }
            };
            foreach (KeyValuePair<GridPos, string> target in wanted)
            {
                Assert.AreEqual(TapOutcome.Selected, _session.Tap(target.Key));
                for (int i = 0; i < 8 && _session.Plan.GetPiece(target.Key).Entry + ">" + _session.Plan.GetPiece(target.Key).Exit != target.Value; i++)
                    _session.Rotate();
                Assert.AreEqual(target.Value, _session.Plan.GetPiece(target.Key).Entry + ">" + _session.Plan.GetPiece(target.Key).Exit);
            }
            Assert.AreEqual(0, _session.Plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(0, _session.Plan.GetRemaining(PieceKind.Corner));

            _run.StartRun(); // still selected: running ends the editing
            Assert.IsNull(_session.SelectedPiece);
            Assert.IsFalse(SelectionMarker.gameObject.activeSelf);
            Assert.IsFalse(Tinted(Tile(3, 4)));
            Advance(6f);
            Assert.AreEqual(RunState.Won, _run.Session.State);
            Assert.AreEqual(6, _run.Session.Ticks);
            _run.StopToPlan();
            Assert.IsNull(_session.SelectedPiece);
            Assert.AreEqual(TapOutcome.Selected, _session.Tap(C2), "and it can be edited again");
        }

        [Test]
        public void TheHud_SaysWhenRotateAndUndoActOnTheSelectedPiece()
        {
            Wire(Style);
            PlanHud hud = PlanHud.Create(_session, _run, Level02_FirstTurn.LevelTitle, Level02_FirstTurn.Description, true);
            _made.Add(hud.gameObject);
            Transform row = hud.transform.Find("SafeArea/Tray/PlanRow");
            System.Func<string, string> label = name => row.Find(name + "/Label").GetComponent<Text>().text;
            System.Action<string> press = name => row.Find(name).GetComponent<Button>().onClick.Invoke();
            Put(PlanTool.Straight, C1, Side.West, Side.East);
            Put(PlanTool.Corner, C2, Side.West, Side.North);
            Put(PlanTool.Straight, C3, Side.South, Side.North);
            _session.SelectTool(PlanTool.None);
            Assert.IsFalse(row.Find("RotateButton").gameObject.activeSelf);
            Assert.AreEqual("UNDO", label("UndoButton"));

            _session.Tap(C1);
            Assert.IsTrue(row.Find("RotateButton").gameObject.activeSelf, "offered for the piece even with no tool");
            Assert.AreEqual("ROTATE PIECE", label("RotateButton"));
            Assert.AreEqual("REMOVE", label("UndoButton"));
            Assert.AreEqual(Side.West, _session.Plan.GetPiece(C1).Entry);
            press("RotateButton");
            Assert.AreEqual(Side.North, _session.Plan.GetPiece(C1).Entry, "rotate turns the chosen piece");
            Assert.AreEqual(Side.South, _session.Plan.GetPiece(C1).Exit);
            press("StraightButton");
            Assert.AreEqual("UNDO", label("UndoButton"));
            Assert.IsTrue(HudAssert.Selected(hud, "StraightButton"));

            _session.Tap(C1);
            Assert.IsFalse(HudAssert.Selected(hud, "StraightButton"), "editing, not placing");
            press("UndoButton");
            Assert.IsNull(_board.Find("PlayerBelts/Belt_1_2"));
            Assert.IsNotNull(_board.Find("PlayerBelts/Belt_3_3"), "not the last one placed");
            Assert.AreEqual("UNDO", label("UndoButton"));
            HudAssert.Tile(hud, PlanTool.Straight, "StraightButton", "STRAIGHT", 1);
            press("UndoButton");
            Assert.IsNotNull(_board.Find("PlayerBelts/Belt_1_2"), "ordinary undo brings the removed piece back");
            press("ResetButton");
            Assert.AreEqual(1, _board.Find("PlayerBelts").childCount);
        }
    }
}
