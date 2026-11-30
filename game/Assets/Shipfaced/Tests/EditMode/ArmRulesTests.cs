using NUnit.Framework;
using UnityEngine;

namespace Shipfaced.Sim.Tests
{
    public class ArmRulesTests
    {
        const float Eps = 1e-4f;
        static void AssertV(Vector3 want, Vector3 got) { Assert.AreEqual(want.x, got.x, Eps, "x of " + got); Assert.AreEqual(want.y, got.y, Eps, "y of " + got); Assert.AreEqual(want.z, got.z, Eps, "z of " + got); }

        [Test] public void PointsByCrewSize()
        {
            Assert.AreEqual(9, ArmRules.PointsFor(1)); Assert.AreEqual(13, ArmRules.PointsFor(2)); Assert.AreEqual(17, ArmRules.PointsFor(3));
            Assert.AreEqual(21, ArmRules.PointsFor(4)); Assert.AreEqual(24, ArmRules.PointsFor(5)); Assert.AreEqual(24, ArmRules.PointsFor(6));
            Assert.AreEqual(9, ArmRules.PointsFor(0)); Assert.AreEqual(9, ArmRules.PointsFor(-3));
        }
        [Test] public void FourPlacesTwoEachSide()
        {
            Assert.AreEqual(4, ArmRules.PlaceCount);
            int port = 0, star = 0; var sites = new bool[4];
            for (int p = 0; p < 4; p++)
            {
                var r = ArmRules.RailPoint(p);
                if (r.x == -1.5f) port++; else if (r.x == 1.5f) star++;
                Assert.AreEqual(0.8f, r.y, Eps); Assert.LessOrEqual(Mathf.Abs(r.z), 2.6f);
                Assert.AreEqual(r.x > 0, ArmRules.Starboard(p));
                sites[ArmRules.SiteOf(p)] = true;
            }
            Assert.AreEqual(2, port); Assert.AreEqual(2, star);
            for (int i = 0; i < 4; i++) Assert.IsTrue(sites[i], "site " + i + " is taken once");
        }
        [Test] public void EachPlaceBelongsToItsNearestSpot()
        {
            for (int p = 0; p < 4; p++)
            {
                var r = ArmRules.RailPoint(p); int best = -1; float bd = float.MaxValue;
                for (int i = 0; i < Dinghy.HoleSites.Length; i++) { float d = PunchRules.FlatDistance(r, Dinghy.HoleSites[i]); if (d < bd) { bd = d; best = i; } }
                Assert.AreEqual(best, ArmRules.SiteOf(p), "place " + p);
            }
        }
        [Test] public void TheArmLiesBesideItsSpotNotOnIt() { for (int p = 0; p < 4; p++) Assert.IsFalse(ArmRules.InSlamStrip(p, Dinghy.HoleSites[ArmRules.SiteOf(p)]), "place " + p); }
        [Test] public void SlamStripIsHalfTheDeckAndPointEightAcross()
        {
            float z0 = ArmRules.RailPoint(1).z;
            Assert.IsTrue(ArmRules.InSlamStrip(1, new Vector3(-0.01f, 0, z0)));
            Assert.IsFalse(ArmRules.InSlamStrip(1, new Vector3(0.01f, 0, z0)));
            Assert.IsTrue(ArmRules.InSlamStrip(1, new Vector3(-1, 0, z0 + 0.39f)));
            Assert.IsFalse(ArmRules.InSlamStrip(1, new Vector3(-1, 0, z0 + 0.41f)));
            Assert.IsFalse(ArmRules.InSlamStrip(1, new Vector3(-1.6f, 0, z0)));
            Assert.IsTrue(ArmRules.InSlamStrip(1, new Vector3(-1, 5, z0)));
            Assert.IsTrue(ArmRules.InSlamScatter(1, new Vector3(-1, 0, z0 + 0.99f)));
            Assert.IsFalse(ArmRules.InSlamScatter(1, new Vector3(-1, 0, z0 + 1.01f)));
        }
        [Test] public void SweepReachesTwoPointTwo()
        {
            var r = ArmRules.RailPoint(1);
            Assert.IsTrue(ArmRules.InSweep(1, r + new Vector3(0.3f, 0, 2.15f)));
            Assert.IsFalse(ArmRules.InSweep(1, r + new Vector3(0.3f, 0, 2.25f)));
            Assert.IsFalse(ArmRules.InSweep(1, r + new Vector3(-0.5f, 0, 1)));   // over the side
            Assert.IsFalse(ArmRules.InSweep(1, new Vector3(1.4f, 0, r.z)));      // the far rail, 2.9 m
        }
        [Test] public void ThrowsUseTheKnockSpeeds()
        {
            var bodies = new[] { new Vector3(0, 0.1f, 0.3f), new Vector3(-0.8f, 0.1f, -2f) };
            for (int p = 0; p < 4; p++) foreach (var b in bodies) AssertV(KnockRules.Away(ArmRules.RailPoint(p), b), ArmRules.SweepThrow(p, b));
            float z0 = ArmRules.RailPoint(1).z;
            AssertV(new Vector3(0, 2.5f, 5.5f), ArmRules.SlamThrow(1, new Vector3(-1, 0.1f, z0 + 0.2f)));
            AssertV(new Vector3(0, 2.5f, -5.5f), ArmRules.SlamThrow(1, new Vector3(-1, 0.1f, z0 - 0.2f)));
            Assert.AreEqual(5.5f, ArmRules.SlamThrow(1, new Vector3(-1, 0.1f, z0)).z, Eps);   // z0 is negative: toward midships
            AssertV(new Vector3(0, 2, 3), ArmRules.SlamScatter(1, new Vector3(-1, 0.1f, z0 + 0.2f)));
        }
        [Test] public void PunchPointsLieAlongTheArm()
        {
            for (int p = 0; p < 4; p++)
            {
                var pts = new Vector3[4];
                for (int i = 0; i < 4; i++)
                {
                    var pt = pts[i] = ArmRules.PunchPoint(p, i);
                    Assert.IsTrue(ArmRules.InSlamStrip(p, pt), "place " + p + " point " + i);
                    Assert.GreaterOrEqual(pt.y, 0.3f); Assert.LessOrEqual(pt.y, 0.9f);
                    var eye = new Vector3(pt.x, 1.6f, pt.z + 1.7f);
                    Assert.IsTrue(PunchRules.InCone(eye, (pt - eye).normalized, pt), "cone at place " + p + " point " + i);
                    if (i > 0) Assert.Less(PunchRules.FlatDistance(ArmRules.RailPoint(p), pts[i - 1]), PunchRules.FlatDistance(ArmRules.RailPoint(p), pt), "from the rail inward");
                }
                for (int i = 0; i < 4; i++) for (int j = i + 1; j < 4; j++) Assert.GreaterOrEqual(Vector3.Distance(pts[i], pts[j]), 0.3f);
            }
        }
        [Test] public void OppositeIsTheOtherSideAndTheOtherEnd()
        {
            for (int p = 0; p < 4; p++)
            {
                int o = ArmRules.Opposite(p);
                Assert.AreNotEqual(ArmRules.Starboard(p), ArmRules.Starboard(o));
                Assert.AreNotEqual(Mathf.Sign(ArmRules.RailPoint(p).z), Mathf.Sign(ArmRules.RailPoint(o).z));
                Assert.AreEqual(p, ArmRules.Opposite(o));
            }
        }
    }
}
