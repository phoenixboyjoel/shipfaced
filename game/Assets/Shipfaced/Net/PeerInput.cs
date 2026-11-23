using UnityEngine;

namespace Shipfaced.Net
{
    // Sanity checks the host applies to values a peer sent. Friends-only game, so this is not anti-cheat:
    // it keeps a buggy or version-mismatched client from corrupting host physics or grabbing across the map.
    internal static class PeerInput
    {
        public const float MaxReachM = 6f;      // grab reach from body or hand; players use about 3.2 m, the rest is lag room
        public const float MaxPoseJumpM = 6f;   // a held prop's pose may sit at most this far from the sender's hand

        public static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        public static bool IsFinite(Vector3 v) => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);

        // Normalises q in place; false when it is not finite or too close to zero length to mean a rotation.
        public static bool TryNormalise(ref Quaternion q)
        {
            float len = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            if (!IsFinite(len) || len < 1e-4f) return false;
            q = new Quaternion(q.x / len, q.y / len, q.z / len, q.w / len);
            return true;
        }

        public static bool Within(Vector3 a, Vector3 b, float max) => (a - b).sqrMagnitude <= max * max;
    }
}
