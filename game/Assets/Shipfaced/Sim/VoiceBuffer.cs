using System;

namespace Shipfaced.Sim
{
    // One speaker's voice between the network and the loudspeaker. Frames of FrameSamples (20 ms at 48 kHz) are written as
    // they arrive, in any order, with some missing; the sound card reads a steady stream at its own rate. No Unity in here.
    //   starting    the first frame of a stretch of speech waits (StartFrames, 80 ms to begin with) so later ones can be late
    //   a gap       a missing frame fades out over the last one and fades back in, so it never clicks
    //   late        when several frames in a row come too late to play, the stretch starts again with a longer wait
    //   piling up   when more than MaxExtraFrames wait beyond that, it skips ahead, so a hitch does not leave a lasting delay
    //   the end     after EndFrames with nothing to play it goes quiet and waits for the next stretch
    // Write is called on the game's thread and Read on the sound thread; everything is under one lock.
    public sealed class VoiceBuffer
    {
        public const int SampleRate = 48000, FrameSamples = 960;
        public const int MinStartFrames = 4, MaxStartFrames = 12, MaxExtraFrames = 10, EndFrames = 15, LateToRestart = 4;
        const int Slots = 64;
        const float RampPerSample = 1f / 240f;    // 5 ms from silent to full

        readonly object gate = new object();
        readonly float[][] frames = new float[Slots][];
        readonly int[] indexOf = new int[Slots];
        readonly float[] last = new float[FrameSamples];

        bool started, playing;
        int next, newest, at, waited, missed, lateRun, startFrames = MinStartFrames;
        bool haveFrame;
        float gain, s0, s1, frac = 1f;

        public int Late { get; private set; }
        public int Missing { get; private set; }
        public int Skipped { get; private set; }
        public int Played { get; private set; }
        public int StartFrames { get { lock (gate) return startFrames; } }
        // Whether speech is coming out (or about to), and how loud it was lately, 0 to 1.
        public bool Playing { get { lock (gate) return started; } }
        public float Level { get; private set; }
        // How many frames wait to be played: the delay this buffer adds, in 20 ms steps.
        public int Waiting { get { lock (gate) return started ? newest - next : 0; } }

        public VoiceBuffer()
        {
            for (int i = 0; i < Slots; i++) { frames[i] = new float[FrameSamples]; indexOf[i] = -1; }
        }

        public void Write(int index, float[] samples)
        {
            if (samples == null || samples.Length != FrameSamples || index < 0) return;
            lock (gate)
            {
                if (!started) Begin(index);
                else if (index < next || index - next >= Slots)
                {
                    // Too late to play (or from a sender that started counting again, or after a very long gap).
                    Late++;
                    if (++lateRun < LateToRestart && index < next) return;
                    startFrames = Math.Min(MaxStartFrames, startFrames + 2);
                    Begin(index);
                }
                else lateRun = 0;
                int slot = index % Slots;
                Array.Copy(samples, frames[slot], FrameSamples);
                indexOf[slot] = index;
                if (index > newest) newest = index;
            }
        }

        // Forget everything (the speaker left, or was muted).
        public void Clear()
        {
            lock (gate) { started = playing = false; gain = 0f; Level = 0f; }
        }

        void Begin(int index)
        {
            for (int i = 0; i < Slots; i++) indexOf[i] = -1;
            started = true;
            playing = false;
            next = newest = index;
            at = waited = missed = lateRun = 0;
            haveFrame = false;
        }

        // Fills count mono samples at the given output rate.
        public void Read(float[] into, int count, int outputRate)
        {
            float step = SampleRate / (float)Math.Max(8000, outputRate), loud = 0f;
            lock (gate)
            {
                for (int i = 0; i < count; i++)
                {
                    while (frac >= 1f) { s0 = s1; s1 = NextSample(); frac -= 1f; }
                    float v = s0 + (s1 - s0) * frac;
                    frac += step;
                    into[i] = v;
                    loud += v * v;
                }
            }
            float rms = count > 0 ? (float)Math.Sqrt(loud / count) : 0f;
            Level = Math.Max(rms, Level * 0.85f);
        }

        float NextSample()
        {
            if (started && !playing)
            {
                if (++waited >= startFrames * FrameSamples) { playing = true; at = 0; NextFrame(); }
            }
            if (!playing) { gain = 0f; return 0f; }
            if (at >= FrameSamples)
            {
                at = 0;
                next++;
                NextFrame();
                if (!playing) { gain = 0f; return 0f; }
            }
            float v = last[at++];
            float want = haveFrame ? 1f : 0f;
            gain = gain < want ? Math.Min(want, gain + RampPerSample) : Math.Max(want, gain - RampPerSample);
            return v * gain;
        }

        // Gets frame `next` ready to play: the real one, or (when it is missing) the last one again, fading out.
        void NextFrame()
        {
            if (newest - next > startFrames + MaxExtraFrames)
            {
                int to = newest - startFrames;
                Skipped += to - next;
                next = to;
                gain = 0f;    // comes back in over 5 ms, so the jump does not click
            }
            int slot = next % Slots;
            haveFrame = indexOf[slot] == next;
            if (haveFrame)
            {
                Array.Copy(frames[slot], last, FrameSamples);
                missed = 0;
                Played++;
                return;
            }
            missed++;
            if (next < newest) { Missing++; return; }
            if (missed < EndFrames) return;
            // Nothing more is coming: this stretch is over, and the next one may wait a little less.
            started = playing = false;
            startFrames = Math.Max(MinStartFrames, startFrames - 1);
        }
    }
}
