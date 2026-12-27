using Unity.Scripting.LifecycleManagement;
using System;
using UnityEngine;

namespace VerdantRelics
{
    /// <summary>
    /// Synthesized placeholder audio — no assets, no downloads. Every clip gets a 5 ms fade at each
    /// end so nothing clicks. Clips are cached statically (pure data, no run state).
    /// </summary>
    [AutoStaticsCleanup] // statics reset on entering Play mode, even without a domain reload
    public static partial class Synth
    {
        public const int Rate = 32000;
        static System.Random _rnd = new System.Random(5);
        static float Noise() => (float)(_rnd.NextDouble() * 2.0 - 1.0);

        static AudioClip Make(string name, float seconds, Func<float, float> f, float gain = 0.8f, bool fades = true)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = f(i / (float)Rate) * gain;
            if (fades) Fade(data);
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static void Fade(float[] d)
        {
            int f = Mathf.Min(d.Length / 2, Rate / 200); // 5 ms
            for (int i = 0; i < f; i++) { float k = i / (float)f; d[i] *= k; d[d.Length - 1 - i] *= k; }
        }

        static float Env(float t, float attack, float decay) => t < attack ? t / attack : Mathf.Exp(-(t - attack) * decay);

        // Phase-accurate sweep: integrate frequency so pitch glides don't warble.
        static Func<float, float> Sweep(float f0, float f1, float dur, float decay, float harmonics = 0f)
        {
            float phase = 0f, last = 0f;
            return t =>
            {
                float k = Mathf.Clamp01(t / dur);
                float f = Mathf.Lerp(f0, f1, 1f - (1f - k) * (1f - k));
                phase += (t - last) * f * Mathf.PI * 2f; last = t;
                return (Mathf.Sin(phase) + harmonics * Mathf.Sin(phase * 2f)) * Env(t, 0.004f, decay);
            };
        }

        static AudioClip C(ref AudioClip c, Func<AudioClip> make) { if (c == null) c = make(); return c; }

        static AudioClip _jump, _land, _blip, _relic, _win, _lose, _hurt, _splash, _bite, _grab, _click, _step, _ambient, _music, _tar;

        public static AudioClip Jump => C(ref _jump, () => Make("jump", 0.18f, Sweep(260f, 640f, 0.16f, 18f, 0.25f), 0.5f));
        public static AudioClip Land => C(ref _land, () => Make("land", 0.14f, t => (Mathf.Sin(t * Mathf.PI * 2f * Mathf.Lerp(110f, 45f, t / 0.14f)) * 0.8f + Noise() * 0.25f) * Env(t, 0.002f, 30f), 0.7f));
        public static AudioClip Step => C(ref _step, () => LowNoise("step", 0.06f, 0.12f, 60f, 0.35f));
        public static AudioClip Blip => C(ref _blip, () => Make("blip", 0.12f, Sweep(880f, 1320f, 0.09f, 22f), 0.45f));
        public static AudioClip Click => C(ref _click, () => LowNoise("click", 0.025f, 0.5f, 180f, 0.4f));

        public static AudioClip RelicChime => C(ref _relic, () => Make("relic", 0.9f, t =>
        {
            float s = 0f;
            float[] notes = { 1318.5f, 1568f, 1975.5f, 2637f }; // E6 G6 B6 E7
            for (int i = 0; i < notes.Length; i++)
            {
                float st = i * 0.06f;
                if (t < st) continue;
                float tt = t - st;
                s += (Mathf.Sin(tt * notes[i] * Mathf.PI * 2f) + 0.25f * Mathf.Sin(tt * notes[i] * 2.01f * Mathf.PI * 2f)) * Env(tt, 0.003f, 5f) * 0.3f;
            }
            return s;
        }, 0.6f));

        public static AudioClip WinSting => C(ref _win, () => Chord("win", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.12f, 1.6f));
        public static AudioClip LoseSting => C(ref _lose, () => Chord("lose", new[] { 392f, 329.63f, 261.63f, 196f }, 0.18f, 1.4f, square: true));

        public static AudioClip Hurt => C(ref _hurt, () => Make("hurt", 0.3f, t =>
            (Noise() * 0.5f * Env(t, 0.002f, 25f)) + Mathf.Sin(t * Mathf.PI * 2f * Mathf.Lerp(220f, 90f, t / 0.3f)) * Env(t, 0.005f, 10f) * 0.6f, 0.6f));

