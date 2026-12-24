using NUnit.Framework;

namespace Shipfaced.Sim.Tests
{
    public class TakeTests
    {
        [TearDown] public void PutBack() => Take.Current = 0;

        [Test] public void TheGameAsPlayedHasNoTake()
        {
            Assert.IsFalse(Take.On);
            Assert.AreEqual(180f, Ramp.SecondsFor(1));
            Assert.IsNotEmpty(Ramp.Bursts(1, 1, 4));
        }

        [Test] public void BothLastAsLongAsTheirClipAndEndInASprint()
        {
            foreach (int take in new[] { 3, 4 })
            {
                Take.Current = take;
                Assert.IsTrue(Take.On);
                Assert.AreEqual(68f, Ramp.SecondsFor(1));
                Assert.AreEqual(take == 3 ? Beat.Calm : Beat.Bad, Ramp.At(1, 0f));
                Assert.AreEqual(Beat.Sprint, Ramp.At(1, 0.8f));
                Assert.AreEqual(Beat.Bad, Ramp.At(1, 0.7f));
                Assert.IsEmpty(Ramp.Bursts(1, 1, 4));
                Assert.IsEmpty(Ramp.ArmVisits(1, 1, 4));
                float last = 0f;
                foreach (var h in Take.Holes) { Assert.GreaterOrEqual(h.AtSeconds, last); Assert.Less(h.AtSeconds, Take.Seconds - 5f); last = h.AtSeconds; }
                Assert.AreEqual(4, Take.Awake(68f));
            }
            Assert.AreEqual(3, Take.Awake(2f)); // the last to run: take 4
        }

        // The water follows its course with holes open whatever the crew bails, and only the last seconds are past bailing.
        [Test] public void TheWaterKeepsToItsCourseAndTheBoatArrives()
        {
            foreach (int take in new[] { 3, 4 })
            {
                Take.Current = take;
                Boat.Set(Boats.Brig);
                var hull = new HullModel(Boat.Current.HoleSites);
                bool was = Pressure.On;
                Pressure.On = true;
                try
                {
                    int next = 0;
                    float line = -1f;
                    for (float t = 0f; t < Take.Seconds; t += 0.05f)
                    {
                        while (next < Take.Holes.Length && Take.Holes[next].AtSeconds <= t)
                        {
                            int open = 0;
                            foreach (var s in hull.Sites) if (s.Leaking) open++;
                            foreach (var s in hull.Sites) if (open < Take.Holes[next].Open && !s.Leaking) { while (!s.Leaking) hull.Hit(s.Id); open++; }
                            next++;
                        }
                        Pressure.LeakNow = 1f;
                        Pressure.LeakNow = Take.LeakFor(t, hull.Flood01, hull.InflowLitresPerSecond(_ => true), HullModel.CapacityLitres);
                        hull.Tick(0.05f, _ => true);
                        if (!hull.PastTheLine) hull.Bail(0.05f * 8f);   // four people with buckets, or thereabouts
                        if (hull.PastTheLine && line < 0f) line = t;
                        if (!hull.PastTheLine && t > 12f) Assert.AreEqual(Take.FloodAt(t), hull.Flood01, 0.06f, take + " at " + t);
                    }
                    Assert.IsFalse(hull.Sunk);
                    Assert.Greater(line, Take.Seconds - 10f);
                }
                finally { Pressure.On = was; Pressure.LeakNow = 1f; Boat.Set(BoatSpec.DinghySpec); }
            }
        }
    }
}
