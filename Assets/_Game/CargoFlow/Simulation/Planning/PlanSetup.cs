using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace CargoFlow.Simulation.Planning
{
    /// <summary>
    /// Immutable level-side planning data: board size, fixed geometry (sources, docks, fixed belts, walls),
    /// the cells where the player may build, and the starting piece inventory. Collections are copied.
    /// </summary>
    public sealed class PlanSetup
    {
        private readonly BoardLayout _fixedLayout;
        private readonly SourceConfig[] _sources;
        private readonly DockConfig[] _docks;
        private readonly BeltCell[] _fixedBelts;
        private readonly HashSet<GridPos> _blocked;
        private readonly HashSet<GridPos> _buildable;

        public int Width { get; }
        public int Height { get; }
        public int StraightCount { get; }
        public int CornerCount { get; }
        public int TJunctionCount { get; }
        public int CrossJunctionCount { get; }
        public int DiverterCount { get; }
        public int MergerCount { get; }
        /// <summary>The level refuses a piece whose ports cannot join what surrounds it. See <see cref="PortRules"/>.</summary>
        public bool ChecksConnections { get; }

        // Read-only wrappers: the backing arrays stay private and cannot be recovered by casting.
        private readonly ReadOnlyCollection<SourceConfig> _sourcesView;
        private readonly ReadOnlyCollection<DockConfig> _docksView;
        private readonly ReadOnlyCollection<BeltCell> _fixedBeltsView;

        public IReadOnlyList<SourceConfig> Sources => _sourcesView;
        public IReadOnlyList<DockConfig> Docks => _docksView;
        public IReadOnlyList<BeltCell> FixedBelts => _fixedBeltsView;

        /// <summary>
        /// The package types the level's parcels have, in the order the player is shown them; empty for a level whose
        /// parcels have none. A diverter placed on a level with package types sorts them (see BuildPlan.TrySetSort).
        /// </summary>
        public IReadOnlyList<string> PackageTypes { get; }

        public PlanSetup(int width, int height,
            IEnumerable<SourceConfig> sources, IEnumerable<DockConfig> docks, IEnumerable<BeltCell> fixedBelts,
            IEnumerable<GridPos> blockedCells, IEnumerable<GridPos> buildableCells,
            int straightCount, int cornerCount, bool checkConnections = false, int tJunctionCount = 0,
            int crossJunctionCount = 0, int diverterCount = 0, int mergerCount = 0, IEnumerable<string> packageTypes = null)
        {
            if (straightCount < 0) throw new ArgumentOutOfRangeException(nameof(straightCount), "Inventory cannot be negative.");
            if (cornerCount < 0) throw new ArgumentOutOfRangeException(nameof(cornerCount), "Inventory cannot be negative.");

            if (tJunctionCount < 0) throw new ArgumentOutOfRangeException(nameof(tJunctionCount), "Inventory cannot be negative.");
            if (crossJunctionCount < 0)
                throw new ArgumentOutOfRangeException(nameof(crossJunctionCount), "Inventory cannot be negative.");
            if (diverterCount < 0) throw new ArgumentOutOfRangeException(nameof(diverterCount), "Inventory cannot be negative.");
            if (mergerCount < 0) throw new ArgumentOutOfRangeException(nameof(mergerCount), "Inventory cannot be negative.");

            _sources = Copy(sources);
            _docks = Copy(docks);
            _fixedBelts = Copy(fixedBelts);
            _sourcesView = Array.AsReadOnly(_sources);
            _docksView = Array.AsReadOnly(_docks);
            _fixedBeltsView = Array.AsReadOnly(_fixedBelts);

            // BoardLayout validates bounds, null elements and one-object-per-cell for the fixed geometry.
            _fixedLayout = new BoardLayout(width, height, _fixedBelts, _sources, _docks);
            Width = width;
            Height = height;
            StraightCount = straightCount;
            CornerCount = cornerCount;
            TJunctionCount = tJunctionCount;
            CrossJunctionCount = crossJunctionCount;
            DiverterCount = diverterCount;
            MergerCount = mergerCount;
            ChecksConnections = checkConnections;

            var types = new List<string>();
            if (packageTypes != null)
            {
                foreach (string type in packageTypes)
                {
                    if (string.IsNullOrEmpty(type) || type.Trim().Length == 0)
                        throw new ArgumentException("A package type ID is required.", nameof(packageTypes));
                    if (types.Contains(type))
                        throw new ArgumentException("Package type " + type + " is listed twice.", nameof(packageTypes));
                    types.Add(type);
                }
            }
            PackageTypes = types.AsReadOnly();

            _blocked = ToCellSet(blockedCells, nameof(blockedCells));
            _buildable = ToCellSet(buildableCells, nameof(buildableCells));

            foreach (var cell in _blocked)
                if (HasFixedObject(cell))
                    throw new ArgumentException("Blocked cell " + cell + " overlaps a source, dock or fixed belt.", nameof(blockedCells));
            foreach (var cell in _buildable)
            {
                if (HasFixedObject(cell))
                    throw new ArgumentException("Buildable cell " + cell + " overlaps a source, dock or fixed belt.", nameof(buildableCells));
                if (_blocked.Contains(cell))
                    throw new ArgumentException("Cell " + cell + " cannot be both blocked and buildable.", nameof(buildableCells));
            }
        }

        public bool InBounds(GridPos p) { return _fixedLayout.InBounds(p); }

        /// <summary>True for walls, sources, docks and fixed belts. False for free cells and for cells outside the board.</summary>
        public bool IsBlocked(GridPos p) { return _blocked.Contains(p) || HasFixedObject(p); }

        /// <summary>True for a cell with an obstacle (crates) on it, not a machine or fixed belt.</summary>
        public bool IsObstacle(GridPos p) { return _blocked.Contains(p); }

        /// <summary>The cells with obstacles on them.</summary>
        public System.Collections.Generic.IEnumerable<GridPos> Obstacles => _blocked;

        public bool IsBuildable(GridPos p) { return _buildable.Contains(p); }

        /// <summary>The level's own belt on the cell, or null.</summary>
        public BeltCell GetFixedBelt(GridPos p) { return _fixedLayout.GetBelt(p); }

        public SourceConfig GetSource(GridPos p) { return _fixedLayout.GetSource(p); }

        public DockConfig GetDock(GridPos p) { return _fixedLayout.GetDock(p); }

        private bool HasFixedObject(GridPos p)
        {
            return _fixedLayout.GetBelt(p) != null || _fixedLayout.GetSource(p) != null || _fixedLayout.GetDock(p) != null;
        }

        private HashSet<GridPos> ToCellSet(IEnumerable<GridPos> cells, string paramName)
        {
            var set = new HashSet<GridPos>();
            if (cells == null) return set;
            foreach (var c in cells)
            {
                if (!_fixedLayout.InBounds(c)) throw new ArgumentException("Cell " + c + " is outside the board.", paramName);
                if (!set.Add(c)) throw new ArgumentException("Cell " + c + " is listed more than once.", paramName);
            }
            return set;
        }

        private static T[] Copy<T>(IEnumerable<T> items) where T : class
        {
            return items == null ? new T[0] : new List<T>(items).ToArray();
        }
    }
}
