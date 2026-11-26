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

        public Camera Camera { get; private set; }

        void Awake()
        {
            Camera = gameObject.AddComponent<Camera>();
            Camera.tag = "MainCamera";
            Camera.nearClipPlane = 0.08f;
            Camera.farClipPlane = 6000f;
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = new Color(0.50f, 0.74f, 0.95f);
            gameObject.AddComponent<AudioListener>();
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
            if (OrbitTarget.HasValue)
            {
                Vector3 target = OrbitTarget.Value, dir = Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
                float d = LooksChest.PullBackM;
                if (Ashore) d = Mathf.Clamp(RoomAhead(target, dir), 0f, d);
                transform.position = target + dir * d;
                transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
                return;
            }
            transform.rotation = HorizonRotation * Quaternion.Euler(Pitch, Yaw, 0f);
            if (Body != null) transform.position = Body.position + Vector3.up * EyeHeight;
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
