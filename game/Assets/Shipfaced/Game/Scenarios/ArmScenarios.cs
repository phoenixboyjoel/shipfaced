using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // Fists and the arm, stage 1: the arm's logic and net (ArmCrew), in the dinghy scene, paired. Sea calm, under way, bilge kept
    // dry, no Nibblers except where a step spawns one. Times are seconds since HostStartVisit on the host's game clock.
    //   Visit 1, place 1 (port aft, spot 2), 13 points, nobody punches: the slam throws the host standing in its strip and scatters
    //            a bung laid there; the sweeps knock the joiner at 1.8 m and at 2.0 m, not the host at 2.5 m, and not the joiner
    //            swimming within reach; three squeezes take spot 2 from Intact to Large; it lets go.
    //   Visit 2, place 0 (port fore, spot 0): a Nibbler jammed into spot 0 (opened to Small) is knocked out by the first squeeze,
    //            which the jam soaks; the joiner tapes spot 0 between the second sweep and the second squeeze, and that squeeze
    //            takes the tape; the host (twelve) and the joiner (one) punch it off (13 points) at about 24 s, 1 s before the
    //            third sweep and 5 s before the third squeeze; a punch sent after it let go does nothing.
    //   Visit 3, place 3 (starboard aft, spot 1): not punchable in the warning; a second arm at its place refused; a far punch
    //            refused; offered as a target from the far rail (beyond its sweep) as from inside it, and a punch from the far
    //            rail takes a point; beaten off by both (13 points, the host from the far rail) before the first squeeze.
    //   Visit 4, place 1, 9 points (ArmScenarios.More.cs): the host alone punches from 4 s and never steps back.
    //   Visit 5 (ArmScenarios.More.cs): two arms at once; a swept Nibbler in a wind-up is thrown and dazed; a joiner whose
    //            sea clock lags takes a new arm while its copy of an ended one is still leaving.
    //   Visits 6 to 8 (ArmScenarios.More.cs): a lagging joiner's dropped, removed and left-alone arms; last, the voyage ends
    //            with an arm in its grip and a punch in that frame is refused.
    // Before each visit the host lays the loose props out of the slam strip, the sweeps' reach, the knocks' paths and the punch
    // cones (they are host-simulated, so only it can move them), apart from the two bungs visit 1 measures.
    sealed partial class FixScenarios
    {
        static void RegisterArm(Func<FixScenarios> get)
        {
            AutoTest.Register("arm", Scene, t => get().ArmRun(t));
            AutoTest.Register("arm-look", Scene, t => get().ArmLook(t));   // in ArmScenarios.Look.cs
            AutoTest.Register("arm-plan", Scene, t => get().ArmPlanRun(t));   // in ArmScenarios.Plan.cs
        }

        static int ArmPoints => ArmRules.PointsFor(2);   // 13: two players aboard
        const int BungIndex = 6;   // loose props 6 to 8 are the bungs
        const float PhaseMatchS = 0.3f;

        // Visit 1: place 1, rail point (-1.5, 0.8, -1.2), slam strip x in [-1.5, 0], z in [-1.6, -0.8].
        static readonly Vector3 V1HostStrip = new(-0.5f, 0.1f, -1.1f);    // in the strip, bowward of its centre line: thrown +z
        static readonly Vector3 V1Joiner = new(-1.0f, 0.1f, 0.55f);       // 1.82 m from the rail point, outside the strip
        static readonly Vector3 V1JoinerAt2 = new(-1.0f, 0.1f, 0.736f);   // 2.0 m from the rail point
        static readonly Vector3 V1HostOut = new(0f, 0.1f, 0.8f);          // 2.5 m from the rail point
        static readonly Vector3 V1Swim = new(-2.3f, 0.1f, -0.2f);         // in the sea, 1.1 m from the rail point (flat)
        static readonly Vector3 V1JoinerAfter = new(0f, 0.1f, -0.6f);
        // Visit 2: place 0, rail point (-1.5, 0.8, 1.9). Everything aft of z = -0.3 is out of its sweep.
        static readonly Vector3 V2HostPunch = new(-0.6f, 0.1f, 2.6f), V2HostSafe = new(-0.6f, 0.1f, -0.9f);
        static readonly Vector3 V2JoinerSafe = new(0f, 0.1f, -0.6f), V2JoinerPunch = new(-0.4f, 0.1f, 0.6f);
        static readonly Vector3 V2TapeDropLook = new(0.6f, 0f, 0.4f);   // the tape lands off the joiner's punch cone and spots
        // Visit 3: place 3, rail point (1.5, 0.8, -1.9).
        static readonly Vector3 V3HostLie = new(0.6f, 0.1f, -1.9f);
        static readonly Vector3 V3FarRail = new(-1.1f, 0.1f, -1.9f), V3InSweep = new(-0.6f, 0.1f, -1.9f);
        static readonly Vector3 V3JoinerFar = new(-1.0f, 0.1f, 2.5f), V3JoinerPunch = new(0.9f, 0.1f, -0.9f);

        // Where each loose prop lies for a visit, by loose index (null: its spawn). 0-2 crates, 3-4 tape rolls, 5 paste tub,
        // 6-8 bungs, 9-11 planks, 12-13 buckets, 14 the harpoon.
        static readonly Vector3?[] V1Layout =
        {
            new Vector3(0.9f, 0.3f, 0.9f), null, null,
            new Vector3(0.3f, 0.07f, 1.45f), new Vector3(0.3f, 0.07f, 1.75f), new Vector3(0.6f, 0.12f, 0.3f),
            new Vector3(-1.0f, 0.09f, -1.45f),   // in the slam strip
            new Vector3(-1.3f, 0.09f, 1.05f),    // 2.5 m further along the rail, outside the scatter and the sweep
            new Vector3(0.3f, 0.09f, 1.15f),
        };
        static readonly Vector3?[] V2Layout =
        {
            new Vector3(0.9f, 0.3f, 0.9f), new Vector3(0.9f, 0.3f, 2.3f), null,
            null, null, null,
            new Vector3(-0.3f, 0.09f, -1.6f), new Vector3(0f, 0.09f, -1.6f), new Vector3(0.3f, 0.09f, -1.6f),
        };
        static readonly Vector3?[] V3Layout =
        {
            new Vector3(0.9f, 0.3f, 0.9f), null, null,
            new Vector3(0.3f, 0.07f, 1.45f), new Vector3(0.3f, 0.07f, 1.75f), new Vector3(0.6f, 0.12f, 0.3f),
            new Vector3(-0.2f, 0.09f, 0.3f), new Vector3(-0.2f, 0.09f, 0.6f), new Vector3(-0.2f, 0.09f, 0.9f),
            new Vector3(-1.15f, 0.045f, -0.2f), new Vector3(-0.85f, 0.045f, -0.2f), new Vector3(-0.55f, 0.045f, -0.2f),
            null, null,
            new Vector3(1.33f, 0.04f, 0.9f),
        };

        struct ArmLanding
        {
            public ArmEventKind Kind;
            public float At;
            public int KnocksAfter;
            public long Wall;
            public bool JoinerSwimming;
            public float JoinerFromRailM;
        }

        struct PhaseMark { public int Id; public ArmPhase Phase; public long Wall; }

        readonly List<ArmLanding> armLandings = new List<ArmLanding>();
        readonly List<(int site, float at, HoleState state)> armSites = new List<(int, float, HoleState)>();
        readonly List<PhaseMark> phaseMarks = new List<PhaseMark>();
        ArmCrew.Arm watchedArm;
        float armT0;
        int armKnocksAtStart, armJoiner = -1, armMsgs, armBeatenOffMsgs;
        bool armMsgHooked, recordingPhases;
        // Every arm event this window raised in the row, in order: S Started, F Flinched, D Landed, E Ended, L Left (the arm's
        // phase by this window's clock when it was raised).
        readonly List<(char kind, int id, ArmPhase phase)> armEvents = new List<(char, int, ArmPhase)>();
        readonly List<(int id, ArmEventKind kind)> armLandingKinds = new List<(int, ArmEventKind)>();   // each Landed, in order
        readonly Dictionary<int, ArmEnd> armEndAtLeft = new Dictionary<int, ArmEnd>();                // End when Left was raised
        ArmCrew.Arm joinerVisit1Arm;

        IEnumerator ArmRun(AutoTest t)
        {
            var arms = ArmCrew.Instance;
            var fists = Fists.Local;
            t.Report("hasArmsAndFists", arms != null && fists != null);
            if (arms == null || fists == null) yield break;
            if (!armMsgHooked)
            {
                armMsgHooked = true;
                // Every ArmStateMsg this window hears (the host's own included), and those of them that say BeatenOff.
                session.OnClient<ArmStateMsg>(m => { armMsgs++; if (m.End == (byte)ArmEnd.BeatenOff) armBeatenOffMsgs++; });
            }
            lastOwnPunch = float.NegativeInfinity;
            phaseMarks.Clear();
            recordingPhases = true;
            t.StartCoroutine(RecordPhases(arms));
            armEvents.Clear();
            armLandingKinds.Clear();
            armEndAtLeft.Clear();
            Action<ArmCrew.Arm> onStarted = a => armEvents.Add(('S', a.Id, arms.PhaseOf(a)));
            Action<ArmCrew.Arm> onFlinched = a => armEvents.Add(('F', a.Id, arms.PhaseOf(a)));
            Action<ArmCrew.Arm> onEnded = a => armEvents.Add(('E', a.Id, arms.PhaseOf(a)));
            Action<ArmCrew.Arm> onLeft = a => { armEvents.Add(('L', a.Id, arms.PhaseOf(a))); armEndAtLeft[a.Id] = a.End; };
            Action<ArmCrew.Arm, ArmEventKind> onLanding = (a, k) => { armEvents.Add(('D', a.Id, arms.PhaseOf(a))); armLandingKinds.Add((a.Id, k)); };
            arms.Started += onStarted;
            arms.Flinched += onFlinched;
            arms.Ended += onEnded;
            arms.Left += onLeft;
            arms.Landed += onLanding;
            if (t.IsHost) yield return ArmHost(t, arms, fists); else yield return ArmJoiner(t, arms, fists);
            arms.Started -= onStarted;
            arms.Flinched -= onFlinched;
            arms.Ended -= onEnded;
            arms.Left -= onLeft;
            arms.Landed -= onLanding;
            recordingPhases = false;
            watchedArm = null;
        }

        // The index in armEvents of the first event of `kind` for arm `id`, or -1.
        int ArmEventIndex(char kind, int id)
        {
            for (int i = 0; i < armEvents.Count; i++) if (armEvents[i].kind == kind && armEvents[i].id == id) return i;
            return -1;
        }

        int ArmEventCount(char kind, int id)
        {
            int n = 0;
            foreach (var e in armEvents) if (e.kind == kind && e.id == id) n++;
            return n;
        }

        // The kind of the last Landed raised for arm `id`, or null.
        ArmEventKind? LastLandingKind(int id)
        {
            for (int i = armLandingKinds.Count - 1; i >= 0; i--) if (armLandingKinds[i].id == id) return armLandingKinds[i].kind;
            return null;
        }

        // Every window, at the end of the row: one Left for every Started, one Ended for every arm and before its Left, and no
        // Landed or Flinched after Ended. (Only a session ending raises Left with no Ended, and no step of this row ends the
        // session before this is judged, so an arm that left with no Ended fails it.)
        void ReportAnnounced(AutoTest t)
        {
            var ids = new List<int>();
            int started = 0, left = 0, noEnded = 0;
            foreach (var e in armEvents)
            {
                if (e.kind == 'S') { started++; if (!ids.Contains(e.id)) ids.Add(e.id); }
                if (e.kind == 'L') left++;
            }
            bool ok = started > 0 && started == left;
            foreach (int id in ids)
            {
                int s0 = ArmEventIndex('S', id), l0 = ArmEventIndex('L', id), e0 = ArmEventIndex('E', id);
                if (ArmEventCount('S', id) != 1 || ArmEventCount('L', id) != 1 || ArmEventCount('E', id) != 1 || l0 < s0) ok = false;
                if (e0 < 0) noEnded++;
                if (e0 > l0 || e0 < s0) ok = false;   // Ended after Started and before Left; none at all (-1) fails here too
                for (int i = e0 + 1; i < armEvents.Count && e0 >= 0; i++)
                    if (armEvents[i].id == id && (armEvents[i].kind == 'D' || armEvents[i].kind == 'F')) ok = false;   // nothing lands after its end
                for (int i = l0 + 1; i < armEvents.Count && l0 >= 0; i++) if (armEvents[i].id == id) ok = false;   // nothing after Left
            }
            t.Report("armsStarted", started);
            t.Report("armsLeft", left);
            t.Report("armsWithNoEnded", noEnded);
            t.Report("everyArmThatLeftWasAnnounced", ok);
        }

        // Every window: each change of PhaseOf for each arm it knows, with the wall time, and Gone when an arm leaves All.
        IEnumerator RecordPhases(ArmCrew arms)
        {
            var last = new Dictionary<int, ArmPhase>();
            var now = new HashSet<int>();
            var gone = new List<int>();
            while (recordingPhases)
            {
                now.Clear();
                for (int i = 0; i < arms.All.Count; i++)
                {
                    var a = arms.All[i];
                    now.Add(a.Id);
                    ArmPhase p = arms.PhaseOf(a);
                    if (!last.TryGetValue(a.Id, out ArmPhase was) || was != p) Mark(last, a.Id, p);
                }
                gone.Clear();
                foreach (var kv in last) if (!now.Contains(kv.Key) && kv.Value != ArmPhase.Gone) gone.Add(kv.Key);
                foreach (int id in gone) Mark(last, id, ArmPhase.Gone);
                yield return null;
            }
        }

        void Mark(Dictionary<int, ArmPhase> last, int id, ArmPhase p)
        {
            last[id] = p;
            phaseMarks.Add(new PhaseMark { Id = id, Phase = p, Wall = DateTime.UtcNow.Ticks });
        }

        static ArmCrew.Arm FindArm(ArmCrew arms, int place, int notId)
        {
            for (int i = 0; i < arms.All.Count; i++)
                if (arms.All[i].Place == place && arms.All[i].Id != notId) return arms.All[i];
            return null;
        }

        // Host: every loose prop lying free put where the layout says (its spawn where the layout has none), at rest.
        void Lay(Vector3?[] layout)
        {
            for (int i = 0; i < loose.Count; i++)
            {
                NetProp p = loose[i];
                if (p == null || p.Mode != PropMode.Free || p.Holder != -1) continue;
                Vector3? to = i < layout.Length ? layout[i] : null;
                if (to.HasValue) PutDown(p, to.Value); else PutDown(p, p.SpawnPos, p.SpawnRot);
            }
        }

        // Host: starts a visit and watches it (its landings and every hull spot change from now on, timed from now).
        ArmCrew.Arm StartWatched(ArmCrew arms, int place, int points)
        {
            armLandings.Clear();
            armSites.Clear();
            armKnocksAtStart = players.KnocksSent;
            armT0 = Time.time;
            watchedArm = arms.HostStartVisit(place, points);
            return watchedArm;
        }

        float ArmT => Time.time - armT0;

        int LandingIndex(ArmEventKind kind, int nth)
        {
            for (int i = 0; i < armLandings.Count; i++)
                if (armLandings[i].Kind == kind && nth-- == 0) return i;
            return -1;
        }

        float LandingAt(int i) => i >= 0 ? armLandings[i].At : float.NaN;

        // Knock-backs the host sent with landing i (since the landing before it, or since the visit started).
        int KnocksBy(int i) => i < 0 ? -1 : armLandings[i].KnocksAfter - (i > 0 ? armLandings[i - 1].KnocksAfter : armKnocksAtStart);

        static bool In(float v, float min, float max) => v >= min && v <= max;

        // ---- host ------------------------------------------------------------------------------

        IEnumerator ArmHost(AutoTest t, ArmCrew arms, Fists fists)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;
            armJoiner = joiner;
            var sim = Sim;
            var crew = NibblerCrew.Instance;
            sim.HostSetSeaIntensity(0f);
            NibblerCrew.FastRest = false;
            sim.HostReset();
            crew.HostSpawn(0);
            t.StartCoroutine(KeepDry());
            sim.HostCastOff();
            float runStart = Time.realtimeSinceStartup;

            Action<ArmCrew.Arm, ArmEventKind> onLanded = (a, k) =>
            {
                if (a != watchedArm) return;
                var l = new ArmLanding { Kind = k, At = ArmT, KnocksAfter = players.KnocksSent, Wall = DateTime.UtcNow.Ticks, JoinerFromRailM = float.NaN };
                if (players.TryGetLastState(armJoiner, out Vector3 body, out _, out bool swimming))
                {
                    l.JoinerSwimming = swimming;
                    l.JoinerFromRailM = PunchRules.FlatDistance(body, ArmRules.RailPoint(a.Place));
                }
                armLandings.Add(l);
            };
            Action<int> onSite = i => { if (watchedArm != null) armSites.Add((i, ArmT, SiteOf(i).State)); };
            arms.Landed += onLanded;
            sim.SiteChanged += onSite;

            yield return ArmVisit1(t, arms, sim);
            if (watchedArm != null) yield return ArmVisit2(t, arms, fists, sim, crew);
            Signal(t, "phases", PhaseText());
            if (watchedArm != null) yield return ArmVisit3(t, arms, fists, joiner);
            if (watchedArm != null) yield return ArmVisit4(t, arms, fists);
            if (watchedArm != null) yield return ArmVisit5(t, arms, fists, sim, crew);
            if (watchedArm != null) yield return ArmVisit6(t, arms, fists);
            if (watchedArm != null) yield return ArmVisit7(t, arms);
            if (watchedArm != null) yield return ArmVisit8(t, arms, sim);   // last: it ends the voyage
            Signal(t, "v8-done");
            yield return AutoTest.UntilGameTime(() => arms.All.Count == 0, 3f);
            ReportAnnounced(t);

            arms.Landed -= onLanded;
            sim.SiteChanged -= onSite;
            crew.HostSpawn(0);
            t.Report("armRowSeconds", Time.realtimeSinceStartup - runStart);
            t.Report("hostAccepted", fists.HostAccepted);
            t.Report("hostRefused", fists.HostRefused);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            Signal(t, "host-done");
            yield return WaitForPlayerToLeave(joiner, 10f);
        }

        IEnumerator ArmVisit1(AutoTest t, ArmCrew arms, SimSync sim)
        {
            Lay(V1Layout);
            player.MoveInput = Vector3.zero;
            player.TeleportToDeck(V1HostStrip);
            player.Yaw = 0f;
            player.Pitch = 0f;
            Signal(t, "v1-stand");
            yield return WaitSignal(t, "v1-standing", 60f);
            yield return new WaitForSeconds(0.6f);   // the host's record of where the joiner stands catches up
            yield return UntilLooseStill(2f);
            NetProp near = loose[BungIndex], far = loose[BungIndex + 1];
            Vector3 nearFrom = near.Body.position, farFrom = far.Body.position;
            Vector3[] before = LoosePositions();
            int applied0 = player.KnocksApplied;
            HoleState spot2From = SiteOf(2).State;
            var arm = StartWatched(arms, 1, ArmPoints);
            t.Report("visit1Started", arm != null);
            if (arm == null) { watchedArm = null; yield break; }

            // Nothing happens before the slam.
            yield return AutoTest.UntilGameTime(() => ArmT >= 3.8f, 5f);
            float movedBefore = MostMoved(before);
            t.Report("beforeSlamMostMovedM", movedBefore);
            t.Report("nothingBeforeTheSlam", players.KnocksSent == armKnocksAtStart && armSites.Count == 0 && armLandings.Count == 0
                && movedBefore <= 0.02f);

            // The slam: the host under it is thrown along the rail, the bung in the strip scatters, the far one does not.
            yield return AutoTest.UntilGameTime(() => LandingIndex(ArmEventKind.Slam, 0) >= 0, 4f);
            int si = LandingIndex(ArmEventKind.Slam, 0);
            t.Report("slamLandsAtS", LandingAt(si), 3.9f, 4.2f);
            int slamKnocks = KnocksBy(si);
            float slamSeen = Time.time, scatterNear = float.NaN, scatterFar = float.NaN;
            // The host is both under the slam's shake (every window on deck) and knocked (its own cue's shake): what is left
            // rolled after both have run out (the slam's 0.5 s, the knock's 0.3 s).
            float rollPeakBoth = 0f, rollLateBoth = 0f;
            Vector3 last = player.transform.position, end = last;
            bool stopped = false;
            yield return AutoTest.UntilGameTime(() =>
            {
                float rollNow = player.Rig != null ? Mathf.Abs(player.Rig.ShakeRollDeg) : float.NaN;
                if (Time.time - slamSeen <= 0.3f) rollPeakBoth = Mathf.Max(rollPeakBoth, rollNow);
                else if (Time.time - slamSeen >= 0.6f && Time.time - slamSeen <= 1f) rollLateBoth = Mathf.Max(rollLateBoth, rollNow);
                if (float.IsNaN(scatterNear) && Time.time - slamSeen >= 1f)
                {
                    scatterNear = Vector3.Distance(near.Body.position, nearFrom);
                    scatterFar = Vector3.Distance(far.Body.position, farFrom);
                }
                Vector3 p = player.transform.position;
                if (!stopped && Time.time - slamSeen > 0.3f && (p - last).sqrMagnitude < 1e-6f && player.StaggerSpeed < 0.05f) { stopped = true; end = p; }
                last = p;
                return !float.IsNaN(scatterNear) && (stopped || player.Swimming);
            }, 5f);
            if (!stopped) end = last;
            float along = Mathf.Abs(end.z - ArmRules.RailPoint(1).z) - ArmRules.AcrossM * 0.5f;
            t.Report("slamHostKnocksApplied", player.KnocksApplied - applied0);
            t.Report("slamKnocksSent", slamKnocks);
            t.Report("slamThrowFromStripM", along);
            t.Report("slamThrowsThePlayerUnderIt", player.KnocksApplied == applied0 + 1 && slamKnocks == 1 && along >= 1f);
            t.Report("slamAndKnockRollPeakDeg", rollPeakBoth);
            t.Report("slamAndKnockRollAfter0p6sDeg", rollLateBoth);
            t.Report("slamScatterNearM", scatterNear);
            t.Report("slamScatterFarM", scatterFar);
            t.Report("slamScattersLooseThings", scatterNear >= 0.5f && scatterFar < 0.05f);
            player.TeleportToDeck(V1HostOut);
            player.Yaw = 0f;

            // The first sweep: the joiner judges its own knock against this time.
            yield return AutoTest.UntilGameTime(() => LandingIndex(ArmEventKind.Sweep, 0) >= 0, 8f);
            int w1 = LandingIndex(ArmEventKind.Sweep, 0);
            Signal(t, "v1-sweep1", string.Format(CultureInfo.InvariantCulture, "{0} {1}", w1 >= 0 ? armLandings[w1].Wall : 0L, LandingAt(w1)));
            t.Report("firstSweepAtS", LandingAt(w1), 8.9f, 9.2f);

            // The second sweep: the joiner at 2.0 m is knocked, the host at 2.5 m is not.
            yield return AutoTest.UntilGameTime(() => ArmT >= 16.5f, 10f);
            int hostApplied = player.KnocksApplied;
            float jd = players.TryGetLastState(armJoiner, out Vector3 jb, out _, out _) ? PunchRules.FlatDistance(jb, ArmRules.RailPoint(1)) : float.NaN;
            float hd = PunchRules.FlatDistance(player.transform.position, ArmRules.RailPoint(1));
            yield return AutoTest.UntilGameTime(() => LandingIndex(ArmEventKind.Sweep, 1) >= 0, 2f);
            yield return AutoTest.UntilGameTime(() => false, 0.3f);
            int w2 = LandingIndex(ArmEventKind.Sweep, 1);
            t.Report("secondSweepAtS", LandingAt(w2), 16.9f, 17.2f);
            t.Report("sweep2JoinerFromRailM", jd);
            t.Report("sweep2HostFromRailM", hd);
            t.Report("sweep2KnocksSent", KnocksBy(w2));
            t.Report("sweepReachIsTwoPointTwo", In(LandingAt(w2), 16.9f, 17.2f) && KnocksBy(w2) == 1 && player.KnocksApplied == hostApplied);

            // The third sweep: the joiner swims within reach; nobody is knocked.
            yield return AutoTest.UntilGameTime(() => LandingIndex(ArmEventKind.Sweep, 2) >= 0, 10f);
            int w3 = LandingIndex(ArmEventKind.Sweep, 2);
            t.Report("thirdSweepAtS", LandingAt(w3), 24.9f, 25.2f);
            t.Report("sweep3SwimmerFromRailM", w3 >= 0 ? armLandings[w3].JoinerFromRailM : float.NaN);
            t.Report("sweep3SwimmerSwimming", w3 >= 0 && armLandings[w3].JoinerSwimming);
            t.Report("sweep3KnocksSent", KnocksBy(w3));
            t.Report("swimmerInReachIsNotSwept", In(LandingAt(w3), 24.9f, 25.2f) && armLandings[w3].JoinerSwimming
                && armLandings[w3].JoinerFromRailM <= ArmRules.SweepReachM && KnocksBy(w3) == 0);

            // Three squeezes on spot 2, at their times and no other; it lets go.
            yield return AutoTest.UntilGameTime(() => ArmT >= 31.5f, 10f);
            bool hostNone = arms.All.Count == 0;
            var times = new List<float>();
            var states = new List<HoleState>();
            bool others = false;
            foreach (var e in armSites)
            {
                if (e.site == 2) { times.Add(e.at); states.Add(e.state); }
                else others = true;
            }
            for (int i = 0; i < 3; i++) t.Report("squeeze" + (i + 1) + "AtS", i < times.Count ? times[i] : float.NaN);
            t.Report("spot2Changes", times.Count);
            t.Report("squeezesLandAtS", times.Count == 3 && In(times[0], 13.0f, 13.5f) && In(times[1], 21.0f, 21.5f) && In(times[2], 29.0f, 29.5f));
            t.Report("spot2EndState", (float)SiteOf(2).State);
            t.Report("leftAloneEndsLarge", spot2From == HoleState.Intact && states.Count == 3 && states[0] == HoleState.Cracked
                && states[1] == HoleState.Small && states[2] == HoleState.Large && !others);
            yield return WaitSignal(t, "v1-gone", 10f);
            Signal(t, "v1-landed", arm.Landed.ToString(CultureInfo.InvariantCulture));
            t.Report("visit1End", (float)arm.End);
            t.Report("letsGoAfterTheThird", arm.End == ArmEnd.Done && hostNone && SignalText(t, "v1-gone") == "1");
        }

        IEnumerator ArmVisit2(AutoTest t, ArmCrew arms, Fists fists, SimSync sim, NibblerCrew crew)
        {
            // Spot 0 opened to Small; a Nibbler jammed into it; the joiner holds a tape roll.
            Lay(V2Layout);
            player.TeleportToDeck(V2HostSafe);
            yield return UntilLooseStill(2f);
            sim.HostHit(0);
            sim.HostHit(0);
            bool small = SiteOf(0).State == HoleState.Small && SiteOf(0).Fix == FixKind.None;
            crew.HostSpawn(1, 1);
            Signal(t, "v2-prep");
            yield return new WaitForSeconds(0.5f);
            Nibbler s = TheNibbler();
            bool grabbed = false;
            if (s != null) yield return Grab(s.Prop, g => grabbed = g);
            yield return StandAt(0, WorkSpot[0]);
            yield return null;
            carry.PressUse();
            yield return AutoTest.Until(() => s != null && s.Phase == NibblerPhase.Jammed, 2f);
            bool jammed = s != null && s.Phase == NibblerPhase.Jammed && carry.Fixes.JammedPropAt(0) == s.Prop.Id;
            t.Report("visit2NibblerJammed", small && grabbed && jammed);
            player.TeleportToDeck(V2HostSafe);
            yield return WaitSignal(t, "v2-tape", 60f);
            t.Report("visit2JoinerHoldsTape", SignalText(t, "v2-tape") == "1");
            var arm = StartWatched(arms, 0, ArmRules.PointsFor(2));
            t.Report("visit2Started", arm != null);
            if (arm == null) { watchedArm = null; yield break; }
            yield return WaitSignal(t, "v2-max", 10f);
            t.Report("visit2MaxPoints", arm.MaxPoints);
            t.Report("pointsForTwoPlayers", arm.MaxPoints == 13 && SignalText(t, "v2-max") == "13");

            // The host's first punch takes one, at once here and within half a second in the joiner's window; three more follow.
            Vector3 aimAt = ArmRules.PunchPoint(0, 2);
            yield return AutoTest.UntilGameTime(() => ArmT >= 4.1f, 6f);
            player.TeleportToDeck(V2HostPunch);
            player.LookAt(aimAt);
            yield return AfterGap();
            fists.Aim(out PunchTarget kind, out int id, out _);
            long punchWall = DateTime.UtcNow.Ticks;
            bool thrown = PunchNow(fists);
            int pointsAtOnce = arm.Points;
            yield return WaitSignal(t, "v2-points6", 3f);
            long seen6 = SignalTicks(t, "v2-points6");
            float lag6 = seen6 > 0 ? (seen6 - punchWall) / (float)TimeSpan.TicksPerSecond : float.NaN;
            t.Report("firstArmPunchAimKind", (float)kind);
            t.Report("pointsAfterFirstPunch", pointsAtOnce);
            t.Report("joinerSawSixAfterS", lag6);
            t.Report("eachPunchTakesOne", kind == PunchTarget.Arm && id == arm.Id && thrown && pointsAtOnce == ArmPoints - 1
                && lag6 >= 0f && lag6 <= 0.5f);
            for (int k = 0; k < 3; k++)
            {
                yield return AfterGap();
                player.LookAt(aimAt);
                PunchNow(fists);
            }
            t.Report("pointsAfterHostsFirstFour", arm.Points);
            t.Report("hostsFirstFourDoneAtS", ArmT);
            player.TeleportToDeck(V2HostSafe);
            // Four more once the first sweep has passed, standing back out of reach before the second (17 s).
            yield return AutoTest.UntilGameTime(() => ArmT >= 9.3f, 6f);
            player.TeleportToDeck(V2HostPunch);
            for (int k = 0; k < 4; k++)
            {
                yield return AfterGap();
                player.LookAt(aimAt);
                PunchNow(fists);
            }
            player.TeleportToDeck(V2HostSafe);
            int pointsBeforeJoiner = arm.Points;
            t.Report("pointsAfterHostsSecondFour", pointsBeforeJoiner);

            // The first squeeze: the jam soaks it, and the Nibbler comes out loose on deck.
            yield return AutoTest.UntilGameTime(() => LandingIndex(ArmEventKind.Squeeze, 0) >= 0, 10f);
            float sq1 = Time.time, outAfter = float.NaN;
            yield return AutoTest.UntilGameTime(() =>
            {
                bool isOut = s != null && s.Prop.Mode == PropMode.Free && s.Phase != NibblerPhase.Jammed && Dinghy.InFootprint(s.Prop.Body.position);
                if (isOut) outAfter = Time.time - sq1;
                return isOut;
            }, 1f);
            while (Time.time < sq1 + 0.3f) yield return null;
            t.Report("spot0AfterFirstSqueeze", (float)SiteOf(0).State);
            t.Report("fixSoaksTheSqueeze", SiteOf(0).State == HoleState.Small && SiteOf(0).Fix == FixKind.None && carry.Fixes.JammedPropAt(0) == -1);
            t.Report("nibblerOutAfterS", outAfter);
            t.Report("squeezeKnocksAJammedNibblerOut", outAfter <= 1f);
            crew.HostSpawn(0);   // out of the punch cones and off the hull for the rest of the visit

            // The joiner tapes spot 0 and punches once; the second squeeze takes the tape.
            FixKind fixBeforeSq2 = FixKind.None;
            int pointsAfterJoiner = -1;
            float signalSeen = float.NaN;
            yield return AutoTest.UntilGameTime(() =>
            {
                if (LandingIndex(ArmEventKind.Squeeze, 1) < 0) fixBeforeSq2 = SiteOf(0).Fix;
                if (float.IsNaN(signalSeen) && HasSignal(t, "v2-joiner-punch")) signalSeen = Time.realtimeSinceStartup;
                if (!float.IsNaN(signalSeen) && pointsAfterJoiner < 0 && (arm.Points < pointsBeforeJoiner || Time.realtimeSinceStartup > signalSeen + 1.5f))
                    pointsAfterJoiner = arm.Points;
                return LandingIndex(ArmEventKind.Squeeze, 1) >= 0 && pointsAfterJoiner >= 0;
            }, Mathf.Max(0.1f, armT0 + 23f - Time.time));
            yield return AutoTest.UntilGameTime(() => false, 0.3f);
            t.Report("spot0FixBeforeSecondSqueeze", (float)fixBeforeSq2);
            t.Report("secondSqueezeTakesTheNewFix", LandingIndex(ArmEventKind.Squeeze, 1) >= 0 && fixBeforeSq2 == FixKind.Tape
                && SiteOf(0).Fix == FixKind.None && SiteOf(0).State == HoleState.Small);
            t.Report("pointsAfterJoinerPunch", pointsAfterJoiner);
            t.Report("joinerPunchCounts", SignalText(t, "v2-joiner-punch") == "1" && pointsAfterJoiner == pointsBeforeJoiner - 1);

            // Beaten off at about 24 s: the thirteenth punch lets go on the same step, 1 s before the third sweep (which, under
            // the break "keep applying landings after End", still lands inside the 1.5 s the arm stays listed) and 5 s before
            // the third squeeze.
            yield return AutoTest.UntilGameTime(() => ArmT >= 21.8f, 10f);
            player.TeleportToDeck(V2HostPunch);
            int finalPunches = 0;
            bool last = false;
            while (arm.End == ArmEnd.None && finalPunches < 8 && ArmT < 25f)
            {
                yield return AfterGap();
                player.LookAt(aimAt);
                int before = arm.Points;
                last = PunchNow(fists) && before == 1;
                finalPunches++;
            }
            bool letGoAtOnce = last && arm.End == ArmEnd.BeatenOff && arm.Points == 0;
            float beatenAt = ArmT;
            t.Report("visit2FinalPunches", finalPunches);
            t.Report("visit2MarginBeforeThirdSqueezeS", ArmTimeline.Events[6].At - beatenAt);
            int msgs0 = armMsgs, judged0 = fists.HostAccepted + fists.HostRefused, accepted0 = fists.HostAccepted, errors = 0;
            Application.LogCallback onLog = (message, stack, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++;
            };
            Application.logMessageReceived += onLog;
            player.TeleportToDeck(V2HostSafe);
            t.Report("beatenOffAtS", beatenAt);

            // A punch sent 0.2 s after it let go does nothing.
            yield return WaitSignal(t, "v2-late-sent", 5f);
            yield return AutoTest.Until(() => fists.HostAccepted + fists.HostRefused > judged0, 2f);
            yield return AutoTest.UntilGameTime(() => false, 0.5f);
            Application.logMessageReceived -= onLog;
            t.Report("latePunchArmMsgs", armMsgs - msgs0);
            t.Report("latePunchAccepted", fists.HostAccepted - accepted0);
            // Accepted (it reached HostPunch: in range, the gap up, hands empty), and nothing came of it.
            t.Report("punchAfterItLetGoDoesNothing", HasSignal(t, "v2-late-sent") && fists.HostAccepted == accepted0 + 1
                && fists.HostAccepted + fists.HostRefused == judged0 + 1 && arm.Points == 0 && armMsgs == msgs0 && errors == 0);

            yield return AutoTest.UntilGameTime(() => ArmT >= beatenAt + 2f, 4f);
            bool hostNone = arms.All.Count == 0;
            yield return WaitSignal(t, "v2-gone", 5f);
            t.Report("beatenOffLetsGoAtOnce", letGoAtOnce && hostNone && SignalText(t, "v2-gone") == "1");

            yield return AutoTest.UntilGameTime(() => ArmT >= 31f, 4f);
            bool unchanged = !armSites.Exists(e => e.site == 0 && e.at >= beatenAt);
            bool nothingLanded = !armLandings.Exists(l => l.At > beatenAt);   // the third sweep (25 s) falls inside its 1.5 s
            t.Report("landingsAfterBeatenOff", armLandings.FindAll(l => l.At > beatenAt).Count);
            t.Report("noSqueezeAfterBeatenOff", letGoAtOnce && unchanged && nothingLanded && SiteOf(0).State == HoleState.Small);
        }

        IEnumerator ArmVisit3(AutoTest t, ArmCrew arms, Fists fists, int joiner)
        {
            Lay(V3Layout);
            player.TeleportToDeck(V3HostLie);
            yield return UntilLooseStill(2f);
            var arm = StartWatched(arms, 3, ArmPoints);
            var second = arms.HostStartVisit(3, ArmPoints);
            t.Report("visit3Started", arm != null);
            t.Report("secondArmAtTheSamePlaceRefused", arm != null && second == null && arms.All.Count == 1);
            if (arm == null) yield break;

            // In the warning, standing where it will lie, looking at a punch point: not a target, and a straight punch does nothing.
            Vector3 tip = ArmRules.PunchPoint(3, 3);
            yield return AutoTest.UntilGameTime(() => ArmT >= 1.5f, 3f);
            player.LookAt(tip);
            fists.Aim(out PunchTarget kind, out _, out _);
            int p0 = arm.Points;
            session.ToHost(new PunchMsg { Kind = (byte)PunchTarget.Arm, Target = arm.Id }, true);
            bool unchanged = arm.Points == p0;
            yield return AutoTest.UntilGameTime(() => false, 0.1f);
            t.Report("warningAimKind", (float)kind);
            t.Report("cannotBePunchedInTheWarning", kind != PunchTarget.Arm && unchanged && arm.Points == p0 && p0 == ArmPoints);

            // In the grip: offered from the far rail (beyond its sweep) and from inside its sweep alike, and a punch from the far
            // rail takes a point on the host.
            yield return AutoTest.UntilGameTime(() => ArmT >= 3.5f, 3f);
            player.TeleportToDeck(V3FarRail);
            yield return AutoTest.UntilGameTime(() => ArmT >= 4.05f, 2f);
            player.LookAt(tip);
            fists.Aim(out PunchTarget farKind, out int farId, out _);
            float farTip = PunchRules.FlatDistance(player.transform.position, tip);
            float farRail = PunchRules.FlatDistance(player.transform.position, ArmRules.RailPoint(3));
            player.TeleportToDeck(V3InSweep);
            player.LookAt(tip);
            fists.Aim(out PunchTarget inKind, out int inId, out _);
            float inRail = PunchRules.FlatDistance(player.transform.position, ArmRules.RailPoint(3));
            player.TeleportToDeck(V3FarRail);
            player.LookAt(tip);
            yield return AfterGap();
            int farBefore = arm.Points;
            bool farThrown = PunchNow(fists);
            int farTaken = farBefore - arm.Points;
            t.Report("farRailToTipM", farTip);
            t.Report("farRailFromRailPointM", farRail);
            t.Report("insideFromRailPointM", inRail);
            t.Report("farRailAimKind", (float)farKind);
            t.Report("insideAimKind", (float)inKind);
            t.Report("farRailPunchPointsTaken", farTaken);
            t.Report("armInReachIsATargetBeyondItsSweep", farKind == PunchTarget.Arm && farId == arm.Id && inKind == PunchTarget.Arm
                && inId == arm.Id && farThrown && farTaken == 1);

            // The joiner's punch from 4.5 m along the deck: refused.
            int pts = arm.Points, judged0 = fists.HostAccepted + fists.HostRefused, refused0 = fists.HostRefused;
            yield return WaitSignal(t, "v3-far-sent", 8f);
            yield return AutoTest.Until(() => fists.HostAccepted + fists.HostRefused > judged0, 0.45f);
            float from = float.NaN;
            if (players.TryGetLastState(joiner, out Vector3 body, out _, out _))
            {
                from = float.MaxValue;
                for (int i = 0; i < ArmRules.PunchPointCount; i++) from = Mathf.Min(from, PunchRules.FlatDistance(body, ArmRules.PunchPoint(3, i)));
            }
            t.Report("farArmPunchFromM", from);
            t.Report("hostRefusesFarArmPunch", HasSignal(t, "v3-far-sent") && fists.HostRefused == refused0 + 1 && arm.Points == pts);

            // Both punch until it lets go: before 12 s, no squeeze. The host punches the tip from the far rail, beyond the sweep's
            // 2.2 m, so the first sweep (9 s) measures what the reversed ruling costs: is a puncher there swept?
            int hostPunches = 0, hostKnocks0 = player.KnocksApplied;
            while (arm.End == ArmEnd.None && ArmT < 11.9f && hostPunches < 20)
            {
                yield return AfterGap();
                if (arm.End != ArmEnd.None) break;
                player.TeleportToDeck(V3FarRail);   // back to the far rail, should anything have moved it
                player.LookAt(tip);
                if (PunchNow(fists)) hostPunches++;
            }
            int sweep1 = LandingIndex(ArmEventKind.Sweep, 0);
            if (sweep1 >= 0) yield return AutoTest.UntilGameTime(() => ArmT >= LandingAt(sweep1) + 0.5f, 2f);   // a knock has arrived
            t.Report("farRailFirstSweepAtS", LandingAt(sweep1));
            t.Report("farRailPuncherKnocksTaken", sweep1 >= 0 ? player.KnocksApplied - hostKnocks0 : float.NaN);
            yield return AutoTest.UntilGameTime(() => ArmT >= 15f, 12f);
            float endedAt = arm.End == ArmEnd.BeatenOff ? arm.EndedAt - arm.StartedAt : float.NaN;
            t.Report("visit3HostPunches", hostPunches);
            t.Report("visit3BeatenOffAtS", endedAt);
            t.Report("beatenOffBeforeTheFirstSqueeze", arm.End == ArmEnd.BeatenOff && endedAt < 12f && arm.Squeezes == 0
                && !armSites.Exists(e => e.site == 1) && SiteOf(1).State == HoleState.Intact);
        }

        string PhaseText()
        {
            var b = new StringBuilder();
            foreach (var m in phaseMarks)
                b.Append(m.Id.ToString(CultureInfo.InvariantCulture)).Append(' ').Append(((int)m.Phase).ToString(CultureInfo.InvariantCulture))
                    .Append(' ').Append(m.Wall.ToString(CultureInfo.InvariantCulture)).Append('\n');
            return b.ToString();
        }

        // ---- joiner ----------------------------------------------------------------------------

        IEnumerator ArmJoiner(AutoTest t, ArmCrew arms, Fists fists)
        {
            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) { yield return LeaveSession(); yield break; }

            // Visit 1: outside the slam strip; swept at 9 s; at 2.0 m for the second sweep; in the sea for the third.
            yield return WaitSignal(t, "v1-stand", 90f);
            yield return Settle(V1Joiner);
            Vector3 stood = player.transform.position;
            Signal(t, "v1-standing");
            ArmCrew.Arm a = null;
            yield return AutoTest.Until(() => (a = FindArm(arms, 1, -1)) != null, 30f);
            t.Report("joinerSawVisit1", a != null);
            if (a == null) { yield return LeaveSession(); yield break; }
            joinerVisit1Arm = a;
            Vector3 rail = ArmRules.RailPoint(1);
            int k0 = player.KnocksApplied;
            yield return AutoTest.Until(() => player.KnocksApplied > k0, 20f);
            long knockWall = DateTime.UtcNow.Ticks;
            bool got = player.KnocksApplied > k0;
            Vector3 end = player.transform.position;
            if (got) yield return FollowKnock((h, e) => end = e);
            yield return WaitSignal(t, "v1-sweep1", 10f);
            string[] f = SignalText(t, "v1-sweep1").Split(' ');
            long sweepWall = f.Length == 2 && long.TryParse(f[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out long w) ? w : 0;
            float hostAt = f.Length == 2 && float.TryParse(f[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float ha) ? ha : float.NaN;
            float lag = got && sweepWall > 0 ? (knockWall - sweepWall) / (float)TimeSpan.TicksPerSecond : float.NaN;
            float farther = PunchRules.FlatDistance(end, rail) - PunchRules.FlatDistance(stood, rail);
            t.Report("joinerStoodFromRailM", PunchRules.FlatDistance(stood, rail));
            t.Report("joinerSweptAfterS", lag);
            t.Report("joinerSweptFartherM", farther);
            t.Report("joinerSwept", got && In(hostAt, 8.9f, 9.2f) && lag >= 0f && lag <= 0.5f && farther >= 1f);

            yield return Settle(V1JoinerAt2);
            yield return AutoTest.UntilGameTime(() => arms.TimeOf(a) >= 23.9f, 20f);
            player.TeleportToDeck(V1Swim);
            yield return AutoTest.UntilGameTime(() => player.Swimming, 3f);
            t.Report("joinerSwimmingForThirdSweep", player.Swimming);
            yield return AutoTest.UntilGameTime(() => arms.TimeOf(a) >= 25.6f, 5f);
            player.TeleportToDeck(V1JoinerAfter);
            yield return AutoTest.UntilGameTime(() => arms.TimeOf(a) >= 31.5f, 10f);
            Signal(t, "v1-gone", arms.All.Count == 0 ? "1" : "0");

            // Visit 2: holds a tape roll; tapes spot 0 between the second sweep and the second squeeze; punches once; sends a
            // punch straight 0.2 s after it let go.
            yield return WaitSignal(t, "v2-prep", 60f);
            NetProp tape = Tool(ToolKind.TapeRoll, 0);
            bool grabbed = false;
            yield return Grab(tape, g => grabbed = g);
            yield return StandStill(V2JoinerSafe, null);
            Signal(t, "v2-tape", grabbed && carry.Held == tape ? "1" : "0");
            ArmCrew.Arm b = null;
            yield return AutoTest.Until(() => (b = FindArm(arms, 0, a.Id)) != null, 40f);
            t.Report("joinerSawVisit2", b != null);
            if (b == null) { yield return LeaveSession(); yield break; }
            Signal(t, "v2-max", b.MaxPoints.ToString(CultureInfo.InvariantCulture));
            yield return AutoTest.Until(() => b.Points <= ArmPoints - 1, 20f);
            Signal(t, "v2-points6", Ticks());

            yield return AutoTest.UntilGameTime(() => arms.TimeOf(b) >= 17.05f, 20f);
            yield return StandAt(0, WorkSpot[0]);
            carry.UseHeld = true;
            float tapeStart = Time.time;
            yield return AutoTest.UntilGameTime(() => SiteOf(0).Fix == FixKind.Tape, 4f);
            carry.UseHeld = false;
            bool taped = SiteOf(0).Fix == FixKind.Tape;
            float tapedAt = arms.TimeOf(b);
            bool aboard = b.End == ArmEnd.None && FindArm(arms, 0, -1) == b;
            t.Report("joinerTapeSeconds", taped ? Time.time - tapeStart : float.NaN);
            t.Report("joinerTapedAtS", tapedAt);
            t.Report("fixableWhileGripped", grabbed && taped && aboard && tapedAt < 21.2f);
            player.LookAt(V2TapeDropLook);
            yield return new WaitForSeconds(0.3f);
            carry.Drop();
            yield return new WaitForSeconds(0.3f);

            Vector3 pp = ArmRules.PunchPoint(0, 3);
            yield return StandStill(V2JoinerPunch, pp);
            yield return AfterGap();
            player.LookAt(pp);
            fists.Aim(out PunchTarget kind, out int id, out _);
            bool aimed = kind == PunchTarget.Arm && id == b.Id;
            bool thrown = PunchNow(fists);
            Signal(t, "v2-joiner-punch", aimed && thrown ? "1" : "0");
            t.Report("joinerArmAimKind", (float)kind);
            t.Report("joinerPunchedAtS", arms.TimeOf(b));
            yield return StandStill(V2JoinerSafe, null);

            yield return AutoTest.Until(() => b.End == ArmEnd.BeatenOff, 15f);
            bool beaten = b.End == ArmEnd.BeatenOff;
            yield return AutoTest.UntilGameTime(() => false, 0.2f);
            session.ToHost(new PunchMsg { Kind = (byte)PunchTarget.Arm, Target = b.Id }, true);
            Signal(t, "v2-late-sent");
            yield return AutoTest.UntilGameTime(() => false, 1.8f);
            Signal(t, "v2-gone", beaten && arms.All.Count == 0 ? "1" : "0");

            // Visits 1 and 2: every change of phase here within 0.3 s of the host's.
            yield return WaitSignal(t, "phases", 20f);
            ComparePhases(t, SignalText(t, "phases"));

            // Visit 3: a punch from 4.5 m along the deck, then punches from inside the sweep until it lets go.
            ArmCrew.Arm c = null;
            yield return AutoTest.Until(() => (c = FindArm(arms, 3, b.Id)) != null, 60f);
            t.Report("joinerSawVisit3", c != null);
            if (c == null) { yield return LeaveSession(); yield break; }
            yield return AutoTest.UntilGameTime(() => arms.TimeOf(c) >= 3.0f, 6f);
            yield return StandStill(V3JoinerFar, null);
            yield return AutoTest.UntilGameTime(() => arms.TimeOf(c) >= 4.05f, 4f);
            session.ToHost(new PunchMsg { Kind = (byte)PunchTarget.Arm, Target = c.Id }, true);
            Signal(t, "v3-far-sent");
            yield return new WaitForSeconds(0.5f);   // still standing far while the host judges it and reads where it stands
            Vector3 p3 = ArmRules.PunchPoint(3, 1);
            yield return StandStill(V3JoinerPunch, p3);
            int punches = 0, aimedArm = 0;
            while (c.End == ArmEnd.None && arms.TimeOf(c) < 11.9f && punches < 20)
            {
                yield return AfterGap();
                if (c.End != ArmEnd.None) break;
                player.TeleportToDeck(V3JoinerPunch);   // back in, if the sweep threw it
                player.LookAt(p3);
                fists.Aim(out PunchTarget k3, out _, out _);
                if (k3 == PunchTarget.Arm) aimedArm++;
                if (PunchNow(fists)) punches++;
            }
            t.Report("joinerVisit3Punches", punches);
            t.Report("joinerVisit3AimedAtArm", aimedArm);
            yield return ArmJoinerVisit4(t, arms);
            yield return ArmJoinerVisit5(t, arms, c.Id);
            yield return ArmJoinerVisit6(t, arms);
            yield return ArmJoinerVisit7(t, arms);
            yield return WaitSignal(t, "v8-done", 40f);   // visit 8 is the host's alone; its arm comes and goes here too
            yield return AutoTest.Until(() => arms.All.Count == 0, 5f);
            ReportAnnounced(t);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            yield return WaitSignal(t, "host-done", 60f);
            yield return LeaveSession();
        }

        void ComparePhases(AutoTest t, string hostText)
        {
            var host = new List<PhaseMark>();
            foreach (string line in hostText.Split('\n'))
            {
                string[] p = line.Split(' ');
                if (p.Length != 3) continue;
                if (int.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int id)
                    && int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int ph)
                    && long.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out long wall))
                    host.Add(new PhaseMark { Id = id, Phase = (ArmPhase)ph, Wall = wall });
            }
            var ids = new List<int>();
            foreach (var m in host) if (!ids.Contains(m.Id)) ids.Add(m.Id);
            bool ok = host.Count > 0;
            float worst = 0f;
            int compared = 0;
            foreach (int id in ids)
            {
                var hs = host.FindAll(m => m.Id == id);
                var js = phaseMarks.FindAll(m => m.Id == id);
                if (hs.Count != js.Count) { ok = false; Debug.Log("arm: phase marks for arm " + id + ": host " + hs.Count + ", joiner " + js.Count); continue; }
                for (int i = 0; i < hs.Count; i++)
                {
                    if (hs[i].Phase != js[i].Phase) ok = false;
                    worst = Mathf.Max(worst, Mathf.Abs((js[i].Wall - hs[i].Wall) / (float)TimeSpan.TicksPerSecond));
                    compared++;
                }
            }
            t.Report("joinerPhaseChangesCompared", compared);
            t.Report("joinerPhaseWorstS", ok ? worst : float.NaN);
            t.Report("joinerPhasesMatch", ok && ids.Count == 2 && worst <= PhaseMatchS);
        }
    }
}
