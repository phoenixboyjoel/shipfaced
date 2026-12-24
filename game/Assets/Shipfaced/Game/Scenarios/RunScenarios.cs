using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shipfaced.Game
{
    // Task 11 scenarios, run in the dinghy scene through the game's own flow (registered runFlow: every window starts at the
    // menu and the scenario presses its buttons and keys through the same calls the screens make).
    // Every window arrives ashore in the tavern; a player signs on by standing at the notice board and asking (SignAtBoard),
    // and the board, not the host, starts the voyage (RunFlow.FastSignOn runs its clocks 10 times as fast). The host turns
    // FastSignOn off while a payout must stay up longer than the fast return (1.5 s) for its checks, and presses Sail Again
    // itself as before.
    //   full-run (pair):            the voyage is shortened to 40 s (RunFlow.FastVoyage, what -fast sets). Both sign on at the
    //                               board, the voyage starts, the host opens site 0 fully and tapes site 1 with a tape roll. The joiner
    //                               bungs site 2 with a bung (single use: the tool is used up and destroyed in every window),
    //                               leaves 10 s in, is refused while the voyage is under way, and retries until it is let in
    //                               at the dock. Arrival and the payout on the host; Sail Again resets everything; a second
    //                               voyage (the crew's Voyage is 2) with both players where the joiner bungs a hole with the rebuilt bung (used up
    //                               again) while the host floods past the line and the boat sinks; a last Sail Again that the
    //                               joiner checks from its side, the rebuilt bung included (it picks it up). That last reset
    //                               is forced into the bad order (the reset message before any fresh hull, stale sunk hulls
    //                               after it) and the joiner must never end up in the water.
    //   session-end-clean (pair):   first the host ends a session part way through the departure's fade and the joiner checks
    //                               each thing the end must clear (tavern, fade, signed set, board, departing, the looks
    //                               table, which the host checks too); both start
    //                               again. Then the host ends a voyage 2 s in, both start again, and each must be ashore at
    //                               its spot by itself. Then
    //                               a first fast voyage arrives and pays (so the purse is not zero), then mid-way through
    //                               the second, a bung used up, a crate jammed in a hole, a crate floating, a bucket full
    //                               (held by the host) and the joiner holding a tape roll; the host quits. The joiner checks its clean slate,
    //                               then hosts a session of its own in the same process and casts off (voyage one again).
    //   menu-look (single window):  screenshots of the menu, the settings panel, the tavern on arriving, the board before and
    //                               after signing (the dock panel with its signed line; the board's clocks at normal speed,
    //                               so the countdown leaves time for the picture), the voyage HUD and the payout after a short
    //                               fast voyage with one taped and one open hole.
    // Windows hand over through small files in the selftest folder (FixScenarios.Signal), as the other paired scenarios do.
    //   arm-voyage (single window):  one full-length voyage two with the arm's plan on, health and bites on: the first voyage a
    //                               person will play (RunScenarios.ArmVoyage.cs).
    // full-run also takes a swig from barrel 0 on voyage one (the host, after taping), and both windows check at the second
    // cast-off that all three barrels read 4 swigs again (barrelsFullOnVoyageTwo).
    sealed partial class RunScenarios
    {
        public const string Scene = DinghyScenarios.Scene;
        const float SpawnToleranceM = 0.12f;

        readonly FixScenarios fix;
        readonly PlayerController player;
        readonly Carry carry;
        readonly NetSession session;
        readonly PlayerSync players;
        readonly PropSync props;
        readonly List<NetProp> loose;
        readonly List<Vector3> spawns;
        readonly RunFlow run;
        readonly MenuScreen menu;
        readonly VoyageHud hud;
        readonly PayoutScreen payout;
        readonly NibblerCrew crew;

        public RunScenarios(FixScenarios fix, PlayerController player, Carry carry, NetSession session, PlayerSync players, PropSync props,
            List<NetProp> loose, List<Vector3> spawns, RunFlow run, MenuScreen menu, VoyageHud hud, PayoutScreen payout, NibblerCrew crew)
        {
            this.fix = fix;
            this.player = player;
            this.carry = carry;
            this.session = session;
            this.players = players;
            this.props = props;
            this.loose = loose;
            this.spawns = spawns;
            this.run = run;
            this.menu = menu;
            this.hud = hud;
            this.payout = payout;
            this.crew = crew;
        }

        // get returns the instance Boot creates once it has built the dinghy scene.
        public static void Register(Func<RunScenarios> get)
        {
            AutoTest.Register("full-run", Scene, t => get().FullRun(t), runFlow: true);
            AutoTest.Register("session-end-clean", Scene, t => get().SessionEndClean(t), runFlow: true);
            AutoTest.Register("menu-look", Scene, t => get().MenuLook(t), runFlow: true);
            AutoTest.Register("shop", Scene, t => get().ShopCheck(t), runFlow: true);
            AutoTest.Register("places", Scene, t => get().PlacesCheck(t), runFlow: true);
            AutoTest.Register("sloop", Scene, t => get().SloopCheck(t), runFlow: true);
            RegisterArmVoyage(get);   // in RunScenarios.ArmVoyage.cs
            RegisterHold(get);        // in RunScenarios.Hold.cs
            RegisterRampFilm(get);    // in RunScenarios.RampFilm.cs
        }

        static SimSync Sim => SimSync.Instance;
        static VoyagePhase Phase => Sim.Clock.Phase;
        static string F(float v) => v.ToString("R", CultureInfo.InvariantCulture);
        static long Now => DateTime.UtcNow.Ticks;

        int OtherPlayer() => fix.OtherPlayer();

        // ---- shared checks ---------------------------------------------------------------------------------

        // Joins the host through the menu, retrying every few seconds (the host may not be listening yet, or may refuse).
        IEnumerator JoinUntilIn(float seconds, float retry)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!session.InSession && Time.realtimeSinceStartup < end)
            {
                if (!session.IsClient) menu.Join("127.0.0.1");
                yield return AutoTest.Until(() => session.InSession || !session.IsClient, retry);
                if (!session.InSession && session.IsClient) yield return AutoTest.Until(() => session.InSession, 2f);
                if (!session.InSession) yield return new WaitForSeconds(0.5f);
            }
        }

        // This window shows every listed player as ready: the synced ready set and the dock line it draws.
        bool ShowsAllReady(int count)
        {
            if (session.PlayerIds.Count < count) return false;
            foreach (int id in session.PlayerIds)
            {
                if (!run.HasSigned(id)) return false;
                string entry = Copy.SignedEntry(Copy.PlayerName(id, session.LocalId), true);
                if (hud.DockLine == null || !hud.DockLine.Contains(entry)) return false;
            }
            return true;
        }

        bool HullFresh()
        {
            var sim = Sim;
            foreach (var s in sim.Hull.Sites) if (s.State != HoleState.Intact || s.Fix != FixKind.None) return false;
            return sim.Hull.Flood01 == 0f && !sim.Hull.PastTheLine && !sim.Hull.Sunk && sim.SinkExtra == 0f;
        }

        // Every loose prop exists, is free, held by nobody and back near its spawn point; failures are logged.
        bool PropsAtSpawn(out string why)
        {
            why = "";
            for (int i = 0; i < loose.Count; i++)
            {
                NetProp p = loose[i];
                if (p == null) { why = "prop " + i + " missing"; return false; }
                if (p.Mode != PropMode.Free || p.Holder != -1) { why = p.name + " mode " + p.Mode + " holder " + p.Holder; return false; }
                float d = Vector3.Distance(p.Body.position, spawns[i]);
                if (d > SpawnToleranceM) { why = p.name + " " + F(d) + " m from spawn"; return false; }
            }
            return true;
        }

        bool ToolsFull()
        {
            foreach (var p in loose)
                if (p == null || (p.Tool != null && p.Tool.UsesLeft != ToolRules.StartingUses(p.Tool.Kind))) return false;
            return true;
        }

        bool BucketsEmpty()
        {
            foreach (var p in loose) if (p != null && p.Bucket != null && p.Bucket.Litres != 0f) return false;
            return true;
        }

        // The used-up tool built again: registered under its old id, the same object in the loose list, at its spawn, free,
        // with a fresh tool's single use.
        bool RebuiltAtSpawn(int id, out string why)
        {
            NetProp p = Registered(id);
            why = p == null ? "id " + id + " not registered" : id >= loose.Count || loose[id] != p ? "loose list does not hold it"
                : p.Tool == null || p.Tool.UsesLeft != ToolRules.StartingUses(p.Tool.Kind) ? "uses " + (p.Tool != null ? p.Tool.UsesLeft : -1)
                : p.Mode != PropMode.Free || p.Holder != -1 ? "mode " + p.Mode + " holder " + p.Holder
                : Vector3.Distance(p.Body.position, spawns[id]) > SpawnToleranceM ? F(Vector3.Distance(p.Body.position, spawns[id])) + " m from spawn" : "";
            return why == "";
        }

        // The prop PropSync has registered under this id in this window, or null.
        NetProp Registered(int id)
        {
            foreach (var p in props.All) if (p != null && p.Id == id) return p;
            return null;
        }

        // Gone in this window: unregistered, and its object destroyed.
        bool ToolGone(int id) => Registered(id) == null && (id >= loose.Count || loose[id] == null);

        bool AtSpawn(PlayerController pc) =>
            !pc.Swimming && new Vector2(pc.transform.position.x - Dinghy.Spawn.x, pc.transform.position.z - Dinghy.Spawn.z).magnitude < 0.5f;

        // Ashore in the tavern at this window's own spot.
        bool AtTavernSpot(PlayerController pc)
        {
            var tavern = Tavern.Instance;
            return tavern != null && tavern.Ashore && !pc.Swimming
                && Vector3.Distance(pc.transform.position, TavernBuilder.Spot(tavern.SpotIndexOf(session.LocalId))) <= 0.3f;
        }

        // Stands at the notice board (the host to its left, a joiner to its right) and signs on.
        IEnumerator SignAtBoard()
        {
            player.TeleportToDeck(TavernBuilder.BoardCentre + new Vector3(session.IsHost ? -0.5f : 0.5f, -1.4f, 0.8f));
            player.LookAt(TavernBuilder.BoardCentre);
            yield return new WaitForSeconds(0.8f);   // the host has this window's pose by now
            run.RequestSign(true);
        }

        static string Numbers(int[] n)
        {
            if (n == null) return "";
            var sb = new StringBuilder();
            for (int i = 0; i < n.Length; i++) sb.Append(i > 0 ? " " : "").Append(n[i].ToString(CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        // seaLookRestored: the scene's light is the sea's for this look. Art: trilight in SceneLook's sea colours and full
        // environment reflections (the tavern sets them to 0). Grey box: the M1 flat ambient (Flat mode lights by
        // ambientLight alone, so there are no equator or ground colours to compare) and reflections as the scene has them,
        // 1 (Boot.unity; grey box never changes them).
        const float SeaReflection = 1f;

        static bool SeaLookRestored(string where)
        {
            bool art = !ArtLibrary.Greybox;
            bool ambient = art
                ? RenderSettings.ambientMode == AmbientMode.Trilight && PixelProbe.Distance(RenderSettings.ambientSkyColor, SceneLook.SeaSky) < 1e-3f
                  && PixelProbe.Distance(RenderSettings.ambientEquatorColor, SceneLook.SeaEquator) < 1e-3f
                  && PixelProbe.Distance(RenderSettings.ambientGroundColor, SceneLook.SeaGround) < 1e-3f
                : RenderSettings.ambientMode == AmbientMode.Flat && PixelProbe.Distance(RenderSettings.ambientLight, SceneLook.M1Ambient) < 1e-3f;
            bool ok = ambient && Mathf.Abs(RenderSettings.reflectionIntensity - SeaReflection) < 1e-4f;
            Debug.Log("sea look " + where + ": mode " + RenderSettings.ambientMode + ", sky " + RenderSettings.ambientSkyColor + ", equator "
                + RenderSettings.ambientEquatorColor + ", ground " + RenderSettings.ambientGroundColor + ", reflections "
                + RenderSettings.reflectionIntensity.ToString("F3", CultureInfo.InvariantCulture) + ", restored " + ok);
            return ok;
        }

        // ---- full-run --------------------------------------------------------------------------------------

        IEnumerator FullRun(AutoTest t)
        {
            RunFlow.FastVoyage = true;
            RunFlow.FastSignOn = true;
            yield return null;
            t.Report("menuShownAtStart", menu.Visible && !session.InSession);
            if (t.IsHost) yield return FullRunHost(t); else yield return FullRunJoiner(t);
        }

        IEnumerator FullRunHost(AutoTest t)
        {
            var sim = Sim;
            menu.Host();
            yield return AutoTest.Until(() => session.InSession, 5f);
            t.Report("hosting", session.InSession && session.IsHost);
            if (!session.InSession) yield break;

            // A join that lands while the voyage is not at the dock must never happen.
            bool joinedOffDock = false;
            session.PlayerJoined += _ => { if (Phase != VoyagePhase.Dock) joinedOffDock = true; };

            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 40f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;

            // Dock: moored, calm, nobody aboard but the crew.
            bool moored = true, noNibblers = true;
            for (float end = Time.realtimeSinceStartup + 1.5f; Time.realtimeSinceStartup < end;)
            {
                moored &= Phase == VoyagePhase.Dock && !sim.Sailing && Mathf.Abs(sim.SeaIntensity - RunFlow.DockIntensity) < 1e-4f && session.AcceptingJoins;
                noNibblers &= crew.All.Count == 0;
                yield return null;
            }
            t.Report("mooredAtDock", moored);
            t.Report("noNibblersAtDock", noNibblers);
            run.HostCastOff();                  // nobody signed at the board: refused
            yield return new WaitForSeconds(0.3f);
            t.Report("castOffRefusedWithoutTheBoard", Phase == VoyagePhase.Dock && !run.Departing);
            FixScenarios.Signal(t, "host-checked-dock");

            // The joiner signs on, then the host: the board starts the voyage.
            yield return AutoTest.Until(() => run.HasSigned(joiner), 15f);
            yield return SignAtBoard();
            yield return AutoTest.Until(() => ShowsAllReady(2), 15f);
            bool hostSees = ShowsAllReady(2);
            yield return t.Shot("dock");
            yield return FixScenarios.WaitSignal(t, "joiner-sees-ready", 15f);
            t.Report("readyShownOnBothWindows", hostSees && FixScenarios.HasSignal(t, "joiner-sees-ready"));

            yield return AutoTest.Until(() => Phase == VoyagePhase.Sailing, 5f);
            RunFlow.FastSignOn = false;   // the payout must stay up for the checks below
            t.Report("sailing", Phase == VoyagePhase.Sailing);
            t.Report("nibblersSpawnedForCrew", crew.All.Count, 1f, 1f);
            var arms = run.Arms;
            t.Report("armPlanVoyageOneEmpty", arms != null && arms.PlanVoyage == 1 && arms.PlanPlayers == 2 && arms.Plan.Count == 0);
            t.Report("joinsClosedWhileSailing", !session.AcceptingJoins);
            // Come to at sea (Tavern.GoToSea once the departure's fade is black): the tavern's light is gone.
            yield return AutoTest.Until(() => Tavern.Instance != null && !Tavern.Instance.Ashore, 5f);
            t.Report("seaLookRestored", Tavern.Instance != null && !Tavern.Instance.Ashore && SeaLookRestored("at sea after departing"));

            // Health: five pips; a hurt to the joiner follows on its pips (Hurting on only for each hurt), and a second one for
            // the joiner's picture of three.
            var vitals = run.Vitals;
            yield return AutoTest.Until(() => hud.PipsShown == 5, 3f);
            t.Report("pipsShownFive", hud.PipsShown == 5);
            yield return FixScenarios.WaitSignal(t, "pips-ready", 10f);
            string pipsHurtAt = Now.ToString(CultureInfo.InvariantCulture);
            HurtForAStep(vitals, joiner);
            FixScenarios.Signal(t, "pips-hurt", pipsHurtAt);
            yield return FixScenarios.WaitSignal(t, "pips-four", 5f);
            HurtForAStep(vitals, joiner);

            // Background: the intensity at 25% and 75%, progress samples for the HUD comparison, and a cap on the flood.
            float i25 = float.NaN, i75 = float.NaN;
            var samples = new List<KeyValuePair<long, float>>();
            bool watching = true;
            t.StartCoroutine(Watch(() => watching, () =>
            {
                float p = sim.Clock.Progress01;
                if (float.IsNaN(i25) && p >= 0.25f) i25 = sim.SeaIntensity;
                if (float.IsNaN(i75) && p >= 0.75f) i75 = sim.SeaIntensity;
                if (Phase == VoyagePhase.Sailing) samples.Add(new KeyValuePair<long, float>(Now, p));
                if (sim.Hull.Flood01 > 0.4f && !sim.Hull.PastTheLine) sim.HostBail((sim.Hull.Flood01 - 0.3f) * HullModel.CapacityLitres);
            }));

            // Open site 0 fully; bung site 2 with bung 0 (its single use: the tool is gone afterwards); tape site 1 with a tape
            // roll (the host's own stagger off, a local comfort setting).
            GameSettings.SloshExaggeration = 0f;
            for (int h = 0; h < 3; h++) sim.HostHit(0);
            sim.HostHit(1);
            sim.HostHit(1);
            sim.HostHit(2);
            sim.HostHit(2);
            t.Report("site0Large", sim.Hull.Sites[0].State == HoleState.Large && sim.Hull.Sites[0].Leaking);
            NetProp bung = fix.Tool(ToolKind.Bung, 0);
            int bungId = bung.Id;
            bool grabbed = false;
            yield return fix.Grab(bung, g => grabbed = g);
            yield return fix.StandAt(2, FixScenarios.WorkSpot[2]);
            carry.UseHeld = true;
            yield return AutoTest.Until(() => sim.Hull.Sites[2].Fix == FixKind.Bung, 10f);
            carry.UseHeld = false;
            yield return AutoTest.Until(() => ToolGone(bungId), 2f);
            bool bungUsedUp = grabbed && sim.Hull.Sites[2].Fix == FixKind.Bung && ToolGone(bungId);
            t.Report("bungedSite2", bungUsedUp);
            FixScenarios.Signal(t, "bung-used", bungId.ToString(CultureInfo.InvariantCulture));
            NetProp tape = fix.Tool(ToolKind.TapeRoll, 0);
            grabbed = false;
            yield return fix.Grab(tape, g => grabbed = g);
            yield return fix.StandAt(1, FixScenarios.WorkSpot[1]);
            carry.UseHeld = true;
            yield return AutoTest.Until(() => sim.Hull.Sites[1].Fix == FixKind.Tape, 8f);
            carry.UseHeld = false;
            t.Report("tapedSite1", grabbed && sim.Hull.Sites[1].Fix == FixKind.Tape);
            carry.Drop();

            // A swig from barrel 0 (empty hands, 1 m from it, under way), so voyage two's cast-off has a barrel to fill.
            NetProp barrel0 = props.ById(0);
            int swigLeftBefore = vitals != null ? vitals.SwigsLeft(0) : -1;
            if (barrel0 != null && vitals != null)
            {
                Vector3 bp = barrel0.Body.position;
                player.TeleportToDeck(new Vector3(Mathf.Clamp(bp.x + 0.2f, -1.05f, 1.05f), 0.1f, Mathf.Clamp(bp.z - 1f, -2.5f, 2.5f)));
                yield return new WaitForSeconds(0.4f);   // the host has this window's pose by now
                vitals.RequestSwig(0);
                yield return AutoTest.Until(() => vitals.SwigsLeft(0) == swigLeftBefore - 1, 2f);
            }
            int swigLeftAfter = vitals != null ? vitals.SwigsLeft(0) : -1;
            t.Report("voyageOneBarrel0Before", swigLeftBefore);
            t.Report("voyageOneBarrel0After", swigLeftAfter);

            // The joiner's HUD progress against this window's clock at the same wall-clock moment.
            yield return FixScenarios.WaitSignal(t, "joiner-progress", 25f);
            float diff = float.NaN;
            if (FixScenarios.HasSignal(t, "joiner-progress"))
            {
                string[] parts = File.ReadAllText(FixScenarios.SignalPath(t, "joiner-progress")).Split(' ');
                long at = long.Parse(parts[0], CultureInfo.InvariantCulture);
                float shown = float.Parse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture);
                if (HostProgressAt(samples, at, out float mine)) diff = Mathf.Abs(shown - mine);
            }
            t.Report("hudProgressMatchesClock", diff, 0f, 0.03f);

            // The joiner leaves and is refused while sailing.
            yield return FixScenarios.WaitSignal(t, "refused", 30f);
            t.Report("joinerRefusedWhileSailing", FixScenarios.HasSignal(t, "refused") && session.PlayerIds.Count == 1 && !joinedOffDock);

            // Arrival: the payout this window shows against Payout.Assess at the moment of arrival.
            bool haveExpected = false;
            ConditionReport expected = default;
            float floodAtArrival = float.NaN, arrivedAt = 0f;
            Action<VoyagePhase> onPhase = ph =>
            {
                if (ph != VoyagePhase.Arrived) return;
                expected = Payout.Assess(sim.Hull);
                haveExpected = true;
                floodAtArrival = sim.Hull.Flood01;
                arrivedAt = Time.realtimeSinceStartup;
                watching = false;   // nobody bails from here on
            };
            sim.PhaseChanged += onPhase;
            yield return AutoTest.Until(() => Phase != VoyagePhase.Sailing, 60f);
            sim.PhaseChanged -= onPhase;
            t.Report("arrived", Phase == VoyagePhase.Arrived && haveExpected);
            t.Report("intensityAt25", i25);
            t.Report("intensityAt75", i75);
            t.Report("intensityRampsUp", !float.IsNaN(i25) && !float.IsNaN(i75) && i75 - i25 >= 0.4f);
            t.Report("intensityAtArrival", sim.SeaIntensity, RunFlow.ArrivalIntensity - 0.05f, RunFlow.ArrivalIntensity);
            yield return AutoTest.Until(() => payout.Visible, 5f);
            int pay = Payout.Pay(RunFlow.DeliveryFee, expected, false);
            t.Report("payoutShownOnHost", payout.Visible && run.Payout.HasValue);
            t.Report("conditionPctMatchesAssess", run.Payout.HasValue && run.Payout.Value.ConditionPct == expected.ConditionPct
                && payout.Lines != null && Array.Exists(payout.Lines, l => l == Copy.ConditionLine(expected.ConditionPct)));
            t.Report("expectedPay", pay);
            t.Report("purseAfter", run.Purse, pay, pay);
            t.Report("payoutShowsPurse", run.Payout.HasValue && run.Payout.Value.Purse == pay && run.Payout.Value.Pay == pay);
            yield return t.Shot("payout-arrived");

            // The delivered boat rests: an open hole and nobody bailing, yet neither the flood nor the payout moves for 3 s.
            // (The joiner has left by now, so only this window's payout is read.)
            string numbersAtArrival = Numbers(payout.Numbers);
            bool hadOpenHole = sim.Hull.Sites[0].Leaking;
            yield return new WaitForSeconds(Mathf.Max(0f, arrivedAt + 3f - Time.realtimeSinceStartup));
            t.Report("floodChangeAfterArrival", Mathf.Abs(sim.Hull.Flood01 - floodAtArrival));
            t.Report("hullRestsAfterArrival", hadOpenHole && Mathf.Abs(sim.Hull.Flood01 - floodAtArrival) <= 0.001f
                && numbersAtArrival.Length > 0 && Numbers(payout.Numbers) == numbersAtArrival && Phase == VoyagePhase.Arrived);

            // Sail Again.
            bool goneBeforeReset = ToolGone(bungId);
            run.HostSailAgain();
            yield return new WaitForSeconds(0.6f);
            t.Report("sailAgainResetHull", Phase == VoyagePhase.Dock && HullFresh() && !payout.Visible);
            t.Report("noPipsAtTheDock", Phase == VoyagePhase.Dock && hud.PipsShown == -1);
            bool atSpawn = PropsAtSpawn(out string why);
            if (!atSpawn) Debug.Log("full-run: props not at spawn after Sail Again: " + why);
            t.Report("propsBackAtSpawn", atSpawn);
            t.Report("toolUsesRestored", ToolsFull() && BucketsEmpty());
            t.Report("playersBackAtSpawn", AtTavernSpot(player));
            t.Report("dockReopened", session.AcceptingJoins && Mathf.Abs(sim.SeaIntensity - RunFlow.DockIntensity) < 1e-4f && crew.All.Count == 0);
            t.Report("usedUpToolDestroyedDuringVoyage", bungUsedUp && goneBeforeReset);
            bool rebuilt1 = RebuiltAtSpawn(bungId, out string whyNot);
            if (!rebuilt1) Debug.Log("full-run: bung not rebuilt after Sail Again: " + whyNot);
            // The arm's plan after this Sail Again, and every arm that appears from here to the end (Auto is off: none may).
            bool planCleared1 = arms != null && arms.Plan.Count == 0 && arms.PlanVoyage == 0 && arms.All.Count == 0;
            int armsAppeared = 0;
            Action<ArmCrew.Arm> onArm = _ => armsAppeared++;
            if (arms != null) arms.Started += onArm;

            // Voyage two, with the joiner back.
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 60f);
            joiner = OtherPlayer();
            t.Report("rejoinAllowedAtDock", joiner > 0 && !joinedOffDock);
            if (joiner <= 0) yield break;
            RunFlow.FastSignOn = true;
            yield return AutoTest.Until(() => run.HasSigned(joiner), 15f);
            yield return SignAtBoard();
            yield return AutoTest.Until(() => Phase == VoyagePhase.Sailing, 8f);
            RunFlow.FastSignOn = false;   // the sunk payout must stay up until this scenario's own Sail Again
            t.Report("sailingAgain", Phase == VoyagePhase.Sailing);
            t.Report("voyagePassedToCrew", Phase == VoyagePhase.Sailing && crew.Voyage == 2);   // the second voyage of the session
            yield return AutoTest.Until(() => FullWithPips(vitals, joiner), 3f);
            t.Report("fullAgainOnVoyageTwo", FullWithPips(vitals, joiner));
            ReportBarrelsFull(t, vitals, swigLeftBefore == WobbleRules.SwigsPerBarrel && swigLeftAfter == swigLeftBefore - 1);
            float plan2At = arms != null && arms.Plan.Count > 0 ? arms.Plan[0].AtSeconds : float.NaN;
            t.Report("armPlanVoyageTwoAtS", plan2At);
            bool plan2 = arms != null && arms.PlanVoyage == 2 && arms.Plan.Count == 1 && plan2At >= 8f && plan2At <= 36f;
            int purseBefore = run.Purse;
            sim.HostHit(2);   // for the joiner to bung with the rebuilt bung
            sim.HostHit(2);
            sim.HostAddWater(HullModel.LineAt * HullModel.CapacityLitres + 10f);
            t.Report("pastTheLine", sim.Hull.PastTheLine);
            yield return new WaitForSeconds(1f);
            yield return t.Shot("hud-past-line");
            yield return AutoTest.Until(() => sim.Hull.Sites[2].Fix == FixKind.Bung && ToolGone(bungId), 20f);
            bool fixedWithRebuilt = sim.Hull.Sites[2].Fix == FixKind.Bung && ToolGone(bungId) && FixScenarios.HasSignal(t, "joiner-bunging");
            yield return AutoTest.Until(() => Phase == VoyagePhase.Sunk, 40f);
            t.Report("sunk", Phase == VoyagePhase.Sunk);
            yield return AutoTest.Until(() => payout.Visible, RunFlow.SunkPayoutDelaySeconds + 3f);
            t.Report("payoutShownOnHostAfterSink", payout.Visible);
            yield return AutoTest.Until(() => player.Swimming && players.IsSwimming(joiner), 3f);
            t.Report("playersSwimmingAfterSink", player.Swimming && players.IsSwimming(joiner));
            var po = run.Payout;
            t.Report("sunkPaysZero", po.HasValue && po.Value.Sunk && po.Value.Pay == 0 && Array.Exists(payout.Lines, l => l == Copy.SunkNoFee));
            t.Report("purseUnchangedBySunkVoyage", run.Purse == purseBefore && po.HasValue && po.Value.Purse == purseBefore && purseBefore == pay);
            yield return t.Shot("payout-sunk");

            FixScenarios.Signal(t, "host-numbers", Numbers(payout.Numbers));
            yield return FixScenarios.WaitSignal(t, "joiner-numbers", 20f);
            string theirs = FixScenarios.HasSignal(t, "joiner-numbers") ? File.ReadAllText(FixScenarios.SignalPath(t, "joiner-numbers")) : null;
            t.Report("payoutNumbersIdentical", theirs != null && theirs.Length > 0 && theirs == Numbers(payout.Numbers));

            // A last Sail Again, which the joiner checks from its side, with the messages forced into the bad order: the reset
            // goes out while the host withholds its hull snapshots for a second, and meanwhile the joiner is sent stale
            // snapshots of the sunk hull from before the reset, after the reset message. The joiner must stay on deck.
            int planAtPay2 = arms != null ? arms.Plan.Count : -1;   // the plan stays until Sail Again
            SimSnapshot stale = StaleSnapshot(sim);
            SimSync.ScenarioWithholdSnapshots = true;
            run.HostSailAgain();
            for (float end = Time.realtimeSinceStartup + 1f; Time.realtimeSinceStartup < end;)
            {
                session.ToAll(stale, true);
                yield return null;
            }
            SimSync.ScenarioWithholdSnapshots = false;
            yield return new WaitForSeconds(0.6f);
            bool rebuilt2 = RebuiltAtSpawn(bungId, out whyNot);
            if (!rebuilt2) Debug.Log("full-run: bung not rebuilt after the last Sail Again: " + whyNot);
            t.Report("usedUpToolRebuiltOnHost", rebuilt1 && rebuilt2);
            bool planCleared2 = arms != null && arms.Plan.Count == 0 && arms.PlanVoyage == 0 && arms.All.Count == 0;
            if (arms != null) arms.Started -= onArm;
            t.Report("armsAppearedInVoyageTwo", armsAppeared);
            t.Report("armPlanAtSecondPayout", planAtPay2);
            t.Report("armPlanVoyageTwoHasOne", plan2 && armsAppeared == 0);
            t.Report("armPlanClearedBySailAgain", planCleared1 && planAtPay2 == 1 && planCleared2 && armsAppeared == 0);
            yield return FixScenarios.WaitSignal(t, "joiner-done", 25f);
            t.Report("rebuiltToolFixesAHole", fixedWithRebuilt && FixScenarios.HasSignal(t, "joiner-bunged"));
            t.Report("joinerFinished", FixScenarios.HasSignal(t, "joiner-done"));
            yield return AutoTest.Until(() => session.PlayerIds.Count < 2, 15f);   // the joiner's report is written before this session ends
            yield return ArmInARealVoyageTwo(t);
        }

        // A measurement, after every other step: a new session of the host alone (so the next voyages are 1 and 2), voyage one
        // as it comes, then voyage two with the plan on (Auto), in the real run flow on the 40 s voyage. When the arm appears
        // against its planned time is logged; the key holds when it appeared, the voyage ended (arrived or sunk) and the pay
        // screen came up, with no error logged on the way.
        IEnumerator ArmInARealVoyageTwo(AutoTest t)
        {
            var arms = run.Arms;
            var sim = Sim;
            run.Leave();
            yield return AutoTest.Until(() => !session.InSession && GameObject.Find("NetworkManager") == null, 5f);
            yield return new WaitForSeconds(0.5f);
            menu.Host();
            yield return AutoTest.Until(() => session.InSession && session.IsHost, 5f);
            RunFlow.FastSignOn = true;   // the board's clocks and the payout's return, 10 times as fast
            yield return AutoTest.Until(() => AtTavernSpot(player), 3f);
            yield return SignAtBoard();
            yield return AutoTest.Until(() => Phase == VoyagePhase.Sailing, 8f);
            bool one = Phase == VoyagePhase.Sailing && run.VoyagesDone == 0;
            yield return AutoTest.Until(() => Phase == VoyagePhase.Dock && run.VoyagesDone == 1, 70f);   // ends, pays, comes back
            int errors = 0;
            Application.LogCallback onLog = (message, stack, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++;
            };
            Application.logMessageReceived += onLog;
            float appeared = float.NaN;
            Action<ArmCrew.Arm> onArm = _ => { if (float.IsNaN(appeared)) appeared = arms.SailedSeconds; };
            if (arms != null)
            {
                arms.Auto = true;
                arms.Started += onArm;
            }
            yield return AutoTest.Until(() => AtTavernSpot(player), 3f);
            yield return SignAtBoard();
            yield return AutoTest.Until(() => Phase == VoyagePhase.Sailing, 8f);
            float planned = arms != null && arms.Plan.Count > 0 ? arms.Plan[0].AtSeconds : float.NaN;
            bool two = arms != null && arms.PlanVoyage == 2 && arms.Plan.Count == 1;
            RunFlow.FastSignOn = false;   // the payout stays up to be read
            yield return AutoTest.UntilGameTime(() => Phase == VoyagePhase.Arrived || Phase == VoyagePhase.Sunk, 50f);
            VoyagePhase end = Phase;
            yield return AutoTest.Until(() => payout.Visible && run.Payout.HasValue, RunFlow.SunkPayoutDelaySeconds + 3f);
            bool paid = payout.Visible && run.Payout.HasValue && run.Payout.Value.Voyage == 2;
            Application.logMessageReceived -= onLog;
            if (arms != null)
            {
                arms.Started -= onArm;
                arms.Auto = false;
            }
            Debug.Log("full-run: arm in a real voyage two: voyage one " + one + ", plan voyage two " + two + ", planned " + F(planned)
                + " s, appeared " + F(appeared) + " s under way, voyage ended " + end + ", paid " + paid
                + (run.Payout.HasValue ? " (pay " + run.Payout.Value.Pay + ", sunk " + run.Payout.Value.Sunk + ")" : "") + ", errors " + errors);
            t.Report("armMeetsARealVoyageTwo", one && two && !float.IsNaN(appeared) && (end == VoyagePhase.Arrived || end == VoyagePhase.Sunk)
                && paid && errors == 0);
            yield return t.Shot("payout-after-arm");
        }

        // Host: one point off the player, with CrewVitals.Hurting on for that call only.
        static void HurtForAStep(CrewVitals vitals, int player)
        {
            if (vitals == null) return;
            CrewVitals.Hurting = true;
            vitals.HostHurt(player, 1);
            CrewVitals.Hurting = false;
        }

        // Both players full by this window's word, and its voyage panel drawing five pips.
        bool FullWithPips(CrewVitals vitals, int other) =>
            vitals != null && vitals.HealthOf(session.LocalId) == 5 && vitals.HealthOf(other) == 5 && hud.PipsShown == 5;

        // All three barrels read 4 swigs by this window's word.
        static bool BarrelsFull(CrewVitals vitals)
        {
            if (vitals == null) return false;
            for (int b = 0; b < DinghyBuilder.CargoCount; b++) if (vitals.SwigsLeft(b) != 4) return false;
            return true;
        }

        // barrelsFullOnVoyageTwo, after the second cast-off: each barrel's swigs, and the key (the host also needs its voyage-one
        // swig to have been taken).
        static void ReportBarrelsFull(AutoTest t, CrewVitals vitals, bool swigOnVoyageOne)
        {
            for (int b = 0; b < DinghyBuilder.CargoCount; b++) t.Report("voyageTwoBarrel" + b + "Swigs", vitals != null ? vitals.SwigsLeft(b) : -1);
            t.Report("barrelsFullOnVoyageTwo", swigOnVoyageOne && BarrelsFull(vitals));
        }

        static IEnumerator Watch(Func<bool> keepGoing, Action each)
        {
            while (keepGoing()) { each(); yield return null; }
        }

        // The snapshot the host would send of its hull right now (built as SimSync sends it), to replay after a reset.
        static SimSnapshot StaleSnapshot(SimSync sim)
        {
            int n = sim.Hull.Sites.Count;
            var m = new SimSnapshot
            {
                Epoch = sim.Epoch, SeaTime = sim.SeaTime, Intensity = sim.SeaIntensity, Flood = sim.Hull.Flood01, SinkExtra = sim.SinkExtra, ListSide = sim.ListSide,
                Progress = sim.Clock.Progress01, Phase = (byte)sim.Clock.Phase, PastTheLine = sim.Hull.PastTheLine, Sunk = sim.Hull.Sunk,
                SiteState = new byte[n], SiteFix = new byte[n], SiteHits = new byte[n],
            };
            for (int i = 0; i < n; i++)
            {
                var s = sim.Hull.Sites[i];
                m.SiteState[i] = (byte)s.State;
                m.SiteFix[i] = (byte)s.Fix;
                m.SiteHits[i] = (byte)Mathf.Clamp(s.FixHitsLeft, 0, 255);
            }
            return m;
        }

        static bool HostProgressAt(List<KeyValuePair<long, float>> s, long at, out float progress)
        {
            progress = 0f;
            for (int i = 1; i < s.Count; i++)
            {
                if (s[i].Key < at) continue;
                long span = s[i].Key - s[i - 1].Key;
                if (s[i - 1].Key > at) return false;
                progress = Mathf.Lerp(s[i - 1].Value, s[i].Value, span > 0 ? (float)(at - s[i - 1].Key) / span : 0f);
                return true;
            }
            return false;
        }

        IEnumerator FullRunJoiner(AutoTest t)
        {
            var sim = Sim;
            int bungId = fix.Tool(ToolKind.Bung, 0).Id;   // before anyone uses it
            yield return JoinUntilIn(30f, 3f);
            t.Report("connected", session.InSession);
            if (!session.InSession) yield break;
            bool noNibblers = true;
            for (float end = Time.realtimeSinceStartup + 1f; Time.realtimeSinceStartup < end;) { noNibblers &= crew.All.Count == 0; yield return null; }
            t.Report("noNibblersAtDock", noNibblers);

            yield return FixScenarios.WaitSignal(t, "host-checked-dock", 20f);
            yield return SignAtBoard();
            yield return AutoTest.Until(() => ShowsAllReady(2), 20f);
            bool sees = ShowsAllReady(2);
            t.Report("readyShownOnBothWindows", sees);
            if (sees) FixScenarios.Signal(t, "joiner-sees-ready");

            yield return AutoTest.Until(() => Phase == VoyagePhase.Sailing, 30f);
            float sailedAt = Time.realtimeSinceStartup;
            yield return AutoTest.Until(() => crew.All.Count == 1, 3f);
            t.Report("nibblersOnJoiner", crew.All.Count, 1f, 1f);

            // Health: five pips; the host's hurt shows here as four within half a second; a second one, pictured at three.
            yield return AutoTest.Until(() => hud.PipsShown == 5, 3f);
            t.Report("pipsShownFive", hud.PipsShown == 5);
            FixScenarios.Signal(t, "pips-ready");
            yield return AutoTest.Until(() => hud.PipsShown == 4, 5f);
            long fourAt = hud.PipsShown == 4 ? Now : 0L;
            yield return FixScenarios.WaitSignal(t, "pips-hurt", 5f);
            long hurtAt = FixScenarios.HasSignal(t, "pips-hurt")
                && long.TryParse(File.ReadAllText(FixScenarios.SignalPath(t, "pips-hurt")), NumberStyles.Integer, CultureInfo.InvariantCulture, out long h) ? h : 0L;
            float pipsLag = fourAt > 0 && hurtAt > 0 ? (fourAt - hurtAt) / (float)TimeSpan.TicksPerSecond : float.NaN;
            t.Report("pipsFourAfterS", pipsLag);
            t.Report("pipsFollowAHurt", fourAt > 0 && pipsLag >= 0f && pipsLag <= 0.5f);
            FixScenarios.Signal(t, "pips-four");
            yield return AutoTest.Until(() => hud.PipsShown == 3, 5f);
            yield return AutoTest.UntilGameTime(() => false, VitalsView.FlashSeconds + 0.1f);   // the picture without the flash
            yield return t.Shot("health-pips");

            // The HUD progress at a known wall-clock moment, 4 s into the voyage.
            yield return new WaitForSeconds(4f);
            yield return null;
            t.Report("hudShowsProgress", hud.ProgressShown && hud.DisplayedProgress > 0f);
            FixScenarios.Signal(t, "joiner-progress", hud.LastDrawnAt.ToString(CultureInfo.InvariantCulture) + " " + F(hud.DisplayedProgress));

            // The host's bung is used up in this window too, before it leaves.
            yield return FixScenarios.WaitSignal(t, "bung-used", 20f);
            yield return AutoTest.Until(() => ToolGone(bungId), 3f);
            bool sawGone1 = FixScenarios.HasSignal(t, "bung-used") && ToolGone(bungId);

            // Leave 10 s in (or once the bung is gone, if later), then try to come back while the voyage is under way.
            yield return new WaitForSeconds(Mathf.Max(0f, 10f - (Time.realtimeSinceStartup - sailedAt)));
            run.Leave();
            yield return AutoTest.Until(() => !session.InSession && !session.IsClient && menu.Visible, 5f);
            t.Report("leftToMenu", !session.InSession && menu.Visible && run.EndReasonText == "");
            bool everIn = false;
            menu.Join("127.0.0.1");
            for (float end = Time.realtimeSinceStartup + 10f; session.IsClient && Time.realtimeSinceStartup < end;)
            {
                everIn |= session.InSession;
                yield return null;
            }
            yield return null;
            bool refused = !session.IsClient && !everIn && session.LastEnd == NetSession.EndKind.RefusedVoyage;
            t.Report("joinRefusedWhileSailing", refused && menu.Visible && run.EndReasonText == Copy.EndReason(NetSession.EndKind.RefusedVoyage));
            yield return t.Shot("refused");
            if (refused) FixScenarios.Signal(t, "refused");

            // Retry until the host is back at the dock.
            yield return JoinUntilIn(90f, 3f);
            yield return AutoTest.Until(() => session.InSession && Phase == VoyagePhase.Dock && HullFresh(), 3f);
            t.Report("rejoinAllowedAtDock", session.InSession && Phase == VoyagePhase.Dock && HullFresh());
            if (!session.InSession) yield break;
            yield return null;
            t.Report("noPipsAtTheDock", Phase == VoyagePhase.Dock && hud.PipsShown == -1);
            yield return SignAtBoard();

            // Voyage two: bung site 2 with the rebuilt bung (same id) while the boat floods and sinks.
            GameSettings.SloshExaggeration = 0f;
            yield return AutoTest.Until(() => Phase == VoyagePhase.Sailing, 30f);
            yield return AutoTest.Until(() => FullWithPips(run.Vitals, NetSession.HostId), 3f);
            t.Report("fullAgainOnVoyageTwo", FullWithPips(run.Vitals, NetSession.HostId));
            // This window filled its own barrels when it left in voyage one, so it must hear the cast-off's word, not its own
            // memory: the host sends it reliably at cast-off, and 0.6 s more (the row runs with 100 ms of lag) lets it land.
            yield return new WaitForSeconds(0.6f);
            ReportBarrelsFull(t, run.Vitals, true);
            yield return AutoTest.Until(() => sim.Hull.Sites[2].Leaking, 5f);
            NetProp rebuiltBung = fix.Tool(ToolKind.Bung, 0);
            bool sameId = rebuiltBung != null && rebuiltBung.Id == bungId && rebuiltBung.Tool.UsesLeft == 1;
            bool gotBung = false;
            if (sameId) yield return fix.Grab(rebuiltBung, g => gotBung = g);
            if (gotBung) FixScenarios.Signal(t, "joiner-bunging");
            yield return fix.StandAt(2, FixScenarios.WorkSpot[2]);
            carry.UseHeld = true;
            yield return AutoTest.Until(() => sim.Hull.Sites[2].Fix == FixKind.Bung, 10f);
            carry.UseHeld = false;
            yield return AutoTest.Until(() => ToolGone(bungId), 3f);
            bool bunged = sameId && gotBung && sim.Hull.Sites[2].Fix == FixKind.Bung && ToolGone(bungId);
            t.Report("rebuiltToolFixesAHole", bunged);
            t.Report("usedUpToolDestroyedDuringVoyage", sawGone1 && bunged);
            if (bunged) FixScenarios.Signal(t, "joiner-bunged");

            // Any Nibbler roster naming a Nibbler from the payout on (the crew still floats there) to the end: Sail Again
            // must not create one, even for a moment.
            int rostersWithNibblers = 0;
            bool watchRosters = false;
            session.OnClient<NibblerRosterMsg>(m => { if (watchRosters && m.Props != null && m.Props.Length > 0) rostersWithNibblers++; });
            // When the last Sail Again's reset message arrives (after RunFlow's own handler has run).
            float resetAt = -1f;
            session.OnClient<DockResetMsg>(_ => { if (watchRosters && resetAt < 0f) resetAt = Time.realtimeSinceStartup; });

            // Voyage two sinks.
            yield return AutoTest.Until(() => Phase == VoyagePhase.Sunk, 60f);
            yield return AutoTest.Until(() => payout.Visible, RunFlow.SunkPayoutDelaySeconds + 3f);
            t.Report("payoutShownOnJoiner", payout.Visible && run.Payout.HasValue);
            watchRosters = true;
            t.Report("sunkPaysZero", run.Payout.HasValue && run.Payout.Value.Sunk && run.Payout.Value.Pay == 0);
            yield return AutoTest.Until(() => player.Swimming, 3f);
            t.Report("playersSwimmingAfterSink", player.Swimming);
            FixScenarios.Signal(t, "joiner-numbers", Numbers(payout.Numbers));
            yield return FixScenarios.WaitSignal(t, "host-numbers", 20f);
            string theirs = FixScenarios.HasSignal(t, "host-numbers") ? File.ReadAllText(FixScenarios.SignalPath(t, "host-numbers")) : null;
            t.Report("payoutNumbersIdentical", theirs != null && theirs.Length > 0 && theirs == Numbers(payout.Numbers));
            yield return t.Shot("payout-sunk");

            // The host's last Sail Again, seen from here. The host forces the bad order (the reset before any fresh hull, then
            // stale sunk hulls after it): for 2.5 s from the reset this player is never in the water and the hull is never
            // the sunk one from before the reset.
            yield return AutoTest.Until(() => resetAt >= 0f, 20f);
            bool stayedAboard = resetAt >= 0f, sawStaleHull = false;
            int wentOver = 0;
            Action onOver = () => wentOver++;
            player.WentOverboard += onOver;
            for (float end = Time.realtimeSinceStartup + 2.5f; Time.realtimeSinceStartup < end;)
            {
                stayedAboard &= !player.Swimming;
                sawStaleHull |= sim.Hull.Sunk || sim.SinkExtra > 0f;
                yield return null;
            }
            player.WentOverboard -= onOver;
            t.Report("neverInWaterAfterDockReset", stayedAboard && wentOver == 0);
            t.Report("noStaleHullAfterDockReset", resetAt >= 0f && !sawStaleHull);
            yield return AutoTest.Until(() => Phase == VoyagePhase.Dock, 20f);
            bool noneAtDock = true;
            for (float end = Time.realtimeSinceStartup + 1.2f; Time.realtimeSinceStartup < end;) { noneAtDock &= crew.All.Count == 0; yield return null; }
            bool atSpawn = PropsAtSpawn(out string why);
            if (!atSpawn) Debug.Log("full-run: joiner props not at spawn after Sail Again: " + why);
            t.Report("propsBackAtSpawnOnJoiner", atSpawn);
            t.Report("toolsAndBucketsResetOnJoiner", ToolsFull() && BucketsEmpty());
            t.Report("playersBackAtSpawn", AtTavernSpot(player) && !payout.Visible && HullFresh());

            // The bung, used up again in voyage two, rebuilt here by the host's reset: same id, at spawn, one use, and it
            // can be picked up (from the dinghy: the player is ashore after the reset, so the scenario sends it to sea).
            bool rebuilt = RebuiltAtSpawn(bungId, out string whyNot);
            if (!rebuilt) Debug.Log("full-run: joiner bung not rebuilt after Sail Again: " + whyNot);
            if (Tavern.Instance != null) Tavern.Instance.GoToSea(Dinghy.Spawn);
            bool grabbedRebuilt = false;
            if (rebuilt) yield return fix.Grab(Registered(bungId), g => grabbedRebuilt = g);
            t.Report("usedUpToolRebuiltOnJoiner", rebuilt && grabbedRebuilt);
            if (grabbedRebuilt) carry.Drop();
            noneAtDock &= crew.All.Count == 0;
            t.Report("noNibblerSpawnBurstOnSailAgain", noneAtDock && rostersWithNibblers == 0);
            FixScenarios.Signal(t, "joiner-done");
        }

        // ---- session-end-clean ---------------------------------------------------------------------------

        IEnumerator SessionEndClean(AutoTest t)
        {
            RunFlow.FastVoyage = true;
            RunFlow.FastSignOn = true;
            yield return null;
            if (t.IsHost) yield return SessionEndHost(t); else yield return SessionEndJoiner(t);
        }

        IEnumerator SessionEndHost(AutoTest t)
        {
            var sim = Sim;
            menu.Host();
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 40f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;

            // Both sign on, and the host ends the session as soon as the joiner says it has the departure: the joiner's fade
            // part way, the joiner still ashore, both signed, the board at Go. Then the host hosts again.
            yield return AutoTest.Until(() => run.HasSigned(joiner), 15f);
            yield return SignAtBoard();
            yield return AutoTest.Until(() => run.Departing, 5f);
            yield return FixScenarios.WaitSignal(t, "joiner-departing", 0.3f);
            Debug.Log("session-end-clean: host ends the session, departing " + run.Departing + ", phase " + Phase);
            run.Leave();
            yield return AutoTest.Until(() => !session.InSession && GameObject.Find("NetworkManager") == null, 3f);
            yield return new WaitForSeconds(0.5f);
            t.Report("noLookLeftAfterSessionEnd", LookSync.Instance != null && LookSync.Instance.Count == 0);
            menu.Host();
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 40f);
            joiner = OtherPlayer();
            if (joiner <= 0) yield break;

            // A voyage under way, ended by the host 2 s in (every window's clock was Sailing); the host hosts again and the
            // joiner joins again, and each must be ashore at its spot by itself.
            yield return AutoTest.Until(() => run.HasSigned(joiner), 15f);
            yield return SignAtBoard();
            yield return AutoTest.Until(() => Phase == VoyagePhase.Sailing, 8f);
            bool sailed = Phase == VoyagePhase.Sailing;
            yield return new WaitForSeconds(2f);
            run.Leave();
            yield return AutoTest.Until(() => !session.InSession && GameObject.Find("NetworkManager") == null, 3f);
            yield return new WaitForSeconds(0.5f);
            menu.Host();
            yield return AutoTest.Until(() => session.InSession, 5f);
            yield return AutoTest.Until(() => AtTavernSpot(player), 2f);
            Debug.Log("session-end-clean: host after rejoining, sailed before " + sailed + ", in session " + session.InSession
                + ", ashore " + (Tavern.Instance != null && Tavern.Instance.Ashore) + ", at spot " + AtTavernSpot(player));
            t.Report("ashoreAfterRejoining", sailed && session.InSession && AtTavernSpot(player));
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 40f);
            joiner = OtherPlayer();
            if (joiner <= 0) yield break;

            // Voyage one: straight there, for a purse that is not zero.
            yield return AutoTest.Until(() => run.HasSigned(joiner), 15f);
            yield return SignAtBoard();
            yield return AutoTest.Until(() => Phase == VoyagePhase.Arrived, 55f);
            yield return AutoTest.Until(() => payout.Visible, 3f);
            t.Report("firstVoyagePaid", run.Purse > 0);
            run.HostSailAgain();   // or the payout already went by itself

            // Voyage two, and the mess.
            yield return AutoTest.Until(() => Phase == VoyagePhase.Dock, 5f);
            yield return AutoTest.Until(() => run.HasSigned(joiner), 15f);
            yield return SignAtBoard();
            yield return AutoTest.Until(() => Phase == VoyagePhase.Sailing, 8f);
            t.Report("sailing", Phase == VoyagePhase.Sailing);
            GameSettings.SloshExaggeration = 0f;
            // The cast-off's Nibblers go over the side at once, before the first rest (4 s at least) lets any pick a spot: one
            // swims back only after 30 s under way, longer than this setup takes, so none can punch the jam out of site 0 before
            // setupBeforeQuit reads it. They stay in the session, so the joiner's noNibblers still sees them cleared.
            for (int i = 0; i < crew.All.Count; i++)
                if (crew.All[i] != null) carry.Floaters.HostPutInSea(crew.All[i].Prop, new Vector3(-(Dinghy.HalfBeam + 2f + i), 0f, -1f));
            float setupFrom = Time.time;

            // A bung used up on site 2.
            sim.HostHit(2);
            sim.HostHit(2);
            NetProp bung = fix.Tool(ToolKind.Bung, 0);
            int bungId = bung.Id;
            bool grabbed = false;
            yield return fix.Grab(bung, g => grabbed = g);
            yield return fix.StandAt(2, FixScenarios.WorkSpot[2]);
            carry.UseHeld = true;
            yield return AutoTest.Until(() => sim.Hull.Sites[2].Fix == FixKind.Bung, 10f);
            carry.UseHeld = false;
            yield return AutoTest.Until(() => ToolGone(bungId), 2f);
            bool bungGone = grabbed && ToolGone(bungId);

            // A crate jammed into site 0.
            sim.HostHit(0);
            sim.HostHit(0);
            NetProp crate0 = fix.Crate(0);
            yield return fix.Grab(crate0, g => grabbed = g);
            yield return fix.StandAt(0, FixScenarios.WorkSpot[0]);
            carry.PressUse();
            yield return AutoTest.Until(() => sim.Hull.Sites[0].Fix == FixKind.Jam, 3f);

            // A crate floating: put over the side.
            NetProp crate1 = fix.Crate(1);
            crate1.Body.linearVelocity = Vector3.zero;
            crate1.Body.position = new Vector3(Dinghy.HalfBeam + 2f, 0f, 0f);
            yield return AutoTest.Until(() => crate1.Floating, 3f);

            // A bucket full, still in the host's hands.
            sim.HostAddWater(60f);
            NetProp bucket = fix.BucketProp(0);
            yield return fix.Grab(bucket, g => grabbed &= g);
            fix.BailAim(FixScenarios.BailHostSpot, FixScenarios.HostDipYaw, FixScenarios.DipPitch);
            yield return fix.BailWaitAt(bucket, p => Dinghy.InFootprint(p) && fix.InBilge(bucket));
            carry.PressUse();
            yield return AutoTest.Until(() => bucket.Bucket.Litres > 0f, 3f);

            yield return FixScenarios.WaitSignal(t, "joiner-holding", 30f);
            NetProp tape = fix.Tool(ToolKind.TapeRoll, 0);
            bool ready = bungGone && sim.Hull.Sites[0].Fix == FixKind.Jam && crate0.Mode == PropMode.Jammed && crate1.Floating
                && bucket.Bucket.Litres > 0f && bucket.Holder == NetSession.HostId && tape.Holder == joiner && Phase == VoyagePhase.Sailing;
            Debug.Log("session-end-clean: setup read " + F(Time.time - setupFrom) + " s (game time) after the Nibblers went over the side");
            t.Report("setupBeforeQuit", ready);
            yield return t.Shot("before-quit");
            // An arm, started 2 s or less before the quit, still in its warning when the session ends (it touches nothing).
            var arm = run.Arms != null ? run.Arms.HostStartVisit(3, ArmRules.PointsFor(2)) : null;
            float armFrom = Time.time;
            if (arm != null) yield return FixScenarios.WaitSignal(t, "joiner-saw-arm", 1.5f);
            Debug.Log("session-end-clean: host quits " + F(Time.time - armFrom) + " s after starting an arm (" + (arm != null) + ")");
            FixScenarios.Signal(t, "host-quitting");
            // Finish writes the report, then quits the application with the session still up.
        }

        IEnumerator SessionEndJoiner(AutoTest t)
        {
            var sim = Sim;
            int bungId = fix.Tool(ToolKind.Bung, 0).Id;   // before anyone uses it
            yield return JoinUntilIn(30f, 3f);
            t.Report("connected", session.InSession);
            if (!session.InSession) yield break;

            // The host ends the session part way through the departure's fade. Up to the end this window shows both signed,
            // the board at Go, departing, the fade part way and the tavern on; after it, back at the menu on the dinghy, and
            // each of those cleared. Then back in for the rest.
            var tavern = Tavern.Instance;
            var fade = ScreenFade.Instance;
            int me = session.LocalId;
            yield return SignAtBoard();
            bool lastSigned = false, lastDeparting = false, lastAshore = false;
            SignOnState lastSign = SignOnState.Waiting;
            float lastAlpha = 0f;
            bool told = false;
            for (float end = Time.realtimeSinceStartup + 20f; session.InSession && Time.realtimeSinceStartup < end;)
            {
                if (!told && run.Departing) { FixScenarios.Signal(t, "joiner-departing"); told = true; }
                lastSigned = run.HasSigned(NetSession.HostId) && run.HasSigned(me);
                lastSign = run.Sign;
                lastDeparting = run.Departing;
                lastAshore = tavern != null && tavern.Ashore;
                lastAlpha = fade != null ? fade.Alpha : 0f;
                yield return null;
            }
            yield return null;
            yield return new WaitForSeconds(0.5f);
            bool before = lastSigned && lastSign == SignOnState.Go && lastDeparting && lastAshore && lastAlpha > 0f && lastAlpha < 1f;
            Debug.Log("session-end-clean: at the mid-fade end this window had signed both " + lastSigned + ", board " + lastSign + ", departing "
                + lastDeparting + ", ashore " + lastAshore + ", alpha " + lastAlpha.ToString("F2", CultureInfo.InvariantCulture));
            bool tavernOff = tavern != null && !tavern.Ashore && !tavern.Root.gameObject.activeSelf;
            bool fadeClear = fade != null && fade.Alpha == 0f;
            bool noneSigned = !run.HasSigned(NetSession.HostId) && !run.HasSigned(me);
            t.Report("tavernOffAfterSessionEnd", tavernOff);
            t.Report("fadeClearAfterSessionEnd", fadeClear);
            t.Report("noSignedLeftAfterSessionEnd", noneSigned);
            t.Report("boardWaitingAfterSessionEnd", run.Sign == SignOnState.Waiting);
            t.Report("notDepartingAfterSessionEnd", !run.Departing);
            // Ended while ashore, back at the menu (whose backdrop is the dinghy at sea): the sea's light.
            t.Report("seaLookRestored", lastAshore && SeaLookRestored("at the menu after a session ended ashore"));
            t.Report("noLookLeftAfterSessionEnd", LookSync.Instance != null && LookSync.Instance.Count == 0);
            t.Report("endedMidFadeIsClean", before && menu.Visible && !session.InSession && AtSpawn(player) && tavernOff && fadeClear && noneSigned
                && run.Sign == SignOnState.Waiting && !run.Departing);
            yield return JoinUntilIn(60f, 3f);
            if (!session.InSession) yield break;

            // A voyage under way that the host ends 2 s in; then back in, and ashore at this window's spot by itself.
            yield return SignAtBoard();
            yield return AutoTest.Until(() => Phase == VoyagePhase.Sailing || !session.InSession, 15f);
            bool sailed = session.InSession && Phase == VoyagePhase.Sailing;
            yield return AutoTest.Until(() => !session.InSession, 15f);
            yield return new WaitForSeconds(0.3f);
            yield return JoinUntilIn(60f, 3f);
            if (session.InSession) yield return AutoTest.Until(() => AtTavernSpot(player), 2f);
            Debug.Log("session-end-clean: joiner after rejoining, sailed before " + sailed + ", in session " + session.InSession
                + ", ashore " + (tavern != null && tavern.Ashore) + ", at spot " + AtTavernSpot(player));
            t.Report("ashoreAfterRejoining", sailed && session.InSession && AtTavernSpot(player));
            if (!session.InSession) yield break;

            yield return SignAtBoard();
            yield return AutoTest.Until(() => Phase == VoyagePhase.Arrived, 60f);
            yield return AutoTest.Until(() => Phase == VoyagePhase.Dock, 20f);
            yield return SignAtBoard();
            yield return AutoTest.Until(() => Phase == VoyagePhase.Sailing, 30f);
            NetProp tape = fix.Tool(ToolKind.TapeRoll, 0);
            bool grabbed = false;
            yield return fix.Grab(tape, g => grabbed = g);
            t.Report("holdingTool", grabbed && carry.Held == tape);
            FixScenarios.Signal(t, "joiner-holding");

            // Mirror state seen before the quit, so the cleanup has something to clean.
            yield return AutoTest.Until(() => sim.Hull.Sites[0].Fix == FixKind.Jam && fix.Crate(1).Floating && sim.Hull.Flood01 > 0f, 30f);
            bool sawDirty = sim.Hull.Sites[0].Fix == FixKind.Jam && fix.Crate(1).Floating && sim.Hull.Flood01 > 0f && run.Purse > 0;
            yield return AutoTest.Until(() => ToolGone(bungId) || !session.InSession, 10f);
            bool sawBungGone = ToolGone(bungId) && session.InSession;
            var arms = run.Arms;
            int armsBefore = -1;
            bool toldArm = false;
            yield return AutoTest.Until(() =>
            {
                if (!session.InSession) return true;
                armsBefore = arms != null ? arms.All.Count : -1;
                if (!toldArm && armsBefore > 0) { toldArm = true; FixScenarios.Signal(t, "joiner-saw-arm"); }
                return false;
            }, 40f);
            yield return null;
            yield return new WaitForSeconds(0.5f);
            t.Report("armsBeforeSessionEnd", armsBefore);
            t.Report("noArmAfterSessionEnd", armsBefore == 1 && arms != null && arms.All.Count == 0);

            t.Report("backAtMenuWithReason", menu.Visible && !session.InSession && run.EndReasonText == Copy.EndReason(NetSession.EndKind.Disconnected));
            yield return t.Shot("menu-after-host-quit");
            bool fresh = HullFresh() && Phase == VoyagePhase.Dock;
            yield return new WaitForSeconds(2f);   // nothing ticks the old hull back to life
            t.Report("hullFreshAndAtDock", fresh && HullFresh() && Phase == VoyagePhase.Dock);
            bool clean = carry.Held == null && props.HeldByLocal == null;
            foreach (var p in props.All) clean &= p.Mode == PropMode.Free && p.Holder == -1;
            t.Report("noPropFloatingHeldOrJammed", clean);
            bool atSpawn = PropsAtSpawn(out string why);
            if (!atSpawn) Debug.Log("session-end-clean: props not at spawn: " + why);
            t.Report("propsBackAtSpawn", atSpawn && ToolsFull());
            t.Report("bucketsEmpty", BucketsEmpty());
            t.Report("noNibblers", crew.All.Count == 0 && GameObject.Find("Nibbler" + NibblerCrew.FirstId) == null);
            t.Report("purseZero", run.Purse == 0 && run.VoyagesDone == 0 && !run.Payout.HasValue);
            t.Report("sawMidVoyageStateBeforeQuit", sawDirty);
            bool bungBack = RebuiltAtSpawn(bungId, out string whyNot);
            if (!bungBack) Debug.Log("session-end-clean: bung not back after the session ended: " + whyNot);
            t.Report("usedUpToolBackAfterSessionEnd", sawBungGone && bungBack);

            // Host a new session in the same process and cast off.
            menu.Host();
            yield return AutoTest.Until(() => session.InSession && session.IsHost, 5f);
            yield return AutoTest.Until(() => AtTavernSpot(player), 2f);
            yield return SignAtBoard();
            yield return AutoTest.Until(() => Phase == VoyagePhase.Sailing && crew.All.Count == 1, 6f);
            t.Report("canHostAgainAndCastOff", session.IsHost && Phase == VoyagePhase.Sailing && crew.All.Count == 1 && sim.Clock.Progress01 >= 0f);
            // This window's last session had a voyage done; the new session's first cast-off is voyage one again.
            t.Report("voyageBackToOneInANewSession", session.IsHost && Phase == VoyagePhase.Sailing && crew.Voyage == 1);
            // Its own plan: voyage one, no visits (this window never held a plan before; the values are reported).
            t.Report("newSessionPlanVoyage", arms != null ? arms.PlanVoyage : -1);
            t.Report("newSessionPlanCount", arms != null ? arms.Plan.Count : -1);
            t.Report("newSessionVoyageOneHasNoPlan", arms != null && arms.PlanVoyage == 1 && arms.Plan.Count == 0);
            yield return new WaitForSeconds(1f);
            run.Leave();
            yield return null;
        }

        // ---- menu-look -----------------------------------------------------------------------------------

        IEnumerator MenuLook(AutoTest t)
        {
            RunFlow.FastVoyage = true;
            var sim = Sim;
            yield return new WaitForSeconds(1f);
            t.Report("menuVisible", menu.Visible);
            yield return t.Shot("menu");
            run.SettingsOpen = true;
            yield return new WaitForSeconds(0.3f);
            t.Report("settingsVisible", menu.SettingsVisible);
            yield return t.Shot("settings");
            run.SettingsOpen = false;

            menu.Host();
            yield return AutoTest.Until(() => session.InSession, 5f);
            t.Report("hosting", session.InSession);
            if (!session.InSession) yield break;
            yield return new WaitForSeconds(0.5f);
            yield return t.Shot("tavern");
            // At the board, before and after signing. The board's clocks run at normal speed here, so the countdown (5 s)
            // leaves time for the picture.
            player.TeleportToDeck(TavernBuilder.BoardCentre + new Vector3(-0.5f, -1.4f, 0.8f));
            player.LookAt(TavernBuilder.BoardCentre);
            yield return new WaitForSeconds(0.3f);
            yield return t.Shot("dock-not-ready");
            run.RequestSign(true);
            yield return AutoTest.Until(() => ShowsAllReady(1), 3f);
            t.Report("dockLineShown", ShowsAllReady(1));
            yield return t.Shot("dock-ready");

            yield return AutoTest.Until(() => Phase == VoyagePhase.Sailing, 10f);
            sim.HostHit(0);
            sim.HostHit(0);
            sim.HostHit(1);
            sim.HostHit(1);
            sim.HostApplyFix(1, FixKind.Tape);
            yield return new WaitForSeconds(6f);
            t.Report("hudVisible", hud.ProgressShown);
            yield return t.Shot("hud");

            yield return AutoTest.Until(() => payout.Visible, 50f);
            t.Report("payoutVisible", payout.Visible);
            var po = run.Payout;
            t.Report("payoutHasTapedAndOpen", po.HasValue && po.Value.Taped >= 1 && po.Value.OpenSmall + po.Value.OpenLarge >= 1);
            yield return new WaitForSeconds(0.5f);
            yield return t.Shot("payout");
            run.Leave();
            yield return null;
            // The menu was up at the start and again now, asking whether to start Steam: an automated run never does.
            yield return new WaitForSeconds(0.5f);
            t.Report("steamNeverInitialised", menu.Visible && !SteamLobby.InitialisedThisProcess && SteamLobby.InitCalls == 0);
        }

        // shop (selftest, run flow): a voyage to earn the pay, back to the tavern, three things bought at the bar, and on the
        // next voyage those things are on deck and the unbought one is not; leaving takes them off again.
        IEnumerator ShopCheck(AutoTest t)
        {
            RunFlow.FastVoyage = true;
            menu.Host();
            yield return AutoTest.Until(() => session.InSession, 5f);
            t.Report("hosting", session.InSession);
            if (!session.InSession) yield break;
            var shop = Shop.Instance;
            Vector3 atBoard = TavernBuilder.BoardCentre + new Vector3(-0.5f, -1.4f, 0.8f);
            yield return new WaitForSeconds(0.5f);
            player.TeleportToDeck(atBoard);
            player.LookAt(TavernBuilder.BoardCentre);
            yield return new WaitForSeconds(0.3f);
            run.RequestSign(true);
            yield return AutoTest.Until(() => Phase == VoyagePhase.Sailing, 15f);
            t.Report("noSparesUnbought", props.ById(DinghyBuilder.SpareFirstId) == null);
            yield return AutoTest.Until(() => payout.Visible, 60f);
            int purse = run.Purse;
            t.Report("purseAfterVoyageOne", purse, 350f, 100000f);
            run.HostSailAgain();
            yield return AutoTest.Until(() => Phase == VoyagePhase.Dock && Tavern.Instance != null && Tavern.Instance.Ashore, 8f);
            yield return new WaitForSeconds(0.5f);

            // At the bar: the shop opens, three things are bought, a second ask for one of them takes nothing more.
            player.TeleportToDeck(Shop.BarFront + new Vector3(0.7f, 0f, 0f));
            player.LookAt(Shop.BarFront + Vector3.up * 1.2f);
            yield return new WaitForSeconds(0.4f);
            t.Report("shopOpens", shop != null && shop.PressUse(player) && shop.Open);
            yield return new WaitForSeconds(0.3f);
            yield return t.Shot("shop");
            session.ToHost(new BuyMsg { Item = (byte)Shop.Item.Tape }, true);
            session.ToHost(new BuyMsg { Item = (byte)Shop.Item.Bucket }, true);
            session.ToHost(new BuyMsg { Item = (byte)Shop.Item.Bungs }, true);
            yield return new WaitForSeconds(0.4f);
            int cost = Shop.PriceOf(Shop.Item.Tape) + Shop.PriceOf(Shop.Item.Bucket) + Shop.PriceOf(Shop.Item.Bungs);
            t.Report("boughtThree", shop.HasBought(Shop.Item.Tape) && shop.HasBought(Shop.Item.Bucket) && shop.HasBought(Shop.Item.Bungs) && !shop.HasBought(Shop.Item.Paste));
            t.Report("purseSpent", run.Purse == purse - cost);
            session.ToHost(new BuyMsg { Item = (byte)Shop.Item.Tape }, true);
            yield return new WaitForSeconds(0.3f);
            t.Report("noSecondCharge", run.Purse == purse - cost);
            yield return t.Shot("shop-bought");
            // Away from the bar the host does not sell.
            shop.PressUse(player);
            t.Report("shopCloses", !shop.Open && !player.Frozen);
            player.TeleportToDeck(atBoard);
            yield return new WaitForSeconds(0.4f);
            session.ToHost(new BuyMsg { Item = (byte)Shop.Item.Paste }, true);
            yield return new WaitForSeconds(0.3f);
            t.Report("noSaleAwayFromBar", !shop.HasBought(Shop.Item.Paste) && run.Purse == purse - cost);

            // Sail again: the bought things are on deck, the unbought one is not, and the shelf is clear.
            player.LookAt(TavernBuilder.BoardCentre);
            yield return new WaitForSeconds(0.2f);
            run.RequestSign(true);
            yield return AutoTest.Until(() => Phase == VoyagePhase.Sailing, 15f);
            yield return new WaitForSeconds(1f);
            NetProp tape = props.ById(DinghyBuilder.SpareFirstId), paste = props.ById(DinghyBuilder.SpareFirstId + 1);
            NetProp bucket = props.ById(DinghyBuilder.SpareFirstId + 2), bungA = props.ById(DinghyBuilder.SpareFirstId + 3), bungB = props.ById(DinghyBuilder.SpareFirstId + 4);
            t.Report("sparesAboard", tape != null && bucket != null && bungA != null && bungB != null && paste == null);
            t.Report("sparesOnDeck", tape != null && bucket != null && Dinghy.InFootprint(tape.Body.position) && Dinghy.InFootprint(bucket.Body.position));
            t.Report("spareIsATool", tape != null && tape.Tool != null && bucket != null && bucket.Bucket != null);
            t.Report("shelfClear", shop.Bought == 0);
            player.TeleportToDeck(new Vector3(0f, 0f, -0.2f));
            player.LookAt(new Vector3(-1.15f, 0.1f, 0.4f));
            yield return new WaitForSeconds(0.4f);
            yield return t.Shot("shop-aboard");
            run.Leave();
            yield return new WaitForSeconds(0.5f);
            t.Report("sparesGoneAfterLeaving", props.ById(DinghyBuilder.SpareFirstId) == null && props.ById(DinghyBuilder.SpareFirstId + 2) == null);
        }

        // places (selftest, run flow): with RunFlow.Places on, the first voyage ends at the dock and the second back at the
        // tavern. At the dock the player stands on the pier at its spot, the tavern's look is off and the dock's is on, and
        // signing on at the dock's board sails as it does from the tavern.
        IEnumerator PlacesCheck(AutoTest t)
        {
            RunFlow.FastVoyage = true;
            RunFlow.Places = true;
            menu.Host();
            yield return AutoTest.Until(() => session.InSession, 5f);
            t.Report("hosting", session.InSession);
            if (!session.InSession) yield break;
            yield return new WaitForSeconds(0.5f);
            Vector3 tavernAt = TavernBuilder.Origin;
            t.Report("startsInTheTavern", run.Place == TavernBuilder.TavernPlace && TavernBuilder.Place == TavernBuilder.TavernPlace);
            yield return SignAtTheBoardHere();
            yield return AutoTest.Until(() => Phase == VoyagePhase.Sailing, 15f);
            yield return AutoTest.Until(() => payout.Visible, 60f);
            run.HostSailAgain();
            yield return AutoTest.Until(() => Phase == VoyagePhase.Dock && Tavern.Instance != null && Tavern.Instance.Ashore, 8f);
            yield return new WaitForSeconds(0.6f);
            Transform root = Tavern.Instance.Root;
            Transform dock = root.Find("DockLook"), dressing = root.Find(TavernBuilder.DressingGroup);
            t.Report("landsAtTheDock", run.Place == TavernBuilder.DockPlace && TavernBuilder.Place == TavernBuilder.DockPlace);
            t.Report("stopMovedM", Vector3.Distance(TavernBuilder.Origin, tavernAt), 10f, 1000f);
            t.Report("playerOnThePier", TavernBuilder.Inside.Contains(player.transform.position + Vector3.up * 0.5f));
            t.Report("dockLookOn", dock != null && dock.gameObject.activeInHierarchy);
            t.Report("tavernLookOff", dressing == null || !dressing.gameObject.activeInHierarchy);
            // Two pictures: across the pier toward the boat, and toward the bar and the board.
            player.TeleportToDeck(TavernBuilder.Origin + new Vector3(-2.5f, 0f, 2.5f));
            player.LookAt(TavernBuilder.Origin + new Vector3(6f, 0.6f, -1f));
            yield return new WaitForSeconds(0.4f);
            yield return t.Shot("dock-toward-boat");
            player.TeleportToDeck(TavernBuilder.Origin + new Vector3(2.5f, 0f, 2.0f));
            player.LookAt(TavernBuilder.Origin + new Vector3(-4f, 1.2f, -3f));
            yield return new WaitForSeconds(0.4f);
            yield return t.Shot("dock-toward-bar");
            // The dock's board sails; the next stop is the tavern again.
            yield return SignAtTheBoardHere();
            yield return AutoTest.Until(() => Phase == VoyagePhase.Sailing, 15f);
            t.Report("sailsFromTheDock", Phase == VoyagePhase.Sailing);
            yield return AutoTest.Until(() => payout.Visible, 60f);
            run.HostSailAgain();
            yield return AutoTest.Until(() => Phase == VoyagePhase.Dock && Tavern.Instance != null && Tavern.Instance.Ashore, 8f);
            yield return new WaitForSeconds(0.5f);
            t.Report("backAtTheTavern", run.Place == TavernBuilder.TavernPlace && Vector3.Distance(TavernBuilder.Origin, tavernAt) < 0.01f
                && dressing != null && dressing.gameObject.activeInHierarchy && !dock.gameObject.activeInHierarchy);
            RunFlow.Places = false;
        }


        // Stands the player at the current place's board, looking at it, and signs on.
        IEnumerator SignAtTheBoardHere()
        {
            player.TeleportToDeck(TavernBuilder.BoardCentre + new Vector3(-0.5f, -1.4f, 0.8f));
            player.LookAt(TavernBuilder.BoardCentre);
            yield return new WaitForSeconds(0.4f);
            run.RequestSign(true);
        }

        // sloop (selftest, run flow): the crew takes the sloop at the dock; the hull, the loose things and the hole sites are
        // the sloop's; a voyage on it sails and pays; taking the dinghy again puts everything back.
        IEnumerator SloopCheck(AutoTest t)
        {
            RunFlow.FastVoyage = true;
            menu.Host();
            yield return AutoTest.Until(() => session.InSession, 5f);
            t.Report("hosting", session.InSession);
            if (!session.InSession) yield break;
            yield return new WaitForSeconds(0.5f);
            t.Report("startsWithTheDinghy", Boat.Current == BoatSpec.DinghySpec && run.Ship == 0);
            Vector3 crateWas = props.ById(0).Body.position;
            run.HostSetShip(1);
            yield return new WaitForSeconds(0.8f);
            t.Report("sloopTaken", run.Ship == 1 && Boat.Current == Boats.Sloop);
            GameObject wall = GameObject.Find("WallStarboard");
            t.Report("hullWallAtM", wall != null ? wall.transform.position.x : float.NaN, Boats.Sloop.HalfBeam - 0.11f, Boats.Sloop.HalfBeam);
            t.Report("sixSitesOnTheSloop", Sim.Hull.Sites.Count == 6 && Dinghy.HoleSites.Length == 6);
            t.Report("holdsMoreWater", Mathf.Approximately(HullModel.CapacityLitres, 700f));
            bool extras = DinghyBuilder.ExtraCount == 7;
            for (int k = 0; k < DinghyBuilder.ExtraCount; k++)
            {
                NetProp x = props.ById(DinghyBuilder.ExtraFirstId + k);
                extras &= x != null && Dinghy.InFootprint(x.Body.position);
            }
            t.Report("extraToolsAboard", extras);
            t.Report("oneHullOnly", GameObject.FindObjectsByType<HoleView>(FindObjectsSortMode.None).Length == Boats.Sloop.HoleSites.Length);
            NetProp crate = props.ById(0);
            t.Report("crateMovedForwardM", crate != null ? crate.Body.position.z - crateWas.z : float.NaN, 0.8f, 3f);
            bool allAboard = true;
            foreach (var p in props.All) if (p.Respawns && !Dinghy.InFootprint(p.Body.position)) allAboard = false;
            t.Report("looseThingsAboard", allAboard);
            yield return SignAtTheBoardHere();
            yield return AutoTest.Until(() => Phase == VoyagePhase.Sailing, 15f);
            yield return new WaitForSeconds(1f);
            t.Report("playerAboardTheSloop", Dinghy.InFootprint(player.transform.position) && player.transform.position.y < 0.6f);
            player.TeleportToDeck(new Vector3(0f, 0f, -3.9f));
            player.LookAt(new Vector3(0f, 0.2f, 2.5f));
            yield return new WaitForSeconds(0.5f);
            yield return t.Shot("sloop-from-the-stern");
            player.TeleportToDeck(new Vector3(1.6f, 0f, 3.6f));
            player.LookAt(new Vector3(-1.2f, 0.1f, -2.5f));
            yield return new WaitForSeconds(0.5f);
            yield return t.Shot("sloop-from-the-bow");
            // Two hits open a hole (the first only cracks the spot).
            Sim.HostHit(0);
            Sim.HostHit(0);
            Sim.HostHit(5);
            Sim.HostHit(5);
            yield return new WaitForSeconds(1f);
            t.Report("holesOpenOnTheSloop", Sim.Hull.Sites[0].IsHole && Sim.Hull.Sites[5].IsHole);
            yield return AutoTest.Until(() => payout.Visible, 60f);
            t.Report("voyagePays", payout.Visible);
            t.Report("sloopFee", run.Payout.HasValue ? run.Payout.Value.Fee : -1, 800f, 800f);
            run.HostSailAgain();
            yield return AutoTest.Until(() => Phase == VoyagePhase.Dock && Tavern.Instance != null && Tavern.Instance.Ashore, 8f);
            yield return new WaitForSeconds(0.5f);
            run.HostSetShip(0);
            yield return new WaitForSeconds(0.8f);
            wall = GameObject.Find("WallStarboard");
            crate = props.ById(0);
            t.Report("backToTheDinghy", Boat.Current == BoatSpec.DinghySpec && wall != null && wall.transform.position.x < 1.5f
                && crate != null && Vector3.Distance(crate.Body.position, crateWas) < 0.05f);
            t.Report("dinghyIsItselfAgain", Sim.Hull.Sites.Count == 4 && Mathf.Approximately(HullModel.CapacityLitres, 400f)
                && props.ById(DinghyBuilder.ExtraFirstId) == null && DinghyBuilder.ExtraCount == 0);
        }
    }
}
