namespace CargoFlow.Simulation.Planning
{
    /// <summary>Short player-facing sentences for planning results. Plain text only; no colour dependence.</summary>
    public static class PlanFeedback
    {
        public const string Intro = "Select the Straight belt, then tap a highlighted cell.";

        public static string Describe(PlanResult result)
        {
            switch (result)
            {
                case PlanResult.Ok: return "Done.";
                case PlanResult.OutOfBounds: return "That is outside the board.";
                case PlanResult.Blocked: return "Something fixed is already there.";
                case PlanResult.NotBuildable: return "You can only build on highlighted cells.";
                case PlanResult.Occupied: return "A belt is already on that cell.";
                case PlanResult.NoInventory: return "No Straight belts left. Undo or Reset to get one back.";
                case PlanResult.InvalidOrientation: return "That piece cannot face that way.";
                case PlanResult.NoPiece: return "There is no belt on that cell.";
                case PlanResult.NothingToUndo: return "Nothing to undo.";
                default: return "That did not work.";
            }
        }
    }
}