        public static AudioClip Splash => C(ref _splash, () => FilteredNoise("splash", 0.6f, 0.35f, 5f, 0.6f, bubbles: true));
        public static AudioClip TarGloop => C(ref _tar, () => Make("tar", 0.7f, t =>
            Mathf.Sin(t * Mathf.PI * 2f * (80f + 40f * Mathf.Sin(t * 30f))) * Env(t, 0.02f, 4f), 0.6f));

        public static AudioClip Bite => C(ref _bite, () => Make("bite", 0.25f, t =>
            (t < 0.02f ? Noise() : 0f) * 1.2f + Mathf.Sin(t * Mathf.PI * 2f * 70f) * Env(t, 0.002f, 18f) + Noise() * Env(t, 0.001f, 40f) * 0.6f, 0.6f));

        public static AudioClip VineGrab => C(ref _grab, () => Make("grab", 0.25f, t =>
            Mathf.Sin(t * Mathf.PI * 2f * (180f + 25f * Mathf.Sin(t * 70f))) * Env(t, 0.01f, 12f) * 0.6f + Noise() * Env(t, 0.001f, 50f) * 0.3f, 0.5f));

        static AudioClip LowNoise(string name, float dur, float cutoff, float decay, float gain)
        {
            float lp = 0f;
            return Make(name, dur, t => { lp += (Noise() - lp) * cutoff; return lp * 3f * Env(t, 0.001f, decay); }, gain);
        }

        static AudioClip FilteredNoise(string name, float dur, float cutoff, float decay, float gain, bool bubbles)
        {
            float lp = 0f;
            return Make(name, dur, t =>
            {
                lp += (Noise() - lp) * cutoff;
                float s = lp * 2f * Env(t, 0.005f, decay);
                if (bubbles) s += Mathf.Sin(t * Mathf.PI * 2f * (300f + 900f * t)) * Env(t, 0.05f, 9f) * 0.25f;
                return s;
            }, gain);
        }

        static AudioClip Chord(string name, float[] notes, float step, float dur, bool square = false)
        {
            return Make(name, dur, t =>
            {
                float s = 0f;
                for (int i = 0; i < notes.Length; i++)
                {
                    float st = i * step;
                    if (t < st) continue;
                    float tt = t - st;
                    float ph = tt * notes[i] * Mathf.PI * 2f;
                    float w = square ? Mathf.Sign(Mathf.Sin(ph)) * 0.35f + Mathf.Sin(ph) * 0.4f : Mathf.Sin(ph) + 0.3f * Mathf.Sin(ph * 2f);
                    s += w * Env(tt, 0.006f, i == notes.Length - 1 ? 2.2f : 5f) * 0.3f;
                }
                return s;
            }, 0.65f);
        }

        /// <summary>Jungle room tone: brown-noise wind, insect shimmer and scattered bird calls. Seamless loop.</summary>
        public static AudioClip Ambient => C(ref _ambient, () => BuildAmbient());

