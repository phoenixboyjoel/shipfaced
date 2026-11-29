using NUnit.Framework;

namespace Shipfaced.Sim.Tests
{
    public class ArmTimelineTests
    {
        const float Eps = 1e-4f;
        static void Ev(int i, float at, ArmEventKind k) { Assert.AreEqual(at, ArmTimeline.Events[i].At, Eps, "event " + i); Assert.AreEqual(k, ArmTimeline.Events[i].Kind, "event " + i); }
        static void Ph(ArmPhase want, float t, float endedAt = -1f) => Assert.AreEqual(want, ArmTimeline.PhaseAt(t, endedAt), "phase at " + t);

        [Test] public void LandingsInOrder()
        {
            Assert.AreEqual(7, ArmTimeline.Events.Length);
            Ev(0, 4f, ArmEventKind.Slam); Ev(1, 9f, ArmEventKind.Sweep); Ev(2, 13.2f, ArmEventKind.Squeeze); Ev(3, 17f, ArmEventKind.Sweep);
            Ev(4, 21.2f, ArmEventKind.Squeeze); Ev(5, 25f, ArmEventKind.Sweep); Ev(6, 29.2f, ArmEventKind.Squeeze);
            Assert.AreEqual(29.2f, ArmTimeline.LetGoAt);
            Assert.AreEqual(0, ArmTimeline.LandingsDue(3.9f)); Assert.AreEqual(1, ArmTimeline.LandingsDue(4.1f)); Assert.AreEqual(2, ArmTimeline.LandingsDue(13.1f));
            Assert.AreEqual(3, ArmTimeline.LandingsDue(13.3f)); Assert.AreEqual(7, ArmTimeline.LandingsDue(40f));
        }
        [Test] public void PhaseThroughAVisit()
        {
            Ph(ArmPhase.Warning, -1f); Ph(ArmPhase.Warning, 2.9f); Ph(ArmPhase.Up, 3.1f); Ph(ArmPhase.Up, 3.9f); Ph(ArmPhase.Grip, 4.1f); Ph(ArmPhase.Grip, 7.9f);
            Ph(ArmPhase.SweepTell, 8.1f); Ph(ArmPhase.SweepTell, 8.9f); Ph(ArmPhase.Grip, 9.1f); Ph(ArmPhase.Grip, 11.9f);
            Ph(ArmPhase.SqueezeTell, 12.1f); Ph(ArmPhase.SqueezeTell, 13.1f); Ph(ArmPhase.Grip, 13.3f);
            Ph(ArmPhase.SweepTell, 16.1f); Ph(ArmPhase.Grip, 17.1f); Ph(ArmPhase.SqueezeTell, 20.1f); Ph(ArmPhase.Grip, 21.3f);
            Ph(ArmPhase.SweepTell, 24.1f); Ph(ArmPhase.Grip, 25.1f); Ph(ArmPhase.SqueezeTell, 28.1f); Ph(ArmPhase.SqueezeTell, 29.1f);
            Ph(ArmPhase.Leaving, 29.3f); Ph(ArmPhase.Leaving, 30.6f); Ph(ArmPhase.Gone, 30.8f);
        }
        [Test] public void PunchableFromTheSlamUntilItLetsGo()
        {
            Assert.IsFalse(ArmTimeline.Punchable(3.9f)); Assert.IsTrue(ArmTimeline.Punchable(4.1f)); Assert.IsTrue(ArmTimeline.Punchable(8.5f));
            Assert.IsTrue(ArmTimeline.Punchable(12.5f)); Assert.IsTrue(ArmTimeline.Punchable(29.1f)); Assert.IsFalse(ArmTimeline.Punchable(29.3f));
        }
        [Test] public void BeatenOffItLeavesAtOnce()
        {
            Ph(ArmPhase.Grip, 9.9f, 10f); Ph(ArmPhase.Leaving, 10.1f, 10f); Ph(ArmPhase.Leaving, 11.4f, 10f); Ph(ArmPhase.Gone, 11.6f, 10f);
            Assert.IsFalse(ArmTimeline.Punchable(10.1f, 10f)); Assert.IsTrue(ArmTimeline.Punchable(9.9f, 10f));
        }
        [Test] public void EachTellLastsItsWarning()
        {
            foreach (var e in ArmTimeline.Events)
            {
                if (e.Kind == ArmEventKind.Sweep) { Ph(ArmPhase.SweepTell, e.At - 0.95f); Ph(ArmPhase.Grip, e.At - 1.05f); }
                if (e.Kind == ArmEventKind.Squeeze) { Ph(ArmPhase.SqueezeTell, e.At - 1.15f); Ph(ArmPhase.Grip, e.At - 1.25f); }
            }
        }
    }
}
