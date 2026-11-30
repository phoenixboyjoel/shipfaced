using System;
using System.Collections;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // Fists and the arm, stage 1, in the dinghy scene (paired, sea calm, not under way, slosh off in both windows).
    //   knock-back: the host tells one player's window to move (PlayerSync.HostKnock) and that window applies it to its own
    //               movement. Along the deck from the stern, pinned against the far rail with a tape roll in hand, two at
    //               once, a bad one sent straight through the session, and one at a swimmer; the host knocks itself too.
    //               The knocked window's cue (the Oof and a shake): on the first knock with the shake setting on, on the pinned
    //               one with it off (sound, no roll), never in the host's window for the joiner's knock, never for the swimmer.
    // The host clears the loose props out of the knocks' paths first (they are host-simulated, so only it can move them).
    sealed partial class FixScenarios
    {
        static void RegisterFists(Func<FixScenarios> get)
        {
            AutoTest.Register("knock-back", Scene, t => get().KnockBack(t));
            AutoTest.Register("punch", Scene, t => get().PunchRun(t));
        }

        static readonly Vector3 KnockAlong = new(0f, 2.5f, 5.5f), KnockAcross = new(5.5f, 2.5f, 0f);
        static readonly Vector3 AlongStart = new(0f, 0.1f, -2.5f), PinStart = new(-1.0f, 0.1f, 0f);
        static readonly Vector3 SwimStart = new(-2.3f, 0.1f, 0f), HostRest = new(0.6f, 0.1f, -1.0f);
        const float PinnedX = 1.1f;

        int knocksHeard;   // Knocked events this window raised
        // For each knock this window's player took (PlayerController.KnockApplied), the most the camera rolled in the 0.3 s
        // after it.
        readonly System.Collections.Generic.List<float> knockRolls = new System.Collections.Generic.List<float>();
        float lastKnockAt = float.NegativeInfinity;
        bool watchingKnockRolls;

        IEnumerator KnockBack(AutoTest t)
        {
            float slosh = GameSettings.SloshExaggeration;   // put back afterwards, never saved
            bool shake = GameSettings.CameraShake;          // likewise
            GameSettings.SloshExaggeration = 0f;
            GameSettings.CameraShake = true;
            knocksHeard = 0;
            knockRolls.Clear();
            lastKnockAt = float.NegativeInfinity;
            Action<Vector3> heard = _ => knocksHeard++;
            Action<Vector3> applied = _ => { lastKnockAt = Time.time; knockRolls.Add(0f); };
            players.Knocked += heard;
            player.KnockApplied += applied;
            watchingKnockRolls = true;
            t.StartCoroutine(WatchKnockRolls());
            if (t.IsHost) yield return KnockBackHost(t); else yield return KnockBackJoiner(t);
            watchingKnockRolls = false;
            player.KnockApplied -= applied;
            players.Knocked -= heard;
            GameSettings.SloshExaggeration = slosh;
            GameSettings.CameraShake = shake;
        }

        IEnumerator WatchKnockRolls()
        {
            var eof = new WaitForEndOfFrame();
            while (watchingKnockRolls)
            {
                yield return eof;
                int last = knockRolls.Count - 1;
                if (last >= 0 && Time.time - lastKnockAt <= 0.3f && player.Rig != null)
                    knockRolls[last] = Mathf.Max(knockRolls[last], Mathf.Abs(player.Rig.ShakeRollDeg));
            }
        }

        float RollAfterKnock(int index) => index >= 0 && index < knockRolls.Count ? knockRolls[index] : float.NaN;

        // On deck at p, facing +z, standing still, for half a second.
        IEnumerator Settle(Vector3 p)
        {
            player.MoveInput = Vector3.zero;
            player.TeleportToDeck(p);
            player.Yaw = 0f;
            player.Pitch = 0f;
            yield return new WaitForSeconds(0.5f);
        }

        // Follows a knock until the player stops (or swims, or 4 s of game time pass): its highest point and where it stopped.
        IEnumerator FollowKnock(Action<float, Vector3> done)
        {
            float start = Time.time, peak = player.transform.position.y;
            Vector3 last = player.transform.position;
            yield return AutoTest.UntilGameTime(() =>
            {
                Vector3 p = player.transform.position;
                peak = Mathf.Max(peak, p.y);
                bool still = Time.time - start > 0.3f && (p - last).sqrMagnitude < 1e-6f && player.StaggerSpeed < 0.05f;
                last = p;
                return still || player.Swimming;
            }, 4f);
            done(peak, last);
        }

        IEnumerator KnockBackJoiner(AutoTest t)
        {
            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) yield break;
            yield return WaitSignal(t, "ready", 30f);
            int me = session.LocalId;

            // Along the deck from the stern.
            yield return Settle(AlongStart);
            Vector3 from = player.transform.position;
            int applied = player.KnocksApplied;
            int oof0 = CodeSounds.Played(CodeSounds.Oof), knockIndex = knockRolls.Count;
            Signal(t, "along-ready");
            yield return AutoTest.Until(() => player.KnocksApplied > applied, 5f);
            bool got = player.KnocksApplied == applied + 1;
            float peak = from.y;
            Vector3 end = from;
            yield return FollowKnock((h, e) => { peak = h; end = e; });
            t.Report("knockAlongTheDeckM", got ? end.z - from.z : float.NaN, 2.3f, 3.8f);
            t.Report("knockLiftM", got ? peak - from.y : float.NaN, 0.15f, 0.30f);
            int oofAlong = CodeSounds.Played(CodeSounds.Oof) - oof0;
            float rollAlong = RollAfterKnock(knockIndex);
            t.Report("knockOofPlays", oofAlong);
            t.Report("knockShakeRollPeakDeg", rollAlong);

            // The host knocks itself: nothing here moves.
            applied = player.KnocksApplied;
            Signal(t, "along-done");
            yield return WaitSignal(t, "host-knock-done", 20f);
            yield return new WaitForSeconds(0.5f);   // anything wrongly sent here has had time to arrive
            t.Report("onlyTheNamedPlayerMoves", HasSignal(t, "host-knock-done") && player.KnocksApplied == applied);

            // Pinned against the far rail, holding a tape roll.
            NetProp tape = Tool(ToolKind.TapeRoll, 0);
            bool grabbed = false;
            yield return Grab(tape, g => grabbed = g);
            yield return Settle(PinStart);
            applied = player.KnocksApplied;
            // With the shake setting off: the grunt still plays, the camera does not roll.
            GameSettings.CameraShake = false;
            oof0 = CodeSounds.Played(CodeSounds.Oof);
            knockIndex = knockRolls.Count;
            Signal(t, "pin-ready");
            yield return AutoTest.Until(() => player.KnocksApplied > applied, 5f);
            got = player.KnocksApplied == applied + 1;
            yield return AutoTest.UntilGameTime(() => false, 1.5f);
            int oofOff = CodeSounds.Played(CodeSounds.Oof) - oof0;
            float rollOff = RollAfterKnock(knockIndex);
            GameSettings.CameraShake = true;
            t.Report("knockOofPlaysShakeOff", oofOff);
            t.Report("knockShakeRollPeakShakeOffDeg", rollOff);
            t.Report("knockedPlayerHearsAndFeelsIt", oofAlong == 1 && rollAlong > 0.2f && got && oofOff == 1 && rollOff < 0.01f);
            Vector3 p = player.transform.position;
            t.Report("joinerPinnedX", p.x);
            t.Report("joinerPinnedAtTheFarRail", got && Mathf.Abs(p.x - PinnedX) <= 0.15f && Dinghy.InFootprint(p) && !player.Swimming
                && p.y > -0.1f && p.y < 0.3f);
            yield return AutoTest.UntilGameTime(() => false, 0.5f);
            t.Report("heldThingStaysInHand", got && grabbed && carry.Held == tape && tape != null && tape.Holder == me);
            carry.Drop();
            yield return new WaitForSeconds(0.4f);

            // Two in one host frame: the stagger stays capped.
            yield return Settle(AlongStart);
            applied = player.KnocksApplied;
            Signal(t, "two-ready");
            yield return AutoTest.Until(() => player.KnocksApplied >= applied + 2, 5f);
            got = player.KnocksApplied == applied + 2;
            float arrivalFrame = Time.deltaTime;
            yield return null;
            float stagger = player.StaggerSpeed;
            // Lower bound 6, not 7: the read is one frame after both knocks arrive, so the capped 8 has decayed by an amount
            // that depends on the frame time (7.42 at 60 fps; a 33 ms grounded frame alone gives 7.0). Without the cap the
            // value is about 10.2, so the bound still catches a missing cap.
            t.Report("twoKnocksAtOnceStayCapped", got ? stagger : float.NaN, 6f, 8.05f);
            // The damping in those frames is what the value depends on (one grounded frame at 60 Hz: 8 x 0.936).
            t.Report("twoKnocksFrameMs", Mathf.Max(arrivalFrame, Time.deltaTime) * 1000f);
            yield return FollowKnock((h, e) => { });

            // A bad one straight through the session: NaN dropped, (500, 500, 0) clamped.
            yield return Settle(AlongStart);
            from = player.transform.position;
            applied = player.KnocksApplied;
            Signal(t, "bad-ready");
            yield return AutoTest.Until(() => player.KnocksApplied > applied, 5f);
            yield return null;
            stagger = player.StaggerSpeed;
            peak = from.y;
            yield return FollowKnock((h, e) => { peak = h; });
            t.Report("badKnockStaggerSpeed", stagger);
            t.Report("badKnockPeakM", peak - from.y);
            t.Report("badKnockIsClamped", player.KnocksApplied == applied + 1 && stagger <= 8.05f && peak - from.y < 1.2f);
            yield return Settle(Dinghy.Spawn);   // it may have gone over the side

            // A swimmer beside the hull is not knocked.
            player.TeleportToDeck(SwimStart);
            yield return AutoTest.UntilGameTime(() => player.Swimming, 3f);
            yield return new WaitForSeconds(0.5f);
            from = player.transform.position;
            applied = player.KnocksApplied;
            int heardBefore = knocksHeard;
            int oofSwim0 = CodeSounds.Played(CodeSounds.Oof);
            Signal(t, "swim-ready");
            yield return AutoTest.Until(() => knocksHeard > heardBefore, 5f);
            bool arrived = knocksHeard > heardBefore;
            yield return AutoTest.UntilGameTime(() => false, 1f);
            float moved = Horizontal(player.transform.position - from);
            t.Report("swimmerMovedM", moved);
            t.Report("swimmerIsNotKnocked", arrived && player.Swimming && player.KnocksApplied == applied && moved < 0.2f);
            int oofSwim = CodeSounds.Played(CodeSounds.Oof) - oofSwim0;
            t.Report("swimmerOofPlays", oofSwim);
            t.Report("swimmerHearsNothing", arrived && player.Swimming && oofSwim == 0);

            player.TeleportToDeck(Dinghy.Spawn);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            Signal(t, "joiner-done");
            yield return LeaveSession();
        }

        IEnumerator KnockBackHost(AutoTest t)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;
            Sim.HostSetSeaIntensity(0f);
            ClearKnockLanes();
            player.TeleportToDeck(HostRest);
            yield return new WaitForSeconds(0.6f);   // the moved props reach the joiner
            Signal(t, "ready");

            // The joiner's knock along the deck, watched on the host's drawn copy.
            yield return WaitSignal(t, "along-ready", 30f);
            int mine = player.KnocksApplied;
            Transform av = players.AvatarOf(joiner);
            Vector3 avFrom = av != null ? av.position : Vector3.zero;
            int hostOof0 = CodeSounds.Played(CodeSounds.Oof);
            players.HostKnock(joiner, KnockAlong);
            float seen = 0f, hostRoll = 0f;
            for (float end = Time.realtimeSinceStartup + 2f; Time.realtimeSinceStartup < end;)
            {
                if (av != null) seen = Mathf.Max(seen, Horizontal(av.position - avFrom));
                if (player.Rig != null) hostRoll = Mathf.Max(hostRoll, Mathf.Abs(player.Rig.ShakeRollDeg));
                yield return null;
            }
            t.Report("joinerKnockSeenOnHostM", av != null ? seen : float.NaN, 1.5f, float.PositiveInfinity);
            // The host, not knocked, neither hears the grunt nor shakes.
            int hostOof = CodeSounds.Played(CodeSounds.Oof) - hostOof0;
            t.Report("hostOofPlaysWhenJoinerKnocked", hostOof);
            t.Report("hostRollWhenJoinerKnockedDeg", hostRoll);
            t.Report("knockedPlayerHearsAndFeelsIt", hostOof == 0 && hostRoll < 0.01f && player.KnocksApplied == mine);
            yield return WaitSignal(t, "along-done", 15f);
            bool hostStill = player.KnocksApplied == mine;

            // The host knocks itself.
            yield return Settle(AlongStart);
            Vector3 from = player.transform.position;
            int applied = player.KnocksApplied;
            players.HostKnock(NetSession.HostId, KnockAlong);
            yield return AutoTest.Until(() => player.KnocksApplied > applied, 2f);
            bool got = player.KnocksApplied == applied + 1;
            Vector3 stop = from;
            yield return FollowKnock((h, e) => stop = e);
            float moved = stop.z - from.z;
            t.Report("hostKnockedM", got ? moved : float.NaN);
            t.Report("hostKnocked", got && moved >= 2.3f && moved <= 3.8f);
            t.Report("onlyTheNamedPlayerMoves", hostStill);
            player.TeleportToDeck(HostRest);
            Signal(t, "host-knock-done");

            yield return WaitSignal(t, "pin-ready", 30f);
            players.HostKnock(joiner, KnockAcross);

            yield return WaitSignal(t, "two-ready", 20f);
            players.HostKnock(joiner, KnockAlong);
            players.HostKnock(joiner, KnockAlong);

            yield return WaitSignal(t, "bad-ready", 20f);
            session.To(joiner, new KnockMsg { Velocity = new Vector3(float.NaN, 0f, 0f) }, true);
            session.To(joiner, new KnockMsg { Velocity = new Vector3(500f, 500f, 0f) }, true);

            yield return WaitSignal(t, "swim-ready", 20f);
            players.HostKnock(joiner, KnockAlong);
            t.Report("knocksSent", players.KnocksSent);

            yield return WaitSignal(t, "joiner-done", 20f);
            yield return WaitForPlayerToLeave(joiner, 10f);
        }

        // Host: the loose props near the knocks' paths (the bungs by the port rail and the buckets by the starboard rail at
        // midships) moved forward along their rails, out of the way.
        void ClearKnockLanes()
        {
            int bung = 0, bucket = 0;
            foreach (var p in loose)
            {
                if (p == null || p.Mode != PropMode.Free || p.Holder != -1) continue;
                Vector3 at = p.Body.position;
                if (Mathf.Abs(at.z) > 0.5f) continue;
                Vector3 to;
                if (at.x < -1f) to = new Vector3(-1.15f, at.y, 0.9f + 0.3f * bung++);
                else if (at.x > 1f) to = new Vector3(1.05f, at.y, 0.75f + 0.35f * bucket++);
                else continue;
                p.Body.linearVelocity = Vector3.zero;
                p.Body.angularVelocity = Vector3.zero;
                p.Body.position = to;
            }
        }
    }
}
