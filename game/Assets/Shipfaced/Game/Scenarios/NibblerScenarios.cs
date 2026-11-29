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
    // Task 10 scenarios, paired, in the dinghy scene. The rest between punches is FastRestSeconds (NibblerCrew.FastRest, as
    // -fast would set it); the 30 s swim-back and the 20 s jam are real, so `nibbler` runs with unity.ps1 -TimeoutSec.
    //   nibbler:       host: nothing happens at the dock; the first punch lands at the end of the wind-up and raises the
    //                   targeted site by exactly one step; shoved away mid wind-up it does not punch; a grab mid wind-up cancels the punch; let go, it is dazed about 1 s;
    //                   thrown overboard it becomes a floater and is back aboard at the ladder after 30 s; jammed in a hole it
    //                   holds 20 s and hops out. joiner: sees the wind-up through the synced phase and hears the giggle start,
    //                   and its copy of the walking Nibbler stays within 0.5 m of the host's. First, at the dock, the host
    //                   sends two bad rosters through NetSession.ToAll (50 ids; an id below the Nibbler range) and the joiner
    //                   must ignore them (oversizedRosterIgnored, outOfRangeIdIgnored, nibblerCountUnchanged).
    //   nibbler-loop:  every site cracked first, so the first punch opens a hole wherever it lands; the joiner grabs the
    //                   Nibbler and jams it into that very hole; the hull takes no water from it for the 20 s, then it pops
    //                   out and the leak resumes. Screenshots of the wind-up (and windup-close-1 to -4) and of the jam. Both
    //                   windows watch the first wind-up frame by frame: the pupils stay inside their eyes
    //                   (pupilFarthestInEyeRadii) and, with a model, ArmL flails (armsFlailInWindUp; true with -greybox).
    //   nibbler-opening: real rests (not -fast), pinned seeds, a calm sea, sim.HostCastOff directly. One Nibbler on voyage
    //                   one: its first wind-up 4 to 12 s after cast-off, its first hit only cracks, its second walk goes back
    //                   to the cracked spot (and so on two more seeds with the short rest), its second wind-up 16 to 30 s
    //                   after the first, the first leak 20 to 45 s after cast-off. Then voyage seven (wind-ups 8 to 17 s
    //                   apart), then five Nibblers on voyage five with the short rest for 25 s: each punches, none stuck on
    //                   another. The joiner has the same Nibbler ids and sees each wind-up within 0.5 s of the host.
    sealed partial class FixScenarios
    {
        static void RegisterNibbler(Func<FixScenarios> get)
        {
            AutoTest.Register("nibbler", Scene, t => get().NibblerRun(t));
            AutoTest.Register("nibbler-loop", Scene, t => get().NibblerLoop(t));
            AutoTest.Register("nibbler-two", Scene, t => get().NibblerTwo(t));   // in NibblerScenarios.Two.cs
            AutoTest.Register("nibbler-opening", Scene, t => get().NibblerOpening(t));
            AutoTest.Register("nibbler-struggle", Scene, t => get().NibblerStruggle(t));   // in NibblerScenarios.Struggle.cs
            AutoTest.Register("salvage-drift", Scene, t => get().SalvageDrift(t));   // in SalvageScenarios.cs
            AutoTest.Register("salvage-hands", Scene, t => get().SalvageHands(t));   // in SalvageScenarios.cs
            AutoTest.Register("salvage-gadget", Scene, t => get().SalvageGadget(t));   // in SalvageScenarios.cs
            AutoTest.Register("salvage-harpoon", Scene, t => get().SalvageHarpoon(t));   // in SalvageScenarios.cs
            AutoTest.Register("salvage-pay", Scene, t => get().SalvagePay(t), runFlow: true);   // in SalvageScenarios.cs
        }

        static Nibbler TheNibbler()
        {
            var crew = NibblerCrew.Instance;
            return crew != null && crew.All.Count > 0 ? crew.All[0] : null;
        }

        static HoleState[] SiteStates()
        {
            var a = new HoleState[Sim.Hull.Sites.Count];
            for (int i = 0; i < a.Length; i++) a[i] = SiteOf(i).State;
            return a;
        }

        const string NibblerSamplesFile = "nibbler-host-samples.txt";
        static readonly Vector3 JoinerWatchSpot = new(0.3f, 0.1f, -1.2f);

        // ---- nibbler ----------------------------------------------------------------------------

        IEnumerator NibblerRun(AutoTest t)
        {
            if (t.IsHost) { yield return NibblerRunHost(t); yield break; }

            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) { yield return LeaveSession(); yield break; }
            yield return JoinerBadRosters(t);
            yield return WaitSignal(t, "sailing", 40f);   // after the host's reset, so this is the Nibbler that stays
            player.TeleportToDeck(JoinerWatchSpot);
            Nibbler s = TheNibbler();
            t.Report("joinerHasNibbler", s != null);
            bool sawWindUp = false, heard = false;
            int giggles0 = s != null ? s.GiggleStarts : 0;
            var mine = new List<NibblerSample>();
            for (float end = Time.realtimeSinceStartup + 140f; Time.realtimeSinceStartup < end && !HasSignal(t, "host-done");)
            {
                s = TheNibbler();
                if (s != null)
                {
                    player.LookAt(s.transform.position);
                    if (s.Phase == NibblerPhase.WindUp)
                    {
                        sawWindUp = true;
                        heard |= s.Giggling;
                    }
                    if (s.Phase == NibblerPhase.Walking && s.Prop.Mode == PropMode.Free && s.Prop.Holder == -1)
                        mine.Add(new NibblerSample { Wall = DateTime.UtcNow.Ticks, Pos = s.transform.position });
                }
                yield return null;
            }
            t.Report("sawGiggleEvent", sawWindUp && s != null && s.GiggleStarts > giggles0);
            t.Report("joinerHeardGiggle", heard);

            string path = Path.Combine(t.OutputDir, NibblerSamplesFile);
            List<NibblerSample> host = File.Exists(path) ? ReadNibblerSamples(path) : new List<NibblerSample>();
            float gap = 0f;
            int matched = 0;
            foreach (var j in mine)
            {
                if (!InterpolateNibbler(host, j.Wall, out Vector3 h)) continue;
                matched++;
                gap = Mathf.Max(gap, Vector3.Distance(h, j.Pos));
            }
            t.Report("nibblerSamplesMatched", matched, 30f, float.PositiveInfinity);
            t.Report("nibblerPositionGapM", matched > 0 ? gap : float.NaN, 0f, 0.5f);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            yield return LeaveSession();
        }

        IEnumerator NibblerRunHost(AutoTest t)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;
            var sim = Sim;
            sim.HostSetSeaIntensity(0f);
            NibblerCrew.FastRest = true;
            sim.HostReset();
            t.StartCoroutine(KeepDry());
            player.TeleportToDeck(Dinghy.Spawn);
            yield return new WaitForSeconds(0.5f);
            Nibbler s = TheNibbler();
            t.Report("nibblerSpawned", s != null && s.Prop != null && s.Phase == NibblerPhase.Hiding);
            if (s == null) yield break;
            yield return HostBadRosters(t, s);

            // Every site change, with when it happened (SiteChanged fires inside HostHit, so the time is the punch's step).
            var events = new List<(int site, float at)>();
            Action<int> onSite = i => events.Add((i, Time.time));
            sim.SiteChanged += onSite;
            var walking = new List<NibblerSample>();
            t.StartCoroutine(RecordWalking(s, walking));

            // At the dock: 6 s with the short rest, and nothing happens.
            Vector3 p0 = s.transform.position;
            HoleState[] dock0 = SiteStates();
            int giggles0 = s.GiggleStarts;
            bool idle = true;
            float moved = 0f;
            for (float end = Time.realtimeSinceStartup + 6f; Time.realtimeSinceStartup < end;)
            {
                idle &= s.Phase == NibblerPhase.Hiding && sim.Clock.Phase == VoyagePhase.Dock;
                moved = Mathf.Max(moved, Vector3.Distance(s.transform.position, p0));
                yield return null;
            }
            t.Report("idleAtDockMoveM", moved);
            t.Report("idleAtDock", idle && moved < 0.05f && s.GiggleStarts == giggles0 && SameStates(dock0, SiteStates()));

            sim.HostCastOff();
            Signal(t, "sailing");

            // 1. The first punch: after the full wind-up, one step on the target site and nothing else.
            HoleState[] before = SiteStates();
            for (float end = Time.realtimeSinceStartup + 20f; Time.realtimeSinceStartup < end && s.Phase != NibblerPhase.WindUp;)
            {
                before = SiteStates();
                yield return null;
            }
            bool wound = s.Phase == NibblerPhase.WindUp;
            float windStart = s.PhaseSince;
            int site = s.TargetSite;
            t.Report("firstWindUpSite", site);
            yield return AutoTest.Until(() => s.Phase != NibblerPhase.WindUp, 3f);
            yield return null;
            float hitAt = FirstChange(events, site, windStart - 1e-3f);
            t.Report("windUpSeconds", hitAt >= 0f ? hitAt - windStart : float.NaN, 1.4f, 1.7f);
            t.Report("punchLandedAfterWindUp", wound && site >= 0 && hitAt - windStart >= 1.4f && s.Phase == NibblerPhase.Hiding);
            HoleState[] after = SiteStates();
            bool oneStep = site >= 0 && after[site] == before[site] + 1;
            for (int i = 0; i < after.Length; i++) if (i != site) oneStep &= after[i] == before[i];
            t.Report("punchRaisedDamage", wound && oneStep);

            // 1b. Shoved away mid wind-up (by velocity, on physics steps, as a bump would): the wind-up is lost, no punch.
            yield return AutoTest.Until(() => s.Phase == NibblerPhase.WindUp, 25f);
            bool woundS = s.Phase == NibblerPhase.WindUp;
            float windStartS = s.PhaseSince;
            int siteS = s.TargetSite;
            int punchesS = s.Punches;
            if (woundS)
            {
                Vector3 away = s.transform.position - SitePos(siteS);
                away.y = 0f;
                if (away.sqrMagnitude < 1e-4f) away = new Vector3(-SitePos(siteS).x, 0f, -SitePos(siteS).z);
                away = away.normalized * 3f;
                for (float end = Time.time + 0.6f; Time.time < end && s.Phase == NibblerPhase.WindUp;)
                {
                    yield return new WaitForFixedUpdate();
                    var rb = s.Prop.Body;
                    if (!rb.isKinematic) rb.linearVelocity = new Vector3(away.x, rb.linearVelocity.y, away.z);
                }
            }
            float cancelledAt = s.Phase != NibblerPhase.WindUp ? s.PhaseSince : -1f;
            float shovedTo = Horizontal(s.transform.position - SitePos(siteS >= 0 ? siteS : 0));
            while (Time.time < windStartS + 3f) yield return null;
            t.Report("shovedToM", shovedTo);
            t.Report("shovedAwayCancelsPunch", woundS && cancelledAt >= 0f && cancelledAt - windStartS < NibblerBrain.WindUpSeconds
                && s.Punches == punchesS && FirstChange(events, siteS, windStartS - 1e-3f) < 0f);

            // 2. A grab mid wind-up: the punch never lands.
            yield return AutoTest.Until(() => s.Phase == NibblerPhase.WindUp, 25f);
            bool wound2 = s.Phase == NibblerPhase.WindUp;
            float windStart2 = s.PhaseSince;
            int site2 = s.TargetSite;
            bool grabbed = false;
            yield return Grab(s.Prop, g => grabbed = g);
            float grabbedAt = Time.time;
            bool heldBeforePunch = grabbed && s.Phase == NibblerPhase.Held && grabbedAt - windStart2 < NibblerBrain.WindUpSeconds;
            // Somewhere safe to let go: the middle of the boat, the hold point over the floor.
            player.TeleportToDeck(new Vector3(0f, 0.1f, -1.5f));
            player.LookAt(new Vector3(0f, 0.4f, 0.5f));
            bool heldThroughout = true;
            while (Time.time < windStart2 + 3f)
            {
                heldThroughout &= s.Phase == NibblerPhase.Held;
                yield return null;
            }
            t.Report("grabbedMidWindUpAfterSeconds", grabbedAt - windStart2);
            t.Report("grabCancelledPunch", wound2 && heldBeforePunch && heldThroughout && site2 >= 0 && FirstChange(events, site2, windStart2 - 1e-3f) < 0f);

            // Let go: dazed for about a second before the brain picks up again.
            carry.Drop();
            float releasedAt = Time.time;
            yield return AutoTest.Until(() => s.Phase != NibblerPhase.Held, 3f);
            t.Report("releasedStunSeconds", s.Phase == NibblerPhase.Hiding ? s.PhaseSince - releasedAt : float.NaN, 0.9f, 1.3f);

            // 3. Thrown overboard: a swimmer, back up the ladder after 30 s.
            yield return Grab(s.Prop, g => grabbed = g);
            t.Report("grabbedToThrow", grabbed);
            player.TeleportToDeck(new Vector3(-0.9f, 0.1f, 0f));
            player.LookAt(new Vector3(-5f, 2.2f, 0f));
            yield return new WaitForSeconds(0.6f);
            carry.Throw();
            yield return AutoTest.Until(() => s.Phase == NibblerPhase.Overboard, 4f);
            t.Report("thrownOverboardBecameSwimmer", grabbed && s.Phase == NibblerPhase.Overboard && s.Prop.Mode == PropMode.Floating);
            float overStart = s.PhaseSince;
            player.TeleportToDeck(Dinghy.Spawn);
            yield return AutoTest.UntilGameTime(() => s.Phase != NibblerPhase.Overboard, NibblerBrain.SwimBackSeconds + 6f);
            Vector3 back = s.transform.position;
            t.Report("returnedAfterSeconds", s.Phase == NibblerPhase.Hiding ? s.PhaseSince - overStart : float.NaN, 29f, 32f);
            t.Report("returnedUpTheLadder", s.Phase == NibblerPhase.Hiding && s.Prop.Mode == PropMode.Free
                && Horizontal(back - Dinghy.LadderTop) < 1f && back.y > 0f && back.y < 1f);

            // 4. Jammed into a hole (the first punch's site, opened by the host): 20 s, then it hops out.
            int j = site >= 0 ? site : 0;
            while (!SiteOf(j).Leaking && SiteOf(j).Fix == FixKind.None) sim.HostHit(j);
            yield return Grab(s.Prop, g => grabbed = g);
            t.Report("grabbedToJam", grabbed);
            yield return StandAt(j, WorkSpot[j]);
            yield return null;
            carry.PressUse();
            yield return AutoTest.Until(() => s.Phase == NibblerPhase.Jammed, 2f);
            bool jammed = s.Phase == NibblerPhase.Jammed && carry.Fixes.JammedPropAt(j) == s.Prop.Id && SiteOf(j).Fix == FixKind.Jam;
            t.Report("jammedInHole", jammed);
            float jamStart = s.PhaseSince;
            player.TeleportToDeck(Dinghy.Spawn);
            yield return AutoTest.UntilGameTime(() => s.Phase != NibblerPhase.Jammed, NibblerBrain.JamSeconds + 4f);
            float jamSeconds = s.Phase == NibblerPhase.Hiding ? s.PhaseSince - jamStart : float.NaN;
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
            WriteNibblerSamples(Path.Combine(t.OutputDir, NibblerSamplesFile), walking);
            t.Report("hostWalkingSamples", walking.Count, 30f, float.PositiveInfinity);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            NibblerCrew.FastRest = false;
            Signal(t, "host-done");
            yield return WaitForPlayerToLeave(joiner, 10f);
        }

        // Bad rosters straight through NetSession.ToAll: 50 ids (all in the Nibbler range), then the real Nibbler plus an id
        // below the range. The joiner must ignore the first, skip the bad id in the second, and still hold exactly its one.
        const int BelowNibblerRange = NibblerCrew.FirstId - 1;

        IEnumerator HostBadRosters(AutoTest t, Nibbler s)
        {
            Signal(t, "roster-real", s.Prop.Id.ToString(CultureInfo.InvariantCulture));
            yield return WaitSignal(t, "roster-seen", 20f);
            var big = new NibblerRosterMsg { Props = new int[50], At = new Vector3[50] };
            for (int i = 0; i < 50; i++) { big.Props[i] = NibblerCrew.FirstId + 5000 + i; big.At[i] = Dinghy.Spawn; }
            session.ToAll(big, true);
            Signal(t, "roster-big");
            yield return WaitSignal(t, "roster-big-checked", 20f);
            session.ToAll(new NibblerRosterMsg { Props = new[] { s.Prop.Id, BelowNibblerRange }, At = new[] { s.Prop.Body.position, Dinghy.Spawn } }, true);
            Signal(t, "roster-low");
            yield return WaitSignal(t, "roster-low-checked", 20f);
            t.Report("hostStillHasOneNibbler", NibblerCrew.Instance.All.Count == 1);
        }

        IEnumerator JoinerBadRosters(AutoTest t)
        {
            yield return WaitSignal(t, "roster-real", 40f);
            int real = HasSignal(t, "roster-real") ? int.Parse(File.ReadAllText(SignalPath(t, "roster-real")), CultureInfo.InvariantCulture) : -1;
            var crew = NibblerCrew.Instance;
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
            bool lowIgnored = start && crew.ById(BelowNibblerRange) == null && crew.ById(real) != null;
            int afterLow = crew.All.Count;
            Signal(t, "roster-low-checked");
            t.Report("joinerNibblersAfterBigRoster", afterBig);
            t.Report("joinerNibblersAfterLowIdRoster", afterLow);
            t.Report("oversizedRosterIgnored", bigIgnored);
            t.Report("outOfRangeIdIgnored", lowIgnored);
            t.Report("nibblerCountUnchanged", start && afterBig == 1 && afterLow == 1);
        }

        // Host: the Nibbler's position while it walks on its own (free, not held), for the joiner's gap check.
        IEnumerator RecordWalking(Nibbler s, List<NibblerSample> into)
        {
            while (s != null && session.InSession)
            {
                if (s.Phase == NibblerPhase.Walking && s.Prop.Mode == PropMode.Free && s.Prop.Holder == -1)
                    into.Add(new NibblerSample { Wall = DateTime.UtcNow.Ticks, Pos = s.transform.position });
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

        // ---- nibbler-loop -----------------------------------------------------------------------

        IEnumerator NibblerLoop(AutoTest t)
        {
            if (t.IsHost) { yield return NibblerLoopHost(t); yield break; }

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
            Nibbler s = TheNibbler();
            yield return AutoTest.Until(() => x >= 0 && SiteOf(x).Leaking, 3f);
            t.Report("joinerSawItsHole", x >= 0 && SiteOf(x).Leaking);
            if (s == null || x < 0) { yield return LeaveSession(); yield break; }
            bool grabbed = false;
            yield return Grab(s.Prop, g => grabbed = g);
            t.Report("joinerGrabbedNibbler", grabbed);
            yield return StandAt(x, WorkSpot[x]);
            yield return null;
            bool pressed = carry.PressUse();
            yield return AutoTest.Until(() => SiteOf(x).Fix == FixKind.Jam && s.Prop.Mode == PropMode.Jammed, 3f);
            t.Report("joinerSawNibblerJammed", pressed && SiteOf(x).Fix == FixKind.Jam && s.Prop.Mode == PropMode.Jammed);
            player.TeleportToDeck(JoinerWatchSpot);
            yield return WaitSignal(t, "host-done", 45f);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            yield return LeaveSession();
        }

        IEnumerator NibblerLoopHost(AutoTest t)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;
            var sim = Sim;
            sim.HostSetSeaIntensity(0f);
            NibblerCrew.FastRest = true;
            sim.HostReset();
            for (int i = 0; i < sim.Hull.Sites.Count; i++) sim.HostHit(i);   // all cracked: the next punch opens a hole
            Vector3 watch = new Vector3(0f, 0.1f, -2.6f);
            player.TeleportToDeck(watch);
            yield return new WaitForSeconds(0.5f);
            Nibbler s = TheNibbler();
            t.Report("nibblerSpawned", s != null);
            if (s == null) yield break;
            var windUp = new WindUpWatch();
            t.StartCoroutine(WatchWindUp(windUp));
            Signal(t, "ready");
            sim.HostCastOff();

            for (float end = Time.realtimeSinceStartup + 20f; Time.realtimeSinceStartup < end && s.Phase != NibblerPhase.WindUp;)
            {
                player.LookAt(s.transform.position);
                yield return null;
            }
            int x = s.Phase == NibblerPhase.WindUp ? s.TargetSite : -1;
            NibblerCrew.FastRest = false;   // a normal rest after this punch, so it is still around for the joiner
            if (x >= 0)
            {
                // The tell, framed with the Nibbler and its target in view.
                Vector3 mid = (s.transform.position + SitePos(x)) * 0.5f;
                Vector3 facing = SitePos(x) - s.transform.position;   // it faces its target: frame it from the front if the deck allows
                player.TeleportToDeck(ShotSpot(mid, players.AvatarOf(joiner), 2f, new Vector3(facing.x, 0f, facing.z).normalized));
                player.LookAt(mid + Vector3.up * 0.15f);
                yield return new WaitForSeconds(0.35f);
                if (s.Phase == NibblerPhase.WindUp) yield return t.Shot("windup");
                t.Report("windUpShotDuringWindUp", s.Phase == NibblerPhase.WindUp);
                yield return WindUpCloseShots(t, s);
            }
            yield return AutoTest.Until(() => x >= 0 && SiteOf(x).Leaking, 3f);
            bool punched = x >= 0 && SiteOf(x).Leaking && SiteOf(x).State == HoleState.Small;
            t.Report("nibblerPunchedAHole", punched);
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
            t.Report("joinerJammedNibblerInItsOwnHole", jammed && lastHolder == joiner);
            if (!jammed) { Signal(t, "host-done"); yield break; }
            float jamStart = Time.time, f0 = sim.Hull.Flood01, fMax = f0;
            bool stopped = true;
            bool shot = false;
            while (carry.Fixes.JammedPropAt(x) == s.Prop.Id && Time.time - jamStart < NibblerBrain.JamSeconds + 4f)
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
            t.Report("poppedOutAndLeakResumed", s.Phase == NibblerPhase.Hiding && s.Prop.Mode == PropMode.Free && carry.Fixes.JammedPropAt(x) == -1
                && SiteOf(x).Leaking && sim.Hull.Flood01 > fPop + 0.002f);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            Signal(t, "host-done");
            yield return WaitForPlayerToLeave(joiner, 10f);
        }

        // Both windows of nibbler-loop, over every frame of the first wind-up this window draws (read at the end of the frame,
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
                Nibbler s = TheNibbler();
                if (s == null) continue;
                if (s.Phase != NibblerPhase.WindUp)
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
            Debug.Log("nibbler-loop: wind-up watched over " + w.Frames + " frames: pupil farthest " + w.PupilRadii.ToString("F4", CultureInfo.InvariantCulture)
                + " eye radii, ArmL farthest " + w.ArmDeg.ToString("F1", CultureInfo.InvariantCulture) + " degrees from rest");
            t.Report("pupilFarthestInEyeRadii", w.Done ? w.PupilRadii : float.NaN, 0f, 1f);
            t.Report("armsFlailInWindUp", ArtLibrary.Greybox || (w.Done && w.ArmDeg > ArmsFlailDeg));
        }

        const float ArmsFlailDeg = 20f;

        // Host: close pictures through the rest of the wind-up (windup-close-1 to -4), the rig stopped: 0.9 m out and 0.35 m
        // up, the least turn off its face that keeps the camera over the deck.
        IEnumerator WindUpCloseShots(AutoTest t, Nibbler s)
        {
            var rig = player.Rig;
            Transform looks = s.transform.Find("Looks");
            if (rig == null || looks == null) yield break;
            bool was = rig.enabled;
            rig.enabled = false;
            for (int k = 1; k <= 4 && s.Phase == NibblerPhase.WindUp; k++)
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

        // ---- nibbler-opening ----------------------------------------------------------------------

        // Real rests, voyage one. Its draws (first rest, pick, rest, pick) give a first pick of 3 and, without the
        // cracked-first rule, a second pick of 2; and a first rest and rest long enough that the full first rest would put
        // the first leak past 45 s. Found by replaying System.Random's seeded sequence for seeds 1 to 59 (task-1 report).
        const int OpeningSeed = 10;
        // The short rest draws nothing, so these draws are pick, pick: without the rule seed 2 picks 3 then 1, and seed 3
        // picks 1 then 2.
        static readonly int[] OpeningFastSeeds = { 2, 3 };
        const float OpeningFiveSeconds = 25f;
        const string OpeningWindUpsFile = "nibbler-opening-host-windups.txt";

        // One Nibbler's first two walks and wind-ups after a cast-off, and the hull just after its first punch.
        sealed class OpeningWatch
        {
            public float CastOffAt, FirstWindUp = -1f, SecondWindUp = -1f;
            public int FirstTarget = -1, SecondTarget = -1;
            public HoleState[] AfterFirstPunch;
            public bool LeakingAfterFirstPunch;
        }

        IEnumerator NibblerOpening(AutoTest t)
        {
            if (t.IsHost) { yield return NibblerOpeningHost(t); yield break; }

            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) { yield return LeaveSession(); yield break; }
            var crew = NibblerCrew.Instance;
            var mine = new List<KeyValuePair<int, long>>();
            bool watching = true;
            t.StartCoroutine(WatchWindUps(crew, mine, () => watching));
            player.TeleportToDeck(JoinerWatchSpot);
            bool sameIds = true;
            foreach (string name in new[] { "ids-1", "ids-5" })
            {
                yield return WaitSignal(t, name, 150f);
                int[] want = HasSignal(t, name) ? ReadIds(SignalPath(t, name)) : null;
                yield return AutoTest.Until(() => want != null && SameIds(crew, want), 5f);
                bool same = want != null && SameIds(crew, want);
                if (!same) Debug.Log("nibbler-opening: the joiner's Nibbler ids differ from the host's at " + name);
                sameIds &= same;
            }
            yield return WaitSignal(t, "host-done", 90f);
            yield return new WaitForSeconds(1f);   // the last state messages in
            watching = false;

            string path = Path.Combine(t.OutputDir, OpeningWindUpsFile);
            var host = new List<KeyValuePair<int, long>>();
            if (File.Exists(path))
                foreach (string line in File.ReadAllLines(path))
                {
                    string[] f = line.Split(' ');
                    if (f.Length == 2) host.Add(new KeyValuePair<int, long>(int.Parse(f[0], CultureInfo.InvariantCulture), long.Parse(f[1], CultureInfo.InvariantCulture)));
                }
            float gap = 0f;
            int matched = 0;
            var log = new StringBuilder();
            foreach (var j in mine) log.Append(j.Key.ToString(CultureInfo.InvariantCulture)).Append(' ').Append(j.Value.ToString(CultureInfo.InvariantCulture)).Append('\n');
            File.WriteAllText(Path.Combine(t.OutputDir, "nibbler-opening-joiner-windups.txt"), log.ToString());
            foreach (var h in host)
            {
                long best = long.MaxValue;
                foreach (var j in mine) if (j.Key == h.Key) best = Math.Min(best, Math.Abs(j.Value - h.Value));
                if (best == long.MaxValue) continue;
                matched++;
                float s = best / (float)TimeSpan.TicksPerSecond;
                if (s > 0.5f) Debug.Log("nibbler-opening: host wind-up of Nibbler " + h.Key + " at " + h.Value + " has its nearest joiner wind-up " + s.ToString("F3", CultureInfo.InvariantCulture) + " s away");
                gap = Mathf.Max(gap, s);
            }
            t.Report("hostWindUps", host.Count);
            t.Report("joinerWindUpsMatched", matched);
            t.Report("joinerWindUpGapS", host.Count > 0 && matched == host.Count ? gap : float.NaN, 0f, 0.5f);
            t.Report("joinerSeesTheSame", sameIds && host.Count > 0 && matched == host.Count && gap <= 0.5f);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            yield return LeaveSession();
        }

        IEnumerator NibblerOpeningHost(AutoTest t)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;
            var sim = Sim;
            var crew = NibblerCrew.Instance;
            sim.HostSetSeaIntensity(0f);
            NibblerCrew.FastRest = false;
            t.StartCoroutine(KeepDry());
            player.TeleportToDeck(Dinghy.Spawn);
            var windUps = new List<KeyValuePair<int, long>>();
            bool watching = true;
            t.StartCoroutine(WatchWindUps(crew, windUps, () => watching));
            float leakAt = -1f;
            Action<int> onSite = i => { if (leakAt < 0f && SiteOf(i).Leaking) leakAt = Time.time; };
            sim.SiteChanged += onSite;

            // 1. Voyage one, real rests: the short first rest, the first hit cracks, the second goes back to finish it.
            var w = new OpeningWatch();
            yield return OpeningVoyage(t, OpeningSeed, 1, 1, w, "ids-1", () => leakAt >= 0f, 70f);
            t.Report("firstWindUpAfterCastOffS", w.FirstWindUp >= 0f ? w.FirstWindUp - w.CastOffAt : float.NaN, 4f, 12f);
            bool cracked = w.AfterFirstPunch != null && w.FirstTarget >= 0 && w.AfterFirstPunch[w.FirstTarget] == HoleState.Cracked;
            t.Report("firstHitState", w.AfterFirstPunch != null && w.FirstTarget >= 0 ? (float)w.AfterFirstPunch[w.FirstTarget] : float.NaN);
            t.Report("firstHitOnlyCracks", cracked && !w.LeakingAfterFirstPunch);
            t.Report("secondWindUpAfterFirstS", w.FirstWindUp >= 0f && w.SecondWindUp >= 0f ? w.SecondWindUp - w.FirstWindUp : float.NaN, 16f, 30f);
            t.Report("firstLeakAfterCastOffS", leakAt >= 0f ? leakAt - w.CastOffAt : float.NaN, 20f, 45f);
            bool finishes = ReportTargets(t, OpeningSeed, w);

            // 2. Two more seeds, short rests, for the second pick alone.
            NibblerCrew.FastRest = true;
            foreach (int seed in OpeningFastSeeds)
            {
                var f = new OpeningWatch();
                yield return OpeningVoyage(t, seed, 1, 1, f, null, () => f.SecondTarget >= 0, 30f);
                finishes &= ReportTargets(t, seed, f);
            }
            t.Report("secondPunchHitsTheCrackedSpot", finishes);

            // 3. Voyage seven, real rests: the rest between punches is down at the floor.
            NibblerCrew.FastRest = false;
            var v7 = new OpeningWatch();
            yield return OpeningVoyage(t, OpeningSeed, 1, 7, v7, null, () => v7.SecondWindUp >= 0f, 50f);
            t.Report("crewVoyageAtSeven", crew.Voyage);
            t.Report("restAtVoyageSevenS", v7.FirstWindUp >= 0f && v7.SecondWindUp >= 0f ? v7.SecondWindUp - v7.FirstWindUp : float.NaN, 8f, 17f);

            // 4. Five at once (voyage five, short rests): every one gets to punch, none stuck on another.
            NibblerCrew.FastRest = true;
            crew.Seed = OpeningSeed;
            sim.HostReset();
            crew.HostSpawn(5, 5);
            yield return new WaitForSeconds(0.5f);
            int n = crew.All.Count;
            var ids = new StringBuilder();
            for (int i = 0; i < n; i++) ids.Append(i > 0 ? " " : "").Append(crew.All[i].Prop.Id.ToString(CultureInfo.InvariantCulture));
            Signal(t, "ids-5", ids.ToString());
            int exceptions = 0;
            Application.LogCallback onLog = (msg, stack, type) => { if (type == LogType.Exception) exceptions++; };
            Application.logMessageReceived += onLog;
            var closeSince = new float[n, n];
            for (int a = 0; a < n; a++) for (int b = 0; b < n; b++) closeSince[a, b] = -1f;
            float longestClose = 0f;
            sim.HostCastOff();
            for (float end = Time.realtimeSinceStartup + OpeningFiveSeconds; Time.realtimeSinceStartup < end;)
            {
                for (int a = 0; a < n; a++)
                    for (int b = a + 1; b < n; b++)
                    {
                        if (Horizontal(crew.All[a].transform.position - crew.All[b].transform.position) >= 0.2f) { closeSince[a, b] = -1f; continue; }
                        if (closeSince[a, b] < 0f) closeSince[a, b] = Time.time;
                        longestClose = Mathf.Max(longestClose, Time.time - closeSince[a, b]);
                    }
                yield return null;
            }
            Application.logMessageReceived -= onLog;
            bool allPunched = n == 5;
            for (int i = 0; i < n; i++)
            {
                t.Report("fivePunches" + i, crew.All[i].Punches);
                allPunched &= crew.All[i].Punches >= 1;
            }
            t.Report("fiveSpawned", n);
            t.Report("fiveLongestCloseS", longestClose);
            t.Report("fiveExceptions", exceptions);
            t.Report("fiveNibblersNoStall", allPunched && longestClose <= 1f && exceptions == 0);

            sim.SiteChanged -= onSite;
            watching = false;
            var sb = new StringBuilder();
            foreach (var e in windUps) sb.Append(e.Key.ToString(CultureInfo.InvariantCulture)).Append(' ').Append(e.Value.ToString(CultureInfo.InvariantCulture)).Append('\n');
            string path = Path.Combine(t.OutputDir, OpeningWindUpsFile);
            File.WriteAllText(path + ".tmp", sb.ToString());
            File.Move(path + ".tmp", path);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            NibblerCrew.FastRest = false;
            crew.Seed = null;
            Signal(t, "host-done");
            yield return WaitForPlayerToLeave(joiner, 10f);
        }

        // Host: a fresh hull at the dock, n Nibblers for the voyage on the pinned seed, cast off, and the first Nibbler's first
        // two walks and wind-ups recorded into w until done() or the timeout. Signals the Nibbler's id under idsSignal if given.
        IEnumerator OpeningVoyage(AutoTest t, int seed, int n, int voyage, OpeningWatch w, string idsSignal, Func<bool> done, float timeout)
        {
            var sim = Sim;
            var crew = NibblerCrew.Instance;
            crew.Seed = seed;
            sim.HostReset();
            crew.HostSpawn(n, voyage);
            yield return new WaitForSeconds(0.5f);
            Nibbler s = TheNibbler();
            if (s == null) yield break;
            if (idsSignal != null) Signal(t, idsSignal, s.Prop.Id.ToString(CultureInfo.InvariantCulture));
            Action<Nibbler> onPhase = x =>
            {
                if (x.Phase == NibblerPhase.Walking)
                {
                    if (x.Punches == 0 && w.FirstTarget < 0) w.FirstTarget = x.TargetSite;
                    else if (x.Punches == 1 && w.SecondTarget < 0) w.SecondTarget = x.TargetSite;
                }
                else if (x.Phase == NibblerPhase.WindUp)
                {
                    if (x.Punches == 0 && w.FirstWindUp < 0f) w.FirstWindUp = Time.time;
                    else if (x.Punches == 1 && w.SecondWindUp < 0f) w.SecondWindUp = Time.time;
                }
                else if (x.Phase == NibblerPhase.Hiding && x.Punches == 1 && w.AfterFirstPunch == null)
                {
                    w.AfterFirstPunch = SiteStates();
                    for (int i = 0; i < sim.Hull.Sites.Count; i++) w.LeakingAfterFirstPunch |= SiteOf(i).Leaking;
                }
            };
            s.PhaseChanged += onPhase;
            sim.HostCastOff();
            w.CastOffAt = Time.time;
            yield return AutoTest.Until(done, timeout);
            s.PhaseChanged -= onPhase;
            // Not straight into the next reset: a wind-up that has just begun stays on screen long enough for the joiner's
            // per-frame watch to see it before the roster removes this Nibbler.
            yield return new WaitForSeconds(0.5f);
            Debug.Log("nibbler-opening: seed " + seed + ", voyage " + voyage + ": first target " + w.FirstTarget + ", wind-up at "
                + (w.FirstWindUp - w.CastOffAt).ToString("F2", CultureInfo.InvariantCulture) + " s; second target " + w.SecondTarget
                + ", wind-up at " + (w.SecondWindUp - w.CastOffAt).ToString("F2", CultureInfo.InvariantCulture) + " s");
        }

        // A seed's first and second targets, and whether the second was the spot its first punch cracked.
        static bool ReportTargets(AutoTest t, int seed, OpeningWatch w)
        {
            string k = seed.ToString(CultureInfo.InvariantCulture);
            t.Report("firstTargetSeed" + k, w.FirstTarget);
            t.Report("secondTargetSeed" + k, w.SecondTarget);
            return w.FirstTarget >= 0 && w.SecondTarget == w.FirstTarget && w.AfterFirstPunch != null && w.AfterFirstPunch[w.FirstTarget] == HoleState.Cracked;
        }

        // Every window: the wall time each Nibbler starts a wind-up, as this window sees it (id, ticks).
        static IEnumerator WatchWindUps(NibblerCrew crew, List<KeyValuePair<int, long>> into, Func<bool> keepGoing)
        {
            var last = new Dictionary<int, NibblerPhase>();
            while (keepGoing())
            {
                for (int i = 0; i < crew.All.Count; i++)
                {
                    var s = crew.All[i];
                    if (s == null || s.Prop == null) continue;
                    int id = s.Prop.Id;
                    bool had = last.TryGetValue(id, out NibblerPhase was);
                    if (s.Phase == NibblerPhase.WindUp && (!had || was != NibblerPhase.WindUp)) into.Add(new KeyValuePair<int, long>(id, DateTime.UtcNow.Ticks));
                    last[id] = s.Phase;
                }
                yield return null;
            }
        }

        static int[] ReadIds(string path)
        {
            string text = File.ReadAllText(path).Trim();
            return text.Length == 0 ? new int[0] : Array.ConvertAll(text.Split(' '), v => int.Parse(v, CultureInfo.InvariantCulture));
        }

        static bool SameIds(NibblerCrew crew, int[] want)
        {
            if (crew.All.Count != want.Length) return false;
            foreach (int id in want) if (crew.ById(id) == null) return false;
            return true;
        }

        // ---- position samples -------------------------------------------------------------------

        struct NibblerSample { public long Wall; public Vector3 Pos; }

        static void WriteNibblerSamples(string path, List<NibblerSample> samples)
        {
            var c = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            foreach (var s in samples)
                sb.Append(s.Wall.ToString(c)).Append(' ').Append(s.Pos.x.ToString("R", c)).Append(' ')
                  .Append(s.Pos.y.ToString("R", c)).Append(' ').Append(s.Pos.z.ToString("R", c)).Append('\n');
            File.WriteAllText(path + ".tmp", sb.ToString());
            File.Move(path + ".tmp", path);
        }

        static List<NibblerSample> ReadNibblerSamples(string path)
        {
            var c = CultureInfo.InvariantCulture;
            var list = new List<NibblerSample>();
            foreach (string line in File.ReadAllLines(path))
            {
                string[] f = line.Split(' ');
                if (f.Length != 4) continue;
                list.Add(new NibblerSample { Wall = long.Parse(f[0], c), Pos = new Vector3(float.Parse(f[1], c), float.Parse(f[2], c), float.Parse(f[3], c)) });
            }
            return list;
        }

        // The host's position at wall time k, from the two samples around it; false outside them or across a gap of more than
        // 0.1 s (the host records only while the Nibbler walks, so the samples come in separate stretches).
        static bool InterpolateNibbler(List<NibblerSample> s, long k, out Vector3 pos)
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
