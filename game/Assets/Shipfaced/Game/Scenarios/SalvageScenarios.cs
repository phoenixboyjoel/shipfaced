using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // salvage-drift (pair): crates in the sea (SalvageCrew). The host calms the sea, keeps the bilge dry and casts off at clock
    // scale 1. For 26 s nothing is asked and no crate appears (an automated run gets crates only when a scenario asks). Once the
    // joiner has counted its own crates too, it puts a near crate (starboard, 1 m out) and a far one (port, 8 m out) 30 m
    // ahead of the bow and watches them drift past at the cruise speed and go 40 m astern; the joiner sees the same ids and
    // tracks them within 0.75 m of the host by wall clock. One more crate is put in the sea and the voyage reset: both windows
    // lose it. Then seed 7, Auto on, clock scale 7.5, cast off: the plan is SalvagePlan.Draw(7, 40), and its first crate
    // appears 30 m ahead at its time in real seconds. The joiner leaves with that crate afloat and keeps none of it.
    // salvage-hands (pair): a hand at the rail takes a floater (Carry.TryGrab, FloaterSync.RequestHandGrab). Sea calm, not
    // under way, bilge kept dry, the two buckets moved off the starboard rail. Crates go in the sea amidships to starboard
    // (HostSpawnAt(true, out, -Dinghy.HalfLength)). The host, against the starboard rail looking at each: is offered
    // Copy.TakeFromSea and takes a crate 1.5 m out; is refused one 2.5 m out; finds its farthest reach in 0.1 m steps; takes a
    // tape roll put in the sea 1 m out; is refused a Nibbler there; with a bung in hand is refused by TryGrab, and by a
    // FloaterGrabMsg sent straight to itself (HostGive says no; the crate must be afloat again in the same frame). The joiner
    // takes a crate at the rail; sends FloaterGrabMsg straight to the host for a crate 10 m out, and as a swimmer for one 1 m
    // away (each refused, the crate afloat throughout); then both ask for one crate at one wall-clock moment, five times.
    // Then the host takes a crate 1.0 m out and turns inboard, and how long the crate takes to come over the rail is measured;
    // last, under way at the cruise speed, the host and then the joiner each take a crate drifting past 1.0 m out.
    // salvage-gadget (pair): the gadget slot and the loaner harpoon (GadgetSync, Carry.ToggleGadget): on deck at the start; the
    // host stows it and the joiner sees it on the host's back while it walks; G with full hands keeps it stowed, with empty
    // hands takes it out; a tape roll cannot be stowed, nor nothing; it jams into a hole and comes out; it stays stowed
    // through a swim; Sail Again empties the slots and brings it back, also from 25 m astern; the joiner stows it and leaves
    // and it drops on the deck; the host stows it and ends the session and its slot is empty. Fix round 1: the host's refusal
    // of a take-out with full hands is asked straight (past Carry), and the joiner takes it out of its own slot before it
    // stows it again and leaves (joinerTakesOut).
    // salvage-harpoon (pair): only a player with the harpoon stowed hooks a crate (FloaterSync.HookAllowed); the crew's own
    // gear is hooked as before and wins the aim without it. Described above SalvageHarpoon.
    // salvage-pay (pair, through the run flow): crates aboard at arrival add a flat bonus to the pay; the count, the pay screen
    // and the crew line on both windows. Described above SalvagePay.
    sealed partial class FixScenarios
    {
        const int SalvageSeed = 7;
        const float SalvageQuietSeconds = 26f, SalvageDriftSampleSeconds = 4f;
        const string SalvageCountedSignal = "joiner-counted";
        const float SalvageCountedWaitSeconds = 15f;

        static string SalvageSamplesFile(int id) => "salvage-drift-host-samples-" + id.ToString(CultureInfo.InvariantCulture) + ".txt";

        static NetProp SalvageById(SalvageCrew crew, int id)
        {
            foreach (var p in crew.All) if (p != null && p.Id == id) return p;
            return null;
        }

        static int[] ReadIds(AutoTest t, string signal)
        {
            if (!HasSignal(t, signal)) return new int[0];
            string text = File.ReadAllText(SignalPath(t, signal)).Trim();
            return text.Length == 0 ? new int[0] : Array.ConvertAll(text.Split(' '), v => int.Parse(v, CultureInfo.InvariantCulture));
        }

        static bool IsCrateSized(NetProp p)
        {
            if (p == null) return false;
            Vector3 s = p.transform.lossyScale;
            return Mathf.Abs(s.x - 0.6f) < 0.001f && Mathf.Abs(s.y - 0.6f) < 0.001f && Mathf.Abs(s.z - 0.6f) < 0.001f
                && Mathf.Abs(p.Body.mass - 12f) < 0.001f;
        }

        static bool SamePlan(IReadOnlyList<SalvageDrop> a, List<SalvageDrop> b)
        {
            if (a == null || b == null || a.Count != b.Count || a.Count == 0) return false;
            for (int i = 0; i < a.Count; i++)
                if (a[i].AtSeconds != b[i].AtSeconds || a[i].Starboard != b[i].Starboard || a[i].Far != b[i].Far || a[i].OutM != b[i].OutM) return false;
            return true;
        }

        IEnumerator SalvageDrift(AutoTest t)
        {
            if (t.IsHost) { yield return SalvageDriftHost(t); yield break; }

            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) { yield return LeaveSession(); yield break; }
            var crew = SalvageCrew.Instance;
            player.TeleportToDeck(JoinerWatchSpot);

            // 26 s under way with nothing asked.
            yield return WaitSignal(t, "unasked", 60f);
            t.Report("noCratesUnasked", HasSignal(t, "unasked") && crew != null && crew.All.Count == 0);
            // The host puts its two crates in the sea only once this file is there, so the count above cannot include them.
            Signal(t, SalvageCountedSignal);

            // The two crates the host put in the sea: the same ids here, both floating.
            yield return WaitSignal(t, "two-crates", 20f);
            int[] ids = ReadIds(t, "two-crates");
            Func<bool> bothFloat = () => ids.Length == 2 && crew != null
                && SalvageById(crew, ids[0]) is NetProp a && a.Floating && SalvageById(crew, ids[1]) is NetProp b && b.Floating;
            yield return AutoTest.Until(bothFloat, 3f);
            t.Report("joinerSeesSameCrates", bothFloat());

            var mine = new Dictionary<int, List<NibblerSample>>();
            foreach (int id in ids) mine[id] = new List<NibblerSample>();
            for (float end = Time.realtimeSinceStartup + 60f; Time.realtimeSinceStartup < end && !HasSignal(t, "astern-done");)
            {
                foreach (int id in ids)
                {
                    var p = crew != null ? SalvageById(crew, id) : null;
                    if (p != null && p.Floating) mine[id].Add(new NibblerSample { Wall = DateTime.UtcNow.Ticks, Pos = p.transform.position });
                }
                yield return null;
            }
            float worst = 0f;
            int fewest = ids.Length == 2 ? int.MaxValue : 0;
            foreach (int id in ids)
            {
                string path = Path.Combine(t.OutputDir, SalvageSamplesFile(id));
                List<NibblerSample> host = File.Exists(path) ? ReadNibblerSamples(path) : new List<NibblerSample>();
                float gap = 0f;
                int matched = 0;
                foreach (var j in mine[id])
                {
                    if (!InterpolateNibbler(host, j.Wall, out Vector3 h)) continue;
                    matched++;
                    gap = Mathf.Max(gap, Vector3.Distance(h, j.Pos));
                }
                worst = Mathf.Max(worst, gap);
                fewest = Mathf.Min(fewest, matched);
            }
            t.Report("crateSamplesMatched", fewest == int.MaxValue ? 0 : fewest);
            t.Report("cratePositionGapM", fewest >= 20 && fewest != int.MaxValue ? worst : float.NaN, 0f, 0.75f);

            // A crate afloat, then the reset: none left here either.
            yield return WaitSignal(t, "pre-reset", 20f);
            int[] pre = ReadIds(t, "pre-reset");
            yield return AutoTest.Until(() => pre.Length == 1 && crew != null && SalvageById(crew, pre[0]) != null, 3f);
            bool sawPre = pre.Length == 1 && crew != null && SalvageById(crew, pre[0]) != null;
            Signal(t, "saw-pre-reset");
            yield return WaitSignal(t, "reset", 10f);
            yield return AutoTest.Until(() => crew != null && crew.All.Count == 0, 3f);
            t.Report("resetClearsCrates", sawPre && HasSignal(t, "reset") && crew != null && crew.All.Count == 0);

            // The scheduled crate is afloat; this window leaves the session and keeps nothing of it.
            yield return WaitSignal(t, "first-crate", 45f);
            yield return AutoTest.Until(() => crew != null && crew.All.Count > 0, 3f);
            bool afloat = crew != null && crew.All.Count > 0;
            int problems = 0;
            Application.LogCallback watch = (msg, stack, type) => { if (type == LogType.Exception || type == LogType.Error) problems++; };
            Application.logMessageReceived += watch;
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            yield return LeaveSession();
            yield return AutoTest.Until(() => crew != null && crew.All.Count == 0, 2f);
            yield return null;
            Application.logMessageReceived -= watch;
            t.Report("joinerLeftNoCratesBehind", afloat && crew != null && crew.All.Count == 0 && problems == 0);
        }

        IEnumerator SalvageDriftHost(AutoTest t)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;
            var sim = Sim;
            var crew = SalvageCrew.Instance;
            sim.HostSetSeaIntensity(0f);
            sim.HostReset();
            sim.ClockScale = 1f;
            t.StartCoroutine(KeepDry());
            player.TeleportToDeck(Dinghy.Spawn);
            yield return new WaitForSeconds(0.5f);

            // 26 s under way with nothing asked.
            sim.HostCastOff();
            yield return new WaitForSeconds(SalvageQuietSeconds);
            t.Report("noCratesUnasked", sim.Sailing && crew != null && crew.All.Count == 0);
            Signal(t, "unasked");
            // The joiner counts its own crates when it sees "unasked". Nothing is put in the sea until it says it has, so its
            // count cannot race the two crates below; a wait that runs out fails this key and the row goes on.
            yield return WaitSignal(t, SalvageCountedSignal, SalvageCountedWaitSeconds);
            t.Report("joinerCountedBeforeSpawn", HasSignal(t, SalvageCountedSignal));

            // A near crate to starboard and a far one to port, 30 m ahead of the bow.
            NetProp near = crew != null ? crew.HostSpawnAt(true, 1.0f, 30f) : null;
            NetProp far = crew != null ? crew.HostSpawnAt(false, 8f, 30f) : null;
            t.Report("crateIsACrate", IsCrateSized(near) && IsCrateSized(far));
            if (near == null || far == null) { Signal(t, "host-done"); yield break; }
            int nearId = near.Id, farId = far.Id;
            Signal(t, "two-crates", nearId.ToString(CultureInfo.InvariantCulture) + " " + farId.ToString(CultureInfo.InvariantCulture));

            var sNear = new List<NibblerSample>();
            var sFar = new List<NibblerSample>();
            yield return null;
            float startT = Time.time, startZ = near.transform.position.z, drift = float.NaN;
            float nearOut = float.NaN, farOut = float.NaN, nearBestZ = float.PositiveInfinity, farBestZ = float.PositiveInfinity;
            float nearLast = float.NaN, farLast = float.NaN;
            for (float end = Time.realtimeSinceStartup + 45f; Time.realtimeSinceStartup < end;)
            {
                long wall = DateTime.UtcNow.Ticks;
                NetProp n = SalvageById(crew, nearId), f = SalvageById(crew, farId);
                if (n != null)
                {
                    Vector3 p = n.transform.position;
                    if (n.Floating) sNear.Add(new NibblerSample { Wall = wall, Pos = p });
                    nearLast = -p.z - Dinghy.HalfLength;
                    if (Mathf.Abs(p.z) < Dinghy.HalfLength && Mathf.Abs(p.z) < nearBestZ) { nearBestZ = Mathf.Abs(p.z); nearOut = Mathf.Abs(p.x) - Dinghy.HalfBeam; }
                    if (float.IsNaN(drift) && Time.time - startT >= SalvageDriftSampleSeconds) drift = (startZ - p.z) / (Time.time - startT);
                }
                if (f != null)
                {
                    Vector3 p = f.transform.position;
                    if (f.Floating) sFar.Add(new NibblerSample { Wall = wall, Pos = p });
                    farLast = -p.z - Dinghy.HalfLength;
                    if (Mathf.Abs(p.z) < Dinghy.HalfLength && Mathf.Abs(p.z) < farBestZ) { farBestZ = Mathf.Abs(p.z); farOut = Mathf.Abs(p.x) - Dinghy.HalfBeam; }
                }
                if (crew.All.Count == 0) break;
                yield return null;
            }
            t.Report("crateDriftMps", drift, 2.3f, 2.7f);
            t.Report("nearCrateOutM", nearOut, 0.9f, 1.1f);
            t.Report("farCrateOutM", farOut, 7.9f, 8.1f);
            // The one of the two furthest from the middle of the range, so both must be in it.
            float gone = crew.All.Count == 0 ? (Mathf.Abs(nearLast - 40.5f) >= Mathf.Abs(farLast - 40.5f) ? nearLast : farLast) : float.NaN;
            t.Report("crateGoneAsternM", gone, 38f, 43f);
            WriteNibblerSamples(Path.Combine(t.OutputDir, SalvageSamplesFile(nearId)), sNear);
            WriteNibblerSamples(Path.Combine(t.OutputDir, SalvageSamplesFile(farId)), sFar);
            Signal(t, "astern-done");

            // One more crate afloat, then the reset: none left.
            NetProp extra = crew.HostSpawnAt(true, 1.0f, 30f);
            Signal(t, "pre-reset", extra != null ? extra.Id.ToString(CultureInfo.InvariantCulture) : "");
            yield return WaitSignal(t, "saw-pre-reset", 10f);
            bool hadOne = extra != null && crew.All.Count == 1;
            sim.HostReset();
            t.Report("resetClearsCrates", hadOne && HasSignal(t, "saw-pre-reset") && crew.All.Count == 0);
            Signal(t, "reset");
            yield return new WaitForSeconds(1f);

            // Seed 7, crates from the schedule, the 40 s voyage.
            sim.ClockScale = 7.5f;
            crew.Seed = SalvageSeed;
            crew.Auto = true;
            sim.HostCastOff();
            float castAt = Time.time;
            t.Report("pinnedSeedSamePlan", SamePlan(crew.Plan, SalvagePlan.Draw(SalvageSeed, 40f)));
            float planned = crew.Plan.Count > 0 ? crew.Plan[0].AtSeconds : float.NaN;
            yield return AutoTest.Until(() => crew.All.Count > 0, 35f);
            bool appeared = crew.All.Count > 0;
            float seenAt = appeared ? Time.time - castAt : float.NaN;
            float ahead = appeared ? crew.All[0].transform.position.z - Dinghy.HalfLength : float.NaN;
            t.Report("scheduledFirstCrateAtS", seenAt, planned - 0.25f, planned + 0.25f);
            t.Report("crateAppearsAheadM", ahead, 29.5f, 30.5f);
            if (appeared) player.LookAt(crew.All[0].transform.position);
            yield return t.Shot("salvage-drift-ahead");
            Signal(t, "first-crate");
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            yield return WaitForPlayerToLeave(joiner, 20f);
            crew.Auto = false;
            crew.Seed = null;
            sim.ClockScale = 1f;
            Signal(t, "host-done");
        }

        // ---- salvage-hands ---------------------------------------------------------------------

        const float HandsRefuseWatchSeconds = 1.5f;   // "not granted after 1 s", watched every frame (a lag burst included)
        const int HandsPairTrials = 5;
        static readonly Vector3 RailSpot = new(1.08f, 0.1f, 0f);   // against the starboard rail amidships
        static readonly Vector3 HostPairSpot = new(1.08f, 0.1f, -0.4f), JoinerPairSpot = new(1.08f, 0.1f, 0.4f);
        static readonly Vector3[] BucketAside = { new(-0.3f, 0.14f, 0.5f), new(0.1f, 0.14f, 0.5f) };

        static NetProp HandCrate(SalvageCrew crew, float outM) => crew != null ? crew.HostSpawnAt(true, outM, -Dinghy.HalfLength) : null;

        static string IdText(NetProp p) => p != null ? p.Id.ToString(CultureInfo.InvariantCulture) : "";

        static long[] ReadLongs(AutoTest t, string signal)
        {
            if (!HasSignal(t, signal)) return new long[0];
            string text = File.ReadAllText(SignalPath(t, signal)).Trim();
            return text.Length == 0 ? new long[0] : Array.ConvertAll(text.Split(' '), v => long.Parse(v, CultureInfo.InvariantCulture));
        }

        // Host: the buckets stand against the starboard rail amidships; move them to the middle of the floor (or to `aside`).
        void ClearStarboardRail(Vector3[] aside = null)
        {
            Vector3[] to = aside ?? BucketAside;
            int k = 0;
            foreach (var p in loose)
            {
                if (p == null || p.Bucket == null || p.Holder != -1 || p.Mode != PropMode.Free) continue;
                Vector3 at = to[k++ % to.Length];
                if (!p.Body.isKinematic) { p.Body.linearVelocity = Vector3.zero; p.Body.angularVelocity = Vector3.zero; }
                p.Body.position = at;
                p.Body.rotation = Quaternion.identity;
                p.transform.SetPositionAndRotation(at, Quaternion.identity);
            }
        }

        // Host: lets go of a scene prop and puts it back at its spawn on the floor.
        void HandsPutBack(NetProp p)
        {
            if (p == null) return;
            if (carry.Held == p) carry.Drop();
            if (p.Mode != PropMode.Free || p.Holder != -1) return;
            if (!p.Body.isKinematic) { p.Body.linearVelocity = Vector3.zero; p.Body.angularVelocity = Vector3.zero; }
            p.Body.position = p.SpawnPos;
            p.Body.rotation = p.SpawnRot;
            p.transform.SetPositionAndRotation(p.SpawnPos, p.SpawnRot);
        }

        // Stands at the spot and keeps looking at the prop for a few frames (it bobs).
        IEnumerator HandsLookFrom(Vector3 spot, NetProp p)
        {
            player.TeleportToDeck(spot);
            for (int i = 0; i < 4; i++)
            {
                if (p != null) player.LookAt(p.transform.position);
                yield return null;
            }
        }

        // Watches a floater every frame: done(never held, afloat throughout).
        static IEnumerator HandsWatch(NetProp p, float seconds, Action<bool, bool> done)
        {
            bool held = false, left = p == null;
            for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end && p != null;)
            {
                if (p.Holder != -1) held = true;
                if (!p.Floating) left = true;
                yield return null;
            }
            done(!held && p != null, !left && p != null);
        }

        IEnumerator SalvageHands(AutoTest t)
        {
            if (t.IsHost) { yield return SalvageHandsHost(t); yield break; }

            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) { yield return LeaveSession(); yield break; }
            var crew = SalvageCrew.Instance;
            player.TeleportToDeck(JoinerWatchSpot);

            // A crate 1.5 m out: take it at the rail.
            yield return WaitSignal(t, "take", 90f);
            int[] take = ReadIds(t, "take");
            NetProp c = null;
            yield return AutoTest.Until(() => take.Length == 1 && (c = SalvageById(crew, take[0])) != null && c.Floating, 3f);
            yield return HandsLookFrom(RailSpot, c);
            carry.TryGrab();
            yield return WaitSignal(t, "taken", 8f);
            yield return AutoTest.Until(() => carry.Held == null, 3f);   // the host removes it

            // A crate 10 m out: ask the host straight, past this window's checks.
            yield return WaitSignal(t, "far", 10f);
            int[] far = ReadIds(t, "far");
            c = null;
            yield return AutoTest.Until(() => far.Length == 1 && (c = SalvageById(crew, far[0])) != null && c.Floating, 3f);
            yield return HandsLookFrom(RailSpot, c);
            for (float end = Time.realtimeSinceStartup + 0.3f; Time.realtimeSinceStartup < end;)   // the host has this hand pose
            {
                if (c != null) player.LookAt(c.transform.position);
                yield return null;
            }
            if (far.Length == 1) session.ToHost(new FloaterGrabMsg { Prop = far[0] }, true);
            Signal(t, "far-sent");

            // Overboard to starboard amidships; as a swimmer, ask the host straight for a crate 1 m away.
            yield return WaitSignal(t, "swim", 10f);
            player.TeleportToDeck(new Vector3(Dinghy.HalfBeam - 0.05f, Dinghy.Gunwale + 0.05f, 0f));
            player.Yaw = 90f;
            player.Pitch = 0f;
            player.MoveInput = Vector3.forward;
            yield return AutoTest.Until(() => player.Swimming, 3f);
            player.MoveInput = Vector3.zero;
            yield return new WaitForSeconds(0.6f);   // the host has a swimming pose
            Signal(t, "swimming", player.Swimming ? "1" : "0");
            yield return WaitSignal(t, "swim-crate", 10f);
            int[] swim = ReadIds(t, "swim-crate");
            if (swim.Length == 1 && player.Swimming) session.ToHost(new FloaterGrabMsg { Prop = swim[0] }, true);
            Signal(t, "swim-sent");
            yield return WaitSignal(t, "swim-done", 10f);

            // Both hands on one crate at one wall-clock moment, five times.
            for (int k = 0; k < HandsPairTrials; k++)
            {
                string name = "pair-" + k.ToString(CultureInfo.InvariantCulture);
                yield return WaitSignal(t, name, 15f);
                long[] pair = ReadLongs(t, name);
                if (pair.Length != 2) continue;
                player.TeleportToDeck(JoinerPairSpot);
                while (DateTime.UtcNow.Ticks < pair[1])
                {
                    c = SalvageById(crew, (int)pair[0]);
                    if (c != null && c.Floating) player.LookAt(c.transform.position);
                    yield return null;
                }
                carry.TryGrab();
            }

            // B3: under way, a crate drifting past the starboard rail, taken when AimedHandFloater first names it.
            yield return WaitSignal(t, "drift", 60f);
            yield return AutoTest.Until(() => carry.Held == null, 3f);
            player.TeleportToDeck(RailSpot);
            yield return new WaitForSeconds(0.5f);
            Signal(t, "drift-at-rail");
            yield return WaitSignal(t, "drift-crate", 10f);
            int[] dr = ReadIds(t, "drift-crate");
            c = null;
            yield return AutoTest.Until(() => dr.Length == 1 && (c = SalvageById(crew, dr[0])) != null && c.Floating, 3f);
            bool dAsked = false;
            float dSpeed = float.NaN;
            long dAt = 0;
            yield return HandsTakeDrifting(c, HandsDriftWatchSeconds, (ok, v, ticks) => { dAsked = ok; dSpeed = v; dAt = ticks; });
            Signal(t, "drift-asked", (dAsked ? "1 " : "0 ") + dAt.ToString(CultureInfo.InvariantCulture) + " "
                + (float.IsNaN(dSpeed) ? "NaN" : dSpeed.ToString("R", CultureInfo.InvariantCulture)));
            yield return WaitSignal(t, "drift-done", 15f);
            yield return AutoTest.Until(() => carry.Held == null, 3f);

            yield return WaitSignal(t, "host-done", 20f);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            yield return LeaveSession();
        }

        IEnumerator SalvageHandsHost(AutoTest t)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;
            var sim = Sim;
            var crew = SalvageCrew.Instance;
            var nibblers = NibblerCrew.Instance;
            var floaters = carry.Floaters;
            int me = session.LocalId;
            sim.HostSetSeaIntensity(0f);
            sim.HostReset();
            t.StartCoroutine(KeepDry());
            crew.HostRemoveAll();
            ClearStarboardRail();
            player.TeleportToDeck(RailSpot);
            yield return new WaitForSeconds(0.5f);
            bool floats = true;   // every refused floater stays afloat

            // 1.5 m out (SalvageRules.HandYesM): offered, then taken.
            NetProp near = HandCrate(crew, SalvageRules.HandYesM);
            yield return HandsLookFrom(RailSpot, near);
            t.Report("promptSaysTake", near != null && carry.Held == null && carry.Prompt == Copy.TakeFromSea);
            carry.TryGrab();
            yield return AutoTest.Until(() => near != null && near.Holder == me && carry.Held == near, 2f);
            t.Report("handTakesNearCrate", near != null && near.Holder == me && near.Mode == PropMode.Free && carry.Held == near);
            crew.HostRemoveAll();

            // 2.5 m out (SalvageRules.HandNoM): not offered, not taken.
            NetProp beyond = HandCrate(crew, SalvageRules.HandNoM);
            yield return HandsLookFrom(RailSpot, beyond);
            bool notAimed = carry.AimedHandFloater() == null;
            carry.TryGrab();
            bool beyondFree = false, beyondAfloat = false;
            yield return HandsWatch(beyond, HandsRefuseWatchSeconds, (a, b) => { beyondFree = a; beyondAfloat = b; });
            t.Report("handRefusedAt2p5M", beyond != null && notAimed && beyondFree);
            floats &= beyondAfloat;
            crew.HostRemoveAll();

            // The farthest crate out that a hand takes, in 0.1 m steps from HandYesM.
            float farthest = float.NaN;
            for (int i = 0; i <= 15; i++)
            {
                float outM = SalvageRules.HandYesM + 0.1f * i;
                NetProp c = HandCrate(crew, outM);
                yield return HandsLookFrom(RailSpot, c);
                carry.TryGrab();
                yield return null;
                if (c != null && c.Holder == me) farthest = outM;
                crew.HostRemoveAll();
            }
            t.Report("handReachOutM", farthest, SalvageRules.HandYesM, SalvageRules.HandNoM - 0.1f);

            // A tape roll put in the sea 1 m out.
            Vector3 sea = new Vector3(Dinghy.HalfBeam + 1f, 0f, 0f);
            NetProp tape = Tool(ToolKind.TapeRoll, 0);
            if (tape != null) floaters.HostPutInSea(tape, sea);
            bool tapeAfloat = tape != null && tape.Floating;
            yield return HandsLookFrom(RailSpot, tape);
            carry.TryGrab();
            yield return AutoTest.Until(() => tape != null && tape.Holder == me && carry.Held == tape, 2f);
            t.Report("handTakesFloatingTape", tapeAfloat && tape.Holder == me && tape.Mode == PropMode.Free && carry.Held == tape);
            HandsPutBack(tape);

            // A Nibbler in the sea 1 m out: not offered, not taken. Then a fresh one aboard.
            NetProp nib = nibblers != null && nibblers.All.Count > 0 && nibblers.All[0] != null ? nibblers.All[0].Prop : null;
            if (nib != null) floaters.HostPutInSea(nib, sea);
            bool nibAfloat = nib != null && nib.Floating;
            yield return HandsLookFrom(RailSpot, nib);
            bool nibNotAimed = carry.AimedHandFloater() == null;
            carry.TryGrab();
            bool nibFree = false, nibStays = false;
            yield return HandsWatch(nib, HandsRefuseWatchSeconds, (a, b) => { nibFree = a; nibStays = b; });
            t.Report("handRefusedNibbler", nibAfloat && nibNotAimed && nibFree && nibStays);
            if (carry.Held != null) carry.Drop();
            if (nibblers != null) nibblers.HostSpawn(1);

            // A bung in hand: TryGrab asks nothing, and a request straight to the host is refused with the crate back afloat
            // where it was before this frame ends.
            NetProp bung = Tool(ToolKind.Bung, 0);
            bool gotBung = false;
            yield return Grab(bung, ok => gotBung = ok);
            NetProp full = HandCrate(crew, SalvageRules.HandYesM);
            yield return HandsLookFrom(RailSpot, full);
            bool asked = carry.TryGrab();
            bool fullFree = false, fullAfloat = false;
            yield return HandsWatch(full, HandsRefuseWatchSeconds, (a, b) => { fullFree = a; fullAfloat = b; });
            t.Report("handRefusedWhenFull", gotBung && !asked && fullFree && fullAfloat && carry.Held == bung);
            floats &= fullAfloat;
            if (full != null && carry.Held == bung)
            {
                Vector3 was = full.transform.position;
                session.ToHost(new FloaterGrabMsg { Prop = full.Id }, true);
                bool refusedAfloat = full.Floating && full.Holder == -1 && carry.Held == bung;
                yield return null;
                Vector3 now = full.transform.position;
                bool samePlace = new Vector2(now.x - was.x, now.z - was.z).magnitude < 0.05f;
                floats &= refusedAfloat && full.Floating && samePlace;
            }
            else floats = false;
            HandsPutBack(bung);
            crew.HostRemoveAll();

            // The joiner's hand takes a crate 1.5 m out.
            player.TeleportToDeck(Dinghy.Spawn);
            NetProp jc = HandCrate(crew, SalvageRules.HandYesM);
            Signal(t, "take", IdText(jc));
            yield return AutoTest.Until(() => jc != null && jc.Holder == joiner, 8f);
            t.Report("joinerHandTakesCrate", jc != null && jc.Holder == joiner && jc.Mode == PropMode.Free);
            crew.HostRemoveAll();
            Signal(t, "taken");

            // The joiner asks straight for a crate 10 m out.
            NetProp fc = HandCrate(crew, 10f);
            Signal(t, "far", IdText(fc));
            yield return WaitSignal(t, "far-sent", 10f);
            bool farFree = false, farAfloat = false;
            yield return HandsWatch(fc, HandsRefuseWatchSeconds, (a, b) => { farFree = a; farAfloat = b; });
            t.Report("hostRefusesFarRequest", HasSignal(t, "far-sent") && farFree);
            floats &= farAfloat;
            crew.HostRemoveAll();

            // The joiner, swimming, asks straight for a crate 1 m away.
            Signal(t, "swim");
            yield return WaitSignal(t, "swimming", 10f);
            bool swimmer = players.TryGetLastState(joiner, out Vector3 swimAt, out _, out bool swimming) && swimming && swimAt.x > 0f;
            NetProp sc = swimmer ? crew.HostSpawnAt(true, swimAt.x + 1f - Dinghy.HalfBeam, swimAt.z - Dinghy.HalfLength) : null;
            Signal(t, "swim-crate", IdText(sc));
            yield return WaitSignal(t, "swim-sent", 10f);
            bool swimFree = false, swimAfloat = false;
            yield return HandsWatch(sc, HandsRefuseWatchSeconds, (a, b) => { swimFree = a; swimAfloat = b; });
            bool stillSwimming = players.TryGetLastState(joiner, out _, out _, out bool sw) && sw;
            t.Report("hostRefusesSwimmer", swimmer && stillSwimming && HasSignal(t, "swim-sent") && swimFree);
            floats &= swimAfloat;
            crew.HostRemoveAll();
            Signal(t, "swim-done");
            t.Report("refusedCrateStillFloats", floats);

            // Both hands on one crate at one wall-clock moment, five times: one holds it, the other nothing, and it is never
            // free in the sea.
            int good = 0;
            player.TeleportToDeck(HostPairSpot);
            yield return new WaitForSeconds(1f);   // the joiner is back aboard at its own spot
            for (int k = 0; k < HandsPairTrials; k++)
            {
                NetProp pc = HandCrate(crew, 1.0f);
                long at = DateTime.UtcNow.AddSeconds(1.2).Ticks;
                Signal(t, "pair-" + k.ToString(CultureInfo.InvariantCulture), IdText(pc) + " " + at.ToString(CultureInfo.InvariantCulture));
                while (DateTime.UtcNow.Ticks < at)
                {
                    if (pc != null) player.LookAt(pc.transform.position);
                    yield return null;
                }
                carry.TryGrab();
                bool leftFree = false;
                for (float end = Time.realtimeSinceStartup + HandsRefuseWatchSeconds; Time.realtimeSinceStartup < end && pc != null;)
                {
                    if (pc.Mode == PropMode.Free && pc.Holder == -1) leftFree = true;
                    yield return null;
                }
                bool hostHas = pc != null && pc.Holder == me && carry.Held == pc && players.HeldPropOf(joiner) != pc.Id;
                bool joinerHas = pc != null && pc.Holder == joiner && carry.Held == null;
                bool one = pc != null && pc.Mode == PropMode.Free && (hostHas || joinerHas);
                if (one && !leftFree) good++;
                else Debug.Log("salvage-hands: pair trial " + k + " mode " + (pc != null ? pc.Mode.ToString() : "gone") + " holder "
                    + (pc != null ? pc.Holder : -2) + " left free " + leftFree + " joiner holds " + players.HeldPropOf(joiner));
                crew.HostRemoveAll();
            }
            t.Report("twoHandsOneCrate", good == HandsPairTrials);

            // B3: not under way, a crate taken 1.0 m out at the starboard rail; then the host turns to face inboard, level. A
            // measurement of something nobody had tried: how long until the held crate is inside the hull's outline and above
            // the deck, and how long it spent against the outside of the hull on the way. Dropped, 1 s later it is free inside
            // the outline.
            player.TeleportToDeck(RailSpot);
            yield return new WaitForSeconds(0.3f);
            NetProp lc = HandCrate(crew, 1.0f);
            yield return HandsLookFrom(RailSpot, lc);
            carry.TryGrab();
            yield return AutoTest.Until(() => lc != null && lc.Holder == me && carry.Held == lc, 2f);
            bool liftHeld = lc != null && lc.Holder == me && carry.Held == lc;
            Vector3 liftStart = lc != null ? lc.Body.position : Vector3.zero;
            player.Yaw = -90f;
            player.Pitch = 0f;
            // The crate is let go once the whole of it is inside the hull's inner faces and it has reached the hold point in
            // front of the host and come to rest there (a drop keeps the crate's own velocity). Earlier runs of this check let go
            // sooner: as soon as its centre crossed the side, with half of it still over the gunwale (it tipped back into the
            // sea); while it was still swinging through the host's own body (it was thrown out over the far side); and on reaching
            // the hold point still moving at about 2.7 m/s (it flew on over the port gunwale).
            const float clearX = Dinghy.HalfBeam - Dinghy.WallThickness - SalvageRules.CrateSizeM * 0.5f;
            float liftFrom = Time.realtimeSinceStartup, liftSeconds = float.NaN, clearSeconds = float.NaN, settleSeconds = float.NaN;
            float atRailSeconds = 0f, liftTopY = float.NegativeInfinity;
            for (float end = liftFrom + HandsLiftSeconds, last = liftFrom; liftHeld && Time.realtimeSinceStartup < end;)
            {
                yield return null;
                float now = Time.realtimeSinceStartup;
                if (lc == null || lc.Holder != me) break;
                Vector3 q = lc.Body.position;
                liftTopY = Mathf.Max(liftTopY, q.y);
                // Against the outside of the starboard side, below the top of the gunwale plus half a crate.
                if (q.x > Dinghy.HalfBeam && q.x < Dinghy.HalfBeam + SalvageRules.CrateSizeM && q.y < Dinghy.Gunwale + SalvageRules.CrateSizeM * 0.5f)
                    atRailSeconds += now - last;
                last = now;
                bool over = Dinghy.InFootprint(q) && q.y > SalvageRules.CrateSizeM * 0.5f;
                if (over && float.IsNaN(liftSeconds)) liftSeconds = now - liftFrom;
                if (over && Mathf.Abs(q.x) < clearX && float.IsNaN(clearSeconds)) clearSeconds = now - liftFrom;
                if (!float.IsNaN(clearSeconds) && (q - carry.HoldPoint).magnitude < HandsLiftSettleM && lc.Body.linearVelocity.magnitude < HookAtRestMps)
                {
                    settleSeconds = now - liftFrom;
                    break;
                }
            }
            Vector3 liftEnd = lc != null ? lc.Body.position : Vector3.zero;
            carry.Drop();
            yield return new WaitForSeconds(1f);
            bool droppedAboard = FreeAboard(lc);
            Debug.Log("salvage-hands: lift over the rail: held " + liftHeld + " from " + liftStart.ToString("F2") + ", inside the outline after " + liftSeconds
                + " s, wholly inside the hull after " + clearSeconds + " s, at the hold point after " + settleSeconds + " s at " + liftEnd.ToString("F2")
                + ", highest y " + liftTopY + ", " + atRailSeconds + " s against the outside of the hull; dropped" + PayWhere("crate", lc));
            t.Report("handLiftsCrateAboard", liftHeld && !float.IsNaN(liftSeconds) && !float.IsNaN(settleSeconds) && droppedAboard);
            t.Report("handLiftSeconds", float.IsNaN(liftSeconds) ? HandsLiftSeconds : liftSeconds);   // a measurement: no pass bound
            t.Report("handLiftClearSeconds", float.IsNaN(clearSeconds) ? HandsLiftSeconds : clearSeconds);   // a measurement: no pass bound
            t.Report("handLiftSettleSeconds", float.IsNaN(settleSeconds) ? HandsLiftSeconds : settleSeconds);   // a measurement: no pass bound
            t.Report("handLiftAtRailSeconds", atRailSeconds);
            crew.HostRemoveAll();

            // B3: under way at the cruise speed, sea calm: a near-lane crate 1.0 m out drifts past the host at the starboard rail,
            // and the host takes it when AimedHandFloater first names it.
            sim.ClockScale = 1f;
            sim.HostCastOff();
            yield return AutoTest.Until(() => sim.Sailing, 3f);
            player.TeleportToDeck(RailSpot);
            yield return new WaitForSeconds(0.3f);
            NetProp dc = crew.HostSpawnAt(true, 1.0f, HandsDriftAheadM);
            bool dAsked = false;
            float dSpeed = float.NaN;
            yield return HandsTakeDrifting(dc, HandsDriftWatchSeconds, (ok, v, _) => { dAsked = ok; dSpeed = v; });
            float dAskedAt = Time.realtimeSinceStartup;
            yield return AutoTest.Until(() => dc != null && dc.Holder == me && carry.Held == dc, 1.5f);
            float dHeldAfter = dc != null && dc.Holder == me ? Time.realtimeSinceStartup - dAskedAt : float.NaN;
            Debug.Log("salvage-hands: drifting crate: sailing " + sim.Sailing + ", asked " + dAsked + " at speed " + dSpeed + ", held after " + dHeldAfter
                + " s" + PayWhere("crate", dc));
            t.Report("handTakesDriftingCrate", sim.Sailing && dAsked && dHeldAfter <= 1f && dSpeed >= 2.3f && dSpeed <= 2.7f);
            t.Report("handDriftSpeedMps", dSpeed);
            crew.HostRemoveAll();
            if (carry.Held != null) carry.Drop();

            // B3: the same for the joiner, with the row's lag; the host sees the joiner hold it.
            player.TeleportToDeck(Dinghy.Spawn);
            Signal(t, "drift");
            yield return WaitSignal(t, "drift-at-rail", 10f);
            NetProp jd = crew.HostSpawnAt(true, 1.0f, HandsDriftAheadM);
            Signal(t, "drift-crate", IdText(jd));
            // The crate's speed is taken from the host's own positions (by wall clock) over the HandsDriftSpeedWindowS before the
            // joiner asked: the joiner's window draws it extrapolated from lagged states, and a first run measured 2.9 m/s there.
            long jdSeen = 0;
            var jdTicks = new List<long>();
            var jdSpots = new List<Vector3>();
            for (float end = Time.realtimeSinceStartup + HandsDriftWatchSeconds + 3f; Time.realtimeSinceStartup < end && jd != null;)
            {
                if (jd.Holder == joiner) { jdSeen = DateTime.UtcNow.Ticks; break; }
                if (jd.Floating) { jdTicks.Add(DateTime.UtcNow.Ticks); jdSpots.Add(jd.transform.position); }
                yield return null;
            }
            yield return WaitSignal(t, "drift-asked", 5f);
            string[] ja = HasSignal(t, "drift-asked") ? File.ReadAllText(SignalPath(t, "drift-asked")).Split(' ') : new string[0];
            bool jAsked = ja.Length == 3 && ja[0] == "1";
            long jAskedAt = jAsked ? long.Parse(ja[1], CultureInfo.InvariantCulture) : 0;
            float jDrawnSpeed = jAsked ? float.Parse(ja[2], CultureInfo.InvariantCulture) : float.NaN;
            int jEnd = jdTicks.FindLastIndex(k => k <= jAskedAt);
            long jFromTicks = jAskedAt - (long)(HandsDriftSpeedWindowS * TimeSpan.TicksPerSecond);
            int jStart = jdTicks.FindLastIndex(k => k <= jFromTicks);
            float jSpeed = jAsked && jStart >= 0 && jEnd > jStart
                ? Horizontal(jdSpots[jEnd] - jdSpots[jStart]) / ((jdTicks[jEnd] - jdTicks[jStart]) / (float)TimeSpan.TicksPerSecond) : float.NaN;
            float jHeldAfter = jAsked && jdSeen > 0 ? (jdSeen - jAskedAt) / (float)TimeSpan.TicksPerSecond : float.NaN;
            Debug.Log("salvage-hands: joiner's drifting crate: asked " + jAsked + "; its speed on the host just before " + jSpeed + ", as the joiner drew it "
                + jDrawnSpeed + "; host saw the joiner hold it " + jHeldAfter + " s after the ask" + PayWhere("crate", jd));
            t.Report("joinerHandTakesDriftingCrate", sim.Sailing && jAsked && jdSeen > 0 && jHeldAfter <= 1f && jSpeed >= 2.3f && jSpeed <= 2.7f);
            t.Report("joinerHandDriftSpeedMps", jSpeed);
            t.Report("joinerHandDriftDrawnSpeedMps", jDrawnSpeed);   // a measurement on the joiner's window: no pass bound
            crew.HostRemoveAll();
            Signal(t, "drift-done");
            sim.HostReset();

            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            Signal(t, "host-done");
            yield return WaitForPlayerToLeave(joiner, 20f);
        }

        const float HandsLiftSeconds = 3f, HandsLiftSettleM = 0.25f, HandsDriftAheadM = 10f, HandsDriftWatchSeconds = 8f, HandsDriftSpeedWindowS = 0.25f;

        // Looks at a drifting floater every frame until AimedHandFloater first names it (or `seconds` pass), then takes it with
        // TryGrab: done(asked, its flat speed over the HandsDriftSpeedWindowS just before, wall-clock ticks when asked).
        IEnumerator HandsTakeDrifting(NetProp c, float seconds, Action<bool, float, long> done)
        {
            var times = new Queue<float>();
            var spots = new Queue<Vector3>();
            for (float end = Time.realtimeSinceStartup + seconds; c != null && c.Floating && Time.realtimeSinceStartup < end;)
            {
                Vector3 at = c.transform.position;
                times.Enqueue(Time.time);
                spots.Enqueue(at);
                while (times.Count > 2 && Time.time - times.Peek() > HandsDriftSpeedWindowS) { times.Dequeue(); spots.Dequeue(); }
                player.LookAt(at);
                if (carry.AimedHandFloater() == c)
                {
                    float span = Time.time - times.Peek();
                    float speed = span > 0.1f ? Horizontal(at - spots.Peek()) / span : float.NaN;
                    long ticks = DateTime.UtcNow.Ticks;
                    done(carry.TryGrab(), speed, ticks);
                    yield break;
                }
                yield return null;
            }
            done(false, float.NaN, 0);
        }

        // ---- salvage-gadget --------------------------------------------------------------------

        static readonly Vector3 GadgetWalkFrom = new(-0.4f, 0.1f, 0.6f), GadgetWalkTo = new(-0.4f, 0.1f, -0.9f);
        static readonly Vector3 GadgetHostAside = new(-0.6f, 0.1f, 0.6f);
        const float GadgetWalkSeconds = 4f, GadgetSampleSeconds = 3f;
        // Where a stowed gadget rides, measured here from the drawn avatar (whose centre is 0.85 m above the feet): the
        // middle of the back is 1.1 m above the feet, and the gadget about 0.25 m behind it.
        const float GadgetBackUpFromCentreM = 1.1f - 0.85f, GadgetBackBehindM = 0.25f;

        NetProp Harpoon() => loose.Count > DinghyBuilder.HarpoonIndex ? loose[DinghyBuilder.HarpoonIndex] : null;

        Vector3 HarpoonSpawn() => spawns.Count > DinghyBuilder.HarpoonIndex ? spawns[DinghyBuilder.HarpoonIndex] : new Vector3(float.NaN, 0f, 0f);

        static bool HarpoonOnDeck(NetProp h) =>
            h != null && h.Mode == PropMode.Free && h.Holder == -1 && Dinghy.InFootprint(h.Body.position);

        bool HarpoonAtSpawn(NetProp h) =>
            h != null && h.Mode == PropMode.Free && h.Holder == -1 && Vector3.Distance(h.Body.position, HarpoonSpawn()) <= 0.3f;

        static bool NoGadgets(GadgetSync g, int a, int b) =>
            g != null && g.Of(a) == GadgetKind.None && g.Of(b) == GadgetKind.None && g.PropOf(a) == null && g.PropOf(b) == null;

        bool InSessionWith(int id)
        {
            foreach (int p in session.PlayerIds) if (p == id) return true;
            return false;
        }

        // salvage-gadget (pair): the gadget slot and the loaner harpoon (GadgetSync, Carry.ToggleGadget). Sea calm, not under
        // way (until the throw), bilge kept dry. Everything that needs the joiner comes first; then the joiner stows the
        // harpoon and leaves; last the host, alone, stows it and ends the session.
        IEnumerator SalvageGadget(AutoTest t)
        {
            if (t.IsHost) { yield return SalvageGadgetHost(t); yield break; }

            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) { yield return LeaveSession(); yield break; }
            var gadgets = GadgetSync.Instance;
            int host = NetSession.HostId, me = session.LocalId;
            player.TeleportToDeck(JoinerWatchSpot);
            NetProp h = Harpoon();
            yield return AutoTest.Until(() => h != null && props.HasHostState(h), 5f);
            yield return new WaitForSeconds(0.5f);
            t.Report("harpoonOnDeckAtStart", HarpoonOnDeck(h) && NoGadgets(gadgets, host, me));

            // The host stows it: this window shows the host's slot.
            yield return WaitSignal(t, "stowed", 40f);
            yield return AutoTest.Until(() => gadgets != null && gadgets.Of(host) == GadgetKind.Harpoon, 3f);
            t.Report("stowedShowsOnJoiner", gadgets != null && gadgets.Of(host) == GadgetKind.Harpoon && gadgets.PropOf(host) == h && h != null);

            // On the host's back while it walks, every frame for 3 s.
            Signal(t, "watching");
            yield return WaitSignal(t, "walking", 15f);
            Transform body = players.AvatarOf(host);
            Vector3 start = body != null ? body.position : Vector3.zero;
            float worst = 0f, moved = 0f;
            int n = 0;
            for (float end = Time.realtimeSinceStartup + GadgetSampleSeconds; Time.realtimeSinceStartup < end;)
            {
                body = players.AvatarOf(host);
                if (body != null && h != null)
                {
                    Vector3 fwd = new Vector3(body.forward.x, 0f, body.forward.z).normalized;
                    Vector3 want = body.position + Vector3.up * GadgetBackUpFromCentreM - fwd * GadgetBackBehindM;
                    worst = Mathf.Max(worst, Vector3.Distance(h.transform.position, want));
                    moved = Mathf.Max(moved, Horizontal(body.position - start));
                    n++;
                }
                yield return null;
            }
            Debug.Log("salvage-gadget: back samples " + n + ", host moved " + moved + " m, worst " + worst + " m");
            t.Report("harpoonFromBackM", n >= 30 && moved >= 0.8f ? worst : float.NaN, 0f, 0.6f);
            yield return WaitSignal(t, "walked", 10f);
            yield return new WaitForSeconds(0.4f);
            body = players.AvatarOf(host);
            if (body != null) player.LookAt(body.position + Vector3.up * 0.2f);
            yield return t.Shot("salvage-gadget-back");
            Signal(t, "shot-done");

            // The host, holding a tape roll, asked straight to take the harpoon out: still in its slot here, tape still held.
            yield return WaitSignal(t, "full-refused", 30f);
            NetProp jtape = Tool(ToolKind.TapeRoll, 0);
            yield return AutoTest.Until(() => gadgets.Of(host) == GadgetKind.Harpoon && h.Mode == PropMode.Stowed && jtape != null && jtape.Holder == host, 2f);
            t.Report("takeOutRefusedWhenFull", gadgets.Of(host) == GadgetKind.Harpoon && gadgets.PropOf(host) == h && h.Mode == PropMode.Stowed
                && h.Holder == -1 && jtape != null && jtape.Holder == host);
            Signal(t, "saw-full-refused");

            // Taken out on the host: its slot is empty here too, and it holds the harpoon.
            yield return WaitSignal(t, "taken-out", 40f);
            yield return AutoTest.Until(() => gadgets.Of(host) == GadgetKind.None && h.Holder == host, 3f);
            t.Report("takenOut", gadgets.Of(host) == GadgetKind.None && gadgets.PropOf(host) == null && h.Holder == host && h.Mode == PropMode.Free);
            Signal(t, "saw-taken-out");

            // Ask the host straight to stow, holding nothing.
            yield return WaitSignal(t, "empty-stow", 40f);
            if (carry.Held != null) carry.Drop();
            session.ToHost(new GadgetRequestMsg { Stow = true }, true);
            Signal(t, "empty-sent");

            // The host's Sail Again: slots empty, the harpoon at its spawn.
            yield return WaitSignal(t, "reset", 100f);
            yield return AutoTest.Until(() => NoGadgets(gadgets, host, me) && HarpoonAtSpawn(h), 3f);
            t.Report("resetReturnsHarpoon", HasSignal(t, "reset") && NoGadgets(gadgets, host, me) && HarpoonAtSpawn(h));
            Signal(t, "saw-reset");

            // Stow it here and leave the session.
            yield return WaitSignal(t, "joiner-stow", 60f);
            bool got = false;
            yield return Grab(h, ok => got = ok);
            carry.ToggleGadget();
            // The slot (reliable) and the prop's mode (unreliable prop state) arrive separately: wait for both.
            yield return AutoTest.Until(() => gadgets.Local == GadgetKind.Harpoon && h.Mode == PropMode.Stowed, 3f);
            bool stowedHere = got && gadgets.Local == GadgetKind.Harpoon && h.Mode == PropMode.Stowed;

            // Taken out again here (this window asks; PropSync.ExpectGrant holds it until the host's grant): 1.5 s later
            // still held, the slot empty, drawn. Every frame meanwhile: frames it was hidden or away from the hold point.
            yield return new WaitForSeconds(0.5f);
            carry.ToggleGadget();
            var drawn = h.GetComponentsInChildren<Renderer>(true);
            int hiddenFrames = 0, awayFrames = 0, frames = 0, grantedOddFrames = 0;
            for (float end = Time.realtimeSinceStartup + 1.5f; Time.realtimeSinceStartup < end;)
            {
                yield return null;
                frames++;
                bool anyOff = false;
                foreach (var r in drawn) if (!r.enabled) anyOff = true;
                if (anyOff) hiddenFrames++;
                bool away = carry.Held == h && Vector3.Distance(h.transform.position, carry.HoldPoint) > 1f;
                if (away) awayFrames++;
                // Granted by host state, yet hidden or away from the hands: the slot clearing (reliable) behind the grant.
                if (h.Holder == me && (anyOff || away)) grantedOddFrames++;
            }
            bool allDrawn = drawn.Length > 0;
            foreach (var r in drawn) allDrawn &= r.enabled;
            Debug.Log("salvage-gadget: joiner take-out: held " + (carry.Held != null ? carry.Held.name : "nothing") + ", holder " + h.Holder
                + ", mode " + h.Mode + ", slot " + gadgets.Local + ", drawn " + allDrawn + "; over " + frames + " frames, hidden in "
                + hiddenFrames + ", more than 1 m from the hold point in " + awayFrames + ", granted yet hidden or away in " + grantedOddFrames);
            bool tookOutHere = stowedHere && carry.Held == h && h.Holder == me && h.Mode == PropMode.Free && gadgets.Local == GadgetKind.None
                && gadgets.PropOf(me) == null && gadgets.Of(host) == GadgetKind.None && allDrawn;
            t.Report("joinerTakesOut", tookOutHere);
            Signal(t, "joiner-took-out");
            yield return WaitSignal(t, "host-saw-took-out", 10f);

            // Stow it again and leave the session.
            if (carry.Held != h) yield return Grab(h, ok => got = ok);
            carry.ToggleGadget();
            yield return AutoTest.Until(() => gadgets.Local == GadgetKind.Harpoon, 3f);
            player.TeleportToDeck(JoinerWatchSpot);
            player.Yaw = 0f;
            yield return new WaitForSeconds(0.6f);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            Signal(t, "joiner-stowed", got && gadgets.Local == GadgetKind.Harpoon ? "1" : "0");
            yield return new WaitForSeconds(0.3f);
            yield return LeaveSession();
        }

        IEnumerator SalvageGadgetHost(AutoTest t)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;
            var sim = Sim;
            var gadgets = GadgetSync.Instance;
            var nibblers = NibblerCrew.Instance;
            int me = session.LocalId;
            sim.HostSetSeaIntensity(0f);
            sim.HostReset();
            t.StartCoroutine(KeepDry());
            if (SalvageCrew.Instance != null) SalvageCrew.Instance.HostRemoveAll();
            player.TeleportToDeck(Dinghy.Spawn);
            yield return new WaitForSeconds(0.5f);
            NetProp h = Harpoon();

            // On deck at the start, nobody has a gadget, and the Nibblers hide beside the three crates only.
            t.Report("harpoonOnDeckAtStart", HarpoonOnDeck(h) && NoGadgets(gadgets, me, joiner));
            int hiding = nibblers != null ? nibblers.HidingPropCount : -1;
            Debug.Log("salvage-gadget: hiding props " + hiding);
            t.Report("threeHidingProps", HarpoonOnDeck(h) && hiding == 3);
            if (h != null) player.LookAt(h.Body.position);
            yield return t.Shot("salvage-gadget-deck");

            // Grab it and stow it.
            bool got = false;
            yield return Grab(h, ok => got = ok);
            carry.ToggleGadget();
            yield return AutoTest.Until(() => gadgets.Local == GadgetKind.Harpoon, 2f);
            yield return null;
            t.Report("stowed", got && gadgets.Local == GadgetKind.Harpoon && h.Mode == PropMode.Stowed && h.Holder == -1 && carry.Held == null);
            Signal(t, "stowed");

            // Walk while the joiner watches the harpoon on this sailor's back, turning to show it the back.
            yield return WaitSignal(t, "watching", 15f);
            player.TeleportToDeck(GadgetWalkFrom);
            player.Yaw = 0f;
            yield return new WaitForSeconds(0.5f);
            Signal(t, "walking");
            for (float k = 0f; k < GadgetWalkSeconds; k += Time.deltaTime)
            {
                player.TeleportToDeck(Vector3.Lerp(GadgetWalkFrom, GadgetWalkTo, k / GadgetWalkSeconds));
                player.Yaw = -90f * k / GadgetWalkSeconds;
                yield return null;
            }
            player.TeleportToDeck(GadgetWalkTo);
            player.Yaw = -90f;
            Signal(t, "walked");
            yield return WaitSignal(t, "shot-done", 15f);

            // A tape roll in hand with the harpoon stowed; then G with full hands leaves it stowed.
            // Hands empty and the harpoon held by nobody before the grab (Grab would drop anything held first).
            NetProp tape = Tool(ToolKind.TapeRoll, 0);
            bool handsEmpty = carry.Held == null && h.Holder == -1 && players.HeldPropOf(me) < 0;
            bool gotTape = false;
            yield return Grab(tape, ok => gotTape = ok);
            t.Report("canGrabWhileStowed", handsEmpty && gotTape && carry.Held == tape && h.Holder == -1 && gadgets.Local == GadgetKind.Harpoon
                && h.Mode == PropMode.Stowed);
            // G with full hands (Carry sends nothing then), and a take-out request straight to the host past Carry, as the
            // bad-input rows do: one second later the harpoon is still stowed in this slot and the tape still held.
            carry.ToggleGadget();
            session.ToHost(new GadgetRequestMsg { Stow = false }, true);
            yield return new WaitForSeconds(1f);
            Debug.Log("salvage-gadget: full-hands take-out: harpoon mode " + h.Mode + ", holder " + h.Holder + ", slot " + gadgets.Of(me)
                + ", held " + (carry.Held != null ? carry.Held.name : "nothing"));
            t.Report("takeOutRefusedWhenFull", gotTape && carry.Held == tape && tape.Holder == me && gadgets.Local == GadgetKind.Harpoon
                && gadgets.PropOf(me) == h && h.Mode == PropMode.Stowed && h.Holder == -1);
            Signal(t, "full-refused");
            yield return WaitSignal(t, "saw-full-refused", 10f);
            HandsPutBack(tape);
            yield return new WaitForSeconds(0.3f);

            // Empty hands: G takes it out into them.
            carry.ToggleGadget();
            yield return AutoTest.Until(() => carry.Held == h && h.Holder == me, 2f);
            bool tookOut = carry.Held == h && h.Holder == me && h.Mode == PropMode.Free && gadgets.Local == GadgetKind.None && gadgets.PropOf(me) == null;
            Signal(t, "taken-out");
            yield return WaitSignal(t, "saw-taken-out", 10f);
            t.Report("takenOut", tookOut);

            // A tape roll is not a gadget.
            HandsPutBack(h);
            yield return Grab(tape, ok => gotTape = ok);
            gadgets.RequestStow();
            yield return new WaitForSeconds(0.5f);
            t.Report("stowRefusedForATapeRoll", gotTape && gadgets.PropOf(me) == null && gadgets.Local == GadgetKind.None
                && tape.Mode == PropMode.Free && carry.Held == tape);
            HandsPutBack(tape);

            // The joiner asks straight to stow, holding nothing, while the harpoon lies free on the deck.
            yield return new WaitForSeconds(0.3f);
            Signal(t, "empty-stow");
            yield return WaitSignal(t, "empty-sent", 10f);
            yield return new WaitForSeconds(1f);
            t.Report("stowRefusedWithoutHolding", HasSignal(t, "empty-sent") && gadgets.Of(joiner) == GadgetKind.None
                && gadgets.PropOf(joiner) == null && h.Mode == PropMode.Free && h.Holder == -1);

            // Jammed into a leaking hole as a plug, and pulled out again.
            sim.HostHit(1);
            sim.HostHit(1);
            bool gotH = false;
            yield return Grab(h, ok => gotH = ok);
            yield return StandAt(1, WorkSpot[1]);
            yield return new WaitForSeconds(0.3f);
            carry.PressUse();
            yield return AutoTest.Until(() => h.Mode == PropMode.Jammed, 2f);
            bool jammed = h.Mode == PropMode.Jammed && carry.Held == null;
            carry.PressUse();
            yield return AutoTest.Until(() => h.Mode == PropMode.Free, 2f);
            t.Report("harpoonJamsAndComesOut", gotH && jammed && h.Mode == PropMode.Free && h.Holder == -1);

            // Stowed, overboard by the ladder, and back up it: still stowed.
            yield return Grab(h, ok => gotH = ok);
            carry.ToggleGadget();
            yield return AutoTest.Until(() => gadgets.Local == GadgetKind.Harpoon, 2f);
            bool stowedAgain = gotH && gadgets.Local == GadgetKind.Harpoon;
            player.TeleportToDeck(new Vector3(-Dinghy.HalfBeam + 0.05f, Dinghy.Gunwale + 0.05f, Dinghy.LadderTop.z));
            player.Yaw = -90f;
            player.Pitch = 0f;
            player.MoveInput = Vector3.forward;
            yield return AutoTest.Until(() => player.Swimming, 3f);
            player.MoveInput = Vector3.zero;
            bool swam = player.Swimming;
            yield return new WaitForSeconds(1f);
            bool climbed = false;
            Vector3 ladder = new Vector3(Dinghy.LadderOutside.x, 0f, Dinghy.LadderOutside.z);
            for (float end = Time.time + 15f; swam && !climbed && Time.time < end;)
            {
                Vector3 d = ladder - player.Eye;
                player.Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                player.MoveInput = Vector3.forward;
                climbed = player.TryClimb();
                yield return null;
            }
            player.MoveInput = Vector3.zero;
            yield return new WaitForSeconds(0.5f);
            t.Report("stowedSurvivesOverboard", stowedAgain && swam && climbed && !player.Swimming && gadgets.Local == GadgetKind.Harpoon
                && h.Mode == PropMode.Stowed);

            // Sail Again with it stowed: slots empty, the harpoon free at its spawn.
            bool stowedBefore = gadgets.Local == GadgetKind.Harpoon;
            sim.HostReset();
            props.HostResetScene();
            yield return null;
            yield return null;
            t.Report("resetReturnsHarpoon", stowedBefore && NoGadgets(gadgets, me, joiner) && HarpoonAtSpawn(h));
            Signal(t, "reset");
            yield return WaitSignal(t, "saw-reset", 10f);

            // Thrown overboard under way and left 10 s (about 25 m astern, still registered); the reset brings it back.
            yield return Grab(h, ok => gotH = ok);
            ClearStarboardRail();
            player.TeleportToDeck(RailSpot);
            player.Yaw = 90f;
            player.Pitch = -20f;
            yield return new WaitForSeconds(0.4f);
            sim.HostCastOff();
            carry.Throw();
            yield return AutoTest.Until(() => h.Floating, 4f);
            bool overboard = gotH && h.Floating;
            yield return new WaitForSeconds(10f);
            float astern = -h.transform.position.z - Dinghy.HalfLength;
            bool registered = props.HasHostState(h) && h.Id == DinghyBuilder.HarpoonIndex;
            Debug.Log("salvage-gadget: harpoon " + astern + " m astern after 10 s, floating " + h.Floating + ", registered " + registered);
            bool lost = overboard && h.Floating && registered && astern >= 20f;
            sim.HostReset();
            props.HostResetScene();
            yield return null;
            yield return null;
            t.Report("harpoonBackAfterLossAstern", lost && HarpoonAtSpawn(h));

            // The joiner stows it and leaves: it drops on the deck where the joiner stood.
            player.TeleportToDeck(GadgetHostAside);
            Signal(t, "joiner-stow");

            // The joiner stows it and takes it out again: here it holds prop 14 and both slots are empty.
            yield return WaitSignal(t, "joiner-took-out", 30f);
            Debug.Log("salvage-gadget: host sees the joiner's take-out: holder " + h.Holder + ", mode " + h.Mode + ", slot " + gadgets.Of(joiner));
            t.Report("joinerTakesOut", HasSignal(t, "joiner-took-out") && h.Holder == joiner && h.Mode == PropMode.Free
                && gadgets.Of(joiner) == GadgetKind.None && gadgets.PropOf(joiner) == null && gadgets.Of(me) == GadgetKind.None);
            Signal(t, "host-saw-took-out");

            yield return WaitSignal(t, "joiner-stowed", 30f);
            yield return AutoTest.Until(() => gadgets.Of(joiner) == GadgetKind.Harpoon, 3f);
            bool theirs = gadgets.Of(joiner) == GadgetKind.Harpoon && h.Mode == PropMode.Stowed;
            yield return WaitForPlayerToLeave(joiner, 15f);
            bool left = !InSessionWith(joiner);
            yield return AutoTest.Until(() => h.Mode == PropMode.Free && h.Holder == -1 && gadgets.PropOf(joiner) == null, 2f);
            t.Report("leaverDropsHarpoon", theirs && left && h.Mode == PropMode.Free && h.Holder == -1 && !h.Body.isKinematic
                && gadgets.PropOf(joiner) == null && gadgets.Of(joiner) == GadgetKind.None && Dinghy.InFootprint(h.Body.position));

            // Alone: stow it and end the session. Every slot empties, and nothing is logged as an error.
            yield return new WaitForSeconds(1f);
            yield return Grab(h, ok => gotH = ok);
            carry.ToggleGadget();
            yield return AutoTest.Until(() => gadgets.Local == GadgetKind.Harpoon, 2f);
            bool mine = gotH && gadgets.Local == GadgetKind.Harpoon;
            int problems = 0;
            Application.LogCallback watch = (msg, stack, type) => { if (type == LogType.Exception || type == LogType.Error) problems++; };
            Application.logMessageReceived += watch;
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            yield return LeaveSession();
            yield return AutoTest.Until(() => !session.InSession, 3f);
            yield return null;
            yield return null;
            Application.logMessageReceived -= watch;
            t.Report("slotsClearedAtSessionEnd", mine && !session.InSession && gadgets.Local == GadgetKind.None && problems == 0);
        }

        // ---- salvage-harpoon -------------------------------------------------------------------

        const int HarpoonRaceTrials = 5;
        const int RaceMarker = -1;   // a FloaterGrabMsg for no prop: FloaterSync ignores it; the host's race watcher sees it
        const float HookLandSeconds = 2f;

        // Free, held by nobody, inside the hull's outline (the same test as the harpoon on deck).
        static bool FreeAboard(NetProp p) => HarpoonOnDeck(p);

        // A hooked crate from the rail (FloaterSync.HookLandsClear): read HookSettleSeconds after it lands.
        const float HookSettleSeconds = 2f, HookStaysNearM = 2.5f, HookAtRestMps = 0.5f;
        static readonly Vector3 JoinerPortSpot = new(-1.08f, 0.1f, -0.5f);   // against the port rail, clear of the bungs and the tub

        // Waits for a hooked prop to land (Free after the flight), then HookSettleSeconds more: done(landed, where it landed, how
        // far from the hooker's body it landed, measured flat; NaN if it did not land or the hooker is unknown).
        static IEnumerator HookLandsThenSettles(NetProp c, Func<Vector3?> hooker, Action<bool, Vector3, float> done)
        {
            yield return AutoTest.Until(() => c != null && c.Mode == PropMode.Free, HookLandSeconds + 1f);
            bool landed = c != null && c.Mode == PropMode.Free;
            Vector3 at = landed ? c.Body.position : new Vector3(float.NaN, float.NaN, float.NaN);
            Vector3? by = hooker();
            float fromHooker = landed && by.HasValue ? Horizontal(at - by.Value) : float.NaN;
            if (landed) yield return new WaitForSeconds(HookSettleSeconds);
            done(landed, at, fromHooker);
        }

        // Free, held by nobody, inside the hull's outline, moving slower than HookAtRestMps and (nearM > 0) within nearM of `near`.
        static bool StaysAboard(NetProp c, Vector3 near, float nearM) => c != null && c.Mode == PropMode.Free && c.Holder == -1
            && Dinghy.InFootprint(c.Body.position) && c.Body.linearVelocity.magnitude < HookAtRestMps
            && (nearM <= 0f || Horizontal(c.Body.position - near) <= nearM);

        static string Settled(string name, NetProp c) => PayWhere(name, c) + (c != null ? " speed " + c.Body.linearVelocity.magnitude.ToString("F2", CultureInfo.InvariantCulture) : "");

        // salvage-harpoon (pair): only the harpoon hooks a crate (FloaterSync.HookAllowed, Carry.AimedFloater). Sea calm, not
        // under way, bilge kept dry. The joiner stows the harpoon and hooks a crate 8 m out, then one 8 m out from the port rail,
        // which must stay aboard (FloaterSync.HookLandsClear); Sail Again; the host, without the
        // harpoon, is told Copy.NeedsHarpoon, is refused a hook sent straight, still hooks a tape roll and the thrown harpoon,
        // and its own gear wins the aim over a crate; with the harpoon stowed it hooks a crate 8 m out from the rail and it stays
        // aboard, a second from the same spot and both stay, the crate wins the aim, a tape roll hooked from the rail lands
        // where it always has, and a bung in hand stops the hook. Last, five races at the joiner's rail: the host's hook and the joiner's hand on one
        // crate in one host frame. The joiner sends a marker FloaterGrabMsg just before its real one; on even trials the host
        // hooks when the marker lands (hook first, then the hand in the same frame), on odd trials when the hand request has
        // been handled (hand first, then the hook in the same frame).
        IEnumerator SalvageHarpoon(AutoTest t)
        {
            if (t.IsHost) { yield return SalvageHarpoonHost(t); yield break; }

            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) { yield return LeaveSession(); yield break; }
            var crew = SalvageCrew.Instance;
            var gadgets = GadgetSync.Instance;
            player.TeleportToDeck(JoinerWatchSpot);
            NetProp h = Harpoon();
            yield return AutoTest.Until(() => h != null && props.HasHostState(h), 5f);

            // Stow the harpoon, then hook a crate 8 m out from the starboard rail.
            yield return WaitSignal(t, "joiner-stow", 40f);
            bool got = false;
            yield return Grab(h, ok => got = ok);
            carry.ToggleGadget();
            yield return AutoTest.Until(() => gadgets.Local == GadgetKind.Harpoon && h.Mode == PropMode.Stowed, 3f);
            player.TeleportToDeck(RailSpot);
            Signal(t, "joiner-stowed", got && gadgets.Local == GadgetKind.Harpoon ? "1" : "0");
            yield return WaitSignal(t, "joiner-hook", 15f);
            int[] ids = ReadIds(t, "joiner-hook");
            NetProp c = null;
            yield return AutoTest.Until(() => ids.Length == 1 && (c = SalvageById(crew, ids[0])) != null && c.Floating, 3f);
            yield return HandsLookFrom(RailSpot, c);
            bool hooked = carry.TryHook();
            Signal(t, "joiner-hooked", hooked ? "1" : "0");

            // At the port rail facing the sea, hook a crate 8 m out to port (B1, read on the host).
            yield return WaitSignal(t, "joiner-port-hook", 15f);
            int[] port = ReadIds(t, "joiner-port-hook");
            c = null;
            yield return AutoTest.Until(() => port.Length == 1 && (c = SalvageById(crew, port[0])) != null && c.Floating, 3f);
            yield return HandsLookFrom(JoinerPortSpot, c);
            for (float end = Time.realtimeSinceStartup + 0.4f; Time.realtimeSinceStartup < end;)   // the host has this pose
            {
                if (c != null) player.LookAt(c.transform.position);
                yield return null;
            }
            bool portHooked = carry.TryHook();
            Signal(t, "joiner-port-hooked", portHooked ? "1" : "0");
            yield return WaitSignal(t, "joiner-hook-done", 15f);
            player.TeleportToDeck(JoinerWatchSpot);

            // The races: a marker request, then the hand, in one frame.
            for (int k = 0; k < HarpoonRaceTrials; k++)
            {
                string name = "race-" + k.ToString(CultureInfo.InvariantCulture);
                yield return WaitSignal(t, name, k == 0 ? 150f : 20f);
                int[] r = ReadIds(t, name);
                player.TeleportToDeck(RailSpot);
                c = null;
                yield return AutoTest.Until(() => r.Length == 1 && (c = SalvageById(crew, r[0])) != null && c.Floating, 3f);
                yield return HandsLookFrom(RailSpot, c);
                session.ToHost(new FloaterGrabMsg { Prop = RaceMarker }, true);
                bool asked = carry.TryGrab();
                Signal(t, name + "-sent", asked ? "1" : "0");
                yield return WaitSignal(t, name + "-done", 20f);
                yield return AutoTest.Until(() => carry.Held == null, 3f);   // the host removes the crate
            }

            yield return WaitSignal(t, "host-done", 20f);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            yield return LeaveSession();
        }

        IEnumerator SalvageHarpoonHost(AutoTest t)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;
            var sim = Sim;
            var crew = SalvageCrew.Instance;
            var gadgets = GadgetSync.Instance;
            var floaters = carry.Floaters;
            int me = session.LocalId;
            sim.HostSetSeaIntensity(0f);
            sim.HostReset();
            t.StartCoroutine(KeepDry());
            crew.HostRemoveAll();
            ClearStarboardRail();
            player.TeleportToDeck(Dinghy.Spawn);
            yield return new WaitForSeconds(0.5f);
            NetProp h = Harpoon();

            // The joiner stows the harpoon and hooks a crate 8 m out: free on deck within 2 m of the joiner.
            Signal(t, "joiner-stow");
            yield return WaitSignal(t, "joiner-stowed", 30f);
            yield return AutoTest.Until(() => gadgets.Of(joiner) == GadgetKind.Harpoon, 3f);
            bool theirs = gadgets.Of(joiner) == GadgetKind.Harpoon && gadgets.Of(me) == GadgetKind.None;
            NetProp jc = HandCrate(crew, 8f);
            Signal(t, "joiner-hook", IdText(jc));
            yield return WaitSignal(t, "joiner-hooked", 15f);
            int[] jAsked = ReadIds(t, "joiner-hooked");
            Func<bool> nearJoiner = () => jc != null && jc.Mode == PropMode.Free && jc.Holder == -1
                && players.TryGetLastState(joiner, out Vector3 jb, out _, out _) && Horizontal(jc.Body.position - jb) <= 2f;
            yield return AutoTest.Until(nearJoiner, HookLandSeconds + 1f);
            Debug.Log("salvage-harpoon: joiner's hook: joiner stowed " + theirs + ", asked " + (jAsked.Length == 1 && jAsked[0] == 1)
                + ", crate mode " + (jc != null ? jc.Mode.ToString() : "gone") + " at " + (jc != null ? jc.Body.position : Vector3.zero));
            t.Report("joinerHooksWithHarpoon", theirs && jAsked.Length == 1 && jAsked[0] == 1 && nearJoiner());
            crew.HostRemoveAll();

            // B1: the joiner, harpoon stowed, against the port rail facing the sea, hooks a crate 8 m out to port. 2 s after it
            // lands it is free inside the hull's outline, within 2.5 m of the joiner and at rest. A joiner's avatar has no
            // collider here, so where it landed against where the joiner stood is reported too.
            NetProp pc = crew.HostSpawnAt(false, 8f, JoinerPortSpot.z - Dinghy.HalfLength);
            Signal(t, "joiner-port-hook", IdText(pc));
            yield return WaitSignal(t, "joiner-port-hooked", 15f);
            int[] pAsked = ReadIds(t, "joiner-port-hooked");
            bool pLanded = false;
            Vector3 pLandedAt = Vector3.zero;
            float pFromJoiner = float.NaN;
            Func<Vector3?> joinerBody = () => players.TryGetLastState(joiner, out Vector3 jb, out _, out _) ? jb : (Vector3?)null;
            yield return HookLandsThenSettles(pc, joinerBody, (ok, at, from) => { pLanded = ok; pLandedAt = at; pFromJoiner = from; });
            bool jKnown = players.TryGetLastState(joiner, out Vector3 jAt, out _, out bool jSwim);
            Debug.Log("salvage-harpoon: joiner at the port rail: asked " + (pAsked.Length == 1 && pAsked[0] == 1) + ", landed " + pLanded
                + " at " + pLandedAt.ToString("F2") + ", " + pFromJoiner + " m (flat) from the joiner, 2 s later"
                + Settled("crate", pc) + ", joiner at " + jAt.ToString("F2") + " swimming " + jSwim);
            t.Report("joinerHookedFromRailStaysAboard", theirs && pAsked.Length == 1 && pAsked[0] == 1 && pLanded && jKnown && !jSwim
                && StaysAboard(pc, jAt, HookStaysNearM));
            t.Report("joinerHookLandsFromJoinerM", pFromJoiner, 0.8f, HookStaysNearM);
            crew.HostRemoveAll();
            Signal(t, "joiner-hook-done");

            // Sail Again: the harpoon back on deck, every slot empty.
            sim.HostReset();
            props.HostResetScene();
            crew.HostRemoveAll();
            sim.HostSetSeaIntensity(0f);
            ClearStarboardRail();
            yield return new WaitForSeconds(0.5f);

            // No harpoon, a crate 8 m out alone in the aim: told it needs the harpoon, and E asks nothing.
            NetProp c1 = HandCrate(crew, 8f);
            yield return HandsLookFrom(RailSpot, c1);
            bool saysNeeds = carry.Prompt == Copy.NeedsHarpoon;
            bool asked = carry.TryHook();
            Debug.Log("salvage-harpoon: no harpoon, crate alone: prompt '" + carry.Prompt + "', TryHook " + asked);
            t.Report("needsHarpoonPrompt", c1 != null && gadgets.Local == GadgetKind.None && saysNeeds && !asked);

            // A hook request straight to the host: the crate is still floating 1.5 s later.
            floaters.RequestHook(c1);
            bool c1Free = false, c1Afloat = false;
            yield return HandsWatch(c1, HandsRefuseWatchSeconds, (a, b) => { c1Free = a; c1Afloat = b; });
            t.Report("hostRefusesCrateWithoutHarpoon", c1 != null && c1Free && c1Afloat);
            crew.HostRemoveAll();

            // No harpoon: a tape roll 7 m out and a crate nearer the crosshair, both in the cone. The tape roll comes aboard.
            NetProp tape = Tool(ToolKind.TapeRoll, 0);
            if (tape != null) floaters.HostPutInSea(tape, new Vector3(Dinghy.HalfBeam + 7f, 0f, 0.6f));
            NetProp c2 = HandCrate(crew, 7f);
            yield return HandsLookFrom(RailSpot, c2);
            bool saysHook = carry.Prompt == Copy.HookAboard;
            asked = carry.TryHook();
            yield return AutoTest.Until(() => FreeAboard(tape), HookLandSeconds + 1f);
            Debug.Log("salvage-harpoon: own gear vs crate: prompt said hook " + saysHook + ", asked " + asked + ", tape " + (tape != null ? tape.Mode.ToString() : "none")
                + ", crate " + (c2 != null ? c2.Mode.ToString() : "gone"));
            t.Report("ownGearWinsTheAim", tape != null && c2 != null && saysHook && asked && FreeAboard(tape) && c2.Floating);
            HandsPutBack(tape);
            crew.HostRemoveAll();

            // No harpoon: a tape roll floating 6 m out comes aboard, and so does the harpoon after it is thrown overboard.
            if (tape != null) floaters.HostPutInSea(tape, new Vector3(Dinghy.HalfBeam + 6f, 0f, 0f));
            yield return HandsLookFrom(RailSpot, tape);
            bool tapeAsked = carry.TryHook();
            yield return AutoTest.Until(() => FreeAboard(tape), HookLandSeconds + 1f);
            bool tapeAboard = tapeAsked && FreeAboard(tape);
            HandsPutBack(tape);
            bool gotH = false;
            yield return Grab(h, ok => gotH = ok);
            player.TeleportToDeck(RailSpot);
            player.Yaw = 90f;
            player.Pitch = -20f;
            yield return new WaitForSeconds(0.4f);
            carry.Throw();
            yield return AutoTest.Until(() => h.Floating, 4f);
            bool overboard = gotH && h.Floating;
            yield return HandsLookFrom(RailSpot, h);
            bool harpoonAsked = carry.TryHook();
            yield return AutoTest.Until(() => FreeAboard(h), HookLandSeconds + 1f);
            Debug.Log("salvage-harpoon: own gear: tape asked " + tapeAsked + " aboard " + tapeAboard + "; harpoon overboard " + overboard
                + ", asked " + harpoonAsked + ", mode " + h.Mode + " at " + h.Body.position);
            t.Report("hookStillTakesOwnGear", tapeAboard && overboard && harpoonAsked && FreeAboard(h));

            // Stow the harpoon.
            yield return Grab(h, ok => gotH = ok);
            carry.ToggleGadget();
            yield return AutoTest.Until(() => gadgets.Local == GadgetKind.Harpoon && h.Mode == PropMode.Stowed, 2f);
            bool stowed = gotH && gadgets.Local == GadgetKind.Harpoon;

            // Harpoon stowed, a crate 8 m out: E, and within 2 s it is free inside the hull's outline.
            NetProp c3 = HandCrate(crew, 8f);
            yield return HandsLookFrom(RailSpot, c3);
            asked = carry.TryHook();
            yield return AutoTest.Until(() => FreeAboard(c3), HookLandSeconds);
            t.Report("hookBringsFarCrate", stowed && asked && FreeAboard(c3));

            // B1: that crate, hooked against the starboard rail facing the sea: 2 s after it lands it is free inside the hull's
            // outline, within 2.5 m of the host and at rest.
            // Where it landed against where the host stood is reported too: a first trial of the old landing rule left the crate
            // aboard every time (the host ended up standing on it), so staying aboard alone does not show the crate landed clear.
            bool c3Landed = false;
            Vector3 c3LandedAt = Vector3.zero;
            float c3FromHost = float.NaN;
            Func<Vector3?> hostBody = () => player.transform.position;
            yield return HookLandsThenSettles(c3, hostBody, (ok, at, from) => { c3Landed = ok; c3LandedAt = at; c3FromHost = from; });
            Vector3 hostAt = player.transform.position;
            Debug.Log("salvage-harpoon: from the rail: landed " + c3Landed + " at " + c3LandedAt.ToString("F2") + ", " + c3FromHost + " m (flat) from the host, 2 s later"
                + Settled("crate", c3) + ", host at " + hostAt.ToString("F2"));
            t.Report("hookedFromRailStaysAboard", stowed && asked && c3Landed && StaysAboard(c3, hostAt, HookStaysNearM));
            t.Report("hookLandsFromHostM", c3FromHost, 0.8f, HookStaysNearM);

            // B1: a second crate hooked from the same spot without moving: 2 s after it lands both are free inside the outline and
            // at rest.
            NetProp c3b = HandCrate(crew, 8f);
            for (int i = 0; i < 4; i++)
            {
                if (c3b != null) player.LookAt(c3b.transform.position);
                yield return null;
            }
            bool askedB = carry.TryHook();
            bool c3bLanded = false;
            Vector3 c3bLandedAt = Vector3.zero;
            yield return HookLandsThenSettles(c3b, hostBody, (ok, at, _) => { c3bLanded = ok; c3bLandedAt = at; });
            Debug.Log("salvage-harpoon: second from the same spot: asked " + askedB + ", landed " + c3bLanded + " at " + c3bLandedAt.ToString("F2")
                + ", 2 s later" + Settled("first", c3) + Settled("second", c3b) + ", host at " + player.transform.position.ToString("F2"));
            t.Report("secondCrateFromSameSpotStaysAboard", stowed && askedB && c3bLanded && StaysAboard(c3, Vector3.zero, 0f) && StaysAboard(c3b, Vector3.zero, 0f));
            crew.HostRemoveAll();

            // Harpoon stowed, the same tape roll and crate: the crate, nearer the crosshair, comes aboard.
            if (tape != null) floaters.HostPutInSea(tape, new Vector3(Dinghy.HalfBeam + 7f, 0f, 0.6f));
            NetProp c4 = HandCrate(crew, 7f);
            yield return HandsLookFrom(RailSpot, c4);
            asked = carry.TryHook();
            yield return AutoTest.Until(() => FreeAboard(c4), HookLandSeconds + 1f);
            t.Report("withHarpoonNearestWins", stowed && tape != null && asked && FreeAboard(c4) && tape.Floating);
            crew.HostRemoveAll();
            yield return HandsLookFrom(RailSpot, tape);   // the tape roll back aboard
            carry.TryHook();
            yield return AutoTest.Until(() => FreeAboard(tape), HookLandSeconds + 1f);
            HandsPutBack(tape);

            // B1: the crew's own gear lands where today's rule puts it: a tape roll hooked against the starboard rail lands
            // within 0.1 m (flat) of 1.2 m ahead of the hooker, clamped 0.45 m inside the hull (FloaterSync.HostOnHook).
            if (tape != null) floaters.HostPutInSea(tape, new Vector3(Dinghy.HalfBeam + 6f, 0f, 0f));
            yield return HandsLookFrom(RailSpot, tape);
            Vector3 hookBody = player.transform.position;
            Vector3 ahead = hookBody + Quaternion.Euler(0f, player.transform.eulerAngles.y, 0f) * Vector3.forward * 1.2f;
            float lmx = Dinghy.HalfBeam - 0.45f, lmz = Dinghy.HalfLength - 0.45f;
            Vector3 todays = new Vector3(Mathf.Clamp(ahead.x, -lmx, lmx), 0f, Mathf.Clamp(ahead.z, -lmz, lmz));
            bool tapeHooked = tape != null && tape.Floating && carry.TryHook();
            Vector3 tapeLanded = new Vector3(float.NaN, float.NaN, float.NaN);
            for (float end = Time.realtimeSinceStartup + HookLandSeconds + 1f; tapeHooked && Time.realtimeSinceStartup < end;)
            {
                yield return null;
                if (tape.Mode == PropMode.Free) { tapeLanded = tape.Body.position; break; }
            }
            float tapeOff = Horizontal(tapeLanded - todays);
            Debug.Log("salvage-harpoon: own gear from the rail: asked " + tapeHooked + ", today's point " + todays.ToString("F2") + ", landed "
                + tapeLanded.ToString("F2") + " (" + tapeOff + " m flat)");
            t.Report("ownGearLandsWhereItDid", tapeHooked && !float.IsNaN(tapeOff) && tapeOff <= 0.1f);
            yield return AutoTest.Until(() => FreeAboard(tape), 1f);
            HandsPutBack(tape);

            // Harpoon stowed, holding a bung, a crate in the aim: E asks nothing.
            NetProp bung = Tool(ToolKind.Bung, 0);
            bool gotBung = false;
            yield return Grab(bung, ok => gotBung = ok);
            NetProp c5 = HandCrate(crew, 8f);
            yield return HandsLookFrom(RailSpot, c5);
            asked = carry.TryHook();
            t.Report("hookRefusedWithFullHands", gotBung && carry.Held == bung && gadgets.Local == GadgetKind.Harpoon && c5 != null && !asked);
            HandsPutBack(bung);
            crew.HostRemoveAll();

            // The races. The watcher runs after FloaterSync's own handler for every FloaterGrabMsg.
            int raceCrate = -1, hookFrame = -1, handFrame = -1;
            bool hookFirst = false;
            session.OnHost<FloaterGrabMsg>((sender, m) =>
            {
                if (raceCrate < 0 || sender != joiner) return;
                if (m.Prop == RaceMarker)
                {
                    // Hook first: the joiner's hand request is next in this same delivery.
                    if (hookFirst && hookFrame < 0) { hookFrame = Time.frameCount; session.ToHost(new HookRequestMsg { Prop = raceCrate }, true); }
                    return;
                }
                if (m.Prop != raceCrate || handFrame >= 0) return;
                handFrame = Time.frameCount;
                // Hand first: FloaterSync has just handled it; the hook follows in this frame.
                if (!hookFirst) { hookFrame = Time.frameCount; session.ToHost(new HookRequestMsg { Prop = raceCrate }, true); }
            });
            // A crate seen Hooking must next be seen Free and held by nobody (it landed) before anyone holds it. The hand
            // handler sets Free and grants in one call, in the same delivery as the hook, so frames alone cannot see it: the
            // last mode seen is also taken at the source, when the crate leaves the sea (FloatingChanged) and when it gets a
            // holder (HolderChanged).
            PropMode lastSeen = PropMode.Floating;
            bool takenOffHook = false;
            string takenNote = "";
            Action<NetProp, bool> onFloating = (p, nowFloating) => { if (raceCrate >= 0 && p.Id == raceCrate) lastSeen = p.Mode; };
            Action<NetProp, int> onHolder = (p, holder) =>
            {
                if (raceCrate < 0 || p.Id != raceCrate || holder == -1) return;
                if (lastSeen == PropMode.Hooking && !takenOffHook)
                {
                    takenOffHook = true;
                    takenNote = "held by " + holder + " (mode now " + p.Mode + ") at frame " + Time.frameCount + ", last seen Hooking";
                }
                lastSeen = p.Mode;
            };
            floaters.FloatingChanged += onFloating;
            props.HolderChanged += onHolder;
            player.TeleportToDeck(Dinghy.Spawn);
            player.Yaw = 0f;
            player.Pitch = 0f;
            yield return new WaitForSeconds(0.5f);
            int good = 0;
            for (int k = 0; k < HarpoonRaceTrials; k++)
            {
                hookFirst = k % 2 == 0;
                hookFrame = handFrame = -1;
                lastSeen = PropMode.Floating;
                takenOffHook = false;
                takenNote = "";
                NetProp rc = HandCrate(crew, 1.5f);
                int count = crew.All.Count;
                raceCrate = rc != null ? rc.Id : -1;
                bool badFrame = false, countChanged = false;
                string name = "race-" + k.ToString(CultureInfo.InvariantCulture);
                Signal(t, name, IdText(rc));
                float settleAt = float.PositiveInfinity;
                for (float end = Time.realtimeSinceStartup + 15f; Time.realtimeSinceStartup < end && Time.realtimeSinceStartup < settleAt;)
                {
                    if (rc != null && rc.Mode == PropMode.Hooking && rc.Holder != -1) badFrame = true;
                    if (rc != null)
                    {
                        if (lastSeen == PropMode.Hooking && rc.Holder != -1 && !takenOffHook)
                        {
                            takenOffHook = true;
                            takenNote = "held by " + rc.Holder + " (mode " + rc.Mode + ") on sampled frame " + Time.frameCount + ", last seen Hooking";
                        }
                        lastSeen = rc.Mode;
                    }
                    if (crew.All.Count != count) countChanged = true;
                    if (handFrame >= 0 && float.IsPositiveInfinity(settleAt)) settleAt = Time.realtimeSinceStartup + 2.5f;   // the hook flies 0.9 s
                    yield return null;
                }
                raceCrate = -1;
                bool joinerHas = rc != null && rc.Mode == PropMode.Free && rc.Holder == joiner;
                bool onDeck = FreeAboard(rc);
                bool sameFrame = handFrame >= 0 && hookFrame == handFrame;
                bool ok = rc != null && count == 1 && (joinerHas || onDeck) && !badFrame && !countChanged && sameFrame && !takenOffHook;
                if (ok) good++;
                Debug.Log("salvage-harpoon: race " + k + (hookFirst ? " (hook first)" : " (hand first)") + ": hook frame " + hookFrame + ", hand frame "
                    + handFrame + ", mode " + (rc != null ? rc.Mode.ToString() : "gone") + ", holder " + (rc != null ? rc.Holder : -2)
                    + ", joiner has " + joinerHas + ", on deck " + onDeck + ", Hooking-while-held frame " + badFrame + ", count changed " + countChanged
                    + ", taken off the hook " + takenOffHook + (takenOffHook ? " (" + takenNote + ")" : ""));
                crew.HostRemoveAll();
                Signal(t, name + "-done");
                yield return new WaitForSeconds(0.3f);
            }
            floaters.FloatingChanged -= onFloating;
            props.HolderChanged -= onHolder;
            t.Report("oneCrateOneOutcome", good == HarpoonRaceTrials);

            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            Signal(t, "host-done");
            yield return WaitForPlayerToLeave(joiner, 20f);
        }

        // ---- salvage-pay -----------------------------------------------------------------------

        // A hooked crate lands HookLandAheadM (1.2 m) ahead of the hooker (FloaterSync.HostOnHook). The host hooks from x = PayHookX
        // facing starboard, so each crate lands at x = 0.9 abreast of it, clear of the host's own capsule (a crate landing
        // inside a capsule or another crate is thrown out of the boat), of the scene crate at (0.9, 1.6), of the hole at
        // (0.7, -1.2) and of the buckets, which are moved to the port bow first (PayBucketsAside).
        const float PayHookX = -0.3f, PayAZ = 0.9f, PayBZ = 0f, PayDZ = -0.9f, PayEZ = 0f, PaySecondZ1 = 0.9f, PaySecondZ2 = 0f;
        const float PayHookOutM = 6f;
        static readonly Vector3 PayJoinerSpot = new(-0.7f, 0.1f, -0.4f), PayHoldSpot = new(0f, 0.1f, -1.0f), PayRestSpot = new(-0.5f, 0.1f, -1.6f);
        static readonly Vector3 PaySinkSpot = new(0.4f, 0.1f, -0.5f);   // the high side as she lists to port
        static readonly Vector3 PayJamSpot = new(0.1f, 0.1f, -0.5f);   // facing hole site 1, clear of crate B
        static readonly Vector3[] PayBucketsAside = { new(-0.6f, 0.14f, 1.5f), new(-1.0f, 0.14f, 1.5f) };

        static IEnumerator PayEveryFrame(Func<bool> keepGoing, Action each)
        {
            while (keepGoing()) { each(); yield return null; }
        }

        static string PayWhere(string name, NetProp p) =>
            " " + name + (p == null ? " none" : " " + p.Mode + "/" + p.Holder + "@" + p.Body.position.ToString("F2"));

        static string PayNumbers(int[] n) => n == null ? "" : string.Join(" ", Array.ConvertAll(n, v => v.ToString(CultureInfo.InvariantCulture)));

        // The run's screens, which Boot puts on the run flow's object.
        static RunFlow PayRun => RunFlow.Instance;
        static PayoutScreen PayScreen => RunFlow.Instance != null ? RunFlow.Instance.GetComponent<PayoutScreen>() : null;
        static VoyageHud PayHud => RunFlow.Instance != null ? RunFlow.Instance.GetComponent<VoyageHud>() : null;
        static MenuScreen PayMenu => RunFlow.Instance != null ? RunFlow.Instance.GetComponent<MenuScreen>() : null;

        // Stands at the notice board (the host to its left, a joiner to its right) and signs on, as RunScenarios does.
        IEnumerator PaySignAtBoard()
        {
            player.TeleportToDeck(TavernBuilder.BoardCentre + new Vector3(session.IsHost ? -0.5f : 0.5f, -1.4f, 0.8f));
            player.LookAt(TavernBuilder.BoardCentre);
            yield return new WaitForSeconds(0.8f);
            PayRun.RequestSign(true);
        }

        // Host, harpoon stowed, under way: a crate PayHookOutM out to starboard abreast of z, hooked from (PayHookX, z);
        // done(the crate) once it is free on deck, else done(null).
        IEnumerator PayHookAboard(SalvageCrew crew, float z, Action<NetProp> done)
        {
            NetProp c = crew.HostSpawnAt(true, PayHookOutM, z - Dinghy.HalfLength);
            yield return HandsLookFrom(new Vector3(PayHookX, RailSpot.y, z), c);
            bool asked = carry.TryHook();
            yield return AutoTest.Until(() => FreeAboard(c), HookLandSeconds + 1f);
            Debug.Log("salvage-pay: hook at z " + z + ": asked " + asked + ", crate " + (c != null ? c.Mode + " at " + c.Body.position : "none"));
            done(asked && FreeAboard(c) ? c : null);
        }

        // Host: takes a crate lying by the starboard rail from 1 m inboard of it (FixScenarios.Grab's first stand, along the
        // boat, would put the player into the next crate along the rail).
        IEnumerator PayGrab(NetProp p, Action<bool> done)
        {
            if (p != null)
            {
                Vector3 at = p.Body.position;
                player.TeleportToDeck(new Vector3(at.x - 1f, 0.1f, at.z));
                yield return new WaitForSeconds(0.25f);
                player.LookAt(p.Body.position);
                yield return null;
                carry.TryGrab();
                yield return AutoTest.Until(() => p == null || (p.Holder == session.LocalId && carry.Held == p), 2f);
            }
            done(p != null && p.Holder == session.LocalId && carry.Held == p);
        }

        // Host: grabs the harpoon and stows it.
        IEnumerator PayStowHarpoon(Action<bool> done)
        {
            var gadgets = GadgetSync.Instance;
            NetProp h = Harpoon();
            bool got = false;
            yield return Grab(h, ok => got = ok);
            carry.ToggleGadget();
            yield return AutoTest.Until(() => gadgets.Local == GadgetKind.Harpoon && h.Mode == PropMode.Stowed, 3f);
            done(got && gadgets.Local == GadgetKind.Harpoon);
        }

        // salvage-pay (pair, through the run flow as full-run is): the pay and the count (SalvageCrew.AboardCount, PayoutMsg
        // Crates and CrateBonus, the pay screen's crates line, the HUD's crew line). Both sign on at the board. The voyage
        // clock is held at scale 1 after cast-off (RunFlow sets it every frame, so the scenario sets it after RunFlow each
        // frame) and the Nibblers are taken off, so the deck work has the time it needs; the bilge is kept dry. Voyage one: the
        // host stows the harpoon and hooks crates A, B and D aboard; crate C goes in the sea; D is jammed into a leaking hole
        // (2 aboard), pulled out (3), B held on deck (3), B held out over the sea from the rail (3 on both windows: the holder
        // is on deck), the host walks off the deck holding B (B left out of the count while it is still held; B floats; 2); back aboard,
        // 1 s after the last change both windows count the same and show it on the crew line. Then E is hooked, and while it
        // flies (Hooking) over the deck the clock is sped up so the voyage arrives in the next fixed step: the count at arrival
        // leaves E out.
        // The payout carries that count and 40, the pay adds them, the crates line follows the fee line, both windows show
        // the same numbers. Sail Again clears every crate and slot and brings the harpoon back. Voyage two (scale 1 again):
        // two crates hooked aboard, then holes and water past the line until she sinks: no pay, the purse unchanged, and no
        // crates line.
        IEnumerator SalvagePay(AutoTest t)
        {
            RunFlow.FastVoyage = true;
            RunFlow.FastSignOn = true;
            yield return null;
            if (t.IsHost) yield return SalvagePayHost(t); else yield return SalvagePayJoiner(t);
        }

        IEnumerator SalvagePayHost(AutoTest t)
        {
            var sim = Sim;
            var run = PayRun;
            var payout = PayScreen;
            var hud = PayHud;
            var crew = SalvageCrew.Instance;
            var gadgets = GadgetSync.Instance;
            var nibblers = NibblerCrew.Instance;
            PayMenu.Host();
            yield return AutoTest.Until(() => session.InSession, 5f);
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 40f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;
            int me = session.LocalId;

            // The voyage clock at the scenario's scale while sailing, and the bilge kept dry while asked.
            float scale = float.NaN;
            bool dry = false, on = true;
            t.StartCoroutine(PayEveryFrame(() => on && session.InSession, () =>
            {
                if (!float.IsNaN(scale) && sim.Clock.Phase == VoyagePhase.Sailing) sim.ClockScale = scale;
                if (dry) sim.Hull.Bail(1000f);
            }));

            // ---- voyage one ----
            yield return AutoTest.Until(() => run.HasSigned(joiner), 15f);
            yield return PaySignAtBoard();
            yield return AutoTest.Until(() => sim.Clock.Phase == VoyagePhase.Sailing, 8f);
            RunFlow.FastSignOn = false;   // the payout must stay up until this scenario's own Sail Again
            scale = 1f;
            float sailedAt = Time.realtimeSinceStartup;
            if (nibblers != null) nibblers.HostSpawn(0);
            dry = true;
            yield return AutoTest.Until(() => Tavern.Instance != null && !Tavern.Instance.Ashore, 5f);
            yield return new WaitForSeconds(1f);
            ClearStarboardRail(PayBucketsAside);
            bool stowed = false;
            yield return PayStowHarpoon(ok => stowed = ok);
            NetProp a = null, b = null, d = null;
            yield return PayHookAboard(crew, PayAZ, c => a = c);
            yield return PayHookAboard(crew, PayBZ, c => b = c);
            yield return PayHookAboard(crew, PayDZ, c => d = c);
            Debug.Log("salvage-pay: stowed " + stowed + "," + PayWhere("A", a) + PayWhere("B", b) + PayWhere("D", d));

            // C in the sea, ahead to port; D jammed into a leaking hole.
            NetProp cSea = crew.HostSpawnAt(false, 4f, 25f);
            sim.HostHit(1);
            sim.HostHit(1);
            bool gotD = false;
            yield return PayGrab(d, ok => gotD = ok);
            yield return StandAt(1, PayJamSpot);
            yield return new WaitForSeconds(0.3f);
            carry.PressUse();
            yield return AutoTest.Until(() => d != null && d.Mode == PropMode.Jammed, 2f);
            yield return new WaitForSeconds(0.3f);
            int jammedCount = crew.AboardCount();
            Debug.Log("salvage-pay: D jammed " + (d != null && d.Mode == PropMode.Jammed) + ", count " + jammedCount + ", crates " + crew.All.Count
                + ", C floating " + (cSea != null && cSea.Floating) + PayWhere("A", a) + PayWhere("B", b) + PayWhere("D", d));
            t.Report("jammedCrateNotAboard", gotD && d.Mode == PropMode.Jammed && FreeAboard(a) && FreeAboard(b) && cSea != null && cSea.Floating
                && jammedCount == 2);

            // D pulled out: it comes back free just above the hole, and is set down.
            carry.PressUse();
            yield return AutoTest.Until(() => d != null && d.Mode == PropMode.Free, 2f);
            yield return AutoTest.Until(() => FreeAboard(d) && d.Body.linearVelocity.magnitude < 0.2f, 3f);
            yield return new WaitForSeconds(0.3f);
            int pulledCount = crew.AboardCount();
            Debug.Log("salvage-pay: D pulled out, count " + pulledCount + PayWhere("A", a) + PayWhere("B", b) + PayWhere("D", d));
            t.Report("pulledOutCrateAboard", FreeAboard(d) && FreeAboard(a) && FreeAboard(b) && cSea != null && cSea.Floating && pulledCount == 3);

            // B in the host's hands on deck.
            bool gotB = false;
            yield return PayGrab(b, ok => gotB = ok);
            player.TeleportToDeck(PayHoldSpot);
            player.Yaw = 0f;
            player.Pitch = 10f;
            yield return new WaitForSeconds(0.4f);
            int heldCount = crew.AboardCount();
            Debug.Log("salvage-pay: B held " + gotB + " at " + (b != null ? b.Body.position : Vector3.zero) + ", count " + heldCount);
            t.Report("heldCrateAboard", gotB && b.Holder == me && carry.Held == b && Dinghy.InFootprint(b.Body.position) && heldCount == 3);

            // B2: against the starboard rail facing the sea, level, B held out over the water: it counts on both windows,
            // because the one holding it stands on deck.
            player.TeleportToDeck(RailSpot);
            player.Yaw = 90f;
            player.Pitch = 0f;
            yield return new WaitForSeconds(0.6f);
            bool overWater = gotB && b.Holder == me && carry.Held == b && !Dinghy.InFootprint(b.Body.position);
            int seaCount = crew.AboardCount();
            Signal(t, "held-sea", IdText(b) + " " + seaCount.ToString(CultureInfo.InvariantCulture));
            yield return WaitSignal(t, "joiner-held-sea", 10f);
            string[] js = HasSignal(t, "joiner-held-sea") ? File.ReadAllText(SignalPath(t, "joiner-held-sea")).Split(' ') : new string[0];
            bool joinerCounts = js.Length == 2 && js[0] == "3" && js[1] == "1";
            Debug.Log("salvage-pay: B held over the sea " + overWater + " at " + (b != null ? b.Body.position : Vector3.zero).ToString("F2") + ", host at "
                + player.transform.position.ToString("F2") + ", count " + seaCount + "; joiner '" + string.Join(" ", js) + "'");
            t.Report("heldCrateCountsFacingTheSea", overWater && seaCount == 3 && joinerCounts);

            // Off the deck by the port gunwale holding B: B is let go and floats. B2: in every frame between the host's body
            // leaving the hull's outline and B being let go, the count leaves B out.
            player.TeleportToDeck(new Vector3(-Dinghy.HalfBeam + 0.05f, Dinghy.Gunwale + 0.05f, Dinghy.LadderTop.z));
            player.Yaw = -90f;
            player.Pitch = 0f;
            player.MoveInput = Vector3.forward;
            int offDeckFrames = 0, offDeckWithB = 0;
            for (float end = Time.realtimeSinceStartup + 3f; !player.Swimming && Time.realtimeSinceStartup < end;)
            {
                yield return null;
                Transform hostBody = players.AvatarOf(me);
                if (player.Swimming || b == null || b.Holder != me || hostBody == null || Dinghy.InFootprint(hostBody.position)) continue;
                offDeckFrames++;
                if (crew.AboardCount() > (FreeAboard(a) ? 1 : 0) + (FreeAboard(d) ? 1 : 0)) offDeckWithB++;
            }
            player.MoveInput = Vector3.zero;
            Debug.Log("salvage-pay: leaving the deck holding B: " + offDeckFrames + " frames off the deck still holding it, " + offDeckWithB + " of them counted B");
            t.Report("heldCrateNotAboardWhenHolderLeavesTheDeck", gotB && offDeckFrames > 0 && offDeckWithB == 0);
            bool swam = player.Swimming;
            yield return AutoTest.Until(() => b != null && b.Floating, 3f);
            yield return new WaitForSeconds(0.2f);
            int overCount = crew.AboardCount();
            Debug.Log("salvage-pay: overboard " + swam + ", B holder " + (b != null ? b.Holder : -2) + ", mode " + (b != null ? b.Mode.ToString() : "gone")
                + ", count " + overCount);
            t.Report("overboardDropsTheCrate", gotB && swam && b != null && b.Holder == -1 && b.Floating && carry.Held == null && overCount == 2);

            // Back aboard; 1 s after the last change, both windows' counts and crew lines.
            player.TeleportToDeck(PayRestSpot);
            player.Yaw = 0f;
            player.Pitch = 10f;
            int last = crew.AboardCount();
            float changedAt = Time.realtimeSinceStartup;
            for (float end = Time.realtimeSinceStartup + 8f; Time.realtimeSinceStartup < end && Time.realtimeSinceStartup - changedAt < 1f;)
            {
                yield return null;
                int now = crew.AboardCount();
                if (now != last) { last = now; changedAt = Time.realtimeSinceStartup; }
            }
            int restCount = crew.AboardCount();
            int n = nibblers != null ? nibblers.All.Count : 0;
            string hostLine = hud.CrewLineShown;
            bool hostLineOk = hostLine == Copy.CrewLine(2, n, restCount);
            string full = Copy.CrewLine(2, n, restCount);
            int cut = full.LastIndexOf("   ", StringComparison.Ordinal);
            Func<string, float> width = text => Ui.Small != null ? Ui.Small.CalcSize(new GUIContent(text)).x : float.NaN;
            Debug.Log("salvage-pay: at rest count " + restCount + ", host line '" + hostLine + "'; in Ui.Small the full crew line is " + width(full)
                + " px wide, its rows " + (cut > 0 ? width(full.Substring(0, cut)) + " and " + width(full.Substring(cut + 3)) : "?")
                + " px; the voyage panel's text room is " + Ui.S(330f - 32f) + " px (Ui.Scale " + Ui.Scale + ")");
            Signal(t, "rest", restCount.ToString(CultureInfo.InvariantCulture));
            yield return WaitSignal(t, "joiner-rest", 10f);
            string[] jr = HasSignal(t, "joiner-rest") ? File.ReadAllText(SignalPath(t, "joiner-rest")).Split(' ') : new string[0];
            bool joinerAgrees = jr.Length == 2 && jr[0] == restCount.ToString(CultureInfo.InvariantCulture) && jr[1] == "1";
            Debug.Log("salvage-pay: joiner at rest '" + string.Join(" ", jr) + "'");
            yield return t.Shot("salvage-pay-hud");
            t.Report("hudCountAgreesAtRest", restCount == 2 && hostLineOk && joinerAgrees);

            // E hooked; while it flies the clock is sped up so the voyage arrives in the next fixed step.
            bool arrived = false;
            int countAtArrival = -1;
            PropMode eModeAtArrival = PropMode.Free;
            bool eOverDeckAtArrival = false;
            ConditionReport expected = default;
            NetProp e = null;
            int purseBefore = run.Purse;
            Action<VoyagePhase> onPhase = ph =>
            {
                if (ph != VoyagePhase.Arrived || arrived) return;
                arrived = true;
                countAtArrival = crew.AboardCount();
                eModeAtArrival = e != null ? e.Mode : PropMode.Free;
                eOverDeckAtArrival = e != null && Dinghy.InFootprint(e.Body.position);
                expected = Payout.Assess(sim.Hull);
            };
            sim.PhaseChanged += onPhase;
            e = crew.HostSpawnAt(true, PayHookOutM, PayEZ - Dinghy.HalfLength);
            yield return HandsLookFrom(new Vector3(PayHookX, RailSpot.y, PayEZ), e);
            bool eAsked = carry.TryHook();
            // Over the deck but still on the hook: inside the hull's outline for about the last tenth of its 0.9 s flight.
            yield return AutoTest.Until(() => e != null && e.Mode == PropMode.Hooking, 1f);
            yield return AutoTest.Until(() => e != null && e.Mode == PropMode.Hooking && Dinghy.InFootprint(e.Body.position), 1f);
            bool eFlying = e != null && e.Mode == PropMode.Hooking && Dinghy.InFootprint(e.Body.position);
            dry = false;
            float remaining = (1f - sim.Clock.Progress01) * VoyageClock.Seconds;
            Debug.Log("salvage-pay: voyage one under way " + (Time.realtimeSinceStartup - sailedAt) + " s, progress " + sim.Clock.Progress01
                + "; E asked " + eAsked + ", flying " + eFlying);
            if (eFlying)
            {
                scale = remaining / Time.fixedDeltaTime * 2f + 1f;
                sim.ClockScale = scale;
            }
            yield return AutoTest.Until(() => sim.Clock.Phase != VoyagePhase.Sailing, eFlying ? 2f : 1f);
            sim.PhaseChanged -= onPhase;
            scale = float.NaN;
            Debug.Log("salvage-pay: arrived " + arrived + " after " + (Time.realtimeSinceStartup - sailedAt) + " s, count " + countAtArrival
                + ", E mode " + eModeAtArrival + ", over the deck " + eOverDeckAtArrival);
            t.Report("hookingCrateNotAboard", eFlying && arrived && eModeAtArrival == PropMode.Hooking && eOverDeckAtArrival && countAtArrival == 2);

            // The payout.
            yield return AutoTest.Until(() => payout.Visible, 5f);
            var po = run.Payout;
            Debug.Log("salvage-pay: payout crates " + (po.HasValue ? po.Value.Crates : -1) + ", bonus " + (po.HasValue ? po.Value.CrateBonus : -1)
                + ", pay " + (po.HasValue ? po.Value.Pay : -1) + ", condition " + expected.ConditionPct + ", purse " + run.Purse);
            t.Report("payoutCrates", arrived && po.HasValue && countAtArrival > 0 && po.Value.Crates == countAtArrival);
            t.Report("payoutCrateBonus", po.HasValue && po.Value.CrateBonus == 40);
            t.Report("payIncludesCrates", arrived && po.HasValue && !po.Value.Sunk && po.Value.Crates > 0 && po.Value.ConditionPct == expected.ConditionPct
                && po.Value.Pay == 500 * expected.ConditionPct / 100 + po.Value.Crates * 40 && run.Purse == purseBefore + po.Value.Pay);
            string[] lines = payout.Lines;
            int fee = lines != null && po.HasValue ? Array.IndexOf(lines, Copy.FeeLine(po.Value.Fee)) : -1;
            t.Report("payoutLineShown", fee >= 0 && fee + 1 < lines.Length && lines[fee + 1] == Copy.CratesLine(po.Value.Crates, 40));
            yield return t.Shot("salvage-pay-payout");
            string mine = PayNumbers(payout.Numbers);
            Signal(t, "host-numbers", mine);
            yield return WaitSignal(t, "joiner-numbers", 20f);
            string theirs = HasSignal(t, "joiner-numbers") ? File.ReadAllText(SignalPath(t, "joiner-numbers")) : null;
            Debug.Log("salvage-pay: numbers host '" + mine + "', joiner '" + theirs + "'");
            t.Report("payoutNumbersIdentical", theirs != null && theirs.Length > 0 && theirs == mine);

            // Sail Again: no crate, no slot, the harpoon at its spawn.
            int cratesBefore = crew.All.Count;
            run.HostSailAgain();
            yield return new WaitForSeconds(0.6f);
            NetProp h = Harpoon();
            Debug.Log("salvage-pay: Sail Again: crates " + cratesBefore + " -> " + crew.All.Count + ", harpoon at spawn " + HarpoonAtSpawn(h));
            t.Report("sailAgainClearsSalvage", cratesBefore >= 3 && crew.All.Count == 0 && NoGadgets(gadgets, me, joiner) && HarpoonAtSpawn(h));
            Signal(t, "sailed-again");

            // ---- voyage two ----
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 10f);
            RunFlow.FastSignOn = true;
            yield return AutoTest.Until(() => run.HasSigned(joiner), 20f);
            yield return PaySignAtBoard();
            yield return AutoTest.Until(() => sim.Clock.Phase == VoyagePhase.Sailing, 8f);
            RunFlow.FastSignOn = false;
            scale = 1f;
            float sailed2At = Time.realtimeSinceStartup;
            if (nibblers != null) nibblers.HostSpawn(0);
            dry = true;
            int purseBefore2 = run.Purse;
            yield return AutoTest.Until(() => Tavern.Instance != null && !Tavern.Instance.Ashore, 5f);
            yield return new WaitForSeconds(1f);
            ClearStarboardRail(PayBucketsAside);
            stowed = false;
            yield return PayStowHarpoon(ok => stowed = ok);
            NetProp s1 = null, s2 = null;
            yield return PayHookAboard(crew, PaySecondZ1, c => s1 = c);
            yield return PayHookAboard(crew, PaySecondZ2, c => s2 = c);
            int onDeck2 = crew.AboardCount();
            Debug.Log("salvage-pay: voyage two: stowed " + stowed + ", two crates aboard " + (s1 != null && s2 != null) + ", count " + onDeck2);
            // The boat lists as she floods and the sea comes over the low gunwale: a loose crate slides there and floats off
            // before she sinks. One crate stays in the host's hands on the high side, so the count at the sinking is not 0.
            bool holding = false;
            yield return PayGrab(s1, ok => holding = ok);
            GameSettings.SloshExaggeration = 0f;   // the host's own stagger off, a local comfort setting (as full-run does)
            player.TeleportToDeck(PaySinkSpot);
            player.Yaw = 0f;
            player.Pitch = 10f;
            dry = false;
            sim.HostHit(2);
            sim.HostHit(2);
            sim.HostAddWater(HullModel.LineAt * HullModel.CapacityLitres + 10f);
            for (float end = Time.realtimeSinceStartup + 40f, next = 0f; sim.Clock.Phase != VoyagePhase.Sunk && Time.realtimeSinceStartup < end;)
            {
                if (Time.realtimeSinceStartup >= next)
                {
                    next = Time.realtimeSinceStartup + 2f;
                    Debug.Log("salvage-pay: sinking, flood " + sim.Hull.Flood01 + ", count " + crew.AboardCount() + PayWhere("S1", s1) + PayWhere("S2", s2));
                }
                yield return null;
            }
            Debug.Log("salvage-pay: voyage two sunk " + (sim.Clock.Phase == VoyagePhase.Sunk) + " after " + (Time.realtimeSinceStartup - sailed2At) + " s, holding "
                + holding + PayWhere("S1", s1) + PayWhere("S2", s2));
            yield return AutoTest.Until(() => payout.Visible, RunFlow.SunkPayoutDelaySeconds + 3f);
            var po2 = run.Payout;
            string[] lines2 = payout.Lines;
            bool noCratesLine = lines2 != null && po2.HasValue && Array.IndexOf(lines2, Copy.CratesLine(po2.Value.Crates, po2.Value.CrateBonus)) < 0
                && Array.IndexOf(lines2, Copy.CratesLine(po2.Value.Crates, 40)) < 0;
            Debug.Log("salvage-pay: sunk payout crates " + (po2.HasValue ? po2.Value.Crates : -1) + ", pay " + (po2.HasValue ? po2.Value.Pay : -1)
                + ", purse " + purseBefore2 + " -> " + run.Purse + ", no crates line " + noCratesLine);
            t.Report("sunkPaysNothingWithCrates", onDeck2 == 2 && po2.HasValue && po2.Value.Sunk && po2.Value.Crates > 0 && po2.Value.Pay == 0
                && run.Purse == purseBefore2 && po2.Value.Purse == purseBefore2 && noCratesLine);
            yield return t.Shot("salvage-pay-sunk");
            Signal(t, "sunk-checked");

            yield return WaitSignal(t, "joiner-done", 30f);
            on = false;
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            t.Report("joinerFinished", HasSignal(t, "joiner-done"));
        }

        IEnumerator SalvagePayJoiner(AutoTest t)
        {
            var sim = Sim;
            var run = PayRun;
            var payout = PayScreen;
            var hud = PayHud;
            var menu = PayMenu;
            var crew = SalvageCrew.Instance;
            var gadgets = GadgetSync.Instance;
            var nibblers = NibblerCrew.Instance;

            // Join through the menu, retrying while the host is not listening yet.
            for (float end = Time.realtimeSinceStartup + 30f; !session.InSession && Time.realtimeSinceStartup < end;)
            {
                if (!session.IsClient) menu.Join("127.0.0.1");
                yield return AutoTest.Until(() => session.InSession || !session.IsClient, 3f);
                if (!session.InSession && session.IsClient) yield return AutoTest.Until(() => session.InSession, 2f);
                if (!session.InSession) yield return new WaitForSeconds(0.5f);
            }
            t.Report("connected", session.InSession);
            if (!session.InSession) yield break;
            int host = NetSession.HostId, me = session.LocalId;

            // Voyage one.
            yield return PaySignAtBoard();
            yield return AutoTest.Until(() => sim.Clock.Phase == VoyagePhase.Sailing, 30f);
            yield return AutoTest.Until(() => Tavern.Instance != null && !Tavern.Instance.Ashore, 5f);
            player.TeleportToDeck(PayJoinerSpot);

            // B2: the host at the rail holding B out over the sea: this window counts it too.
            yield return WaitSignal(t, "held-sea", 120f);
            string[] hs = HasSignal(t, "held-sea") ? File.ReadAllText(SignalPath(t, "held-sea")).Split(' ') : new string[0];
            int bId = hs.Length == 2 && int.TryParse(hs[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int bi) ? bi : -1;
            NetProp hb = null;
            yield return AutoTest.Until(() => (hb = SalvageById(crew, bId)) != null && hb.Holder == host && !Dinghy.InFootprint(hb.Body.position)
                && crew.AboardCount() == 3, 3f);
            bool seenOver = hb != null && hb.Holder == host && !Dinghy.InFootprint(hb.Body.position);
            int seaCount = crew.AboardCount();
            Debug.Log("salvage-pay: joiner sees B held over the sea " + seenOver + " at " + (hb != null ? hb.Body.position : Vector3.zero).ToString("F2")
                + ", count " + seaCount + ", host's '" + string.Join(" ", hs) + "'");
            Signal(t, "joiner-held-sea", seaCount.ToString(CultureInfo.InvariantCulture) + " " + (seenOver ? "1" : "0"));
            t.Report("heldCrateCountsFacingTheSea", seenOver && seaCount == 3);

            // At rest: this window's count and crew line against the host's count.
            yield return WaitSignal(t, "rest", 120f);
            string[] hr = HasSignal(t, "rest") ? File.ReadAllText(SignalPath(t, "rest")).Split(' ') : new string[0];
            int hostCount = hr.Length == 1 && int.TryParse(hr[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int hc) ? hc : -1;
            int myCount = crew.AboardCount();
            int n = nibblers != null ? nibblers.All.Count : 0;
            bool lineOk = hud.CrewLineShown == Copy.CrewLine(2, n, hostCount);
            Debug.Log("salvage-pay: joiner at rest: host count " + hostCount + ", mine " + myCount + ", line '" + hud.CrewLineShown + "'");
            Signal(t, "joiner-rest", myCount.ToString(CultureInfo.InvariantCulture) + " " + (lineOk ? "1" : "0"));
            t.Report("hudCountAgreesAtRest", hostCount == 2 && myCount == hostCount && lineOk);

            // The payout from the host's message.
            yield return AutoTest.Until(() => payout.Visible && run.Payout.HasValue && !run.Payout.Value.Sunk, 60f);
            var po = run.Payout;
            string[] lines = payout.Lines;
            int fee = lines != null && po.HasValue ? Array.IndexOf(lines, Copy.FeeLine(po.Value.Fee)) : -1;
            t.Report("payoutLineShown", po.HasValue && po.Value.Crates > 0 && fee >= 0 && fee + 1 < lines.Length
                && lines[fee + 1] == Copy.CratesLine(po.Value.Crates, 40));
            string mine = PayNumbers(payout.Numbers);
            Signal(t, "joiner-numbers", mine);
            yield return WaitSignal(t, "host-numbers", 20f);
            string theirs = HasSignal(t, "host-numbers") ? File.ReadAllText(SignalPath(t, "host-numbers")) : null;
            t.Report("payoutNumbersIdentical", theirs != null && theirs.Length > 0 && theirs == mine);
            yield return t.Shot("salvage-pay-payout");

            // Sail Again, seen from here.
            yield return WaitSignal(t, "sailed-again", 60f);
            NetProp h = Harpoon();
            yield return AutoTest.Until(() => crew.All.Count == 0 && NoGadgets(gadgets, host, me) && HarpoonAtSpawn(h), 3f);
            t.Report("sailAgainClearsSalvage", HasSignal(t, "sailed-again") && crew.All.Count == 0 && NoGadgets(gadgets, host, me) && HarpoonAtSpawn(h));

            // Voyage two sinks.
            yield return AutoTest.Until(() => sim.Clock.Phase == VoyagePhase.Dock && Tavern.Instance != null && Tavern.Instance.Ashore, 10f);
            int purseBefore2 = run.Purse;
            yield return PaySignAtBoard();
            yield return AutoTest.Until(() => sim.Clock.Phase == VoyagePhase.Sailing, 30f);
            yield return AutoTest.Until(() => Tavern.Instance != null && !Tavern.Instance.Ashore, 5f);
            player.TeleportToDeck(PayJoinerSpot);
            yield return AutoTest.Until(() => sim.Clock.Phase == VoyagePhase.Sunk, 90f);
            yield return AutoTest.Until(() => payout.Visible && run.Payout.HasValue && run.Payout.Value.Sunk, RunFlow.SunkPayoutDelaySeconds + 5f);
            var po2 = run.Payout;
            string[] lines2 = payout.Lines;
            bool noCratesLine = lines2 != null && po2.HasValue && Array.IndexOf(lines2, Copy.CratesLine(po2.Value.Crates, po2.Value.CrateBonus)) < 0
                && Array.IndexOf(lines2, Copy.CratesLine(po2.Value.Crates, 40)) < 0;
            yield return AutoTest.Until(() => run.Purse == purseBefore2 && po2.HasValue && po2.Value.Purse == purseBefore2, 2f);
            t.Report("sunkPaysNothingWithCrates", po2.HasValue && po2.Value.Sunk && po2.Value.Crates > 0 && po2.Value.Pay == 0
                && run.Purse == purseBefore2 && po2.Value.Purse == purseBefore2 && noCratesLine);
            yield return WaitSignal(t, "sunk-checked", 20f);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            Signal(t, "joiner-done");
        }
    }
}
