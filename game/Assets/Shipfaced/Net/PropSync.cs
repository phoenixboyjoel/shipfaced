using System;
using System.Collections.Generic;
using UnityEngine;

namespace Shipfaced.Net
{
    // Free: on deck or flying (held or not). Floating: in the sea, kinematic, placed in ocean space. Hooking: flying back
    // aboard along the host's arc, kinematic. Jammed: parked in a hole as its fix, kinematic, no collider. FloaterSync owns
    // Floating and Hooking, FixSync owns Jammed; PropSync only grabs, holds and syncs Free props (it sends every prop's pose).
    // Stowed: in a player's gadget slot (GadgetSync), held by nobody, kinematic, no collider, placed on its owner's back.
    public enum PropMode : byte { Free, Floating, Hooking, Jammed, Stowed }

    public sealed class NetProp : MonoBehaviour
    {
        public int Id; public Rigidbody Body; public Collider Collider;
        public ToolItem Tool;                   // set when the prop is a repair tool (added before Register), else null
        public Bucket Bucket;                   // set when the prop is a bucket (added before Register), else null
        public GadgetItem Gadget;               // set when the prop can go into a gadget slot (added before Register), else null
        public int Holder = -1;                 // -1 when free
        public PropMode Mode;                   // host state, mirrored on clients
        public bool Floating => Mode == PropMode.Floating;
        // A scene prop (registered with PropSync.Register(rb)) goes back here, as it was, whenever the scene is reset.
        public bool Respawns; public Vector3 SpawnPos; public Quaternion SpawnRot = Quaternion.identity;
    }

    // Shared physics props. Whoever holds a prop simulates it:
    //   free props    the host simulates at 60 Hz and sends every prop's pose at 30 Hz; clients follow kinematically.
    //   held props    the grabber drives its own body toward its hold point and sends that pose at 30 Hz;
    //                 the host moves a kinematic body toward it at most MaxHeldSpeed (or simulates directly when the
    //                 host is the grabber).
    // Grabs: the host grants the first request it receives for a free prop. A client starts holding at once and
    // gives the prop back when host state says someone else holds it, or nobody does after the round trip.
    // A player who leaves frees what it held, non-kinematic, where it was.
    // A client drives a prop it asked for only once host state grants it (until then it follows host state).
    // Props that are not Free (in the sea, being hooked) are moved by FloaterSync; StatePosition and ClientStateReceived
    // are its hooks into the state message. Only Free props can be grabbed; a hand at the rail takes a floater through
    // FloaterSync, which turns it Free and grants it with HostGive (ExpectGrant is that grab's local half).
    // Scene reset: every scene prop back at its spawn pose, free, held by nobody, at rest, a tool with its starting uses, and
    // a scene prop that is gone (a used-up tool) built again through Rebuild with its old id. The host does it on
    // HostResetScene (Sail Again) and tells every client to do the same (PropsResetMsg); every window does it when a session
    // ends. ScenePropsReset then lets FloaterSync, FixSync and BailSync clear their own state for the props.
    // The host validates peer input (PeerInput): non-finite values and zero rotations are ignored, a grab needs
    // the prop within 6 m of the sender's last known body or hand, and a held pose more than 6 m from the hand is ignored.
    public sealed class PropSync : MonoBehaviour
    {
        const float DriveGain = 14f;          // 1/s, hold-point spring as velocity
        const float DriveMaxSpeed = 12f;
        const float MaxReleaseSpeed = 14f;
        // Host: a prop held by a remote grabber moves toward the grabber's latest pose at most this fast (a little above
        // DriveMaxSpeed) and turns at most this fast. A lag burst that delivers poses in a bunch would otherwise move the
        // kinematic (infinitely heavy) body metres in one step and fling whatever it passes through.
        public const float MaxHeldSpeed = 14f;      // m/s
        const float MaxHeldTurnDegPerSec = 720f;
        const float FollowRate = 18f;         // 1/s, client smoothing toward host state
        const float GhostReleaseInterval = 0.5f;

