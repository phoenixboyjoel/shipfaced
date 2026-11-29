using System;
using System.Collections.Generic;

namespace Shipfaced.Sim
{
    // AtSeconds: real seconds under way.
    public struct ArmVisit { public float AtSeconds; public int Place; public bool Two; }

    // The seeded plan of arm visits for one voyage. Pure: one System.Random, drawn in a fixed order so a seed's plan
    // depends on nothing else. Margins and gaps are for the full voyage and shrink in proportion on a shortened one.
    public static class ArmPlan
    {
        public const float QuietAtStartS = 60f, QuietAtEndS = 30f, GapS = 50f;   // on the full voyage (VoyageClock.Seconds)
        public const int TwoArmsFromVoyage = 5, TwoArmsFromPlayers = 4;

        public static int VisitsFor(int voyage)
        {
            if (voyage < 1) voyage = 1;
            return voyage == 1 ? 0 : voyage <= 3 ? 1 : voyage == 4 ? 2 : 3;
        }

        public static List<ArmVisit> Draw(int seed, int voyage, int players, float voyageSeconds)
        {
            var plan = new List<ArmVisit>();
            int n = VisitsFor(voyage);
            if (n == 0 || !(voyageSeconds > 0f) || float.IsInfinity(voyageSeconds)) return plan;
            double k = voyageSeconds / VoyageClock.Seconds;
            var rng = new Random(seed);
            double free = (VoyageClock.Seconds - QuietAtStartS - QuietAtEndS) * k - (n - 1) * GapS * k;
            var offsets = new double[n];
            for (int i = 0; i < n; i++) offsets[i] = rng.NextDouble() * free;
            Array.Sort(offsets);
            for (int i = 0; i < n; i++) plan.Add(new ArmVisit { AtSeconds = (float)(QuietAtStartS * k + offsets[i] + i * GapS * k) });
            for (int i = 0; i < n; i++) { var v = plan[i]; v.Place = rng.Next(ArmRules.PlaceCount); plan[i] = v; }
            if (voyage >= TwoArmsFromVoyage && players >= TwoArmsFromPlayers) { int two = rng.Next(n); var v = plan[two]; v.Two = true; plan[two] = v; }
            return plan;
        }
    }
}
