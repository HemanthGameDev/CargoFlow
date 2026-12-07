using System;
using System.Collections.Generic;
using System.Linq;
using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using NUnit.Framework;

namespace CargoFlow.Tests
{
    /// <summary>Package types in the pure simulation: what a parcel is, which dock takes it, why it is turned away, and
    /// that none of it changes a parcel or a board without types.</summary>
    public class PackageIdentityTests
    {
        private const string Depot = "DEPOT_A";

        private static ParcelState Parcel(string type, string id = "P1", string destination = Depot, int x = 0, int y = 0)
        {
            return new ParcelState(id, destination, new GridPos(x, y), packageTypeId: type);
        }

        // source (0,0) East, straights (1,0) and (2,0), dock (3,0)
        private static BoardLayout Line(DockConfig dock)
        {
            return new BoardLayout(4, 1,
                new[]
                {
                    new BeltCell(new GridPos(1, 0), PieceKind.Straight, Side.West, Side.East),
                    new BeltCell(new GridPos(2, 0), PieceKind.Straight, Side.West, Side.East)
                },
                new[] { new SourceConfig(new GridPos(0, 0), Side.East) },
                new[] { dock });
        }

        private static DockConfig Dock(params string[] accepts)
        {
            return new DockConfig(new GridPos(3, 0), Depot, Side.West, 1, accepts);
        }

        private static TickResult ToTheEnd(BoardState state)
        {
            TickResult result = null;
            for (int i = 0; i < 20; i++)
            {
                result = TickResolver.Resolve(state);
                if (result.Outcome != OutcomeKind.Running) break;
                state = result.State;
            }
            return result;
        }

        // ---------- Identity ----------

        [Test]
        public void TheCatalogueHasA_B_AndC_EachWithItsOwnIdLetterGlyphAndColour()
        {
            IReadOnlyList<PackageType> types = PackageCatalogue.Standard.Types;
            CollectionAssert.AreEqual(new[] { "A", "B", "C" }, types.Select(t => t.Id).ToArray());
            CollectionAssert.AreEqual(new[] { 'A', 'B', 'C' }, types.Select(t => t.Letter).ToArray());
            CollectionAssert.AreEqual(new[] { PackageGlyph.Circle, PackageGlyph.Triangle, PackageGlyph.Square },
                types.Select(t => t.Glyph).ToArray());
            Assert.AreEqual(3, types.Select(t => t.Colour).Distinct().Count());
            Assert.IsTrue(types.All(t => !string.IsNullOrWhiteSpace(t.Label)));
            Assert.AreSame(types[1], PackageCatalogue.Standard.Find("B"));
            Assert.IsNull(PackageCatalogue.Standard.Find("Z"));
            Assert.IsNull(PackageCatalogue.Standard.Find(null));
            Assert.Throws<ArgumentException>(() => new PackageCatalogue(types[0], types[0]));
        }

        [Test]
        public void AParcelWithoutATypeHasNone_AndABlankOneIsRefused()
        {
            Assert.IsNull(new ParcelState("P1", Depot, new GridPos(0, 0)).PackageTypeId);
            Assert.Throws<ArgumentException>(() => Parcel(""));
            Assert.Throws<ArgumentException>(() => Parcel("  "));
        }

        [Test]
        public void TheTypeStaysThroughEveryMove_AndDelivery()
        {
            ParcelState moved = Parcel("C").MovedTo(new GridPos(1, 0), true, Side.West, 3);
            Assert.AreEqual("C", moved.PackageTypeId);
            Assert.IsTrue(moved.Delivered);

            var run = new RunSession(new BoardState(Line(Dock("B")), new[] { Parcel("B") }));
            while (run.State == RunState.Running)
            {
                run.Step();
                Assert.AreEqual("B", run.CurrentState.Parcels[0].PackageTypeId, "tick " + run.Ticks);
            }
            Assert.AreEqual(RunState.Won, run.State);
        }

