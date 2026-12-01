using System;
using System.Collections;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // Hurt and the barrels, stage 2, task 4: E takes what is nearest the middle of the view (Carry.AimedUse), and holding E on
    // an out-cold crew member for two seconds brings them round (Carry's hold, CrewVitals' ReviveHoldMsg), in the dinghy scene,
    // paired. As out-cold: sea calm, under way, slosh off in both windows, no Nibblers, CrewVitals.Hurting on, and
    // CrewVitals.OutColdSeconds 60 so nobody wakes by the count (all put back). The bilge is kept dry except while the host fills
    // a bucket. Every "out cold" is HostHurt(player, 5); every hold is carry.PressUse() then carry.UseHeld = true after a LookAt,
    // as E pressed and held. "Looked at" is the point 0.3 m above the sleeper's feet. In order:
    //   P1  the joiner out cold on the centre line: from 1.5 m the host aims at it and is shown the prompt (aimsAtTheSleeper,
    //       the revive-prompt picture); from 2.4 m it is not a target, from 1.8 m it is (tooFarIsNotATarget).
    //   P2  the host holds E on it: awake with 2 after about two seconds (holdTwoSecondsWakes); the same look then aims at
    //       nothing (awakeSailorNotATarget).
    //   P3  out cold again: held 1.5 s, let go 1.5 s, still out cold; a fresh hold takes two seconds again (letGoEarlyDoesNotWake).
    //   P4  out cold again: held, then turned 90 degrees away with E still held: the hold ends (lookingAwayEndsTheHold).
    //   P5  still out cold: the host, holding a bucket with water in it, brings it round; the litres do not change
    //       (fullHandsCanRevive).
    //   P6  the host out cold, the joiner holds E on it (joinerRevivesTheHost).
    //   P7  the host out cold, the joiner 4.5 m away sends holds straight for 3 s: refused (hostRefusesAFarRevive).
    //   P8  both out cold, the joiner beside the host sends holds straight for 3 s: refused (aSleeperCannotRevive). A hull reset
    //       wakes both.
    //   P9  a leaking site and the out-cold joiner both in reach: looking at the site with a crate in hand E jams it; looking at
    //       the joiner, the joiner is the target (holeStillWinsWhenNearestTheMiddle).
    //   P10 nobody out cold: the joiner tapes the site, the host helps with empty hands; timed as fixes times tape
    //       (emptyHandsStillHelpAFix).
    sealed partial class FixScenarios
    {
        // A remote avatar's transform is its capsule centre, this far above the feet (PlayerSync.BodyHalfHeight).
        const float RevCentreAboveFeetM = 0.85f;
        const float RevAimAboveFeetM = 0.3f;   // the point E is aimed at on a sleeper (Carry.SailorAimAboveFeetM)
        static readonly Vector3 RevSleeper = new(0f, 0.1f, 0.4f);                                // the joiner's spot, P1 to P5 and P8
        static readonly Vector3 RevAt15 = new(0f, 0.1f, -1.1f), RevAt18 = new(0f, 0.1f, -1.4f), RevAt24 = new(0f, 0.1f, -2.0f);
        static readonly Vector3 RevHostSleeper = new(0f, 0.1f, 1.0f), RevJoinerBy = new(0f, 0.1f, -0.5f);   // P6: 1.5 m
        static readonly Vector3 RevHostFar = new(0f, 0.1f, 1.9f), RevJoinerFar = new(0f, 0.1f, -2.6f);      // P7: 4.5 m
        // P9: site 0 and the sleeper 15 degrees apart from the host's eye, each within 2 m of the host's feet.
        static readonly Vector3 RevSiteSleeper = new(-0.2f, 0.1f, 1.3f), RevSiteHost = new(0f, 0.1f, 0f);
        static readonly Vector3 RevHelpSpot = new(0.3f, 0.1f, 0.6f);                             // P10: 1.2 m from site 0
        const int RevSite = 0;
        const float RevMinS = 1.9f, RevMaxS = 2.7f, RevHostMaxS = 3.0f;

        bool reviveWet;   // while true the bilge is not kept dry (the bucket is being filled)

        IEnumerator ReviveRow(AutoTest t)
        {
            var vitals = CrewVitals.Instance;
            t.Report("hasVitals", vitals != null);
            if (vitals == null) yield break;
            float slosh = GameSettings.SloshExaggeration;   // put back afterwards, never saved
            bool hurting = CrewVitals.Hurting;
            float coldSeconds = CrewVitals.OutColdSeconds;
            GameSettings.SloshExaggeration = 0f;
            CrewVitals.Hurting = true;
            CrewVitals.OutColdSeconds = 60f;
            if (t.IsHost) yield return ReviveHost(t, vitals); else yield return ReviveJoiner(t, vitals);
            carry.UseHeld = false;
            player.MoveInput = Vector3.zero;
            CrewVitals.OutColdSeconds = coldSeconds;
            CrewVitals.Hurting = hurting;
            GameSettings.SloshExaggeration = slosh;
        }

        // Host: keeps the bilge empty unless reviveWet.
        IEnumerator ReviveKeepDry()
        {
            while (session.InSession)
            {
                if (!reviveWet) Sim.Hull.Bail(1000f);
                yield return null;
            }
        }

        // The point E is aimed at on a player as this window draws it; zero for one not drawn here.
        Vector3 RevAimPoint(int id)
        {
            Transform av = players.AvatarOf(id);
            return av != null ? av.position + Vector3.up * (RevAimAboveFeetM - RevCentreAboveFeetM) : Vector3.zero;
        }

        // Stands at spot (a teleport), lets the other window's record of this player catch up, and looks at the player's aim point.
        IEnumerator RevFace(Vector3 spot, int id)
        {
            player.MoveInput = Vector3.zero;
            player.TeleportToDeck(spot);
            yield return AutoTest.UntilGameTime(() => false, 0.5f);
            player.LookAt(RevAimPoint(id));
            yield return null;
            yield return null;
        }

        // Settle at p, again (up to three tries) while the player is not within 0.1 m of it: a teleport into something this window
        // has not yet removed (a prop the host's reset took away) is pushed out of it.
        IEnumerator RevSettle(Vector3 p)
        {
            for (int i = 0; i < 3; i++)
            {
                yield return Settle(p);
                if (Horizontal(player.transform.position - p) <= 0.1f) yield break;
                Debug.Log("FixScenarios: revive settle at " + p + " ended at " + player.transform.position + ", again");
            }
        }

        static bool RevInRange(float s, float max) => s >= RevMinS && s <= max;

        // Joiner: sends a hold on the target straight to the host at 10 Hz for seconds.
        IEnumerator RevSendHolds(int target, float seconds)
        {
            for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end;)
            {
                session.ToHost(new ReviveHoldMsg { Target = target, Holding = true }, false);
                yield return new WaitForSeconds(0.1f);
            }
        }

        float RevDistance(int a, int b) =>
            players.TryGetLastState(a, out Vector3 pa, out _, out _) && players.TryGetLastState(b, out Vector3 pb, out _, out _)
                ? Vector3.Distance(pa, pb) : float.NaN;

        // ---- host ------------------------------------------------------------------------------

        IEnumerator ReviveHost(AutoTest t, CrewVitals vitals)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;
            const int host = NetSession.HostId;
            var sim = Sim;
            var crew = NibblerCrew.Instance;
            sim.HostSetSeaIntensity(0f);
            NibblerCrew.FastRest = false;
            sim.HostReset();
            if (crew != null) crew.HostSpawn(0);
            reviveWet = false;
            t.StartCoroutine(ReviveKeepDry());
            sim.HostCastOff();

            float jWokeAt = -1f, hWokeAt = -1f;
            Action<int, bool> onCold = (p, cold) =>
            {
                if (cold) return;
                if (p == joiner) jWokeAt = Time.time;
                else if (p == host) hWokeAt = Time.time;
            };
            vitals.OutColdChanged += onCold;
            Signal(t, "ready");

            // ---- P1: aimed at, and too far ----------------------------------------------------------
            yield return WaitSignal(t, "j-at-sleeper", 60f);
            yield return new WaitForSeconds(0.4f);
            bool cold1 = vitals.HostHurt(joiner, 5);
            yield return RevFace(RevAt15, joiner);
            Carry.UseKind kind = carry.AimedUse(out int id);
            string prompt = carry.Prompt;
            Vector3 seenAt = RevAimPoint(joiner);
            t.Report("sleeperSeenX", seenAt.x);
            t.Report("sleeperSeenZ", seenAt.z);
            t.Report("aimKind", (int)kind);
            t.Report("aimId", id);
            t.Report("aimsAtTheSleeper", cold1 && kind == Carry.UseKind.Sailor && id == joiner && prompt == Copy.BringRound);
            yield return t.Shot("revive-prompt");

            yield return RevFace(RevAt24, joiner);
            Carry.UseKind far = carry.AimedUse(out _);
            float farM = Vector3.Distance(player.transform.position, RevAimPoint(joiner));
            yield return RevFace(RevAt18, joiner);
            Carry.UseKind near = carry.AimedUse(out int nearId);
            float nearM = Vector3.Distance(player.transform.position, RevAimPoint(joiner));
            t.Report("farKind", (int)far);
            t.Report("farReachM", farM);
            t.Report("nearKind", (int)near);
            t.Report("nearReachM", nearM);
            t.Report("tooFarIsNotATarget", cold1 && far == Carry.UseKind.None && near == Carry.UseKind.Sailor && nearId == joiner);

            // ---- P2: held two seconds, awake ---------------------------------------------------------
            yield return RevFace(RevAt15, joiner);
            int revives0 = vitals.HostRevives;
            jWokeAt = -1f;
            carry.PressUse();
            carry.UseHeld = true;
            float heldAt = Time.time;
            Signal(t, "hold1");
            yield return AutoTest.UntilGameTime(() => jWokeAt > 0f, 6f);   // long enough to measure a wrong hold time
            float took = jWokeAt > 0f ? jWokeAt - heldAt : float.NaN;
            int wokeHealth = vitals.HealthOf(joiner);
            int revivesBy = vitals.HostRevives - revives0;
            bool revivingWhileHeld = carry.RevivingPlayer == joiner || jWokeAt > 0f;
            yield return null;
            player.LookAt(RevAimPoint(joiner));   // the same look, now at an awake sailor
            yield return null;
            Carry.UseKind awakeKind = carry.AimedUse(out _);
            carry.UseHeld = false;
            t.Report("hostReviveS", took);
            t.Report("revivedHealth", wokeHealth);
            t.Report("hostRevivesBy", revivesBy);
            t.Report("holdTwoSecondsWakes", revivingWhileHeld && RevInRange(took, RevMaxS) && wokeHealth == 2 && revivesBy == 1);
            t.Report("awakeKind", (int)awakeKind);
            t.Report("awakeSailorNotATarget", jWokeAt > 0f && !vitals.IsOutCold(joiner) && awakeKind == Carry.UseKind.None);
            yield return AutoTest.UntilGameTime(() => Time.time >= jWokeAt + 3.3f, 5f);   // past the safe time

            // ---- P3: let go early, then a fresh hold -------------------------------------------------
            bool cold3 = vitals.HostHurt(joiner, 5);
            yield return RevFace(RevAt15, joiner);
            carry.PressUse();
            carry.UseHeld = true;
            // 1.5 s, not 1: a hold left counting after a let-go would still be under the silence timeout (1 s after the last
            // request) at 2 s, so an ignored let-go wakes the sleeper and fails the key.
            yield return AutoTest.UntilGameTime(() => false, 1.5f);
            carry.UseHeld = false;
            yield return AutoTest.UntilGameTime(() => false, 1.5f);
            bool stillCold3 = vitals.IsOutCold(joiner);
            Signal(t, "p3-check");
            yield return WaitSignal(t, "p3-checked", 10f);
            jWokeAt = -1f;
            player.LookAt(RevAimPoint(joiner));
            yield return null;
            carry.PressUse();
            carry.UseHeld = true;
            heldAt = Time.time;
            Signal(t, "p3-fresh");
            yield return AutoTest.UntilGameTime(() => jWokeAt > 0f, 6f);
            carry.UseHeld = false;
            float took3 = jWokeAt > 0f ? jWokeAt - heldAt : float.NaN;
            t.Report("letGoStillCold", stillCold3);
            t.Report("freshHoldS", took3);
            t.Report("letGoEarlyDoesNotWake", cold3 && stillCold3 && RevInRange(took3, RevMaxS) && SignalText(t, "p3-checked") == "1");
            yield return AutoTest.UntilGameTime(() => Time.time >= jWokeAt + 3.3f, 5f);

            // ---- P4: looking away ends the hold ------------------------------------------------------
            bool cold4 = vitals.HostHurt(joiner, 5);
            yield return RevFace(RevAt15, joiner);
            carry.PressUse();
            carry.UseHeld = true;
            yield return AutoTest.UntilGameTime(() => false, 0.5f);
            bool revivingBefore = carry.RevivingPlayer == joiner;
            player.Yaw += 90f;
            yield return AutoTest.UntilGameTime(() => false, 1.5f);
            int revivingAway = carry.RevivingPlayer;
            bool stillCold4 = vitals.IsOutCold(joiner);
            carry.UseHeld = false;
            t.Report("revivingBeforeTurn", revivingBefore);
            t.Report("revivingAfterTurn", revivingAway);
            t.Report("lookingAwayEndsTheHold", cold4 && revivingBefore && revivingAway == -1 && stillCold4);

            // ---- P5: a bucket of water in hand -------------------------------------------------------
            NetProp bucket = BucketProp(0);
            bool grabbed = false;
            yield return Grab(bucket, g => grabbed = g);
            reviveWet = true;
            sim.HostAddWater(0.25f * HullModel.CapacityLitres);
            BailAim(BailHostSpot, HostDipYaw, DipPitch);
            yield return BailWaitAt(bucket, p => Dinghy.InFootprint(p) && InBilge(bucket));
            carry.PressUse();
            yield return AutoTest.Until(() => bucket != null && bucket.Bucket.Litres > 0f, 3f);
            sim.HostBail(HullModel.CapacityLitres);
            reviveWet = false;
            float litres0 = bucket != null ? bucket.Bucket.Litres : 0f;
            yield return RevFace(RevAt15, joiner);
            Carry.UseKind bucketKind = carry.AimedUse(out _);
            jWokeAt = -1f;
            bool coldStill5 = vitals.IsOutCold(joiner);
            carry.PressUse();
            carry.UseHeld = true;
            Signal(t, "p5-hold");
            yield return AutoTest.UntilGameTime(() => jWokeAt > 0f, 6f);
            carry.UseHeld = false;
            yield return AutoTest.Until(() => false, 0.3f);
            float litres1 = bucket != null ? bucket.Bucket.Litres : -1f;
            t.Report("bucketGrabbed", grabbed);
            t.Report("bucketKind", (int)bucketKind);
            t.Report("bucketLitresBefore", litres0);
            t.Report("bucketLitresAfter", litres1);
            t.Report("fullHandsCanRevive", grabbed && coldStill5 && bucketKind == Carry.UseKind.Sailor && jWokeAt > 0f && litres0 > 0f
                && Mathf.Abs(litres1 - litres0) < 1e-4f && carry.Held == bucket);
            Signal(t, "p5-done");
            // Set the bucket down to starboard, out of the way.
            player.Yaw = 90f;
            player.Pitch = 30f;
            yield return null;
            carry.Drop();
            yield return new WaitForSeconds(0.3f);

            // ---- P6: the joiner brings the host round ------------------------------------------------
            player.TeleportToDeck(RevHostSleeper);
            player.Yaw = 180f;
            player.Pitch = 0f;
            Signal(t, "p6-stand");
            yield return WaitSignal(t, "p6-ready", 20f);
            yield return new WaitForSeconds(0.4f);
            int revives6 = vitals.HostRevives;
            hWokeAt = -1f;
            bool cold6 = vitals.HostHurt(host, 5);
            Signal(t, "p6-cold");
            yield return WaitSignal(t, "p6-hold", 10f);
            heldAt = Time.time;
            yield return AutoTest.UntilGameTime(() => hWokeAt > 0f, 6f);
            float took6 = hWokeAt > 0f ? hWokeAt - heldAt : float.NaN;
            t.Report("hostWokeAfterJoinerHoldS", took6);
            t.Report("joinerRevivesTheHost", cold6 && RevInRange(took6, RevHostMaxS) && vitals.HealthOf(host) == 2
                && vitals.HostRevives == revives6 + 1);
            yield return WaitSignal(t, "p6-done", 10f);
            yield return AutoTest.UntilGameTime(() => Time.time >= hWokeAt + 3.3f, 5f);

            // ---- P7: a far hold sent straight is refused ---------------------------------------------
            player.TeleportToDeck(RevHostFar);
            Signal(t, "p7-stand");
            yield return WaitSignal(t, "p7-ready", 20f);
            yield return new WaitForSeconds(0.4f);
            float farApart = RevDistance(host, joiner);
            bool cold7 = vitals.HostHurt(host, 5);
            Signal(t, "p7-send");
            yield return WaitSignal(t, "p7-sent", 10f);
            yield return AutoTest.Until(() => false, 0.3f);
            t.Report("farReviveApartM", farApart);
            t.Report("hostRefusesAFarRevive", cold7 && farApart > UseRules.HostReachM && vitals.IsOutCold(host));

            // ---- P8: a sleeper's hold sent straight is refused ---------------------------------------
            Signal(t, "p8-stand");
            yield return WaitSignal(t, "p8-ready", 20f);
            yield return new WaitForSeconds(0.4f);
            float nearApart = RevDistance(host, joiner);
            bool cold8 = vitals.HostHurt(joiner, 5);
            Signal(t, "p8-send");
            yield return WaitSignal(t, "p8-sent", 10f);
            yield return AutoTest.Until(() => false, 0.3f);
            t.Report("sleeperReviveApartM", nearApart);
            t.Report("aSleeperCannotRevive", cold8 && nearApart <= UseRules.HostReachM && vitals.IsOutCold(host) && vitals.IsOutCold(joiner));
            // A hull reset wakes both; then under way again.
            sim.HostReset();
            if (crew != null) crew.HostSpawn(0);
            sim.HostCastOff();
            yield return AutoTest.Until(() => !vitals.IsOutCold(host) && !vitals.IsOutCold(joiner), 2f);

            // ---- P9: a leaking site nearer the middle wins -------------------------------------------
            sim.HostHit(RevSite);
            sim.HostHit(RevSite);
            Signal(t, "p9-stand");
            yield return WaitSignal(t, "p9-ready", 20f);
            yield return new WaitForSeconds(0.4f);
            bool cold9 = vitals.HostHurt(joiner, 5);
            NetProp crate = Crate(0);
            yield return Grab(crate, g => grabbed = g);
            yield return StandAt(RevSite, RevSiteHost);
            yield return AutoTest.UntilGameTime(() => false, 0.5f);
            player.LookAt(SitePos(RevSite));
            yield return null;
            yield return null;
            Carry.UseKind siteKind = carry.AimedUse(out int siteId);
            bool sleeperInReach = UseRules.InView(player.transform.position, player.Eye, player.LookDirection, RevAimPoint(joiner),
                UseRules.SailorReachM, UseRules.ConeDeg);
            carry.PressUse();
            yield return AutoTest.Until(() => SiteOf(RevSite).Fix == FixKind.Jam, 2f);
            bool jammed = SiteOf(RevSite).Fix == FixKind.Jam && crate != null && carry.Fixes.JammedPropAt(RevSite) == crate.Id;
            player.LookAt(RevAimPoint(joiner));
            yield return null;
            yield return null;
            Carry.UseKind sleeperKind = carry.AimedUse(out int sleeperId);
            t.Report("siteKind", (int)siteKind);
            t.Report("sleeperAlsoInView", sleeperInReach);
            t.Report("crateJammedBySite", jammed);
            t.Report("sleeperKind", (int)sleeperKind);
            t.Report("holeStillWinsWhenNearestTheMiddle", cold9 && grabbed && sleeperInReach && siteKind == Carry.UseKind.Site && siteId == RevSite
                && jammed && sleeperKind == Carry.UseKind.Sailor && sleeperId == joiner);

            // ---- P10: nobody out cold, empty hands help a fix ----------------------------------------
            sim.HostReset();
            if (crew != null) crew.HostSpawn(0);
            sim.HostCastOff();
            sim.HostHit(RevSite);
            sim.HostHit(RevSite);
            yield return AutoTest.Until(() => !vitals.IsOutCold(joiner), 2f);
            Signal(t, "p10-stand");
            yield return WaitSignal(t, "p10-ready", 40f);
            yield return StandAt(RevSite, RevHelpSpot);
            yield return null;
            Carry.UseKind helpKind = carry.AimedUse(out int helpSite);
            bool nobodyCold = vitals.Sleepers.Count == 0;
            carry.PressUse();
            carry.UseHeld = true;
            Signal(t, "p10-help");
            yield return AutoTest.Until(() => sim.FixerOf(RevSite) != -1, 10f);
            bool joinerFixing = sim.FixerOf(RevSite) == joiner;
            float tapeStart = Time.time;
            bool helping = true;
            for (float end = Time.realtimeSinceStartup + 5f; Time.realtimeSinceStartup < end && SiteOf(RevSite).Fix != FixKind.Tape && sim.FixerOf(RevSite) != -1;)
            {
                helping &= carry.HoldingSite == RevSite && carry.RevivingPlayer == -1;
                yield return null;
            }
            carry.UseHeld = false;
            float helpedTape = SiteOf(RevSite).Fix == FixKind.Tape ? Time.time - tapeStart : float.NaN;
            t.Report("helpKind", (int)helpKind);
            t.Report("helpedTapeSeconds", helpedTape);
            t.Report("hostHeldTheSiteThroughout", helping);
            t.Report("emptyHandsStillHelpAFix", nobodyCold && helpKind == Carry.UseKind.Site && helpSite == RevSite && joinerFixing && helping
                && helpedTape >= 1.8f && helpedTape <= 2.4f);

            t.Report("hostRevivesTotal", vitals.HostRevives);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            vitals.OutColdChanged -= onCold;
            yield return WaitSignal(t, "joiner-done", 20f);
            yield return WaitForPlayerToLeave(joiner, 10f);
        }

        // ---- joiner ----------------------------------------------------------------------------

        IEnumerator ReviveJoiner(AutoTest t, CrewVitals vitals)
        {
            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) yield break;
            int me = session.LocalId;
            const int host = NetSession.HostId;
            float wokeAt = -1f;
            Action<int, bool> onCold = (p, cold) => { if (p == me && !cold) wokeAt = Time.time; };
            vitals.OutColdChanged += onCold;
            yield return WaitSignal(t, "ready", 60f);

            // ---- P1, P2 ------------------------------------------------------------------------------
            yield return RevSettle(RevSleeper);
            wokeAt = -1f;
            Signal(t, "j-at-sleeper");
            yield return WaitSignal(t, "hold1", 60f);
            t.Report("sleeperOwnX", player.transform.position.x);
            t.Report("sleeperOwnZ", player.transform.position.z);
            float t0 = Time.time;
            yield return AutoTest.UntilGameTime(() => wokeAt > 0f, 6f);
            float took = wokeAt > 0f ? wokeAt - t0 : float.NaN;
            t.Report("joinerReviveS", took);
            t.Report("holdTwoSecondsWakes", RevInRange(took, RevMaxS) && vitals.HealthOf(me) == 2 && !player.OutCold);

            // ---- P3 ----------------------------------------------------------------------------------
            wokeAt = -1f;
            yield return WaitSignal(t, "p3-check", 40f);
            bool stillCold = vitals.IsOutCold(me) && player.OutCold;
            Signal(t, "p3-checked", stillCold ? "1" : "0");
            yield return WaitSignal(t, "p3-fresh", 10f);
            t0 = Time.time;
            yield return AutoTest.UntilGameTime(() => wokeAt > 0f, 6f);
            float took3 = wokeAt > 0f ? wokeAt - t0 : float.NaN;
            t.Report("joinerFreshHoldS", took3);
            t.Report("letGoEarlyDoesNotWake", stillCold && RevInRange(took3, RevMaxS));

            // ---- P5 (P4 leaves this player out cold) -------------------------------------------------
            wokeAt = -1f;
            yield return WaitSignal(t, "p5-hold", 90f);
            NetProp bucket = BucketProp(0);
            float l0 = bucket != null ? bucket.Bucket.Litres : 0f;
            yield return AutoTest.UntilGameTime(() => wokeAt > 0f, 6f);
            yield return AutoTest.Until(() => false, 0.3f);
            float l1 = bucket != null ? bucket.Bucket.Litres : -1f;
            t.Report("joinerBucketLitresBefore", l0);
            t.Report("joinerBucketLitresAfter", l1);
            t.Report("fullHandsCanRevive", wokeAt > 0f && l0 > 0f && Mathf.Abs(l1 - l0) < 1e-4f);
            yield return WaitSignal(t, "p5-done", 10f);

            // ---- P6: this player brings the host round -----------------------------------------------
            yield return WaitSignal(t, "p6-stand", 30f);
            yield return RevSettle(RevJoinerBy);
            Signal(t, "p6-ready");
            yield return WaitSignal(t, "p6-cold", 20f);
            yield return AutoTest.Until(() => vitals.IsOutCold(host), 2f);
            yield return RevFace(RevJoinerBy, host);
            Carry.UseKind kind = carry.AimedUse(out int id);
            carry.PressUse();
            carry.UseHeld = true;
            Signal(t, "p6-hold");
            t0 = Time.time;
            yield return AutoTest.UntilGameTime(() => !vitals.IsOutCold(host), 6f);
            carry.UseHeld = false;
            float took6 = !vitals.IsOutCold(host) ? Time.time - t0 : float.NaN;
            t.Report("joinerAimKindAtHost", (int)kind);
            t.Report("joinerSawHostWakeS", took6);
            t.Report("joinerRevivesTheHost", kind == Carry.UseKind.Sailor && id == host && RevInRange(took6, RevHostMaxS));
            Signal(t, "p6-done");

            // ---- P7: far, straight to the host -------------------------------------------------------
            yield return WaitSignal(t, "p7-stand", 30f);
            yield return RevSettle(RevJoinerFar);
            Signal(t, "p7-ready");
            yield return WaitSignal(t, "p7-send", 20f);
            yield return RevSendHolds(host, 3f);
            Signal(t, "p7-sent");

            // ---- P8: out cold, straight to the host --------------------------------------------------
            yield return WaitSignal(t, "p8-stand", 20f);
            yield return RevSettle(RevSleeper);
            Signal(t, "p8-ready");
            yield return WaitSignal(t, "p8-send", 20f);
            yield return AutoTest.Until(() => vitals.IsOutCold(me), 2f);
            yield return RevSendHolds(host, 3f);
            Signal(t, "p8-sent");

            // ---- P9: lie by the leaking site ---------------------------------------------------------
            yield return WaitSignal(t, "p9-stand", 30f);
            yield return AutoTest.Until(() => !player.OutCold, 3f);
            yield return RevSettle(RevSiteSleeper);
            Signal(t, "p9-ready");

            // ---- P10: tape the site, the host helping ------------------------------------------------
            yield return WaitSignal(t, "p10-stand", 60f);
            yield return AutoTest.Until(() => !player.OutCold && SiteOf(RevSite).Leaking, 5f);
            NetProp tape = Tool(ToolKind.TapeRoll, 0);
            bool grabbed = false;
            yield return Grab(tape, g => grabbed = g);
            yield return StandAt(RevSite, WorkSpot[RevSite]);
            Signal(t, "p10-ready");
            yield return WaitSignal(t, "p10-help", 30f);
            yield return null;
            carry.UseHeld = true;
            float started = Time.realtimeSinceStartup;
            yield return AutoTest.Until(() => SiteOf(RevSite).Fix == FixKind.Tape, 6f);
            carry.UseHeld = false;
            float saw = SiteOf(RevSite).Fix == FixKind.Tape ? Time.realtimeSinceStartup - started : float.NaN;
            t.Report("joinerSawTapeSeconds", saw);
            t.Report("emptyHandsStillHelpAFix", grabbed && SiteOf(RevSite).Fix == FixKind.Tape);

            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            vitals.OutColdChanged -= onCold;
            Signal(t, "joiner-done");
            yield return LeaveSession();
        }
    }
}
