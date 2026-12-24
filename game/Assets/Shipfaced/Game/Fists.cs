using System;
using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // The punch (design 5.1). F with empty hands, on deck, once every PunchRules.GapSeconds. The puncher's own window picks what
    // it lands on (Aim: the nearest loose prop lying free within PunchRules.ReachM along the deck and PunchRules.ConeDeg of the
    // look; a crew member is never a candidate) and tells the host (PunchMsg). The host refuses only what cannot be true by its
    // own records (PunchRules.HostAccepts: hands, swimming, the gap with its slack, the distance from the puncher's body to the
    // prop or to the arm's nearest punch point), then applies it: a Nibbler lying free is knocked away and dazed
    // (Nibbler.HostPunched), any other prop lying free is shoved, an arm loses a point (ArmCrew.HostPunch; one that cannot be
    // punched now is a miss), and anything held, jammed, stowed, floating or hooking is left alone (a miss). It tells every window
    // (PunchedMsg), and each raises Swung once per punch: the puncher's own window at once from its own pick, the others when the
    // host's message arrives. How the punch looks and sounds hangs off Swung (not here).
    [DefaultExecutionOrder(20)]
    [RequireComponent(typeof(PlayerController))]
    public sealed class Fists : MonoBehaviour
    {
        public const KeyCode PunchKey = KeyCode.F;

        public static Fists Local { get; private set; }

        internal NetSession Session;
        internal PropSync Props;
        internal PlayerSync Players;
        internal Carry Carry;
        internal NibblerCrew Nibblers;                 // null in the netlab scene
        internal ArmCrew Arms;                         // null in the netlab scene
        internal CrewVitals Vitals;                    // null in the netlab scene; the host refuses an out-cold puncher

        public int Thrown { get; private set; }        // punches this window has thrown
        public int HostAccepted { get; private set; }  // host
        public int HostRefused { get; private set; }   // host

        // Every window, once per punch: at once in the puncher's own window (from its own pick), and in every other window when
        // the host's PunchedMsg arrives. (player, what it landed on, its id, where)
        public event Action<int, PunchTarget, int, Vector3> Swung;

        PlayerController player;
        float lastPunchAt = float.NegativeInfinity;
        // Aim's candidates, made once and reused.
        readonly List<Vector3> points = new List<Vector3>();
        readonly List<NetProp> candidates = new List<NetProp>();   // the props, first in points
        readonly List<int> armOf = new List<int>();                // after them, each arm punch point's arm id
        // Host: Time.time of each player's last accepted punch.
        readonly Dictionary<int, float> lastAccepted = new Dictionary<int, float>();

        void Awake()
        {
            player = GetComponent<PlayerController>();
            Local = this;
        }

        void Start()
        {
            if (Session == null) return;
            Session.OnHost<PunchMsg>(HostOnPunch);
            Session.OnClient<PunchedMsg>(OnPunched);
            Session.PlayerLeft += id => lastAccepted.Remove(id);
            Session.SessionEnded += _ => lastAccepted.Clear();
        }

        void OnDestroy()
        {
            if (Local == this) Local = null;
        }

        void Update()
        {
            if (!player.InputEnabled || Cursor.lockState != CursorLockMode.Locked || player.CursorJustLocked) return;
            if (Input.GetKeyDown(PunchKey)) TryPunch();
        }

        // The F key and scenarios: true when a punch was thrown and sent.
        public bool TryPunch()
        {
            if (Session == null || !Session.InSession) return false;
            if (Carry != null && Carry.Held != null) return false;   // with something in your hands F does nothing
            if (player.Swimming || player.Ashore || player.Frozen || player.OutCold) return false;
            if (!PunchRules.Ready(Time.time, lastPunchAt)) return false;
            lastPunchAt = Time.time;
            Thrown++;
            Aim(out PunchTarget kind, out int id, out Vector3 at);
            Session.ToHost(new PunchMsg { Kind = (byte)kind, Target = id }, true);
            Swung?.Invoke(Session.LocalId, kind, id, at);
            return true;
        }

        // What a punch thrown now would land on: true for a prop (its id and position) or an arm (its id and the punch point),
        // false for Nothing (id -1, at the end of the reach along the look). The candidates are loose props lying free and the
        // four punch points of each arm that can be punched now, wherever the puncher stands (the plan's rule that offered an
        // arm only to a puncher inside its sweep was reversed after the whole-branch review); reach is along the deck from the
        // body, the cone from the eye, and the nearest wins.
        public bool Aim(out PunchTarget kind, out int id, out Vector3 at)
        {
            points.Clear();
            candidates.Clear();
            armOf.Clear();
            if (Props != null)
            {
                NetProp mine = Props.HeldByLocal;
                var all = Props.All;
                for (int k = 0; k < all.Count; k++)
                {
                    NetProp p = all[k];
                    if (p == null || p == mine || p.Mode != PropMode.Free || p.Holder != -1 || !Dinghy.SameLevel(p.transform.position, player.transform.position)) continue;
                    points.Add(p.transform.position);
                    candidates.Add(p);
                }
            }
            if (Arms != null && !Dinghy.Below(player.transform.position))   // nobody punches it through the deck
            {
                var arms = Arms.All;
                for (int k = 0; k < arms.Count; k++)
                {
                    ArmCrew.Arm a = arms[k];
                    if (!Arms.Punchable(a)) continue;
                    for (int j = 0; j < ArmRules.PunchPointCount; j++)
                    {
                        points.Add(ArmRules.PunchPoint(a.Place, j));
                        armOf.Add(a.Id);
                    }
                }
            }
            Vector3 eye = player.Eye, look = player.LookDirection;
            int i = PunchRules.Pick(eye, look, points);
            if (i < 0)
            {
                kind = PunchTarget.Nothing;
                id = -1;
                at = eye + look * PunchRules.ReachM;
                return false;
            }
            at = points[i];
            if (i >= candidates.Count)
            {
                kind = PunchTarget.Arm;
                id = armOf[i - candidates.Count];
                return true;
            }
            kind = PunchTarget.Prop;
            id = candidates[i].Id;
            return true;
        }

        // The punch point of an arm at `place` nearest `body` along the deck, and that distance.
        static float NearestPunchPoint(int place, Vector3 body, out Vector3 nearest)
        {
            float best = float.MaxValue;
            nearest = ArmRules.PunchPoint(place, 0);
            for (int j = 0; j < ArmRules.PunchPointCount; j++)
            {
                Vector3 p = ArmRules.PunchPoint(place, j);
                float d = PunchRules.FlatDistance(body, p);
                if (d < best) { best = d; nearest = p; }
            }
            return best;
        }

        // ---- host --------------------------------------------------------------------------------

        void HostOnPunch(int sender, PunchMsg m)
        {
            if (Players == null || Props == null || !Players.TryGetLastState(sender, out Vector3 body, out float yaw, out bool swimming))
            {
                HostRefused++;   // no known position: refused
                return;
            }
            NetProp target = m.Kind == (byte)PunchTarget.Prop ? Props.ById(m.Target) : null;
            ArmCrew.Arm arm = m.Kind == (byte)PunchTarget.Arm && Arms != null ? Arms.ById(m.Target) : null;
            Vector3 armPoint = Vector3.zero;
            // Along the deck from the sender's body to the prop, or to the nearest of the arm's punch points.
            float distance = target != null ? PunchRules.FlatDistance(body, target.Body.position)
                : arm != null ? NearestPunchPoint(arm.Place, body, out armPoint) : 0f;
            bool handsEmpty = Props.HeldBy(sender) == null;
            float since = lastAccepted.TryGetValue(sender, out float last) ? Time.time - last : float.PositiveInfinity;
            bool outCold = Vitals != null && Vitals.IsOutCold(sender);
            if (!PunchRules.HostAccepts(handsEmpty, swimming, outCold, since, distance))
            {
                HostRefused++;
                return;
            }
            lastAccepted[sender] = Time.time;   // a miss uses up the gap too
            HostAccepted++;

            PunchTarget landed = PunchTarget.Nothing;
            Vector3 at;
            if (target != null)
            {
                at = target.Body.position;
                if (target.Mode == PropMode.Free && target.Holder == -1)
                {
                    if (NibblerCrew.IsNibblerId(target.Id))
                    {
                        Nibbler n = Nibblers != null ? Nibblers.ById(target.Id) : null;
                        if (n != null)
                        {
                            n.HostPunched(PunchRules.Shove(body, at, PunchRules.NibblerKnockSpeed, PunchRules.NibblerKnockUp));
                            landed = PunchTarget.Prop;
                        }
                    }
                    else if (!target.Body.isKinematic)
                    {
                        target.Body.linearVelocity = PunchRules.Shove(body, at, PunchRules.ShoveSpeed, PunchRules.ShoveUp);
                        landed = PunchTarget.Prop;
                    }
                }
            }
            else if (arm != null && Arms.HostPunch(arm.Id))
            {
                landed = PunchTarget.Arm;
                at = armPoint;   // the flash sits on the arm (FistView falls back to this point: an arm is no prop)
            }
            else at = body + Vector3.up * CameraRig.EyeHeight + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * PunchRules.ReachM;
            int hit = landed == PunchTarget.Prop ? target.Id : landed == PunchTarget.Arm ? arm.Id : -1;
            Session.ToAll(new PunchedMsg { Player = sender, Kind = (byte)landed, Target = hit, At = at }, true);
        }

        // ---- every window ------------------------------------------------------------------------

        void OnPunched(PunchedMsg m)
        {
            if (m.Player == Session.LocalId) return;   // its own window already raised it
            PunchTarget kind = m.Kind <= (byte)PunchTarget.Arm ? (PunchTarget)m.Kind : PunchTarget.Nothing;
            Swung?.Invoke(m.Player, kind, m.Target, m.At);
        }
    }
}
