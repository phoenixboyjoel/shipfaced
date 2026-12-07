using System.Collections.Generic;

namespace Shipfaced.Sim
{
    // Hiding: resting by a crate. Walking: on its way to a site. WindUp: the tell (giggle and shake) before the punch.
    // Held: in a player's hands. Overboard: in the sea, swimming back. Jammed: plugging a hole.
    // Lunging: running at a player. Growling: stopped by them, the tell before the snap.
    public enum NibblerPhase : byte { Hiding, Walking, WindUp, Held, Overboard, Jammed, Lunging, Growling }

    // The Nibbler's rules that need no scene: its timings, which hole site it goes for, and how many come aboard.
    public static class NibblerBrain
    {
        public const float WindUpSeconds = 1.5f, SwimBackSeconds = 30f;
        public const float FastRestSeconds = 3f;   // the rest with -fast (scenarios)
        // Starting values from the first-play tuning pass (design 2026-11-28, section 3), to be retuned after play.
        public const float FirstRestMin = 4f, FirstRestMax = 8f;          // the first rest after cast-off
        public const float RestMin = 16f, RestMax = 24f;                  // between punches on voyage one
        // Each later voyage takes RestStepPerVoyage off both ends of the rest, down to the floor RestFloorMin..RestFloorMax.
        public const float RestStepPerVoyage = 2f, RestFloorMin = 8f, RestFloorMax = 12f;
        // One more Nibbler from voyage ExtraFromVoyage, and one more again from SecondExtraFromVoyage.
        public const int ExtraFromVoyage = 3, SecondExtraFromVoyage = 5;
        public const float JamSeconds = HullModel.JamNibblerSeconds;
        // A held Nibbler struggles free after this long in one player's hands (the host takes it from them).
        public const float StruggleSeconds = 4f;
        // The most Nibblers aboard at once; a client never holds more, whatever a roster message says.
        public const int MaxCount = 8;

        // Prefers, in order: an unfixed site that is Cracked (it finishes what it started), then an unfixed site that is not
        // yet Large, then any fixed site, then any site; at random within the first group that has one. -1 only when sites
        // is empty.
        public static int PickSite(IReadOnlyList<HoleSite> sites, System.Random rng)
        {
            if (sites == null || sites.Count == 0) return -1;
            int pick = PickWhere(sites, rng, s => s.Fix == FixKind.None && s.State == HoleState.Cracked);
            if (pick < 0) pick = PickWhere(sites, rng, s => s.Fix == FixKind.None && s.State < HoleState.Large);
            if (pick < 0) pick = PickWhere(sites, rng, s => s.Fix != FixKind.None);
            return pick >= 0 ? pick : sites[rng.Next(sites.Count)].Id;
        }

        // The same, avoiding sites other Nibblers have claimed: the first preference group with an unclaimed site wins, so
        // an unclaimed site in a lower group beats sharing a claimed one. Only when every site is claimed may it share.
        public static int PickSite(IReadOnlyList<HoleSite> sites, System.Random rng, ICollection<int> claimedByOthers)
        {
            if (claimedByOthers == null || claimedByOthers.Count == 0) return PickSite(sites, rng);
            if (sites == null || sites.Count == 0) return -1;
            int pick = PickWhere(sites, rng, s => !claimedByOthers.Contains(s.Id) && s.Fix == FixKind.None && s.State == HoleState.Cracked);
            if (pick < 0) pick = PickWhere(sites, rng, s => !claimedByOthers.Contains(s.Id) && s.Fix == FixKind.None && s.State < HoleState.Large);
            if (pick < 0) pick = PickWhere(sites, rng, s => !claimedByOthers.Contains(s.Id) && s.Fix != FixKind.None);
            if (pick < 0) pick = PickWhere(sites, rng, s => !claimedByOthers.Contains(s.Id));
            return pick >= 0 ? pick : PickSite(sites, rng);
        }

        // The same, also leaving out `avoid` (the site a blocked walk could not reach) for this one pick, so a single cracked
        // spot it cannot get to does not hold it forever. The avoided site is taken only when every other site is claimed
        // (then as the overload above). avoid < 0: exactly the overload above.
        public static int PickSite(IReadOnlyList<HoleSite> sites, System.Random rng, ICollection<int> claimedByOthers, int avoid)
        {
            if (avoid < 0) return PickSite(sites, rng, claimedByOthers);
            if (sites == null || sites.Count == 0) return -1;
            System.Func<HoleSite, bool> free = s => s.Id != avoid && (claimedByOthers == null || !claimedByOthers.Contains(s.Id));
            int pick = PickWhere(sites, rng, s => free(s) && s.Fix == FixKind.None && s.State == HoleState.Cracked);
            if (pick < 0) pick = PickWhere(sites, rng, s => free(s) && s.Fix == FixKind.None && s.State < HoleState.Large);
            if (pick < 0) pick = PickWhere(sites, rng, s => free(s) && s.Fix != FixKind.None);
            if (pick < 0) pick = PickWhere(sites, rng, free);
            return pick >= 0 ? pick : PickSite(sites, rng, claimedByOthers);
        }

