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
    sealed partial class FixScenarios
    {
        // Visit 4: place 1, rail point (-1.5, 0.8, -1.2). The host stands outside the slam strip, 1.5 m from the rail point
        // (inside the sweep), 1.2 m from the nearest punch point; a sweep throws it toward the starboard bow, over open deck.
        static readonly Vector3 V4Stand = new(-0.6f, 0.1f, 0f), V4Joiner = new(0.6f, 0.1f, 2.4f);
        // Visit 5: B at place 2 (rail point (1.5, 0.8, 1.5)) punched from its bow side; A at place 3; C at place 0.
        static readonly Vector3 V5HostB = new(0.6f, 0.1f, 2.4f), V5HostSafe = new(0.3f, 0.1f, 0.8f), V5JoinerSafe = new(-0.2f, 0.1f, 1.2f);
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
            yield return AutoTest.UntilGameTime(() => arms.All.Count == 0, 3f);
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

        IEnumerator ArmJoinerVisit4(AutoTest t)
        {
            yield return WaitSignal(t, "v4-stand", 90f);
            yield return StandStill(V4Joiner, null);
            Signal(t, "v4-standing");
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
            yield return AutoTest.Until(() => Sim.SeaTime >= goneAt - 1.15f, 3f);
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
