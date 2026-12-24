using System;
using NUnit.Framework;
using UnityEngine;

namespace Shipfaced.Sim.Tests
{
    // The numbers a person plays with (Pressure.On); every other test runs with it off. How they build is RampTests.
    public class PressureTests
    {
        [TearDown] public void Off() { Pressure.On = false; Pressure.LeakNow = 1f; }

        [Test] public void OffChangesNothing()
        {
            Pressure.LeakNow = 3f;
            Assert.AreEqual(1f, Pressure.LeakScale);
            Assert.AreEqual(1, NibblerBrain.CountFor(1, 1));
            Assert.AreEqual(0, NibblerBrain.LungeOneIn(1));
        }

        [Test] public void OnLeaksAsToldAndBringsMoreNibblers()
        {
            var h = new HullModel(new[] { Vector3.zero });
            h.Hit(0); h.Hit(0);
            Func<HoleSite, bool> dry = _ => false;
            Assert.AreEqual(0.5f, h.InflowLitresPerSecond(dry));
            Pressure.On = true;
            Pressure.LeakNow = 2.5f;
            Assert.AreEqual(1.25f, h.InflowLitresPerSecond(dry));
            Assert.AreEqual(2, NibblerBrain.CountFor(1, 1));
            Assert.AreEqual(4, NibblerBrain.CountFor(4, 1));
            Assert.LessOrEqual(NibblerBrain.CountFor(6, 9), NibblerBrain.MaxCount);
            Assert.AreEqual(Pressure.LungeOneIn, NibblerBrain.LungeOneIn(1));
            Assert.AreEqual(5, NibblerBrain.LungeOneIn(4));
        }
    }
}
