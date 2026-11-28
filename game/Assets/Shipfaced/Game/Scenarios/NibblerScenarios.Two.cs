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
    // nibbler-two (pair): two Nibblers at once, seed 7, the short rest, 40 s under way. They never claim the same site while
    // another is free, never hide at the same spot, punch at least 4 times between them, and the second cannot be jammed into
    // the hole the first plugs. The first four targets are fixed by the seed (sameSeedSameFirstTargets). The joiner tracks
    // both within 0.75 m of the host.
    sealed partial class FixScenarios
    {
        const int TwoSeed = 7;
        // The first four sites picked with seed 7 and the short rest (recorded from runs of this scenario). Four, not two:
        // an unseeded run matches two picks by chance about one time in twelve. Each goes back to the spot it cracked
        // (finish a cracked spot first, first-play tuning pass); before that rule they were 1, 3, 0, 3.
        static readonly int[] TwoSeedFirstTargets = { 1, 3, 1, 3 };
        const float TwoWatchSeconds = 40f;

        static string TwoSamplesFile(int id) => "nibbler-two-host-samples-" + id.ToString(CultureInfo.InvariantCulture) + ".txt";

        IEnumerator NibblerTwo(AutoTest t)
        {
            if (t.IsHost) { yield return NibblerTwoHost(t); yield break; }

            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) { yield return LeaveSession(); yield break; }
            yield return WaitSignal(t, "two-ready", 40f);
            int[] ids = HasSignal(t, "two-ready")
                ? Array.ConvertAll(File.ReadAllText(SignalPath(t, "two-ready")).Split(' '), v => int.Parse(v, CultureInfo.InvariantCulture))
                : new int[0];
            var crew = NibblerCrew.Instance;
            yield return AutoTest.Until(() => ids.Length == 2 && crew.ById(ids[0]) != null && crew.ById(ids[1]) != null, 5f);
            bool haveBoth = ids.Length == 2 && crew.ById(ids[0]) != null && crew.ById(ids[1]) != null;
            player.TeleportToDeck(JoinerWatchSpot);
            var mine = new Dictionary<int, List<NibblerSample>>();
            foreach (int id in ids) mine[id] = new List<NibblerSample>();
            for (float end = Time.realtimeSinceStartup + 90f; Time.realtimeSinceStartup < end && !HasSignal(t, "host-done");)
            {
                foreach (int id in ids)
                {
                    var s = crew.ById(id);
                    if (s != null && s.Phase == NibblerPhase.Walking && s.Prop.Mode == PropMode.Free && s.Prop.Holder == -1)
                        mine[id].Add(new NibblerSample { Wall = DateTime.UtcNow.Ticks, Pos = s.transform.position });
                }
                yield return null;
            }
            float worst = 0f;
            int fewest = int.MaxValue;
            for (int k = 0; k < ids.Length; k++)
            {
                string path = Path.Combine(t.OutputDir, TwoSamplesFile(ids[k]));
                List<NibblerSample> host = File.Exists(path) ? ReadNibblerSamples(path) : new List<NibblerSample>();
                float gap = 0f;
                int matched = 0;
                foreach (var j in mine[ids[k]])
                {
                    if (!InterpolateNibbler(host, j.Wall, out Vector3 h)) continue;
                    matched++;
                    gap = Mathf.Max(gap, Vector3.Distance(h, j.Pos));
                }
                t.Report("nibbler" + k + "SamplesMatched", matched);
                t.Report("nibbler" + k + "PositionGapM", matched > 0 ? gap : float.NaN);
                worst = Mathf.Max(worst, matched > 0 ? gap : float.PositiveInfinity);
                fewest = Mathf.Min(fewest, matched);
            }
            t.Report("bothNibblersTracked", haveBoth && fewest >= 20);
            // 0.75 m: a walker at 1.6 m/s with 30 Hz state and client smoothing can trail about half a metre; an unsynced one
            // reads metres (controller ruling, Task 11).
            t.Report("nibblerPositionGapM", haveBoth && fewest > 0 ? worst : float.NaN, 0f, 0.75f);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            yield return LeaveSession();
        }

        IEnumerator NibblerTwoHost(AutoTest t)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;
            var sim = Sim;
            var crew = NibblerCrew.Instance;
            // Unpinned (no -seed, no scenario seed yet): every spawn draws its own seed, so voyages do not replay one another.
            // The spawn made when hosting started is the first; two more follow at once.
            yield return AutoTest.Until(() => crew.SeedInUse.HasValue, 5f);
            int? u0 = crew.SeedInUse;
            crew.HostSpawn(1);
            int? u1 = crew.SeedInUse;
            crew.HostSpawn(1);
            int? u2 = crew.SeedInUse;
            t.Report("unpinnedSeedFreshEachSpawn", crew.Seed == null && u0.HasValue && u1.HasValue && u2.HasValue && u0 != u1 && u1 != u2 && u0 != u2);
            NibblerCrew.FastRest = true;
            crew.Seed = TwoSeed;
            sim.HostSetSeaIntensity(0f);
            sim.HostReset();
            bool pinnedOnReset = crew.SeedInUse == TwoSeed;
            crew.HostSpawn(2);
            t.Report("pinnedSeedUsedEverySpawn", pinnedOnReset && crew.SeedInUse == TwoSeed);
            t.StartCoroutine(KeepDry());
            player.TeleportToDeck(Dinghy.Spawn);
            yield return new WaitForSeconds(0.5f);
            bool two = crew.All.Count == 2;
            t.Report("twoSpawned", two && crew.All[0].Phase == NibblerPhase.Hiding && crew.All[1].Phase == NibblerPhase.Hiding);
            if (!two) { Signal(t, "host-done"); yield break; }
            Nibbler a = crew.All[0], b = crew.All[1];
            Signal(t, "two-ready", a.Prop.Id.ToString(CultureInfo.InvariantCulture) + " " + b.Prop.Id.ToString(CultureInfo.InvariantCulture));
            var walkA = new List<NibblerSample>();
            var walkB = new List<NibblerSample>();
            t.StartCoroutine(RecordWalking(a, walkA));
            t.StartCoroutine(RecordWalking(b, walkB));
            // The first picks, in the order the brains make them (the crew steps them in spawn order).
            var first = new List<int>();
            Action<Nibbler> onPhase = s => { if (s.Phase == NibblerPhase.Walking && first.Count < TwoSeedFirstTargets.Length) first.Add(s.TargetSite); };
            a.PhaseChanged += onPhase;
            b.PhaseChanged += onPhase;

            sim.HostCastOff();
            int bothClaiming = 0, sameClaim = 0, bothHiding = 0, sameHide = 0, twoInOne = 0;
            for (float end = Time.realtimeSinceStartup + TwoWatchSeconds; Time.realtimeSinceStartup < end;)
            {
                int ca = a.ClaimedSite, cb = b.ClaimedSite;
                if (ca >= 0 && cb >= 0)
                {
                    bothClaiming++;
                    int unclaimed = 0;
                    for (int i = 0; i < sim.Hull.Sites.Count; i++) if (i != ca && i != cb) unclaimed++;
                    if (ca == cb && unclaimed > 0) sameClaim++;
                }
                if (a.HideClaim != null && b.HideClaim != null)
                {
                    bothHiding++;
                    if (Horizontal(a.HideClaim.Value - b.HideClaim.Value) < Nibbler.Radius * 2f + 0.1f) sameHide++;
                }
                if (a.Prop.Mode == PropMode.Jammed && b.Prop.Mode == PropMode.Jammed && Horizontal(a.transform.position - b.transform.position) < 0.3f) twoInOne++;
                yield return null;
            }
            a.PhaseChanged -= onPhase;
            b.PhaseChanged -= onPhase;
            t.Report("framesBothClaiming", bothClaiming);
            t.Report("framesBothHiding", bothHiding);
            t.Report("targetsDifferedWhileBothWalking", bothClaiming > 0 && sameClaim == 0);
            t.Report("hidAtDifferentSpots", bothHiding > 0 && sameHide == 0);
            t.Report("punchesLanded", a.Punches + b.Punches, 4f, float.PositiveInfinity);
            bool same = first.Count == TwoSeedFirstTargets.Length;
            for (int i = 0; i < TwoSeedFirstTargets.Length; i++)
            {
                t.Report("firstTarget" + i, i < first.Count ? first[i] : -1);
                same &= i < first.Count && first[i] == TwoSeedFirstTargets[i];
            }
            t.Report("sameSeedSameFirstTargets", same);

            // The second Nibbler cannot go into the hole the first plugs: by Use, and by the request sent straight to the host.
            int x = -1;
            for (int i = 0; i < sim.Hull.Sites.Count && x < 0; i++) if (SiteOf(i).Leaking) x = i;
            if (x < 0) { x = 0; while (!SiteOf(x).Leaking) sim.HostHit(x); }
            bool grabbed = false;
            yield return Grab(a.Prop, g => grabbed = g);
            yield return StandAt(x, WorkSpot[x]);
            yield return null;
            carry.PressUse();
            yield return AutoTest.Until(() => carry.Fixes.JammedPropAt(x) == a.Prop.Id, 2f);
            bool aJammed = grabbed && carry.Fixes.JammedPropAt(x) == a.Prop.Id;
            yield return Grab(b.Prop, g => grabbed = g);
            bool bHeld = grabbed;
            yield return StandAt(x, WorkSpot[x]);
            yield return null;
            carry.PressUse();
            carry.Fixes.RequestUse(x);
            yield return new WaitForSeconds(1f);
            bool bOut = b.Prop.Mode != PropMode.Jammed;
            for (int i = 0; i < sim.Hull.Sites.Count; i++) bOut &= carry.Fixes.JammedPropAt(i) != b.Prop.Id;
            t.Report("neverTwoInOneHole", twoInOne == 0 && aJammed && bHeld && bOut && carry.Fixes.JammedPropAt(x) == a.Prop.Id);
            carry.Drop();

            WriteNibblerSamples(Path.Combine(t.OutputDir, TwoSamplesFile(a.Prop.Id)), walkA);
            WriteNibblerSamples(Path.Combine(t.OutputDir, TwoSamplesFile(b.Prop.Id)), walkB);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            NibblerCrew.FastRest = false;
            Signal(t, "host-done");
            yield return WaitForPlayerToLeave(joiner, 10f);
        }
    }
}
