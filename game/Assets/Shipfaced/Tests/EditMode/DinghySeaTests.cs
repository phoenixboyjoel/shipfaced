using NUnit.Framework;
using UnityEngine;

namespace Shipfaced.Sim.Tests
{
    // The open-boat sea rule (Dinghy.InSea, Dinghy.InFootprint) and the ocean frame (SeaPose.ToWorld, SeaPose.ToOcean).
    public class DinghySeaTests
    {
        static SeaPose Calm(float sinkExtra = 0f) =>
            SeaMath.Evaluate(new SeaInputs { Time = 0f, Intensity = 0f, ListSide = 1f, SinkExtra = sinkExtra }, Dinghy.SeaResponse);

        static SeaPose Tilted() =>
            SeaMath.Evaluate(new SeaInputs { Time = 3f, Intensity = 2f, Flood01 = 0.4f, ListSide = 1f }, Dinghy.SeaResponse);

        [Test] public void DryFloorBelowTheOutsideWaterlineIsNotTheSea()
        {
            var pose = Calm();
            var p = new Vector3(0f, 0.1f, 0f);
            Assert.IsTrue(Dinghy.InFootprint(p));
            Assert.Less(p.y, pose.WaterHeightAt(p.x, p.z), "the point must be below the outside waterline for this test");
            Assert.IsFalse(Dinghy.InSea(pose, p, 0f));
        }

        [Test] public void SamePointIsTheSeaOnceTheSurfaceIsOverTheGunwale()
        {
            var pose = Calm(sinkExtra: 1f);
            var p = new Vector3(0f, 0.1f, 0f);
            Assert.Greater(pose.WaterHeightAt(p.x, p.z), Dinghy.Gunwale);
            Assert.IsTrue(Dinghy.InSea(pose, p, 0f));
        }

        [Test] public void OutsideTheFootprintBelowTheSurfaceIsTheSeaAndAboveIsNot()
        {
            var pose = Calm();
            float w = pose.WaterHeightAt(3f, 0f);
            var below = new Vector3(3f, w - 0.2f, 0f);
            var above = new Vector3(3f, w + 0.2f, 0f);
            Assert.IsFalse(Dinghy.InFootprint(below));
            Assert.IsTrue(Dinghy.InSea(pose, below, 0f));
            Assert.IsFalse(Dinghy.InSea(pose, above, 0f));
        }

        [Test] public void ToWorldUndoesToOceanOnATiltedPose()
        {
            var pose = Tilted();
            Assert.Greater(Quaternion.Angle(Quaternion.identity, pose.TiltInv), 1f, "the pose must be tilted for this test");
            var p = new Vector3(2.3f, -0.7f, -4.1f);
            Vector3 back = pose.ToWorld(pose.ToOcean(p));
            Assert.Less((back - p).magnitude, 1e-4f);
        }

        [Test] public void OceanHeightZeroIsTheSeaSurface()
        {
            var pose = Tilted();
            foreach (var local in new[] { new Vector3(2f, 0f, -1.5f), new Vector3(-6f, 0f, 9f), new Vector3(0f, 0f, 0f) })
            {
                Vector3 w = pose.ToWorld(local);
                Assert.AreEqual(pose.WaterHeightAt(w.x, w.z), w.y, 1e-3f, local.ToString());
            }
        }
    }
}
