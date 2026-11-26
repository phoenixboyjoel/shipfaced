using System;
using System.Collections;
using System.Collections.Generic;
using Shipfaced.Net;
using UnityEngine;

namespace Shipfaced.Game
{
    // Task 12 scenarios. No scenario here may create a Steam lobby, open the Steam overlay, send or accept an invite or set
    // rich presence: SteamLobby.AllowLobbies stays off under -autotest (RunFlow only sets it for a person playing), the
    // scenarios never call CreateFriendsLobby or OpenInviteOverlay, and SteamLobby refuses both under -autotest anyway.
    //   steam-init (single window, dinghy, run flow). Run twice:
    //     both runs: the menu's own start-Steam call (SteamLobby.MenuInit with automated = true, as this launch made it)
    //       left Steam alone, though the menu asked every frame it was up.
    //     with Steam running: Steam is not initialised at launch; MenuInit as a normal launch calls it (automated = false)
    //       starts Steam (a 17-digit id), and a further EnsureSteam is a no-op; Host on Steam starts the relay host (lobby creation off, so the dock shows the Steam id, the
    //       copy button and "invites unavailable", and the player is ashore in the tavern by itself), Leave goes back to the
    //       menu cleanly; then a LAN session still hosts.
    //     with -nosteam: MenuInit as a normal launch stays quiet (no init, no error); the Steam buttons are disabled with "Steam is not running", HostSteam returns false without an
    //       error, and a LAN session still hosts.
    //   steam-untouched (pair, netlab): an ordinary LAN host and join, the joiner carries a crate; Steam is never
    //     initialised in either window.
    sealed class SteamScenarios
    {
        readonly NetSession session;
        readonly PlayerController player;
        readonly PropSync props;
        readonly List<NetProp> crates;
        readonly RunFlow run;          // dinghy only
        readonly MenuScreen menu;      // dinghy only
        readonly VoyageHud hud;        // dinghy only

        public SteamScenarios(NetSession session, PlayerController player, PropSync props, List<NetProp> crates, RunFlow run, MenuScreen menu, VoyageHud hud)
        {
            this.session = session;
            this.player = player;
            this.props = props;
            this.crates = crates;
            this.run = run;
            this.menu = menu;
            this.hud = hud;
        }

        public static void Register(Func<SteamScenarios> get)
        {
            AutoTest.Register("steam-init", DinghyScenarios.Scene, t => get().SteamInit(t), runFlow: true);
            AutoTest.Register("steam-untouched", NetScenarios.Scene, t => get().SteamUntouched(t));
        }

        static bool NoSteamArg => Array.IndexOf(Environment.GetCommandLineArgs(), "-nosteam") >= 0;
        static SteamLobby Lobby => SteamLobby.Instance;

