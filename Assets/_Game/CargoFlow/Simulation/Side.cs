using System;

namespace CargoFlow.Simulation
{
    /// <summary>Cell edge / travel direction. North is +Y, East is +X.</summary>
    public enum Side
    {
        North = 0,
        East = 1,
        South = 2,
        West = 3
    }

    public static class SideExtensions
    {
        public static Side Opposite(this Side side)
        {
            return (Side)(((int)side + 2) & 3);
        }

        public static bool IsAdjacentTo(this Side a, Side b)
        {
            return a != b && a != b.Opposite();
        }

        public static GridPos Step(this GridPos pos, Side side)
        {
            switch (side)
            {
                case Side.North: return new GridPos(pos.X, pos.Y + 1);
                case Side.East: return new GridPos(pos.X + 1, pos.Y);
                case Side.South: return new GridPos(pos.X, pos.Y - 1);
                case Side.West: return new GridPos(pos.X - 1, pos.Y);
                default: throw new ArgumentOutOfRangeException(nameof(side));
            }
        }
    }
}
