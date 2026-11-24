using System;
using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // Every window's Scuttlers, beside the dinghy. The host spawns them (HostSpawn) as soon as it is hosting and again after
    // every SimSync.HostReset, and tells every window which exist (ScuttlerRosterMsg) and what each is doing
    // (ScuttlerStateMsg); a joiner hears both on join. A window leaving a session removes its Scuttlers.
    // Reproducible when pinned: each spawn uses the pinned seed (-seed n, or Seed set by a scenario), else draws a fresh one,
    // so voyages in one session do not replay each other; either way it is logged once per spawn as "Scuttler seed n".
    // Scuttler i of a spawn owns new System.Random(seed + i); the crew steps the brains in spawn order every physics step.
    public sealed class ScuttlerCrew : MonoBehaviour
    {
        // Scuttler prop ids, far above the scene's props; a new id for every spawn. A client ignores ids outside the range.
        public const int FirstId = 10000, LastId = FirstId + 1000000;
        public static bool IsScuttlerId(int id) => id >= FirstId && id <= LastId;

        public static ScuttlerCrew Instance { get; private set; }

        // -fast on the command line, or a scenario: the rest between punches is FastRestSeconds instead of RestMin to RestMax.
        public static bool FastRest;

        public int InitialCount = 1;
        public IReadOnlyList<Scuttler> All => crew;

        internal NetSession Session;
        internal PropSync Props;
        internal FloaterSync Floaters;
        internal FixSync Fixes;
        internal List<NetProp> Crates;     // the loose props; the ones that are not tools or buckets are crates
        internal PhysicsMaterial Material;
        // A pinned seed every spawn uses (-seed n, or a scenario); null (the default) draws a fresh seed for every spawn.
        public int? Seed;
        // The seed the last spawn used (as logged); null before the first spawn.
        public int? SeedInUse { get; private set; }

        readonly List<Scuttler> crew = new List<Scuttler>();
        int count, nextId = FirstId;
        bool hosting;

        internal bool Simulating => Session != null && Session.IsHost && Session.InSession;

        // Where a body centre stands above the floor, and how far in from the walls a Scuttler stays.
        static float StandY => Scuttler.Height * 0.5f + 0.01f;
        const float InsideX = Dinghy.HalfBeam - Dinghy.WallThickness - Scuttler.Radius - 0.02f;
        const float InsideZ = Dinghy.HalfLength - Dinghy.WallThickness - Scuttler.Radius - 0.02f;

        internal static Vector3 ClampInside(Vector3 p) =>
            new Vector3(Mathf.Clamp(p.x, -InsideX, InsideX), StandY, Mathf.Clamp(p.z, -InsideZ, InsideZ));

        void Awake()
        {
            Instance = this;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-fast") >= 0) FastRest = true;
            string seed = AutoTest.Arg("-seed");
            if (seed != null && int.TryParse(seed, out int s)) Seed = s;
        }

        void Start()
        {
            Session.OnClient<ScuttlerRosterMsg>(ClientOnRoster);
            Session.OnClient<ScuttlerStateMsg>(ClientOnState);
            Session.PlayerJoined += HostOnJoined;
            Session.SessionEnded += _ => { hosting = false; RemoveAll(); };
            var sim = SimSync.Instance;
            if (sim != null) sim.HostWasReset += () => { if (Simulating) HostSpawn(count); };
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void FixedUpdate()
        {
            if (!Simulating) return;
            float dt = Time.fixedDeltaTime;
            for (int i = 0; i < crew.Count; i++) if (crew[i] != null) crew[i].HostStep(dt);
        }

        void Update()
        {
            if (!hosting && Simulating) { hosting = true; HostSpawn(InitialCount); }
        }

        // Whether a Scuttler is winding up to punch this site (in this window's view).
        public static bool Targeting(int site)
        {
            if (Instance == null) return false;
            foreach (var s in Instance.crew) if (s != null && s.Phase == ScuttlerPhase.WindUp && s.TargetSite == site) return true;
            return false;
        }

        public Scuttler ById(int propId)
        {
            foreach (var s in crew) if (s != null && s.Prop != null && s.Prop.Id == propId) return s;
            return null;
        }

        // ---- host --------------------------------------------------------------------------------

        // Host: replaces the crew with n fresh Scuttlers at hiding spots beside the crates (the crew is respawned at this
        // size after every hull reset). A later task calls it with ScuttlerBrain.CountFor(players) at cast-off.
        public void HostSpawn(int n)
        {
            if (!Simulating) return;
            count = Mathf.Clamp(n, 0, ScuttlerBrain.MaxCount);
            RemoveAll();
            int seed = Seed ?? (Guid.NewGuid().GetHashCode() & int.MaxValue);   // unpinned: a fresh one every spawn
            SeedInUse = seed;
            Debug.Log("Scuttler seed " + seed + " (" + count + " spawned)");
            var crates = CratesOnDeck();
            for (int i = 0; i < count; i++)
            {
                Vector3 near = crates.Count > 0 ? crates[i % crates.Count].Body.position : Dinghy.Spawn;
                Physics.SyncTransforms();
                Vector3 at = HidingSpotNear(near, null);
                var s = Scuttler.Create(this, Props, Material, nextId++, at, true);
                if (s == null) continue;
                s.HostInit(new System.Random(seed + i));
                crew.Add(s);
            }
            Physics.SyncTransforms();
            Session.ToAll(Roster(), true);
            foreach (var s in crew) Session.ToAll(StateOf(s), true);
        }

        internal void HostSendState(Scuttler s)
        {
            if (Simulating) Session.ToAll(StateOf(s), true);
        }

        void HostOnJoined(int id)
        {
            if (!Simulating) return;
            Session.To(id, Roster(), true);
            foreach (var s in crew) Session.To(id, StateOf(s), true);
        }

        ScuttlerRosterMsg Roster()
        {
            var m = new ScuttlerRosterMsg { Props = new int[crew.Count], At = new Vector3[crew.Count] };
            for (int i = 0; i < crew.Count; i++) { m.Props[i] = crew[i].Prop.Id; m.At[i] = crew[i].Prop.Body.position; }
            return m;
        }

        static ScuttlerStateMsg StateOf(Scuttler s) => new ScuttlerStateMsg { Prop = s.Prop.Id, Phase = (byte)s.Phase, Site = s.TargetSite };

        List<NetProp> CratesOnDeck()
        {
            var list = new List<NetProp>();
            if (Crates == null) return list;
            foreach (var p in Crates)
                if (p != null && p.Tool == null && p.Bucket == null && p.Mode == PropMode.Free && p.Holder == -1 && Dinghy.InFootprint(p.Body.position))
                    list.Add(p);
            return list;
        }

        // A free spot on the floor beside the crate nearest `from`, preferring the side away from the middle of the boat (behind
        // it, from where the players stand), and not one another Scuttler has claimed. Falls back to the next crate, then to
        // where it is.
        internal Vector3 HidingSpotNear(Vector3 from, Scuttler self)
        {
            var crates = CratesOnDeck();
            crates.Sort((a, b) => Flat(a.Body.position - from).CompareTo(Flat(b.Body.position - from)));
            Collider own = self != null ? self.Prop.Collider : null;
            const float side = 0.3f + Scuttler.Radius + 0.07f;
            var offsets = new List<Vector3> { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
            foreach (var c in crates)
            {
                Vector3 cp = c.Body.position;
                Vector3 away = new Vector3(cp.x, 0f, cp.z);
                offsets.Sort((a, b) => Vector3.Dot(b, away).CompareTo(Vector3.Dot(a, away)));
                foreach (var o in offsets)
                {
                    Vector3 spot = new Vector3(cp.x, 0f, cp.z) + o * side;
                    if (Mathf.Abs(spot.x) > InsideX || Mathf.Abs(spot.z) > InsideZ) continue;
                    spot.y = StandY;
                    if (!HideSpotClaimed(spot, self) && Free(spot, own)) return spot;
                }
            }
            return ClampInside(from);
        }

        readonly HashSet<int> claimedSites = new HashSet<int>();

        // Host: the sites the other Scuttlers have claimed (reused set; read it before the next call).
        internal HashSet<int> SitesClaimedByOthers(Scuttler self)
        {
            claimedSites.Clear();
            foreach (var s in crew) if (s != null && s != self && s.ClaimedSite >= 0) claimedSites.Add(s.ClaimedSite);
            return claimedSites;
        }

        // Whether another Scuttler has claimed a hiding spot that overlaps this one.
        bool HideSpotClaimed(Vector3 spot, Scuttler self)
        {
            foreach (var s in crew)
            {
                if (s == null || s == self || s.HideClaim == null) continue;
                if (Flat(s.HideClaim.Value - spot) < Scuttler.Radius * 2f + 0.1f) return true;
            }
            return false;
        }

        static readonly Collider[] overlap = new Collider[8];

        static bool Free(Vector3 centre, Collider own)
        {
            float half = Scuttler.Height * 0.5f - Scuttler.Radius;
            Vector3 a = centre + Vector3.down * (half - 0.02f), b = centre + Vector3.up * half;
            int n = Physics.OverlapCapsuleNonAlloc(a, b, Scuttler.Radius, overlap, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (overlap[i] != own) return false;
            return true;
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        // ---- client --------------------------------------------------------------------------------

        void ClientOnRoster(ScuttlerRosterMsg m)
        {
            // The host is trusted, but a corrupt or mismatched message must not allocate without bound: a roster longer than
            // MaxCount is ignored, so are ids outside the Scuttler range, and this window never holds more than MaxCount.
            if (Session.IsHost || m.Props == null || m.At == null || m.Props.Length != m.At.Length || m.Props.Length > ScuttlerBrain.MaxCount) return;
            var keep = new HashSet<int>();
            foreach (int id in m.Props) if (IsScuttlerId(id)) keep.Add(id);
            for (int i = crew.Count - 1; i >= 0; i--)
            {
                if (crew[i] != null && keep.Contains(crew[i].Prop.Id)) continue;
                Remove(crew[i]);
                crew.RemoveAt(i);
            }
            for (int i = 0; i < m.Props.Length && crew.Count < ScuttlerBrain.MaxCount; i++)
            {
                if (!IsScuttlerId(m.Props[i]) || ById(m.Props[i]) != null) continue;
                Vector3 at = PeerFinite(m.At[i]) ? m.At[i] : Dinghy.Spawn;
                var s = Scuttler.Create(this, Props, Material, m.Props[i], at, false);
                if (s != null) crew.Add(s);
            }
        }

        void ClientOnState(ScuttlerStateMsg m)
        {
            if (Session.IsHost) return;
            var s = ById(m.Prop);
            if (s == null) return;
            var phase = (ScuttlerPhase)Math.Min(m.Phase, (byte)ScuttlerPhase.Jammed);
            int site = m.Site >= 0 && m.Site < Dinghy.HoleSites.Length ? m.Site : -1;
            s.SetPhase(phase, site);
        }

        static bool PeerFinite(Vector3 v) => !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z)
            && !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);

        // ---- both ----------------------------------------------------------------------------------

        void RemoveAll()
        {
            foreach (var s in crew) Remove(s);
            crew.Clear();
        }

        void Remove(Scuttler s)
        {
            if (s == null) return;
            if (s.Prop != null) Props.Unregister(s.Prop);
            Destroy(s.gameObject);
        }
    }
}