        [Test]
        public void IdentityBelongsToTheParcelId_NotToItsPlaceInTheArray()
        {
            BoardLayout layout = Line(new DockConfig(new GridPos(3, 0), Depot, Side.West, 3));
            ParcelState first = Parcel("B", "P2", x: 0), second = Parcel("A", "P1", x: 1), third = Parcel("B", "P3", x: 2);
            var one = new BoardState(layout, new[] { first, second, third });
            var other = new BoardState(layout, new[] { third, first, second });

            foreach (BoardState state in new[] { one, other })
                CollectionAssert.AreEqual(new[] { "P1:A", "P2:B", "P3:B" }, // two of one type are two parcels
                    state.Parcels.Select(p => p.Id + ":" + p.PackageTypeId).ToArray());
            Assert.AreEqual(StateHasher.Hash(one), StateHasher.Hash(other));

            TickResult a = TickResolver.Resolve(one), b = TickResolver.Resolve(other);
            Assert.AreEqual(StateHasher.Hash(a.State), StateHasher.Hash(b.State));
            CollectionAssert.AreEqual(new[] { "A", "B", "B" }, a.State.Parcels.Select(p => p.PackageTypeId).ToArray());
        }

        // ---------- Acceptance ----------

        [Test]
        public void ADockWithoutAList_TakesAnyTypeAndNone_AssignedToIt()
        {
            DockConfig dock = Dock();
            Assert.IsEmpty(dock.AcceptedTypes);
            Assert.IsEmpty(new DockConfig(new GridPos(3, 0), Depot, Side.West).AcceptedTypes);
            foreach (string type in new[] { null, "A", "B", "C" })
            {
                Assert.IsTrue(dock.Accepts(Parcel(type)), type);
                TickResult result = ToTheEnd(new BoardState(Line(dock), new[] { Parcel(type) }));
                Assert.AreEqual(OutcomeKind.Won, result.Outcome, type);
                Assert.AreEqual(DockRejection.None, result.Rejection);
            }
            Assert.IsFalse(dock.Accepts(Parcel("A", destination: "DEPOT_B")));
        }

        [Test]
        public void AListedTypeIsTaken_AndSeveralTypesCanBeListed()
        {
            DockConfig dock = Dock("A", "C");
            Assert.IsTrue(dock.Accepts(Parcel("A")));
            Assert.IsTrue(dock.Accepts(Parcel("C")));
            Assert.AreEqual(DockRejection.WrongPackageType, dock.Judge(Parcel("B")));
            Assert.AreEqual(OutcomeKind.Won, ToTheEnd(new BoardState(Line(dock), new[] { Parcel("C") })).Outcome);
        }

        [TestCase("B")]
        [TestCase("C")]
        [TestCase(null)]
        [TestCase("a")] // IDs are exact
        public void AnUnlistedTypeIsNeverDelivered(string type)
        {
            var run = new RunSession(new BoardState(Line(Dock("A")), new[] { Parcel(type) }));
            StepReport report = null;
            while (run.State == RunState.Running) report = run.Step();

            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreEqual(OutcomeKind.WrongDock, report.Result.Outcome);
            Assert.AreEqual(DockRejection.WrongPackageType, report.Result.Rejection);
            Assert.AreEqual("P1", report.Result.ParcelId);
            Assert.AreEqual(new GridPos(2, 0), report.Result.Cell.Value);
            Assert.AreEqual(new GridPos(3, 0), report.Result.Target.Value);
            Assert.IsEmpty(report.Moves ?? new ParcelMove[0], "nothing moved");
            Assert.IsFalse(run.CurrentState.Parcels[0].Delivered);
            Assert.AreEqual(new GridPos(2, 0), run.CurrentState.Parcels[0].Position);
        }

        [Test]
        public void TheAssignedDestinationStillCounts_AndIsReportedFirst()
        {
            DockConfig dock = Dock("A");
            Assert.AreEqual(DockRejection.WrongDestination, dock.Judge(Parcel("A", destination: "DEPOT_B")), "right type");
            Assert.AreEqual(DockRejection.WrongDestination, dock.Judge(Parcel("B", destination: "DEPOT_B")), "wrong type too");

            TickResult result = ToTheEnd(new BoardState(Line(dock), new[] { Parcel("A", destination: "DEPOT_B") }));
            Assert.AreEqual(OutcomeKind.WrongDock, result.Outcome);
            Assert.AreEqual(DockRejection.WrongDestination, result.Rejection);
        }

        [Test]
        public void ARejectedParcelIsNotSentOnToADockThatWouldTakeIt()
        {
            // the B dock is right there on the board, but nothing leads to it
            var layout = new BoardLayout(4, 2, Line(Dock()).BeltsOf(),
                new[] { new SourceConfig(new GridPos(0, 0), Side.East) },
                new[] { Dock("A"), new DockConfig(new GridPos(3, 1), Depot, Side.West, 1, new[] { "B" }) });
            TickResult result = ToTheEnd(new BoardState(layout, new[] { Parcel("B") }));
            Assert.AreEqual(DockRejection.WrongPackageType, result.Rejection);
            Assert.AreEqual(new GridPos(2, 0), result.State.Parcels[0].Position);
        }

