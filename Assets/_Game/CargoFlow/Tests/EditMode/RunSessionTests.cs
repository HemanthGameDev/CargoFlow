using System;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using NUnit.Framework;

namespace CargoFlow.Tests
{
    public class RunSessionTests
    {
        private static readonly GridPos B1 = new GridPos(1, 2);
        private static readonly GridPos B2 = new GridPos(2, 2);
        private static readonly GridPos B3 = new GridPos(3, 2);

        private static BoardState CompleteLevel01()
        {
            var plan = PlanningLevel01Fixture.CreatePlan();
            foreach (var cell in new[] { B1, B2, B3 })
                plan.TryPlace(cell, PieceKind.Straight, Side.West, Side.East);
            return PlanningLevel01Fixture.CreateParcelState(plan.ToLayout());
        }

        // Belts at (1,2) and (3,2) only: the parcel stops at (1,2) with nothing at (2,2).
        private static BoardState Level01WithGap()
        {
            var plan = PlanningLevel01Fixture.CreatePlan();
            plan.TryPlace(B1, PieceKind.Straight, Side.West, Side.East);
            plan.TryPlace(B3, PieceKind.Straight, Side.West, Side.East);
            return PlanningLevel01Fixture.CreateParcelState(plan.ToLayout());
        }

        private static ParcelState Parcel(BoardState state)
        {
            return state.Parcels[0];
        }

        [Test]
        public void NewSession_IsRunningAtTheInitialState()
        {
            var initial = CompleteLevel01();
            var run = new RunSession(initial);

            Assert.AreEqual(RunState.Running, run.State);
            Assert.AreSame(initial, run.CurrentState);
            Assert.AreSame(initial, run.InitialState);
            Assert.IsNull(run.LastResult);
            Assert.AreEqual(0, run.Ticks);
        }

        [Test]
        public void NullInitialState_IsRejected()
        {
            Assert.Throws<ArgumentNullException>(() => new RunSession(null));
        }

        // 1. Successful Level 01 delivery in four ticks.
        [Test]
        public void Level01_DeliversInFourTicks()
        {
            var run = new RunSession(CompleteLevel01());
            var expected = new[] { new GridPos(1, 2), new GridPos(2, 2), new GridPos(3, 2), new GridPos(4, 2) };

            for (int tick = 1; tick <= 4; tick++)
            {
                StepReport report = run.Step();

                Assert.IsTrue(report.Accepted, "tick " + tick);
                Assert.AreEqual(tick, run.Ticks);
                Assert.AreEqual(expected[tick - 1], Parcel(run.CurrentState).Position);
                Assert.AreEqual(tick < 4 ? RunState.Running : RunState.Won, run.State, "state after tick " + tick);
                Assert.AreEqual(tick < 4 ? OutcomeKind.Running : OutcomeKind.Won, report.Result.Outcome);
            }

            Assert.IsTrue(Parcel(run.CurrentState).Delivered);
        }

        [Test]
        public void AcceptedStep_ReportsTheParcelMoveForAnimation()
        {
            var run = new RunSession(CompleteLevel01());

            StepReport report = run.Step();

            Assert.AreEqual(1, report.Moves.Count);
            Assert.AreEqual("PARCEL_001", report.Moves[0].ParcelId);
            Assert.AreEqual(new GridPos(0, 2), report.Moves[0].From);
            Assert.AreEqual(new GridPos(1, 2), report.Moves[0].To);
            Assert.IsFalse(report.Moves[0].Delivered);
            Assert.AreSame(report.Previous, run.InitialState);
        }

        [Test]
        public void FinalStep_ReportsTheDeliveryMove()
        {
            var run = new RunSession(CompleteLevel01());
            StepReport last = null;
            for (int i = 0; i < 4; i++) last = run.Step();

            Assert.AreEqual(new GridPos(3, 2), last.Moves[0].From);
            Assert.AreEqual(new GridPos(4, 2), last.Moves[0].To);
            Assert.IsTrue(last.Moves[0].Delivered);
        }

        [Test]
        public void WaitingParcels_ProduceNoMovesButTheStepIsStillAccepted()
        {
            // PARCEL_B is stuck behind PARCEL_A for one tick (tick-start occupancy).
            var layout = Level01Fixture.CreateLayout();
            var run = new RunSession(new BoardState(layout, new[]
            {
                new ParcelState("PARCEL_A", "DEPOT_A", new GridPos(2, 2)),
                new ParcelState("PARCEL_B", "DEPOT_A", new GridPos(1, 2))
            }));

            StepReport report = run.Step();

            Assert.IsTrue(report.Accepted);
            Assert.AreEqual(1, report.Moves.Count, "only PARCEL_A moves");
            Assert.AreEqual("PARCEL_A", report.Moves[0].ParcelId);
            Assert.AreEqual(RunState.Running, run.State, "waiting is not a failure");
        }

