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
    // prop), then applies it: a Nibbler lying free is knocked away and dazed (Nibbler.HostPunched), any other prop lying free is
    // shoved, and anything held, jammed, stowed, floating or hooking is left alone (a miss). It tells every window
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
        readonly List<NetProp> candidates = new List<NetProp>();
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
            if (player.Swimming || player.Ashore || player.Frozen) return false;
            if (!PunchRules.Ready(Time.time, lastPunchAt)) return false;
            lastPunchAt = Time.time;
            Thrown++;
            Aim(out PunchTarget kind, out int id, out Vector3 at);
            Session.ToHost(new PunchMsg { Kind = (byte)kind, Target = id }, true);
            Swung?.Invoke(Session.LocalId, kind, id, at);
            return true;
        }

        // What a punch thrown now would land on: true for a prop (its id and position), false for Nothing (id -1, at the end of
        // the reach along the look). Only loose props lying free are candidates; reach is along the deck from the body, the
        // cone from the eye.
        public bool Aim(out PunchTarget kind, out int id, out Vector3 at)
        {
            points.Clear();
            candidates.Clear();
            if (Props != null)
            {
                NetProp mine = Props.HeldByLocal;
                foreach (var p in Props.All)
                {
                    if (p == null || p == mine || p.Mode != PropMode.Free || p.Holder != -1) continue;
                    points.Add(p.transform.position);
                    candidates.Add(p);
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
            kind = PunchTarget.Prop;
            id = candidates[i].Id;
            at = points[i];
            return true;
        }

        // ---- host --------------------------------------------------------------------------------

        void HostOnPunch(int sender, PunchMsg m)
        {
            if (Players == null || Props == null || !Players.TryGetLastState(sender, out Vector3 body, out float yaw, out bool swimming))
            {
                HostRefused++;   // no known position: refused
                return;
            }
            // Only props for now (an arm id is not a prop id, so it counts as Nothing until the arm exists).
            NetProp target = m.Kind == (byte)PunchTarget.Prop ? Props.ById(m.Target) : null;
            float distance = target != null ? PunchRules.FlatDistance(body, target.Body.position) : 0f;
            bool handsEmpty = Props.HeldBy(sender) == null;
            float since = lastAccepted.TryGetValue(sender, out float last) ? Time.time - last : float.PositiveInfinity;
            if (!PunchRules.HostAccepts(handsEmpty, swimming, false /* stage 2: out cold */, since, distance))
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
            else at = body + Vector3.up * CameraRig.EyeHeight + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * PunchRules.ReachM;
            Session.ToAll(new PunchedMsg { Player = sender, Kind = (byte)landed, Target = landed == PunchTarget.Nothing ? -1 : target.Id, At = at }, true);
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
