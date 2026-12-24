using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Shipfaced.Sim.Tests
{
    public class RampTests
    {
        static readonly Beat[] InOrder = { Beat.Calm, Beat.Busy, Beat.Bad, Beat.Sprint };

        [Test] public void TheFirstVoyageIsThreeMinutesAndLaterOnesLonger()
        {
            Assert.AreEqual(180f, Ramp.SecondsFor(1));
            for (int v = 1; v < 12; v++) Assert.GreaterOrEqual(Ramp.SecondsFor(v + 1), Ramp.SecondsFor(v));
            Assert.Greater(Ramp.SecondsFor(2), Ramp.SecondsFor(1));
            Assert.AreEqual(VoyageClock.Seconds, Ramp.SecondsFor(50));
            Assert.AreEqual(180f, Ramp.SecondsFor(0));
        }

        [Test] public void EveryVoyageGoesThroughItsPartsInOrder()
        {
            for (int v = 1; v <= 9; v++)
            {
                Beat last = Beat.Calm;
                for (int i = 0; i <= 1000; i++)
                {
                    Beat now = Ramp.At(v, i / 1000f);
                    Assert.GreaterOrEqual(now, last);
                    last = now;
                }
                Assert.AreEqual(Beat.Sprint, last);
                foreach (Beat b in InOrder) if (b != Beat.Calm) Assert.AreEqual(b, Ramp.At(v, Ramp.StartOf(b, v)));
            }
            Assert.AreEqual(Beat.Calm, Ramp.At(1, 0f));
            Assert.AreEqual(Beat.Busy, Ramp.At(6, 0f));
            Assert.AreEqual(Beat.Calm, Ramp.At(1, float.NaN));
        }

        [Test] public void TheCalmShrinksAndTheSprintGrows()
        {
            for (int v = 1; v < 6; v++)
            {
                Assert.Less(Ramp.StartOf(Beat.Busy, v + 1) * Ramp.SecondsFor(v + 1), Ramp.StartOf(Beat.Busy, v) * Ramp.SecondsFor(v));
                Assert.Greater((1f - Ramp.StartOf(Beat.Sprint, v + 1)) * Ramp.SecondsFor(v + 1), (1f - Ramp.StartOf(Beat.Sprint, v)) * Ramp.SecondsFor(v));
            }
        }

        [Test] public void EverythingBuildsAndNothingJumps()
        {
            for (int v = 1; v <= 7; v++)
            {
                float sea = Ramp.Sea(v, 0f), storm = Ramp.Storm(v, 0f), leak = Ramp.LeakTimes(v, 0f, 4);
                for (int i = 1; i <= 3000; i++)
                {
                    float p = i / 3000f, s = Ramp.Sea(v, p), w = Ramp.Storm(v, p), l = Ramp.LeakTimes(v, p, 4);
                    Assert.GreaterOrEqual(s, sea); Assert.LessOrEqual(s - sea, 0.03f);
                    Assert.GreaterOrEqual(w, storm); Assert.LessOrEqual(w - storm, 0.03f);
                    Assert.GreaterOrEqual(l, leak);
                    sea = s; storm = w; leak = l;
                }
                Assert.LessOrEqual(sea, 3f);
                Assert.AreEqual(1f, storm, 1e-4f);
            }
        }

        [Test] public void ASmallCrewLeaksSlower()
        {
            for (int n = 1; n < 6; n++) Assert.Less(Ramp.LeakTimes(1, 0.5f, n), Ramp.LeakTimes(1, 0.5f, n + 1));
            Assert.AreEqual(Ramp.LeakTimes(1, 0.5f, 6), Ramp.LeakTimes(1, 0.5f, 9));
            Assert.AreEqual(Ramp.LeakTimes(1, 0.5f, 1), Ramp.LeakTimes(1, 0.5f, 0));
        }

        [Test] public void OneNibblerInTheCalmAndAllOfThemWhenItIsBad()
        {
            Assert.AreEqual(1, Ramp.Awake(Beat.Calm, 3)); Assert.AreEqual(2, Ramp.Awake(Beat.Busy, 3)); Assert.AreEqual(3, Ramp.Awake(Beat.Busy, 4)); Assert.AreEqual(2, Ramp.Awake(Beat.Busy, 2));
            Assert.AreEqual(3, Ramp.Awake(Beat.Bad, 3)); Assert.AreEqual(3, Ramp.Awake(Beat.Sprint, 3));
            Assert.AreEqual(0, Ramp.Awake(Beat.Calm, 0));
        }

        [Test] public void TheyRestLessAsItBuilds()
        {
            var rng = new Random(3);
            foreach (Beat b in InOrder)
            {
                float most = 0f, least = float.MaxValue, longestShort = 0f;
                for (int i = 0; i < 500; i++)
                {
                    float r = Ramp.NextRest(rng, b, false);
                    most = Math.Max(most, r); least = Math.Min(least, r);
                    longestShort = Math.Max(longestShort, Ramp.NextRest(rng, b, true));
                }
                Assert.Greater(least, 3f);
                Assert.Less(longestShort, most);
                if (b == Beat.Sprint) Assert.Less(most, 8f);
                if (b == Beat.Calm) Assert.Greater(least, 11.9f);
            }
        }

        [Test] public void MercyRunsOutAsTheRunGoesOn()
        {
            foreach (Beat b in InOrder)
            {
                Assert.Less(Ramp.MercyAt(1, b), HullModel.LineAt);
                for (int v = 1; v < 5; v++) Assert.Less(Ramp.MercyAt(v, b), Ramp.MercyAt(v + 1, b));
                Assert.IsTrue(float.IsPositiveInfinity(Ramp.MercyAt(7, b)));
            }
        }

        [Test] public void TheSeaOpensAHoleInTheCalmAndKeepsThemComing()
        {
            for (int seed = 1; seed <= 200; seed++)
                for (int v = 1; v <= 8; v++)
                {
                    var plan = Ramp.Bursts(seed, v, 4);
                    float s = Ramp.SecondsFor(v), before = 0f;
                    Assert.Less(plan[0].AtSeconds, 45f);
                    Assert.Greater(plan[0].AtSeconds, 7.9f);
                    if (v == 1) Assert.AreEqual(Beat.Calm, Ramp.At(1, plan[0].AtSeconds / s));
                    int[] holes = new int[4];
                    foreach (var b in plan)
                    {
                        Assert.Greater(b.AtSeconds, before);
                        Assert.Less(b.AtSeconds, s - Ramp.BurstQuietEndSeconds);
                        holes[(int)Ramp.At(v, b.AtSeconds / s)] += b.Holes;
                        before = b.AtSeconds + Ramp.BurstTellSeconds;   // one at a time: the last has landed before the next draws up
                    }
                    Assert.GreaterOrEqual(holes[(int)Beat.Bad], 4, "voyage " + v + " seed " + seed);
                    Assert.GreaterOrEqual(holes[(int)Beat.Sprint], 4, "voyage " + v + " seed " + seed);
                }
        }

        [Test] public void ASmallCrewGetsFewerSeas()
        {
            int Holes(int players) { int n = 0; for (int seed = 1; seed <= 50; seed++) foreach (var b in Ramp.Bursts(seed, 1, players)) n += b.Holes; return n; }
            Assert.Less(Holes(1), Holes(2));
            Assert.Less(Holes(2), Holes(4));
            Assert.Less(Holes(4), Holes(6));
        }

        [Test] public void ASeaTakesASoundSpotThenAMendedOneAndNeverAnOpenOne()
        {
            var hull = new HullModel(Boats.Sloop.HoleSites);
            var rng = new Random(1);
            var none = new List<int>();
            for (int s = 0; s < 6; s++) if (s != 3) { hull.Hit(s); hull.Hit(s); }
            for (int i = 0; i < 20; i++) Assert.AreEqual(3, Ramp.BurstSite(hull.Sites, rng, none));
            Assert.AreEqual(-1, Ramp.BurstSite(hull.Sites, rng, new List<int> { 3 }));
            Assert.IsTrue(hull.ApplyFix(1, FixKind.Tape));
            Assert.AreEqual(1, Ramp.BurstSite(hull.Sites, rng, new List<int> { 3 }));
        }

        [Test] public void ALosingCrewIsLetOffBeforeTheLine()
        {
            foreach (Beat b in InOrder)
            {
                Assert.Less(Ramp.BurstMercyAt(1, b), HullModel.LineAt);
                Assert.Less(Ramp.BurstMercyAt(1, b), Ramp.MercyAt(1, b));
                Assert.IsTrue(float.IsPositiveInfinity(Ramp.BurstMercyAt(7, b)));
            }
        }

        [Test] public void TheArmComesOnEveryVoyageAndHasTimeToFinish()
        {
            for (int seed = 1; seed <= 200; seed++)
                for (int v = 1; v <= 8; v++)
                {
                    var plan = Ramp.ArmVisits(seed, v, 4);
                    Assert.AreEqual(v == 1 ? 1 : v <= 3 ? 2 : 3, plan.Count);
                    float before = 0f;
                    foreach (var a in plan)
                    {
                        Assert.Greater(a.AtSeconds, 8f);
                        if (before > 0f) Assert.Greater(a.AtSeconds - before, ArmTimeline.LetGoAt + ArmTimeline.LeaveSeconds);
                        Assert.Less(a.AtSeconds + ArmTimeline.LetGoAt, Ramp.SecondsFor(v));
                        Assert.That(a.Place, Is.InRange(0, ArmRules.PlaceCount - 1));
                        before = a.AtSeconds;
                    }
                    Assert.AreEqual(v >= ArmPlan.TwoArmsFromVoyage, plan[plan.Count - 1].Two);
                }
            Assert.IsFalse(Ramp.ArmVisits(1, 6, 2)[2].Two);
        }
    }
}
