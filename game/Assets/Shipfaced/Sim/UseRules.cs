using System.Collections.Generic;
using UnityEngine;

namespace Shipfaced.Sim
{
    // What E is aimed at: a point in reach (from the feet) and in the cone around the look.
    public static class UseRules
    {
        public const float BarrelReachM = 2f, SailorReachM = 2f;
        public const float ConeDeg = 30f;        // (plan's choice) the cone the holes use (FixSync.ClientConeDeg)
        public const float HostReachM = 3f;      // (plan's choice) the host's check for a swig and a bring-round, as FixSync.HostReachM is to ClientReachM

        // Distance(body, point) <= reachM, and the angle between look and point - eye at most coneDeg; false when the point is the eye.
        public static bool InView(Vector3 body, Vector3 eye, Vector3 look, Vector3 point, float reachM, float coneDeg)
        {
            if (Vector3.Distance(body, point) > reachM) return false;
            var d = point - eye;
            if (d.sqrMagnitude < 1e-8f) return false;
            return Vector3.Angle(look, d) <= coneDeg;
        }

        // Index of the point with the least angle from the look (distance does not decide), -1 for none; ties go to the lower index.
        public static int NearestTheMiddle(Vector3 eye, Vector3 look, IReadOnlyList<Vector3> points)
        {
            int best = -1; float ba = float.MaxValue;
            for (int i = 0; i < points.Count; i++)
            {
                float a = Vector3.Angle(look, points[i] - eye);
                if (a < ba) { ba = a; best = i; }
            }
            return best;
        }
    }
}
