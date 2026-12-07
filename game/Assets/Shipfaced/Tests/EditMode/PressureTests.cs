using System;
using NUnit.Framework;
using UnityEngine;

namespace Shipfaced.Sim.Tests
{
    // The numbers a person plays with (Pressure.On); every other test runs with it off.
    public class PressureTests
    {
        [TearDown] public void Off() => Pressure.On = false;

        [Test] public void OffChangesNothing()
        {
            Assert.AreEqual(1f, Pressure.LeakScale);
            Assert.AreEqual(20f, Pressure.RestAt(20f, 1f));
            Assert.AreEqual(1, NibblerBrain.CountFor(1, 1));
            Assert.AreEqual(0, NibblerBrain.LungeOneIn(1));
        }

        [Test] public void OnLeaksFasterAndBringsMoreNibblersThatRestLess()
        {
            var h = new HullModel(new[] { Vector3.zero });
            h.Hit(0); h.Hit(0);
            Func<HoleSite, bool> dry = _ => false;
            Assert.AreEqual(0.5f, h.InflowLitresPerSecond(dry));
            Pressure.On = true;
            Assert.AreEqual(0.5f * Pressure.LeakTimes, h.InflowLitresPerSecond(dry));
            Assert.AreEqual(2, NibblerBrain.CountFor(1, 1));
            Assert.AreEqual(3, NibblerBrain.CountFor(4, 1));
            Assert.LessOrEqual(NibblerBrain.CountFor(6, 9), NibblerBrain.MaxCount);
            NibblerBrain.RestRange(1, out float min, out float max);
            Assert.AreEqual(Pressure.RestMin, min); Assert.AreEqual(Pressure.RestMax, max);
            NibblerBrain.RestRange(9, out min, out max);
            Assert.AreEqual(Pressure.RestFloorMin, min); Assert.AreEqual(Pressure.RestFloorMax, max);
            Assert.AreEqual(10f, Pressure.RestAt(10f, 0f));
            Assert.AreEqual(10f * Pressure.LateRestFactor, Pressure.RestAt(10f, 1f), 1e-5f);
            Assert.AreEqual(Pressure.LungeOneIn, NibblerBrain.LungeOneIn(1));
            Assert.AreEqual(5, NibblerBrain.LungeOneIn(4));
        }
    }
}
