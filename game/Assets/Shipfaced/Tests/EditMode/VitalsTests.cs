using NUnit.Framework;

namespace Shipfaced.Sim.Tests
{
    public class VitalsTests
    {
        const float Eps = 1e-4f;
        static Vitals OutCold() { var v = new Vitals(); v.Hurt(5); return v; }
        static Vitals Woken() { var v = OutCold(); v.Tick(10.1f); return v; }

        [Test] public void TheNumbers()
        {
            Assert.AreEqual(5, VitalsRules.MaxHealth); Assert.AreEqual(1, VitalsRules.BiteDamage); Assert.AreEqual(1, VitalsRules.StruggleBiteDamage);
            Assert.AreEqual(1, VitalsRules.SweepDamage); Assert.AreEqual(2, VitalsRules.SlamDamage); Assert.AreEqual(10f, VitalsRules.OutColdSeconds);
            Assert.AreEqual(3f, VitalsRules.SafeAfterWakeSeconds); Assert.AreEqual(2, VitalsRules.WakeHealth); Assert.AreEqual(1, VitalsRules.WakeInSeaHealth);
            Assert.AreEqual(2f, VitalsRules.ReviveHoldSeconds);
        }
        [Test] public void StartsFullAndAwake()
        {
            var v = new Vitals();
            Assert.AreEqual(5, v.Health); Assert.IsFalse(v.OutCold); Assert.IsTrue(v.Hurtable); Assert.AreEqual(0f, v.OutColdLeft); Assert.AreEqual(0f, v.SafeLeft);
        }
        [Test] public void AHurtTakesItsPoints()
        {
            var v = new Vitals();
            Assert.IsTrue(v.Hurt(1)); Assert.AreEqual(4, v.Health);
            Assert.IsTrue(v.Hurt(2)); Assert.AreEqual(2, v.Health);
            Assert.IsFalse(v.Hurt(0)); Assert.AreEqual(2, v.Health);
            Assert.IsFalse(v.Hurt(-3)); Assert.AreEqual(2, v.Health);
            Assert.IsFalse(v.OutCold);
        }
        [Test] public void AtNoneOutColdForTen()
        {
            var v = new Vitals(); v.Hurt(2); v.Hurt(2); v.Hurt(1);
            Assert.AreEqual(0, v.Health); Assert.IsTrue(v.OutCold); Assert.AreEqual(10f, v.OutColdLeft, Eps); Assert.IsFalse(v.Hurtable);
            var w = new Vitals(); w.Hurt(2); w.Hurt(2); w.Hurt(2);
            Assert.AreEqual(0, w.Health); Assert.IsTrue(w.OutCold);
        }
        [Test] public void NothingHurtsOutCold()
        {
            var v = OutCold();
            Assert.IsFalse(v.Hurt(1)); Assert.AreEqual(0, v.Health); Assert.AreEqual(10f, v.OutColdLeft, Eps);
        }
        [Test] public void WakesAfterTenWithTwo()
        {
            var v = OutCold();
            Assert.IsFalse(v.Tick(9.9f)); Assert.IsTrue(v.OutCold);
            Assert.IsTrue(v.Tick(0.2f));
            Assert.IsFalse(v.OutCold); Assert.AreEqual(2, v.Health); Assert.AreEqual(0f, v.OutColdLeft); Assert.AreEqual(3f, v.SafeLeft, Eps);
        }
        [Test] public void SafeForThreeAfterWaking()
        {
            var v = Woken();
            Assert.IsFalse(v.Hurt(1)); Assert.IsFalse(v.Tick(2.9f)); Assert.IsFalse(v.Hurt(1)); Assert.IsFalse(v.Tick(0.2f));
            Assert.IsTrue(v.Hurtable); Assert.IsTrue(v.Hurt(1)); Assert.AreEqual(1, v.Health);
        }
        [Test] public void BroughtRoundWakesWithTwo()
        {
            var v = OutCold(); v.Tick(3f);
            Assert.IsTrue(v.Revive());
            Assert.IsFalse(v.OutCold); Assert.AreEqual(2, v.Health); Assert.AreEqual(3f, v.SafeLeft, Eps);
            Assert.IsFalse(v.Revive());
            var f = new Vitals(); Assert.IsFalse(f.Revive()); Assert.AreEqual(5, f.Health);
        }
        [Test] public void IntoTheSeaWakesWithOne()
        {
            var v = OutCold();
            Assert.IsTrue(v.IntoSea());
            Assert.IsFalse(v.OutCold); Assert.AreEqual(1, v.Health); Assert.AreEqual(3f, v.SafeLeft, Eps);
            var f = new Vitals(); Assert.IsFalse(f.IntoSea()); Assert.AreEqual(5, f.Health);
        }
        [Test] public void HealGivesUpToFull()
        {
            var a = new Vitals(); a.Hurt(2); Assert.AreEqual(2, a.Heal(2)); Assert.AreEqual(5, a.Health);
            var b = new Vitals(); b.Hurt(1); Assert.AreEqual(1, b.Heal(2)); Assert.AreEqual(5, b.Health);
            var c = new Vitals(); Assert.AreEqual(0, c.Heal(2)); Assert.AreEqual(0, c.Heal(0));
            var d = OutCold(); Assert.AreEqual(0, d.Heal(2)); Assert.AreEqual(0, d.Health);
        }
        [Test] public void ResetIsFullAndAwake()
        {
            var v = OutCold(); v.Reset();
            Assert.AreEqual(5, v.Health); Assert.IsFalse(v.OutCold); Assert.IsTrue(v.Hurtable);
        }
        [Test] public void AShorterOutColdForChecks()
        {
            var v = new Vitals(); v.Hurt(5, 3f);
            Assert.AreEqual(3f, v.OutColdLeft, Eps); Assert.IsTrue(v.Tick(3.1f));
        }
    }
}