        // A Steam id as Steam prints it: 17 digits (individual accounts start 7656119).
        internal static bool LooksLikeSteamId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length != 17) return false;
            foreach (char c in id) if (c < '0' || c > '9') return false;
            return id.StartsWith("7656119", StringComparison.Ordinal);
        }

        // ---- steam-init ------------------------------------------------------------------------------

        IEnumerator SteamInit(AutoTest t)
        {
            yield return new WaitForSeconds(1f);
            t.Report("menuVisible", menu.Visible);
            t.Report("steamNotInitialisedAtLaunch", !SteamLobby.InitialisedThisProcess);
            // The menu keeps asking while it is up (so a Steam client started after the game is picked up), and under
            // -autotest every answer is no (steamNotInitialisedAtLaunch above).
            t.Report("menuAsksWhileVisible", SteamLobby.MenuInitCalls, 10f, float.PositiveInfinity);
            // The decision says no for an automated launch, and the call changes nothing (judged on its own, so a Steam
            // started some other way at launch fails steamNotInitialisedAtLaunch, not this key).
            bool decided = SteamLobby.ShouldStartAtMenu(true, false, true);
            int callsBefore = SteamLobby.InitCalls;
            bool initBefore = SteamLobby.InitialisedThisProcess;
            SteamLobby.MenuInit(true);
            bool skipped = !decided && SteamLobby.InitCalls == callsBefore && SteamLobby.InitialisedThisProcess == initBefore;
            t.Report("menuInitSkippedWhenAutomated", skipped);

            // Throughout: the guard flag stays off and no lobby ever exists.
            bool neverLobby = true, watching = true;
            t.StartCoroutine(Watch(() => watching, () => neverLobby &= !SteamLobby.AllowLobbies && SteamLobby.CreateCalls == 0 && Lobby != null && !Lobby.HasLobby && !Lobby.Creating));

            if (NoSteamArg) yield return SteamInitNoSteam(t);
            else yield return SteamInitWithSteam(t);

            yield return LanStillWorks(t);
            watching = false;
            t.Report("lobbyNeverCreatedInAutomation", neverLobby && !SteamLobby.AllowLobbies && SteamLobby.CreateCalls == 0 && !Lobby.HasLobby);
        }

        IEnumerator SteamInitWithSteam(AutoTest t)
        {
            t.Report("steamButtonsEnabled", menu.SteamButtonsEnabled && menu.SteamButtonsDrawnEnabled);
            yield return t.Shot("menu-steam");

            // The normal-launch path: the same call the menu makes on a launch without -autotest.
            bool menuStarted = SteamLobby.MenuInit(false) && SteamLobby.InitCalls == 1 && Lobby.SteamReady;
            t.Report("menuInitStartsSteam", menuStarted);
            bool ready = SteamLobby.EnsureSteam() && Lobby.SteamReady;
            t.Report("steamReady", ready);
            t.Report("steamReadyOrCleanMessage", ready);
            string id = Lobby.LocalSteamId;
            t.Report("localSteamIdLooksValid", LooksLikeSteamId(id));
            if (!ready)
            {
                // The rest needs Steam: report it as failed rather than leave the keys out of the report.
                t.Report("secondInitIsNoOp", false);
                t.Report("dockShowsSteamFallback", false);
                t.Report("steamHostStartsAndStops", false);
                t.Report("ashoreWhileHostingOnSteam", false);
                yield break;
            }

            int calls = SteamLobby.InitCalls;
            bool second = false, threw = false;
            try { second = SteamLobby.EnsureSteam(); }
            catch (Exception e) { threw = true; Debug.Log("steam-init: second init threw " + e.Message); }
            t.Report("secondInitIsNoOp", second && !threw && SteamLobby.InitCalls == calls && calls == 1 && Lobby.SteamReady && Lobby.LocalSteamId == id);

            // Host on Steam through the menu (the relay transport); lobby creation is off under automation.
            menu.HostSteam();
            yield return AutoTest.Until(() => session.InSession && session.IsHost, 5f);
            bool started = session.InSession && session.IsHost && session.OnSteam && menu.FailureText == "";
            yield return new WaitForSeconds(2f);   // still up: the relay socket did not stop on its own
            bool stillUp = session.InSession && session.IsHost && session.OnSteam && run.Current == RunFlow.View.Dock;
            // Hosting on Steam puts the player ashore in the tavern by itself, at its spot, still at the dock.
            var tavern = Tavern.Instance;
            t.Report("ashoreWhileHostingOnSteam", stillUp && tavern != null && tavern.Ashore && !player.Swimming
                && Vector3.Distance(player.transform.position, TavernBuilder.Spot(tavern.SpotIndexOf(session.LocalId))) <= 0.3f);
            yield return t.Shot("dock-steam");
            t.Report("dockShowsSteamFallback", hud.SteamIdShown == id && hud.CopyButtonShown && hud.InvitesUnavailableShown && !hud.InviteButtonShown);
            run.Leave();
            yield return AutoTest.Until(() => !session.InSession && !session.IsClient && !session.IsHost, 5f);
            yield return null;
            bool back = menu.Visible && !session.InSession && run.EndReasonText == "" && !session.OnSteam && !Lobby.HasLobby;
            if (!(started && stillUp && back)) Debug.Log("steam-init: host on Steam started " + started + " stillUp " + stillUp + " back " + back);
            t.Report("steamHostStartsAndStops", started && stillUp && back);
        }

        IEnumerator SteamInitNoSteam(AutoTest t)
        {
            yield return null;
            t.Report("steamButtonsDisabled", !menu.SteamButtonsEnabled && !menu.SteamButtonsDrawnEnabled);
            bool message = menu.SteamNoticeShown == Copy.SteamNotRunning;
            t.Report("steamNotRunningMessageShown", message);
            yield return t.Shot("menu-nosteam");

            // Quiet: nothing at all is logged by the call (not even a warning), no init, buttons still disabled.
            int logged = 0;
            Application.LogCallback count = (msg, stack, type) => logged++;
            Application.logMessageReceived += count;
            bool menuStarted;
            try { menuStarted = SteamLobby.MenuInit(false); }
            finally { Application.logMessageReceived -= count; }
            if (logged > 0) Debug.Log("steam-init: MenuInit logged " + logged + " line(s) under -nosteam");
            t.Report("menuInitQuietWithoutSteam", !menuStarted && SteamLobby.InitCalls == 0 && !Lobby.SteamReady
                && logged == 0 && !menu.SteamButtonsEnabled);

            bool hosted = session.HostSteam();
            bool clean = !hosted && session.LastStartFailure == NetSession.StartFailure.SteamUnavailable && !session.InSession
                && !session.IsHost && !Lobby.SteamReady && SteamLobby.InitCalls == 0;
            t.Report("hostSteamReturnsFalseCleanly", clean && AutoTest.LoggedErrors == 0);
            t.Report("steamReadyOrCleanMessage", message && AutoTest.LoggedErrors == 0);
        }

        IEnumerator LanStillWorks(AutoTest t)
        {
            menu.Host();
            yield return AutoTest.Until(() => session.InSession && session.IsHost, 5f);
            bool hosting = session.InSession && session.IsHost && !session.OnSteam;
            yield return new WaitForSeconds(0.5f);
            hosting &= run.Current == RunFlow.View.Dock;
            run.Leave();
            yield return AutoTest.Until(() => !session.InSession && !session.IsHost, 5f);
            t.Report("lanStillWorks", hosting && menu.Visible);
        }

        static IEnumerator Watch(Func<bool> keepGoing, Action each)
        {
            while (keepGoing()) { each(); yield return null; }
        }

        // ---- steam-untouched -------------------------------------------------------------------------

        IEnumerator SteamUntouched(AutoTest t)
        {
            yield return AutoTest.Until(() => session.InSession && session.PlayerIds.Count >= 2, 25f);
            bool connected = session.InSession && session.PlayerIds.Count >= 2;
            t.Report("connected", connected);
            if (t.IsHost)
            {
                yield return AutoTest.Until(() => session.PlayerIds.Count <= 1, 30f);   // the joiner carries, then leaves
                t.Report("joinerLeft", connected && session.InSession && session.PlayerIds.Count == 1);
            }
            else if (!connected) t.Report("carried", false);
            else
            {
                yield return new WaitForSeconds(1f);
                NetProp c = crates[0];
                Vector3 at = c.Body.position;
                player.TeleportToDeck(new Vector3(at.x, 0f, at.z - 1.7f));
                player.LookAt(at);
                yield return null;
                props.RequestGrab(c);
                yield return AutoTest.Until(() => c.Holder == session.LocalId, 3f);
                bool held = c.Holder == session.LocalId;
                Vector3 from = player.transform.position;
                for (float s = 0f; s < 1.5f; s += Time.deltaTime)
                {
                    player.TeleportToDeck(from + new Vector3(1.5f * s, 0f, 0f));
                    yield return null;
                }
                held &= c.Holder == session.LocalId;
                props.RequestRelease(c, Vector3.zero);
                yield return AutoTest.Until(() => c.Holder == -1, 3f);
                t.Report("carried", held && c.Holder == -1);
            }
            t.Report("steamNeverInitialised", !SteamLobby.InitialisedThisProcess && SteamLobby.InitCalls == 0 && SteamLobby.Instance != null && !SteamLobby.Instance.SteamReady);
            if (!t.IsHost) { session.Leave(); yield return null; }
        }
    }
}
