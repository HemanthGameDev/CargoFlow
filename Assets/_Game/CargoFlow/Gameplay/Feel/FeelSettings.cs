using UnityEngine;

namespace CargoFlow.Gameplay.Feel
{
    /// <summary>
    /// Player comfort settings for presentation feedback, kept on the device. Sound can be muted and music and effects have their own volume; reduced motion turns
    /// off camera shake, camera kicks and confetti. Nothing here affects the simulation.
    /// </summary>
    public static class FeelSettings
    {
        private const string MutedKey = "cf.feel.muted";
        private const string ReducedMotionKey = "cf.feel.reducedMotion";
        private const string VolumeKey = "cf.feel.volume";
        private const string MusicKey = "cf.feel.music";

        public static bool Muted
        {
            get { return Read(MutedKey, 0) == 1; }
            set { Write(MutedKey, value ? 1 : 0); }
        }

        public static bool ReducedMotion
        {
            get { return Read(ReducedMotionKey, 0) == 1; }
            set { Write(ReducedMotionKey, value ? 1 : 0); }
        }

        /// <summary>Master effects volume, 0..1.</summary>
        public static float Volume
        {
            get
            {
                try { return Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 0.8f)); }
                catch { return 0.8f; }
            }
            set
            {
                try { PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(value)); }
                catch { /* storage unavailable: keep playing with the default */ }
            }
        }

        /// <summary>Music volume, 0..1 (sound effects use <see cref="Volume"/>; Muted silences both).</summary>
        public static float MusicVolume
        {
            get
            {
                try { return Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 0.7f)); }
                catch { return 0.7f; }
            }
            set
            {
                try { PlayerPrefs.SetFloat(MusicKey, Mathf.Clamp01(value)); }
                catch { /* storage unavailable: keep playing with the default */ }
            }
        }

        private static int Read(string key, int fallback)
        {
            try { return PlayerPrefs.GetInt(key, fallback); }
            catch { return fallback; }
        }

        private static void Write(string key, int value)
        {
            try { PlayerPrefs.SetInt(key, value); }
            catch { /* storage unavailable: the setting lasts for this session only */ }
        }
    }
}
