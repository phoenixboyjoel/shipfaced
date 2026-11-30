using NUnit.Framework;

namespace Shipfaced.Sim.Tests
{
    public class WobbleRulesTests
    {
        const float Eps = 1e-4f;
        static Wobble At(int level) { var w = new Wobble(); for (int i = 0; i < level; i++) w.Swig(); return w; }

        [Test] public void TheNumbers()
        {
            Assert.AreEqual(5, WobbleRules.MaxLevel); Assert.AreEqual(30f, WobbleRules.DecaySeconds); Assert.AreEqual(2, WobbleRules.SwigHeal);
            Assert.AreEqual(4, WobbleRules.SwigsPerBarrel); Assert.AreEqual(3, WobbleRules.Barrels); Assert.AreEqual(12, WobbleRules.SwigsPerBarrel * WobbleRules.Barrels);
        }
        [Test] public void EachSwigRaisesItToFive()
        {
            var w = new Wobble(); Assert.AreEqual(0, w.Level);
            for (int i = 1; i <= 5; i++) Assert.AreEqual(i, w.Swig());
            Assert.AreEqual(5, w.Swig());
        }
        [Test] public void FallsOneEveryThirty()
        {
            var w = At(3);
            Assert.IsFalse(w.Tick(29.9f)); Assert.AreEqual(3, w.Level);
            Assert.IsTrue(w.Tick(0.2f)); Assert.AreEqual(2, w.Level);
            Assert.IsTrue(w.Tick(30f)); Assert.AreEqual(1, w.Level);
            Assert.IsTrue(w.Tick(30f)); Assert.AreEqual(0, w.Level);
            Assert.IsFalse(w.Tick(100f)); Assert.AreEqual(0, w.Level);
        }
        [Test] public void ASwigDoesNotRestartTheCount()
        {
            var w = At(1); w.Tick(20f);
            Assert.AreEqual(2, w.Swig());
            Assert.IsTrue(w.Tick(10.1f)); Assert.AreEqual(1, w.Level);
        }
        [Test] public void ClearIsZero()
        {
            var w = At(4); w.Clear();
            Assert.AreEqual(0, w.Level); Assert.IsFalse(w.Tick(40f));
        }
        [Test] public void AShorterDecayForChecks()
        {
            var w = At(2);
            Assert.IsTrue(w.Tick(3.1f, 3f)); Assert.AreEqual(1, w.Level);
        }
        [Test] public void NothingAtLevelZero()
        {
            foreach (float t in new[] { 0f, 0.3f, 1.7f, 9f })
            {
                Assert.AreEqual(0f, WobbleRules.RollDeg(0, WobbleComfort.Full, t)); Assert.AreEqual(0f, WobbleRules.BobM(0, WobbleComfort.Full, t));
                Assert.AreEqual(0f, WobbleRules.Drift(0, WobbleComfort.Full, t)); Assert.AreEqual(0f, WobbleRules.SwayDeg(0, t));
            }
            Assert.AreEqual(float.PositiveInfinity, WobbleRules.HiccupEvery(0));
        }
        static float Peak(System.Func<float, float> f)
        {
            float peak = 0f;
            for (int i = 0; i <= 400; i++) peak = System.Math.Max(peak, System.Math.Abs(f(i * 0.01f)));
            return peak;
        }
        [Test] public void GrowsWithTheLevelAndStaysSmall()
        {
            for (int l = 1; l <= 5; l++) { int lv = l; Assert.AreEqual((float)l, Peak(t => WobbleRules.RollDeg(lv, WobbleComfort.Full, t)), 0.02f); }
            Assert.AreEqual(0.03f, Peak(t => WobbleRules.BobM(5, WobbleComfort.Full, t)), 0.001f);
            Assert.AreEqual(0.2f, Peak(t => WobbleRules.Drift(5, WobbleComfort.Full, t)), 0.005f);
            Assert.AreEqual(WobbleRules.RollDeg(5, WobbleComfort.Full, 0.5f), WobbleRules.RollDeg(9, WobbleComfort.Full, 0.5f));
            Assert.AreEqual(0f, WobbleRules.RollDeg(-2, WobbleComfort.Full, 0.5f));
        }
        [Test] public void ComfortScales()
        {
            Assert.AreEqual(1f, WobbleRules.Scale(WobbleComfort.Full)); Assert.AreEqual(0.5f, WobbleRules.Scale(WobbleComfort.Reduced)); Assert.AreEqual(0f, WobbleRules.Scale(WobbleComfort.Off));
            const float t = 0.4f;
            Assert.AreEqual(WobbleRules.RollDeg(4, WobbleComfort.Full, t) * 0.5f, WobbleRules.RollDeg(4, WobbleComfort.Reduced, t), Eps);
            Assert.AreEqual(WobbleRules.BobM(4, WobbleComfort.Full, t) * 0.5f, WobbleRules.BobM(4, WobbleComfort.Reduced, t), Eps);
            Assert.AreEqual(WobbleRules.Drift(4, WobbleComfort.Full, t) * 0.5f, WobbleRules.Drift(4, WobbleComfort.Reduced, t), Eps);
            Assert.AreEqual(0f, WobbleRules.RollDeg(4, WobbleComfort.Off, t)); Assert.AreEqual(0f, WobbleRules.BobM(4, WobbleComfort.Off, t)); Assert.AreEqual(0f, WobbleRules.Drift(4, WobbleComfort.Off, t));
            Assert.AreEqual(10f, Peak(x => WobbleRules.SwayDeg(5, x)), 0.05f);
            Assert.AreEqual(4.8f, WobbleRules.HiccupEvery(5), Eps); Assert.AreEqual(24f, WobbleRules.HiccupEvery(1), Eps);
        }
    }
}
