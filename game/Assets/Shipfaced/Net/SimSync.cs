using System;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Net
{
    // The hull, the voyage clock and the sea pose, the same on every machine.
    // The authority (the host, or a window not in a session) owns one HullModel and one VoyageClock, ticks both in
    // FixedUpdate, and sends a SimSnapshot reliably at 10 Hz and on every discrete change. A client never mutates
    // its hull: it rebuilds a read-only copy from each snapshot, so Hull, Clock and Pose read the same on both sides. The
    // one exception is a reset to the dock (ClientResetToDock, from the run flow's DockResetMsg), which puts the fresh hull
    // in place at once; Epoch keeps a snapshot from before that reset from bringing the old hull back.
    // Sea time advances with Time.deltaTime everywhere; a client eases its own toward the host's.
    // Fixing holes (who is fixing what, progress, jammed props, tool uses) is FixSync's, on the same object; the three
    // fix calls here forward to it. Bailing (scoop and dump with buckets) is BailSync's, the same way.
    // The host's voyage clock ticks at ClockScale times real time (the run flow's -fast); the hull always at real time.
    // When a session ends, on the host and on every client alike, the hull and clock go back to a fresh dry hull at the
    // dock, so a client's mirrored copy never carries on under host rules once it is the authority again.
    [DefaultExecutionOrder(-100)]
    public sealed class SimSync : MonoBehaviour
    {
        const float SendInterval = 0.1f;
        const float SinkExtraRate = 0.12f, SinkExtraMax = 3f;   // m/s and m, once the hull is Sunk
        const float SeaTimeEaseRate = 2f;                        // 1/s
        const float SeaTimeSnapError = 1f;                       // s; larger errors jump instead of easing

        public static SimSync Instance { get; private set; }

        public HullModel Hull { get; private set; }
        public VoyageClock Clock { get; private set; }
        public SeaPose Pose => SeaMath.Evaluate(Inputs, Dinghy.SeaResponse);   // the dinghy rides the swell
        public float SeaIntensity { get => intensity; set => HostSetSeaIntensity(value); }   // host sets
        public float SeaTime { get; private set; }
        public float SinkExtra { get; private set; }
        public float ListSide { get; private set; } = 1f;
        // Host: the voyage clock ticks dt * ClockScale (1 normally; the run flow's -fast makes 300 s take 40 s).
        public float ClockScale { get => clockScale; set => clockScale = value > 0f && !float.IsInfinity(value) ? value : 1f; }
        // Host: while true the hull stops ticking once the voyage has ended (Arrived or Sunk), so the boat a crew brought in
        // does not go on flooding under the payout screen. The run flow sets it; scenarios without it keep the old rule.
        public bool HullRestsAfterVoyage { get; set; }
        // The hull's reset count. The host bumps it in HostReset and stamps every snapshot with it; a client keeps the newest
        // it has seen (from a snapshot or a DockResetMsg) and drops snapshots stamped with an older one, so a hull from
        // before a reset can never come back after it, whatever order the messages arrive in. 0 again when a session ends.
        public int Epoch { get; private set; }

        public event Action<int> SiteChanged;
        public event Action<VoyagePhase> PhaseChanged;
        // Host: raised at the end of HostReset (Nibblers are removed and spawned afresh).
        public event Action HostWasReset;

        public SeaInputs Inputs => new SeaInputs
        {
            Time = SeaTime, Intensity = intensity, Flood01 = Hull.Flood01, ListSide = ListSide, SinkExtra = SinkExtra,
        };

        NetSession session;
        float intensity;
        float clockScale = 1f;
        float nextSend;
        bool dirty;
        float seaTimeError;
        byte[] lastState, lastFix, lastHits;
        VoyagePhase lastPhase;

        // The host, or a window that is not in a session at all.
        bool Authority => session == null || !session.IsClient;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("SimSync: a second sim object was created and removed");
                Destroy(this);
                return;
            }
            Instance = this;
            session = GetComponent<NetSession>();
            if (session == null) session = NetSession.Instance;
            Hull = new HullModel(Dinghy.HoleSites);
            Clock = new VoyageClock();
            int n = Hull.Sites.Count;
            lastState = new byte[n];
            lastFix = new byte[n];
            lastHits = new byte[n];
            // A change of boat: a hull with that boat's sites, at once, so nothing reads the old one's.
            Boat.Changed += OnBoatChanged;
            if (session != null)
            {
                session.OnClient<SimSnapshot>(OnSnapshot);
                session.PlayerJoined += _ => dirty = true;
                session.SessionEnded += _ => LocalReset();
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ---- host --------------------------------------------------------------------------------

        public void HostHit(int siteId)
        {
            if (!Authority) return;
            Hull.Hit(siteId);
            Changed();
        }

        // Applies a fix as the host's FixSync completes it (false when HullModel.ApplyFix refuses).
        public bool HostApplyFix(int siteId, FixKind kind)
        {
            if (!Authority || !Hull.ApplyFix(siteId, kind)) return false;
            Changed();
            return true;
        }

        // Pulls a fix out (a jammed prop pulled free with Use).
        public bool HostRemoveFix(int siteId)
        {
            if (!Authority || !Hull.RemoveFix(siteId)) return false;
            Changed();
            return true;
        }

        // Takes water out of the hull / puts water back (a bucket scooped or tipped in); the host's BailSync calls these.
        public void HostBail(float litres)
        {
            if (!Authority) return;
            Hull.Bail(litres);
            dirty = true;
            Changed();
        }

        public void HostAddWater(float litres)
        {
            if (!Authority) return;
            Hull.AddWater(litres);
            dirty = true;
            Changed();
        }

        public void HostSetSeaIntensity(float value)
        {
            if (!Authority) return;
            float v = Mathf.Clamp(value, 0f, 3f);
            if (v != intensity) dirty = true;
            intensity = v;
        }

        // Gets the voyage under way (Dock to Sailing). The run flow calls it; scenarios call it to start sailing.
        public void HostCastOff()
        {
            if (!Authority) return;
            Clock.CastOff();
            Changed();
        }

        // True while the boat is under way, so it leaves swimmers and floaters behind.
        public bool Sailing => Clock.Phase == VoyagePhase.Sailing;

        void OnBoatChanged()
        {
            if (this == null) { Boat.Changed -= OnBoatChanged; return; }
            Hull = new HullModel(Dinghy.HoleSites);
            int n = Hull.Sites.Count;
            lastState = new byte[n];
            lastFix = new byte[n];
            lastHits = new byte[n];
            dirty = true;
        }

        // A fresh hull and clock; the sea keeps its time and intensity.
        public void HostReset()
        {
            if (!Authority) return;
            Epoch++;
            Hull = new HullModel(Dinghy.HoleSites);
            Clock.Reset();
            SinkExtra = 0f;
            if (Bailing != null) Bailing.HostEmptyAll();   // the hull's water is gone: so is what the buckets held
            Changed();
            HostWasReset?.Invoke();
        }

        // Client: the host reset the hull to the dock (Sail Again, DockResetMsg with the host's new epoch). The mirrored hull
        // becomes the fresh one at once, before the player is put back aboard, instead of waiting for the next snapshot;
        // snapshots from before the reset are dropped from now on. A reset older than what this window has seen is ignored.
        public void ClientResetToDock(int epoch)
        {
            if (Authority || epoch < Epoch) return;
            Epoch = epoch;
            Hull = new HullModel(Dinghy.HoleSites);
            Clock.Reset();
            SinkExtra = 0f;
            ListSide = 1f;
            RaiseEvents();
        }

        // The session ended: a fresh hull and clock at the dock in this window, whoever it was. Sea time and intensity stay.
        void LocalReset()
        {
            Epoch = 0;
            Hull = new HullModel(Dinghy.HoleSites);
            Clock.Reset();
            SinkExtra = 0f;
            ListSide = 1f;
            seaTimeError = 0f;
            dirty = false;
            RaiseEvents();
        }

        // Whether a hole site is below the outside water surface.
        public bool SiteUnderWater(HoleSite site)
        {
            Vector3 p = site.LocalPos;
            return p.y < Pose.WaterHeightAt(p.x, p.z);
        }

        void FixedUpdate()
        {
            if (!Authority) return;
            float dt = Time.fixedDeltaTime;
            bool ended = Clock.Phase == VoyagePhase.Arrived || Clock.Phase == VoyagePhase.Sunk;
            if (!(ended && HullRestsAfterVoyage)) Hull.Tick(dt, SiteUnderWater);
            Clock.Tick(dt * clockScale, Hull.Sunk);
            if (Hull.Sunk) SinkExtra = Mathf.Min(SinkExtraMax, SinkExtra + SinkExtraRate * dt);
            Changed();

            if (session == null || !session.IsHost || !session.InSession || ScenarioWithholdSnapshots) return;
            if (dirty || Time.unscaledTime >= nextSend) Send();
        }

        // Test seam for scenarios only, never gameplay: while true the host sends no snapshots, so a scenario can make a
        // message arrive before the hull it belongs with. It stays false unless the command line has -autotest.
        public static bool ScenarioWithholdSnapshots
        {
            get => withholdSnapshots;
            set => withholdSnapshots = value && Array.IndexOf(Environment.GetCommandLineArgs(), "-autotest") >= 0;
        }
        static bool withholdSnapshots;

        // The boat lists toward the side with more leaking holes: +1 when their x positions sum to >= 0.
        float ComputeListSide()
        {
            float sum = 0f;
            foreach (var s in Hull.Sites) if (s.Leaking) sum += s.LocalPos.x;
            return sum >= 0f ? 1f : -1f;
        }

        // Host: recomputes the list side and raises events for anything discrete that changed since the last call.
        void Changed()
        {
            float side = ComputeListSide();
            if (side != ListSide) { ListSide = side; dirty = true; }
            if (RaiseEvents()) dirty = true;
        }

        void Send()
        {
            dirty = false;
            nextSend = Time.unscaledTime + SendInterval;
            int n = Hull.Sites.Count;
            var m = new SimSnapshot
            {
                Epoch = Epoch, SeaTime = SeaTime, Intensity = intensity, Flood = Hull.Flood01, SinkExtra = SinkExtra, ListSide = ListSide,
                Progress = Clock.Progress01, Phase = (byte)Clock.Phase, PastTheLine = Hull.PastTheLine, Sunk = Hull.Sunk,
                SiteState = new byte[n], SiteFix = new byte[n], SiteHits = new byte[n],
            };
            for (int i = 0; i < n; i++)
            {
                var s = Hull.Sites[i];
                m.SiteState[i] = (byte)s.State;
                m.SiteFix[i] = (byte)s.Fix;
                m.SiteHits[i] = (byte)Mathf.Clamp(s.FixHitsLeft, 0, 255);
            }
            session.ToAll(m, true);
        }

        // ---- fixing (FixSync) ----------------------------------------------------------------------

        FixSync fixes; // looked up lazily: Boot adds it after this component
        FixSync Fixes => fixes != null ? fixes : fixes = GetComponent<FixSync>();

        // Sent while Use is held on a site, 10 Hz (the caller paces it); holdingUse false once when it is let go.
        public void RequestFixProgress(int siteId, bool holdingUse) { if (Fixes != null) Fixes.RequestFixProgress(siteId, holdingUse); }

        // Host-owned fix progress on a site, 0 to 1, the same in every window.
        public float FixProgress01(int siteId) => Fixes != null ? Fixes.Progress01(siteId) : 0f;

        // The player fixing a site, -1 when nobody.
        public int FixerOf(int siteId) => Fixes != null ? Fixes.FixerOf(siteId) : -1;

        // ---- bailing (BailSync) ----------------------------------------------------------------------

        BailSync bailing; // looked up lazily: Boot adds it after this component
        BailSync Bailing => bailing != null ? bailing : bailing = GetComponent<BailSync>();

        // Use with an empty bucket in hand: asks the host to scoop water into it. Only the prop id is sent.
        public void RequestScoop(int bucketPropId) { if (Bailing != null) Bailing.RequestScoop(bucketPropId); }

        // Use with a bucket holding water: asks the host to tip it out where the host has the bucket. Only the prop id is sent.
        public void RequestDump(int bucketPropId) { if (Bailing != null) Bailing.RequestDump(bucketPropId); }

        // ---- client ------------------------------------------------------------------------------

        void OnSnapshot(SimSnapshot m)
        {
            if (Authority) return; // the host hears its own broadcast too
            int n = Hull.Sites.Count;
            if (m.SiteState == null || m.SiteFix == null || m.SiteHits == null
                || m.SiteState.Length != n || m.SiteFix.Length != n || m.SiteHits.Length != n) return;
            if (m.Epoch < Epoch) return;   // a hull from before a reset this window already knows of
            Epoch = m.Epoch;

            intensity = Mathf.Clamp(Finite(m.Intensity), 0f, 3f);
            SinkExtra = Mathf.Clamp(Finite(m.SinkExtra), 0f, SinkExtraMax);
            ListSide = m.ListSide < 0f ? -1f : 1f;
            Hull.MirrorState(Finite(m.Flood), m.PastTheLine, m.Sunk);
            for (int i = 0; i < n; i++)
            {
                var s = Hull.Sites[i];
                s.State = (HoleState)Math.Min(m.SiteState[i], (byte)HoleState.Large);
                s.Fix = (FixKind)Math.Min(m.SiteFix[i], (byte)FixKind.Plank);
                s.FixHitsLeft = m.SiteHits[i];
            }
            MirrorClock((VoyagePhase)Math.Min(m.Phase, (byte)VoyagePhase.Sunk), Mathf.Clamp01(Finite(m.Progress)));

            // The snapshot's sea time is about half a round trip old by now.
            float target = Finite(m.SeaTime) + session.RoundTripSeconds * 0.5f;
            seaTimeError = target - SeaTime;
            if (Mathf.Abs(seaTimeError) > SeaTimeSnapError) { SeaTime = target; seaTimeError = 0f; }

            RaiseEvents();
        }

        void MirrorClock(VoyagePhase phase, float progress)
        {
            Clock.Reset();
            if (phase == VoyagePhase.Dock) return;
            Clock.CastOff();
            Clock.Tick(phase == VoyagePhase.Arrived ? VoyageClock.Seconds : progress * VoyageClock.Seconds, false);
            if (phase == VoyagePhase.Sunk) Clock.Tick(0f, true);
        }

        static float Finite(float v) => float.IsNaN(v) || float.IsInfinity(v) ? 0f : v;

        // ---- both --------------------------------------------------------------------------------

        void Update()
        {
            float dt = Time.deltaTime;
            if (Authority) { SeaTime += dt; return; }
            float correction = seaTimeError * (1f - Mathf.Exp(-SeaTimeEaseRate * dt));
            seaTimeError -= correction;
            SeaTime += dt + correction;
        }

        // Raises SiteChanged for every site whose state, fix or hits changed, and PhaseChanged; true if any fired.
        bool RaiseEvents()
        {
            bool any = false;
            for (int i = 0; i < Hull.Sites.Count; i++)
            {
                var s = Hull.Sites[i];
                byte st = (byte)s.State, fx = (byte)s.Fix, hl = (byte)Mathf.Clamp(s.FixHitsLeft, 0, 255);
                if (st == lastState[i] && fx == lastFix[i] && hl == lastHits[i]) continue;
                lastState[i] = st;
                lastFix[i] = fx;
                lastHits[i] = hl;
                any = true;
                SiteChanged?.Invoke(i);
            }
            if (Clock.Phase != lastPhase)
            {
                lastPhase = Clock.Phase;
                any = true;
                PhaseChanged?.Invoke(lastPhase);
            }
            return any;
        }
    }
}
