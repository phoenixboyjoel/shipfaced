using System.Collections;
using System.Globalization;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // carry-fling (pair, dinghy): the joiner's held crate jumps 5.04 m in one pose update, through a bung on the floor (what
    // a lag burst looks like to the host); the host's copy must not outrun PropSync.MaxHeldSpeed or fling it. A prop-sync
    // test, kept beside FixScenarios because it runs in the dinghy scene and uses its helpers (Grab, signals, setup).
    sealed partial class FixScenarios
    {
        // ---- carry-fling -----------------------------------------------------------------------
        // The joiner holds crate 0 at the stern, then its hold pose jumps 5.04 m diagonally to the bow in one update, through
        // a bung resting mid-floor. Teleporting the joiner's body is not enough: the grabber's own hold spring is clamped to
        // 12 m/s and the crate would follow at that speed. So the joiner moves the held crate's own body (and its hold point)
        // in one step, which is exactly a pose burst as the host receives it.

        // 5.04 m apart, and 0.1 m or more clear of the tape rolls, paste tub and bungs along the port side.
        static readonly Vector3 FlingFrom = new(-0.6f, 0.32f, -2.45f), FlingTo = new(0.6f, 0.32f, 2.45f);
        static readonly Vector3 BystanderAt = new(0f, 0.08f, 0f);

        IEnumerator CarryFling(AutoTest t)
        {
            if (t.IsHost) { yield return CarryFlingHost(t); yield break; }

            bool ready = false;
            yield return JoinerSetup(t, new int[0], r => ready = r);
            if (!ready) { yield return LeaveSession(); yield break; }
            yield return WaitSignal(t, "ready", 20f);
            NetProp crate = Crate(0);
            bool grabbed = false;
            yield return Grab(crate, g => grabbed = g);
            t.Report("grabbedCrate", grabbed);
            var ownHold = props.LocalHoldPoint;
            // Bring the crate to the start at a walking pace (a hold point that jumped there would drag it at the 12 m/s
            // hold-spring speed past the bungs on the port side).
            Vector3 hold = crate.Body.position, from = hold;
            props.LocalHoldPoint = () => hold;
            player.TeleportToDeck(new Vector3(1.0f, 0.1f, -1.0f));
            player.LookAt(FlingFrom);
            for (float k = 0f; k < 2f; k += Time.deltaTime)
            {
                hold = Vector3.Lerp(from, FlingFrom, k / 2f);
                yield return null;
            }
            hold = FlingFrom;
            yield return new WaitForSeconds(0.8f);
            t.Report("crateAtStartM", Vector3.Distance(crate.Body.position, FlingFrom));   // this window's own simulation; the host checks its copy
            Signal(t, "armed");
            yield return WaitSignal(t, "bystander-placed", 10f);
            yield return new WaitForSeconds(0.3f);
            yield return new WaitForFixedUpdate();
            hold = FlingTo;
            crate.Body.position = FlingTo;
            crate.transform.position = FlingTo;
            yield return new WaitForSeconds(1.5f);
            t.Report("crateAtEndM", Vector3.Distance(crate.Body.position, FlingTo), 0f, 0.3f);
            carry.Drop();
            props.LocalHoldPoint = ownHold;
            yield return new WaitForSeconds(0.5f);
            Signal(t, "done");
            yield return WaitSignal(t, "host-done", 10f);
            yield return LeaveSession();
        }

        IEnumerator CarryFlingHost(AutoTest t)
        {
            int joiner = -1;
            yield return HostSetup(t, new int[0], j => joiner = j);
            if (joiner <= 0) yield break;
            player.TeleportToDeck(new Vector3(1.0f, 0.1f, 0.5f));
            // Clear the diagonal: the other two crates to the port bow, a bung alone in the middle of the floor.
            Place(Crate(1), new Vector3(-1.0f, 0.3f, 1.95f));
            Place(Crate(2), new Vector3(-1.0f, 0.3f, 1.2f));
            yield return new WaitForSeconds(0.5f);
            Signal(t, "ready");

            // The bung goes down only once the crate is held at the start, so carrying it there cannot knock the bung away.
            NetProp crate = Crate(0);
            yield return WaitSignal(t, "armed", 25f);
            // Any bung that is free and aboard (setup can knock one about; the speed keys need one placed in the path).
            NetProp bung = null;
            for (int i = 0; i < 3 && bung == null; i++)
            {
                NetProp cand = Tool(ToolKind.Bung, i);
                if (cand != null && cand.Mode == PropMode.Free && cand.Holder == -1 && Dinghy.InFootprint(cand.Body.position)) bung = cand;
            }
            if (bung == null) Debug.Log("FixScenarios: carry-fling found no free bung aboard");
            bool armed = HasSignal(t, "armed");
            ReportNearestToBystanderSpot(t, bung);
            Place(bung, BystanderAt);
            yield return new WaitForSeconds(0.4f);
            float offset = bung != null ? Vector3.Distance(bung.Body.position, BystanderAt) : float.NaN;
            t.Report("bystanderOffsetBeforeJumpM", offset);
            // Within 0.6 m: a crate turned in hand (0.42 m corner to centre) can stop short against the stern wall or a tape roll.
            // The jump still crosses the bung: crateTravelledOnHostM (4.5 m or more) and bystanderInPathBeforeJump guard that.
            t.Report("crateAtStartOnHostM", Vector3.Distance(crate.Body.position, FlingFrom), 0f, 0.6f);
            t.Report("bystanderInPathBeforeJump", bung != null && bung.Mode == PropMode.Free && offset < 0.1f);
            Signal(t, "bystander-placed");
            Vector3 prev = crate.Body.position;
            float heldPeak = 0f, bystanderPeak = 0f, crateTravel = 0f;
            for (float end = Time.realtimeSinceStartup + 6f; armed && Time.realtimeSinceStartup < end && !HasSignal(t, "done");)
            {
                yield return new WaitForFixedUpdate();
                Vector3 now = crate.Body.position;
                if (crate.Holder == joiner)
                {
                    heldPeak = Mathf.Max(heldPeak, (now - prev).magnitude / Time.fixedDeltaTime);
                    crateTravel = Mathf.Max(crateTravel, Vector3.Distance(now, FlingFrom));
                }
                prev = now;
                if (bung != null && !bung.Body.isKinematic) bystanderPeak = Mathf.Max(bystanderPeak, bung.Body.linearVelocity.magnitude);
            }
            // The jump must really have reached the host, or the speed keys would pass by never seeing it.
            t.Report("crateTravelledOnHostM", crateTravel, 4.5f, 6f);
            t.Report("heldPropSpeedCapped", heldPeak, 0f, 15f);
            // Up to 25: the capped crate itself hands a light prop about 14 m/s; uncapped it was 146 m/s or more.
            t.Report("bystanderPeakSpeedMps", bystanderPeak, 0f, 25f);
            t.Report("bystanderMovedM", bung != null ? Vector3.Distance(bung.Body.position, BystanderAt) : float.NaN);
            yield return new WaitForSeconds(1.5f);
            Vector3 b = bung != null ? bung.Body.position : Vector3.zero;
            t.Report("bystanderStayedAboard", bung != null && bung.Mode == PropMode.Free && Dinghy.InFootprint(b) && b.y > -0.2f && b.y < 1f);
            Signal(t, "host-done");
            yield return WaitForPlayerToLeave(joiner, 10f);
        }

        // Host, just before the bung goes down: what lies nearest the spot it is placed on, for reading a failure afterwards.
        // bystanderSpotNearestPropM is the distance from BystanderAt to the centre of the nearest other prop (any prop but
        // the bung about to be placed). It is a measurement: its range of 0 to 100 m is wider than the dinghy, so it cannot
        // turn the row red. One log line names that prop and where it lies.
        void ReportNearestToBystanderSpot(AutoTest t, NetProp placing)
        {
            NetProp nearest = null;
            float best = float.PositiveInfinity;
            foreach (var p in props.All)
            {
                if (p == null || p == placing || p.Body == null) continue;
                float d = Vector3.Distance(p.Body.position, BystanderAt);
                if (d < best) { best = d; nearest = p; }
            }
            if (nearest == null) { Debug.Log("FixScenarios: carry-fling found no other prop near the bung's spot"); return; }
            t.Report("bystanderSpotNearestPropM", best, 0f, 100f);
            Vector3 at = nearest.Body.position;
            var inv = CultureInfo.InvariantCulture;
            Debug.Log("FixScenarios: carry-fling, the nearest other prop to the bung's spot is " + nearest.name + " (id " + nearest.Id
                + ", " + nearest.Mode + ", holder " + nearest.Holder + ") at (" + at.x.ToString("0.000", inv) + ", "
                + at.y.ToString("0.000", inv) + ", " + at.z.ToString("0.000", inv) + "), " + best.ToString("0.000", inv) + " m away");
        }

        // Host: a free prop placed at rest.
        static void Place(NetProp p, Vector3 at)
        {
            if (p == null || p.Mode != PropMode.Free || p.Holder != -1) return;
            p.Body.linearVelocity = Vector3.zero;
            p.Body.angularVelocity = Vector3.zero;
            p.Body.position = at;
            p.Body.rotation = Quaternion.identity;
        }
    }
}
