namespace CargoFlow.Simulation.Run
{
    /// <summary>
    /// Asks the simulation itself whether a start state delivers: a throwaway RunSession is stepped until it ends. There
    /// is no second route model, so the answer cannot differ from the run that follows.
    /// </summary>
    public static class RouteCheck
    {
        /// <summary>
        /// True if the run ends Won. Otherwise <paramref name="failure"/> is the tick that failed, or null if the run
        /// was still going after every parcel had had time to visit every cell.
        /// </summary>
        public static bool Delivers(BoardState start, out TickResult failure)
        {
            var run = new RunSession(start);
            int limit = start.Layout.Width * start.Layout.Height * (start.Parcels.Count + 1);
            for (int i = 0; i < limit && run.State == RunState.Running; i++) run.Step();
            failure = run.State == RunState.Failed ? run.LastResult : null;
            return run.State == RunState.Won;
        }
    }
}
