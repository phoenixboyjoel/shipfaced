using UnityEngine;

namespace Shipfaced.Sim
{
    // Where the arm lies, what it reaches and how hard it throws. Four rail places, two a side; each sits 0.7 m along the rail
    // from the hull spot it squeezes, toward the nearer end of the boat, so the arm lies beside its hole and never on it.
    public static class ArmRules
    {
        public const int BasePoints = 5, PointsPerPlayer = 4, MaxPoints = 24;
        public const float LieInM = 1.5f, AcrossM = 0.8f, SweepReachM = 2.2f;
        public const float SlamScatterM = 0.6f, ScatterSpeed = 3f, ScatterUp = 2f;   // (plan's choice) loose things near the slam
        public const int PlaceCount = 4, PunchPointCount = 4, MaxAtOnce = 2;

        static float RailX => Dinghy.HalfBeam;
        static float RailY => Dinghy.Gunwale;
        // The places along the rail are the dinghy's, stretched to the boat's length.
        static float Z(int place) => PlaceZ[Clamp(place)] * Dinghy.HalfLength / 3f;
        const float HalfStripZ = AcrossM / 2f;
        static readonly float[] PlaceZ = { 1.9f, -1.2f, 1.5f, -1.9f };
        static readonly bool[] PlaceStarboard = { false, false, true, true };
        static readonly int[] Sites = { 0, 2, 3, 1 };
        static readonly int[] Opposites = { 3, 2, 1, 0 };
        static readonly float[] PunchInM = { 0.15f, 0.55f, 0.95f, 1.35f };
        static readonly float[] PunchHeight = { 0.80f, 0.65f, 0.50f, 0.40f };

        static int Clamp(int place) => Mathf.Clamp(place, 0, PlaceCount - 1);

        public static int PointsFor(int players) => Mathf.Min(MaxPoints, BasePoints + PointsPerPlayer * Mathf.Max(1, players));

        public static Vector3 RailPoint(int place) { place = Clamp(place); return new Vector3(PlaceStarboard[place] ? RailX : -RailX, RailY, Z(place)); }
        public static bool Starboard(int place) => PlaceStarboard[Clamp(place)];
        public static int SiteOf(int place) => Sites[Clamp(place)];          // the hull spot it squeezes
        public static int Opposite(int place) => Opposites[Clamp(place)];    // the second arm's place in a two-arm visit

        // Metres in from the rail toward the centre line (negative outboard).
        static float Inboard(int place, Vector3 p) => Starboard(place) ? RailX - p.x : p.x + RailX;

        public static bool InSlamStrip(int place, Vector3 p) => InStrip(place, p, 0f);
        public static bool InSlamScatter(int place, Vector3 p) => InStrip(place, p, SlamScatterM);

        static bool InStrip(int place, Vector3 p, float growAlongRail)
        {
            float d = Inboard(place, p);
            return !Dinghy.Below(p) && d >= 0f && d <= LieInM && Mathf.Abs(p.z - Z(place)) <= HalfStripZ + growAlongRail;
        }

        public static bool InSweep(int place, Vector3 p) => PunchRules.FlatDistance(RailPoint(place), p) <= SweepReachM && Dinghy.InFootprint(p) && !Dinghy.Below(p);

        // Along the rail, away from the arm's centre line. A body exactly on the place's z goes toward z = 0 (+z if the place is at 0).
        static float AlongSign(int place, float bodyZ)
        {
            float z0 = Z(place), dz = bodyZ - z0;
            if (Mathf.Abs(dz) < 1e-4f) return z0 > 0f ? -1f : 1f;
            return dz > 0f ? 1f : -1f;
        }

        public static Vector3 SlamThrow(int place, Vector3 body) => new Vector3(0f, KnockRules.UpSpeed, AlongSign(place, body.z) * KnockRules.FlatSpeed);
        public static Vector3 SlamScatter(int place, Vector3 at) => new Vector3(0f, ScatterUp, AlongSign(place, at.z) * ScatterSpeed);
        public static Vector3 SweepThrow(int place, Vector3 body) => KnockRules.Away(RailPoint(place), body);

        // i in 0..3, from the rail inward; they sit on the drawn arm's back.
        public static Vector3 PunchPoint(int place, int i)
        {
            place = Clamp(place); i = Mathf.Clamp(i, 0, PunchPointCount - 1);
            float x = PlaceStarboard[place] ? RailX - PunchInM[i] : -RailX + PunchInM[i];
            return new Vector3(x, Dinghy.DeckY + PunchHeight[i], Z(place));
        }
    }
}
