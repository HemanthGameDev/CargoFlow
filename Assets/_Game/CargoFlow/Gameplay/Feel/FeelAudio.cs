using System.Collections.Generic;
using UnityEngine;

namespace CargoFlow.Gameplay.Feel
{
    /// <summary>
    /// Plays the feedback sounds (rendered takes, or their synthesised fallbacks) through a small pool of 2D voices, with a little pitch variety so repeated
    /// actions do not sound mechanical, and a per-sound cooldown so a burst of events never stacks into noise. Also
    /// keeps a quiet factory room tone running that swells a little while the belts run.
    /// </summary>
    public sealed class FeelAudio : MonoBehaviour
    {
        private const int Voices = 8;
        private const float PlanAmbience = 0.05f, RunAmbience = 0.11f;

        private static AudioClip _roomTone; // made once, shared
        private readonly Dictionary<Sfx, float> _lastPlayed = new Dictionary<Sfx, float>();
        private readonly Dictionary<Sfx, int> _lastTake = new Dictionary<Sfx, int>();
        private AudioSource[] _voices;
        private AudioSource _ambience;
        private int _next;
        private float _ambienceTarget = PlanAmbience;

        /// <summary>A sound player under the parent; roomTone false leaves out the factory hum (menus, the loading shutter).</summary>
        public static FeelAudio Create(Transform parent, bool roomTone = true)
        {
            var go = new GameObject("FeelAudio");
            go.transform.SetParent(parent, false);
            var audio = go.AddComponent<FeelAudio>();
            audio.Build(roomTone);
            return audio;
        }

        private void Build(bool roomTone)
        {
            _voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++) _voices[i] = NewSource(false);

            if (!roomTone) return;
            _ambience = NewSource(true);
            if (_roomTone == null) _roomTone = ProceduralSfx.Clip("CF_RoomTone", ProceduralSfx.RoomTone());
            _ambience.clip = _roomTone;
            _ambience.volume = 0f;
            _ambience.Play();
        }

        private AudioSource NewSource(bool loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f; // the board fills the screen: 2D sound reads best
            return source;
        }

        /// <summary>Plays a sound. pitch multiplies the voice's pitch; variety adds a small random spread.</summary>
        public void Play(Sfx sound, float volume = 1f, float pitch = 1f, float variety = 0.04f)
        {
            if (FeelSettings.Muted || _voices == null) return;
            float now = Time.unscaledTime;
            if (_lastPlayed.TryGetValue(sound, out float last) && now - last < 0.035f) return; // same frame burst
            _lastPlayed[sound] = now;

            AudioSource voice = _voices[_next];
            _next = (_next + 1) % _voices.Length;
            voice.Stop();
            voice.clip = Take(sound);
            voice.pitch = pitch * (1f + Random.Range(-variety, variety));
            voice.volume = Mathf.Clamp01(volume) * FeelSettings.Volume;
            voice.Play();
            if (SfxBank.IsStinger(sound)) MusicDirector.Duck(voice.clip.length);
        }

        // one of the sound's takes, never the same one twice running
        private AudioClip Take(Sfx sound)
        {
            AudioClip[] takes = SfxBank.Takes(sound);
            if (takes.Length == 1) return takes[0];
            int last = _lastTake.TryGetValue(sound, out int l) ? l : -1;
            int pick = Random.Range(0, takes.Length - 1);
            if (pick >= last && last >= 0) pick++;
            _lastTake[sound] = pick;
            return takes[pick];
        }

        /// <summary>Running belts make the room a little louder.</summary>
        public void SetRunning(bool running)
        {
            _ambienceTarget = running ? RunAmbience : PlanAmbience;
        }

        private void Update()
        {
            if (_ambience == null) return;
            float target = FeelSettings.Muted ? 0f : _ambienceTarget * FeelSettings.Volume;
            _ambience.volume = Mathf.MoveTowards(_ambience.volume, target, Time.unscaledDeltaTime * 0.15f);
        }
    }
}
