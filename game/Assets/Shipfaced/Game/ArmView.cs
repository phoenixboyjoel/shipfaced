using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shipfaced.Game
{
    // What the arm (design 5.5) looks and sounds like, in every window: a stand-in of Segments tapering capsules posed by code
    // for each phase, a dark bubbling patch on the sea as the warning, six sounds made in code, and a camera shake on the slam.
    // Nothing here decides anything or has a collider: ArmCrew holds the arms, and every pose comes from its phase and time
    // (PhaseOf, TimeOf), which every window works out alike; the view keeps no clock of its own for an arm.
    //   the stand-in  Segments capsules end to end along nine joints computed each frame into arrays made once, 0.60 m across
    //                 at segment 0 stepping evenly to 0.20 m at segment 7 (the tip). In the grip segment 0 rises from the sea
    //                 up the outside of the hull, segment 1 crosses the gunwale at the rail point, and 2 to 7 (the deck part)
    //                 lie on the deck and end ArmRules.LieInM in from the rail, a segment's centre near each ArmRules.PunchPoint.
    //                 With art: alternate segments in two instances of Mats/Nibbler (a dark and a lighter red-purple), each
    //                 with a pale sucker (Mats/Cloud) on its underside. In grey box: plain capsules in Mats/Avatar, no suckers.
    //   Warning       segments hidden; a dark disc PatchAcrossM across (an instance of Mats/Hole) on the sea PatchOutM outside
    //                 the rail at the place, at the water's height and tilted with the sea as the bilge is, with six pale
    //                 bubbles bobbing on it. It grows to full size over its first PatchGrowSeconds. Pale spray leaps from it
    //                 to about SprayHighM and falls back, a few drops at a time, so the warning shows over the near rail from
    //                 anywhere on deck; the spray stops when the arm rears up.
    //   Up            it rises out of the patch to stand UpAboveGunwaleM above the gunwale, sways, and tips inboard over the
    //                 last TipOverSeconds onto its grip pose. The patch stays until the slam.
    //   Grip          as above. SweepTell: the last three segments lift TellLiftM at the tip and curl back toward the rail
    //                 over the second; at the sweep's landing the deck part whips across, toward the boat's middle and back,
    //                 in WhipSeconds. SqueezeTell: every segment SqueezeThicker thicker and the deck part bunched (drawn in
    //                 SqueezeDrawIn toward the rail, humped SqueezeHumpM in its middle) and flushed toward a hot red, its end
    //                 pressed down and trembling by 2 cm (eased in and out over SqueezeEaseSeconds). A flinch (FlinchSeconds after Flinched):
    //                 the deck part jumps FlinchJumpM and thins by FlinchThinner; it also recoils FlinchRecoilM toward the rail
    //                 and blanches (neither the jump nor the thinning alone read in a picture).
    //   Leaving       it slides back out along its own length (the joints run back along the grip pose and on down into the
    //                 sea) over ArmTimeline.LeaveSeconds. Its objects are destroyed when it leaves ArmCrew's list (Left), and
    //                 only then; an arm the host removes is gone at once (Ended and Left in one moment).
    //   sounds        Started: ArmGroan at the patch; Landed(Slam): ArmSlam at the middle of the strip; entering SweepTell:
    //                 ArmWhip at the tip; Landed(Sweep): ArmSwish at the rail point; entering SqueezeTell: ArmCreak at the hull
    //                 spot; Ended with BeatenOff: ArmSqueal at the rail point. Nothing for Done or Removed. The groan, the whip
    //                 and the creak play on CodeSounds' ring for long sounds and are stopped when their arm leaves.
    //   the shake     Landed(Slam), in a window whose player is not swimming and not ashore: Rig.Shake(SlamShake01,
    //                 SlamShakeSeconds), which does nothing with the comfort setting off.
    [DefaultExecutionOrder(60)]   // after OceanRig has placed the sea
    public sealed class ArmView : MonoBehaviour
    {
        public const int Segments = 8;
        public const float SlamShake01 = 1f, SlamShakeSeconds = 0.5f;

        const int Joints = Segments + 1, Bubbles = 6, FirstDeckSegment = 2, LiftedFrom = 5;
        const float WideM = 0.60f, TipWideM = 0.20f;
        const float PatchAcrossM = 1.8f, PatchOutM = 0.9f, PatchAboveWaterM = 0.015f, PatchThickM = 0.01f, PatchGrowSeconds = 0.6f;
        const float UnderWaterM = 0.45f;                       // the root joint, below the sea
        const float UpAboveGunwaleM = 2.2f, RiseSeconds = 0.4f, RiseFromM = 3.6f, TipOverSeconds = 0.3f;
        const float TellLiftM = 0.8f, TellCurlM = 0.35f, WhipSeconds = 0.25f, WhipDeg = 70f;
        const float SnatchUpM = 2.6f;                          // of the tip, above where it crosses the rail
        const float SqueezeThicker = 0.15f, SqueezePressM = 0.02f, SqueezeTrembleM = 0.01f, SqueezeTrembleHz = 30f, SqueezeEaseSeconds = 0.15f;
        // (builder's choice, so the squeeze reads in a picture) bunched toward the rail and flushed toward a hot red
        const float SqueezeDrawIn = 0.25f, SqueezeHumpM = 0.3f, SqueezeFlush = 0.85f;
        static readonly Color FlushColour = new(0.85f, 0.12f, 0.18f);
        static readonly int BaseColourId = Shader.PropertyToID("_BaseColor");
        const float FlinchSeconds = 0.25f, FlinchJumpM = 0.15f, FlinchThinner = 0.1f, FlinchRiseSeconds = 0.04f, FlinchHoldSeconds = 0.1f;
        // (builder's choice, so a flinch reads in a picture) it also recoils toward the rail and blanches
        const float FlinchRecoilM = 0.2f, FlinchBlanch = 0.6f;
        static readonly Color BlanchColour = new(1f, 0.85f, 0.88f);
        const float SinkBelowM = 0.6f;                         // how far past the root joint the tip goes as it leaves
        // The warning's spray (so the warning is plain from the far side of the deck, over the near rail): SprayDrops pale
        // drops leap from the patch and fall back, each on its own period and phase, so some are always in the air; their
        // peaks are 0.9 to 1.1 times SprayHighM above the water.
        internal const int SprayDrops = 8;
        const float SprayHighM = 1.2f, SprayFromSeconds = 0.8f, SprayStepSeconds = 0.07f, SprayPhaseStep = 0.618034f;
        const float SprayRingFromM = 0.15f, SprayRingToM = 0.6f, SprayDriftM = 0.15f, SprayDropM = 0.16f;
        const float SuckerAcross = 0.4f, SuckerOut = 0.36f, SuckerTilt = 0.6f;
        const float GroanVolume = 1f, SlamVolume = 1f, CreakVolume = 0.9f, SquealVolume = 0.9f, WhipVolume = 0.9f, SwishVolume = 1f;
        static readonly Color DarkFlesh = new(0.45f, 0.12f, 0.30f), LightFlesh = new(0.55f, 0.18f, 0.36f);
        static readonly Color PatchColour = new(0.03f, 0.05f, 0.07f);

        // The grip pose's nine joints: (metres in from the rail's outer face, height above the deck, metres along the side). The
        // root joint's height is replaced by the water's less UnderWaterM.
        static readonly Vector3[] GripJoints =
        {
            new(-0.55f, 0f, 0f), new(-0.30f, 0.95f, 0f), new(0.35f, 1.02f, 0f), new(0.62f, 0.42f, 0.04f), new(0.82f, 0.22f, 0.08f),
            new(1.02f, 0.16f, 0.02f), new(1.20f, 0.13f, -0.05f), new(1.36f, 0.11f, -0.04f), new(1.50f, 0.14f, 0.03f),
        };
        // Where the bubbles sit on the patch (angle in degrees, radius in metres) and how fast each bobs.
        static readonly Vector3[] BubbleAt =
        {
            new(15f, 0.22f, 5.1f), new(80f, 0.55f, 3.7f), new(150f, 0.35f, 4.4f), new(205f, 0.68f, 2.9f), new(260f, 0.28f, 6.0f), new(320f, 0.5f, 3.3f),
        };

        public static ArmView Instance { get; private set; }
        internal ArmCrew Arms;
        internal CameraRig Rig;
        internal PlayerController Player;

        sealed class Drawn
        {
            public int Id, Place;
            public Transform Root, Patch, Disc;
            public readonly Transform[] Seg = new Transform[Segments];
            public readonly Renderer[] SegRenderer = new Renderer[Segments];
            public readonly Transform[] Sucker = new Transform[Segments];   // null in grey box
            public float Flush, Blanch;                                     // the squeeze's flush and the flinch's blanch now on it
            public readonly Transform[] Bubble = new Transform[Bubbles];
            public readonly Transform[] Spray = new Transform[SprayDrops];
            public AudioSource Groan, Creak, Whip;                          // the long sources it started (stopped when it leaves)
            public bool SprayShown = true;
            public ArmPhase Last;
            public float FlinchAt = float.NegativeInfinity;                 // sea time
            public bool Shown = true, PatchShown = true;
            public Vector3 Tip;
        }

        readonly List<Drawn> drawn = new List<Drawn>();
        readonly List<(int arm, GameObject go)> made = new List<(int, GameObject)>();
        readonly Vector3[] joints = new Vector3[Joints], grip = new Vector3[Joints];
        readonly float[] wide = new float[Segments], arc = new float[Joints];
        Material fleshA, fleshB, grey, pale, patchMat;
        MaterialPropertyBlock block;
        bool subscribed;

        // The two made materials (null in grey box), for checks.
        internal Material ArmMaterialA => fleshA;
        internal Material ArmMaterialB => fleshB;

        void Awake()
        {
            Instance = this;
            block = new MaterialPropertyBlock();
            if (ArtLibrary.Greybox) grey = Resources.Load<Material>("Mats/Avatar");
            else
            {
                Material nibbler = Resources.Load<Material>("Mats/Nibbler");
                fleshA = new Material(nibbler) { name = "ArmFleshDark", color = DarkFlesh };
                fleshB = new Material(nibbler) { name = "ArmFleshLight", color = LightFlesh };
            }
            pale = Resources.Load<Material>("Mats/Cloud");
            patchMat = new Material(Resources.Load<Material>("Mats/Hole")) { name = "ArmPatch", color = PatchColour };
        }

        void Start()
        {
            if (Arms == null) return;
            Arms.Started += OnStarted;
            Arms.Flinched += OnFlinched;
            Arms.Landed += OnLanded;
            Arms.Ended += OnEnded;
            Arms.Left += OnLeft;
            subscribed = true;
            for (int i = 0; i < Arms.All.Count; i++) Make(Arms.All[i]);   // any it already knows (drawn silently)
        }

        void OnDestroy()
        {
            if (subscribed && Arms != null)
            {
                Arms.Started -= OnStarted;
                Arms.Flinched -= OnFlinched;
                Arms.Landed -= OnLanded;
                Arms.Ended -= OnEnded;
                Arms.Left -= OnLeft;
            }
            for (int i = 0; i < drawn.Count; i++) if (drawn[i].Root != null) Destroy(drawn[i].Root.gameObject);
            drawn.Clear();
            if (fleshA != null) Destroy(fleshA);
            if (fleshB != null) Destroy(fleshB);
            if (patchMat != null) Destroy(patchMat);
            if (Instance == this) Instance = null;
        }

        // ---- the members checks read ---------------------------------------------------------------

        // 0 and 1 are outboard, 2 to 7 lie on the deck (7 is the tip); null when that arm is not drawn.
        public Transform SegmentOf(int armId, int i)
        {
            Drawn d = Find(armId);
            return d != null && i >= 0 && i < Segments ? d.Seg[i] : null;
        }

        // The tip as last drawn; false when that arm is not aboard.
        internal bool TipOf(int armId, out Vector3 tip)
        {
            Drawn d = Find(armId);
            tip = d != null ? d.Tip : Vector3.zero;
            return d != null && d.Shown;
        }

        // The warning patch; null unless shown.
        public Transform PatchOf(int armId)
        {
            Drawn d = Find(armId);
            return d != null && d.PatchShown ? d.Patch : null;
        }

        public bool Flinching(int armId)
        {
            Drawn d = Find(armId);
            if (d == null) return false;
            float since = SeaTime - d.FlinchAt;
            return since >= 0f && since < FlinchSeconds;
        }

        // Segment i's sucker; null in grey box or when the arm is not drawn.
        internal Transform SuckerOf(int armId, int i)
        {
            Drawn d = Find(armId);
            return d != null && i >= 0 && i < Segments ? d.Sucker[i] : null;
        }

        // Spray drop i of the warning; null when the arm is not drawn.
        internal Transform SprayOf(int armId, int i)
        {
            Drawn d = Find(armId);
            return d != null && i >= 0 && i < SprayDrops ? d.Spray[i] : null;
        }

        // How many objects made for that arm still exist (checks only).
        internal int ObjectsLeft(int armId)
        {
            int n = 0;
            for (int i = 0; i < made.Count; i++) if (made[i].arm == armId && made[i].go != null) n++;
            return n;
        }

        // Whether any object this view made has a collider (checks only; it calls GetComponent).
        internal bool AnyCollider()
        {
            for (int i = 0; i < made.Count; i++) if (made[i].go != null && made[i].go.GetComponent<Collider>() != null) return true;
            return false;
        }

        Drawn Find(int armId)
        {
            for (int i = 0; i < drawn.Count; i++) if (drawn[i].Id == armId) return drawn[i];
            return null;
        }

        static float SeaTime => SimSync.Instance != null ? SimSync.Instance.SeaTime : 0f;

        // ---- events --------------------------------------------------------------------------------

        void OnStarted(ArmCrew.Arm a)
        {
            Make(a);
            Drawn d = Find(a.Id);
            AudioSource s = CodeSounds.PlayLongAt(CodeSounds.ArmGroan, PatchCentre(a.Place), GroanVolume);
            if (d != null) d.Groan = s;
        }

        void OnFlinched(ArmCrew.Arm a)
        {
            Drawn d = Find(a.Id);
            if (d != null) d.FlinchAt = SeaTime;
        }

        void OnLanded(ArmCrew.Arm a, ArmEventKind kind)
        {
            if (kind == ArmEventKind.Sweep) CodeSounds.PlayAt(CodeSounds.ArmSwish, ArmRules.RailPoint(a.Place), SwishVolume);
            if (kind != ArmEventKind.Slam) return;
            Vector3 strip = ArmRules.RailPoint(a.Place) + In(a.Place) * (ArmRules.LieInM * 0.5f);
            strip.y = Dinghy.DeckY + 0.2f;
            CodeSounds.PlayAt(CodeSounds.ArmSlam, strip, SlamVolume);
            if (Rig != null && Player != null && !Player.Swimming && !Player.Ashore) Rig.Shake(SlamShake01, SlamShakeSeconds);
        }

        void OnEnded(ArmCrew.Arm a)
        {
            if (a.End == ArmEnd.BeatenOff) CodeSounds.PlayAt(CodeSounds.ArmSqueal, ArmRules.RailPoint(a.Place), SquealVolume);
        }

        void OnLeft(ArmCrew.Arm a)
        {
            Drawn d = Find(a.Id);
            if (d == null) return;
            drawn.Remove(d);
            if (d.Root != null) Destroy(d.Root.gameObject);
            StopLong(d.Groan, CodeSounds.ArmGroan);   // an arm removed in its warning leaves no groan at an empty patch
            StopLong(d.Creak, CodeSounds.ArmCreak);
            StopLong(d.Whip, CodeSounds.ArmWhip);
        }

        // Stops a long source this arm started, if it is still playing that clip (the ring may since have handed it on).
        static void StopLong(AudioSource s, AudioClip clip)
        {
            if (s != null && s.isPlaying && s.clip == clip) s.Stop();
        }

        // ---- making --------------------------------------------------------------------------------

        void Make(ArmCrew.Arm a)
        {
            if (Find(a.Id) != null) return;
            for (int i = made.Count - 1; i >= 0; i--) if (made[i].go == null) made.RemoveAt(i);
            var d = new Drawn { Id = a.Id, Place = a.Place, Last = Arms.PhaseOf(a) };
            d.Root = new GameObject("Arm" + a.Id).transform;
            Keep(a.Id, d.Root);
            bool art = grey == null;
            for (int i = 0; i < Segments; i++)
            {
                Transform s = Nibbler.Part(PrimitiveType.Capsule, "ArmSegment" + i, art ? (i % 2 == 0 ? fleshA : fleshB) : grey, d.Root, Vector3.zero, Vector3.one);
                d.Seg[i] = Keep(a.Id, s);
                d.SegRenderer[i] = s.GetComponent<Renderer>();
                if (!art) continue;
                Transform k = Nibbler.Part(PrimitiveType.Sphere, "ArmSucker" + i, pale, d.Root, Vector3.zero, Vector3.one);
                NoShadow(k);
                d.Sucker[i] = Keep(a.Id, k);
            }
            d.Patch = Keep(a.Id, new GameObject("ArmPatch").transform);
            d.Patch.SetParent(d.Root, false);
            d.Disc = Keep(a.Id, Nibbler.Part(PrimitiveType.Cylinder, "ArmPatchDisc", patchMat, d.Patch, Vector3.zero, Vector3.one));
            NoShadow(d.Disc);
            for (int j = 0; j < Bubbles; j++)
            {
                d.Bubble[j] = Keep(a.Id, Nibbler.Part(PrimitiveType.Sphere, "ArmBubble" + j, pale, d.Patch, Vector3.zero, Vector3.one * 0.08f));
                NoShadow(d.Bubble[j]);
            }
            for (int j = 0; j < SprayDrops; j++)
            {
                d.Spray[j] = Keep(a.Id, Nibbler.Part(PrimitiveType.Sphere, "ArmSpray" + j, pale, d.Root, Vector3.zero, Vector3.one * SprayDropM));
                NoShadow(d.Spray[j]);
            }
            drawn.Add(d);
            Draw(d, a);
        }

        Transform Keep(int arm, Transform t)
        {
            made.Add((arm, t.gameObject));
            return t;
        }

        static void NoShadow(Transform t)
        {
            var r = t.GetComponent<Renderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // ---- drawing -------------------------------------------------------------------------------

        void LateUpdate()
        {
            if (Arms == null) return;
            for (int i = 0; i < drawn.Count; i++)
            {
                Drawn d = drawn[i];
                ArmCrew.Arm a = Arms.ById(d.Id);
                if (a != null) Draw(d, a);
            }
        }

        void Draw(Drawn d, ArmCrew.Arm a)
        {
            float t = Arms.TimeOf(a);
            ArmPhase phase = Arms.PhaseOf(a);
            if (phase != d.Last)
            {
                if (phase == ArmPhase.SqueezeTell)
                    d.Creak = CodeSounds.PlayLongAt(CodeSounds.ArmCreak, Dinghy.HoleSites[ArmRules.SiteOf(a.Place)], CreakVolume);
                if (phase == ArmPhase.SweepTell)
                    d.Whip = CodeSounds.PlayLongAt(CodeSounds.ArmWhip, At(a.Place, GripJoints[Joints - 1]), WhipVolume);
                d.Last = phase;
            }

            bool patch = phase == ArmPhase.Warning || phase == ArmPhase.Up;
            bool shown = phase != ArmPhase.Warning && phase != ArmPhase.Gone;
            ShowPatch(d, patch);
            if (patch) PlacePatch(d, t);
            bool spray = phase == ArmPhase.Warning;   // it stops when the arm rears up
            ShowSpray(d, spray);
            if (spray) PlaceSpray(d, t);
            ShowSegments(d, shown);
            if (!shown) return;

            float all = 1f, deck = 1f, squeeze = 0f, flinch = 0f;
            if (phase == ArmPhase.Up) UpPose(a.Place, t - ArmTimeline.UpAt);
            else if (phase == ArmPhase.Leaving) LeavePose(a.Place, t - EndTime(a));
            else
            {
                GripPose(a.Place, joints);
                SweepPose(a.Place, t);
                SnatchPose(a);
                squeeze = SqueezePose(t);
                flinch = FlinchPose(d);
                all = 1f + SqueezeThicker * squeeze;
                deck = 1f - FlinchThinner * flinch;
            }
            SetTint(d, squeeze, flinch);
            for (int i = 0; i < Segments; i++) wide[i] = Mathf.Lerp(WideM, TipWideM, i / (Segments - 1f)) * all * (i >= FirstDeckSegment ? deck : 1f);
            PlaceSegments(d, a.Place);
            d.Tip = joints[Joints - 1];
        }

        // When it lets go, in seconds since its warning: as ArmCrew works it out (the host's word when beaten off or removed).
        static float EndTime(ArmCrew.Arm a) => a.End == ArmEnd.BeatenOff || a.End == ArmEnd.Removed ? a.EndedAt - a.StartedAt : ArmTimeline.LetGoAt;

        static Vector3 In(int place) => ArmRules.Starboard(place) ? Vector3.left : Vector3.right;
        static Vector3 Side(int place) => Vector3.Cross(In(place), Vector3.up);

        static float WaterAt(float x, float z) => SimSync.Instance != null ? SimSync.Instance.Pose.WaterHeightAt(x, z) : 0f;

        static Vector3 PatchCentre(int place)
        {
            Vector3 c = ArmRules.RailPoint(place) - In(place) * PatchOutM;
            c.y = WaterAt(c.x, c.z);
            return c;
        }

        // (in from the rail's outer face, height above the deck, along the side) to the world.
        static Vector3 At(int place, Vector3 g)
        {
            Vector3 rail = ArmRules.RailPoint(place);
            return new Vector3(rail.x, Dinghy.DeckY, rail.z) + In(place) * g.x + Vector3.up * g.y + Side(place) * g.z;
        }

        static void GripPose(int place, Vector3[] o)
        {
            for (int i = 0; i < Joints; i++) o[i] = At(place, GripJoints[i]);
            o[0].y = WaterAt(o[0].x, o[0].z) - UnderWaterM;
        }

        // s: seconds since Up began. A column out of the patch, risen over RiseSeconds, swaying, then tipped onto the grip pose.
        void UpPose(int place, float s)
        {
            GripPose(place, grip);
            Vector3 c = PatchCentre(place);
            float bottom = c.y - UnderWaterM, top = Dinghy.Gunwale + UpAboveGunwaleM;
            float rise = Mathf.Clamp01(s / RiseSeconds);
            rise = 1f - (1f - rise) * (1f - rise);
            float upSeconds = ArmTimeline.SlamAt - ArmTimeline.UpAt;
            float over = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((s - (upSeconds - TipOverSeconds)) / TipOverSeconds));
            for (int i = 0; i < Joints; i++)
            {
                float h = i / (float)(Joints - 1);
                float d = -PatchOutM + 0.18f * Mathf.Sin(Mathf.PI * h) + 0.35f * h * h + 0.06f * Mathf.Sin(6f * s + 2f * h) * h;
                float y = Mathf.Lerp(bottom, top, h) - (1f - rise) * RiseFromM;
                Vector3 column = At(place, new Vector3(d, y - Dinghy.DeckY, 0f));
                joints[i] = Vector3.Lerp(column, grip[i], over) + Vector3.up * (0.5f * h * Mathf.Sin(Mathf.PI * over));
            }
        }

        // The sweep's tell (the last three segments lift and curl back toward the rail) and, just after each sweep lands, the whip.
        void SweepPose(int place, float t)
        {
            var events = ArmTimeline.Events;
            for (int e = 0; e < events.Length; e++)
            {
                if (events[e].Kind != ArmEventKind.Sweep) continue;
                float at = events[e].At, lift;
                if (t >= at - ArmTimeline.SweepTellSeconds && t < at)
                {
                    float u = (t - (at - ArmTimeline.SweepTellSeconds)) / ArmTimeline.SweepTellSeconds;
                    lift = 1f - (1f - u) * (1f - u);
                    Lift(place, lift);
                    return;
                }
                if (t >= at && t < at + WhipSeconds)
                {
                    float u = (t - at) / WhipSeconds;
                    Lift(place, 1f - u);
                    // Toward the boat's middle along the rail, and back.
                    float toward = -Mathf.Sign(ArmRules.RailPoint(place).z) * Mathf.Sign(Vector3.Cross(Vector3.up, In(place)).z);
                    Quaternion turn = Quaternion.AngleAxis(toward * WhipDeg * Mathf.Sin(Mathf.PI * u), Vector3.up);
                    Vector3 pivot = joints[FirstDeckSegment];
                    for (int i = FirstDeckSegment + 1; i < Joints; i++) joints[i] = pivot + turn * (joints[i] - pivot);
                    return;
                }
            }
        }

        // Up with a sailor in its tip (Snatch), waving them in and out over the deck and from side to side.
        void SnatchPose(ArmCrew.Arm a)
        {
            var snatch = Snatch.Instance;
            float since = 0f, k = snatch != null ? snatch.Lift01(a.Id, out since) : 0f;
            if (k <= 0f) return;
            float inOut = 1.25f + 0.75f * Mathf.Sin(5.2f * since), side = 1.1f * Mathf.Sin(7.7f * since), up = SnatchUpM + 0.35f * Mathf.Sin(9.1f * since);
            Vector3 foot = GripJoints[1];
            for (int i = FirstDeckSegment; i < Joints; i++)
            {
                float u = (i - 1) / (float)(Joints - 2);
                Vector3 g = new Vector3(foot.x + inOut * u * u + 0.45f * Mathf.Sin(Mathf.PI * u), foot.y + up * Mathf.Sin(0.5f * Mathf.PI * u), side * u * u);
                joints[i] = Vector3.Lerp(joints[i], At(a.Place, g), k);
            }
        }

        void Lift(int place, float k)
        {
            Vector3 back = -In(place);
            for (int i = LiftedFrom + 1; i < Joints; i++)
            {
                float h = (i - LiftedFrom) / (float)(Joints - 1 - LiftedFrom);   // 1/3, 2/3, 1
                joints[i] += Vector3.up * (TellLiftM * k * h) + back * (TellCurlM * k * h * h);
            }
        }

        // How far into the squeeze's tightening (0 to 1), with the deck part pressed down and trembling.
        float SqueezePose(float t)
        {
            var events = ArmTimeline.Events;
            float k = 0f;
            for (int e = 0; e < events.Length; e++)
            {
                if (events[e].Kind != ArmEventKind.Squeeze) continue;
                float at = events[e].At, from = at - ArmTimeline.SqueezeTellSeconds;
                if (t >= from && t < at) { k = Mathf.Clamp01((t - from) / SqueezeEaseSeconds); break; }
                if (t >= at && t < at + SqueezeEaseSeconds) { k = 1f - (t - at) / SqueezeEaseSeconds; break; }
            }
            if (k <= 0f) return 0f;
            // Bunched: the deck part draws in toward the rail and humps in its middle (the 15 % and 2 cm alone did not read in a
            // picture), its end pressed down and trembling.
            Vector3 root = joints[FirstDeckSegment];
            for (int i = FirstDeckSegment + 1; i < Joints; i++)
            {
                float h = (i - FirstDeckSegment) / (float)(Joints - 1 - FirstDeckSegment);
                Vector3 p = joints[i];
                Vector3 drawnIn = root + (p - root) * (1f - SqueezeDrawIn * k);
                p.x = drawnIn.x;
                p.z = drawnIn.z;
                p.y += k * (SqueezeHumpM * Mathf.Sin(Mathf.PI * h) - SqueezePressM * h + SqueezeTrembleM * Mathf.Sin(2f * Mathf.PI * SqueezeTrembleHz * t + i));
                joints[i] = p;
            }
            return k;
        }

        // 0 to 1: how far into its flinch the arm is (up fast, held, down again), with the deck part lifted by that much.
        float FlinchPose(Drawn d)
        {
            float since = SeaTime - d.FlinchAt;
            if (since < 0f || since >= FlinchSeconds) return 0f;
            float f = since < FlinchRiseSeconds ? since / FlinchRiseSeconds
                : since < FlinchHoldSeconds ? 1f : 1f - (since - FlinchHoldSeconds) / (FlinchSeconds - FlinchHoldSeconds);
            Vector3 back = -In(d.Place) * (FlinchRecoilM * f);
            joints[FirstDeckSegment] += Vector3.up * (0.5f * FlinchJumpM * f) + back * 0.5f;
            for (int i = FirstDeckSegment + 1; i < Joints; i++) joints[i] += Vector3.up * (FlinchJumpM * f) + back;
            return f;
        }

        // s: seconds since it let go. Every joint runs back along the grip pose by the same distance, and past the root joint on
        // down into the sea, so the tip goes outboard all the way.
        void LeavePose(int place, float s)
        {
            GripPose(place, grip);
            arc[0] = 0f;
            for (int i = 1; i < Joints; i++) arc[i] = arc[i - 1] + Vector3.Distance(grip[i - 1], grip[i]);
            float shift = Mathf.Clamp01(s / ArmTimeline.LeaveSeconds) * (arc[Joints - 1] + SinkBelowM);
            Vector3 down = (grip[0] - grip[1]).normalized;
            for (int i = 0; i < Joints; i++)
            {
                float at = arc[i] - shift;
                if (at <= 0f) { joints[i] = grip[0] + down * -at; continue; }
                int k = 1;
                while (k < Joints - 1 && arc[k] < at) k++;
                float span = arc[k] - arc[k - 1];
                joints[i] = Vector3.Lerp(grip[k - 1], grip[k], span > 1e-6f ? (at - arc[k - 1]) / span : 0f);
            }
        }

        void PlaceSegments(Drawn d, int place)
        {
            Vector3 side = Side(place);
            for (int i = 0; i < Segments; i++)
            {
                Vector3 a = joints[i], b = joints[i + 1], v = b - a;
                float len = v.magnitude, w = wide[i];
                Vector3 dir = len > 1e-5f ? v / len : Vector3.up;
                Transform s = d.Seg[i];
                s.SetPositionAndRotation((a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, dir));
                s.localScale = new Vector3(w, (len + w) * 0.5f, w);   // the caps reach half a width past each joint
                Transform k = d.Sucker[i];
                if (k == null) continue;
                Vector3 under = Vector3.Cross(dir, side);
                under = (under + side * (i % 2 == 0 ? SuckerTilt : -SuckerTilt)).normalized;
                k.position = (a + b) * 0.5f + under * (w * SuckerOut);
                k.localScale = Vector3.one * (w * SuckerAcross);
            }
        }

        void PlacePatch(Drawn d, float t)
        {
            Vector3 c = PatchCentre(d.Place);
            var sim = SimSync.Instance;
            d.Patch.SetPositionAndRotation(c + Vector3.up * PatchAboveWaterM, sim != null ? sim.Pose.TiltInv : Quaternion.identity);
            float grow = Mathf.Min(1f, 0.35f + 0.65f * Mathf.Max(0f, t) / PatchGrowSeconds);
            d.Disc.localScale = new Vector3(PatchAcrossM * grow, PatchThickM * 0.5f, PatchAcrossM * grow);
            for (int j = 0; j < Bubbles; j++)
            {
                Vector3 b = BubbleAt[j];
                float bob = Mathf.Abs(Mathf.Sin(t * b.z + j));
                float r = b.y * grow, ang = b.x * Mathf.Deg2Rad + 0.3f * t;
                d.Bubble[j].localPosition = new Vector3(Mathf.Cos(ang) * r, 0.03f + 0.05f * bob, Mathf.Sin(ang) * r);
                d.Bubble[j].localScale = Vector3.one * ((0.07f + 0.025f * (j % 3)) * (0.6f + 0.4f * Mathf.Abs(Mathf.Sin(t * b.z * 1.3f))));
            }
        }

        // The squeeze's flush and the flinch's blanch on every segment's own colour, through one property block (set only when
        // either changes; cleared at rest, so the segment draws its material's colour).
        void SetTint(Drawn d, float squeeze, float flinch)
        {
            if (Mathf.Approximately(d.Flush, squeeze) && Mathf.Approximately(d.Blanch, flinch)) return;
            d.Flush = squeeze;
            d.Blanch = flinch;
            for (int i = 0; i < Segments; i++)
            {
                Renderer r = d.SegRenderer[i];
                if (squeeze <= 0f && flinch <= 0f) { r.SetPropertyBlock(null); continue; }
                Color own = grey != null ? grey.color : i % 2 == 0 ? DarkFlesh : LightFlesh;
                Color c = Color.Lerp(own, FlushColour, SqueezeFlush * squeeze);
                if (i >= FirstDeckSegment) c = Color.Lerp(c, BlanchColour, FlinchBlanch * flinch);
                block.SetColor(BaseColourId, c);
                r.SetPropertyBlock(block);
            }
        }

        // t: seconds since the warning began. Each drop runs a parabola from the water to its peak and back on its own period,
        // the drops' phases spread evenly, drifting outward a little as each rises and falls.
        static void PlaceSpray(Drawn d, float t)
        {
            Vector3 c = PatchCentre(d.Place);
            for (int j = 0; j < SprayDrops; j++)
            {
                float period = SprayFromSeconds + SprayStepSeconds * j;
                // Phases by the golden ratio: spread evenly by j / SprayDrops, they lined up with the stepped periods and every
                // drop met the water at once near 1.5 s. With these, at least three drops are over 0.75 m at every moment.
                float u = Mathf.Repeat(Mathf.Max(0f, t) / period + Mathf.Repeat(j * SprayPhaseStep, 1f), 1f);
                float high = SprayHighM * (0.9f + 0.2f * ((j * 5) % SprayDrops) / (SprayDrops - 1f));
                float ang = j * (2f * Mathf.PI / SprayDrops) + 0.7f * j;
                float r = Mathf.Lerp(SprayRingFromM, SprayRingToM, ((j * 3) % SprayDrops) / (SprayDrops - 1f)) + SprayDriftM * u;
                Vector3 p = c + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                p.y = WaterAt(p.x, p.z) + high * 4f * u * (1f - u);
                d.Spray[j].position = p;
                d.Spray[j].localScale = Vector3.one * (SprayDropM * (1f - 0.35f * u));   // a drop thins as it falls
            }
        }

        static void ShowSpray(Drawn d, bool show)
        {
            if (d.SprayShown == show) return;
            d.SprayShown = show;
            for (int j = 0; j < SprayDrops; j++) d.Spray[j].gameObject.SetActive(show);
        }

        static void ShowPatch(Drawn d, bool show)
        {
            if (d.PatchShown == show) return;
            d.PatchShown = show;
            d.Patch.gameObject.SetActive(show);
        }

        static void ShowSegments(Drawn d, bool show)
        {
            if (d.Shown == show) return;
            d.Shown = show;
            for (int i = 0; i < Segments; i++)
            {
                d.Seg[i].gameObject.SetActive(show);
                if (d.Sucker[i] != null) d.Sucker[i].gameObject.SetActive(show);
            }
        }
    }
}
