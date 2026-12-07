using System;
using System.Collections.Generic;

namespace CargoFlow.Simulation.Run
{
    public enum BranchOutcome
    {
        /// <summary>Exactly one branch delivers, and it was chosen.</summary>
        Delivers = 1,
        /// <summary>Only one branch is connected: it was chosen, and the parcel follows it as far as it goes.</summary>
        OnlyConnection = 2,
        /// <summary>Neither branch is connected: the junction is left unchosen and the run ends on it.</summary>
        NoConnection = 3,
        /// <summary>The branches cannot be told apart. Nothing is chosen: the player has to.</summary>
        Ambiguous = 4
    }

    /// <summary>What was decided about one junction, and why.</summary>
    public sealed class BranchChoice
    {
        /// <summary>The state that was judged, with the junction's exit set if a branch was chosen.</summary>
        public BoardState State { get; }
        public BranchOutcome Outcome { get; }
        public GridPos Junction { get; }
        /// <summary>The side the junction is entered by.</summary>
        public Side Entry { get; }
        /// <summary>The chosen output, or null.</summary>
        public Side? Chosen { get; }
        /// <summary>For an ambiguous junction, a line for the player; otherwise null.</summary>
        public string Explanation { get; }
        /// <summary>For an ambiguous junction, the sides the player is asked among, left to right as the parcel sees
        /// them; otherwise empty.</summary>
        public IReadOnlyList<Side> Options { get; }

        /// <summary>The side on the left of a parcel coming in, on its right, and straight ahead of it.</summary>
        public Side Left => BranchResolver.LeftOf(Entry);
        public Side Right => BranchResolver.RightOf(Entry);
        public Side Straight => Entry.Opposite();

        public bool Offers(Side side)
        {
            for (int i = 0; i < Options.Count; i++)
                if (Options[i] == side) return true;
            return false;
        }

        internal BranchChoice(BoardState state, BranchOutcome outcome, GridPos junction, Side entry, Side? chosen = null,
            string explanation = null, IList<Side> options = null)
        {
            State = state;
            Outcome = outcome;
            Junction = junction;
            Entry = entry;
            Chosen = chosen;
            Explanation = explanation;
            Options = new List<Side>(options ?? new Side[0]).AsReadOnly();
        }
    }

    /// <summary>
    /// Decides which way a passive junction sends a parcel. RunSession asks as a parcel comes up to the junction; the
    /// answer is the same state with the junction's exit fixed, which then runs like any other belt, so there is no
    /// second route model: whether a branch delivers is found by running it (RouteCheck).
    ///
    /// A T-junction's and a diverter's branches are left and right; a cross-junction's are left, straight on and right. The way in is
    /// never one. A branch is connected if the neighbour on that side is a belt or dock entered from the junction.
    ///   None connected                         no exit: the parcel runs on off the junction and is lost.
    ///   One connected                          that one, wherever it leads.
    ///   Several connected, one delivers        that one.
    ///   Several connected, several deliver     the player chooses among those that do.
    ///   Several connected, none delivers       the player chooses among those connected.
    /// Nothing is ever picked at random or by a preferred side.
    /// </summary>
    public static class BranchResolver
    {
        public const string BothDeliver = "Both branches reach the receiver. Choose LEFT or RIGHT.";
        public const string NeitherDelivers = "Neither branch reaches the receiver. Choose LEFT or RIGHT.";

        public static Side LeftOf(Side entry) { return (Side)(((int)entry + 1) & 3); }
        public static Side RightOf(Side entry) { return (Side)(((int)entry + 3) & 3); }

        /// <summary>The outputs a junction of this kind has for a parcel entering by this side: left to right.</summary>
        public static Side[] Branches(PieceKind kind, Side entry)
        {
            return kind == PieceKind.CrossJunction
                ? new[] { LeftOf(entry), entry.Opposite(), RightOf(entry) }
                : new[] { LeftOf(entry), RightOf(entry) };
        }

        /// <summary>Judges the unchosen junction on <paramref name="cell"/> for the parcels of this state.</summary>
        public static BranchChoice Decide(BoardState state, GridPos cell)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            BeltCell junction = state.Layout.GetBelt(cell);
            if (junction == null || junction.HasExit)
                throw new ArgumentException("No unchosen junction on " + cell + ".", nameof(cell));

