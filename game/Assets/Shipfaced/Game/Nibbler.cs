using System;
using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // The Nibbler: a small purple stowaway with big eyes. Each one is a host-simulated NetProp (a capsule with a dynamic
    // rigidbody, rotation frozen so it stays upright), so it is grabbed, thrown, sloshed, floated, hooked and jammed by the
    // ordinary prop paths, and clients see it through the ordinary prop sync. Its brain runs on the host only and moves it
    // by steering its velocity, never by moving its transform. Nothing a client sends reaches the brain.
    // The brain acts only while the voyage is Sailing (at the dock it stays hidden and still):
    //   Hiding     rests (NibblerBrain.FirstRest after a spawn, then NibblerBrain.NextRest for the crew's voyage; 3 s with
    //              -fast) beside the nearest crate, walking there if it is elsewhere; then picks a site (NibblerBrain.PickSite)
    //   Walking    heads at WalkSpeed for a standing point on the floor within ReachM of the site; no progress for
    //              BlockedSeconds and it picks again
    //   WindUp     stops, giggles and shakes for WindUpSeconds (the tell), then SimSync.HostHit(site) and back to Hiding
    //   Held       while a player holds it; a wind-up in progress is cancelled and does not punch. Held for
    //              NibblerCrew.StruggleSeconds while sailing it struggles free (the host takes it from the holder). Let go or
    //              broken free, it is dazed for StunSeconds (Dazed: nobody can grab it), then Hiding with the short rest
    //              (NibblerBrain.FirstRest): a grab only stops the punch it was winding up. A player's punch (HostPunched)
    //              puts it here too, with no holder: knocked away, dazed, then the short rest
    //   (WindUp)   shoved off its spot by more than ShovedAwayM: no punch, and the short rest
    //   Overboard  while it floats (or flies back aboard); after SwimBackSeconds the host flies it to the ladder top along
    //              the hook arc. Hooked back sooner by a player, that works too
    //   Jammed     while it is the prop parked in a hole; after JamSeconds the host pulls the jam (FixSync.HostPopJam), and
    //              it hops out, annoyed. Pulled or knocked out sooner, the same
    //   Lunging    (HostStartLunge, while NibblerCrew.Biting) runs at NibblerBrain.LungeSpeed at the player it picked: the
    //              nearest along the deck of those on deck, not swimming and not out cold. Within LungeStopM of them: Growling.
    //              Its target no longer one of those, or LungeGiveUpSeconds gone by (GaveUp): the short rest
    //   Growling   stands still for GrowlSeconds, then snaps: the target still one and within BiteReachM, a bite
    //              (CrewVitals.HostHurt, VitalsRules.BiteDamage) and the short rest; otherwise a miss, dazed MissDazeSeconds in
    //              the Held phase with no holder, then the short rest
    //   A grab ends an ordinary lunge or growl (Held); an angry Nibbler (Angry) cannot be grabbed (NibblerCrew.IsAngry,
    //   PropSync.GrabAllowed). A punch or the arm (HostKnocked) ends either, and every way out of them spends the anger.
    //   What brings a bite on (all only while NibblerCrew.Biting and under way): back on deck from Overboard or out of a hole
    //   but by hand (Jammed) it comes back angry (AngryReturns, an angry lunge; with nobody to lunge at, the short rest);
    //   pulled out by hand (HostPulledOut) it bites the hand (HandBites) and lies dazed; struggling free it bites the
    //   holder (StruggleBites).
    //   Of its own accord: when a rest runs out, NibblerBrain.PicksPlayer for the crew's voyage (never with Biting off, when no
    //   number is drawn) starts an ordinary lunge if there is anyone to lunge at; otherwise it goes for the hull.
    // Every window shows the tell from the synced phase (NibblerStateMsg): the body shakes, a red "!" stands over it, a red
    // and white bullseye marks the target site (HoleView), and it giggles (a procedural clip, 3D sound from the Nibbler).
    // The lunge shows the same way: the "!" through Lunging and Growling (doubled while Angry), the looks facing the target's
    // drawn body, the shake through the growl, CodeSounds.Growl from the Nibbler while it growls, and CodeSounds.Chomp at it
    // when a snap took health (the phase leaving Growling for Hiding with the target's health lower than when the growl began).
    // The crew (spawning, roster and state messages) is NibblerCrew, in NibblerCrew.cs.
    public sealed class Nibbler : MonoBehaviour
    {
        public const float Radius = 0.13f, Height = 0.5f, Mass = 3f;
        public const float WalkSpeed = 1.6f, ReachM = 0.6f, BlockedSeconds = 3f, StunSeconds = 1f, FastRestSeconds = NibblerBrain.FastRestSeconds;
        const float SteerGain = 10f;            // 1/s, toward the wanted horizontal velocity
        const float ProgressM = 0.1f;           // closer to the standing point by this much counts as progress
        const float HopSpeed = 3.2f;
        const float ShovedAwayM = 0.5f;          // farther than ReachM + this from its site during a wind-up: no punch
        const float OneLevelM = 1.3f;            // with a hold: nobody higher up or lower down than this is lunged at
        const float GiggleVolume = 0.35f, GrowlVolume = 0.6f, ChompVolume = 0.8f;
        const float TwinApartM = 0.17f;            // the second "!" of an angry Nibbler, beside the first
        const float AlarmUpM = Height * 0.5f + 0.32f;

        public NetProp Prop { get; private set; }
        public NibblerPhase Phase { get; private set; }
        public int TargetSite { get; private set; } = -1;
        public float PhaseSince { get; private set; }         // Time.time this window entered Phase
        public int GiggleStarts { get; private set; }         // giggles this window has started
        public bool Giggling => voice != null && voice.isPlaying && voice.clip == GiggleClip;
        public event Action<Nibbler> PhaseChanged;           // every window, after Phase and TargetSite change
        public int TargetPlayer { get; private set; } = -1;   // every window: the player a Lunging or Growling Nibbler is after
        public bool Angry { get; private set; }               // every window: an angry lunge or growl (nobody can grab it)
        public int GrowlStarts { get; private set; }          // every window: growls this window has started
        public bool AlarmShown => alarm != null && alarm.gameObject.activeSelf;   // every window: the "!" is drawn now
        public int Lunges { get; private set; }               // host
        public int Bites { get; private set; }                // host: snaps that landed
        public int Misses { get; private set; }               // host: snaps that did not
        public int GaveUp { get; private set; }               // host: lunges that ran out of time
        public int Punches { get; private set; }              // host: punches landed
        public int StruggleBites { get; private set; }  // host
        public int HandBites { get; private set; }      // host: bites for pulling it out
        public int AngryReturns { get; private set; }   // host: times it came back to the deck angry
        // Host: let go or broken free, and its dazed second (StunSeconds) is still running. No one can grab it meanwhile
        // (NibblerCrew.IsDazed, PropSync.GrabAllowed).
        public bool Dazed => rng != null && Phase == NibblerPhase.Held && Prop != null && Prop.Holder == -1 && Prop.Mode == PropMode.Free && stun > 0f;
        public int BreakFrees { get; private set; }            // host: how many times it has struggled free
        public int TimesPunched { get; private set; }          // host: punches it has taken (HostPunched)
        public int TimesKnocked { get; private set; }          // host: every throw it has taken (HostKnocked: punches and the arm)
        // Host: the spot it is hiding at or heading for while Hiding (claimed: no other Nibbler picks it), else null.
        public Vector3? HideClaim => rng != null && Phase == NibblerPhase.Hiding ? hideAt : (Vector3?)null;
        // Host: the site it has claimed (walking to it or winding up on it), else -1. Claims end with the punch, an
        // interruption, or a new pick.
        public int ClaimedSite => Phase == NibblerPhase.Walking || Phase == NibblerPhase.WindUp ? TargetSite : -1;

        NibblerCrew crew;
        Rigidbody body;
        Transform visual, alarm, alarmTwin;
        AudioSource voice;
        Vector3 lastPos;
        float faceYaw;
        readonly Transform[] pupils = new Transform[2];
        static readonly Vector3 PupilRest = new(0f, 0f, 0.36f);   // in the eye's own space (radius 0.5)
        // Where each pupil rests in its eye, and how long one unit of PupilRest's space is there: the grey-box eye is a
        // sphere scaled to its diameter (unit 1); a model's eye is real size (unit = its diameter in metres).
        readonly Vector3[] pupilRest = { PupilRest, PupilRest };
        float pupilUnit = 1f;
        // Model only (null on the grey box): the jaw flaps and the arms flail during the wind-up, and the arms swing as it walks.
        Transform jaw;
        readonly Transform[] arms = new Transform[2];
        public bool Modelled { get; private set; }
        // Scenarios: the parts the looks move (null where there is none).
        internal Transform Pupil(int i) => pupils[i];
        internal Transform Arm(int i) => arms[i];
        internal Transform Jaw => jaw;

        // Host brain, with its own generator (NibblerCrew seeds it), stepped by the crew in a fixed order.
        System.Random rng;
        float rest, timer, stun, sinceProgress, bestDist;
        float heldFor;       // seconds in the current holder's hands while sailing, from zero on every new hold
        float lungeFor;      // seconds in the current Lunging phase
        int growlHealth;     // every window: the target's health as this window had it when the growl began (the chomp)
        readonly List<Vector3> onDeckAt = new List<Vector3>();   // host: HostStartLunge's candidates and their ids
        readonly List<int> onDeckIds = new List<int>();
        bool returning;
        Vector3 hideAt, standAt;

        // ---- build (every window) ------------------------------------------------------------

        internal static Nibbler Create(NibblerCrew crew, PropSync props, PhysicsMaterial material, int id, Vector3 at, bool simulated)
        {
            var g = new GameObject("Nibbler" + id);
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
            var s = g.AddComponent<Nibbler>();
            s.crew = crew;
            s.body = rb;
            s.BuildLooks();
            s.Prop = props.Register(rb, id);
            if (s.Prop == null) { Destroy(g); return null; }
            s.lastPos = at;
            s.PhaseSince = Time.time;
            return s;
        }

        // Host: a fresh Nibbler starts hiding where it spawned, with the short first rest drawn from its own generator.
        internal void HostInit(System.Random generator)
        {
            rng = generator;
            rest = NibblerBrain.FirstRest(rng, NibblerCrew.FastRest);
            hideAt = body.position;
            bestDist = 0f;
            sinceProgress = 0f;
        }

        // Primitives only: a purple capsule, two big white googly eyes with black pupils, a dark grin, and a red "!" overhead
        // that shows only during the wind-up. The looks turn about the vertical axis to face where it goes (the body's own
        // rotation stays frozen and upright). No colliders on any of it (the grab ray must hit the body's capsule).
        void BuildLooks()
        {
            visual = new GameObject("Looks").transform;
            visual.SetParent(transform, false);
            if (!BuildModel())
            {
                Material purple = Load("Nibbler"), white = Load("Cloud"), black = Load("Hole");
                Part(PrimitiveType.Capsule, "Body", purple, visual, Vector3.zero, new Vector3(Radius * 2f, Height * 0.5f, Radius * 2f));
                // Googly eyes on the front upper half, standing proud of the body so they show from the side too.
                for (int side = -1; side <= 1; side += 2)
                {
                    var eye = Part(PrimitiveType.Sphere, "Eye", white, visual, new Vector3(side * 0.06f, 0.11f, Radius - 0.02f), Vector3.one * 0.13f);
                    pupils[(side + 1) / 2] = Part(PrimitiveType.Sphere, "Pupil", black, eye, PupilRest, Vector3.one * 0.42f);
                }
                Part(PrimitiveType.Sphere, "Grin", black, visual, new Vector3(0f, -0.02f, Radius - 0.015f), new Vector3(0.12f, 0.025f, 0.04f));
            }

            alarm = new GameObject("Alarm").transform;
            alarm.SetParent(transform, false);
            alarm.localPosition = new Vector3(0f, AlarmUpM, 0f);
            Part(PrimitiveType.Cube, "Bar", AlarmMaterial, alarm, new Vector3(0f, 0.08f, 0f), new Vector3(0.09f, 0.26f, 0.09f));
            Part(PrimitiveType.Cube, "Dot", AlarmMaterial, alarm, new Vector3(0f, -0.12f, 0f), new Vector3(0.09f, 0.09f, 0.09f));
            // An angry Nibbler's second mark, beside the first (shown only while Angry).
            alarmTwin = new GameObject("Twin").transform;
            alarmTwin.SetParent(alarm, false);
            alarmTwin.localPosition = new Vector3(TwinApartM, 0f, 0f);
            Part(PrimitiveType.Cube, "Bar", AlarmMaterial, alarmTwin, new Vector3(0f, 0.08f, 0f), new Vector3(0.09f, 0.26f, 0.09f));
            Part(PrimitiveType.Cube, "Dot", AlarmMaterial, alarmTwin, new Vector3(0f, -0.12f, 0f), new Vector3(0.09f, 0.09f, 0.09f));
            alarmTwin.gameObject.SetActive(false);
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

        // The Nibbler, taken in from Tripo (tools/blender/intake/nibbler.json): painted, so it keeps its own material.
        internal const string Model = "nibbler";

        // The model under Looks, with its named parts found once. False, and nothing built, when there is no model or a
        // pupil is missing; the primitives are built instead. A part it lacks (the Nibbler has no Jaw) stays null and is left still.
        bool BuildModel()
        {
            if (!ArtLibrary.Has(Model)) return false;
            Transform model = ArtLibrary.Attach(Model, visual, ownMaterials: true);
            Transform left = ArtLibrary.Part(model, "PupilL"), right = ArtLibrary.Part(model, "PupilR");
            if (left == null || right == null)
            {
                Debug.LogWarning("Nibbler: the model has no PupilL or PupilR; using the grey box");
                Destroy(model.gameObject);
                return false;
            }
            pupils[0] = left;
            pupils[1] = right;
            pupilRest[0] = left.localPosition;
            pupilRest[1] = right.localPosition;
            pupilUnit = left.localPosition.magnitude / PupilRest.magnitude;
            jaw = ArtLibrary.Part(model, "Jaw");
            arms[0] = ArtLibrary.Part(model, "ArmL");
            arms[1] = ArtLibrary.Part(model, "ArmR");
            Modelled = true;
            return true;
        }

        static Material Load(string name) => Resources.Load<Material>("Mats/" + name);

        static Material alarmMaterial;
        // A bright unlit red for the tell, made from an unlit material the build already includes.
        internal static Material AlarmMaterial
        {
            get
            {
                if (alarmMaterial == null) alarmMaterial = new Material(Load("Progress")) { name = "NibblerAlarm", color = new Color(1f, 0.1f, 0.08f) };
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
                giggleClip = AudioClip.Create("NibblerGiggle", data.Length, 1, rate, false);
                giggleClip.SetData(data, 0);
                return giggleClip;
            }
        }

        // ---- phase (every window) -------------------------------------------------------------

        // Host: from the brain. Client: from NibblerStateMsg. player and angry mean something only in Lunging and Growling.
        internal void SetPhase(NibblerPhase phase, int site, int player = -1, bool angry = false)
        {
            if (phase == Phase && site == TargetSite && player == TargetPlayer && angry == Angry) return;
            bool windUp = phase == NibblerPhase.WindUp && Phase != NibblerPhase.WindUp;
            bool growl = phase == NibblerPhase.Growling && Phase != NibblerPhase.Growling;
            // A snap that took health: out of the growl for the rest (not a hold or a knock) with the target lower than it began.
            int snappedAt = Phase == NibblerPhase.Growling && phase == NibblerPhase.Hiding ? TargetPlayer : -1;
            Phase = phase;
            TargetSite = site;
            TargetPlayer = player;
            Angry = angry;
            PhaseSince = Time.time;
            if (windUp && voice != null) { voice.clip = GiggleClip; voice.volume = GiggleVolume; voice.Play(); GiggleStarts++; }
            else if (growl && voice != null)
            {
                voice.clip = CodeSounds.Growl;
                voice.volume = GrowlVolume;
                voice.Play();
                GrowlStarts++;
                growlHealth = crew != null && crew.Vitals != null ? crew.Vitals.HealthOf(player) : 0;
            }
            else if (phase != NibblerPhase.WindUp && phase != NibblerPhase.Growling && voice != null && voice.isPlaying) voice.Stop();
            if (snappedAt >= 0 && crew != null && crew.Vitals != null && crew.Vitals.HealthOf(snappedAt) < growlHealth)
                CodeSounds.PlayAt(CodeSounds.Chomp, transform.position, ChompVolume);
            PhaseChanged?.Invoke(this);
        }

        // ---- looks (every window) -------------------------------------------------------------

        void LateUpdate()
        {
            Vector3 pos = transform.position;
            Vector3 moved = pos - lastPos;
            lastPos = pos;
            moved.y = 0f;
            bool windUp = Phase == NibblerPhase.WindUp;
            bool lunge = Phase == NibblerPhase.Lunging || Phase == NibblerPhase.Growling, growling = Phase == NibblerPhase.Growling;
            bool shake = windUp || growling;   // the growl shakes as the wind-up does
            bool tell = windUp || lunge;       // the "!"
            Transform prey = lunge && TargetPlayer >= 0 && crew != null && crew.Players != null ? crew.Players.AvatarOf(TargetPlayer) : null;
            // Faces where it is going; during the wind-up it faces the site it is about to punch, and through a lunge the
            // target's drawn body.
            if (windUp && TargetSite >= 0 && TargetSite < Dinghy.HoleSites.Length)
            {
                Vector3 to = Dinghy.HoleSites[TargetSite] - pos;
                to.y = 0f;
                if (to.sqrMagnitude > 1e-4f) faceYaw = Mathf.MoveTowardsAngle(faceYaw, Quaternion.LookRotation(to).eulerAngles.y, 720f * Time.deltaTime);
            }
            else if (prey != null)
            {
                Vector3 to = prey.position - pos;
                to.y = 0f;
                if (to.sqrMagnitude > 1e-4f) faceYaw = Mathf.MoveTowardsAngle(faceYaw, Quaternion.LookRotation(to).eulerAngles.y, 720f * Time.deltaTime);
            }
            else if (Time.deltaTime > 0f && moved.magnitude / Time.deltaTime > 0.3f)
                faceYaw = Mathf.MoveTowardsAngle(faceYaw, Quaternion.LookRotation(moved).eulerAngles.y, 540f * Time.deltaTime);
            visual.rotation = Quaternion.Euler(0f, faceYaw, 0f);

            // The pupils swing against the way it moves, and rattle during the wind-up.
            Vector3 lag = Time.deltaTime > 0f ? visual.InverseTransformDirection(-moved / Time.deltaTime) * 0.06f : Vector3.zero;
            if (windUp) lag += new Vector3(0.08f * Mathf.Sin(Time.time * 41f), 0.08f * Mathf.Cos(Time.time * 37f), 0f);
            // Growling it glares: the pupils held low and steady on the target, with a small fast tremble.
            if (growling) lag = new Vector3(0.02f * Mathf.Sin(Time.time * 61f), -0.07f + 0.015f * Mathf.Cos(Time.time * 53f), 0f);
            // Standing still it looks about: a slow drift of the eyes with a quick dart now and then (model only).
            bool idle = Modelled && !windUp && !lunge && lag.sqrMagnitude < 1e-6f;
            if (idle)
            {
                float seat = Prop != null ? Prop.Id * 1.7f : 0f;
                float dart = Mathf.Floor(Time.time * 0.45f + seat);
                lag += new Vector3(0.07f * Mathf.Sin(dart * 12.9898f) + 0.02f * Mathf.Sin(Time.time * 0.9f + seat),
                    0.04f * Mathf.Sin(dart * 78.233f) + 0.015f * Mathf.Sin(Time.time * 1.3f + seat), 0f);
            }
            Vector3 jiggle = Vector3.ClampMagnitude(new Vector3(lag.x, lag.y - lag.z * 0.5f, 0f), 0.14f);
            for (int i = 0; i < pupils.Length; i++) pupils[i].localPosition = pupilRest[i] + jiggle * pupilUnit;

            if (Modelled)
            {
                // The jaw chatters with the giggle. The arms flail during the wind-up and swing a little when it walks.
                float t = Time.time - PhaseSince;
                float speed = Time.deltaTime > 0f ? moved.magnitude / Time.deltaTime : 0f;
                float open = windUp ? 28f * Mathf.Abs(Mathf.Sin(t * 26f)) : growling ? 30f + 4f * Mathf.Sin(t * 47f) : 0f;
                float swing = windUp ? 75f * Mathf.Sin(t * 31f) : speed > 0.3f ? 28f * Mathf.Sin(Time.time * (lunge ? 24f : 14f)) : 0f;
                if (jaw != null) jaw.localRotation = Quaternion.Euler(open, 0f, 0f);
                for (int i = 0; i < arms.Length; i++)
                {
                    if (arms[i] == null) continue;
                    // Growling, both arms held up and forward, trembling; otherwise they flail (the wind-up) or swing (walking).
                    if (growling) arms[i].localRotation = Quaternion.Euler(-70f + 5f * Mathf.Sin(t * 43f + i), 0f, 0f);
                    else arms[i].localRotation = Quaternion.Euler(i == 0 ? swing : -swing, 0f, 0f);
                }
            }

            if (shake)
            {
                // The tell: a fast jittery shake and a squash-stretch giggle, with the "!" bobbing overhead.
                float t = Time.time - PhaseSince;
                visual.localPosition = new Vector3(0.035f * Mathf.Sin(t * 57f), 0.02f * Mathf.Abs(Mathf.Sin(t * 23f)), 0.035f * Mathf.Cos(t * 49f));
                float squash = 1f + 0.12f * Mathf.Sin(t * 26f);
                visual.localScale = new Vector3(1f / Mathf.Sqrt(squash), squash, 1f / Mathf.Sqrt(squash));
                alarm.localScale = Vector3.one * (1f + 0.25f * Mathf.Abs(Mathf.Sin(t * 9f)));
                alarm.rotation = Quaternion.identity;
            }
            else if (lunge)
            {
                // Running at someone: the "!" bobbing overhead, the body as it is.
                float t = Time.time - PhaseSince;
                alarm.localScale = Vector3.one * (1f + 0.25f * Mathf.Abs(Mathf.Sin(t * 9f)));
                alarm.rotation = Quaternion.identity;
                visual.localPosition = Vector3.zero;
                visual.localScale = Vector3.one;
            }
            else if (Modelled)
            {
                // It breathes: a slow 3% swell, feet kept on the floor.
                float breath = 1f + 0.03f * Mathf.Sin(Time.time * 3.1f + (Prop != null ? Prop.Id : 0));
                float thin = 1f / Mathf.Sqrt(breath);
                visual.localPosition = new Vector3(0f, (breath - 1f) * Height * 0.5f, 0f);
                visual.localScale = new Vector3(thin, breath, thin);
            }
            else
            {
                visual.localPosition = Vector3.zero;
                visual.localScale = Vector3.one;
            }
            bool twin = tell && Angry;
            if (twin)
            {
                // Two marks side by side, turned square to the camera so both read from wherever it is watched.
                Camera cam = Camera.main;
                Vector3 to = cam != null ? cam.transform.position - alarm.position : Vector3.back;
                to.y = 0f;
                float yaw = to.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(-to).eulerAngles.y : 0f;
                alarm.rotation = Quaternion.Euler(0f, yaw, 0f);
                alarm.localPosition = new Vector3(0f, AlarmUpM, 0f) + alarm.rotation * new Vector3(-TwinApartM * 0.5f * alarm.localScale.x, 0f, 0f);
            }
            else alarm.localPosition = new Vector3(0f, AlarmUpM, 0f);
            if (alarmTwin.gameObject.activeSelf != twin) alarmTwin.gameObject.SetActive(twin);
            if (alarm.gameObject.activeSelf != tell) alarm.gameObject.SetActive(tell);
        }

        // Scenarios: turn the looks to a heading at once (they otherwise turn only as it moves).
        internal void FaceForTheCamera(float yawDegrees) => faceYaw = yawDegrees;

        // ---- brain (host only) -------------------------------------------------------------------

        // One physics step of the brain. The crew calls it for each Nibbler in spawn order, so with a seed a run repeats.
        internal void HostStep(float dt)
        {
            if (rng == null || Prop == null) return;
            var sim = SimSync.Instance;
            if (sim == null) return;
            bool sailing = sim.Sailing;
            if (Prop.Holder == -1 || Prop.Mode != PropMode.Free) heldFor = 0f;   // not held: the next hold counts from zero

            // What the players and the sea have done to it comes first.
            if (Prop.Mode == PropMode.Jammed)
            {
                if (Phase != NibblerPhase.Jammed) { Enter(NibblerPhase.Jammed, -1); timer = 0f; }
                if (sailing) timer += dt;
                if (timer >= NibblerBrain.JamSeconds)
                {
                    int site = JammedSite();
                    if (site < 0 || !crew.Fixes.HostPopJam(site)) timer = 0f; // nothing to pop: try again later
                }
                return;
            }
            if (Prop.Mode == PropMode.Floating || Prop.Mode == PropMode.Hooking)
            {
                if (Phase != NibblerPhase.Overboard) { Enter(NibblerPhase.Overboard, -1); timer = 0f; returning = false; }
                if (Prop.Mode != PropMode.Floating) return; // on its way back aboard
                if (sailing) timer += dt;
                if (timer >= (Pressure.On ? Pressure.SwimBackSeconds : NibblerBrain.SwimBackSeconds) && !returning)
                {
                    returning = true;
                    crew.Floaters.HostReturnAboard(Prop, ComesBackAt);
                }
                return;
            }
            if (Prop.Holder != -1)
            {
                if (Phase != NibblerPhase.Held) Enter(NibblerPhase.Held, -1); // a wind-up in progress ends here, unpunched
                stun = StunSeconds;
                if (sailing) heldFor += dt;
                if (heldFor < NibblerCrew.StruggleSeconds) return;
                // It struggles free: out of the holder's hands, dropping where it is (a remote holder's kinematic copy turns
                // dynamic again), then dazed below like any let-go Nibbler. Over the sea it falls in and swims. While Biting it
                // bites the hand that held it (thrown, dropped or jammed sooner, no bite).
                int holder = Prop.Holder;
                crew.Props.HostTakeFromHolder(Prop);
                if (body.isKinematic) body.isKinematic = false;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                heldFor = 0f;
                BreakFrees++;
                if (NibblerCrew.Biting && sailing)
                {
                    if (crew.Vitals != null) crew.Vitals.HostHurt(holder, VitalsRules.StruggleBiteDamage);
                    StruggleBites++;
                }
                return;
            }

            // Free on deck: upright again (a floater rocks, and a frozen rotation would keep the tilt).
            if (!body.isKinematic && body.rotation != Quaternion.identity) body.rotation = Quaternion.identity;
            switch (Phase)
            {
                case NibblerPhase.Held:
                    stun -= dt;   // let go or broken free: dazed for a moment
                    if (stun <= 0f) EnterHiding(shortRest: true);   // let go or broken free: the short rest
                    return;
                // Out of a hole (popped, knocked out by a hit or a squeeze, pushed out by a new jam) or back from the sea (swum
                // or hooked back): while Biting and under way it comes back angry. Pulled out by hand never reaches here
                // (HostPulledOut leaves it Held).
                case NibblerPhase.Jammed:
                    if (sailing && NibblerCrew.Biting) { ComeBackAngry(); return; }
                    EnterHiding();
                    if (sailing) Hop();   // no action at the dock
                    return;
                case NibblerPhase.Overboard:
                    if (sailing && NibblerCrew.Biting) { ComeBackAngry(); return; }
                    EnterHiding();
                    return;
            }
            if (!sailing)
            {
                if (Phase != NibblerPhase.Hiding) EnterHiding();
                return; // at the dock it stays hidden and still
            }

            if (Dinghy.HasHold && !Dinghy.Below(body.position) && Phase != NibblerPhase.Lunging && Phase != NibblerPhase.Growling)
            {
                // Up on the deck of a boat with a hold: it lives below, so once it is done with whoever is there
                // it makes for the hatch and drops in.
                if (Phase != NibblerPhase.Hiding) EnterHiding(shortRest: true);
                Steer(hideAt, WalkSpeed);
                bestDist = float.MaxValue;
                sinceProgress = 0f;
                return;
            }

            switch (Phase)
            {
                case NibblerPhase.Hiding:
                    if (Flat(hideAt - body.position) > 0.15f && sinceProgress < BlockedSeconds) TrackProgress(hideAt, dt);
                    else Steer(body.position, 0f);
                    if (!Dozing) rest -= dt;
                    if (rest <= 0f)
                    {
                        // The boat has as much water as this voyage wants for now: at the crew, or a little longer in hiding.
                        if (Pressure.On && sim.Hull.Flood01 >= Ramp.MercyAt(crew.Voyage, Ramp.At(crew.Voyage, sim.Clock.Progress01)))
                        {
                            rest = Ramp.MercyRestSeconds;
                            if (rng.Next(2) == 0) HostStartLunge(false);
                            break;
                        }
                        // Of its own accord, now and then from voyage four (no number drawn with Biting off); with nobody to
                        // lunge at, the hull.
                        if (NibblerCrew.Biting && NibblerBrain.PicksPlayer(rng, crew.Voyage) && HostStartLunge(false)) break;
                        StartWalking();
                    }
                    break;
                case NibblerPhase.Lunging:
                {
                    lungeFor += dt;
                    if (!IsTarget(TargetPlayer, out Vector3 at))
                    {
                        EnterHiding(shortRest: true);   // its target went over the side, out cold or out of the session
                        break;
                    }
                    if (Flat(at - body.position) <= NibblerBrain.LungeStopM)
                    {
                        Enter(NibblerPhase.Growling, -1, TargetPlayer, Angry);
                        timer = 0f;
                        Steer(body.position, 0f);
                        break;
                    }
                    if (lungeFor >= NibblerBrain.LungeGiveUpSeconds)
                    {
                        GaveUp++;
                        EnterHiding(shortRest: true);
                        break;
                    }
                    Steer(at, NibblerBrain.LungeSpeed);
                    break;
                }
                case NibblerPhase.Growling:
                {
                    Steer(body.position, 0f);
                    timer += dt;
                    if (timer < NibblerBrain.GrowlSeconds) break;
                    int target = TargetPlayer;
                    if (IsTarget(target, out Vector3 at) && NibblerBrain.BiteLands(Flat(at - body.position)))
                    {
                        Bites++;
                        // In the safe seconds after waking it takes nothing, and still counts as the snap.
                        if (crew.Vitals != null) crew.Vitals.HostHurt(target, VitalsRules.BiteDamage);
                        EnterHiding(shortRest: true);
                    }
                    else
                    {
                        // A miss: dazed as a punch dazes it (Held with no holder), then the short rest.
                        Misses++;
                        Enter(NibblerPhase.Held, -1);
                        stun = NibblerBrain.MissDazeSeconds;
                        heldFor = 0f;
                    }
                    break;
                }
                case NibblerPhase.Walking:
                    if (Flat(Dinghy.HoleSites[TargetSite] - body.position) <= ReachM)
                    {
                        Enter(NibblerPhase.WindUp, TargetSite);
                        timer = 0f;
                        Steer(body.position, 0f);
                        break;
                    }
                    TrackProgress(standAt, dt);
                    if (sinceProgress >= BlockedSeconds) StartWalking(TargetSite); // blocked: pick again, somewhere else if it can
                    break;
                case NibblerPhase.WindUp:
                    if (Flat(Dinghy.HoleSites[TargetSite] - body.position) > ReachM + ShovedAwayM)
                    {
                        EnterHiding(shortRest: true);   // pushed away from its site: the wind-up is lost, no punch; the short rest
                        break;
                    }
                    Steer(body.position, 0f);
                    timer += dt;
                    if (timer >= NibblerBrain.WindUpSeconds)
                    {
                        // For a person playing one punch is a hole (a sound spot otherwise takes two): what gets past the crew counts.
                        if (Pressure.On && sim.Hull.Sites[TargetSite].State == HoleState.Intact) sim.HostHit(TargetSite);
                        sim.HostHit(TargetSite);
                        Punches++;
                        EnterHiding();
                    }
                    break;
            }
        }

        // Host: hiding with its rest stopped until a later part of the voyage wants it (NibblerCrew, by Ramp.Awake).
        internal bool Dozing;

        // Host: a new part of the voyage has begun: if it is hiding, it is out again within this many seconds.
        internal void HostRouse(float within)
        {
            if (Phase == NibblerPhase.Hiding) rest = Mathf.Min(rest, within);
        }

        // Host: a punch landed on it while it lay free (Fists). It is knocked away at this velocity, a wind-up in progress ends
        // here unpunched, and it is dazed for PunchRules.NibblerDazeSeconds in the Held phase with no holder (Dazed: nobody can
        // grab it); the Held case of HostStep then runs the daze out and takes the short rest.
        internal void HostPunched(Vector3 velocity)
        {
            if (!LiesFree) return;
            HostKnocked(velocity);
            TimesPunched++;
        }

        bool LiesFree => rng != null && Prop != null && Prop.Mode == PropMode.Free && Prop.Holder == -1;

        // Host: thrown while it lay free, by a punch (HostPunched) or the arm's slam or sweep (ArmCrew): knocked away at this
        // velocity, a wind-up lost, dazed as a punch dazes it, then the short rest. Nothing unless it lies free.
        internal void HostKnocked(Vector3 velocity)
        {
            if (!LiesFree) return;
            if (Phase != NibblerPhase.Held) Enter(NibblerPhase.Held, -1);
            stun = PunchRules.NibblerDazeSeconds;
            heldFor = 0f;
            if (!body.isKinematic) body.linearVelocity = velocity;
            TimesKnocked++;
            // A lunge or a growl ended above (into Held), and with it the anger.
        }

        // Host: starts a lunge at the nearest player along the deck of those on deck, not swimming and not out cold (angry:
        // nobody can grab it until it is over). False, and nothing changes, when Biting is off, it does not lie free on deck
        // while sailing, or there is nobody to lunge at.
        internal bool HostStartLunge(bool angry)
        {
            if (!NibblerCrew.Biting || !LiesFree || !Dinghy.InFootprint(body.position)) return false;
            var sim = SimSync.Instance;
            if (sim == null || !sim.Sailing || crew.Session == null) return false;
            onDeckAt.Clear();
            onDeckIds.Clear();
            foreach (int id in crew.Session.PlayerIds)
            {
                if (!IsTarget(id, out Vector3 at)) continue;
                onDeckAt.Add(at);
                onDeckIds.Add(id);
            }
            int pick = NibblerBrain.NearestPlayer(body.position, onDeckAt);
            if (pick < 0) return false;
            Enter(NibblerPhase.Lunging, -1, onDeckIds[pick], angry);
            lungeFor = 0f;
            Lunges++;
            return true;
        }

        // Where one that swam back comes aboard: over the ladder's top, or, on a boat with a hold, in through the planks of it.
        static Vector3 ComesBackAt => Dinghy.HasHold ? new Vector3(-Dinghy.HalfBeam + 0.6f, Height, -0.5f) : Dinghy.LadderTop + Vector3.up * (Height * 0.5f);

        // Host: back on deck angry: an angry lunge at the nearest it can lunge at; with nobody to lunge at the anger is spent
        // and it takes the short rest (plan's ruling: the design's "it goes to the hull instead" would punish a crew already
        // all in the water or out cold).
        void ComeBackAngry()
        {
            AngryReturns++;
            if (!HostStartLunge(true)) EnterHiding(shortRest: true);
        }

        // Host: a player pulled it out of a hole by hand (FixSync.JamPulled, the prop already back free above the site). While
        // Biting and under way it bites the hand (VitalsRules.BiteDamage) and drops dazed for MissDazeSeconds (the Held phase
        // with no holder, so nobody can grab it and the Jammed case never runs for it), its anger spent; then the short rest.
        internal void HostPulledOut(int player)
        {
            if (!NibblerCrew.Biting || rng == null || Prop == null) return;
            var sim = SimSync.Instance;
            if (sim == null || !sim.Sailing) return;
            if (crew.Vitals != null) crew.Vitals.HostHurt(player, VitalsRules.BiteDamage);
            HandBites++;
            Enter(NibblerPhase.Held, -1);
            stun = NibblerBrain.MissDazeSeconds;
            heldFor = 0f;
        }

        // Host: whether a player can be lunged at, and where the host last knew them: known (in the session: PlayerSync forgets
        // a player who left), on deck, not swimming, not out cold.
        bool IsTarget(int player, out Vector3 at)
        {
            at = Vector3.zero;
            if (player < 0 || crew.Players == null || !crew.Players.TryGetLastState(player, out at, out _, out bool swimming)) return false;
            if (swimming || !Dinghy.InFootprint(at) || (Dinghy.HasHold && Mathf.Abs(at.y - body.position.y) > OneLevelM)) return false;
            return crew.Vitals == null || !crew.Vitals.IsOutCold(player);
        }

        // Every phase but Lunging and Growling clears the target and the anger.
        void Enter(NibblerPhase phase, int site, int player = -1, bool angry = false)
        {
            SetPhase(phase, site, player, angry);
            crew.HostSendState(this);
        }

        // shortRest: after any release (let go or broken free), a punch's daze, or a shove off its spot in a wind-up, it rests
        // NibblerBrain.FirstRest, not the voyage's full rest. Either rest draws one number (none with FastRest).
        void EnterHiding(bool shortRest = false)
        {
            Enter(NibblerPhase.Hiding, -1);
            if (Pressure.On && !NibblerCrew.FastRest && SimSync.Instance != null)
                rest = Ramp.NextRest(rng, Ramp.At(crew.Voyage, SimSync.Instance.Clock.Progress01), shortRest);
            else rest = shortRest ? NibblerBrain.FirstRest(rng, NibblerCrew.FastRest) : NibblerBrain.NextRest(rng, NibblerCrew.FastRest, crew.Voyage);
            hideAt = crew.HidingSpotNear(body.position, this);
            bestDist = Flat(hideAt - body.position);
            sinceProgress = 0f;
        }

        // blockedFrom: the site a blocked walk could not reach, left out of this one pick (NibblerBrain.PickSite); -1 after a rest.
        void StartWalking(int blockedFrom = -1)
        {
            var sim = SimSync.Instance;
            int site = NibblerBrain.PickSite(sim.Hull.Sites, rng, crew.SitesClaimedByOthers(this), blockedFrom);
            if (site < 0) { rest = 1f; return; }
            Enter(NibblerPhase.Walking, site);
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
            return NibblerCrew.ClampInside(flat);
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
            if (speed > 0f && Dinghy.HasHold) target = HoldRoute.Next(body.position + Vector3.down * (Height * 0.5f), target, jump: true);
            Vector3 to = target - body.position;
            to.y = 0f;
            Vector3 want = speed > 0f && to.magnitude > 0.05f ? to.normalized * Mathf.Min(speed, to.magnitude * 4f) : Vector3.zero;
            Vector3 v = body.linearVelocity;
            body.AddForce(new Vector3(want.x - v.x, 0f, want.z - v.z) * SteerGain, ForceMode.Acceleration);
        }

        void Hop()
        {
            if (body.isKinematic) return;
            body.linearVelocity = new Vector3((float)(rng.NextDouble() - 0.5), HopSpeed, (float)(rng.NextDouble() - 0.5));
        }

        int JammedSite()
        {
            for (int s = 0; s < Dinghy.HoleSites.Length; s++) if (crew.Fixes.JammedPropAt(s) == Prop.Id) return s;
            return -1;
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    }
}
