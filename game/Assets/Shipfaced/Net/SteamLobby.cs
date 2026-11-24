using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Steamworks;
using Steamworks.Data;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Shipfaced.Net
{
    // The only place that talks to Steam itself: initialising and shutting down the Steam client, and the friends-only
    // lobby (SteamMatchmaking, SteamFriends). NetSession asks EnsureSteam before it creates the Steam relay transport.
    //   init      once: on a normal launch (no -autotest, no -nosteam) while the menu is up, as soon as the Steam client is
    //             running (at once if it was running at launch, ClientSettleSeconds after it appears if started later;
    //             MenuInit, decided by ShouldStartAtMenu), so an invite accepted from the overlay reaches the game;
    //             otherwise the first time a Steam feature is used (HostSteam, JoinSteam, a scenario that asks). Automated runs
    //             start Steam only when the scenario asks. A second call is a no-op. A failed attempt is final for this
    //             process (the Steam buttons stay disabled). -nosteam on the command line forces "no Steam" without trying.
    //   shutdown  on application quit, after the session's transport is torn down (Steam must outlive it).
    //   lobby     hosting on Steam: CreateFriendsLobby(MaxPlayers) stores this host's Steam id under HostIdKey and keeps
    //             the lobby joinable exactly while NetSession.AcceptingJoins (closed while a voyage is under way). Accepting
    //             an invite from the Steam overlay while not in a session joins the lobby, reads HostIdKey and raises
    //             JoinRequested with it; in a session, or when that fails, InviteFailed says why. Any session ending leaves
    //             the lobby (members are dropped by the transport when the host goes, and each leaves on its own).
    // Lobbies and invites are only ever touched when AllowLobbies is set AND the command line has no -autotest: the game sets
    // the flag for a person playing; automation never does, so no scenario can create a lobby or open the overlay.
    public sealed class SteamLobby : MonoBehaviour
    {
        public const uint AppId = 480;                    // Spacewar, the development app id, until the game has its own
        public const string HostIdKey = "hostSteamId";
        const float ProcessCheckSeconds = 3f;
        const float HostIdWaitSeconds = 2f;                // lobby data may not be there the instant Join succeeds

        public enum InviteProblem : byte { AlreadyInSession, NoHostId, CouldNotJoinLobby }

        public static SteamLobby Instance { get; private set; }

        // Set by the game for a person playing (RunFlow, without -autotest). Automation never sets it.
        public static bool AllowLobbies;

        // How many times SteamClient.Init was actually called in this process (0 on a LAN-only launch, at most 1).
        public static int InitCalls { get; private set; }
        // Whether Steam was initialised at any point in this process, by this class or anything else.
        public static bool InitialisedThisProcess => InitCalls > 0 || SteamClient.IsValid;
        // How many times CreateFriendsLobby was called (scenarios check it stays 0).
        public static int CreateCalls { get; private set; }
        // How many times MenuInit was called (by the menu, or by a scenario).
        public static int MenuInitCalls { get; private set; }

        static bool initFailed;
        static bool? noSteamArg;
        static bool processSeen;
        static float processCheckedAt = -1000f;
        static float clientAppearedAt = float.NegativeInfinity;
        // A Steam client seen appearing gets this long to finish starting before the menu initialises Steam (an Init against
        // a half-started client would fail, and a failed init is final).
        const float ClientSettleSeconds = 6f;

        public bool SteamReady => SteamClient.IsValid;
        public string LocalSteamId => SteamClient.IsValid ? SteamClient.SteamId.Value.ToString() : "";
        public bool HasLobby => lobby.HasValue;
        public bool Creating { get; private set; }
        // A join from an accepted invite is on its way (the lobby is being entered).
        public bool JoiningFromInvite { get; private set; }
        public int MemberCount => lobby.HasValue ? lobby.Value.MemberCount : 0;

        public event Action<string> JoinRequested;        // the host's Steam id, read from HostIdKey
        public event Action<InviteProblem> InviteFailed;

        Lobby? lobby;
        bool lobbyIsMine;
        bool joinableSet;
        int generation;                                    // bumped on Leave, so a late CreateLobbyAsync result is let go
        bool wired;

        static bool NoSteamArg => noSteamArg ??= Array.IndexOf(Environment.GetCommandLineArgs(), "-nosteam") >= 0;
        public static bool Automated => Array.IndexOf(Environment.GetCommandLineArgs(), "-autotest") >= 0;
        static bool LobbiesPermitted => AllowLobbies && !Automated;

        // Whether the Steam buttons can work: no -nosteam, no failed init, and Steam initialised or its client process seen
        // running. The process check (every few seconds) does not touch the Steam API.
        public static bool SteamAvailable
        {
            get
            {
                if (NoSteamArg || initFailed) return false;
                if (SteamClient.IsValid) return true;
                if (Time.realtimeSinceStartup - processCheckedAt >= ProcessCheckSeconds)
                {
                    bool firstCheck = processCheckedAt < 0f;
                    processCheckedAt = Time.realtimeSinceStartup;
                    bool seen = SteamProcessRunning();
                    // Started after the game: note when, so the menu gives it time to finish starting before Init.
                    if (seen && !processSeen && !firstCheck) clientAppearedAt = Time.realtimeSinceStartup;
                    processSeen = seen;
                }
                return processSeen;
            }
        }

        // The Steam client was already running at the first check, or appeared long enough ago to have finished starting.
        static bool ClientSettled => Time.realtimeSinceStartup - clientAppearedAt >= ClientSettleSeconds;

        static bool SteamProcessRunning()
        {
            try
            {
                var found = Process.GetProcessesByName("steam");
                foreach (var p in found) p.Dispose();
                return found.Length > 0;
            }
            catch (Exception e)
            {
                Debug.LogWarning("SteamLobby: could not look for the Steam client (" + e.Message + ")");
                return true;   // unknown: let the button try, EnsureSteam decides
            }
        }

        // Whether the menu appearing should start Steam: a normal launch (not automated, no -nosteam) with the Steam client
        // running. The one place this decision is made.
        public static bool ShouldStartAtMenu(bool automated, bool noSteam, bool steamClientRunning) => !automated && !noSteam && steamClientRunning;

        // Called every frame while the menu is up (MenuScreen, with automated = Automated). Starts Steam when
        // ShouldStartAtMenu says so, the client counting as running once it has settled (at once if it was running when the
        // game started); quiet otherwise (nothing logged, the Steam buttons follow SteamAvailable). Cheap when there is
        // nothing to do: Steam already up, or an init that failed (final), answers at once. True when Steam is ready
        // afterwards. Scenarios call it with automated = false to exercise the normal-launch path.
        public static bool MenuInit(bool automated)
        {
            MenuInitCalls++;
            if (SteamClient.IsValid) return true;
            if (!ShouldStartAtMenu(automated, NoSteamArg, !NoSteamArg && SteamAvailable && ClientSettled)) return false;
            return EnsureSteam();
        }

        // Initialises the Steam client once. True when Steam is ready. Never throws, never logs an error.
        public static bool EnsureSteam()
        {
            if (SteamClient.IsValid) return true;
            if (NoSteamArg)
            {
                if (!initFailed) Debug.LogWarning("SteamLobby: -nosteam on the command line, Steam is off");
                initFailed = true;
                return false;
            }
            if (initFailed) return false;
            try
            {
                InitCalls++;
                SteamClient.Init(AppId, true);
                if (SteamClient.IsValid)
                {
                    Debug.Log("SteamLobby: Steam ready (app " + AppId + ")");
                    return true;
                }
                Debug.LogWarning("SteamLobby: Steam did not initialise");
            }
            catch (Exception e)
            {
                Debug.LogWarning("SteamLobby: Steam is not available (" + e.Message + ")");
            }
            initFailed = true;
            return false;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("SteamLobby: a second lobby object was created and removed");
                Destroy(this);
                return;
            }
            Instance = this;
        }

        void Start()
        {
            if (NetSession.Instance != null) NetSession.Instance.SessionEnded += OnSessionEnded;
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            Unwire();
            if (NetSession.Instance != null) NetSession.Instance.SessionEnded -= OnSessionEnded;
            Instance = null;
        }

        // Steam must outlive the transport: stop the session's networking first, then leave the lobby, then shut down.
        void OnApplicationQuit()
        {
            if (!SteamClient.IsValid) return;
            if (NetSession.Instance != null) NetSession.Instance.StopForQuit();
            Leave();
            Unwire();
            try { SteamClient.Shutdown(); }
            catch (Exception e) { Debug.LogWarning("SteamLobby: Steam shutdown threw (" + e.Message + ")"); }
            Debug.Log("SteamLobby: Steam shut down on quit (valid now " + SteamClient.IsValid + ")");
        }

        void Update()
        {
            if (!SteamClient.IsValid) return;
            if (LobbiesPermitted && !wired) Wire();
            if (!lobby.HasValue || !lobbyIsMine) return;
            var s = NetSession.Instance;
            bool joinable = s != null && s.IsHost && s.AcceptingJoins;
            if (joinableSet == joinable) return;
            joinableSet = joinable;
            lobby.Value.SetJoinable(joinable);
        }

        void Wire()
        {
            wired = true;
            SteamFriends.OnGameLobbyJoinRequested += OnJoinRequested;
        }

        void Unwire()
        {
            if (!wired) return;
            wired = false;
            SteamFriends.OnGameLobbyJoinRequested -= OnJoinRequested;
        }

        // ---- host ------------------------------------------------------------------------------------

        // A friends-only lobby with this host's Steam id on it. False (and a warning) when lobbies are not permitted, Steam is
        // not ready, or Steam would not create one; the session runs either way.
        public async Task<bool> CreateFriendsLobby(int maxMembers)
        {
            CreateCalls++;
            if (!LobbiesPermitted) { Debug.LogWarning("SteamLobby: lobbies are off (automation, or not allowed)"); return false; }
            if (!SteamClient.IsValid || lobby.HasValue || Creating) return false;
            int gen = generation;
            Creating = true;
            try
            {
                Lobby? created = await SteamMatchmaking.CreateLobbyAsync(maxMembers);
                if (!created.HasValue) { Debug.LogWarning("SteamLobby: Steam did not create a lobby"); return false; }
                var l = created.Value;
                var s = NetSession.Instance;
                if (gen != generation || s == null || !s.IsHost || !s.OnSteam)
                {
                    l.Leave();   // the session ended while the lobby was being made
                    return false;
                }
                l.SetFriendsOnly();
                l.SetData(HostIdKey, SteamClient.SteamId.Value.ToString());
                joinableSet = s.AcceptingJoins;
                l.SetJoinable(joinableSet);
                lobby = l;
                lobbyIsMine = true;
                Debug.Log("SteamLobby: friends-only lobby " + l.Id.Value + " for " + maxMembers);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("SteamLobby: lobby creation failed (" + e.Message + ")");
                return false;
            }
            finally { Creating = false; }
        }

        // The Steam overlay's invite dialog for this lobby. False when there is no lobby or lobbies are not permitted.
        public bool OpenInviteOverlay()
        {
            if (!LobbiesPermitted || !SteamClient.IsValid || !lobby.HasValue) return false;
            SteamFriends.OpenGameInviteOverlay(lobby.Value.Id);
            return true;
        }

        public void Leave()
        {
            generation++;
            if (!lobby.HasValue) return;
            var l = lobby.Value;
            lobby = null;
            lobbyIsMine = false;
            try { l.Leave(); }
            catch (Exception e) { Debug.LogWarning("SteamLobby: leaving the lobby threw (" + e.Message + ")"); }
            Debug.Log("SteamLobby: left lobby " + l.Id.Value);
        }

        void OnSessionEnded(string reason) => Leave();

        // ---- joining from an invite -------------------------------------------------------------------

        async void OnJoinRequested(Lobby requested, SteamId from)
        {
            try
            {
                var s = NetSession.Instance;
                if (s == null || s.IsHost || s.IsClient || JoiningFromInvite || lobby.HasValue)
                {
                    Debug.Log("SteamLobby: invite accepted while in a session, ignored");
                    InviteFailed?.Invoke(InviteProblem.AlreadyInSession);
                    return;
                }
                JoiningFromInvite = true;
                int gen = generation;
                RoomEnter entered = await requested.Join();
                if (entered != RoomEnter.Success || gen != generation)
                {
                    Debug.LogWarning("SteamLobby: could not enter lobby " + requested.Id.Value + " (" + entered + ")");
                    if (entered == RoomEnter.Success) requested.Leave();
                    InviteFailed?.Invoke(InviteProblem.CouldNotJoinLobby);
                    return;
                }
                lobby = requested;
                lobbyIsMine = false;
                // The XML doc does not say whether lobby data is present the moment Join succeeds: keep reading for a while.
                string hostId = requested.GetData(HostIdKey);
                for (float until = Time.realtimeSinceStartup + HostIdWaitSeconds;
                     !ValidHostId(hostId) && Time.realtimeSinceStartup < until && gen == generation;)
                {
                    await Task.Delay(100);
                    hostId = requested.GetData(HostIdKey);
                }
                if (gen != generation) return;   // left (or the lobby was dropped) while waiting
                if (!ValidHostId(hostId))
                {
                    Debug.LogWarning("SteamLobby: lobby " + requested.Id.Value + " has no " + HostIdKey);
                    Leave();
                    InviteFailed?.Invoke(InviteProblem.NoHostId);
                    return;
                }
                JoinRequested?.Invoke(hostId);
            }
            catch (Exception e)
            {
                Debug.LogWarning("SteamLobby: joining from an invite failed (" + e.Message + ")");
                Leave();
                InviteFailed?.Invoke(InviteProblem.CouldNotJoinLobby);
            }
            finally { JoiningFromInvite = false; }
        }

        static bool ValidHostId(string id) => !string.IsNullOrWhiteSpace(id) && ulong.TryParse(id, out _);
    }
}
