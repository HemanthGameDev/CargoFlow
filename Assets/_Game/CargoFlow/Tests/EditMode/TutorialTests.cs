using System.Collections.Generic;
using System.Linq;
using CargoFlow.Gameplay;
using CargoFlow.Gameplay.Tutorial;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using PlayMode = CargoFlow.Gameplay.PlayMode;

namespace CargoFlow.Tests
{
    public sealed class TutorialTests
    {
        private static readonly GridPos A = new GridPos(1, 2), B = new GridPos(2, 2), C = new GridPos(3, 2);
        private readonly List<GameObject> _made = new List<GameObject>();
        private bool _basics, _sorting;
        private bool[] _pieces;

        [SetUp]
        public void SetUp()
        {
            // the player's own progress on this machine is put back afterwards
            _basics = TutorialProgress.BasicsDone;
            _sorting = TutorialProgress.SortingSeen;
            _pieces = TutorialProgress.Introduced.Select(TutorialProgress.PieceSeen).ToArray();
            TutorialProgress.ResetAll();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
            foreach (GameObject stray in Object.FindObjectsByType<TutorialOverlay>(FindObjectsSortMode.None).Select(o => o.gameObject))
                Object.DestroyImmediate(stray);
            TutorialProgress.ResetAll();
            TutorialProgress.BasicsDone = _basics;
            TutorialProgress.SortingSeen = _sorting;
            for (int i = 0; i < _pieces.Length; i++)
                if (_pieces[i]) TutorialProgress.MarkPieceSeen(TutorialProgress.Introduced[i]);
        }

        // ---------- the walkthrough's steps ----------

        [Test]
        public void Guide_WaitsForEachRealAction_InOrder()
        {
            var session = new PlanSession(Level01PlanFactory.CreatePlan());
            var guide = new TutorialGuide(session);
            Assert.AreEqual(TutorialStep.Welcome, Plan(guide), "nothing is pointed at before LET'S GO");
            guide.Begin();
            Assert.AreEqual(TutorialStep.PickBelt, Plan(guide));
            Assert.IsNull(guide.TargetCell);

            session.SelectTool(PlanTool.Straight);
            Assert.AreEqual(TutorialStep.LayBelts, Plan(guide));
            Assert.AreEqual(A, guide.TargetCell, "the cell next to the machine first");
            session.Tap(A);
            Assert.AreEqual(TutorialStep.LayBelts, Plan(guide));
            Assert.AreEqual(B, guide.TargetCell);
            session.Tap(B);
            Assert.AreEqual(C, Plan(guide) == TutorialStep.LayBelts ? guide.TargetCell : null);
            StringAssert.Contains("One more", guide.Caption(guide.Step));
            session.Tap(C);
            Assert.AreEqual(TutorialStep.PressRun, Plan(guide));

            Assert.AreEqual(TutorialStep.Watch, guide.Evaluate(PlayMode.Run, RunState.Running, false));
            Assert.AreEqual(TutorialStep.Watch, guide.Evaluate(PlayMode.Run, RunState.Won, false), "until the win is drawn");
            Assert.AreEqual(TutorialStep.Done, guide.Evaluate(PlayMode.Run, RunState.Won, true));
            Assert.AreEqual(TutorialStep.Done, Plan(guide), "done stays done");
        }

        [Test]
        public void Guide_FollowsThePlayer_WhenTheyDoSomethingElse()
        {
            var session = new PlanSession(Level01PlanFactory.CreatePlan());
            var guide = new TutorialGuide(session);
            guide.Begin();
            session.SelectTool(PlanTool.Straight);
            session.Tap(B); // out of order: the hand simply points at the gap that is left
            Assert.AreEqual(A, Plan(guide) == TutorialStep.LayBelts ? guide.TargetCell : null);

            session.SelectTool(PlanTool.None);
            Assert.AreEqual(TutorialStep.PickBelt, Plan(guide), "the belt was put down: point at it again");
            session.Undo();
            session.SelectTool(PlanTool.Straight);
            Assert.AreEqual(A, Plan(guide) == TutorialStep.LayBelts ? guide.TargetCell : null, "undo never strands it");

            Assert.AreEqual(TutorialStep.TryAgain, guide.Evaluate(PlayMode.Run, RunState.Failed, true), "an incomplete route");
            Assert.AreEqual(TutorialStep.LayBelts, Plan(guide), "back in Plan Mode it carries on");
        }

