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
    // nibbler-struggle (pair): a held Nibbler struggles free after NibblerCrew.StruggleSeconds (first-play tuning pass, Task 2).
    // Calm sea, under way, one Nibbler on voyage one, real rests (FastRest off), a pinned seed. In order, on the host:
    //   the host holds it until it breaks free (heldBreaksFreeAtS); a grab 0.3 s later is refused and one 1.5 s later is held
    //   (dazedCannotBeGrabbed); that second hold also breaks free after four seconds (secondHoldAlsoFourSeconds);
    //   the joiner holds it until it breaks free, timed on the host (joinerHeldBreaksFreeAtS); the joiner's hands empty and the
    //   Nibbler falls away from its hold point (joinerHandsEmptyAfter, the joiner's report); the joiner's GrabRequestMsg sent
    //   straight to the host in the dazed second is refused (hostRefusesDazedGrab); left alone, it walks again 4.5 to 9.5 s
    //   after breaking free (restAfterBreakFreeS);
    //   the host lets go at 2 s: a grab 0.3 s later is refused (letGoIsDazedToo) and it walks again 4.5 to 9.5 s after the
    //   release, the short rest too (letGoRestsShortToo); then, a measurement with no bound, grabbed the moment its wind-up
    //   starts and let go at once, the time to its next wind-up (grabOnlyDelayS);
    //   thrown over the rail at 2 s it swims as today (thrownInsideFourSecondsGoesOverboard); jammed in a leaking hole at 2 s it
    //   stays 20 s as today (jammedInsideFourSecondsStays); held out over the sea from the rail until it breaks free, it falls
    //   in and swims back (brokeFreeOverTheSeaSwimsBack).
    sealed partial class FixScenarios
    {
        const int StruggleSeed = 10;
        // Over the deck: from here, looking at that point, the hold point is low over the middle of the floor.
        static readonly Vector3 StruggleDeckSpot = new(0f, 0.1f, -1.5f), StruggleDeckLook = new(0f, 0.4f, 0.5f);
        // The joiner holds it at eye height over the middle of the boat, so a dropped Nibbler lands well below the hold point.
        static readonly Vector3 StruggleJoinerSpot = new(0f, 0.1f, -2f), StruggleJoinerLook = new(0f, 1.7f, 2f);
        // At the rail, looking out and a little up (as `nibbler` throws): the hold point is over the sea.
        static readonly Vector3 StruggleRailSpot = new(-0.9f, 0.1f, 0f), StruggleRailLook = new(-5f, 2.2f, 0f);

        struct HolderChange { public int Holder; public float At; public long Wall; }

        IEnumerator NibblerStruggle(AutoTest t)
        {
            if (t.IsHost) { yield return NibblerStruggleHost(t); yield break; }

            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) { yield return LeaveSession(); yield break; }
            yield return WaitSignal(t, "ready", 40f);
            int id = HasSignal(t, "ready") ? int.Parse(File.ReadAllText(SignalPath(t, "ready")), CultureInfo.InvariantCulture) : -1;
            var crew = NibblerCrew.Instance;
            yield return AutoTest.Until(() => crew.ById(id) != null, 5f);
            Nibbler s = crew.ById(id);
            player.TeleportToDeck(JoinerWatchSpot);
            yield return WaitSignal(t, "joiner-grab", 90f);
            bool grabbed = false;
            if (s != null) yield return Grab(s.Prop, g => grabbed = g);
            t.Report("joinerGrabbed", grabbed);
            player.TeleportToDeck(StruggleJoinerSpot);
            player.LookAt(StruggleJoinerLook);

            // Hold until the host takes it: when this window's hands empty, and where the Nibbler is a second later.
            long releasedWall = 0;
            float releasedAt = -1f;
            for (float end = Time.time + NibblerBrain.StruggleSeconds + 4f; grabbed && Time.time < end;)
            {
                player.LookAt(StruggleJoinerLook);
                if (carry.Held == null) { releasedWall = DateTime.UtcNow.Ticks; releasedAt = Time.time; break; }
                yield return null;
            }
            float gapM = float.NaN;
            if (releasedAt >= 0f)
            {
                // The request a hacked or racing client could send: straight to the host, during the dazed second.
                while (Time.time < releasedAt + 0.3f) yield return null;
                session.ToHost(new GrabRequestMsg { Prop = id }, true);
                Signal(t, "requested", DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture));
                while (Time.time < releasedAt + 1f) yield return null;
                gapM = Vector3.Distance(s.transform.position, carry.HoldPoint);
            }
            else Signal(t, "requested", "0");
            yield return WaitSignal(t, "joiner-freed", 10f);
            long hostWall = HasSignal(t, "joiner-freed") ? long.Parse(File.ReadAllText(SignalPath(t, "joiner-freed")), CultureInfo.InvariantCulture) : 0;
            float lagS = releasedAt >= 0f && hostWall > 0 ? (releasedWall - hostWall) / (float)TimeSpan.TicksPerSecond : float.NaN;
            t.Report("joinerLetGoAfterHostS", lagS);
            t.Report("joinerHoldPointGapM", gapM);
            t.Report("joinerHandsEmptyAfter", grabbed && lagS >= -0.05f && lagS <= 0.5f && gapM > 0.5f);

            yield return WaitSignal(t, "host-done", 170f);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            yield return LeaveSession();
        }

        IEnumerator NibblerStruggleHost(AutoTest t)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;
            var sim = Sim;
            var crew = NibblerCrew.Instance;
            sim.HostSetSeaIntensity(0f);
            NibblerCrew.FastRest = false;
            crew.Seed = StruggleSeed;
            sim.HostReset();
            crew.HostSpawn(1, 1);
            t.StartCoroutine(KeepDry());
            player.TeleportToDeck(Dinghy.Spawn);
            yield return new WaitForSeconds(0.5f);
            Nibbler s = TheNibbler();
            t.Report("nibblerSpawned", s != null && crew.All.Count == 1);
            if (s == null) { Signal(t, "host-done"); yield break; }
            Signal(t, "ready", s.Prop.Id.ToString(CultureInfo.InvariantCulture));
            var changes = new List<HolderChange>();
            NetProp prop = s.Prop;
            Action<NetProp, int> onHolder = (p, h) => { if (p == prop) changes.Add(new HolderChange { Holder = h, At = Time.time, Wall = DateTime.UtcNow.Ticks }); };
            props.HolderChanged += onHolder;
            var walks = new List<float>();
            var windUps = new List<float>();
            Action<Nibbler> onPhase = x =>
            {
                if (x.Phase == NibblerPhase.Walking) walks.Add(Time.time);
                else if (x.Phase == NibblerPhase.WindUp) windUps.Add(Time.time);
            };
            s.PhaseChanged += onPhase;
            sim.HostCastOff();
            yield return new WaitForSeconds(0.5f);
            int me = session.LocalId;

            // 1. The host holds it until it breaks free.
            bool grabbed = false;
            yield return Grab(s.Prop, g => grabbed = g);
            float g1 = LastChangeTo(changes, me);
            player.TeleportToDeck(StruggleDeckSpot);
            player.LookAt(StruggleDeckLook);
            yield return AutoTest.UntilGameTime(() => s.Prop.Holder == -1, NibblerBrain.StruggleSeconds + 3f);
            float f1 = ChangeAfter(changes, -1, g1, out _);
            bool empty1 = carry.Held == null;
            t.Report("hostGrabbed", grabbed);
            t.Report("breakFreesAfterFirst", s.BreakFrees);
            t.Report("hostHandsEmptyAfterBreakFree", empty1);
            t.Report("heldBreaksFreeAtS", grabbed && f1 >= 0f && s.BreakFrees == 1 && empty1 ? f1 - g1 : float.NaN, 3.7f, 4.5f);

            // 2. Dazed: refused 0.3 s after, held 1.5 s after.
            while (Time.time < f1 + 0.3f) yield return null;
            bool dazedThen = s.Dazed, rayHit = AimAtNibbler(s);
            carry.TryGrab();
            bool refused = s.Prop.Holder == -1 && carry.Held == null;
            if (!refused) { carry.Drop(); yield return AutoTest.Until(() => s.Prop.Holder == -1, 2f); }
            while (Time.time < f1 + 1.5f) yield return null;
            bool laterHeld = false;
            for (float end = Time.time + 1f; Time.time < end && !laterHeld;)
            {
                AimAtNibbler(s);
                carry.TryGrab();
                laterHeld = s.Prop.Holder == me && carry.Held == s.Prop;
                if (!laterHeld) yield return null;
            }
            float g2 = laterHeld ? LastChangeTo(changes, me) : -1f;
            t.Report("dazedAtFirstTry", dazedThen);
            t.Report("dazedTryRayHit", rayHit);
            t.Report("laterGrabAfterBreakFreeS", g2 >= 0f ? g2 - f1 : float.NaN);
            t.Report("dazedCannotBeGrabbed", rayHit && refused && laterHeld && g2 - f1 >= 1.4f);

            // 3. The second hold: four seconds again, counted from its own grab.
            player.TeleportToDeck(StruggleDeckSpot);
            player.LookAt(StruggleDeckLook);
            if (laterHeld) yield return AutoTest.UntilGameTime(() => s.Prop.Holder == -1, NibblerBrain.StruggleSeconds + 3f);
            float f2 = laterHeld ? ChangeAfter(changes, -1, g2, out _) : -1f;
            t.Report("secondHoldAlsoFourSeconds", laterHeld && f2 >= 0f && s.BreakFrees == 2 ? f2 - g2 : float.NaN, 3.7f, 4.5f);

            // 4. The joiner holds it, timed here; its straight request in the dazed second is refused; then it rests short.
            float from = f2 >= 0f ? f2 : Time.time;
            while (Time.time < from + StunAndMargin) yield return null;
            int breaks0 = s.BreakFrees;
            Signal(t, "joiner-grab");
            yield return AutoTest.Until(() => s.Prop.Holder == joiner, 15f);
            float gJ = LastChangeTo(changes, joiner);
            player.TeleportToDeck(Dinghy.Spawn);
            yield return AutoTest.UntilGameTime(() => gJ >= 0f && s.Prop.Holder == -1, NibblerBrain.StruggleSeconds + 3f);
            float fJ = ChangeAfter(changes, -1, gJ, out long fJWall);
            Signal(t, "joiner-freed", fJWall.ToString(CultureInfo.InvariantCulture));
            t.Report("joinerHeldBreaksFreeAtS", fJ >= 0f && s.BreakFrees == breaks0 + 1 ? fJ - gJ : float.NaN, 3.7f, 4.6f);
            bool stayedFree = true;
            float dazedEnd = -1f;
            long dazedEndWall = 0;
            for (float end = Time.time + 3f; fJ >= 0f && Time.time < end;)
            {
                stayedFree &= s.Prop.Holder == -1;
                if (!s.Dazed) { dazedEnd = Time.time; dazedEndWall = DateTime.UtcNow.Ticks; break; }
                yield return null;
            }
            yield return WaitSignal(t, "requested", 3f);
            long asked = HasSignal(t, "requested") ? long.Parse(File.ReadAllText(SignalPath(t, "requested")), CultureInfo.InvariantCulture) : 0;
            // Room for the request to arrive, then the holder once more.
            yield return new WaitForSeconds(0.2f);
            stayedFree &= ChangeAfter(changes, joiner, fJ, out _) < 0f;
            t.Report("joinerDazedForS", dazedEnd >= 0f ? dazedEnd - fJ : float.NaN);
            t.Report("joinerRequestBeforeDazeEndS", asked > 0 && dazedEndWall > 0 ? (dazedEndWall - asked) / (float)TimeSpan.TicksPerSecond : float.NaN);
            t.Report("hostRefusesDazedGrab", fJ >= 0f && dazedEnd >= 0f && asked > 0 && asked < dazedEndWall && stayedFree);
            yield return AutoTest.UntilGameTime(() => WalkAfter(walks, fJ) >= 0f, LetGoWatchSeconds);
            float walkJ = fJ >= 0f ? WalkAfter(walks, fJ) : -1f;
            t.Report("restAfterBreakFreeS", walkJ >= 0f ? walkJ - fJ : float.NaN, 4.5f, 9.5f);

            // 5. Let go by the host at 2 s: dazed too, then the short rest (it follows any release).
            yield return Grab(s.Prop, g => grabbed = g);
            float g3 = LastChangeTo(changes, me);
            player.TeleportToDeck(StruggleDeckSpot);
            player.LookAt(StruggleDeckLook);
            while (grabbed && Time.time < g3 + 2f) yield return null;
            int breaks3 = s.BreakFrees;
            carry.Drop();
            float l3 = ChangeAfter(changes, -1, g3, out _);
            while (Time.time < l3 + 0.3f) yield return null;
            bool rayHit3 = AimAtNibbler(s);
            carry.TryGrab();
            bool refused3 = s.Prop.Holder == -1 && carry.Held == null;
            if (!refused3) { carry.Drop(); yield return AutoTest.Until(() => s.Prop.Holder == -1, 2f); }
            t.Report("letGoTryRayHit", rayHit3);
            t.Report("letGoIsDazedToo", grabbed && l3 >= 0f && rayHit3 && refused3 && s.BreakFrees == breaks3);
            player.TeleportToDeck(Dinghy.Spawn);
            yield return AutoTest.UntilGameTime(() => WalkAfter(walks, l3) >= 0f, LetGoWatchSeconds);
            float walk3 = WalkAfter(walks, l3);
            t.Report("letGoRestsShortToo", grabbed && walk3 >= 0f ? walk3 - l3 : float.NaN, 4.5f, 9.5f);

            // 5b. A measurement, no bound: grabbed the moment its wind-up starts and let go at once, how long until it winds
            // up again (how long a grab buys).
            bool caught = false;
            float windStart7 = -1f;
            for (float end = Time.time + 15f; Time.time < end && !caught;)
            {
                AimAtNibbler(s);
                if (s.Phase == NibblerPhase.WindUp && s.Prop.Holder == -1)
                {
                    windStart7 = s.PhaseSince;
                    carry.TryGrab();
                    caught = s.Prop.Holder == me && carry.Held == s.Prop;
                }
                if (!caught) yield return null;
            }
            float g7 = caught ? LastChangeTo(changes, me) : -1f;
            if (caught) { yield return null; carry.Drop(); }
            float l7 = caught ? ChangeAfter(changes, -1, g7, out _) : -1f;
            player.TeleportToDeck(Dinghy.Spawn);
            if (l7 >= 0f) yield return AutoTest.UntilGameTime(() => WalkAfter(windUps, l7) >= 0f, 32f);
            float w7 = WalkAfter(windUps, l7);
            t.Report("grabOnlyGrabbedIntoWindUpS", caught ? g7 - windStart7 : float.NaN);
            t.Report("grabOnlyDelayS", w7 >= 0f ? w7 - l7 : float.NaN);

            // 6. Thrown over the rail at 2 s: overboard as today, no break-free.
            yield return Grab(s.Prop, g => grabbed = g);
            float g4 = LastChangeTo(changes, me);
            player.TeleportToDeck(StruggleRailSpot);
            player.LookAt(StruggleRailLook);
            while (grabbed && Time.time < g4 + 2f) yield return null;
            int breaks4 = s.BreakFrees;
            carry.Throw();
            yield return AutoTest.Until(() => s.Phase == NibblerPhase.Overboard, 4f);
            bool over = grabbed && s.Phase == NibblerPhase.Overboard && s.Prop.Mode == PropMode.Floating && s.BreakFrees == breaks4;
            float overStart = s.PhaseSince;
            player.TeleportToDeck(Dinghy.Spawn);
            if (over) yield return AutoTest.UntilGameTime(() => s.Phase != NibblerPhase.Overboard, NibblerBrain.SwimBackSeconds + 6f);
            float swim4 = over && s.Phase == NibblerPhase.Hiding ? s.PhaseSince - overStart : float.NaN;
            t.Report("thrownAfterHeldS", g4 >= 0f ? overStart - g4 : float.NaN);
            t.Report("thrownSwimBackS", swim4);
            t.Report("thrownInsideFourSecondsGoesOverboard", over && s.Prop.Mode == PropMode.Free && swim4 >= 29f && swim4 <= 33f);

            // 7. Jammed into a leaking hole at 2 s: still jammed 6 s later, out at 20 s as today.
            const int j = 0;
            while (!SiteOf(j).Leaking && SiteOf(j).Fix == FixKind.None) sim.HostHit(j);
            yield return Grab(s.Prop, g => grabbed = g);
            float g5 = LastChangeTo(changes, me);
            yield return StandAt(j, WorkSpot[j]);
            while (grabbed && Time.time < g5 + 2f) { player.LookAt(SitePos(j)); yield return null; }
            carry.PressUse();
            yield return AutoTest.Until(() => s.Phase == NibblerPhase.Jammed, 2f);
            bool jammed = grabbed && s.Phase == NibblerPhase.Jammed && carry.Fixes.JammedPropAt(j) == s.Prop.Id;
            float jamAt = s.PhaseSince;
            player.TeleportToDeck(Dinghy.Spawn);
            while (jammed && Time.time < jamAt + 6f) yield return null;
            bool stillJammed = jammed && s.Phase == NibblerPhase.Jammed && s.Prop.Mode == PropMode.Jammed;
            if (jammed) yield return AutoTest.UntilGameTime(() => s.Phase != NibblerPhase.Jammed, NibblerBrain.JamSeconds + 4f);
            float pop = jammed && s.Phase == NibblerPhase.Hiding ? s.PhaseSince - jamAt : float.NaN;
            t.Report("jammedAfterHeldS", jammed && g5 >= 0f ? jamAt - g5 : float.NaN);
            t.Report("jammedStillAfter6s", stillJammed);
            t.Report("jamPoppedAfterS", pop);
            t.Report("jammedInsideFourSecondsStays", jammed && jamAt - g5 < NibblerBrain.StruggleSeconds && stillJammed && pop >= 19f && pop <= 21f);

            // 8. Held out over the sea from the rail until it breaks free: into the sea, and back after the swim.
            yield return AutoTest.Until(() => s.Phase == NibblerPhase.Hiding && s.Prop.Mode == PropMode.Free, 3f);
            yield return Grab(s.Prop, g => grabbed = g);
            float g6 = LastChangeTo(changes, me);
            player.TeleportToDeck(StruggleRailSpot);
            player.LookAt(StruggleRailLook);
            int breaks6 = s.BreakFrees;
            if (grabbed) yield return AutoTest.UntilGameTime(() => s.Prop.Holder == -1, NibblerBrain.StruggleSeconds + 3f);
            float f6 = grabbed ? ChangeAfter(changes, -1, g6, out _) : -1f;
            Vector3 freedAt = s.transform.position;
            if (f6 >= 0f) yield return AutoTest.Until(() => s.Prop.Mode == PropMode.Floating, 2.5f);
            float floatAt = s.Prop.Mode == PropMode.Floating ? Time.time : -1f;
            yield return AutoTest.Until(() => s.Phase == NibblerPhase.Overboard, 1f);
            bool sea = f6 >= 0f && floatAt >= 0f && floatAt - f6 <= 2f && s.Phase == NibblerPhase.Overboard && s.BreakFrees == breaks6 + 1;
            float overStart6 = s.PhaseSince;
            player.TeleportToDeck(Dinghy.Spawn);
            if (sea) yield return AutoTest.UntilGameTime(() => s.Phase != NibblerPhase.Overboard, NibblerBrain.SwimBackSeconds + 6f);
            float swim6 = sea && s.Phase == NibblerPhase.Hiding ? s.PhaseSince - overStart6 : float.NaN;
            Vector3 back = s.transform.position;
            Debug.Log("nibbler-struggle: broke free over the sea at " + freedAt + ", phase " + s.Phase + ", back at " + back);
            t.Report("seaBreakFreeAfterHeldS", f6 >= 0f ? f6 - g6 : float.NaN);
            t.Report("seaFloaterAfterBreakFreeS", f6 >= 0f && floatAt >= 0f ? floatAt - f6 : float.NaN);
            t.Report("seaSwimBackS", swim6);
            t.Report("brokeFreeOverTheSeaSwimsBack", sea && s.Prop.Mode == PropMode.Free && swim6 >= 29f && swim6 <= 33f
                && Dinghy.InFootprint(back) && back.y > 0f && back.y < 1f);

            props.HolderChanged -= onHolder;
            s.PhaseChanged -= onPhase;
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            crew.Seed = null;
            Signal(t, "host-done");
            yield return WaitForPlayerToLeave(joiner, 10f);
        }

        const float StunAndMargin = Nibbler.StunSeconds + 0.15f;
        // The short rest is 4 to 8 s after the dazed second; the wait is long enough to measure a full rest (16 to 24 s) too.
        const float LetGoWatchSeconds = 27f;

        // Host: stands about a metre from the Nibbler (toward the middle of the boat), looks at it; true when the grab ray from
        // the eye now hits its body first.
        bool AimAtNibbler(Nibbler s)
        {
            Vector3 at = s.Prop.Body.position;
            Vector3 flat = new Vector3(at.x, 0f, at.z);
            Vector3 stand = flat.sqrMagnitude > 0.04f ? flat - flat.normalized * 1f : flat + Vector3.back;
            player.TeleportToDeck(new Vector3(Mathf.Clamp(stand.x, -1.05f, 1.05f), 0.1f, Mathf.Clamp(stand.z, -2.5f, 2.5f)));
            player.LookAt(at);
            return Physics.Raycast(player.Eye, player.LookDirection, out RaycastHit hit, Carry.ReachM, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.rigidbody == s.Prop.Body;
        }

        // The time of the latest change of holder to `holder`, or -1.
        static float LastChangeTo(List<HolderChange> c, int holder)
        {
            for (int i = c.Count - 1; i >= 0; i--) if (c[i].Holder == holder) return c[i].At;
            return -1f;
        }

        // The first change of holder to `holder` after `after` (and its wall time), or -1.
        static float ChangeAfter(List<HolderChange> c, int holder, float after, out long wall)
        {
            wall = 0;
            if (after < 0f) return -1f;
            foreach (var x in c) if (x.Holder == holder && x.At > after) { wall = x.Wall; return x.At; }
            return -1f;
        }

        static float WalkAfter(List<float> walks, float after)
        {
            if (after < 0f) return -1f;
            foreach (float w in walks) if (w > after) return w;
            return -1f;
        }
    }
}
