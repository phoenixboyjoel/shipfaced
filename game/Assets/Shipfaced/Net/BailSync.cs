using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Net
{
    // Bailing, beside SimSync on the Net object (SimSync's RequestScoop and RequestDump forward here).
    // The host owns all of it. A request carries only a bucket's prop id; the sender comes from the session and everything
    // else is the host's own state:
    //   scoop  accepted only when the sender is the host-recorded holder of that prop, the prop is a bucket, the bucket is
    //          empty, the hull is not past the line (Bail does nothing there, so no water would come out), and the host's own
    //          position for the bucket is inside the hull and below the bilge surface at that x, z (InBilge). The bucket gets
    //          8 * clamp01(0.5 + Flood01) litres, never more than is aboard, taken from the hull.
    //   dump   accepted only when the sender holds that bucket and it holds water. Where the host has the bucket decides:
    //          outside the hull footprint, or above the gunwale and beyond the inner face of a side, the water is gone;
    //          anywhere else it goes back into the hull. Either way the bucket ends empty.
    // Bucket.Litres is synced to every window whenever it changes (BucketStateMsg), so the fill shows the same everywhere.
    // A hull reset (SimSync.HostReset) and the end of a session empty every bucket; a joiner is sent every bucket's state.
    public sealed class BailSync : MonoBehaviour
    {
        public const float BilgeToleranceM = 0.1f;   // the bucket's centre may sit this far above the bilge surface and still dip
        const float MinScoopLitres = 0.01f;          // less than this is no water at all

        NetSession session;
        PropSync props;

        void Awake()
        {
            session = GetComponent<NetSession>();
            props = GetComponent<PropSync>();
            session.OnHost<ScoopRequestMsg>(HostOnScoop);
            session.OnHost<DumpRequestMsg>(HostOnDump);
            session.OnClient<BucketStateMsg>(ClientOnState);
            session.PlayerJoined += OnPlayerJoined;
            session.SessionEnded += _ => EmptyAllLocal();
            props.ScenePropsReset += EmptyAllLocal;
        }

        static SimSync Sim => SimSync.Instance;

        // ---- rules (the host decides with these; a player's window uses them only for its prompt) ------------

        // Height of the bilge surface at (x, z): the plane through (0, BilgeHeight(flood), 0) tilted by the sea pose, the way
        // OceanRig draws it (normal Pose.OceanUp).
        public static float BilgeSurfaceY(in SeaPose pose, float flood01, float x, float z)
        {
            Vector3 up = pose.OceanUp;
            return Dinghy.BilgeHeight(flood01) - (up.x * x + up.z * z) / up.y;
        }

        // Inside the hull and below the bilge surface (with the tolerance): a bucket here is dipped in the water.
        public static bool InBilge(in SeaPose pose, float flood01, Vector3 p) =>
            Dinghy.InFootprint(p) && p.y <= BilgeSurfaceY(pose, flood01, p.x, p.z) + BilgeToleranceM;

        // Whether water tipped out at p is lost: outside the hull footprint, or above the gunwale and beyond the inner face
        // of a side.
        public static bool DumpLosesWater(Vector3 p)
        {
            if (!Dinghy.InFootprint(p)) return true;
            bool beyondInnerFace = Mathf.Abs(p.x) > Dinghy.HalfBeam - Dinghy.WallThickness || Mathf.Abs(p.z) > Dinghy.HalfLength - Dinghy.WallThickness;
            return p.y > Dinghy.Gunwale && beyondInnerFace;
        }

        // What a scoop takes: 8 * clamp01(0.5 + Flood01) litres, at most what is aboard.
        public static float ScoopLitres(float flood01) =>
            Mathf.Min(Bucket.Capacity * Mathf.Clamp01(0.5f + flood01), flood01 * HullModel.CapacityLitres / Boat.Current.BucketWorth);

        // ---- everyone ----------------------------------------------------------------------------

        public void RequestScoop(int bucketPropId)
        {
            if (!session.InSession) return;
            session.ToHost(new ScoopRequestMsg { Prop = bucketPropId }, true);
        }

        public void RequestDump(int bucketPropId)
        {
            if (!session.InSession) return;
            session.ToHost(new DumpRequestMsg { Prop = bucketPropId }, true);
        }

        // ---- host --------------------------------------------------------------------------------

        // The bucket the sender holds by host state, for a request naming prop id; null when the request is not valid.
        Bucket HeldBucket(int sender, int propId, out NetProp prop)
        {
            prop = props.ById(propId);
            if (prop == null || prop.Bucket == null || prop.Holder != sender) return null;
            return prop.Bucket;
        }

        void HostOnScoop(int sender, ScoopRequestMsg m)
        {
            var sim = Sim;
            if (!session.IsHost || sim == null) return;
            Bucket bucket = HeldBucket(sender, m.Prop, out NetProp prop);
            if (bucket == null || bucket.Litres > 0f) return;
            HullModel hull = sim.Hull;
            if (hull.PastTheLine) return;   // Bail does nothing there: refuse rather than fill a bucket from nothing
            if (!InBilge(sim.Pose, hull.Flood01, prop.Body.position)) return;
            float litres = ScoopLitres(hull.Flood01);
            if (!(litres >= MinScoopLitres)) return;
            sim.HostBail(litres * Boat.Current.BucketWorth);
            SetLitres(prop, litres);
        }

        void HostOnDump(int sender, DumpRequestMsg m)
        {
            var sim = Sim;
            if (!session.IsHost || sim == null) return;
            Bucket bucket = HeldBucket(sender, m.Prop, out NetProp prop);
            if (bucket == null || !(bucket.Litres > 0f)) return;
            float litres = bucket.Litres;
            SetLitres(prop, 0f);
            if (!DumpLosesWater(prop.Body.position)) sim.HostAddWater(litres * Boat.Current.BucketWorth);
        }

        // Test seam for scenarios only, never gameplay: the host sets what a bucket holds outright, so a full bucket can
        // be looked at without flooding the hull. Does nothing unless the command line has -autotest.
        public void ScenarioFill(NetProp prop, float litres)
        {
            if (!SteamLobby.Automated) return;
            if (!session.IsHost || prop == null || prop.Bucket == null) return;
            SetLitres(prop, Mathf.Clamp(litres, 0f, Bucket.Capacity));
        }

        void SetLitres(NetProp prop, float litres)
        {
            prop.Bucket.Litres = litres;
            session.ToAll(new BucketStateMsg { Prop = prop.Id, Litres = litres }, true);
        }

        // A joiner gets every bucket's state, empty ones included, so whatever it holds locally is always corrected.
        void OnPlayerJoined(int id)
        {
            if (!session.IsHost) return;
            foreach (var p in props.All)
                if (p.Bucket != null) session.To(id, new BucketStateMsg { Prop = p.Id, Litres = p.Bucket.Litres }, true);
        }

        // The hull was reset: every bucket is emptied (the hull's water is gone, so a full bucket must not bring it back),
        // and every window is told, empty buckets included.
        public void HostEmptyAll()
        {
            foreach (var p in props.All)
            {
                if (p.Bucket == null) continue;
                p.Bucket.Litres = 0f;
                session.ToAll(new BucketStateMsg { Prop = p.Id, Litres = 0f }, true);
            }
        }

        // The session ended: on the host and on every client the buckets go back to empty, like the props themselves.
        void EmptyAllLocal()
        {
            foreach (var p in props.All) if (p.Bucket != null) p.Bucket.Litres = 0f;
        }

        // ---- client ------------------------------------------------------------------------------

        void ClientOnState(BucketStateMsg m)
        {
            if (session.IsHost) return; // the host hears its own broadcast too
            NetProp p = props.ById(m.Prop);
            if (p == null || p.Bucket == null) return;
            p.Bucket.Litres = PeerInput.IsFinite(m.Litres) ? Mathf.Clamp(m.Litres, 0f, Bucket.Capacity) : 0f;
        }
    }
}