        [Test]
        public void Route_StartsNextToTheSource()
        {
            CollectionAssert.AreEqual(new[] { A, B, C }, TutorialGuide.RouteOf(Level01PlanFactory.CreateSetup()));
        }

        [Test]
        public void NewPieces_AreTheUnseenOnesALevelOffers_InJourneyOrder()
        {
            PlanSetup crossroad = Level04_TheCrossroad.CreateSetup();
            var offered = TutorialGuide.NewPieces(crossroad, kind => false);
            Assert.IsTrue(offered.Count > 0);
            Assert.IsFalse(offered.Contains(PieceKind.Straight), "the straight belt is taught by the walkthrough");
            var unseen = TutorialGuide.NewPieces(crossroad, kind => kind != PieceKind.CrossJunction);
            CollectionAssert.AreEqual(new[] { PieceKind.CrossJunction }, unseen);
            Assert.IsEmpty(TutorialGuide.NewPieces(Level01PlanFactory.CreateSetup(), kind => false));
            foreach (PieceKind kind in TutorialProgress.Introduced)
                Assert.IsNotEmpty(TutorialGuide.PieceTip(kind), kind + " has a line");
        }

        // ---------- the overlay ----------

        [Test]
        public void Overlay_WelcomeCard_ThenTheHandPointsAtTheRealBeltTile()
        {
            var session = new PlanSession(Level01PlanFactory.CreatePlan());
            TutorialOverlay overlay = Overlay(session, true);
            Assert.IsNotNull(overlay.Card);
            Assert.AreEqual("WelcomeCard", overlay.Card.name);
            Assert.IsTrue(Blocker(overlay).raycastTarget, "the welcome card is a choice: the board waits");

            overlay.LetsGo();
            Assert.IsNull(overlay.Card);
            Assert.IsFalse(Blocker(overlay).raycastTarget);
            Assert.AreEqual(TutorialStep.PickBelt, overlay.Guide.Step);
            Assert.IsTrue(overlay.Target.HasValue, "points at the Straight tile");

            // nothing it shows while guiding takes a touch, except its SKIP button
            foreach (Graphic g in overlay.GetComponentsInChildren<Graphic>(true).Where(g => g.raycastTarget))
                Assert.AreEqual("SkipButton", g.name, g.name + " would catch a touch meant for the game");

            session.SelectTool(PlanTool.Straight);
            overlay.Tick();
            Assert.AreEqual(TutorialStep.LayBelts, overlay.Guide.Step);
        }

        [Test]
        public void Overlay_Skip_IsRemembered()
        {
            TutorialOverlay overlay = Overlay(new PlanSession(Level01PlanFactory.CreatePlan()), true);
            overlay.Skip();
            Assert.IsTrue(TutorialProgress.BasicsDone);
            Assert.IsTrue(overlay.Finished);
            Assert.IsNull(overlay.Card);
        }

        [Test]
        public void Overlay_ShowsACardPerNewPiece_AndRemembersEach()
        {
            var session = new PlanSession(Level01PlanFactory.CreatePlan());
            TutorialOverlay overlay = Overlay(session, false, PieceKind.Corner, PieceKind.TJunction);
            Assert.AreEqual("NewPieceCard", overlay.Card.name);
            Assert.AreEqual("CORNER", overlay.Card.Find("Name").GetComponent<Text>().text);
            overlay.DismissTip(PieceKind.Corner);
            Assert.IsTrue(TutorialProgress.PieceSeen(PieceKind.Corner));
            Assert.AreEqual("T-SPLIT", overlay.Card.Find("Name").GetComponent<Text>().text);
            overlay.DismissTip(PieceKind.TJunction);
            Assert.IsNull(overlay.Card);
            Assert.IsTrue(overlay.Finished);
        }

