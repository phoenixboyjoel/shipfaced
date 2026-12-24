namespace Shipfaced.Sim
{
    // The tuning a person plays with, apart from the rules the scenarios check (as NibblerCrew.Biting is): On is set once at
    // start by the game for a launch without -autotest, and never by automation or the tests, which keep the old numbers
    // (one filmed voyage turns it on: ramp-film). With it on the voyage builds from calm to a sprint (Ramp: its length, the
    // leaks, the sea, the Nibblers' rests and the arm), there are more Nibblers from the first voyage, and they swim back
    // sooner and lunge from the first voyage.
    // TODO(joel): every number here is a first guess from the 2026-12-07 play ("no pressure, no threat"), to retune by play.
    public static class Pressure
    {
        public static bool On;

        public static int ExtraNibblers(int players) => players >= 3 ? 2 : 1;
        public const float SwimBackSeconds = 10f;
        public const int LungeOneIn = 4;                         // before voyage four, where the old table starts

        // Host: the leaks' rate at this moment of the voyage (Ramp.LeakTimes; the run flow keeps it up to date).
        public static float LeakNow = 1f;
        public static float LeakScale => On ? LeakNow : 1f;
    }
}