        [Test]
        public void TheEntrySideIsJudged_WhateverTheType()
        {
            var dock = new DockConfig(new GridPos(3, 0), Depot, Side.North, 1, new[] { "A" });
            foreach (string type in new[] { "A", "B" })
            {
                TickResult result = ToTheEnd(new BoardState(Line(dock), new[] { Parcel(type) }));
                Assert.AreEqual(OutcomeKind.RouteError, result.Outcome, type);
                Assert.AreEqual(DockRejection.WrongEntrySide, result.Rejection, type);
            }
        }

        private static RunSession RunToTheEnd(BoardState state)
        {
            var run = new RunSession(state);
            for (int i = 0; i < 30 && run.State == RunState.Running; i++) run.Step();
            return run;
        }

        [TestCase("B", "This destination does not accept package B.")]
        [TestCase(null, "This destination does not accept this parcel.")]
        public void TheResultPanelNamesAWrongPackage(string type, string body)
        {
            RunSession run = RunToTheEnd(new BoardState(Line(Dock("A")), new[] { Parcel(type) }));
            Assert.IsTrue(PlanHud.DockRefusal(run, out string title, out string text));
            Assert.AreEqual("WRONG PACKAGE!", title);
            Assert.AreEqual(body, text);
        }

        [Test]
        public void TheResultPanelNamesAWrongDestination_AndAFullDestination()
        {
            RunSession wrong = RunToTheEnd(new BoardState(Line(Dock("A")), new[] { Parcel("A", destination: "DEPOT_B") }));
            Assert.IsTrue(PlanHud.DockRefusal(wrong, out string title, out string text));
            Assert.AreEqual("WRONG DESTINATION!", title);
            Assert.AreEqual("This parcel was assigned to another depot.", text);

            RunSession full = RunToTheEnd(new BoardState(Line(Dock("A")),
                new[] { Parcel("A", "P1", x: 2), Parcel("A", "P2", x: 1) }));
            Assert.AreEqual(OutcomeKind.DockFull, full.LastResult.Outcome);
            Assert.IsTrue(PlanHud.DockRefusal(full, out title, out text));
            Assert.AreEqual("DESTINATION FULL!", title);
            Assert.AreEqual("This depot has no remaining capacity.", text);
        }

        [Test]
        public void OtherFailuresAndOtherStatesKeepTheirOwnResultText()
        {
            var sideways = new DockConfig(new GridPos(3, 0), Depot, Side.North, 1, new[] { "A" });
            RunSession entry = RunToTheEnd(new BoardState(Line(sideways), new[] { Parcel("A") }));
            Assert.AreEqual(OutcomeKind.RouteError, entry.LastResult.Outcome);
            Assert.IsFalse(PlanHud.DockRefusal(entry, out _, out _));

            RunSession won = RunToTheEnd(new BoardState(Line(Dock("A")), new[] { Parcel("A") }));
            Assert.AreEqual(RunState.Won, won.State);
            Assert.IsFalse(PlanHud.DockRefusal(won, out _, out _));
            Assert.IsFalse(PlanHud.DockRefusal(null, out _, out _));
        }

        [Test]
        public void CapacityStillHolds_ForAcceptedParcels()
        {
            BoardState state = new BoardState(Line(Dock("A")),
                new[] { Parcel("A", "P1", x: 2), Parcel("A", "P2", x: 1) });
            TickResult first = TickResolver.Resolve(state);
            Assert.IsTrue(first.State.Parcels[0].Delivered);
            TickResult second = ToTheEnd(first.State); // the follower closes up, then finds no room
            Assert.AreEqual(OutcomeKind.DockFull, second.Outcome);
            Assert.AreEqual(DockRejection.Full, second.Rejection);
            Assert.AreEqual("P2", second.ParcelId);

            var roomy = new DockConfig(new GridPos(3, 0), Depot, Side.West, 2, new[] { "A" });
            Assert.AreEqual(OutcomeKind.Won,
                ToTheEnd(new BoardState(Line(roomy), new[] { Parcel("A", "P1", x: 2), Parcel("A", "P2", x: 1) })).Outcome);
        }

        [Test]
        public void FailuresAwayFromADockCarryNoRejection()
        {
            var gap = new BoardLayout(4, 1, new BeltCell[0], new[] { new SourceConfig(new GridPos(0, 0), Side.East) },
                new[] { Dock("A") });
            TickResult result = ToTheEnd(new BoardState(gap, new[] { Parcel("A") }));
            Assert.AreEqual(OutcomeKind.RouteError, result.Outcome);
            Assert.AreEqual(DockRejection.None, result.Rejection);
        }

