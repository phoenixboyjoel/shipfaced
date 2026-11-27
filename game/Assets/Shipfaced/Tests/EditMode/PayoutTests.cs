using NUnit.Framework;
using UnityEngine;

namespace Shipfaced.Sim.Tests
{
    public class PayoutTests
    {
        static void Small(HullModel h, int s) { h.Hit(s); h.Hit(s); }

        [Test] public void SpecTableExample() { var h = new HullModel(new Vector3[5]);
            for (int s = 0; s < 4; s++) for (int i = 0; i < (s == 0 ? 3 : 2); i++) h.Hit(s);        // site 0 large, 1 to 3 small
            h.ApplyFix(1, FixKind.Tape); h.ApplyFix(2, FixKind.Tape); h.ApplyFix(3, FixKind.Plank);
            h.Tick(18.4f, _ => true);                                                                // 5 L/s -> 92 L -> 23%
            var r = Payout.Assess(h); Assert.AreEqual(15 + 3 + 3 + 1 + 4, 100 - r.ConditionPct); Assert.AreEqual(370, Payout.Pay(500, r, false)); }
        [Test] public void PristineHullPaysInFull() => Assert.AreEqual(500, Payout.Pay(500, Payout.Assess(new HullModel(new Vector3[4])), false));
        [Test] public void ConditionNeverGoesBelowZero() { var h = new HullModel(new Vector3[9]); for (int s = 0; s < 9; s++) for (int i = 0; i < 3; i++) h.Hit(s); Assert.AreEqual(0, Payout.Assess(h).ConditionPct); }
        [Test] public void SunkPaysNothing() => Assert.AreEqual(0, Payout.Pay(500, Payout.Assess(new HullModel(new Vector3[4])), true));

        [Test] public void CratesAddAFlatBonus() { var r = new ConditionReport { ConditionPct = 86 }; Assert.AreEqual(550, Payout.Pay(500, r, false, 3, 40)); }
        [Test] public void SunkPaysNothingWhateverTheCrates() { var r = new ConditionReport { ConditionPct = 86 }; Assert.AreEqual(0, Payout.Pay(500, r, true, 5, 40)); }
        [Test] public void NoCratesIsTodaysPay() { foreach (int pct in new[] { 0, 37, 86, 100 }) { var r = new ConditionReport { ConditionPct = pct }; Assert.AreEqual(Payout.Pay(500, r, false), Payout.Pay(500, r, false, 0, 40)); } }

        [Test] public void CrackedAndIntactSitesCostNothing() { var h = new HullModel(new Vector3[3]); h.Hit(0);
            var r = Payout.Assess(h);
            Assert.AreEqual(0, r.OpenSmall + r.OpenLarge + r.Jammed + r.Taped + r.Pasted + r.Bunged + r.Planked + r.FloodPoints);
            Assert.AreEqual(100, r.ConditionPct); }

        [Test] public void EachFixKindCostsItsOwnPoints() { var h = new HullModel(new Vector3[5]);
            for (int s = 0; s < 5; s++) Small(h, s);
            h.ApplyFix(0, FixKind.Jam); h.ApplyFix(1, FixKind.Tape); h.ApplyFix(2, FixKind.Paste); h.ApplyFix(3, FixKind.Bung); h.ApplyFix(4, FixKind.Plank);
            var r = Payout.Assess(h);
            Assert.AreEqual(1, r.Jammed); Assert.AreEqual(1, r.Taped); Assert.AreEqual(1, r.Pasted); Assert.AreEqual(1, r.Bunged); Assert.AreEqual(1, r.Planked);
            Assert.AreEqual(0, r.OpenSmall); Assert.AreEqual(0, r.OpenLarge);
            Assert.AreEqual(5 + 3 + 3 + 2 + 1, 100 - r.ConditionPct); }
    }
}
