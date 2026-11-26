using Shipfaced.Net;
using UnityEngine;

namespace Shipfaced.Game
{
    // The first-person camera at eye height above Body. Horizon lock is a camera setting only:
    //   rotation = Slerp(identity, Pose.TiltInv, HorizonLock01) * Euler(Pitch, Yaw, 0)
    // At lock 1 the camera turns with the ocean, so the horizon stays level and the static boat appears to rock;
    // at lock 0 it is fixed to the boat and the horizon swings. Runs after OceanRig has placed the sea.
    // Ashore (Tavern sets it) there is no horizon lock at all: the room stands still however the sea is set.
    [DefaultExecutionOrder(100)]
    public sealed class CameraRig : MonoBehaviour
    {
        public const float EyeHeight = 1.6f;

        public Transform Body;
        public float Yaw, Pitch;
        public bool LockToHorizon;   // forces lock 1: a swimmer always sees a level sea
        public bool Ashore;          // HorizonRotation is identity while true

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
            transform.rotation = HorizonRotation * Quaternion.Euler(Pitch, Yaw, 0f);
            if (Body != null) transform.position = Body.position + Vector3.up * EyeHeight;
            Camera.fieldOfView = GameSettings.Fov;
        }
    }
}
