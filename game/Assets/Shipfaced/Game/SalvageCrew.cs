using System;
using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // Every window's salvage crates in the sea. The host draws a voyage's schedule at cast-off (SalvagePlan, from the pinned seed
    // or a fresh one, logged as "Salvage seed n (k crates)"), counts real seconds under way, and with Auto on puts each crate
    // into the sea SalvageRules.SpawnAheadM ahead of the bow when its time comes (HostSpawnAt), as a floater (FloaterSync).
    // A floating crate more than SalvageRules.RemoveAsternM astern of the stern is removed for good, and every crate goes on a
    // voyage reset (SimSync.HostWasReset). The host tells every window which crates exist (SalvageRosterMsg) whenever that
    // changes, and a joiner on join; floaters' positions travel in PropSync's state as for any floater. A window leaving a
    // session removes its crates. Auto is off in an -autotest run, so automated runs meet crates only when a scenario asks.
    public sealed class SalvageCrew : MonoBehaviour
    {
        // Salvage crate prop ids, above the Nibblers' range; a new id for every crate. A client ignores ids outside the range.
        public const int FirstId = 2000000, LastId = FirstId + 1000000;
        // A roster longer than this is ignored, and a window never holds more (a schedule holds about ten a voyage).
        const int MaxAlive = 64;

        public static SalvageCrew Instance { get; private set; }
        public static bool IsSalvageId(int id) => id >= FirstId && id <= LastId;

        internal NetSession Session;
        internal PropSync Props;
        internal FloaterSync Floaters;
        internal PlayerSync Players;   // who holds a crate, and where they stand (AboardCount)
        internal PhysicsMaterial Material;

        // Crates from the schedule. False in an -autotest run until a scenario sets it.
        public bool Auto = true;
        // A pinned seed every voyage uses (-seed n, or a scenario); null (the default) draws a fresh seed each voyage.
        public int? Seed;
        // The seed the last voyage's schedule used (as logged); null before the first.
        public int? SeedInUse { get; private set; }
        // Host: real seconds under way this voyage.
        public float SailedSeconds { get; private set; }
        // Host: this voyage's schedule (empty before cast-off).
        public IReadOnlyList<SalvageDrop> Plan => plan;
        // Every live salvage crate on this window.
        public IReadOnlyList<NetProp> All => crates;

        readonly List<NetProp> crates = new List<NetProp>();
        readonly List<SalvageDrop> plan = new List<SalvageDrop>();
        int nextId = FirstId, nextDrop;

        bool Simulating => Session != null && Session.IsHost && Session.InSession;

        void Awake()
        {
            Instance = this;
            Auto = AutoTest.Arg("-autotest") == null;
            string seed = AutoTest.Arg("-seed");
            if (seed != null && int.TryParse(seed, out int s)) Seed = s;
        }

        void Start()
        {
            Session.OnClient<SalvageRosterMsg>(ClientOnRoster);
            Session.PlayerJoined += HostOnJoined;
            Session.SessionEnded += _ => { RemoveAll(); ClearPlan(); };
            var sim = SimSync.Instance;
            if (sim != null)
            {
                sim.HostWasReset += () => { if (Simulating) HostRemoveAll(); };
                sim.PhaseChanged += OnPhase;
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ---- host --------------------------------------------------------------------------------

        void OnPhase(VoyagePhase phase)
        {
            if (!Simulating || phase != VoyagePhase.Sailing) return;
            var sim = SimSync.Instance;
            SailedSeconds = 0f;
            nextDrop = 0;
            int seed = Seed ?? (Guid.NewGuid().GetHashCode() & int.MaxValue);   // unpinned: a fresh one every voyage
            SeedInUse = seed;
            plan.Clear();
            plan.AddRange(SalvagePlan.Draw(seed, VoyageClock.Seconds / sim.ClockScale));
            Debug.Log("Salvage seed " + seed + " (" + plan.Count + " crates)");
        }

        void FixedUpdate()
        {
            if (!Simulating) return;
            var sim = SimSync.Instance;
            if (sim != null && sim.Sailing)
            {
                SailedSeconds += Time.fixedDeltaTime;
                // A drop whose time has passed is used up whether or not it was spawned, so turning Auto on mid-voyage
                // does not release a burst of past drops.
                while (nextDrop < plan.Count && plan[nextDrop].AtSeconds <= SailedSeconds)
                {
                    SalvageDrop d = plan[nextDrop++];
                    if (Auto) HostSpawnAt(d.Starboard, d.OutM, SalvageRules.SpawnAheadM);
                }
            }
            bool removed = false;
            float asternZ = -(Dinghy.HalfLength + SalvageRules.RemoveAsternM);
            for (int i = crates.Count - 1; i >= 0; i--)
            {
                NetProp p = crates[i];
                if (p == null) { crates.RemoveAt(i); removed = true; continue; }
                if (!p.Floating || p.transform.position.z >= asternZ) continue;
                Remove(p);
                crates.RemoveAt(i);
                removed = true;
            }
            if (removed) Session.ToAll(Roster(), true);
        }

        // Host: a salvage crate in the sea at world x = +-(Dinghy.HalfBeam + outM) (starboard is +x), z = Dinghy.HalfLength +
        // aheadM, on the surface, as a floater; null if not hosting or the window already holds MaxAlive.
        public NetProp HostSpawnAt(bool starboard, float outM, float aheadM)
        {
            if (!Simulating || crates.Count >= MaxAlive || nextId > LastId) return null;
            float x = (Dinghy.HalfBeam + outM) * (starboard ? 1f : -1f);
            Vector3 at = new Vector3(x, 0f, Dinghy.HalfLength + aheadM);
            NetProp p = SalvageCrate.Create(Props, Material, nextId++, at, true);
            if (p == null) return null;
            Floaters.HostPutInSea(p, at);
            crates.Add(p);
            Session.ToAll(Roster(), true);
            return p;
        }

        // Host: every salvage crate gone and the schedule emptied; every window is told.
        public void HostRemoveAll()
        {
            if (!Simulating) return;
            RemoveAll();
            ClearPlan();
            Session.ToAll(Roster(), true);
        }

        void HostOnJoined(int id)
        {
            if (Simulating) Session.To(id, Roster(), true);
        }

        SalvageRosterMsg Roster()
        {
            var m = new SalvageRosterMsg { Props = new int[crates.Count], At = new Vector3[crates.Count] };
            for (int i = 0; i < crates.Count; i++) { m.Props[i] = crates[i].Id; m.At[i] = crates[i].transform.position; }
            return m;
        }

        void ClearPlan()
        {
            plan.Clear();
            nextDrop = 0;
            SailedSeconds = 0f;
        }

        // ---- client --------------------------------------------------------------------------------

        void ClientOnRoster(SalvageRosterMsg m)
        {
            // The host is trusted, but a corrupt or mismatched message must not allocate without bound: a roster longer than
            // MaxAlive is ignored, so are ids outside the salvage range, and this window never holds more than MaxAlive.
            if (Session.IsHost || m.Props == null || m.At == null || m.Props.Length != m.At.Length || m.Props.Length > MaxAlive) return;
            var keep = new HashSet<int>();
            foreach (int id in m.Props) if (IsSalvageId(id)) keep.Add(id);
            for (int i = crates.Count - 1; i >= 0; i--)
            {
                if (crates[i] != null && keep.Contains(crates[i].Id)) continue;
                Remove(crates[i]);
                crates.RemoveAt(i);
            }
            for (int i = 0; i < m.Props.Length && crates.Count < MaxAlive; i++)
            {
                if (!IsSalvageId(m.Props[i]) || ById(m.Props[i]) != null) continue;
                Vector3 at = Finite(m.At[i]) ? m.At[i] : new Vector3(0f, 0f, Dinghy.HalfLength + SalvageRules.SpawnAheadM);
                NetProp p = SalvageCrate.Create(Props, Material, m.Props[i], at, false);
                if (p != null) crates.Add(p);
            }
        }

        static bool Finite(Vector3 v) => !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z)
            && !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);

        NetProp ById(int id)
        {
            foreach (var p in crates) if (p != null && p.Id == id) return p;
            return null;
        }

        // ---- both ----------------------------------------------------------------------------------

        // Any window: salvage crates that are Free and aboard. A loose crate is aboard inside Dinghy.InFootprint. A held crate
        // is aboard when its holder is not swimming and the holder's body is inside Dinghy.InFootprint, wherever the crate
        // itself is (it rides HoldDistanceM ahead of the eye, so a player on deck facing a side holds it out over the sea);
        // if this window draws no body for the holder, the crate's own position decides. Jammed into a hole, flying on the
        // hook (Hooking) or floating, a crate is not aboard. Modes and holders are the host's, mirrored, and each window
        // judges a holder by the body it draws, so a joiner counts what the host counts once poses have arrived; the pay uses
        // the host's count only.
        public int AboardCount()
        {
            int n = 0;
            foreach (var p in crates)
                if (p != null && p.Mode == PropMode.Free && Aboard(p)) n++;
            return n;
        }

        bool Aboard(NetProp p)
        {
            if (p.Holder == -1 || Players == null) return Dinghy.InFootprint(p.Body.position);
            if (Players.IsSwimming(p.Holder)) return false;
            Transform body = Players.AvatarOf(p.Holder);
            return Dinghy.InFootprint(body != null ? body.position : p.Body.position);
        }

        void RemoveAll()
        {
            foreach (var p in crates) Remove(p);
            crates.Clear();
        }

        void Remove(NetProp p)
        {
            if (p == null) return;
            GameObject g = p.gameObject;
            Props.Unregister(p);
            Destroy(g);
        }
    }
}
