using System;
using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // The local player. On deck: a CharacterController in ship space, with gravity straight down and a stagger velocity
    // fed by the sea's slosh (the deck never tilts, so the rocking is pushed in by hand). When the chest goes into the sea
    // (OceanRig.InSea) the player becomes a swimmer: a position in ocean space that bobs on the surface and drifts aft
    // at CruiseSpeed * SwimmerDriftFactor while the boat is under way (dragged in its wake), so swimming at the boat still
    // closes on it. A swimmer climbs back by the ladder (Use within 2.6 m of Dinghy.LadderOutside); one more than
    // SwimmerRescueDistance from the boat for 3 s is washed back aboard at LadderTop (ClimbedAboard fires for both).
    // Falling below y = -20 makes a swimmer at the surface (or, with no sea in the scene, puts the player back on deck).
    // Input: legacy Input when InputEnabled (WASD, mouse look, Space jump, Left Shift run, E use (pressed and held, see Carry); Carry has the mouse
    // buttons; click locks the cursor and Escape frees it). With InputEnabled false it is scripted through Yaw, Pitch,
    // MoveInput, RunInput, Jump(), TeleportToDeck(), TryClimb() and LookAt().
    // Ashore (in the tavern; Tavern sets it): no slosh, no swimming, no ladder and no wash-back. A player found outside
    // AshoreBounds is put at AshoreHome(), never in the sea or on the dinghy. E ashore tries AshoreUse first. Frozen (the looks
    // chest open) holds the player still and looking where it was set.
    [DefaultExecutionOrder(10)]
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        public const float WalkSpeed = 4f, RunSpeed = 6.5f, JumpSpeed = 5.2f, SwimSpeed = 2.2f, Gravity = 14f;
        public const float StaggerOnGround = 0.6f, StaggerInAir = 0.9f;
        public const float ChestHeight = 0.9f, ClimbRangeM = 2.6f, RecoverBelowY = -20f;
        const float StaggerDampGround = 4f, StaggerDampAir = 0.5f;   // 1/s
        const float LookSensitivity = 2.2f;
        const float SwimEyeAboveWater = 0.28f, SwimBob = 0.06f, SwimHullPad = 0.35f;
        const float PushAcceleration = 25f;
        const float RescueAfterSeconds = 3f;

        public bool Swimming { get; private set; }
        public Vector3 Eye => Swimming ? swimEye : transform.position + Vector3.up * CameraRig.EyeHeight;
        public float Yaw, Pitch;
        public bool InputEnabled;
        public event Action WentOverboard, ClimbedAboard;

        // Scripted input, read while InputEnabled is false: x strafes and z walks in the look frame, magnitude up to 1.
        internal Vector3 MoveInput;
        internal bool RunInput;

        internal CameraRig Rig;
        internal OceanRig Ocean;     // null in a scene without a sea
        internal Carry Carry;

        internal bool Ashore;                    // no slosh, no swimming, no ladder or wash-back
        internal Func<Vector3> AshoreHome;       // where to put a player found outside AshoreBounds
        internal Bounds AshoreBounds;
        internal Func<PlayerController, bool> AshoreUse;   // tried first on E while Ashore; true when it used the press (Tavern sets it)
        // The looks chest is open (LooksChest sets it): no walking, looking or jumping, scripted or not; E still goes to
        // AshoreUse (which closes the chest); no crosshair, hint or prompt.
        internal bool Frozen;
        // Out cold (VitalsView sets it): no walking, running, jumping or use, scripted or not; looking, freeing and locking the
        // cursor are left alone, and a knock still moves the player. No crosshair or prompt (VitalsView draws the line).
        internal bool OutCold;
        // Thrown off its feet (Tumble sets it, for a moment): no walking, running or jumping, scripted or not.
        internal bool Thrown;
        // Held up off the deck there (Snatch sets it): nothing else moves the body until it is null again.
        internal Vector3? Lifted;
        // The wobble's drift (WobbleView sets it): sideways speed as a fraction of the walking speed. While the walking input is not
        // zero, Walk adds DriftFraction times the move's own speed along the player's right; standing still or swimming, nothing.
        internal float DriftFraction;

        // Where the crosshair points, horizon lock included.
        public Vector3 LookDirection => Horizon * Quaternion.Euler(Pitch, Yaw, 0f) * Vector3.forward;

        // True on the frame a click locked the cursor, so that click does nothing else.
        internal bool CursorJustLocked => lockedFrame == Time.frameCount;

        CharacterController cc;
        Vector3 stagger, swimLocal, swimEye;
        float vy, farSince = -1f;
        float knockUp;   // a knock-back's upward speed, applied by the next Walk after its grounded reset
        bool jumpRequested;
        int lockedFrame = -1;
        GUIStyle promptStyle, hintStyle;
        GUIContent hintContent;
        int hintForWidth = -1;   // the screen width hintHeight was measured for
        float hintHeight;
        readonly Dictionary<Rigidbody, Vector3> pendingShove = new Dictionary<Rigidbody, Vector3>();
        readonly List<Rigidbody> shoved = new List<Rigidbody>();

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            gameObject.layer = 2; // Ignore Raycast: Carry's grab ray starts inside this capsule
            cc.height = 1.7f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.85f, 0f);
            cc.stepOffset = 0.3f;
            cc.slopeLimit = 50f;
        }

        Quaternion Horizon => Rig != null ? Rig.HorizonRotation : Quaternion.identity;

        // The swimmer's camera is always locked to the horizon, so the rig changes with the swimming state.
        void SetSwimming(bool on)
        {
            Swimming = on;
            if (Rig != null) Rig.LockToHorizon = on;
        }

        public void TeleportToDeck(Vector3 p)
        {
            SetSwimming(false);
            cc.enabled = false;
            transform.position = p;
            cc.enabled = true;
            vy = 0f;
            stagger = Vector3.zero;
            knockUp = 0f;
        }

        internal void Jump() => jumpRequested = true;

        // How crewmates standing in the same spot push this player (ElbowRoom), m/s along the deck.
        internal Vector3 Shoved;

        // Knock-backs this player has taken.
        public int KnocksApplied { get; private set; }

        // Raised once for each knock-back Knock applies (never for one it refuses: swimming or ashore). Boot hangs the cue on
        // it: CodeSounds.Oof at the camera and a CameraRig.Shake(KnockShake01, KnockShakeSeconds).
        public event Action<Vector3> KnockApplied;
        public const float KnockShake01 = 0.5f, KnockShakeSeconds = 0.3f;

        // The flat length of the stagger velocity right now.
        public float StaggerSpeed => new Vector2(stagger.x, stagger.z).magnitude;

        // A knock-back from the host (PlayerSync.Knocked, already clamped). The flat part joins the stagger, whose flat
        // length is capped at KnockRules.MaxFlatSpeed; the upward part waits for the next Walk. Nothing while swimming or
        // ashore. Nothing leaves the hands; going over the side drops through WentOverboard as ever.
        public void Knock(Vector3 velocity)
        {
            if (Swimming || Ashore) return;
            stagger += new Vector3(velocity.x, 0f, velocity.z);
            float flat = StaggerSpeed;
            if (flat > KnockRules.MaxFlatSpeed)
            {
                float k = KnockRules.MaxFlatSpeed / flat;
                stagger.x *= k;
                stagger.z *= k;
            }
            knockUp = Mathf.Max(knockUp, velocity.y);
            KnocksApplied++;
            KnockApplied?.Invoke(velocity);
        }

        // Turns the view so the crosshair points at a world position.
        internal void LookAt(Vector3 world)
        {
            Vector3 d = Quaternion.Inverse(Horizon) * (world - Eye);
            Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            Pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
        }

        // The ladder foot at the sea surface.
        static Vector3 LadderPoint
        {
            get
            {
                var sim = SimSync.Instance;
                float w = sim != null ? sim.Pose.WaterHeightAt(Dinghy.LadderOutside.x, Dinghy.LadderOutside.z) : 0f;
                return new Vector3(Dinghy.LadderOutside.x, w, Dinghy.LadderOutside.z);
            }
        }

        public bool CanClimb
        {
            get
            {
                var sim = SimSync.Instance;
                return !Ashore && Swimming && (sim == null || !sim.Hull.Sunk) && Vector3.Distance(Eye, LadderPoint) < ClimbRangeM;
            }
        }

        // Use while swimming near the ladder: back on deck at the top of it.
        public bool TryClimb()
        {
            if (!CanClimb) return false;
            TeleportToDeck(Dinghy.LadderTop);
            ClimbedAboard?.Invoke();
            return true;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Vector3 input = MoveInput;
            bool run = RunInput;
            if (InputEnabled) ReadInput(ref input, ref run);
            if (Lifted.HasValue && !Swimming && !Ashore)
            {
                cc.enabled = false;
                transform.SetPositionAndRotation(Lifted.Value, Quaternion.Euler(0f, Yaw, 0f));
                cc.enabled = true;
                stagger = Vector3.zero;
                vy = knockUp = 0f;
                jumpRequested = false;
                return;
            }
            if (Frozen || OutCold || Thrown)
            {
                input = Vector3.zero;
                run = false;
                jumpRequested = false;
            }
            if (OutCold && Carry != null) Carry.UseHeld = false;
            input = Vector3.ClampMagnitude(new Vector3(input.x, 0f, input.z), 1f);
            if (Swimming) Swim(input, dt); else Walk(input, run, dt);
            jumpRequested = false;
            transform.rotation = Quaternion.Euler(0f, Yaw, 0f);
        }

        void LateUpdate()
        {
            if (Rig == null) return;
            Rig.Yaw = Yaw;
            Rig.Pitch = Pitch;
            Rig.LockToHorizon = Swimming;
        }

        void ReadInput(ref Vector3 input, ref bool run)
        {
            // Frozen (the chest's picker has the free mouse): a click does not lock the cursor, and E goes to AshoreUse.
            // Escape is the chest's own (LooksChest).
            if (Frozen)
            {
                if (Carry != null) Carry.UseHeld = false;
                if (Input.GetKeyDown(KeyCode.E) && Ashore && AshoreUse != null) AshoreUse(this);
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape)) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                lockedFrame = Time.frameCount;
            }
            // With the mouse free (before the first click, or after Escape) the game ignores the player's input.
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                input = Vector3.zero;
                run = false;
                if (Carry != null) Carry.UseHeld = false;
                return;
            }
            Yaw += Input.GetAxisRaw("Mouse X") * LookSensitivity;
            Pitch = Mathf.Clamp(Pitch - Input.GetAxisRaw("Mouse Y") * LookSensitivity, -85f, 85f);
            // Out cold: watching the deck from where it lies is all it can do; E does nothing.
            if (OutCold)
            {
                if (Carry != null) Carry.UseHeld = false;
                return;
            }
            input = new Vector3((Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f), 0f,
                                (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f));
            run = Input.GetKey(KeyCode.LeftShift);
            if (Input.GetKeyDown(KeyCode.Space)) jumpRequested = true;
            // E is Use: climb the ladder when swimming; ashore AshoreUse first (the notice board); on deck a hole in reach
            // comes first (Carry), else hook a floater.
            if (Input.GetKeyDown(KeyCode.E))
            {
                if (Swimming) TryClimb();
                else if (Ashore && AshoreUse != null && AshoreUse(this)) { }
                else if (!Ashore && Helm.Instance != null && Helm.Instance.Press()) { }
                else if (Carry != null && !Carry.PressUse()) Carry.TryHook();
            }
            if (Carry != null) Carry.UseHeld = !Swimming && Input.GetKey(KeyCode.E);
        }

        void Walk(Vector3 input, bool run, float dt)
        {
            Quaternion facing = Quaternion.Euler(0f, Yaw, 0f);
            Vector3 move = facing * input * (run ? RunSpeed : WalkSpeed);
            move *= Wading;
            if (input.sqrMagnitude > 0f) move += facing * Vector3.right * (DriftFraction * move.magnitude);
            bool grounded = cc.isGrounded;
            if (grounded)
            {
                vy = -1f;
                if (jumpRequested) vy = JumpSpeed;
            }
            if (knockUp > 0f)
            {
                vy = Mathf.Max(vy, knockUp);   // after the grounded reset, which would eat it
                knockUp = 0f;
            }
            vy -= Gravity * dt;
            var sim = SimSync.Instance;
            Vector3 slosh = sim != null && !Ashore ? sim.Pose.Slosh(GameSettings.SloshExaggeration) : Vector3.zero;
            stagger += slosh * (grounded ? StaggerOnGround : StaggerInAir) * dt;
            stagger *= Mathf.Exp(-(grounded ? StaggerDampGround : StaggerDampAir) * dt);
            cc.Move((move + stagger + Shoved + Vector3.up * vy) * dt);

            Vector3 p = transform.position;
            if (Ashore)
            {
                if (!AshoreBounds.Contains(p) && AshoreHome != null) TeleportToDeck(AshoreHome());
                return;
            }
            if (Ocean == null)
            {
                if (p.y < RecoverBelowY) TeleportToDeck(Dinghy.Spawn);
                return;
            }
            if (p.y < RecoverBelowY || Ocean.InSea(p + Vector3.up * ChestHeight, 0f)) EnterSwim();
        }

        // Down in a hold the water holds the legs back: half speed once it is up to the waist.
        const float WadeFullM = 1.0f, WadeSlowest = 0.5f, WadeFromM = 0.15f;
        float Wading
        {
            get
            {
                var sim = SimSync.Instance;
                Vector3 feet = transform.position;
                if (sim == null || Ashore || !Dinghy.Below(feet)) return 1f;
                float deep = BailSync.BilgeSurfaceY(sim.Pose, sim.Hull.Flood01, feet.x, feet.z) - feet.y;
                return Mathf.Lerp(1f, WadeSlowest, Mathf.InverseLerp(WadeFromM, WadeFullM, deep));
            }
        }

        void EnterSwim()
        {
            SetSwimming(true);
            farSince = -1f;
            cc.enabled = false;
            stagger = Vector3.zero;
            vy = 0f;
            swimLocal = Ocean.ToOcean(transform.position);
            swimLocal.y = 0f; // at the surface, however deep it fell
            KeepOffHull();
            PlaceSwimmer();
            WentOverboard?.Invoke();
        }

        void Swim(Vector3 input, float dt)
        {
            Vector3 dir = Quaternion.Euler(0f, Yaw, 0f) * input;
            Vector3 dirLocal = Ocean.ToOcean(Eye + dir) - Ocean.ToOcean(Eye);
            dirLocal.y = 0f;
            if (dirLocal.sqrMagnitude > 1e-6f) swimLocal += dirLocal.normalized * (input.magnitude * SwimSpeed * dt);
            var sim = SimSync.Instance;
            // The boat sails on and drags the swimmer along in its wake at a fraction of its speed.
            if (sim != null && sim.Sailing) swimLocal.z -= Dinghy.CruiseSpeed * Dinghy.SwimmerDriftFactor * dt;
            KeepOffHull();
            PlaceSwimmer();

            // Left far behind: washed back aboard after a few seconds (placeholder for a life ring). Never ashore.
            if (Ashore) { farSince = -1f; return; }
            if (new Vector2(swimEye.x, swimEye.z).magnitude <= Dinghy.SwimmerRescueDistance) { farSince = -1f; return; }
            if (farSince < 0f) farSince = Time.time;
            if (Time.time - farSince < RescueAfterSeconds) return;
            farSince = -1f;
            TeleportToDeck(Dinghy.LadderTop);
            ClimbedAboard?.Invoke();
        }

        // While the boat floats a swimmer stays outside its footprint, pushed out through the nearest side.
        void KeepOffHull()
        {
            var sim = SimSync.Instance;
            if (sim != null && sim.Hull.Sunk) return;
            Vector3 w = Ocean.ToWorld(swimLocal);
            float hx = Dinghy.HalfBeam + SwimHullPad, hz = Dinghy.HalfLength + SwimHullPad;
            if (Mathf.Abs(w.x) >= hx || Mathf.Abs(w.z) >= hz) return;
            if (hx - Mathf.Abs(w.x) < hz - Mathf.Abs(w.z)) w.x = w.x >= 0f ? hx : -hx;
            else w.z = w.z >= 0f ? hz : -hz;
            swimLocal = Ocean.ToOcean(w);
            swimLocal.y = 0f;
        }

        void PlaceSwimmer()
        {
            swimEye = Ocean.ToWorld(swimLocal + Vector3.up * (SwimEyeAboveWater + SwimBob * Mathf.Sin(Time.time * 2.1f)));
            transform.position = swimEye - Vector3.up * CameraRig.EyeHeight; // the camera rig adds the eye height back
        }

        // Walking into a loose prop shoves it (only bodies this machine simulates are affected). The hit arrives inside
        // cc.Move in Update, at whatever frame rate; each frame of contact adds PushAcceleration * deltaTime of velocity to a
        // pending shove, and FixedUpdate hands it to the body at most one physics step's worth per step. So a second of
        // contact gives the same push, spread the same way, at any frame rate. Standing on top of a prop does not shove it.
        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var rb = hit.collider.attachedRigidbody;
            if (rb == null || rb.isKinematic || hit.normal.y > 0.7f) return;
            Vector3 dir = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
            if (dir.sqrMagnitude < 1e-6f) return;
            pendingShove.TryGetValue(rb, out Vector3 v);
            pendingShove[rb] = v + dir.normalized * (PushAcceleration * Time.deltaTime);
        }

        void FixedUpdate()
        {
            if (pendingShove.Count == 0) return;
            shoved.Clear();
            shoved.AddRange(pendingShove.Keys);
            float step = PushAcceleration * Time.fixedDeltaTime;
            foreach (var rb in shoved)
            {
                Vector3 v = pendingShove[rb];
                Vector3 now = Vector3.ClampMagnitude(v, step);
                if (rb != null && !rb.isKinematic) rb.AddForce(now, ForceMode.VelocityChange);
                if (rb == null || (v - now).sqrMagnitude < 1e-8f) pendingShove.Remove(rb);
                else pendingShove[rb] = v - now;
            }
        }

        // False while a full screen (the menu, the payout) covers the view: no crosshair, hint or prompt.
        public bool ShowHud = true;

        void OnGUI()
        {
            if (!ShowHud || Frozen) return;
            if (promptStyle == null)
            {
                promptStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
                promptStyle.normal.textColor = Color.white;
                hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.UpperCenter, wordWrap = true };
                hintStyle.normal.textColor = Color.white;
                hintContent = new GUIContent(Copy.ControlsHint);
            }
            // While the mouse is free, a player with input sees how to play: wrapped to the screen's width, as tall as its words
            // need (measured again only when the width changes).
            if (InputEnabled && Cursor.lockState != CursorLockMode.Locked)
            {
                if (hintForWidth != Screen.width)
                {
                    hintForWidth = Screen.width;
                    hintHeight = hintStyle.CalcHeight(hintContent, Screen.width);
                }
                GUI.Label(new Rect(0f, 16f, Screen.width, hintHeight), hintContent, hintStyle);
            }
            if (OutCold || (Rig != null && Rig.Outside.HasValue)) return;   // no crosshair or prompt: out cold (VitalsView draws the line), or seen from outside
            GUI.Label(new Rect(Screen.width / 2f - 10f, Screen.height / 2f - 12f, 20f, 24f), Copy.Crosshair, promptStyle);
            string prompt = CanClimb ? Copy.ClimbLadder : Carry != null ? Carry.Prompt : "";
            if (!string.IsNullOrEmpty(prompt)) GUI.Label(new Rect(0f, Screen.height * 0.62f, Screen.width, 32f), prompt, promptStyle);
        }
    }
}
