using System;
using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // The run: the menu, the dock where the crew gathers, the voyage, its end (arrived or sunk), the payout and Sail Again.
    // Everything is host-authoritative; the phase itself is the voyage clock's (SimSync), so every window shows the same.
    //   menu      not in a session (MenuScreen). There is no offline mode: Host starts a LAN session, also to play alone.
    //   dock      in a session, the clock at Dock. The boat is moored (no drift, which follows the clock), the sea at
    //             DockIntensity, no Scuttlers, joins open. Each player toggles ready (ReadyKey, RequestReady); the host casts
    //             off (CastOffKey, HostCastOff) once at least the host is ready.
    //   sailing   SimSync.HostCastOff; joins closed; the sea ramps linearly from CastOffIntensity at cast-off to
    //             ArrivalIntensity at arrival; ScuttlerBrain.CountFor(players at cast-off) Scuttlers aboard. The host's clock
    //             runs at VoyageClock.Seconds / FastVoyageSeconds with FastVoyage (-fast), else at real time.
    //   end       the clock reaches Arrived, or the hull sinks and the clock goes to Sunk (the boat goes under as SinkExtra
    //             rises and the crew ends up swimming; the payout appears SunkPayoutDelaySeconds later). At that moment the
    //             host assesses the hull once (Payout.Assess, Payout.Pay with DeliveryFee), adds the pay to Purse and sends
    //             the result to every window (PayoutMsg), so all show identical numbers (PayoutScreen).
    //   again     the host presses Sail Again (HostSailAgain): a fresh hull and clock, every prop back at its spawn with its
    //             uses, every player at Dinghy.Spawn, the sea back at DockIntensity, no Scuttlers, joins open.
    // Purse and VoyagesDone are host state (clients show the synced values) and go back to zero when the session ends; so
    // does everything else (the Net components clean the hull and props; this puts the player back and words the reason).
    // Steam (SteamLobby): Host on Steam also makes a friends-only lobby for invites, but only for a person playing (this sets
    // SteamLobby.AllowLobbies without -autotest; automation never does). Accepting an invite at the menu joins the host it
    // names; in a session the invite is ignored with a notice (NoticeText), and a failed invite leaves a reason line.
    // Inactive (Active false) under a scenario registered without runFlow: those start straight in a session and drive
    // the hull, the sea and the Scuttlers themselves, so this does nothing at all.
    [DefaultExecutionOrder(-50)]
    public sealed class RunFlow : MonoBehaviour
    {
        public const int DeliveryFee = 500;
        public const float DockIntensity = 0.4f, CastOffIntensity = 1f, ArrivalIntensity = 2f;
        public const float FastVoyageSeconds = 40f;
        public const float SunkPayoutDelaySeconds = 5f;
        public const KeyCode ReadyKey = KeyCode.R, CastOffKey = KeyCode.Return, SailAgainKey = KeyCode.Return, SettingsKey = KeyCode.Tab;

        public enum View { Menu, Joining, Dock, Sailing, Sinking, Payout }

        public static RunFlow Instance { get; private set; }
        // The voyage takes FastVoyageSeconds instead of VoyageClock.Seconds: -fast on the command line, or a scenario.
        public static bool FastVoyage;

        public int Purse { get; private set; }
        public int VoyagesDone { get; private set; }
        // The last voyage's result as the host sent it; null from Sail Again until the next voyage ends.
        public PayoutMsg? Payout { get; private set; }
        // Why the last session ended, for the menu, when it was not this player's own choice; "" otherwise.
        public string EndReasonText { get; private set; } = "";
        public bool Active { get; private set; }
        // Keyboard and mouse drive the game (no -autotest): the screens read keys and free the cursor.
        public bool HumanInput { get; private set; }
        // A short-lived line for this window in a session (an invite answered while already in one); "" when none.
        public string NoticeText => Time.unscaledTime < noticeUntil ? notice : "";
        public const float NoticeSeconds = 6f;

        public bool SettingsOpen
        {
            get => settingsOpen;
            set
            {
                if (settingsOpen && !value) GameSettings.Save();
                settingsOpen = value;
            }
        }

        internal NetSession Session;
        internal PropSync Props;
        internal ScuttlerCrew Crew;
        internal PlayerController Player;
        internal Carry Carry;
        internal SteamLobby Lobby;

        readonly HashSet<int> ready = new HashSet<int>();      // host truth
        readonly HashSet<int> shownReady = new HashSet<int>(); // what the host last sent (the host's own window included)
        bool settingsOpen, payoutSent;
        float sunkSeenAt = -1f;
        string notice = "";
        float noticeUntil = -1f;

        static SimSync Sim => SimSync.Instance;

        void Awake()
        {
            Instance = this;
            Active = AutoTest.RunFlowActive;
            HumanInput = AutoTest.Arg("-autotest") == null;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-fast") >= 0) FastVoyage = true;
            if (Active && HumanInput) SteamLobby.AllowLobbies = true;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            Session.OnHost<ReadyMsg>(HostOnReady);
            Session.OnClient<RunStateMsg>(OnRunState);
            Session.OnClient<PayoutMsg>(OnPayout);
            Session.OnClient<DockResetMsg>(OnDockReset);
            Session.PlayerJoined += _ => { if (Session.IsHost && Active) SendState(); };
            Session.PlayerLeft += id => { if (Session.IsHost && Active && ready.Remove(id)) SendState(); };
            Session.SessionEnded += OnSessionEnded;
            Sim.PhaseChanged += OnPhase;
            Sim.HullRestsAfterVoyage = Active;
            if (Active && Lobby != null)
            {
                Lobby.JoinRequested += OnInviteJoin;
                Lobby.InviteFailed += OnInviteFailed;
            }
        }

        // ---- what every window shows ------------------------------------------------------------------

        public View Current
        {
            get
            {
                if (!Session.InSession) return Session.IsClient ? View.Joining : View.Menu;
                switch (Sim.Clock.Phase)
                {
                    case VoyagePhase.Dock: return View.Dock;
                    case VoyagePhase.Arrived: return Payout.HasValue ? View.Payout : View.Sailing;
                    case VoyagePhase.Sunk:
                        return Payout.HasValue && sunkSeenAt >= 0f && Time.time - sunkSeenAt >= SunkPayoutDelaySeconds ? View.Payout : View.Sinking;
                    default: return View.Sailing;
                }
            }
        }

        // Whether this window shows the player as ready at the dock (the host's synced ready set).
        public bool IsReady(int id) => shownReady.Contains(id);

        // ---- requests ------------------------------------------------------------------------------------

        // Ready (or not) at the dock: a request the host decides.
        public void RequestReady(bool isReady)
        {
            if (!Active || !Session.InSession) return;
            Session.ToHost(new ReadyMsg { Ready = isReady }, true);
        }

        public void Leave()
        {
            SettingsOpen = false;
            Session.Leave();
        }

        // A new session is starting from the menu: the old reason line goes.
        internal void ClearEndReason() => EndReasonText = "";

        // Host on Steam just started: a friends-only lobby for invites, when lobbies are allowed (a person playing). Without
        // one the dock offers the Steam id to share by hand.
        internal void SteamHostStarted()
        {
            if (!SteamLobby.AllowLobbies || Lobby == null || !Session.IsHost || !Session.OnSteam) return;
            _ = Lobby.CreateFriendsLobby(Session.MaxPlayers);
        }

        // ---- Steam invites ---------------------------------------------------------------------------------

        // The lobby from an accepted invite was entered and names its host: connect to it.
        void OnInviteJoin(string hostSteamId)
        {
            EndReasonText = "";
            if (Session.JoinSteam(hostSteamId)) return;
            Lobby.Leave();
            EndReasonText = Copy.StartFailure(Session.LastStartFailure);
        }

        void OnInviteFailed(SteamLobby.InviteProblem why)
        {
            if (why == SteamLobby.InviteProblem.AlreadyInSession && (Session.InSession || Session.IsClient))
            {
                notice = Copy.InviteProblem(why);
                noticeUntil = Time.unscaledTime + NoticeSeconds;
                return;
            }
            EndReasonText = Copy.InviteProblem(why);
        }

        // ---- host ----------------------------------------------------------------------------------------

        // At the dock, once the host is ready: under way.
        public void HostCastOff()
        {
            var sim = Sim;
            if (!Active || !Session.IsHost || !Session.InSession || sim.Clock.Phase != VoyagePhase.Dock || !ready.Contains(NetSession.HostId)) return;
            int crew = Session.PlayerIds.Count;
            Session.HostSetAcceptingJoins(false);
            payoutSent = false;
            sim.ClockScale = ClockScale;
            sim.HostSetSeaIntensity(CastOffIntensity);
            sim.HostCastOff();
            Crew.HostSpawn(ScuttlerBrain.CountFor(crew));
            ready.Clear();
            SendState();
        }

        // After the payout: everything back to the dock for the next voyage.
        public void HostSailAgain()
        {
            var sim = Sim;
            if (!Active || !Session.IsHost || !Session.InSession) return;
            if (sim.Clock.Phase != VoyagePhase.Arrived && sim.Clock.Phase != VoyagePhase.Sunk) return;
            // The crew goes ashore first, so the reset (which respawns the crew at its current size) spawns nobody: no
            // Scuttler is created and removed again on any window.
            Crew.HostSpawn(0);
            sim.HostReset();          // a fresh hull and clock; buckets emptied
            Props.HostResetScene();
            sim.HostSetSeaIntensity(DockIntensity);
            Session.HostSetAcceptingJoins(true);
            ready.Clear();
            payoutSent = false;
            Session.ToAll(new DockResetMsg { Epoch = sim.Epoch }, true);
            SendState();
        }

        static float ClockScale => FastVoyage ? VoyageClock.Seconds / FastVoyageSeconds : 1f;

        void HostOnReady(int sender, ReadyMsg m)
        {
            if (!Active || Sim.Clock.Phase != VoyagePhase.Dock) return;
            if (m.Ready ? ready.Add(sender) : ready.Remove(sender)) SendState();
        }

        void SendState()
        {
            var ids = new int[ready.Count];
            ready.CopyTo(ids);
            Session.ToAll(new RunStateMsg { Ready = ids, Purse = Purse, Voyages = VoyagesDone }, true);
        }

        void HostUpdate()
        {
            var sim = Sim;
            sim.ClockScale = ClockScale;
            switch (sim.Clock.Phase)
            {
                case VoyagePhase.Dock:
                    sim.HostSetSeaIntensity(DockIntensity);
                    Session.HostSetAcceptingJoins(true);
                    break;
                case VoyagePhase.Sailing:
                    sim.HostSetSeaIntensity(Mathf.Lerp(CastOffIntensity, ArrivalIntensity, sim.Clock.Progress01));
                    Session.HostSetAcceptingJoins(false);
                    break;
                default:
                    Session.HostSetAcceptingJoins(false);
                    break;
            }
        }

        // The voyage just ended: assess once, pay, and tell everyone.
        void HostPayout(bool sunk)
        {
            payoutSent = true;
            ConditionReport r = Shipfaced.Sim.Payout.Assess(Sim.Hull);
            int pay = Shipfaced.Sim.Payout.Pay(DeliveryFee, r, sunk);
            Purse += pay;
            VoyagesDone++;
            Session.ToAll(new PayoutMsg
            {
                Voyage = VoyagesDone, OpenSmall = r.OpenSmall, OpenLarge = r.OpenLarge, Jammed = r.Jammed, Taped = r.Taped, Pasted = r.Pasted,
                Bunged = r.Bunged, Planked = r.Planked, FloodPoints = r.FloodPoints, ConditionPct = r.ConditionPct,
                Fee = DeliveryFee, Pay = pay, Purse = Purse, Sunk = sunk,
            }, true);
            SendState();
        }

        // ---- every window --------------------------------------------------------------------------------

        void OnPhase(VoyagePhase phase)
        {
            if (!Active) return;
            if (phase == VoyagePhase.Sunk) sunkSeenAt = Time.time;
            if (phase == VoyagePhase.Dock) sunkSeenAt = -1f;
            bool ended = phase == VoyagePhase.Arrived || phase == VoyagePhase.Sunk;
            if (ended && !payoutSent && Session.IsHost && Session.InSession) HostPayout(phase == VoyagePhase.Sunk);
        }

        void OnRunState(RunStateMsg m)
        {
            shownReady.Clear();
            if (m.Ready != null) foreach (int id in m.Ready) shownReady.Add(id);
            if (Session.IsHost) return;
            Purse = m.Purse;
            VoyagesDone = m.Voyages;
        }

        void OnPayout(PayoutMsg m) => Payout = m;

        void OnDockReset(DockResetMsg m)
        {
            // The fresh hull first (a joiner's copy may still be the sunk one: the host's next snapshot can arrive after
            // this message), so the player put back aboard is not standing in the old hull's water.
            Sim.ClientResetToDock(m.Epoch);
            Payout = null;
            sunkSeenAt = -1f;
            PutPlayerAtSpawn();
        }

        void PutPlayerAtSpawn()
        {
            if (Player == null) return;
            if (Carry != null) Carry.UseHeld = false;
            Player.TeleportToDeck(Dinghy.Spawn);
            Player.Yaw = 0f;
            Player.Pitch = 10f;
        }

        void OnSessionEnded(string reason)
        {
            Purse = 0;
            VoyagesDone = 0;
            ready.Clear();
            shownReady.Clear();
            Payout = null;
            payoutSent = false;
            sunkSeenAt = -1f;
            var kind = Session.LastEnd;
            EndReasonText = kind == NetSession.EndKind.Left || kind == NetSession.EndKind.None ? "" : Copy.EndReason(kind);
            if (!Active) return;
            SettingsOpen = false;
            PutPlayerAtSpawn();
        }

        void Update()
        {
            if (!Active) return;
            if (Session.IsHost && Session.InSession) HostUpdate();
            else if (!Session.IsClient) Sim.HostSetSeaIntensity(DockIntensity);   // the calm sea behind the menu
            if (HumanInput) ReadKeys();
            ApplyBlocking();
        }

        void ReadKeys()
        {
            if (!Session.InSession) return;
            if (Input.GetKeyDown(SettingsKey)) SettingsOpen = !SettingsOpen;
            if (SettingsOpen) return;
            View v = Current;
            if (v == View.Dock && Input.GetKeyDown(ReadyKey)) RequestReady(!IsReady(Session.LocalId));
            if (v == View.Dock && Input.GetKeyDown(CastOffKey)) HostCastOff();
            else if (v == View.Payout && Input.GetKeyDown(SailAgainKey)) HostSailAgain();
        }

        // A full screen or the settings panel takes the mouse: the player stops reading input and the cursor is freed.
        void ApplyBlocking()
        {
            if (Player == null) return;
            View v = Current;
            bool fullScreen = v == View.Menu || v == View.Joining || v == View.Payout;
            Player.ShowHud = !fullScreen;
            if (!HumanInput) return;
            bool wants = !fullScreen && !SettingsOpen;
            if (Player.InputEnabled == wants) return;
            Player.InputEnabled = wants;
            if (wants) return;
            if (Carry != null) Carry.UseHeld = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