        // 2. Pause prevents simulation steps.
        [Test]
        public void Pause_PreventsSteps_AndChangesNothing()
        {
            var run = new RunSession(CompleteLevel01());
            run.Step();
            var before = run.CurrentState;
            ulong hashBefore = StateHasher.Hash(before);

            Assert.IsTrue(run.Pause());
            StepReport report = run.Step();

            Assert.IsFalse(report.Accepted);
            Assert.AreEqual(StepRejection.Paused, report.Rejection);
            Assert.IsNull(report.Result);
            Assert.AreEqual(RunState.Paused, run.State);
            Assert.AreSame(before, run.CurrentState);
            Assert.AreEqual(1, run.Ticks);
            Assert.AreEqual(hashBefore, StateHasher.Hash(run.CurrentState));
        }

        // 3. Resume permits steps again.
        [Test]
        public void Resume_PermitsStepsAgain_ContinuingFromTheSameState()
        {
            var run = new RunSession(CompleteLevel01());
            run.Step();
            run.Pause();
            run.Step(); run.Step(); // rejected, must not advance anything

            Assert.IsTrue(run.Resume());
            StepReport report = run.Step();

            Assert.IsTrue(report.Accepted);
            Assert.AreEqual(RunState.Running, run.State);
            Assert.AreEqual(2, run.Ticks);
            Assert.AreEqual(new GridPos(2, 2), Parcel(run.CurrentState).Position);
        }

        [Test]
        public void PauseAndResume_OnlyApplyInTheRightStates()
        {
            var run = new RunSession(CompleteLevel01());

            Assert.IsFalse(run.Resume(), "not paused");
            Assert.IsTrue(run.Pause());
            Assert.IsFalse(run.Pause(), "already paused");
            Assert.IsTrue(run.Resume());

            for (int i = 0; i < 4; i++) run.Step();
            Assert.AreEqual(RunState.Won, run.State);
            Assert.IsFalse(run.Pause(), "cannot pause a finished run");
            Assert.AreEqual(RunState.Won, run.State);
        }

        // 4. Missing route produces failure.
        [Test]
        public void MissingRoute_FailsWithRouteErrorNamingParcelAndCells()
        {
            var run = new RunSession(Level01WithGap());
            Assert.IsTrue(run.Step().Accepted); // (0,2) -> (1,2)
            Assert.AreEqual(RunState.Running, run.State);

            StepReport report = run.Step();      // nothing at (2,2)

            Assert.IsTrue(report.Accepted);
            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreEqual(OutcomeKind.RouteError, report.Result.Outcome);
            Assert.AreEqual("PARCEL_001", run.LastResult.ParcelId);
            Assert.AreEqual(B1, run.LastResult.Cell);
            Assert.AreEqual(B2, run.LastResult.Target);
            Assert.AreEqual(0, report.Moves.Count);
            Assert.AreEqual(1, run.Ticks, "a failed tick does not advance the state");
            Assert.AreEqual(B1, Parcel(run.CurrentState).Position);
        }

        // 5. Stop restores the initial parcel state.
        [Test]
        public void Stop_RestoresTheInitialParcelState()
        {
            var initial = CompleteLevel01();
            ulong initialHash = StateHasher.Hash(initial);
            var run = new RunSession(initial);
            run.Step(); run.Step();
            Assert.AreEqual(new GridPos(2, 2), Parcel(run.CurrentState).Position);

            Assert.IsTrue(run.Stop());

            Assert.AreEqual(RunState.Stopped, run.State);
            Assert.AreSame(initial, run.CurrentState);
            Assert.AreEqual(new GridPos(0, 2), Parcel(run.CurrentState).Position);
            Assert.IsFalse(Parcel(run.CurrentState).Delivered);
            Assert.AreEqual(0, run.Ticks);
            Assert.AreEqual(initialHash, StateHasher.Hash(run.CurrentState));
            Assert.IsNull(run.LastResult);
        }

        [Test]
        public void Stop_WorksFromPausedWonAndFailed_ButOnlyOnce()
        {
            var paused = new RunSession(CompleteLevel01());
            paused.Step(); paused.Pause();
            Assert.IsTrue(paused.Stop());
            Assert.AreEqual(0, paused.Ticks);

            var won = new RunSession(CompleteLevel01());
            for (int i = 0; i < 4; i++) won.Step();
            Assert.IsTrue(won.Stop());
            Assert.AreEqual(new GridPos(0, 2), Parcel(won.CurrentState).Position);
            Assert.IsFalse(won.Stop(), "already stopped");

            var failed = new RunSession(Level01WithGap());
            failed.Step(); failed.Step();
            Assert.AreEqual(RunState.Failed, failed.State);
            Assert.IsTrue(failed.Stop());
            Assert.AreEqual(new GridPos(0, 2), Parcel(failed.CurrentState).Position);
        }