        static AudioClip BuildAmbient()
        {
            const float len = 10f, xf = 1f;
            int n = Mathf.CeilToInt((len + xf) * Rate);
            var d = new float[n];
            float brown = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                brown = Mathf.Clamp(brown + Noise() * 0.02f, -1f, 1f) * 0.998f;
                float insects = Mathf.Sin(t * Mathf.PI * 2f * 4200f) * (0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 2f * 23f)) * (0.5f + 0.5f * Mathf.Sin(t * 0.7f)) * 0.035f;
                d[i] = brown * 0.35f + insects;
            }
            // Bird calls: short chirp sweeps at seeded times
            var r = new System.Random(21);
            for (int b = 0; b < 9; b++)
            {
                float start = (float)r.NextDouble() * (len - 1f);
                float f0 = 1800f + (float)r.NextDouble() * 1600f;
                int chirps = 2 + r.Next(4);
                for (int c = 0; c < chirps; c++)
                {
                    float cs = start + c * 0.13f;
                    float phase = 0f;
                    for (int i = 0; i < Rate * 0.09f; i++)
                    {
                        float tt = i / (float)Rate;
                        int idx = Mathf.FloorToInt((cs + tt) * Rate);
                        if (idx >= n) break;
                        float f = f0 * (1f + 0.5f * Mathf.Sin(tt / 0.09f * Mathf.PI));
                        phase += f / Rate * Mathf.PI * 2f;
                        d[idx] += Mathf.Sin(phase) * Mathf.Sin(tt / 0.09f * Mathf.PI) * 0.08f;
                    }
                }
            }
            return Loop("ambient", d, len, xf);
        }

        /// <summary>Marimba groove in A minor pentatonic over a soft bass and shaker; 8 bars at 100 bpm.</summary>
        public static AudioClip Music => C(ref _music, () => BuildMusic());

        static AudioClip BuildMusic()
        {
            const float bpm = 100f;
            float beat = 60f / bpm;
            int bars = 8;
            float len = bars * 4 * beat, xf = 1.2f;
            int n = Mathf.CeilToInt((len + xf) * Rate);
            var d = new float[n];
            float[] scale = { 220f, 261.63f, 293.66f, 329.63f, 392f, 440f, 523.25f, 587.33f, 659.25f };
            int[][] bassRoots = { new[] { 0 }, new[] { 4 }, new[] { 2 }, new[] { 3 } }; // Am  G  D  E-ish
            float[] bassFreq = { 110f, 98f, 73.42f, 82.41f };
            var r = new System.Random(8);

            void Note(float at, float freq, float amp, float decay, bool marimba)
            {
                int s0 = Mathf.FloorToInt(at * Rate);
                int count = Mathf.Min(n - s0, Mathf.CeilToInt(Rate * (marimba ? 1.2f : 1.8f)));
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)Rate;
                    float ph = t * freq * Mathf.PI * 2f;
                    float v = marimba
                        ? (Mathf.Sin(ph) + 0.35f * Mathf.Sin(ph * 4f) * Mathf.Exp(-t * 18f)) * Env(t, 0.002f, decay)
                        : (Mathf.Sin(ph) + 0.2f * Mathf.Sin(ph * 2f)) * Env(t, 0.02f, decay);
                    d[s0 + i] += v * amp;
                }
            }

            for (int bar = 0; bar < bars; bar++)
            {
                int chord = bar % 4;
                float barT = bar * 4 * beat;
                Note(barT, bassFreq[chord], 0.22f, 1.6f, false);
                Note(barT + 2.5f * beat, bassFreq[chord], 0.14f, 2.5f, false);
                // marimba arpeggio, eighth notes with seeded variations around the chord root
                int root = bassRoots[chord][0];
                int[] pattern = { 0, 2, 4, 2, 5, 4, 2, 1 };
                for (int e = 0; e < 8; e++)
                {
                    if (r.NextDouble() < 0.18 && e % 2 == 1) continue; // breathing room
                    int deg = Mathf.Clamp(root + pattern[e] + (bar >= 4 && e == 4 ? 2 : 0), 0, scale.Length - 1);
                    float swing = e % 2 == 1 ? 0.06f * beat : 0f;
                    Note(barT + e * 0.5f * beat + swing, scale[deg] * (bar >= 4 && e % 4 == 0 ? 2f : 1f), 0.10f, 4.5f, true);
                }
                // shaker on off-beats
                for (int s = 0; s < 8; s++)
                {
                    int s0 = Mathf.FloorToInt((barT + (s + 0.5f) * 0.5f * beat) * Rate);
                    for (int i = 0; i < Rate * 0.05f && s0 + i < n; i++)
                        d[s0 + i] += Noise() * Mathf.Exp(-i / (Rate * 0.012f)) * 0.03f;
                }
            }
            return Loop("music", d, len, xf);
        }

        /// <summary>Fold the overhang tail into the head with an equal-power crossfade so the loop is seamless.</summary>
        static AudioClip Loop(string name, float[] d, float len, float xf)
        {
            int body = Mathf.FloorToInt(len * Rate), x = Mathf.FloorToInt(xf * Rate);
            var outData = new float[body];
            Array.Copy(d, outData, body);
            for (int i = 0; i < x && body + i < d.Length; i++)
            {
                float k = i / (float)x;
                outData[i] = outData[i] * Mathf.Sin(k * Mathf.PI * 0.5f) + d[body + i] * Mathf.Cos(k * Mathf.PI * 0.5f);
            }
            float peak = 0f;
            foreach (var v in outData) peak = Mathf.Max(peak, Mathf.Abs(v));
            if (peak > 0.95f) for (int i = 0; i < outData.Length; i++) outData[i] *= 0.95f / peak;
            var clip = AudioClip.Create(name, body, 1, Rate, false);
            clip.SetData(outData, 0);
            return clip;
        }
    }
}
