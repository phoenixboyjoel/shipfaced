using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // Off their feet, in every window, for a person playing (Pressure.On): whoever the arm, a rock or the harbor throws goes head
    // over heels, and when it is this window's own player the camera steps out for a second to show it. Nothing here is sent or
    // decides anything: the throw itself is the host's knock (PlayerSync.HostKnock), or the window's own for a rock and the harbor.
    [DefaultExecutionOrder(95)]   // after the sailors are drawn, before the camera
    public sealed class Tumble : MonoBehaviour
    {
        const float RollSeconds = 1.0f, LongRollSeconds = 2.1f, ViewSeconds = 1.35f, KeepViewSeconds = 0.25f, HelplessSeconds = 0.85f;
        const float HardFlat = 4.2f, HardUp = 1.8f;                          // a knock at least this hard
        const float OffM = 3.4f, UpM = 1.7f, BelowOffM = 1.9f, BelowUpM = 0.35f, BodyUpM = 0.85f;
        const float SailClearZ = 2.3f;                                       // the mast and its sail stand forward of this
        const float MovedOnM = 9f;                                           // a teleport: no use watching that

        public static Tumble Instance { get; private set; }

        internal NetSession Session;
        internal PlayerSync Players;
        internal PlayerController Player;
        internal CameraRig Rig;
        internal ArmCrew Arms;

        struct Roll { public float At, Seconds; public Vector3 Axis; public float Degrees; }
        readonly Dictionary<int, Roll> rolls = new Dictionary<int, Roll>();
        readonly List<int> over = new List<int>();
        float mineUntil = float.NegativeInfinity, helplessUntil = float.NegativeInfinity;
        Vector3 eye, at, watched;
        bool showing, leaving, turned;

        // This window's own player is being shown from outside.
        public bool Mine => Time.time < mineUntil;
        public int Throws { get; private set; }        // every window: times its own player was shown thrown

        void Awake() => Instance = this;

        void Start()
        {
            Player.KnockApplied += OnKnock;
            if (Arms != null) Arms.Landed += OnLanded;
        }

        void OnDestroy()
        {
            if (Player != null) Player.KnockApplied -= OnKnock;
            if (Arms != null) Arms.Landed -= OnLanded;
            if (Instance == this) Instance = null;
        }

        static bool Counts => Pressure.On && SimSync.Instance != null;

        // The feet of any player, as this window draws them.
        bool Feet(int id, out Vector3 feet)
        {
            feet = Player.transform.position;
            if (id == Session.LocalId) return true;
            Transform a = Players.AvatarOf(id);
            if (a == null) return false;
            feet = a.position + Vector3.down * BodyUpM;
            return true;
        }

        void OnKnock(Vector3 v)
        {
            if (!Counts || Player.Ashore || (new Vector2(v.x, v.z).magnitude < HardFlat && v.y < HardUp)) return;
            Throw(Session.LocalId, v, Harbor.Instance != null && Harbor.Instance.Watching);
        }

        // The arm's landings, for the others: the host's knock is only heard by the one it throws.
        void OnLanded(ArmCrew.Arm arm, ArmEventKind kind)
        {
            if (!Counts || kind == ArmEventKind.Squeeze) return;
            foreach (int id in Session.PlayerIds)
            {
                if (id == Session.LocalId || Players.IsSwimming(id) || !Feet(id, out Vector3 feet)) continue;
                if (kind == ArmEventKind.Slam ? !ArmRules.InSlamStrip(arm.Place, feet) : !ArmRules.InSweep(arm.Place, feet)) continue;
                Throw(id, kind == ArmEventKind.Slam ? ArmRules.SlamThrow(arm.Place, feet) : ArmRules.SweepThrow(arm.Place, feet));
            }
        }

        // Everyone else on the highest deck goes over that way; this window's own player goes by its own knock.
        public void ThrowEverybody(Vector3 way, bool far = false)
        {
            if (!Counts) return;
            foreach (int id in Session.PlayerIds)
                if (id != Session.LocalId && !Players.IsSwimming(id) && Feet(id, out Vector3 feet) && !Dinghy.Below(feet)) Throw(id, way, far);
        }

        internal void ThrowOne(int id, Vector3 way) { if (Counts && id != Session.LocalId) Throw(id, way); }

        void Throw(int id, Vector3 way, bool far = false)
        {
            Vector3 flat = new Vector3(way.x, 0f, way.z);
            Vector3 axis = flat.sqrMagnitude > 0.01f ? Vector3.Cross(Vector3.up, flat.normalized) : Vector3.right;
            rolls[id] = new Roll { At = Time.time, Seconds = far ? LongRollSeconds : RollSeconds, Axis = axis, Degrees = far ? 1080f : Random.value < 0.35f ? 720f : 360f };
            if (Sailors.Instance != null) Sailors.Instance.Shot(id, "Hit_Chest");
            if (id != Session.LocalId) return;
            Throws++;
            helplessUntil = Time.time + HelplessSeconds;
            Watch(flat, ViewSeconds);
        }

        // Steps out to the side of it, on the boat's side, a little above.
        void Watch(Vector3 way, float seconds)
        {
            Vector3 body = Player.transform.position + Vector3.up * BodyUpM;
            if (!Mine)
            {
                bool below = Dinghy.Below(Player.transform.position);
                Vector3 side = way.sqrMagnitude > 0.01f ? Vector3.Cross(Vector3.up, way.normalized) : Quaternion.Euler(0f, Player.Yaw, 0f) * Vector3.right;
                if (Vector3.Dot(side, new Vector3(-body.x, 0f, -body.z)) < 0f) side = -side;
                eye = body + side * (below ? BelowOffM : OffM) + Vector3.up * (below ? BelowUpM : UpM) - way.normalized * 0.8f;
                if (below)
                {
                    eye.x = Mathf.Clamp(eye.x, 0.4f - Dinghy.HalfBeam, Dinghy.HalfBeam - 0.4f);
                    eye.z = Mathf.Clamp(eye.z, 0.4f - Dinghy.HalfLength, Dinghy.HalfLength - 0.4f);
                    eye.y = Mathf.Min(eye.y, Dinghy.DeckY - 0.4f);
                }
                else if (Dinghy.HasHold && body.z < SailClearZ) eye.z = Mathf.Min(eye.z, SailClearZ);
                at = watched = body;
            }
            mineUntil = Mathf.Max(mineUntil, Time.time + seconds);
        }

        void LateUpdate()
        {
            if (Player == null || Rig == null) return;
            bool aboard = Counts && Session.InSession && !Player.Ashore;
            if (!aboard) { rolls.Clear(); mineUntil = helplessUntil = float.NegativeInfinity; }
            bool cold = aboard && Player.OutCold;
            // Out cold, or up in the arm's grip: from outside for as long as it lasts, there is nothing to see from in there.
            bool up = aboard && Snatch.Instance != null && Snatch.Instance.Mine;
            if (cold || up) Watch(Vector3.zero, KeepViewSeconds);
            Player.Thrown = up || Time.time < helplessUntil;
            Turn();
            bool harbor = Harbor.Instance != null && Harbor.Instance.Watching;
            Vector3 body = Player.transform.position + Vector3.up * BodyUpM;
            if (Mine && (body - watched).magnitude > MovedOnM) mineUntil = float.NegativeInfinity;
            watched = body;
            if (harbor) { showing = leaving = false; return; }   // that view is its own
            // The sailor changes between seen and seen through by the next frame (SailorRig.Step), so the camera cuts one frame later.
            if (Mine && !showing)
            {
                if (Sailors.Instance != null) Sailors.Instance.ShowLocal(true);
                showing = true;
                leaving = false;
            }
            else if (Mine)
            {
                at = Vector3.Lerp(at, body, 1f - Mathf.Exp(-9f * Time.deltaTime));
                Rig.Outside = (eye, at);
            }
            else if (showing)
            {
                showing = false;
                leaving = true;
                if (Sailors.Instance != null) Sailors.Instance.ShowLocal(false);
            }
            else if (leaving)
            {
                leaving = false;
                Rig.Outside = null;
            }
        }

        // The remote bodies are set straight again by PlayerSync every frame, so each frame's turn is on top of that; the local
        // sailor hangs under this player's own body and is put back when it is done.
        void Turn()
        {
            Transform mine = Sailors.Instance != null ? Sailors.Instance.LocalSailor : null;
            over.Clear();
            bool myTurn = false;
            foreach (var kv in rolls)
            {
                float u = (Time.time - kv.Value.At) / kv.Value.Seconds;
                if (u >= 1f) { over.Add(kv.Key); continue; }
                Quaternion turn = Quaternion.AngleAxis(kv.Value.Degrees * (1f - (1f - u) * (1f - u)), kv.Value.Axis);
                bool own = kv.Key == Session.LocalId;
                Transform a = own ? mine : Players.AvatarOf(kv.Key);
                if (a == null) continue;
                Quaternion upright = own ? a.parent.rotation : a.rotation;
                a.rotation = turn * upright;
                myTurn |= own;
            }
            if (!myTurn && turned && mine != null) mine.localRotation = Quaternion.identity;
            turned = myTurn;
            foreach (int id in over) rolls.Remove(id);
        }
    }
}
