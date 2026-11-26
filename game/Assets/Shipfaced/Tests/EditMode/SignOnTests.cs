using NUnit.Framework;

namespace Shipfaced.Sim.Tests
{
    public class SignOnTests
    {
        static SignOn After(float seconds, int signed, int crew, SignOn s = null)
        { s ??= new SignOn(); for (float t = 0; t < seconds - 1e-4f; t += 0.1f) s.Tick(0.1f, signed, crew); return s; }

        [Test] public void NeededIsHalfRoundedUp() { Assert.AreEqual(0, SignOn.Needed(0)); Assert.AreEqual(1, SignOn.Needed(1)); Assert.AreEqual(1, SignOn.Needed(2)); Assert.AreEqual(2, SignOn.Needed(3)); Assert.AreEqual(3, SignOn.Needed(6)); Assert.AreEqual(4, SignOn.Needed(8)); }
        [Test] public void NobodySignedWaitsForever() { var s = After(120f, 0, 4); Assert.AreEqual(SignOnState.Waiting, s.State); Assert.AreEqual(0f, s.SecondsLeft); }
        [Test] public void EveryoneSignedCountsDownFiveSeconds() { var s = After(4.8f, 3, 3); Assert.AreEqual(SignOnState.Countdown, s.State); Assert.AreEqual(0.2f, s.SecondsLeft, 0.11f); s = After(0.4f, 3, 3, s); Assert.AreEqual(SignOnState.Go, s.State); }
        [Test] public void ACrewOfOneCountsDown() { var s = After(1f, 1, 1); Assert.AreEqual(SignOnState.Countdown, s.State); s = After(4.2f, 1, 1, s); Assert.AreEqual(SignOnState.Go, s.State); }
        [Test] public void OneOfTwoStartsLastCall() { var s = After(1f, 1, 2); Assert.AreEqual(SignOnState.LastCall, s.State); Assert.AreEqual(29f, s.SecondsLeft, 0.11f); s = After(29.2f, 1, 2, s); Assert.AreEqual(SignOnState.Go, s.State); }
        [Test] public void OneOfThreeIsNotEnough() { Assert.AreEqual(SignOnState.Waiting, After(60f, 1, 3).State); }
        [Test] public void PullingAKnifeCancelsTheCountdownButNotLastCall() { var s = After(3f, 3, 3); s = After(1f, 2, 3, s); Assert.AreEqual(SignOnState.LastCall, s.State); Assert.AreEqual(26f, s.SecondsLeft, 0.11f); s = After(1f, 3, 3, s); Assert.AreEqual(SignOnState.Countdown, s.State); Assert.AreEqual(4f, s.SecondsLeft, 0.11f); }
        [Test] public void AJoinerCancelsTheCountdown() { var s = After(4f, 2, 2); s = After(2f, 2, 3, s); Assert.AreEqual(SignOnState.LastCall, s.State); Assert.AreNotEqual(SignOnState.Go, s.State); }
        [Test] public void AJoinerDoesNotRestartLastCall() { var s = After(10f, 2, 3); s = After(1f, 2, 4, s); Assert.AreEqual(SignOnState.LastCall, s.State); Assert.AreEqual(19f, s.SecondsLeft, 0.11f); }
        [Test] public void DroppingBelowHalfStopsAndResetsLastCall() { var s = After(10f, 2, 3); s = After(1f, 1, 3, s); Assert.AreEqual(SignOnState.Waiting, s.State); s = After(1f, 2, 3, s); Assert.AreEqual(29f, s.SecondsLeft, 0.11f); }
        // Last call remembers how many signatures it started with: a joiner never stops it, a leaver or an unsign can.
        [Test] public void AThirdPlayerJoiningOneOfTwoKeepsLastCallRunningToGo() { var s = After(10f, 1, 2); s = After(1f, 1, 3, s); Assert.AreEqual(SignOnState.LastCall, s.State); Assert.AreEqual(19f, s.SecondsLeft, 0.11f); s = After(18.6f, 1, 3, s); Assert.AreEqual(SignOnState.LastCall, s.State); s = After(0.6f, 1, 3, s); Assert.AreEqual(SignOnState.Go, s.State); }
        [Test] public void AFifthPlayerJoiningTwoOfFourKeepsLastCallRunningToGo() { var s = After(10f, 2, 4); s = After(1f, 2, 5, s); Assert.AreEqual(SignOnState.LastCall, s.State); Assert.AreEqual(19f, s.SecondsLeft, 0.11f); s = After(18.6f, 2, 5, s); Assert.AreEqual(SignOnState.LastCall, s.State); s = After(0.6f, 2, 5, s); Assert.AreEqual(SignOnState.Go, s.State); }
        [Test] public void TheOnlySignerOfTwoUnsigningStopsAndClearsLastCall() { var s = After(10f, 1, 2); s.Tick(0.1f, 0, 2); Assert.AreEqual(SignOnState.Waiting, s.State); Assert.AreEqual(0f, s.SecondsLeft); s.Tick(0.1f, 1, 2); Assert.AreEqual(29.9f, s.SecondsLeft, 0.01f); }
        [Test] public void AnUnsignedPlayerLeavingTwoOfFourKeepsLastCallRunning() { var s = After(10f, 2, 4); s = After(1f, 2, 3, s); Assert.AreEqual(SignOnState.LastCall, s.State); Assert.AreEqual(19f, s.SecondsLeft, 0.11f); }
        [Test] public void ASignerLeavingTwoOfFourStopsLastCall() { var s = After(10f, 2, 4); s.Tick(0.1f, 1, 3); Assert.AreEqual(SignOnState.Waiting, s.State); Assert.AreEqual(0f, s.SecondsLeft); }
        [Test] public void AFreshLastCallNeedsHalfOfTheCrewThere() { var s = After(5f, 1, 2); s.Tick(0.1f, 0, 2); Assert.AreEqual(SignOnState.Waiting, s.State); s = After(5f, 1, 3, s); Assert.AreEqual(SignOnState.Waiting, s.State); s = After(1f, 2, 3, s); Assert.AreEqual(SignOnState.LastCall, s.State); Assert.AreEqual(29f, s.SecondsLeft, 0.11f); }
        [Test] public void AJoinerAfterEveryoneSignedGoesBackToTheRunningLastCall() { var s = After(3f, 1, 1); Assert.AreEqual(SignOnState.Countdown, s.State); s = After(1f, 1, 3, s); Assert.AreEqual(SignOnState.LastCall, s.State); Assert.AreEqual(26f, s.SecondsLeft, 0.11f); s = After(3f, 2, 2); s = After(1f, 2, 3, s); Assert.AreEqual(SignOnState.LastCall, s.State); Assert.AreEqual(26f, s.SecondsLeft, 0.11f); }
        [Test] public void ResetForgetsTheSignaturesLastCallStartedWith() { var s = After(5f, 1, 2); s.Reset(); s = After(5f, 1, 3, s); Assert.AreEqual(SignOnState.Waiting, s.State); s = After(1f, 2, 3, s); Assert.AreEqual(SignOnState.LastCall, s.State); Assert.AreEqual(29f, s.SecondsLeft, 0.11f); }
        [Test] public void GoStaysUntilReset() { var s = After(6f, 1, 1); s.Tick(1f, 0, 1); Assert.AreEqual(SignOnState.Go, s.State); s.Reset(); Assert.AreEqual(SignOnState.Waiting, s.State); }
        [Test] public void OneBigStepEqualsManySmallSteps() { var a = new SignOn(); a.Tick(5.5f, 2, 2); Assert.AreEqual(SignOnState.Go, a.State); var b = new SignOn(); b.Tick(31f, 1, 2); Assert.AreEqual(SignOnState.Go, b.State); }
    }
}
