using CargoFlow.Simulation;
using UnityEngine;

namespace CargoFlow.Gameplay.Tutorial
{
    /// <summary>
    /// What a player has already been shown, kept on the device: the first-level walkthrough and one "new piece" card per
    /// mechanic. Nothing here touches the simulation or the stars.
    /// </summary>
    public static class TutorialProgress
    {
        public const string BasicsKey = "cf.tutorial.basics";
        private const string PiecePrefix = "cf.tutorial.piece.";
        public const string SortingKey = "cf.tutorial.sorting";

        /// <summary>The pieces that get a card the first time a level offers them, in the order the journey meets them.</summary>
        public static readonly PieceKind[] Introduced =
            { PieceKind.Corner, PieceKind.TJunction, PieceKind.CrossJunction, PieceKind.Diverter, PieceKind.Merger };

        public static bool BasicsDone
        {
            get { return Read(BasicsKey); }
            set { Write(BasicsKey, value); }
        }

        /// <summary>The sorting card: shown the first time a diverter sorts by package type.</summary>
        public static bool SortingSeen
        {
            get { return Read(SortingKey); }
            set { Write(SortingKey, value); }
        }

        public static bool PieceSeen(PieceKind kind) { return Read(PiecePrefix + kind); }

        public static void MarkPieceSeen(PieceKind kind) { Write(PiecePrefix + kind, true); }

        /// <summary>Shows everything again from the start (Settings: replay the tutorial).</summary>
        public static void ResetAll()
        {
            Write(BasicsKey, false);
            foreach (PieceKind kind in Introduced) Write(PiecePrefix + kind, false);
            Write(SortingKey, false);
        }

        private static bool Read(string key)
        {
            try { return PlayerPrefs.GetInt(key, 0) == 1; }
            catch { return false; }
        }

        private static void Write(string key, bool value)
        {
            try { PlayerPrefs.SetInt(key, value ? 1 : 0); }
            catch { /* storage unavailable: it lasts for this session only */ }
        }
    }
}
