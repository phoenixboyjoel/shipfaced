using UnityEngine;

namespace Shipfaced.Sim
{
    public enum WobbleComfort : byte { Full, Reduced, Off }

    // The wobble from the drink: how strong each effect is at each level. A joke, not a handicap: none of it touches aim or input.
    public static class WobbleRules
    {
        public const int MaxLevel = 5;
        public const float DecaySeconds = 30f;
        public const int SwigHeal = 2, SwigsPerBarrel = 4, Barrels = 3;
        public const float SwigGapSeconds = 0.8f, HostSwigGapSeconds = 0.6f;   // (plan's choice) "it takes under a second"; the host's has slack, as the punch's gap has
        // (plan's choice) how strong each effect is at level 1 with comfort full; each grows in step with the level.
        public const float RollDegPerLevel = 1f, RollHz = 0.5f;         // the drinker's view rolls about its own forward axis
        public const float BobMPerLevel = 0.006f, BobHz = 0.9f;         // and lifts and drops
        public const float DriftPerLevel = 0.04f, DriftHz = 0.35f;      // sideways speed as a fraction of the walking speed, while walking
        public const float HiccupBaseSeconds = 24f, HiccupJoltM = 0.03f, HiccupJoltSeconds = 0.15f;
        public const float SwayDegPerLevel = 2f, SwayHz = 0.5f;         // what the others see of the sailor

        public static float Scale(WobbleComfort comfort) => comfort == WobbleComfort.Full ? 1f : comfort == WobbleComfort.Reduced ? 0.5f : 0f;

        static int Clamp(int level) => level < 0 ? 0 : level > MaxLevel ? MaxLevel : level;
        static float Wave(float perLevel, float hz, int level, float scale, float t) => perLevel * Clamp(level) * scale * Mathf.Sin(2f * Mathf.PI * hz * t);

        public static float RollDeg(int level, WobbleComfort comfort, float t) => Wave(RollDegPerLevel, RollHz, level, Scale(comfort), t);
        public static float BobM(int level, WobbleComfort comfort, float t) => Wave(BobMPerLevel, BobHz, level, Scale(comfort), t);
        public static float Drift(int level, WobbleComfort comfort, float t) => Wave(DriftPerLevel, DriftHz, level, Scale(comfort), t);
        public static float SwayDeg(int level, float t) => Wave(SwayDegPerLevel, SwayHz, level, 1f, t);

        // Seconds between hiccups; +infinity at level 0.
        public static float HiccupEvery(int level) { int l = Clamp(level); return l == 0 ? float.PositiveInfinity : HiccupBaseSeconds / l; }
    }

    // One player's wobble level and the count toward its next fall.
    public sealed class Wobble
    {
        public int Level { get; private set; }
        float _count;   // seconds since the level left 0 or last fell; a swig does not restart it

        // The level after: one more, MaxLevel at most.
        public int Swig()
        {
            if (Level == 0) _count = 0f;
            if (Level < WobbleRules.MaxLevel) Level++;
            return Level;
        }

        // True on a step the level fell. A dt longer than one decay drops one level only.
        public bool Tick(float dt, float decaySeconds = WobbleRules.DecaySeconds)
        {
            if (Level == 0) return false;
            _count += dt;
            if (_count < decaySeconds) return false;
            Level--;
            _count = 0f;
            return true;
        }

        public void Clear() { Level = 0; _count = 0f; }
    }
}
