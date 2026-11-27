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
    // scale 1. For 26 s nothing is asked and no crate appears (an automated run gets crates only when a scenario asks). Then it
    // puts a near crate (starboard, 1 m out) and a far one (port, 8 m out) 30 m ahead of the bow and watches them drift past at
    // the cruise speed and go 40 m astern; the joiner sees the same ids and tracks them within 0.75 m of the host by wall clock.
    // One more crate is put in the sea and the voyage reset: both windows lose it. Then seed 7, Auto on, clock scale 7.5, cast
    // off: the plan is SalvagePlan.Draw(7, 40), and its first crate appears 30 m ahead at its time in real seconds. The joiner
    // leaves with that crate afloat and keeps none of it.
    // salvage-hands (pair): a hand at the rail takes a floater (Carry.TryGrab, FloaterSync.RequestHandGrab). Sea calm, not
    // under way, bilge kept dry, the two buckets moved off the starboard rail. Crates go in the sea amidships to starboard
    // (HostSpawnAt(true, out, -Dinghy.HalfLength)). The host, against the starboard rail looking at each: is offered
    // Copy.TakeFromSea and takes a crate 1.5 m out; is refused one 2.5 m out; finds its farthest reach in 0.1 m steps; takes a
    // tape roll put in the sea 1 m out; is refused a Nibbler there; with a bung in hand is refused by TryGrab, and by a
    // FloaterGrabMsg sent straight to itself (HostGive says no; the crate must be afloat again in the same frame). The joiner
    // takes a crate at the rail; sends FloaterGrabMsg straight to the host for a crate 10 m out, and as a swimmer for one 1 m
    // away (each refused, the crate afloat throughout); then both ask for one crate at one wall-clock moment, five times.
    sealed partial class FixScenarios
    {
        const int SalvageSeed = 7;
        const float SalvageQuietSeconds = 26f, SalvageDriftSampleSeconds = 4f;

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

        // Host: the buckets stand against the starboard rail amidships; move them to the middle of the floor.
        void ClearStarboardRail()
        {
            int k = 0;
            foreach (var p in loose)
            {
                if (p == null || p.Bucket == null || p.Holder != -1 || p.Mode != PropMode.Free) continue;
                Vector3 at = BucketAside[k++ % BucketAside.Length];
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

            // 1.5 m out: offered, then taken.
            NetProp near = HandCrate(crew, 1.5f);
            yield return HandsLookFrom(RailSpot, near);
            t.Report("promptSaysTake", near != null && carry.Held == null && carry.Prompt == Copy.TakeFromSea);
            carry.TryGrab();
            yield return AutoTest.Until(() => near != null && near.Holder == me && carry.Held == near, 2f);
            t.Report("handTakesNearCrate", near != null && near.Holder == me && near.Mode == PropMode.Free && carry.Held == near);
            crew.HostRemoveAll();

            // 2.5 m out: not offered, not taken.
            NetProp beyond = HandCrate(crew, 2.5f);
            yield return HandsLookFrom(RailSpot, beyond);
            bool notAimed = carry.AimedHandFloater() == null;
            carry.TryGrab();
            bool beyondFree = false, beyondAfloat = false;
            yield return HandsWatch(beyond, HandsRefuseWatchSeconds, (a, b) => { beyondFree = a; beyondAfloat = b; });
            t.Report("handRefusedAt2p5M", beyond != null && notAimed && beyondFree);
            floats &= beyondAfloat;
            crew.HostRemoveAll();

            // The farthest crate out that a hand takes, in 0.1 m steps from 1.5 m.
            float farthest = float.NaN;
            for (int i = 0; i <= 15; i++)
            {
                float outM = 1.5f + 0.1f * i;
                NetProp c = HandCrate(crew, outM);
                yield return HandsLookFrom(RailSpot, c);
                carry.TryGrab();
                yield return null;
                if (c != null && c.Holder == me) farthest = outM;
                crew.HostRemoveAll();
            }
            t.Report("handReachOutM", farthest, 1.5f, 2.4f);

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
            NetProp full = HandCrate(crew, 1.5f);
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
            NetProp jc = HandCrate(crew, 1.5f);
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

            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            Signal(t, "host-done");
            yield return WaitForPlayerToLeave(joiner, 20f);
        }
    }
}
