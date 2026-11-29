using UnityEngine;

namespace Shipfaced.Sim
{
    // The knock-back every source shares: the tavern whack's speeds, and what one window will ever apply.
    public static class KnockRules
    {
        public const float FlatSpeed = 5.5f, UpSpeed = 2.5f;          // the tavern whack's
        public const float MaxFlatSpeed = 8f, MaxUpSpeed = 5f;        // (plan's choice) what one window will ever apply

        // Flat direction from -> body times FlatSpeed, y = UpSpeed. A body exactly over `from` goes toward the centre line
        // (away from the sign of from.x; +z if from.x is 0).
        public static Vector3 Away(Vector3 from, Vector3 body)
        {
            float dx = body.x - from.x, dz = body.z - from.z;
            float len = Mathf.Sqrt(dx * dx + dz * dz);
            if (len < 1e-4f || float.IsNaN(len) || float.IsInfinity(len))
            {
                dx = from.x < 0 ? 1f : from.x > 0 ? -1f : 0f;
                dz = dx == 0f ? 1f : 0f;
                len = 1f;
            }
            return new Vector3(dx / len * FlatSpeed, UpSpeed, dz / len * FlatSpeed);
        }

        // Non-finite -> zero; flat length <= MaxFlatSpeed; y in [0, MaxUpSpeed].
        public static Vector3 Clamp(Vector3 v)
        {
            if (float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z)) return Vector3.zero;
            float flat = Mathf.Sqrt(v.x * v.x + v.z * v.z);
            float k = flat > MaxFlatSpeed ? MaxFlatSpeed / flat : 1f;
            return new Vector3(v.x * k, Mathf.Clamp(v.y, 0f, MaxUpSpeed), v.z * k);
        }
    }
}
