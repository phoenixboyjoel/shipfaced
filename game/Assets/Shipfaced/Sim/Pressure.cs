namespace Shipfaced.Sim
{
    // The tuning a person plays with, apart from the rules the scenarios check (as NibblerCrew.Biting is): On is set once at
    // start by the game for a launch without -autotest, and never by automation or the tests, which keep the old numbers.
    // With it on the hull leaks faster, there is one more Nibbler from the first voyage, they rest less (less still as the
    // voyage goes on), swim back sooner, lunge from the first voyage, and the sea builds higher.
    // TODO(joel): every number here is a first guess from the 2026-12-07 play ("no pressure, no threat"), to retune by play.
    public static class Pressure
    {
        public static bool On;

        public const float LeakTimes = 4f;                       // one small hole above water: 2 litres a second
        public const int ExtraNibblers = 1;
        public const float RestMin = 8f, RestMax = 12f;           // between punches on voyage one
        public const float RestFloorMin = 5f, RestFloorMax = 8f;
        public const float LateRestFactor = 0.6f;                // the rest at arrival, as a share of the rest at cast-off
        public const float SwimBackSeconds = 10f;
        public const int LungeOneIn = 4;                         // before voyage four, where the old table starts
        public const float ArrivalIntensity = 2.6f;

        public static float LeakScale => On ? LeakTimes : 1f;
        // The rest a Nibbler takes at this point of the voyage (0 at cast-off, 1 at arrival), from the rest it drew.
        public static float RestAt(float rest, float progress01)
        {
            if (!On) return rest;
            float p = progress01 < 0f ? 0f : progress01 > 1f ? 1f : progress01;
            return rest * (1f + (LateRestFactor - 1f) * p);
        }
    }
}
