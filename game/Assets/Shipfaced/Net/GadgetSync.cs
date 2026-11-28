using System;
using System.Collections.Generic;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Net
{
    // Every player's one gadget slot, beside PlayerSync on the Net object. The host owns the slots.
    //   stow      a player holding a prop with a GadgetItem, and with an empty slot, asks (GadgetRequestMsg, Stow): the host
    //             takes it out of their hands (PropSync.HostTakeFromHolder), makes it Stowed (no collider, held by nobody,
    //             kinematic, skipped by the sea) and fills the slot.
    //   take out  a player with a gadget stowed, empty hands and not swimming asks (Stow false): the host puts the prop at the
    //             player's hand, Free, and gives it to them (PropSync.HostGive). If HostGive says no it stays stowed. The
    //             asking window counts it held from the request (PropSync.ExpectGrant), as for a hand at the rail.
    //   state     GadgetStateMsg, reliable, to all on every change and when a player joins. A window shows what it says.
    // Every window places each stowed prop on its owner's back (PlayerSync.AvatarOf) each LateUpdate; on the owner's own
    // window its renderers are off. A player who leaves (host): their stowed prop becomes Free where it is. A scene reset in
    // a session (Sail Again) empties every slot (FloaterSync sets the props Free; PropSync puts them back at their spawns);
    // so does the session ending.
    public sealed class GadgetSync : MonoBehaviour
    {
        public const int MaxEntries = 16;
        // The middle of the back, above the feet, and how far behind it a stowed gadget rides (world metres).
        public const float BackHeightM = 1.1f, BackOffsetM = 0.25f;
        // The pole stands up the back (its point end up), leaning this far toward the right shoulder, clear of a big head.
        const float BackSlantDeg = 40f;

        public static GadgetSync Instance { get; private set; }

        // A player's slot changed in this window: the player and what the slot holds now.
        public event Action<int, GadgetKind> Changed;

        readonly Dictionary<int, NetProp> slots = new Dictionary<int, NetProp>();   // player id -> the prop stowed there
        readonly List<int> scratch = new List<int>();
        readonly Dictionary<NetProp, Renderer[]> hidden = new Dictionary<NetProp, Renderer[]>();   // this window turned these off
        readonly List<NetProp> hiddenScratch = new List<NetProp>();
        NetSession session;
        PropSync props;
        FloaterSync floaters;
        PlayerSync players;
        int lastLocal = -1;   // the local id of the latest session (LocalId is -1 once it has ended)

        void Awake()
        {
            Instance = this;
            session = GetComponent<NetSession>();
            props = GetComponent<PropSync>();
            floaters = GetComponent<FloaterSync>();
            players = GetComponent<PlayerSync>();
            session.OnHost<GadgetRequestMsg>(HostOnRequest);
            session.OnClient<GadgetStateMsg>(ClientOnState);
            session.PlayerJoined += id => { if (session.IsHost) Send(); };
            session.PlayerLeft += HostOnPlayerLeft;
            // In a session only: the session ending is SessionEnded's (PropSync resets the scene then too).
            props.ScenePropsReset += () =>
            {
                if (!session.InSession) return;
                ClearAll();
                if (session.IsHost) Send();
            };
            session.SessionEnded += _ => ClearAll();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public GadgetKind Of(int player)
        {
            NetProp p = PropOf(player);
            return p != null && p.Gadget != null ? p.Gadget.Kind : GadgetKind.None;
        }

        public GadgetKind Local => Of(session.InSession ? session.LocalId : lastLocal);

        // The prop stowed in this player's slot, or null.
        public NetProp PropOf(int player) => slots.TryGetValue(player, out var p) && p != null ? p : null;

        // This window's player: stow what it holds. The host decides whether it may.
        public void RequestStow()
        {
            if (!session.InSession) return;
            session.ToHost(new GadgetRequestMsg { Stow = true }, true);
        }

        // This window's player: take its gadget into its hands. Nothing is asked while this window holds something.
        public void RequestTakeOut()
        {
            NetProp p = PropOf(session.LocalId);
            if (!session.InSession || p == null || props.HeldByLocal != null) return;
            if (session.IsHost)
            {
                session.ToHost(new GadgetRequestMsg { Stow = false }, true);   // decided right here
                props.ExpectGrant(p);
                return;
            }
            props.ExpectGrant(p);
            session.ToHost(new GadgetRequestMsg { Stow = false }, true);
        }

        // ---- host --------------------------------------------------------------------------------

        void HostOnRequest(int sender, GadgetRequestMsg m)
        {
            if (!session.IsHost) return;
            if (m.Stow) HostStow(sender); else HostTakeOut(sender);
        }

        void HostStow(int player)
        {
            if (PropOf(player) != null) return;
            NetProp p = props.HeldBy(player);
            if (p == null || p.Gadget == null || p.Mode != PropMode.Free) return;
            props.HostTakeFromHolder(p);
            if (!p.Body.isKinematic) { p.Body.linearVelocity = Vector3.zero; p.Body.angularVelocity = Vector3.zero; }
            PropSync.SetKinematic(p, true);
            floaters.SetMode(p, PropMode.Stowed);
            Set(player, p);
            Send();
        }

        void HostTakeOut(int player)
        {
            NetProp p = PropOf(player);
            if (p == null || props.HeldBy(player) != null) return;
            if (players == null || !players.TryGetLastPose(player, out _, out Vector3 hand)) return;
            if (players.TryGetLastState(player, out _, out float yaw, out bool swimming) && swimming) return;
            Vector3 was = p.Body.position;
            Quaternion wasRot = p.Body.rotation;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            floaters.SetMode(p, PropMode.Free);
            PropSync.SetKinematic(p, false);
            p.Body.position = hand;
            p.Body.rotation = rot;
            p.transform.SetPositionAndRotation(hand, rot);
            p.Body.linearVelocity = Vector3.zero;
            p.Body.angularVelocity = Vector3.zero;
            if (!props.HostGive(p, player))
            {
                PropSync.SetKinematic(p, true);
                floaters.SetMode(p, PropMode.Stowed);
                p.Body.position = was;
                p.Body.rotation = wasRot;
                p.transform.SetPositionAndRotation(was, wasRot);
                return;
            }
            Set(player, null);
            Send();
        }

        // A leaver's stowed prop drops where it is now (its own position: the leaver's last state may already be gone).
        void HostOnPlayerLeft(int id)
        {
            if (!session.IsHost) return;
            NetProp p = PropOf(id);
            if (!slots.ContainsKey(id)) return;
            Set(id, null);
            if (p != null && p.Mode == PropMode.Stowed)
            {
                floaters.SetMode(p, PropMode.Free);
                PropSync.SetKinematic(p, false);
                p.Body.linearVelocity = Vector3.zero;
                p.Body.angularVelocity = Vector3.zero;
            }
            Send();
        }

        void Send()
        {
            int n = slots.Count;
            var m = new GadgetStateMsg { Players = new int[n], Props = new int[n] };
            int i = 0;
            foreach (var kv in slots)
            {
                m.Players[i] = kv.Key;
                m.Props[i] = kv.Value != null ? kv.Value.Id : -1;
                i++;
            }
            session.ToAll(m, true);
        }

        // ---- client ------------------------------------------------------------------------------

        void ClientOnState(GadgetStateMsg m)
        {
            if (session.IsHost) return;   // the host hears its own broadcast too
            if (m.Players == null || m.Props == null || m.Players.Length != m.Props.Length || m.Players.Length > MaxEntries) return;
            scratch.Clear();
            foreach (var kv in slots) scratch.Add(kv.Key);
            foreach (int player in scratch)
                if (Array.IndexOf(m.Players, player) < 0) Set(player, null);
            for (int i = 0; i < m.Players.Length; i++) Set(m.Players[i], props.ById(m.Props[i]));
        }

        // ---- both --------------------------------------------------------------------------------

        void Set(int player, NetProp p)
        {
            GadgetKind before = Of(player);
            NetProp had = PropOf(player);
            if (p == null) slots.Remove(player); else slots[player] = p;
            if (had != p || before != Of(player)) Changed?.Invoke(player, Of(player));
        }

        void ClearAll()
        {
            scratch.Clear();
            foreach (var kv in slots) scratch.Add(kv.Key);
            foreach (int player in scratch) Set(player, null);
            ShowAllBut(null);
        }

        // Every stowed prop on its owner's back; on the owner's own window, not drawn.
        void LateUpdate()
        {
            if (session.InSession) lastLocal = session.LocalId;
            NetProp mine = session.InSession ? PropOf(session.LocalId) : null;
            ShowAllBut(mine);
            if (!session.InSession) return;
            foreach (var kv in slots)
            {
                NetProp p = kv.Value;
                if (p == null || (session.IsHost && p.Mode != PropMode.Stowed)) continue;   // a client places it before its mode arrives
                if (TryBack(kv.Key, out Vector3 at, out Quaternion rot))
                {
                    p.Body.position = at;
                    p.Body.rotation = rot;
                    p.transform.SetPositionAndRotation(at, rot);
                }
            }
            if (mine != null) Hide(mine);
        }

        // Where a player's stowed gadget rides: BackHeightM above the feet and BackOffsetM behind the body's upright axis, the
        // pole slanted across the back.
        bool TryBack(int player, out Vector3 at, out Quaternion rot)
        {
            Transform body = players != null ? players.AvatarOf(player) : null;
            if (body == null) { at = Vector3.zero; rot = Quaternion.identity; return false; }
            // The local body stands on its feet; a remote avatar is a capsule centred PlayerSync.BodyHalfHeight above them.
            Vector3 feet = player == session.LocalId ? body.position : body.position - Vector3.up * PlayerSync.BodyHalfHeight;
            Vector3 fwd = new Vector3(body.forward.x, 0f, body.forward.z);
            float yaw = fwd.sqrMagnitude > 1e-6f ? Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg : 0f;
            Quaternion facing = Quaternion.Euler(0f, yaw, 0f);
            at = feet + Vector3.up * BackHeightM - facing * Vector3.forward * BackOffsetM;
            rot = facing * Quaternion.Euler(0f, 0f, -BackSlantDeg) * Quaternion.Euler(-90f, 0f, 0f);
            return true;
        }

        void Hide(NetProp p)
        {
            if (hidden.ContainsKey(p)) return;
            var on = new List<Renderer>();
            foreach (var r in p.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; on.Add(r); }
            hidden[p] = on.ToArray();
        }

        // Turns back on what Hide turned off, for every prop but `keep`.
        void ShowAllBut(NetProp keep)
        {
            if (hidden.Count == 0 || (hidden.Count == 1 && keep != null && hidden.ContainsKey(keep))) return;
            hiddenScratch.Clear();
            foreach (var kv in hidden) if (kv.Key != keep) hiddenScratch.Add(kv.Key);
            foreach (var p in hiddenScratch)
            {
                foreach (var r in hidden[p]) if (r != null) r.enabled = true;
                hidden.Remove(p);
            }
        }
    }
}
