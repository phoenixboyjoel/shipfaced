using System.Collections.Generic;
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
    //           carry pose on the arms while holding, layer 2 one clip played once over everything (Shot).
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
        AnimationMixerPlayable moving, shots;
        readonly AnimationClipPlayable[] movingClips = new AnimationClipPlayable[Moving.Length];
        readonly float[] movingWeight = new float[Moving.Length], movingTime = new float[Moving.Length];
        AnimationClipPlayable carry;
        readonly AnimationClipPlayable[] shotClips = new AnimationClipPlayable[Shots.Length];
        float carryWeight, carryTime, shotTime;
        int shot = -1;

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
            var rig = new SailorRig { Root = t, Head = ArtLibrary.Part(t, "Head"), HatSocket = ArtLibrary.Part(t, "HatSocket") };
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
            layers = AnimationLayerMixerPlayable.Create(graph, 3);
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
        }

        // Each frame, from Sailors.Move (LateUpdate): the graph has already posed the bones this frame from last frame's
        // numbers; this sets the numbers for the next and hides the head on this frame's pose.
        internal void Step(float dt, float speed, bool swimming, bool holding, bool lying)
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

            bool headless = HideHead && BodyFP != null;
            if (BodyFP != null && BodyFP.enabled != headless)
            {
                BodyFP.enabled = headless;
                Body.shadowCastingMode = headless ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
            }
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
