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
    // The arm's six (ArmView):
    //   ArmGroan   3.0 s, the warning's length: a sine rising 45 to 90 Hz with a 5 Hz wobble in its pitch and loudness, a
    //              second harmonic, and a quieter layer two octaves up (180 to 360 Hz, following the same rise) that small
    //              speakers carry, under a little low rumble of filtered noise, swelling to the end and closing in 0.25 s;
    //              peak 0.5.
    //   ArmSlam    0.4 s: a 55 Hz sine dying away (falling a little in pitch) under a 60 ms noise burst; peak 0.8.
    //   ArmCreak   1.2 s, the squeeze's warning: stick-slip pulses quickening from 12 to 30 a second, each a short ring at a
    //              pitch drawn between 300 and 500 Hz, over a faint groan of wood; peak 0.45.
    //   ArmSqueal  0.5 s: a chirp falling 1400 to 500 Hz with a 25 Hz wobble, a quick rise and a fade; peak 0.5.
    //   ArmWhip    1.0 s, the sweep's warning: something drawing back, rising. Noise through a low-pass whose cutoff climbs
    //              300 to 2500 Hz, under a sine rising 60 to 160 Hz, both swelling (the square of the time) to the end and
    //              closing in 50 ms; peak 0.45.
    //   ArmSwish   0.3 s, the sweep landing: noise through a low-pass falling 5000 to 700 Hz with its lowest part taken off
    //              (a one-pole high-pass at 200 Hz), a 5 ms rise and a fast decay; peak 0.6.
    // The knock (Boot, when this window's player is knocked):
    //   Oof        0.2 s: a grunt, four harmonics of a pitch falling 180 to 110 Hz with a breath of noise at its front, a 10 ms
    //              rise and a decay; peak 0.5.
    // Out cold (VitalsView, when this window's player goes out cold):
    //   Thud       0.25 s: a body hitting the deck. A sine falling 75 to 45 Hz under a fast decay, with a 25 ms burst of
    //              low-passed noise at its front; peak 0.55.
    // The barrels (VitalsView, at the barrel, for every swig the host allowed):
    //   Gulp       0.3 s: two swallows, each a sine bubble rising 180 to 340 Hz (the second a little higher) under a fast decay,
    //              with a soft low-passed wash of noise under both; peak 0.5.
    //   Hollow     0.25 s: a knuckle on an empty barrel. A 5 ms noise click, then a 120 Hz body with partials at 2.3 and 3.9 times
    //              it, each dying faster than the one below; peak 0.5.
    // The wobble (WobbleView, at the camera of the drinker's own window, on each hiccup):
    //   Hiccup     0.15 s: a rising squeak. A 6 ms click of noise (the catch in the throat), then a sine sweeping up 450 to 1100 Hz
    //              with a quieter second harmonic, a 5 ms rise and a decay; peak 0.45.
    // The lunge (Nibbler: the growl from its own voice, the chomp at it):
    //   Growl      1.0 s, the lunge's warning: a low rasp that rises. A buzz (a sine and its odd partials) rising 70 to 130 Hz,
    //              its loudness shaken by low-passed noise (the rasp), over a little filtered noise, swelling to the end and closing
    //              in 40 ms; peak 0.5.
    //   Chomp      0.15 s, the snap: two clacks of teeth 50 ms apart, each a 4 ms noise click over a 900 Hz ring dying in about
    //              20 ms, the second quieter, under a short 140 Hz thump; peak 0.6.
    // The long ones (the groan, the creak and the whip) play through PlayLongAt, on a ring of their own: a flurry of punches
    // (eight thumps in a few seconds from a crew) would otherwise take the ring's source from under a 3 s groan and cut it off.
    // Warm builds every clip at once; Boot calls it as the scene is built, so no clip is built during play.
    // The weather and the harbor bell are in CodeSounds.Weather.cs.
    internal static partial class CodeSounds
    {
        const int Rate = 44100;
        const int Ring = 8, LongRing = 4;   // LongRing: two arms, each with at most one long sound at a time, and room to spare
        const float MinDistance = 1.5f, MaxDistance = 30f;   // Nibbler's giggle: linear roll-off

        const float ThumpSeconds = 0.12f, ThumpPeak = 0.6f, ThumpFrom = 140f, ThumpTo = 60f, ThumpNoiseSeconds = 0.02f;
        const float WhooshSeconds = 0.18f, WhooshPeak = 0.3f, WhooshLowHz = 500f, WhooshHighHz = 2200f;
        const int ThumpSeed = 1729, WhooshSeed = 4104;

        const float GroanSeconds = 3.0f, GroanPeak = 0.5f, GroanFrom = 45f, GroanTo = 90f, GroanWobbleHz = 5f, GroanCloseSeconds = 0.25f;
        const float GroanHighLayer = 0.6f;   // the layer two octaves up, against the fundamental's 1
        const float SlamSeconds = 0.4f, SlamPeak = 0.8f, SlamHz = 55f, SlamNoiseSeconds = 0.06f;
        const float CreakSeconds = 1.2f, CreakPeak = 0.45f, CreakFromPerS = 12f, CreakToPerS = 30f, CreakLowHz = 300f, CreakHighHz = 500f;
        const float SquealSeconds = 0.5f, SquealPeak = 0.5f, SquealFrom = 1400f, SquealTo = 500f, SquealWobbleHz = 25f;
        const int GroanSeed = 2718, SlamSeed = 3141, CreakSeed = 1618, SquealSeed = 1414;
        const float WhipSeconds = 1.0f, WhipPeak = 0.45f, WhipLowHz = 300f, WhipHighHz = 2500f, WhipFrom = 60f, WhipTo = 160f, WhipCloseSeconds = 0.05f;
        const float SwishSeconds = 0.3f, SwishPeak = 0.6f, SwishFromHz = 5000f, SwishToHz = 700f, SwishCutHz = 200f;
        const float OofSeconds = 0.2f, OofPeak = 0.5f, OofFrom = 180f, OofTo = 110f, OofBreathSeconds = 0.03f;
        const int WhipSeed = 2236, SwishSeed = 1732, OofSeed = 2449;
        const float ThudSeconds = 0.25f, ThudPeak = 0.55f, ThudFrom = 75f, ThudTo = 45f, ThudNoiseSeconds = 0.025f;
        const int ThudSeed = 3162;
        const float GulpSeconds = 0.3f, GulpPeak = 0.5f, GulpFrom = 180f, GulpTo = 340f, GulpSecond = 0.14f, GulpBubbleSeconds = 0.11f;
        const float HollowSeconds = 0.25f, HollowPeak = 0.5f, HollowHz = 120f, HollowClickSeconds = 0.005f;
        const int GulpSeed = 2646, HollowSeed = 2828;
        const float HiccupSeconds = 0.15f, HiccupPeak = 0.45f, HiccupFrom = 450f, HiccupTo = 1100f, HiccupClickSeconds = 0.006f;
        const int HiccupSeed = 1732050;
        const float GrowlSeconds = 1.0f, GrowlPeak = 0.5f, GrowlFrom = 70f, GrowlTo = 130f, GrowlCloseSeconds = 0.04f;
        const float ChompSeconds = 0.15f, ChompPeak = 0.6f, ChompRingHz = 900f, ChompThumpHz = 140f, ChompGap = 0.05f, ChompClickSeconds = 0.004f;
        const int GrowlSeed = 2449489, ChompSeed = 2645751;

        // Every clip this class makes (Warm builds them all).
        internal const int ClipCount = 20;

        static AudioClip thump, whoosh, groan, slam, creak, squeal, whip, swish, oof, thud, gulp, hollow, hiccup, growl, chomp;
        static AudioSource[] sources, longSources;
        static int next, nextLong;
        static readonly Dictionary<AudioClip, int> played = new Dictionary<AudioClip, int>();

        internal static AudioClip Thump => thump != null ? thump : thump = MakeThump();
        internal static AudioClip Whoosh => whoosh != null ? whoosh : whoosh = MakeWhoosh();
        internal static AudioClip ArmGroan => groan != null ? groan : groan = MakeGroan();
        internal static AudioClip ArmSlam => slam != null ? slam : slam = MakeSlam();
        internal static AudioClip ArmCreak => creak != null ? creak : creak = MakeCreak();
        internal static AudioClip ArmSqueal => squeal != null ? squeal : squeal = MakeSqueal();
        internal static AudioClip ArmWhip => whip != null ? whip : whip = MakeWhip();
        internal static AudioClip ArmSwish => swish != null ? swish : swish = MakeSwish();
        internal static AudioClip Oof => oof != null ? oof : oof = MakeOof();
        public static AudioClip Thud => thud != null ? thud : thud = MakeThud();
        public static AudioClip Gulp => gulp != null ? gulp : gulp = MakeGulp();
        public static AudioClip Hollow => hollow != null ? hollow : hollow = MakeHollow();
        public static AudioClip Hiccup => hiccup != null ? hiccup : hiccup = MakeHiccup();
        public static AudioClip Growl => growl != null ? growl : growl = MakeGrowl();
        public static AudioClip Chomp => chomp != null ? chomp : chomp = MakeChomp();

        // Clips built so far in this process, each counted the first time it is built (checks only).
        internal static int Builds { get; private set; }

        // Builds every clip not yet built (Boot calls it once as the scene is built, so no clip is built during play) and
        // returns the milliseconds that took.
        internal static double Warm()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            AudioClip[] all = { Thump, Whoosh, ArmGroan, ArmSlam, ArmCreak, ArmSqueal, ArmWhip, ArmSwish, Oof, Thud, Gulp, Hollow, Hiccup, Growl, Chomp, Bell, Thunder, Wind, Swell, SeaSlam };
            watch.Stop();
            return all.Length == ClipCount ? watch.Elapsed.TotalMilliseconds : double.NaN;
        }

        // The next of the ring of sources, at `at`, playing `clip` once at `volume`.
        internal static void PlayAt(AudioClip clip, Vector3 at, float volume)
        {
            if (clip == null) return;
            if (sources == null || sources[0] == null) { sources = MakeSources("CodeSounds", Ring); next = 0; }
            AudioSource s = sources[next];
            next = (next + 1) % Ring;
            Play(s, clip, at, volume);
        }

        // As PlayAt, on the ring kept for long sounds (the arm's groan and creak), which nothing short plays through. Returns
        // the source, so whoever started it can stop it (null for no clip).
        internal static AudioSource PlayLongAt(AudioClip clip, Vector3 at, float volume)
        {
            if (clip == null) return null;
            if (longSources == null || longSources[0] == null) { longSources = MakeSources("CodeSoundsLong", LongRing); nextLong = 0; }
            AudioSource s = longSources[nextLong];
            nextLong = (nextLong + 1) % LongRing;
            Play(s, clip, at, volume);
            return s;
        }

        // How many of the long sources are playing this clip now (checks only).
        internal static int LongPlaying(AudioClip clip)
        {
            int n = 0;
            if (longSources != null)
                for (int i = 0; i < longSources.Length; i++)
                    if (longSources[i] != null && longSources[i].isPlaying && longSources[i].clip == clip) n++;
            return n;
        }

        static void Play(AudioSource s, AudioClip clip, Vector3 at, float volume)
        {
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

        static AudioSource[] MakeSources(string name, int count)
        {
            var root = new GameObject(name);
            var made = new AudioSource[count];
            for (int i = 0; i < count; i++)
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
                made[i] = s;
            }
            return made;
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

        static AudioClip MakeGroan()
        {
            var rng = new System.Random(GroanSeed);
            var data = new float[(int)(Rate * GroanSeconds)];
            double phase = 0;
            float rumble = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, u = i / (float)data.Length;
                float wobble = Mathf.Sin(2f * Mathf.PI * GroanWobbleHz * t);
                float f = GroanFrom * Mathf.Pow(GroanTo / GroanFrom, u) * (1f + 0.04f * wobble);   // rises an octave, wavering
                phase += 2.0 * Math.PI * f / Rate;
                float tone = (float)Math.Sin(phase) + 0.5f * (float)Math.Sin(2.0 * phase)
                    + GroanHighLayer * (float)Math.Sin(4.0 * phase);   // two octaves up (180 to 360 Hz): small speakers carry it
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                rumble += 0.01f * (n - rumble);   // a one-pole low-pass at about 70 Hz: a low breath under the tone
                float swell = Mathf.SmoothStep(0.15f, 1f, Mathf.Min(1f, t / (GroanSeconds - GroanCloseSeconds)));
                float close = Mathf.Clamp01((GroanSeconds - t) / GroanCloseSeconds);
                data[i] = swell * close * (1f + 0.25f * wobble) * (tone + 6f * rumble);
            }
            return Make("ArmGroan", data, GroanPeak);
        }

        static AudioClip MakeSlam()
        {
            var rng = new System.Random(SlamSeed);
            var data = new float[(int)(Rate * SlamSeconds)];
            int noise = (int)(Rate * SlamNoiseSeconds);
            double phase = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, u = i / (float)data.Length;
                phase += 2.0 * Math.PI * SlamHz * (1f - 0.2f * u) / Rate;   // sags a little as it dies
                float v = Mathf.Min(1f, t / 0.003f) * Mathf.Exp(-t / 0.11f) * (float)Math.Sin(phase);
                if (i < noise)
                {
                    float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                    v += 0.9f * (1f - i / (float)noise) * n;   // the wet smack on the boards
                }
                data[i] = v * (1f - u * u * u);
            }
            return Make("ArmSlam", data, SlamPeak);
        }

        static AudioClip MakeCreak()
        {
            var rng = new System.Random(CreakSeed);
            var data = new float[(int)(Rate * CreakSeconds)];
            double pulse = 0;
            float ringAt = -1f, ringHz = CreakLowHz, ringAmp = 0f;
            double groanPhase = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, u = i / (float)data.Length;
                pulse += Mathf.Lerp(CreakFromPerS, CreakToPerS, u) / Rate;   // stick-slip, quickening
                if (pulse >= 1.0)
                {
                    pulse -= 1.0 + (rng.NextDouble() - 0.5) * 0.3;            // a little uneven, as wood is
                    ringAt = t;
                    ringHz = Mathf.Lerp(CreakLowHz, CreakHighHz, (float)rng.NextDouble());
                    ringAmp = 0.7f + 0.3f * (float)rng.NextDouble();
                }
                float v = 0f;
                if (ringAt >= 0f)
                {
                    float s = t - ringAt;
                    v = ringAmp * Mathf.Exp(-s / 0.008f) * Mathf.Sin(2f * Mathf.PI * ringHz * s);
                }
                groanPhase += 2.0 * Math.PI * 140.0 / Rate;
                v += 0.12f * (float)Math.Sin(groanPhase) * Mathf.Sin(Mathf.PI * u);   // the hull straining under it
                data[i] = v * Mathf.Min(1f, t / 0.02f) * Mathf.Clamp01((CreakSeconds - t) / 0.05f);
            }
            return Make("ArmCreak", data, CreakPeak);
        }

        static AudioClip MakeSqueal()
        {
            var rng = new System.Random(SquealSeed);
            var data = new float[(int)(Rate * SquealSeconds)];
            double phase = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, u = i / (float)data.Length;
                float f = SquealFrom * Mathf.Pow(SquealTo / SquealFrom, u) * (1f + 0.06f * Mathf.Sin(2f * Mathf.PI * SquealWobbleHz * t));
                phase += 2.0 * Math.PI * f / Rate;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                float v = (float)Math.Sin(phase) + 0.25f * (float)Math.Sin(3.0 * phase) + 0.05f * n;   // a little reedy
                data[i] = v * Mathf.Min(1f, t / 0.02f) * (1f - u) * (1f - u);
            }
            return Make("ArmSqueal", data, SquealPeak);
        }

        static AudioClip MakeWhip()
        {
            var rng = new System.Random(WhipSeed);
            var data = new float[(int)(Rate * WhipSeconds)];
            double phase = 0;
            float y = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, u = i / (float)data.Length;
                float cutoff = WhipLowHz * Mathf.Pow(WhipHighHz / WhipLowHz, u);   // the air drawn in, climbing
                float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / Rate);
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                y += a * (n - y);
                float f = WhipFrom * Mathf.Pow(WhipTo / WhipFrom, u);               // the limb straining, rising
                phase += 2.0 * Math.PI * f / Rate;
                float swell = 0.1f + 0.9f * u * u;
                float close = Mathf.Clamp01((WhipSeconds - t) / WhipCloseSeconds);
                data[i] = swell * close * Mathf.Min(1f, t / 0.02f) * (2.5f * y + 0.35f * (float)Math.Sin(phase));
            }
            return Make("ArmWhip", data, WhipPeak);
        }

        static AudioClip MakeSwish()
        {
            var rng = new System.Random(SwishSeed);
            var data = new float[(int)(Rate * SwishSeconds)];
            float low = 0f, lowOfLow = 0f;
            float cutA = 1f - Mathf.Exp(-2f * Mathf.PI * SwishCutHz / Rate);
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, u = i / (float)data.Length;
                float cutoff = SwishFromHz * Mathf.Pow(SwishToHz / SwishFromHz, u);   // bright at the front, dulling as it passes
                float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / Rate);
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                low += a * (n - low);
                lowOfLow += cutA * (low - lowOfLow);                                    // what is under 200 Hz, taken off
                float env = Mathf.Min(1f, t / 0.005f) * Mathf.Exp(-t / 0.07f);
                data[i] = env * (low - lowOfLow) * (1f - u * u * u);
            }
            return Make("ArmSwish", data, SwishPeak);
        }

        static AudioClip MakeOof()
        {
            var rng = new System.Random(OofSeed);
            var data = new float[(int)(Rate * OofSeconds)];
            int breath = (int)(Rate * OofBreathSeconds);
            double phase = 0;
            float hiss = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, u = i / (float)data.Length;
                float f = OofFrom * Mathf.Pow(OofTo / OofFrom, u);   // the voice dropping as the wind goes out
                phase += 2.0 * Math.PI * f / Rate;
                float voice = (float)(Math.Sin(phase) + 0.5 * Math.Sin(2.0 * phase) + 0.3 * Math.Sin(3.0 * phase) + 0.15 * Math.Sin(4.0 * phase));
                float v = Mathf.Min(1f, t / 0.01f) * Mathf.Exp(-t / 0.09f) * voice;
                if (i < breath)
                {
                    float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                    hiss += 0.3f * (n - hiss);
                    v += 0.8f * (1f - i / (float)breath) * hiss;   // the breath knocked out at the front
                }
                data[i] = v * (1f - u * u * u);
            }
            return Make("Oof", data, OofPeak);
        }

        static AudioClip MakeThud()
        {
            var rng = new System.Random(ThudSeed);
            var data = new float[(int)(Rate * ThudSeconds)];
            int noise = (int)(Rate * ThudNoiseSeconds);
            double phase = 0;
            float low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, u = i / (float)data.Length;
                float f = ThudFrom * Mathf.Pow(ThudTo / ThudFrom, u);   // the boards giving and settling
                phase += 2.0 * Math.PI * f / Rate;
                float v = Mathf.Min(1f, t / 0.003f) * Mathf.Exp(-t / 0.07f) * (float)Math.Sin(phase);
                if (i < noise)
                {
                    float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                    low += 0.08f * (n - low);   // a one-pole low-pass at about 560 Hz: a dull slap, not a click
                    v += 1.5f * (1f - i / (float)noise) * low;
                }
                data[i] = v * (1f - u * u * u);
            }
            return Make("Thud", data, ThudPeak);
        }

        static AudioClip MakeGulp()
        {
            var rng = new System.Random(GulpSeed);
            var data = new float[(int)(Rate * GulpSeconds)];
            double phase1 = 0, phase2 = 0;
            float wash = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, u = i / (float)data.Length;
                float v = 0f;
                if (t < GulpBubbleSeconds)
                {
                    float k = t / GulpBubbleSeconds;
                    phase1 += 2.0 * Math.PI * GulpFrom * Mathf.Pow(GulpTo / GulpFrom, k) / Rate;   // a bubble rising as it closes
                    v += Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-t / 0.04f) * (float)Math.Sin(phase1);
                }
                float t2 = t - GulpSecond;
                if (t2 >= 0f && t2 < GulpBubbleSeconds)
                {
                    float k = t2 / GulpBubbleSeconds;
                    phase2 += 2.0 * Math.PI * 1.15f * GulpFrom * Mathf.Pow(GulpTo / GulpFrom, k) / Rate;   // the second a little higher
                    v += 0.85f * Mathf.Min(1f, t2 / 0.004f) * Mathf.Exp(-t2 / 0.04f) * (float)Math.Sin(phase2);
                }
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                wash += 0.05f * (n - wash);   // a one-pole low-pass at about 350 Hz: the liquid under the swallows
                v += 0.6f * wash * Mathf.Sin(Mathf.PI * u);
                data[i] = v * (1f - u * u * u);
            }
            return Make("Gulp", data, GulpPeak);
        }

        static AudioClip MakeHollow()
        {
            var rng = new System.Random(HollowSeed);
            var data = new float[(int)(Rate * HollowSeconds)];
            int click = (int)(Rate * HollowClickSeconds);
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, u = i / (float)data.Length;
                float w = 2f * Mathf.PI * HollowHz * t;
                float v = Mathf.Exp(-t / 0.07f) * Mathf.Sin(w)               // the empty body
                    + 0.5f * Mathf.Exp(-t / 0.035f) * Mathf.Sin(2.3f * w)    // the staves
                    + 0.3f * Mathf.Exp(-t / 0.018f) * Mathf.Sin(3.9f * w);
                v *= Mathf.Min(1f, t / 0.002f);
                if (i < click) v += 0.8f * (1f - i / (float)click) * (float)(rng.NextDouble() * 2.0 - 1.0);   // the knuckle
                data[i] = v * (1f - u * u * u);
            }
            return Make("Hollow", data, HollowPeak);
        }

        static AudioClip MakeHiccup()
        {
            var rng = new System.Random(HiccupSeed);
            var data = new float[(int)(Rate * HiccupSeconds)];
            int click = (int)(Rate * HiccupClickSeconds);
            double phase = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, u = i / (float)data.Length;
                phase += 2.0 * Math.PI * HiccupFrom * Mathf.Pow(HiccupTo / HiccupFrom, u) / Rate;   // the squeak rising
                float v = (float)Math.Sin(phase) + 0.3f * (float)Math.Sin(2.0 * phase);
                v *= Mathf.Min(1f, t / 0.005f) * Mathf.Exp(-t / 0.06f);
                if (i < click) v += 0.6f * (1f - i / (float)click) * (float)(rng.NextDouble() * 2.0 - 1.0);   // the catch
                data[i] = v * (1f - u * u * u);
            }
            return Make("Hiccup", data, HiccupPeak);
        }

        static AudioClip MakeGrowl()
        {
            var rng = new System.Random(GrowlSeed);
            var data = new float[(int)(Rate * GrowlSeconds)];
            int close = (int)(Rate * GrowlCloseSeconds);
            double phase = 0;
            float rasp = 0f, hiss = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, u = i / (float)data.Length;
                phase += 2.0 * Math.PI * GrowlFrom * Mathf.Pow(GrowlTo / GrowlFrom, u) / Rate;   // the throat tightening
                float buzz = (float)(Math.Sin(phase) + 0.45 * Math.Sin(3.0 * phase) + 0.25 * Math.Sin(5.0 * phase) + 0.12 * Math.Sin(7.0 * phase));
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                rasp += 0.02f * (n - rasp);   // a one-pole low-pass at about 140 Hz: the rattle in the loudness
                hiss += 0.15f * (n - hiss);   // about 1 kHz: breath under it
                float v = buzz * (0.55f + 2.2f * Mathf.Abs(rasp)) + 0.25f * hiss;
                float env = Mathf.Min(1f, t / 0.05f) * (0.45f + 0.55f * u);   // swelling to the end
                if (i > data.Length - close) env *= (data.Length - i) / (float)close;
                data[i] = v * env;
            }
            return Make("Growl", data, GrowlPeak);
        }

        static AudioClip MakeChomp()
        {
            var rng = new System.Random(ChompSeed);
            var data = new float[(int)(Rate * ChompSeconds)];
            int click = (int)(Rate * ChompClickSeconds), gap = (int)(Rate * ChompGap);
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, u = i / (float)data.Length;
                float v = 0.6f * Mathf.Min(1f, t / 0.002f) * Mathf.Exp(-t / 0.03f) * Mathf.Sin(2f * Mathf.PI * ChompThumpHz * t);   // the jaw's weight
                for (int k = 0; k < 2; k++)
                {
                    int j = i - k * gap;
                    if (j < 0) continue;
                    float tk = j / (float)Rate, loud = k == 0 ? 1f : 0.6f;
                    v += loud * Mathf.Exp(-tk / 0.02f) * Mathf.Sin(2f * Mathf.PI * ChompRingHz * tk);   // the teeth meeting
                    if (j < click) v += loud * 0.9f * (1f - j / (float)click) * (float)(rng.NextDouble() * 2.0 - 1.0);
                }
                data[i] = v * (1f - u * u * u);
            }
            return Make("Chomp", data, ChompPeak);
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
            Builds++;
            return clip;
        }
    }
}