        public Func<Vector3> LocalHoldPoint;
        public event Action<NetProp, int> HolderChanged;
        // Builds a fresh body for the scene prop with this id (at its spawn pose, with its ToolItem or Bucket), or null. The
        // scene sets it; the body is registered with the same id and Rebuilt is raised.
        public Func<int, Rigidbody> Rebuild;
        public event Action<NetProp> Rebuilt;
        // Host: may this player be given this prop (HostGive: a grab, a hand at the rail, a gadget taken out)? The scene sets it
        // (a dazed Nibbler: no). Null means yes.
        public Func<int, NetProp, bool> GrabAllowed;
        internal event Action ScenePropsReset;   // after every scene reset (FloaterSync, FixSync and BailSync clear theirs)
        internal event Action<NetProp> Unregistered;   // just before the NetProp component goes (FloaterSync forgets it)
        public NetProp HeldByLocal { get; private set; }
        public IReadOnlyList<NetProp> All => props;

        // What the host sends as a prop's position (FloaterSync: ocean space for floaters); null sends the body position.
        internal Func<NetProp, Vector3> StatePosition;
        // Client: each fresh host state, before PropSync applies its position and holder.
        internal event Action<NetProp, PropStateMsg> ClientStateReceived;

        sealed class Track
        {
            public Vector3 Pose; public Quaternion PoseRot = Quaternion.identity;   // host: the grabber's latest pose
            public bool HasState; public uint Seq; public Vector3 NetPos; public Quaternion NetRot = Quaternion.identity; // client: host state
            public bool Granted; public float GrabSentAt; public float GhostReleaseAt;                                  // client: own grab
            public int Grant, GrantAtRequest;   // host: grants so far; client: latest seen, and the value when it asked
        }

        readonly List<NetProp> props = new List<NetProp>();
        readonly Dictionary<int, NetProp> byId = new Dictionary<int, NetProp>();
        readonly Dictionary<NetProp, Track> tracks = new Dictionary<NetProp, Track>();
        readonly SortedDictionary<int, Pose> sceneSpawns = new SortedDictionary<int, Pose>();   // every scene prop ever registered
        readonly List<int> missing = new List<int>();
        NetSession session;
        PlayerSync players; // looked up lazily: Boot adds it after this component
        int nextId, tick;
        uint sendSeq;

        void Awake()
        {
            Time.fixedDeltaTime = 1f / 60f; // the host simulates props at 60 Hz and sends on every second step
            session = GetComponent<NetSession>();
            session.OnHost<GrabRequestMsg>(HostOnGrab);
            session.OnHost<HoldPoseMsg>(HostOnHoldPose);
            session.OnHost<ReleaseRequestMsg>(HostOnRelease);
            session.OnClient<PropStateMsg>(ClientOnState);
            session.OnClient<PropsResetMsg>(_ => { if (!session.IsHost) ResetScene(true); });
            session.PlayerLeft += FreeHeldBy;
            session.SessionEnded += _ => ResetScene(false);
        }

        // A scene prop: the next id, the same in every window when every window registers its scene props in one order.
        // Its pose now is where a scene reset puts it back.
        public NetProp Register(Rigidbody rb)
        {
            var p = Register(rb, nextId++);
            if (p != null) MarkSpawn(p, new Pose(rb.transform.position, rb.transform.rotation));
            return p;
        }

        void MarkSpawn(NetProp p, Pose at)
        {
            p.Respawns = true;
            p.SpawnPos = at.position;
            p.SpawnRot = at.rotation;
            sceneSpawns[p.Id] = at;
        }

        // A scene prop with an id the caller chose (a boat's extra tools): it comes back at this pose on every scene reset.
        public NetProp RegisterScene(Rigidbody rb, int id)
        {
            var p = Register(rb, id);
            if (p != null) MarkSpawn(p, new Pose(rb.transform.position, rb.transform.rotation));
            return p;
        }

        // The scene no longer has this prop (the boat changed): a reset does not bring it back.
        public void ForgetScene(int id) => sceneSpawns.Remove(id);

