namespace CargoFlow.Simulation.Planning
{
    /// <summary>
    /// Pure grid/world mapping for a board whose cell (x, y) is centred at world (x, y) on the ground plane, using
    /// world X for grid X and world Z for grid Y. Each cell covers [x - 0.5, x + 0.5) in both axes.
    /// </summary>
    public static class GridMapper
    {
        public static bool TryWorldToCell(float worldX, float worldZ, int width, int height, out GridPos cell)
        {
            cell = default(GridPos);
            // Written so NaN fails the test, and so the float-to-int cast below is always in range.
            if (!(worldX >= -0.5f && worldX < width - 0.5f)) return false;
            if (!(worldZ >= -0.5f && worldZ < height - 0.5f)) return false;

            cell = new GridPos((int)System.Math.Floor(worldX + 0.5f), (int)System.Math.Floor(worldZ + 0.5f));
            return true;
        }

        public static void CellCenter(GridPos cell, out float worldX, out float worldZ)
        {
            worldX = cell.X;
            worldZ = cell.Y;
        }
    }
}
