using System;

namespace CargoFlow.Simulation
{
    public readonly struct GridPos : IEquatable<GridPos>
    {
        public readonly int X;
        public readonly int Y;

        public GridPos(int x, int y)
        {
            X = x;
            Y = y;
        }

        public bool Equals(GridPos other) { return X == other.X && Y == other.Y; }
        public override bool Equals(object obj) { return obj is GridPos other && Equals(other); }
        public override int GetHashCode() { return (X * 397) ^ Y; } // in-memory use only, never persisted
        public static bool operator ==(GridPos a, GridPos b) { return a.Equals(b); }
        public static bool operator !=(GridPos a, GridPos b) { return !a.Equals(b); }
        public override string ToString() { return "(" + X + "," + Y + ")"; }
    }
}