        [Test]
        public void StoppedSession_RejectsSteps()
        {
            var run = new RunSession(CompleteLevel01());
            run.Stop();

            StepReport report = run.Step();

            Assert.IsFalse(report.Accepted);
            Assert.AreEqual(StepRejection.Stopped, report.Rejection);
            Assert.AreEqual(0, run.Ticks);
            Assert.IsFalse(run.Resume(), "a stopped run cannot resume");
        }

        // 6. Won state cannot advance further.
        [Test]
        public void WonSession_CannotAdvanceFurther()
        {
            var run = new RunSession(CompleteLevel01());
            for (int i = 0; i < 4; i++) run.Step();
            var finalState = run.CurrentState;

            StepReport report = run.Step();

            Assert.IsFalse(report.Accepted);
            Assert.AreEqual(StepRejection.AlreadyWon, report.Rejection);
            Assert.AreEqual(RunState.Won, run.State);
            Assert.AreEqual(4, run.Ticks);
            Assert.AreSame(finalState, run.CurrentState);
        }

        // 7. Failed state cannot advance further.
        [Test]
        public void FailedSession_CannotAdvanceFurther()
        {
            var run = new RunSession(Level01WithGap());
            run.Step(); run.Step();
            Assert.AreEqual(RunState.Failed, run.State);
            var failedState = run.CurrentState;
            var failure = run.LastResult;

            StepReport report = run.Step();

            Assert.IsFalse(report.Accepted);
            Assert.AreEqual(StepRejection.AlreadyFailed, report.Rejection);
            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreSame(failedState, run.CurrentState);
            Assert.AreSame(failure, run.LastResult, "the failure explanation is preserved");
        }

        [Test]
        public void WrongDockAndDockFull_BothFailTheRun()
        {
            var wrong = new RunSession(new BoardState(Level01Fixture.CreateLayout(),
                new[] { new ParcelState("PARCEL_001", "DEPOT_B", new GridPos(3, 2)) }));
            wrong.Step();
            Assert.AreEqual(RunState.Failed, wrong.State);
            Assert.AreEqual(OutcomeKind.WrongDock, wrong.LastResult.Outcome);

            var full = new RunSession(new BoardState(Level01Fixture.CreateLayout(), new[]
            {
                new ParcelState("PARCEL_001", "DEPOT_A", new GridPos(4, 2), delivered: true),
                new ParcelState("PARCEL_002", "DEPOT_A", new GridPos(3, 2))
            }));
            full.Step();
            Assert.AreEqual(RunState.Failed, full.State);
            Assert.AreEqual(OutcomeKind.DockFull, full.LastResult.Outcome);
        }

        [Test]
        public void SameInitialState_GivesIdenticalRunsTickForTick()
        {
            var a = new RunSession(CompleteLevel01());
            var b = new RunSession(CompleteLevel01());

            for (int tick = 0; tick < 5; tick++)
            {
                var ra = a.Step();
                var rb = b.Step();
                Assert.AreEqual(ra.Accepted, rb.Accepted);
                Assert.AreEqual(a.State, b.State);
                Assert.AreEqual(StateHasher.Hash(a.CurrentState), StateHasher.Hash(b.CurrentState), "tick " + tick);
            }
        }

        [Test]
        public void ResolvingThroughARunSession_MatchesCallingTheResolverDirectly()
        {
            var direct = CompleteLevel01();
            var run = new RunSession(direct);
            for (int i = 0; i < 4; i++)
            {
                direct = TickResolver.Resolve(direct).State;
                run.Step();
                Assert.AreEqual(StateHasher.Hash(direct), StateHasher.Hash(run.CurrentState), "tick " + (i + 1));
            }
        }

        [Test]
        public void RunningAndStopping_NeverChangesTheBuildPlan()
        {
            var session = new PlanSession(Level01PlanFactory.CreatePlan());
            session.ToggleTool(PlanTool.Straight);
            session.Tap(B1); session.Tap(B2); session.Tap(B3);
            session.Undo();                    // leave a non-trivial undo history: 2 belts, depth 2
            var plan = session.Plan;
            int placed = plan.PlacedCount, depth = plan.UndoDepth, straights = plan.GetRemaining(PieceKind.Straight);
            int revision = session.PlanRevision;

            var run = new RunSession(Level01PlanFactory.CreateStartState(plan.ToLayout()));
            run.Step(); run.Step(); run.Step(); // fails: belt (3,2) was undone
            run.Stop();

            Assert.AreEqual(placed, plan.PlacedCount);
            Assert.AreEqual(depth, plan.UndoDepth);
            Assert.AreEqual(straights, plan.GetRemaining(PieceKind.Straight));
            Assert.AreEqual(revision, session.PlanRevision);
            Assert.IsNotNull(plan.GetPiece(B1));
            Assert.IsNotNull(plan.GetPiece(B2));
            Assert.IsNull(plan.GetPiece(B3));
        }
    }

