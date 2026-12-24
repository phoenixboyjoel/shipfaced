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
            AutoTest.Register("out-cold", Scene, t => get().OutCold(t));
            AutoTest.Register("revive", Scene, t => get().ReviveRow(t));   // in VitalsScenarios.Revive.cs
            AutoTest.Register("knockout-film", Scene, t => get().KnockoutFilm(t));   // in VitalsScenarios.Film.cs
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

    // Hurt and the barrels, stage 2, task 3: out cold (CrewVitals, VitalsView, PlayerController.OutCold, CameraRig.Lying,
    // Sailors.SetLying, and what the host refuses), in the dinghy scene, paired. As health: sea calm, under way, slosh off in
    // both windows, bilge kept dry, no Nibblers, CrewVitals.Hurting on; CrewVitals.OutColdSeconds is 10 for the first sleep and
    // 4 for the rest (put back). Every "out cold" is HostHurt(player, 5). In order:
    //   A  the joiner, holding a tape roll beside bung 2 and site 0 (a crate jammed in it by the host), goes out cold for 10 s:
    //      it lets go (dropsWhatItHolds), its view lies down (viewLiesDown), it cannot move (cannotMoveOutCold) or act
    //      (cannotActOutCold), nothing hurts it (nothingHurtsASleeper), the host refuses a punch, a grab and a pull-out sent
    //      straight from it (hostRefuses...), and the host sees its sailor lying (sailorLiesInTheOtherWindow, out-cold-seen);
    //      it wakes after 10 s (outColdLastsS) with 2 (wakesWithTwo), stands, walks, and is safe for 3 s (noHurtInTheSafeSeconds).
    //   C  out cold at the stern (its line counts down: outColdLineShown) and knocked along the deck: it moves and stays out
    //      cold (aKnockStillMovesASleeper).
    //   D  out cold at the port rail and knocked over the side: awake in the sea with 1, swimming (intoTheSeaWakesWithOne).
    //   E  the host out cold (the joiner, awake, shows no line), then the joiner too: both wake with 2 (wholeCrewOutColdWakes).
    //   F  the joiner out cold, then a hull reset: awake with 5, standing, walking (awakeWhenTheVoyageEnds).
    //   H  under way again, the joiner out cold for 30 s, then the voyage arrives (the host's clock run out fast, no hull
    //      reset): awake with 5 within half a second, standing, walking (awakeWhenTheBoatArrives). Then the hull is reset.
    //   G  the joiner out cold when the host stops the session: its window wakes (sessionEndWakesTheWindow).
    sealed partial class FixScenarios
    {
        static readonly Vector3 ColdActSpot = new(-0.5f, 0.1f, 0.2f);     // 0.76 m from bung 2, 1.0 m from site 0
        static readonly Vector3 ColdHostWatch = new(0.8f, 0.1f, -1.5f);   // looking across at the joiner
        static readonly Vector3 ColdRail = new(-1.05f, 0.1f, -0.5f);      // against the port rail, clear of the loose props
        static readonly Vector3 OverTheRail = new(-8f, 5f, 0f);           // the most a window applies (KnockRules), outboard
        const int ColdSite = 0;

        IEnumerator OutCold(AutoTest t)
        {
            var vitals = CrewVitals.Instance;
            if (vitalsView == null && player.Rig != null) vitalsView = player.Rig.GetComponent<VitalsView>();
            t.Report("hasVitals", vitals != null && vitalsView != null && Sailors.Instance != null && Fists.Local != null);
            if (vitals == null || vitalsView == null || Sailors.Instance == null || Fists.Local == null) yield break;
            float slosh = GameSettings.SloshExaggeration;   // put back afterwards, never saved
            bool hurting = CrewVitals.Hurting;
            float coldSeconds = CrewVitals.OutColdSeconds;
            GameSettings.SloshExaggeration = 0f;
            CrewVitals.Hurting = true;
            CrewVitals.OutColdSeconds = 4f;
            if (t.IsHost) yield return OutColdHost(t, vitals); else yield return OutColdJoiner(t, vitals);
            player.MoveInput = Vector3.zero;
            CrewVitals.OutColdSeconds = coldSeconds;
            CrewVitals.Hurting = hurting;
            GameSettings.SloshExaggeration = slosh;
        }

        static string IntText(int v) => v.ToString(System.Globalization.CultureInfo.InvariantCulture);

        // ---- host ------------------------------------------------------------------------------

        IEnumerator OutColdHost(AutoTest t, CrewVitals vitals)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;
            const int host = NetSession.HostId;
            var sim = Sim;
            var crew = NibblerCrew.Instance;
            var fists = Fists.Local;
            var sailors = Sailors.Instance;
            sim.HostSetSeaIntensity(0f);
            NibblerCrew.FastRest = false;
            sim.HostReset();
            if (crew != null) crew.HostSpawn(0);
            t.StartCoroutine(KeepDry());
            sim.HostHit(ColdSite);
            sim.HostHit(ColdSite);
            sim.HostCastOff();

            // Every wake the host sees, with its game time and the health it woke with.
            float jWokeAt = -1f, hWokeAt = -1f;
            int jWakeHealth = -1;
            Action<int, bool> onCold = (p, cold) =>
            {
                if (cold) return;
                if (p == joiner) { jWokeAt = Time.time; jWakeHealth = vitals.HealthOf(joiner); }
                else if (p == host) hWokeAt = Time.time;
            };
            vitals.OutColdChanged += onCold;

            // A crate jammed into the leaking hole beside the joiner's spot.
            NetProp crate = Crate(0), tape = Tool(ToolKind.TapeRoll, 0), bung = Tool(ToolKind.Bung, 2);
            bool grabbed = false;
            yield return Grab(crate, g => grabbed = g);
            yield return StandAt(ColdSite, WorkSpot[ColdSite]);
            yield return null;
            carry.PressUse();
            yield return AutoTest.Until(() => SiteOf(ColdSite).Fix == FixKind.Jam, 2f);
            t.Report("crateJammed", grabbed && crate != null && SiteOf(ColdSite).Fix == FixKind.Jam && carry.Fixes.JammedPropAt(ColdSite) == crate.Id);
            player.TeleportToDeck(ColdHostWatch);
            Signal(t, "ready");

            // ---- A: ten seconds out cold beside the bung --------------------------------------------
            yield return WaitSignal(t, "a-ready", 60f);
            yield return new WaitForSeconds(0.4f);   // the host's record of where the joiner stands catches up
            bool tapeHeld = tape != null && tape.Holder == joiner;
            int colds0 = vitals.HostOutColds;
            CrewVitals.OutColdSeconds = 10f;
            bool coldA = vitals.HostHurt(joiner, 5);
            CrewVitals.OutColdSeconds = 4f;
            float coldAt = Time.time;
            Signal(t, "a-cold");
            yield return AutoTest.Until(() => tape == null || (tape.Holder == -1 && tape.Mode == PropMode.Free && !tape.Body.isKinematic), 0.5f);
            bool freed = tape != null && tape.Holder == -1 && tape.Mode == PropMode.Free && !tape.Body.isKinematic;
            t.Report("tapeHeldBeforeCold", tapeHeld);
            t.Report("hostOutColdsCounted", vitals.HostOutColds - colds0);
            t.Report("dropsWhatItHolds", coldA && tapeHeld && freed && vitals.HostOutColds == colds0 + 1);
            bool hurtSleeper = vitals.HostHurt(joiner, 1);
            t.Report("nothingHurtsASleeper", coldA && !hurtSleeper && vitals.HealthOf(joiner) == 0 && vitals.IsOutCold(joiner));

            // The joiner's sailor, seen from here.
            yield return AutoTest.UntilGameTime(() => false, 0.4f);
            Transform av = players.AvatarOf(joiner);
            if (av != null) player.LookAt(av.position + Vector3.down * 0.6f);
            yield return null;
            bool lyingCold = sailors.LyingOf(joiner);
            float tiltCold = sailors.TiltFromUprightDeg(joiner);
            t.Report("sailorTiltOutColdDeg", tiltCold);
            yield return t.Shot("out-cold-seen");

            // What the sleeper sends straight here is refused: a punch, a grab, a pull-out.
            yield return WaitSignal(t, "a-acted", 10f);
            int refused0 = fists.HostRefused;
            Vector3 bungAt = bung != null ? bung.Body.position : Vector3.zero;
            Signal(t, "a-punch");
            yield return WaitSignal(t, "a-punch-sent", 5f);
            yield return AutoTest.Until(() => false, 0.5f);
            float bungMoved = bung != null ? Vector3.Distance(bung.Body.position, bungAt) : float.NaN;
            t.Report("refusedPunchCount", fists.HostRefused - refused0);
            t.Report("refusedPunchBungMovedM", bungMoved);
            t.Report("hostRefusesAnOutColdPunch", bung != null && fists.HostRefused == refused0 + 1 && bungMoved < 0.05f);

            // Watched every frame: a wrongly granted bung goes straight back, as the joiner's window lets go of a hold it never
            // asked for (PropSync's ghost release), well inside the half second.
            Signal(t, "a-grab");
            bool givenToSleeper = false;
            yield return WaitSignal(t, "a-grab-sent", 5f);
            yield return AutoTest.Until(() => { givenToSleeper |= bung != null && bung.Holder == joiner; return false; }, 0.5f);
            t.Report("refusedGrabHolder", bung != null ? bung.Holder : -99);
            t.Report("refusedGrabEverGiven", givenToSleeper ? 1f : 0f);
            t.Report("hostRefusesAnOutColdGrab", bung != null && bung.Holder == -1 && !givenToSleeper);

            Signal(t, "a-pull");
            yield return WaitSignal(t, "a-pull-sent", 5f);
            yield return AutoTest.Until(() => false, 0.5f);
            t.Report("hostRefusesAnOutColdPullOut", crate != null && SiteOf(ColdSite).Fix == FixKind.Jam && carry.Fixes.JammedPropAt(ColdSite) == crate.Id);

            // It wakes by itself, with two; it stands; for three seconds nothing hurts it.
            jWokeAt = -1f;
            yield return AutoTest.UntilGameTime(() => jWokeAt > 0f, 25f);   // long enough to measure a wrong count
            t.Report("hostSawSleepS", jWokeAt > 0f ? jWokeAt - coldAt : float.NaN);
            t.Report("hostWakeHealth", jWakeHealth);
            t.Report("wakesWithTwo", jWokeAt > 0f && jWakeHealth == 2 && vitals.HealthOf(joiner) == 2);
            yield return AutoTest.UntilGameTime(() => Time.time >= jWokeAt + 1f, 2f);
            float tiltAwake = sailors.TiltFromUprightDeg(joiner);
            bool hurtEarly = vitals.HostHurt(joiner, 1);
            t.Report("sailorTiltAwakeDeg", tiltAwake);
            t.Report("sailorLiesInTheOtherWindow", lyingCold && tiltCold >= 60f && tiltCold <= 120f && !sailors.LyingOf(joiner) && tiltAwake < 15f);
            yield return AutoTest.UntilGameTime(() => Time.time >= jWokeAt + 3.3f, 3f);
            bool hurtLate = vitals.HostHurt(joiner, 1);
            Signal(t, "a-hurt-late");
            yield return WaitSignal(t, "a-read", 5f);
            t.Report("safeHurtEarlyTaken", hurtEarly ? 1f : 0f);   // numbers: the early one is meant to be refused
            t.Report("safeHurtLateTaken", hurtLate ? 1f : 0f);
            t.Report("noHurtInTheSafeSeconds", jWokeAt > 0f && !hurtEarly && hurtLate && SignalText(t, "a-read") == "1");

            // ---- C: out cold at the stern, knocked along the deck -----------------------------------
            yield return WaitSignal(t, "c-ready", 20f);
            yield return new WaitForSeconds(0.4f);
            bool coldC = vitals.HostHurt(joiner, 5);
            t.Report("knockColdTaken", coldC);
            Signal(t, "c-cold");
            yield return WaitSignal(t, "c-cold-seen", 5f);
            players.HostKnock(joiner, KnockAlong);
            jWokeAt = -1f;
            yield return AutoTest.UntilGameTime(() => jWokeAt > 0f, 8f);

            // ---- D: out cold at the rail, knocked over the side -------------------------------------
            yield return AutoTest.UntilGameTime(() => Time.time >= jWokeAt + 3.3f, 5f);   // past the safe time
            Signal(t, "d-stand");
            yield return WaitSignal(t, "d-ready", 20f);
            yield return new WaitForSeconds(0.4f);
            bool coldD = vitals.HostHurt(joiner, 5);
            jWokeAt = -1f;
            Signal(t, "d-cold");
            yield return WaitSignal(t, "d-cold-seen", 5f);
            players.HostKnock(joiner, OverTheRail);
            float swamAt = -1f;
            yield return AutoTest.UntilGameTime(() =>
            {
                if (swamAt < 0f && players.TryGetLastState(joiner, out _, out _, out bool sw) && sw) swamAt = Time.time;
                return swamAt >= 0f;
            }, 5f);
            yield return AutoTest.UntilGameTime(() => jWokeAt > 0f, 2f);
            float wakeAfterSwim = jWokeAt > 0f && swamAt >= 0f ? jWokeAt - swamAt : float.NaN;
            t.Report("seaWakeAfterSwimS", wakeAfterSwim);
            t.Report("seaWakeHealth", jWakeHealth);
            t.Report("intoTheSeaWakesWithOne", coldD && swamAt >= 0f && wakeAfterSwim <= 1.5f && jWakeHealth == 1 && vitals.HealthOf(joiner) == 1
                && !vitals.IsOutCold(joiner));
            yield return WaitSignal(t, "d-done", 15f);

            // ---- E: the host out cold, then the joiner too ------------------------------------------
            yield return AutoTest.UntilGameTime(() => Time.time >= jWokeAt + 3.3f, 5f);
            int coldsE = vitals.HostOutColds;
            hWokeAt = jWokeAt = -1f;
            bool hostCold = vitals.HostHurt(host, 5);
            Signal(t, "e-host-cold");
            yield return WaitSignal(t, "e-line-read", 10f);
            bool joinerCold = vitals.HostHurt(joiner, 5);
            bool bothAtOnce = vitals.IsOutCold(host) && vitals.IsOutCold(joiner);
            int rose = vitals.HostOutColds - coldsE;
            Signal(t, "e-both");
            yield return AutoTest.UntilGameTime(() => hWokeAt > 0f && jWokeAt > 0f, 8f);
            t.Report("crewOutColdsRose", rose);
            t.Report("wholeCrewOutColdWakes", hostCold && joinerCold && bothAtOnce && rose == 2 && !vitals.IsOutCold(host) && !vitals.IsOutCold(joiner)
                && vitals.HealthOf(host) == 2 && vitals.HealthOf(joiner) == 2);

            // ---- F: out cold, then a hull reset -----------------------------------------------------
            yield return AutoTest.UntilGameTime(() => Time.time >= Mathf.Max(hWokeAt, jWokeAt) + 3.3f, 5f);
            player.TeleportToDeck(ColdHostWatch);
            Signal(t, "f-stand");
            yield return WaitSignal(t, "f-ready", 20f);
            bool coldF = vitals.HostHurt(joiner, 5);
            Signal(t, "f-cold");
            yield return WaitSignal(t, "f-cold-seen", 5f);
            string sentAt = Ticks();
            sim.HostReset();
            if (crew != null) crew.HostSpawn(0);
            Signal(t, "f-reset", sentAt);
            yield return AutoTest.Until(() => !vitals.IsOutCold(joiner) && vitals.HealthOf(joiner) == 5, 0.5f);
            t.Report("awakeWhenTheVoyageEnds", coldF && !vitals.IsOutCold(joiner) && vitals.HealthOf(joiner) == 5 && vitals.HealthOf(host) == 5);
            yield return WaitSignal(t, "f-done", 15f);

            // ---- H: out cold, then the voyage arrives (not sailing, no hull reset) ------------------
            // The clock is run out fast (ClockScale) once the joiner is down; its count is 30 s, so only the not-sailing reset in
            // CrewVitals' step can wake it. No HostReset or HostBeginVoyage until the key is judged.
            sim.HostCastOff();   // F's reset left the boat at the dock
            Signal(t, "h-stand");
            yield return WaitSignal(t, "h-ready", 20f);
            CrewVitals.OutColdSeconds = 30f;
            bool coldH = vitals.HostHurt(joiner, 5);
            CrewVitals.OutColdSeconds = 4f;
            Signal(t, "h-cold");
            yield return WaitSignal(t, "h-cold-seen", 5f);
            float clockScale = sim.ClockScale;
            sim.ClockScale = 400f;   // the rest of the 300 s voyage in under a second
            yield return AutoTest.UntilGameTime(() => !sim.Sailing, 5f);
            sim.ClockScale = clockScale;
            bool arrived = !sim.Sailing;
            float arrivedAt = Time.realtimeSinceStartup;
            yield return AutoTest.Until(() => !vitals.IsOutCold(joiner) && vitals.HealthOf(joiner) == 5, 0.5f);
            float hostAwakeAfter = !vitals.IsOutCold(joiner) ? Time.realtimeSinceStartup - arrivedAt : float.NaN;
            t.Report("arrivedColdTaken", coldH);
            t.Report("arrivalAwakeAfterS", hostAwakeAfter);
            t.Report("awakeWhenTheBoatArrives", coldH && arrived && !vitals.IsOutCold(joiner) && vitals.HealthOf(joiner) == 5
                && vitals.HealthOf(host) == 5 && hostAwakeAfter <= 0.5f);
            yield return WaitSignal(t, "h-done", 15f);
            sim.HostReset();   // back to the dock, as before G
            if (crew != null) crew.HostSpawn(0);

            // ---- G: out cold when the host stops the session (the row's last step) ------------------
            sim.HostCastOff();
            Signal(t, "g-stand");
            yield return WaitSignal(t, "g-ready", 20f);
            bool coldG = vitals.HostHurt(joiner, 5);
            Signal(t, "g-cold");
            yield return WaitSignal(t, "g-cold-seen", 5f);
            t.Report("lastStepColdTaken", coldG);
            t.Report("hostOutColds", vitals.HostOutColds);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            vitals.OutColdChanged -= onCold;
            session.Leave();
            yield return AutoTest.Until(() => !session.InSession, 3f);
        }

        // ---- joiner ----------------------------------------------------------------------------

        IEnumerator OutColdJoiner(AutoTest t, CrewVitals vitals)
        {
            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) yield break;
            int me = session.LocalId;
            const int host = NetSession.HostId;
            var rig = player.Rig;
            var fists = Fists.Local;
            float coldAt = -1f, wokeAt = -1f;
            int wakeHealth = -1;
            Action<int, bool> onCold = (p, cold) =>
            {
                if (p != me) return;
                if (cold) coldAt = Time.time;
                else { wokeAt = Time.time; wakeHealth = vitals.HealthOf(me); }
            };
            vitals.OutColdChanged += onCold;
            yield return WaitSignal(t, "ready", 60f);

            // ---- A: ten seconds out cold beside the bung --------------------------------------------
            NetProp tape = Tool(ToolKind.TapeRoll, 0), bung = Tool(ToolKind.Bung, 2);
            bool grabbed = false;
            yield return Grab(tape, g => grabbed = g);
            player.MoveInput = Vector3.zero;
            player.TeleportToDeck(ColdActSpot);
            player.Yaw = 90f;    // the tape held out to starboard, low, clear of the bungs
            player.Pitch = 50f;
            yield return new WaitForSeconds(0.5f);
            t.Report("heldTapeBeforeCold", grabbed && carry.Held == tape);
            coldAt = wokeAt = -1f;
            Signal(t, "a-ready");
            yield return WaitSignal(t, "a-cold", 20f);
            yield return AutoTest.Until(() => coldAt > 0f, 2f);
            float t0 = Time.time;
            yield return AutoTest.Until(() => carry.Held == null, 0.5f);
            t.Report("dropsWhatItHolds", grabbed && coldAt > 0f && carry.Held == null && vitals.IsOutCold(me));

            // The view lies down (looking level along the deck toward the bow, for the picture).
            player.Yaw = 0f;
            player.Pitch = 0f;
            yield return AutoTest.UntilGameTime(() => Time.time >= t0 + 1f, 2f);
            float lyingCold = rig.Lying01, camCold = rig.transform.position.y;
            t.Report("lying01OutCold", lyingCold);
            t.Report("cameraAboveDeckOutColdM", camCold);
            yield return t.Shot("out-cold-view");

            // Walking and jumping for a second does nothing.
            Vector3 from = player.transform.position;
            float top = from.y, moveFrom = Time.time;
            player.MoveInput = Vector3.forward;
            yield return AutoTest.UntilGameTime(() =>
            {
                player.Jump();
                top = Mathf.Max(top, player.transform.position.y);
                return Time.time >= moveFrom + 1f;
            }, 2f);
            player.MoveInput = Vector3.zero;
            float movedCold = Horizontal(player.transform.position - from), roseCold = top - from.y;
            t.Report("outColdMovedM", movedCold);
            t.Report("outColdRoseM", roseCold);

            // Nothing in reach can be used: the jammed hole, a punch, the bung.
            player.LookAt(bung.Body.position);
            yield return null;
            bool pressed = carry.PressUse();
            bool punched = fists.TryPunch();
            bool grabbedCold = carry.TryGrab();
            t.Report("outColdPressUseTrue", pressed ? 1f : 0f);   // numbers: these are meant to be false
            t.Report("outColdTryPunchTrue", punched ? 1f : 0f);
            t.Report("outColdTryGrabTrue", grabbedCold ? 1f : 0f);
            t.Report("cannotActOutCold", vitals.IsOutCold(me) && !pressed && !punched && !grabbedCold);
            Signal(t, "a-acted");

            // Straight to the host: a punch at the bung, a grab of it, a pull-out of the jammed crate.
            yield return WaitSignal(t, "a-punch", 10f);
            session.ToHost(new PunchMsg { Kind = (byte)PunchTarget.Prop, Target = bung.Id }, true);
            Signal(t, "a-punch-sent");
            yield return WaitSignal(t, "a-grab", 10f);
            session.ToHost(new GrabRequestMsg { Prop = bung.Id }, true);
            Signal(t, "a-grab-sent");
            yield return WaitSignal(t, "a-pull", 10f);
            session.ToHost(new SiteUseMsg { Site = ColdSite }, true);
            Signal(t, "a-pull-sent");

            // It wakes after ten seconds, with two; the view comes up; the same input moves it.
            yield return AutoTest.UntilGameTime(() => wokeAt > 0f, 25f);   // long enough to measure a wrong count
            t.Report("outColdLastsS", wokeAt > 0f && coldAt > 0f ? wokeAt - coldAt : float.NaN, 9.6f, 10.6f);
            t.Report("wakeHealth", wakeHealth);
            t.Report("wakesWithTwo", wokeAt > 0f && wakeHealth == 2 && vitals.HealthOf(me) == 2);
            yield return AutoTest.UntilGameTime(() => Time.time >= wokeAt + 1f, 2f);
            float lyingAwake = rig.Lying01, camAwake = rig.transform.position.y;
            t.Report("lying01Awake", lyingAwake);
            t.Report("cameraAboveDeckAwakeM", camAwake);
            t.Report("viewLiesDown", lyingCold >= 0.95f && camCold < 0.6f && camAwake > 1.4f && lyingAwake <= 0.05f);
            player.Yaw = 180f;   // toward the stern, along open deck
            player.Pitch = 0f;
            from = player.transform.position;
            moveFrom = Time.time;
            player.MoveInput = Vector3.forward;
            yield return AutoTest.UntilGameTime(() => { player.Jump(); return Time.time >= moveFrom + 1f; }, 2f);
            player.MoveInput = Vector3.zero;
            float movedAwake = Horizontal(player.transform.position - from);
            t.Report("awakeMovedM", movedAwake);
            t.Report("cannotMoveOutCold", movedCold < 0.1f && roseCold < 0.05f && movedAwake > 1f);
            yield return WaitSignal(t, "a-hurt-late", 10f);
            yield return AutoTest.Until(() => vitals.HealthOf(me) == 1, 2f);
            Signal(t, "a-read", IntText(vitals.HealthOf(me)));

            // ---- C: out cold at the stern, knocked along the deck -----------------------------------
            yield return Settle(AlongStart);
            Vector3 cFrom = player.transform.position;
            int applied = player.KnocksApplied;
            coldAt = wokeAt = -1f;
            Signal(t, "c-ready");
            yield return WaitSignal(t, "c-cold", 20f);
            yield return AutoTest.Until(() => coldAt > 0f, 2f);
            yield return null;   // VitalsView has drawn the line
            string coldLine = vitalsView.OutColdLineShown;
            bool lineCold = false;
            for (int n = 1; n <= 4; n++) lineCold |= coldAt > 0f && coldLine == Copy.OutColdLine(n);
            t.Report("outColdLineWhileColdOk", lineCold);
            Signal(t, "c-cold-seen");
            yield return AutoTest.Until(() => player.KnocksApplied > applied, 5f);
            bool got = player.KnocksApplied == applied + 1;
            Vector3 end = cFrom;
            yield return FollowKnock((h, e) => end = e);
            float knocked = end.z - cFrom.z;
            t.Report("sleeperKnockedM", got ? knocked : float.NaN);
            t.Report("aKnockStillMovesASleeper", got && knocked >= 2.3f && knocked <= 3.8f && vitals.IsOutCold(me) && player.OutCold);
            yield return AutoTest.UntilGameTime(() => wokeAt > 0f, 6f);

            // ---- D: out cold at the rail, knocked over the side -------------------------------------
            yield return WaitSignal(t, "d-stand", 20f);
            yield return Settle(ColdRail);
            coldAt = wokeAt = -1f;
            Signal(t, "d-ready");
            yield return WaitSignal(t, "d-cold", 20f);
            yield return AutoTest.Until(() => coldAt > 0f, 2f);
            Signal(t, "d-cold-seen");
            yield return AutoTest.UntilGameTime(() => player.Swimming, 5f);
            float swamAt = player.Swimming ? Time.time : -1f;
            yield return AutoTest.UntilGameTime(() => wokeAt > 0f, 2f);
            float wakeAfterSwim = wokeAt > 0f && swamAt >= 0f ? wokeAt - swamAt : float.NaN;
            bool seaAwake = swamAt >= 0f && wakeAfterSwim <= 1.5f && wakeHealth == 1 && vitals.HealthOf(me) == 1 && !player.OutCold;
            t.Report("seaWakeAfterSwimS", wakeAfterSwim);
            t.Report("seaWakeHealth", wakeHealth);
            player.Yaw = 0f;
            player.Pitch = 0f;
            Vector3 swimFrom = player.transform.position;
            float swimStart = Time.time;
            player.MoveInput = new Vector3(-1f, 0f, 0f);   // straight out from the port side
            yield return AutoTest.UntilGameTime(() => Time.time >= swimStart + 1f, 2f);
            player.MoveInput = Vector3.zero;
            float swamX = player.transform.position.x - swimFrom.x;
            t.Report("seaSwimMovedXM", swamX);
            t.Report("intoTheSeaWakesWithOne", seaAwake && player.Swimming && swamX < -1f);
            player.TeleportToDeck(Dinghy.Spawn);
            Signal(t, "d-done");

            // ---- E: the host out cold (no line here), then this player too --------------------------
            yield return WaitSignal(t, "e-host-cold", 30f);
            yield return AutoTest.Until(() => vitals.IsOutCold(host), 2f);
            yield return null;   // VitalsView has had a frame to draw (or not draw) the line
            string awakeLine = vitalsView.OutColdLineShown;
            t.Report("outColdLineWhileAwake", awakeLine.Length);
            t.Report("outColdLineShown", lineCold && vitals.IsOutCold(host) && !vitals.IsOutCold(me) && awakeLine == "");
            coldAt = wokeAt = -1f;
            Signal(t, "e-line-read");
            yield return WaitSignal(t, "e-both", 10f);
            yield return AutoTest.Until(() => vitals.IsOutCold(me), 2f);
            bool bothSeen = vitals.IsOutCold(me) && vitals.IsOutCold(host);
            yield return AutoTest.UntilGameTime(() => !vitals.IsOutCold(me) && !vitals.IsOutCold(host), 8f);
            t.Report("wholeCrewOutColdWakes", bothSeen && !vitals.IsOutCold(me) && !vitals.IsOutCold(host) && vitals.HealthOf(me) == 2
                && vitals.HealthOf(host) == 2);

            // ---- F: out cold, then a hull reset -----------------------------------------------------
            yield return WaitSignal(t, "f-stand", 20f);
            yield return Settle(Dinghy.Spawn);
            coldAt = wokeAt = -1f;
            Signal(t, "f-ready");
            yield return WaitSignal(t, "f-cold", 20f);
            yield return AutoTest.Until(() => coldAt > 0f, 2f);
            yield return AutoTest.UntilGameTime(() => rig.Lying01 >= 1f, 1f);
            float lyingBeforeReset = rig.Lying01;
            Signal(t, "f-cold-seen");
            yield return WaitSignal(t, "f-reset", 10f);
            long resetSent = SignalTicks(t, "f-reset");
            yield return AutoTest.Until(() => !vitals.IsOutCold(me) && vitals.HealthOf(me) == 5 && vitals.HealthOf(host) == 5, 2f);
            float resetLag = SecondsSince(resetSent, WallNow);
            bool upAgain = !vitals.IsOutCold(me) && vitals.HealthOf(me) == 5 && vitals.HealthOf(host) == 5 && !player.OutCold;
            float upAt = Time.time;
            yield return AutoTest.UntilGameTime(() => rig.Lying01 <= 0f, 1f);
            float lyingAfterReset = rig.Lying01;
            yield return AutoTest.UntilGameTime(() => Time.time >= upAt + 0.3f, 1f);   // anything the reset moves has moved
            player.Yaw = 0f;
            from = player.transform.position;
            moveFrom = Time.time;
            player.MoveInput = Vector3.forward;
            yield return AutoTest.UntilGameTime(() => Time.time >= moveFrom + 0.5f, 1.5f);
            player.MoveInput = Vector3.zero;
            float movedAfterReset = Horizontal(player.transform.position - from);
            t.Report("resetAwakeSeenAfterS", resetLag);
            t.Report("lying01BeforeReset", lyingBeforeReset);
            t.Report("lying01AfterReset", lyingAfterReset);
            t.Report("resetMovedM", movedAfterReset);
            t.Report("awakeWhenTheVoyageEnds", lyingBeforeReset >= 0.95f && upAgain && resetLag <= 0.5f && lyingAfterReset <= 0f && movedAfterReset > 1f);
            Signal(t, "f-done");

            // ---- H: out cold, then the voyage arrives -----------------------------------------------
            var simH = Sim;
            yield return WaitSignal(t, "h-stand", 20f);
            yield return Settle(Dinghy.Spawn);
            coldAt = wokeAt = -1f;
            Signal(t, "h-ready");
            yield return WaitSignal(t, "h-cold", 20f);
            yield return AutoTest.Until(() => coldAt > 0f, 2f);
            yield return AutoTest.UntilGameTime(() => rig.Lying01 >= 1f, 1f);
            float lyingBeforeArrival = rig.Lying01;
            Signal(t, "h-cold-seen");
            // Both the end of sailing (the host's clock) and the wake (its VitalsMsg) arrive here; whichever comes second, the
            // wake must be no more than half a second after the boat stopped sailing.
            float endedRt = -1f, awakeRt = -1f;
            yield return AutoTest.Until(() =>
            {
                if (endedRt < 0f && !simH.Sailing) endedRt = Time.realtimeSinceStartup;
                if (awakeRt < 0f && !vitals.IsOutCold(me) && vitals.HealthOf(me) == 5) awakeRt = Time.realtimeSinceStartup;
                return endedRt >= 0f && awakeRt >= 0f;
            }, 6f);
            float awakeAfterArrival = endedRt >= 0f && awakeRt >= 0f ? awakeRt - endedRt : float.NaN;
            bool upAtArrival = awakeRt >= 0f && !vitals.IsOutCold(me) && vitals.HealthOf(me) == 5 && vitals.HealthOf(host) == 5 && !player.OutCold;
            float arrivalUpAt = Time.time;
            yield return AutoTest.UntilGameTime(() => rig.Lying01 <= 0f, 1f);
            float lyingAfterArrival = rig.Lying01;
            yield return AutoTest.UntilGameTime(() => Time.time >= arrivalUpAt + 0.3f, 1f);
            player.Yaw = 0f;
            from = player.transform.position;
            moveFrom = Time.time;
            player.MoveInput = Vector3.forward;
            yield return AutoTest.UntilGameTime(() => Time.time >= moveFrom + 0.5f, 1.5f);
            player.MoveInput = Vector3.zero;
            float movedAfterArrival = Horizontal(player.transform.position - from);
            t.Report("arrivalAwakeAfterS", awakeAfterArrival);
            t.Report("lying01BeforeArrival", lyingBeforeArrival);
            t.Report("lying01AfterArrival", lyingAfterArrival);
            t.Report("arrivalMovedM", movedAfterArrival);
            t.Report("awakeWhenTheBoatArrives", lyingBeforeArrival >= 0.95f && endedRt >= 0f && upAtArrival && awakeAfterArrival <= 0.5f
                && lyingAfterArrival <= 0f && movedAfterArrival > 1f);
            Signal(t, "h-done");

            // ---- G: out cold when the host stops the session ----------------------------------------
            yield return WaitSignal(t, "g-stand", 20f);
            player.TeleportToDeck(Dinghy.Spawn);
            bool ended = false;
            Action<string> onEnded = _ => ended = true;
            session.SessionEnded += onEnded;
            coldAt = -1f;
            Signal(t, "g-ready");
            yield return WaitSignal(t, "g-cold", 20f);
            yield return AutoTest.Until(() => coldAt > 0f && player.OutCold, 2f);
            bool coldG = player.OutCold;
            Signal(t, "g-cold-seen");
            yield return AutoTest.Until(() => ended, 15f);
            yield return AutoTest.Until(() => !player.OutCold, 0.5f);
            t.Report("sessionEndWakesTheWindow", coldG && ended && !player.OutCold);
            session.SessionEnded -= onEnded;
            vitals.OutColdChanged -= onCold;
        }
    }
}
