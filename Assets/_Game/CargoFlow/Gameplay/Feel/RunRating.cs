using System.Collections.Generic;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using UnityEngine;

namespace CargoFlow.Gameplay.Feel
{
    /// <summary>
    /// Up to three stars for a won run, each for a reason the player can read and aim for: the parcels were delivered;
    /// the level was solved without a failed run first; every piece the player placed carried a parcel (no spare parts).
    /// Rewards understanding and tidy routes, never speed. A failed run earns none.
    /// </summary>
    public readonly struct RunRating
    {
        public const string DeliveredLabel = "Delivered", FirstTryLabel = "First try", TidyLabel = "No spare parts";

        public readonly bool Delivered;
        public readonly bool FirstTry;
        public readonly bool Tidy;

        public RunRating(bool delivered, bool firstTry, bool tidy)
        {
            Delivered = delivered;
            FirstTry = delivered && firstTry;
            Tidy = delivered && tidy;
        }

        public int Stars => (Delivered ? 1 : 0) + (FirstTry ? 1 : 0) + (Tidy ? 1 : 0);

        public bool Earned(int star)
        {
            switch (star)
            {
                case 0: return Delivered;
                case 1: return FirstTry;
                case 2: return Tidy;
                default: return false;
            }
        }

        public static string Label(int star)
        {
            return star == 0 ? DeliveredLabel : star == 1 ? FirstTryLabel : TidyLabel;
        }

        /// <param name="won">The run delivered every parcel.</param>
        /// <param name="failedRunsBefore">Runs of this level that failed before this one, since the level was opened.</param>
        /// <param name="plan">The plan that was run.</param>
        /// <param name="travelled">Every cell a parcel stood on during the run.</param>
        public static RunRating Rate(bool won, int failedRunsBefore, BuildPlan plan, ICollection<GridPos> travelled)
        {
            return new RunRating(won, failedRunsBefore == 0, UnusedPieces(plan, travelled) == 0);
        }

        /// <summary>Player-placed pieces no parcel stood on.</summary>
        public static int UnusedPieces(BuildPlan plan, ICollection<GridPos> travelled)
        {
            int unused = 0;
            PlanSetup setup = plan.Setup;
            for (int x = 0; x < setup.Width; x++)
                for (int y = 0; y < setup.Height; y++)
                {
                    var cell = new GridPos(x, y);
                    if (plan.GetPiece(cell) != null && !travelled.Contains(cell)) unused++;
                }
            return unused;
        }
    }

    /// <summary>The best star count per level, kept on the device.</summary>
    public static class RatingStore
    {
        private const string Prefix = "cf.stars.";

        public static int Best(string levelId)
        {
            try { return PlayerPrefs.GetInt(Prefix + levelId, 0); }
            catch { return 0; }
        }

        /// <summary>Keeps the result if it beats the best so far; true if it did.</summary>
        public static bool Record(string levelId, int stars)
        {
            if (string.IsNullOrEmpty(levelId) || stars <= Best(levelId)) return false;
            try
            {
                PlayerPrefs.SetInt(Prefix + levelId, stars);
                PlayerPrefs.Save();
            }
            catch { /* storage unavailable: the result still shows */ }
            return true;
        }
    }
}
