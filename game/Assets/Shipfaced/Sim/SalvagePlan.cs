using System.Collections.Generic;

namespace Shipfaced.Sim
{
    // AtSeconds is real seconds of sailing since cast-off. OutM is metres outside the hull's side.
    public struct SalvageDrop { public float AtSeconds; public bool Starboard; public bool Far; public float OutM; }

    // The seeded schedule of salvage crates for one voyage. Pure: one System.Random, no Time.
    public static class SalvagePlan
    {
        public static List<SalvageDrop> Draw(int seed, float voyageSeconds)
        {
            var rng = new System.Random(seed);
            var plan = new List<SalvageDrop>();
            float last = voyageSeconds - SalvageRules.QuietBeforeEndS;
            float t = SalvageRules.FirstAfterS + (float)rng.NextDouble() * (SalvageRules.GapMaxS - SalvageRules.GapMinS);
            while (t <= last)
            {
                var d = new SalvageDrop { AtSeconds = t };
                d.Starboard = rng.Next(2) == 0;
                d.Far = rng.Next(2) == 0;
                float lo = d.Far ? SalvageRules.FarMinM : SalvageRules.NearMinM, hi = d.Far ? SalvageRules.FarMaxM : SalvageRules.NearMaxM;
                d.OutM = lo + (float)rng.NextDouble() * (hi - lo);
                plan.Add(d);
                t += SalvageRules.GapMinS + (float)rng.NextDouble() * (SalvageRules.GapMaxS - SalvageRules.GapMinS);
            }
            return plan;
        }
    }
}
