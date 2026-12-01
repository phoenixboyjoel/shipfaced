using System;
using System.Collections;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // Hurt and the barrels, stage 2, task 2: health on the wire and on the screen (CrewVitals, VitalsView), in the dinghy scene,
    // paired. Sea calm, under way, slosh off in both windows, bilge kept dry, no Nibblers; CrewVitals.Hurting on for the row
    // (put back at its end). In order:
    //   both hurt by one, then HostBeginVoyage: everyone full (fullAtCastOff); the joiner hurt by one (aHurtTakesOne), its
    //   window flashes (flashOnLosingOne) and the host's does not (noFlashForSomeoneElse); the host hurts itself by two
    //   (hostHurtsItself); with Hurting off nothing is taken (nothingHurtsWhileOff); a player not in the session takes nothing
    //   (hurtForAGonePlayerDoesNothing); the joiner hurt to none is out cold (fiveMakesOutCold; the health-flash picture is
    //   taken on its first hurt); after a hull reset (not sailing) nothing is taken and everyone is full and awake
    //   (noHurtAtTheDock); a bad message sent straight to the joiner is clamped or ignored (badVitalsIsClamped).
    //   Under way again, an arm at place 1 (port aft): the joiner in its slam strip loses two at the slam (slamTakesTwo),
    //   then inside the sweep's reach one at the first sweep (sweepTakesOne), then swimming beside the rail nothing at the
    //   second (swimmerTakesNothing); the host at the far end of the deck through it all keeps five (outOfReachTakesNothing).
    sealed partial class FixScenarios
    {
        static void RegisterVitals(Func<FixScenarios> get)
        {
            AutoTest.Register("health", Scene, t => get().Health(t));
        }

        static readonly Vector3 HealthHostFar = new(0.5f, 0.1f, 2.4f);      // about 4.1 m from place 1's rail point: out of every reach
        static readonly Vector3 HealthJoinerSafe = new(0.6f, 0.1f, 1.5f);   // out of place 1's sweep

        VitalsView vitalsView;

        IEnumerator Health(AutoTest t)
        {
            var vitals = CrewVitals.Instance;
            if (vitalsView == null && player.Rig != null) vitalsView = player.Rig.GetComponent<VitalsView>();
            t.Report("hasVitals", vitals != null && vitalsView != null);
            if (vitals == null || vitalsView == null) yield break;
            float slosh = GameSettings.SloshExaggeration;   // put back afterwards, never saved
            bool hurting = CrewVitals.Hurting;
            GameSettings.SloshExaggeration = 0f;
            CrewVitals.Hurting = true;
            if (t.IsHost) yield return HealthHost(t, vitals); else yield return HealthJoiner(t, vitals);
            CrewVitals.Hurting = hurting;
            GameSettings.SloshExaggeration = slosh;
        }

        static long WallNow => DateTime.UtcNow.Ticks;
        static float SecondsSince(long from, long to) => from > 0 && to > 0 ? (to - from) / (float)TimeSpan.TicksPerSecond : float.NaN;

        // ---- host ------------------------------------------------------------------------------

        IEnumerator HealthHost(AutoTest t, CrewVitals vitals)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;
            const int host = NetSession.HostId;
            var sim = Sim;
            var crew = NibblerCrew.Instance;
            sim.HostSetSeaIntensity(0f);
            NibblerCrew.FastRest = false;
            sim.HostReset();
            if (crew != null) crew.HostSpawn(0);
            t.StartCoroutine(KeepDry());
            sim.HostCastOff();
            player.TeleportToDeck(HealthJoinerSafe);
            yield return WaitSignal(t, "ready", 30f);

            // Both hurt by one, then the voyage begins: everyone full in both windows.
            bool preHurt = vitals.HostHurt(joiner, 1) && vitals.HostHurt(host, 1);
            yield return WaitSignal(t, "saw-pre", 10f);
            vitals.HostBeginVoyage();
            Signal(t, "begun");
            yield return AutoTest.Until(() => vitals.HealthOf(host) == 5 && vitals.HealthOf(joiner) == 5, 0.5f);
            t.Report("preHurtTaken", preHurt);
            t.Report("fullAtCastOff", preHurt && vitals.HealthOf(host) == 5 && vitals.HealthOf(joiner) == 5);

            // The joiner hurt by one.
            yield return WaitSignal(t, "flash-ready", 10f);
            int flashes0 = vitalsView.Flashes, hurts0 = vitals.HostHurts;
            string sentAt = Ticks();
            bool took = vitals.HostHurt(joiner, 1);
            Signal(t, "hurt1", sentAt);
            int hurtsBy = vitals.HostHurts - hurts0;
            yield return AutoTest.Until(() => vitals.HealthOf(joiner) == 4, 0.5f);
            t.Report("hurtJoinerHealthOnHost", vitals.HealthOf(joiner));
            t.Report("aHurtTakesOne", took && hurtsBy == 1 && vitals.HealthOf(joiner) == 4);
            yield return AutoTest.UntilGameTime(() => false, 0.5f);
            t.Report("hostFlashesOnJoinerHurt", vitalsView.Flashes - flashes0);
            t.Report("noFlashForSomeoneElse", took && vitalsView.Flashes == flashes0);
            yield return WaitSignal(t, "hurt1-done", 10f);

            // The host hurts itself by two.
            flashes0 = vitalsView.Flashes;
            bool tookOwn = vitals.HostHurt(host, 2);
            int ownAtOnce = vitals.HealthOf(host), ownFlashes = vitalsView.Flashes - flashes0;
            t.Report("hostOwnHealthAtOnce", ownAtOnce);
            t.Report("hostHurtsItself", tookOwn && ownAtOnce == 3 && ownFlashes == 1);

            // With Hurting off, nothing is taken.
            CrewVitals.Hurting = false;
            int jBefore = vitals.HealthOf(joiner);
            bool tookOff = vitals.HostHurt(joiner, 1);
            yield return AutoTest.Until(() => false, 0.5f);
            t.Report("nothingHurtsWhileOff", !tookOff && vitals.HealthOf(joiner) == jBefore && jBefore == 4);
            CrewVitals.Hurting = true;

            // A player not in the session takes nothing.
            int errors0 = AutoTest.LoggedErrors;
            hurts0 = vitals.HostHurts;
            bool tookGone = vitals.HostHurt(99, 1);
            yield return AutoTest.Until(() => false, 0.3f);
            t.Report("hurtForAGonePlayerDoesNothing", !tookGone && vitals.HostHurts == hurts0 && AutoTest.LoggedErrors == errors0);

            // The joiner hurt to none: out cold; nothing more can be taken.
            yield return WaitSignal(t, "cold-watch", 10f);
            bool tookOne = vitals.HostHurt(joiner, 1);   // 4 to 3: the joiner takes the health-flash picture
            yield return WaitSignal(t, "flash-shot", 10f);
            sentAt = Ticks();
            bool tookRest = vitals.HostHurt(joiner, 3);
            Signal(t, "cold", sentAt);
            bool further = vitals.HostHurt(joiner, 1);
            t.Report("outColdHealthOnHost", vitals.HealthOf(joiner));
            t.Report("fiveMakesOutCold", tookOne && tookRest && !further && vitals.IsOutCold(joiner) && vitals.HealthOf(joiner) == 0
                && vitals.WakeInOf(joiner) > 0f);
            yield return WaitSignal(t, "cold-seen", 10f);

            // At the dock (a hull reset: not sailing) nothing is taken and everyone is full and awake.
            sentAt = Ticks();
            sim.HostReset();
            if (crew != null) crew.HostSpawn(0);
            bool tookDock = vitals.HostHurt(joiner, 1);
            Signal(t, "reset", sentAt);
            yield return AutoTest.Until(() => AllFullAndAwake(vitals, joiner), 0.5f);
            bool hostSees = AllFullAndAwake(vitals, joiner);
            yield return WaitSignal(t, "reset-seen", 10f);
            t.Report("noHurtAtTheDock", !tookDock && hostSees && SignalText(t, "reset-seen") == "1");

            // Bad messages sent straight to the joiner: one far above five, one for a player not in the session.
            session.ToAll(new VitalsMsg { Player = joiner, Health = 200, OutCold = false, WakeIn = float.NaN, Wobble = 0 }, true);
            session.ToAll(new VitalsMsg { Player = 99, Health = 1, OutCold = true, WakeIn = 5f, Wobble = 0 }, true);
            Signal(t, "bad-sent");
            yield return WaitSignal(t, "bad-done", 10f);

            // Under way again: an arm at place 1. The joiner stands in its slam strip; the host at the far end of the deck.
            sim.HostCastOff();
            Lay(V1Layout);
            player.MoveInput = Vector3.zero;
            player.TeleportToDeck(HealthHostFar);
            Signal(t, "slam-stand");
            yield return WaitSignal(t, "slam-standing", 30f);
            yield return new WaitForSeconds(0.6f);   // the host's record of where the joiner stands catches up
            yield return UntilLooseStill(2f);
            var arms = ArmCrew.Instance;
            int hj0 = vitals.HealthOf(joiner), knocks0 = players.KnocksSent;
            int atSlam = -1, knocksAtSlam = -1, atSweep1 = -1, atSweep2 = -1, sweeps = 0;
            bool swimAtSweep1 = true;
            ArmCrew.Arm arm = null;
            Action<ArmCrew.Arm, ArmEventKind> onLanded = (a, k) =>
            {
                if (a != arm) return;
                if (k == ArmEventKind.Slam) { atSlam = vitals.HealthOf(joiner); knocksAtSlam = players.KnocksSent; }
                else if (k == ArmEventKind.Sweep)
                {
                    sweeps++;
                    if (sweeps == 1)
                    {
                        atSweep1 = vitals.HealthOf(joiner);
                        swimAtSweep1 = players.TryGetLastState(joiner, out _, out _, out bool sw) && sw;
                    }
                    else if (sweeps == 2) atSweep2 = vitals.HealthOf(joiner);
                }
            };
            if (arms != null) arms.Landed += onLanded;
            arm = arms != null ? arms.HostStartVisit(1, ArmRules.PointsFor(2)) : null;
            t.Report("healthVisitStarted", arm != null);
            Signal(t, "visit");
            if (arm != null)
            {
                yield return AutoTest.UntilGameTime(() => atSlam >= 0, 6f);
                t.Report("slamJoinerHealthBefore", hj0);
                t.Report("slamJoinerHealthAfter", atSlam);
                t.Report("slamTakesTwo", hj0 == 5 && atSlam == 3 && knocksAtSlam - knocks0 == 1);
                yield return AutoTest.UntilGameTime(() => atSweep1 >= 0, 8f);
                t.Report("sweepJoinerHealthAfter", atSweep1);
                t.Report("sweepTakesOne", atSlam == 3 && atSweep1 == 2 && !swimAtSweep1);
                yield return AutoTest.UntilGameTime(() => atSweep2 >= 0, 10f);
                t.Report("swimmerJoinerHealthAfter", atSweep2);
                yield return AutoTest.UntilGameTime(() => false, 0.5f);
                t.Report("hostFromRailM", PunchRules.FlatDistance(player.transform.position, ArmRules.RailPoint(1)));
                t.Report("outOfReachTakesNothing", vitals.HealthOf(host) == 5 && atSweep2 >= 0);
                arms.HostRemoveAll();
            }
            if (arms != null) arms.Landed -= onLanded;
            Signal(t, "arm-done");

            t.Report("hostHurts", vitals.HostHurts);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            yield return WaitSignal(t, "joiner-done", 30f);
            yield return WaitForPlayerToLeave(joiner, 10f);
        }

        bool AllFullAndAwake(CrewVitals vitals, int joiner) =>
            vitals.HealthOf(NetSession.HostId) == 5 && vitals.HealthOf(joiner) == 5 && !vitals.IsOutCold(NetSession.HostId) && !vitals.IsOutCold(joiner);

        // ---- joiner ----------------------------------------------------------------------------

        IEnumerator HealthJoiner(AutoTest t, CrewVitals vitals)
        {
            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) yield break;
            int me = session.LocalId;
            const int host = NetSession.HostId;
            player.TeleportToDeck(HealthJoinerSafe);

            // Every change this window hears for its own player, with the wall time.
            int changes = 0, otherChanges = 0;
            long fellAt = 0, coldAt = 0;
            Action<int, int, int> onHealth = (p, before, after) =>
            {
                if (p != me) { otherChanges++; return; }
                changes++;
                if (after < before) fellAt = WallNow;
            };
            Action<int, bool> onCold = (p, cold) => { if (p == me && cold) coldAt = WallNow; };
            vitals.HealthChanged += onHealth;
            vitals.OutColdChanged += onCold;
            Signal(t, "ready");

            // Both hurt by one, then full again.
            yield return AutoTest.Until(() => vitals.HealthOf(me) == 4, 10f);
            Signal(t, "saw-pre");
            yield return WaitSignal(t, "begun", 10f);
            yield return AutoTest.Until(() => vitals.HealthOf(host) == 5 && vitals.HealthOf(me) == 5, 1f);
            t.Report("fullAtCastOff", vitals.HealthOf(host) == 5 && vitals.HealthOf(me) == 5);

            // Hurt by one: here within half a second, and this window flashes.
            yield return AutoTest.UntilGameTime(() => vitalsView.FlashAlpha <= 0f, 2f);   // the pre-hurt's flash has run out
            int flashes0 = vitalsView.Flashes;
            fellAt = 0;
            Signal(t, "flash-ready");
            yield return AutoTest.Until(() => fellAt > 0, 5f);
            long seen = fellAt;
            int flashesBy = vitalsView.Flashes - flashes0;
            float peak = 0f;
            float t0 = Time.time;
            yield return AutoTest.UntilGameTime(() => { peak = Mathf.Max(peak, vitalsView.FlashAlpha); return Time.time - t0 >= 0.2f; }, 1f);
            yield return WaitSignal(t, "hurt1", 5f);
            float lag = SecondsSince(SignalTicks(t, "hurt1"), seen);
            t.Report("hurtSeenAfterS", lag);
            t.Report("aHurtTakesOne", seen > 0 && lag >= 0f && lag <= 0.5f && vitals.HealthOf(me) == 4);
            yield return AutoTest.UntilGameTime(() => false, 1f);
            float after1s = vitalsView.FlashAlpha;
            t.Report("flashPeakAlpha", peak);
            t.Report("flashAlphaAfter1s", after1s);
            t.Report("flashOnLosingOne", flashesBy == 1 && peak > 0.3f && after1s == 0f);
            Signal(t, "hurt1-done");

            // To none: the first hurt (4 to 3) is pictured mid-flash, then out cold.
            int flashes1 = vitalsView.Flashes;
            Signal(t, "cold-watch");
            yield return AutoTest.Until(() => vitalsView.Flashes > flashes1, 10f);
            yield return t.Shot("health-flash");
            Signal(t, "flash-shot");
            yield return WaitSignal(t, "cold", 10f);
            yield return AutoTest.Until(() => coldAt > 0, 2f);
            float coldLag = SecondsSince(SignalTicks(t, "cold"), coldAt);
            t.Report("outColdSeenAfterS", coldLag);
            t.Report("outColdWakeInS", vitals.WakeInOf(me));
            t.Report("fiveMakesOutCold", coldLag >= 0f && coldLag <= 0.5f && vitals.IsOutCold(me) && vitals.HealthOf(me) == 0);
            Signal(t, "cold-seen");

            // At the dock: full and awake again here within half a second.
            yield return WaitSignal(t, "reset", 10f);
            long resetSent = SignalTicks(t, "reset");
            yield return AutoTest.Until(() => vitals.HealthOf(host) == 5 && vitals.HealthOf(me) == 5 && !vitals.IsOutCold(me) && !vitals.IsOutCold(host), 2f);
            float resetLag = SecondsSince(resetSent, WallNow);
            bool full = vitals.HealthOf(host) == 5 && vitals.HealthOf(me) == 5 && !vitals.IsOutCold(me) && !vitals.IsOutCold(host);
            t.Report("dockFullSeenAfterS", resetLag);
            Signal(t, "reset-seen", full && resetLag <= 0.5f ? "1" : "0");

            // Bad messages straight from the host: clamped, and one for a stranger ignored.
            int changes0 = changes, other0 = otherChanges, errors0 = AutoTest.LoggedErrors;
            yield return WaitSignal(t, "bad-sent", 10f);
            yield return AutoTest.Until(() => false, 0.6f);
            t.Report("badVitalsHealthRead", vitals.HealthOf(me));
            t.Report("badVitalsIsClamped", vitals.HealthOf(me) == 5 && changes == changes0 && otherChanges == other0 && vitals.HealthOf(99) == 5
                && !vitals.IsOutCold(99) && AutoTest.LoggedErrors == errors0);
            Signal(t, "bad-done");

            // Under way again: in the slam strip, then in the sweep's reach, then swimming.
            yield return WaitSignal(t, "slam-stand", 30f);
            yield return Settle(V1HostStrip);
            Signal(t, "slam-standing");
            var arms = ArmCrew.Instance;
            ArmCrew.Arm a = null;
            yield return AutoTest.Until(() => arms != null && (a = FindArm(arms, 1, -1)) != null, 30f);
            t.Report("joinerSawHealthVisit", a != null);
            if (a != null)
            {
                int h0 = vitals.HealthOf(me), k0 = player.KnocksApplied;
                yield return AutoTest.UntilGameTime(() => player.KnocksApplied > k0, 8f);
                yield return AutoTest.Until(() => vitals.HealthOf(me) != h0, 0.5f);
                yield return AutoTest.UntilGameTime(() => false, 0.3f);
                t.Report("slamHealthAfter", vitals.HealthOf(me));
                t.Report("slamKnocksApplied", player.KnocksApplied - k0);
                t.Report("slamTakesTwo", h0 == 5 && player.KnocksApplied == k0 + 1 && vitals.HealthOf(me) == h0 - 2);
                yield return FollowKnock((h, e) => { });

                yield return Settle(V1Joiner);
                float sweepPlacedAt = arms.TimeOf(a);
                int h1 = vitals.HealthOf(me), k1 = player.KnocksApplied;
                yield return AutoTest.UntilGameTime(() => player.KnocksApplied > k1, 6f);
                yield return AutoTest.Until(() => vitals.HealthOf(me) != h1, 0.5f);
                yield return AutoTest.UntilGameTime(() => false, 0.3f);
                t.Report("sweepPlacedAtS", sweepPlacedAt);
                t.Report("sweepHealthAfter", vitals.HealthOf(me));
                t.Report("sweepTakesOne", sweepPlacedAt < 8.8f && player.KnocksApplied == k1 + 1 && vitals.HealthOf(me) == h1 - 1);
                yield return FollowKnock((h, e) => { });

                player.TeleportToDeck(V1Swim);
                yield return AutoTest.UntilGameTime(() => player.Swimming, 3f);
                int h2 = vitals.HealthOf(me);
                bool swamThrough = player.Swimming;
                yield return AutoTest.UntilGameTime(() => { swamThrough &= player.Swimming; return arms.TimeOf(a) >= 17.6f; }, 12f);
                t.Report("swimmerHealthAfter", vitals.HealthOf(me));
                t.Report("swimmerTakesNothing", swamThrough && arms.TimeOf(a) >= 17.6f && vitals.HealthOf(me) == h2 && h2 == 2);
                player.TeleportToDeck(HealthJoinerSafe);
            }
            yield return WaitSignal(t, "arm-done", 30f);
            vitals.HealthChanged -= onHealth;
            vitals.OutColdChanged -= onCold;
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            Signal(t, "joiner-done");
            yield return LeaveSession();
        }
    }
}
