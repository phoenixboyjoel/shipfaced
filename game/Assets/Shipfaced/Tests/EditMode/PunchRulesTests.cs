using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Shipfaced.Sim.Tests
{
    public class PunchRulesTests
    {
        const float Eps = 1e-4f;
        static readonly Vector3 Eye = new Vector3(0, 1.6f, 0), Fwd = new Vector3(0, 0, 1);
        static Vector3 Off(float deg) { float r = deg * Mathf.Deg2Rad; return Eye + new Vector3(Mathf.Sin(r), 0, Mathf.Cos(r)); }

        [Test] public void TheNumbers() { Assert.AreEqual(0.7f, PunchRules.GapSeconds); Assert.AreEqual(1.8f, PunchRules.ReachM); Assert.AreEqual(20f, PunchRules.ConeDeg); Assert.AreEqual(3.5f, PunchRules.HostMaxRangeM); Assert.AreEqual(1f, PunchRules.NibblerDazeSeconds); }
        [Test] public void OnePunchEverySevenTenths()
        {
            Assert.IsTrue(PunchRules.Ready(10f, 9.2f));
            Assert.IsFalse(PunchRules.Ready(10f, 9.4f));
            Assert.IsTrue(PunchRules.Ready(0.1f, float.NegativeInfinity));
        }
        [Test] public void ConeAndReach()
        {
            Assert.IsTrue(PunchRules.InCone(Eye, Fwd, new Vector3(0, 1.6f, 1.7f)));
            Assert.IsFalse(PunchRules.InCone(Eye, Fwd, new Vector3(0, 1.6f, 1.9f)));
            Assert.IsTrue(PunchRules.InCone(Eye, Fwd, Off(19)));
            Assert.IsFalse(PunchRules.InCone(Eye, Fwd, Off(21)));
            Assert.IsFalse(PunchRules.InCone(Eye, Fwd, new Vector3(0, 1.6f, -1)));
            Assert.IsFalse(PunchRules.InCone(Eye, Fwd, Eye));
        }
        [Test] public void ReachIsAlongTheDeckNotFromTheEye()
        {
            var p = new Vector3(0, 0.2f, 1.7f);
            Assert.IsTrue(PunchRules.InCone(Eye, (p - Eye).normalized, p));
            Assert.AreEqual(1.7f, PunchRules.FlatDistance(Eye, p), Eps);
            Assert.IsFalse(PunchRules.InCone(Eye, Fwd, p));   // 39 degrees below the view
        }
        [Test] public void BeyondReachAlongTheDeckIsOut()
        {
            var far = new Vector3(0, 0.2f, 1.9f);
            Assert.IsFalse(PunchRules.InCone(Eye, (far - Eye).normalized, far));
            Assert.IsFalse(PunchRules.InCone(Eye, Fwd, new Vector3(0, 1.6f, 1.9f)));
            var near = new Vector3(0, 0.2f, 1.7f);
            Assert.AreEqual(1, PunchRules.Pick(Eye, (near - Eye).normalized, new List<Vector3> { far, near }));
        }
        [Test] public void PicksTheNearestInTheCone()
        {
            var pts = new List<Vector3> { new Vector3(0, 1.6f, 1.5f), new Vector3(0.1f, 1.6f, 0.9f), new Vector3(1.5f, 1.6f, 0.2f), new Vector3(0, 1.6f, 2.5f) };
            Assert.AreEqual(1, PunchRules.Pick(Eye, Fwd, pts));
            Assert.AreEqual(-1, PunchRules.Pick(Eye, Fwd, new List<Vector3>()));
            Assert.AreEqual(-1, PunchRules.Pick(Eye, Fwd, new List<Vector3> { pts[2], pts[3] }));
        }
        [Test] public void WhatTheHostRefuses()
        {
            Assert.IsTrue(PunchRules.HostAccepts(true, false, false, 0.7f, 3.5f));
            Assert.IsFalse(PunchRules.HostAccepts(false, false, false, 0.7f, 3.5f));
            Assert.IsFalse(PunchRules.HostAccepts(true, true, false, 0.7f, 3.5f));
            Assert.IsFalse(PunchRules.HostAccepts(true, false, true, 0.7f, 3.5f));
            Assert.IsFalse(PunchRules.HostAccepts(true, false, false, 0.7f, 3.51f));
            Assert.IsFalse(PunchRules.HostAccepts(true, false, false, 0.5f, 3.5f));
            Assert.IsTrue(PunchRules.HostAccepts(true, false, false, 0.56f, 3.5f));   // 0.15 s of slack
        }
        [Test] public void ShovePointsAway()
        {
            var s = PunchRules.Shove(Vector3.zero, new Vector3(0, 0.3f, 2), 3, 1);
            Assert.AreEqual(0f, s.x, Eps); Assert.AreEqual(1f, s.y, Eps); Assert.AreEqual(3f, s.z, Eps);
            var c = PunchRules.Shove(new Vector3(1, 0, 1), new Vector3(1, 5, 1), 3, 1);
            Assert.AreEqual(3f, new Vector2(c.x, c.z).magnitude, Eps); Assert.AreEqual(1f, c.y, Eps);
            Assert.IsFalse(float.IsNaN(c.x) || float.IsNaN(c.y) || float.IsNaN(c.z) || float.IsInfinity(c.x) || float.IsInfinity(c.z));
        }
    }
}
