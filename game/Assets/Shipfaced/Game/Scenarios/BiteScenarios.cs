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
    // Hurt and the barrels, stage 2, task 7: the lunge (Nibbler.HostStartLunge, the Lunging and Growling phases, the snap), in the
    // dinghy scene, paired. Sea calm, under way, bilge kept dry, slosh off in both windows, one Nibbler on voyage one, seed 11, real
    // rests unless a step says otherwise; NibblerCrew.Biting and CrewVitals.Hurting on for the row (all put back). Every lunge but the
    // last two steps' is started by the host with HostStartLunge on the Nibbler put down at a named spot. In order:
    //   A  Biting off: no lunge (noLungeWithBitingOff).
    //   B  the host swimming, the joiner on deck: the lunge picks the joiner (noLungeAtASwimmerOrASleeper's second half); the joiner
    //      stands still and is bitten (standingStillIsBitten).
    //   C  both on deck, the joiner 1.5 m from it and the host 4 m: the joiner is picked (lungesAtTheNearest); the joiner steps 2.5 m
    //      away 0.5 s into the growl: a miss and the daze (steppingBackIsAMiss).
    //   D  an angry lunge at the joiner (the host swimming): the joiner's TryGrab and a GrabRequestMsg sent straight are refused
    //      (angryCannotBeGrabbed); the joiner's copy reads Lunging then Growling with the target and the anger, the "!" shown through
    //      both (joinerSeesTheLunge, the lunge-growl picture, mid-growl in front of the joiner).
    //   E  the host punches it mid-lunge at the joiner (punchEndsTheLunge); F  0.5 s into the growl (punchEndsTheGrowl).
    //   G  an ordinary lunge at the host; the joiner grabs it as it passes (grabEndsAnOrdinaryLunge).
    //   H  an angry lunge at the host, punched in the growl: the anger is spent at once and after the daze a grab takes it
    //      (aPunchSpendsTheAnger).
    //   I  a lunge at the host, who goes over the side mid-lunge (targetOverboardEndsTheLunge).
    //   J  a lunge at the host, who hops every 0.4 s to the spot of a fixed set the Nibbler reaches last (outrunGivesUpS); then its
    //      next walk with real rests (runFromALungeBackAtTheHullS).
    //   K  the joiner swimming, the host 4.5 m away along the deck standing still: the run's flat speed while it is in Lunging,
    //      from 0.3 s after the start to the step it starts to growl (lungeRunsAtThreeMps), where it stops (stopsAboutAMetreShort), the growl's length (growlLastsOneSecondS).
    //   L  the host swimming and the joiner out cold: no lunge (noLungeAtASwimmerOrASleeper's first half).
    //   M  voyage three, fast rests: none of its own accord in ten rests (noneOfItsOwnAccordOnVoyageThree).
    //   N  voyage five, fast rests, seed 11: one of its own accord, and a walk to the hull, within twelve rests (ofItsOwnAccordOnVoyageFive).
    sealed partial class FixScenarios
    {
        static void RegisterBites(Func<FixScenarios> get)
        {
            AutoTest.Register("lunge", Scene, t => get().LungeRow(t));
            AutoTest.Register("bites", Scene, t => get().BitesRow(t));   // in BiteScenarios.Roads.cs
        }

        const int BiteSeed = 11;
        static float BiteY => Nibbler.Height * 0.5f + 0.01f;
        static Vector3 BiteN(float x, float z) => new Vector3(x, BiteY, z);
        static Vector3 BiteDeck(float x, float z) => new Vector3(x, 0.1f, z);
        static readonly Vector3 BiteHostSea = new(-2.3f, 0.1f, -1.2f);
        const string BiteSea = "sea";

        // Where the joiner stands (its own window teleports there), where the host stands, and where the Nibbler is put down.
        static readonly Vector3 BiteAN = BiteN(0f, -1.0f), BiteAH = BiteDeck(0f, 1.0f);
        static readonly Vector3 BiteBJ = BiteDeck(0f, 1.0f), BiteBN = BiteN(0f, -1.4f);
        static readonly Vector3 BiteCJ = BiteDeck(0f, 0f), BiteCJAway = BiteDeck(0f, -2.5f), BiteCN = BiteN(0f, 1.5f), BiteCH = BiteDeck(-0.6f, -2.45f);
        static readonly Vector3 BiteDJ = BiteDeck(0f, 1.2f), BiteDN = BiteN(0f, -2.2f);
        static readonly Vector3 BiteEJ = BiteDeck(0f, 0.6f), BiteEN = BiteN(0f, -2.5f), BiteEH0 = BiteDeck(1.0f, 1.3f), BiteEH1 = BiteDeck(0.75f, -0.9f);
        static readonly Vector3 BiteFJ = BiteDeck(0f, 0.8f), BiteFN = BiteN(0f, -2.2f), BiteFH0 = BiteDeck(1.0f, 1.5f), BiteFH1 = BiteDeck(0.85f, -0.5f);
        static readonly Vector3 BiteFarJ = BiteDeck(-1.0f, 1.7f);   // G to J: farther from the Nibbler than the host
        static readonly Vector3 BiteGN = BiteN(0f, -2.6f), BiteGH = BiteDeck(0f, 1.4f);
        static readonly Vector3 BiteHN = BiteN(0f, -1.6f), BiteHH = BiteDeck(0f, 1.0f);
        static readonly Vector3 BiteIN = BiteN(0f, -2.4f), BiteIH = BiteDeck(0f, 1.6f);
        static readonly Vector3 BiteJN = BiteN(0f, -2.4f), BiteJH = BiteDeck(0f, 1.4f), BiteJRest = BiteDeck(0f, -2.0f);
        static readonly Vector3 BiteKN = BiteN(0f, -2.75f), BiteKH = BiteDeck(0f, 1.75f);
        static readonly Vector3 BiteLJ = BiteDeck(0f, 0.5f), BiteLN = BiteN(0f, -1.5f);
        static readonly Vector3 BiteMH = BiteDeck(0f, -2.0f);
        // J: the host's spots, each clear of the loose props at their spawns (a 0.3 m body), the ends and the middle of the deck.
        static readonly Vector3[] BiteHops =
        {
            BiteDeck(-1.05f, 1.5f), BiteDeck(0f, 1.65f), BiteDeck(0.45f, 1.0f), BiteDeck(-1.05f, -2.5f), BiteDeck(0f, -2.5f),
            BiteDeck(-0.5f, -2.5f), BiteDeck(0.6f, -1.0f), BiteDeck(-0.5f, 0.3f), BiteDeck(0.5f, 0f), BiteDeck(-0.6f, -1.4f),
        };
        const float BiteHopSeconds = 0.4f;
        const int BiteVoyage3Rests = 10, BiteVoyage5Rests = 12;

        // ---- the row -----------------------------------------------------------------------------

        IEnumerator LungeRow(AutoTest t)
        {
            var vitals = CrewVitals.Instance;
            var crew = NibblerCrew.Instance;
            t.Report("hasCrew", vitals != null && crew != null && Fists.Local != null);
            if (vitals == null || crew == null || Fists.Local == null) yield break;
            float slosh = GameSettings.SloshExaggeration;   // put back afterwards, never saved
            bool hurting = CrewVitals.Hurting, biting = NibblerCrew.Biting, fast = NibblerCrew.FastRest;
            float coldSeconds = CrewVitals.OutColdSeconds, struggle = NibblerCrew.StruggleSeconds;
            coldSeconds0 = coldSeconds;
            GameSettings.SloshExaggeration = 0f;
            CrewVitals.Hurting = true;
            NibblerCrew.Biting = true;
            if (t.IsHost) yield return LungeHost(t, vitals, crew); else yield return LungeJoiner(t, vitals, crew);
            player.MoveInput = Vector3.zero;
            NibblerCrew.StruggleSeconds = struggle;
            NibblerCrew.FastRest = fast;
            CrewVitals.OutColdSeconds = coldSeconds;
            NibblerCrew.Biting = biting;
            CrewVitals.Hurting = hurting;
            GameSettings.SloshExaggeration = slosh;
        }

        // Host: what the Nibbler watched did, every phase change in order, with the target's flat distance on entering Growling.
        struct BiteMark { public NibblerPhase From, To; public float At, TargetM; }
        readonly List<BiteMark> biteMarks = new List<BiteMark>();
        Nibbler biteWatched;
        NibblerPhase biteLast;

        void BiteWatchHost(Nibbler s)
        {
            if (biteWatched != null) biteWatched.PhaseChanged -= BiteOnPhase;
            biteMarks.Clear();
            biteWatched = s;
            if (s == null) return;
            biteLast = s.Phase;
            s.PhaseChanged += BiteOnPhase;
        }

        void BiteOnPhase(Nibbler x)
        {
            float m = -1f;
            if (x.Phase == NibblerPhase.Growling && players.TryGetLastState(x.TargetPlayer, out Vector3 at, out _, out _))
                m = PunchRules.FlatDistance(at, x.Prop.Body.position);
            biteMarks.Add(new BiteMark { From = biteLast, To = x.Phase, At = Time.time, TargetM = m });
            biteLast = x.Phase;
        }

        // The first mark after `after` entering `to` (or, with leaving, leaving it); null for none.
        BiteMark? BiteFirst(NibblerPhase phase, float after, bool leaving = false)
        {
            foreach (var m in biteMarks)
                if (m.At >= after && (leaving ? m.From == phase && m.To != phase : m.To == phase)) return m;
            return null;
        }

        bool BiteAnyAfter(NibblerPhase to, float after)
        {
            foreach (var m in biteMarks) if (m.At >= after && m.To == to) return true;
            return false;
        }

        // Host: puts the Nibbler down at `at`, at rest, lets a physics step pass, and starts a lunge.
        IEnumerator BiteStart(Nibbler s, Vector3 at, bool angry, Action<bool, float> done)
        {
            PutDown(s.Prop, at);
            yield return new WaitForFixedUpdate();
            bool ok = s.HostStartLunge(angry);
            done(ok, Time.time);
        }

        // Host: tells the joiner where to stand ("sea": over the side) and waits until it is there and the host's record caught up.
        IEnumerator BiteJoinerTo(AutoTest t, string name, Vector3? spot)
        {
            Signal(t, name, spot.HasValue ? string.Format(CultureInfo.InvariantCulture, "{0} {1}", spot.Value.x, spot.Value.z) : BiteSea);
            yield return WaitSignal(t, name + "-at", 40f);
            yield return new WaitForSeconds(0.6f);
        }

        IEnumerator BiteHostTo(Vector3 spot)
        {
            player.MoveInput = Vector3.zero;
            player.TeleportToDeck(spot);
            yield return AutoTest.UntilGameTime(() => false, 0.2f);
        }

        IEnumerator BiteHostSwim()
        {
            player.MoveInput = Vector3.zero;
            player.TeleportToDeck(BiteHostSea);
            yield return AutoTest.UntilGameTime(() => player.Swimming, 3f);
            yield return AutoTest.UntilGameTime(() => false, 0.2f);
        }

        // Host: looks at the Nibbler each frame and punches once it is aimed at and within maxM along the deck (or `when` holds,
        // checked first); done(thrown, Time.time of the punch).
        IEnumerator BitePunchWhen(Fists fists, Nibbler s, float maxM, Func<bool> when, float seconds, Action<bool, float> done)
        {
            yield return AfterGap();
            bool thrown = false;
            float at = -1f;
            for (float end = Time.time + seconds; !thrown && Time.time < end;)
            {
                player.LookAt(s.Prop.Body.position);
                fists.Aim(out PunchTarget kind, out int id, out _);
                if (when() && kind == PunchTarget.Prop && id == s.Prop.Id && PunchRules.FlatDistance(player.transform.position, s.Prop.Body.position) <= maxM)
                {
                    thrown = PunchNow(fists);
                    at = Time.time;
                    break;
                }
                yield return null;
            }
            done(thrown, at);
        }

        // ---- host ------------------------------------------------------------------------------

        IEnumerator LungeHost(AutoTest t, CrewVitals vitals, NibblerCrew crew)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;
            const int host = NetSession.HostId;
            var sim = Sim;
            var fists = Fists.Local;
            sim.HostSetSeaIntensity(0f);
            NibblerCrew.FastRest = false;
            crew.Seed = BiteSeed;
            sim.HostReset();
            crew.HostSpawn(1, 1);
            t.StartCoroutine(KeepDry());
            sim.HostCastOff();
            ResetLoose();
            vitals.HostBeginVoyage();
            player.TeleportToDeck(BiteAH);
            yield return UntilLooseStill(2f);
            Nibbler s = TheNibbler();
            t.Report("nibblerSpawned", s != null && crew.All.Count == 1);
            if (s == null) { Signal(t, "host-done"); yield break; }
            BiteWatchHost(s);
            Signal(t, "ready", s.Prop.Id.ToString(CultureInfo.InvariantCulture));
            bool ok = false;
            float start = 0f;
            Action<bool, float> started = (o, a) => { ok = o; start = a; };

            // ---- A: Biting off -------------------------------------------------------------------------
            PutDown(s.Prop, BiteAN);
            yield return new WaitForFixedUpdate();
            NibblerPhase phaseA = s.Phase;
            int lungesA = s.Lunges;
            NibblerCrew.Biting = false;
            bool offStarts = s.HostStartLunge(false);
            NibblerCrew.Biting = true;
            t.Report("noLungeWithBitingOff", !offStarts && s.Phase == phaseA && s.Lunges == lungesA && s.TargetPlayer == -1);

            // ---- B: the host swimming; the joiner on deck, standing still, bitten ------------------------
            yield return BiteHostSwim();
            yield return BiteJoinerTo(t, "b-stand", BiteBJ);
            int jHealthB = vitals.HealthOf(joiner), bitesB = s.Bites;
            Signal(t, "b-go");
            yield return BiteStart(s, BiteBN, false, started);
            bool swimmerSkipped = ok && s.TargetPlayer == joiner && player.Swimming;
            float startB = start;
            yield return AutoTest.UntilGameTime(() => BiteFirst(NibblerPhase.Growling, startB, leaving: true) != null, 6f);
            BiteMark? snapB = BiteFirst(NibblerPhase.Growling, startB, leaving: true);
            BiteMark? hideB = BiteFirst(NibblerPhase.Hiding, startB);
            float hideAfterB = snapB.HasValue && hideB.HasValue ? hideB.Value.At - snapB.Value.At : float.NaN;
            yield return AutoTest.UntilGameTime(() => false, 0.3f);
            t.Report("biteJoinerHealthBefore", jHealthB);
            t.Report("biteJoinerHealthAfter", vitals.HealthOf(joiner));
            t.Report("biteHidingAfterSnapS", snapB.HasValue && hideB.HasValue ? hideAfterB : -1f);
            t.Report("standingStillIsBitten", ok && s.Bites == bitesB + 1 && vitals.HealthOf(joiner) == jHealthB - 1 && hideAfterB >= 0f
                && hideAfterB <= 0.2f);
            yield return WaitSignal(t, "b-seen", 20f);

            // ---- C: the nearest of two; the joiner steps back in the growl ------------------------------
            yield return BiteHostTo(BiteCH);
            yield return BiteJoinerTo(t, "c-stand", BiteCJ);
            int jHealthC = vitals.HealthOf(joiner), missesC = s.Misses;
            float hostFromC = PunchRules.FlatDistance(player.transform.position, BiteCN);
            float joinerFromC = players.TryGetLastState(joiner, out Vector3 jc, out _, out _) ? PunchRules.FlatDistance(jc, BiteCN) : -1f;
            Signal(t, "c-go");
            yield return BiteStart(s, BiteCN, false, started);
            float startC = start;
            t.Report("nearestHostFromM", hostFromC);
            t.Report("nearestJoinerFromM", joinerFromC);
            t.Report("lungesAtTheNearest", ok && s.TargetPlayer == joiner);
            yield return AutoTest.UntilGameTime(() => BiteFirst(NibblerPhase.Growling, startC, leaving: true) != null, 6f);
            BiteMark? snapC = BiteFirst(NibblerPhase.Growling, startC, leaving: true);
            float snapAtC = snapC.HasValue ? snapC.Value.At : -1f;
            float dazedAtC = -1f;
            yield return AutoTest.UntilGameTime(() => { if (dazedAtC < 0f && s.Dazed) dazedAtC = Time.time; return dazedAtC >= 0f; }, 0.5f);
            yield return AutoTest.UntilGameTime(() => BiteFirst(NibblerPhase.Hiding, startC) != null, 2f);
            BiteMark? hideC = BiteFirst(NibblerPhase.Hiding, startC);
            float dazedAfterC = snapAtC >= 0f && dazedAtC >= 0f ? dazedAtC - snapAtC : -1f;
            float hidingAfterC = snapAtC >= 0f && hideC.HasValue ? hideC.Value.At - snapAtC : -1f;
            yield return AutoTest.UntilGameTime(() => false, 0.3f);
            t.Report("missDazedAfterSnapS", dazedAfterC);
            t.Report("missHidingAfterSnapS", hidingAfterC);
            t.Report("missJoinerHealthAfter", vitals.HealthOf(joiner));
            t.Report("steppingBackIsAMiss", ok && s.Misses == missesC + 1 && vitals.HealthOf(joiner) == jHealthC && dazedAfterC >= 0f
                && dazedAfterC <= 0.2f && hidingAfterC >= 0.9f && hidingAfterC <= 1.3f);
            yield return WaitSignal(t, "c-seen", 20f);

            // ---- D: an angry lunge at the joiner; its grabs are refused; it watches ---------------------
            yield return BiteHostSwim();
            yield return BiteJoinerTo(t, "d-stand", BiteDJ);
            NetProp prop = s.Prop;
            int heldByJoiner = 0;
            Action<NetProp, int> onHolder = (p, h) => { if (p == prop && h == joiner) heldByJoiner++; };
            props.HolderChanged += onHolder;
            yield return BiteStart(s, BiteDN, true, started);
            float startD = start;
            bool angryD = ok && s.Angry && s.TargetPlayer == joiner;
            Signal(t, "d-go", string.Format(CultureInfo.InvariantCulture, "{0} {1}", s.TargetPlayer, s.Angry ? 1 : 0));
            bool refusedWhileAngry = true;
            yield return WaitSignal(t, "d-sent", 8f);
            bool sentWhileAngry = s.Angry;
            yield return AutoTest.UntilGameTime(() => { refusedWhileAngry &= prop.Holder == -1; return BiteFirst(NibblerPhase.Growling, startD, leaving: true) != null; }, 6f);
            bool grewlD = BiteAnyAfter(NibblerPhase.Growling, startD);
            props.HolderChanged -= onHolder;
            t.Report("angryRequestSentWhileAngry", sentWhileAngry);
            t.Report("angryCannotBeGrabbed", angryD && grewlD && HasSignal(t, "d-sent") && SignalText(t, "d-sent") == "1" && sentWhileAngry
                && refusedWhileAngry && heldByJoiner == 0);
            yield return WaitSignal(t, "d-seen", 20f);

            // ---- E: punched mid-lunge ---------------------------------------------------------------------
            yield return BiteHostTo(BiteEH0);
            yield return BiteJoinerTo(t, "e-stand", BiteEJ);
            int jHealthE = vitals.HealthOf(joiner), bitesE = s.Bites;
            Signal(t, "e-go");
            yield return BiteStart(s, BiteEN, false, started);
            float startE = start;
            bool atJoinerE = ok && s.TargetPlayer == joiner;
            player.TeleportToDeck(BiteEH1);
            bool thrownE = false;
            float punchE = -1f;
            yield return BitePunchWhen(fists, s, 1.5f, () => s.Phase == NibblerPhase.Lunging, 3f, (th, a) => { thrownE = th; punchE = a; });
            float heldE = -1f;
            yield return AutoTest.UntilGameTime(() => { if (heldE < 0f && s.Phase == NibblerPhase.Held && s.Dazed) heldE = Time.time; return heldE >= 0f; }, 0.5f);
            float heldAfterE = thrownE && heldE >= 0f ? heldE - punchE : -1f;
            yield return AutoTest.UntilGameTime(() => false, 3f);
            t.Report("punchLungeHeldAfterS", heldAfterE);
            t.Report("punchEndsTheLunge", atJoinerE && thrownE && heldAfterE >= 0f && heldAfterE <= 0.15f && s.Bites == bitesE
                && !BiteAnyAfter(NibblerPhase.Growling, startE) && vitals.HealthOf(joiner) == jHealthE);
            Signal(t, "e-check");
            yield return WaitSignal(t, "e-seen", 20f);

            // ---- F: punched 0.5 s into the growl ----------------------------------------------------------
            yield return BiteHostTo(BiteFH0);
            yield return BiteJoinerTo(t, "f-stand", BiteFJ);
            int jHealthF = vitals.HealthOf(joiner), bitesF = s.Bites, missesF = s.Misses;
            Signal(t, "f-go");
            yield return BiteStart(s, BiteFN, false, started);
            float startF = start;
            bool atJoinerF = ok && s.TargetPlayer == joiner;
            player.TeleportToDeck(BiteFH1);
            yield return AutoTest.UntilGameTime(() => s.Phase == NibblerPhase.Growling, 4f);
            float growlF = s.Phase == NibblerPhase.Growling ? s.PhaseSince : -1f;
            bool thrownF = false;
            float punchF = -1f;
            yield return BitePunchWhen(fists, s, PunchRules.ReachM, () => growlF >= 0f && Time.time >= growlF + 0.5f, 1.5f, (th, a) => { thrownF = th; punchF = a; });
            bool growlingAtPunchF = biteLast == NibblerPhase.Held && BiteFirst(NibblerPhase.Growling, startF, leaving: true)?.To == NibblerPhase.Held;
            float heldF = -1f;
            yield return AutoTest.UntilGameTime(() => { if (heldF < 0f && s.Phase == NibblerPhase.Held && s.Dazed) heldF = Time.time; return heldF >= 0f; }, 0.5f);
            yield return AutoTest.UntilGameTime(() => false, 3f);
            t.Report("punchGrowlAfterS", thrownF && growlF >= 0f ? punchF - growlF : -1f);
            t.Report("punchGrowlHeldAfterS", thrownF && heldF >= 0f ? heldF - punchF : -1f);
            t.Report("punchEndsTheGrowl", atJoinerF && thrownF && growlingAtPunchF && heldF >= 0f && heldF - punchF <= 0.15f && s.Bites == bitesF
                && s.Misses == missesF && vitals.HealthOf(joiner) == jHealthF);
            Signal(t, "f-check");
            yield return WaitSignal(t, "f-seen", 20f);

            // ---- G: an ordinary lunge at the host; the joiner grabs it as it passes ------------------------
            yield return BiteHostTo(BiteGH);
            yield return BiteJoinerTo(t, "g-stand", BiteFarJ);
            NibblerCrew.StruggleSeconds = 60f;   // held longer than 4 s in this step
            int hHealthG = vitals.HealthOf(host), bitesG = s.Bites;
            Signal(t, "g-go");
            yield return BiteStart(s, BiteGN, false, started);
            bool atHostG = ok && s.TargetPlayer == host;
            float grabbedG = -1f;
            yield return AutoTest.UntilGameTime(() => { if (grabbedG < 0f && s.Prop.Holder == joiner) grabbedG = Time.time; return grabbedG >= 0f; }, 3f);
            // The holder changes at once; the brain enters Held on its next physics step.
            yield return AutoTest.UntilGameTime(() => s.Phase == NibblerPhase.Held, 0.2f);
            bool heldPhaseG = s.Phase == NibblerPhase.Held && s.Prop.Holder == joiner;
            yield return AutoTest.UntilGameTime(() => false, 3f);
            t.Report("grabbedAfterLungeS", grabbedG >= 0f ? grabbedG - start : -1f);
            t.Report("grabEndsAnOrdinaryLunge", atHostG && grabbedG >= 0f && heldPhaseG && s.Bites == bitesG && vitals.HealthOf(host) == hHealthG);
            Signal(t, "g-check");
            yield return WaitSignal(t, "g-seen", 20f);
            yield return AutoTest.UntilGameTime(() => s.Prop.Holder == -1, 2f);
            NibblerCrew.StruggleSeconds = NibblerBrain.StruggleSeconds;

            // ---- H: an angry lunge at the host, punched; then grabbed after the daze ----------------------
            yield return AutoTest.UntilGameTime(() => !s.Dazed, 2f);
            ResetLoose();
            yield return BiteHostTo(BiteHH);
            yield return BiteStart(s, BiteHN, true, started);
            bool angryH = ok && s.Angry && s.TargetPlayer == host;
            yield return AutoTest.UntilGameTime(() => s.Phase == NibblerPhase.Growling, 3f);
            bool thrownH = false;
            yield return BitePunchWhen(fists, s, PunchRules.ReachM, () => true, 1f, (th, a) => thrownH = th);
            bool spentAtOnce = !s.Angry;
            bool refusedWhileDazed = props.GrabAllowed != null && !props.GrabAllowed(host, s.Prop);
            yield return AutoTest.UntilGameTime(() => !s.Dazed, 2f);
            bool grabbedH = false;
            yield return Grab(s.Prop, g => grabbedH = g);
            t.Report("angerSpentAtOnce", spentAtOnce);
            t.Report("aPunchSpendsTheAnger", angryH && thrownH && spentAtOnce && refusedWhileDazed && grabbedH);
            player.Yaw = 90f;
            player.Pitch = 30f;
            yield return null;
            carry.Drop();
            yield return AutoTest.UntilGameTime(() => !s.Dazed && s.Phase == NibblerPhase.Hiding, 3f);

            // ---- I: a lunge at the host, who goes over the side ---------------------------------------------
            yield return BiteHostTo(BiteIH);
            int hHealthI = vitals.HealthOf(host), bitesI = s.Bites;
            Signal(t, "i-go");
            yield return BiteStart(s, BiteIN, false, started);
            bool atHostI = ok && s.TargetPlayer == host;
            yield return AutoTest.UntilGameTime(() => false, 0.4f);
            bool stillLungingI = s.Phase == NibblerPhase.Lunging;
            float overAt = Time.time;
            player.TeleportToDeck(BiteHostSea);
            yield return AutoTest.UntilGameTime(() => s.Phase != NibblerPhase.Lunging, 5f);
            float leftI = Time.time - overAt;
            bool hidingI = s.Phase == NibblerPhase.Hiding;
            yield return AutoTest.UntilGameTime(() => false, 3f);
            t.Report("overboardLeftLungingAfterS", leftI);
            t.Report("targetOverboardEndsTheLunge", atHostI && stillLungingI && hidingI && leftI <= 0.3f && s.Bites == bitesI
                && vitals.HealthOf(host) == hHealthI);
            Signal(t, "i-check", hHealthI.ToString(CultureInfo.InvariantCulture));
            yield return WaitSignal(t, "i-seen", 20f);

            // ---- J: outrun; then back at the hull --------------------------------------------------------
            yield return BiteHostTo(BiteJH);
            ResetLoose();
            yield return UntilLooseStill(2f);
            int gaveUpJ = s.GaveUp, bitesJ = s.Bites;
            yield return BiteStart(s, BiteJN, false, started);
            float startJ = start;
            bool atHostJ = ok && s.TargetPlayer == host;
            float nearestJ = float.MaxValue;
            var samplesJ = new List<Vector4>();   // x, z, Time.time, phase
            for (float hop = startJ + BiteHopSeconds; s.Phase == NibblerPhase.Lunging && Time.time < startJ + 6f;)
            {
                nearestJ = Mathf.Min(nearestJ, PunchRules.FlatDistance(player.transform.position, s.Prop.Body.position));
                samplesJ.Add(new Vector4(s.Prop.Body.position.x, s.Prop.Body.position.z, Time.time, (float)s.Phase));
                if (Time.time >= hop)
                {
                    player.TeleportToDeck(BiteHopPick(s.Prop.Body.position, s.Prop.Body.linearVelocity));
                    hop += BiteHopSeconds;
                }
                yield return new WaitForFixedUpdate();
            }
            BiteMark? leftJ = BiteFirst(NibblerPhase.Lunging, startJ, leaving: true);
            float lungedJ = leftJ.HasValue ? leftJ.Value.At - startJ : -1f;
            bool grewlJ = BiteAnyAfter(NibblerPhase.Growling, startJ);
            player.TeleportToDeck(BiteJRest);
            t.Report("outrunNearestM", nearestJ < float.MaxValue ? nearestJ : -1f);
            t.Report("outrunSecondSecondMps", BiteSpeed(samplesJ, startJ + 1f, startJ + 2f, false));   // for the notes: a run that lasts
            t.Report("outrunGaveUpBy", s.GaveUp - gaveUpJ);
            t.Report("outrunGivesUpS", atHostJ && s.GaveUp == gaveUpJ + 1 && s.Bites == bitesJ && !grewlJ ? lungedJ : float.NaN, 3.9f, 4.4f);
            yield return AutoTest.UntilGameTime(() => BiteFirst(NibblerPhase.Walking, startJ) != null, 30f);
            BiteMark? walkJ = BiteFirst(NibblerPhase.Walking, startJ);
            t.Report("runFromALungeBackAtTheHullS", walkJ.HasValue ? walkJ.Value.At - startJ : float.NaN, 7.9f, 12.8f);

            // ---- K: the run, the stop and the growl, at the host 4.5 m away ---------------------------------
            yield return BiteJoinerTo(t, "k-stand", null);
            ResetLoose();
            yield return BiteHostTo(BiteKH);
            yield return UntilLooseStill(2f);
            yield return AutoTest.UntilGameTime(() => !s.Dazed && s.Phase != NibblerPhase.WindUp, 3f);
            var samples = new List<Vector4>();   // x, z, Time.time, phase
            yield return BiteStart(s, BiteKN, false, started);
            float startK = start;
            bool atHostK = ok && s.TargetPlayer == host;
            float hostFromK = PunchRules.FlatDistance(player.transform.position, BiteKN);
            samples.Add(new Vector4(s.Prop.Body.position.x, s.Prop.Body.position.z, Time.time, (float)s.Phase));
            while (Time.time < startK + 2.05f)
            {
                yield return new WaitForFixedUpdate();
                Vector3 p = s.Prop.Body.position;
                samples.Add(new Vector4(p.x, p.z, Time.time, (float)s.Phase));
            }
            yield return AutoTest.UntilGameTime(() => BiteFirst(NibblerPhase.Growling, startK, leaving: true) != null, 4f);
            BiteMark? growlK = BiteFirst(NibblerPhase.Growling, startK);
            BiteMark? leftK = BiteFirst(NibblerPhase.Growling, startK, leaving: true);
            t.Report("runHostFromM", hostFromK);
            t.Report("lungeRunsAtThreeMps", atHostK ? BiteSpeed(samples, startK + 0.3f, float.MaxValue, true) : float.NaN, 2.5f, 3.3f);
            t.Report("stopsAboutAMetreShort", atHostK && growlK.HasValue ? growlK.Value.TargetM : float.NaN, 0.7f, 1.3f);
            t.Report("growlLastsOneSecondS", growlK.HasValue && leftK.HasValue ? leftK.Value.At - growlK.Value.At : float.NaN, 0.9f, 1.2f);
            yield return AutoTest.UntilGameTime(() => false, 0.3f);

            // ---- L: the host swimming and the joiner out cold: nobody to lunge at ---------------------------
            yield return BiteJoinerTo(t, "l-stand", BiteLJ);
            CrewVitals.OutColdSeconds = 60f;
            bool coldL = vitals.HostHurt(joiner, VitalsRules.MaxHealth);
            yield return AutoTest.UntilGameTime(() => !s.Dazed && s.Phase != NibblerPhase.WindUp, 3f);
            yield return BiteHostSwim();
            PutDown(s.Prop, BiteLN);
            yield return new WaitForFixedUpdate();
            NibblerPhase phaseL = s.Phase;
            int lungesL = s.Lunges;
            bool startsL = s.HostStartLunge(false);
            t.Report("sleeperWasCold", coldL && vitals.IsOutCold(joiner));
            t.Report("noLungeAtASwimmerOrASleeper", coldL && vitals.IsOutCold(joiner) && player.Swimming && !startsL && s.Phase == phaseL
                && s.Lunges == lungesL && swimmerSkipped);
            CrewVitals.OutColdSeconds = coldSeconds0;
            vitals.HostBeginVoyage();   // everyone full and awake again
            yield return BiteHostTo(BiteMH);
            yield return AutoTest.Until(() => !vitals.IsOutCold(joiner), 2f);
            Signal(t, "l-done");

            // ---- M: voyage three, fast rests: none of its own accord ---------------------------------------
            NibblerCrew.FastRest = true;
            crew.HostSpawn(1, 3);
            s = TheNibbler();
            BiteWatchHost(s);
            int restsM = 0;
            float fromM = Time.time;
            yield return AutoTest.UntilGameTime(() => (restsM = BiteRestsEnded(fromM)) >= BiteVoyage3Rests, 150f);
            t.Report("voyage3Rests", restsM);
            t.Report("voyage3Lunges", s != null ? s.Lunges : -1);
            t.Report("noneOfItsOwnAccordOnVoyageThree", s != null && restsM >= BiteVoyage3Rests && s.Lunges == 0);

            // ---- N: voyage five: one of its own accord, and a walk to the hull ------------------------------
            vitals.HostBeginVoyage();
            crew.HostSpawn(1, 5);
            s = TheNibbler();
            BiteWatchHost(s);
            float fromN = Time.time;
            int restsN = 0, walksN = 0;
            yield return AutoTest.UntilGameTime(() =>
            {
                restsN = BiteRestsEnded(fromN);
                walksN = BiteWalksAfterRest(fromN);
                return restsN >= BiteVoyage5Rests || (s != null && s.Lunges >= 1 && walksN >= 1);
            }, 150f);
            t.Report("voyage5Seed", crew.SeedInUse ?? -1);
            t.Report("voyage5Rests", restsN);
            t.Report("voyage5Lunges", s != null ? s.Lunges : -1);
            t.Report("voyage5Walks", walksN);
            t.Report("ofItsOwnAccordOnVoyageFive", s != null && restsN <= BiteVoyage5Rests && s.Lunges >= 1 && walksN >= 1);
            BiteWatchHost(null);

            NibblerCrew.FastRest = false;
            crew.Seed = null;
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            Signal(t, "host-done");
            yield return WaitForPlayerToLeave(joiner, 10f);
        }

        float coldSeconds0 = VitalsRules.OutColdSeconds;   // CrewVitals.OutColdSeconds as the row found it

        // Rests that ran out after `after` (Hiding left for anything but Held, Overboard or Jammed: for Walking or Lunging).
        int BiteRestsEnded(float after)
        {
            int n = 0;
            foreach (var m in biteMarks)
                if (m.At >= after && m.From == NibblerPhase.Hiding && (m.To == NibblerPhase.Walking || m.To == NibblerPhase.Lunging)) n++;
            return n;
        }

        int BiteWalksAfterRest(float after)
        {
            int n = 0;
            foreach (var m in biteMarks) if (m.At >= after && m.From == NibblerPhase.Hiding && m.To == NibblerPhase.Walking) n++;
            return n;
        }

        // The flat path length over [from, to] game time divided by its length; whileLunging: only the stretches in Lunging (to the
        // last of them). -1 when no stretch falls inside.
        static float BiteSpeed(List<Vector4> samples, float from, float to, bool whileLunging)
        {
            float path = 0f, first = -1f, last = -1f;
            for (int i = 1; i < samples.Count; i++)
            {
                Vector4 a = samples[i - 1], b = samples[i];
                if (a.z < from || b.z > to) continue;
                if (whileLunging && (b.w != (float)NibblerPhase.Lunging || a.w != (float)NibblerPhase.Lunging)) continue;
                path += new Vector2(b.x - a.x, b.y - a.y).magnitude;
                if (first < 0f) first = a.z;
                last = b.z;
            }
            if (whileLunging) return first >= 0f && last > first ? path / (last - first) : -1f;
            return first >= 0f ? path / (to - from) : -1f;
        }

        // J: the hop that keeps the host farthest from the Nibbler over the next two hops, by a model of its steering (LungeSpeed,
        // the brain's gain of 10/s, the slippery floor's friction, clamped inside the walls).
        static Vector3 BiteHopPick(Vector3 at, Vector3 velocity)
        {
            Vector2 p = new Vector2(at.x, at.z), v = new Vector2(velocity.x, velocity.z);
            int best = 0;
            float bestScore = float.MinValue;
            for (int i = 0; i < BiteHops.Length; i++)
            {
                Vector2 c = new Vector2(BiteHops[i].x, BiteHops[i].z), p1 = p, v1 = v;
                float near = BiteModel(ref p1, ref v1, c);
                float next = float.MinValue;
                for (int j = 0; j < BiteHops.Length; j++)
                {
                    Vector2 p2 = p1, v2 = v1;
                    next = Mathf.Max(next, BiteModel(ref p2, ref v2, new Vector2(BiteHops[j].x, BiteHops[j].z)));
                }
                float score = Mathf.Min(near, next);
                if (score > bestScore) { bestScore = score; best = i; }
            }
            return BiteHops[best];
        }

        // One hop's worth (BiteHopSeconds) of the model chasing target; returns the nearest it came.
        static float BiteModel(ref Vector2 p, ref Vector2 v, Vector2 target)
        {
            const float dt = 0.02f, gain = 10f, friction = 1.18f;
            const float inX = Dinghy.HalfBeam - Dinghy.WallThickness - Nibbler.Radius, inZ = Dinghy.HalfLength - Dinghy.WallThickness - Nibbler.Radius;
            float nearest = float.MaxValue;
            for (float k = 0f; k < BiteHopSeconds; k += dt)
            {
                Vector2 to = target - p;
                float d = to.magnitude;
                Vector2 want = d > 0.05f ? to / d * Mathf.Min(NibblerBrain.LungeSpeed, d * 4f) : Vector2.zero;
                Vector2 a = (want - v) * gain;
                if (v.sqrMagnitude > 1e-6f) a -= v.normalized * friction;
                v += a * dt;
                p += v * dt;
                p = new Vector2(Mathf.Clamp(p.x, -inX, inX), Mathf.Clamp(p.y, -inZ, inZ));
                nearest = Mathf.Min(nearest, (target - p).magnitude);
            }
            return nearest;
        }

        // ---- joiner ----------------------------------------------------------------------------

        // What the joiner's window saw of one lunge, polled once a frame.
        sealed class BiteSeen
        {
            public int Health0, HealthEnd, Chomps, GrowlStarts;
            public float FellAt = -1f, GrowlAt = -1f, LeftGrowlAt = -1f, HeldAt = -1f, HidingAt = -1f;
            public bool SawLunging, SawGrowling, SawHeld, AlarmThrough = true, TargetThrough = true, AngryThrough = true, LungingBeforeGrowling;
        }

        // Joiner: goes where the host says (its signal: "x z", or "sea" for over the side) and says so.
        IEnumerator BiteGoWhenTold(AutoTest t, string name, float timeout)
        {
            yield return WaitSignal(t, name, timeout);
            string text = SignalText(t, name);
            if (text == BiteSea)
            {
                player.MoveInput = Vector3.zero;
                player.TeleportToDeck(new Vector3(-2.3f, 0.1f, 0.8f));
                yield return AutoTest.UntilGameTime(() => player.Swimming, 3f);
            }
            else
            {
                string[] f = text.Split(' ');
                if (f.Length == 2)
                    yield return RevSettle(BiteDeck(float.Parse(f[0], CultureInfo.InvariantCulture), float.Parse(f[1], CultureInfo.InvariantCulture)));
            }
            Signal(t, name + "-at");
        }

        // Joiner: watches its copy for `seconds` of game time, calling tick each frame (with the seconds since its copy entered
        // Growling, or -1). The "!" is judged on frames whose phase was already the same the frame before (the looks draw it in
        // LateUpdate, after this poll).
        IEnumerator BiteWatch(Nibbler s, int target, bool angry, float seconds, Action<float> tick, BiteSeen seen)
        {
            var vitals = CrewVitals.Instance;
            int me = session.LocalId;
            seen.Health0 = vitals.HealthOf(me);
            int growls0 = s.GrowlStarts, chomps0 = CodeSounds.Played(CodeSounds.Chomp);
            Action<int, int, int> onHealth = (p, before, after) => { if (p == me && after < before && seen.FellAt < 0f) seen.FellAt = Time.time; };
            vitals.HealthChanged += onHealth;
            NibblerPhase was = s.Phase;
            for (float end = Time.time + seconds; Time.time < end;)
            {
                NibblerPhase ph = s.Phase;
                if (ph != was)
                {
                    if (ph == NibblerPhase.Growling && seen.GrowlAt < 0f) { seen.GrowlAt = Time.time; seen.LungingBeforeGrowling = seen.SawLunging; }
                    if (was == NibblerPhase.Growling && seen.LeftGrowlAt < 0f) seen.LeftGrowlAt = Time.time;
                }
                else if (ph == NibblerPhase.Lunging || ph == NibblerPhase.Growling)
                {
                    if (ph == NibblerPhase.Lunging) seen.SawLunging = true; else seen.SawGrowling = true;
                    seen.AlarmThrough &= s.AlarmShown;
                    seen.TargetThrough &= s.TargetPlayer == target;
                    seen.AngryThrough &= s.Angry == angry;
                }
                if (ph == NibblerPhase.Held) seen.SawHeld = true;
                if (seen.LeftGrowlAt >= 0f)
                {
                    if (ph == NibblerPhase.Held && seen.HeldAt < 0f) seen.HeldAt = Time.time;
                    if (ph == NibblerPhase.Hiding && seen.HidingAt < 0f) seen.HidingAt = Time.time;
                }
                was = ph;
                tick?.Invoke(seen.GrowlAt >= 0f ? Time.time - seen.GrowlAt : -1f);
                yield return null;
            }
            vitals.HealthChanged -= onHealth;
            seen.HealthEnd = vitals.HealthOf(me);
            seen.GrowlStarts = s.GrowlStarts - growls0;
            seen.Chomps = CodeSounds.Played(CodeSounds.Chomp) - chomps0;
        }

        bool BiteRayHits(Nibbler s) =>
            Physics.Raycast(player.Eye, player.LookDirection, out RaycastHit hit, Carry.ReachM, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && hit.rigidbody == s.Prop.Body;

        IEnumerator LungeJoiner(AutoTest t, CrewVitals vitals, NibblerCrew crew)
        {
            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) { yield return LeaveSession(); yield break; }
            int me = session.LocalId;
            const int host = NetSession.HostId;
            yield return WaitSignal(t, "ready", 60f);
            int id = int.TryParse(SignalText(t, "ready"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : -1;
            yield return AutoTest.Until(() => crew.ById(id) != null, 5f);
            Nibbler s = crew.ById(id);
            t.Report("joinerHasNibbler", s != null);
            if (s == null) { yield return LeaveSession(); yield break; }

            // ---- B: bitten standing still ----------------------------------------------------------------
            yield return BiteGoWhenTold(t, "b-stand", 60f);
            yield return WaitSignal(t, "b-go", 20f);
            var b = new BiteSeen();
            yield return BiteWatch(s, me, false, 3.5f, null, b);
            float hideB = b.LeftGrowlAt >= 0f && b.HidingAt >= 0f ? b.HidingAt - b.LeftGrowlAt : -1f;
            t.Report("joinerBiteHealthBefore", b.Health0);
            t.Report("joinerBiteHealthAfter", b.HealthEnd);
            t.Report("joinerBiteHidingAfterSnapS", hideB);
            t.Report("joinerChompsHeard", b.Chomps);
            t.Report("standingStillIsBitten", b.HealthEnd == b.Health0 - 1 && b.FellAt >= 0f && hideB >= 0f && hideB <= 0.2f);
            Signal(t, "b-seen");

            // ---- C: steps back 2.5 m, 0.5 s into the growl ----------------------------------------------
            yield return BiteGoWhenTold(t, "c-stand", 60f);
            yield return WaitSignal(t, "c-go", 20f);
            var c = new BiteSeen();
            bool stepped = false;
            yield return BiteWatch(s, me, false, 4f, since =>
            {
                if (!stepped && since >= 0.5f) { stepped = true; player.TeleportToDeck(BiteCJAway); }
            }, c);
            float heldC = c.LeftGrowlAt >= 0f && c.HeldAt >= 0f ? c.HeldAt - c.LeftGrowlAt : -1f;
            float hideC = c.LeftGrowlAt >= 0f && c.HidingAt >= 0f ? c.HidingAt - c.LeftGrowlAt : -1f;
            t.Report("joinerMissHeldAfterSnapS", heldC);
            t.Report("joinerMissHidingAfterSnapS", hideC);
            t.Report("steppingBackIsAMiss", stepped && c.HealthEnd == c.Health0 && heldC >= 0f && heldC <= 0.2f && hideC >= 0.9f && hideC <= 1.3f);
            Signal(t, "c-seen");

            // ---- D: an angry lunge at this player: grabs refused; what it looks like -----------------------
            yield return BiteGoWhenTold(t, "d-stand", 60f);
            yield return WaitSignal(t, "d-go", 20f);
            string[] dg = SignalText(t, "d-go").Split(' ');
            int hostTarget = dg.Length == 2 ? int.Parse(dg[0], CultureInfo.InvariantCulture) : -2;
            bool hostAngry = dg.Length == 2 && dg[1] == "1";
            var d = new BiteSeen();
            bool tried = false, sent = false, shot = false, everMine = false;
            float triedAt = -1f;
            yield return BiteWatch(s, hostTarget, hostAngry, 3.5f, since =>
            {
                bool lunging = s.Phase == NibblerPhase.Lunging || s.Phase == NibblerPhase.Growling;
                if (lunging) player.LookAt(s.transform.position);
                everMine |= s.Prop.Holder == me;
                if (!tried && s.Phase == NibblerPhase.Lunging && PunchRules.FlatDistance(player.transform.position, s.transform.position) <= 2.6f && BiteRayHits(s))
                {
                    tried = true;
                    triedAt = Time.time;
                    carry.TryGrab();
                }
                if (tried && !sent && Time.time >= triedAt + 0.25f)
                {
                    sent = true;
                    session.ToHost(new GrabRequestMsg { Prop = s.Prop.Id }, true);
                    Signal(t, "d-sent", s.Phase == NibblerPhase.Lunging || s.Phase == NibblerPhase.Growling ? "1" : "0");
                }
                if (!shot && since >= 0.3f && s.Phase == NibblerPhase.Growling)
                {
                    shot = true;
                    t.StartCoroutine(t.Shot("lunge-growl"));
                }
            }, d);
            if (!sent) Signal(t, "d-sent", "0");
            t.Report("joinerTriedTheGrab", tried);
            t.Report("angryCannotBeGrabbed", tried && sent && !everMine);
            t.Report("joinerGrowlStarts", d.GrowlStarts);
            t.Report("joinerSeesTheLunge", hostTarget == me && hostAngry && d.SawLunging && d.SawGrowling && d.LungingBeforeGrowling && d.TargetThrough
                && d.AngryThrough && d.GrowlStarts == 1 && d.AlarmThrough && shot);
            Signal(t, "d-seen");
            yield return AutoTest.UntilGameTime(() => carry.Held == null, 2f);

            // ---- E, F: punched by the host; this player keeps its health ----------------------------------
            foreach (string step in new[] { "e", "f" })
            {
                yield return BiteGoWhenTold(t, step + "-stand", 60f);
                yield return WaitSignal(t, step + "-go", 20f);
                var e = new BiteSeen();
                int h0 = vitals.HealthOf(me);
                yield return BiteWatch(s, me, false, 2.5f, null, e);
                yield return WaitSignal(t, step + "-check", 20f);
                t.Report(step == "e" ? "joinerPunchLungeHealth" : "joinerPunchGrowlHealth", vitals.HealthOf(me));
                t.Report(step == "e" ? "punchEndsTheLunge" : "punchEndsTheGrowl", e.SawHeld && e.FellAt < 0f && vitals.HealthOf(me) == h0
                    && (step == "e" ? !e.SawGrowling : e.SawGrowling));
                Signal(t, step + "-seen");
            }

            // ---- G: grabs it as it runs at the host --------------------------------------------------------
            yield return BiteGoWhenTold(t, "g-stand", 60f);
            yield return WaitSignal(t, "g-go", 20f);
            int hostHealthG = vitals.HealthOf(host);
            float lastTry = -10f;
            bool held = false;
            for (float end = Time.time + 3f; Time.time < end && !held;)
            {
                player.LookAt(s.transform.position);
                bool running = s.Phase == NibblerPhase.Lunging || s.Phase == NibblerPhase.Growling;   // as it passes, not before
                if (running && Time.time >= lastTry + 0.6f && carry.Held == null && BiteRayHits(s) && PunchRules.FlatDistance(player.transform.position, s.transform.position) <= 2.4f)
                {
                    lastTry = Time.time;
                    carry.TryGrab();
                }
                held = s.Prop.Holder == me && carry.Held == s.Prop;
                yield return null;
            }
            yield return WaitSignal(t, "g-check", 20f);
            t.Report("joinerGrabbedTheLunge", held);
            t.Report("grabEndsAnOrdinaryLunge", held && s.Phase == NibblerPhase.Held && vitals.HealthOf(host) == hostHealthG);
            player.Pitch = 30f;
            yield return null;
            carry.Drop();
            Signal(t, "g-seen");

            // ---- I: the host over the side; its health here 3 s later ---------------------------------------
            yield return WaitSignal(t, "i-check", 60f);
            int hostHealthI = int.TryParse(SignalText(t, "i-check"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int hi) ? hi : -1;
            yield return AutoTest.Until(() => false, 0.3f);
            t.Report("joinerSwimmerHealth", vitals.HealthOf(host));
            t.Report("targetOverboardEndsTheLunge", hostHealthI >= 0 && vitals.HealthOf(host) == hostHealthI);
            Signal(t, "i-seen");

            // ---- K: over the side; L: out cold on deck ------------------------------------------------------
            yield return BiteGoWhenTold(t, "k-stand", 90f);
            yield return BiteGoWhenTold(t, "l-stand", 60f);
            yield return WaitSignal(t, "l-done", 30f);
            yield return AutoTest.Until(() => !player.OutCold, 3f);

            yield return WaitSignal(t, "host-done", 290f);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            yield return LeaveSession();
        }
    }
}
