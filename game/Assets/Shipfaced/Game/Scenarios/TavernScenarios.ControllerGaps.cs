using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Shipfaced.Game
{
    // controller-gaps (single window, run flow on, dinghy scene): measures, with the real player, the narrowest gap it walks
    // through and the narrowest slot it drops into, the two widths noFloorIsWalledIn rests on (WalkGapM, DropGapM, in
    // TavernScenarios.cs, read by both). Hosting puts the player ashore as in tavern-room; the trials run on the tavern's
    // clear floor at GapsAt (room frame (4, 0, -1), the +x half, nothing on its floor), between temporary cube colliders
    // (Unity's default BoxCollider, made here and destroyed after each trial and at the end).
    //   The player: PlayerController with InputEnabled false, driven as the scenarios drive it: Yaw set, MoveInput forward
    //     (walking speed, no run), placed with TeleportToDeck (which zeroes its vertical velocity and stagger). Its Walk runs
    //     in Update (cc.Move once a frame, by Time.deltaTime, gravity 14 m/s2); the frame rate over the trials is logged.
    //     Ashore there is no slosh. The local sailor has no collider (Sailors destroys them); the colliders on and under the
    //     player and under the sailors are counted in the log.
    //   Before every trial the player goes back to spot 0 and Physics.SyncTransforms runs after the boxes are made.
    //   Walk: two boxes 2 m tall, 1 m wide (x) and 0.4 m deep (z), a gap g between them on x. The player is put 1 m before
    //     the gap's near face (feet 0.05 m up), centred or 0.1 m off centre, facing +z, left 0.3 s to land (it starts from
    //     rest), then driven forward for 1.2 s. Walked: its centre ends at least 0.5 m past the far face.
    //   Drop: two boxes 1.2 m tall, 1 m wide (x), a slot g between them on x, 1.5 m long (z, open at both ends); closed, the
    //     slot is 0.9 m long and a box 1.2 m tall and 0.5 m deep spans both side boxes and the slot at each end. The player is
    //     put over the slot's middle with its feet 0.02 m above the tops, no input, for 1.2 s. Dropped in: feet below 0.3 m.
    //   Widths are bisected in GapStep (0.02 m) steps: walk over 0.56..0.84, drop over 0.40..0.90; each search tries both
    //     ends first. The walk result is the wider of the centred and off-centre searches, the drop result the narrower of
    //     the open and closed ones (each the side that keeps the floor check safe).
    //   Along: in the open slot DropGapM wide, dropped in, driven +z for 1.5 s, put back in, driven -z for 1.5 s. Out: its
    //     centre ends at least 0.3 m past the slot's end, both ways.
    // Keys: controllerWalksGapM and controllerDropsGapM within 0.011 of WalkGapM and DropGapM, controllerWalksOutOfItsSlot,
    // and the controller the widths belong to: controllerRadiusM, controllerSkinM, controllerStepM, controllerHeightM (each
    // within 0.001 of the measured value) and controllerScaleIsOne (the player's lossy scale is 1).
    sealed partial class TavernScenarios
    {
        static readonly Vector3 GapsAt = TavernBuilder.Origin + new Vector3(4f, 0f, -1f);
        const float GapStep = 0.02f, GapKeySlack = 0.011f;
        const float MeasuredStepM = 0.30f, MeasuredHeightM = 1.70f;
        readonly List<GameObject> gapBoxes = new List<GameObject>();

        void GapBox(Vector3 min, Vector3 max)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = "GapBox";
            g.transform.position = GapsAt + (min + max) * 0.5f;
            g.transform.localScale = max - min;
            gapBoxes.Add(g);
        }

        IEnumerator GapsClear()
        {
            foreach (var b in gapBoxes) UnityEngine.Object.Destroy(b);
            gapBoxes.Clear();
            player.MoveInput = Vector3.zero;
            player.TeleportToDeck(TavernBuilder.Spot(0));
            yield return null;
            Physics.SyncTransforms();
        }

        IEnumerator WalkTrial(float g, float off, Action<bool, string> done)
        {
            yield return GapsClear();
            GapBox(new Vector3(-g * 0.5f - 1f, 0f, -0.2f), new Vector3(-g * 0.5f, 2f, 0.2f));
            GapBox(new Vector3(g * 0.5f, 0f, -0.2f), new Vector3(g * 0.5f + 1f, 2f, 0.2f));
            Physics.SyncTransforms();
            player.Yaw = 0f;
            player.TeleportToDeck(GapsAt + new Vector3(off, 0.05f, -0.2f - 1f));
            yield return new WaitForSeconds(0.3f);
            player.MoveInput = Vector3.forward;
            yield return new WaitForSeconds(1.2f);
            player.MoveInput = Vector3.zero;
            Vector3 p = player.transform.position - GapsAt;
            done(p.z >= 0.2f + 0.5f, "centre ends at " + p.ToString("F3"));
        }

        IEnumerator DropTrial(float g, bool closed, Action<bool, string> done)
        {
            yield return GapsClear();
            float len = closed ? 0.9f : 1.5f;
            GapBox(new Vector3(-g * 0.5f - 1f, 0f, -len * 0.5f), new Vector3(-g * 0.5f, 1.2f, len * 0.5f));
            GapBox(new Vector3(g * 0.5f, 0f, -len * 0.5f), new Vector3(g * 0.5f + 1f, 1.2f, len * 0.5f));
            if (closed)
            {
                GapBox(new Vector3(-g * 0.5f - 1f, 0f, -len * 0.5f - 0.5f), new Vector3(g * 0.5f + 1f, 1.2f, -len * 0.5f));
                GapBox(new Vector3(-g * 0.5f - 1f, 0f, len * 0.5f), new Vector3(g * 0.5f + 1f, 1.2f, len * 0.5f + 0.5f));
            }
            Physics.SyncTransforms();
            player.Yaw = 0f;
            player.TeleportToDeck(GapsAt + new Vector3(0f, 1.22f, 0f));
            yield return new WaitForSeconds(1.2f);
            Vector3 p = player.transform.position - GapsAt;
            done(p.y < 0.3f, "feet end at " + p.ToString("F3"));
        }

        // The narrowest width lo + k * GapStep (k up to hi) that passes, by bisection: NaN when hi fails, lo when lo passes.
        IEnumerator GapBisect(string what, float lo, float hi, Func<float, Action<bool, string>, IEnumerator> trial, Action<float> result)
        {
            int n = Mathf.RoundToInt((hi - lo) / GapStep);
            bool ok = false;
            string how = null;
            IEnumerator Try(float g)
            {
                yield return trial(g, (o, h) => { ok = o; how = h; });
                Debug.Log("controller-gaps: " + what + " g " + F4(g) + " -> " + (ok ? "YES" : "no") + ", " + how);
            }
            yield return Try(lo);
            if (ok) { result(lo); yield break; }
            yield return Try(hi);
            if (!ok) { result(float.NaN); yield break; }
            int a = 0, b = n;
            while (b - a > 1)
            {
                int m = (a + b) / 2;
                yield return Try(lo + m * GapStep);
                if (ok) b = m; else a = m;
            }
            result(lo + b * GapStep);
        }

        IEnumerator ControllerGaps(AutoTest t)
        {
            yield return null;
            var tavern = Tavern.Instance;
            if (tavern == null) { t.Report("ashore", false); yield break; }
            menu.Host();
            yield return AutoTest.Until(() => session.InSession, 5f);
            yield return AutoTest.Until(() => tavern.Ashore && Vector3.Distance(player.transform.position, TavernBuilder.Spot(0)) <= 0.3f, 2f);
            t.Report("ashore", tavern.Ashore);
            if (!tavern.Ashore) yield break;
            yield return new WaitForSeconds(0.4f);

            var cc = player.GetComponent<CharacterController>();
            int onPlayer = player.GetComponentsInChildren<Collider>(true).Length;
            int onSailors = Sailors.Instance != null ? Sailors.Instance.GetComponentsInChildren<Collider>(true).Length : 0;
            Debug.Log("controller-gaps: controller radius " + F4(cc.radius) + ", skinWidth " + F4(cc.skinWidth) + ", stepOffset " + F4(cc.stepOffset)
                + ", height " + F4(cc.height) + ", slopeLimit " + F4(cc.slopeLimit) + ", minMoveDistance " + F4(cc.minMoveDistance) + ", centre " + cc.center.ToString("F3")
                + ", scale " + player.transform.lossyScale.ToString("F3") + "; colliders on and under the player " + onPlayer + " (its controller among them), under Sailors "
                + onSailors + "; walk speed " + F4(PlayerController.WalkSpeed) + ", gravity " + F4(PlayerController.Gravity));
            t.Report("controllerRadiusM", cc.radius, MeasuredRadiusM - 0.001f, MeasuredRadiusM + 0.001f);
            t.Report("controllerSkinM", cc.skinWidth, MeasuredSkinM - 0.001f, MeasuredSkinM + 0.001f);
            t.Report("controllerStepM", cc.stepOffset, MeasuredStepM - 0.001f, MeasuredStepM + 0.001f);
            t.Report("controllerHeightM", cc.height, MeasuredHeightM - 0.001f, MeasuredHeightM + 0.001f);
            t.Report("controllerScaleIsOne", (player.transform.lossyScale - Vector3.one).sqrMagnitude < 1e-8f);

            int frames0 = Time.frameCount;
            float time0 = Time.realtimeSinceStartup;
            float walkCentred = float.NaN, walkOff = float.NaN, dropOpen = float.NaN, dropClosed = float.NaN;
            yield return GapBisect("walk centred", 0.56f, 0.84f, (g, d) => WalkTrial(g, 0f, d), v => walkCentred = v);
            yield return GapBisect("walk 0.1 off", 0.56f, 0.84f, (g, d) => WalkTrial(g, 0.1f, d), v => walkOff = v);
            yield return GapBisect("drop open 1.5", 0.40f, 0.90f, (g, d) => DropTrial(g, false, d), v => dropOpen = v);
            yield return GapBisect("drop closed 0.9", 0.40f, 0.90f, (g, d) => DropTrial(g, true, d), v => dropClosed = v);
            float walked = Mathf.Max(walkCentred, walkOff), dropped = Mathf.Min(dropOpen, dropClosed);
            if (float.IsNaN(walkCentred) || float.IsNaN(walkOff)) walked = float.NaN;
            if (float.IsNaN(dropOpen) || float.IsNaN(dropClosed)) dropped = float.NaN;

            // Along the slot DropGapM wide (the width the floor check uses), both ways.
            bool outBoth = true;
            for (int dir = 0; dir < 2; dir++)
            {
                bool inSlot = false;
                yield return DropTrial(DropGapM, false, (o, h) => { inSlot = o; Debug.Log("controller-gaps: along, into the open slot " + F4(DropGapM) + " -> " + o + ", " + h); });
                if (!inSlot) { outBoth = false; continue; }
                Vector3 before = player.transform.position - GapsAt;
                player.Yaw = dir == 0 ? 0f : 180f;
                player.MoveInput = Vector3.forward;
                yield return new WaitForSeconds(1.5f);
                player.MoveInput = Vector3.zero;
                Vector3 p = player.transform.position - GapsAt;
                bool outEnd = (dir == 0 ? p.z : -p.z) >= 0.75f + 0.3f;
                Debug.Log("controller-gaps: along the slot " + (dir == 0 ? "+z" : "-z") + ": from " + before.ToString("F3") + " to " + p.ToString("F3") + ", out of the end " + outEnd);
                outBoth &= outEnd;
            }
            float fps = (Time.frameCount - frames0) / Mathf.Max(1e-3f, Time.realtimeSinceStartup - time0);
            Debug.Log("controller-gaps: narrowest walked centred " + F4(walkCentred) + ", 0.1 off " + F4(walkOff) + " (kept " + F4(walked) + "); narrowest dropped into, open 1.5 m "
                + F4(dropOpen) + ", closed 0.9 m " + F4(dropClosed) + " (kept " + F4(dropped) + "); WalkGapM " + F4(WalkGapM) + ", DropGapM " + F4(DropGapM)
                + "; " + fps.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " frames a second over the trials");
            t.Report("controllerWalksGapM", walked, WalkGapM - GapKeySlack, WalkGapM + GapKeySlack);
            t.Report("controllerDropsGapM", dropped, DropGapM - GapKeySlack, DropGapM + GapKeySlack);
            t.Report("controllerWalksOutOfItsSlot", outBoth);

            yield return GapsClear();
            t.Report("gapBoxesCleared", GameObject.Find("GapBox") == null);
            if (run != null) run.Leave(); else session.Leave();
            yield return AutoTest.Until(() => !session.InSession && GameObject.Find("NetworkManager") == null, 3f);
        }
    }
}
