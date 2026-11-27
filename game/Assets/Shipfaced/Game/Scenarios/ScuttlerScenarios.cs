using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // Task 10 scenarios, paired, in the dinghy scene. The rest between punches is FastRestSeconds (ScuttlerCrew.FastRest, as
    // -fast would set it); the 30 s swim-back and the 20 s jam are real, so `scuttler` runs with unity.ps1 -TimeoutSec.
    //   scuttler:       host: nothing happens at the dock; the first punch lands at the end of the wind-up and raises the
    //                   targeted site by exactly one step; shoved away mid wind-up it does not punch; a grab mid wind-up cancels the punch; let go, it is dazed about 1 s;
    //                   thrown overboard it becomes a floater and is back aboard at the ladder after 30 s; jammed in a hole it
    //                   holds 20 s and hops out. joiner: sees the wind-up through the synced phase and hears the giggle start,
    //                   and its copy of the walking Scuttler stays within 0.5 m of the host's. First, at the dock, the host
    //                   sends two bad rosters through NetSession.ToAll (50 ids; an id below the Scuttler range) and the joiner
    //                   must ignore them (oversizedRosterIgnored, outOfRangeIdIgnored, scuttlerCountUnchanged).
    //   scuttler-loop:  every site cracked first, so the first punch opens a hole wherever it lands; the joiner grabs the
    //                   Scuttler and jams it into that very hole; the hull takes no water from it for the 20 s, then it pops
    //                   out and the leak resumes. Screenshots of the wind-up (and windup-close-1 to -4) and of the jam. Both
    //                   windows watch the first wind-up frame by frame: the pupils stay inside their eyes
    //                   (pupilFarthestInEyeRadii) and, with a model, ArmL flails (armsFlailInWindUp; true with -greybox).
    sealed partial class FixScenarios
    {
        static void RegisterScuttler(Func<FixScenarios> get)
        {
            AutoTest.Register("scuttler", Scene, t => get().ScuttlerRun(t));
            AutoTest.Register("scuttler-loop", Scene, t => get().ScuttlerLoop(t));
            AutoTest.Register("scuttler-two", Scene, t => get().ScuttlerTwo(t));   // in ScuttlerScenarios.Two.cs
        }

        static Scuttler TheScuttler()
        {
            var crew = ScuttlerCrew.Instance;
            return crew != null && crew.All.Count > 0 ? crew.All[0] : null;
        }

        static HoleState[] SiteStates()
        {
            var a = new HoleState[Sim.Hull.Sites.Count];
            for (int i = 0; i < a.Length; i++) a[i] = SiteOf(i).State;
            return a;
        }

        const string ScuttlerSamplesFile = "scuttler-host-samples.txt";
        static readonly Vector3 JoinerWatchSpot = new(0.3f, 0.1f, -1.2f);

        // ---- scuttler ----------------------------------------------------------------------------

        IEnumerator ScuttlerRun(AutoTest t)
        {
            if (t.IsHost) { yield return ScuttlerRunHost(t); yield break; }

            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) { yield return LeaveSession(); yield break; }
            yield return JoinerBadRosters(t);
            yield return WaitSignal(t, "sailing", 40f);   // after the host's reset, so this is the Scuttler that stays
            player.TeleportToDeck(JoinerWatchSpot);
            Scuttler s = TheScuttler();
            t.Report("joinerHasScuttler", s != null);
            bool sawWindUp = false, heard = false;
            int giggles0 = s != null ? s.GiggleStarts : 0;
            var mine = new List<ScuttlerSample>();
            for (float end = Time.realtimeSinceStartup + 140f; Time.realtimeSinceStartup < end && !HasSignal(t, "host-done");)
            {
                s = TheScuttler();
                if (s != null)
                {
                    player.LookAt(s.transform.position);
                    if (s.Phase == ScuttlerPhase.WindUp)
                    {
                        sawWindUp = true;
                        heard |= s.Giggling;
                    }
                    if (s.Phase == ScuttlerPhase.Walking && s.Prop.Mode == PropMode.Free && s.Prop.Holder == -1)
                        mine.Add(new ScuttlerSample { Wall = DateTime.UtcNow.Ticks, Pos = s.transform.position });
                }
                yield return null;
            }
            t.Report("sawGiggleEvent", sawWindUp && s != null && s.GiggleStarts > giggles0);
            t.Report("joinerHeardGiggle", heard);

            string path = Path.Combine(t.OutputDir, ScuttlerSamplesFile);
            List<ScuttlerSample> host = File.Exists(path) ? ReadScuttlerSamples(path) : new List<ScuttlerSample>();
            float gap = 0f;
            int matched = 0;
            foreach (var j in mine)
            {
                if (!InterpolateScuttler(host, j.Wall, out Vector3 h)) continue;
                matched++;
                gap = Mathf.Max(gap, Vector3.Distance(h, j.Pos));
            }
            t.Report("scuttlerSamplesMatched", matched, 30f, float.PositiveInfinity);
            t.Report("scuttlerPositionGapM", matched > 0 ? gap : float.NaN, 0f, 0.5f);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            yield return LeaveSession();
        }

        IEnumerator ScuttlerRunHost(AutoTest t)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;
            var sim = Sim;
            sim.HostSetSeaIntensity(0f);
            ScuttlerCrew.FastRest = true;
            sim.HostReset();
            t.StartCoroutine(KeepDry());
            player.TeleportToDeck(Dinghy.Spawn);
            yield return new WaitForSeconds(0.5f);
            Scuttler s = TheScuttler();
            t.Report("scuttlerSpawned", s != null && s.Prop != null && s.Phase == ScuttlerPhase.Hiding);
            if (s == null) yield break;
            yield return HostBadRosters(t, s);

            // Every site change, with when it happened (SiteChanged fires inside HostHit, so the time is the punch's step).
            var events = new List<(int site, float at)>();
            Action<int> onSite = i => events.Add((i, Time.time));
            sim.SiteChanged += onSite;
            var walking = new List<ScuttlerSample>();
            t.StartCoroutine(RecordWalking(s, walking));

            // At the dock: 6 s with the short rest, and nothing happens.
            Vector3 p0 = s.transform.position;
            HoleState[] dock0 = SiteStates();
            int giggles0 = s.GiggleStarts;
            bool idle = true;
            float moved = 0f;
            for (float end = Time.realtimeSinceStartup + 6f; Time.realtimeSinceStartup < end;)
            {
                idle &= s.Phase == ScuttlerPhase.Hiding && sim.Clock.Phase == VoyagePhase.Dock;
                moved = Mathf.Max(moved, Vector3.Distance(s.transform.position, p0));
                yield return null;
            }
            t.Report("idleAtDockMoveM", moved);
            t.Report("idleAtDock", idle && moved < 0.05f && s.GiggleStarts == giggles0 && SameStates(dock0, SiteStates()));

            sim.HostCastOff();
            Signal(t, "sailing");

            // 1. The first punch: after the full wind-up, one step on the target site and nothing else.
            HoleState[] before = SiteStates();
            for (float end = Time.realtimeSinceStartup + 20f; Time.realtimeSinceStartup < end && s.Phase != ScuttlerPhase.WindUp;)
            {
                before = SiteStates();
                yield return null;
            }
            bool wound = s.Phase == ScuttlerPhase.WindUp;
            float windStart = s.PhaseSince;
            int site = s.TargetSite;
            t.Report("firstWindUpSite", site);
            yield return AutoTest.Until(() => s.Phase != ScuttlerPhase.WindUp, 3f);
            yield return null;
            float hitAt = FirstChange(events, site, windStart - 1e-3f);
            t.Report("windUpSeconds", hitAt >= 0f ? hitAt - windStart : float.NaN, 1.4f, 1.7f);
            t.Report("punchLandedAfterWindUp", wound && site >= 0 && hitAt - windStart >= 1.4f && s.Phase == ScuttlerPhase.Hiding);
            HoleState[] after = SiteStates();
            bool oneStep = site >= 0 && after[site] == before[site] + 1;
            for (int i = 0; i < after.Length; i++) if (i != site) oneStep &= after[i] == before[i];
            t.Report("punchRaisedDamage", wound && oneStep);

            // 1b. Shoved away mid wind-up (by velocity, on physics steps, as a bump would): the wind-up is lost, no punch.
            yield return AutoTest.Until(() => s.Phase == ScuttlerPhase.WindUp, 25f);
            bool woundS = s.Phase == ScuttlerPhase.WindUp;
            float windStartS = s.PhaseSince;
            int siteS = s.TargetSite;
            int punchesS = s.Punches;
            if (woundS)
            {
                Vector3 away = s.transform.position - SitePos(siteS);
                away.y = 0f;
                if (away.sqrMagnitude < 1e-4f) away = new Vector3(-SitePos(siteS).x, 0f, -SitePos(siteS).z);
                away = away.normalized * 3f;
                for (float end = Time.time + 0.6f; Time.time < end && s.Phase == ScuttlerPhase.WindUp;)
                {
                    yield return new WaitForFixedUpdate();
                    var rb = s.Prop.Body;
                    if (!rb.isKinematic) rb.linearVelocity = new Vector3(away.x, rb.linearVelocity.y, away.z);
                }
            }
            float cancelledAt = s.Phase != ScuttlerPhase.WindUp ? s.PhaseSince : -1f;
            float shovedTo = Horizontal(s.transform.position - SitePos(siteS >= 0 ? siteS : 0));
            while (Time.time < windStartS + 3f) yield return null;
            t.Report("shovedToM", shovedTo);
            t.Report("shovedAwayCancelsPunch", woundS && cancelledAt >= 0f && cancelledAt - windStartS < ScuttlerBrain.WindUpSeconds
                && s.Punches == punchesS && FirstChange(events, siteS, windStartS - 1e-3f) < 0f);

            // 2. A grab mid wind-up: the punch never lands.
            yield return AutoTest.Until(() => s.Phase == ScuttlerPhase.WindUp, 25f);
            bool wound2 = s.Phase == ScuttlerPhase.WindUp;
            float windStart2 = s.PhaseSince;
            int site2 = s.TargetSite;
            bool grabbed = false;
            yield return Grab(s.Prop, g => grabbed = g);
            float grabbedAt = Time.time;
            bool heldBeforePunch = grabbed && s.Phase == ScuttlerPhase.Held && grabbedAt - windStart2 < ScuttlerBrain.WindUpSeconds;
            // Somewhere safe to let go: the middle of the boat, the hold point over the floor.
            player.TeleportToDeck(new Vector3(0f, 0.1f, -1.5f));
            player.LookAt(new Vector3(0f, 0.4f, 0.5f));
            bool heldThroughout = true;
            while (Time.time < windStart2 + 3f)
            {
                heldThroughout &= s.Phase == ScuttlerPhase.Held;
                yield return null;
            }
            t.Report("grabbedMidWindUpAfterSeconds", grabbedAt - windStart2);
            t.Report("grabCancelledPunch", wound2 && heldBeforePunch && heldThroughout && site2 >= 0 && FirstChange(events, site2, windStart2 - 1e-3f) < 0f);

            // Let go: dazed for about a second before the brain picks up again.
            carry.Drop();
            float releasedAt = Time.time;
            yield return AutoTest.Until(() => s.Phase != ScuttlerPhase.Held, 3f);
            t.Report("releasedStunSeconds", s.Phase == ScuttlerPhase.Hiding ? s.PhaseSince - releasedAt : float.NaN, 0.9f, 1.3f);

            // 3. Thrown overboard: a swimmer, back up the ladder after 30 s.
            yield return Grab(s.Prop, g => grabbed = g);
            t.Report("grabbedToThrow", grabbed);
            player.TeleportToDeck(new Vector3(-0.9f, 0.1f, 0f));
            player.LookAt(new Vector3(-5f, 2.2f, 0f));
            yield return new WaitForSeconds(0.6f);
            carry.Throw();
            yield return AutoTest.Until(() => s.Phase == ScuttlerPhase.Overboard, 4f);
            t.Report("thrownOverboardBecameSwimmer", grabbed && s.Phase == ScuttlerPhase.Overboard && s.Prop.Mode == PropMode.Floating);
            float overStart = s.PhaseSince;
            player.TeleportToDeck(Dinghy.Spawn);
            yield return AutoTest.Until(() => s.Phase != ScuttlerPhase.Overboard, ScuttlerBrain.SwimBackSeconds + 6f);
            Vector3 back = s.transform.position;
            t.Report("returnedAfterSeconds", s.Phase == ScuttlerPhase.Hiding ? s.PhaseSince - overStart : float.NaN, 29f, 32f);
            t.Report("returnedUpTheLadder", s.Phase == ScuttlerPhase.Hiding && s.Prop.Mode == PropMode.Free
                && Horizontal(back - Dinghy.LadderTop) < 1f && back.y > 0f && back.y < 1f);

            // 4. Jammed into a hole (the first punch's site, opened by the host): 20 s, then it hops out.
            int j = site >= 0 ? site : 0;
            while (!SiteOf(j).Leaking && SiteOf(j).Fix == FixKind.None) sim.HostHit(j);
            yield return Grab(s.Prop, g => grabbed = g);
            t.Report("grabbedToJam", grabbed);
            yield return StandAt(j, WorkSpot[j]);
            yield return null;
            carry.PressUse();
            yield return AutoTest.Until(() => s.Phase == ScuttlerPhase.Jammed, 2f);
            bool jammed = s.Phase == ScuttlerPhase.Jammed && carry.Fixes.JammedPropAt(j) == s.Prop.Id && SiteOf(j).Fix == FixKind.Jam;
            t.Report("jammedInHole", jammed);
            float jamStart = s.PhaseSince;
            player.TeleportToDeck(Dinghy.Spawn);
            yield return AutoTest.Until(() => s.Phase != ScuttlerPhase.Jammed, ScuttlerBrain.JamSeconds + 4f);
            float jamSeconds = s.Phase == ScuttlerPhase.Hiding ? s.PhaseSince - jamStart : float.NaN;
            t.Report("jamHeldSeconds", jammed ? jamSeconds : float.NaN, 19f, 21f);
            float peakY = s.transform.position.y;
            for (float end = Time.realtimeSinceStartup + 1f; Time.realtimeSinceStartup < end;)
            {
                peakY = Mathf.Max(peakY, s.transform.position.y);
                yield return null;
            }
            t.Report("popHopPeakY", peakY);
            t.Report("poppedOutAfterJam", jammed && s.Prop.Mode == PropMode.Free && carry.Fixes.JammedPropAt(j) == -1
                && SiteOf(j).Leaking && peakY > 0.7f && Dinghy.InFootprint(s.transform.position));

            sim.SiteChanged -= onSite;
            WriteScuttlerSamples(Path.Combine(t.OutputDir, ScuttlerSamplesFile), walking);
            t.Report("hostWalkingSamples", walking.Count, 30f, float.PositiveInfinity);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            ScuttlerCrew.FastRest = false;
            Signal(t, "host-done");
            yield return WaitForPlayerToLeave(joiner, 10f);
        }

        // Bad rosters straight through NetSession.ToAll: 50 ids (all in the Scuttler range), then the real Scuttler plus an id
        // below the range. The joiner must ignore the first, skip the bad id in the second, and still hold exactly its one.
        const int BelowScuttlerRange = ScuttlerCrew.FirstId - 1;

        IEnumerator HostBadRosters(AutoTest t, Scuttler s)
        {
            Signal(t, "roster-real", s.Prop.Id.ToString(CultureInfo.InvariantCulture));
            yield return WaitSignal(t, "roster-seen", 20f);
            var big = new ScuttlerRosterMsg { Props = new int[50], At = new Vector3[50] };
            for (int i = 0; i < 50; i++) { big.Props[i] = ScuttlerCrew.FirstId + 5000 + i; big.At[i] = Dinghy.Spawn; }
            session.ToAll(big, true);
            Signal(t, "roster-big");
            yield return WaitSignal(t, "roster-big-checked", 20f);
            session.ToAll(new ScuttlerRosterMsg { Props = new[] { s.Prop.Id, BelowScuttlerRange }, At = new[] { s.Prop.Body.position, Dinghy.Spawn } }, true);
            Signal(t, "roster-low");
            yield return WaitSignal(t, "roster-low-checked", 20f);
            t.Report("hostStillHasOneScuttler", ScuttlerCrew.Instance.All.Count == 1);
        }

        IEnumerator JoinerBadRosters(AutoTest t)
        {
            yield return WaitSignal(t, "roster-real", 40f);
            int real = HasSignal(t, "roster-real") ? int.Parse(File.ReadAllText(SignalPath(t, "roster-real")), CultureInfo.InvariantCulture) : -1;
            var crew = ScuttlerCrew.Instance;
            yield return AutoTest.Until(() => crew.All.Count == 1 && crew.ById(real) != null, 10f);
            bool start = crew.All.Count == 1 && crew.ById(real) != null;
            Signal(t, "roster-seen");
            yield return WaitSignal(t, "roster-big", 20f);
            yield return new WaitForSeconds(1f);   // reliable and ordered: long enough for the roster to have arrived
            bool bigIgnored = start && crew.All.Count == 1 && crew.ById(real) != null;
            int afterBig = crew.All.Count;
            Signal(t, "roster-big-checked");
            yield return WaitSignal(t, "roster-low", 20f);
            yield return new WaitForSeconds(1f);
            bool lowIgnored = start && crew.ById(BelowScuttlerRange) == null && crew.ById(real) != null;
            int afterLow = crew.All.Count;
            Signal(t, "roster-low-checked");
            t.Report("joinerScuttlersAfterBigRoster", afterBig);
            t.Report("joinerScuttlersAfterLowIdRoster", afterLow);
            t.Report("oversizedRosterIgnored", bigIgnored);
            t.Report("outOfRangeIdIgnored", lowIgnored);
            t.Report("scuttlerCountUnchanged", start && afterBig == 1 && afterLow == 1);
        }

        // Host: the Scuttler's position while it walks on its own (free, not held), for the joiner's gap check.
        IEnumerator RecordWalking(Scuttler s, List<ScuttlerSample> into)
        {
            while (s != null && session.InSession)
            {
                if (s.Phase == ScuttlerPhase.Walking && s.Prop.Mode == PropMode.Free && s.Prop.Holder == -1)
                    into.Add(new ScuttlerSample { Wall = DateTime.UtcNow.Ticks, Pos = s.transform.position });
                yield return null;
            }
        }

        // The time of the first change to site at or after `from`, or -1.
        static float FirstChange(List<(int site, float at)> events, int site, float from)
        {
            foreach (var e in events) if (e.site == site && e.at >= from) return e.at;
            return -1f;
        }

        static bool SameStates(HoleState[] a, HoleState[] b)
        {
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        // ---- scuttler-loop -----------------------------------------------------------------------

        IEnumerator ScuttlerLoop(AutoTest t)
        {
            if (t.IsHost) { yield return ScuttlerLoopHost(t); yield break; }

            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) { yield return LeaveSession(); yield break; }
            var windUp = new WindUpWatch();
            t.StartCoroutine(WatchWindUp(windUp));
            yield return WaitSignal(t, "ready", 40f);
            player.TeleportToDeck(JoinerWatchSpot);
            yield return WaitSignal(t, "punched", 40f);
            yield return AutoTest.Until(() => windUp.Done, 3f);   // the synced phase arrives a little after the host's
            ReportWindUp(t, windUp);
            int x = HasSignal(t, "punched") ? int.Parse(File.ReadAllText(SignalPath(t, "punched")), CultureInfo.InvariantCulture) : -1;
            Scuttler s = TheScuttler();
            yield return AutoTest.Until(() => x >= 0 && SiteOf(x).Leaking, 3f);
            t.Report("joinerSawItsHole", x >= 0 && SiteOf(x).Leaking);
            if (s == null || x < 0) { yield return LeaveSession(); yield break; }
            bool grabbed = false;
            yield return Grab(s.Prop, g => grabbed = g);
            t.Report("joinerGrabbedScuttler", grabbed);
            yield return StandAt(x, WorkSpot[x]);
            yield return null;
            bool pressed = carry.PressUse();
            yield return AutoTest.Until(() => SiteOf(x).Fix == FixKind.Jam && s.Prop.Mode == PropMode.Jammed, 3f);
            t.Report("joinerSawScuttlerJammed", pressed && SiteOf(x).Fix == FixKind.Jam && s.Prop.Mode == PropMode.Jammed);
            player.TeleportToDeck(JoinerWatchSpot);
            yield return WaitSignal(t, "host-done", 45f);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            yield return LeaveSession();
        }

        IEnumerator ScuttlerLoopHost(AutoTest t)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;
            var sim = Sim;
            sim.HostSetSeaIntensity(0f);
            ScuttlerCrew.FastRest = true;
            sim.HostReset();
            for (int i = 0; i < sim.Hull.Sites.Count; i++) sim.HostHit(i);   // all cracked: the next punch opens a hole
            Vector3 watch = new Vector3(0f, 0.1f, -2.6f);
            player.TeleportToDeck(watch);
            yield return new WaitForSeconds(0.5f);
            Scuttler s = TheScuttler();
            t.Report("scuttlerSpawned", s != null);
            if (s == null) yield break;
            var windUp = new WindUpWatch();
            t.StartCoroutine(WatchWindUp(windUp));
            Signal(t, "ready");
            sim.HostCastOff();

            for (float end = Time.realtimeSinceStartup + 20f; Time.realtimeSinceStartup < end && s.Phase != ScuttlerPhase.WindUp;)
            {
                player.LookAt(s.transform.position);
                yield return null;
            }
            int x = s.Phase == ScuttlerPhase.WindUp ? s.TargetSite : -1;
            ScuttlerCrew.FastRest = false;   // a normal rest after this punch, so it is still around for the joiner
            if (x >= 0)
            {
                // The tell, framed with the Scuttler and its target in view.
                Vector3 mid = (s.transform.position + SitePos(x)) * 0.5f;
                Vector3 facing = SitePos(x) - s.transform.position;   // it faces its target: frame it from the front if the deck allows
                player.TeleportToDeck(ShotSpot(mid, players.AvatarOf(joiner), 2f, new Vector3(facing.x, 0f, facing.z).normalized));
                player.LookAt(mid + Vector3.up * 0.15f);
                yield return new WaitForSeconds(0.35f);
                if (s.Phase == ScuttlerPhase.WindUp) yield return t.Shot("windup");
                t.Report("windUpShotDuringWindUp", s.Phase == ScuttlerPhase.WindUp);
                yield return WindUpCloseShots(t, s);
            }
            yield return AutoTest.Until(() => x >= 0 && SiteOf(x).Leaking, 3f);
            bool punched = x >= 0 && SiteOf(x).Leaking && SiteOf(x).State == HoleState.Small;
            t.Report("scuttlerPunchedAHole", punched);
            yield return AutoTest.Until(() => windUp.Done, 3f);
            ReportWindUp(t, windUp);
            player.TeleportToDeck(watch);
            Signal(t, "punched", x.ToString(CultureInfo.InvariantCulture));
            if (!punched) yield break;

            // Who last held it before it went into the hole.
            int lastHolder = -1;
            for (float end = Time.realtimeSinceStartup + 30f; Time.realtimeSinceStartup < end && carry.Fixes.JammedPropAt(x) != s.Prop.Id;)
            {
                if (s.Prop.Holder != -1) lastHolder = s.Prop.Holder;
                yield return null;
            }
            bool jammed = carry.Fixes.JammedPropAt(x) == s.Prop.Id && SiteOf(x).Fix == FixKind.Jam;
            t.Report("joinerJammedScuttlerInItsOwnHole", jammed && lastHolder == joiner);
            if (!jammed) { Signal(t, "host-done"); yield break; }
            float jamStart = Time.time, f0 = sim.Hull.Flood01, fMax = f0;
            bool stopped = true;
            bool shot = false;
            while (carry.Fixes.JammedPropAt(x) == s.Prop.Id && Time.time - jamStart < ScuttlerBrain.JamSeconds + 4f)
            {
                stopped &= SiteOf(x).Fix == FixKind.Jam && !SiteOf(x).Leaking && sim.Hull.InflowLitresPerSecond(sim.SiteUnderWater) == 0f;
                fMax = Mathf.Max(fMax, sim.Hull.Flood01);
                if (!shot && Time.time - jamStart > 1f)
                {
                    shot = true;
                    Vector3 hole = SitePos(x);
                    player.TeleportToDeck(ShotSpot(hole, players.AvatarOf(joiner), 1.7f, Vector3.zero));
                    player.LookAt(hole + Vector3.up * 0.1f);
                    yield return new WaitForSeconds(0.3f);
                    yield return t.Shot("jammed");
                    player.TeleportToDeck(watch);
                }
                yield return null;
            }
            float held = Time.time - jamStart;
            t.Report("loopJamSeconds", held, 19f, 21f);
            t.Report("floodDuringJam", fMax - f0);
            t.Report("leakStoppedWhileJammed", stopped && held >= 19f && fMax <= f0 + 1e-5f);

            float fPop = sim.Hull.Flood01;
            yield return new WaitForSeconds(3f);
            t.Report("floodAfterPop", sim.Hull.Flood01 - fPop);
            t.Report("poppedOutAndLeakResumed", s.Phase == ScuttlerPhase.Hiding && s.Prop.Mode == PropMode.Free && carry.Fixes.JammedPropAt(x) == -1
                && SiteOf(x).Leaking && sim.Hull.Flood01 > fPop + 0.002f);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            Signal(t, "host-done");
            yield return WaitForPlayerToLeave(joiner, 10f);
        }

        // Both windows of scuttler-loop, over every frame of the first wind-up this window draws (read at the end of the frame,
        // after the looks have moved): the farthest a pupil gets from its eye's centre, in the eye's own space, over the eye's
        // radius (half its mesh's width: 0.5 on the grey box), and the largest turn of ArmL from rest (no turn: the looks set
        // the arms to their swing alone).
        sealed class WindUpWatch
        {
            public bool Done;
            public int Frames;
            public float PupilRadii, ArmDeg;
        }

        static IEnumerator WatchWindUp(WindUpWatch w)
        {
            bool started = false, readable = true;
            for (float end = Time.realtimeSinceStartup + 60f; Time.realtimeSinceStartup < end;)
            {
                yield return new WaitForEndOfFrame();
                Scuttler s = TheScuttler();
                if (s == null) continue;
                if (s.Phase != ScuttlerPhase.WindUp)
                {
                    if (started) break;
                    continue;
                }
                started = true;
                w.Frames++;
                for (int i = 0; i < 2; i++)
                {
                    float r = PupilInEyeRadii(s.Pupil(i));
                    if (float.IsNaN(r)) readable = false;
                    else w.PupilRadii = Mathf.Max(w.PupilRadii, r);
                }
                Transform arm = s.Arm(0);
                if (arm != null) w.ArmDeg = Mathf.Max(w.ArmDeg, Quaternion.Angle(arm.localRotation, Quaternion.identity));
            }
            if (!readable) w.PupilRadii = float.NaN;
            w.Done = started;
        }

        static float PupilInEyeRadii(Transform pupil)
        {
            Transform eye = pupil != null ? pupil.parent : null;
            var filter = eye != null ? eye.GetComponent<MeshFilter>() : null;
            if (filter == null || filter.sharedMesh == null) return float.NaN;
            Bounds b = filter.sharedMesh.bounds;
            float radius = b.size.x * 0.5f;
            return radius > 0f ? (pupil.localPosition - b.center).magnitude / radius : float.NaN;
        }

        static void ReportWindUp(AutoTest t, WindUpWatch w)
        {
            Debug.Log("scuttler-loop: wind-up watched over " + w.Frames + " frames: pupil farthest " + w.PupilRadii.ToString("F4", CultureInfo.InvariantCulture)
                + " eye radii, ArmL farthest " + w.ArmDeg.ToString("F1", CultureInfo.InvariantCulture) + " degrees from rest");
            t.Report("pupilFarthestInEyeRadii", w.Done ? w.PupilRadii : float.NaN, 0f, 1f);
            t.Report("armsFlailInWindUp", ArtLibrary.Greybox || (w.Done && w.ArmDeg > ArmsFlailDeg));
        }

        const float ArmsFlailDeg = 20f;

        // Host: close pictures through the rest of the wind-up (windup-close-1 to -4), the rig stopped: 0.9 m out and 0.35 m
        // up, the least turn off its face that keeps the camera over the deck.
        IEnumerator WindUpCloseShots(AutoTest t, Scuttler s)
        {
            var rig = player.Rig;
            Transform looks = s.transform.Find("Looks");
            if (rig == null || looks == null) yield break;
            bool was = rig.enabled;
            rig.enabled = false;
            for (int k = 1; k <= 4 && s.Phase == ScuttlerPhase.WindUp; k++)
            {
                Vector3 c = s.transform.position, face = looks.forward;
                face.y = 0f;
                face = face.sqrMagnitude > 1e-4f ? face.normalized : Vector3.back;
                Vector3 cam = c + Vector3.up * 1.2f + face * 0.3f;   // over it, if no side fits
                foreach (float deg in new[] { 40f, -40f, 80f, -80f, 120f, -120f })
                {
                    Vector3 at = c + Quaternion.Euler(0f, deg, 0f) * face * 0.9f + Vector3.up * 0.35f;
                    if (Mathf.Abs(at.x) <= 0.95f && Mathf.Abs(at.z) <= 2.5f) { cam = at; break; }
                }
                rig.transform.SetPositionAndRotation(cam, Quaternion.LookRotation(c + Vector3.up * 0.05f - cam, Vector3.up));
                yield return t.Shot("windup-close-" + k);
                yield return new WaitForSeconds(0.07f);
            }
            rig.enabled = was;
        }

        static Vector3 ClampDeck(Vector3 p) => new Vector3(Mathf.Clamp(p.x, -1.05f, 1.05f), 0.1f, Mathf.Clamp(p.z, -2.6f, 2.6f));

        // Host: a spot on deck about `distance` from target whose view of it passes furthest from the other player's avatar,
        // leaning toward the `prefer` side (a unit direction from the target, or zero for no preference).
        static Vector3 ShotSpot(Vector3 target, Transform avoid, float distance, Vector3 prefer)
        {
            Vector3 best = ClampDeck(target + Vector3.back * distance);
            float bestClear = float.NegativeInfinity;
            for (int k = 0; k < 16; k++)
            {
                Vector3 spot = ClampDeck(target + Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.back * distance);
                if (Horizontal(spot - target) < distance * 0.6f) continue;   // squeezed against a wall: too close
                float clear = (avoid == null ? 0f : Mathf.Min(1f, DistanceToSegment(avoid.position, spot, target)))
                    + Vector3.Dot(new Vector3(spot.x - target.x, 0f, spot.z - target.z).normalized, prefer);
                if (clear > bestClear) { bestClear = clear; best = spot; }
            }
            return best;
        }

        static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector2 p2 = new(p.x, p.z), a2 = new(a.x, a.z), b2 = new(b.x, b.z), ab = b2 - a2;
            float u = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p2 - a2, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(p2, a2 + ab * u);
        }

        // ---- position samples -------------------------------------------------------------------

        struct ScuttlerSample { public long Wall; public Vector3 Pos; }

        static void WriteScuttlerSamples(string path, List<ScuttlerSample> samples)
        {
            var c = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            foreach (var s in samples)
                sb.Append(s.Wall.ToString(c)).Append(' ').Append(s.Pos.x.ToString("R", c)).Append(' ')
                  .Append(s.Pos.y.ToString("R", c)).Append(' ').Append(s.Pos.z.ToString("R", c)).Append('\n');
            File.WriteAllText(path + ".tmp", sb.ToString());
            File.Move(path + ".tmp", path);
        }

        static List<ScuttlerSample> ReadScuttlerSamples(string path)
        {
            var c = CultureInfo.InvariantCulture;
            var list = new List<ScuttlerSample>();
            foreach (string line in File.ReadAllLines(path))
            {
                string[] f = line.Split(' ');
                if (f.Length != 4) continue;
                list.Add(new ScuttlerSample { Wall = long.Parse(f[0], c), Pos = new Vector3(float.Parse(f[1], c), float.Parse(f[2], c), float.Parse(f[3], c)) });
            }
            return list;
        }

        // The host's position at wall time k, from the two samples around it; false outside them or across a gap of more than
        // 0.1 s (the host records only while the Scuttler walks, so the samples come in separate stretches).
        static bool InterpolateScuttler(List<ScuttlerSample> s, long k, out Vector3 pos)
        {
            pos = default;
            if (s.Count < 2 || k < s[0].Wall || k > s[s.Count - 1].Wall) return false;
            int lo = 0, hi = s.Count - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (s[mid].Wall <= k) lo = mid; else hi = mid;
            }
            long span = s[hi].Wall - s[lo].Wall;
            if (span > TimeSpan.TicksPerSecond / 10) return false;
            pos = Vector3.Lerp(s[lo].Pos, s[hi].Pos, span > 0 ? (float)(k - s[lo].Wall) / span : 0f);
            return true;
        }
    }
}
