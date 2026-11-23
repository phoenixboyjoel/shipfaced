using System;
using System.Collections.Generic;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Net
{
    // Free: on deck or flying (held or not). Floating: in the sea, kinematic, placed in ocean space. Hooking: flying back
    // aboard along the host's arc, kinematic.
    public enum PropMode : byte { Free, Floating, Hooking }

    public sealed class NetProp : MonoBehaviour
    {
        public int Id; public Rigidbody Body; public Collider Collider;
        public int Holder = -1;                 // -1 when free
        public PropMode Mode;                   // host state, mirrored on clients
        public bool Floating => Mode == PropMode.Floating;
    }

    // Shared physics props. Whoever holds a prop simulates it:
    //   free props    the host simulates at 60 Hz and sends every prop's pose at 30 Hz; clients follow kinematically.
    //   held props    the grabber drives its own body toward its hold point and sends that pose at 30 Hz;
    //                 the host moves a kinematic body to it (or simulates directly when the host is the grabber).
    // Grabs: the host grants the first request it receives for a free prop. A client starts holding at once and
    // gives the prop back when host state says someone else holds it, or nobody does after the round trip.
    // A player who leaves frees what it held, non-kinematic, where it was.
    // A client drives a prop it asked for only once host state grants it (until then it follows host state).
    // The sea (host): every free prop slides with Pose.Slosh(Dinghy.PropSlosh). A free prop in the sea (Dinghy.InSea), or
    // anywhere below y = -20, becomes a floater: kinematic, no collider, an ocean-space position bobbing on the surface,
    // drifting aft at Dinghy.CruiseSpeed while the voyage is under way. Every machine places floaters from its own sea
    // pose; a client extrapolates the drift over the time the state took to arrive. A held prop stays its grabber's
    // until released. A hook request (HookRequestMsg) from a player on deck within 20 m flies a floater along an arc
    // to the floor near that player in 0.9 s, where it is a free prop again.
    // The host validates peer input (PeerInput): non-finite values and zero rotations are ignored, a grab needs
    // the prop within 6 m of the sender's last known body or hand, and a held pose more than 6 m from the hand is ignored.
    public sealed class PropSync : MonoBehaviour
    {
        const float DriveGain = 14f;          // 1/s, hold-point spring as velocity
        const float DriveMaxSpeed = 12f;
        const float MaxReleaseSpeed = 14f;
        const float FollowRate = 18f;         // 1/s, client smoothing toward host state
        const float GhostReleaseInterval = 0.5f;
        const float FloatDepth = 0.05f;          // a free prop this far under the sea surface becomes a floater
        const float RecoverBelowY = -20f;        // and so does anything that falls below this
        const float FloaterHullPad = 0.5f;       // floaters are kept this far outside the hull footprint while it floats
        const float HookSeconds = 0.9f, HookArcM = 2.2f, HookLandAheadM = 1.2f, HookLandY = 0.5f;
        public const float HookMaxRangeM = 20f;  // host check against the requester's last known position

        public Func<Vector3> LocalHoldPoint;
        public event Action<NetProp, int> HolderChanged;
        public event Action<NetProp, bool> FloatingChanged;   // the prop, and whether it is now a floater
        public NetProp HeldByLocal { get; private set; }
        public IReadOnlyList<NetProp> All => props;

        sealed class Track
        {
            public Vector3 Pose; public Quaternion PoseRot = Quaternion.identity;   // host: the grabber's latest pose
            public bool HasState; public uint Seq; public Vector3 NetPos; public Quaternion NetRot = Quaternion.identity; // client: host state
            public bool Granted; public float GrabSentAt; public float GhostReleaseAt;                                  // client: own grab
            public int Grant, GrantAtRequest;   // host: grants so far; client: latest seen, and the value when it asked
            public Vector3 Local; public float LocalAt;               // floater: ocean-space position (client: as received, and when)
            public float HookT; public Vector3 HookFrom, HookTo;      // host: hook flight
            public RigidbodyInterpolation Interpolation;
        }

        readonly List<NetProp> props = new List<NetProp>();
        readonly Dictionary<int, NetProp> byId = new Dictionary<int, NetProp>();
        readonly Dictionary<NetProp, Track> tracks = new Dictionary<NetProp, Track>();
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
            session.OnHost<HookRequestMsg>(HostOnHook);
            session.OnClient<PropStateMsg>(ClientOnState);
            session.PlayerLeft += FreeHeldBy;
            session.SessionEnded += _ => ResetAll();
        }

        public NetProp Register(Rigidbody rb)
        {
            var p = rb.gameObject.AddComponent<NetProp>();
            p.Id = nextId++;
            p.Body = rb;
            p.Collider = rb.GetComponent<Collider>();
            p.Holder = -1;
            props.Add(p);
            byId[p.Id] = p;
            tracks[p] = new Track { Pose = rb.position, PoseRot = rb.rotation, NetPos = rb.position, NetRot = rb.rotation, Interpolation = rb.interpolation };
            return p;
        }

        public void Unregister(NetProp p)
        {
            if (p == null || !tracks.Remove(p)) return;
            props.Remove(p);
            byId.Remove(p.Id);
            if (HeldByLocal == p) HeldByLocal = null;
            Destroy(p);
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

        public void RequestHook(NetProp p)
        {
            if (p == null || !p.Floating || !session.InSession) return;
            session.ToHost(new HookRequestMsg { Prop = p.Id }, true);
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
            var sim = SimSync.Instance;
            SeaPose pose = CurrentPose;
            float dt = Time.fixedDeltaTime;
            float drift = sim != null && sim.Sailing ? Dinghy.CruiseSpeed * dt : 0f;
            Vector3 slosh = sim != null ? pose.Slosh(Dinghy.PropSlosh) : Vector3.zero;
            foreach (var p in props)
            {
                var tr = tracks[p];
                if (p.Mode == PropMode.Floating)
                {
                    tr.Local.z -= drift; // aft, in ocean space before its tilt
                    KeepOffHull(tr, pose, sim);
                    continue;
                }
                if (p.Mode == PropMode.Hooking) { HookStep(p, tr, dt); continue; }
                if (p.Holder == session.LocalId) { Drive(p); continue; }
                if (p.Holder != -1)
                {
                    p.Body.MovePosition(tr.Pose);
                    p.Body.MoveRotation(tr.PoseRot);
                    continue;
                }
                Vector3 at = p.Body.position;
                if (at.y < RecoverBelowY || (sim != null && Dinghy.InSea(pose, at, FloatDepth))) { MakeFloater(p, tr, pose); continue; }
                if (sim == null || p.Body.isKinematic) continue;
                if (p.Body.IsSleeping()) p.Body.WakeUp();
                p.Body.AddForce(slosh, ForceMode.Acceleration);
            }
            if (!send) return;
            sendSeq++;
            foreach (var p in props)
            {
                var tr = tracks[p];
                session.ToAll(new PropStateMsg
                {
                    Id = p.Id, Seq = sendSeq, Pos = p.Floating ? tr.Local : p.Body.position, Rot = p.Body.rotation,
                    Holder = p.Holder, Mode = (byte)p.Mode, Grant = tr.Grant,
                }, false);
            }
        }

        // ---- the sea ---------------------------------------------------------------------------

        static SeaPose CurrentPose
        {
            get
            {
                var sim = SimSync.Instance;
                return sim != null ? sim.Pose : SeaMath.Evaluate(default, Dinghy.SeaResponse);
            }
        }

        static float SeaClock => SimSync.Instance != null ? SimSync.Instance.SeaTime : Time.time;

        void MakeFloater(NetProp p, Track tr, SeaPose pose)
        {
            if (!p.Body.isKinematic)
            {
                p.Body.linearVelocity = Vector3.zero;
                p.Body.angularVelocity = Vector3.zero;
            }
            SetKinematic(p, true);
            tr.Local = pose.ToOcean(p.Body.position);
            tr.Local.y = 0f;
            KeepOffHull(tr, pose, SimSync.Instance);
            SetMode(p, PropMode.Floating);
        }

        // While the boat floats, a floater stays outside its footprint (pushed out sideways) rather than inside the hull.
        static void KeepOffHull(Track tr, SeaPose pose, SimSync sim)
        {
            if (sim == null || sim.Hull.Sunk) return;
            Vector3 w = pose.ToWorld(tr.Local);
            float hb = Dinghy.HalfBeam + FloaterHullPad;
            if (Mathf.Abs(w.x) >= hb || Mathf.Abs(w.z) >= Dinghy.HalfLength + FloaterHullPad) return;
            w.x = w.x >= 0f ? hb : -hb;
            tr.Local = pose.ToOcean(w);
            tr.Local.y = 0f;
        }

        // Every machine places floaters from its own sea pose and sea time: a bob and a slow rock on the surface.
        void LateUpdate()
        {
            if (!session.InSession) return;
            SeaPose pose = CurrentPose;
            var sim = SimSync.Instance;
            float st = SeaClock;
            bool predict = !session.IsHost && sim != null && sim.Sailing;
            foreach (var p in props)
            {
                if (!p.Floating) continue;
                var tr = tracks[p];
                Vector3 local = tr.Local;
                // The state left the host about half a round trip ago, and has been drifting since.
                if (predict) local.z -= Dinghy.CruiseSpeed * (session.RoundTripSeconds * 0.5f + Time.time - tr.LocalAt);
                float ph = p.Id * 1.37f;
                local.y = -0.12f + 0.1f * Mathf.Sin(st * 1.7f + ph);
                Vector3 w = pose.ToWorld(local);
                Quaternion r = pose.TiltInv * Quaternion.Euler(8f * Mathf.Sin(st * 1.3f + ph), ph * 40f, 8f * Mathf.Sin(st * 1.1f + 2f * ph));
                p.Body.position = w;
                p.Body.rotation = r;
                p.transform.SetPositionAndRotation(w, r);
            }
        }

        void HookStep(NetProp p, Track tr, float dt)
        {
            tr.HookT += dt / HookSeconds;
            float u = Mathf.Clamp01(tr.HookT);
            p.Body.MovePosition(Vector3.Lerp(tr.HookFrom, tr.HookTo, u) + Vector3.up * (HookArcM * 4f * u * (1f - u)));
            if (u < 1f) return;
            SetMode(p, PropMode.Free);
            SetKinematic(p, false);
            p.Body.linearVelocity = Vector3.zero;
            p.Body.angularVelocity = Vector3.zero;
        }

        // Collider and interpolation follow the mode: a floater has no collider (it must not hit the hull) and is placed
        // by transform every frame; a hooking prop flies through the gunwale on its arc.
        void SetMode(NetProp p, PropMode mode)
        {
            if (p.Mode == mode) return;
            bool wasFloating = p.Floating;
            p.Mode = mode;
            if (p.Collider != null) p.Collider.enabled = mode == PropMode.Free;
            p.Body.interpolation = mode == PropMode.Floating ? RigidbodyInterpolation.None : tracks[p].Interpolation;
            if (wasFloating != p.Floating) FloatingChanged?.Invoke(p, p.Floating);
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
                if (!tr.HasState || p.Floating) continue; // floaters are placed in LateUpdate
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

        static void SetKinematic(NetProp p, bool on)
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

        bool InReach(int sender, Vector3 at)
        {
            if (Players == null || !Players.TryGetLastPose(sender, out var bodyPos, out var hand)) return false; // position unknown: refuse
            return PeerInput.Within(at, bodyPos, PeerInput.MaxReachM) || PeerInput.Within(at, hand, PeerInput.MaxReachM);
        }

        bool NearHand(int sender, Vector3 at) =>
            Players != null && Players.TryGetLastPose(sender, out _, out var hand) && PeerInput.Within(at, hand, PeerInput.MaxPoseJumpM);

        void HostOnGrab(int sender, GrabRequestMsg m)
        {
            if (!byId.TryGetValue(m.Prop, out var p) || p.Holder != -1 || p.Mode != PropMode.Free) return;
            foreach (var q in props) if (q.Holder == sender) return; // one prop per player
            if (!InReach(sender, p.Body.position)) return;
            if (Players.TryGetLastState(sender, out _, out _, out bool swimming) && swimming) return; // swimmers cannot grab
            var tr = tracks[p];
            tr.Grant++;
            tr.Pose = p.Body.position;
            tr.PoseRot = p.Body.rotation;
            if (sender != session.LocalId) SetKinematic(p, true);
            SetHolder(p, sender);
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
                if (NearHand(sender, m.Pos)) // otherwise let go where the host already has it
                {
                    p.Body.position = m.Pos;
                    p.Body.rotation = m.Rot;
                }
            }
            p.Body.linearVelocity = Vector3.ClampMagnitude(m.Velocity, MaxReleaseSpeed);
            SetHolder(p, -1);
        }

        // A floater, a requester on deck within HookMaxRangeM of it: fly it to the floor just ahead of the requester.
        void HostOnHook(int sender, HookRequestMsg m)
        {
            if (!byId.TryGetValue(m.Prop, out var p) || !p.Floating || Players == null) return;
            if (!Players.TryGetLastState(sender, out Vector3 body, out float yaw, out bool swimming) || swimming) return;
            Vector3 from = p.transform.position;
            if (!PeerInput.Within(from, body, HookMaxRangeM)) return;
            var tr = tracks[p];
            Vector3 to = body + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * HookLandAheadM;
            float mx = Dinghy.HalfBeam - 0.45f, mz = Dinghy.HalfLength - 0.45f;
            tr.HookTo = new Vector3(Mathf.Clamp(to.x, -mx, mx), HookLandY, Mathf.Clamp(to.z, -mz, mz));
            tr.HookFrom = from;
            tr.HookT = 0f;
            p.Body.position = from;
            SetMode(p, PropMode.Hooking);
        }

        void FreeHeldBy(int id)
        {
            if (!session.IsHost) return;
            foreach (var p in props)
            {
                if (p.Holder != id) continue;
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
            var mode = (PropMode)Math.Min(m.Mode, (byte)PropMode.Hooking);
            if (mode == PropMode.Floating)
            {
                tr.Local = new Vector3(m.Pos.x, 0f, m.Pos.z);
                tr.LocalAt = Time.time;
            }
            else
            {
                tr.NetPos = m.Pos;
                tr.NetRot = m.Rot;
                if (p.Floating) { p.Body.position = m.Pos; p.transform.position = m.Pos; } // out of the sea: start from the host's pose
            }
            int me = session.LocalId;
            SetMode(p, mode);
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

        void ResetAll()
        {
            HeldByLocal = null;
            foreach (var p in props)
            {
                SetMode(p, PropMode.Free);
                SetKinematic(p, false);
                var tr = tracks[p];
                tr.HasState = false;
                tr.Seq = 0;
                tr.Granted = false;
                SetHolder(p, -1);
            }
        }
    }
}
