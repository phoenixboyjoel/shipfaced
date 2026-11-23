using NUnit.Framework;

namespace Shipfaced.Sim.Tests
{
    public class VoyageClockTests
    {
        [Test] public void ClockArrivesAfter300Seconds() { var c = new VoyageClock(); c.CastOff(); c.Tick(299, false); Assert.AreEqual(VoyagePhase.Sailing, c.Phase); c.Tick(2, false); Assert.AreEqual(VoyagePhase.Arrived, c.Phase); }
        [Test] public void SinkingEndsTheVoyage() { var c = new VoyageClock(); c.CastOff(); c.Tick(10, true); Assert.AreEqual(VoyagePhase.Sunk, c.Phase); c.Tick(500, false); Assert.AreEqual(VoyagePhase.Sunk, c.Phase); }

        [Test] public void TickBeforeCastOffDoesNothing() { var c = new VoyageClock(); c.Tick(100, false); c.Tick(100, true);
            Assert.AreEqual(VoyagePhase.Dock, c.Phase); Assert.AreEqual(0f, c.Progress01); }

        [Test] public void ResetReturnsToDockFromAnyPhase() {
            var c = new VoyageClock(); c.CastOff(); c.Tick(10, false); c.Reset();
            Assert.AreEqual(VoyagePhase.Dock, c.Phase); Assert.AreEqual(0f, c.Progress01);
            c.CastOff(); c.Tick(400, false); Assert.AreEqual(VoyagePhase.Arrived, c.Phase); c.Reset();
            Assert.AreEqual(VoyagePhase.Dock, c.Phase); Assert.AreEqual(0f, c.Progress01);
            c.CastOff(); c.Tick(10, true); Assert.AreEqual(VoyagePhase.Sunk, c.Phase); c.Reset();
            Assert.AreEqual(VoyagePhase.Dock, c.Phase); Assert.AreEqual(0f, c.Progress01); }

        [Test] public void ProgressIsElapsedOverThreeHundred() { var c = new VoyageClock(); c.CastOff(); c.Tick(75, false); Assert.AreEqual(0.25f, c.Progress01, 0.0001f); }
    }
}
