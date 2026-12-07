using System.Collections.Generic;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Answers "would this plan deliver every parcel?" by running it silently through the real simulation, so the game
    /// only invites a run (RUN glowing, the tutorial pointing at it) once the route is properly finished. It changes
    /// nothing: the player may still press RUN at any time and learn from a failed run. Presentation only.
    /// A run that stops at a junction to ask the player which way is tried with every answer (a few at most).
    /// The answer is kept until the plan changes (<see cref="PlanSession.PlanRevision"/>).
    /// </summary>
    public sealed class RouteProbe
    {
        /// <summary>Longer than any level's run; a run still going after this is not a finished route.</summary>
        public const int MaxTicks = 400;

        /// <summary>How many whole replays one answer may take while trying junction choices.</summary>
        public const int MaxReplays = 32;

        private readonly PlanSession _session;
        private readonly LevelDefinition _level;
        private int _revision = -1;
        private bool _ready;

        public RouteProbe(PlanSession session, LevelDefinition level)
        {
            _session = session;
            _level = level;
        }

        /// <summary>True when the current plan delivers every parcel.</summary>
        public bool Ready
        {
            get
            {
                if (_session == null || _level == null) return false;
                if (_session.PlanRevision != _revision)
                {
                    _revision = _session.PlanRevision;
                    _ready = Delivers(_level, _session.Plan);
                }
                return _ready;
            }
        }

        /// <summary>True when running <paramref name="plan"/> on <paramref name="level"/> wins.</summary>
        public static bool Delivers(LevelDefinition level, BuildPlan plan)
        {
            if (level == null || plan == null) return false;
            BoardLayout layout;
            try { layout = plan.ToLayout(); }
            catch (System.Exception) { return false; }

            int replays = 0;
            var choices = new List<Side>();
            return Search(level, layout, choices, ref replays);
        }

        // Replays the run with the junction answers chosen so far; at the next question, tries each answer in turn.
        private static bool Search(LevelDefinition level, BoardLayout layout, List<Side> choices, ref int replays)
        {
            if (++replays > MaxReplays) return false;
            RunSession run;
            try { run = new RunSession(level.CreateStartState(layout)); }
            catch (System.Exception) { return false; }

            int answered = 0;
            for (int tick = 0; tick < MaxTicks; tick++)
            {
                if (run.State == RunState.AwaitingChoice)
                {
                    if (answered < choices.Count)
                    {
                        if (!run.ChooseBranch(choices[answered++])) return false;
                        continue;
                    }
                    BranchChoice question = run.PendingChoice;
                    for (int i = 0; i < question.Options.Count; i++)
                    {
                        choices.Add(question.Options[i]);
                        bool won = Search(level, layout, choices, ref replays);
                        choices.RemoveAt(choices.Count - 1);
                        if (won) return true;
                    }
                    return false;
                }
                if (run.State != RunState.Running) break;
                run.Step();
            }
            return run.State == RunState.Won;
        }
    }
}
