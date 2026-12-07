using System;

namespace CargoFlow.Simulation.Run
{
    /// <summary>
    /// The points of a won level, part by part, so the result card can show where they came from. A failed run scores
    /// nothing; it counts as a mistake against the next win. Planning (placing, undoing, resetting) is never penalised.
    /// </summary>
    public readonly struct ScoreBreakdown
    {
        public readonly int Deliveries;
        public readonly int Completion;
        public readonly int CleanSolve;
        public readonly int Efficiency;
        /// <summary>Zero or negative: the deduction for failed runs.</summary>
        public readonly int Mistakes;
        public readonly int TimeBonus;
        public readonly int MistakeCount;

        public ScoreBreakdown(int deliveries, int completion, int cleanSolve, int efficiency, int mistakes, int timeBonus, int mistakeCount)
        {
            Deliveries = deliveries;
            Completion = completion;
            CleanSolve = cleanSolve;
            Efficiency = efficiency;
            Mistakes = mistakes;
            TimeBonus = timeBonus;
            MistakeCount = mistakeCount;
        }

        /// <summary>The level's score; never below zero.</summary>
        public int Total => Math.Max(0, Deliveries + Completion + CleanSolve + Efficiency + Mistakes + TimeBonus);
    }

    /// <summary>
    /// The published scoring rules (production plan doc 02 §6). Pure and deterministic: the same inputs always give the
    /// same score, so a server can recompute it from a replayed run.
    /// </summary>
    public static class ScoreRules
    {
        public const int PerDelivery = 100;
        public const int LevelComplete = 500;
        public const int CleanSolveBonus = 300;
        public const int PerSparePiece = 40;
        public const int MaxSparePieces = 5;
        public const int PerMistake = 150;
        public const int PerSecondUnderPar = 2;
        public const int MaxTimeBonus = 300;

        /// <param name="ledger">The ledger of the winning run.</param>
        /// <param name="failedRunsBefore">Runs of this level that failed before the win, since the level was opened.</param>
        /// <param name="unplacedPieces">Inventory pieces the winning plan left in the tray.</param>
        /// <param name="secondsUnderPar">Challenge levels only: whole planning seconds left under par; null elsewhere.</param>
        public static ScoreBreakdown Score(DeliveryLedger ledger, int failedRunsBefore, int unplacedPieces, int? secondsUnderPar = null)
        {
            if (ledger == null) throw new ArgumentNullException(nameof(ledger));
            if (failedRunsBefore < 0) throw new ArgumentOutOfRangeException(nameof(failedRunsBefore));
            if (unplacedPieces < 0) throw new ArgumentOutOfRangeException(nameof(unplacedPieces));
            if (!ledger.AllDelivered) return new ScoreBreakdown(0, 0, 0, 0, 0, 0, failedRunsBefore);

            int time = secondsUnderPar.HasValue ? Math.Min(MaxTimeBonus, Math.Max(0, secondsUnderPar.Value) * PerSecondUnderPar) : 0;
            return new ScoreBreakdown(
                ledger.DeliveredCount * PerDelivery,
                LevelComplete,
                failedRunsBefore == 0 ? CleanSolveBonus : 0,
                Math.Min(unplacedPieces, MaxSparePieces) * PerSparePiece,
                -failedRunsBefore * PerMistake,
                time,
                failedRunsBefore);
        }
    }
}
