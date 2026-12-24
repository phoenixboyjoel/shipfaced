using Shipfaced.Net;
using UnityEngine;

namespace Shipfaced.Game
{
    // The first-person camera at eye height above Body. Horizon lock is a camera setting only:
    //   rotation = Slerp(identity, Pose.TiltInv, HorizonLock01) * Euler(Pitch, Yaw, 0)
    // At lock 1 the camera turns with the ocean, so the horizon stays level and the static boat appears to rock;
    // at lock 0 it is fixed to the boat and the horizon swings. Runs after OceanRig has placed the sea.
    // Ashore (Tavern sets it) there is no horizon lock at all: the room stands still however the sea is set.
    // With OrbitTarget set (the looks chest, LooksChest) the camera leaves the eye: it stands LooksChest.PullBackM from the
    // target along the player's facing (Yaw, level), at the target's height, looking back at it; ashore it is pulled in so it
    // stays inside TavernBuilder.Inside with OrbitWallSpareM to spare.
    [DefaultExecutionOrder(100)]
    public sealed class CameraRig : MonoBehaviour
    {
        public const float EyeHeight = 1.6f;
        const float OrbitWallSpareM = 0.2f;

        public Transform Body;
        public float Yaw, Pitch;
        public bool LockToHorizon;   // forces lock 1: a swimmer always sees a level sea
        public bool Ashore;          // HorizonRotation is identity while true
        public Vector3? OrbitTarget; // when set, the camera stands PullBackM in front of this point looking at it
        // When set (Tumble, Harbor; aboard only) the camera leaves the eye for a moment and watches At from Eye: this window's own
        // player being thrown about, or the boat ramming the harbor. The shake still rolls it, and what is aimed at does not change.
        public (Vector3 Eye, Vector3 At)? Outside;

        public Camera Camera { get; private set; }

        // The shake (the arm's slam): the view rolls about its own forward axis by up to ShakeRollMaxDeg and lifts by up to
        // ShakeLiftMaxM, flipping side ShakeFlipHz times a second and dying away linearly over its seconds. It never turns the
        // view, so the crosshair goes on pointing at exactly what a punch or a grab takes. A new shake as strong as what is left
        // of the running one starts over; a weaker one is dropped. Off at once whenever GameSettings.CameraShake is false. The
        // first-person fist hangs under this transform (FistView sets it in camera space after this runs), so it rolls with the
        // view and is never left behind or moved twice.
        public const float ShakeRollMaxDeg = 3f, ShakeLiftMaxM = 0.04f, ShakeFlipHz = 25f;
        float shakeStrength, shakeSeconds, shakeStartedAt = float.NegativeInfinity;

        // The roll the shake adds this frame (0 at rest).
        public float ShakeRollDeg { get; private set; }

        // Lying on the deck (out cold; VitalsView sets Lying): Lying01 moves toward 1 while Lying, 0 otherwise, at LyingRate a
        // second; the eye stands at Lerp(EyeHeight, LyingEyeM, Lying01) above the body and the view rolls a further
        // LyingRollDeg * Lying01 about its own forward axis (on top of the shake's roll). Not while OrbitTarget is set.
        // PlayerController.Eye, which aims, is not moved by it. (plan's choice for the three numbers)
        public const float LyingEyeM = 0.35f, LyingRollDeg = 80f, LyingRate = 4f;
        public bool Lying;
        public float Lying01 { get; private set; }

        // The wobble (WobbleView sets both every frame; 0 at rest): WobbleRollDeg joins the roll about the view's own forward axis
        // (with the shake's and the lying roll) and WobbleLiftM joins the eye's lift. Neither while OrbitTarget is set. Like the
        // shake it never turns the view: PlayerController.Eye, LookDirection, Yaw and Pitch are not touched.
        public float WobbleRollDeg, WobbleLiftM;

        // Does nothing while GameSettings.CameraShake is false.
        public void Shake(float strength01, float seconds)
        {
            if (!GameSettings.CameraShake || !(seconds > 0f)) return;
            strength01 = Mathf.Clamp01(strength01);
            if (strength01 < ShakeLeft(Time.time)) return;
            shakeStrength = strength01;
            shakeSeconds = seconds;
            shakeStartedAt = Time.time;
        }

