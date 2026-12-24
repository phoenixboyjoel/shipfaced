using System;
using System.Collections.Generic;
using NUnit.Framework;
using Shipfaced.Sim;

namespace Shipfaced.Sim.Tests
{
    public class JoinCodeTests
    {
        [Test]
        public void NewCodesReadBackAndRarelyRepeat()
        {
            var random = new Random(7);
            var seen = new HashSet<string>();
            for (int i = 0; i < 2000; i++)
            {
                string code = JoinCode.New(random);
                Assert.AreEqual(5, code.Length);
                Assert.IsTrue(JoinCode.TryRead(code, out string back));
                Assert.AreEqual(code, back);
                seen.Add(code);
            }
            Assert.Greater(seen.Count, 1990);
        }

        [TestCase("k7mqx", "K7MQX")]
        [TestCase("  K7M-QX\n", "K7MQX")]
        [TestCase("k 7 m q x", "K7MQX")]
        public void TypedCodesAreTidied(string typed, string want)
        {
            // 7 K M Q X are all in the alphabet.
            Assert.IsTrue(JoinCode.TryRead(typed, out string code));
            Assert.AreEqual(want, code);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("K7MQ")]
        [TestCase("K7MQXX")]
        [TestCase("K7MQ0")]
        [TestCase("192.168.0.4")]
        [TestCase("76561198000000000")]
        public void OtherThingsAreNotCodes(string typed) => Assert.IsFalse(JoinCode.TryRead(typed, out _));

        [Test]
        public void SteamIdsAreTold()
        {
            Assert.IsTrue(JoinCode.IsSteamId(" 76561198000000000 "));
            Assert.IsFalse(JoinCode.IsSteamId("7656119800000000"));
            Assert.IsFalse(JoinCode.IsSteamId("K7MQX"));
            Assert.IsFalse(JoinCode.IsSteamId(null));
        }
    }
}
