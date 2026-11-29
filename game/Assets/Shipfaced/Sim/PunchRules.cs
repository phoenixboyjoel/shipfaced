using System.Collections.Generic;
using UnityEngine;

namespace Shipfaced.Sim
{
    public enum PunchTarget : byte { Nothing, Prop, Arm }

    // The punch: reach, cone, the gap between punches, and what the host refuses. Reach is measured along the deck (x and z only).
    public static class PunchRules
    {
        public const float GapSeconds = 0.7f, ReachM = 1.8f, ConeDeg = 20f;
        public const float HostMaxRangeM = 3.5f;
        public const float HostGapSlackSeconds = 0.15f;               // (plan's ruling) see Task 3
        public const float NibblerDazeSeconds = 1f;
        public const float NibblerKnockSpeed = 2.5f, NibblerKnockUp = 1.5f;   // (plan's choice) "about 2 m" in its dazed second
        public const float ShoveSpeed = 3f, ShoveUp = 1f;             // (plan's choice) "a gentle throw"; a throw is Carry.ThrowSpeed, 10

        public static bool Ready(float now, float lastPunchAt) => now - lastPunchAt >= GapSeconds;

        public static float FlatDistance(Vector3 a, Vector3 b) { float dx = a.x - b.x, dz = a.z - b.z; return Mathf.Sqrt(dx * dx + dz * dz); }

        // In reach: FlatDistance(eye, point) <= ReachM. In the cone: point != eye and angle(look, point - eye) <= ConeDeg.
        public static bool InCone(Vector3 eye, Vector3 look, Vector3 point)
        {
            if (FlatDistance(eye, point) > ReachM) return false;
            var d = point - eye;
            if (d.sqrMagnitude < 1e-8f) return false;
            return Vector3.Angle(look, d) <= ConeDeg;
        }

        // Index of the InCone point nearest by FlatDistance, -1 for none.
        public static int Pick(Vector3 eye, Vector3 look, IReadOnlyList<Vector3> points)
        {
            int best = -1; float bd = float.MaxValue;
            for (int i = 0; i < points.Count; i++)
            {
                if (!InCone(eye, look, points[i])) continue;
                float d = FlatDistance(eye, points[i]);
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        public static bool HostAccepts(bool handsEmpty, bool swimming, bool outCold, float sinceLastAccepted, float distanceM)
            => handsEmpty && !swimming && !outCold && distanceM <= HostMaxRangeM && sinceLastAccepted >= GapSeconds - HostGapSlackSeconds;

        // Flat direction from -> to times speed, y = up. With no flat gap the direction is +z, so the result is always finite.
        public static Vector3 Shove(Vector3 from, Vector3 to, float speed, float up)
        {
            float dx = to.x - from.x, dz = to.z - from.z;
            float len = Mathf.Sqrt(dx * dx + dz * dz);
            if (len < 1e-4f || float.IsNaN(len) || float.IsInfinity(len)) { dx = 0f; dz = 1f; len = 1f; }
            return new Vector3(dx / len * speed, up, dz / len * speed);
        }
    }
}
