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

        public BuildPlan(PlanSetup setup)
        {
            _setup = setup ?? throw new ArgumentNullException(nameof(setup));
            _straightRemaining = setup.StraightCount;
            _cornerRemaining = setup.CornerCount;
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
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        /// <summary>The player-placed piece at the cell, or null.</summary>
        public PlacedPiece GetPiece(GridPos position)
        {
            PlacedPiece piece;
            return _placed.TryGetValue(position, out piece) ? piece : null;
        }

        public PlanResult TryPlace(GridPos position, PieceKind kind, Side entry, Side exit)
        {
            if (!_setup.InBounds(position)) return PlanResult.OutOfBounds;
            if (_setup.IsBlocked(position)) return PlanResult.Blocked;
            if (!_setup.IsBuildable(position)) return PlanResult.NotBuildable;
            if (_placed.ContainsKey(position)) return PlanResult.Occupied;
            if (!PlacedPiece.IsValid(kind, entry, exit)) return PlanResult.InvalidOrientation;
            if (GetRemaining(kind) <= 0) return PlanResult.NoInventory;

            Put(position, new PlacedPiece(kind, entry, exit));
            _history.Push(new PlaceCommand(position));
            return PlanResult.Ok;
        }

        /// <summary>Rotates the placed piece 90 degrees clockwise.</summary>
        public PlanResult TryRotate(GridPos position)
        {
            if (!_setup.InBounds(position)) return PlanResult.OutOfBounds;
            PlacedPiece before = GetPiece(position);
            if (before == null) return PlanResult.NoPiece;

            _placed[position] = before.RotatedClockwise();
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
            if (piece.Kind == PieceKind.Straight) _straightRemaining--; else _cornerRemaining--;
        }

        private PlacedPiece Take(GridPos position)
        {
            PlacedPiece piece = _placed[position];
            _placed.Remove(position);
            if (piece.Kind == PieceKind.Straight) _straightRemaining++; else _cornerRemaining++;
            return piece;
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