        // The first rest after cast-off: uniform in [FirstRestMin, FirstRestMax] (one draw), or exactly FastRestSeconds when
        // fast (which draws nothing, so a fast run's site picks follow the same seed).
        public static float FirstRest(System.Random rng, bool fast) =>
            fast ? FastRestSeconds : FirstRestMin + (float)rng.NextDouble() * (FirstRestMax - FirstRestMin);

        // The rest between punches on a voyage (1 is the first of a session; below 1 counts as 1): RestMin..RestMax less
        // RestStepPerVoyage per voyage after the first, neither end below its floor.
        public static void RestRange(int voyage, out float min, out float max)
        {
            int later = System.Math.Max(1, voyage) - 1;
            bool p = Pressure.On;
            min = System.Math.Max(p ? Pressure.RestFloorMin : RestFloorMin, (p ? Pressure.RestMin : RestMin) - RestStepPerVoyage * later);
            max = System.Math.Max(p ? Pressure.RestFloorMax : RestFloorMax, (p ? Pressure.RestMax : RestMax) - RestStepPerVoyage * later);
        }

        // The next rest between punches: uniform in RestRange(voyage), or exactly FastRestSeconds when fast (which draws
        // nothing, so a fast run's site picks follow the same seed). Each Nibbler draws from its own generator.
        public static float NextRest(System.Random rng, bool fast, int voyage)
        {
            if (fast) return FastRestSeconds;
            RestRange(voyage, out float min, out float max);
            return min + (float)rng.NextDouble() * (max - min);
        }

        // One for every two players, rounded up; one more from ExtraFromVoyage and one more again from SecondExtraFromVoyage;
        // never more than players + 1 nor MaxCount, and at least 1. A voyage below 1 counts as 1.
        public static int CountFor(int players, int voyage)
        {
            int n = (players + 1) / 2;
            if (voyage >= ExtraFromVoyage) n++;
            if (voyage >= SecondExtraFromVoyage) n++;
            if (Pressure.On) n += Pressure.ExtraNibblers;
            n = System.Math.Min(n, players + 1 + (Pressure.On ? Pressure.ExtraNibblers : 0));
            n = System.Math.Min(n, MaxCount);
            return System.Math.Max(1, n);
        }

        // The lunge (threats design, stage 2): runs at a player, stops within about a metre, growls, then bites if still in reach.
        public const float LungeSpeed = 3f, LungeStopM = 1f, GrowlSeconds = 1f, BiteReachM = 1.5f, LungeGiveUpSeconds = 4f, MissDazeSeconds = 1f;
        public const int LungesFromVoyage = 4, LungeOneInOnFour = 5, LungeOneInLater = 3;

        // Of its own accord a Nibbler lunges one rest in this many: 0 (never) below voyage 4, 5 on voyage 4, 3 from voyage 5.
        public static int LungeOneIn(int voyage) => voyage < LungesFromVoyage ? (Pressure.On ? Pressure.LungeOneIn : 0) : voyage == LungesFromVoyage ? LungeOneInOnFour : LungeOneInLater;

        // Draws nothing when LungeOneIn(voyage) is 0.
        public static bool PicksPlayer(System.Random rng, int voyage)
        {
            int oneIn = LungeOneIn(voyage);
            return oneIn != 0 && rng.Next(oneIn) == 0;
        }

        public static bool BiteLands(float flatDistanceM) => flatDistanceM <= BiteReachM;

        // Index of the nearest point by distance along the deck (x and z), -1 for none.
        public static int NearestPlayer(UnityEngine.Vector3 from, IReadOnlyList<UnityEngine.Vector3> onDeck)
        {
            int best = -1; float bd = float.MaxValue;
            for (int i = 0; i < onDeck.Count; i++)
            {
                float dx = onDeck[i].x - from.x, dz = onDeck[i].z - from.z, d = dx * dx + dz * dz;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        static int PickWhere(IReadOnlyList<HoleSite> sites, System.Random rng, System.Func<HoleSite, bool> ok)
        {
            int n = 0;
            for (int i = 0; i < sites.Count; i++) if (ok(sites[i])) n++;
            if (n == 0) return -1;
            int k = rng.Next(n);
            for (int i = 0; i < sites.Count; i++)
                if (ok(sites[i]) && k-- == 0) return sites[i].Id;
            return -1;
        }
    }
}
