namespace Shipfaced.Sim
{
    // Health: the design's numbers (threats design, section 5). Nothing here reads a clock.
    public static class VitalsRules
    {
        public const int MaxHealth = 5;
        public const int BiteDamage = 1, StruggleBiteDamage = 1, SweepDamage = 1, SlamDamage = 2;
        public const float OutColdSeconds = 10f, SafeAfterWakeSeconds = 3f;
        public const int WakeHealth = 2, WakeInSeaHealth = 1;
        public const float ReviveHoldSeconds = 2f;
        public const float ReviveHoldTimeoutSeconds = 1f;   // (plan's choice) a hold with no request for this long has been let go, as FixSync.HoldTimeoutSeconds
    }

    // One player's health. The host keeps one for each player; nothing in it reads a clock.
    public sealed class Vitals
    {
        public int Health { get; private set; } = VitalsRules.MaxHealth;
        public bool OutCold { get; private set; }
        public float OutColdLeft { get; private set; }       // seconds until it wakes by itself; 0 when awake
        public float SafeLeft { get; private set; }          // seconds of the safe time after waking still to run
        public bool Hurtable => !OutCold && SafeLeft <= 0f;  // awake and not in the safe time

        // False, and nothing changes, when points <= 0 or not Hurtable. At 0 health it is out cold for outColdSeconds.
        public bool Hurt(int points, float outColdSeconds = VitalsRules.OutColdSeconds)
        {
            if (points <= 0 || !Hurtable) return false;
            Health = System.Math.Max(0, Health - points);
            if (Health == 0) { OutCold = true; OutColdLeft = outColdSeconds; }
            return true;
        }

        // The points it gave: 0 when out cold or points <= 0.
        public int Heal(int points)
        {
            if (OutCold || points <= 0) return 0;
            int after = System.Math.Min(VitalsRules.MaxHealth, Health + points);
            int gave = after - Health;
            Health = after;
            return gave;
        }

        // True on the step it woke by itself. A wake and the start of the safe count are one step.
        public bool Tick(float dt)
        {
            if (OutCold)
            {
                OutColdLeft -= dt;
                if (OutColdLeft > 0f) return false;
                Wake(VitalsRules.WakeHealth);
                return true;
            }
            if (SafeLeft > 0f) SafeLeft = System.Math.Max(0f, SafeLeft - dt);
            return false;
        }

        public bool Revive() { if (!OutCold) return false; Wake(VitalsRules.WakeHealth); return true; }
        public bool IntoSea() { if (!OutCold) return false; Wake(VitalsRules.WakeInSeaHealth); return true; }

        public void Reset() { Health = VitalsRules.MaxHealth; OutCold = false; OutColdLeft = 0f; SafeLeft = 0f; }

        void Wake(int health) { Health = health; OutCold = false; OutColdLeft = 0f; SafeLeft = VitalsRules.SafeAfterWakeSeconds; }
    }
}
