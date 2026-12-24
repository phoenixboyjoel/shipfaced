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
    //             DockIntensity, no Nibblers, joins open. The crew is ashore in the tavern (Tavern): a window that finds
    //             itself in a session at the dock goes ashore by itself. Each player signs on at the notice board or takes it
    //             back (RequestSign); the host takes a sign only from a player it has within BoardReachM + HostBoardSlackM
    //             of the board, and ticks a SignOn with the signed count and the crew (10 times as fast with FastSignOn).
    //   departing the SignOn says Go: the host closes joins and sends DepartMsg. Every window drops what it holds, fades to
    //             black (ScreenFade, FadeOutSeconds), comes to on the dinghy at its own deck point (DeckPoint of its place
    //             in the message), and fades back in (FadeInSeconds) once BlackSeconds have passed and the clock has left
    //             the dock. The host casts off FadeOutSeconds + BlackSeconds after sending; HostCastOff does nothing else.
    //   sailing   SimSync.HostCastOff; joins closed; the sea ramps linearly from CastOffIntensity at cast-off to
    //             ArrivalIntensity at arrival; NibblerBrain.CountFor(players at cast-off, VoyagesDone + 1) Nibblers aboard,
    //             spawned for that voyage (their rests shorten with it); the arm's plan of visits drawn for the same voyage
    //             and crew (ArmCrew.HostDraw). The host's clock
    //             runs at VoyageClock.Seconds / FastVoyageSeconds with FastVoyage (-fast), else at real time. For a person
    //             playing (Pressure.On) all of that follows Sim/Ramp.cs instead: how long the voyage is, the sea, the leaks,
    //             the Nibblers' rests and the arm; and a session starts on the bigger boat.
    //   end       the clock reaches Arrived, or the hull sinks and the clock goes to Sunk (the boat goes under as SinkExtra
    //             rises and the crew ends up swimming; the payout appears SunkPayoutDelaySeconds later). At that moment the
    //             host assesses the hull once (Payout.Assess), counts the salvage crates aboard once (SalvageCrew.AboardCount),
    //             pays (Payout.Pay with DeliveryFee and SalvageRules.CrateBonus per crate; nothing when sunk), adds the pay to
    //             Purse and sends the result to every window (PayoutMsg), so all show identical numbers (PayoutScreen).
    //   again     the host presses Sail Again, or ReturnAfterPayoutSeconds pass after the host's view first reads Payout
    //             (10 times as fast with FastSignOn) (HostSailAgain): a fresh hull and clock, every prop back at its spawn
    //             with its uses, every player ashore at their spot, nobody signed, the sea back at DockIntensity, no
    //             Nibblers, joins open.
    // Purse and VoyagesDone are host state (clients show the synced values) and go back to zero when the session ends; so
    // does everything else (the Net components clean the hull and props; this puts the player back and words the reason).
    // Steam (SteamLobby): Host on Steam also makes a friends-only lobby for invites, but only for a person playing (this sets
    // SteamLobby.AllowLobbies without -autotest; automation never does). Accepting an invite at the menu joins the host it
    // names; in a session the invite is ignored with a notice (NoticeText), and a failed invite leaves a reason line.
    // Inactive (Active false) under a scenario registered without runFlow: those start straight in a session and drive
    // the hull, the sea and the Nibblers themselves, so this does nothing at all.
    [DefaultExecutionOrder(-50)]
    public sealed class RunFlow : MonoBehaviour
    {
        public const int DeliveryFee = 500;
        public const float DockIntensity = 0.4f, CastOffIntensity = 1f, ArrivalIntensity = 2f;
        public const float FastVoyageSeconds = 40f;
        public const float SunkPayoutDelaySeconds = 5f;
        public const float HarborPayoutDelaySeconds = 3.6f;   // a person playing sees the boat come in first (Harbor)
        public const float BoardReachM = 2.2f, HostBoardSlackM = 1.5f;
        public const float FadeOutSeconds = 0.6f, BlackSeconds = 0.5f, FadeInSeconds = 0.8f, ReturnAfterPayoutSeconds = 15f;
        public const KeyCode SailAgainKey = KeyCode.Return, SettingsKey = KeyCode.Tab;
        // Deck points: three across (the middle, then this far to one side, then the other), further rows this far forward.
        // Three across keeps a 0.3 m capsule inside the 0.1 m sides: 1.5 - 0.1 - 0.3 = 1.1 m from the centre line.
        const float DeckStepM = 0.6f, DeckRowM = 0.7f;
        const int DeckAcross = 3;
        const float SignSendSeconds = 1f;
        const float FastSignOnFactor = 10f;

        public enum View { Menu, Joining, Dock, Sailing, Sinking, Payout }

        public static RunFlow Instance { get; private set; }
        // The voyage takes FastVoyageSeconds instead of VoyageClock.Seconds: -fast on the command line, or a scenario.
        public static bool FastVoyage;
        // Scenarios: the board's clocks (SignOn) and ReturnAfterPayoutSeconds run 10 times as fast. Nothing else does.
        public static bool FastSignOn;

        public int Purse { get; private set; }
        public int VoyagesDone { get; private set; }
        // The stop the crew is at or sails to next (TavernBuilder.TavernPlace, DockPlace): host state, synced. With Places
        // on, each voyage ends at the other place; off (automated runs, unless a scenario turns it on), always the tavern.
        public int Place { get; private set; }
        public static bool Places = AutoTest.Arg("-autotest") == null;
        // The ship for the next voyage (Boats.All index): host state, synced; every window's Boat.Current follows it.
        public int Ship { get; private set; }
        public const KeyCode ShipKey = KeyCode.Q;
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
        internal NibblerCrew Crew;
        internal PlayerController Player;
        internal Carry Carry;
        internal SteamLobby Lobby;
        internal PlayerSync Players;
        internal SalvageCrew Salvage;
        internal ArmCrew Arms;
        internal CrewVitals Vitals;
        internal Helm Wheel;

        // The board's state as the host last sent it; the host's own state on the host.
        public SignOnState Sign => Session.IsHost ? signOn.State : shownSign;
        // The seconds left on the board's clock (real seconds), counted down locally between host updates.
        public float SignSecondsLeft => Session.IsHost ? signOn.SecondsLeft / SignSpeed : shownLeft;
        // Between the board's Go and the cast-off (on a joiner: from the DepartMsg until the clock leaves the dock).
        public bool Departing { get; private set; }

        enum ComeTo { None, FadingOut, Black }

        readonly HashSet<int> signed = new HashSet<int>();      // host truth
        readonly HashSet<int> shownSigned = new HashSet<int>(); // what the host last sent (the host's own window included)
        readonly SignOn signOn = new SignOn();                  // host
        readonly List<int> idList = new List<int>();
        SignOnState shownSign;
        float shownLeft;
        float nextSignSend, departSentAt = -1f, payoutSeenAt = -1f;
        ComeTo comeTo;
        int comePlace;
        float blackSince;
        // This window has yet to go ashore in the current session: set at launch and whenever a session ends, cleared on
        // the first frame in a session the clock reads Dock and nobody is departing (not just the frame it arrived).
        bool arrivalDue = true;
        bool settingsOpen, payoutSent;
        float sunkSeenAt = -1f, arrivedSeenAt = float.NegativeInfinity;
        string notice = "";
        float noticeUntil = -1f;

        static SimSync Sim => SimSync.Instance;
        static float SignSpeed => FastSignOn ? FastSignOnFactor : 1f;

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
            Session.OnHost<ReadyMsg>(HostOnSign);
            Session.OnHost<ShipMsg>((sender, m) =>
            {
                if (!Active || Sim.Clock.Phase != VoyagePhase.Dock || Departing || !AtBoard(sender) || m.Ship >= Boats.All.Length) return;
                HostSetShip(m.Ship);
            });
            Session.OnClient<RunStateMsg>(OnRunState);
            Session.OnClient<PayoutMsg>(OnPayout);
            Session.OnClient<DockResetMsg>(OnDockReset);
            Session.OnClient<DepartMsg>(OnDepart);
            Session.PlayerJoined += _ => { if (Session.IsHost && Active) SendState(); };
            Session.PlayerLeft += id => { if (Session.IsHost && Active && signed.Remove(id)) SendState(); };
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
                    case VoyagePhase.Arrived:
                        return Payout.HasValue && Time.time - arrivedSeenAt >= HarborPayoutDelaySeconds ? View.Payout : View.Sailing;
                    case VoyagePhase.Sunk:
                        return Payout.HasValue && sunkSeenAt >= 0f && Time.time - sunkSeenAt >= SunkPayoutDelaySeconds ? View.Payout : View.Sinking;
                    default: return View.Sailing;
                }
            }
        }

        // Whether this window shows the player as signed on at the board (the host's synced set).
        public bool HasSigned(int id) => shownSigned.Contains(id);

        // ---- requests ------------------------------------------------------------------------------------

        // Sign on at the board (or take it back): a request the host decides.
        public void RequestSign(bool isSigned)
        {
            if (!Active || !Session.InSession) return;
            Session.ToHost(new ReadyMsg { Ready = isSigned }, true);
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

        // Under way, once the board said go and the crew has had its fade to black. Nothing else starts a voyage.
        public void HostCastOff()
        {
            var sim = Sim;
            if (!Active || !Session.IsHost || !Session.InSession || sim.Clock.Phase != VoyagePhase.Dock || !Departing) return;
            if (Time.unscaledTime - departSentAt < FadeOutSeconds + BlackSeconds) return;
            int crew = Session.PlayerIds.Count;
            Session.HostSetAcceptingJoins(false);
            payoutSent = false;
            sim.ClockScale = ClockScale;
            if (Pressure.On) HostFollowRamp();
            else sim.HostSetSeaIntensity(CastOffIntensity);
            sim.HostCastOff();
            int voyage = VoyagesDone + 1;   // the voyage this cast-off starts; the first of a session is 1
            Crew.HostSpawn(NibblerBrain.CountFor(crew, voyage), voyage);
            if (Vitals != null) Vitals.HostBeginVoyage();   // everyone full and awake, every window told
            if (Shop.Instance != null) Shop.Instance.HostCastOff();   // what the crew bought comes aboard
            if (Arms != null) Arms.HostDraw(voyage, crew);   // the arm's visits for this voyage and crew (a person playing meets it from the first, Ramp)
            signed.Clear();
            signOn.Reset();
            Departing = false;
            SendState();
        }

        // After the payout: everything back to the dock for the next voyage.
        public void HostSailAgain()
        {
            var sim = Sim;
            if (!Active || !Session.IsHost || !Session.InSession) return;
            if (sim.Clock.Phase != VoyagePhase.Arrived && sim.Clock.Phase != VoyagePhase.Sunk) return;
            // The crew goes ashore first, so the reset (which respawns the crew at its current size) spawns nobody: no
            // Nibbler is created and removed again on any window.
            Crew.HostSpawn(0);
            sim.HostReset();          // a fresh hull and clock; buckets emptied
            Props.HostResetScene();
            sim.HostSetSeaIntensity(DockIntensity);
            Session.HostSetAcceptingJoins(true);
            signed.Clear();
            signOn.Reset();
            Departing = false;
            payoutSent = false;
            payoutSeenAt = -1f;
            Place = Places && VoyagesDone % 2 == 1 ? TavernBuilder.DockPlace : TavernBuilder.TavernPlace;
            Session.ToAll(new DockResetMsg { Epoch = sim.Epoch, Place = (byte)Place, Ship = (byte)Ship }, true);
            SendState();
        }

        float ClockScale => FastVoyage ? VoyageClock.Seconds / FastVoyageSeconds
            : Pressure.On ? VoyageClock.Seconds / Ramp.SecondsFor(VoyagesDone + 1) : 1f;   // a person's first voyage is the short one

        // For a person playing a session starts on the boat with a hold, once, by the board's own way of changing it (Q changes it).
        // -ship n on the command line starts on another.
        static readonly int FirstShip = int.TryParse(AutoTest.Arg("-ship"), out int n) ? n : Boats.IndexOf(Boats.Brig);
        bool firstShipTaken;

        void HostTakeFirstShip()
        {
            if (firstShipTaken || !Pressure.On) return;
            firstShipTaken = true;
            HostSetShip(FirstShip);
        }

        // A sign or unsign counts only at the dock, before the departure, from a player standing at the board.
        void HostOnSign(int sender, ReadyMsg m)
        {
            if (!Active || Sim.Clock.Phase != VoyagePhase.Dock || Departing || !AtBoard(sender)) return;
            if (m.Ready ? signed.Add(sender) : signed.Remove(sender)) SendState();
        }

        // Host, at the dock before the departure: the crew takes another ship. Every window rebuilds its hull for it and
        // gets a fresh hull model; whoever had signed must sign again.
        public void HostSetShip(int ship)
        {
            var sim = Sim;
            if (!Active || !Session.IsHost || !Session.InSession || sim.Clock.Phase != VoyagePhase.Dock || Departing) return;
            ship = Mathf.Clamp(ship, 0, Boats.All.Length - 1);
            if (ship == Ship) return;
            ApplyShip(ship);
            signed.Clear();
            signOn.Reset();
            sim.HostReset();
            sim.HostSetSeaIntensity(DockIntensity);
            Session.ToAll(new DockResetMsg { Epoch = sim.Epoch, Place = (byte)Place, Ship = (byte)Ship, Refit = true }, true);
            Props.HostResetScene();
            SendState();
        }

        void ApplyShip(int ship)
        {
            Ship = Mathf.Clamp(ship, 0, Boats.All.Length - 1);
            Boat.Set(Boats.At(Ship));
        }

        // Host: takes the cost from the purse if it covers it, and tells every window.
        internal bool HostSpend(int cost)
        {
            if (!Active || !Session.IsHost || cost < 0 || Purse < cost) return false;
            Purse -= cost;
            SendState();
            return true;
        }

        // Host: where it last had the player is within reach of the point (with the board's slack for the pose's age).
        internal bool HostNear(int id, Vector3 point, float reach) =>
            Players != null && Players.TryGetLastState(id, out Vector3 at, out _, out _)
            && Vector3.Distance(at, point) <= reach + HostBoardSlackM;

        // Whether the crew is at the dock and the board has not said go: the only time the shop sells.
        internal bool ShopOpenForBusiness => Active && Session.InSession && Sim.Clock.Phase == VoyagePhase.Dock && !Departing;

        // Where the host last had the player: within reach of the board, with slack for the pose's age.
        bool AtBoard(int id) =>
            Players != null && Players.TryGetLastState(id, out Vector3 at, out _, out _)
            && Vector3.Distance(at, TavernBuilder.BoardCentre) <= BoardReachM + HostBoardSlackM;

        void SendState()
        {
            var ids = new int[signed.Count];
            signed.CopyTo(ids);
            nextSignSend = Time.unscaledTime + SignSendSeconds;
            Session.ToAll(new RunStateMsg
            {
                Ready = ids, Purse = Purse, Voyages = VoyagesDone, Sign = (byte)signOn.State, SignLeft = signOn.SecondsLeft / SignSpeed, Place = (byte)Place, Ship = (byte)Ship,
            }, true);
        }

        void HostUpdate()
        {
            var sim = Sim;
            sim.ClockScale = ClockScale * (Wheel != null ? Wheel.Pace : 1f);
            switch (sim.Clock.Phase)
            {
                case VoyagePhase.Dock:
                    sim.HostSetSeaIntensity(DockIntensity);
                    Session.HostSetAcceptingJoins(!Departing);
                    HostTakeFirstShip();
                    if (Departing) HostCastOff();
                    else HostTickBoard();
                    break;
                case VoyagePhase.Sailing:
                    if (Pressure.On) HostFollowRamp();
                    else sim.HostSetSeaIntensity(Mathf.Lerp(CastOffIntensity, ArrivalIntensity, sim.Clock.Progress01));
                    Session.HostSetAcceptingJoins(false);
                    break;
                default:
                    Session.HostSetAcceptingJoins(false);
                    HostReturnAfterPayout();
                    break;
            }
        }

        // Under way, for a person playing: the sea and the leaks as this part of the voyage has them.
        void HostFollowRamp()
        {
            int voyage = VoyagesDone + 1;
            float p = Sim.Clock.Progress01;
            Sim.HostSetSeaIntensity(Ramp.Sea(voyage, p) + (Wheel != null ? Wheel.Swell : 0f));
            Pressure.LeakNow = Ramp.LeakTimes(voyage, p, Session.PlayerIds.Count);
        }

        void HostTickBoard()
        {
            SignOnState before = signOn.State;
            signOn.Tick(Time.deltaTime * SignSpeed, signed.Count, Session.PlayerIds.Count);
            if (signOn.State == SignOnState.Go) { HostDepart(); return; }
            bool running = signOn.State == SignOnState.LastCall || signOn.State == SignOnState.Countdown;
            if (signOn.State != before || (running && Time.unscaledTime >= nextSignSend)) SendState();
        }

        // The board said go: joins close and every window fades and comes to on the dinghy.
        void HostDepart()
        {
            Departing = true;
            departSentAt = Time.unscaledTime;
            Session.HostSetAcceptingJoins(false);
            idList.Clear();
            idList.AddRange(Session.PlayerIds);
            idList.Sort();
            Session.ToAll(new DepartMsg { Epoch = Sim.Epoch, Ids = idList.ToArray() }, true);
            SendState();
        }

        // The payout stays until Sail Again, or until ReturnAfterPayoutSeconds after this view first read Payout.
        void HostReturnAfterPayout()
        {
            if (Current != View.Payout) return;
            if (payoutSeenAt < 0f) payoutSeenAt = Time.unscaledTime;
            if (Time.unscaledTime - payoutSeenAt >= ReturnAfterPayoutSeconds / SignSpeed) HostSailAgain();
        }

        // The voyage just ended: assess once, pay, and tell everyone.
        void HostPayout(bool sunk)
        {
            payoutSent = true;
            ConditionReport r = Shipfaced.Sim.Payout.Assess(Sim.Hull);
            int crates = Salvage != null ? Salvage.AboardCount() : 0;
            int fee = DeliveryFee * Boat.Current.FeePercent / 100;   // a bigger boat is worth more delivered
            int pay = Shipfaced.Sim.Payout.Pay(fee, r, sunk, crates, SalvageRules.CrateBonus);
            Purse += pay;
            VoyagesDone++;
            Session.ToAll(new PayoutMsg
            {
                Voyage = VoyagesDone, OpenSmall = r.OpenSmall, OpenLarge = r.OpenLarge, Jammed = r.Jammed, Taped = r.Taped, Pasted = r.Pasted,
                Bunged = r.Bunged, Planked = r.Planked, FloodPoints = r.FloodPoints, ConditionPct = r.ConditionPct,
                Fee = fee, Crates = crates, CrateBonus = SalvageRules.CrateBonus, Pay = pay, Purse = Purse, Sunk = sunk,
            }, true);
            SendState();
        }

        // ---- every window --------------------------------------------------------------------------------

        void OnPhase(VoyagePhase phase)
        {
            if (!Active) return;
            if (phase == VoyagePhase.Sunk) sunkSeenAt = Time.time;
            if (phase == VoyagePhase.Arrived && Pressure.On) arrivedSeenAt = Time.time;
            if (phase == VoyagePhase.Dock) { sunkSeenAt = -1f; arrivedSeenAt = float.NegativeInfinity; }
            bool ended = phase == VoyagePhase.Arrived || phase == VoyagePhase.Sunk;
            if (ended && !payoutSent && Session.IsHost && Session.InSession) HostPayout(phase == VoyagePhase.Sunk);
        }

        void OnRunState(RunStateMsg m)
        {
            shownSigned.Clear();
            if (m.Ready != null) foreach (int id in m.Ready) shownSigned.Add(id);
            shownSign = (SignOnState)Math.Min(m.Sign, (byte)SignOnState.Go);
            shownLeft = float.IsNaN(m.SignLeft) || float.IsInfinity(m.SignLeft) ? 0f : Mathf.Clamp(m.SignLeft, 0f, SignOn.LastCallSeconds);
            if (Session.IsHost) return;
            Purse = m.Purse;
            VoyagesDone = m.Voyages;
            if (m.Ship != Ship) ApplyShip(m.Ship);   // a joiner learns the ship here
            // A joiner learns the place here; if it is already ashore somewhere else, it is taken to the right one.
            int place = Mathf.Min(m.Place, TavernBuilder.PlaceCount - 1);
            if (place != Place)
            {
                Place = place;
                if (Tavern.Instance != null && Tavern.Instance.Ashore) Tavern.Instance.GoAshore(Place);
            }
        }

        void OnPayout(PayoutMsg m) => Payout = m;

        // The board said go: let go of anything held, fade to black, and come to at this window's place on the dinghy.
        void OnDepart(DepartMsg m)
        {
            if (!Active || !Session.InSession || m.Ids == null) return;
            if (!Session.IsHost && m.Epoch < Sim.Epoch) return;
            Departing = true;
            if (Carry != null)
            {
                Carry.UseHeld = false;
                Carry.Drop();
            }
            int place = Array.IndexOf(m.Ids, Session.LocalId);
            comePlace = place >= 0 ? place : m.Ids.Length;
            comeTo = ComeTo.FadingOut;
            if (ScreenFade.Instance != null) ScreenFade.Instance.Out(FadeOutSeconds);
        }

        // Where the player at this place in the departure comes to: rows of three across the dinghy from Dinghy.Spawn (the
        // middle, then DeckStepM to one side, then the other), each further row DeckRowM toward the bow, never past the bow's
        // inner face less a capsule radius.
        internal static Vector3 DeckPoint(int place)
        {
            int p = Mathf.Max(0, place);
            int col = p % DeckAcross, row = p / DeckAcross;
            float side = col == 0 ? 0f : col == 1 ? DeckStepM : -DeckStepM;
            // On a boat with a hold, short of the hatch.
            float forwardRoom = (Dinghy.HasHold ? Boat.Current.HatchAftZ - 0.45f : Dinghy.HalfLength - Dinghy.WallThickness - 0.3f) - Dinghy.Spawn.z;
            return Dinghy.Spawn + new Vector3(side, 0f, Mathf.Min(row * DeckRowM, forwardRoom));
        }

        void OnDockReset(DockResetMsg m)
        {
            // The fresh hull first (a joiner's copy may still be the sunk one: the host's next snapshot can arrive after
            // this message), so nothing reads the old hull's water while the player goes back ashore.
            if (m.Ship != Ship) ApplyShip(m.Ship);   // before the fresh hull, which is made for the boat in use
            Sim.ClientResetToDock(m.Epoch);
            if (m.Refit) return;   // only the ship changed: nobody is moved
            Payout = null;
            sunkSeenAt = -1f;
            payoutSeenAt = -1f;
            Departing = false;
            if (Carry != null) Carry.UseHeld = false;
            if (Shop.Instance != null) Shop.Instance.ClearKit();   // last voyage's bought things leave the deck
            Place = Mathf.Min(m.Place, TavernBuilder.PlaceCount - 1);
            if (Tavern.Instance != null) Tavern.Instance.GoAshore(Place);
        }

        // Every window, every frame in a session: ashore on arriving, the board's clock between host updates, and the
        // departure's fade and coming to.
        void UpdateWindow()
        {
            if (!Session.InSession)
            {
                arrivalDue = true;
                return;
            }
            if (arrivalDue && Sim.Clock.Phase == VoyagePhase.Dock && !Departing && Tavern.Instance != null)
            {
                Tavern.Instance.GoAshore(Place);
                arrivalDue = false;
            }
            if (!Session.IsHost && Departing && Sim.Clock.Phase != VoyagePhase.Dock) Departing = false;
            if (shownSign == SignOnState.LastCall || shownSign == SignOnState.Countdown) shownLeft = Mathf.Max(0f, shownLeft - Time.unscaledDeltaTime);

            var fade = ScreenFade.Instance;
            if (comeTo == ComeTo.FadingOut && (fade == null || fade.Alpha >= 1f))
            {
                if (Tavern.Instance != null) Tavern.Instance.GoToSea(DeckPoint(comePlace));
                if (Player != null)
                {
                    Player.Yaw = 0f;
                    Player.Pitch = 10f;
                }
                comeTo = ComeTo.Black;
                blackSince = Time.unscaledTime;
            }
            if (comeTo == ComeTo.Black && Time.unscaledTime - blackSince >= BlackSeconds && Sim.Clock.Phase != VoyagePhase.Dock)
            {
                if (fade != null) fade.In(FadeInSeconds);
                comeTo = ComeTo.None;
            }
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
            firstShipTaken = false;
            Place = TavernBuilder.TavernPlace;
            ApplyShip(0);
            signed.Clear();
            shownSigned.Clear();
            signOn.Reset();
            shownSign = SignOnState.Waiting;
            shownLeft = 0f;
            Departing = false;
            comeTo = ComeTo.None;
            arrivalDue = true;
            if (ScreenFade.Instance != null) ScreenFade.Instance.Clear();
            Payout = null;
            payoutSent = false;
            payoutSeenAt = -1f;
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
            UpdateWindow();
            if (HumanInput) ReadKeys();
            ApplyBlocking();
        }

        void ReadKeys()
        {
            if (!Session.InSession) return;
            if (Input.GetKeyDown(SettingsKey)) SettingsOpen = !SettingsOpen;
            // At the board, Q asks the host for the next ship.
            if (Input.GetKeyDown(ShipKey) && ShopOpenForBusiness && !SettingsOpen && Player != null && Player.InputEnabled
                && NoticeBoard.Instance != null && NoticeBoard.Instance.InReach(Player))
                Session.ToHost(new ShipMsg { Ship = (byte)((Ship + 1) % Boats.All.Length) }, true);
            if (SettingsOpen) return;
            if (Current == View.Payout && Input.GetKeyDown(SailAgainKey)) HostSailAgain();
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