        [Test]
        public void Attach_OnlyTeachesWhatIsNew_AndNeverOnABench()
        {
            var run = Make("Run").AddComponent<RunController>();
            var session = new PlanSession(Level01PlanFactory.CreatePlan());
            PlanHud hud = PlanHud.Create(session, run, "T", "S", true);
            _made.Add(hud.gameObject);

            var bench = new LevelDefinition("Bench_Test", "t", "s", Level01PlanFactory.ParcelId, Level01PlanFactory.DestinationId,
                Level01PlanFactory.CreateSetup, Level01PlanFactory.CreateStartState, false);
            Assert.IsNull(TutorialOverlay.Attach(session, run, hud, null, 0f, bench));

            TutorialOverlay first = TutorialOverlay.Attach(session, run, hud, null, 0f, Level01PlanFactory.Definition());
            Assert.IsNotNull(first, "a new player is shown how it works");
            _made.Add(first.gameObject);
            TutorialProgress.BasicsDone = true;
            Assert.IsNull(TutorialOverlay.Attach(session, run, hud, null, 0f, Level01PlanFactory.Definition()));

            TutorialProgress.ResetAll();
            Assert.IsFalse(TutorialProgress.BasicsDone, "Settings can bring it back");
        }

        [Test]
        public void SortingCard_ComesOnTheFirstLevelThatSortsByTag_Once()
        {
            Assert.IsFalse(TutorialGuide.Sorts(Level05_TwoDoors.CreateSetup()), "a plain diverter needs no sorting card");
            Assert.IsTrue(TutorialGuide.Sorts(Level07_SortItOut.CreateSetup()));
            Assert.IsTrue(TutorialGuide.Sorts(Level08_RushHour.CreateSetup()));

            foreach (PieceKind kind in TutorialProgress.Introduced) TutorialProgress.MarkPieceSeen(kind);
            TutorialProgress.BasicsDone = true;
            var run = Make("Run").AddComponent<RunController>();
            LevelDefinition sortItOut = Level07_SortItOut.Definition();
            var session = new PlanSession(sortItOut.CreatePlan());
            PlanHud hud = PlanHud.Create(session, run, sortItOut.Title, "S", true);
            _made.Add(hud.gameObject);

            // Level 7 teaches sorting with the hand on the board (its lesson), not with the card
            TutorialOverlay overlay = TutorialOverlay.Attach(session, run, hud, null, 0f, sortItOut);
            Assert.IsNotNull(overlay);
            _made.Add(overlay.gameObject);
            Assert.IsNull(overlay.Card);
            Assert.IsNotNull(overlay.Lesson);
            Assert.AreEqual("B", overlay.Lesson.Hint.SortType);
            overlay.Skip();
            Assert.IsTrue(TutorialProgress.SortingSeen, "skipping the lesson counts as taught");
            Assert.IsNull(TutorialOverlay.Attach(session, run, hud, null, 0f, Level08_RushHour.Definition()), "once is enough");

            // a sorting level without a lesson still gets the card
            TutorialProgress.SortingSeen = false;
            var rushSession = new PlanSession(Level08_RushHour.Definition().CreatePlan());
            TutorialOverlay card = TutorialOverlay.Attach(rushSession, run, hud, null, 0f, Level08_RushHour.Definition());
            Assert.IsNotNull(card);
            _made.Add(card.gameObject);
            Assert.AreEqual("SortingCard", card.Card.name);
            StringAssert.Contains("TYPE A", card.Card.Find("Body").GetComponent<Text>().text, "it names the buttons to press");
            card.Card.Find("GotItButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(TutorialProgress.SortingSeen);
            Assert.IsNull(card.Card);

            TutorialProgress.ResetAll();
            Assert.IsFalse(TutorialProgress.SortingSeen, "Settings can bring it back");
        }

        // ---------- helpers ----------

        private static TutorialStep Plan(TutorialGuide guide) { return guide.Evaluate(PlayMode.Plan, RunState.Stopped, false); }

        private TutorialOverlay Overlay(PlanSession session, bool basics, params PieceKind[] tips)
        {
            var run = Make("Run").AddComponent<RunController>();
            PlanHud hud = PlanHud.Create(session, run, Level01PlanFactory.LevelTitle, "S", true);
            _made.Add(hud.gameObject);
            TutorialOverlay overlay = TutorialOverlay.Create(session, run, hud, null, 0f, basics, tips);
            _made.Add(overlay.gameObject);
            return overlay;
        }

        private static Image Blocker(TutorialOverlay overlay)
        {
            return overlay.transform.Find("Root/Blocker").GetComponent<Image>();
        }

        private GameObject Make(string name)
        {
            var go = new GameObject(name);
            _made.Add(go);
            return go;
        }
    }
}
