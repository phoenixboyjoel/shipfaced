using System;

namespace Shipfaced.Sim
{
    public struct ConditionReport { public int OpenSmall, OpenLarge, Jammed, Taped, Pasted, Bunged, Planked, FloodPoints, ConditionPct; }

    // The crew delivers someone else's boat: every hole and every ugly repair costs pay.
    public static class Payout
    {
        // Points of condition each item costs (FloodPoints cost one each).
        public const int SmallCost = 8, LargeCost = 15, JamCost = 5, TapeCost = 3, PasteCost = 3, BungCost = 2, PlankCost = 1;

        public static ConditionReport Assess(HullModel hull)
        {
            var r = new ConditionReport();
            var sites = hull.Sites;
            for (int i = 0; i < sites.Count; i++)
            {
                var s = sites[i];
                if (!s.IsHole) continue;
                switch (s.Fix)
                {
                    case FixKind.None: if (s.State == HoleState.Large) r.OpenLarge++; else r.OpenSmall++; break;
                    case FixKind.Jam: r.Jammed++; break;
                    case FixKind.Tape: r.Taped++; break;
                    case FixKind.Paste: r.Pasted++; break;
                    case FixKind.Bung: r.Bunged++; break;
                    case FixKind.Plank: r.Planked++; break;
                }
            }
            // One point per full 5% flooded; epsilon guards float error just under a multiple of 5.
            r.FloodPoints = (int)Math.Floor(hull.Flood01 * 100.0 / 5.0 + 1e-4);
            int lost = r.OpenSmall * SmallCost + r.OpenLarge * LargeCost + r.Jammed * JamCost + r.Taped * TapeCost
                     + r.Pasted * PasteCost + r.Bunged * BungCost + r.Planked * PlankCost + r.FloodPoints;
            r.ConditionPct = Math.Max(0, 100 - lost);
            return r;
        }

        public static int Pay(int fee, in ConditionReport r, bool sunk) => sunk ? 0 : fee * r.ConditionPct / 100;

        public static int Pay(int fee, in ConditionReport r, bool sunk, int crates, int bonusPerCrate) => sunk ? 0 : Pay(fee, r, false) + crates * bonusPerCrate;
    }
}
