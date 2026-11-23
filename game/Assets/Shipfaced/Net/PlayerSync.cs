using System;
using System.Collections.Generic;
using UnityEngine;

namespace Shipfaced.Net
{
    // Players see each other. Each player sends its own pose to the host at 30 Hz; the host relays every
    // player's pose to everyone at 30 Hz. Remote players show as capsules, with a hand sphere while holding.
    public sealed class PlayerSync : MonoBehaviour
    {
        const float BodyHalfHeight = 0.85f;
        const float FollowRate = 18f;

        public Transform LocalBody;
        public Func<Vector3> LocalHand;

        sealed class Avatar { public Transform Body, Hand; public PlayerStateMsg Target; }

        readonly Dictionary<int, PlayerStateMsg> relay = new Dictionary<int, PlayerStateMsg>();   // host: what each player sent
        readonly List<PlayerStateMsg> relayOut = new List<PlayerStateMsg>();
        readonly Dictionary<int, PlayerStateMsg> seen = new Dictionary<int, PlayerStateMsg>();    // everyone: latest relayed pose
        readonly Dictionary<int, Avatar> avatars = new Dictionary<int, Avatar>();
        NetSession session;
        PropSync props;
        Material avatarMat, handMat;
        int tick;

        void Awake()
        {
            session = GetComponent<NetSession>();
            props = GetComponent<PropSync>();
            avatarMat = Resources.Load<Material>("Mats/Avatar");
            handMat = Resources.Load<Material>("Mats/Marker");
            session.OnHost<PlayerStateMsg>(HostOnState);
            session.OnClient<PlayerStateMsg>(OnState);
            session.PlayerLeft += Remove;
            session.SessionEnded += _ => Clear();
        }

        // The local body for the local id, a remote player's capsule, or null for an unknown id.
        public Transform AvatarOf(int id)
        {
            if (id == session.LocalId && session.InSession) return LocalBody;
            return avatars.TryGetValue(id, out var a) ? a.Body : null;
        }

        // Host: a player's last known body and hand position (the host's own from LocalBody). False if none yet.
        internal bool TryGetLastPose(int id, out Vector3 bodyPos, out Vector3 hand)
        {
            if (session.IsHost && id == NetSession.HostId && LocalBody != null)
            {
                bodyPos = LocalBody.position;
                hand = LocalHand != null ? LocalHand() : bodyPos;
                return true;
            }
            if (relay.TryGetValue(id, out var m)) { bodyPos = m.Pos; hand = m.Hand; return true; }
            bodyPos = hand = Vector3.zero;
            return false;
        }

        void HostOnState(int id, PlayerStateMsg m)
        {
            if (!PeerInput.IsFinite(m.Pos) || !PeerInput.IsFinite(m.Hand) || !PeerInput.IsFinite(m.Yaw)) return;
            m.Id = id;
            relay[id] = m;
        }

        // The prop id a player says it holds, -1 for none or unknown.
        public int HeldPropOf(int id)
        {
            if (id == session.LocalId) return props != null && props.HeldByLocal != null ? props.HeldByLocal.Id : -1;
            return seen.TryGetValue(id, out var m) ? m.HeldProp : -1;
        }

        void FixedUpdate()
        {
            if (!session.InSession || LocalBody == null) return;
            if ((++tick & 1) != 0) return; // 30 Hz at the 60 Hz physics step
            var me = new PlayerStateMsg
            {
                Id = session.LocalId,
                Pos = LocalBody.position,
                Yaw = LocalBody.eulerAngles.y,
                Hand = LocalHand != null ? LocalHand() : LocalBody.position,
                HeldProp = HeldPropOf(session.LocalId),
            };
            if (!session.IsHost) { session.ToHost(me, false); return; }
            relay[NetSession.HostId] = me;
            relayOut.Clear();
            relayOut.AddRange(relay.Values);
            foreach (var m in relayOut) session.ToAll(m, false);
        }

        void OnState(PlayerStateMsg m)
        {
            if (m.Id == session.LocalId || !session.InSession) return;
            if (!IsPlayer(m.Id)) return; // a late pose from someone who already left
            seen[m.Id] = m;
            if (!avatars.TryGetValue(m.Id, out var a))
            {
                a = MakeAvatar(m.Id);
                a.Body.position = m.Pos + Vector3.up * BodyHalfHeight;
                a.Hand.position = m.Hand;
                avatars[m.Id] = a;
            }
            a.Target = m;
        }

        bool IsPlayer(int id)
        {
            foreach (int p in session.PlayerIds) if (p == id) return true;
            return false;
        }

        Avatar MakeAvatar(int id)
        {
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Avatar" + id;
            Destroy(body.GetComponent<Collider>());
            body.transform.localScale = new Vector3(0.6f, BodyHalfHeight, 0.6f);
            if (avatarMat != null) body.GetComponent<Renderer>().sharedMaterial = avatarMat;
            var hand = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            hand.name = "Hand" + id;
            Destroy(hand.GetComponent<Collider>());
            hand.transform.localScale = Vector3.one * 0.18f;
            if (handMat != null) hand.GetComponent<Renderer>().sharedMaterial = handMat;
            hand.SetActive(false);
            return new Avatar { Body = body.transform, Hand = hand.transform };
        }

        void Update()
        {
            float k = 1f - Mathf.Exp(-FollowRate * Time.deltaTime);
            foreach (var a in avatars.Values)
            {
                a.Body.position = Vector3.Lerp(a.Body.position, a.Target.Pos + Vector3.up * BodyHalfHeight, k);
                a.Body.rotation = Quaternion.Euler(0f, a.Target.Yaw, 0f);
                a.Hand.position = Vector3.Lerp(a.Hand.position, a.Target.Hand, k);
                bool holding = a.Target.HeldProp >= 0;
                if (a.Hand.gameObject.activeSelf != holding) a.Hand.gameObject.SetActive(holding);
            }
        }

        void Remove(int id)
        {
            relay.Remove(id);
            seen.Remove(id);
            if (!avatars.TryGetValue(id, out var a)) return;
            Destroy(a.Body.gameObject);
            Destroy(a.Hand.gameObject);
            avatars.Remove(id);
        }

        void Clear()
        {
            relay.Clear();
            seen.Clear();
            foreach (var a in avatars.Values) { Destroy(a.Body.gameObject); Destroy(a.Hand.gameObject); }
            avatars.Clear();
        }
    }
}
