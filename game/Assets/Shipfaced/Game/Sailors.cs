using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // Draws every player as the sailor (Model: the painted bobblehead taken in from Tripo, cut into thirteen rigid parts) in
    // the colour and hat the host settled for them (LookSync). The capsule PlayerSync makes stays the body that rules and
    // scenarios read; the sailor only hangs under it (ArtLibrary.Attach, real size, its own materials) and the capsule's own
    // renderer and the hand sphere are switched off. With -greybox, or without the model, the capsule is drawn as before,
    // tinted the player's colour, with a primitive for the hat.
    //   colour  every renderer of the sailor draws CrewMaterial(its imported material, colour): the painted material with the
    //           crew's copy of the texture. The hat's meshes are drawn as PaletteSwap.Recoloured(mesh, Crew0, Crew0 + colour).
    //           A colour of 8 or more draws as 0 and a hat of 6 or more as none (the host's bytes are not range-checked).
    //   hat     HatModels[hat] under HatSocket at HatScale; none for 0. Rebuilt whenever LookSync changes.
    //   motion  per window and cosmetic, nothing sent: a walk bob (up to 3 cm, at a rate set by ground speed), the feet
    //           alternating, both arms hanging as damped pendulums pushed by the body's acceleration, the pupils lagging as
    //           the Nibbler's do. While a player holds something ArmR and ForearmR turn so HandR points at the hand target.
    //   punch   Swing (FistView, on another player's punch): for SwingSeconds the sailor's own right arm (ArmL, ForearmL: the
    //           model's names are the viewer's side) jabs straight ahead and back, over the pendulum; the hold keeps ArmR. In
    //           grey box a sphere shows at chest height ahead.
    //   lying   SetLying (VitalsView, while out cold): the sailor lies flat on the deck where its body stands (see "lying").
    //           Another player's rigged sailor falls, lies and gets up by its own clips instead (SailorRig, "down").
    //   wobble  SetWobble (VitalsView, from the level the host sent): the drawn sailor sways and hiccups (see "the wobble").
    // This window's own sailor is built the same way under the local body and stays hidden until ShowLocal(true).
    public sealed class Sailors : MonoBehaviour
    {
        // The model for each hat number (Sim Looks: 1 bandana, 2 tricorn, 3 cap, 4 pot, 5 bucket; 0 is none).
        internal static readonly string[] HatModels = { null, "hat_bandana", "hat_tricorn", "hat_cap", "hat_pot", "hat_bucket" };

        // The painted sailor taken in from Tripo (tools/blender/intake/sailor_b.json), with one copy of its texture per crew
        // colour beside it in Resources/Models (sailor_b_crew_<colour>, tools/blender/sf_kit/crew_tint.py).
        internal const string Model = "sailor_b";
        internal const float HatScale = 1.25f;                     // hat_room.radius / hats.ROOM radius (0.2375 / 0.19); change both together

        static readonly Texture2D[] crewTextures = new Texture2D[Shipfaced.Sim.Looks.Colours];
        static readonly bool[] crewTried = new bool[Shipfaced.Sim.Looks.Colours];
        static readonly Dictionary<(Material, int), Material> crewMaterials = new Dictionary<(Material, int), Material>();
        static bool namesLogged;

        // How many CrewTexture has loaded; 0 in grey box (nothing asks for one without a model).
        internal static int CrewTexturesLoaded
        {
            get
            {
                int n = 0;
                foreach (var t in crewTextures) if (t != null) n++;
                return n;
            }
        }

        // Resources "Models/sailor_b_crew_<colour>", loaded once; null if missing or out of range.
        internal static Texture2D CrewTexture(int colour)
        {
            if (colour < 0 || colour >= crewTextures.Length) return null;
            if (!crewTried[colour])
            {
                crewTried[colour] = true;
                crewTextures[colour] = Resources.Load<Texture2D>("Models/" + Model + "_crew_" + colour);
            }
            return crewTextures[colour];
        }

        // A copy of the model's painted material, made once per (painted, colour), with every texture property that held a
        // texture now holding CrewTexture(colour); painted itself if that texture is missing. The property names are read from
        // the material (glTFast names them), not assumed.
        internal static Material CrewMaterial(Material painted, int colour)
        {
            if (painted == null) return null;
            Texture2D tex = CrewTexture(colour);
            if (tex == null) return painted;
            if (crewMaterials.TryGetValue((painted, colour), out Material done) && done != null) return done;
            var copy = new Material(painted) { name = painted.name + "_crew" + colour };
            var swapped = new List<string>();
            foreach (string property in painted.GetTexturePropertyNames())
                if (painted.GetTexture(property) != null)
                {
                    copy.SetTexture(property, tex);
                    swapped.Add(property);
                }
            if (!namesLogged)
            {
                namesLogged = true;
                Debug.Log("Sailors: " + painted.name + " (" + painted.shader.name + ") holds a texture in " + string.Join(", ", swapped) + "; each now holds " + tex.name);
            }
            crewMaterials[(painted, colour)] = copy;
            return copy;
        }

        const float CentreAboveFeet = 0.85f;      // the capsule's centre, which is the sailor's origin
        const float BobM = 0.03f, StrideM = 0.9f, FullStrideSpeed = 1.5f, FootSwingDeg = 22f, FootLiftM = 0.03f;
        const float ArmLength = 0.5f, ArmOmega2 = 20f, ArmDamping = 3.6f, ArmWalkRad = 0.3f, ArmMaxRad = 1.2f, ForearmLag = 0.5f;
        const float ArmInwardRad = 0.08f;        // an arm hangs outside the body: it barely swings in through it
        const float PointRate = 5f;               // 1/s, how fast the arm comes up to point and drops again
        const float MaxAcceleration = 25f, TeleportSpeed = 15f;
        // The punch others see, with the sailor's own right arm (the parts named ArmL and ForearmL: the model's L and R are
        // the viewer's side). For SwingSeconds the arm is aimed so the mitt jabs straight ahead along the sailor's facing, at
        // a point JabAheadM in front of the body, JabUpM above the shoulder (so the arm comes up to about 100 degrees from
        // hanging) and JabSideM out from the centre line on the arm's own side; in grey box a GreyFistM sphere at chest height
        // (GreyFistUpM above the capsule's centre), GreyFistAheadM in front.
        internal const float SwingSeconds = 0.3f;
        const float JabAheadM = 0.6f, JabUpM = 0.1f, JabSideM = 0.1f, GreyFistM = 0.14f, GreyFistUpM = 0.4f, GreyFistAheadM = 0.6f;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public static Sailors Instance { get; private set; }

        internal PlayerSync Players;
        internal LookSync Looks;
        internal NetSession Session;

        sealed class Sailor
        {
            public Transform Root;                 // the capsule (remote) or the local anchor
            public Renderer Capsule;               // drawn in grey box, off under a model
            public float InvScaleY = 1f;
            public Transform Model, Body, HatSocket, ArmL, ArmR, ForearmL, ForearmR, HandR, FootL, FootR;
            public readonly Transform[] Eyes = new Transform[2], Pupils = new Transform[2];
            public readonly Vector3[] PupilRest = new Vector3[2];
            public float PupilUnit = 1f;
            public Quaternion ArmLRest, ArmRRest, ForeLRest, ForeRRest, FootLRest, FootRRest;
            public Vector3 FootLPos, FootRPos;
            public Renderer BodyRenderer;
            public readonly List<Renderer> Painted = new List<Renderer>();          // the sailor's renderers (the hat's are not)
            public readonly List<Material[]> Imported = new List<Material[]>();     // each one's materials as glTFast made them
            public readonly List<MeshFilter> Filters = new List<MeshFilter>();
            public readonly List<Mesh> Sources = new List<Mesh>();
            public int SailorFilters;              // Filters[0, SailorFilters) are the sailor's; the rest the hat's
            public Transform Hat;
            public int HatShown = -1, ColourShown = -1;
            public MaterialPropertyBlock Tint;
            // Motion.
            public Vector3 LastPos, Vel, PrevVel;
            public float Phase, Point, Seat;
            public readonly Vector2[] Swing = new Vector2[2], SwingVel = new Vector2[2];
            public readonly float[] Side = new float[2];   // which way out from the body each arm hangs (body x), +1 or -1
            // The punch (FistView): Swing starts it; the sailor's own right arm (ArmL, ForearmL) or, in grey box, GreyFist
            // shows it for SwingSeconds.
            public float SwingAt = float.NegativeInfinity;
            public int Swings;
            public Transform GreyFist;
            // The mesh of the sailor's own right forearm and mitt (ForearmL): its filter and renderer, and the middle of the mitt
            // in its space (HandR, an empty in the other mitt, mirrored across the body).
            public MeshFilter HandFilter;
            public Renderer HandRenderer;
            public Vector3 HandInMesh;
            // Lying flat (out cold, SetLying): the model turned onto its back, or in grey box the stand-in capsule drawn lying.
            public bool Lying;
            public bool Falls;             // down by the rig's own clips (SailorRig, "down"), the model left standing
            public float FallSwayDeg;      // the wobble's sway as it went down, faded out by the fall
            public Vector3 ModelScale;     // the model's local scale standing (ArtLibrary's real size)
            public float BackM;            // how far the model's back lies behind its origin, metres
            public Transform Lain;         // grey box: the lying stand-in, made when first needed
            // The wobble (SetWobble): its level, the roll drawn this frame, when the hop count started and when the last hop began; in
            // grey box the swaying stand-in (a pivot at the feet in metres, the turning part under it, the capsule under that) and
            // where the grey hat rests standing.
            public int Wobble;
            public float SwayDeg, HopFrom, HopAt = float.NegativeInfinity;
            public Transform SwayPivot, SwayRoll;
            public Renderer SwayRenderer;
            public Vector3 HatRest;
            public bool HatMoved;
            // The rigged sailor drawn in place of the parts (SailorRig), null when the parts are drawn.
            public SailorRig Rig;
        }

        readonly Dictionary<int, Sailor> sailors = new Dictionary<int, Sailor>();
        readonly HashSet<int> lying = new HashSet<int>();   // players told to lie, kept for a sailor not yet built
        int localLyingAs = -1;                              // the id the local sailor was told to lie under
        readonly Dictionary<int, int> wobbles = new Dictionary<int, int>();   // players' wobble levels, kept for a sailor not yet built
        int localWobbleAs = -1;                             // the id the local sailor was told to wobble under
        Sailor local;
        Material avatarMat;

        void Awake()
        {
            Instance = this;
            avatarMat = Resources.Load<Material>("Mats/Avatar");
        }

        void Start()
        {
            if (Players != null)
            {
                Players.AvatarCreated += OnAvatarCreated;
                Players.AvatarRemoved += OnAvatarRemoved;
            }
            if (Looks != null) Looks.Changed += OnLooksChanged;
            BuildLocal();
        }

        void OnDestroy()
        {
            if (Players != null)
            {
                Players.AvatarCreated -= OnAvatarCreated;
                Players.AvatarRemoved -= OnAvatarRemoved;
            }
            if (Looks != null) Looks.Changed -= OnLooksChanged;
            if (Instance == this) Instance = null;
            foreach (var s in sailors.Values) s.Rig?.Dispose();
            local?.Rig?.Dispose();
        }

        // ---- queries --------------------------------------------------------------------------

        Sailor Find(int id)
        {
            if (Session != null && id == Session.LocalId && !sailors.ContainsKey(id)) return local;
            return sailors.TryGetValue(id, out var s) ? s : null;
        }

        // A sailor model is drawn for this player.
        public bool Modelled(int id)
        {
            Sailor s = Find(id);
            return s != null && s.Model != null;
        }

        // The hat drawn on this player, null for none.
        public Transform HatOf(int id) => Find(id)?.Hat;

        // The colour this player is drawn in, read from what is drawn: the crew swatch of the crew texture the Body renderer
        // draws, or in grey box the capsule's tint. Clear when it cannot be read.
        public Color ColourOf(int id)
        {
            Sailor s = Find(id);
            if (s == null) return Color.clear;
            if (s.Model == null)
            {
                if (s.Capsule == null) return Color.clear;
                s.Capsule.GetPropertyBlock(s.Tint);
                return s.Tint.GetColor(BaseColor);
            }
            Material drawn = s.BodyRenderer != null ? s.BodyRenderer.sharedMaterial : null;
            if (drawn == null) return Color.clear;
            foreach (string property in drawn.GetTexturePropertyNames())
            {
                Texture tex = drawn.GetTexture(property);
                if (tex == null) continue;
                for (int c = 0; c < Shipfaced.Sim.Looks.Colours; c++)
                    if (tex == CrewTexture(c)) return PaletteSwap.Swatch(PaletteSwap.Crew0 + c);
            }
            return Color.clear;
        }

        // This window's own sailor; hidden unless shown.
        internal Transform LocalSailor => local?.Root;

        // Shown again, its motion starts from where it is now and at rest, not from where it was last drawn.
        internal void ShowLocal(bool show)
        {
            if (local == null) return;
            if (local.Rig != null)
            {
                // Rigged, this window's own sailor is always drawn: headless in first person, whole while shown.
                local.Rig.HideHead = !show;
                ShadowOnlyHat(local);
                return;
            }
            if (local.Root.gameObject.activeSelf == show) return;
            if (show)
            {
                local.LastPos = local.Root.position;
                local.Vel = local.PrevVel = Vector3.zero;
                for (int i = 0; i < 2; i++) local.Swing[i] = local.SwingVel[i] = Vector2.zero;
            }
            local.Root.gameObject.SetActive(show);
        }

        // ---- lying (out cold) ------------------------------------------------------------------
        // Out cold, a sailor lies flat on the deck where its body stands (VitalsView, in every window). With a model the model is
        // turned LyingTurnDeg about the sailor's own left-right axis (onto its back, face up, head toward its heels' old facing)
        // and lowered so its back rests on the deck; its local scale is swapped so the turn draws it undistorted under the
        // capsule's non-uniform scale, and the walk bob, arms, feet, holding pose and pupils rest while it lies. In grey box a
        // stand-in capsule of the same size lies on the deck in the drawn capsule's place, which is switched off meanwhile (and
        // the grey hat hidden). The body transform PlayerSync owns is never turned, moved or scaled.
        // Another player's rigged sailor (Falls) is not turned: its clips throw it down, hold it there and get it up after it
        // wakes, and nothing else moves it meanwhile. This window's own body keeps the turn, as the view lies down in a quarter
        // of a second and would look through a falling chest.
        const float LyingTurnDeg = -90f;
        const float GreyRadiusM = 0.3f, GreyHalfHeightM = CentreAboveFeet;

        internal void SetLying(int id, bool on)
        {
            if (on) lying.Add(id); else lying.Remove(id);
            Sailor s = Find(id);
            // At session end the session gives up its local id before the wake arrives: match the id the local sailor lay under.
            if (s == null && !on && local != null && local.Lying && id == localLyingAs) s = local;
            if (s == local && on) localLyingAs = id;
            if (s == null || s.Lying == on) return;
            s.Lying = on;
            ShowLying(s);
        }

        internal bool LyingOf(int id)
        {
            Sailor s = Find(id);
            return s != null ? s.Lying : lying.Contains(id);
        }

        // What is drawn: the angle between the drawn sailor's own up (the model's, the lying stand-in's, the swaying stand-in's, or
        // the capsule's), as drawn (with the scales above it, so a turn sheared by the root's scale reads as it is drawn), and the
        // world's up. NaN for an unknown player.
        internal float TiltFromUprightDeg(int id)
        {
            Sailor s = Find(id);
            if (s == null) return float.NaN;
            if (s.Falls && s.Rig.Down) return s.Rig.LeanDeg;
            Transform drawn = s.Model != null ? s.Model : s.Lying && s.Lain != null ? s.Lain
                : s.SwayRenderer != null && s.SwayRenderer.gameObject.activeInHierarchy ? s.SwayRenderer.transform
                : s.Capsule != null ? s.Capsule.transform : s.Root;
            return Vector3.Angle(drawn.TransformVector(Vector3.up), Vector3.up);
        }

        // The bottom of the box Unity keeps round the drawn rigged sailor, metres above the deck; NaN without one. The box can
        // reach some way below the skin, so compare it with the same sailor standing.
        internal float LowestDrawnM(int id)
        {
            Sailor s = Find(id);
            return s != null && s.Rig != null ? s.Rig.Body.bounds.min.y : float.NaN;
        }

        // The look that does not change frame to frame; Move keeps the model's lowered position while it lies.
        void ShowLying(Sailor s)
        {
            Vector3 k = s.Root.lossyScale;
            if (s.Model != null)
            {
                // Under the root's scale S, a turn R about x with local scale M draws S R M; with M = (1/Sx, 1/Sz, 1/Sy) that is
                // exactly R (the turn swaps which of S's axes lies along y and z).
                if (s.Lying)
                {
                    s.Falls = s.Rig != null && s.Rig.CanFall && s != local;
                    s.FallSwayDeg = s.SwayDeg;
                }
                bool turned = s.Lying && !s.Falls;
                s.Model.localRotation = turned ? Quaternion.Euler(LyingTurnDeg, 0f, 0f) : Quaternion.identity;
                s.Model.localScale = turned ? new Vector3(1f / k.x, 1f / k.z, 1f / k.y) : s.ModelScale;
                if (!turned) s.Model.localPosition = Vector3.zero;
                RestLimbs(s);
                return;
            }
            if (s.Lying && s.Lain == null) BuildLain(s, k);
            if (s.Lain != null) s.Lain.gameObject.SetActive(s.Lying);
            if (s.Capsule != null) s.Capsule.enabled = !s.Lying;
            if (s.Hat != null) s.Hat.gameObject.SetActive(!s.Lying);
        }

        // Grey box: a capsule the drawn one's size (0.6 m across, 1.7 m long), lying along the sailor's facing with its side on
        // the deck, under the root, in metres whatever the root's scale; the capsule's material and tint.
        void BuildLain(Sailor s, Vector3 k)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            g.name = "Lying";
            DestroyImmediate(g.GetComponent<Collider>());
            Transform t = g.transform;
            t.SetParent(s.Root, false);
            t.localRotation = Quaternion.Euler(LyingTurnDeg, 0f, 0f);
            float d = 2f * GreyRadiusM;
            t.localScale = new Vector3(d / k.x, GreyHalfHeightM / k.z, d / k.y);   // see ShowLying: the turn swaps y and z
            t.localPosition = new Vector3(0f, (GreyRadiusM - CentreAboveFeet) / k.y, 0f);
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = s.Capsule != null ? s.Capsule.sharedMaterial : avatarMat;
            r.SetPropertyBlock(s.Tint);
            s.Lain = t;
        }

        // Arms, forearms and feet back at their rest poses (a lying sailor is posed lying, not walking).
        static void RestLimbs(Sailor s)
        {
            s.ArmL.localRotation = s.ArmLRest;
            s.ArmR.localRotation = s.ArmRRest;
            s.ForearmL.localRotation = s.ForeLRest;
            s.ForearmR.localRotation = s.ForeRRest;
            s.FootL.localRotation = s.FootLRest;
            s.FootR.localRotation = s.FootRRest;
            s.FootL.localPosition = s.FootLPos;
            s.FootR.localPosition = s.FootRPos;
            for (int i = 0; i < 2; i++) { s.Swing[i] = s.SwingVel[i] = Vector2.zero; s.Pupils[i].localPosition = s.PupilRest[i]; }
            s.Point = 0f;
        }

        // How far the model's back lies behind its origin (metres): the furthest -z of its meshes' bounds, read once as built.
        static float BackOf(Transform model)
        {
            float minZ = 0f;
            foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null) continue;
                Bounds b = f.sharedMesh.bounds;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((c & 1) == 0 ? -1f : 1f, (c & 2) == 0 ? -1f : 1f, (c & 4) == 0 ? -1f : 1f));
                    minZ = Mathf.Min(minZ, model.InverseTransformPoint(f.transform.TransformPoint(corner)).z);
                }
            }
            return -minZ;
        }

        // ---- the wobble ------------------------------------------------------------------------
        // A sailor with a wobble (every window, whatever its own comfort setting) rolls by WobbleRules.SwayDeg(level, Time.time + Seat)
        // about its own forward axis at the feet, and every WobbleRules.HiccupEvery(level) seconds (counted from the last hop, or
        // from the level leaving 0) hops HiccupHopM up and back over WobbleRules.HiccupJoltSeconds (plan's choice). A lying sailor
        // does not sway or hop (its count starts again when it gets up). With a model the model is turned and lifted; under the
        // capsule's non-uniform scale the turn is chosen so the drawn up axis leans by exactly the sway (the width leans a little
        // more: the scale shears any turn that is not a quarter). In grey box a stand-in capsule of the drawn one's size is turned
        // under a pivot at the feet that undoes the root's scale (so it turns without shear), in the drawn capsule's place, which is
        // switched off meanwhile; the grey hat follows it. The body transform PlayerSync owns is never turned, moved or scaled.
        internal const float HiccupHopM = 0.04f;

        internal void SetWobble(int id, int level)
        {
            level = Mathf.Clamp(level, 0, WobbleRules.MaxLevel);
            if (level > 0) wobbles[id] = level; else wobbles.Remove(id);
            Sailor s = Find(id);
            // As SetLying: at session end the local id may already be gone when the level is cleared.
            if (s == null && level == 0 && local != null && local.Wobble > 0 && id == localWobbleAs) s = local;
            if (s == local && level > 0) localWobbleAs = id;
            if (s != null) ApplyWobble(s, level);
        }

        static void ApplyWobble(Sailor s, int level)
        {
            if (s.Wobble == 0 && level > 0) s.HopFrom = Time.time;
            s.Wobble = level;
        }

        // The roll drawn on that sailor this frame, degrees (0 for an unknown player).
        internal float SwayDegOf(int id)
        {
            Sailor s = Find(id);
            return s != null ? s.SwayDeg : 0f;
        }

        // This frame's sway and hop for s (both 0 at level 0 or lying).
        static void StepWobble(Sailor s, out float swayDeg, out float hopM)
        {
            swayDeg = 0f;
            hopM = 0f;
            float now = Time.time;
            if (s.Wobble > 0 && !s.Lying)
            {
                swayDeg = WobbleRules.SwayDeg(s.Wobble, now + s.Seat);
                if (now - s.HopFrom >= WobbleRules.HiccupEvery(s.Wobble))
                {
                    s.HopFrom = now;
                    s.HopAt = now;
                }
                float u = (now - s.HopAt) / WobbleRules.HiccupJoltSeconds;
                if (u >= 0f && u < 1f) hopM = HiccupHopM * Mathf.Sin(Mathf.PI * u);
            }
            else if (s.Lying) s.HopFrom = now;
            s.SwayDeg = swayDeg;
        }

        // The model turned by swayDeg about its own forward axis at the feet and lifted by liftM (metres).
        static void SwayModel(Sailor s, float swayDeg, float liftM)
        {
            var lifted = new Vector3(0f, liftM * s.InvScaleY, 0f);
            if (swayDeg == 0f)
            {
                s.Model.localRotation = Quaternion.identity;
                s.Model.localPosition = lifted;
                return;
            }
            // Under the root's scale S a turn of phi about z draws the up axis at atan(Sx / Sy * tan phi) from upright.
            Vector3 k = s.Root.lossyScale;
            float phi = Mathf.Atan(Mathf.Tan(swayDeg * Mathf.Deg2Rad) * k.y / k.x) * Mathf.Rad2Deg;
            Quaternion turn = Quaternion.AngleAxis(phi, Vector3.forward);
            var feet = new Vector3(0f, -CentreAboveFeet * s.InvScaleY, 0f);
            s.Model.localRotation = turn;
            s.Model.localPosition = feet + turn * (lifted - feet);
        }

        // Grey box: the swaying stand-in shown while there is a wobble and the sailor stands, the drawn capsule otherwise.
        void ShowGreySway(Sailor s, float swayDeg, float hopM)
        {
            bool on = s.Wobble > 0 && !s.Lying;
            if (on && s.SwayPivot == null) BuildSwaying(s);
            if (s.SwayPivot != null && s.SwayPivot.gameObject.activeSelf != on) s.SwayPivot.gameObject.SetActive(on);
            bool capsule = !on && !s.Lying;
            if (s.Capsule != null && s.Capsule.enabled != capsule) s.Capsule.enabled = capsule;
            if (!on)
            {
                if (s.HatMoved && s.Hat != null)
                {
                    s.Hat.localPosition = s.HatRest;
                    s.Hat.localRotation = Quaternion.identity;
                }
                s.HatMoved = false;
                return;
            }
            s.SwayRoll.localRotation = Quaternion.AngleAxis(swayDeg, Vector3.forward);
            s.SwayRoll.localPosition = new Vector3(0f, hopM, 0f);
            if (s.Hat != null)
            {
                Vector3 rest = s.SwayPivot.InverseTransformPoint(s.Root.TransformPoint(s.HatRest));
                s.Hat.position = s.SwayRoll.TransformPoint(rest);
                s.Hat.rotation = s.SwayRoll.rotation;
                s.HatMoved = true;
            }
        }

        // Grey box: under the root a pivot at the feet whose scale undoes the root's (so metres below it), the turning part, and a
        // capsule 0.6 m across and 1.7 m tall standing on the pivot, with the drawn capsule's material and tint.
        void BuildSwaying(Sailor s)
        {
            Vector3 k = s.Root.lossyScale;
            var pivot = new GameObject("Sway").transform;
            pivot.SetParent(s.Root, false);
            pivot.localPosition = new Vector3(0f, -CentreAboveFeet / k.y, 0f);
            pivot.localScale = new Vector3(1f / k.x, 1f / k.y, 1f / k.z);
            var roll = new GameObject("Roll").transform;
            roll.SetParent(pivot, false);
            var g = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            g.name = "Swaying";
            DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(roll, false);
            g.transform.localPosition = new Vector3(0f, CentreAboveFeet, 0f);
            g.transform.localScale = new Vector3(2f * GreyRadiusM, CentreAboveFeet, 2f * GreyRadiusM);
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = s.Capsule != null ? s.Capsule.sharedMaterial : avatarMat;
            r.SetPropertyBlock(s.Tint);
            s.SwayPivot = pivot;
            s.SwayRoll = roll;
            s.SwayRenderer = r;
        }

        // ---- the punch ------------------------------------------------------------------------

        // Starts this player's punch (its own right arm) in this window (FistView, on Swung). A swing already going starts again.
        internal void Swing(int id)
        {
            Sailor s = Find(id);
            if (s == null) return;
            s.SwingAt = Time.time;
            s.Swings++;
            // This window's own punch is the first-person fist's to show.
            if (s.Rig != null && s != local) s.Rig.Shot("Punch_Jab");
        }

        // Plays one of SailorRig.Shots once on this player's rigged sailor (VitalsView: a hit, a drink). Nothing for the parts sailor.
        internal void Shot(int id, string clip) => Find(id)?.Rig?.Shot(clip);

        // The rigged sailor drawn for this player, null when its parts are drawn.
        internal SailorRig RigOf(int id) => Find(id)?.Rig;

        // Swings started for this player in this window.
        internal int SwingsOf(int id) => Find(id)?.Swings ?? 0;

        // What shows the swing: with a model the part named ArmL, which is the sailor's OWN RIGHT upper arm (the model names
        // its parts from the viewer's side); without, the grey-box fist sphere. Null for an unknown player.
        internal Transform SwingPartOf(int id)
        {
            Sailor s = Find(id);
            if (s == null) return null;
            return s.Model != null ? s.ArmL : s.GreyFist;
        }

        // Where the punching hand is drawn now: with a model the middle of the mitt on the part named ForearmL (the sailor's
        // own right forearm); in grey box the fist sphere (wherever it is, shown or not). False for an unknown player.
        internal bool TryGetSwingHand(int id, out Vector3 hand)
        {
            Sailor s = Find(id);
            hand = Vector3.zero;
            if (s == null) return false;
            if (s.Model != null && s.HandFilter != null) { hand = s.HandFilter.transform.TransformPoint(s.HandInMesh); return true; }
            if (s.GreyFist != null) { hand = s.GreyFist.position; return true; }
            return false;
        }

        // The mesh of this player's punching forearm and mitt: the part named ForearmL, which is the sailor's OWN RIGHT
        // forearm (viewer-side names), and the material it draws now; false without a model.
        internal bool TryGetHand(int id, out Mesh mesh, out Material material) => TryGetHand(id, out mesh, out material, out _);

        // As above, with the middle of that mitt in the mesh's own space (its origin is the elbow), so the first-person fist
        // can put the mitt, not the elbow, where the punch goes.
        internal bool TryGetHand(int id, out Mesh mesh, out Material material, out Vector3 handInMesh)
        {
            Sailor s = Find(id);
            mesh = null;
            material = null;
            handInMesh = Vector3.zero;
            if (s == null || s.Model == null || s.HandFilter == null || s.HandRenderer == null) return false;
            mesh = s.HandFilter.sharedMesh;
            material = s.HandRenderer.sharedMaterial;
            handInMesh = s.HandInMesh;
            return mesh != null && material != null;
        }

        // ---- building -------------------------------------------------------------------------

        void OnAvatarCreated(int id, Transform body, Transform hand)
        {
            if (sailors.ContainsKey(id)) return;
            var s = new Sailor { Root = body, Capsule = body.GetComponent<Renderer>(), Seat = id * 1.7f };
            Build(s);
            // The hand sphere is drawn by PlayerSync while holding; under a model the arm shows the hold instead.
            if (s.Model != null && hand != null)
            {
                var r = hand.GetComponent<Renderer>();
                if (r != null) r.enabled = false;
            }
            sailors[id] = s;
            ApplyLook(s, Looks != null ? Looks.LookOf(id) : default);
            if (lying.Contains(id))
            {
                s.Lying = true;
                ShowLying(s);
                if (s.Falls) s.Rig.LieAtOnce();
            }
            if (wobbles.TryGetValue(id, out int level)) ApplyWobble(s, level);
        }

        void OnAvatarRemoved(int id)
        {
            if (sailors.TryGetValue(id, out var s)) s.Rig?.Dispose();
            sailors.Remove(id);
        }

        void OnLooksChanged()
        {
            foreach (var kv in sailors) ApplyLook(kv.Value, Looks.LookOf(kv.Key));
            if (local != null && Session != null) ApplyLook(local, Looks.LookOf(Session.LocalId));
        }

        // The local sailor: an anchor at the capsule's centre under the local body, built as a remote one is, and hidden.
        void BuildLocal()
        {
            if (Players == null || Players.LocalBody == null) return;
            var anchor = new GameObject("LocalSailor").transform;
            anchor.SetParent(Players.LocalBody, false);
            anchor.localPosition = Vector3.up * CentreAboveFeet;
            local = new Sailor { Root = anchor, Seat = -1.3f };
            Build(local);
            if (local.Model == null)
            {
                // Grey box: a capsule like the remote ones, to tint.
                var g = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                g.name = "Capsule";
                DestroyImmediate(g.GetComponent<Collider>());
                g.transform.SetParent(anchor, false);
                g.transform.localScale = new Vector3(0.6f, CentreAboveFeet, 0.6f);
                local.Capsule = g.GetComponent<Renderer>();
                if (avatarMat != null) local.Capsule.sharedMaterial = avatarMat;
            }
            ApplyLook(local, Looks != null && Session != null ? Looks.LookOf(Session.LocalId) : default);
            if (Session != null && lying.Contains(Session.LocalId)) { local.Lying = true; ShowLying(local); }
            if (Session != null && wobbles.TryGetValue(Session.LocalId, out int level)) { ApplyWobble(local, level); localWobbleAs = Session.LocalId; }
            if (local.Rig != null)
            {
                local.Rig.HideHead = true;
                ShadowOnlyHat(local);
            }
            else anchor.gameObject.SetActive(false);
        }

        void Build(Sailor s)
        {
            s.Tint = new MaterialPropertyBlock();
            s.InvScaleY = 1f / Mathf.Max(1e-4f, s.Root.lossyScale.y);
            s.LastPos = s.Root.position;
            if (!ArtLibrary.Has(Model))
            {
                BuildGreyFist(s);
                return;
            }
            Transform m = ArtLibrary.Attach(Model, s.Root, ownMaterials: true);
            s.Body = ArtLibrary.Part(m, "Body");
            s.HatSocket = ArtLibrary.Part(m, "HatSocket");
            s.ArmL = ArtLibrary.Part(m, "ArmL");
            s.ArmR = ArtLibrary.Part(m, "ArmR");
            s.ForearmL = ArtLibrary.Part(m, "ForearmL");
            s.ForearmR = ArtLibrary.Part(m, "ForearmR");
            s.HandR = ArtLibrary.Part(m, "HandR");
            s.FootL = ArtLibrary.Part(m, "FootL");
            s.FootR = ArtLibrary.Part(m, "FootR");
            s.Eyes[0] = ArtLibrary.Part(m, "EyeL");
            s.Eyes[1] = ArtLibrary.Part(m, "EyeR");
            s.Pupils[0] = ArtLibrary.Part(m, "PupilL");
            s.Pupils[1] = ArtLibrary.Part(m, "PupilR");
            if (s.Body == null || s.HatSocket == null || s.ArmL == null || s.ArmR == null || s.ForearmL == null || s.ForearmR == null
                || s.HandR == null || s.FootL == null || s.FootR == null || s.Eyes[0] == null || s.Eyes[1] == null
                || s.Pupils[0] == null || s.Pupils[1] == null)
            {
                Debug.LogWarning("Sailors: the sailor model lacks a named part; drawing the grey box");
                Destroy(m.gameObject);
                s.Body = s.HatSocket = s.ArmL = s.ArmR = s.ForearmL = s.ForearmR = s.HandR = s.FootL = s.FootR = null;
                BuildGreyFist(s);
                return;
            }
            s.Model = m;
            s.ModelScale = m.localScale;
            s.BackM = BackOf(m);
            s.ArmLRest = s.ArmL.localRotation;
            s.ArmRRest = s.ArmR.localRotation;
            s.ForeLRest = s.ForearmL.localRotation;
            s.ForeRRest = s.ForearmR.localRotation;
            s.FootLRest = s.FootL.localRotation;
            s.FootRRest = s.FootR.localRotation;
            s.FootLPos = s.FootL.localPosition;
            s.FootRPos = s.FootR.localPosition;
            s.Side[0] = s.Root.InverseTransformPoint(s.ArmL.position).x >= 0f ? 1f : -1f;
            s.Side[1] = s.Root.InverseTransformPoint(s.ArmR.position).x >= 0f ? 1f : -1f;
            for (int i = 0; i < 2; i++) s.PupilRest[i] = s.Pupils[i].localPosition;
            // The pupil rests 0.72 of the eye's radius out, as the Nibbler's does at 0.36 of its unit (the eye's diameter).
            s.PupilUnit = s.PupilRest[0].magnitude / 0.36f;
            s.BodyRenderer = s.Body.GetComponent<Renderer>();
            foreach (var r in m.GetComponentsInChildren<Renderer>(true))
            {
                s.Painted.Add(r);
                s.Imported.Add(r.sharedMaterials);
            }
            foreach (var f in m.GetComponentsInChildren<MeshFilter>(true))
            {
                s.Filters.Add(f);
                s.Sources.Add(f.sharedMesh);
            }
            s.SailorFilters = s.Filters.Count;
            FindHandMesh(s, m);
            s.Rig = SailorRig.Build(m);
            if (s.Rig != null)
            {
                // The parts stay, unseen; the rigged body wears the crew's colour as they do.
                foreach (var r in s.Painted) r.enabled = false;
                s.Painted.Add(s.Rig.Body);
                s.Imported.Add(s.Rig.Body.sharedMaterials);
                if (s.Rig.BodyFP != null)
                {
                    s.Painted.Add(s.Rig.BodyFP);
                    s.Imported.Add(s.Rig.BodyFP.sharedMaterials);
                }
            }
            if (s.Capsule != null) s.Capsule.enabled = false;
        }

        static bool handLogged;

        // The sailor's own right forearm and mitt is the part named ForearmL; its mesh is on it or directly under it. The middle
        // of that mitt is HandR (an empty in the other mitt, under ForearmR) mirrored across the body's centre plane.
        static void FindHandMesh(Sailor s, Transform model)
        {
            MeshFilter f = s.ForearmL.GetComponent<MeshFilter>();
            for (int i = 0; i < s.ForearmL.childCount && (f == null || f.sharedMesh == null); i++)
                f = s.ForearmL.GetChild(i).GetComponent<MeshFilter>();
            if (f == null || f.sharedMesh == null)
            {
                Debug.LogWarning("Sailors: no mesh on ForearmL; the first-person fist will be the grey-box sphere");
                return;
            }
            Vector3 other = model.InverseTransformPoint(s.HandR.position);
            Vector3 mitt = model.TransformPoint(new Vector3(-other.x, other.y, other.z));
            s.HandFilter = f;
            s.HandRenderer = f.GetComponent<Renderer>();
            s.HandInMesh = f.transform.InverseTransformPoint(mitt);
            if (!handLogged)
            {
                handLogged = true;
                Debug.Log("Sailors: the punching mitt is drawn by " + f.name + " (" + f.sharedMesh.name + ", " + f.sharedMesh.vertexCount
                    + " vertices, bounds " + f.sharedMesh.bounds + "); its middle (HandR mirrored) lies at " + s.HandInMesh.ToString("F3")
                    + " in it, scale " + f.transform.lossyScale.ToString("F3"));
            }
        }

        // Grey box: the sphere that shows a punch, hidden until Swing. Sized and placed in metres whatever the root's scale.
        void BuildGreyFist(Sailor s)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            g.name = "GreyFist";
            DestroyImmediate(g.GetComponent<Collider>());
            if (avatarMat != null) g.GetComponent<Renderer>().sharedMaterial = avatarMat;
            Transform t = g.transform;
            t.SetParent(s.Root, false);
            Vector3 scale = s.Root.lossyScale;
            t.localPosition = new Vector3(0f, GreyFistUpM / scale.y, GreyFistAheadM / scale.z);
            t.localScale = new Vector3(GreyFistM / scale.x, GreyFistM / scale.y, GreyFistM / scale.z);
            g.SetActive(false);
            s.GreyFist = t;
        }

        // Shows a look: the hat (rebuilt when it changes), then the colour on everything.
        void ApplyLook(Sailor s, Look look)
        {
            int colour = look.Colour < Shipfaced.Sim.Looks.Colours ? look.Colour : 0;
            int hat = look.Hat < Shipfaced.Sim.Looks.Hats ? look.Hat : 0;
            bool hatChanged = hat != s.HatShown;
            if (hatChanged) BuildHat(s, hat);
            if (!hatChanged && colour == s.ColourShown) return;
            s.ColourShown = colour;
            if (s.Model != null)
            {
                // The sailor draws its crew's texture; only the hat's palette meshes are swatch-swapped.
                for (int i = 0; i < s.Painted.Count; i++)
                {
                    if (s.Painted[i] == null) continue;
                    Material[] imported = s.Imported[i], mats = new Material[imported.Length];
                    for (int k = 0; k < imported.Length; k++) mats[k] = CrewMaterial(imported[k], colour);
                    s.Painted[i].sharedMaterials = mats;
                }
                for (int i = s.SailorFilters; i < s.Filters.Count; i++)
                    if (s.Filters[i] != null) s.Filters[i].sharedMesh = PaletteSwap.Recoloured(s.Sources[i], PaletteSwap.Crew0, PaletteSwap.Crew0 + colour);
                return;
            }
            Color c = PaletteSwap.Swatch(PaletteSwap.Crew0 + colour);
            if (s.Capsule != null)
            {
                s.Tint.SetColor(BaseColor, c);
                s.Capsule.SetPropertyBlock(s.Tint);
            }
            if (s.Lain != null) s.Lain.GetComponent<Renderer>().SetPropertyBlock(s.Tint);
            if (s.SwayRenderer != null) s.SwayRenderer.SetPropertyBlock(s.Tint);
            if (s.Hat != null)
            {
                var block = new MaterialPropertyBlock();
                block.SetColor(BaseColor, c * 0.6f);
                s.Hat.GetComponent<Renderer>().SetPropertyBlock(block);
            }
        }

        // A rigged sailor whose head is hidden (this window's own, in first person) keeps its hat's shadow and nothing else of it.
        static void ShadowOnlyHat(Sailor s)
        {
            if (s.Rig == null || s.Hat == null) return;
            var mode = s.Rig.HideHead ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
            foreach (var r in s.Hat.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = mode;
        }

        // Grey-box hats, one primitive each, standing on the capsule's top: shape and size in metres.
        static readonly PrimitiveType[] GreyHatShape = { PrimitiveType.Sphere, PrimitiveType.Sphere, PrimitiveType.Cylinder, PrimitiveType.Sphere, PrimitiveType.Cylinder, PrimitiveType.Cube };
        static readonly Vector3[] GreyHatSize = { Vector3.zero, new(0.4f, 0.22f, 0.4f), new(0.5f, 0.05f, 0.5f), new(0.36f, 0.3f, 0.36f), new(0.4f, 0.1f, 0.4f), new(0.3f, 0.3f, 0.3f) };

        void BuildHat(Sailor s, int hat)
        {
            if (s.Hat != null) Destroy(s.Hat.gameObject);
            s.Hat = null;
            s.HatShown = hat;
            if (s.Filters.Count > s.SailorFilters)
            {
                s.Filters.RemoveRange(s.SailorFilters, s.Filters.Count - s.SailorFilters);
                s.Sources.RemoveRange(s.SailorFilters, s.Sources.Count - s.SailorFilters);
            }
            if (hat <= 0) return;
            if (s.Model != null)
            {
                Transform h = ArtLibrary.Attach(HatModels[hat], s.Rig != null ? s.Rig.HatSocket : s.HatSocket);
                if (h == null) return;
                h.name = HatModels[hat];
                h.localScale *= HatScale;   // the hats were made for the old, smaller head
                foreach (var f in h.GetComponentsInChildren<MeshFilter>(true))
                {
                    s.Filters.Add(f);
                    s.Sources.Add(f.sharedMesh);
                }
                s.Hat = h;
                ShadowOnlyHat(s);
                return;
            }
            // Grey box: a primitive on the capsule's top (or where it would be, for the local anchor).
            var g = GameObject.CreatePrimitive(GreyHatShape[hat]);
            g.name = "Hat" + hat;
            DestroyImmediate(g.GetComponent<Collider>());
            if (avatarMat != null) g.GetComponent<Renderer>().sharedMaterial = avatarMat;
            Transform t = g.transform;
            t.SetParent(s.Root, false);
            Vector3 size = GreyHatSize[hat], scale = s.Root.lossyScale;
            t.localPosition = new Vector3(0f, (CentreAboveFeet + size.y * 0.4f) / scale.y, 0f);
            t.localScale = new Vector3(size.x / scale.x, (GreyHatShape[hat] == PrimitiveType.Cylinder ? size.y * 0.5f : size.y) / scale.y, size.z / scale.z);
            s.Hat = t;
            s.HatRest = t.localPosition;
            s.HatMoved = false;
            if (s.Lying) g.SetActive(false);   // a lying grey sailor shows no hat
        }

        // ---- motion (every window, cosmetic) ----------------------------------------------------

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            foreach (var kv in sailors) Move(kv.Value, kv.Key, dt);
            if (local != null && local.Root.gameObject.activeInHierarchy && Session != null) Move(local, Session.LocalId, dt);
        }

        void Move(Sailor s, int id, float dt)
        {
            if (s.Root == null) return;
            Vector3 pos = s.Root.position;
            Vector3 vel = (pos - s.LastPos) / dt;
            s.LastPos = pos;
            if (vel.sqrMagnitude > TeleportSpeed * TeleportSpeed) vel = s.Vel;   // a teleport, not a step
            s.PrevVel = s.Vel;
            s.Vel = Vector3.Lerp(s.Vel, vel, 1f - Mathf.Exp(-12f * dt));
            float swingU = (Time.time - s.SwingAt) / SwingSeconds;
            bool swinging = swingU >= 0f && swingU < 1f;
            if (s.GreyFist != null && s.GreyFist.gameObject.activeSelf != swinging) s.GreyFist.gameObject.SetActive(swinging);
            StepWobble(s, out float sway, out float hop);
            if (s.Model == null)
            {
                ShowGreySway(s, sway, hop);
                return;
            }
            if (s.Rig != null)
            {
                bool carrying = false;
                if (Players != null) Players.TryGetShown(id, out _, out carrying);
                s.Rig.Step(dt, new Vector2(s.Vel.x, s.Vel.z).magnitude, Players != null && Players.IsSwimming(id), carrying, s.Lying, s.Falls, s.Vel);
                if (s.Falls && s.Rig.Down)
                {
                    // SailorRig poses all of it; the wobble fades out as it falls and in again as it stands.
                    float standing = 1f - s.Rig.DownShare;
                    SwayModel(s, (s.Lying ? s.FallSwayDeg : sway) * standing, hop * standing);
                    return;
                }
            }
            if (s.Lying)
            {
                // On its back on the deck, still: no bob, swing, hold, jab or pupil drift (ShowLying turned it and rested the limbs).
                s.Model.localPosition = new Vector3(0f, (s.BackM - CentreAboveFeet) * s.InvScaleY, 0f);
                return;
            }

            Quaternion yaw = Quaternion.Euler(0f, s.Root.eulerAngles.y, 0f), unyaw = Quaternion.Inverse(yaw);
            Vector3 acc = Vector3.ClampMagnitude((s.Vel - s.PrevVel) / dt, MaxAcceleration);
            Vector3 accLocal = unyaw * acc, velLocal = unyaw * s.Vel;
            float speed = new Vector2(s.Vel.x, s.Vel.z).magnitude;
            float stride = Mathf.Clamp01(speed / FullStrideSpeed);
            s.Phase = Mathf.Repeat(s.Phase + dt * speed / StrideM * 2f * Mathf.PI, 2f * Mathf.PI);
            float step = Mathf.Sin(s.Phase);

            // The bob: up on each step, at most 3 cm; the wobble's sway and hop on top.
            SwayModel(s, sway, BobM * stride * Mathf.Abs(step) + hop);

            // Feet: swing forward and back from the hip, opposite each other, the forward one lifted a little.
            Pose(s.FootL, s.FootLRest, yaw, -FootSwingDeg * stride * step, 0f);
            Pose(s.FootR, s.FootRRest, yaw, FootSwingDeg * stride * step, 0f);
            s.FootL.localPosition = s.FootLPos;
            s.FootR.localPosition = s.FootRPos;
            s.FootL.position += Vector3.up * (FootLiftM * stride * Mathf.Max(0f, step));
            s.FootR.position += Vector3.up * (FootLiftM * stride * Mathf.Max(0f, -step));

            // Arms: damped pendulums. Forward acceleration swings the hands back (+x), sideways swings them the other way
            // (z); walking drives them opposite the feet.
            float h = Mathf.Min(dt, 1f / 30f);
            for (int i = 0; i < 2; i++)
            {
                float walk = (i == 0 ? ArmWalkRad : -ArmWalkRad) * stride * step;
                Vector2 a = s.Swing[i], v = s.SwingVel[i];
                v.x += h * (-ArmOmega2 * (a.x - walk) - ArmDamping * v.x + accLocal.z / ArmLength);
                v.y += h * (-ArmOmega2 * a.y - ArmDamping * v.y - accLocal.x / ArmLength);
                a += v * h;
                a.x = Mathf.Clamp(a.x, -ArmMaxRad, ArmMaxRad);
                a.y = s.Side[i] > 0f ? Mathf.Clamp(a.y, -ArmInwardRad, ArmMaxRad) : Mathf.Clamp(a.y, -ArmMaxRad, ArmInwardRad);
                s.Swing[i] = a;
                s.SwingVel[i] = v;
            }
            PoseArm(s.ArmL, s.ArmLRest, s.ForearmL, s.ForeLRest, yaw, s.Swing[0]);
            PoseArm(s.ArmR, s.ArmRRest, s.ForearmR, s.ForeRRest, yaw, s.Swing[1]);

            // Holding: the right arm comes up straight so HandR points at the hand target.
            bool holding = false;
            Vector3 target = Vector3.zero;
            if (Players != null) Players.TryGetShown(id, out target, out holding);
            s.Point = Mathf.MoveTowards(s.Point, holding ? 1f : 0f, PointRate * dt);
            if (s.Point > 0f)
            {
                Quaternion armSwing = s.ArmR.localRotation, foreSwing = s.ForearmR.localRotation;
                s.ArmR.localRotation = s.ArmRRest;
                s.ForearmR.localRotation = s.ForeRRest;
                Vector3 upper = s.ForearmR.position - s.ArmR.position, lower = s.HandR.position - s.ForearmR.position;
                s.ForearmR.rotation = Quaternion.FromToRotation(lower, upper) * s.ForearmR.rotation;
                Vector3 toHand = s.HandR.position - s.ArmR.position, toTarget = target - s.ArmR.position;
                if (toTarget.sqrMagnitude > 1e-6f) s.ArmR.rotation = Quaternion.FromToRotation(toHand, toTarget) * s.ArmR.rotation;
                s.ArmR.localRotation = Quaternion.Slerp(armSwing, s.ArmR.localRotation, s.Point);
                s.ForearmR.localRotation = Quaternion.Slerp(foreSwing, s.ForearmR.localRotation, s.Point);
            }

            // Punching: the sailor's own right arm (ArmL, ForearmL) straightened and aimed so the mitt jabs straight ahead along
            // the facing (out in the first 30 percent of the swing, back over the rest), blended over whatever pose it had as
            // the holding pose is.
            if (swinging)
            {
                float w = swingU < 0.3f ? Mathf.Sin(0.5f * Mathf.PI * swingU / 0.3f) : Mathf.Cos(0.5f * Mathf.PI * (swingU - 0.3f) / 0.7f);
                Quaternion armBefore = s.ArmL.localRotation, foreBefore = s.ForearmL.localRotation;
                s.ArmL.localRotation = s.ArmLRest;
                s.ForearmL.localRotation = s.ForeLRest;
                Vector3 mitt = MittOf(s);
                Vector3 upper = s.ForearmL.position - s.ArmL.position, lower = mitt - s.ForearmL.position;
                if (lower.sqrMagnitude > 1e-6f) s.ForearmL.rotation = Quaternion.FromToRotation(lower, upper) * s.ForearmL.rotation;
                mitt = MittOf(s);
                Vector3 root = s.Root.position;
                Vector3 jab = new Vector3(root.x, s.ArmL.position.y + JabUpM, root.z) + yaw * new Vector3(s.Side[0] * JabSideM, 0f, JabAheadM);
                Vector3 toHand = mitt - s.ArmL.position, toJab = jab - s.ArmL.position;
                if (toHand.sqrMagnitude > 1e-6f && toJab.sqrMagnitude > 1e-6f)
                    s.ArmL.rotation = Quaternion.FromToRotation(toHand, toJab) * s.ArmL.rotation;
                s.ArmL.localRotation = Quaternion.Slerp(armBefore, s.ArmL.localRotation, w);
                s.ForearmL.localRotation = Quaternion.Slerp(foreBefore, s.ForearmL.localRotation, w);
            }

            // Pupils: they swing against the way it moves, as the Nibbler's; standing still they drift and dart about.
            Vector3 lag = -velLocal * 0.06f;
            if (lag.sqrMagnitude < 1e-6f)
            {
                float dart = Mathf.Floor(Time.time * 0.45f + s.Seat);
                lag += new Vector3(0.07f * Mathf.Sin(dart * 12.9898f) + 0.02f * Mathf.Sin(Time.time * 0.9f + s.Seat),
                    0.04f * Mathf.Sin(dart * 78.233f) + 0.015f * Mathf.Sin(Time.time * 1.3f + s.Seat), 0f);
            }
            Vector3 jiggle = Vector3.ClampMagnitude(new Vector3(lag.x, lag.y - lag.z * 0.5f, 0f), 0.14f);
            Vector3 world = yaw * (jiggle * s.PupilUnit);
            for (int i = 0; i < 2; i++) s.Pupils[i].localPosition = s.PupilRest[i] + s.Eyes[i].InverseTransformVector(world);
        }

        // The middle of the punching mitt (on ForearmL) as drawn now; the forearm's own origin without its mesh.
        static Vector3 MittOf(Sailor s) => s.HandFilter != null ? s.HandFilter.transform.TransformPoint(s.HandInMesh) : s.ForearmL.position;

        // A part at its rest, then turned about the body's own axes (degrees: x pitches, z rolls) around its pivot.
        static void Pose(Transform part, Quaternion rest, Quaternion yaw, float xDeg, float zDeg)
        {
            part.localRotation = rest;
            part.rotation = yaw * Quaternion.Euler(xDeg, 0f, zDeg) * Quaternion.Inverse(yaw) * part.rotation;
        }

        // An arm at its pendulum angles (radians), the forearm trailing further behind.
        static void PoseArm(Transform arm, Quaternion armRest, Transform fore, Quaternion foreRest, Quaternion yaw, Vector2 swing)
        {
            Pose(arm, armRest, yaw, swing.x * Mathf.Rad2Deg, swing.y * Mathf.Rad2Deg);
            fore.localRotation = foreRest;
            fore.rotation = yaw * Quaternion.Euler(swing.x * ForearmLag * Mathf.Rad2Deg, 0f, 0f) * Quaternion.Inverse(yaw) * fore.rotation;
        }
    }
}
