using System.Collections.Generic;

namespace Shipfaced.Sim
{
    // Hiding: resting by a crate. Walking: on its way to a site. WindUp: the tell (giggle and shake) before the punch.
    // Held: in a player's hands. Overboard: in the sea, swimming back. Jammed: plugging a hole.
    public enum ScuttlerPhase : byte { Hiding, Walking, WindUp, Held, Overboard, Jammed }

    // The Scuttler's rules that need no scene: its timings, which hole site it goes for, and how many come aboard.
    public static class ScuttlerBrain
    {
        public const float WindUpSeconds = 1.5f, RestMin = 20f, RestMax = 30f, SwimBackSeconds = 30f;
        public const float FastRestSeconds = 3f;   // the rest with -fast (scenarios)
        public const float JamSeconds = HullModel.JamScuttlerSeconds;
        // The most Scuttlers aboard at once; a client never holds more, whatever a roster message says.
        public const int MaxCount = 8;

        // Prefers, in order: an unfixed site that is not yet Large, then any fixed site, then any site; at random within
        // the first group that has one. -1 only when sites is empty.
        public static int PickSite(IReadOnlyList<HoleSite> sites, System.Random rng)
        {
            if (sites == null || sites.Count == 0) return -1;
            int pick = PickWhere(sites, rng, s => s.Fix == FixKind.None && s.State < HoleState.Large);
            if (pick < 0) pick = PickWhere(sites, rng, s => s.Fix != FixKind.None);
            return pick >= 0 ? pick : sites[rng.Next(sites.Count)].Id;
        }

        // The same, avoiding sites other Scuttlers have claimed: the first preference group with an unclaimed site wins, so
        // an unclaimed site in a lower group beats sharing a claimed one. Only when every site is claimed may it share.
        public static int PickSite(IReadOnlyList<HoleSite> sites, System.Random rng, ICollection<int> claimedByOthers)
        {
            if (claimedByOthers == null || claimedByOthers.Count == 0) return PickSite(sites, rng);
            if (sites == null || sites.Count == 0) return -1;
            int pick = PickWhere(sites, rng, s => !claimedByOthers.Contains(s.Id) && s.Fix == FixKind.None && s.State < HoleState.Large);
            if (pick < 0) pick = PickWhere(sites, rng, s => !claimedByOthers.Contains(s.Id) && s.Fix != FixKind.None);
            if (pick < 0) pick = PickWhere(sites, rng, s => !claimedByOthers.Contains(s.Id));
            return pick >= 0 ? pick : PickSite(sites, rng);
        }

        // The next rest between punches: uniform in [RestMin, RestMax], or exactly FastRestSeconds when fast (which draws
        // nothing, so a fast run's site picks follow the same seed). Each Scuttler draws from its own generator.
        public static float NextRest(System.Random rng, bool fast) =>
            fast ? FastRestSeconds : RestMin + (float)rng.NextDouble() * (RestMax - RestMin);

        // 1 for 1 to 2 players, 2 for 3 to 6; never more than MaxCount.
        public static int CountFor(int players) => System.Math.Min(MaxCount, players >= 3 ? 2 : 1);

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
