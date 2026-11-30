using NUnit.Framework;

namespace Shipfaced.Sim.Tests
{
    public class VoyageTableTests
    {
        // The design's 5.6 table, alone: what each voyage adds.
        [Test] public void EachVoyageAddsOneStep()
        {
            int[] count = { 1, 1, 2, 2, 2, 2 }, lunge = { 0, 0, 0, 5, 3, 3 }, arm = { 0, 1, 1, 2, 3, 3 };
            for (int v = 1; v <= 6; v++)
            {
                Assert.AreEqual(count[v - 1], NibblerBrain.CountFor(1, v), "count, voyage " + v);
                Assert.AreEqual(lunge[v - 1], NibblerBrain.LungeOneIn(v), "lunge, voyage " + v);
                Assert.AreEqual(arm[v - 1], ArmPlan.VisitsFor(v), "arm, voyage " + v);
            }
        }
    }
}
