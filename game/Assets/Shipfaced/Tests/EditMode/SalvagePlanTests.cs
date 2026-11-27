using System.Collections.Generic;
using NUnit.Framework;

namespace Shipfaced.Sim.Tests
{
    public class SalvagePlanTests
    {
        const float Eps = 1e-4f;
        static bool Same(SalvageDrop a, SalvageDrop b) => a.AtSeconds == b.AtSeconds && a.Starboard == b.Starboard && a.Far == b.Far && a.OutM == b.OutM;
        static bool SamePlan(List<SalvageDrop> a, List<SalvageDrop> b) { if (a.Count != b.Count) return false; for (int i = 0; i < a.Count; i++) if (!Same(a[i], b[i])) return false; return true; }

        [Test] public void SameSeedSamePlan() { var a = SalvagePlan.Draw(7, 300f); var b = SalvagePlan.Draw(7, 300f);
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++) Assert.IsTrue(Same(a[i], b[i]), "drop " + i); }

        [Test] public void DifferentSeedsDiffer() => Assert.IsFalse(SamePlan(SalvagePlan.Draw(7, 300f), SalvagePlan.Draw(8, 300f)));

        [Test] public void TimesKeepTheEdgesAndTheGaps() {
            for (int seed = 0; seed < 50; seed++)
            {
                var p = SalvagePlan.Draw(seed, 300f);
                Assert.GreaterOrEqual(p.Count, 9, "seed " + seed); Assert.LessOrEqual(p.Count, 14, "seed " + seed);
                Assert.GreaterOrEqual(p[0].AtSeconds, 15f - Eps); Assert.LessOrEqual(p[0].AtSeconds, 25f + Eps);
                Assert.LessOrEqual(p[p.Count - 1].AtSeconds, 285f + Eps);
                for (int i = 0; i + 1 < p.Count; i++)
                {
                    float gap = p[i + 1].AtSeconds - p[i].AtSeconds;
                    Assert.GreaterOrEqual(gap, 20f - Eps, "seed " + seed + " gap " + i); Assert.LessOrEqual(gap, 30f + Eps, "seed " + seed + " gap " + i);
                }
            } }

        [Test] public void OutDistanceMatchesTheLane() {
            for (int seed = 0; seed < 50; seed++) foreach (var d in SalvagePlan.Draw(seed, 300f))
            {
                if (d.Far) { Assert.GreaterOrEqual(d.OutM, 4f - Eps); Assert.LessOrEqual(d.OutM, 12f + Eps); }
                else { Assert.GreaterOrEqual(d.OutM, 0.5f - Eps); Assert.LessOrEqual(d.OutM, 1.5f + Eps); }
            } }

        [Test] public void BothLanesAndBothSidesOccur() {
            int n = 0, far = 0, star = 0;
            for (int seed = 0; seed < 50; seed++) foreach (var d in SalvagePlan.Draw(seed, 300f)) { n++; if (d.Far) far++; if (d.Starboard) star++; }
            float farShare = far / (float)n, starShare = star / (float)n;
            Assert.GreaterOrEqual(farShare, 0.35f); Assert.LessOrEqual(farShare, 0.65f);
            Assert.GreaterOrEqual(starShare, 0.35f); Assert.LessOrEqual(starShare, 0.65f); }

        [Test] public void AShortVoyageHasAtMostOne() {
            for (int seed = 0; seed < 50; seed++) { Assert.LessOrEqual(SalvagePlan.Draw(seed, 40f).Count, 1, "seed " + seed); Assert.AreEqual(0, SalvagePlan.Draw(seed, 29.9f).Count, "seed " + seed); } }
    }
}
