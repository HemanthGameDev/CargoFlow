using System.Collections.Generic;
using UnityEngine;

namespace CargoFlow.Gameplay.Feel
{
    /// <summary>
    /// The clips each feedback sound can use. The rendered set in Resources/Audio/Sfx (several takes of the frequent
    /// sounds, so repeats never sound copy-pasted) is preferred; the win and fail moments use the musical stingers; any
    /// sound without a rendered file falls back to its procedural version. Clips are made once and shared by every player.
    /// </summary>
    public static class SfxBank
    {
        public const string SfxFolder = "Audio/Sfx/";
        public const string StingerWin = "Audio/Music/stinger_win", StingerFail = "Audio/Music/stinger_fail";
        private const int MaxTakes = 4;

        private static readonly Dictionary<Sfx, AudioClip[]> Cache = new Dictionary<Sfx, AudioClip[]>();

        /// <summary>The takes for a sound (at least one).</summary>
        public static AudioClip[] Takes(Sfx sound)
        {
            if (Cache.TryGetValue(sound, out AudioClip[] takes) && takes.Length > 0 && takes[0] != null) return takes;
            takes = Load(sound);
            Cache[sound] = takes;
            return takes;
        }

        /// <summary>True when a sound plays from a rendered file rather than its procedural fallback.</summary>
        public static bool IsRendered(Sfx sound)
        {
            AudioClip first = Takes(sound)[0];
            return first != null && !first.name.StartsWith("CF_");
        }

        /// <summary>A stinger plays over the music, which ducks under it.</summary>
        public static bool IsStinger(Sfx sound) { return sound == Sfx.Win || sound == Sfx.Fail; }

        private static AudioClip[] Load(Sfx sound)
        {
            var found = new List<AudioClip>();
            if (sound == Sfx.Win || sound == Sfx.Fail)
            {
                AudioClip stinger = Resources.Load<AudioClip>(sound == Sfx.Win ? StingerWin : StingerFail);
                if (stinger != null) found.Add(stinger);
            }
            else
            {
                string stem = SfxFolder + "sfx_" + sound.ToString().ToLowerInvariant() + "_";
                for (int take = 1; take <= MaxTakes; take++)
                {
                    AudioClip clip = Resources.Load<AudioClip>(stem + take);
                    if (clip == null) break;
                    found.Add(clip);
                }
            }
            if (found.Count == 0) found.Add(ProceduralSfx.Clip("CF_" + sound, ProceduralSfx.Samples(sound)));
            return found.ToArray();
        }
    }
}