        // A scene prop's spawn moves (the boat changed): the next scene reset puts it there, as it was turned before.
        public void MoveSpawn(int id, Vector3 position)
        {
            if (!sceneSpawns.TryGetValue(id, out Pose was)) return;
            var at = new Pose(position, was.rotation);
            sceneSpawns[id] = at;
            if (byId.TryGetValue(id, out var p)) { p.SpawnPos = at.position; p.SpawnRot = at.rotation; }
        }

        // Registers with an id the caller chose, the same in every window (props the host spawns at run time, such as
        // Nibblers, take ids from their own range well above the scene's props). Null if the id is taken.
        public NetProp Register(Rigidbody rb, int id)
        {
            if (byId.ContainsKey(id)) return null;
            var p = rb.gameObject.AddComponent<NetProp>();
            p.Id = id;
            p.Body = rb;
            p.Collider = rb.GetComponent<Collider>();
            p.Tool = rb.GetComponent<ToolItem>();
            p.Bucket = rb.GetComponent<Bucket>();
            p.Gadget = rb.GetComponent<GadgetItem>();
            p.Holder = -1;
            props.Add(p);
            byId[p.Id] = p;
            tracks[p] = new Track { Pose = rb.position, PoseRot = rb.rotation, NetPos = rb.position, NetRot = rb.rotation };
            return p;
        }

        public void Unregister(NetProp p)
        {
            if (p == null || !tracks.Remove(p)) return;
            props.Remove(p);
            byId.Remove(p.Id);
            if (HeldByLocal == p) HeldByLocal = null;
            Unregistered?.Invoke(p);
            Destroy(p);
        }

        public NetProp ById(int id) => byId.TryGetValue(id, out var p) ? p : null;

        // Host: the prop a player holds by host state, or null.
        public NetProp HeldBy(int player)
        {
            if (player < 0) return null;
            foreach (var p in props) if (p.Holder == player) return p;
            return null;
        }

        // Host: takes a prop out of its holder's hands (it is jammed into a hole, used up, or a Nibbler struggles free). The holder's window lets go
        // when host state says it no longer holds it. The caller decides what the body does next.
        public void HostTakeFromHolder(NetProp p)
        {
            if (!session.IsHost || p == null || p.Holder == -1) return;
            if (p.Holder == session.LocalId && HeldByLocal == p) HeldByLocal = null;
            SetHolder(p, -1);
        }

        // True once this machine has host state for the prop (always on the host).
        public bool HasHostState(NetProp p) => p != null && tracks.TryGetValue(p, out var tr) && (session.IsHost || tr.HasState);

        public void RequestGrab(NetProp p)
        {
            if (p == null || HeldByLocal != null || !session.InSession || p.Mode != PropMode.Free || !tracks.TryGetValue(p, out var tr)) return;
            if (session.IsHost)
            {
                session.ToHost(new GrabRequestMsg { Prop = p.Id }, true); // decided right here
                if (p.Holder == session.LocalId) HeldByLocal = p;
                return;
            }
            // A client does not ask for what it knows someone else holds. Host state naming this client is from a hold it
            // has just let go of (states still in flight), so asking again is fine.
            if (p.Holder != -1 && p.Holder != session.LocalId) return;
            tr.Granted = false;
            tr.GrantAtRequest = tr.Grant;
            tr.GrabSentAt = Time.time;
            HeldByLocal = p;
            session.ToHost(new GrabRequestMsg { Prop = p.Id }, true);
        }

        // A zero velocity releases with the prop's own simulated velocity.
        public void RequestRelease(NetProp p, Vector3 velocity)
        {
            if (p == null || HeldByLocal != p) return;
            HeldByLocal = null;
            if (tracks.TryGetValue(p, out var tr))
            {
                // Host states already in flight still name this player holder; do not answer them with a second release.
                tr.Granted = false;
                tr.GhostReleaseAt = Time.time + Mathf.Max(GrantGrace(), GhostReleaseInterval);
            }
            if (!session.IsHost) SetHolder(p, -1); // so a quick re-grab is not refused locally; host state corrects it if needed
            Vector3 v = velocity.sqrMagnitude > 1e-4f ? velocity : (p.Body.isKinematic ? Vector3.zero : p.Body.linearVelocity);
            session.ToHost(new ReleaseRequestMsg { Prop = p.Id, Pos = p.Body.position, Rot = p.Body.rotation, Velocity = v }, true);
        }

