using System;
using System.Collections.Generic;

namespace CargoFlow.Simulation.Planning
{
    /// <summary>
    /// The player's editable belt plan on top of a <see cref="PlanSetup"/>. Every action either succeeds (PlanResult.Ok,
    /// pushes one command onto the undo history) or fails and changes nothing, including inventory and history.
    /// Undo is command-based: each command stores only what it needs to reverse itself, never a board snapshot.
    /// Reset is not undoable; it clears the history.
    /// </summary>
    public sealed class BuildPlan
    {
        private readonly PlanSetup _setup;
        private readonly Dictionary<GridPos, PlacedPiece> _placed = new Dictionary<GridPos, PlacedPiece>();
        private readonly Stack<IPlanCommand> _history = new Stack<IPlanCommand>();
        private int _straightRemaining;
        private int _cornerRemaining;
        private int _junctionRemaining;
        private int _crossRemaining;
        private int _diverterRemaining;
        private int _mergerRemaining;

        public BuildPlan(PlanSetup setup)
        {
            _setup = setup ?? throw new ArgumentNullException(nameof(setup));
            _straightRemaining = setup.StraightCount;
            _cornerRemaining = setup.CornerCount;
            _junctionRemaining = setup.TJunctionCount;
            _crossRemaining = setup.CrossJunctionCount;
            _diverterRemaining = setup.DiverterCount;
            _mergerRemaining = setup.MergerCount;
        }

        public PlanSetup Setup => _setup;
        public int PlacedCount => _placed.Count;
        public int UndoDepth => _history.Count;
        public bool CanUndo => _history.Count > 0;

