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
            // No unfixed Cracked site here: one would win every pick, and the seed would not reach the picks.
            var sites = Sites((HoleState.Intact, FixKind.None), (HoleState.Small, FixKind.None), (HoleState.Small, FixKind.Tape), (HoleState.Intact, FixKind.None));
            var rng = new System.Random(seed);
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < 20; i++) sb.Append(NibblerBrain.NextRest(rng, fast, 1).ToString("R")).Append('/').Append(NibblerBrain.PickSite(sites, rng)).Append(' ');
            return sb.ToString();
        }
        [Test] public void SameSeedSameRestsAndPicks() { Assert.AreEqual(Run(7, false), Run(7, false)); Assert.AreEqual(Run(7, true), Run(7, true)); }
        [Test] public void NeighbouringSeedsDiffer() { Assert.AreNotEqual(Run(7, false), Run(8, false)); Assert.AreNotEqual(Run(7, true), Run(8, true)); }
        [Test] public void FirstRestStaysInRangeOrIsExactlyFast() { var rng = new System.Random(3);
            for (int i = 0; i < 1000; i++) { float r = NibblerBrain.FirstRest(rng, false); Assert.GreaterOrEqual(r, 4f); Assert.LessOrEqual(r, 8f);
                Assert.AreEqual(NibblerBrain.FastRestSeconds, NibblerBrain.FirstRest(rng, true)); } }
        static void AssertRange(int v, float min, float max) { NibblerBrain.RestRange(v, out float a, out float b); Assert.AreEqual(min, a, "min at voyage " + v); Assert.AreEqual(max, b, "max at voyage " + v); }
        [Test] public void RestRangeByVoyage() { AssertRange(1, 16, 24); AssertRange(2, 14, 22); AssertRange(5, 8, 16); AssertRange(7, 8, 12); AssertRange(9, 8, 12); AssertRange(0, 16, 24); }
        [Test] public void RestsStayInTheVoyagesRangeOrAreExactlyFast() { var rng = new System.Random(3);
            foreach (int v in new[] { 1, 4, 7 }) { NibblerBrain.RestRange(v, out float min, out float max);
                for (int i = 0; i < 1000; i++) { float r = NibblerBrain.NextRest(rng, false, v); Assert.GreaterOrEqual(r, min); Assert.LessOrEqual(r, max); }
                Assert.AreEqual(NibblerBrain.FastRestSeconds, NibblerBrain.NextRest(rng, true, v)); } }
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
        [Test] public void HeadCountStaysWithinTheCaps() { for (int p = 1; p <= 6; p++) for (int v = 1; v <= 12; v++) { int n = NibblerBrain.CountFor(p, v); Assert.GreaterOrEqual(n, 1); Assert.LessOrEqual(n, System.Math.Min(NibblerBrain.MaxCount, p + 1)); } }
        [Test] public void HeadCount() { var want = new (int p, int v, int n)[] { (1, 1, 1), (1, 3, 2), (1, 5, 2), (2, 1, 1), (2, 2, 1), (2, 3, 2), (2, 5, 3), (3, 1, 2), (4, 1, 2), (4, 3, 3), (4, 5, 4), (6, 1, 3), (6, 3, 4), (6, 5, 5) };
            foreach (var w in want) Assert.AreEqual(w.n, NibblerBrain.CountFor(w.p, w.v), "players " + w.p + ", voyage " + w.v); }
        [Test] public void PrefersACrackedSpotNobodyHasFixed() { var s = Sites((HoleState.Intact, FixKind.None), (HoleState.Cracked, FixKind.None), (HoleState.Small, FixKind.None), (HoleState.Intact, FixKind.None));
            for (int seed = 0; seed < 50; seed++) Assert.AreEqual(1, NibblerBrain.PickSite(s, new System.Random(seed))); }
        [Test] public void LeavesOutTheSpotABlockedWalkCouldNotReach() { var s = Sites((HoleState.Cracked, FixKind.None), (HoleState.Intact, FixKind.None), (HoleState.Intact, FixKind.None));
            for (int seed = 0; seed < 50; seed++) Assert.AreNotEqual(0, NibblerBrain.PickSite(s, new System.Random(seed), new HashSet<int>(), 0));
            var one = Sites((HoleState.Cracked, FixKind.None));
            Assert.AreEqual(0, NibblerBrain.PickSite(one, new System.Random(1), new HashSet<int>(), 0)); }
        [Test] public void PrefersACrackedSpotAmongTheUnclaimed() { var s = Sites((HoleState.Cracked, FixKind.None), (HoleState.Cracked, FixKind.None), (HoleState.Intact, FixKind.None));
            var claimed = new HashSet<int> { 0 };
            for (int seed = 0; seed < 50; seed++) Assert.AreEqual(1, NibblerBrain.PickSite(s, new System.Random(seed), claimed));
            claimed.Add(1);
            for (int seed = 0; seed < 50; seed++) Assert.AreEqual(2, NibblerBrain.PickSite(s, new System.Random(seed), claimed)); }
    }
}
