using System;
using System.Collections;
using System.Globalization;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // Hurt and the barrels, stage 2, task 8: what brings a bite on, in the dinghy scene, paired. Sea calm, bilge kept dry, slosh off
    // in both windows, one Nibbler on voyage one, seed 11, fast rests except where a rest is measured (nobodyToLungeAt and the
    // throw loop); NibblerCrew.Biting and CrewVitals.Hurting on for the row (all put back). "Thrown over" is
    // FloaterSync.HostPutInSea and "hooked back" FloaterSync.HostReturnAboard to a named spot (the quick roads); a jam is the host
    // grabbing the Nibbler (or a barrel) and pressing Use on a leaking site, as the nibbler row does. In order:
    //   DOCK  before cast-off: jammed and pulled out by the host, then jammed and popped (HostPopJam): no anger (atTheDockNoAnger).
    //   OFF   Biting off: hooked back it hides, no lunge; the host holds it 4 s, it breaks free, no health lost (withBitingOffAsBefore).
    //   HB    hooked back near the joiner (the host farther): an angry lunge at the joiner, in both windows
    //         (hookedBackComesBackAngry); the joiner stands still and is bitten (theAngryBiteLands).
    //   SW    thrown over and left: back up the ladder 29 to 33 s later, angry (swumBackComesBackAngry). Meanwhile (the Nibbler in
    //         the sea) a barrel jammed by the host is pulled out by the joiner: nobody bitten (aCratePulledOutBitesNobody).
    //   POP   jammed and left: out 19.5 to 21.5 s later, angry (poppedOutComesBackAngry).
    //   HIT   jammed, then sim.HostHit until the jam goes: angry (knockedOutByAHitComesBackAngry).
    //   SQZ   jammed in site 0 with an arm visit started at place 0: after the first squeeze, angry (theSqueezeKnocksItOutAngry).
    //   PULL  jammed by the host, pulled out by the joiner with E: bitten at once, dazed, then hiding (pulledOutBitesTheHandAtOnce).
    //   ST    the joiner holds it 4 s: bitten as it breaks free (struggleBitesTheHolder).
    //   TH    the joiner holds it 3 s and drops it: no bite (thrownInTimeNoBite).
    //   OC    the joiner at 1 health holds it 4 s: out cold; the Nibbler takes the short rest, no lunge (aBiteCanPutYouOutCold).
    //   NB    both in the sea as it lands from a hook-back: hiding, not angry, next walk 3.9 to 8.6 s later (nobodyToLungeAtTakesTheShortRest).
    //   LOOP  thrown over, hooked back, the lunge punched, three times with real rests: the seconds between its hull punches and
    //         the health lost (throwLoopNowCostsS, a measurement).
    //   RT    thrown over by hand, swum back, the angry lunge punched, grabbed in the short rest and thrown again, twice round
    //         (the reThrow measurements, BiteScenarios.ReThrow.cs).
    sealed partial class FixScenarios
    {
        const int BrJamSite = 1, BrSqueezeSite = 0, BrArmPlace = 0;
        static readonly Vector3 BrSeaAt = new(-2.3f, 0f, -1.4f);              // where it is put over the side
        static readonly Vector3 BrJoinerFar = BiteDeck(-1.0f, 1.7f);
        static readonly Vector3 BrHostAway = BiteDeck(1.0f, 1.5f);
        static readonly Vector3 BrHbJ = BiteDeck(0f, 1.0f), BrHbLand = BiteN(0f, -1.4f);
        static readonly Vector3 BrSqzH = BiteDeck(0.75f, -0.9f), BrSqzJ = BiteDeck(-1.05f, -2.5f);
        static readonly Vector3 BrNbLand = BiteN(0f, -0.5f), BrNbBackH = BiteDeck(0f, -2.0f);
        static readonly Vector3 BrLoopH = BiteDeck(0f, 1.0f), BrLoopJ = BiteDeck(-0.6f, -2.45f), BrLoopLand = BiteN(0f, -0.5f);
        const int BrLoops = 3;

        IEnumerator BitesRow(AutoTest t)
        {
            var vitals = CrewVitals.Instance;
            var crew = NibblerCrew.Instance;
            t.Report("hasCrew", vitals != null && crew != null && Fists.Local != null && ArmCrew.Instance != null);
            if (vitals == null || crew == null || Fists.Local == null || ArmCrew.Instance == null) yield break;
            float slosh = GameSettings.SloshExaggeration;   // put back afterwards, never saved
            bool hurting = CrewVitals.Hurting, biting = NibblerCrew.Biting, fast = NibblerCrew.FastRest;
            float coldSeconds = CrewVitals.OutColdSeconds, struggle = NibblerCrew.StruggleSeconds;
            GameSettings.SloshExaggeration = 0f;
            CrewVitals.Hurting = true;
            NibblerCrew.Biting = true;
            NibblerCrew.StruggleSeconds = NibblerBrain.StruggleSeconds;
            if (t.IsHost) yield return BrHost(t, vitals, crew); else yield return BrJoiner(t, vitals, crew);
            player.MoveInput = Vector3.zero;
            NibblerCrew.StruggleSeconds = struggle;
            NibblerCrew.FastRest = fast;
            CrewVitals.OutColdSeconds = coldSeconds;
            NibblerCrew.Biting = biting;
            CrewVitals.Hurting = hurting;
            GameSettings.SloshExaggeration = slosh;
        }

        // Host: until the Nibbler lies free on deck and can be grabbed (not lunging, growling or dazed), at most `seconds`.
        static IEnumerator BrSettle(Nibbler s, float seconds) => AutoTest.UntilGameTime(() =>
            s.Prop.Mode == PropMode.Free && s.Prop.Holder == -1 && !s.Dazed && s.Phase != NibblerPhase.Lunging
            && s.Phase != NibblerPhase.Growling && s.Phase != NibblerPhase.Held && Dinghy.InFootprint(s.Prop.Body.position), seconds);

        // Host: opens the site if it is not leaking, puts the prop down beside the site's work spot, grabs it, walks to the work
        // spot and presses Use: jammed. done(true) once the site holds it.
        IEnumerator BrJam(NetProp p, int site, Action<bool> done)
        {
            var sim = Sim;
            for (int i = 0; i < 6 && !SiteOf(site).Leaking; i++) sim.HostHit(site);
            Vector3 spot = WorkSpot[site];
            float y = NibblerCrew.IsNibblerId(p.Id) ? BiteY : 0.35f;
            PutDown(p, new Vector3(spot.x, y, spot.z + (SitePos(site).z < spot.z ? 0.6f : -0.6f)));
            yield return new WaitForFixedUpdate();
            bool grabbed = false;
            yield return Grab(p, g => grabbed = g);
            if (grabbed)
            {
                yield return StandAt(site, spot);
                yield return null;
                carry.PressUse();
            }
            yield return AutoTest.Until(() => p.Mode == PropMode.Jammed, 2f);
            done(grabbed && p.Mode == PropMode.Jammed && NibblerCrew.Instance.Fixes.JammedPropAt(site) == p.Id);
        }

        // Host: over the side, then (unless leave) hooked back to `land` once it is Overboard; done(the Time.time of the hook).
        IEnumerator BrOverAndBack(Nibbler s, Vector3 land, bool leave, Action<float> done)
        {
            var floaters = NibblerCrew.Instance.Floaters;
            floaters.HostPutInSea(s.Prop, BrSeaAt);
            yield return AutoTest.UntilGameTime(() => s.Phase == NibblerPhase.Overboard, 1f);
            if (leave) { done(Time.time); yield break; }
            floaters.HostReturnAboard(s.Prop, land);
            done(Time.time);
        }

        // ---- host ------------------------------------------------------------------------------

        IEnumerator BrHost(AutoTest t, CrewVitals vitals, NibblerCrew crew)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;
            const int host = NetSession.HostId;
            var sim = Sim;
            var fists = Fists.Local;
            var fixes = crew.Fixes;
            sim.HostSetSeaIntensity(0f);
            NibblerCrew.FastRest = true;
            crew.Seed = BiteSeed;
            sim.HostReset();
            crew.HostSpawn(1, 1);
            t.StartCoroutine(KeepDry());
            ResetLoose();
            vitals.HostBeginVoyage();
            player.TeleportToDeck(BrHostAway);
            yield return UntilLooseStill(2f);
            Nibbler s = TheNibbler();
            t.Report("nibblerSpawned", s != null && crew.All.Count == 1);
            if (s == null) { Signal(t, "host-done"); yield break; }
            BiteWatchHost(s);
            Signal(t, "ready", s.Prop.Id.ToString(CultureInfo.InvariantCulture));
            yield return BiteJoinerTo(t, "j-far", BrJoinerFar);
            int pulledProp = -1, pulledBy = -1;
            float pulledAt = -1f;
            Action<int, int, int> onPulled = (site, prop, who) => { pulledProp = prop; pulledBy = who; pulledAt = Time.time; };
            fixes.JamPulled += onPulled;
            bool jammed = false;
            Action<bool> jamDone = j => jammed = j;
            float hookAt = 0f;
            Action<float> hooked = a => hookAt = a;

            // ---- DOCK: before cast-off, pulled out and popped: no anger ---------------------------------
            yield return BrSettle(s, 5f);
            int angryDock = s.AngryReturns, handDock = s.HandBites;
            yield return BrJam(s.Prop, BrJamSite, jamDone);
            bool jamDock1 = jammed;
            yield return null;
            carry.PressUse();   // empty hands, still looking at the site: pulled out
            yield return AutoTest.UntilGameTime(() => fixes.JammedPropAt(BrJamSite) == -1, 2f);
            yield return AutoTest.UntilGameTime(() => s.Phase == NibblerPhase.Hiding, 1f);
            bool pulledDock = jamDock1 && pulledProp == s.Prop.Id && s.Phase == NibblerPhase.Hiding && !s.Angry;
            yield return AutoTest.UntilGameTime(() => false, 0.3f);
            yield return BrSettle(s, 5f);
            yield return BrJam(s.Prop, BrJamSite, jamDone);
            bool jamDock2 = jammed;
            bool poppedDockCall = fixes.HostPopJam(BrJamSite);
            yield return AutoTest.UntilGameTime(() => s.Phase != NibblerPhase.Jammed, 1f);
            yield return AutoTest.UntilGameTime(() => false, 0.2f);
            bool poppedDock = jamDock2 && poppedDockCall && s.Phase == NibblerPhase.Hiding && !s.Angry;
            t.Report("dockAngryReturns", s.AngryReturns - angryDock);
            t.Report("dockHandBites", s.HandBites - handDock);
            t.Report("atTheDockNoAnger", pulledDock && poppedDock && s.AngryReturns == angryDock && s.HandBites == handDock && !sim.Sailing);

            sim.HostCastOff();
            vitals.HostBeginVoyage();
            ResetLoose();
            yield return BiteHostTo(BrHostAway);

            // ---- OFF: Biting off: as before ------------------------------------------------------------
            yield return BrSettle(s, 5f);
            NibblerCrew.Biting = false;
            int lungesOff = s.Lunges, angryOff = s.AngryReturns, strugOff = s.StruggleBites, freesOff = s.BreakFrees, hHealthOff = vitals.HealthOf(host);
            yield return BrOverAndBack(s, BrHbLand, false, hooked);
            float hookOff = hookAt;
            yield return AutoTest.UntilGameTime(() => BiteFirst(NibblerPhase.Overboard, hookOff - 1f, leaving: true) != null, 3f);
            BiteMark? landOff = BiteFirst(NibblerPhase.Overboard, hookOff - 1f, leaving: true);
            bool hidOff = landOff.HasValue && landOff.Value.To == NibblerPhase.Hiding;
            yield return AutoTest.UntilGameTime(() => false, 0.3f);
            bool noLungeOff = s.Lunges == lungesOff && s.AngryReturns == angryOff && !BiteAnyAfter(NibblerPhase.Lunging, hookOff);
            bool grabbedOff = false;
            yield return BrSettle(s, 3f);
            yield return Grab(s.Prop, g => grabbedOff = g);
            yield return AutoTest.UntilGameTime(() => s.BreakFrees > freesOff, NibblerBrain.StruggleSeconds + 2f);
            yield return AutoTest.UntilGameTime(() => false, 0.3f);
            t.Report("offHostHealthAfterHold", vitals.HealthOf(host));
            t.Report("withBitingOffAsBefore", hidOff && noLungeOff && grabbedOff && s.BreakFrees == freesOff + 1 && s.StruggleBites == strugOff
                && vitals.HealthOf(host) == hHealthOff);
            NibblerCrew.Biting = true;

            // ---- HB: hooked back near the joiner: an angry lunge; the bite lands ---------------------------
            yield return BiteHostTo(BrHostAway);
            yield return BiteJoinerTo(t, "hb-stand", BrHbJ);
            yield return BrSettle(s, 5f);
            int jHealthHb = vitals.HealthOf(joiner), angryHb = s.AngryReturns, bitesHb = s.Bites;
            float joinerFromHb = players.TryGetLastState(joiner, out Vector3 jhb, out _, out _) ? PunchRules.FlatDistance(jhb, BrHbLand) : -1f;
            float hostFromHb = PunchRules.FlatDistance(player.transform.position, BrHbLand);
            Signal(t, "hb-go");
            yield return BrOverAndBack(s, BrHbLand, false, hooked);
            float hookHb = hookAt;
            yield return AutoTest.UntilGameTime(() => s.Phase != NibblerPhase.Overboard, 3f);
            bool angryLand = s.Phase == NibblerPhase.Lunging && s.Angry && s.TargetPlayer == joiner && s.AngryReturns == angryHb + 1
                && Dinghy.InFootprint(s.Prop.Body.position);
            BiteMark? landHb = BiteFirst(NibblerPhase.Overboard, hookHb, leaving: true);
            t.Report("hbJoinerFromLandingM", joinerFromHb);
            t.Report("hbHostFromLandingM", hostFromHb);
            t.Report("hbLandedAfterHookS", landHb.HasValue ? landHb.Value.At - hookHb : -1f);
            t.Report("hookedBackComesBackAngry", angryLand && landHb.HasValue && landHb.Value.To == NibblerPhase.Lunging);
            float landHbAt = landHb.HasValue ? landHb.Value.At : Time.time;
            yield return AutoTest.UntilGameTime(() => BiteFirst(NibblerPhase.Growling, landHbAt, leaving: true) != null, 6f);
            yield return AutoTest.UntilGameTime(() => false, 0.1f);
            t.Report("hbJoinerHealthAfter", vitals.HealthOf(joiner));
            t.Report("theAngryBiteLands", angryLand && s.Bites == bitesHb + 1 && vitals.HealthOf(joiner) == jHealthHb - 1
                && s.Phase == NibblerPhase.Hiding && !s.Angry);
            yield return WaitSignal(t, "hb-seen", 20f);

            // ---- SW: thrown over and left; meanwhile a barrel pulled out by the joiner ------------------------
            vitals.HostBeginVoyage();
            yield return BrSettle(s, 5f);
            int angrySw = s.AngryReturns;
            yield return BrOverAndBack(s, Vector3.zero, true, hooked);
            BiteMark? overSw = BiteFirst(NibblerPhase.Overboard, hookAt - 1f);
            float overSwAt = overSw.HasValue ? overSw.Value.At : Time.time;
            // The barrel: jammed by the host, pulled out by the joiner.
            NetProp barrel = props.ById(0);
            int jHealthCr = vitals.HealthOf(joiner), handCr = s.HandBites;
            pulledProp = -1;
            bool jamCr = false;
            if (barrel != null) yield return BrJam(barrel, BrJamSite, j => jamCr = j);
            yield return BiteHostTo(BrHostAway);
            Signal(t, "cr-pull");
            yield return WaitSignal(t, "cr-done", 20f);
            bool pulledCr = barrel != null && pulledProp == barrel.Id && pulledBy == joiner;
            t.Report("crateJammed", jamCr);
            t.Report("crateJoinerHealthAfter", vitals.HealthOf(joiner));
            t.Report("aCratePulledOutBitesNobody", jamCr && pulledCr && vitals.HealthOf(joiner) == jHealthCr && s.HandBites == handCr);
            ResetLoose();
            yield return AutoTest.UntilGameTime(() => BiteFirst(NibblerPhase.Overboard, overSwAt, leaving: true) != null, NibblerBrain.SwimBackSeconds + 6f);
            BiteMark? backSw = BiteFirst(NibblerPhase.Overboard, overSwAt, leaving: true);
            bool angrySwNow = s.Angry && (s.Phase == NibblerPhase.Lunging || s.Phase == NibblerPhase.Growling);
            float swS = backSw.HasValue ? backSw.Value.At - overSwAt : -1f;
            t.Report("swumBackAfterS", swS);
            t.Report("swumBackComesBackAngry", backSw.HasValue && backSw.Value.To == NibblerPhase.Lunging && angrySwNow && s.AngryReturns == angrySw + 1
                && swS >= 29f && swS <= 33f && Dinghy.InFootprint(s.Prop.Body.position));

            // ---- POP: jammed and left: out after 20 s, angry ----------------------------------------------------
            yield return BrSettle(s, 8f);
            vitals.HostBeginVoyage();
            int angryPop = s.AngryReturns;
            float jamFromPop = Time.time;
            yield return BrJam(s.Prop, BrJamSite, jamDone);
            bool jamPop = jammed;
            BiteMark? inPop = BiteFirst(NibblerPhase.Jammed, jamFromPop);
            float inPopAt = inPop.HasValue ? inPop.Value.At : Time.time;
            yield return BiteHostTo(BrHostAway);
            yield return AutoTest.UntilGameTime(() => s.Phase != NibblerPhase.Jammed, NibblerBrain.JamSeconds + 4f);
            BiteMark? outPop = BiteFirst(NibblerPhase.Jammed, inPopAt, leaving: true);
            float popS = outPop.HasValue ? outPop.Value.At - inPopAt : -1f;
            t.Report("poppedOutAfterS", popS);
            t.Report("poppedOutComesBackAngry", jamPop && outPop.HasValue && outPop.Value.To == NibblerPhase.Lunging && s.Angry
                && s.AngryReturns == angryPop + 1 && popS >= 19.5f && popS <= 21.5f);

            // ---- HIT: jammed, hit until the jam goes: angry ------------------------------------------------------
            yield return BrSettle(s, 8f);
            vitals.HostBeginVoyage();
            int angryHit = s.AngryReturns, hits = 0;
            float jamFromHit = Time.time;
            yield return BrJam(s.Prop, BrJamSite, jamDone);
            bool jamHit = jammed;
            yield return BiteHostTo(BrHostAway);
            while (jamHit && fixes.JammedPropAt(BrJamSite) == s.Prop.Id && SiteOf(BrJamSite).Fix == FixKind.Jam && hits < 6)
            {
                sim.HostHit(BrJamSite);
                hits++;
                yield return new WaitForFixedUpdate();
            }
            yield return AutoTest.UntilGameTime(() => s.Phase != NibblerPhase.Jammed, 0.5f);
            BiteMark? outHit = BiteFirst(NibblerPhase.Jammed, jamFromHit, leaving: true);
            t.Report("hitsToKnockOut", hits);
            t.Report("knockedOutByAHitComesBackAngry", jamHit && outHit.HasValue && outHit.Value.To == NibblerPhase.Lunging && s.Phase == NibblerPhase.Lunging
                && s.Angry && s.AngryReturns == angryHit + 1);

            // ---- SQZ: jammed in the arm's hull spot; the first squeeze knocks it out --------------------------------
            yield return BrSettle(s, 8f);
            vitals.HostBeginVoyage();
            ResetLoose();
            yield return BiteJoinerTo(t, "sq-stand", BrSqzJ);
            int angrySq = s.AngryReturns;
            yield return BrJam(s.Prop, BrSqueezeSite, jamDone);
            bool jamSq = jammed;
            yield return BiteHostTo(BrSqzH);
            var arms = ArmCrew.Instance;
            ArmCrew.Arm arm = jamSq ? arms.HostStartVisit(BrArmPlace, ArmRules.PointsFor(2)) : null;
            float armFrom = Time.time;
            yield return AutoTest.UntilGameTime(() => arm == null || arm.Squeezes >= 1, ArmTimeline.FirstSqueezeTellAt + ArmTimeline.SqueezeTellSeconds + 3f);
            float squeezeAt = Time.time;
            yield return AutoTest.UntilGameTime(() => s.Phase != NibblerPhase.Jammed, 0.5f);
            BiteMark? outSq = BiteFirst(NibblerPhase.Jammed, armFrom, leaving: true);
            bool angrySqNow = s.Phase == NibblerPhase.Lunging && s.Angry;
            arms.HostRemoveAll();
            t.Report("squeezeLandedAfterS", arm != null && arm.Squeezes >= 1 ? squeezeAt - armFrom : -1f);
            t.Report("theSqueezeKnocksItOutAngry", jamSq && arm != null && arm.Squeezes == 1 && outSq.HasValue && outSq.Value.To == NibblerPhase.Lunging
                && angrySqNow && s.AngryReturns == angrySq + 1);

            // ---- PULL: pulled out by the joiner: bitten at once, dazed, then the short rest ---------------------------
            yield return BrSettle(s, 8f);
            vitals.HostBeginVoyage();
            ResetLoose();
            yield return BiteHostTo(BrHostAway);
            yield return BrSettle(s, 3f);
            int jHealthPl = vitals.HealthOf(joiner), handPl = s.HandBites, lungesPl = s.Lunges;
            yield return BrJam(s.Prop, BrJamSite, jamDone);
            bool jamPl = jammed;
            yield return BiteHostTo(BrHostAway);
            pulledProp = -1;
            pulledAt = -1f;
            Signal(t, "pl-pull");
            yield return AutoTest.UntilGameTime(() => pulledAt >= 0f, 10f);
            float pullAt = pulledAt;
            bool hurtAtOnce = pulledProp == s.Prop.Id && pulledBy == joiner && vitals.HealthOf(joiner) == jHealthPl - 1 && s.HandBites == handPl + 1;
            yield return new WaitForFixedUpdate();
            bool dazedPl = s.Dazed && s.Phase == NibblerPhase.Held && s.Phase != NibblerPhase.Lunging && !s.Angry;
            yield return AutoTest.UntilGameTime(() => BiteFirst(NibblerPhase.Hiding, pullAt) != null, 2f);
            BiteMark? hidePl = BiteFirst(NibblerPhase.Hiding, pullAt);
            float hidePlS = pullAt >= 0f && hidePl.HasValue ? hidePl.Value.At - pullAt : -1f;
            t.Report("pullJoinerHealthAfter", vitals.HealthOf(joiner));
            t.Report("pullHidingAfterS", hidePlS);
            t.Report("pulledOutBitesTheHandAtOnce", jamPl && hurtAtOnce && dazedPl && hidePlS >= 0.9f && hidePlS <= 1.3f && s.Lunges == lungesPl
                && !BiteAnyAfter(NibblerPhase.Lunging, pullAt));
            yield return WaitSignal(t, "pl-seen", 20f);

            // ---- ST: held 4 s by the joiner: bitten as it breaks free ------------------------------------------------
            vitals.HostBeginVoyage();
            yield return BrSettle(s, 5f);
            int jHealthSt = vitals.HealthOf(joiner), strugSt = s.StruggleBites, freesSt = s.BreakFrees;
            Signal(t, "st-grab", jHealthSt.ToString(CultureInfo.InvariantCulture));
            yield return AutoTest.UntilGameTime(() => s.Prop.Holder == joiner, 10f);
            float heldSt = Time.time;
            yield return AutoTest.UntilGameTime(() => s.BreakFrees > freesSt, NibblerBrain.StruggleSeconds + 3f);
            float freedAfterSt = s.BreakFrees > freesSt ? Time.time - heldSt : -1f;
            yield return new WaitForFixedUpdate();
            t.Report("struggleFreedAfterS", freedAfterSt);
            t.Report("struggleJoinerHealthAfter", vitals.HealthOf(joiner));
            t.Report("struggleBitesTheHolder", s.BreakFrees == freesSt + 1 && s.StruggleBites == strugSt + 1 && vitals.HealthOf(joiner) == jHealthSt - 1);
            yield return WaitSignal(t, "st-seen", 20f);

            // ---- TH: held 3 s and dropped: no bite --------------------------------------------------------------------
            yield return BrSettle(s, 5f);
            int jHealthTh = vitals.HealthOf(joiner), strugTh = s.StruggleBites, freesTh = s.BreakFrees;
            Signal(t, "th-grab", jHealthTh.ToString(CultureInfo.InvariantCulture));
            yield return AutoTest.UntilGameTime(() => s.Prop.Holder == joiner, 10f);
            bool heldTh = s.Prop.Holder == joiner;
            yield return AutoTest.UntilGameTime(() => s.Prop.Holder == -1, 6f);
            yield return AutoTest.UntilGameTime(() => false, 2f);
            t.Report("thrownJoinerHealthAfter", vitals.HealthOf(joiner));
            t.Report("thrownInTimeNoBite", heldTh && s.BreakFrees == freesTh && s.StruggleBites == strugTh && vitals.HealthOf(joiner) == jHealthTh);
            yield return WaitSignal(t, "th-seen", 20f);

            // ---- OC: the joiner at 1 health holds it 4 s: out cold; no lunge at the sleeper -------------------------------
            yield return BrSettle(s, 5f);
            vitals.HostBeginVoyage();
            vitals.HostHurt(joiner, VitalsRules.MaxHealth - 1);   // to 1
            int jHealthOc = vitals.HealthOf(joiner), lungesOc = s.Lunges, freesOc = s.BreakFrees;
            Signal(t, "oc-grab");
            yield return AutoTest.UntilGameTime(() => s.BreakFrees > freesOc, 15f);
            float freedOc = Time.time;
            yield return new WaitForFixedUpdate();
            bool coldOc = vitals.IsOutCold(joiner);
            yield return AutoTest.UntilGameTime(() => BiteFirst(NibblerPhase.Hiding, freedOc) != null, 3f);
            BiteMark? hideOc = BiteFirst(NibblerPhase.Hiding, freedOc);
            yield return AutoTest.UntilGameTime(() => false, 1.5f);
            t.Report("outColdHealthBefore", jHealthOc);
            t.Report("outColdHidingAfterS", hideOc.HasValue ? hideOc.Value.At - freedOc : -1f);
            t.Report("aBiteCanPutYouOutCold", jHealthOc == 1 && coldOc && hideOc.HasValue && s.Lunges == lungesOc && !BiteAnyAfter(NibblerPhase.Lunging, freedOc));
            yield return WaitSignal(t, "oc-seen", 20f);
            vitals.HostBeginVoyage();   // awake and full again
            yield return AutoTest.Until(() => !vitals.IsOutCold(joiner), 2f);

            // ---- NB: both in the sea as it lands: the short rest -----------------------------------------------------------
            yield return BiteJoinerTo(t, "nb-sea", null);
            yield return BiteHostTo(BrHostAway);
            yield return BrSettle(s, 5f);
            NibblerCrew.FastRest = false;
            int angryNb = s.AngryReturns, lungesNb = s.Lunges;
            yield return BrOverAndBack(s, BrNbLand, false, hooked);
            float hookNb = hookAt;
            yield return BiteHostSwim();
            bool bothSwimming = player.Swimming && players.TryGetLastState(joiner, out _, out _, out bool jSwim) && jSwim;
            yield return AutoTest.UntilGameTime(() => BiteFirst(NibblerPhase.Overboard, hookNb, leaving: true) != null, 3f);
            BiteMark? landNb = BiteFirst(NibblerPhase.Overboard, hookNb, leaving: true);
            float landNbAt = landNb.HasValue ? landNb.Value.At : -1f;
            bool hidNb = landNb.HasValue && landNb.Value.To == NibblerPhase.Hiding && !s.Angry && s.AngryReturns == angryNb + 1 && s.Lunges == lungesNb;
            yield return AutoTest.UntilGameTime(() => landNbAt >= 0f && BiteFirst(NibblerPhase.Walking, landNbAt) != null, 12f);
            BiteMark? walkNb = BiteFirst(NibblerPhase.Walking, landNbAt);
            float walkNbS = landNbAt >= 0f && walkNb.HasValue ? walkNb.Value.At - landNbAt : -1f;
            t.Report("nobodyBothSwimming", bothSwimming);
            t.Report("nobodyNextWalkAfterS", walkNbS);
            t.Report("nobodyToLungeAtTakesTheShortRest", bothSwimming && hidNb && walkNbS >= 3.9f && walkNbS <= 8.6f && !BiteAnyAfter(NibblerPhase.Lunging, hookNb));
            yield return BiteHostTo(BrNbBackH);
            yield return BiteJoinerTo(t, "lp-stand", BrLoopJ);

            // ---- LOOP: throw it over, hook it back, punch the lunge, three times, real rests --------------------------------
            vitals.HostBeginVoyage();
            NibblerCrew.FastRest = true;
            yield return BiteHostTo(BrLoopH);
            int punch0 = s.Punches;
            yield return AutoTest.UntilGameTime(() => s.Punches > punch0, 25f);
            bool loopStarted = s.Punches > punch0;
            NibblerCrew.FastRest = false;
            float lastPunch = Time.time, gapSum = 0f;
            int loops = 0, healthLost = 0, lungePunched = 0;
            for (int i = 0; i < BrLoops && loopStarted; i++)
            {
                int h0 = vitals.HealthOf(host);
                yield return BiteHostTo(BrLoopH);
                yield return BrOverAndBack(s, BrLoopLand, false, hooked);
                yield return AutoTest.UntilGameTime(() => s.Phase != NibblerPhase.Overboard, 3f);
                bool thrown = false;
                yield return BitePunchWhen(fists, s, 1.6f, () => s.Phase == NibblerPhase.Lunging || s.Phase == NibblerPhase.Growling, 4f, (th, a) => thrown = th);
                if (thrown) lungePunched++;
                int pn = s.Punches;
                yield return AutoTest.UntilGameTime(() => s.Punches > pn, 30f);
                healthLost += Mathf.Max(0, h0 - vitals.HealthOf(host));
                if (s.Punches <= pn) break;
                float gap = Time.time - lastPunch;
                lastPunch = Time.time;
                gapSum += gap;
                loops++;
                t.Report("throwLoopGap" + loops + "S", gap);
            }
            t.Report("throwLoopLoops", loops);
            t.Report("throwLoopLungesPunched", lungePunched);
            t.Report("throwLoopHealthLost", healthLost);
            t.Report("throwLoopNowCostsS", loops > 0 ? gapSum / loops : -1f);

            // ---- RT: the throw-it-back loop as a player would run it (BiteScenarios.ReThrow.cs) ---------------------------
            yield return BrReThrow(t, vitals, s, fists);

            fixes.JamPulled -= onPulled;
            BiteWatchHost(null);
            NibblerCrew.FastRest = false;
            crew.Seed = null;
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            Signal(t, "host-done");
            yield return WaitForPlayerToLeave(joiner, 10f);
        }

        // ---- joiner ----------------------------------------------------------------------------

        // Joiner: walks to the jam site's work spot and presses Use with empty hands until the jam is gone (three tries);
        // done(the Time.time of the press that pulled it, or -1).
        IEnumerator BrPull(int site, Action<float> done)
        {
            var fixes = carry.Fixes;
            yield return StandAt(site, WorkSpot[site]);
            float at = -1f;
            for (int i = 0; i < 3 && at < 0f; i++)
            {
                player.LookAt(SitePos(site));
                yield return null;
                float pressed = Time.time;
                carry.PressUse();
                yield return AutoTest.Until(() => fixes.JammedPropAt(site) == -1, 1f);
                if (fixes.JammedPropAt(site) == -1) at = pressed;
            }
            done(at);
        }

        // Joiner: until this window's health is what the host's signal says (the host's refill can arrive after the signal file).
        static IEnumerator BrHealthAsTold(AutoTest t, string name, int me)
        {
            int told = int.TryParse(SignalText(t, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int h) ? h : -1;
            yield return AutoTest.Until(() => CrewVitals.Instance.HealthOf(me) == told, 3f);
        }

        IEnumerator BrJoiner(AutoTest t, CrewVitals vitals, NibblerCrew crew)
        {
            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) { yield return LeaveSession(); yield break; }
            int me = session.LocalId;
            yield return WaitSignal(t, "ready", 60f);
            int id = int.TryParse(SignalText(t, "ready"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : -1;
            yield return AutoTest.Until(() => crew.ById(id) != null, 5f);
            Nibbler s = crew.ById(id);
            t.Report("joinerHasNibbler", s != null);
            if (s == null) { yield return LeaveSession(); yield break; }
            yield return BiteGoWhenTold(t, "j-far", 60f);

            // ---- HB: hooked back, an angry lunge at this player; bitten ---------------------------------------------------
            yield return BiteGoWhenTold(t, "hb-stand", 90f);
            yield return WaitSignal(t, "hb-go", 20f);
            var hb = new BiteSeen();
            yield return BiteWatch(s, me, true, 5f, null, hb);
            t.Report("joinerHbHealthBefore", hb.Health0);
            t.Report("joinerHbHealthAfter", hb.HealthEnd);
            t.Report("hookedBackComesBackAngry", hb.SawLunging && hb.TargetThrough && hb.AngryThrough && hb.AlarmThrough);
            t.Report("theAngryBiteLands", hb.HealthEnd == hb.Health0 - 1 && hb.FellAt >= 0f && hb.HidingAt >= 0f && s.Phase == NibblerPhase.Hiding && !s.Angry);
            Signal(t, "hb-seen");

            // ---- SW: a barrel pulled out: health unchanged ------------------------------------------------------------------
            yield return WaitSignal(t, "cr-pull", 60f);
            int h0Cr = vitals.HealthOf(me);
            float pressCr = -1f;
            yield return BrPull(BrJamSite, a => pressCr = a);
            yield return AutoTest.UntilGameTime(() => false, 2f);
            t.Report("joinerCratePulled", pressCr >= 0f);
            t.Report("joinerCrateHealthAfter", vitals.HealthOf(me));
            t.Report("aCratePulledOutBitesNobody", pressCr >= 0f && vitals.HealthOf(me) == h0Cr);
            yield return RevSettle(BrJoinerFar);
            Signal(t, "cr-done");

            // ---- SQZ: out of the arm's way ------------------------------------------------------------------------------------
            yield return BiteGoWhenTold(t, "sq-stand", 150f);

            // ---- PULL: pulls the Nibbler out with E: bitten at once -----------------------------------------------------------
            yield return WaitSignal(t, "pl-pull", 90f);
            int h0Pl = vitals.HealthOf(me);
            float fellPl = -1f, heldSeenPl = -1f, hidingPl = -1f;
            bool angryPl = false, lungingPl = false;
            Action<int, int, int> onHealth = (p, before, after) => { if (p == me && after < before && fellPl < 0f) fellPl = Time.time; };
            vitals.HealthChanged += onHealth;
            float pressPl = -1f;
            yield return BrPull(BrJamSite, a => pressPl = a);
            for (float end = Time.time + 2.5f; Time.time < end;)
            {
                if (fellPl >= 0f)
                {
                    if (heldSeenPl < 0f && s.Phase == NibblerPhase.Held && s.Prop.Holder == -1) heldSeenPl = Time.time;
                    if (hidingPl < 0f && heldSeenPl >= 0f && s.Phase == NibblerPhase.Hiding) hidingPl = Time.time;
                    if (hidingPl < 0f) { angryPl |= s.Angry; lungingPl |= s.Phase == NibblerPhase.Lunging; }
                }
                yield return null;
            }
            vitals.HealthChanged -= onHealth;
            float fellAfterPl = pressPl >= 0f && fellPl >= 0f ? fellPl - pressPl : -1f;
            float hideAfterPl = fellPl >= 0f && hidingPl >= 0f ? hidingPl - fellPl : -1f;
            t.Report("joinerPullHealthAfter", vitals.HealthOf(me));
            t.Report("joinerPullFellAfterS", fellAfterPl);
            t.Report("joinerPullHidingAfterS", hideAfterPl);
            t.Report("pulledOutBitesTheHandAtOnce", vitals.HealthOf(me) == h0Pl - 1 && fellAfterPl >= 0f && fellAfterPl <= 0.5f && heldSeenPl >= 0f
                && heldSeenPl - fellPl <= 0.2f && !angryPl && !lungingPl && hideAfterPl >= 0.9f && hideAfterPl <= 1.3f);
            Signal(t, "pl-seen");

            // ---- ST: holds it until it struggles free: bitten ------------------------------------------------------------------
            yield return WaitSignal(t, "st-grab", 30f);
            yield return BrHealthAsTold(t, "st-grab", me);
            int h0St = vitals.HealthOf(me);
            bool grabbedSt = false;
            yield return Grab(s.Prop, g => grabbedSt = g);
            player.Pitch = 30f;
            yield return AutoTest.UntilGameTime(() => carry.Held == null, NibblerBrain.StruggleSeconds + 3f);
            yield return AutoTest.UntilGameTime(() => false, 0.5f);
            t.Report("joinerStruggleHealthAfter", vitals.HealthOf(me));
            t.Report("struggleBitesTheHolder", grabbedSt && carry.Held == null && vitals.HealthOf(me) == h0St - 1);
            Signal(t, "st-seen");

            // ---- TH: holds it 3 s, drops it on deck: no bite --------------------------------------------------------------------
            yield return WaitSignal(t, "th-grab", 30f);
            yield return BrHealthAsTold(t, "th-grab", me);
            int h0Th = vitals.HealthOf(me);
            bool grabbedTh = false;
            yield return Grab(s.Prop, g => grabbedTh = g);
            float heldThAt = Time.time;
            player.Pitch = 30f;
            yield return AutoTest.UntilGameTime(() => Time.time >= heldThAt + 3f, 3.5f);
            bool stillHeldTh = carry.Held == s.Prop;
            carry.Drop();
            yield return AutoTest.UntilGameTime(() => false, 2f);
            t.Report("joinerThrownHealthAfter", vitals.HealthOf(me));
            t.Report("thrownInTimeNoBite", grabbedTh && stillHeldTh && vitals.HealthOf(me) == h0Th);
            Signal(t, "th-seen");

            // ---- OC: at 1 health, holds it until it struggles free: out cold ------------------------------------------------------
            yield return WaitSignal(t, "oc-grab", 30f);
            yield return AutoTest.Until(() => vitals.HealthOf(me) == 1, 3f);
            int h0Oc = vitals.HealthOf(me);
            bool grabbedOc = false;
            yield return Grab(s.Prop, g => grabbedOc = g);
            player.Pitch = 30f;
            yield return AutoTest.UntilGameTime(() => player.OutCold, NibblerBrain.StruggleSeconds + 3f);
            yield return AutoTest.UntilGameTime(() => false, 0.3f);
            t.Report("joinerOutColdHealthBefore", h0Oc);
            t.Report("aBiteCanPutYouOutCold", grabbedOc && h0Oc == 1 && player.OutCold && vitals.IsOutCold(me));
            Signal(t, "oc-seen");
            yield return AutoTest.Until(() => !player.OutCold, 5f);

            // ---- NB: over the side; LOOP: out of the way -------------------------------------------------------------------------
            yield return BiteGoWhenTold(t, "nb-sea", 60f);
            yield return BiteGoWhenTold(t, "lp-stand", 60f);
            yield return BiteGoWhenTold(t, "rt-stand", 200f);   // RT: far up the deck

            yield return WaitSignal(t, "host-done", 200f);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            yield return LeaveSession();
        }
    }
}
