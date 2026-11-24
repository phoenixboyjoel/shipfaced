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

        static void Small(HullModel h, float seconds) { int n = Mathf.RoundToInt(seconds * 15f); for (int i = 0; i < n; i++) h.Tick(1f / 15f, Wet); }
        static void AssertSame(HullModel big, HullModel small)
        {
            Assert.AreEqual(big.Flood01, small.Flood01, 0.002f);
            Assert.AreEqual(big.PastTheLine, small.PastTheLine);
            Assert.AreEqual(big.Sunk, small.Sunk);
            for (int i = 0; i < big.Sites.Count; i++) Assert.AreEqual(big.Sites[i].Fix, small.Sites[i].Fix, "site " + i);
        }
        static void Open(HullModel h, int site, int hits) { for (int i = 0; i < hits; i++) h.Hit(site); }

        [Test] public void TapeExpiringMidStepMatchesSmallSteps() { var a = New(); var b = New();
            foreach (var h in new[] { a, b }) { Open(h, 0, 2); h.ApplyFix(0, FixKind.Tape); }
            a.Tick(120, Wet); Small(b, 120);
            Assert.AreEqual(FixKind.None, a.Sites[0].Fix); Assert.Greater(a.Flood01, 0f); AssertSame(a, b); }
        [Test] public void TwoTapesExpiringInOneStepMatchSmallSteps() { var a = New(); var b = New();
            foreach (var h in new[] { a, b }) { Open(h, 0, 2); Open(h, 1, 2); h.ApplyFix(0, FixKind.Tape); }
            Small(a, 20); Small(b, 20);
            a.ApplyFix(1, FixKind.Tape); b.ApplyFix(1, FixKind.Tape);
            a.Tick(100, Wet); Small(b, 100);
            Assert.AreEqual(FixKind.None, a.Sites[0].Fix); Assert.AreEqual(FixKind.None, a.Sites[1].Fix); Assert.Greater(a.Flood01, 0f); AssertSame(a, b); }
        [Test] public void CrossingTheLineMidStepMatchesSmallSteps() { var a = New(); var b = New();
            Open(a, 0, 3); Open(b, 0, 3);
            a.Tick(70, Wet); Small(b, 70);
            Assert.True(a.PastTheLine); Assert.False(a.Sunk); AssertSame(a, b); }
        [Test] public void TapeExpiryAndLineInOneStepMatchSmallSteps() { var a = New(); var b = New();
            foreach (var h in new[] { a, b }) { Open(h, 0, 3); Open(h, 1, 2); h.ApplyFix(1, FixKind.Tape); }
            a.Tick(100, Wet); Small(b, 100);
            Assert.True(a.PastTheLine); Assert.AreEqual(FixKind.None, a.Sites[1].Fix); AssertSame(a, b); }
        [Test] public void OneHugeStepSinksLikeSmallSteps() { var a = New(); var b = New();
            Open(a, 0, 3); Open(b, 0, 3);
            a.Tick(200, Wet); Small(b, 200);
            Assert.True(a.Sunk); Assert.True(b.Sunk); Assert.AreEqual(1f, a.Flood01, 0.0001f); Assert.AreEqual(1f, b.Flood01, 0.0001f); AssertSame(a, b); }
        // Task 6: a client's read-only copy takes the host's water state from a snapshot.
        [Test] public void MirrorStateCopiesWaterState() { var h = New(); h.MirrorState(0.4f, true, false);
            Assert.AreEqual(0.4f, h.Flood01, 1e-6f); Assert.True(h.PastTheLine); Assert.False(h.Sunk);
            h.MirrorState(1.5f, true, true); Assert.AreEqual(1f, h.Flood01, 1e-6f); Assert.True(h.Sunk); }
        // Task 9: AddWater (a bucket tipped back into the hull) and Bail's input guard.
        [Test] public void AddWaterAddsLitres() { var h = New(); h.AddWater(40); Assert.AreEqual(0.1f, h.Flood01, 1e-5f); h.AddWater(20); Assert.AreEqual(0.15f, h.Flood01, 1e-5f); Assert.False(h.PastTheLine); }
        [Test] public void AddWaterClampsAtCapacity() { var h = New(); h.AddWater(HullModel.CapacityLitres * 3f); Assert.AreEqual(1f, h.Flood01, 1e-6f);
            h.AddWater(50); Assert.AreEqual(1f, h.Flood01, 1e-6f); }
        [Test] public void AddWaterIgnoresNonPositiveAndNonFinite() { var h = New(); h.AddWater(40);
            foreach (float bad in new[] { 0f, -5f, float.NaN, float.PositiveInfinity, float.NegativeInfinity }) { h.AddWater(bad); Assert.AreEqual(0.1f, h.Flood01, 1e-5f, "AddWater(" + bad + ")"); }
            Assert.False(h.PastTheLine); }
        [Test] public void AddingEnoughWaterLatchesPastTheLine() { var h = New(); h.AddWater(270); Assert.False(h.PastTheLine);
            h.AddWater(15); Assert.True(h.PastTheLine); Assert.False(h.Sunk);
            h.Tick(26, Dry); Assert.True(h.Sunk); }
        [Test] public void BailIgnoresNonFiniteInput() { var h = New(); h.AddWater(100);
            foreach (float bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -3f, 0f }) { h.Bail(bad); Assert.AreEqual(0.25f, h.Flood01, 1e-5f, "Bail(" + bad + ")"); } }
    }
}
