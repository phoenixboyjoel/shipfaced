using System;
using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // Every window's Nibblers, beside the dinghy. The host spawns them (HostSpawn) as soon as it is hosting and again after
    // every SimSync.HostReset, and tells every window which exist (NibblerRosterMsg) and what each is doing
    // (NibblerStateMsg); a joiner hears both on join. A window leaving a session removes its Nibblers.
    // Reproducible when pinned: each spawn uses the pinned seed (-seed n, or Seed set by a scenario), else draws a fresh one,
    // so voyages in one session do not replay each other; either way it is logged once per spawn as "Nibbler seed n".
    // Nibbler i of a spawn owns new System.Random(seed + i); the crew steps the brains in spawn order every physics step.
    public sealed class NibblerCrew : MonoBehaviour
    {
        // Nibbler prop ids, far above the scene's props; a new id for every spawn. A client ignores ids outside the range.
        public const int FirstId = 10000, LastId = FirstId + 1000000;
        public static bool IsNibblerId(int id) => id >= FirstId && id <= LastId;

        public static NibblerCrew Instance { get; private set; }

        // -fast on the command line, or a scenario: every rest is FastRestSeconds instead of NibblerBrain's ranges.
        public static bool FastRest;
        // How long a Nibbler stays in one player's hands before it struggles free (a scenario may lengthen it for a step, as
        // with FastRest).
        public static float StruggleSeconds = NibblerBrain.StruggleSeconds;
        // False in an -autotest run until a scenario sets it (and puts it back): no lunge, no anger, no bite, and no number drawn
        // for one. A real launch has it on.
        public static bool Biting;

        public int InitialCount = 1;
        public IReadOnlyList<Nibbler> All => crew;

        internal NetSession Session;
        internal PropSync Props;
        internal FloaterSync Floaters;
        internal FixSync Fixes;
        internal List<NetProp> Crates;     // the loose props; the ones that are not tools, buckets or gadgets are crates
        internal PhysicsMaterial Material;
        internal PlayerSync Players;       // where each player is (a lunge's target, and where the looks face)
        internal CrewVitals Vitals;        // who is out cold, and the bite
        // A pinned seed every spawn uses (-seed n, or a scenario); null (the default) draws a fresh seed for every spawn.
        public int? Seed;
        // The seed the last spawn used (as logged); null before the first spawn.
        public int? SeedInUse { get; private set; }
        // The voyage the last HostSpawn was for (1 is the first of a session); the rests between punches shorten with it.
        public int Voyage { get; private set; } = 1;

        readonly List<Nibbler> crew = new List<Nibbler>();
        int count, nextId = FirstId;
        bool hosting;

        internal bool Simulating => Session != null && Session.IsHost && Session.InSession;

        // Where a body centre stands above the floor, and how far in from the walls a Nibbler stays.
        static float StandY => Nibbler.Height * 0.5f + 0.01f;
        static float InsideX => Dinghy.HalfBeam - Dinghy.WallThickness - Nibbler.Radius - 0.02f;
        static float InsideZ => Dinghy.HalfLength - Dinghy.WallThickness - Nibbler.Radius - 0.02f;

        internal static Vector3 ClampInside(Vector3 p) =>
            new Vector3(Mathf.Clamp(p.x, -InsideX, InsideX), StandY, Mathf.Clamp(p.z, -InsideZ, InsideZ));

        void Awake()
        {
            Instance = this;
            Biting = AutoTest.Arg("-autotest") == null;
            Pressure.On = Biting;   // a person playing gets the harder numbers (Sim/Pressure.cs)
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-fast") >= 0) FastRest = true;
            string seed = AutoTest.Arg("-seed");
            if (seed != null && int.TryParse(seed, out int s)) Seed = s;
        }

        void Start()
        {
            Session.OnClient<NibblerRosterMsg>(ClientOnRoster);
            Session.OnClient<NibblerStateMsg>(ClientOnState);
            Session.PlayerJoined += HostOnJoined;
            Session.SessionEnded += _ => { hosting = false; RemoveAll(); };
            var sim = SimSync.Instance;
            if (sim != null) sim.HostWasReset += () => { if (Simulating) HostSpawn(count, Voyage); };
            if (Fixes != null) Fixes.JamPulled += HostOnJamPulled;
        }

        void OnDestroy()
        {
            if (Fixes != null) Fixes.JamPulled -= HostOnJamPulled;
            if (Instance == this) Instance = null;
        }

        // Host: a player pulled a jammed prop out by hand; a Nibbler bites the hand (Nibbler.HostPulledOut). Any other prop: nothing.
        void HostOnJamPulled(int site, int propId, int player)
        {
            if (!Simulating || !IsNibblerId(propId)) return;
            var s = ById(propId);
            if (s != null) s.HostPulledOut(player);
        }

        void FixedUpdate()
        {
            if (!Simulating) return;
            float dt = Time.fixedDeltaTime;
            HostFollowRamp();
            for (int i = 0; i < crew.Count; i++) if (crew[i] != null) crew[i].HostStep(dt);
        }

        Beat beat;   // host: the part of the voyage the crew was last told of

        // Host, for a person playing: how many are up to something in this part of the voyage, and a rouse as a new one starts.
        void HostFollowRamp()
        {
            var sim = SimSync.Instance;
            if (!Pressure.On || sim == null || !sim.Sailing) return;
            Beat now = Ramp.At(Voyage, sim.Clock.Progress01);
            int awake = Take.On ? Take.Awake(sim.Clock.Progress01 * Take.Seconds) : Ramp.Awake(now, crew.Count);
            for (int i = 0; i < crew.Count; i++)
            {
                if (crew[i] == null) continue;
                bool due = Take.On && crew[i].Dozing && i < awake;   // a take's come out one by one, on the second
                crew[i].Dozing = i >= awake;
                if (due) crew[i].HostRouse(0f);
                else if (now != beat && i < awake) crew[i].HostRouse(Ramp.WakeWithin(now, i));
            }
            beat = now;
        }

        void Update()
        {
            if (!hosting && Simulating) { hosting = true; HostSpawn(InitialCount); }
        }

        // Whether a Nibbler is winding up to punch this site (in this window's view).
        public static bool Targeting(int site)
        {
            if (Instance == null) return false;
            foreach (var s in Instance.crew) if (s != null && s.Phase == NibblerPhase.WindUp && s.TargetSite == site) return true;
            return false;
        }

        public Nibbler ById(int propId)
        {
            foreach (var s in crew) if (s != null && s.Prop != null && s.Prop.Id == propId) return s;
            return null;
        }

        // Host: true for a Nibbler's prop during its dazed second (PropSync.GrabAllowed refuses it then).
        internal bool IsDazed(NetProp p)
        {
            if (p == null || !IsNibblerId(p.Id)) return false;
            for (int i = 0; i < crew.Count; i++) if (crew[i] != null && crew[i].Prop == p) return crew[i].Dazed;
            return false;
        }

        // Host: true for an angry Nibbler's prop (PropSync.GrabAllowed refuses it: nobody can grab it while it is angry).
        internal bool IsAngry(NetProp p)
        {
            if (p == null || !IsNibblerId(p.Id)) return false;
            for (int i = 0; i < crew.Count; i++) if (crew[i] != null && crew[i].Prop == p) return crew[i].Angry;
            return false;
        }

        // Whether a player is in the session (every window).
        internal bool InSession(int player)
        {
            if (Session == null) return false;
            foreach (int id in Session.PlayerIds) if (id == player) return true;
            return false;
        }

        // ---- host --------------------------------------------------------------------------------

        // Host: replaces the crew with n fresh Nibblers at hiding spots beside the crates, for this voyage of the session
        // (below 1 counts as 1). The crew is respawned at this size and voyage after every hull reset. RunFlow calls it at
        // cast-off with NibblerBrain.CountFor(players, voyage).
        public void HostSpawn(int n, int voyage = 1)
        {
            if (!Simulating) return;
            count = Mathf.Clamp(n, 0, NibblerBrain.MaxCount);
            Voyage = Mathf.Max(1, voyage);
            beat = Beat.Calm;
            RemoveAll();
            int seed = Seed ?? (Guid.NewGuid().GetHashCode() & int.MaxValue);   // unpinned: a fresh one every spawn
            SeedInUse = seed;
            Debug.Log("Nibbler seed " + seed + " (" + count + " spawned, voyage " + Voyage + ")");
            var crates = CratesOnDeck();
            for (int i = 0; i < count; i++)
            {
                Vector3 near = crates.Count > 0 ? crates[i % crates.Count].Body.position : Dinghy.Spawn;
                Physics.SyncTransforms();
                Vector3 at = HidingSpotNear(near, null);
                var s = Nibbler.Create(this, Props, Material, nextId++, at, true);
                if (s == null) continue;
                s.HostInit(new System.Random(seed + i));
                crew.Add(s);
            }
            Physics.SyncTransforms();
            Session.ToAll(Roster(), true);
            foreach (var s in crew) Session.ToAll(StateOf(s), true);
        }

        internal void HostSendState(Nibbler s)
        {
            if (Simulating) Session.ToAll(StateOf(s), true);
        }

        void HostOnJoined(int id)
        {
            if (!Simulating) return;
            Session.To(id, Roster(), true);
            foreach (var s in crew) Session.To(id, StateOf(s), true);
        }

        NibblerRosterMsg Roster()
        {
            var m = new NibblerRosterMsg { Props = new int[crew.Count], At = new Vector3[crew.Count] };
            for (int i = 0; i < crew.Count; i++) { m.Props[i] = crew[i].Prop.Id; m.At[i] = crew[i].Prop.Body.position; }
            return m;
        }

        static NibblerStateMsg StateOf(Nibbler s) =>
            new NibblerStateMsg { Prop = s.Prop.Id, Phase = (byte)s.Phase, Site = s.TargetSite, Player = s.TargetPlayer, Angry = s.Angry };

        // How many props a Nibbler may hide beside right now (scenarios).
        internal int HidingPropCount => CratesOnDeck().Count;

        List<NetProp> CratesOnDeck()
        {
            var list = new List<NetProp>();
            if (Crates == null) return list;
            foreach (var p in Crates)
                if (p != null && p.Tool == null && p.Bucket == null && p.Gadget == null && p.Mode == PropMode.Free && p.Holder == -1 && Dinghy.InFootprint(p.Body.position)
                    && (!Dinghy.HasHold || Dinghy.Below(p.Body.position)))   // on a boat with a hold they live below
                    list.Add(p);
            return list;
        }

        // A free spot on the floor beside the crate nearest `from`, preferring the side away from the middle of the boat (behind
        // it, from where the players stand), and not one another Nibbler has claimed. Falls back to the next crate, then to
        // where it is.
        internal Vector3 HidingSpotNear(Vector3 from, Nibbler self)
        {
            var crates = CratesOnDeck();
            crates.Sort((a, b) => Flat(a.Body.position - from).CompareTo(Flat(b.Body.position - from)));
            Collider own = self != null ? self.Prop.Collider : null;
            const float side = 0.3f + Nibbler.Radius + 0.07f;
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

        // Host: the sites the other Nibblers have claimed (reused set; read it before the next call).
        internal HashSet<int> SitesClaimedByOthers(Nibbler self)
        {
            claimedSites.Clear();
            foreach (var s in crew) if (s != null && s != self && s.ClaimedSite >= 0) claimedSites.Add(s.ClaimedSite);
            return claimedSites;
        }

        // Whether another Nibbler has claimed a hiding spot that overlaps this one.
        bool HideSpotClaimed(Vector3 spot, Nibbler self)
        {
            foreach (var s in crew)
            {
                if (s == null || s == self || s.HideClaim == null) continue;
                if (Flat(s.HideClaim.Value - spot) < Nibbler.Radius * 2f + 0.1f) return true;
            }
            return false;
        }

        static readonly Collider[] overlap = new Collider[8];

        static bool Free(Vector3 centre, Collider own)
        {
            float half = Nibbler.Height * 0.5f - Nibbler.Radius;
            Vector3 a = centre + Vector3.down * (half - 0.02f), b = centre + Vector3.up * half;
            int n = Physics.OverlapCapsuleNonAlloc(a, b, Nibbler.Radius, overlap, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (overlap[i] != own) return false;
            return true;
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        // ---- client --------------------------------------------------------------------------------

        void ClientOnRoster(NibblerRosterMsg m)
        {
            // The host is trusted, but a corrupt or mismatched message must not allocate without bound: a roster longer than
            // MaxCount is ignored, so are ids outside the Nibbler range, and this window never holds more than MaxCount.
            if (Session.IsHost || m.Props == null || m.At == null || m.Props.Length != m.At.Length || m.Props.Length > NibblerBrain.MaxCount) return;
            var keep = new HashSet<int>();
            foreach (int id in m.Props) if (IsNibblerId(id)) keep.Add(id);
            for (int i = crew.Count - 1; i >= 0; i--)
            {
                if (crew[i] != null && keep.Contains(crew[i].Prop.Id)) continue;
                Remove(crew[i]);
                crew.RemoveAt(i);
            }
            for (int i = 0; i < m.Props.Length && crew.Count < NibblerBrain.MaxCount; i++)
            {
                if (!IsNibblerId(m.Props[i]) || ById(m.Props[i]) != null) continue;
                Vector3 at = PeerFinite(m.At[i]) ? m.At[i] : Dinghy.Spawn;
                var s = Nibbler.Create(this, Props, Material, m.Props[i], at, false);
                if (s != null) crew.Add(s);
            }
        }

        void ClientOnState(NibblerStateMsg m)
        {
            if (Session.IsHost) return;
            var s = ById(m.Prop);
            if (s == null) return;
            var phase = (NibblerPhase)Math.Min(m.Phase, (byte)NibblerPhase.Growling);
            int site = m.Site >= 0 && m.Site < Dinghy.HoleSites.Length ? m.Site : -1;
            int player = InSession(m.Player) ? m.Player : -1;
            s.SetPhase(phase, site, player, m.Angry);
        }

        static bool PeerFinite(Vector3 v) => !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z)
            && !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);

        // ---- both ----------------------------------------------------------------------------------

        void RemoveAll()
        {
            foreach (var s in crew) Remove(s);
            crew.Clear();
        }

        void Remove(Nibbler s)
        {
            if (s == null) return;
            if (s.Prop != null) Props.Unregister(s.Prop);
            Destroy(s.gameObject);
        }
    }
}