        public int GetRemaining(PieceKind kind)
        {
            switch (kind)
            {
                case PieceKind.Straight: return _straightRemaining;
                case PieceKind.Corner: return _cornerRemaining;
                case PieceKind.TJunction: return _junctionRemaining;
                case PieceKind.CrossJunction: return _crossRemaining;
                case PieceKind.Diverter: return _diverterRemaining;
                case PieceKind.Merger: return _mergerRemaining;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        /// <summary>The player-placed piece at the cell, or null.</summary>
        public PlacedPiece GetPiece(GridPos position)
        {
            PlacedPiece piece;
            return _placed.TryGetValue(position, out piece) ? piece : null;
        }

        /// <summary>The belt on the cell, whether the level's own or the player's, or null.</summary>
        public BeltCell GetBelt(GridPos position)
        {
            PlacedPiece piece = GetPiece(position);
            return piece != null ? piece.ToBeltCell(position) : _setup.GetFixedBelt(position);
        }

        /// <summary>What <see cref="TryPlace"/> would answer, without changing anything.</summary>
        public PlanResult CheckPlace(GridPos position, PieceKind kind, Side entry, Side exit)
        {
            if (!_setup.InBounds(position)) return PlanResult.OutOfBounds;
            if (_setup.IsBlocked(position)) return PlanResult.Blocked;
            if (!_setup.IsBuildable(position)) return PlanResult.NotBuildable;
            if (_placed.ContainsKey(position)) return PlanResult.Occupied;
            if (!PlacedPiece.IsValid(kind, entry, exit)) return PlanResult.InvalidOrientation;
            if (GetRemaining(kind) <= 0) return PlanResult.NoInventory;
            if (_setup.ChecksConnections && !PortRules.Joins(this, position, kind, entry, exit)) return PlanResult.BadConnection;
            return PlanResult.Ok;
        }

        public PlanResult TryPlace(GridPos position, PieceKind kind, Side entry, Side exit)
        {
            PlanResult check = CheckPlace(position, kind, entry, exit);
            if (check != PlanResult.Ok) return check;

            Put(position, new PlacedPiece(kind, entry, exit, NewRule(kind)));
            _history.Push(new PlaceCommand(position));
            return PlanResult.Ok;
        }

        // A diverter placed on a level with package types starts by sending every type LEFT: one clear, visible state the
        // player then changes. Every other piece, and a diverter on a level without types, has no rule.
        private SortRule NewRule(PieceKind kind)
        {
            return kind == PieceKind.Diverter && _setup.PackageTypes.Count > 0
                ? SortRule.AllTo(_setup.PackageTypes, SortTurn.Left)
                : null;
        }

        /// <summary>
        /// Sends one package type out of the given side of the placed sorting diverter. Undone like a rotation. Sending a
        /// type the way it already goes is Ok and changes nothing, so it adds nothing to the history.
        /// </summary>
        public PlanResult TrySetSort(GridPos position, string packageTypeId, SortTurn turn)
        {
            if (!_setup.InBounds(position)) return PlanResult.OutOfBounds;
            PlacedPiece before = GetPiece(position);
            if (before == null) return PlanResult.NoPiece;
            if (before.Sort == null || !before.Sort.Covers(packageTypeId)) return PlanResult.NotSortable;
            if (turn != SortTurn.Left && turn != SortTurn.Right) return PlanResult.InvalidOrientation;
            if (before.Sort.TurnFor(packageTypeId) == turn) return PlanResult.Ok;

            _placed[position] = before.WithSort(before.Sort.With(packageTypeId, turn));
            _history.Push(new RotateCommand(position, before));
            return PlanResult.Ok;
        }

        /// <summary>Rotates the placed piece 90 degrees clockwise.</summary>
        public PlanResult TryRotate(GridPos position)
        {
            if (!_setup.InBounds(position)) return PlanResult.OutOfBounds;
            PlacedPiece before = GetPiece(position);
            if (before == null) return PlanResult.NoPiece;

            PlacedPiece after = before.RotatedClockwise();
            if (_setup.ChecksConnections && !PortRules.Joins(this, position, after.Kind, after.Entry, after.Exit))
                return PlanResult.BadConnection;

            _placed[position] = after;
            _history.Push(new RotateCommand(position, before));
            return PlanResult.Ok;
        }

        /// <summary>
        /// Turns the placed piece to the given sides; its kind and the inventory stay as they are. Undone like a rotation.
        /// </summary>
        public PlanResult TryReorient(GridPos position, Side entry, Side exit)
        {
            if (!_setup.InBounds(position)) return PlanResult.OutOfBounds;
            PlacedPiece before = GetPiece(position);
            if (before == null) return PlanResult.NoPiece;
            if (!PlacedPiece.IsValid(before.Kind, entry, exit)) return PlanResult.InvalidOrientation;
            if (_setup.ChecksConnections && !PortRules.Joins(this, position, before.Kind, entry, exit)) return PlanResult.BadConnection;

            _placed[position] = before.Turned(entry, exit);
            _history.Push(new RotateCommand(position, before));
            return PlanResult.Ok;
        }

        /// <summary>Removes the placed piece and returns it to inventory. Fixed belts cannot be removed.</summary>
        public PlanResult TryRemove(GridPos position)
        {
            if (!_setup.InBounds(position)) return PlanResult.OutOfBounds;
            PlacedPiece piece = GetPiece(position);
            if (piece == null) return PlanResult.NoPiece;

            Take(position);
            _history.Push(new RemoveCommand(position, piece));
            return PlanResult.Ok;
        }

        /// <summary>Reverses the most recent successful action.</summary>
        public PlanResult TryUndo()
        {
            if (_history.Count == 0) return PlanResult.NothingToUndo;
            _history.Pop().Undo(this);
            return PlanResult.Ok;
        }

        /// <summary>Removes every player-placed piece, restores the original inventory and clears the undo history.</summary>
        public void Reset()
        {
            _placed.Clear();
            _history.Clear();
            _straightRemaining = _setup.StraightCount;
            _cornerRemaining = _setup.CornerCount;
            _junctionRemaining = _setup.TJunctionCount;
            _crossRemaining = _setup.CrossJunctionCount;
            _diverterRemaining = _setup.DiverterCount;
            _mergerRemaining = _setup.MergerCount;
        }

        /// <summary>
        /// Builds a BoardLayout for TickResolver from the fixed belts, sources and docks plus the current placed pieces.
        /// The result is an independent snapshot; later plan edits do not change it.
        /// </summary>
        public BoardLayout ToLayout()
        {
            var belts = new List<BeltCell>(_setup.FixedBelts);
            foreach (var entry in _placed)
                belts.Add(entry.Value.ToBeltCell(entry.Key));
            return new BoardLayout(_setup.Width, _setup.Height, belts, _setup.Sources, _setup.Docks);
        }

        // ---- internal state changes shared by actions and commands ----

        private void Put(GridPos position, PlacedPiece piece)
        {
            _placed[position] = piece;
            Count(piece.Kind, -1);
        }

        private PlacedPiece Take(GridPos position)
        {
            PlacedPiece piece = _placed[position];
            _placed.Remove(position);
            Count(piece.Kind, 1);
            return piece;
        }

        private void Count(PieceKind kind, int change)
        {
            switch (kind)
            {
                case PieceKind.Straight: _straightRemaining += change; break;
                case PieceKind.Corner: _cornerRemaining += change; break;
                case PieceKind.CrossJunction: _crossRemaining += change; break;
                case PieceKind.Diverter: _diverterRemaining += change; break;
                case PieceKind.Merger: _mergerRemaining += change; break;
                default: _junctionRemaining += change; break;
            }
        }

        // ---- commands ----

        private interface IPlanCommand
        {
            void Undo(BuildPlan plan);
        }

        private sealed class PlaceCommand : IPlanCommand
        {
            private readonly GridPos _position;
            public PlaceCommand(GridPos position) { _position = position; }
            public void Undo(BuildPlan plan) { plan.Take(_position); }
        }

        private sealed class RotateCommand : IPlanCommand
        {
            private readonly GridPos _position;
            private readonly PlacedPiece _before;
            public RotateCommand(GridPos position, PlacedPiece before) { _position = position; _before = before; }
            public void Undo(BuildPlan plan) { plan._placed[_position] = _before; }
        }

        private sealed class RemoveCommand : IPlanCommand
        {
            private readonly GridPos _position;
            private readonly PlacedPiece _piece;
            public RemoveCommand(GridPos position, PlacedPiece piece) { _position = position; _piece = piece; }
            public void Undo(BuildPlan plan) { plan.Put(_position, _piece); }
        }
    }
}
