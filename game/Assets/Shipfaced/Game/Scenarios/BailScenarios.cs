using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // Task 9 scenarios, run in the dinghy scene, both paired. A partial of FixScenarios because they share its helpers
    // (grabbing, standing, hand-over files, leaving). Unlike the fix scenarios the host does NOT keep the bilge dry: it
    // floods the hull to a level, then planks every hole through its own methods, so the level holds still while the joiner
    // works.
    //   bail:            the joiner scoops from the bilge and tips the bucket over the side three times (level 0.30: each
    //                    scoop is 8 * (0.5 + level) litres), then scoops and tips it back inside once, then holds the empty
    //                    bucket high over the hull and presses Use. After every step the joiner tells the host what it sees
    //                    (litres in the bucket, the flood level) and waits for the host to answer, so both windows can be
    //                    compared at the same moment. One screenshot of the joiner holding the full bucket.
    //   bail-bad-input:  the joiner sends bail requests straight through NetSession.ToHost that must all be refused (a
    //                    scoop for the bucket the host holds, a scoop for a crate it holds, scoops and dumps for prop ids
    //                    that do not exist, a dump for a bucket it does not hold), then one honest scoop (the control).
    // The window that does not act in a phase watches the hull and the buckets while the other sends.
    sealed partial class FixScenarios
    {
        public static void RegisterBail(Func<FixScenarios> get)
        {
            AutoTest.Register("bail", Scene, t => get().Bail(t));
            AutoTest.Register("bail-bad-input", Scene, t => get().BailBadInput(t));
            AutoTest.Register("bail-reset", Scene, t => get().BailReset(t));   // in BailScenarios.Reset.cs
        }

        // Where the joiner stands, and how it aims. Pitch is degrees down: the hold point is 1.9 m along the view from an
        // eye 1.6 m above the feet, so 60 down puts the bucket on the floor 1 m in front, and -10 puts it 2 m up and 1.9 m
        // out, clear of the gunwale.
        internal static readonly Vector3 BailJoinerSpot = new(-0.6f, 0.1f, 0.4f), BailHostSpot = new(0.2f, 0.1f, -0.6f);
        internal const float DipPitch = 60f, TipPitch = -10f, HighPitch = -20f, ShowPitch = 35f;
        internal const float JoinerDipYaw = 90f, TipYaw = -90f, HostDipYaw = -90f, ControlDipYaw = 45f;
        const float BailSettleSeconds = 0.8f;   // the host follows a held prop at the speed of the link: wait this long

        internal NetProp BucketProp(int index)
        {
            int k = 0;
            foreach (var p in loose) if (p != null && p.Bucket != null && k++ == index) return p;
            return null;
        }

        static string F(float v) => v.ToString("R", CultureInfo.InvariantCulture);

        internal void BailAim(Vector3 stand, float yaw, float pitch)
        {
            if (Vector3.Distance(player.transform.position, stand) > 0.05f) player.TeleportToDeck(stand);
            player.Yaw = yaw;
            player.Pitch = pitch;
        }

        // Waits until this window's own copy of the prop satisfies where, then a moment more for the host to catch up.
        internal IEnumerator BailWaitAt(NetProp p, Func<Vector3, bool> where)
        {
            yield return AutoTest.Until(() => p != null && where(p.Body.position), 3f);
            yield return new WaitForSeconds(BailSettleSeconds);
        }

        internal bool InBilge(NetProp p) => BailSync.InBilge(Sim.Pose, Sim.Hull.Flood01, p.Body.position);

        // Host: waits for the joiner, resets the hull and the sea, floods to the level through four large holes, then planks
        // them all with the host's own methods and trims the level to exactly where it should be.
        IEnumerator BailHostSetup(AutoTest t, float level, Action<int> joined)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            joined(joiner);
            if (joiner <= 0) yield break;
            var sim = Sim;
            sim.HostSetSeaIntensity(0f);
            sim.HostReset();
            yield return BailFlood(t, level);
            player.TeleportToDeck(Dinghy.Spawn);
        }

        // Host: floods the (fresh) hull to the level through four large holes, then planks them all with the host's own
        // methods and trims the level to exactly where it should be.
        IEnumerator BailFlood(AutoTest t, float level)
        {
            var sim = Sim;
            for (int i = 0; i < Dinghy.HoleSites.Length; i++) for (int h = 0; h < 3; h++) sim.HostHit(i);
            yield return AutoTest.Until(() => sim.Hull.Flood01 >= level, 40f);
            for (int i = 0; i < Dinghy.HoleSites.Length; i++) sim.HostApplyFix(i, FixKind.Plank);
            float excess = (sim.Hull.Flood01 - level) * HullModel.CapacityLitres;
            if (excess > 0f) sim.HostBail(excess);
            bool sealedUp = true;
            foreach (var s in sim.Hull.Sites) sealedUp &= !s.Leaking;
            float held = sim.Hull.Flood01;
            yield return new WaitForSeconds(0.5f);
            t.Report("hullSealedAndSteady", sealedUp && Mathf.Abs(sim.Hull.Flood01 - level) < 0.001f && sim.Hull.Flood01 == held);
        }

        // Joiner: waits until its own hull copy shows the level with every hole planked.
        IEnumerator BailJoinerSeesLevel(AutoTest t, float level)
        {
            Func<bool> ok = () =>
            {
                if (Mathf.Abs(Sim.Hull.Flood01 - level) > 0.005f) return false;
                foreach (var s in Sim.Hull.Sites) if (s.Fix != FixKind.Plank) return false;
                return true;
            };
            yield return AutoTest.Until(ok, 15f);
            t.Report("levelSettledOnJoiner", ok());
        }

        // ---- bail ------------------------------------------------------------------------------

        struct StepSeen
        {
            public bool Got;
            public float JoinerLitres, JoinerFlood;     // what the joiner reported
            public float HostLitres, HostFlood;         // what the host had when it read the report
            public bool HostDisc;                       // the host's own fill disc was showing
            public Vector3 HostBucketAt;
        }

        static readonly string[] BailSteps = { "scoop1", "dump1", "scoop2", "dump2", "scoop3", "dump3", "scoopIn", "dumpIn", "high" };

        // Joiner: reports its litres and flood level for this step, then waits until the host has read them.
        IEnumerator BailStep(AutoTest t, string name, NetProp bucket)
        {
            Signal(t, name, F(bucket.Bucket.Litres) + " " + F(Sim.Hull.Flood01));
            yield return WaitSignal(t, "ack-" + name, 20f);
        }

        IEnumerator Bail(AutoTest t)
        {
            if (t.IsHost) { yield return BailHost(t); yield break; }

            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) { yield return LeaveSession(); yield break; }
            var sim = Sim;
            yield return WaitSignal(t, "host-ready", 60f);
            yield return BailJoinerSeesLevel(t, 0.30f);

            NetProp bucket = BucketProp(0);
            var view = bucket.GetComponent<BucketView>();
            bool grabbed = false;
            yield return Grab(bucket, g => grabbed = g);
            t.Report("grabbedBucket", grabbed);
            if (!grabbed) { yield return LeaveSession(); yield break; }

            bool promptScoop = false, promptTip = false, promptDip = false, showsFull = false;
            float before = sim.Hull.Flood01;
            for (int i = 1; i <= 3; i++)
            {
                // Dip: the bucket on the floor in the bilge, and scoop.
                BailAim(BailJoinerSpot, JoinerDipYaw, DipPitch);
                yield return BailWaitAt(bucket, p => Dinghy.InFootprint(p) && InBilge(bucket));
                if (i == 1) promptScoop = carry.Prompt == "E: scoop";
                float f0 = sim.Hull.Flood01;
                carry.PressUse();
                yield return AutoTest.Until(() => bucket.Bucket.Litres > 0f && sim.Hull.Flood01 < f0 - 0.001f, 3f);
                yield return null;
                yield return null;
                if (i == 1)
                {
                    float expected = Bucket.Capacity * Mathf.Clamp01(0.5f + before);
                    showsFull = view.DiscVisible && Mathf.Abs(bucket.Bucket.Litres - expected) < 0.05f;
                }
                yield return BailStep(t, "scoop" + i, bucket);

                if (i == 1)
                {
                    // The full bucket held up in front of the player, for the screenshot.
                    BailAim(BailJoinerSpot, JoinerDipYaw, ShowPitch);
                    yield return new WaitForSeconds(1.2f);
                    yield return t.Shot("holding-full");
                }

                // Over the side: held out past the port gunwale, and tip it.
                BailAim(BailJoinerSpot, TipYaw, TipPitch);
                yield return BailWaitAt(bucket, p => !Dinghy.InFootprint(p));
                if (i == 1) promptTip = carry.Prompt == "E: tip it out";
                carry.PressUse();
                yield return AutoTest.Until(() => bucket.Bucket.Litres == 0f, 3f);
                yield return BailStep(t, "dump" + i, bucket);
                before = sim.Hull.Flood01;
            }
            t.Report("floodAfterThreeDumps", sim.Hull.Flood01, 0.24f, 0.26f);

            // Scoop and tip it back inside: the level must come back to where it was.
            float level = sim.Hull.Flood01;
            BailAim(BailJoinerSpot, JoinerDipYaw, DipPitch);
            yield return BailWaitAt(bucket, p => Dinghy.InFootprint(p) && InBilge(bucket));
            carry.PressUse();
            yield return AutoTest.Until(() => bucket.Bucket.Litres > 0f && sim.Hull.Flood01 < level - 0.001f, 3f);
            yield return null;
            float scooped = sim.Hull.Flood01;
            yield return BailStep(t, "scoopIn", bucket);
            carry.PressUse();   // still in the bilge, inside the hull: it goes back
            yield return AutoTest.Until(() => bucket.Bucket.Litres == 0f && sim.Hull.Flood01 > scooped + 0.001f, 3f);
            yield return new WaitForSeconds(0.2f);
            t.Report("dumpInsideChangedNothing", scooped < level - 0.01f && Mathf.Abs(sim.Hull.Flood01 - level) < 0.0001f);
            yield return BailStep(t, "dumpIn", bucket);

            // The empty bucket high over the hull: Use does nothing, and the prompt says to dip it.
            float levelHigh = sim.Hull.Flood01;
            BailAim(BailJoinerSpot, JoinerDipYaw, HighPitch);
            yield return BailWaitAt(bucket, p => p.y > 1.5f);
            promptDip = carry.Prompt.ToLowerInvariant().Contains("dip it in the water");
            carry.PressUse();
            yield return new WaitForSeconds(1.2f);
            t.Report("scoopRefusedAboveWater", bucket.Bucket.Litres == 0f && sim.Hull.Flood01 == levelHigh && bucket.Body.position.y > 1.5f);
            yield return BailStep(t, "high", bucket);

            t.Report("bucketShowsFull", showsFull);
            t.Report("promptsSayWhatUseDoes", promptScoop && promptTip && promptDip);
            yield return WaitSignal(t, "host-done", 20f);
            yield return LeaveSession();
        }

        IEnumerator BailHost(AutoTest t)
        {
            int joiner = -1;
            yield return BailHostSetup(t, 0.30f, j => joiner = j);
            if (joiner <= 0) yield break;
            var sim = Sim;
            NetProp bucket = BucketProp(0);
            var view = bucket.GetComponent<BucketView>();
            float level0 = sim.Hull.Flood01;
            Signal(t, "host-ready");

            var seen = new Dictionary<string, StepSeen>();
            foreach (string name in BailSteps)
            {
                yield return WaitSignal(t, name, 40f);
                var s = new StepSeen { HostLitres = bucket.Bucket.Litres, HostFlood = sim.Hull.Flood01, HostDisc = view.DiscVisible, HostBucketAt = bucket.Body.position };
                if (HasSignal(t, name))
                {
                    string[] parts = System.IO.File.ReadAllText(SignalPath(t, name)).Split(' ');
                    s.Got = parts.Length == 2
                        && float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out s.JoinerLitres)
                        && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out s.JoinerFlood);
                }
                seen[name] = s;
                Signal(t, "ack-" + name);
            }

            bool allGot = true, amountsOk = true, overTheSide = true, dumpsLoseWater = true;
            float gap = 0f, before = level0;
            foreach (string name in BailSteps)
            {
                var s = seen[name];
                allGot &= s.Got;
                gap = Mathf.Max(gap, Mathf.Abs(s.HostLitres - s.JoinerLitres));
            }
            for (int i = 1; i <= 3; i++)
            {
                StepSeen sc = seen["scoop" + i], d = seen["dump" + i];
                float expected = Bucket.Capacity * Mathf.Clamp01(0.5f + before);
                amountsOk &= Mathf.Abs(sc.HostLitres - expected) < 0.05f && Mathf.Abs((before - sc.HostFlood) * HullModel.CapacityLitres - expected) < 0.05f;
                overTheSide &= !Dinghy.InFootprint(d.HostBucketAt);
                dumpsLoseWater &= d.HostLitres == 0f && Mathf.Abs(d.HostFlood - sc.HostFlood) < 1e-5f;
                before = d.HostFlood;
            }
            StepSeen d3 = seen["dump3"], sIn = seen["scoopIn"], dIn = seen["dumpIn"], high = seen["high"];
            t.Report("scoopsGotThrough", allGot);
            t.Report("scoopAmountFollowsFlood", amountsOk);
            t.Report("dumpOverTheSideLosesWater", overTheSide && dumpsLoseWater);
            t.Report("floodAfterThreeDumps", d3.HostFlood, 0.24f, 0.26f);
            t.Report("dumpInsideChangedNothing", sIn.HostLitres > 0f && sIn.HostFlood < d3.HostFlood - 0.01f && dIn.HostLitres == 0f
                && Mathf.Abs(dIn.HostFlood - d3.HostFlood) < 0.0001f && Dinghy.InFootprint(dIn.HostBucketAt) && dIn.HostBucketAt.y < Dinghy.Gunwale);
            t.Report("bucketShowsFull", seen["scoop1"].HostDisc && seen["scoop1"].HostLitres > 0f && !seen["dump1"].HostDisc);
            t.Report("scoopRefusedAboveWater", high.HostLitres == 0f && high.HostFlood == dIn.HostFlood && high.HostBucketAt.y > 1.5f);
            t.Report("bucketFillSyncedGapL", gap, 0f, 0.01f);
            Signal(t, "host-done");
            yield return WaitForPlayerToLeave(joiner, 10f);
        }

        // ---- bail-bad-input --------------------------------------------------------------------

        // What one phase watches. Baseline() is taken BEFORE the host tells the joiner it may send (or, for the phases the
        // joiner starts by itself, before the joiner can have anything to send), so a forged request accepted at once still
        // moves something away from the baseline.
        sealed class Watch
        {
            public float Flood0;
            public readonly List<NetProp> Buckets = new List<NetProp>();
            public readonly List<float> Litres0 = new List<float>();
            public int Frames;
            public bool Errors, FloodMoved, LitresMoved;
            public bool Seen => Frames > 30;
            public bool Clean => Seen && !Errors && !FloodMoved && !LitresMoved;
        }

        Watch Baseline()
        {
            var w = new Watch { Flood0 = Sim.Hull.Flood01 };
            foreach (var p in loose) if (p != null && p.Bucket != null) { w.Buckets.Add(p); w.Litres0.Add(p.Bucket.Litres); }
            return w;
        }

        // Compares the flood level and every bucket's litres with the baseline, and watches the log, from the joiner's go
        // signal to its end signal and half a second beyond (a request still in flight when the joiner says it is done).
        IEnumerator WatchPhase(AutoTest t, string phase, Watch w)
        {
            yield return WaitSignal(t, "go-" + phase, 60f);
            // An error or exception the host logs while the phase runs counts against it (a request that reached a null
            // would throw inside the message handler).
            Application.LogCallback onLog = (message, stack, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) w.Errors = true;
            };
            Application.logMessageReceived += onLog;
            float over = -1f;
            for (float end = Time.realtimeSinceStartup + 20f; Time.realtimeSinceStartup < end;)
            {
                if (HasSignal(t, "end-" + phase))
                {
                    if (over < 0f) over = Time.realtimeSinceStartup + 0.5f;
                    if (Time.realtimeSinceStartup >= over) break;
                }
                w.Frames++;
                if (Sim.Hull.Flood01 != w.Flood0) w.FloodMoved = true;
                for (int i = 0; i < w.Buckets.Count; i++) if (w.Buckets[i].Bucket.Litres != w.Litres0[i]) w.LitresMoved = true;
                yield return null;
            }
            Application.logMessageReceived -= onLog;
        }

        IEnumerator SendScoops(int prop, float seconds)
        {
            for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end;)
            {
                session.ToHost(new ScoopRequestMsg { Prop = prop }, true);
                yield return new WaitForSeconds(0.1f);
            }
        }

        IEnumerator SendDumps(int prop, float seconds)
        {
            for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end;)
            {
                session.ToHost(new DumpRequestMsg { Prop = prop }, true);
                yield return new WaitForSeconds(0.1f);
            }
        }

        IEnumerator BailBadInput(AutoTest t)
        {
            if (t.IsHost) { yield return BailBadInputHost(t); yield break; }

            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) { yield return LeaveSession(); yield break; }
            yield return WaitSignal(t, "host-ready-A", 80f);
            yield return BailJoinerSeesLevel(t, 0.40f);
            NetProp hostBucket = BucketProp(0), mine = BucketProp(1);
            NetProp crate = Crate(0);

            // A: a scoop for the bucket the host holds, dipped in the bilge. Accepted, it would fill and lower the level.
            Signal(t, "go-A");
            yield return SendScoops(hostBucket.Id, 1.2f);
            Signal(t, "end-A");

            // D: a dump for the full bucket the host holds, over the water inside the hull. Accepted, it would raise the level.
            yield return WaitSignal(t, "host-ready-D", 20f);
            Signal(t, "go-D");
            yield return SendDumps(hostBucket.Id, 1.2f);
            Signal(t, "end-D");

            // B: a scoop for a crate this player holds, down in the bilge.
            bool grabbed = false;
            yield return Grab(crate, g => grabbed = g);
            t.Report("grabbedCrate", grabbed);
            BailAim(BailJoinerSpot, JoinerDipYaw, DipPitch);
            yield return BailWaitAt(crate, p => Dinghy.InFootprint(p) && InBilge(crate));
            t.Report("crateHeldInBilge", grabbed && crate.Holder == session.LocalId && InBilge(crate));
            Signal(t, "go-B");
            yield return SendScoops(crate.Id, 1.2f);
            Signal(t, "end-B");

            // C: prop ids that are not props, for both requests.
            Signal(t, "go-C");
            int none = props.All.Count;
            int[] bad = { -1, none, none + 1, 100000, int.MinValue, int.MaxValue };
            for (float end = Time.realtimeSinceStartup + 1.2f; Time.realtimeSinceStartup < end;)
            {
                foreach (int id in bad)
                {
                    session.ToHost(new ScoopRequestMsg { Prop = id }, true);
                    session.ToHost(new DumpRequestMsg { Prop = id }, true);
                }
                yield return new WaitForSeconds(0.1f);
            }
            Signal(t, "end-C");

            // Control: this player's own empty bucket, dipped in the bilge, scooped for real.
            carry.Drop();
            yield return AutoTest.Until(() => crate.Holder == -1, 2f);
            yield return new WaitForSeconds(0.4f);
            yield return Grab(mine, g => grabbed = g);
            t.Report("grabbedOwnBucket", grabbed && mine.Holder == session.LocalId);
            BailAim(BailJoinerSpot, ControlDipYaw, DipPitch);   // not where the crate was just dropped
            yield return BailWaitAt(mine, p => Dinghy.InFootprint(p) && InBilge(mine));
            Signal(t, "go-control");
            carry.PressUse();
            yield return AutoTest.Until(() => mine.Bucket.Litres > 0f, 3f);
            t.Report("controlScoopSeenByJoiner", mine.Bucket.Litres > 0f);
            yield return new WaitForSeconds(0.3f);
            Signal(t, "end-control");
            yield return WaitSignal(t, "host-done", 20f);
            yield return LeaveSession();
        }

        IEnumerator BailBadInputHost(AutoTest t)
        {
            int joiner = -1;
            yield return BailHostSetup(t, 0.40f, j => joiner = j);
            if (joiner <= 0) yield break;
            var sim = Sim;
            int me = session.LocalId;
            NetProp bucket0 = BucketProp(0), bucket1 = BucketProp(1);

            // The host holds bucket 0 down in the bilge, empty.
            bool grabbed = false;
            yield return Grab(bucket0, g => grabbed = g);
            BailAim(BailHostSpot, HostDipYaw, DipPitch);
            yield return BailWaitAt(bucket0, p => Dinghy.InFootprint(p) && InBilge(bucket0));
            t.Report("hostBucketDipped", grabbed && bucket0.Holder == me && InBilge(bucket0) && bucket0.Bucket.Litres == 0f);
            var a = Baseline();
            Signal(t, "host-ready-A");
            yield return WatchPhase(t, "A", a);

            // The host scoops it full itself (the host's own request goes the same way), and holds it over the water.
            // Whatever phase A did to it, D starts from a known state: empty first (tipped back in), then scooped full.
            if (bucket0.Bucket.Litres > 0f)
            {
                carry.PressUse();
                yield return AutoTest.Until(() => bucket0.Bucket.Litres == 0f, 3f);
                yield return new WaitForSeconds(0.3f);
            }
            float f0 = sim.Hull.Flood01;
            carry.PressUse();
            yield return AutoTest.Until(() => bucket0.Bucket.Litres > 0f && sim.Hull.Flood01 < f0 - 0.001f, 3f);
            yield return new WaitForSeconds(0.5f);
            t.Report("hostScoopWorks", bucket0.Bucket.Litres > 0f && sim.Hull.Flood01 < f0 - 0.001f);
            var d = Baseline();
            float litresD = bucket0.Bucket.Litres;
            Signal(t, "host-ready-D");
            yield return WatchPhase(t, "D", d);
            t.Report("hostBucketStillHoldsItsLitres", litresD > 0f && bucket0.Bucket.Litres == litresD && bucket0.Holder == me);

            // The joiner has nothing to send for B until it holds a crate, seconds from now; C follows B at once, and nothing
            // may have moved by then, so both baselines are taken here.
            var b = Baseline();
            var c = Baseline();
            yield return WatchPhase(t, "B", b);
            yield return WatchPhase(t, "C", c);

            // The control: the joiner's own request for its own bucket is accepted.
            float f1 = sim.Hull.Flood01;
            yield return WaitSignal(t, "go-control", 40f);
            yield return WaitSignal(t, "end-control", 20f);
            t.Report("controlScoopAccepted", bucket1.Bucket.Litres > 0f && sim.Hull.Flood01 < f1 - 0.001f && bucket1.Holder == joiner);

            t.Report("otherPlayersBucketRefused", a.Clean);
            t.Report("nonBucketRefused", b.Clean);
            t.Report("badPropIdIgnored", c.Clean);
            t.Report("foreignDumpRefused", d.Clean);
            t.Report("floodUnchanged", a.Seen && b.Seen && c.Seen && d.Seen && !a.FloodMoved && !b.FloodMoved && !c.FloodMoved && !d.FloodMoved);
            Signal(t, "host-done");
            yield return WaitForPlayerToLeave(joiner, 10f);
        }
    }
}
