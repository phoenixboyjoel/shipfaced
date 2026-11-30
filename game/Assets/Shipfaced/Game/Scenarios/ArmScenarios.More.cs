using System;
using System.Collections;
using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // The arm row, visits 4 and 5 (registered and begun in ArmScenarios.cs).
    //   Visit 4, place 1, 9 points (one player's): the host alone punches every 0.7 s from the moment it can be punched and
    //            never steps back of its own accord; thrown by a sweep, it walks straight back and goes on. A measurement
    //            (lonePuncherMeetsASweep): each hit's time, whether the first sweep threw it, when the arm let go.
    //   Visit 5: arm A at place 3 (13 points) and arm B at place 2 (1 point) at once. The host beats B off with one punch at
    //            4 s. A Nibbler spawned at 5.4 s goes for spot 1 (the only Cracked spot, so its pick is certain); when its rest
    //            is over and it sets off, the host puts it at the place it was walking to, so it is winding up on spot 1 when
    //            A's first sweep lands at 9 s (sweptNibblerIsThrownM, sweptNibblerIsDazed). When B leaves the host's list, the host
    //            starts arm C at place 0; the joiner, whose sea clock was put behind by a one-second hitch just before (game time
    //            steps at most a third of a second over it) and is kept there by withholding the host's snapshots until it has
    //            judged, still holds B leaving with A, and must take C (joinerTakesANewArmWhileOneLeaves).
    //   Also, at the end of visit 4: the host starts an arm X at place 3 while the lone arm is leaving and the only arm
    //            known; in both windows the leaving arm stays until its own phase is Gone (leavingArmStaysWhenThereIsRoom).
    //   Visit 6: arms E (place 0) and F (place 2, 1 point) at once, the host's snapshots withheld from the start; the joiner
    //            has a 2.5 s hitch at 3 s, so its clock is about 2.2 s behind when the host beats F off (4 s) and, when F
    //            leaves the host's list (5.5 s), starts G at place 3. The joiner, at its limit, drops F, whose end its own
    //            clock has not reached: F's slam and Ended must still be raised there (droppedArmStillEndsAndLands). At 9.6 s
    //            the host beats E off (its slam and sweep have landed; the joiner's clock is behind both) and removes E and G a
    //            moment later: E keeps its first end and its landings are flushed to it (anArmKeepsItsFirstEnd); G, whose first
    //            end is Removed, has nothing more landed in the joiner's window (removedArmLandsNothingMore).
    //   Visit 7: arm K at place 2, left alone to Done, the snapshots withheld from 19 s and a 2.5 s joiner hitch at 20 s, so
    //            the Done message reaches the joiner before its clock reaches 29.2 s (checked: the key fails if it did not);
    //            with visit 1 (unstaged) it must still raise all seven landings, the last a squeeze
    //            (joinerLandsAllSevenForAnArmLeftAlone).
    //   Visit 8, the last step of the row because it ends the voyage: arm M at place 2 with one point, in its grip after its
    //            slam. The host puts its voyage clock at its end (the tick SimSync's own step gives it on arrival, here given
    //            between two steps) and in the same frame calls HostPunch on M: refused, the point kept, no BeatenOff sent;
    //            the next physics step removes M (noPunchOnceTheBoatStopsSailing).
    sealed partial class FixScenarios
    {
        // Visit 4: place 1, rail point (-1.5, 0.8, -1.2). The host stands outside the slam strip, 1.5 m from the rail point
        // (inside the sweep), 1.2 m from the nearest punch point; a sweep throws it toward the starboard bow, over open deck.
        static readonly Vector3 V4Stand = new(-0.6f, 0.1f, 0f), V4Joiner = new(0.6f, 0.1f, 2.4f);
        // Visit 5: B at place 2 (rail point (1.5, 0.8, 1.5)) punched from its bow side; A at place 3; C at place 0.
        static readonly Vector3 V5HostB = new(0.6f, 0.1f, 2.4f), V5HostSafe = new(0.3f, 0.1f, 0.8f), V5JoinerSafe = new(-0.2f, 0.1f, 1.2f);
        // Visit 7: K at place 2 (rail point (1.5, 0.8, 1.5)); both out of its reach and strip.
        static readonly Vector3 V7Host = new(-0.6f, 0.1f, -0.8f), V7Joiner = new(-0.4f, 0.1f, -2.2f);
        const float V5NibblerSpawnAtS = 5.4f;   // its first rest (FastRest) is 3 s, so it sets off at about 8.4 s
        const float HitchSeconds = 1f;          // the joiner's stall; game time steps at most Time.maximumDeltaTime (1/3 s)

        static readonly Vector3?[] V4Layout =
        {
            null, new Vector3(-0.9f, 0.3f, 1.65f), new Vector3(-0.9f, 0.3f, 1.0f),
            new Vector3(0.3f, 0.07f, -0.9f), new Vector3(0.3f, 0.07f, -0.6f), new Vector3(0.6f, 0.12f, -0.6f),
            new Vector3(0f, 0.09f, 2.6f), new Vector3(0f, 0.09f, 2.3f), new Vector3(0f, 0.09f, 2.0f),
        };
        static readonly Vector3?[] V5Layout =
        {
            null, new Vector3(-0.9f, 0.3f, 1.65f), new Vector3(-0.9f, 0.3f, 1.0f),
            new Vector3(-1.15f, 0.07f, 2.6f), new Vector3(-1.15f, 0.07f, 2.3f), new Vector3(-1.15f, 0.12f, 0.4f),
            new Vector3(-1.15f, 0.09f, -1.75f), new Vector3(-1.15f, 0.09f, -1.45f), new Vector3(-1.15f, 0.09f, -1.1f),
        };

        static Vector3 NearestPunchPoint(int place, Vector3 body)
        {
            Vector3 best = ArmRules.PunchPoint(place, 0);
            for (int i = 1; i < ArmRules.PunchPointCount; i++)
                if (PunchRules.FlatDistance(body, ArmRules.PunchPoint(place, i)) < PunchRules.FlatDistance(body, best)) best = ArmRules.PunchPoint(place, i);
            return best;
        }

        // Walks (at a walking pace, not a teleport) to `to`.
        IEnumerator WalkBack(Vector3 to)
        {
            Vector3 from = player.transform.position;
            float seconds = Mathf.Max(0.1f, Horizontal(to - from) / PlayerController.WalkSpeed);
            for (float k = 0f; k < seconds; k += Time.deltaTime)
            {
                player.TeleportToDeck(Vector3.Lerp(from, to, k / seconds));
                yield return null;
            }
            player.TeleportToDeck(to);
        }

        static bool Knows(ArmCrew arms, ArmCrew.Arm a)
        {
            for (int i = 0; i < arms.All.Count; i++) if (arms.All[i] == a) return true;
            return false;
        }

        // ---- host ------------------------------------------------------------------------------

        IEnumerator ArmVisit4(AutoTest t, ArmCrew arms, Fists fists)
        {
            Lay(V4Layout);
            player.MoveInput = Vector3.zero;
            player.TeleportToDeck(V4Stand);
            Signal(t, "v4-stand");
            yield return WaitSignal(t, "v4-standing", 60f);
            yield return UntilLooseStill(2f);
            var arm = StartWatched(arms, 1, ArmRules.PointsFor(1));
            t.Report("visit4Started", arm != null);
            if (arm == null) { watchedArm = null; yield break; }
            t.Report("visit4MaxPoints", arm.MaxPoints);

            var hits = new List<float>();
            int accepted0 = fists.HostAccepted, knocksSeen = player.KnocksApplied;
            float knockedAt = -1f;
            yield return AutoTest.UntilGameTime(() => arms.Punchable(arm), 6f);
            while (arm.End == ArmEnd.None && ArmT < 31f)
            {
                if (player.KnocksApplied != knocksSeen)
                {
                    knocksSeen = player.KnocksApplied;
                    if (knockedAt < 0f) knockedAt = ArmT;
                    yield return FollowKnock((h, e) => { });
                    yield return WalkBack(V4Stand);   // straight back, at a walk
                    continue;
                }
                if (Time.time - lastOwnPunch >= PunchRules.GapSeconds)
                {
                    player.LookAt(NearestPunchPoint(arm.Place, player.transform.position));
                    int before = arm.Points;
                    if (PunchNow(fists) && arm.Points < before) hits.Add(ArmT);
                }
                yield return null;
            }
            float letGo = arm.End != ArmEnd.None ? arm.EndedAt - arm.StartedAt : -1f;
            for (int i = 0; i < hits.Count; i++) t.Report("loneHit" + (i + 1) + "AtS", hits[i]);
            t.Report("loneHits", hits.Count);
            t.Report("loneAccepted", fists.HostAccepted - accepted0);
            t.Report("lonePuncherKnockedAtS", knockedAt);
            t.Report("lonePuncherSweptByTheFirstSweep", knockedAt >= 8.9f && knockedAt <= 9.3f ? 1f : 0f);
            t.Report("lonePuncherEnd", (float)arm.End);
            t.Report("lonePuncherMeetsASweep", letGo);   // when it let go (BeatenOff) or was done; a measurement, no bound

            // A new arm while this one leaves and it is the only arm known: there is room, so it stays until it is Gone.
            if (arm.End != ArmEnd.None) yield return AutoTest.UntilGameTime(() => arms.TimeOf(arm) - (arm.EndedAt - arm.StartedAt) >= 0.3f, 1f);
            bool leavingAlone = arms.All.Count == 1 && Knows(arms, arm) && arms.PhaseOf(arm) == ArmPhase.Leaving;
            var x = arms.HostStartVisit(3, 1);
            float xAt = Time.time;
            yield return AutoTest.UntilGameTime(() => Time.time >= xAt + 0.5f, 1f);
            bool stays = Knows(arms, arm);
            yield return AutoTest.UntilGameTime(() => !Knows(arms, arm), 2.5f);
            int li = ArmEventIndex('L', arm.Id);
            t.Report("leavingArmStillThereAfterHalfASecond", stays);
            t.Report("leavingArmLeftInPhase", li >= 0 ? (float)armEvents[li].phase : -1f);
            t.Report("leavingArmStaysWhenThereIsRoom", x != null && leavingAlone && stays && li >= 0 && armEvents[li].phase == ArmPhase.Gone);
            arms.HostRemoveAll();
            yield return AutoTest.UntilGameTime(() => arms.All.Count == 0, 2f);
            Signal(t, "v4-done");
        }

        IEnumerator ArmVisit6(AutoTest t, ArmCrew arms, Fists fists)
        {
            Lay(V5Layout);
            player.MoveInput = Vector3.zero;
            player.TeleportToDeck(V5HostB);
            yield return UntilLooseStill(2f);
            SimSync.ScenarioWithholdSnapshots = true;   // the joiner's clock stays where its hitch leaves it
            var e = StartWatched(arms, 0, 1);
            var f = arms.HostStartVisit(2, 1);
            Signal(t, "v6-started");
            t.Report("visit6TwoArms", e != null && f != null && arms.All.Count == 2);
            if (e == null || f == null) { SimSync.ScenarioWithholdSnapshots = false; arms.HostRemoveAll(); Signal(t, "v6-done"); yield break; }
            Vector3 fPoint = ArmRules.PunchPoint(2, 2);
            yield return AutoTest.UntilGameTime(() => arms.Punchable(f), 6f);
            yield return AutoTest.UntilGameTime(() =>
            {
                if (f.End == ArmEnd.None && Time.time - lastOwnPunch >= PunchRules.GapSeconds) { player.LookAt(fPoint); PunchNow(fists); }
                return f.End != ArmEnd.None;
            }, 3f);
            t.Report("visit6FBeatenOffAtS", f.End == ArmEnd.BeatenOff ? f.EndedAt - f.StartedAt : float.NaN);
            t.Report("visit6FLandingsOnHost", f.Landed);
            Signal(t, "v6-f-landed", f.Landed.ToString(System.Globalization.CultureInfo.InvariantCulture));
            player.TeleportToDeck(V5HostSafe);
            yield return AutoTest.UntilGameTime(() => !Knows(arms, f), 4f);
            var g = arms.HostStartVisit(3, 1);
            t.Report("visit6ThirdArmStarted", g != null);
            Signal(t, "v6-g");
            // E beaten off at 9.6 s (after its sweep at 9 s, which may throw the host: it steps back in) and, a moment later,
            // E and G removed. The joiner's clock is about 2.2 s behind all of it.
            yield return AutoTest.UntilGameTime(() => ArmT >= 9.05f, 6f);
            Vector3 ePoint = ArmRules.PunchPoint(0, 2);
            player.TeleportToDeck(V2HostPunch);
            yield return AutoTest.UntilGameTime(() => ArmT >= 9.6f, 2f);
            yield return AutoTest.UntilGameTime(() =>
            {
                if (e.End == ArmEnd.None && Time.time - lastOwnPunch >= PunchRules.GapSeconds) { player.TeleportToDeck(V2HostPunch); player.LookAt(ePoint); PunchNow(fists); }
                return e.End != ArmEnd.None;
            }, 2f);
            float eBeaten = Time.time;
            t.Report("visit6EBeatenOffAtS", e.End == ArmEnd.BeatenOff ? e.EndedAt - e.StartedAt : float.NaN);
            t.Report("visit6ELandingsOnHost", e.Landed);
            t.Report("visit6GLandingsOnHost", g != null ? g.Landed : -1);
            Signal(t, "v6-e-landed", e.Landed.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Signal(t, "v6-g-landed", (g != null ? g.Landed : -1).ToString(System.Globalization.CultureInfo.InvariantCulture));
            yield return AutoTest.UntilGameTime(() => Time.time >= eBeaten + 0.2f, 1f);
            arms.HostRemoveAll();
            player.TeleportToDeck(V5HostSafe);
            yield return WaitSignal(t, "v6-joiner-done", 20f);
            SimSync.ScenarioWithholdSnapshots = false;
            Signal(t, "v6-done");
        }

        IEnumerator ArmVisit7(AutoTest t, ArmCrew arms)
        {
            Lay(V5Layout);
            player.MoveInput = Vector3.zero;
            player.TeleportToDeck(V7Host);
            Signal(t, "v7-stand");
            yield return WaitSignal(t, "v7-standing", 60f);
            yield return UntilLooseStill(2f);
            var k = StartWatched(arms, 2, ArmPoints);
            t.Report("visit7Started", k != null);
            if (k == null) { watchedArm = null; Signal(t, "v7-withheld"); Signal(t, "v7-k-landed", "-1"); yield break; }
            yield return AutoTest.UntilGameTime(() => ArmT >= 19f, 25f);
            SimSync.ScenarioWithholdSnapshots = true;
            Signal(t, "v7-withheld");
            yield return AutoTest.UntilGameTime(() => k.End != ArmEnd.None && !Knows(arms, k), 15f);
            t.Report("visit7End", (float)k.End);
            t.Report("visit7LandingsOnHost", k.Landed);
            Signal(t, "v7-k-landed", k.Landed.ToString(System.Globalization.CultureInfo.InvariantCulture));
            yield return WaitSignal(t, "v7-joiner-done", 20f);
            SimSync.ScenarioWithholdSnapshots = false;
        }

        // The voyage ends with an arm in its grip, and a punch at that arm in the same frame (before the physics step that
        // removes it) is refused. With its one point, a punch let through would beat it off.
        IEnumerator ArmVisit8(AutoTest t, ArmCrew arms, SimSync sim)
        {
            player.MoveInput = Vector3.zero;
            player.TeleportToDeck(V7Host);
            yield return UntilLooseStill(2f);
            var m = StartWatched(arms, 2, 1);
            t.Report("visit8Started", m != null);
            if (m == null) { t.Report("noPunchOnceTheBoatStopsSailing", false); yield break; }
            yield return AutoTest.UntilGameTime(() => LandingIndex(ArmEventKind.Slam, 0) >= 0 && arms.Punchable(m), 6f);
            bool inGrip = LandingIndex(ArmEventKind.Slam, 0) >= 0 && arms.Punchable(m) && arms.PhaseOf(m) == ArmPhase.Grip && sim.Sailing && m.Points == 1;
            int msgs0 = armMsgs, beaten0 = armBeatenOffMsgs;
            float endedAtS = ArmT;
            sim.Clock.Tick(VoyageClock.Seconds, false);   // arrived, now; no yield from here to the punch
            bool stopped = !sim.Sailing && sim.Clock.Phase == VoyagePhase.Arrived;
            bool punched = arms.HostPunch(m.Id);
            int pointsAfterPunch = m.Points;
            ArmEnd endAfterPunch = m.End;
            bool knownAfterPunch = Knows(arms, m);
            yield return new WaitForFixedUpdate();        // the next physics step: off Sailing, every arm is removed
            ArmEnd endAfterStep = m.End;
            bool goneAfterStep = !Knows(arms, m);
            yield return AutoTest.Until(() => armMsgs > msgs0, 2f);   // the host hears its own Removed (any BeatenOff came before it)
            yield return AutoTest.UntilGameTime(() => false, 0.3f);
            t.Report("visit8InItsGrip", inGrip);
            t.Report("visit8VoyageEndedAtS", endedAtS);
            t.Report("visit8PunchLetThrough", punched ? 1f : 0f);
            t.Report("visit8PointsAfterPunch", pointsAfterPunch);
            t.Report("visit8EndAfterPunch", (float)endAfterPunch);
            t.Report("visit8EndAfterNextStep", (float)endAfterStep);
            t.Report("visit8ArmMsgs", armMsgs - msgs0);
            t.Report("visit8BeatenOffMsgs", armBeatenOffMsgs - beaten0);
            t.Report("noPunchOnceTheBoatStopsSailing", inGrip && stopped && !punched && pointsAfterPunch == 1 && endAfterPunch == ArmEnd.None
                && knownAfterPunch && endAfterStep == ArmEnd.Removed && goneAfterStep && m.Points == 1 && armBeatenOffMsgs == beaten0);
        }

        IEnumerator ArmVisit5(AutoTest t, ArmCrew arms, Fists fists, SimSync sim, NibblerCrew crew)
        {
            Lay(V5Layout);
            player.MoveInput = Vector3.zero;
            player.TeleportToDeck(V5HostB);
            Signal(t, "v5-stand");
            yield return WaitSignal(t, "v5-standing", 60f);
            yield return UntilLooseStill(2f);
            if (SiteOf(1).State == HoleState.Intact && SiteOf(1).Fix == FixKind.None) sim.HostHit(1);
            int cracked = 0;
            for (int i = 0; i < sim.Hull.Sites.Count; i++) if (SiteOf(i).State == HoleState.Cracked && SiteOf(i).Fix == FixKind.None) cracked++;
            t.Report("visit5OnlySpot1Cracked", cracked == 1 && SiteOf(1).State == HoleState.Cracked);
            NibblerCrew.FastRest = true;
            var a = StartWatched(arms, 3, ArmPoints);
            var b = arms.HostStartVisit(2, 1);
            t.Report("visit5TwoArms", a != null && b != null && arms.All.Count == 2);
            if (a == null || b == null) { NibblerCrew.FastRest = false; arms.HostRemoveAll(); watchedArm = null; Signal(t, "v5-done"); yield break; }

            // B: one punch at 4 s.
            Vector3 bPoint = ArmRules.PunchPoint(2, 2);
            yield return AutoTest.UntilGameTime(() => arms.Punchable(b), 6f);
            yield return AutoTest.UntilGameTime(() =>
            {
                if (b.End == ArmEnd.None && Time.time - lastOwnPunch >= PunchRules.GapSeconds) { player.LookAt(bPoint); PunchNow(fists); }
                return b.End != ArmEnd.None;
            }, 3f);
            t.Report("visit5SecondArmBeatenOffAtS", b.End == ArmEnd.BeatenOff ? b.EndedAt - b.StartedAt : float.NaN);
            player.TeleportToDeck(V5HostSafe);
            // No hull snapshots (they carry the sea clock) until the joiner has judged C: a joiner whose snapshots are late
            // keeps the clock its hitch left it with, behind the host's (SimSync.ScenarioWithholdSnapshots, the test seam).
            SimSync.ScenarioWithholdSnapshots = true;
            t.StartCoroutine(ReleaseSnapshotsOn(t, "v5-joiner-done", 10f));

            // The Nibbler, on its own schedule.
            Nibbler s = null;
            t.StartCoroutine(SpawnNibblerAt(crew, n => s = n));

            // C, the moment B leaves this window's list.
            yield return AutoTest.UntilGameTime(() => !Knows(arms, b), 4f);
            var c = arms.HostStartVisit(0, ArmPoints);
            Signal(t, "v5-c", Ticks());
            t.Report("visit5ThirdArmAtS", ArmT);
            t.Report("visit5ThirdArmStarted", c != null && arms.All.Count == 2);

            // The Nibbler sets off for spot 1; the host puts it where it was walking to, so it winds up there.
            yield return AutoTest.UntilGameTime(() => s != null && s.Phase == NibblerPhase.Walking, 6f);
            bool walking = s != null && s.Phase == NibblerPhase.Walking && s.TargetSite == 1;
            t.Report("visit5NibblerSetOffAtS", ArmT);
            Vector3 flat = new Vector3(Dinghy.HoleSites[1].x, 0f, Dinghy.HoleSites[1].z);
            flat -= flat.normalized * 0.3f;   // a floor site's stand point (Nibbler.StandPoint)
            if (walking) PutDown(s.Prop, new Vector3(flat.x, Nibbler.Height * 0.5f + 0.01f, flat.z));
            yield return AutoTest.UntilGameTime(() => s != null && s.Phase == NibblerPhase.WindUp, 1f);
            bool windingUp = s != null && s.Phase == NibblerPhase.WindUp && s.TargetSite == 1;
            float windStart = Time.time;
            int punches0 = s != null ? s.Punches : -1, knocked0 = s != null ? s.TimesKnocked : -1;
            HoleState spot1 = SiteOf(1).State;
            FixKind fix1 = SiteOf(1).Fix;
            Vector3 stood = s != null ? s.Prop.Body.position : Vector3.zero;
            NibblerPhase atSweep = s != null ? s.Phase : NibblerPhase.Hiding;
            yield return AutoTest.UntilGameTime(() =>
            {
                if (LandingIndex(ArmEventKind.Sweep, 0) >= 0) return true;
                if (s != null) { stood = s.Prop.Body.position; atSweep = s.Phase; }
                return false;
            }, 4f);
            float sweptAt = Time.time;
            bool swept = LandingIndex(ArmEventKind.Sweep, 0) >= 0;
            float fromRail = PunchRules.FlatDistance(stood, ArmRules.RailPoint(3));
            yield return AutoTest.UntilGameTime(() => Time.time >= sweptAt + 0.3f, 1f);
            bool dazed = s != null && s.Dazed;
            yield return AutoTest.UntilGameTime(() => Time.time >= sweptAt + 1f, 1f);
            Vector3 at = s != null ? s.Prop.Body.position : Vector3.zero;
            float moved = s != null ? Horizontal(at - stood) : float.NaN;
            bool landed = s != null && ((s.Prop.Mode == PropMode.Free && Dinghy.InFootprint(at)) || s.Prop.Mode == PropMode.Floating);
            int knocks = s != null ? s.TimesKnocked - knocked0 : -1;
            yield return AutoTest.UntilGameTime(() => Time.time >= windStart + 3f, 3f);
            bool noPunch = s != null && s.Punches == punches0 && SiteOf(1).State == spot1 && SiteOf(1).Fix == fix1;
            t.Report("sweptNibblerWasWindingUp", windingUp && atSweep == NibblerPhase.WindUp);
            t.Report("sweptNibblerFromRailM", fromRail);
            t.Report("sweptNibblerMovedM", moved);
            t.Report("sweptNibblerTimesKnocked", knocks);
            t.Report("sweptNibblerIsThrownM", swept && landed && moved >= 1f && knocks == 1);
            t.Report("sweptNibblerIsDazed", swept && dazed && (atSweep != NibblerPhase.WindUp || noPunch));

            yield return WaitSignal(t, "v5-joiner-done", 15f);
            SimSync.ScenarioWithholdSnapshots = false;
            arms.HostRemoveAll();
            crew.HostSpawn(0);
            NibblerCrew.FastRest = false;
            Signal(t, "v5-done");
        }

        static IEnumerator ReleaseSnapshotsOn(AutoTest t, string signal, float timeout)
        {
            yield return WaitSignal(t, signal, timeout);
            SimSync.ScenarioWithholdSnapshots = false;
        }

        IEnumerator SpawnNibblerAt(NibblerCrew crew, Action<Nibbler> spawned)
        {
            yield return AutoTest.UntilGameTime(() => ArmT >= V5NibblerSpawnAtS, 4f);
            crew.HostSpawn(1, 1);
            yield return null;
            spawned(TheNibbler());
        }

        // ---- joiner ----------------------------------------------------------------------------

        IEnumerator ArmJoinerVisit4(AutoTest t, ArmCrew arms)
        {
            yield return WaitSignal(t, "v4-stand", 90f);
            yield return StandStill(V4Joiner, null);
            Signal(t, "v4-standing");
            ArmCrew.Arm a4 = null, x = null;
            yield return AutoTest.Until(() => (a4 = FindArm(arms, 1, -1)) != null, 30f);
            if (a4 != null) yield return AutoTest.Until(() => a4.End != ArmEnd.None, 40f);
            bool alone = false;
            if (a4 != null)
                yield return AutoTest.Until(() =>
                {
                    x = FindArm(arms, 3, -1);
                    if (x == null) alone = arms.All.Count == 1 && Knows(arms, a4) && arms.PhaseOf(a4) == ArmPhase.Leaving;
                    return x != null;
                }, 5f);
            bool stays = false;
            int li = -1;
            if (x != null)
            {
                float seen = Time.time;
                yield return AutoTest.UntilGameTime(() => Time.time >= seen + 0.5f, 1f);
                stays = Knows(arms, a4);
                yield return AutoTest.UntilGameTime(() => !Knows(arms, a4), 2.5f);
                li = ArmEventIndex('L', a4.Id);
            }
            t.Report("joinerLeavingArmStillThereAfterHalfASecond", stays);
            t.Report("joinerLeavingArmLeftInPhase", li >= 0 ? (float)armEvents[li].phase : -1f);
            t.Report("leavingArmStaysWhenThereIsRoom", x != null && alone && stays && li >= 0 && armEvents[li].phase == ArmPhase.Gone);
            yield return WaitSignal(t, "v4-done", 20f);
        }

        IEnumerator ArmJoinerVisit6(AutoTest t, ArmCrew arms)
        {
            yield return WaitSignal(t, "v6-started", 90f);
            ArmCrew.Arm f = null, g = null;
            yield return AutoTest.Until(() => (f = FindArm(arms, 2, -1)) != null, 5f);
            if (f == null) { t.Report("droppedArmStillEndsAndLands", false); Signal(t, "v6-joiner-done"); yield break; }
            // A 2.5 s hitch at 3 s: game time steps at most a third of a second over it, and with the snapshots withheld the clock
            // stays about 2.2 s behind; F's end (4 s, the host's word) arrives before this window's clock reaches it.
            yield return AutoTest.UntilGameTime(() => Sim.SeaTime >= f.StartedAt + 3f, 5f);   // at most 3 s of the sea clock away
            System.Threading.Thread.Sleep(2500);
            float shortOfEnd = float.NaN;
            int leftAt = -1;
            ArmCrew.Arm fRef = f;
            Action<ArmCrew.Arm> onLeft = a =>
            {
                if (a != fRef) return;
                float endT = a.End != ArmEnd.None ? a.EndedAt - a.StartedAt : ArmTimeline.LetGoAt;
                shortOfEnd = endT - arms.TimeOf(a);
            };
            arms.Left += onLeft;
            yield return AutoTest.Until(() => (g = FindArm(arms, 3, -1)) != null, 6f);
            arms.Left -= onLeft;
            leftAt = ArmEventIndex('L', f.Id);
            bool droppedForG = g != null && leftAt >= 0 && leftAt + 1 < armEvents.Count && armEvents[leftAt + 1].kind == 'S' && armEvents[leftAt + 1].id == g.Id;
            yield return WaitSignal(t, "v6-f-landed", 5f);
            int hostLanded = int.TryParse(SignalText(t, "v6-f-landed"), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int hl) ? hl : -1;
            int ended = ArmEventIndex('E', f.Id);
            int landed = ArmEventCount('D', f.Id);
            t.Report("joinerDroppedArmForTheNewOne", droppedForG);
            t.Report("joinerDroppedArmClockShortOfItsEndS", shortOfEnd);
            t.Report("joinerDroppedArmLandings", landed);
            t.Report("hostDroppedArmLandings", hostLanded);
            t.Report("droppedArmStillEndsAndLands", droppedForG && shortOfEnd > 0f && ended >= 0 && ended < leftAt && landed == hostLanded && hostLanded >= 0);

            // E beaten off then removed, G removed, with this window's clock about 2.2 s behind.
            ArmCrew.Arm e = FindArm(arms, 0, -1);
            int prevG = 0, extraG = -1, eBefore = 0, eBeforeLeft = -1;
            float gClockAtLeft = float.NaN;
            ArmCrew.Arm gRef = g;
            Action<ArmCrew.Arm> onLeft2 = a =>
            {
                if (a == gRef) { extraG = ArmEventCount('D', a.Id) - prevG; gClockAtLeft = arms.TimeOf(a); }
                if (a == e) eBeforeLeft = eBefore;
            };
            arms.Left += onLeft2;
            yield return AutoTest.Until(() =>
            {
                if (gRef != null) prevG = ArmEventCount('D', gRef.Id);
                if (e != null) eBefore = ArmEventCount('D', e.Id);
                return (gRef == null || !Knows(arms, gRef)) && (e == null || !Knows(arms, e));
            }, 20f);
            arms.Left -= onLeft2;
            yield return WaitSignal(t, "v6-g-landed", 5f);
            int hostE = int.TryParse(SignalText(t, "v6-e-landed"), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int he) ? he : -1;
            int hostG = int.TryParse(SignalText(t, "v6-g-landed"), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int hg) ? hg : -1;
            bool gOk = gRef != null && ArmEventCount('E', gRef.Id) == 1 && ArmEventCount('L', gRef.Id) == 1
                && ArmEventIndex('E', gRef.Id) < ArmEventIndex('L', gRef.Id);
            t.Report("joinerRemovedArmLandingsBeforeRemoval", prevG);
            t.Report("hostRemovedArmLandings", hostG);
            t.Report("joinerRemovedArmClockAtRemovalS", gClockAtLeft);
            t.Report("joinerRemovedArmLandingsAfterRemoval", extraG);
            t.Report("removedArmLandsNothingMore", gOk && extraG == 0 && prevG < hostG);   // behind: a flush would have raised one
            int eLanded = e != null ? ArmEventCount('D', e.Id) : -1;
            ArmEnd eEnd = e != null && armEndAtLeft.TryGetValue(e.Id, out ArmEnd ee) ? ee : ArmEnd.None;
            t.Report("joinerFirstEndArmLandingsBeforeLeaving", eBeforeLeft);
            t.Report("joinerFirstEndArmLandings", eLanded);
            t.Report("hostFirstEndArmLandings", hostE);
            t.Report("joinerFirstEndArmEnd", (float)eEnd);
            t.Report("anArmKeepsItsFirstEnd", e != null && eEnd == ArmEnd.BeatenOff && eLanded == hostE && hostE >= 0 && eBeforeLeft < hostE);
            Signal(t, "v6-joiner-done");
            yield return WaitSignal(t, "v6-done", 30f);
        }

        // Visit 7 and the visit-1 half: every landing of an arm left alone, the last a squeeze, as many as the host's.
        IEnumerator ArmJoinerVisit7(AutoTest t, ArmCrew arms)
        {
            yield return WaitSignal(t, "v7-stand", 90f);
            yield return StandStill(V7Joiner, null);
            Signal(t, "v7-standing");
            ArmCrew.Arm k = null;
            yield return AutoTest.Until(() => (k = FindArm(arms, 2, -1)) != null, 30f);
            yield return WaitSignal(t, "v7-withheld", 40f);
            float doneSeenAt = float.NaN;   // this window's clock for K when the Done message was first seen here
            if (k != null)
            {
                yield return AutoTest.UntilGameTime(() => Sim.SeaTime >= k.StartedAt + 20f, 5f);   // about 1 s of the sea clock away
                System.Threading.Thread.Sleep(2500);   // with the snapshots withheld, this clock stays about 2.2 s behind
                // K leaves by this window's own clock, 30.7 s into it and about 10.5 s of game time from here.
                yield return AutoTest.UntilGameTime(() =>
                {
                    if (float.IsNaN(doneSeenAt) && k.End == ArmEnd.Done) doneSeenAt = arms.TimeOf(k);
                    return !Knows(arms, k);
                }, 15f);
                t.Report("joinerClockWhenDoneArrivedS", doneSeenAt);   // under 29.2: the end was known before the last squeeze's time
            }
            // The staging took: the end was known here before this clock reached the last squeeze. Without that, visit 7 goes
            // the way visit 1 does and proves nothing more.
            bool staged = !float.IsNaN(doneSeenAt) && doneSeenAt < ArmTimeline.LetGoAt;
            yield return WaitSignal(t, "v7-k-landed", 10f);
            int hostK = int.TryParse(SignalText(t, "v7-k-landed"), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int hk) ? hk : -1;
            int hostV1 = int.TryParse(SignalText(t, "v1-landed"), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int h1) ? h1 : -1;
            ArmCrew.Arm a1 = joinerVisit1Arm;
            int v1 = a1 != null ? ArmEventCount('D', a1.Id) : -1, v7 = k != null ? ArmEventCount('D', k.Id) : -1;
            bool v1Ok = a1 != null && v1 == 7 && LastLandingKind(a1.Id) == ArmEventKind.Squeeze && v1 == hostV1;
            bool v7Ok = k != null && v7 == 7 && LastLandingKind(k.Id) == ArmEventKind.Squeeze && v7 == hostK;
            t.Report("joinerVisit1Landings", v1);
            t.Report("hostVisit1Landings", hostV1);
            t.Report("joinerVisit7Landings", v7);
            t.Report("hostVisit7Landings", hostK);
            // The float check: would subtraction have fallen short of 29.2 for these arms' own start times?
            if (a1 != null)
            {
                float end1 = a1.StartedAt + ArmTimeline.LetGoAt, len1 = end1 - a1.StartedAt;
                t.Report("visit1StartedAt", a1.StartedAt);
                t.Report("visit1LengthBySubtractionS", len1);
                t.Report("visit1SubtractionFallsShort", len1 < ArmTimeline.LetGoAt ? 1f : 0f);
                t.Report("visit1ReceivedLengthFallsShort", a1.EndedAt - a1.StartedAt < ArmTimeline.LetGoAt ? 1f : 0f);
            }
            if (k != null)
            {
                float end7 = k.StartedAt + ArmTimeline.LetGoAt, len7 = end7 - k.StartedAt;
                t.Report("visit7StartedAt", k.StartedAt);
                t.Report("visit7SubtractionFallsShort", len7 < ArmTimeline.LetGoAt ? 1f : 0f);
            }
            t.Report("joinerLandsAllSevenForAnArmLeftAlone", v1Ok && v7Ok && staged);
            Signal(t, "v7-joiner-done");
        }

        IEnumerator ArmJoinerVisit5(AutoTest t, ArmCrew arms, int afterId)
        {
            yield return WaitSignal(t, "v5-stand", 90f);
            yield return StandStill(V5JoinerSafe, null);
            Signal(t, "v5-standing");
            ArmCrew.Arm b = null;
            yield return AutoTest.Until(() => (b = FindArm(arms, 2, afterId)) != null, 30f);
            if (b != null) yield return AutoTest.Until(() => b.End == ArmEnd.BeatenOff, 15f);
            if (b == null || b.End != ArmEnd.BeatenOff)
            {
                t.Report("joinerTakesANewArmWhileOneLeaves", false);
                Signal(t, "v5-joiner-done");
                yield break;
            }
            // A hitch just before B goes by the host's clock: this window's game time steps at most a third of a second over it,
            // so its sea clock falls about 0.67 s behind and eases back at SimSync's rate; its copy of B is still leaving when
            // the host, which has already dropped B, starts C.
            float goneAt = b.EndedAt + ArmTimeline.LeaveSeconds;
            yield return AutoTest.UntilGameTime(() => Sim.SeaTime >= goneAt - 1.15f, 3f);   // at most 0.35 s of the sea clock away
            float ageAtHitch = Sim.SeaTime - b.EndedAt;
            System.Threading.Thread.Sleep((int)(HitchSeconds * 1000f));
            yield return null;
            float ageAfterHitch = Sim.SeaTime - b.EndedAt;
            long wokeWall = DateTime.UtcNow.Ticks, bGoneWall = 0;
            float ageAtNew = float.NaN;
            int countPrev = 0;
            bool bPrev = false;
            ArmPhase bPhasePrev = ArmPhase.Gone;
            long seenWall = 0;
            bool before = false;
            ArmCrew.Arm c = null;
            yield return AutoTest.Until(() =>
            {
                c = FindArm(arms, 0, -1);
                if (c != null)
                {
                    seenWall = DateTime.UtcNow.Ticks;
                    ageAtNew = Sim.SeaTime - b.EndedAt;
                    before = bPrev && countPrev == 2 && bPhasePrev == ArmPhase.Leaving;
                    return true;
                }
                bPrev = Knows(arms, b);
                if (!bPrev && bGoneWall == 0) bGoneWall = DateTime.UtcNow.Ticks;
                countPrev = arms.All.Count;
                bPhasePrev = bPrev ? arms.PhaseOf(b) : ArmPhase.Gone;
                return false;
            }, 5f);
            yield return WaitSignal(t, "v5-c", 5f);
            long hostWall = SignalTicks(t, "v5-c");
            float lag = c != null && hostWall > 0 ? (seenWall - hostWall) / (float)TimeSpan.TicksPerSecond : float.NaN;
            t.Report("joinerArmsKnownBeforeNewArm", countPrev);
            t.Report("joinerLeavingArmAgeAtHitchS", ageAtHitch);
            t.Report("joinerLeavingArmAgeAfterHitchS", ageAfterHitch);
            t.Report("joinerLeavingArmAgeAtNewArmS", ageAtNew);
            t.Report("joinerLeavingArmDroppedAfterWakeS", bGoneWall > 0 ? (bGoneWall - wokeWall) / (float)TimeSpan.TicksPerSecond : -1f);
            t.Report("joinerNewArmAfterWakeS", seenWall > 0 ? (seenWall - wokeWall) / (float)TimeSpan.TicksPerSecond : -1f);
            t.Report("joinerHeldTheLeavingArm", before ? 1f : 0f);
            t.Report("joinerNewArmAfterS", lag);
            t.Report("joinerTakesANewArmWhileOneLeaves", c != null && before && lag >= 0f && lag <= 0.5f);
            Signal(t, "v5-joiner-done");
            yield return WaitSignal(t, "v5-done", 30f);
        }
    }
}