        void FixedUpdate()
        {
            if (!session.InSession) return;
            bool send = (++tick & 1) == 0;
            if (session.IsHost) HostStep(send);
            else ClientStep(send);
        }

        void HostStep(bool send)
        {
            foreach (var p in props)
            {
                if (p.Mode != PropMode.Free || p.Holder == -1) continue; // FloaterSync moves props in the sea
                if (p.Holder == session.LocalId) { Drive(p); continue; }
                var tr = tracks[p];
                float dt = Time.fixedDeltaTime;
                p.Body.MovePosition(Vector3.MoveTowards(p.Body.position, tr.Pose, MaxHeldSpeed * dt));
                p.Body.MoveRotation(Quaternion.RotateTowards(p.Body.rotation, tr.PoseRot, MaxHeldTurnDegPerSec * dt));
            }
            if (!send) return;
            sendSeq++;
            foreach (var p in props)
            {
                session.ToAll(new PropStateMsg
                {
                    Id = p.Id, Seq = sendSeq, Pos = StatePosition != null ? StatePosition(p) : p.Body.position, Rot = p.Body.rotation,
                    Holder = p.Holder, Mode = (byte)p.Mode, Grant = tracks[p].Grant,
                }, false);
            }
        }

        void ClientStep(bool send)
        {
            float k = 1f - Mathf.Exp(-FollowRate * Time.fixedDeltaTime);
            foreach (var p in props)
            {
                var tr = tracks[p];
                if (p == HeldByLocal && tr.Granted) // never move a prop the host has not granted
                {
                    SetKinematic(p, false);
                    Drive(p);
                    if (send) session.ToHost(new HoldPoseMsg { Prop = p.Id, Pos = p.Body.position, Rot = p.Body.rotation, Velocity = p.Body.linearVelocity }, false);
                    continue;
                }
                SetKinematic(p, true);
                if (!tr.HasState || p.Floating || p.Mode == PropMode.Stowed) continue; // FloaterSync places floaters, GadgetSync stowed props
                p.Body.MovePosition(Vector3.Lerp(p.Body.position, tr.NetPos, k));
                p.Body.MoveRotation(Quaternion.Slerp(p.Body.rotation, tr.NetRot, k));
            }
        }

        // The holder's simulation: a velocity spring toward the hold point.
        void Drive(NetProp p)
        {
            if (p.Body.isKinematic) return;
            Vector3 target = LocalHoldPoint != null ? LocalHoldPoint() : p.Body.position;
            p.Body.linearVelocity = Vector3.ClampMagnitude((target - p.Body.position) * DriveGain, DriveMaxSpeed);
            p.Body.angularVelocity *= 0.8f;
        }

        internal static void SetKinematic(NetProp p, bool on)
        {
            if (p.Body.isKinematic != on) p.Body.isKinematic = on;
        }

        void SetHolder(NetProp p, int holder)
        {
            if (p.Holder == holder) return;
            p.Holder = holder;
            HolderChanged?.Invoke(p, holder);
        }

        // ---- host ------------------------------------------------------------------------------

        // Peer input is checked here (PeerInput): finite values, a real rotation, and reach from the sender's
        // last known body or hand. The host's own grabs go through the same reach check.
        PlayerSync Players => players != null ? players : players = GetComponent<PlayerSync>();

        internal bool HostInReach(int sender, Vector3 at)
        {
            if (Players == null || !Players.TryGetLastPose(sender, out var bodyPos, out var hand)) return false; // position unknown: refuse
            return PeerInput.Within(at, bodyPos, PeerInput.MaxReachM) || PeerInput.Within(at, hand, PeerInput.MaxReachM);
        }

        bool NearHand(int sender, Vector3 at) =>
            Players != null && Players.TryGetLastPose(sender, out _, out var hand) && PeerInput.Within(at, hand, PeerInput.MaxPoseJumpM);

