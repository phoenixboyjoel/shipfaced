using System;

namespace Shipfaced.Sim
{
    // What opens a hole in a take: a Nibbler, a sea, a rock on the way past, the arm coming down.
    public enum TakeCause : byte { Nibbler, Sea, Rock, Arm }
    // By then at least this many holes are open; what is missing is opened there and then by the cause.
    public struct TakeHoles { public float AtSeconds; public int Open; public TakeCause Cause; }

    // The two rough clips Joel liked best (2026-12-24, takes 3 and 4) as a voyage: the same troubles at the same seconds, so the
    // game's own film can be watched beside them. Only a film sets it (-take 3 or 4, RunScenarios.Takes); 0 is the game as played.
    // Ramp asks it for the length, the parts of the voyage, the sea and the leaks; the rest the film's host does by it. What the
    // crew does about any of it is up to them, as ever.
    public static class Take
    {
        public static int Current;                 // 0: none; 3: calm, then it builds; 4: everything at once from the first second
        public static bool On => Current == 3 || Current == 4;

        public const float Seconds = 68f, FilmSeconds = 75.5f;   // cast-off to harbor; the clips end 7.5 s after it

        // Shares of the voyage where it gets busy, bad, and turns into the sprint.
        public static float StartOf(Beat beat) =>
            beat == Beat.Calm ? 0f : beat == Beat.Sprint ? 53f / Seconds : Current == 4 ? 0f : beat == Beat.Busy ? 13f / Seconds : 34f / Seconds;

        static readonly TakeHoles[] Third =
        {
            H(6.3f, 1, TakeCause.Nibbler), H(13.3f, 2, TakeCause.Nibbler), H(19.2f, 3, TakeCause.Nibbler), H(22f, 3, TakeCause.Rock), H(34.4f, 3, TakeCause.Nibbler),
            H(43.2f, 6, TakeCause.Arm), H(48f, 5, TakeCause.Sea), H(54.5f, 5, TakeCause.Sea), H(60.5f, 6, TakeCause.Sea),
        };
        static readonly TakeHoles[] Fourth =
        {
            H(2.7f, 1, TakeCause.Nibbler), H(3.2f, 3, TakeCause.Nibbler), H(4.6f, 5, TakeCause.Arm), H(6.4f, 5, TakeCause.Rock), H(13f, 5, TakeCause.Sea),
            H(20f, 5, TakeCause.Sea), H(27f, 6, TakeCause.Sea), H(37.6f, 6, TakeCause.Arm), H(45f, 5, TakeCause.Sea), H(52f, 6, TakeCause.Sea), H(59f, 6, TakeCause.Sea),
        };
        static TakeHoles H(float at, int open, TakeCause cause) => new TakeHoles { AtSeconds = at, Open = open, Cause = cause };
        public static TakeHoles[] Holes => Current == 4 ? Fourth : Third;

        // When each Nibbler comes out, when the arm's groan starts, when something shiny floats by and somebody goes in after it,
        // when the sail is let out.
        static readonly float[] ThirdOut = { 4.2f, 17.5f, 33f, 50f }, FourthOut = { 0.6f, 1.2f, 1.8f, 3f };
        static readonly float[] ThirdArm = { 39.2f }, FourthArm = { 0.6f, 33.6f };
        public static float[] ArmAt => Current == 4 ? FourthArm : ThirdArm;
        public const int ArmPoints = 48;           // more than a crew of four lands before it has swept the deck a few times
        public static float ShinyAt => Current == 4 ? 8f : 27.5f;
        public const float ColdSeconds = 4.5f;     // out cold: the game's ten are most of a clip's best part
        public static float FullSailAt => Current == 4 ? 0f : 15.5f;

        public static int Awake(float seconds)
        {
            int n = 0;
            foreach (float t in Current == 4 ? FourthOut : ThirdOut) if (t <= seconds) n++;
            return n;
        }

        // How full the hull is, by the second. The clips were drowning by the end; here it stays under HullModel.LineAt, where
        // bailing still counts, until the last seconds before the harbor.
        static readonly float[] ThirdT = { 0f, 6.3f, 10f, 20f, 30f, 35f, 40f, 45f, 50f, 55f, 60f, 64.5f, 68f }, ThirdV = { 0f, 0f, 0.02f, 0.05f, 0.13f, 0.18f, 0.28f, 0.40f, 0.50f, 0.58f, 0.64f, 0.71f, 0.85f };
        static readonly float[] FourthT = { 0f, 2.7f, 5f, 10f, 15f, 20f, 40f, 58f, 62.5f, 68f }, FourthV = { 0f, 0f, 0.05f, 0.30f, 0.46f, 0.54f, 0.61f, 0.65f, 0.71f, 0.85f };

        public static float FloodAt(float seconds)
        {
            float[] t = Current == 4 ? FourthT : ThirdT, v = Current == 4 ? FourthV : ThirdV;
            if (!(seconds > t[0])) return v[0];
            for (int i = 1; i < t.Length; i++)
                if (seconds <= t[i]) return v[i - 1] + (v[i] - v[i - 1]) * (seconds - t[i - 1]) / (t[i] - t[i - 1]);
            return v[v.Length - 1];
        }

        // The leaks' rate that keeps the water on that course, given what the open holes let in at a rate of 1. Bailing and mending
        // still tell: with nothing open nothing comes in.
        public const float LeakMin = 0.15f, LeakMax = 16f, SettleSeconds = 3f;
        public static float Leak = 1f;             // the host's film sets it; Ramp hands it on
        public static float LeakFor(float seconds, float flood01, float litresASecondAtOne, float capacity)
        {
            if (!(litresASecondAtOne > 0f)) return 1f;
            float course = FloodAt(seconds + 1f) - FloodAt(seconds), behind = (FloodAt(seconds) - flood01) / SettleSeconds;
            return Math.Min(LeakMax, Math.Max(LeakMin, capacity * (course + behind) / litresASecondAtOne));
        }
    }
}
