using System;
using System.Collections.Generic;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Net
{
    // The sea's part of the shared props, beside PropSync on the same object (it uses PropSync's registry and state messages).
    // Host: every free prop slides with Pose.Slosh(Dinghy.PropSlosh). A free prop in the sea (Dinghy.InSea), or anywhere
    // below y = -20, becomes a floater: kinematic, no collider, an ocean-space position bobbing on the surface, kept off the
    // hull while it floats, drifting aft at Dinghy.CruiseSpeed while the voyage is under way. A held prop stays its
    // grabber's until released. A hook request (HookRequestMsg) from a player on deck within 20 m flies a floater along an
    // arc to the floor near that player in 0.9 s, where it is a free prop again. A hand at the rail (FloaterGrabMsg) takes a
    // floater HandCanTake allows straight into the sender's hands, if the sender is on deck and in PropSync's reach of it.
    // Every machine places floaters from its own sea pose and sea time; a client extrapolates the drift over the time the
    // state took to arrive. Runs before PropSync so conversions and drift are in the same step's state message.
    [DefaultExecutionOrder(-10)]
    public sealed class FloaterSync : MonoBehaviour
    {
        const float FloatDepth = 0.05f;          // a free prop this far under the sea surface becomes a floater
        const float RecoverBelowY = -20f;        // and so does anything that falls below this
        const float FloaterHullPad = 0.5f;       // floaters are kept this far outside the hull footprint while it floats
        const float HookSeconds = 0.9f, HookArcM = 2.2f, HookLandAheadM = 1.2f, HookLandY = 0.5f;
        public const float HookMaxRangeM = 20f;  // host check against the requester's last known position
        // A prop HookLandsClear names lands clear: not within HookClearOfBodyM (flat) of its hooker, and lifted HookLiftPadM above
        // its own height clear of what already stands at the landing point, at most HookLiftTries times.
        const float HookClearOfBodyM = 0.8f, HookMiddleNearM = 0.1f, HookLiftPadM = 0.05f;
        const int HookLiftTries = 3;

        public event Action<NetProp, bool> FloatingChanged;   // the prop, and whether it is now a floater
        // Which floaters a hand at the rail may take (Boot sets it: not a Nibbler); null means every floater.
        public Func<NetProp, bool> HandCanTake;
        // Host: may this player hook this floater? (Boot sets it: a salvage crate only with the harpoon stowed.) Null means yes.
        public Func<int, NetProp, bool> HookAllowed;
        // Host: does a hooked prop land clear of its hooker and of what is already there (HostOnHook)? (Boot sets it: salvage
        // crates.) Null means no prop: everything lands 1.2 m ahead of its hooker, as the free hook always has.
        public Func<NetProp, bool> HookLandsClear;
        static readonly Collider[] landingHits = new Collider[16];

        sealed class Entry
        {
            public Vector3 Local; public float LocalAt;               // ocean-space position (client: as received, and when)
            public float HookT; public Vector3 HookFrom, HookTo;      // host: hook flight
            public RigidbodyInterpolation Interpolation;              // the prop's own, restored when it leaves the sea
        }

        readonly Dictionary<NetProp, Entry> entries = new Dictionary<NetProp, Entry>();
        NetSession session;
        PropSync props;
        PlayerSync players; // looked up lazily: Boot adds it after this component

        void Awake()
        {
            session = GetComponent<NetSession>();
            props = GetComponent<PropSync>();
            props.StatePosition = p => p.Floating ? E(p).Local : p.Body.position;
            props.ClientStateReceived += ClientOnState;
            props.Unregistered += p => entries.Remove(p);
            session.OnHost<HookRequestMsg>(HostOnHook);
            session.OnHost<FloaterGrabMsg>(HostOnHandGrab);
            // A scene reset (Sail Again, or the session ending) leaves nothing in the sea or mid-arc.
            props.ScenePropsReset += () => { foreach (var p in props.All) SetMode(p, PropMode.Free); };
        }

        PlayerSync Players => players != null ? players : players = GetComponent<PlayerSync>();

        // Created on first use, while the prop is still free, so it records the prop's own interpolation.
        Entry E(NetProp p)
        {
            if (!entries.TryGetValue(p, out var e)) entries[p] = e = new Entry { Interpolation = p.Body.interpolation };
            return e;
        }

        public void RequestHook(NetProp p)
        {
            if (p == null || !p.Floating || !session.InSession) return;
            session.ToHost(new HookRequestMsg { Prop = p.Id }, true);
        }

        // A hand at the rail: take this floater into this player's hands. The asking window checks its own reach and aim
        // (Carry); the host checks again with slack (HostOnHandGrab). Nothing is asked while this window holds something.
        public void RequestHandGrab(NetProp p)
        {
            if (p == null || !p.Floating || !session.InSession || props.HeldByLocal != null) return;
            if (session.IsHost)
            {
                session.ToHost(new FloaterGrabMsg { Prop = p.Id }, true);   // decided right here
                props.ExpectGrant(p);
                return;
            }
            props.ExpectGrant(p);
            session.ToHost(new FloaterGrabMsg { Prop = p.Id }, true);
        }

        static SeaPose CurrentPose
        {
            get
            {
                var sim = SimSync.Instance;
                return sim != null ? sim.Pose : SeaMath.Evaluate(default, Dinghy.SeaResponse);
            }
        }

        static float SeaClock => SimSync.Instance != null ? SimSync.Instance.SeaTime : Time.time;

        // ---- host ------------------------------------------------------------------------------

        void FixedUpdate()
        {
            if (!session.InSession || !session.IsHost) return;
            var sim = SimSync.Instance;
            SeaPose pose = CurrentPose;
            float dt = Time.fixedDeltaTime;
            float drift = sim != null && sim.Sailing ? Dinghy.CruiseSpeed * dt : 0f;
            Vector3 slosh = sim != null ? pose.Slosh(Dinghy.PropSlosh) : Vector3.zero;
            foreach (var p in props.All)
            {
                if (p.Mode == PropMode.Floating)
                {
                    var e = E(p);
                    e.Local.z -= drift; // aft, in ocean space before its tilt
                    KeepOffHull(e, pose, sim);
                    continue;
                }
                if (p.Mode == PropMode.Hooking) { HookStep(p, E(p), dt); continue; }
                if (p.Mode != PropMode.Free || p.Holder != -1) continue; // jammed in a hole (FixSync), or held (its grabber's, in the sea or not)
                Vector3 at = p.Body.position;
                if (at.y < RecoverBelowY || (sim != null && Dinghy.InSea(pose, at, FloatDepth))) { MakeFloater(p, pose); continue; }
                if (sim == null || p.Body.isKinematic) continue;
                if (p.Body.IsSleeping()) p.Body.WakeUp();
                p.Body.AddForce(slosh, ForceMode.Acceleration);
            }
        }

        void MakeFloater(NetProp p, SeaPose pose)
        {
            if (!p.Body.isKinematic)
            {
                p.Body.linearVelocity = Vector3.zero;
                p.Body.angularVelocity = Vector3.zero;
            }
            PropSync.SetKinematic(p, true);
            var e = E(p);
            e.Local = pose.ToOcean(p.Body.position);
            e.Local.y = 0f;
            KeepOffHull(e, pose, SimSync.Instance);
            SetMode(p, PropMode.Floating);
        }

        // While the boat floats, a floater stays outside its footprint (pushed out sideways) rather than inside the hull.
        static void KeepOffHull(Entry e, SeaPose pose, SimSync sim)
        {
            if (sim == null || sim.Hull.Sunk) return;
            Vector3 w = pose.ToWorld(e.Local);
            float hb = Dinghy.HalfBeam + FloaterHullPad;
            if (Mathf.Abs(w.x) >= hb || Mathf.Abs(w.z) >= Dinghy.HalfLength + FloaterHullPad) return;
            w.x = w.x >= 0f ? hb : -hb;
            e.Local = pose.ToOcean(w);
            e.Local.y = 0f;
        }

        void HookStep(NetProp p, Entry e, float dt)
        {
            e.HookT += dt / HookSeconds;
            float u = Mathf.Clamp01(e.HookT);
            p.Body.MovePosition(Vector3.Lerp(e.HookFrom, e.HookTo, u) + Vector3.up * (HookArcM * 4f * u * (1f - u)));
            if (u < 1f) return;
            SetMode(p, PropMode.Free);
            PropSync.SetKinematic(p, false);
            p.Body.linearVelocity = Vector3.zero;
            p.Body.angularVelocity = Vector3.zero;
        }

        // A floater HookAllowed allows, a requester on deck within HookMaxRangeM of it: fly it to the floor just ahead of the
        // requester. A prop HookLandsClear names lands clear of the requester and of what is already there (LandClear).
        void HostOnHook(int sender, HookRequestMsg m)
        {
            NetProp p = props.ById(m.Prop);
            if (p == null || !p.Floating || (HookAllowed != null && !HookAllowed(sender, p)) || Players == null) return;
            if (!Players.TryGetLastState(sender, out Vector3 body, out float yaw, out bool swimming) || swimming) return;
            Vector3 from = p.transform.position;
            if (!PeerInput.Within(from, body, HookMaxRangeM)) return;
            var e = E(p);
            Vector3 to = body + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * HookLandAheadM;
            float mx = Dinghy.HalfBeam - 0.45f, mz = Dinghy.HalfLength - 0.45f;
            float landY = HookLandY + (Dinghy.Below(body) ? 0f : Dinghy.DeckY);
            e.HookTo = new Vector3(Mathf.Clamp(to.x, -mx, mx), landY, Mathf.Clamp(to.z, -mz, mz));
            if (HookLandsClear != null && HookLandsClear(p)) e.HookTo = LandClear(p, e.HookTo, body, mx, mz);
            e.HookFrom = from;
            e.HookT = 0f;
            p.Body.position = from;
            SetMode(p, PropMode.Hooking);
        }

        // Where a prop HookLandsClear names lands instead of `land` (today's point, clamped inside the hull). (a) If `land` is
        // less than HookClearOfBodyM from the hooker's body, measured flat, it lands HookLandAheadM from the hooker toward the
        // middle of the deck (x = 0, z = 0), clamped the same way; a hooker within HookMiddleNearM of the middle keeps `land`.
        // (b) While a box of the prop's size there overlaps any collider but the prop's own (triggers ignored), the point is
        // raised by the prop's height plus HookLiftPadM, at most HookLiftTries times.
        static Vector3 LandClear(NetProp p, Vector3 land, Vector3 body, float mx, float mz)
        {
            var flatBody = new Vector2(body.x, body.z);
            if (new Vector2(land.x - body.x, land.z - body.z).magnitude < HookClearOfBodyM && flatBody.magnitude >= HookMiddleNearM)
            {
                Vector2 to = flatBody - flatBody.normalized * HookLandAheadM;
                land = new Vector3(Mathf.Clamp(to.x, -mx, mx), land.y, Mathf.Clamp(to.y, -mz, mz));
            }
            if (!(p.Collider is BoxCollider box)) return land;
            Vector3 s = p.transform.lossyScale;
            Vector3 half = new Vector3(Mathf.Abs(box.size.x * s.x), Mathf.Abs(box.size.y * s.y), Mathf.Abs(box.size.z * s.z)) * 0.5f;
            Quaternion rot = p.transform.rotation;
            for (int lifts = 0; lifts < HookLiftTries && Blocked(p, land + rot * Vector3.Scale(box.center, s), half, rot); lifts++)
                land.y += half.y * 2f + HookLiftPadM;
            return land;
        }

        static bool Blocked(NetProp p, Vector3 centre, Vector3 half, Quaternion rot)
        {
            int n = Physics.OverlapBoxNonAlloc(centre, half, landingHits, rot, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (landingHits[i] != null && landingHits[i] != p.Collider) return true;
            return false;
        }

        // A floater HandCanTake allows, a sender on deck within PropSync's reach of where it floats: out of the sea there,
        // Free, and into the sender's hands (HostGive, which also refuses a sender who holds something). If HostGive says no
        // it is back afloat where it was, in the same step.
        void HostOnHandGrab(int sender, FloaterGrabMsg m)
        {
            NetProp p = props.ById(m.Prop);
            if (p == null || !p.Floating || (HandCanTake != null && !HandCanTake(p)) || Players == null) return;
            if (Players.TryGetLastState(sender, out _, out _, out bool swimming) && swimming) return;
            Vector3 at = p.transform.position;
            if (!props.HostInReach(sender, at)) return;
            Quaternion rot = p.transform.rotation;
            SetMode(p, PropMode.Free);
            PropSync.SetKinematic(p, false);
            p.Body.position = at;
            p.Body.rotation = rot;
            p.Body.linearVelocity = Vector3.zero;
            p.Body.angularVelocity = Vector3.zero;
            if (props.HostGive(p, sender)) return;
            PropSync.SetKinematic(p, true);
            SetMode(p, PropMode.Floating);   // its ocean-space position (Entry.Local) is untouched
        }

        // Host: flies a floater back aboard along the hook arc to `to` (a Nibbler swimming back up the ladder). It flies from
        // where it floats when that is within HookMaxRangeM of `to`, else from the sea at the ladder foot (it swam back).
        public void HostReturnAboard(NetProp p, Vector3 to)
        {
            if (p == null || !p.Floating || !session.IsHost) return;
            var e = E(p);
            Vector3 from = p.transform.position;
            if (!PeerInput.Within(from, to, HookMaxRangeM)) from = Dinghy.LadderOutside + Vector3.down * 0.1f;
            e.HookTo = to;
            e.HookFrom = from;
            e.HookT = 0f;
            p.Body.position = from;
            SetMode(p, PropMode.Hooking);
        }

        // Host: this free prop is a floater at this world position from now (on the surface there, kept off the hull), without
        // waiting to find it in the sea. Salvage crates are put into the sea this way.
        public void HostPutInSea(NetProp p, Vector3 world)
        {
            if (p == null || p.Mode != PropMode.Free || p.Holder != -1 || !session.IsHost) return;
            if (!p.Body.isKinematic)
            {
                p.Body.linearVelocity = Vector3.zero;
                p.Body.angularVelocity = Vector3.zero;
            }
            PropSync.SetKinematic(p, true);
            SeaPose pose = CurrentPose;
            var e = E(p);
            e.Local = pose.ToOcean(world);
            e.Local.y = 0f;
            KeepOffHull(e, pose, SimSync.Instance);
            Vector3 w = pose.ToWorld(e.Local);
            p.Body.position = w;
            p.transform.position = w;
            SetMode(p, PropMode.Floating);
        }

        // ---- both ------------------------------------------------------------------------------

        // Every machine places floaters from its own sea pose and sea time: a bob and a slow rock on the surface.
        void LateUpdate()
        {
            if (!session.InSession) return;
            SeaPose pose = CurrentPose;
            var sim = SimSync.Instance;
            float st = SeaClock;
            bool predict = !session.IsHost && sim != null && sim.Sailing;
            foreach (var p in props.All)
            {
                if (!p.Floating) continue;
                var e = E(p);
                Vector3 local = e.Local;
                // The state left the host about half a round trip ago, and has been drifting since.
                if (predict) local.z -= Dinghy.CruiseSpeed * (session.RoundTripSeconds * 0.5f + Time.time - e.LocalAt);
                float ph = p.Id * 1.37f;
                local.y = -0.12f + 0.1f * Mathf.Sin(st * 1.7f + ph);
                Vector3 w = pose.ToWorld(local);
                Quaternion r = pose.TiltInv * Quaternion.Euler(8f * Mathf.Sin(st * 1.3f + ph), ph * 40f, 8f * Mathf.Sin(st * 1.1f + 2f * ph));
                p.Body.position = w;
                p.Body.rotation = r;
                p.transform.SetPositionAndRotation(w, r);
            }
        }

        // Collider and interpolation follow the mode: a floater has no collider (it must not hit the hull) and is placed
        // by transform every frame; a hooking prop flies through the gunwale on its arc; a jammed prop sits in its hole.
        // FixSync sets Jammed and Free through this too.
        internal void SetMode(NetProp p, PropMode mode)
        {
            if (p.Mode == mode) return;
            bool wasFloating = p.Floating;
            var e = E(p);
            p.Mode = mode;
            if (p.Collider != null) p.Collider.enabled = mode == PropMode.Free;
            // Floaters and stowed props are placed by transform every frame (LateUpdate), so they are not interpolated.
            p.Body.interpolation = mode == PropMode.Floating || mode == PropMode.Stowed ? RigidbodyInterpolation.None : e.Interpolation;
            if (wasFloating != p.Floating) FloatingChanged?.Invoke(p, p.Floating);
        }

        // ---- client ----------------------------------------------------------------------------

        // Called by PropSync for each fresh host state, before it applies position and holder.
        void ClientOnState(NetProp p, PropStateMsg m)
        {
            var mode = (PropMode)Math.Min(m.Mode, (byte)PropMode.Stowed);
            if (mode == PropMode.Floating)
            {
                var e = E(p);
                e.Local = new Vector3(m.Pos.x, 0f, m.Pos.z);
                e.LocalAt = Time.time;
            }
            else if (p.Floating) { p.Body.position = m.Pos; p.transform.position = m.Pos; } // out of the sea: start from the host's pose
            SetMode(p, mode);
        }
    }
}
