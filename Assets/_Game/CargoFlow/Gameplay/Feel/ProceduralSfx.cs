using System;
using UnityEngine;

namespace CargoFlow.Gameplay.Feel
{
    /// <summary>The feedback sounds the game makes.</summary>
    public enum Sfx
    {
        UiTap = 0,
        Place = 1,
        Remove = 2,
        Rotate = 3,
        Refused = 4,
        RunStart = 5,
        RunStop = 6,
        Release = 7,
        Deliver = 8,
        Win = 9,
        Fail = 10,
        Star = 11,
        Select = 12,
        /// <summary>Air past a piece dropping onto the board.</summary>
        Whoosh = 13
    }

    /// <summary>
    /// Synthesises every feedback sound from code: soft clicks, wooden thunks, bells and a quiet factory room tone.
    /// No audio files, so nothing to license or download, and the same sounds on Android and Web. Pure functions over
    /// sample arrays (deterministic noise), so they can be checked in EditMode tests.
    /// </summary>
    public static class ProceduralSfx
    {
        public const int SampleRate = 44100;

        public static float[] Samples(Sfx sound)
        {
            switch (sound)
            {
                case Sfx.UiTap: return Click(0.045f, 2400f, 0.35f, 11);
                case Sfx.Select: return Click(0.06f, 1600f, 0.4f, 12);
                case Sfx.Whoosh: return Swish();
                case Sfx.Place: return Thunk(190f, 92f, 0.16f, 0.9f, 21);
                case Sfx.Remove: return Thunk(120f, 220f, 0.13f, 0.6f, 22);
                case Sfx.Rotate: return Ratchet();
                case Sfx.Refused: return Buzz();
                case Sfx.RunStart: return MotorStart();
                case Sfx.RunStop: return Thunk(140f, 70f, 0.22f, 0.7f, 23);
                case Sfx.Release: return Puff();
                case Sfx.Deliver: return Bells(new[] { 1318.5f, 1975.5f }, 0.075f, 0.55f, 0.5f);
                case Sfx.Win: return Bells(new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.11f, 1.1f, 0.45f);
                case Sfx.Fail: return Tones(new[] { 392f, 311.1f }, 0.16f, 0.32f);
                case Sfx.Star: return Bells(new[] { 1567.98f }, 0f, 0.6f, 0.5f);
                default: throw new ArgumentOutOfRangeException(nameof(sound));
            }
        }

        /// <summary>A seamless loop of soft room tone: brown noise with a faint low hum.</summary>
        public static float[] RoomTone(float seconds = 4f)
        {
            int n = Mathf.RoundToInt(seconds * SampleRate);
            var raw = new float[n];
            var rng = new System.Random(77);
            float brown = 0f;
            for (int i = 0; i < n; i++)
            {
                brown = (brown + 0.02f * Noise(rng)) / 1.02f;
                float t = i / (float)SampleRate;
                raw[i] = brown * 3.2f + 0.05f * Mathf.Sin(2f * Mathf.PI * 55f * t) + 0.02f * Mathf.Sin(2f * Mathf.PI * 110f * t);
            }
            // crossfade the tail into the head so the loop point is silent of clicks
            int fade = SampleRate / 4;
            var loop = new float[n - fade];
            for (int i = 0; i < loop.Length; i++)
            {
                float v = raw[i];
                if (i < fade)
                {
                    float w = i / (float)fade;
                    v = raw[i] * w + raw[loop.Length + i] * (1f - w);
                }
                loop[i] = v;
            }
            return Normalise(loop, 0.5f, false); // no tail fade: the end must meet the start
        }

        public static AudioClip Clip(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        // ---------- voices ----------

        private static float[] Click(float seconds, float pitch, float noiseMix, int seed)
        {
            int n = Length(seconds);
            var s = new float[n];
            var rng = new System.Random(seed);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 90f);
                float body = Mathf.Sin(2f * Mathf.PI * pitch * t) * (1f - noiseMix);
                float tick = i < SampleRate / 400 ? Noise(rng) * noiseMix : 0f;
                s[i] = (body + tick) * env;
            }
            return Normalise(s, 0.55f);
        }