            Side entry = junction.Entry;
            // A sorting diverter follows its rule (RunSession points it); nothing is chosen for it and nobody is asked.
            if (junction.Sorts) return new BranchChoice(state, BranchOutcome.NoConnection, cell, entry);
            var connected = new List<Side>(3);
            var delivering = new List<Side>(3);
            foreach (Side side in Branches(junction.Kind, entry))
                if (IsConnected(state.Layout, cell, side)) connected.Add(side);

            if (connected.Count == 0) return new BranchChoice(state, BranchOutcome.NoConnection, cell, entry);
            if (connected.Count == 1)
                return new BranchChoice(WithExit(state, cell, connected[0]), BranchOutcome.OnlyConnection, cell, entry,
                    connected[0]);

            foreach (Side side in connected)
            {
                TickResult failure;
                if (RouteCheck.Delivers(WithExit(state, cell, side), out failure)) delivering.Add(side);
            }
            if (delivering.Count == 1)
                return new BranchChoice(WithExit(state, cell, delivering[0]), BranchOutcome.Delivers, cell, entry,
                    delivering[0]);
            List<Side> options = delivering.Count > 1 ? delivering : connected;
            return new BranchChoice(state, BranchOutcome.Ambiguous, cell, entry, null,
                Question(junction.Kind, entry, delivering.Count > 1, options), options);
        }

        private static string Question(PieceKind kind, Side entry, bool deliver, List<Side> options)
        {
            if (kind != PieceKind.CrossJunction) return deliver ? BothDeliver : NeitherDelivers;
            var names = new string[options.Count];
            for (int i = 0; i < options.Count; i++) names[i] = NameOf(entry, options[i]);
            string list = string.Join(", ", names, 0, names.Length - 1) + " or " + names[names.Length - 1];
            return (deliver ? "Several ways reach the receiver. Choose " : "No way reaches the receiver. Choose ") + list + ".";
        }

        /// <summary>STRAIGHT, LEFT or RIGHT: an output as a parcel entering by <paramref name="entry"/> sees it.</summary>
        public static string NameOf(Side entry, Side side)
        {
            if (side == LeftOf(entry)) return "LEFT";
            if (side == RightOf(entry)) return "RIGHT";
            if (side == entry.Opposite()) return "STRAIGHT";
            throw new ArgumentException("The way in is not a way out.", nameof(side));
        }

        /// <summary>Whether the neighbour on that side takes a parcel coming from this cell.</summary>
        public static bool IsConnected(BoardLayout layout, GridPos cell, Side side)
        {
            GridPos next = cell.Step(side);
            BeltCell belt = layout.GetBelt(next);
            if (belt != null) return belt.Accepts(side.Opposite());
            DockConfig dock = layout.GetDock(next);
            return dock != null && dock.Entry == side.Opposite();
        }

        /// <summary>The same state with the junction on <paramref name="cell"/> sending its parcels out of one side.</summary>
        internal static BoardState WithExit(BoardState state, GridPos cell, Side exit)
        {
            return WithBelt(state, cell, state.Layout.GetBelt(cell).Choose(exit));
        }

        /// <summary>The same state with the belt on <paramref name="cell"/> replaced.</summary>
        internal static BoardState WithBelt(BoardState state, GridPos cell, BeltCell replacement)
        {
            BoardLayout layout = state.Layout;
            var belts = new List<BeltCell>();
            var sources = new List<SourceConfig>();
            var docks = new List<DockConfig>();
            for (int x = 0; x < layout.Width; x++)
            {
                for (int y = 0; y < layout.Height; y++)
                {
                    var at = new GridPos(x, y);
                    BeltCell belt = layout.GetBelt(at);
                    if (belt != null) belts.Add(at == cell ? replacement : belt);
                    if (layout.GetSource(at) != null) sources.Add(layout.GetSource(at));
                    if (layout.GetDock(at) != null) docks.Add(layout.GetDock(at));
                }
            }
            var changed = new BoardLayout(layout.Width, layout.Height, belts, sources, docks);
            return new BoardState(changed, state.Parcels, state.Tick, state.LastAdmitted);
        }
    }
}
