using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Shipfaced.Sim;
using Steamworks;
using Steamworks.Data;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Shipfaced.Net
{
    // The only place that talks to Steam itself: initialising and shutting down the Steam client, and the crew's lobby
    // (SteamMatchmaking, SteamFriends). NetSession asks EnsureSteam before it creates the Steam relay transport.
    //   init      once: on a normal launch (no -autotest, no -nosteam) while the menu is up, as soon as the Steam client is
    //             running (at once if it was running at launch, ClientSettleSeconds after it appears if started later;
    //             MenuInit, decided by ShouldStartAtMenu), so an invite accepted from the overlay reaches the game;
    //             otherwise the first time a Steam feature is used (HostSteam, JoinSteam, a scenario that asks). Automated runs
    //             start Steam only when the scenario asks. A second call is a no-op. A failed attempt is final for this
    //             process (the Steam buttons stay disabled). -nosteam on the command line forces "no Steam" without trying.
    //   shutdown  on application quit, after the session's transport is torn down (Steam must outlive it).
    //   lobby     hosting on Steam makes a public lobby (Steam's search never returns a friends-only one) carrying the crew's
    //             five-character code (Sim JoinCode) and what a friend needs to know before connecting: the host's Steam id,
    //             the build, how many are aboard, and the state: port (come in), sea (wait for the next port), full, gone.
    //             It stays findable the whole time, at sea and when full, so a friend hears which it is; Steam hides a lobby
    //             that is full or set unjoinable, hence LobbySlots far above the crew cap and no SetJoinable. If Steam drops
    //             the lobby, or would not make one, it is made again under the same code.
    //   joining   by code (JoinByCode searches worldwide, a few times over, as a new lobby takes a moment to show) or by an
    //             invite accepted in the overlay. Both enter the lobby, check it, and raise JoinRequested with the host's
    //             Steam id. A crew at sea is waited for in the lobby (Waiting) and joined at its next port; so is one that cast off
    //             just before we got there. A waiting player is in the lobby only, not in the session.
    //             InviteFailed says why it did not work. Any session ending leaves the lobby.
    // Lobbies and invites are only ever touched when AllowLobbies is set AND the command line has no -autotest: the game sets
    // the flag for a person playing; automation never does, so no scenario can create a lobby or open the overlay.
    public sealed class SteamLobby : MonoBehaviour
    {
        public const uint AppId = 480;                    // Spacewar, the development app id, until the game has its own
        public const string HostIdKey = "hostSteamId";
        const string GameKey = "game", GameValue = "shipfaced", CodeKey = "code", BuildKey = "build", StateKey = "state",
            AboardKey = "aboard", MadeKey = "made", WaitingKey = "waiting";
        const string AtPort = "port", AtSea = "sea", Full = "full", Gone = "gone";
        const int LobbySlots = 100;                        // not the crew cap (NetSession keeps that): see the note on lobbies
        const float ProcessCheckSeconds = 3f;
        const float HostIdWaitSeconds = 2f;                // lobby data may not be there the instant Join succeeds
        const float SteamAnswerSeconds = 10f;              // the longest wait for one answer from Steam
        const int SearchTries = 5;
        const float SearchAgainSeconds = 1.5f;
        const float LobbyCheckSeconds = 1f, WaitCheckSeconds = 0.25f, RemakeSeconds = 5f, RetryJoinSeconds = 3f, SilentSeconds = 15f;

        public enum InviteProblem : byte { AlreadyInSession, NoHostId, CouldNotJoinLobby, BadCode, CodeNotFound, SteamOffline, OtherBuild, CrewFull, HostGone }

        public static SteamLobby Instance { get; private set; }

        // Set by the game for a person playing (RunFlow, without -autotest). Automation never sets it.
        public static bool AllowLobbies;

        // How many times SteamClient.Init was actually called in this process (0 on a LAN-only launch, at most 1).
        public static int InitCalls { get; private set; }
        // Whether Steam was initialised at any point in this process, by this class or anything else.
        public static bool InitialisedThisProcess => InitCalls > 0 || SteamClient.IsValid;
        // How many times CreateCrewLobby was called (scenarios check it stays 0).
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
        // A join by code or from an accepted invite is on its way (the lobby is being looked for or entered).
        public bool JoiningFromInvite { get; private set; }
        // The code being looked for; "" when it is an invite.
        public string SearchingCode { get; private set; } = "";
        // In a crew's lobby, waiting for it to reach port.
        public bool Waiting { get; private set; }
        // The crew's code (the host's own, or the lobby's we are in); "" when there is none yet.
        public string Code { get; private set; } = "";
        // Host: friends waiting in the lobby for the next port.
        public int WaitingFriends { get; private set; }
        // The other build's name when InviteFailed says OtherBuild.
        public string TheirBuild { get; private set; } = "";
        // This build: the version and the first letters of Unity's id for the build. Friends need the very same one.
        public static string Build => Application.version + "-" + (Application.buildGUID.Length >= 4 ? Application.buildGUID.Substring(0, 4) : "editor");

        public event Action<string> JoinRequested;        // the host's Steam id, read from HostIdKey
        public event Action<InviteProblem> InviteFailed;

        Lobby? lobby;
        bool lobbyIsMine;
        string stateSet = "", aboardSet = "";
        int generation;                                    // bumped on Leave, so a late CreateLobbyAsync result is let go
        int attempt;                                       // bumped when a join starts or is given up, so a late answer is let go
        string hostId = "";                                // the host of the lobby we are in (a joiner)
        int ownerWrong;                                    // host: checks in a row in which the lobby was not ours
        const int OwnerWrongToRemake = 5;
        bool wentOffline;                                  // host: Steam's connection dropped since the lobby was made
        float nextRewrite;
        const float RewriteSeconds = 10f;
        float nextCheck, nextMake, retryJoinAt, heardAt;
        readonly System.Random random = new System.Random(Guid.NewGuid().GetHashCode());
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
                    Debug.Log("SteamLobby: Steam ready (app " + AppId + ", build " + Build + ")");
                    // Steam measures its relays once, over a few seconds: started now, it is done before anyone joins.
                    SteamNetworkingUtils.InitRelayNetworkAccess();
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
            var s = NetSession.Instance;
            if (s == null) return;
            if (LobbiesPermitted && s.IsHost && s.OnSteam) UpdateHost(s);
            else if (Waiting) UpdateWaiting();
        }

        // Host: the lobby's word on the crew kept true, and the lobby made (again) when there is none.
        void UpdateHost(NetSession s)
        {
            if (!lobby.HasValue)
            {
                if (!Creating && Time.unscaledTime >= nextMake) _ = CreateCrewLobby();
                return;
            }
            if (!lobbyIsMine) return;
            string aboard = s.PlayerIds.Count + "/" + s.MaxPlayers;
            string state = s.PlayerIds.Count >= s.MaxPlayers ? Full : s.AcceptingJoins ? AtPort : AtSea;
            // Kept as written only when Steam took it, and written afresh every so often, so one lost write strands nobody.
            if (Time.unscaledTime >= nextRewrite) { nextRewrite = Time.unscaledTime + RewriteSeconds; aboardSet = stateSet = ""; }
            if (aboard != aboardSet && lobby.Value.SetData(AboardKey, aboard)) aboardSet = aboard;
            if (state != stateSet && lobby.Value.SetData(StateKey, state)) stateSet = state;
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + LobbyCheckSeconds;
            // Steam forgets a lobby when its connection drops: once it is back online, make the lobby again.
            if (!SteamClient.IsLoggedOn) { wentOffline = true; return; }
            ownerWrong = lobby.Value.Owner.Id != SteamClient.SteamId ? ownerWrong + 1 : 0;
            if (wentOffline || ownerWrong >= OwnerWrongToRemake)
            {
                Debug.LogWarning("SteamLobby: Steam dropped the lobby, making it again");
                string keep = Code;
                Leave();
                Code = keep;
                wentOffline = false;
                nextMake = 0f;
                return;
            }
            int waiting = 0;
            foreach (Friend f in lobby.Value.Members) if (lobby.Value.GetMemberData(f, WaitingKey) == "1") waiting++;
            WaitingFriends = waiting;
        }

        // A friend waiting for the crew to reach port.
        void UpdateWaiting()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + WaitCheckSeconds;
            string state = lobby.HasValue ? lobby.Value.GetData(StateKey) : "";
            if (!string.IsNullOrEmpty(state)) heardAt = Time.unscaledTime;
            if (state == Gone || HostLeftLobby || Time.unscaledTime - heardAt > SilentSeconds) 
            {
                // Gone for good, or made again under the same code after Steam dropped it: look once more before saying so.
                string code = Code;
                if (code == "") { Fail(InviteProblem.HostGone); return; }
                CancelJoin();
                JoinByCode(code);
                return;
            }
            if (state == Full) { Fail(InviteProblem.CrewFull); return; }
            if (state != AtPort || Time.unscaledTime < retryJoinAt) return;
            StopWaiting();
            JoinRequested?.Invoke(hostId);
        }

        // Steam hands a lobby to another member when its owner goes, so a lobby whose owner is not the host is an empty shell.
        bool HostLeftLobby
        {
            get
            {
                if (!lobby.HasValue) return true;
                ulong owner = lobby.Value.Owner.Id.Value;
                return owner != 0 && owner.ToString() != hostId;
            }
        }

        void StartWaiting(float firstTryIn)
        {
            Waiting = true;
            heardAt = Time.unscaledTime;
            nextCheck = 0f;
            retryJoinAt = Time.unscaledTime + firstTryIn;
            if (lobby.HasValue) lobby.Value.SetMemberData(WaitingKey, "1");
        }

        void StopWaiting()
        {
            Waiting = false;
            if (lobby.HasValue) lobby.Value.SetMemberData(WaitingKey, "");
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

        // The crew's lobby, with a code nobody else is using. False (and a warning) when lobbies are not permitted, Steam is not
        // ready, or Steam would not create one; the session runs either way, and UpdateHost tries again.
        public async Task<bool> CreateCrewLobby()
        {
            CreateCalls++;
            if (!LobbiesPermitted) { Debug.LogWarning("SteamLobby: lobbies are off (automation, or not allowed)"); return false; }
            if (!SteamClient.IsValid || lobby.HasValue || Creating) return false;
            int gen = generation;
            Creating = true;
            nextMake = Time.unscaledTime + RemakeSeconds;
            try
            {
                string code = Code;
                for (int i = 0; code == "" && i < 5; i++)
                {
                    string tryCode = JoinCode.New(random);
                    if ((await Search(tryCode)).Length == 0) code = tryCode;
                    if (gen != generation) return false;
                }
                if (code == "") return false;
                Task<Lobby?> making = SteamMatchmaking.CreateLobbyAsync(LobbySlots);
                if (!await InTime(making)) { LeaveIfItComes(making); return false; }
                if (!making.Result.HasValue) { Debug.LogWarning("SteamLobby: Steam did not create a lobby"); return false; }
                var l = making.Result.Value;
                var s = NetSession.Instance;
                if (gen != generation || s == null || !s.IsHost || !s.OnSteam)
                {
                    l.Leave();   // the session ended while the lobby was being made
                    return false;
                }
                // Steam makes it invisible; everything goes on it before anyone can find it.
                bool written = l.SetData(GameKey, GameValue) && l.SetData(CodeKey, code) && l.SetData(BuildKey, Build)
                    && l.SetData(HostIdKey, SteamClient.SteamId.Value.ToString())
                    && l.SetData(MadeKey, DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString());
                stateSet = aboardSet = "";   // written by UpdateHost, this frame or the next
                if (!written || !l.SetPublic())
                {
                    Debug.LogWarning("SteamLobby: Steam would not take the lobby's data, trying again");
                    l.Leave();
                    return false;
                }
                l.SetJoinable(true);
                Code = code;
                lobby = l;
                lobbyIsMine = true;
                ownerWrong = 0;
                wentOffline = false;
                nextRewrite = 0f;
                Debug.Log("SteamLobby: lobby " + l.Id.Value + " is up");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("SteamLobby: lobby creation failed (" + e.Message + ")");
                return false;
            }
            finally { Creating = false; }
        }

        // Shipfaced lobbies with this code, anywhere in the world (Steam looks only nearby unless told).
        static async Task<Lobby[]> Search(string code)
        {
            Task<Lobby[]> asking = SteamMatchmaking.LobbyList.FilterDistanceWorldwide().WithKeyValue(GameKey, GameValue).WithKeyValue(CodeKey, code).RequestAsync();
            if (!await InTime(asking)) return Array.Empty<Lobby>();
            return asking.Result ?? Array.Empty<Lobby>();
        }

        static async Task<bool> InTime(Task task) => await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(SteamAnswerSeconds))) == task;

        // A lobby Steam made, or let us into, after we stopped waiting for it.
        static async void LeaveIfItComes(Task<RoomEnter> entering, Lobby l)
        {
            try { if (await entering == RoomEnter.Success && SteamClient.IsValid) l.Leave(); }
            catch (Exception e) { Debug.LogWarning("SteamLobby: a late lobby failed (" + e.Message + ")"); }
        }

        static async void LeaveIfItComes(Task<Lobby?> making)
        {
            try { Lobby? late = await making; if (late.HasValue && SteamClient.IsValid) late.Value.Leave(); }
            catch (Exception e) { Debug.LogWarning("SteamLobby: a late lobby failed (" + e.Message + ")"); }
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
            Waiting = false;
            WaitingFriends = 0;
            Code = "";
            if (!lobby.HasValue) return;
            var l = lobby.Value;
            bool mine = lobbyIsMine;
            lobby = null;
            lobbyIsMine = false;
            try
            {
                if (mine) l.SetData(StateKey, Gone);   // whoever is waiting hears it at once
                l.Leave();
            }
            catch (Exception e) { Debug.LogWarning("SteamLobby: leaving the lobby threw (" + e.Message + ")"); }
            Debug.Log("SteamLobby: left lobby " + l.Id.Value);
        }

        // Whether being told "voyage under way" now means waiting for the next port (we came through a lobby) and not an end.
        public bool WillWaitForPort => lobby.HasValue && !lobbyIsMine;

        void OnSessionEnded(string reason)
        {
            // The crew cast off just as we arrived: stay in the lobby and try again at the next port.
            if (WillWaitForPort && NetSession.Instance != null && NetSession.Instance.LastEnd == NetSession.EndKind.RefusedVoyage) { StartWaiting(RetryJoinSeconds); return; }
            Leave();
        }

        // ---- joining, by code or from an invite ----------------------------------------------------------

        // The player gives up looking, answering or waiting.
        public void CancelJoin()
        {
            attempt++;
            JoiningFromInvite = false;
            SearchingCode = "";
            Leave();
        }

        void Fail(InviteProblem why)
        {
            Debug.Log("SteamLobby: joining stopped (" + why + ")");
            CancelJoin();
            InviteFailed?.Invoke(why);
        }

        // Free to start joining: not in a session or on the way into one. Waiting for another crew's port is given up.
        bool FreeToJoin()
        {
            var s = NetSession.Instance;
            if (s == null || s.IsHost || s.IsClient || JoiningFromInvite) return false;
            if (Waiting) CancelJoin();
            return !lobby.HasValue;
        }

        // A code a player typed (any case, spaces allowed). The answer comes as JoinRequested, Waiting or InviteFailed.
        public async void JoinByCode(string typed)
        {
            if (!JoinCode.TryRead(typed, out string code)) { InviteFailed?.Invoke(InviteProblem.BadCode); return; }
            if (!LobbiesPermitted || !EnsureSteam() || !SteamClient.IsLoggedOn) { InviteFailed?.Invoke(InviteProblem.SteamOffline); return; }
            if (!FreeToJoin()) { InviteFailed?.Invoke(InviteProblem.AlreadyInSession); return; }
            int mine = ++attempt;
            JoiningFromInvite = true;
            SearchingCode = code;
            bool sawGone = false;
            try
            {
                for (int i = 0; i < SearchTries; i++)
                {
                    if (i > 0) await Task.Delay(TimeSpan.FromSeconds(SearchAgainSeconds));
                    if (mine != attempt) return;
                    Lobby[] found = await Search(code);
                    if (mine != attempt) return;
                    Lobby? best = Newest(found);
                    sawGone |= found.Length > 0;
                    if (!best.HasValue) continue;
                    await Enter(best.Value, mine);
                    return;
                }
                Fail(sawGone ? InviteProblem.HostGone : SteamClient.IsLoggedOn ? InviteProblem.CodeNotFound : InviteProblem.SteamOffline);
            }
            catch (Exception e)
            {
                Debug.LogWarning("SteamLobby: joining by code failed (" + e.Message + ")");
                if (mine == attempt) Fail(InviteProblem.CouldNotJoinLobby);
            }
            finally { if (mine == attempt) { JoiningFromInvite = false; SearchingCode = ""; } }
        }

        // Two lobbies on one code: the one made last (an older one is most likely left over from a crash). None when every
        // host has said it is gone.
        static Lobby? Newest(Lobby[] found)
        {
            Lobby? best = null;
            long bestMade = -1;
            foreach (Lobby l in found)
            {
                if (l.GetData(StateKey) == Gone) continue;
                long.TryParse(l.GetData(MadeKey), out long made);
                if (made > bestMade) { best = l; bestMade = made; }
            }
            return best;
        }

        async void OnJoinRequested(Lobby requested, SteamId from)
        {
            if (!FreeToJoin())
            {
                Debug.Log("SteamLobby: invite accepted while in a session, ignored");
                InviteFailed?.Invoke(InviteProblem.AlreadyInSession);
                return;
            }
            int mine = ++attempt;
            JoiningFromInvite = true;
            SearchingCode = "";
            try { await Enter(requested, mine); }
            catch (Exception e)
            {
                Debug.LogWarning("SteamLobby: joining from an invite failed (" + e.Message + ")");
                if (mine == attempt) Fail(InviteProblem.CouldNotJoinLobby);
            }
            finally { if (mine == attempt) JoiningFromInvite = false; }
        }

        // Into the lobby, then: another build, full or gone says so; at port goes on to the host; at sea waits.
        async Task Enter(Lobby l, int mine)
        {
            Task<RoomEnter> entering = l.Join();
            bool answered = await InTime(entering);
            if (mine != attempt || !answered || entering.Result != RoomEnter.Success)
            {
                Debug.LogWarning("SteamLobby: could not enter lobby " + l.Id.Value + " (" + (answered ? entering.Result.ToString() : "no answer") + ")");
                l.Leave();
                if (!answered) LeaveIfItComes(entering, l);
                if (mine == attempt) Fail(InviteProblem.CouldNotJoinLobby);
                return;
            }
            lobby = l;
            lobbyIsMine = false;
            // The lobby's data may not be there the moment Join succeeds: keep reading for a while. The state is written last.
            float until = Time.realtimeSinceStartup + HostIdWaitSeconds;
            while ((!ValidHostId(l.GetData(HostIdKey)) || string.IsNullOrEmpty(l.GetData(StateKey))) && Time.realtimeSinceStartup < until)
            {
                await Task.Delay(100);
                if (mine != attempt) return;   // CancelJoin has left the lobby
            }
            hostId = l.GetData(HostIdKey);
            string state = l.GetData(StateKey);
            TheirBuild = l.GetData(BuildKey);
            if (!ValidHostId(hostId)) { Fail(InviteProblem.NoHostId); return; }
            if (state == Gone || HostLeftLobby) { Fail(InviteProblem.HostGone); return; }
            if (TheirBuild != Build) { Fail(InviteProblem.OtherBuild); return; }
            if (state == Full) { Fail(InviteProblem.CrewFull); return; }
            Code = l.GetData(CodeKey) ?? "";
            if (state == AtPort) JoinRequested?.Invoke(hostId);
            else StartWaiting(0f);
        }

        static bool ValidHostId(string id) => !string.IsNullOrWhiteSpace(id) && ulong.TryParse(id, out _);
    }
}