        // A wooden knock whose pitch slides from start to end: down for a piece set down, up for one lifted away.
        private static float[] Thunk(float startHz, float endHz, float seconds, float level, int seed)
        {
            int n = Length(seconds);
            var s = new float[n];
            var rng = new System.Random(seed);
            float phase = 0f, low = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float k = Mathf.Clamp01(t / seconds);
                float hz = Mathf.Lerp(startHz, endHz, 1f - (1f - k) * (1f - k));
                phase += 2f * Mathf.PI * hz / SampleRate;
                float env = Mathf.Exp(-t * 28f) * Mathf.Clamp01(t * 900f);
                low += (Noise(rng) - low) * 0.12f; // filtered noise for the wood texture
                float knock = i < SampleRate / 120 ? low * 2.5f : 0f;
                s[i] = (Mathf.Sin(phase) + 0.35f * Mathf.Sin(phase * 2.01f) + knock) * env;
            }
            return Normalise(s, level);
        }

        private static float[] Ratchet()
        {
            int n = Length(0.12f);
            var s = new float[n];
            float[] a = Click(0.04f, 2900f, 0.6f, 31);
            float[] b = Click(0.04f, 2500f, 0.6f, 32);
            Mix(s, a, 0, 0.8f);
            Mix(s, b, Length(0.055f), 1f);
            return Normalise(s, 0.45f);
        }

        // Two soft, rounded low pulses: "not there". Never harsh, it is heard often.
        private static float[] Buzz()
        {
            int n = Length(0.24f);
            var s = new float[n];
            for (int p = 0; p < 2; p++)
            {
                int start = Length(p * 0.12f);
                int len = Length(0.085f);
                for (int i = 0; i < len && start + i < n; i++)
                {
                    float t = i / (float)SampleRate;
                    float env = Mathf.Sin(Mathf.PI * i / len);
                    float v = (float)Math.Tanh(2.5f * Mathf.Sin(2f * Mathf.PI * 164.8f * t));
                    s[start + i] += v * env;
                }
            }
            return Normalise(s, 0.4f);
        }

        // Belts spinning up: a rising hum under a breath of noise.
        private static float[] MotorStart()
        {
            int n = Length(0.5f);
            var s = new float[n];
            var rng = new System.Random(41);
            float phase = 0f, low = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float k = t / 0.5f;
                float hz = Mathf.Lerp(70f, 150f, Ease.OutCubic(k));
                phase += 2f * Mathf.PI * hz / SampleRate;
                low += (Noise(rng) - low) * Mathf.Lerp(0.02f, 0.12f, k);
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(k)) * Mathf.Clamp01(t * 60f);
                s[i] = (0.8f * Mathf.Sin(phase) + 0.3f * Mathf.Sin(phase * 3f) + 1.6f * low) * env;
            }
            return Normalise(s, 0.55f);
        }

        // A short pneumatic breath as a source pushes the next parcel out.
        private static float[] Puff()
        {
            int n = Length(0.18f);
            var s = new float[n];
            var rng = new System.Random(51);
            float a = 0f, b = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float x = Noise(rng);
                a += (x - a) * 0.35f;
                b += (x - b) * 0.05f;
                float env = Mathf.Clamp01(t * 200f) * Mathf.Exp(-t * 22f);
                s[i] = (a - b) * env; // band-passed
            }
            return Normalise(s, 0.35f);
        }

        // Air rushing past something falling: band-passed noise sweeping upward, swelling then gone.
        private static float[] Swish()
        {
            int n = Length(0.22f);
            var s = new float[n];
            var rng = new System.Random(61);
            float a = 0f, b = 0f;
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)n;
                float x = Noise(rng);
                a += (x - a) * Mathf.Lerp(0.08f, 0.45f, k);
                b += (x - b) * 0.03f;
                s[i] = (a - b) * Mathf.Sin(Mathf.PI * k) * Mathf.Sin(Mathf.PI * k);
            }
            return Normalise(s, 0.3f);
        }

        // Struck bells, one after another: the warm "done" of a delivery and the arpeggio of a win.
        private static float[] Bells(float[] notes, float spacing, float ring, float level)
        {
            int n = Length(spacing * (notes.Length - 1) + ring);
            var s = new float[n];
            for (int k = 0; k < notes.Length; k++)
            {
                int start = Length(spacing * k);
                bool last = k == notes.Length - 1;
                float decay = last ? 4.5f : 9f;
                for (int i = start; i < n; i++)
                {
                    float t = (i - start) / (float)SampleRate;
                    float env = Mathf.Exp(-t * decay) * Mathf.Clamp01(t * 1500f);
                    float f = notes[k];
                    float v = Mathf.Sin(2f * Mathf.PI * f * t)
                        + 0.4f * Mathf.Sin(2f * Mathf.PI * f * 2.0f * t) * Mathf.Exp(-t * 6f)
                        + 0.18f * Mathf.Sin(2f * Mathf.PI * f * 3.01f * t) * Mathf.Exp(-t * 10f);
                    s[i] += v * env;
                }
            }
            return Normalise(s, level);
        }

        // Soft triangle tones stepping down: a gentle "not quite".
        private static float[] Tones(float[] notes, float each, float level)
        {
            int n = Length(each * notes.Length + 0.12f);
            var s = new float[n];
            for (int k = 0; k < notes.Length; k++)
            {
                int start = Length(each * k);
                int len = Length(each + 0.12f);
                for (int i = 0; i < len && start + i < n; i++)
                {
                    float t = i / (float)SampleRate;
                    float phase = (notes[k] * t) % 1f;
                    float tri = 4f * Mathf.Abs(phase - 0.5f) - 1f;
                    float env = Mathf.Clamp01(t * 300f) * Mathf.Exp(-t * 7f);
                    s[start + i] += tri * env;
                }
            }
            return Normalise(s, level);
        }

        // ---------- helpers ----------

        private static int Length(float seconds) { return Mathf.Max(1, Mathf.RoundToInt(seconds * SampleRate)); }

        private static float Noise(System.Random rng) { return (float)(rng.NextDouble() * 2.0 - 1.0); }

        private static void Mix(float[] into, float[] voice, int offset, float gain)
        {
            for (int i = 0; i < voice.Length && offset + i < into.Length; i++) into[offset + i] += voice[i] * gain;
        }

        /// <summary>Scales so the loudest sample is the given peak, and fades the last 5 ms to avoid a click.</summary>
        private static float[] Normalise(float[] s, float peak, bool fadeTail = true)
        {
            float max = 0f;
            foreach (float v in s) max = Mathf.Max(max, Mathf.Abs(v));
            float k = max > 0f ? peak / max : 0f;
            int tail = fadeTail ? Mathf.Min(s.Length, SampleRate / 200) : 0;
            for (int i = 0; i < s.Length; i++)
            {
                float fade = i >= s.Length - tail ? (s.Length - 1 - i) / (float)tail : 1f;
                s[i] *= k * fade;
            }
            return s;
        }
    }
}
