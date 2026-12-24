using NUnit.Framework;
using UnityEngine;

namespace Shipfaced.Sim.Tests
{
    // The brig: a deck over a hold (BoatSpec.DeckY), and the way on foot between the two (HoldRoute).
    public class HoldTests
    {
        [SetUp] public void TakeTheBrig() => Boat.Set(Boats.Brig);
        [TearDown] public void PutItBack() => Boat.Set(BoatSpec.DinghySpec);

        static BoatSpec B => Boats.Brig;

        // The stair's top at this z.
        static float Stair(float z) => Mathf.Clamp(B.DeckY * (B.StairFootZ - z) / (B.StairFootZ - B.HatchAftZ), 0f, B.DeckY);

        // Walks a body from a to b by HoldRoute, 5 cm a step, over a stand-in for the hull: the floor, the deck with its hatch,
        // and the stair, whose sides stop it. Returns the metres walked, or -1 if it never got there.
        static float Walk(Vector3 a, Vector3 b, bool jump = false)
        {
            Vector3 p = a;
            const float Step = 0.05f;
            for (int i = 0; i < 1200; i++)
            {
                Vector3 to = HoldRoute.Next(p, b, jump) - p;
                bool there = Mathf.Abs(p.y - b.y) < 0.3f && new Vector2(b.x - p.x, b.z - p.z).magnitude < 0.2f;
                if (there) return i * Step;
                to.y = 0f;
                if (to.magnitude < 1e-3f) return -1f;
                Vector3 n = p + to.normalized * Mathf.Min(Step, to.magnitude);
                bool overStair = Mathf.Abs(n.x) < B.HatchHalfX && n.z > B.HatchAftZ && n.z < B.StairFootZ;
                float ground = overStair && (p.y > 1f || n.z < B.HatchForwardZ + 1f) ? Stair(n.z) : p.y > B.DeckY - 0.4f ? B.DeckY : 0f;
                if (overStair && p.y > B.DeckY - 0.1f && n.z > B.HatchForwardZ) ground = B.DeckY;   // the deck forward of the hatch, over the stair's foot
                if (Mathf.Abs(n.x) < B.HatchHalfX && n.z >= B.StairFootZ && n.z < B.HatchForwardZ) ground = 0f;   // the open hatch past the stair's foot
                if (ground > p.y + 0.3f) { n.x = p.x; n.z = p.z; ground = p.y; }                     // into the stair's side: stopped
                p = new Vector3(n.x, ground, n.z);
            }
            return -1f;
        }

        [Test] public void EveryHoleIsBelowAndTheWheelTheLadderAndTheSpawnAreOnDeck()
        {
            Assert.AreEqual(6, Dinghy.HoleSites.Length);
            foreach (var s in Dinghy.HoleSites)
            {
                Assert.IsTrue(Dinghy.Below(new Vector3(s.x * 0.99f, s.y, s.z)));
                bool underStair = Mathf.Abs(s.x) < B.HatchHalfX + 0.3f && s.z > B.HatchAftZ - 0.3f && s.z < B.StairFootZ + 0.3f;
                Assert.IsFalse(underStair, "a hole at " + s + " cannot be reached for the stair");
            }
            Assert.IsFalse(Dinghy.Below(B.Wheel));
            Assert.IsFalse(Dinghy.Below(Dinghy.LadderTop));
            Assert.IsFalse(Dinghy.Below(Dinghy.Spawn));
        }

        [Test] public void ThereIsHeadroomBelowAndOnTheStair()
        {
            float under = B.DeckY - BoatSpec.DeckThickness;
            Assert.Greater(under, 1.8f, "a sailor is 1.7 m");
            // A body is 0.3 m round with 0.08 m of skin, and its round foot stands 0.15 m off a slope this steep: its head has
            // to be clear by the time its front is under the hatch's forward edge.
            Assert.Greater(under - (Stair(B.HatchForwardZ - 0.38f) + 0.15f), 1.72f, "going down, the head clears the hatch's forward edge");
            float slope = Mathf.Atan2(B.DeckY, B.StairFootZ - B.HatchAftZ) * Mathf.Rad2Deg;
            Assert.Less(slope, 45f, "a body walks up at most 50 degrees");
        }