        [Test]
        public void ADockListIsValidated_AndCannotBeChangedAfterwards()
        {
            Assert.Throws<ArgumentException>(() => Dock("A", "A"));
            Assert.Throws<ArgumentException>(() => Dock("A", " "));
            Assert.Throws<ArgumentException>(() => Dock(new string[] { null }));
            var list = new List<string> { "A" };
            var dock = new DockConfig(new GridPos(3, 0), Depot, Side.West, 1, list);
            list.Add("B");
            CollectionAssert.AreEqual(new[] { "A" }, dock.AcceptedTypes);
            Assert.Throws<NotSupportedException>(() => ((IList<string>)dock.AcceptedTypes).Add("B"));
        }

        [Test]
        public void TheFailureTextSaysWhatIsWrongWithTheType()
        {
            TickResult typed = ToTheEnd(new BoardState(Line(Dock("A", "C")), new[] { Parcel("B") }));
            string text = RunFeedback.Describe(typed);
            StringAssert.Contains("P1 is a type B package", text);
            StringAssert.Contains("takes only A, C", text);

            TickResult untyped = ToTheEnd(new BoardState(Line(Dock("A")), new[] { Parcel(null) }));
            StringAssert.Contains("P1 has no package type", RunFeedback.Describe(untyped));

            TickResult elsewhere = ToTheEnd(new BoardState(Line(Dock()), new[] { Parcel(null, destination: "DEPOT_B") }));
            StringAssert.Contains("is bound", RunFeedback.Describe(elsewhere));
        }

        // ---------- Junctions, resets and hashing ----------

        // The diverter bench with both branches built, its two receivers limited to a type each.
        private static BoardLayout SortingBench(string[] left, string[] right)
        {
            var session = new PlanSession(new BuildPlan(DiverterTestBench.CreateSetup(DiverterBenchCase.BothDeliver)));
            CornerPlacementTests.Place(session, PlanTool.Straight, DiverterTestBench.FeedCell, Side.West, Side.East);
            CornerPlacementTests.Place(session, PlanTool.Diverter, DiverterTestBench.DiverterCell, Side.West, Side.East);
            BoardLayout built = session.Plan.ToLayout();
            return new BoardLayout(built.Width, built.Height, built.BeltsOf(),
                new[] { new SourceConfig(DiverterTestBench.SourceCell, Side.East) },
                new[]
                {
                    new DockConfig(DiverterTestBench.LeftDockCell, Depot, Side.West, 1, left),
                    new DockConfig(DiverterTestBench.RightDockCell, Depot, Side.West, 1, right)
                });
        }

        private static RunSession Sort(string type, BoardLayout layout)
        {
            var run = new RunSession(new BoardState(layout,
                new[] { new ParcelState("P1", Depot, DiverterTestBench.SourceCell, packageTypeId: type) }));
            for (int i = 0; i < 40 && run.State == RunState.Running; i++) run.Step();
            return run;
        }

        // BranchResolver runs each branch with the simulation's own rules, so a lone parcel goes where it is taken.
        [TestCase("A", true)]
        [TestCase("B", false)]
        public void AResolvedBranchKeepsTheType_AndFollowsTheDockThatTakesIt(string type, bool left)
        {
            RunSession run = Sort(type, SortingBench(new[] { "A" }, new[] { "B" }));
            Assert.AreEqual(RunState.Won, run.State);
            ParcelState parcel = run.CurrentState.Parcels[0];
            Assert.AreEqual(type, parcel.PackageTypeId);
            Assert.AreEqual(left ? DiverterTestBench.LeftDockCell : DiverterTestBench.RightDockCell, parcel.Position);
            BoardLayout after = run.CurrentState.Layout;
            CollectionAssert.AreEqual(new[] { "A" }, after.GetDock(DiverterTestBench.LeftDockCell).AcceptedTypes);
            CollectionAssert.AreEqual(new[] { "B" }, after.GetDock(DiverterTestBench.RightDockCell).AcceptedTypes);
        }

