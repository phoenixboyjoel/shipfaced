using System;
using NUnit.Framework;
using UnityEngine;

namespace Shipfaced.Sim.Tests
{
    public class HullModelTests
    {
        static HullModel New() => new HullModel(new[] { Vector3.zero, Vector3.right, Vector3.left, Vector3.forward });
        static readonly Func<HoleSite, bool> Wet = _ => true, Dry = _ => false;
        [Test] public void TwoHitsOpenASmallHoleThreeALarge() { var h = New(); h.Hit(0); Assert.AreEqual(HoleState.Cracked, h.Sites[0].State);
            h.Hit(0); Assert.AreEqual(HoleState.Small, h.Sites[0].State); h.Hit(0); h.Hit(0); Assert.AreEqual(HoleState.Large, h.Sites[0].State); }
        [Test] public void HolesNeverGrowOnTheirOwn() { var h = New(); h.Hit(0); h.Hit(0); h.Tick(600, Dry); Assert.AreEqual(HoleState.Small, h.Sites[0].State); }
        [Test] public void SmallHoleUnderWaterFloodsFivePercentInTenSeconds() { var h = New(); h.Hit(0); h.Hit(0);
            Assert.AreEqual(2f, h.InflowLitresPerSecond(Wet)); h.Tick(10, Wet); Assert.AreEqual(0.05f, h.Flood01, 0.0001f); }
        [Test] public void AboveWaterlineLeaksAtAQuarter() { var h = New(); for (int i = 0; i < 3; i++) h.Hit(0); Assert.AreEqual(1.25f, h.InflowLitresPerSecond(Dry)); }
        [Test] public void BungRefusedOnLargeHoleAndOnIntactSite() { var h = New(); Assert.False(h.ApplyFix(1, FixKind.Bung)); for (int i = 0; i < 3; i++) h.Hit(0); Assert.False(h.ApplyFix(0, FixKind.Bung)); Assert.True(h.ApplyFix(0, FixKind.Tape)); }
        [Test] public void SecondFixOnAFixedHoleIsRefused() { var h = New(); h.Hit(0); h.Hit(0); Assert.True(h.ApplyFix(0, FixKind.Tape)); Assert.False(h.ApplyFix(0, FixKind.Plank)); }
        [Test] public void TapePeelsAfterNinetySecondsOrOneHit() { var h = New(); h.Hit(0); h.Hit(0); h.ApplyFix(0, FixKind.Tape);
            h.Tick(89, Wet); Assert.AreEqual(0f, h.Flood01); h.Tick(2, Wet); Assert.True(h.Sites[0].Leaking);
            h.ApplyFix(0, FixKind.Tape); h.Hit(0); Assert.True(h.Sites[0].Leaking); Assert.AreEqual(HoleState.Small, h.Sites[0].State); }
        [Test] public void PasteSurvivesOneHitPlankSurvivesTwo() { var h = New(); for (int i = 0; i < 2; i++) { h.Hit(0); h.Hit(1); }
            h.ApplyFix(0, FixKind.Paste); h.Hit(0); Assert.False(h.Sites[0].Leaking); h.Hit(0); Assert.True(h.Sites[0].Leaking);
            h.ApplyFix(1, FixKind.Plank); h.Hit(1); h.Hit(1); Assert.False(h.Sites[1].Leaking); h.Hit(1); Assert.True(h.Sites[1].Leaking); }
        [Test] public void BailRemovesWaterAndClampsAtZero() { var h = New(); h.Hit(0); h.Hit(0); h.Tick(10, Wet); h.Bail(8); Assert.AreEqual(0.03f, h.Flood01, 0.0001f); h.Bail(999); Assert.AreEqual(0f, h.Flood01); }
        [Test] public void PastTheLineLatchesAndSinksIn25SecondsEvenIfFixed() { var h = New(); for (int i = 0; i < 3; i++) h.Hit(0);
            h.Tick(57, Wet);   // 5 L/s reaches 280 L (70%) at 56 s
            Assert.True(h.PastTheLine); h.ApplyFix(0, FixKind.Plank); h.Bail(999); Assert.True(h.PastTheLine);
            h.Tick(23, Wet); Assert.False(h.Sunk); h.Tick(2, Wet); Assert.True(h.Sunk); }
        [Test] public void SinksExactly25SecondsAfterTheLine() { var h = New(); for (int i = 0; i < 3; i++) h.Hit(0);
            for (int i = 0; i < 56; i++) h.Tick(1f, Wet);
            Assert.True(h.PastTheLine);
            for (int i = 0; i < 24; i++) h.Tick(1f, Wet);
            Assert.False(h.Sunk); Assert.Less(h.Flood01, 1f);
            h.Tick(1f, Wet); Assert.True(h.Sunk); Assert.AreEqual(1f, h.Flood01, 0.0001f); }
        [Test] public void OneBigStepEqualsManySmallSteps() { var a = New(); var b = New(); for (int i = 0; i < 2; i++) { a.Hit(0); b.Hit(0); }
            a.Tick(30, Wet); for (int i = 0; i < 450; i++) b.Tick(1f / 15f, Wet); Assert.AreEqual(a.Flood01, b.Flood01, 0.002f); }
    }
}