        // What is left of the running shake's strength (0 when none).
        float ShakeLeft(float now)
        {
            float since = now - shakeStartedAt;
            return since >= 0f && since < shakeSeconds ? shakeStrength * (1f - since / shakeSeconds) : 0f;
        }

        void Awake()
        {
            Camera = gameObject.AddComponent<Camera>();
            Camera.tag = "MainCamera";
            Camera.nearClipPlane = 0.08f;
            Camera.farClipPlane = 6000f;
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = new Color(0.50f, 0.74f, 0.95f);
            gameObject.AddComponent<AudioListener>();
            gameObject.AddComponent<SoundLift>();
        }

        // The horizon-lock part of the camera rotation, from the current pose.
        public Quaternion HorizonRotation
        {
            get
            {
                if (Ashore) return Quaternion.identity;
                var sim = SimSync.Instance;
                Quaternion tiltInv = sim != null ? sim.Pose.TiltInv : Quaternion.identity;
                return Quaternion.Slerp(Quaternion.identity, tiltInv, LockToHorizon ? 1f : Mathf.Clamp01(GameSettings.HorizonLock01));
            }
        }

        void LateUpdate()
        {
            Camera.fieldOfView = GameSettings.Fov;
            if (!GameSettings.CameraShake) shakeStrength = 0f;   // switched off: the shake stops at once and does not resume
            float left = ShakeLeft(Time.time);
            if (left <= 0f) shakeStrength = 0f;
            float flip = left > 0f && Mathf.FloorToInt((Time.time - shakeStartedAt) * ShakeFlipHz * 2f) % 2 != 0 ? -1f : 1f;
            ShakeRollDeg = left > 0f ? ShakeRollMaxDeg * left * flip : 0f;
            float lift = left > 0f && flip > 0f ? ShakeLiftMaxM * left : 0f;
            Lying01 = Mathf.MoveTowards(Lying01, Lying ? 1f : 0f, LyingRate * Time.deltaTime);
            if (OrbitTarget.HasValue)
            {
                ShakeRollDeg = 0f;
                Vector3 target = OrbitTarget.Value, dir = Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
                float d = LooksChest.PullBackM;
                if (Ashore) d = Mathf.Clamp(RoomAhead(target, dir), 0f, d);
                transform.position = target + dir * d;
                transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
                return;
            }
            if (Outside.HasValue && !Ashore)
            {
                Vector3 to = Outside.Value.At - Outside.Value.Eye;
                transform.position = Outside.Value.Eye + Vector3.up * lift;
                transform.rotation = Quaternion.LookRotation(to.sqrMagnitude > 1e-4f ? to : Vector3.forward, HorizonRotation * Vector3.up) * Quaternion.AngleAxis(ShakeRollDeg, Vector3.forward);
                return;
            }
            float roll = ShakeRollDeg + LyingRollDeg * Lying01 + WobbleRollDeg;
            transform.rotation = HorizonRotation * Quaternion.Euler(Pitch, Yaw, 0f) * Quaternion.AngleAxis(roll, Vector3.forward);
            if (Body != null) transform.position = Body.position + Vector3.up * (Mathf.Lerp(EyeHeight, LyingEyeM, Lying01) + lift + WobbleLiftM);
        }

        // How far from p along the level direction dir before leaving the room's interior less OrbitWallSpareM.
        internal static float RoomAhead(Vector3 p, Vector3 dir)
        {
            Bounds room = TavernBuilder.Inside;
            room.Expand(-2f * OrbitWallSpareM);
            float most = float.PositiveInfinity;
            if (dir.x > 1e-5f) most = Mathf.Min(most, (room.max.x - p.x) / dir.x);
            else if (dir.x < -1e-5f) most = Mathf.Min(most, (room.min.x - p.x) / dir.x);
            if (dir.z > 1e-5f) most = Mathf.Min(most, (room.max.z - p.z) / dir.z);
            else if (dir.z < -1e-5f) most = Mathf.Min(most, (room.min.z - p.z) / dir.z);
            return most;
        }
    }
}
