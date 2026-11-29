using System;
using System.Collections.Generic;
using UnityEngine;

namespace Shipfaced.Game
{
    // Sounds built in code, as the Nibbler's giggle is (no audio files). Every clip is made once, mono at 44100 Hz; its noise
    // comes from a System.Random with a fixed seed, so it is the same clip every run. PlayAt plays one through the next of a
    // ring of 8 sources made once (3D, the giggle's roll-off), so a quick run of sounds never cuts a playing one short until
    // eight are going at once.
    //   Thump   about 0.12 s: a sine falling 140 to 60 Hz under a fast decay, with a 20 ms noise burst at the front; peak 0.6.
    //   Whoosh  about 0.18 s: noise through a low-pass whose cutoff rises and falls with a bell envelope; peak 0.3.
    internal static class CodeSounds
    {
        const int Rate = 44100;
        const int Ring = 8;
        const float MinDistance = 1.5f, MaxDistance = 30f;   // Nibbler's giggle: linear roll-off

        const float ThumpSeconds = 0.12f, ThumpPeak = 0.6f, ThumpFrom = 140f, ThumpTo = 60f, ThumpNoiseSeconds = 0.02f;
        const float WhooshSeconds = 0.18f, WhooshPeak = 0.3f, WhooshLowHz = 500f, WhooshHighHz = 2200f;
        const int ThumpSeed = 1729, WhooshSeed = 4104;

        static AudioClip thump, whoosh;
        static AudioSource[] sources;
        static int next;
        static readonly Dictionary<AudioClip, int> played = new Dictionary<AudioClip, int>();

        internal static AudioClip Thump => thump != null ? thump : thump = MakeThump();
        internal static AudioClip Whoosh => whoosh != null ? whoosh : whoosh = MakeWhoosh();

        // The next of the ring of sources, at `at`, playing `clip` once at `volume`.
        internal static void PlayAt(AudioClip clip, Vector3 at, float volume)
        {
            if (clip == null) return;
            if (sources == null || sources[0] == null) MakeSources();
            AudioSource s = sources[next];
            next = (next + 1) % Ring;
            s.transform.position = at;
            s.clip = clip;
            s.volume = volume;
            s.Play();
            played[clip] = Played(clip) + 1;
        }

        // Times PlayAt has started this clip in this window.
        internal static int Played(AudioClip clip) => clip != null && played.TryGetValue(clip, out int n) ? n : 0;

        // The clip's largest sample (absolute), read from the clip itself; for checks only (it allocates).
        internal static float Peak(AudioClip clip)
        {
            if (clip == null) return 0f;
            var data = new float[clip.samples * clip.channels];
            clip.GetData(data, 0);
            float most = 0f;
            foreach (float v in data) most = Mathf.Max(most, Mathf.Abs(v));
            return most;
        }

        static void MakeSources()
        {
            var root = new GameObject("CodeSounds");
            sources = new AudioSource[Ring];
            for (int i = 0; i < Ring; i++)
            {
                var g = new GameObject("Source" + i);
                g.transform.SetParent(root.transform, false);
                AudioSource s = g.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 1f;
                s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = MinDistance;
                s.maxDistance = MaxDistance;
                s.dopplerLevel = 0f;
                sources[i] = s;
            }
            next = 0;
        }

        static AudioClip MakeThump()
        {
            var rng = new System.Random(ThumpSeed);
            var data = new float[(int)(Rate * ThumpSeconds)];
            int noise = (int)(Rate * ThumpNoiseSeconds);
            double phase = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, u = i / (float)data.Length;
                float f = ThumpFrom * Mathf.Pow(ThumpTo / ThumpFrom, u);   // falls 140 to 60 Hz over the clip
                phase += 2.0 * Math.PI * f / Rate;
                float env = Mathf.Min(1f, t / 0.002f) * Mathf.Exp(-t / 0.035f);   // 2 ms attack, then a quick decay
                float v = env * (float)Math.Sin(phase);
                if (i < noise)
                {
                    float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                    v += 0.5f * (1f - i / (float)noise) * n;   // the knock of the knuckles, fading over 20 ms
                }
                data[i] = v * (1f - u * u * u);   // closes to silence at the end
            }
            return Make("PunchThump", data, ThumpPeak);
        }

        static AudioClip MakeWhoosh()
        {
            var rng = new System.Random(WhooshSeed);
            var data = new float[(int)(Rate * WhooshSeconds)];
            float y = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float u = i / (float)data.Length;
                float bell = Mathf.Sin(Mathf.PI * u);
                bell *= bell;
                float cutoff = Mathf.Lerp(WhooshLowHz, WhooshHighHz, bell);
                float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / Rate);   // one-pole low-pass
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                y += a * (n - y);
                data[i] = bell * y;
            }
            return Make("PunchWhoosh", data, WhooshPeak);
        }

        // Scaled so its largest sample is exactly `peak`.
        static AudioClip Make(string name, float[] data, float peak)
        {
            float most = 0f;
            foreach (float v in data) most = Mathf.Max(most, Mathf.Abs(v));
            if (most > 0f)
                for (int i = 0; i < data.Length; i++) data[i] *= peak / most;
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
