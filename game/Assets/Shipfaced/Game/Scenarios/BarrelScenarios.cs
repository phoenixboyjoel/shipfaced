using System;
using System.Collections;
using System.Globalization;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // Hurt and the barrels, stage 2, task 5: E on a cargo barrel with empty hands takes a swig (two points back, one more level of
    // wobble, four to a barrel), and the host keeps each player's wobble level (CrewVitals), in the dinghy scene, paired. Sea calm,
    // under way, slosh off in both windows, bilge kept dry, no Nibblers, CrewVitals.Hurting on, CrewVitals.OutColdSeconds 60 (so
    // nobody wakes by the count unless a step shortens it) and CrewVitals.WobbleDecaySeconds 600 (so no level falls by itself until
    // the steps that time it set 3, then 30); all put back. vitals.HostBeginVoyage() first. Every host swig is player.LookAt(the
    // barrel), a frame, then carry.PressUse(), with at least 0.95 s before the next. In order:
    //   K1  two swigs at barrel 0, then HostBeginVoyage: 4 in each barrel in both windows (twelveForTheBoat).
    //   K2  1.5 m from barrel 0, looking at it: AimedUse gives Barrel 0 and the prompt is Copy.Swig (aimsAtTheBarrel; swig-prompt).
    //   K3  the host at 2 swigs at barrel 0: 4 in both windows within 0.5 s, barrel 0 at 3 (swigGivesTwo).
    //   K4  at 4, a swig: 5 (neverAboveFive). K5 at 5, a swig: still 5, one more wobble, one fewer swig (fullHealthStillWobbles).
    //   K6  one more at barrel 0 and two at barrel 1, six in all: wobble 5 in both windows (wobbleUpToFive).
    //   K7  a fifth at barrel 0: gave false in both windows, nothing changes, the prompt says empty (fourSwigsABarrel).
    //   K8  two presses 0.3 s apart at barrel 2: one swig; two straight requests 0.1 s apart from the joiner: one and one refused
    //       (swigGapS).
    //   K9  site 3 leaking and barrel 2 both in view: looking at the barrel E swigs, looking at the site it does not
    //       (swigBesideALeakingHole).
    //   K10 a tape roll in each pair of hands: no barrel for the host's E, the joiner's straight request refused (fullHandsNoSwig).
    //   K11 barrel 1 jammed into site 0: not a candidate, a straight request refused; pulled out it gives, as it held
    //       (jammedBarrelNoDrink).
    //   K12 barrel 1 over the side: a straight request refused while it floats; hooked back it gives (overboardBarrelNoDrink).
    //   K13 the joiner holding barrel 2: not a candidate for the host, the host's own straight request refused (heldBarrelNoDrink).
    //   K14 barrel 2 with one left, both windows ask in the same moment: one gave true (lastSwigGoesToOne).
    //   Then a hull reset and under way again (every barrel full; the reset leaves props where they lie, so the three barrels are
    //   put back on their spawns by hand).
    //   K15 the joiner 4.5 m away (hostRefusesAFarSwig); K16 out cold beside barrel 0 (hostRefusesASleepersSwig); K17 in the
    //       sea by barrel 2 (hostRefusesASwimmersSwig): each straight request refused.
    //   K18 decay 3 s: level 2 falls to 1 three seconds after the first swig, then to 0 (wobbleFallsS).
    //   K20 decay back at 30, level 2, then HostBeginVoyage: 0 in both windows (castOffClearsTheWobble).
    //   K19 level 3, out cold, brought round by the joiner: still 3 (wakingKeepsTheWobble).
    //   K21 after a hull reset (at the dock): the host's own straight request refused (noSwigAtTheDock).
    sealed partial class FixScenarios
    {
        static void RegisterBarrels(Func<FixScenarios> get)
        {
            AutoTest.Register("barrels", Scene, t => get().BarrelsRow(t));
        }

        static readonly Vector3 BrlAimSpot = new(-0.5f, 0.1f, 0.8f);       // 1.5 m (flat) from barrel 0's spawn
        static readonly Vector3 BrlMid = new(0f, 0.1f, 1.0f);              // within 2 m of all three barrels' spawns
        static readonly Vector3 BrlLeakSpot = new(0.3f, 0.1f, 0.0f);       // site 3 and barrel 2 both in reach, 27 degrees apart
        static readonly Vector3 BrlJoinerIdle = new(0.4f, 0.1f, -1.0f);    // out of the way
        static readonly Vector3 BrlJoinerBy2 = new(0.5f, 0.1f, 0.75f);     // 0.95 m from barrel 2's spawn, clear of the buckets
        static readonly Vector3 BrlJoinerBy1 = new(0.2f, 0.1f, 1.2f);      // 1.1 m from barrel 1's spawn
        static readonly Vector3 BrlJoinerRail = new(1.1f, 0.1f, 0.9f);     // by the starboard rail, between the buckets and barrel 2
        static readonly Vector3 BrlJoinerHold = new(0.3f, 0.1f, 0.3f);     // holds barrel 2 out astern from here
        static readonly Vector3 BrlHookSpot = new(0.5f, 0.1f, 0.0f);
        static readonly Vector3 BrlJoinerFar = new(-0.5f, 0.1f, -2.2f);    // 4.5 m from barrel 0's spawn
        static readonly Vector3 BrlJoinerBy0 = new(-0.5f, 0.1f, 1.3f);     // 1 m from barrel 0's spawn
        static readonly Vector3 BrlJoinerSea = new(1.85f, 0.1f, 2.4f);     // just outside the starboard wall, forward of barrel 2 (it drifts aft)
        static readonly Vector3 BrlJoinerRevive = new(0f, 0.1f, -0.5f);    // 1.5 m from BrlMid
        static readonly Vector3 BrlOverSide = new(Dinghy.HalfBeam + 1.2f, 0.4f, 0.9f);
        const int BrlLeakSite = 3, BrlJamSite = 0;
        const float BrlGap = 0.95f;   // between one window's swigs (the client gap is 0.8 s)

        int[] brlGave = new int[3], brlEmpty = new int[3];
        int brlLastPlayer = -1;

        IEnumerator BarrelsRow(AutoTest t)
        {
            var vitals = CrewVitals.Instance;
            t.Report("hasVitals", vitals != null);
            if (vitals == null) yield break;
            float slosh = GameSettings.SloshExaggeration;   // put back afterwards, never saved
            bool hurting = CrewVitals.Hurting;
            float coldSeconds = CrewVitals.OutColdSeconds, decay = CrewVitals.WobbleDecaySeconds;
            GameSettings.SloshExaggeration = 0f;
            CrewVitals.Hurting = true;
            CrewVitals.OutColdSeconds = 60f;
            CrewVitals.WobbleDecaySeconds = 600f;
            brlGave = new int[3];
            brlEmpty = new int[3];
            Action<int, int, bool> onSwig = (p, b, gave) =>
            {
                if (b < 0 || b > 2) return;
                if (gave) brlGave[b]++; else brlEmpty[b]++;
                brlLastPlayer = p;
            };
            vitals.Swigged += onSwig;
            if (t.IsHost) yield return BarrelsHost(t, vitals); else yield return BarrelsJoiner(t, vitals);
            vitals.Swigged -= onSwig;
            carry.UseHeld = false;
            player.MoveInput = Vector3.zero;
            CrewVitals.WobbleDecaySeconds = decay;
            CrewVitals.OutColdSeconds = coldSeconds;
            CrewVitals.Hurting = hurting;
            GameSettings.SloshExaggeration = slosh;
        }

        bool AllBarrelsFull(CrewVitals vitals) => vitals.SwigsLeft(0) == 4 && vitals.SwigsLeft(1) == 4 && vitals.SwigsLeft(2) == 4;

        // The three barrels' swigs as one number, barrel 0 in the hundreds (444 when all are full).
        float BarrelsText(CrewVitals vitals) => vitals.SwigsLeft(0) * 100 + vitals.SwigsLeft(1) * 10 + vitals.SwigsLeft(2);

        void BrlSend(int prop) => session.ToHost(new SwigRequestMsg { Prop = prop }, true);

        static string FloatText(float v) => v.ToString("R", CultureInfo.InvariantCulture);

        static float SignalFloat(AutoTest t, string name) =>
            float.TryParse(SignalText(t, name), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : float.NaN;

        // Teleports to spot and lets the other window's record of this player catch up.
        IEnumerator BrlStand(Vector3 spot)
        {
            player.MoveInput = Vector3.zero;
            player.TeleportToDeck(spot);
            yield return AutoTest.UntilGameTime(() => false, 0.3f);
        }

        // Host: looks at the barrel and presses E as a player would, then waits BrlGap. aimOk records whether AimedUse gave it.
        bool brlAimOk = true;
        IEnumerator BrlSwig(int prop)
        {
            NetProp b = props.ById(prop);
            if (b == null) { brlAimOk = false; yield break; }
            player.LookAt(b.Body.position);
            yield return null;
            Carry.UseKind k = carry.AimedUse(out int id);
            if (k != Carry.UseKind.Barrel || id != prop)
            {
                brlAimOk = false;
                Debug.Log("FixScenarios: barrels: aimed " + k + " " + id + " at barrel " + prop + " from " + player.transform.position + " (barrel at "
                    + b.Body.position + ", mode " + b.Mode + ", holder " + b.Holder + ", kinematic " + b.Body.isKinematic + ")");
            }
            carry.PressUse();
            yield return new WaitForSeconds(BrlGap);
        }

        // Stands on deck about 1.1 m from the barrel, toward the middle of the boat (for one whose place is not known).
        IEnumerator BrlFace(NetProp b)
        {
            Vector3 at = b.Body.position;
            Vector3 dir = new Vector3(-at.x, 0f, -at.z);
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.back;
            Vector3 stand = at + dir * 1.1f;
            stand = new Vector3(Mathf.Clamp(stand.x, -1.05f, 1.05f), 0.1f, Mathf.Clamp(stand.z, -2.5f, 2.5f));
            yield return BrlStand(stand);
        }

        // ---- host ------------------------------------------------------------------------------

        IEnumerator BarrelsHost(AutoTest t, CrewVitals vitals)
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
            t.StartCoroutine(KeepDry());
            sim.HostCastOff();
            vitals.HostBeginVoyage();
            NetProp b0 = props.ById(0), b1 = props.ById(1), b2 = props.ById(2);
            t.Report("cargoIdsAreTheCrates", b0 != null && b1 != null && b2 != null && b0 == Crate(0) && b1 == Crate(1) && b2 == Crate(2));
            yield return BrlStand(BrlMid);
            Signal(t, "ready");
            yield return WaitSignal(t, "j-ready", 30f);

            // ---- K1: two swigs, then the voyage begins ----------------------------------------------
            yield return BrlSwig(0);
            yield return BrlSwig(0);
            int leftBefore = vitals.SwigsLeft(0);
            vitals.HostBeginVoyage();
            int swigsAtClear = vitals.HostSwigs;
            Signal(t, "k1-begun");
            yield return AutoTest.Until(() => AllBarrelsFull(vitals), 0.5f);
            t.Report("swigsLeftBeforeCastOff", leftBefore);
            t.Report("barrelsAfterCastOff", BarrelsText(vitals));
            t.Report("twelveForTheBoat", leftBefore == 2 && AllBarrelsFull(vitals) && vitals.WobbleOf(host) == 0);
            yield return WaitSignal(t, "j-k1", 10f);

            // ---- K2: aimed at, with the prompt ------------------------------------------------------
            yield return BrlStand(BrlAimSpot);
            player.LookAt(b0.Body.position);
            yield return null;
            yield return null;
            Carry.UseKind kind = carry.AimedUse(out int id);
            string prompt = carry.Prompt;
            float flat = Horizontal(b0.Body.position - player.transform.position);
            t.Report("aimFlatM", flat);
            t.Report("aimKind", (int)kind);
            t.Report("aimId", id);
            t.Report("aimsAtTheBarrel", kind == Carry.UseKind.Barrel && id == 0 && prompt == Copy.Swig && Mathf.Abs(flat - 1.5f) < 0.1f);
            yield return t.Shot("swig-prompt");

            // ---- K3: at 2, a swig gives two ---------------------------------------------------------
            yield return BrlStand(BrlMid);
            bool hurt3 = vitals.HostHurt(host, 3);
            int health3 = vitals.HealthOf(host);
            yield return WaitSignal(t, "j-k3-ready", 10f);
            int swigs3 = vitals.HostSwigs;
            int gulps0 = CodeSounds.Played(CodeSounds.Gulp);
            player.LookAt(b0.Body.position);
            yield return null;
            string sentAt = Ticks();
            float pressedRt = Time.realtimeSinceStartup;
            carry.PressUse();
            Signal(t, "k3-swig", sentAt);
            yield return AutoTest.Until(() => vitals.HealthOf(host) == 4 && vitals.SwigsLeft(0) == 3, 0.5f);
            float took3 = vitals.HealthOf(host) == 4 ? Time.realtimeSinceStartup - pressedRt : float.NaN;
            t.Report("healthBeforeSwig", health3);
            t.Report("hostSwigHealS", took3);
            t.Report("swigGivesTwo", hurt3 && health3 == 2 && vitals.HealthOf(host) == 4 && vitals.HostSwigs == swigs3 + 1
                && vitals.SwigsLeft(0) == 3 && took3 <= 0.5f);
            yield return new WaitForSeconds(BrlGap);
            t.Report("gulpsPlayed", CodeSounds.Played(CodeSounds.Gulp) - gulps0);
            yield return WaitSignal(t, "j-k3-done", 10f);

            // ---- K4: at 4, a swig: 5 ----------------------------------------------------------------
            int health4 = vitals.HealthOf(host);
            yield return BrlSwig(0);
            t.Report("healthAfterSwigAt4", vitals.HealthOf(host));
            t.Report("neverAboveFive", health4 == 4 && vitals.HealthOf(host) == 5 && vitals.SwigsLeft(0) == 2);

            // ---- K5: at 5, still a swig -------------------------------------------------------------
            int w5 = vitals.WobbleOf(host), l5 = vitals.SwigsLeft(0), s5 = vitals.HostSwigs;
            yield return BrlSwig(0);
            t.Report("wobbleBeforeFullSwig", w5);
            t.Report("wobbleAfterFullSwig", vitals.WobbleOf(host));
            t.Report("fullHealthStillWobbles", vitals.HealthOf(host) == 5 && vitals.WobbleOf(host) == w5 + 1 && vitals.SwigsLeft(0) == l5 - 1
                && vitals.HostSwigs == s5 + 1);

            // ---- K6: six in all, across two barrels: wobble 5 ---------------------------------------
            yield return BrlSwig(0);
            yield return BrlSwig(1);
            yield return BrlSwig(1);
            int six = vitals.HostSwigs - swigsAtClear;
            Signal(t, "k6");
            t.Report("swigsSinceCastOff", six);
            t.Report("hostWobble", vitals.WobbleOf(host));
            t.Report("wobbleUpToFive", six == 6 && vitals.WobbleOf(host) == 5 && vitals.SwigsLeft(0) == 0 && vitals.SwigsLeft(1) == 2);
            yield return WaitSignal(t, "j-k6", 10f);

            // ---- K7: a fifth at a barrel that gave four ---------------------------------------------
            int h7 = vitals.HealthOf(host), w7 = vitals.WobbleOf(host), gave7 = brlGave[0], empty7 = brlEmpty[0], s7 = vitals.HostSwigs;
            int hollows0 = CodeSounds.Played(CodeSounds.Hollow);
            yield return BrlSwig(0);
            string prompt7 = carry.Prompt;
            t.Report("emptySwigs", brlEmpty[0] - empty7);
            t.Report("hollowsPlayed", CodeSounds.Played(CodeSounds.Hollow) - hollows0);
            t.Report("fourSwigsABarrel", brlEmpty[0] == empty7 + 1 && brlGave[0] == gave7 && vitals.HostSwigs == s7 && vitals.HealthOf(host) == h7
                && vitals.WobbleOf(host) == w7 && vitals.SwigsLeft(0) == 0 && prompt7 == Copy.BarrelEmpty);
            Signal(t, "k7");
            yield return WaitSignal(t, "j-k7", 10f);

            // ---- K8: the gaps -----------------------------------------------------------------------
            int s8 = vitals.HostSwigs;
            player.LookAt(b2.Body.position);
            yield return null;
            carry.PressUse();
            yield return new WaitForSeconds(0.3f);
            carry.PressUse();
            yield return new WaitForSeconds(BrlGap);
            int pressSwigs = vitals.HostSwigs - s8;
            Signal(t, "k8-stand");
            yield return WaitSignal(t, "k8-ready", 20f);
            yield return new WaitForSeconds(0.4f);   // the host's record of where the joiner stands catches up
            int s8b = vitals.HostSwigs, r8 = vitals.HostSwigsRefused;
            Signal(t, "k8-send");
            yield return WaitSignal(t, "k8-sent", 10f);
            yield return AutoTest.Until(() => vitals.HostSwigs >= s8b + 1 && vitals.HostSwigsRefused >= r8 + 1, 1f);
            yield return new WaitForSeconds(0.3f);
            t.Report("pressSwigs", pressSwigs);
            t.Report("straightSwigs", vitals.HostSwigs - s8b);
            t.Report("straightRefused", vitals.HostSwigsRefused - r8);
            t.Report("swigGapS", pressSwigs == 1 && vitals.HostSwigs == s8b + 1 && vitals.HostSwigsRefused == r8 + 1);

            // ---- K9: beside a leaking hole ----------------------------------------------------------
            sim.HostHit(BrlLeakSite);
            sim.HostHit(BrlLeakSite);
            yield return BrlStand(BrlLeakSpot);
            player.LookAt(b2.Body.position);
            yield return null;
            yield return null;
            Carry.UseKind kindB = carry.AimedUse(out int idB);
            bool siteInView = carry.AimedSite() == BrlLeakSite;
            int s9 = vitals.HostSwigs;
            carry.PressUse();
            yield return new WaitForSeconds(BrlGap);
            int tookB = vitals.HostSwigs - s9;
            player.LookAt(SitePos(BrlLeakSite));
            yield return null;
            yield return null;
            Carry.UseKind kindS = carry.AimedUse(out int idS);
            bool barrelInView = UseRules.InView(player.transform.position, player.Eye, player.LookDirection, b2.Body.position,
                UseRules.BarrelReachM, UseRules.ConeDeg);
            float apart = Vector3.Angle(b2.Body.position - player.Eye, SitePos(BrlLeakSite) - player.Eye);
            int s9b = vitals.HostSwigs;
            carry.PressUse();
            yield return new WaitForSeconds(BrlGap);
            int tookS = vitals.HostSwigs - s9b;
            t.Report("leakBarrelKind", (int)kindB);
            t.Report("leakSiteKind", (int)kindS);
            t.Report("leakApartDeg", apart);
            t.Report("swigsLookingAtBarrel", tookB);
            t.Report("swigsLookingAtSite", tookS);
            t.Report("swigBesideALeakingHole", SiteOf(BrlLeakSite).Leaking && siteInView && barrelInView && kindB == Carry.UseKind.Barrel && idB == 2
                && tookB == 1 && kindS == Carry.UseKind.Site && idS == BrlLeakSite && tookS == 0);

            // ---- K10: full hands --------------------------------------------------------------------
            NetProp tape0 = Tool(ToolKind.TapeRoll, 0);
            bool grabbed = false;
            yield return Grab(tape0, g => grabbed = g);
            yield return BrlStand(BrlMid);
            player.LookAt(b1.Body.position);
            yield return null;
            yield return null;
            Carry.UseKind kindT = carry.AimedUse(out _);
            string promptT = carry.Prompt;
            Signal(t, "k10-stand");
            yield return WaitSignal(t, "k10-ready", 30f);
            yield return new WaitForSeconds(0.4f);
            NetProp tape1 = Tool(ToolKind.TapeRoll, 1);
            bool joinerHolds = tape1 != null && tape1.Holder == joiner;
            int s10 = vitals.HostSwigs, r10 = vitals.HostSwigsRefused;
            Signal(t, "k10-send");
            yield return WaitSignal(t, "k10-sent", 10f);
            yield return AutoTest.Until(() => vitals.HostSwigsRefused >= r10 + 1, 1f);
            yield return new WaitForSeconds(0.3f);
            t.Report("tapeAimKind", (int)kindT);
            t.Report("fullHandsNoSwig", grabbed && carry.Held == tape0 && kindT != Carry.UseKind.Barrel && promptT != Copy.Swig && joinerHolds
                && vitals.HostSwigsRefused == r10 + 1 && vitals.HostSwigs == s10);
            player.Yaw = 180f;   // set the tape down astern
            player.Pitch = 50f;
            yield return null;
            carry.Drop();
            yield return new WaitForSeconds(0.4f);
            yield return WaitSignal(t, "k10-dropped", 10f);

            // ---- K11: jammed --------------------------------------------------------------------------
            sim.HostHit(BrlJamSite);
            sim.HostHit(BrlJamSite);
            Signal(t, "k11-stand");
            int held11 = vitals.SwigsLeft(1);
            yield return Grab(b1, g => grabbed = g);
            yield return StandAt(BrlJamSite, WorkSpot[BrlJamSite]);
            yield return null;
            carry.PressUse();
            yield return AutoTest.Until(() => SiteOf(BrlJamSite).Fix == FixKind.Jam, 2f);
            bool jammed = grabbed && SiteOf(BrlJamSite).Fix == FixKind.Jam && b1.Mode == PropMode.Jammed;
            player.LookAt(b1.Body.position);
            yield return null;
            yield return null;
            Carry.UseKind kindJ = carry.AimedUse(out int idJ);
            yield return WaitSignal(t, "k11-ready", 30f);
            yield return new WaitForSeconds(0.4f);
            int r11 = vitals.HostSwigsRefused, s11 = vitals.HostSwigs;
            Signal(t, "k11-send");
            yield return WaitSignal(t, "k11-sent", 10f);
            yield return AutoTest.Until(() => vitals.HostSwigsRefused >= r11 + 1, 1f);
            yield return new WaitForSeconds(0.3f);
            bool refusedJ = vitals.HostSwigsRefused == r11 + 1 && vitals.HostSwigs == s11;
            int leftJammed = vitals.SwigsLeft(1);
            Signal(t, "k11-pull");
            player.LookAt(SitePos(BrlJamSite));
            yield return null;
            carry.PressUse();
            yield return AutoTest.Until(() => b1.Mode == PropMode.Free && SiteOf(BrlJamSite).Fix != FixKind.Jam, 2f);
            yield return UntilLooseStill(2f);
            int gave11 = brlGave[1];
            yield return BrlSwig(1);
            t.Report("jamAimKind", (int)kindJ);
            t.Report("jamAimId", idJ);
            t.Report("jammedLeft", leftJammed);
            t.Report("pulledOutLeft", vitals.SwigsLeft(1));
            t.Report("jammedBarrelNoDrink", jammed && !(kindJ == Carry.UseKind.Barrel && idJ == 1) && refusedJ && leftJammed == held11
                && brlGave[1] == gave11 + 1 && vitals.SwigsLeft(1) == held11 - 1);
            Signal(t, "k11-done");

            // ---- K12: over the side -------------------------------------------------------------------
            Signal(t, "k12-stand");
            yield return WaitSignal(t, "k12-ready", 20f);
            yield return BrlStand(BrlHookSpot);
            int held12 = vitals.SwigsLeft(1), r12 = vitals.HostSwigsRefused, s12 = vitals.HostSwigs, gave12 = brlGave[1];
            b1.Body.linearVelocity = Vector3.zero;
            b1.Body.angularVelocity = Vector3.zero;
            b1.Body.position = BrlOverSide;
            yield return AutoTest.Until(() => b1.Floating, 3f);
            bool floated = b1.Floating;
            Signal(t, "k12-send");
            yield return WaitSignal(t, "k12-sent", 10f);
            yield return AutoTest.Until(() => vitals.HostSwigsRefused >= r12 + 1, 1f);
            bool refusedF = b1.Floating && vitals.HostSwigsRefused == r12 + 1 && vitals.HostSwigs == s12;
            player.LookAt(b1.transform.position);
            yield return null;
            bool hookSent = carry.TryHook();
            yield return AutoTest.Until(() => b1.Mode == PropMode.Free, 5f);
            yield return UntilLooseStill(2f);
            bool aboard = b1.Mode == PropMode.Free && Dinghy.InFootprint(b1.Body.position);
            int leftF = vitals.SwigsLeft(1);
            Signal(t, "k12-hooked");
            yield return BrlFace(b1);
            yield return BrlSwig(1);
            t.Report("overboardFloated", floated);
            t.Report("overboardRefused", refusedF);
            t.Report("overboardHookedAboard", hookSent && aboard);
            t.Report("overboardBarrelNoDrink", floated && refusedF && hookSent && aboard && leftF == held12 && brlGave[1] == gave12 + 1
                && vitals.SwigsLeft(1) == held12 - 1);
            Signal(t, "k12-done");

            // ---- K13: in the joiner's hands -------------------------------------------------------------
            Signal(t, "k13-grab");
            yield return WaitSignal(t, "k13-holding", 30f);
            yield return new WaitForSeconds(0.5f);
            Vector3 heldAt = b2.Body.position;
            yield return BrlStand(new Vector3(Mathf.Clamp(heldAt.x, -1.05f, 1.05f), 0.1f, Mathf.Clamp(heldAt.z + 1f, -2.5f, 2.5f)));
            player.LookAt(b2.Body.position);
            yield return null;
            yield return null;
            Carry.UseKind kindH = carry.AimedUse(out int idH);
            float heldFlat = Horizontal(b2.Body.position - player.transform.position);
            int r13 = vitals.HostSwigsRefused, s13 = vitals.HostSwigs, left13 = vitals.SwigsLeft(2);
            session.ToHost(new SwigRequestMsg { Prop = 2 }, true);
            yield return AutoTest.Until(() => vitals.HostSwigsRefused >= r13 + 1, 1f);
            yield return new WaitForSeconds(0.3f);
            t.Report("heldAimKind", (int)kindH);
            t.Report("heldFlatM", heldFlat);
            t.Report("heldBarrelNoDrink", b2.Holder == joiner && !(kindH == Carry.UseKind.Barrel && idH == 2) && vitals.HostSwigsRefused == r13 + 1
                && vitals.HostSwigs == s13 && vitals.SwigsLeft(2) == left13 && left13 > 0);
            Signal(t, "k13-done");
            yield return WaitSignal(t, "k13-dropped", 10f);

            // ---- K14: the last swig, asked for twice at once --------------------------------------------
            yield return UntilLooseStill(2f);
            yield return BrlFace(b2);
            int left14 = vitals.SwigsLeft(2), gave14 = brlGave[2], empty14 = brlEmpty[2];
            float b2Flat = Horizontal(b2.Body.position - player.transform.position);
            long goAt = DateTime.UtcNow.Ticks + TimeSpan.TicksPerSecond * 6 / 10;
            Signal(t, "k14-go", goAt.ToString(CultureInfo.InvariantCulture));
            yield return AutoTest.Until(() => DateTime.UtcNow.Ticks >= goAt, 2f);
            vitals.RequestSwig(2);
            yield return new WaitForSeconds(1.5f);
            t.Report("lastSwigLeftBefore", left14);
            t.Report("lastSwigBarrelFlatM", b2Flat);
            t.Report("lastSwigGave", brlGave[2] - gave14);
            t.Report("lastSwigEmpty", brlEmpty[2] - empty14);
            t.Report("lastSwigGoesToOne", left14 == 1 && brlGave[2] == gave14 + 1 && vitals.SwigsLeft(2) == 0);
            yield return WaitSignal(t, "j-k14", 10f);

            // ---- a hull reset: every barrel full, every prop at its spawn, under way again -------------
            sim.HostReset();
            if (crew != null) crew.HostSpawn(0);
            sim.HostCastOff();
            // A hull reset leaves the props where they are: the three barrels are put back on their spawns by hand.
            for (int i = 0; i < DinghyBuilder.CargoCount; i++)
            {
                NetProp c = props.ById(i);
                if (c == null || c.Mode != PropMode.Free || c.Holder != -1) continue;
                c.Body.linearVelocity = Vector3.zero;
                c.Body.angularVelocity = Vector3.zero;
                c.Body.position = c.SpawnPos;
                c.Body.rotation = c.SpawnRot;
            }
            yield return AutoTest.UntilGameTime(() => false, 0.5f);
            yield return UntilLooseStill(2f);
            t.Report("fullAfterReset", AllBarrelsFull(vitals));
            float offSpawn = Mathf.Max(Vector3.Distance(b0.Body.position, b0.SpawnPos), Mathf.Max(Vector3.Distance(b1.Body.position, b1.SpawnPos),
                Vector3.Distance(b2.Body.position, b2.SpawnPos)));
            Debug.Log("FixScenarios: barrels: after the reset the barrels are at " + b0.Body.position + " " + b1.Body.position + " " + b2.Body.position);
            t.Report("barrelsOffSpawnM", offSpawn, 0f, 0.3f);

            // ---- K15: far ---------------------------------------------------------------------------------
            Signal(t, "k15-stand");
            yield return WaitSignal(t, "k15-ready", 20f);
            yield return new WaitForSeconds(0.4f);
            float far = players.TryGetLastState(joiner, out Vector3 jp, out _, out _) ? Vector3.Distance(jp, b0.Body.position) : float.NaN;
            int r15 = vitals.HostSwigsRefused, s15 = vitals.HostSwigs;
            Signal(t, "k15-send");
            yield return WaitSignal(t, "k15-sent", 10f);
            yield return AutoTest.Until(() => vitals.HostSwigsRefused >= r15 + 1, 1f);
            yield return new WaitForSeconds(0.3f);
            t.Report("farSwigM", far);
            t.Report("hostRefusesAFarSwig", far > UseRules.HostReachM && vitals.HostSwigsRefused == r15 + 1 && vitals.HostSwigs == s15
                && vitals.SwigsLeft(0) == 4);

            // ---- K16: out cold ----------------------------------------------------------------------------
            Signal(t, "k16-stand");
            yield return WaitSignal(t, "k16-ready", 20f);
            yield return new WaitForSeconds(0.4f);
            float near = players.TryGetLastState(joiner, out jp, out _, out _) ? Vector3.Distance(jp, b0.Body.position) : float.NaN;
            CrewVitals.OutColdSeconds = 3f;
            bool cold16 = vitals.HostHurt(joiner, 5);
            CrewVitals.OutColdSeconds = 60f;
            int r16 = vitals.HostSwigsRefused, s16 = vitals.HostSwigs;
            Signal(t, "k16-send");
            yield return WaitSignal(t, "k16-sent", 10f);
            yield return AutoTest.Until(() => vitals.HostSwigsRefused >= r16 + 1, 1f);
            t.Report("sleeperSwigM", near);
            t.Report("hostRefusesASleepersSwig", cold16 && near <= UseRules.HostReachM && vitals.HostSwigsRefused == r16 + 1 && vitals.HostSwigs == s16
                && vitals.SwigsLeft(0) == 4);
            yield return AutoTest.UntilGameTime(() => !vitals.IsOutCold(joiner), 8f);

            // ---- K17: swimming ----------------------------------------------------------------------------
            Signal(t, "k17-stand");
            int r17 = vitals.HostSwigsRefused, s17 = vitals.HostSwigs;
            yield return WaitSignal(t, "k17-sent", 20f);
            yield return AutoTest.Until(() => vitals.HostSwigsRefused >= r17 + 1, 1f);
            float swimM = SignalFloat(t, "k17-sent");
            t.Report("swimmerSwigM", swimM);
            t.Report("hostRefusesASwimmersSwig", swimM <= UseRules.HostReachM && vitals.HostSwigsRefused == r17 + 1 && vitals.HostSwigs == s17
                && vitals.SwigsLeft(2) == 4);
            yield return WaitSignal(t, "j-k17", 10f);

            // ---- K18: the wobble falls --------------------------------------------------------------------
            yield return BrlStand(BrlMid);
            CrewVitals.WobbleDecaySeconds = 3f;
            Signal(t, "k18");
            yield return new WaitForSeconds(0.3f);
            player.LookAt(b0.Body.position);
            yield return null;
            carry.PressUse();
            yield return AutoTest.Until(() => vitals.WobbleOf(host) == 1, 1f);
            float rose = vitals.WobbleOf(host) == 1 ? Time.time : float.NaN;
            yield return new WaitForSeconds(BrlGap);
            yield return BrlSwig(0);
            bool reached2 = vitals.WobbleOf(host) == 2;
            yield return AutoTest.UntilGameTime(() => vitals.WobbleOf(host) <= 1, 6f);
            float fell1 = vitals.WobbleOf(host) == 1 ? Time.time : float.NaN;
            yield return AutoTest.UntilGameTime(() => vitals.WobbleOf(host) == 0, 6f);
            float fell0 = vitals.WobbleOf(host) == 0 ? Time.time : float.NaN;
            CrewVitals.WobbleDecaySeconds = WobbleRules.DecaySeconds;
            float first = fell1 - rose, second = fell0 - fell1;
            t.Report("wobbleFirstFallS", first);
            t.Report("wobbleSecondFallS", second);
            t.Report("wobbleFallsS", reached2 && first >= 2.8f && first <= 3.5f && second >= 2.8f && second <= 3.5f);
            yield return WaitSignal(t, "j-k18", 15f);

            // ---- K20: cast-off clears it ------------------------------------------------------------------
            yield return BrlSwig(1);
            yield return BrlSwig(1);
            bool at2 = vitals.WobbleOf(host) == 2;
            Signal(t, "k20-at2");
            yield return WaitSignal(t, "k20-seen", 10f);
            vitals.HostBeginVoyage();
            Signal(t, "k20-begun");
            yield return AutoTest.Until(() => vitals.WobbleOf(host) == 0, 0.5f);
            t.Report("castOffClearsTheWobble", at2 && vitals.WobbleOf(host) == 0);
            yield return WaitSignal(t, "j-k20", 10f);

            // ---- K19: out cold and brought round keeps it ---------------------------------------------------
            yield return BrlSwig(1);
            yield return BrlSwig(1);
            yield return BrlSwig(1);
            int w19 = vitals.WobbleOf(host), revives19 = vitals.HostRevives;
            bool cold19 = vitals.HostHurt(host, 5);
            Signal(t, "k19-cold");
            yield return AutoTest.UntilGameTime(() => !vitals.IsOutCold(host), 10f);
            bool woke = cold19 && !vitals.IsOutCold(host) && vitals.HostRevives == revives19 + 1;
            yield return WaitSignal(t, "k19-done", 10f);
            t.Report("wobbleBeforeOutCold", w19);
            t.Report("wobbleAfterBroughtRound", vitals.WobbleOf(host));
            t.Report("wakingKeepsTheWobble", w19 == 3 && woke && vitals.WobbleOf(host) == 3);

            // ---- K21: at the dock -------------------------------------------------------------------------
            sim.HostReset();
            if (crew != null) crew.HostSpawn(0);
            yield return AutoTest.UntilGameTime(() => false, 0.5f);
            yield return BrlStand(BrlMid);
            int r21 = vitals.HostSwigsRefused, s21 = vitals.HostSwigs;
            session.ToHost(new SwigRequestMsg { Prop = 0 }, true);
            yield return AutoTest.Until(() => vitals.HostSwigsRefused >= r21 + 1, 1f);
            yield return new WaitForSeconds(0.3f);
            t.Report("noSwigAtTheDock", !sim.Sailing && vitals.HostSwigsRefused == r21 + 1 && vitals.HostSwigs == s21);

            t.Report("hostAimedEverySwig", brlAimOk);
            t.Report("hostSwigsTotal", vitals.HostSwigs);
            t.Report("hostSwigsRefusedTotal", vitals.HostSwigsRefused);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            Signal(t, "k21-done");
            yield return WaitSignal(t, "joiner-done", 20f);
            yield return WaitForPlayerToLeave(joiner, 10f);
        }

        // ---- joiner ----------------------------------------------------------------------------

        IEnumerator BarrelsJoiner(AutoTest t, CrewVitals vitals)
        {
            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) yield break;
            int me = session.LocalId;
            const int host = NetSession.HostId;
            long hostAt4 = 0;
            Action<int, int, int> onHealth = (p, before, after) => { if (p == host && after == 4 && before < 4) hostAt4 = WallNow; };
            vitals.HealthChanged += onHealth;
            yield return WaitSignal(t, "ready", 60f);
            yield return RevSettle(BrlJoinerIdle);
            Signal(t, "j-ready");

            // ---- K1 -------------------------------------------------------------------------------------
            yield return WaitSignal(t, "k1-begun", 30f);
            yield return AutoTest.Until(() => AllBarrelsFull(vitals), 1f);
            t.Report("joinerBarrelsAfterCastOff", BarrelsText(vitals));
            t.Report("twelveForTheBoat", AllBarrelsFull(vitals));
            Signal(t, "j-k1");

            // ---- K3 -------------------------------------------------------------------------------------
            hostAt4 = 0;
            yield return AutoTest.Until(() => vitals.HealthOf(host) == 2, 10f);
            Signal(t, "j-k3-ready");
            yield return WaitSignal(t, "k3-swig", 10f);
            yield return AutoTest.Until(() => hostAt4 > 0 && vitals.SwigsLeft(0) == 3, 2f);
            float lag = SecondsSince(SignalTicks(t, "k3-swig"), hostAt4);
            t.Report("joinerSawHealS", lag);
            t.Report("swigGivesTwo", hostAt4 > 0 && lag >= 0f && lag <= 0.5f && vitals.HealthOf(host) == 4 && vitals.SwigsLeft(0) == 3);
            Signal(t, "j-k3-done");

            // ---- K6, K7 ---------------------------------------------------------------------------------
            yield return WaitSignal(t, "k6", 30f);
            yield return AutoTest.Until(() => vitals.WobbleOf(host) == 5, 1f);
            t.Report("joinerHostWobble", vitals.WobbleOf(host));
            t.Report("wobbleUpToFive", vitals.WobbleOf(host) == 5);
            Signal(t, "j-k6");
            yield return WaitSignal(t, "k7", 30f);
            yield return AutoTest.Until(() => brlEmpty[0] >= 1, 1f);
            t.Report("fourSwigsABarrel", brlEmpty[0] == 1 && brlLastPlayer == host && vitals.SwigsLeft(0) == 0 && vitals.WobbleOf(host) == 5
                && vitals.HealthOf(host) == 5);
            Signal(t, "j-k7");

            // ---- K8: two straight, 0.1 s apart ----------------------------------------------------------
            yield return WaitSignal(t, "k8-stand", 30f);
            yield return RevSettle(BrlJoinerBy2);
            Signal(t, "k8-ready");
            yield return WaitSignal(t, "k8-send", 10f);
            BrlSend(2);
            yield return new WaitForSeconds(0.1f);
            BrlSend(2);
            Signal(t, "k8-sent");

            // ---- K10: a tape roll in hand ---------------------------------------------------------------
            yield return WaitSignal(t, "k10-stand", 60f);
            NetProp tape1 = Tool(ToolKind.TapeRoll, 1);
            bool grabbed = false;
            yield return Grab(tape1, g => grabbed = g);
            player.TeleportToDeck(BrlJoinerBy1);
            player.Yaw = 180f;   // the tape held out astern
            player.Pitch = 30f;
            yield return new WaitForSeconds(0.5f);
            t.Report("joinerHeldTape", grabbed && carry.Held == tape1);
            Signal(t, "k10-ready");
            yield return WaitSignal(t, "k10-send", 10f);
            BrlSend(1);
            Signal(t, "k10-sent");
            yield return new WaitForSeconds(0.6f);
            player.Pitch = 50f;
            yield return null;
            carry.Drop();
            yield return new WaitForSeconds(0.4f);
            Signal(t, "k10-dropped");

            // ---- K11: barrel 1 jammed -------------------------------------------------------------------
            yield return WaitSignal(t, "k11-stand", 30f);
            yield return RevSettle(BrlMid);
            int left11 = vitals.SwigsLeft(1), gave11 = brlGave[1];
            Signal(t, "k11-ready");
            yield return WaitSignal(t, "k11-send", 30f);
            BrlSend(1);
            Signal(t, "k11-sent");
            yield return WaitSignal(t, "k11-pull", 10f);
            bool noneWhileJammed = brlGave[1] == gave11 && vitals.SwigsLeft(1) == left11;
            yield return WaitSignal(t, "k11-done", 20f);
            yield return AutoTest.Until(() => brlGave[1] == gave11 + 1, 1f);
            t.Report("jammedBarrelNoDrink", noneWhileJammed && brlGave[1] == gave11 + 1 && vitals.SwigsLeft(1) == left11 - 1);

            // ---- K12: barrel 1 over the side ------------------------------------------------------------
            yield return WaitSignal(t, "k12-stand", 30f);
            yield return RevSettle(BrlJoinerRail);
            int left12 = vitals.SwigsLeft(1), gave12 = brlGave[1];
            Signal(t, "k12-ready");
            yield return WaitSignal(t, "k12-send", 20f);
            NetProp b1 = props.ById(1);
            float floatM = b1 != null ? Vector3.Distance(player.transform.position, b1.transform.position) : float.NaN;
            BrlSend(1);
            Signal(t, "k12-sent");
            t.Report("joinerFloaterM", floatM);
            yield return WaitSignal(t, "k12-hooked", 20f);
            bool noneWhileFloating = brlGave[1] == gave12 && vitals.SwigsLeft(1) == left12;
            yield return WaitSignal(t, "k12-done", 20f);
            yield return AutoTest.Until(() => brlGave[1] == gave12 + 1, 1f);
            t.Report("overboardBarrelNoDrink", noneWhileFloating && brlGave[1] == gave12 + 1 && vitals.SwigsLeft(1) == left12 - 1);

            // ---- K13: holding barrel 2 ------------------------------------------------------------------
            yield return WaitSignal(t, "k13-grab", 30f);
            NetProp b2 = props.ById(2);
            yield return Grab(b2, g => grabbed = g);
            player.TeleportToDeck(BrlJoinerHold);
            player.Yaw = 180f;   // held out astern, over open deck
            player.Pitch = 20f;
            yield return new WaitForSeconds(0.5f);
            t.Report("joinerHeldBarrel", grabbed && carry.Held == b2);
            Signal(t, "k13-holding");
            yield return WaitSignal(t, "k13-done", 20f);
            player.Pitch = 50f;
            yield return null;
            carry.Drop();
            yield return new WaitForSeconds(0.8f);
            Signal(t, "k13-dropped");

            // ---- K14: the last swig ---------------------------------------------------------------------
            yield return WaitSignal(t, "k14-go", 20f);
            long goAt = SignalTicks(t, "k14-go");
            int gave14 = brlGave[2], empty14 = brlEmpty[2];
            float b2Flat = b2 != null ? Horizontal(b2.Body.position - player.transform.position) : float.NaN;
            yield return AutoTest.Until(() => DateTime.UtcNow.Ticks >= goAt, 2f);
            vitals.RequestSwig(2);
            yield return new WaitForSeconds(1.5f);
            t.Report("joinerLastSwigBarrelFlatM", b2Flat);
            t.Report("joinerLastSwigGave", brlGave[2] - gave14);
            t.Report("joinerLastSwigEmpty", brlEmpty[2] - empty14);
            t.Report("lastSwigGoesToOne", brlGave[2] == gave14 + 1 && vitals.SwigsLeft(2) == 0);
            Signal(t, "j-k14");

            // ---- K15, K16, K17: straight requests the host refuses ---------------------------------------
            yield return WaitSignal(t, "k15-stand", 30f);
            yield return RevSettle(BrlJoinerFar);
            Signal(t, "k15-ready");
            yield return WaitSignal(t, "k15-send", 10f);
            BrlSend(0);
            Signal(t, "k15-sent");

            yield return WaitSignal(t, "k16-stand", 20f);
            yield return RevSettle(BrlJoinerBy0);
            Signal(t, "k16-ready");
            yield return WaitSignal(t, "k16-send", 10f);
            yield return AutoTest.Until(() => vitals.IsOutCold(me), 2f);
            BrlSend(0);
            Signal(t, "k16-sent");
            yield return AutoTest.UntilGameTime(() => !vitals.IsOutCold(me), 8f);

            yield return WaitSignal(t, "k17-stand", 20f);
            player.MoveInput = Vector3.zero;
            player.TeleportToDeck(BrlJoinerSea);
            yield return AutoTest.UntilGameTime(() => player.Swimming, 3f);
            NetProp b2s = props.ById(2);
            float swimM = player.Swimming && b2s != null ? Vector3.Distance(player.transform.position, b2s.Body.position) : float.NaN;
            BrlSend(2);
            Signal(t, "k17-sent", FloatText(swimM));
            t.Report("joinerSwamWhenAsking", player.Swimming);
            t.Report("joinerSwimX", player.transform.position.x);
            t.Report("joinerSwimY", player.transform.position.y);
            t.Report("joinerSwimZ", player.transform.position.z);
            yield return new WaitForSeconds(0.6f);
            yield return RevSettle(BrlJoinerIdle);
            Signal(t, "j-k17");

            // ---- K18: the host's wobble falls, as seen here ---------------------------------------------
            yield return WaitSignal(t, "k18", 30f);
            float rose = -1f, fell1 = -1f, fell0 = -1f;
            bool saw2 = false;
            yield return AutoTest.UntilGameTime(() =>
            {
                int w = vitals.WobbleOf(host);
                if (rose < 0f && w == 1) rose = Time.time;
                if (w == 2) saw2 = true;
                if (saw2 && fell1 < 0f && w == 1) fell1 = Time.time;
                if (fell1 >= 0f && w == 0) fell0 = Time.time;
                return fell0 >= 0f;
            }, 16f);
            float first = rose >= 0f && fell1 >= 0f ? fell1 - rose : float.NaN;
            float second = fell1 >= 0f && fell0 >= 0f ? fell0 - fell1 : float.NaN;
            t.Report("joinerWobbleFirstFallS", first);
            t.Report("joinerWobbleSecondFallS", second);
            t.Report("wobbleFallsS", saw2 && first >= 2.8f && first <= 3.5f && second >= 2.8f && second <= 3.5f);
            Signal(t, "j-k18");

            // ---- K20 ------------------------------------------------------------------------------------
            yield return WaitSignal(t, "k20-at2", 30f);
            yield return AutoTest.Until(() => vitals.WobbleOf(host) == 2, 1f);
            bool seen2 = vitals.WobbleOf(host) == 2;
            Signal(t, "k20-seen");
            yield return WaitSignal(t, "k20-begun", 10f);
            yield return AutoTest.Until(() => vitals.WobbleOf(host) == 0, 1f);
            t.Report("castOffClearsTheWobble", seen2 && vitals.WobbleOf(host) == 0);
            Signal(t, "j-k20");

            // ---- K19: bring the host round --------------------------------------------------------------
            yield return WaitSignal(t, "k19-cold", 30f);
            yield return AutoTest.Until(() => vitals.IsOutCold(host), 2f);
            yield return RevFace(BrlJoinerRevive, host);
            Carry.UseKind kind = carry.AimedUse(out int id);
            carry.PressUse();
            carry.UseHeld = true;
            yield return AutoTest.UntilGameTime(() => !vitals.IsOutCold(host), 6f);
            carry.UseHeld = false;
            t.Report("joinerReviveAimKind", (int)kind);
            t.Report("joinerBroughtTheHostRound", kind == Carry.UseKind.Sailor && id == host && !vitals.IsOutCold(host));
            Signal(t, "k19-done");

            yield return WaitSignal(t, "k21-done", 30f);
            vitals.HealthChanged -= onHealth;
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            Signal(t, "joiner-done");
            yield return LeaveSession();
        }
    }
}
