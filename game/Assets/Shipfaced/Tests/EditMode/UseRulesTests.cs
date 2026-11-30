using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Shipfaced.Sim.Tests
{
    public class UseRulesTests
    {
        static readonly Vector3 Body = Vector3.zero, Eye = new Vector3(0, 1.6f, 0);
        static Vector3 Off(float deg, float dist = 2f) { float r = deg * Mathf.Deg2Rad; return Eye + new Vector3(Mathf.Sin(r), 0, Mathf.Cos(r)) * dist; }

        [Test] public void TheNumbers() { Assert.AreEqual(2f, UseRules.BarrelReachM); Assert.AreEqual(2f, UseRules.SailorReachM); Assert.AreEqual(30f, UseRules.ConeDeg); Assert.AreEqual(3f, UseRules.HostReachM); }
        [Test] public void InViewNeedsReachAndCone()
        {
            var near = new Vector3(0, 0.3f, 1.9f); var far = new Vector3(0, 0.3f, 2.1f);
            Assert.IsTrue(UseRules.InView(Body, Eye, (near - Eye).normalized, near, 2f, 30f));
            Assert.IsFalse(UseRules.InView(Body, Eye, (far - Eye).normalized, far, 2f, 30f));   // 2.12 m from the feet
            var p = new Vector3(0, 0.3f, 1.5f);   // 1.53 m from the feet
            var toP = (p - Eye).normalized;       // turn about the x axis, which is square to it, so the turn is the angle exactly
            Assert.IsTrue(UseRules.InView(Body, Eye, Quaternion.AngleAxis(29f, Vector3.right) * toP, p, 2f, 30f));
            Assert.IsFalse(UseRules.InView(Body, Eye, Quaternion.AngleAxis(31f, Vector3.right) * toP, p, 2f, 30f));
            Assert.IsFalse(UseRules.InView(Body, Eye, new Vector3(0, 0, 1), Eye, 2f, 30f));
        }
        [Test] public void NearestTheMiddleWins()
        {
            var look = new Vector3(0, 0, 1);
            Assert.AreEqual(1, UseRules.NearestTheMiddle(Eye, look, new List<Vector3> { Off(5), Off(2), Off(12) }));
            Assert.AreEqual(-1, UseRules.NearestTheMiddle(Eye, look, new List<Vector3>()));
            Assert.AreEqual(0, UseRules.NearestTheMiddle(Eye, look, new List<Vector3> { Off(4), Off(4) }));
        }
        [Test] public void DistanceDoesNotDecide()
        {
            Assert.AreEqual(0, UseRules.NearestTheMiddle(Eye, new Vector3(0, 0, 1), new List<Vector3> { Off(2, 6f), Off(10, 1f) }));
        }
    }
}