        void HostOnGrab(int sender, GrabRequestMsg m)
        {
            if (!byId.TryGetValue(m.Prop, out var p) || p.Holder != -1 || p.Mode != PropMode.Free) return;
            if (!HostInReach(sender, p.Body.position)) return;
            if (Players.TryGetLastState(sender, out _, out _, out bool swimming) && swimming) return; // swimmers cannot grab
            HostGive(p, sender);
        }

        // Host: the grant half of a grab, after the caller's own checks. False if the prop is held or not Free, or the player
        // already holds something (one prop per player), or GrabAllowed says no.
        internal bool HostGive(NetProp p, int player)
        {
            if (!session.IsHost || p == null || p.Holder != -1 || p.Mode != PropMode.Free || !tracks.TryGetValue(p, out var tr)) return false;
            foreach (var q in props) if (q.Holder == player) return false;
            if (GrabAllowed != null && !GrabAllowed(player, p)) return false;
            tr.Grant++;
            tr.Pose = p.Body.position;
            tr.PoseRot = p.Body.rotation;
            if (player != session.LocalId) SetKinematic(p, true);
            SetHolder(p, player);
            return true;
        }

        // FloaterSync's hand at the rail asks with its own message; this is the local half RequestGrab does for its own. On
        // the host (after the answer, which is immediate) the prop is held here if granted; a client counts it held from now
        // and gives it back unless host state grants it within the grace, exactly as after RequestGrab.
        internal void ExpectGrant(NetProp p)
        {
            if (p == null || HeldByLocal != null || !tracks.TryGetValue(p, out var tr)) return;
            if (session.IsHost)
            {
                if (p.Holder == session.LocalId) HeldByLocal = p;
                return;
            }
            tr.Granted = false;
            tr.GrantAtRequest = tr.Grant;
            tr.GrabSentAt = Time.time;
            HeldByLocal = p;
        }

        void HostOnHoldPose(int sender, HoldPoseMsg m)
        {
            if (sender == session.LocalId || !byId.TryGetValue(m.Prop, out var p) || p.Holder != sender) return;
            if (!PeerInput.IsFinite(m.Pos) || !PeerInput.IsFinite(m.Velocity) || !PeerInput.TryNormalise(ref m.Rot)) return;
            if (!NearHand(sender, m.Pos)) return; // a jump away from the sender's hand: ignore this update
            var tr = tracks[p];
            tr.Pose = m.Pos;
            tr.PoseRot = m.Rot;
        }

        void HostOnRelease(int sender, ReleaseRequestMsg m)
        {
            if (!byId.TryGetValue(m.Prop, out var p) || p.Holder != sender) return;
            if (!PeerInput.IsFinite(m.Pos) || !PeerInput.IsFinite(m.Velocity) || !PeerInput.TryNormalise(ref m.Rot)) return;
            if (sender != session.LocalId)
            {
                SetKinematic(p, false);
                // The release pose is honoured only within one capped step of where the host has the prop (and near the
                // sender's hand); otherwise it lets go where the host already has it, with the clamped velocity below.
                if (NearHand(sender, m.Pos) && PeerInput.Within(m.Pos, p.Body.position, MaxHeldSpeed * Time.fixedDeltaTime))
                {
                    p.Body.position = m.Pos;
                    p.Body.rotation = m.Rot;
                }
            }
            p.Body.linearVelocity = Vector3.ClampMagnitude(m.Velocity, MaxReleaseSpeed);
            SetHolder(p, -1);
        }

        void FreeHeldBy(int id) => HostDropHeldBy(id);

        // Host: what that player holds is let go where it is, not kinematic, at rest (the player left, or went out cold). The
        // holder's window lets go when host state says it no longer holds it; the host's own hands are emptied here at once.
        public void HostDropHeldBy(int player)
        {
            if (!session.IsHost) return;
            foreach (var p in props)
            {
                if (p.Holder != player) continue;
                if (player == session.LocalId && HeldByLocal == p) HeldByLocal = null;
                SetKinematic(p, false);
                p.Body.linearVelocity = Vector3.zero;
                SetHolder(p, -1);
            }
        }

        // ---- client ----------------------------------------------------------------------------