        [Test] public void TheWayRoundReachesEverywhereFromEverywhere()
        {
            var spots = new[]
            {
                new Vector3(0f, 2.2f, -4.6f), new Vector3(0f, 2.2f, 4.2f), new Vector3(1.6f, 2.2f, 0f), new Vector3(-1.6f, 2.2f, 0.4f), new Vector3(0.4f, 2.2f, 2.3f),
                new Vector3(-1.4f, 0f, 3.0f), new Vector3(1.4f, 0f, -3f), new Vector3(-1.6f, 0f, -1.4f), new Vector3(1.6f, 0f, 1.7f), new Vector3(0f, 0f, 4.2f), new Vector3(0f, 0f, -4.2f),
            };
            foreach (var a in spots)
                foreach (var b in spots)
                {
                    float m = Walk(a, b);
                    Assert.GreaterOrEqual(m, 0f, "never got from " + a + " to " + b);
                    Assert.Less(m, 20f, "a silly way round from " + a + " to " + b);
                }
        }

        [Test] public void AJumpDownTheHatchIsShorterThanTheStair()
        {
            Vector3 a = new Vector3(1.6f, 2.2f, 2.5f), b = new Vector3(1.6f, 0f, 1.7f);
            float jump = Walk(a, b, true), walk = Walk(a, b);
            Assert.Greater(jump, 0f);
            Assert.Less(jump, walk);
        }

        [Test] public void TheArmReachesNobodyInTheHold()
        {
            for (int place = 0; place < ArmRules.PlaceCount; place++)
            {
                Vector3 up = ArmRules.PunchPoint(place, 1), down = up;
                up.y = B.DeckY;
                down.y = 0.1f;
                Assert.IsTrue(ArmRules.InSlamStrip(place, up));
                Assert.IsTrue(ArmRules.InSweep(place, up));
                Assert.IsFalse(ArmRules.InSlamStrip(place, down));
                Assert.IsFalse(ArmRules.InSweep(place, down));
                Assert.Greater(ArmRules.PunchPoint(place, 0).y, B.DeckY);
            }
        }

        [Test] public void ADryBrigStaysDryInAStormAndASunkOneGoesUnder()
        {
            float highest = float.MinValue;
            for (int n = 0; n < 6000; n++)
            {
                var pose = SeaMath.Evaluate(new SeaInputs { Time = n * 0.05f, Intensity = 3f, ListSide = 1f }, Dinghy.SeaResponse);
                foreach (float x in new[] { -B.HalfBeam, B.HalfBeam })
                    foreach (float z in new[] { -B.HalfLength, B.HalfLength }) highest = Mathf.Max(highest, pose.WaterHeightAt(x, z));
            }
            Assert.Less(highest, B.Gunwale);
            var full = SeaMath.Evaluate(new SeaInputs { Flood01 = 1f, SinkExtra = 3f }, Dinghy.SeaResponse);
            Assert.Greater(full.WaterHeightAt(0f, 0f), B.Gunwale + 1f);
        }

        [Test] public void TheHoldFillsToTheBeamsAndNoFurther()
        {
            Assert.Less(Dinghy.BilgeHeight(1f), B.DeckY - BoatSpec.DeckThickness);
            Assert.Greater(Dinghy.BilgeHeight(HullModel.LineAt), 1.1f, "up to the chest at the point of no return");
            Assert.Less(Dinghy.BilgeHeight(HullModel.LineAt), 1.5f);
        }

        [Test] public void AnOpenBoatHasOneLevelAndStraightWays()
        {
            Boat.Set(Boats.Sloop);
            Assert.IsFalse(Dinghy.HasHold);
            Assert.IsFalse(Dinghy.Below(new Vector3(0f, 0.1f, 0f)));
            Assert.IsTrue(Dinghy.SameLevel(new Vector3(0f, 0.1f, 0f), new Vector3(0f, 3f, 0f)));
            Vector3 to = new Vector3(1f, 0f, 3f);
            Assert.AreEqual(to, HoldRoute.Next(new Vector3(0f, 0f, -3f), to));
            Assert.AreEqual(Dinghy.Gunwale - 0.05f, Dinghy.BilgeFullHeight, 1e-5f);
        }
    }
}
