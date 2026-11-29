using NUnit.Framework;
using UnityEngine;

namespace Shipfaced.Sim.Tests
{
    public class KnockRulesTests
    {
        const float Eps = 1e-4f;
        static void AssertV(Vector3 want, Vector3 got) { Assert.AreEqual(want.x, got.x, Eps, "x of " + got); Assert.AreEqual(want.y, got.y, Eps, "y of " + got); Assert.AreEqual(want.z, got.z, Eps, "z of " + got); }

        [Test] public void TheWhacksSpeeds() { Assert.AreEqual(5.5f, KnockRules.FlatSpeed); Assert.AreEqual(2.5f, KnockRules.UpSpeed); }
        [Test] public void AwayPointsFromThePlace()
        {
            AssertV(new Vector3(5.5f, 2.5f, 0), KnockRules.Away(new Vector3(-1.5f, 0.8f, 0), new Vector3(0, 0.1f, 0)));
            AssertV(new Vector3(0, 2.5f, -5.5f), KnockRules.Away(new Vector3(1.5f, 0.8f, 2), new Vector3(1.5f, 0.1f, 0)));
            AssertV(new Vector3(5.5f, 2.5f, 0), KnockRules.Away(new Vector3(-1.5f, 0.8f, 0), new Vector3(-1.5f, 0.1f, 0)));   // straight under it: toward the centre line
        }
        [Test] public void ClampKeepsItSane()
        {
            AssertV(new Vector3(8, 5, 0), KnockRules.Clamp(new Vector3(500, 500, 0)));
            AssertV(Vector3.zero, KnockRules.Clamp(new Vector3(0, -3, 0)));
            AssertV(new Vector3(3, 2, 4), KnockRules.Clamp(new Vector3(3, 2, 4)));
            AssertV(Vector3.zero, KnockRules.Clamp(new Vector3(float.NaN, 1, 1)));
            AssertV(Vector3.zero, KnockRules.Clamp(new Vector3(float.PositiveInfinity, 0, 0)));
        }
    }
}
