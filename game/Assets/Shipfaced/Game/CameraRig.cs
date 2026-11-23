using Shipfaced.Net;
using UnityEngine;

namespace Shipfaced.Game
{
    // The first-person camera at eye height above Body. Horizon lock is a camera setting only:
    //   rotation = Slerp(identity, Pose.TiltInv, HorizonLock01) * Euler(Pitch, Yaw, 0)
    // At lock 1 the camera turns with the ocean, so the horizon stays level and the static boat appears to rock;
    // at lock 0 it is fixed to the boat and the horizon swings. Runs after OceanRig has placed the sea.
    [DefaultExecutionOrder(100)]
    public sealed class CameraRig : MonoBehaviour
    {
        public const float EyeHeight = 1.6f;

        public Transform Body;
        public float Yaw, Pitch;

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

        void LateUpdate()
        {
            var sim = SimSync.Instance;
            Quaternion tiltInv = sim != null ? sim.Pose.TiltInv : Quaternion.identity;
            Quaternion rig = Quaternion.Slerp(Quaternion.identity, tiltInv, Mathf.Clamp01(GameSettings.HorizonLock01));
            transform.rotation = rig * Quaternion.Euler(Pitch, Yaw, 0f);
            if (Body != null) transform.position = Body.position + Vector3.up * EyeHeight;
            Camera.fieldOfView = GameSettings.Fov;
        }
    }
}