        [Test]
        public void ATypeNoBranchTakes_IsAsked_ThenRejected_AndStopRestoresIt()
        {
            RunSession run = Sort("C", SortingBench(new[] { "A" }, new[] { "B" }));
            Assert.AreEqual(RunState.AwaitingChoice, run.State);
            Assert.AreEqual(BranchResolver.NeitherDelivers, run.PendingChoice.Explanation);
            Assert.IsTrue(run.ChooseBranch(run.PendingChoice.Left));
            Assert.AreEqual("C", run.CurrentState.Parcels[0].PackageTypeId);
            for (int i = 0; i < 40 && run.State == RunState.Running; i++) run.Step();
            Assert.AreEqual(RunState.Failed, run.State);
            Assert.AreEqual(DockRejection.WrongPackageType, run.LastResult.Rejection);

            Assert.IsTrue(run.Stop());
            Assert.AreSame(run.InitialState, run.CurrentState);
            Assert.AreEqual("C", run.CurrentState.Parcels[0].PackageTypeId);
            Assert.AreEqual(DiverterTestBench.SourceCell, run.CurrentState.Parcels[0].Position);
        }

        [Test]
        public void IdenticalTypedRunsAreIdentical_TickByTick()
        {
            Func<List<ulong>> play = () =>
            {
                var run = new RunSession(new BoardState(SortingBench(new[] { "A" }, new[] { "B" }),
                    new[] { new ParcelState("P1", Depot, DiverterTestBench.SourceCell, packageTypeId: "B") }));
                var seen = new List<ulong> { StateHasher.Hash(run.CurrentState) };
                for (int i = 0; i < 40 && run.State == RunState.Running; i++)
                {
                    run.Step();
                    seen.Add(StateHasher.Hash(run.CurrentState));
                }
                Assert.AreEqual(RunState.Won, run.State);
                return seen;
            };
            CollectionAssert.AreEqual(play(), play());
        }

        [Test]
        public void TheHashSeesTheType_AndUntypedStatesHashAsBefore()
        {
            BoardState legacy = Level01Fixture.CreateState();
            Assert.AreEqual(5053138389503773964UL, StateHasher.Hash(legacy), "golden value from before package types");

            Func<string, ulong> hash = type => StateHasher.Hash(Level01Fixture.CreateState().With(type));
            Assert.AreEqual(StateHasher.Hash(legacy), hash(null));
            var typed = new[] { hash("A"), hash("B"), hash("C"), hash("AB") };
            Assert.AreEqual(4, typed.Distinct().Count());
            CollectionAssert.DoesNotContain(typed, StateHasher.Hash(legacy));
            Assert.AreEqual(hash("A"), hash("A"));

            // the same types dealt to other parcels is another state
            BoardLayout layout = Line(Dock());
            var ab = new BoardState(layout, new[] { Parcel("A", "P1"), Parcel("B", "P2", x: 1) });
            var ba = new BoardState(layout, new[] { Parcel("B", "P1"), Parcel("A", "P2", x: 1) });
            Assert.AreNotEqual(StateHasher.Hash(ab), StateHasher.Hash(ba));
        }

        [Test]
        public void Levels01To04_HaveNoTypesAndNoLists()
        {
            // levels 05-08 bring package types in on purpose (ChapterLevelsTests); the first four stay untyped
            foreach (LevelId id in Enum.GetValues(typeof(LevelId)).Cast<LevelId>().Where(l => l <= LevelId.Level04TheCrossroad))
            {
                LevelDefinition level = LevelDefinition.Of(id);
                BoardState start = level.CreateStartState(level.CreatePlan().ToLayout());
                Assert.IsTrue(start.Parcels.All(p => p.PackageTypeId == null), id.ToString());
                for (int x = 0; x < start.Layout.Width; x++)
                    for (int y = 0; y < start.Layout.Height; y++)
                    {
                        DockConfig dock = start.Layout.GetDock(new GridPos(x, y));
                        if (dock != null) Assert.IsEmpty(dock.AcceptedTypes, id.ToString());
                    }
            }
        }
    }

    internal static class PackageTestExtensions
    {
        internal static IEnumerable<BeltCell> BeltsOf(this BoardLayout layout)
        {
            for (int x = 0; x < layout.Width; x++)
                for (int y = 0; y < layout.Height; y++)
                    if (layout.GetBelt(new GridPos(x, y)) != null) yield return layout.GetBelt(new GridPos(x, y));
        }

        /// <summary>The state with every parcel given this type, or none.</summary>
        internal static BoardState With(this BoardState state, string type)
        {
            return new BoardState(state.Layout,
                state.Parcels.Select(p => new ParcelState(p.Id, p.DestinationId, p.Position, packageTypeId: type)),
                state.Tick, state.LastAdmitted);
        }
    }
}
