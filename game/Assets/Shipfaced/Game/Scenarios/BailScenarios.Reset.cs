using System.Collections;
using System.Globalization;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // bail-reset (pair): a bucket's water does not outlive the hull's.
    //   1. The joiner scoops a bucket full; the host resets the hull. Both windows must then show the bucket empty
    //      (bucketEmptiedOnHostReset, host truth and the joiner's synced value).
    //   2. The host floods again and the joiner scoops again. The joiner leaves the session with the bucket full: it must be
    //      empty in that window once the session has ended (bucketEmptiedOnSessionEnd). The scenario then plants stale water in
    //      the bucket by hand (a window out of session has no host to correct it), the host empties its bucket meanwhile, and the
    //      joiner rejoins: its value must equal the host's (rejoinCorrectsStaleBucket), so a joiner is sent empty buckets too.
    sealed partial class FixScenarios
    {
        const float ResetLevel = 0.30f, StaleLitres = 5f;

        // The Litres setter is internal to Net (only the host's BailSync writes it); a scenario plants state by reflection.
        static void PlantLitres(Bucket b, float litres) =>
            typeof(Bucket).GetProperty("Litres").GetSetMethod(true).Invoke(b, new object[] { litres });

        IEnumerator BailReset(AutoTest t)
        {
            if (t.IsHost) { yield return BailResetHost(t); yield break; }

            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) { yield return LeaveSession(); yield break; }
            var sim = Sim;
            yield return WaitSignal(t, "host-ready", 60f);
            yield return BailJoinerSeesLevel(t, ResetLevel);
            NetProp bucket = BucketProp(0);
            bool grabbed = false;
            yield return Grab(bucket, g => grabbed = g);
            t.Report("grabbedBucket", grabbed);
            if (!grabbed) { yield return LeaveSession(); yield break; }

            // 1: a full bucket, then the host resets the hull.
            yield return ScoopFull(bucket);
            Signal(t, "full");
            yield return WaitSignal(t, "reset-done", 30f);
            yield return AutoTest.Until(() => bucket.Bucket.Litres == 0f, 3f);
            t.Report("bucketEmptiedOnHostReset", HasSignal(t, "reset-done") && bucket.Bucket.Litres == 0f && sim.Hull.Flood01 == 0f);

            // 2: full again, and out of the session with it.
            yield return WaitSignal(t, "host-ready-2", 60f);
            yield return BailJoinerSeesLevel(t, ResetLevel);
            yield return ScoopFull(bucket);
            float litresBeforeLeaving = bucket.Bucket.Litres;
            Signal(t, "full2");
            yield return LeaveSession();
            yield return new WaitForSeconds(0.3f);
            t.Report("bucketEmptiedOnSessionEnd", litresBeforeLeaving > 0f && bucket.Bucket.Litres == 0f);
            PlantLitres(bucket.Bucket, StaleLitres);
            Signal(t, "left");

            yield return WaitSignal(t, "host-emptied", 30f);
            float hostLitres = HasSignal(t, "host-emptied")
                ? float.Parse(System.IO.File.ReadAllText(SignalPath(t, "host-emptied")), NumberStyles.Float, CultureInfo.InvariantCulture) : -1f;
            bool joinedAgain = session.JoinLan("127.0.0.1");
            yield return AutoTest.Until(() => session.InSession, 20f);
            yield return AutoTest.Until(() => Mathf.Abs(bucket.Bucket.Litres - hostLitres) < 1e-4f, 4f);
            t.Report("rejoinCorrectsStaleBucket", joinedAgain && session.InSession && hostLitres >= 0f && Mathf.Abs(bucket.Bucket.Litres - hostLitres) < 1e-4f);
            Signal(t, "rejoined", bucket.Bucket.Litres.ToString("R", CultureInfo.InvariantCulture));
            yield return WaitSignal(t, "host-done", 20f);
            yield return LeaveSession();
        }

        // Joiner: dip the held bucket in the bilge and scoop until it holds water.
        IEnumerator ScoopFull(NetProp bucket)
        {
            BailAim(BailJoinerSpot, JoinerDipYaw, DipPitch);
            yield return BailWaitAt(bucket, p => Dinghy.InFootprint(p) && InBilge(bucket));
            float f0 = Sim.Hull.Flood01;
            carry.PressUse();
            yield return AutoTest.Until(() => bucket.Bucket.Litres > 0f && Sim.Hull.Flood01 < f0 - 0.001f, 3f);
        }

        IEnumerator BailResetHost(AutoTest t)
        {
            int joiner = -1;
            yield return BailHostSetup(t, ResetLevel, j => joiner = j);
            if (joiner <= 0) yield break;
            var sim = Sim;
            NetProp bucket = BucketProp(0);
            Signal(t, "host-ready");

            // 1: the joiner's full bucket, and a reset.
            yield return WaitSignal(t, "full", 60f);
            bool hadWater = bucket.Bucket.Litres > 0f;
            sim.HostReset();
            yield return new WaitForSeconds(0.3f);
            t.Report("bucketEmptiedOnHostReset", hadWater && bucket.Bucket.Litres == 0f && sim.Hull.Flood01 == 0f);
            Signal(t, "reset-done");

            // 2: a new flood, the joiner full again and leaving; the host empties its bucket while it is away.
            yield return BailFlood(t, ResetLevel);
            Signal(t, "host-ready-2");
            yield return WaitSignal(t, "full2", 60f);
            bool hadWater2 = bucket.Bucket.Litres > 0f;
            yield return WaitSignal(t, "left", 30f);
            yield return WaitForPlayerToLeave(joiner, 10f);
            PlantLitres(bucket.Bucket, 0f);
            Signal(t, "host-emptied", "0");
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 40f);
            yield return WaitSignal(t, "rejoined", 30f);
            float joinerLitres = HasSignal(t, "rejoined")
                ? float.Parse(System.IO.File.ReadAllText(SignalPath(t, "rejoined")), NumberStyles.Float, CultureInfo.InvariantCulture) : -1f;
            t.Report("rejoinCorrectsStaleBucket", hadWater2 && bucket.Bucket.Litres == 0f && joinerLitres == bucket.Bucket.Litres);
            Signal(t, "host-done");
            yield return WaitForPlayerToLeave(session.PlayerIds.Count > 1 ? OtherPlayer() : -1, 10f);
        }
    }
}
