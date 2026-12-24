using System;
using UnityEngine;

namespace Shipfaced.Game
{
    // The voyage's weather and the harbor (RampView), built in code as the rest of CodeSounds is:
    //   Bell      2.2 s: a ship's bell. Five partials that are not quite in tune, the high ones dying first; peak 0.6.
    //   Thunder   3.0 s: a crack of low-passed noise, then a rumble that comes and goes as it dies; peak 0.7.
    //   Wind      4.0 s, looped: two bands of filtered noise swelling slowly, its end faded into its start; peak 0.35.
    internal static partial class CodeSounds
    {
        const float BellSeconds = 2.2f, BellPeak = 0.6f, BellHz = 620f;
        const float ThunderSeconds = 3f, ThunderPeak = 0.7f;
        const float WindSeconds = 4f, WindPeak = 0.35f, WindJoinSeconds = 0.5f;
        const int ThunderSeed = 3316625, WindSeed = 3605551;

        static AudioClip bell, thunder, wind;
        internal static AudioClip Bell => bell != null ? bell : bell = MakeBell();
        internal static AudioClip Thunder => thunder != null ? thunder : thunder = MakeThunder();
        internal static AudioClip Wind => wind != null ? wind : wind = MakeWind();

        static AudioClip MakeBell()
        {
            float[] ratio = { 0.5f, 1f, 1.19f, 2.0f, 2.74f }, loud = { 0.35f, 1f, 0.6f, 0.5f, 0.35f }, dies = { 0.9f, 0.7f, 0.5f, 0.3f, 0.15f };
            var data = new float[(int)(Rate * BellSeconds)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, u = i / (float)data.Length, v = 0f;
                for (int k = 0; k < ratio.Length; k++) v += loud[k] * Mathf.Exp(-t / dies[k]) * Mathf.Sin(2f * Mathf.PI * BellHz * ratio[k] * t);
                data[i] = v * Mathf.Min(1f, t / 0.002f) * (1f - u * u * u);
            }
            return Make("Bell", data, BellPeak);
        }

        static AudioClip MakeThunder()
        {
            var rng = new System.Random(ThunderSeed);
            var data = new float[(int)(Rate * ThunderSeconds)];
            float crack = 0f, low = 0f, lower = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, u = i / (float)data.Length;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                crack += 0.12f * (n - crack);     // about 900 Hz
                low += 0.018f * (n - low);        // about 125 Hz, twice
                lower += 0.018f * (low - lower);
                float roll = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * (1.7f * t + 0.35f * Mathf.Sin(2.3f * t)));
                float v = 0.9f * Mathf.Exp(-t / 0.12f) * crack + 9f * Mathf.Exp(-t / 1.1f) * roll * lower;
                data[i] = v * Mathf.Min(1f, t / 0.01f) * (1f - u * u);
            }
            return Make("Thunder", data, ThunderPeak);
        }

        static AudioClip MakeWind()
        {
            var rng = new System.Random(WindSeed);
            int length = (int)(Rate * WindSeconds), join = (int)(Rate * WindJoinSeconds);
            var raw = new float[length + join];
            float a = 0f, b = 0f, c = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                float t = i / (float)Rate;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                a += 0.10f * (n - a);
                b += 0.02f * (a - b);             // what is under about 140 Hz
                c += 0.006f * (n - c);            // the sea's own low roar
                float gust = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * t / WindSeconds) * Mathf.Sin(4f * Mathf.PI * t / WindSeconds);
                raw[i] = gust * (a - b) + 3f * c;
            }
            var data = new float[length];
            for (int i = 0; i < length; i++)
            {
                float k = i < join ? i / (float)join : 1f;
                data[i] = k >= 1f ? raw[i] : Mathf.Sqrt(k) * raw[i] + Mathf.Sqrt(1f - k) * raw[length + i];   // the tail runs into the start
            }
            return Make("Wind", data, WindPeak);
        }
    }
}
