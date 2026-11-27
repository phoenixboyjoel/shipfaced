using System.Collections.Generic;
using NUnit.Framework;

namespace Shipfaced.Sim.Tests
{
    public class NibblerBrainTests
    {
        static List<HoleSite> Sites(params (HoleState s, FixKind f)[] v) { var l = new List<HoleSite>(); for (int i = 0; i < v.Length; i++) l.Add(new HoleSite { Id = i, State = v[i].s, Fix = v[i].f }); return l; }
        [Test] public void PrefersUnfixedSitesThatCanStillGetWorse() { var s = Sites((HoleState.Large, FixKind.None), (HoleState.Small, FixKind.Plank), (HoleState.Intact, FixKind.None));
            for (int seed = 0; seed < 50; seed++) Assert.AreEqual(2, NibblerBrain.PickSite(s, new System.Random(seed))); }
        [Test] public void AttacksFixesWhenNothingElseIsLeft() { var s = Sites((HoleState.Large, FixKind.None), (HoleState.Small, FixKind.Plank));
            for (int seed = 0; seed < 50; seed++) Assert.AreEqual(1, NibblerBrain.PickSite(s, new System.Random(seed))); }
        [Test] public void NeverStallsWhenEverythingIsWrecked() { var s = Sites((HoleState.Large, FixKind.None), (HoleState.Large, FixKind.None)); Assert.GreaterOrEqual(NibblerBrain.PickSite(s, new System.Random(1)), 0); }
        [Test] public void EmptyHullGivesMinusOne() => Assert.AreEqual(-1, NibblerBrain.PickSite(new List<HoleSite>(), new System.Random(1)));
        static string Run(int seed, bool fast)
        {
            var sites = Sites((HoleState.Intact, FixKind.None), (HoleState.Cracked, FixKind.None), (HoleState.Small, FixKind.Tape), (HoleState.Intact, FixKind.None));
            var rng = new System.Random(seed);
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < 20; i++) sb.Append(NibblerBrain.NextRest(rng, fast).ToString("R")).Append('/').Append(NibblerBrain.PickSite(sites, rng)).Append(' ');
            return sb.ToString();
        }
        [Test] public void SameSeedSameRestsAndPicks() { Assert.AreEqual(Run(7, false), Run(7, false)); Assert.AreEqual(Run(7, true), Run(7, true)); }
        [Test] public void NeighbouringSeedsDiffer() { Assert.AreNotEqual(Run(7, false), Run(8, false)); Assert.AreNotEqual(Run(7, true), Run(8, true)); }
        [Test] public void RestsStayInRangeOrAreExactlyFast() { var rng = new System.Random(3);
            for (int i = 0; i < 1000; i++) { float r = NibblerBrain.NextRest(rng, false); Assert.GreaterOrEqual(r, NibblerBrain.RestMin); Assert.LessOrEqual(r, NibblerBrain.RestMax);
                Assert.AreEqual(NibblerBrain.FastRestSeconds, NibblerBrain.NextRest(rng, true)); } }
        [Test] public void AvoidsASiteAnotherHasClaimed() { var s = Sites((HoleState.Intact, FixKind.None), (HoleState.Intact, FixKind.None), (HoleState.Cracked, FixKind.None));
            var claimed = new HashSet<int> { 0, 2 };
            for (int seed = 0; seed < 50; seed++) Assert.AreEqual(1, NibblerBrain.PickSite(s, new System.Random(seed), claimed)); }
        [Test] public void PrefersAnUnclaimedLowerGroupToSharing() { var s = Sites((HoleState.Intact, FixKind.None), (HoleState.Small, FixKind.Plank), (HoleState.Large, FixKind.None));
            var claimed = new HashSet<int> { 0 };
            for (int seed = 0; seed < 50; seed++) Assert.AreEqual(1, NibblerBrain.PickSite(s, new System.Random(seed), claimed));
            claimed.Add(1);
            for (int seed = 0; seed < 50; seed++) Assert.AreEqual(2, NibblerBrain.PickSite(s, new System.Random(seed), claimed)); }
        [Test] public void SharesOnlyWhenEverySiteIsClaimed() { var s = Sites((HoleState.Intact, FixKind.None), (HoleState.Intact, FixKind.None));
            var claimed = new HashSet<int> { 0, 1 };
            for (int seed = 0; seed < 50; seed++) Assert.Contains(NibblerBrain.PickSite(s, new System.Random(seed), claimed), new[] { 0, 1 }); }
        [Test] public void NoClaimsPicksAsBefore() { var s = Sites((HoleState.Intact, FixKind.None), (HoleState.Cracked, FixKind.None), (HoleState.Intact, FixKind.None));
            for (int seed = 0; seed < 50; seed++) Assert.AreEqual(NibblerBrain.PickSite(s, new System.Random(seed)), NibblerBrain.PickSite(s, new System.Random(seed), new HashSet<int>())); }
        [Test] public void HeadCountStaysWithinTheCap() { for (int p = 1; p <= 6; p++) { int n = NibblerBrain.CountFor(p); Assert.GreaterOrEqual(n, 1); Assert.LessOrEqual(n, NibblerBrain.MaxCount); } }
        [Test] public void HeadCount() { Assert.AreEqual(1, NibblerBrain.CountFor(2)); Assert.AreEqual(2, NibblerBrain.CountFor(3)); Assert.AreEqual(2, NibblerBrain.CountFor(6)); }
    }
}
