using System.Collections.Generic;
using NUnit.Framework;

namespace Shipfaced.Sim.Tests
{
    public class ScuttlerBrainTests
    {
        static List<HoleSite> Sites(params (HoleState s, FixKind f)[] v) { var l = new List<HoleSite>(); for (int i = 0; i < v.Length; i++) l.Add(new HoleSite { Id = i, State = v[i].s, Fix = v[i].f }); return l; }
        [Test] public void PrefersUnfixedSitesThatCanStillGetWorse() { var s = Sites((HoleState.Large, FixKind.None), (HoleState.Small, FixKind.Plank), (HoleState.Intact, FixKind.None));
            for (int seed = 0; seed < 50; seed++) Assert.AreEqual(2, ScuttlerBrain.PickSite(s, new System.Random(seed))); }
        [Test] public void AttacksFixesWhenNothingElseIsLeft() { var s = Sites((HoleState.Large, FixKind.None), (HoleState.Small, FixKind.Plank));
            for (int seed = 0; seed < 50; seed++) Assert.AreEqual(1, ScuttlerBrain.PickSite(s, new System.Random(seed))); }
        [Test] public void NeverStallsWhenEverythingIsWrecked() { var s = Sites((HoleState.Large, FixKind.None), (HoleState.Large, FixKind.None)); Assert.GreaterOrEqual(ScuttlerBrain.PickSite(s, new System.Random(1)), 0); }
        [Test] public void EmptyHullGivesMinusOne() => Assert.AreEqual(-1, ScuttlerBrain.PickSite(new List<HoleSite>(), new System.Random(1)));
        [Test] public void HeadCountStaysWithinTheCap() { for (int p = 1; p <= 6; p++) { int n = ScuttlerBrain.CountFor(p); Assert.GreaterOrEqual(n, 1); Assert.LessOrEqual(n, ScuttlerBrain.MaxCount); } }
        [Test] public void HeadCount() { Assert.AreEqual(1, ScuttlerBrain.CountFor(2)); Assert.AreEqual(2, ScuttlerBrain.CountFor(3)); Assert.AreEqual(2, ScuttlerBrain.CountFor(6)); }
    }
}
