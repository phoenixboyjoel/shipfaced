using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // The wheel of a boat with a hold (BoatSpec.Wheel), on the Net object. Someone at it holds the boat to its course: the
    // voyage runs at its own pace and the sea is as it is. With the sail let right out (Shift, held) the harbor comes sooner and
    // the boat bucks for it. With nobody there it wallows: slower, and rougher. Empty hands, E to take it, E to let go; walking
    // or being thrown away from it lets go too. Anyone may take it off whoever has it.
    // The host keeps who has it (HelmStateMsg to everyone on a change) and only its Pace and Swell act on the voyage, in
    // RunFlow, for a person playing (Pressure.On).
    public sealed class Helm : MonoBehaviour
    {
        public const float ReachM = 1.7f, HostReachM = 2.6f, ConeDeg = 40f;
        public const float FastPace = 1.35f, DriftPace = 0.8f, FastSwell = 0.6f, DriftSwell = 0.35f;
        const float NoticeAfter = 4f;

        public static Helm Instance { get; private set; }

        internal NetSession Session;
        internal PlayerSync Players;
        internal PlayerController Player;
        internal Carry Carry;
        internal CrewVitals Vitals;

        public int Steering { get; private set; } = -1;   // every window: who has the wheel, -1 for nobody
        public bool Fast { get; private set; }
        public bool Mine => Session != null && Session.InSession && Steering == Session.LocalId;
        // A scenario's stand-in for the held Shift key.
        internal bool WantFast;
        public int Grabs { get; private set; }             // host: times it changed hands

        float nobodySince;
        bool askedFast;

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            Session.OnHost<HelmMsg>(HostOnAsk);
            Session.OnClient<HelmStateMsg>(m => { if (!Session.IsHost) Apply(m.Player, m.Fast); });
            Session.SessionEnded += _ => Apply(-1, false);
        }

        static bool Works => Dinghy.HasHold && SimSync.Instance != null && SimSync.Instance.Sailing;

        // ---- what it does to the voyage (host) -----------------------------------------------------

        bool Counts => Dinghy.HasHold && Pressure.On && !RunFlow.FastVoyage && !Take.On;   // a take lasts as long as its clip
        public float Pace => !Counts ? 1f : Steering == -1 ? DriftPace : Fast ? FastPace : 1f;
        public float Swell => !Counts ? 0f : Steering == -1 ? DriftSwell : Fast ? FastSwell : 0f;
        // Every window, for the drawn sea.
        public float ShownPace => !Dinghy.HasHold || Steering != -1 && !Fast ? 1f : Fast ? FastPace : DriftPace;

        // ---- this window ----------------------------------------------------------------------------

        static Vector3 Hub => Boat.Current.Wheel + Vector3.up;
        // Where hands reach it from: just aft of it, facing the bow.
        public static Vector3 Stand => Boat.Current.Wheel + new Vector3(0f, 0f, -0.75f);

        bool AtIt(float reach)
        {
            Vector3 feet = Player.transform.position;
            return !Player.Swimming && !Player.Ashore && !Player.OutCold && !Dinghy.Below(feet) && PunchRules.FlatDistance(feet, Boat.Current.Wheel) <= reach;
        }

        public bool CanTake => Works && !Mine && Carry.Held == null && AtIt(ReachM) && Vector3.Angle(Player.LookDirection, Hub - Player.Eye) <= ConeDeg;

        // E: lets go of it, or takes it. True when the press was the wheel's.
        public bool Press()
        {
            if (!Works) return false;
            if (Mine) { Ask(false, false); return true; }
            if (!CanTake) return false;
            Ask(true, false);
            return true;
        }

        void Ask(bool hold, bool fast)
        {
            askedFast = fast;
            Session.ToHost(new HelmMsg { Hold = hold, Fast = fast }, true);
        }

        void Update()
        {
            if (Steering != -1 || !Works) nobodySince = Time.time;
            if (!Mine || Player == null) return;
            if (!AtIt(ReachM + 0.2f) || Carry.Held != null) { Ask(false, false); return; }
            bool fast = Player.InputEnabled ? Input.GetKey(KeyCode.LeftShift) : WantFast;
            if (fast != askedFast) Ask(true, fast);
        }

        // ---- host -----------------------------------------------------------------------------------

        void HostOnAsk(int sender, HelmMsg m)
        {
            if (!Session.IsHost) return;
            if (!m.Hold) { if (Steering == sender) HostSet(-1, false); return; }
            if (!Works || !MayHold(sender)) return;
            if (Steering != sender) Grabs++;
            HostSet(sender, m.Fast);
        }

        bool MayHold(int id) =>
            Players.TryGetLastState(id, out Vector3 at, out _, out bool swimming) && !swimming && !Dinghy.Below(at)
            && PunchRules.FlatDistance(at, Boat.Current.Wheel) <= HostReachM && (Vitals == null || !Vitals.IsOutCold(id));

        void HostSet(int player, bool fast)
        {
            if (player == Steering && fast == Fast) return;
            Apply(player, fast);
            Session.ToAll(new HelmStateMsg { Player = player, Fast = fast }, true);
        }

        void FixedUpdate()
        {
            if (Session == null || !Session.InSession || !Session.IsHost || Steering == -1) return;
            if (!Works || !MayHold(Steering)) HostSet(-1, false);
        }

        void Apply(int player, bool fast)
        {
            Steering = player;
            Fast = player != -1 && fast;
        }

        void OnGUI()
        {
            if (Player == null || !Player.ShowHud || Player.Frozen || Player.OutCold || !Works || (Player.Rig != null && Player.Rig.Outside.HasValue)) return;
            string s = Mine ? Copy.WheelMine : CanTake ? (Steering == -1 ? Copy.WheelTake : Copy.WheelSteal) : "";
            Ui.Begin();
            if (s != "") Ui.Text(new Rect(0f, Screen.height * 0.67f, Screen.width, Ui.S(34f)), s, Ui.HudMidCentre);
            if (Time.time - nobodySince > NoticeAfter) Ui.Text(new Rect(0f, Ui.S(186f), Screen.width, Ui.S(34f)), Copy.WheelNobody, Ui.HudWarnCentre);
        }
    }
}
