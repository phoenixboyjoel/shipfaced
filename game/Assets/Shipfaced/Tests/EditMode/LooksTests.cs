using System.Collections.Generic;
using NUnit.Framework;

namespace Shipfaced.Sim.Tests
{
    public class LooksTests
    {
        static readonly byte[] None = new byte[0];
        [Test] public void FirstJoinerGetsColourZero() { Assert.AreEqual(0, Looks.FirstFreeColour(None)); }
        [Test] public void AJoinerGetsTheLowestFreeColour() { Assert.AreEqual(1, Looks.FirstFreeColour(new byte[] { 0, 2 })); Assert.AreEqual(3, Looks.FirstFreeColour(new byte[] { 0, 1, 2 })); }
        [Test] public void WithEveryColourTakenAJoinerSharesColourZero() { Assert.AreEqual(0, Looks.FirstFreeColour(new byte[] { 0, 1, 2, 3, 4, 5, 6, 7 })); }
        [Test] public void AFreeColourAndARealHatAreKept() { var l = Looks.Settle(new Look { Colour = 5, Hat = 3 }, new byte[] { 0, 1 }); Assert.AreEqual(5, l.Colour); Assert.AreEqual(3, l.Hat); }
        [Test] public void ATakenColourIsReplaced() { Assert.AreEqual(2, Looks.Settle(new Look { Colour = 1, Hat = 0 }, new byte[] { 0, 1 }).Colour); }
        [Test] public void AMadeUpColourIsReplaced() { Assert.AreEqual(0, Looks.Settle(new Look { Colour = 200, Hat = 0 }, None).Colour); }
        [Test] public void AMadeUpHatBecomesNoHat() { Assert.AreEqual(0, Looks.Settle(new Look { Colour = 0, Hat = 6 }, None).Hat); Assert.AreEqual(5, Looks.Settle(new Look { Colour = 0, Hat = 5 }, None).Hat); }
        [Test] public void SixPlayersNeverShareAColour() { var taken = new List<byte>(); for (int i = 0; i < 6; i++) { byte c = Looks.Settle(new Look { Colour = 0, Hat = 0 }, taken).Colour; CollectionAssert.DoesNotContain(taken, c); taken.Add(c); } }
    }
}
