using System.Linq;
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
    /// <summary>
    /// Levels 05–08: each is solved by its intended plan through the real planning and run code, the obvious wrong plans
    /// fail, and each scene is dressed for its level (machines where the data puts them, an object for every parcel).
    /// </summary>
    public sealed class ChapterLevelsTests
    {
        private const string A = PackageCatalogue.A, B = PackageCatalogue.B;

        // ---------- Level 05: Two Doors ----------

        internal static BuildPlan TwoDoors(bool withDiverter = true)
        {
            var plan = Level05_TwoDoors.Definition().CreatePlan();
            Place(plan, 1, 2, PieceKind.Straight, Side.West, Side.East);
            if (withDiverter) Place(plan, 3, 2, PieceKind.Diverter, Side.West, Side.East);
            else Place(plan, 3, 2, PieceKind.Corner, Side.West, Side.South);
            if (withDiverter) Place(plan, 3, 1, PieceKind.Corner, Side.North, Side.East);
            return plan;
        }

        [Test]
        public void TwoDoors_TheDiverterSendsTheBParcelToTheBDoor()
        {
            RunSession run = Run(Level05_TwoDoors.Definition(), TwoDoors());
            Assert.AreEqual(RunState.Won, run.State, Describe(run));
            Assert.AreEqual(Level05_TwoDoors.LowerDockCell, run.CurrentState.Parcels.Single().Position, "delivered at the lower, B, door");
        }

        [Test]
        public void TwoDoors_OneCornerCannotMakeBothTurns()
        {
            BuildPlan plan = TwoDoors(false);
            Assert.AreEqual(0, plan.GetRemaining(PieceKind.Corner), "the only corner is used for the first turn");
            Assert.AreNotEqual(PlanResult.Ok, plan.TryPlace(new GridPos(3, 1), PieceKind.Corner, Side.North, Side.East));
            Assert.AreEqual(RunState.Failed, Run(Level05_TwoDoors.Definition(), plan).State);
        }

        // ---------- Level 06: Side Road ----------

        internal static BuildPlan SideRoad(bool withMerger = true)
        {
            var plan = Level06_SideRoad.Definition().CreatePlan();
            Place(plan, 1, 3, PieceKind.Straight, Side.West, Side.East);
            Place(plan, 3, 3, PieceKind.Straight, Side.East, Side.West);
            if (withMerger) Place(plan, 2, 3, PieceKind.Merger, Side.North, Side.South);
            else Place(plan, 2, 3, PieceKind.Corner, Side.West, Side.South);
            Place(plan, 2, 1, PieceKind.Straight, Side.North, Side.South);
            if (withMerger) Place(plan, 2, 0, PieceKind.Corner, Side.North, Side.East);
            return plan;
        }

        [Test]
        public void SideRoad_TheMergerLetsBothLinesThrough_AndBothParcelsAreDelivered()
        {
            RunSession run = Run(Level06_SideRoad.Definition(), SideRoad());
            Assert.AreEqual(RunState.Won, run.State, Describe(run));
            Assert.IsTrue(run.CurrentState.Parcels.All(p => p.Position == Level06_SideRoad.DockCell), "both in the one receiver");
        }

        [Test]
        public void SideRoad_WithoutTheMerger_TheOtherLineIsStuck()
        {
            Assert.AreEqual(RunState.Failed, Run(Level06_SideRoad.Definition(), SideRoad(false)).State);
        }

        // ---------- Level 07: Sort It Out ----------

        internal static BuildPlan SortItOut(bool sortB = true)
        {
            var plan = Level07_SortItOut.Definition().CreatePlan();
            Place(plan, 1, 2, PieceKind.Straight, Side.West, Side.East);
            Place(plan, 3, 2, PieceKind.Diverter, Side.West, Side.East);
            Place(plan, 3, 3, PieceKind.Straight, Side.South, Side.North);
            Place(plan, 3, 4, PieceKind.Corner, Side.South, Side.East);
            Place(plan, 3, 1, PieceKind.Straight, Side.North, Side.South);
            Place(plan, 3, 0, PieceKind.Corner, Side.North, Side.East);
            if (sortB) Assert.AreEqual(PlanResult.Ok, plan.TrySetSort(Level07_SortItOut.DiverterCell, B, SortTurn.Right));
            return plan;
        }

        [Test]
        public void SortItOut_IsSolvedBySendingBRight_EveryParcelReachesItsLettersReceiver()
        {
            RunSession run = Run(Level07_SortItOut.Definition(), SortItOut());
            Assert.AreEqual(RunState.Won, run.State, Describe(run));
            foreach (ParcelState parcel in run.CurrentState.Parcels)
                Assert.AreEqual(parcel.PackageTypeId == A ? Level07_SortItOut.ADockCell : Level07_SortItOut.BDockCell, parcel.Position, parcel.Id);
        }

        [Test]
        public void SortItOut_TheDiverterStartsSendingEverythingLeft_SoTheFirstBIsRefused()
        {
            BuildPlan plan = SortItOut(false);
            Assert.AreEqual(SortTurn.Left, plan.GetBelt(Level07_SortItOut.DiverterCell).Sort.TurnFor(B), "every type starts LEFT");
            Assert.AreEqual(RunState.Failed, Run(Level07_SortItOut.Definition(), plan).State);
        }

        // ---------- Level 08: Rush Hour ----------

        internal static BuildPlan RushHour(bool sortA = true)
        {
            var plan = Level08_RushHour.Definition().CreatePlan();
            Place(plan, 1, 3, PieceKind.Straight, Side.West, Side.East);
            Place(plan, 3, 3, PieceKind.Straight, Side.East, Side.West);
            Place(plan, 2, 3, PieceKind.Merger, Side.North, Side.South);
            Place(plan, 2, 1, PieceKind.Diverter, Side.North, Side.South);
            Place(plan, 1, 1, PieceKind.Straight, Side.East, Side.West);
            Place(plan, 3, 1, PieceKind.Straight, Side.West, Side.East);
            if (sortA) Assert.AreEqual(PlanResult.Ok, plan.TrySetSort(Level08_RushHour.DiverterCell, A, SortTurn.Right));
            return plan;
        }

        [Test]
        public void RushHour_MergeThenSort_DeliversAllFourToTheirLetters()
        {
            RunSession run = Run(Level08_RushHour.Definition(), RushHour());
            Assert.AreEqual(RunState.Won, run.State, Describe(run));
            Assert.AreEqual(4, run.CurrentState.Parcels.Count);
            foreach (ParcelState parcel in run.CurrentState.Parcels)
                Assert.AreEqual(parcel.PackageTypeId == A ? Level08_RushHour.ADockCell : Level08_RushHour.BDockCell, parcel.Position, parcel.Id);
        }

        [Test]
        public void RushHour_WithoutChangingTheRule_TheAsGoToTheBDoorAndTheRunFails()
        {
            Assert.AreEqual(RunState.Failed, Run(Level08_RushHour.Definition(), RushHour(false)).State);
        }

        // ---------- the journey and the scenes ----------

        [Test]
        public void TheChapterHasEightLevels_EachNewOneTeachingOnePiece()
        {
            Assert.AreEqual(8, LevelCatalogue.Levels.Count(e => e.Chapter == 1), "chapter 1 has eight levels");
            Assert.AreEqual(1, Level05_TwoDoors.Definition().CreatePlan().GetRemaining(PieceKind.Diverter));
            Assert.AreEqual(1, Level06_SideRoad.Definition().CreatePlan().GetRemaining(PieceKind.Merger));
            Assert.IsEmpty(Level05_TwoDoors.CreateSetup().PackageTypes, "the first diverter does not sort yet");
            CollectionAssert.AreEquivalent(new[] { A, B }, Level07_SortItOut.CreateSetup().PackageTypes, "Level 07 sorts");
            foreach (LevelCatalogue.Entry entry in LevelCatalogue.Levels)
                Assert.AreEqual(LevelDefinition.Of(entry.Level).Id, entry.Id);
        }

        /// <summary>Every level whose scene the level builder makes: chapter 1's last four and every authored level.</summary>
        public static System.Collections.Generic.IEnumerable<LevelId> BuiltLevels =>
            new[] { LevelId.Level05TwoDoors, LevelId.Level06SideRoad, LevelId.Level07SortItOut, LevelId.Level08RushHour }
                .Concat(AuthoredLevels.Specs.Select(s => s.Level));

        [TestCaseSource(nameof(BuiltLevels))]
        public void Scene_IsDressedForItsLevel(LevelId level)
        {
            LevelDefinition definition = LevelDefinition.Of(level);
            BuildPlan plan = definition.CreatePlan();
            BoardState start = definition.CreateStartState(plan.ToLayout());
            string scenePath = EditorBuildSettings.scenes.Select(s => s.path)
                .Single(p => System.IO.Path.GetFileNameWithoutExtension(p) == LevelCatalogue.Levels.Single(e => e.Level == level).Scene);
            Scene scene = EditorSceneManager.OpenPreviewScene(scenePath);
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                GameObject board = roots.Single(r => r.name == "CargoFlowPrototype");
                Assert.AreEqual(level, board.GetComponent<LevelSelection>().Level);
                Assert.IsNull(board.GetComponent<DiverterTestBench>());

                // a source machine on every source, turned to send its parcels the level's way
                var machines = roots.Where(r => r.activeSelf && r.name.StartsWith("PARCEL SOURCE MACHINE")).ToList();
                Assert.AreEqual(plan.Setup.Sources.Count, machines.Count, "one machine per source");
                foreach (SourceConfig source in plan.Setup.Sources)
                {
                    GameObject m = machines.SingleOrDefault(g => Near(g.transform.position, source.Position, 0.05f));
                    Assert.IsNotNull(m, "a machine on " + source.Position);
                    Vector3 way = m.transform.right; // modelled sending East
                    Assert.Greater(Vector3.Dot(way, Way(source.Output)), 0.99f, "turned to send " + source.Output);
                }

                // a receiver on every dock, open to its entry
                var receivers = roots.Where(r => r.activeSelf && r.name.StartsWith("CF_DestinationReceiver_v001")).ToList();
                Assert.AreEqual(plan.Setup.Docks.Count, receivers.Count, "one receiver per dock");
                foreach (DockConfig dock in plan.Setup.Docks)
                {
                    GameObject r = receivers.SingleOrDefault(g => Near(g.transform.position, dock.Position, 0.05f));
                    Assert.IsNotNull(r, "a receiver on " + dock.Position);
                    Assert.Greater(Vector3.Dot(-r.transform.right, Way(dock.Entry)), 0.99f, "open to the " + dock.Entry);
                }

                // every parcel has its own object waiting at its own source
                Transform markers = board.transform.Find("Level");
                foreach (ParcelState parcel in start.Parcels)
                {
                    Transform p = markers.Find("Parcel_" + parcel.Id);
                    Assert.IsNotNull(p, parcel.Id);
                    Assert.IsTrue(Near(p.position, parcel.Position, 0.01f), parcel.Id + " starts on its source");
                    var emergence = new SerializedObject(p.GetComponent<SourceEmergence>());
                    var source = (Transform)emergence.FindProperty("source").objectReferenceValue;
                    var anchor = (Transform)emergence.FindProperty("anchor").objectReferenceValue;
                    var art = (Transform)emergence.FindProperty("art").objectReferenceValue;
                    Assert.IsTrue(source != null && Near(source.position, parcel.Position, 0.01f), parcel.Id + " emerges from its own source");
                    Assert.IsTrue(art != null && art.IsChildOf(p), parcel.Id + " moves its own art");
                    Vector3 lead = anchor.position - source.position;
                    Assert.Greater(Vector3.Dot(lead.normalized, Way(plan.Setup.GetSource(parcel.Position).Output)), 0.99f, "waits in the machine's mouth");
                }
                Assert.IsNull(markers.Find("ParcelTemplate"));

                // the scanner stands on the level's scanner belt (an authored level without one hides it)
                GameObject scanner = roots.Single(r => r.name == "PF_CF_ParcelScanner_v002");
                LevelSpec spec = AuthoredLevels.Spec(level);
                if (spec != null && !spec.Scanner.HasValue)
                {
                    Assert.IsFalse(scanner.activeSelf);
                    return;
                }
                Assert.IsTrue(scanner.activeSelf);
                var scannerCell = new GridPos(Mathf.RoundToInt(scanner.transform.position.x), Mathf.RoundToInt(scanner.transform.position.z));
                Assert.IsNotNull(plan.Setup.GetFixedBelt(scannerCell));
                if (spec != null) Assert.AreEqual(spec.Scanner.Value, scannerCell);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        // ---------- helpers ----------

        private static void Place(BuildPlan plan, int x, int y, PieceKind kind, Side entry, Side exit)
        {
            Assert.AreEqual(PlanResult.Ok, plan.TryPlace(new GridPos(x, y), kind, entry, exit), kind + " on (" + x + "," + y + ")");
        }

        private static RunSession Run(LevelDefinition level, BuildPlan plan)
        {
            var run = new RunSession(level.CreateStartState(plan.ToLayout()));
            for (int i = 0; i < 200 && run.State == RunState.Running; i++) run.Step();
            Assert.AreNotEqual(RunState.AwaitingChoice, run.State, "nobody should be asked: " + (run.PendingChoice != null ? run.PendingChoice.Explanation : ""));
            Assert.AreNotEqual(RunState.Running, run.State, "the run ends");
            return run;
        }

        private static string Describe(RunSession run)
        {
            return run.State + " after " + run.Ticks + " ticks: " + (run.LastResult != null ? run.LastResult.Outcome.ToString() : "-");
        }

        private static bool Near(Vector3 world, GridPos cell, float tolerance)
        {
            return Mathf.Abs(world.x - cell.X) <= tolerance && Mathf.Abs(world.z - cell.Y) <= tolerance;
        }

        private static Vector3 Way(Side side)
        {
            switch (side)
            {
                case Side.North: return Vector3.forward;
                case Side.East: return Vector3.right;
                case Side.South: return Vector3.back;
                default: return Vector3.left;
            }
        }
    }
}
