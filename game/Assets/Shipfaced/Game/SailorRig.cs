using System.Collections.Generic;
using Shipfaced.Sim;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Shipfaced.Game
{
    // The rigged sailor (Model: the same Tripo sailor skinned to a skeleton, tools/blender/rig_sailor.py, with clips baked on
    // from the Quaternius animation library). Sailors draws it in place of the thirteen rigid parts when On: the parts stay
    // built and moved (the first-person fist, the scenarios and the hat rules read them) with their renderers off, and this
    // hangs under the parts' Model, so it lies down, sways and bobs with it.
    //   On      a person playing, or -rig on the command line (for a picture). Automated runs keep the parts sailor, as the
    //           scenarios read its parts; nothing here is covered by them.
    //   clips   played through a playable graph, each clip's time set by hand (no controller asset, no looping flags needed):
    //           layer 0 moving (idle, walk, jog, sprint by ground speed; the two swimming clips while swimming), layer 1 the
    //           carry pose on the arms while holding, layer 2 one clip played once over everything (Shot), layer 3 going out
    //           cold and getting up (see "down").
    //   down    a crew member out cold (Sailors' Falls): thrown onto their back (FallClip), still on its last pose while out cold,
    //           then up again (RiseClip). Both clips are the library's, made for a slimmer body: LiftAt raises this round one so
    //           it lies on the deck and not in it, and AheadM slides the feet forward so the body lies centred where it stood,
    //           as the turned model does. Walking off, swimming or a punch cuts the getting up short. One the game throws (the
    //           arm's slam, a sweep) is drawn thrown: spun so they go over backward the way the body flies, a hop on top of the
    //           body's own, the clip slowed so the back lands as the hop does. Where they lie is slid in from the boat's
    //           sides, and stays put while the sleeper looks about; getting up turns them to face their own way again. Drawing
    //           only: the body, where E finds it and how far it is thrown are the game's. The clips know nothing of a hat: as the head tips back the deck pushes the hat up (KeepHatOffDeck), or a tall one would lie in the planks.
    //   head    HideHead (this window's own sailor in first person): BodyFP, the same body without the head's faces and with
    //           the neck capped, is drawn in place of Body, so looking down shows the body and not the inside of the head.
    //           Body still casts the whole sailor's shadow. Sailors does the same to the hat.
    public sealed class SailorRig
    {
        internal const string Model = "sailor_b_rig";
        internal static readonly bool On = AutoTest.Arg("-autotest") == null || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-rig") >= 0;

        const float FeetBelowOrigin = 0.85f;       // the parts model's origin is the capsule's centre; this one's is the feet
        const float WalkAt = 1.2f, JogAt = 4f, SprintAt = 6.5f, SwimAt = 2.2f;   // m/s (PlayerController's speeds)
        const float BlendRate = 8f, CarryRate = 5f, ShotIn = 0.08f, ShotOut = 0.15f;
        static readonly string[] Moving = { "Idle_Loop", "Walk_Loop", "Jog_Fwd_Loop", "Sprint_Loop", "Swim_Idle_Loop", "Swim_Fwd_Loop" };
        const string Carry = "Walk_Carry_Loop";
        const string FallClip = "Hit_Knockback", RiseClip = "LayToIdle";
        const float DownIn = 0.08f, DownOut = 0.2f, FallToRise = 0.2f, SlideSeconds = 0.3f, AheadM = 0.55f;
        const float FlatAt = 0.28f;                // seconds into the fall clip when the back is down; a small bounce follows
        const float FallRate = 0.7f, SettleRate = 0.8f;   // the fall clip's speed until then, and after; the clip's own is over in a blink
        const float ThrownRiseM = 0.04f, ThrownSpeed = 1.5f;   // the body off the deck and going this fast flat: thrown, not dropped
        const float HopM = 0.4f, HopSeconds = 0.45f, SpinDegPerS = 600f;
        const float HeadReachM = 1.2f, MaxRoomM = 0.4f;   // how far head and hat lie behind the middle; the most they are slid, with E's spot still on the body
        const float UpAndAwaySpeed = 1.2f;         // m/s: walking off; a rough sea staggers someone standing still by less
        // How far below the feet the body reaches at even steps through each clip, metres (measured on the model's skin).
        static readonly float[] FallLift = { 0.188f, 0.035f, 0f, 0.036f, 0.209f, 0.375f, 0.389f, 0.360f, 0.343f, 0.319f, 0.315f, 0.333f, 0.365f, 0.405f, 0.405f, 0.405f, 0.405f };
        static readonly float[] RiseLift = { 0.394f, 0.389f, 0.372f, 0.353f, 0.323f, 0.264f, 0.198f, 0.176f, 0.150f, 0.151f, 0.107f, 0.091f, 0.070f, 0.056f, 0.026f, 0.010f, 0.006f };
        // -oldknockout: out cold drawn as before these clips (the model turned onto its back at once), to film the two side by side.
        static readonly bool OldKnockout = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oldknockout") >= 0;
        internal static readonly string[] Shots = { "Punch_Jab", "Hit_Chest", "Consume", "Interact", "OverhandThrow" };

        static GameObject source;
        static Dictionary<string, AnimationClip> clips;
        static bool tried, logged;

        public Transform Root { get; private set; }
        public Transform Head { get; private set; }
        public Transform HatSocket { get; private set; }
        public Renderer Body { get; private set; }
        public Renderer BodyFP { get; private set; }     // null in a model without one; then the head is never hidden
        public bool HideHead;
        public int ShotsPlayed { get; private set; }

        PlayableGraph graph;
        AnimationLayerMixerPlayable layers;
        AnimationMixerPlayable moving, shots, down;
        readonly AnimationClipPlayable[] movingClips = new AnimationClipPlayable[Moving.Length];
        readonly float[] movingWeight = new float[Moving.Length], movingTime = new float[Moving.Length];
        AnimationClipPlayable carry;
        readonly AnimationClipPlayable[] shotClips = new AnimationClipPlayable[Shots.Length];
        float carryWeight, carryTime, shotTime;
        int shot = -1;
        AnimationClipPlayable fall, rise;
        float downWeight, riseShare, fallTime, riseTime;
        bool cold, rising, leaving;
        Vector3 downShift;                         // how far the pose drawn this frame is moved from standing
        float downTurn;                            // and turned from the way the body faces, degrees
        float lieYaw = float.NaN, riseTurn;        // the way the drawn sailor faces, falling and lying; its turn when it began to get up
        float lastBodyYaw, coldY, hopTime, thrownRate;
        bool thrown;
        Transform pelvis;
        const float HatSinkM = 0.03f;              // the hat's box is squarer than the hat: this much of it may be under the deck
        readonly System.Collections.Generic.List<MeshFilter> hatMeshes = new System.Collections.Generic.List<MeshFilter>();
        readonly System.Collections.Generic.List<Vector3> hatCorners = new System.Collections.Generic.List<Vector3>();
        Quaternion socketWas, socketSet;           // HatSocket's own turn before the deck pushed the hat, and after
        bool socketTurned;

        static bool Load()
        {
            if (tried) return source != null;
            tried = true;
            if (ArtLibrary.Greybox) return false;
            source = Resources.Load<GameObject>("Models/" + Model);
            if (source == null) return false;
            clips = new Dictionary<string, AnimationClip>();
            foreach (var c in Resources.LoadAll<AnimationClip>("Models/" + Model)) clips[c.name] = c;
            foreach (string name in Moving)
                if (!clips.ContainsKey(name))
                {
                    Debug.LogWarning("SailorRig: " + Model + " has no clip " + name + " (it has " + clips.Count + "); drawing the parts sailor");
                    source = null;
                    return false;
                }
            return true;
        }

        // The rigged sailor under the parts sailor's Model (metres there, origin at the capsule's centre); null without the
        // model or its clips, and then nothing is changed.
        internal static SailorRig Build(Transform partsModel)
        {
            if (!On || !Load()) return null;
            Transform t = Object.Instantiate(source).transform;
            t.name = "Rigged";
            t.SetParent(partsModel, false);
            t.localPosition = new Vector3(0f, -FeetBelowOrigin, 0f);
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one;
            foreach (var c in t.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            var rig = new SailorRig { Root = t, Head = ArtLibrary.Part(t, "Head"), HatSocket = ArtLibrary.Part(t, "HatSocket"), pelvis = ArtLibrary.Part(t, "pelvis") };
            foreach (var r in t.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r.name == "BodyFP") rig.BodyFP = r;
                else if (rig.Body == null) rig.Body = r;
                r.updateWhenOffscreen = true;      // a sailor bent double must not be culled by the bounds of its T-pose
                r.receiveShadows = true;
            }
            if (rig.BodyFP != null)
            {
                rig.BodyFP.enabled = false;
                rig.BodyFP.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (rig.Head == null || rig.HatSocket == null || rig.Body == null)
            {
                Debug.LogWarning("SailorRig: " + Model + " lacks Head, HatSocket or a skinned mesh; drawing the parts sailor");
                Object.Destroy(t.gameObject);
                return null;
            }
            var animator = t.GetComponentInChildren<Animator>(true);
            bool own = animator == null;
            if (own) animator = t.gameObject.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            rig.Wire(animator);
            if (!logged)
            {
                logged = true;
                Debug.Log("SailorRig: " + Model + " with " + clips.Count + " clips; animator on " + animator.name + (own ? " (added here)" : " (as imported)")
                    + "; Idle_Loop legacy=" + clips["Idle_Loop"].legacy + " length=" + clips["Idle_Loop"].length.ToString("F2"));
            }
            return rig;
        }

        void Wire(Animator animator)
        {
            graph = PlayableGraph.Create("Sailor");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            layers = AnimationLayerMixerPlayable.Create(graph, 4);
            moving = AnimationMixerPlayable.Create(graph, Moving.Length);
            for (int i = 0; i < Moving.Length; i++)
            {
                movingClips[i] = Clip(Moving[i]);
                graph.Connect(movingClips[i], 0, moving, i);
            }
            movingWeight[0] = 1f;
            graph.Connect(moving, 0, layers, 0);
            layers.SetInputWeight(0, 1f);

            if (clips.ContainsKey(Carry))
            {
                carry = Clip(Carry);
                graph.Connect(carry, 0, layers, 1);
                layers.SetLayerMaskFromAvatarMask(1, ArmsMask(animator.transform));
            }
            layers.SetInputWeight(1, 0f);

            shots = AnimationMixerPlayable.Create(graph, Shots.Length);
            for (int i = 0; i < Shots.Length; i++)
            {
                if (!clips.ContainsKey(Shots[i])) continue;
                shotClips[i] = Clip(Shots[i]);
                graph.Connect(shotClips[i], 0, shots, i);
            }
            graph.Connect(shots, 0, layers, 2);
            layers.SetInputWeight(2, 0f);

            down = AnimationMixerPlayable.Create(graph, 2);
            if (!OldKnockout && clips.ContainsKey(FallClip) && clips.ContainsKey(RiseClip))
            {
                fall = Clip(FallClip);
                rise = Clip(RiseClip);
                graph.Connect(fall, 0, down, 0);
                graph.Connect(rise, 0, down, 1);
                down.SetInputWeight(0, 1f);
            }
            graph.Connect(down, 0, layers, 3);
            layers.SetInputWeight(3, 0f);

            var output = AnimationPlayableOutput.Create(graph, "Sailor", animator);
            output.SetSourcePlayable(layers);
            graph.Play();
        }

        AnimationClipPlayable Clip(string name)
        {
            var p = AnimationClipPlayable.Create(graph, clips[name]);
            p.SetApplyFootIK(false);
            p.SetSpeed(0d);          // its time is set by hand each frame
            return p;
        }

        // Every transform under root listed by its path, with only the two arms (clavicle down) switched on.
        static AvatarMask ArmsMask(Transform root)
        {
            var mask = new AvatarMask();
            var all = root.GetComponentsInChildren<Transform>(true);
            mask.transformCount = all.Length;
            for (int i = 0; i < all.Length; i++)
            {
                string path = "";
                bool arm = false;
                for (Transform t = all[i]; t != root; t = t.parent)
                {
                    path = path.Length == 0 ? t.name : t.name + "/" + path;
                    if (t.name.StartsWith("clavicle_")) arm = true;
                }
                mask.SetTransformPath(i, path);
                mask.SetTransformActive(i, arm);
            }
            return mask;
        }

        // Plays one of Shots once over everything; one already playing starts again or is replaced.
        internal void Shot(string name)
        {
            int i = System.Array.IndexOf(Shots, name);
            if (i < 0 || !shotClips[i].IsValid()) return;
            shot = i;
            shotTime = 0f;
            ShotsPlayed++;
            if (name == "Punch_Jab") leaving = true;   // up already, as far as they are concerned
        }

        // Each frame, from Sailors.Move (LateUpdate): the graph has already posed the bones this frame from last frame's
        // numbers; this sets the numbers for the next and hides the head on this frame's pose.
        // lying: out cold; falls: drawn with the two clips of "down" (else Sailors turns the whole model onto its back).
        internal void Step(float dt, float speed, bool swimming, bool holding, bool lying, bool falls, Vector3 vel)
        {
            if (!graph.IsValid()) return;
            float w = 1f - Mathf.Exp(-BlendRate * dt);
            float idle = 0f, walk = 0f, jog = 0f, sprint = 0f, swimIdle = 0f, swimFwd = 0f;
            if (lying) idle = 1f;
            else if (swimming)
            {
                swimFwd = Mathf.Clamp01(speed / SwimAt);
                swimIdle = 1f - swimFwd;
            }
            else if (speed < WalkAt) { walk = speed / WalkAt; idle = 1f - walk; }
            else if (speed < JogAt) { jog = (speed - WalkAt) / (JogAt - WalkAt); walk = 1f - jog; }
            else { sprint = Mathf.Clamp01((speed - JogAt) / (SprintAt - JogAt)); jog = 1f - sprint; }
            Blend(0, idle, lying ? 0f : dt, w);
            Blend(1, walk, dt * Mathf.Clamp(speed / WalkAt, 0.5f, 1.6f), w);
            Blend(2, jog, dt * Mathf.Clamp(speed / JogAt, 0.6f, 1.3f), w);
            Blend(3, sprint, dt, w);
            Blend(4, swimIdle, dt, w);
            Blend(5, swimFwd, dt, w);

            if (carry.IsValid())
            {
                carryWeight = Mathf.MoveTowards(carryWeight, holding && !lying ? 1f : 0f, CarryRate * dt);
                carryTime = Mathf.Repeat(carryTime + dt, carry.GetAnimationClip().length);
                carry.SetTime(carryTime);
                layers.SetInputWeight(1, carryWeight);
            }

            float shotWeight = 0f;
            if (shot >= 0)
            {
                float length = shotClips[shot].GetAnimationClip().length;
                shotTime += dt;
                if (shotTime >= length || lying) shot = -1;
                else
                {
                    shotWeight = Mathf.Min(Mathf.Clamp01(shotTime / ShotIn), Mathf.Clamp01((length - shotTime) / ShotOut));
                    for (int i = 0; i < Shots.Length; i++)
                        if (shotClips[i].IsValid()) shots.SetInputWeight(i, i == shot ? 1f : 0f);
                    shotClips[shot].SetTime(shotTime);
                }
            }
            layers.SetInputWeight(2, shotWeight);
            StepDown(dt, lying && falls, swimming || speed > UpAndAwaySpeed, vel);

            bool headless = HideHead && BodyFP != null;
            if (BodyFP != null && BodyFP.enabled != headless)
            {
                BodyFP.enabled = headless;
                Body.shadowCastingMode = headless ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }

        // ---- down (out cold, and up again) ------------------------------------------------------

        internal bool CanFall => fall.IsValid() && rise.IsValid();

        // Falling, lying or getting up: anything but standing as usual.
        internal bool Down => cold || downWeight > 0f;

        // How much of the drawn pose is down's, 0 to 1.
        internal float DownShare => downWeight;

        // The lean of the drawn body from upright, degrees: from the pelvis to the head.
        internal float LeanDeg => pelvis != null ? Vector3.Angle(Head.position - pelvis.position, Vector3.up) : float.NaN;

        // Out cold already when first drawn: on the deck at once, no fall.
        internal void LieAtOnce()
        {
            if (!CanFall) return;
            cold = true;
            rising = leaving = false;
            riseShare = 0f;
            downWeight = 1f;
            fallTime = End(fall);
            lieYaw = float.NaN;                    // as the body faces when next stepped
            lastBodyYaw = Root.parent.eulerAngles.y;
            thrown = false;
        }

        // vel: the body's velocity over the deck, metres per second.
        void StepDown(float dt, bool nowCold, bool away, Vector3 vel)
        {
            if (!CanFall) return;
            // This frame's pose was made from last frame's numbers, so it is moved by last frame's shift.
            Vector3 body = Root.parent.position;
            float bodyYaw = Root.parent.eulerAngles.y, looked = Mathf.DeltaAngle(lastBodyYaw, bodyYaw);
            lastBodyYaw = bodyYaw;
            if (Down)
            {
                // The sleeper looked about since: the drawn body does not turn with them.
                downShift = Quaternion.Euler(0f, -looked * downWeight, 0f) * downShift;
                downTurn -= looked * downWeight;
                riseTurn -= looked;
            }
            Root.localPosition = new Vector3(0f, -FeetBelowOrigin, 0f) + downShift;
            Root.localRotation = Quaternion.Euler(0f, downTurn, 0f);
            if (nowCold && !cold)
            {
                fallTime = 0f;
                rising = leaving = thrown = false;
                lieYaw = bodyYaw + downTurn;
                coldY = body.y;
            }
            else if (!nowCold && cold)
            {
                riseTime = 0f;
                rising = true;
                leaving = false;
                riseTurn = float.IsNaN(lieYaw) ? 0f : Mathf.DeltaAngle(bodyYaw, lieYaw);
            }
            cold = nowCold;
            if (!Down && !rising)
            {
                downShift = Vector3.zero;
                downTurn = 0f;
                RestHat();
                return;
            }
            KeepHatOffDeck();
            float hop = 0f;
            if (cold)
            {
                if (float.IsNaN(lieYaw)) lieYaw = bodyYaw;
                bool fast = new Vector2(vel.x, vel.z).magnitude > ThrownSpeed;
                if (!thrown && fast && body.y - coldY > ThrownRiseM && fallTime < FlatAt)
                {
                    thrown = true;
                    hopTime = 0f;
                    thrownRate = (FlatAt - fallTime) / HopSeconds;
                }
                bool flying = thrown && hopTime < HopSeconds;
                if (flying)
                {
                    hopTime += dt;
                    float u = Mathf.Clamp01(hopTime / HopSeconds);
                    hop = HopM * 4f * u * (1f - u);
                    // Backward the way it flies: the face looks back along the throw.
                    if (fast) lieYaw = Mathf.MoveTowardsAngle(lieYaw, Mathf.Atan2(-vel.x, -vel.z) * Mathf.Rad2Deg, SpinDegPerS * dt);
                }
                fallTime = Mathf.Min(fallTime + dt * (flying ? thrownRate : fallTime < FlatAt ? FallRate : SettleRate), End(fall));
            }
            if (rising)
            {
                riseTime = Mathf.Min(riseTime + dt, End(rise));
                if (away || riseTime >= End(rise) - DownOut) leaving = true;
            }
            bool stay = cold || (rising && !leaving);
            downWeight = Mathf.MoveTowards(downWeight, stay ? 1f : 0f, dt / (stay ? DownIn : DownOut));
            riseShare = Mathf.MoveTowards(riseShare, rising ? 1f : 0f, dt / FallToRise);
            fall.SetTime(fallTime);
            rise.SetTime(riseTime);
            down.SetInputWeight(0, 1f - riseShare);
            down.SetInputWeight(1, riseShare);
            layers.SetInputWeight(3, downWeight);
            float lift = Mathf.Lerp(LiftAt(FallLift, fallTime / End(fall)), LiftAt(RiseLift, riseTime / End(rise)), riseShare);
            float ahead = AheadM * Mathf.Lerp(Mathf.SmoothStep(0f, 1f, fallTime / SlideSeconds), 1f - Mathf.SmoothStep(0f, 1f, riseTime / End(rise)), riseShare);
            // On their feet for the second half of getting up: turned back to face the way the body does.
            downTurn = cold ? Mathf.DeltaAngle(bodyYaw, lieYaw) : riseTurn * (1f - Mathf.SmoothStep(0f, 1f, 2f * riseTime / End(rise) - 1f));
            downTurn *= downWeight;
            Quaternion turn = Quaternion.Euler(0f, downTurn, 0f);
            ahead += RoomM(body, Quaternion.Euler(0f, bodyYaw, 0f) * turn * Vector3.forward) * ahead / AheadM;
            downShift = downWeight * (turn * new Vector3(0f, lift + hop, ahead));
            if (downWeight <= 0f)
            {
                rising = false;
                riseShare = 0f;
            }
        }

        // How far toward the feet one lying with its middle here, facing so, is slid to bring its head inside the boat's sides.
        static float RoomM(Vector3 middle, Vector3 facing)
        {
            if (!Dinghy.InFootprint(middle)) return 0f;
            float x = Dinghy.HalfBeam - Dinghy.WallThickness, z = Dinghy.HalfLength - Dinghy.WallThickness;
            Vector3 head = middle - facing * HeadReachM;
            float slide = 0f;
            if (Mathf.Abs(facing.x) > 0.1f) slide = Mathf.Max(slide, (Mathf.Abs(head.x) - x) / Mathf.Abs(facing.x));
            if (Mathf.Abs(facing.z) > 0.1f) slide = Mathf.Max(slide, (Mathf.Abs(head.z) - z) / Mathf.Abs(facing.z));
            return Mathf.Min(slide, MaxRoomM);
        }

        // The hat back as the head wears it (unless a clip has already put it there).
        void RestHat()
        {
            if (socketTurned && HatSocket.localRotation == socketSet) HatSocket.localRotation = socketWas;
            socketTurned = false;
        }

        // This frame's pose, in the sailor's own frame (y up from the deck under the feet): if the far end of the hat is under
        // the deck, the socket is turned up about the head's top just far enough to bring it out. The head is left as the clip has it.
        void KeepHatOffDeck()
        {
            RestHat();
            Transform frame = Root.parent;
            HatSocket.GetComponentsInChildren(hatMeshes);
            hatCorners.Clear();
            Vector3 top = frame.InverseTransformPoint(HatSocket.position), mid = Vector3.zero;
            foreach (MeshFilter f in hatMeshes)
            {
                if (f.sharedMesh == null) continue;
                Bounds b = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    corner = frame.InverseTransformPoint(f.transform.TransformPoint(corner)) - top;
                    hatCorners.Add(corner);
                    mid += corner;
                }
            }
            if (hatCorners.Count == 0) return;
            mid /= hatCorners.Count;
            Vector3 along = new Vector3(mid.x, 0f, mid.z);
            if (along.sqrMagnitude < 1e-4f) return;   // standing: the hat points up
            Vector3 axis = Vector3.Cross(along.normalized, Vector3.up);   // turning about it lifts the far end
            float deck = -FeetBelowOrigin - HatSinkM - top.y;
            if (LowestFarCorner(axis, 0f, mid) >= deck) return;
            float under = 0f, clear = 80f;
            for (int i = 0; i < 8; i++)
            {
                float deg = (under + clear) * 0.5f;
                if (LowestFarCorner(axis, deg, mid) >= deck) clear = deg; else under = deg;
            }
            socketWas = HatSocket.localRotation;
            HatSocket.rotation = frame.rotation * Quaternion.AngleAxis(clear, axis) * Quaternion.Inverse(frame.rotation) * HatSocket.rotation;
            socketSet = HatSocket.localRotation;
            socketTurned = true;
        }

        // The lowest of the hat's corners beyond its middle, turned that far about the head's top.
        float LowestFarCorner(Vector3 axis, float deg, Vector3 mid)
        {
            Quaternion turn = Quaternion.AngleAxis(deg, axis);
            float low = float.PositiveInfinity;
            foreach (Vector3 corner in hatCorners)
                if (Vector3.Dot(corner - mid, mid) > 0f) low = Mathf.Min(low, (turn * corner).y);
            return low;
        }

        // The last moment of a clip that still draws its last pose, whether or not the clip was imported looping.
        static float End(AnimationClipPlayable p) => p.GetAnimationClip().length - 0.001f;

        static float LiftAt(float[] steps, float u)
        {
            float at = Mathf.Clamp01(u) * (steps.Length - 1);
            int i = Mathf.Min((int)at, steps.Length - 2);
            return Mathf.Lerp(steps[i], steps[i + 1], at - i);
        }

        void Blend(int i, float target, float advance, float w)
        {
            movingWeight[i] = Mathf.Lerp(movingWeight[i], target, w);
            movingTime[i] = Mathf.Repeat(movingTime[i] + advance, movingClips[i].GetAnimationClip().length);
            movingClips[i].SetTime(movingTime[i]);
            moving.SetInputWeight(i, movingWeight[i]);
        }

        internal void Dispose()
        {
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
