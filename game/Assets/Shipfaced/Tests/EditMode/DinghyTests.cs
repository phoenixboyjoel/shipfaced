using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Shipfaced.Sim.Tests
{
    // The dinghy rides the swell: with its sea response the dry boat never ships water and its floor stays under,
    // up to intensity 2, while a rough sea still slides things about.
    public class DinghyTests
    {
        static IEnumerable<SeaPose> Sweep(float intensity)
        {
            for (int n = 0; n <= 12000; n++) // 0 to 600 s in 0.05 s steps
                yield return SeaMath.Evaluate(new SeaInputs { Time = n * 0.05f, Intensity = intensity, ListSide = 1 }, Dinghy.SeaResponse);
        }

        static readonly Vector2[] RimPoints =
        {
            new(-Dinghy.HalfBeam, -Dinghy.HalfLength), new(-Dinghy.HalfBeam, Dinghy.HalfLength),
            new(Dinghy.HalfBeam, -Dinghy.HalfLength), new(Dinghy.HalfBeam, Dinghy.HalfLength),
            new(-Dinghy.HalfBeam, 0f), new(Dinghy.HalfBeam, 0f), new(0f, -Dinghy.HalfLength), new(0f, Dinghy.HalfLength),
        };

        [Test] public void DryDinghyNeverShipsWaterUpToIntensityTwo()
        {
            foreach (float k in new[] { 1f, 2f })
            {
                float highest = float.NegativeInfinity;
                foreach (var p in Sweep(k))
                    foreach (var c in RimPoints) highest = Mathf.Max(highest, p.WaterHeightAt(c.x, c.y));
                Assert.Less(highest, Dinghy.Gunwale - 0.1f, "intensity " + k);
            }
        }

        [Test] public void DryDinghyFloorCentreStaysUnderWater()
        {
            foreach (float k in new[] { 1f, 2f })
            {
                float lowest = float.PositiveInfinity;
                foreach (var p in Sweep(k)) lowest = Mathf.Min(lowest, p.WaterHeightAt(0f, 0f));
                Assert.Greater(lowest, 0.02f, "intensity " + k);
            }
        }

        [Test] public void RoughSeaStillSlidesThings()
        {
            float peak = 0f;
            foreach (var p in Sweep(2f)) peak = Mathf.Max(peak, p.Slosh(2f).magnitude);
            Assert.Greater(peak, 1.6f);
        }

        [Test] public void ResponseScalesWavesButNotFloodList()
        {
            var half = new SeaResponse { Roll = 0.5f, Pitch = 0.5f, Heave = 0.5f };
            var dry = new SeaInputs { Time = 3f, Intensity = 2f, ListSide = 1 };
            var wet = dry; wet.Flood01 = 1f;
            Assert.AreEqual(0.5f * SeaMath.Evaluate(dry).Roll, SeaMath.Evaluate(dry, half).Roll, 1e-4f);
            Assert.AreEqual(0.5f * SeaMath.Evaluate(dry).Pitch, SeaMath.Evaluate(dry, half).Pitch, 1e-4f);
            Assert.AreEqual(0.5f * SeaMath.Evaluate(dry).Heave, SeaMath.Evaluate(dry, half).Heave, 1e-4f);
            Assert.AreEqual(-8f, SeaMath.Evaluate(wet, half).Roll - SeaMath.Evaluate(dry, half).Roll, 1e-4f);
            Assert.AreEqual(2f, SeaMath.Evaluate(wet, half).Pitch - SeaMath.Evaluate(dry, half).Pitch, 1e-4f);
        }
    }
}
