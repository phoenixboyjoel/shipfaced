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
    }
}
