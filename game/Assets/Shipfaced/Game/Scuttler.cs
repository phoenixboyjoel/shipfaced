using System;
using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // The Scuttler: a small purple stowaway with big eyes. Each one is a host-simulated NetProp (a capsule with a dynamic
    // rigidbody, rotation frozen so it stays upright), so it is grabbed, thrown, sloshed, floated, hooked and jammed by the
    // ordinary prop paths, and clients see it through the ordinary prop sync. Its brain runs on the host only and moves it
    // by steering its velocity, never by moving its transform. Nothing a client sends reaches the brain.
    // The brain acts only while the voyage is Sailing (at the dock it stays hidden and still):
    //   Hiding     rests RestMin to RestMax s (3 s with -fast) beside the nearest crate, walking there if it is elsewhere;
    //              then picks a site (ScuttlerBrain.PickSite)
    //   Walking    heads at WalkSpeed for a standing point on the floor within ReachM of the site; no progress for
    //              BlockedSeconds and it picks again
    //   WindUp     stops, giggles and shakes for WindUpSeconds (the tell), then SimSync.HostHit(site) and back to Hiding
    //   Held       while a player holds it; a wind-up in progress is cancelled and does not punch. Released, it is stunned
    //              for StunSeconds, then Hiding with a fresh rest
    //   Overboard  while it floats (or flies back aboard); after SwimBackSeconds the host flies it to the ladder top along
    //              the hook arc. Hooked back sooner by a player, that works too
    //   Jammed     while it is the prop parked in a hole; after JamSeconds the host pulls the jam (FixSync.HostPopJam), and
    //              it hops out, annoyed. Pulled or knocked out sooner, the same
    // Every window shows the tell from the synced phase (ScuttlerStateMsg): the body shakes, a red "!" stands over it and a
    // red ring and "!" mark the target site (HoleView), and it giggles (a procedural clip, 3D sound from the Scuttler).
    public sealed class Scuttler : MonoBehaviour
    {
        public const float Radius = 0.13f, Height = 0.5f, Mass = 3f;
        public const float WalkSpeed = 1.6f, ReachM = 0.6f, BlockedSeconds = 3f, StunSeconds = 1f, FastRestSeconds = 3f;
        const float SteerGain = 10f;            // 1/s, toward the wanted horizontal velocity
        const float ProgressM = 0.1f;           // closer to the standing point by this much counts as progress
        const float HopSpeed = 3.2f;
        const float GiggleVolume = 0.35f;

        public NetProp Prop { get; private set; }
        public ScuttlerPhase Phase { get; private set; }
        public int TargetSite { get; private set; } = -1;
        public float PhaseSince { get; private set; }         // Time.time this window entered Phase
        public int GiggleStarts { get; private set; }         // giggles this window has started
        public bool Giggling => voice != null && voice.isPlaying && voice.clip == GiggleClip;
        public event Action<Scuttler> PhaseChanged;           // every window, after Phase and TargetSite change

        ScuttlerCrew crew;
        Rigidbody body;
        Transform visual, alarm;
        AudioSource voice;
        Vector3 lastPos;
        float faceYaw;
        readonly Transform[] pupils = new Transform[2];
        static readonly Vector3 PupilRest = new(0f, 0f, 0.36f);   // in the eye's own space (radius 0.5)

        // Host brain.
        float rest, timer, stun, sinceProgress, bestDist;
        bool returning;
        Vector3 hideAt, standAt;

        // ---- build (every window) ------------------------------------------------------------

        internal static Scuttler Create(ScuttlerCrew crew, PropSync props, PhysicsMaterial material, int id, Vector3 at, bool simulated)
        {
            var g = new GameObject("Scuttler" + id);
            g.transform.position = at;
            var col = g.AddComponent<CapsuleCollider>();
            col.radius = Radius;
            col.height = Height;
            col.sharedMaterial = material;
            var rb = g.AddComponent<Rigidbody>();
            rb.mass = Mass;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 0.6f;
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.isKinematic = !simulated;
            var s = g.AddComponent<Scuttler>();
            s.crew = crew;
            s.body = rb;
            s.BuildLooks();
            s.Prop = props.Register(rb, id);
            if (s.Prop == null) { Destroy(g); return null; }
            s.lastPos = at;
            s.PhaseSince = Time.time;
            return s;
        }

        // Primitives only: a purple capsule, two big white googly eyes with black pupils, a dark grin, and a red "!" overhead
        // that shows only during the wind-up. The looks turn about the vertical axis to face where it goes (the body's own
        // rotation stays frozen and upright). No colliders on any of it (the grab ray must hit the body's capsule).
        void BuildLooks()
        {
            visual = new GameObject("Looks").transform;
            visual.SetParent(transform, false);
            Material purple = Load("Scuttler"), white = Load("Cloud"), black = Load("Hole");
            Part(PrimitiveType.Capsule, "Body", purple, visual, Vector3.zero, new Vector3(Radius * 2f, Height * 0.5f, Radius * 2f));
            // Googly eyes on the front upper half, standing proud of the body so they show from the side too.
            for (int side = -1; side <= 1; side += 2)
            {
                var eye = Part(PrimitiveType.Sphere, "Eye", white, visual, new Vector3(side * 0.06f, 0.11f, Radius - 0.02f), Vector3.one * 0.13f);
                pupils[(side + 1) / 2] = Part(PrimitiveType.Sphere, "Pupil", black, eye, PupilRest, Vector3.one * 0.42f);
            }
            Part(PrimitiveType.Sphere, "Grin", black, visual, new Vector3(0f, -0.02f, Radius - 0.015f), new Vector3(0.12f, 0.025f, 0.04f));

            alarm = new GameObject("Alarm").transform;
            alarm.SetParent(transform, false);
            alarm.localPosition = new Vector3(0f, Height * 0.5f + 0.32f, 0f);
            Part(PrimitiveType.Cube, "Bar", AlarmMaterial, alarm, new Vector3(0f, 0.08f, 0f), new Vector3(0.09f, 0.26f, 0.09f));
            Part(PrimitiveType.Cube, "Dot", AlarmMaterial, alarm, new Vector3(0f, -0.12f, 0f), new Vector3(0.09f, 0.09f, 0.09f));
            alarm.gameObject.SetActive(false);

            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.clip = GiggleClip;
            voice.volume = GiggleVolume;
            voice.spatialBlend = 1f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.minDistance = 1.5f;
            voice.maxDistance = 30f;
            voice.dopplerLevel = 0f;
        }

        static Material Load(string name) => Resources.Load<Material>("Mats/" + name);

        static Material alarmMaterial;
        // A bright unlit red for the tell, made from an unlit material the build already includes.
        internal static Material AlarmMaterial
        {
            get
            {
                if (alarmMaterial == null) alarmMaterial = new Material(Load("Progress")) { name = "ScuttlerAlarm", color = new Color(1f, 0.1f, 0.08f) };
                return alarmMaterial;
            }
        }

        internal static Transform Part(PrimitiveType type, string name, Material mat, Transform parent, Vector3 localPos, Vector3 localScale)
        {
            var g = GameObject.CreatePrimitive(type);
            g.name = name;
            DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localScale = localScale;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            return g.transform;
        }

        // ---- the giggle (no audio assets: built in code) ---------------------------------------

        static AudioClip giggleClip;
        // Five short rising chirps, a little faster and higher each time ("hee-hee-hee"), about 0.6 s, peak 0.45.
        public static AudioClip GiggleClip
        {
            get
            {
                if (giggleClip != null) return giggleClip;
                const int rate = 44100;
                const float chirp = 0.075f, step = 0.115f;
                const int chirps = 5;
                var data = new float[(int)(rate * (step * (chirps - 1) + chirp + 0.02f))];
                for (int c = 0; c < chirps; c++)
                {
                    int start = (int)(rate * step * c);
                    float f0 = 1050f + 110f * c, f1 = f0 * 1.5f;
                    int n = (int)(rate * chirp);
                    double phase = 0;
                    for (int i = 0; i < n && start + i < data.Length; i++)
                    {
                        float u = i / (float)n, t = i / (float)rate;
                        float f = Mathf.Lerp(f0, f1, u) * (1f + 0.04f * Mathf.Sin(2f * Mathf.PI * 30f * t));
                        phase += 2.0 * Math.PI * f / rate;
                        float env = Mathf.Sin(Mathf.PI * u);
                        env *= env;
                        data[start + i] += 0.45f * env * (0.8f * (float)Math.Sin(phase) + 0.2f * (float)Math.Sin(2.0 * phase));
                    }
                }
                giggleClip = AudioClip.Create("ScuttlerGiggle", data.Length, 1, rate, false);
                giggleClip.SetData(data, 0);
                return giggleClip;
            }
        }

        // ---- phase (every window) -------------------------------------------------------------

        // Host: from the brain. Client: from ScuttlerStateMsg.
        internal void SetPhase(ScuttlerPhase phase, int site)
        {
            if (phase == Phase && site == TargetSite) return;
            bool windUp = phase == ScuttlerPhase.WindUp && Phase != ScuttlerPhase.WindUp;
            Phase = phase;
            TargetSite = site;
            PhaseSince = Time.time;
            if (windUp && voice != null) { voice.Play(); GiggleStarts++; }
            else if (phase != ScuttlerPhase.WindUp && voice != null && voice.isPlaying) voice.Stop();
            PhaseChanged?.Invoke(this);
        }

        // ---- looks (every window) -------------------------------------------------------------

        void LateUpdate()
        {
            Vector3 pos = transform.position;
            Vector3 moved = pos - lastPos;
            lastPos = pos;
            moved.y = 0f;
            bool windUp = Phase == ScuttlerPhase.WindUp;
            // Faces where it is going; during the wind-up it faces the site it is about to punch.
            if (windUp && TargetSite >= 0 && TargetSite < Dinghy.HoleSites.Length)
            {
                Vector3 to = Dinghy.HoleSites[TargetSite] - pos;
                to.y = 0f;
                if (to.sqrMagnitude > 1e-4f) faceYaw = Mathf.MoveTowardsAngle(faceYaw, Quaternion.LookRotation(to).eulerAngles.y, 720f * Time.deltaTime);
            }
            else if (Time.deltaTime > 0f && moved.magnitude / Time.deltaTime > 0.3f)
                faceYaw = Mathf.MoveTowardsAngle(faceYaw, Quaternion.LookRotation(moved).eulerAngles.y, 540f * Time.deltaTime);
            visual.rotation = Quaternion.Euler(0f, faceYaw, 0f);

            // The pupils swing against the way it moves, and rattle during the wind-up.
            Vector3 lag = Time.deltaTime > 0f ? visual.InverseTransformDirection(-moved / Time.deltaTime) * 0.06f : Vector3.zero;
            if (windUp) lag += new Vector3(0.08f * Mathf.Sin(Time.time * 41f), 0.08f * Mathf.Cos(Time.time * 37f), 0f);
            Vector3 jiggle = Vector3.ClampMagnitude(new Vector3(lag.x, lag.y - lag.z * 0.5f, 0f), 0.14f);
            foreach (var pupil in pupils) pupil.localPosition = PupilRest + jiggle;

            if (windUp)
            {
                // The tell: a fast jittery shake and a squash-stretch giggle, with the "!" bobbing overhead.
                float t = Time.time - PhaseSince;
                visual.localPosition = new Vector3(0.035f * Mathf.Sin(t * 57f), 0.02f * Mathf.Abs(Mathf.Sin(t * 23f)), 0.035f * Mathf.Cos(t * 49f));
                float squash = 1f + 0.12f * Mathf.Sin(t * 26f);
                visual.localScale = new Vector3(1f / Mathf.Sqrt(squash), squash, 1f / Mathf.Sqrt(squash));
                alarm.localScale = Vector3.one * (1f + 0.25f * Mathf.Abs(Mathf.Sin(t * 9f)));
                alarm.rotation = Quaternion.identity;
            }
            else
            {
                visual.localPosition = Vector3.zero;
                visual.localScale = Vector3.one;
            }
            if (alarm.gameObject.activeSelf != windUp) alarm.gameObject.SetActive(windUp);
        }

        // ---- brain (host only) -------------------------------------------------------------------

        void FixedUpdate()
        {
            if (crew == null || !crew.Simulating || Prop == null) return;
            var sim = SimSync.Instance;
            if (sim == null) return;
            float dt = Time.fixedDeltaTime;
            bool sailing = sim.Sailing;

            // What the players and the sea have done to it comes first.
            if (Prop.Mode == PropMode.Jammed)
            {
                if (Phase != ScuttlerPhase.Jammed) { Enter(ScuttlerPhase.Jammed, -1); timer = 0f; }
                if (sailing) timer += dt;
                if (timer >= ScuttlerBrain.JamSeconds)
                {
                    int site = JammedSite();
                    if (site < 0 || !crew.Fixes.HostPopJam(site)) timer = 0f; // nothing to pop: try again later
                }
                return;
            }
            if (Prop.Mode == PropMode.Floating || Prop.Mode == PropMode.Hooking)
            {
                if (Phase != ScuttlerPhase.Overboard) { Enter(ScuttlerPhase.Overboard, -1); timer = 0f; returning = false; }
                if (Prop.Mode != PropMode.Floating) return; // on its way back aboard
                if (sailing) timer += dt;
                if (timer >= ScuttlerBrain.SwimBackSeconds && !returning)
                {
                    returning = true;
                    crew.Floaters.HostReturnAboard(Prop, Dinghy.LadderTop + Vector3.up * (Height * 0.5f));
                }
                return;
            }
            if (Prop.Holder != -1)
            {
                if (Phase != ScuttlerPhase.Held) Enter(ScuttlerPhase.Held, -1); // a wind-up in progress ends here, unpunched
                stun = StunSeconds;
                return;
            }

            // Free on deck: upright again (a floater rocks, and a frozen rotation would keep the tilt).
            if (!body.isKinematic && body.rotation != Quaternion.identity) body.rotation = Quaternion.identity;
            switch (Phase)
            {
                case ScuttlerPhase.Held:
                    stun -= dt;   // let go: dazed for a moment
                    if (stun <= 0f) EnterHiding();
                    return;
                case ScuttlerPhase.Jammed:
                    EnterHiding();
                    Hop();
                    return;
                case ScuttlerPhase.Overboard:
                    EnterHiding();
                    return;
            }
            if (!sailing)
            {
                if (Phase != ScuttlerPhase.Hiding) EnterHiding();
                return; // at the dock it stays hidden and still
            }

            switch (Phase)
            {
                case ScuttlerPhase.Hiding:
                    if (Flat(hideAt - body.position) > 0.15f && sinceProgress < BlockedSeconds) TrackProgress(hideAt, dt);
                    else Steer(body.position, 0f);
                    rest -= dt;
                    if (rest <= 0f) StartWalking();
                    break;
                case ScuttlerPhase.Walking:
                    if (Flat(Dinghy.HoleSites[TargetSite] - body.position) <= ReachM)
                    {
                        Enter(ScuttlerPhase.WindUp, TargetSite);
                        timer = 0f;
                        Steer(body.position, 0f);
                        break;
                    }
                    TrackProgress(standAt, dt);
                    if (sinceProgress >= BlockedSeconds) StartWalking(); // blocked: pick again
                    break;
                case ScuttlerPhase.WindUp:
                    Steer(body.position, 0f);
                    timer += dt;
                    if (timer >= ScuttlerBrain.WindUpSeconds)
                    {
                        sim.HostHit(TargetSite);
                        EnterHiding();
                    }
                    break;
            }
        }

        void Enter(ScuttlerPhase phase, int site)
        {
            SetPhase(phase, site);
            crew.HostSendState(this);
        }

        void EnterHiding()
        {
            Enter(ScuttlerPhase.Hiding, -1);
            rest = crew.HostRestSeconds();
            hideAt = crew.HidingSpotNear(body.position, this);
            bestDist = Flat(hideAt - body.position);
            sinceProgress = 0f;
        }

        void StartWalking()
        {
            var sim = SimSync.Instance;
            int site = ScuttlerBrain.PickSite(sim.Hull.Sites, crew.Rng);
            if (site < 0) { rest = 1f; return; }
            Enter(ScuttlerPhase.Walking, site);
            standAt = StandPoint(site);
            bestDist = Flat(standAt - body.position);
            sinceProgress = 0f;
        }

        // On the floor within ReachM of the site and clear of the walls: in front of a wall site, or a little toward the
        // middle of the boat from a floor site (so it does not stand on the hole it is about to punch).
        static Vector3 StandPoint(int site)
        {
            Vector3 s = Dinghy.HoleSites[site];
            Vector3 flat = new Vector3(s.x, 0f, s.z);
            if (FixSync.SiteNormal(s) == Vector3.up && flat.sqrMagnitude > 1e-4f) flat -= flat.normalized * 0.3f;
            return ScuttlerCrew.ClampInside(flat);
        }

        void TrackProgress(Vector3 target, float dt)
        {
            Steer(target, WalkSpeed);
            float d = Flat(target - body.position);
            if (d < bestDist - ProgressM) { bestDist = d; sinceProgress = 0f; }
            else sinceProgress += dt;
        }

        // Steers the horizontal velocity toward target at up to speed (0: stand still). An acceleration, so slosh and
        // collisions still act on it.
        void Steer(Vector3 target, float speed)
        {
            if (body.isKinematic) return;
            Vector3 to = target - body.position;
            to.y = 0f;
            Vector3 want = speed > 0f && to.magnitude > 0.05f ? to.normalized * Mathf.Min(speed, to.magnitude * 4f) : Vector3.zero;
            Vector3 v = body.linearVelocity;
            body.AddForce(new Vector3(want.x - v.x, 0f, want.z - v.z) * SteerGain, ForceMode.Acceleration);
        }

        void Hop()
        {
            if (body.isKinematic) return;
            var r = crew.Rng;
            body.linearVelocity = new Vector3((float)(r.NextDouble() - 0.5), HopSpeed, (float)(r.NextDouble() - 0.5));
        }

        int JammedSite()
        {
            for (int s = 0; s < Dinghy.HoleSites.Length; s++) if (crew.Fixes.JammedPropAt(s) == Prop.Id) return s;
            return -1;
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    }

    // Every window's Scuttlers, beside the dinghy. The host spawns them (HostSpawn) as soon as it is hosting and again after
    // every SimSync.HostReset, and tells every window which exist (ScuttlerRosterMsg) and what each is doing
    // (ScuttlerStateMsg); a joiner hears both on join. A window leaving a session removes its Scuttlers.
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
        internal System.Random Rng { get; } = new System.Random();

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
            var crates = CratesOnDeck();
            for (int i = 0; i < count; i++)
            {
                Vector3 near = crates.Count > 0 ? crates[i % crates.Count].Body.position : Dinghy.Spawn;
                Physics.SyncTransforms();
                Vector3 at = HidingSpotNear(near, null);
                var s = Scuttler.Create(this, Props, Material, nextId++, at, true);
                if (s != null) crew.Add(s);
            }
            Physics.SyncTransforms();
            Session.ToAll(Roster(), true);
            foreach (var s in crew) Session.ToAll(StateOf(s), true);
        }

        internal float HostRestSeconds() =>
            FastRest ? Scuttler.FastRestSeconds : ScuttlerBrain.RestMin + (float)Rng.NextDouble() * (ScuttlerBrain.RestMax - ScuttlerBrain.RestMin);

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
        // it, from where the players stand). Falls back to the next crate, then to where it is.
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
                    if (Free(spot, own)) return spot;
                }
            }
            return ClampInside(from);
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
