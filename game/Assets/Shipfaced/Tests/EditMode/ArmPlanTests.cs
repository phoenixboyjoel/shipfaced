using System.Collections.Generic;
using NUnit.Framework;

namespace Shipfaced.Sim.Tests
{
    public class ArmPlanTests
    {
        const float Eps = 1e-4f;
        static bool Same(List<ArmVisit> a, List<ArmVisit> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (a[i].AtSeconds != b[i].AtSeconds || a[i].Place != b[i].Place || a[i].Two != b[i].Two) return false;
            return true;
        }
        static int TwoCount(List<ArmVisit> v) { int n = 0; foreach (var x in v) if (x.Two) n++; return n; }

        [Test] public void VisitsByVoyage()
        {
            Assert.AreEqual(0, ArmPlan.VisitsFor(0)); Assert.AreEqual(0, ArmPlan.VisitsFor(1)); Assert.AreEqual(1, ArmPlan.VisitsFor(2)); Assert.AreEqual(1, ArmPlan.VisitsFor(3));
            Assert.AreEqual(2, ArmPlan.VisitsFor(4)); Assert.AreEqual(3, ArmPlan.VisitsFor(5)); Assert.AreEqual(3, ArmPlan.VisitsFor(9));
        }
        [Test] public void TimesKeepTheEdgesAndTheGap()
        {
            for (int seed = 0; seed < 50; seed++) for (int voyage = 2; voyage <= 6; voyage++) foreach (int players in new[] { 1, 4 })
            {
                var plan = ArmPlan.Draw(seed, voyage, players, 300f);
                Assert.AreEqual(ArmPlan.VisitsFor(voyage), plan.Count);
                for (int i = 0; i < plan.Count; i++)
                {
                    Assert.GreaterOrEqual(plan[i].AtSeconds, 60f - Eps); Assert.LessOrEqual(plan[i].AtSeconds, 270f + Eps);
                    Assert.IsTrue(plan[i].Place >= 0 && plan[i].Place <= 3);
                    if (i > 0) Assert.GreaterOrEqual(plan[i].AtSeconds - plan[i - 1].AtSeconds, 50f - Eps);
                }
            }
        }
        [Test] public void AShortenedVoyageShrinksTheThreeMargins()
        {
            for (int seed = 0; seed < 50; seed++)
            {
                var a = ArmPlan.Draw(seed, 5, 1, 40f);
                Assert.GreaterOrEqual(a[0].AtSeconds, 8f - Eps); Assert.LessOrEqual(a[2].AtSeconds, 36f + Eps);
                for (int i = 1; i < 3; i++) Assert.GreaterOrEqual(a[i].AtSeconds - a[i - 1].AtSeconds, 6.6666f - Eps);
                var b = ArmPlan.Draw(seed, 5, 1, 150f);
                Assert.GreaterOrEqual(b[0].AtSeconds, 30f - Eps); Assert.LessOrEqual(b[2].AtSeconds, 135f + Eps);
                for (int i = 1; i < 3; i++) Assert.GreaterOrEqual(b[i].AtSeconds - b[i - 1].AtSeconds, 25f - Eps);
            }
        }
        [Test] public void OneTwoArmVisitFromVoyageFiveWithFourPlayers()
        {
            for (int seed = 0; seed < 50; seed++)
            {
                Assert.AreEqual(1, TwoCount(ArmPlan.Draw(seed, 5, 4, 300f))); Assert.AreEqual(1, TwoCount(ArmPlan.Draw(seed, 6, 6, 300f)));
                Assert.AreEqual(0, TwoCount(ArmPlan.Draw(seed, 5, 3, 300f))); Assert.AreEqual(0, TwoCount(ArmPlan.Draw(seed, 4, 6, 300f))); Assert.AreEqual(0, TwoCount(ArmPlan.Draw(seed, 2, 4, 300f)));
            }
        }
        [Test] public void SameSeedSamePlan() => Assert.IsTrue(Same(ArmPlan.Draw(7, 5, 4, 300f), ArmPlan.Draw(7, 5, 4, 300f)));
        [Test] public void DifferentSeedsDiffer() => Assert.IsFalse(Same(ArmPlan.Draw(7, 5, 4, 300f), ArmPlan.Draw(8, 5, 4, 300f)));
        [Test] public void EveryPlaceAndBothEndsOfTheWindowTurnUp()
        {
            var places = new int[4]; bool early = false, late = false;
            for (int seed = 0; seed < 200; seed++)
            {
                var v = ArmPlan.Draw(seed, 2, 1, 300f)[0];
                places[v.Place]++; if (v.AtSeconds < 100f) early = true; if (v.AtSeconds > 230f) late = true;
            }
            for (int p = 0; p < 4; p++) Assert.GreaterOrEqual(places[p], 25, "place " + p);
            Assert.IsTrue(early); Assert.IsTrue(late);
        }
        [Test] public void NoVoyageNoPlan()
        {
            Assert.AreEqual(0, ArmPlan.Draw(1, 5, 4, 0f).Count); Assert.AreEqual(0, ArmPlan.Draw(1, 5, 4, float.NaN).Count); Assert.AreEqual(0, ArmPlan.Draw(1, 1, 6, 300f).Count);
        }
    }
}