    public class RunFeedbackTests
    {
        private static RunSession FailedRun(Func<BoardState> make)
        {
            var run = new RunSession(make());
            for (int i = 0; i < 6 && run.State == RunState.Running; i++) run.Step();
            Assert.AreEqual(RunState.Failed, run.State);
            return run;
        }

        [Test]
        public void MissingBelt_ExplainsWhichParcelCellAndWhatToDo()
        {
            var plan = PlanningLevel01Fixture.CreatePlan();
            plan.TryPlace(new GridPos(1, 2), PieceKind.Straight, Side.West, Side.East);
            var run = FailedRun(() => PlanningLevel01Fixture.CreateParcelState(plan.ToLayout()));

            string text = RunFeedback.Describe(run.LastResult);

            StringAssert.Contains("PARCEL_001", text);
            StringAssert.Contains("(2,2)", text);
            StringAssert.Contains("no belt", text);
            Assert.AreEqual("ROUTE ERROR", RunFeedback.Title(run.LastResult.Outcome));
        }

        [Test]
        public void BeltFacingTheWrongWay_ExplainsTheAcceptedSide()
        {
            var plan = PlanningLevel01Fixture.CreatePlan();
            plan.TryPlace(new GridPos(1, 2), PieceKind.Straight, Side.West, Side.East);
            plan.TryPlace(new GridPos(2, 2), PieceKind.Straight, Side.North, Side.South); // rejects a parcel from the West
            var run = FailedRun(() => PlanningLevel01Fixture.CreateParcelState(plan.ToLayout()));

            string text = RunFeedback.Describe(run.LastResult);

            StringAssert.Contains("(2,2)", text);
            StringAssert.Contains("North side", text);
            StringAssert.Contains("West", text);
        }

        [Test]
        public void WrongDock_NamesBothDestinations()
        {
            var run = FailedRun(() => new BoardState(Level01Fixture.CreateLayout(),
                new[] { new ParcelState("PARCEL_001", "DEPOT_B", new GridPos(3, 2)) }));

            string text = RunFeedback.Describe(run.LastResult);

            StringAssert.Contains("DEPOT_B", text);
            StringAssert.Contains("DEPOT_A", text);
            Assert.AreEqual("WRONG DOCK", RunFeedback.Title(OutcomeKind.WrongDock));
        }

        [Test]
        public void DockFull_ExplainsOneParcelPerDock()
        {
            var run = FailedRun(() => new BoardState(Level01Fixture.CreateLayout(), new[]
            {
                new ParcelState("PARCEL_001", "DEPOT_A", new GridPos(4, 2), delivered: true),
                new ParcelState("PARCEL_002", "DEPOT_A", new GridPos(3, 2))
            }));

            string text = RunFeedback.Describe(run.LastResult);

            StringAssert.Contains("PARCEL_002", text);
            StringAssert.Contains("one parcel", text);
        }

        [Test]
        public void LeavingTheBoard_IsExplained()
        {
            // A belt on the east edge that points off the board.
            var layout = new BoardLayout(5, 5,
                new[] { new BeltCell(new GridPos(4, 2), PieceKind.Straight, Side.West, Side.East) },
                null, null);
            var run = FailedRun(() => new BoardState(layout, new[] { new ParcelState("PARCEL_001", "DEPOT_A", new GridPos(4, 2)) }));

            StringAssert.Contains("leave the board", RunFeedback.Describe(run.LastResult));
        }

        [Test]
        public void WinText_ReportsTicks()
        {
            var plan = PlanningLevel01Fixture.CreatePlan();
            foreach (var x in new[] { 1, 2, 3 })
                plan.TryPlace(new GridPos(x, 2), PieceKind.Straight, Side.West, Side.East);
            var run = new RunSession(PlanningLevel01Fixture.CreateParcelState(plan.ToLayout()));
            for (int i = 0; i < 4; i++) run.Step();

            string text = RunFeedback.DescribeWin(run.CurrentState);

            StringAssert.Contains("PARCEL_001", text);
            StringAssert.Contains("DEPOT_A", text);
            StringAssert.Contains("4 ticks", text);
        }

        [Test]
        public void NonFailures_HaveNoExplanation()
        {
            Assert.AreEqual(string.Empty, RunFeedback.Describe(null));
            var running = TickResolver.Resolve(Level01Fixture.CreateState());
            Assert.AreEqual(string.Empty, RunFeedback.Describe(running));
        }
    }
}