        void ClientOnState(PropStateMsg m)
        {
            if (session.IsHost || !session.InSession || !byId.TryGetValue(m.Id, out var p)) return;
            var tr = tracks[p];
            if (tr.HasState && (int)(m.Seq - tr.Seq) <= 0) return; // late or duplicate
            tr.HasState = true;
            tr.Seq = m.Seq;
            ClientStateReceived?.Invoke(p, m);
            if (m.Mode != (byte)PropMode.Floating) // a floater's Pos is in ocean space, for FloaterSync
            {
                tr.NetPos = m.Pos;
                tr.NetRot = m.Rot;
            }
            int me = session.LocalId;
            // States sent before the host heard this client's release still name it holder; keep the local -1 meanwhile.
            bool justReleased = m.Holder == me && HeldByLocal != p && Time.time < tr.GhostReleaseAt;
            SetHolder(p, justReleased ? -1 : m.Holder);
            tr.Grant = m.Grant;

            if (HeldByLocal == p)
            {
                if (m.Holder == me) { if (m.Grant != tr.GrantAtRequest) tr.Granted = true; } // else a state about the previous hold
                else if (m.Holder != -1 || tr.Granted || Time.time - tr.GrabSentAt > GrantGrace()) HeldByLocal = null; // refused or taken
            }
            else if (m.Holder == me && Time.time >= tr.GhostReleaseAt)
            {
                // The host thinks this client holds a prop it has already let go of: release it again.
                tr.GhostReleaseAt = Time.time + GhostReleaseInterval;
                session.ToHost(new ReleaseRequestMsg { Prop = p.Id, Pos = m.Pos, Rot = m.Rot, Velocity = Vector3.zero }, true);
            }
        }

        // How long a client waits for host state naming it holder before it gives a requested prop back.
        float GrantGrace() => Mathf.Clamp(session.RoundTripSeconds * 1.5f + 0.15f, 0.3f, 0.9f);

        // Host: Sail Again. Every window puts its scene props back (see the class comment).
        public void HostResetScene()
        {
            if (!session.IsHost || !session.InSession) return;
            ResetScene(true);
            session.ToAll(new PropsResetMsg(), true);
        }

        // inSession: a reset the host ordered (a client keeps following host state and its sequence numbers); otherwise the
        // session has ended and every prop is this machine's own again.
        void ResetScene(bool inSession)
        {
            HeldByLocal = null;
            missing.Clear();
            foreach (var kv in sceneSpawns) if (!byId.ContainsKey(kv.Key)) missing.Add(kv.Key);
            foreach (int id in missing)
            {
                Rigidbody rb = Rebuild != null ? Rebuild(id) : null;
                if (rb == null) continue;
                var p = Register(rb, id);
                if (p == null) { Destroy(rb.gameObject); continue; }
                MarkSpawn(p, sceneSpawns[id]);
                Rebuilt?.Invoke(p);
            }
            bool follow = inSession && !session.IsHost;   // a client's props follow host state, kinematic
            foreach (var p in props)
            {
                var tr = tracks[p];
                tr.Granted = false;
                tr.GhostReleaseAt = 0f;
                if (!inSession) { tr.HasState = false; tr.Seq = 0; tr.Grant = 0; tr.GrantAtRequest = 0; }
                SetHolder(p, -1);
                if (!p.Respawns) { if (!inSession) SetKinematic(p, false); continue; }
                if (!p.Body.isKinematic) { p.Body.linearVelocity = Vector3.zero; p.Body.angularVelocity = Vector3.zero; }
                SetKinematic(p, follow);
                p.Body.position = p.SpawnPos;
                p.Body.rotation = p.SpawnRot;
                p.transform.SetPositionAndRotation(p.SpawnPos, p.SpawnRot);
                if (!follow) { p.Body.linearVelocity = Vector3.zero; p.Body.angularVelocity = Vector3.zero; }
                tr.Pose = tr.NetPos = p.SpawnPos;
                tr.PoseRot = tr.NetRot = p.SpawnRot;
                if (p.Tool != null) p.Tool.Restore();
            }
            ScenePropsReset?.Invoke();
        }
    }
}
