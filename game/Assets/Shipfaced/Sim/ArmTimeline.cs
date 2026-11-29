using UnityEngine;

namespace Shipfaced.Sim
{
    public enum ArmPhase : byte { Warning, Up, Grip, SweepTell, SqueezeTell, Leaving, Gone }
    public enum ArmEnd : byte { None, Done, BeatenOff, Removed }      // Done: after the third squeeze. Removed: the voyage ended or was reset
    public enum ArmEventKind : byte { Slam, Sweep, Squeeze }
    public struct ArmEvent { public float At; public ArmEventKind Kind; }

    // One arm visit in seconds since its warning began. Pure: every window derives the same phase from the same time.
    public static class ArmTimeline
    {
        public const float UpAt = 3f, SlamAt = 4f;
        public const float FirstSweepTellAt = 8f, FirstSqueezeTellAt = 12f, CycleSeconds = 8f;
        public const float SweepTellSeconds = 1f, SqueezeTellSeconds = 1.2f;
        public const int Squeezes = 3;
        public const float LetGoAt = 29.2f;                           // the third squeeze's landing
        public const float LeaveSeconds = 1.5f;                       // (plan's choice) sliding back into the sea; it does nothing meanwhile

        public static readonly ArmEvent[] Events = Build();           // the seven landings, in time order

        static ArmEvent[] Build()
        {
            var e = new ArmEvent[1 + 2 * Squeezes];
            e[0] = new ArmEvent { At = SlamAt, Kind = ArmEventKind.Slam };
            for (int k = 0; k < Squeezes; k++)
            {
                e[1 + 2 * k] = new ArmEvent { At = FirstSweepTellAt + k * CycleSeconds + SweepTellSeconds, Kind = ArmEventKind.Sweep };
                e[2 + 2 * k] = new ArmEvent { At = FirstSqueezeTellAt + k * CycleSeconds + SqueezeTellSeconds, Kind = ArmEventKind.Squeeze };
            }
            return e;
        }

        public static int LandingsDue(float t)
        {
            int n = 0;
            for (int i = 0; i < Events.Length; i++) if (Events[i].At <= t) n++;
            return n;
        }

        // endedAt >= 0: it let go then (seconds since the warning began).
        public static ArmPhase PhaseAt(float t, float endedAt = -1f)
        {
            float end = endedAt >= 0f ? Mathf.Min(endedAt, LetGoAt) : LetGoAt;
            if (t >= end) return t < end + LeaveSeconds ? ArmPhase.Leaving : ArmPhase.Gone;
            if (t < UpAt) return ArmPhase.Warning;
            if (t < SlamAt) return ArmPhase.Up;
            for (int i = 1; i < Events.Length; i++)
            {
                var e = Events[i];
                float tell = e.Kind == ArmEventKind.Sweep ? SweepTellSeconds : SqueezeTellSeconds;
                if (t >= e.At - tell && t < e.At) return e.Kind == ArmEventKind.Sweep ? ArmPhase.SweepTell : ArmPhase.SqueezeTell;
            }
            return ArmPhase.Grip;
        }

        // From SlamAt until it lets go.
        public static bool Punchable(float t, float endedAt = -1f)
        {
            if (t < SlamAt) return false;
            var p = PhaseAt(t, endedAt);
            return p != ArmPhase.Leaving && p != ArmPhase.Gone;
        }
    }
}
