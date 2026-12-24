using System;
using System.Collections.Generic;
using NUnit.Framework;
using Shipfaced.Sim;

namespace Shipfaced.Sim.Tests
{
    // The voice buffer against a made-up network: frames every 20 ms, each with its own delay, some lost.
    public class VoiceBufferTests
    {
        const int Frame = VoiceBuffer.FrameSamples;

        static float[] Tone(int index)
        {
            var f = new float[Frame];
            for (int i = 0; i < Frame; i++) f[i] = 0.5f * (float)Math.Sin(2.0 * Math.PI * 200.0 * (index * Frame + i) / VoiceBuffer.SampleRate);
            return f;
        }

        // Plays `frames` frames of tone through the buffer; delayMs gives each frame's delay (negative: lost). Returns the output.
        static float[] Run(VoiceBuffer b, int frames, Func<int, double> delayMs, int outRate = 48000, double extraSeconds = 1.0)
        {
            var arrivals = new List<KeyValuePair<double, int>>();
            for (int i = 0; i < frames; i++) { double d = delayMs(i); if (d >= 0) arrivals.Add(new KeyValuePair<double, int>(i * 20.0 + d, i)); }
            arrivals.Sort((x, y) => x.Key.CompareTo(y.Key));
            int block = 512, total = (int)((frames * 0.02 + extraSeconds) * outRate) / block * block, k = 0;
            var all = new float[total];
            var part = new float[block];
            for (int at = 0; at < total; at += block)
            {
                double now = at * 1000.0 / outRate;
                while (k < arrivals.Count && arrivals[k].Key <= now) { b.Write(arrivals[k].Value, Tone(arrivals[k].Value)); k++; }
                b.Read(part, block, outRate);
                Array.Copy(part, 0, all, at, block);
            }
            return all;
        }

        // The biggest step between two samples: a 200 Hz tone at half volume never steps more than 0.0132 at 48 kHz.
        static float BiggestStep(float[] x)
        {
            float worst = 0f;
            for (int i = 1; i < x.Length; i++) worst = Math.Max(worst, Math.Abs(x[i] - x[i - 1]));
            return worst;
        }

        static double SoundingSeconds(float[] x, int rate)
        {
            int blocks = 0, n = rate / 100;
            for (int at = 0; at + n <= x.Length; at += n)
            {
                double e = 0;
                for (int i = 0; i < n; i++) e += x[at + i] * x[at + i];
                if (Math.Sqrt(e / n) > 0.2) blocks++;
            }
            return blocks * 0.01;
        }

        [Test]
        public void AGoodLinePlaysEveryFrame([Values(48000, 44100)] int rate)
        {
            var b = new VoiceBuffer();
            float[] x = Run(b, 200, i => 30, rate);
            Assert.AreEqual(200, b.Played);
            Assert.AreEqual(0, b.Late + b.Missing + b.Skipped);
            Assert.AreEqual(4.0, SoundingSeconds(x, rate), 0.06);
            Assert.Less(BiggestStep(x), 0.03f);
            Assert.IsFalse(b.Playing, "goes quiet after the last frame");
        }

        [Test]
        public void AnUnevenLineStillPlaysNearlyAll()
        {
            var r = new Random(3);
            var b = new VoiceBuffer();
            float[] x = Run(b, 500, i => 40 + r.NextDouble() * 60);
            Assert.Greater(SoundingSeconds(x, 48000), 9.5);
            Assert.Less(BiggestStep(x), 0.03f);
        }

        [Test]
        public void LostFramesLeaveShortGapsAndNoClicks()
        {
            var r = new Random(5);
            var b = new VoiceBuffer();
            float[] x = Run(b, 500, i => r.NextDouble() < 0.05 ? -1 : 30 + r.NextDouble() * 20);
            Assert.Greater(b.Missing, 5);
            Assert.Greater(SoundingSeconds(x, 48000), 9.0);
            Assert.Less(BiggestStep(x), 0.06f);
        }

        [Test]
        public void ALineThatGetsSlowerIsFollowed()
        {
            var b = new VoiceBuffer();
            // Everything after the first two seconds comes 400 ms later.
            float[] x = Run(b, 400, i => i < 100 ? 30 : 430);
            Assert.Greater(SoundingSeconds(x, 48000), 7.4);
        }

        [Test]
        public void AFreezeDoesNotLeaveADelay()
        {
            var b = new VoiceBuffer();
            // A one second freeze: its fifty frames all arrive together at the end of it.
            Run(b, 400, i => i >= 100 && i < 150 ? (150 - i) * 20 + 30 : 30, 48000, 0);
            Assert.Greater(b.Skipped + b.Late, 20);
            Assert.IsTrue(b.Playing);
            Assert.LessOrEqual(b.Waiting, VoiceBuffer.MaxStartFrames + 2);
        }

        [Test]
        public void ASecondStretchStartsFresh()
        {
            var b = new VoiceBuffer();
            float[] one = Run(b, 50, i => 30);
            Assert.IsFalse(b.Playing);
            var part = new float[Frame];
            for (int i = 5000; i < 5010; i++) b.Write(i, Tone(i));
            Assert.IsTrue(b.Playing);
            double e = 0;
            for (int i = 0; i < 12; i++) { b.Read(part, Frame, 48000); foreach (float v in part) e += v * v; }
            Assert.Greater(e, 100.0);
            Assert.Greater(SoundingSeconds(one, 48000), 0.9);
        }

        [Test]
        public void ASenderThatCountsFromZeroAgainIsHeard()
        {
            var b = new VoiceBuffer();
            for (int i = 3000; i < 3010; i++) b.Write(i, Tone(i));
            var part = new float[Frame];
            for (int i = 0; i < 6; i++) b.Read(part, Frame, 48000);
            int before = b.Played;
            for (int i = 0; i < 20; i++) { b.Write(i, Tone(i)); b.Read(part, Frame, 48000); }
            for (int i = 0; i < 10; i++) b.Read(part, Frame, 48000);
            Assert.Greater(b.Played - before, 10);
        }
    }
}
