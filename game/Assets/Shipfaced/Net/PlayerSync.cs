using System;
using System.Collections.Generic;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Net
{
    // Players see each other. Each player sends its own pose to the host at 30 Hz; the host relays every
    // player's pose to everyone at 30 Hz. Remote players show as capsules, with a hand sphere while holding.
    // A swimmer sends its pose in ocean space (Swimming set), so every window shows it on its own copy of the sea.
    public sealed class PlayerSync : MonoBehaviour
    {
        internal const float BodyHalfHeight = 0.85f;   // a remote avatar's capsule centre above its feet (GadgetSync)
        const float FollowRate = 18f;
        // A drawn player more than this far above or below where its pose says jumps there instead of gliding: going ashore
        // or back to sea (the room floor is 60 m above the deck) or a joiner's first pose sent from the dinghy. At sea no
        // pose moves this far up or down: the fastest step is a fall at about 24 m/s (0.8 m a pose at 30 Hz); the biggest
        // teleports are the ladder (about 1 m), a wash-back from 40-51 m out in the most tilted sea (under 20 m in height,
        // though over 50 m in all) and the fall-below-20 m fallback back to the surface (about 25 m). Height only, so the
        // wash-back, which also glides today, is unchanged.
        const float SnapHeightM = 32f;

        public Transform LocalBody;
        public Func<Vector3> LocalHand;
        public Func<bool> LocalSwimming;

        // A remote player's capsule and hand sphere were made (id, body capsule, hand sphere), or are about to be destroyed.
        // Whatever draws players (Game's Sailors) listens; nothing here changes for it.
        public event Action<int, Transform, Transform> AvatarCreated;
        public event Action<int> AvatarRemoved;

        // In the window a knock-back was for: the clamped velocity (KnockRules.Clamp), never zero. Game's player applies it.
        public event Action<Vector3> Knocked;

        // Host: knock-backs sent with HostKnock this session.
        public int KnocksSent { get; private set; }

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
            session.OnClient<KnockMsg>(OnKnock);
            session.PlayerLeft += Remove;
            session.SessionEnded += _ => Clear();
        }

        // The local body for the local id, a remote player's capsule, or null for an unknown id.
        public Transform AvatarOf(int id)
        {
            if (id == session.LocalId && session.InSession) return LocalBody;
            return avatars.TryGetValue(id, out var a) ? a.Body : null;
        }

        // The hand position this window draws for a player (the local hold point, or a remote player's smoothed hand) and
        // whether that player holds something. False for an id with no avatar.
        public bool TryGetShown(int id, out Vector3 handTarget, out bool holding)
        {
            if (id == session.LocalId && LocalBody != null)
            {
                handTarget = LocalHand != null ? LocalHand() : LocalBody.position;
                holding = HeldPropOf(id) >= 0;
                return true;
            }
            if (avatars.TryGetValue(id, out var a))
            {
                handTarget = a.Hand.position;
                holding = a.Target.HeldProp >= 0;
                return true;
            }
            handTarget = Vector3.zero;
            holding = false;
            return false;
        }

        // Host: a player's last known body and hand position in world space (the host's own from LocalBody). False if none yet.
        internal bool TryGetLastPose(int id, out Vector3 bodyPos, out Vector3 hand)
        {
            if (session.IsHost && id == NetSession.HostId && LocalBody != null)
            {
                bodyPos = LocalBody.position;
                hand = LocalHand != null ? LocalHand() : bodyPos;
                return true;
            }
            if (relay.TryGetValue(id, out var m)) { bodyPos = WorldPos(m, m.Pos); hand = WorldPos(m, m.Hand); return true; }
            bodyPos = hand = Vector3.zero;
            return false;
        }

        // Host: a player's last known body position (world), facing and whether it is swimming. False if none yet.
        // Public for the run flow (Game), which takes a sign at the notice board only from a player standing at it.
        public bool TryGetLastState(int id, out Vector3 bodyPos, out float yaw, out bool swimming)
        {
            if (session.IsHost && id == NetSession.HostId && LocalBody != null)
            {
                bodyPos = LocalBody.position;
                yaw = LocalBody.eulerAngles.y;
                swimming = LocalSwimming != null && LocalSwimming();
                return true;
            }
            if (relay.TryGetValue(id, out var m)) { bodyPos = WorldPos(m, m.Pos); yaw = m.Yaw; swimming = m.Swimming; return true; }
            bodyPos = Vector3.zero;
            yaw = 0f;
            swimming = false;
            return false;
        }

        // Whether a player is swimming: the local player's own state, or the last relayed pose of anyone else.
        public bool IsSwimming(int id)
        {
            if (id == session.LocalId) return LocalSwimming != null && LocalSwimming();
            return seen.TryGetValue(id, out var m) && m.Swimming;
        }

        static SeaPose CurrentPose
        {
            get
            {
                var sim = SimSync.Instance;
                return sim != null ? sim.Pose : SeaMath.Evaluate(default, Dinghy.SeaResponse);
            }
        }

        // A position from a pose message in world space: a swimmer's are in ocean space.
        static Vector3 WorldPos(PlayerStateMsg m, Vector3 p) => m.Swimming ? CurrentPose.ToWorld(p) : p;

        void HostOnState(int id, PlayerStateMsg m)
        {
            if (!PeerInput.IsFinite(m.Pos) || !PeerInput.IsFinite(m.Hand) || !PeerInput.IsFinite(m.Yaw)) return;
            if (m.Swimming && (m.Pos.sqrMagnitude > 1e8f || m.Hand.sqrMagnitude > 1e8f)) return; // ocean space, but not absurdly far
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
            bool swimming = LocalSwimming != null && LocalSwimming();
            SeaPose pose = CurrentPose;
            Vector3 pos = LocalBody.position, hand = LocalHand != null ? LocalHand() : pos;
            var me = new PlayerStateMsg
            {
                Id = session.LocalId,
                Pos = swimming ? pose.ToOcean(pos) : pos,
                Yaw = LocalBody.eulerAngles.y,
                Hand = swimming ? pose.ToOcean(hand) : hand,
                HeldProp = HeldPropOf(session.LocalId),
                Swimming = swimming,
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
                a.Body.position = WorldPos(m, m.Pos) + Vector3.up * BodyHalfHeight;
                a.Hand.position = WorldPos(m, m.Hand);
                avatars[m.Id] = a;
                a.Target = m;
                AvatarCreated?.Invoke(m.Id, a.Body, a.Hand);
            }
            a.Target = m;
        }

        // Host only, to a player in the session: move that player's own window by this velocity (clamped here and again on
        // arrival). Only the named player hears it; the host's own player gets it at once.
        public void HostKnock(int id, Vector3 velocity)
        {
            if (!session.IsHost || !session.InSession || !IsPlayer(id)) return;
            session.To(id, new KnockMsg { Velocity = KnockRules.Clamp(velocity) }, true);
            KnocksSent++;
        }

        void OnKnock(KnockMsg m)
        {
            if (!session.InSession) return;
            Vector3 v = KnockRules.Clamp(m.Velocity);
            if (v == Vector3.zero) return;
            Knocked?.Invoke(v);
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
                Vector3 body = WorldPos(a.Target, a.Target.Pos) + Vector3.up * BodyHalfHeight, hand = WorldPos(a.Target, a.Target.Hand);
                float follow = Mathf.Abs(body.y - a.Body.position.y) > SnapHeightM ? 1f : k;
                a.Body.position = Vector3.Lerp(a.Body.position, body, follow);
                a.Body.rotation = Quaternion.Euler(0f, a.Target.Yaw, 0f);
                a.Hand.position = Vector3.Lerp(a.Hand.position, hand, follow);
                bool holding = a.Target.HeldProp >= 0;
                if (a.Hand.gameObject.activeSelf != holding) a.Hand.gameObject.SetActive(holding);
            }
        }

        void Remove(int id)
        {
            relay.Remove(id);
            seen.Remove(id);
            if (!avatars.TryGetValue(id, out var a)) return;
            AvatarRemoved?.Invoke(id);
            Destroy(a.Body.gameObject);
            Destroy(a.Hand.gameObject);
            avatars.Remove(id);
        }

        void Clear()
        {
            KnocksSent = 0;
            relay.Clear();
            seen.Clear();
            foreach (var kv in avatars)
            {
                AvatarRemoved?.Invoke(kv.Key);
                Destroy(kv.Value.Body.gameObject);
                Destroy(kv.Value.Hand.gameObject);
            }
            avatars.Clear();
        }
    }
}
