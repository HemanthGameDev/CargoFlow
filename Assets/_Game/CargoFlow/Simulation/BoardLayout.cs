using System;
using System.Collections.Generic;

namespace CargoFlow.Simulation
{
    /// <summary>Immutable board structure: dimensions and the fixed contents of each cell. At most one object per cell.</summary>
    public sealed class BoardLayout
    {
        private readonly BeltCell[] _belts;
        private readonly SourceConfig[] _sources;
        private readonly DockConfig[] _docks;

        public int Width { get; }
        public int Height { get; }

        public BoardLayout(int width, int height,
            IEnumerable<BeltCell> belts, IEnumerable<SourceConfig> sources, IEnumerable<DockConfig> docks)
        {
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
            Width = width;
            Height = height;

            int count = width * height;
            _belts = new BeltCell[count];
            _sources = new SourceConfig[count];
            _docks = new DockConfig[count];
            var occupied = new bool[count];

            if (belts != null)
                foreach (var b in belts)
                {
                    if (b == null) throw new ArgumentException("belts contains a null element.", nameof(belts));
                    _belts[Claim(b.Position, occupied)] = b;
                }
            if (sources != null)
                foreach (var s in sources)
                {
                    if (s == null) throw new ArgumentException("sources contains a null element.", nameof(sources));
                    _sources[Claim(s.Position, occupied)] = s;
                }
            if (docks != null)
                foreach (var d in docks)
                {
                    if (d == null) throw new ArgumentException("docks contains a null element.", nameof(docks));
                    _docks[Claim(d.Position, occupied)] = d;
                }
        }

        public bool InBounds(GridPos p) { return p.X >= 0 && p.Y >= 0 && p.X < Width && p.Y < Height; }

        public BeltCell GetBelt(GridPos p) { return InBounds(p) ? _belts[Index(p)] : null; }
        public SourceConfig GetSource(GridPos p) { return InBounds(p) ? _sources[Index(p)] : null; }
        public DockConfig GetDock(GridPos p) { return InBounds(p) ? _docks[Index(p)] : null; }

        private int Index(GridPos p) { return p.Y * Width + p.X; }

        private int Claim(GridPos p, bool[] occupied)
        {
            if (!InBounds(p)) throw new ArgumentException("Cell " + p + " is outside the board.");
            int i = Index(p);
            if (occupied[i]) throw new ArgumentException("Cell " + p + " is defined more than once.");
            occupied[i] = true;
            return i;
        }
    }
}
