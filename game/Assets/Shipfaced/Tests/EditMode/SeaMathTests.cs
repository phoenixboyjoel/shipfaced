using NUnit.Framework;
using UnityEngine;

namespace Shipfaced.Sim.Tests
{
    public class SeaMathTests
    {
        static SeaInputs In(float t, float k = 0, float flood = 0) => new SeaInputs { Time = t, Intensity = k, Flood01 = flood, ListSide = 1 };
        [Test] public void CalmAtTimeZero() { var p = SeaMath.Evaluate(In(0));
            Assert.AreEqual(0.578f, p.Roll, 0.002f); Assert.AreEqual(0.506f, p.Pitch, 0.002f); Assert.AreEqual(0.039f, p.Heave, 0.001f); }
        [Test] public void Deterministic() => Assert.AreEqual(SeaMath.Evaluate(In(12.3f, 2)).Roll, SeaMath.Evaluate(In(12.3f, 2)).Roll);
        [Test] public void IntensityInterpolatesAmplitude() { // roll amplitude table 1.5, 5, 10, 16
            float a = SeaMath.Evaluate(In(1, 1)).Roll, b = SeaMath.Evaluate(In(1, 2)).Roll, mid = SeaMath.Evaluate(In(1, 1.5f)).Roll;
            Assert.AreEqual((a + b) / 2f, mid, 0.001f); }
        // Corrected in Task 6: was +8. Positive roll (Euler z) lifts the +x side, so with ListSide +1 the list must be
        // -8 degrees for the boat to lean toward +x. FloodListsTowardListSide pins the direction the eye sees.
        [Test] public void FullFloodAddsEightDegreesListAndTwoTrim() { var d = SeaMath.Evaluate(In(3, 1, 1)); var n = SeaMath.Evaluate(In(3, 1, 0));
            Assert.AreEqual(-8f, d.Roll - n.Roll, 0.001f); Assert.AreEqual(2f, d.Pitch - n.Pitch, 0.001f); }
        // Flooding with ListSide s raises the sea, relative to the boat, on the side x = s (the side the boat lists to).
        [Test] public void FloodListsTowardListSide() {
            foreach (float side in new[] { 1f, -1f }) {
                var dry = SeaMath.Evaluate(In(3, 1, 0)); var wetIn = In(3, 1, 1); wetIn.ListSide = side; var wet = SeaMath.Evaluate(wetIn);
                float lean = (wet.WaterHeightAt(side, 0) - wet.WaterHeightAt(-side, 0)) - (dry.WaterHeightAt(side, 0) - dry.WaterHeightAt(-side, 0));
                Assert.Greater(lean, 0.2f); } }
        [Test] public void WaterRisesWithFloodAndSinkExtra() { var i = In(0, 0, 0.5f); i.SinkExtra = 1f; var p = SeaMath.Evaluate(i);
            Assert.AreEqual(0.25f + 0.15f + 1f - p.Heave, p.WaterY, 0.0001f); Assert.AreEqual(p.WaterY, p.WaterHeightAt(0, 0), 0.0001f); }
        [Test] public void SloshIsHorizontalAndScalesWithTilt() { var p = SeaMath.Evaluate(In(3, 3)); var s = p.Slosh(2f);
            Assert.AreEqual(0f, s.y); float tilt = Vector3.Angle(Vector3.up, p.OceanUp) * Mathf.Deg2Rad;
            Assert.AreEqual(9.81f * 2f * Mathf.Sin(tilt), s.magnitude, 0.01f); }
        [Test] public void WaterIsHigherOnTheLowSide() { var p = SeaMath.Evaluate(In(3, 3));
            Assert.Less((p.WaterHeightAt(1, 0) - p.WaterY) * (p.WaterHeightAt(-1, 0) - p.WaterY), 0f); }

        [Test] public void SloshPushesTowardTheLowSide() { var p = SeaMath.Evaluate(In(0, 0, 1f));
            var s = p.Slosh(1f);
            Assert.Greater(Vector3.Dot(s, p.TiltInv * Vector3.down), 0f);
            Vector3 dir = s.normalized;
            Assert.Greater(p.WaterHeightAt(dir.x, dir.z), p.WaterY);
            Assert.Less(p.WaterHeightAt(-dir.x, -dir.z), p.WaterY); }
        [Test] public void WaterPlaneContainsItsNormalPoints() { var p = SeaMath.Evaluate(In(0, 0, 1f));
            foreach (var (x, z) in new[] { (2f, -3f), (-1.5f, 4f) })
                Assert.AreEqual(0f, Vector3.Dot(p.OceanUp, new Vector3(x, p.WaterHeightAt(x, z) - p.WaterY, z)), 1e-4f); }
        [Test] public void TopOfTheAmplitudeTables() { var p = SeaMath.Evaluate(In(0, 3));
            Assert.AreEqual(16f * 0.4f * Mathf.Sin(1.3f), p.Roll, 0.002f);
            Assert.AreEqual(8f * (0.6f * Mathf.Sin(0.5f) + 0.4f * Mathf.Sin(2.1f)), p.Pitch, 0.002f);
            Assert.AreEqual(0.8f * Mathf.Sin(0.9f), p.Heave, 0.002f); }
    }
}
