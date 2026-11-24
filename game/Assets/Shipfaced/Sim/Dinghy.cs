using UnityEngine;

namespace Shipfaced.Sim
{
    // The M1 dinghy, in ship space: static at the world origin, +z is the bow, +x is starboard.
    // Lives in Sim so the host's hull model (Net) and the scene builder (Game) read one set of numbers.
    public static class Dinghy
    {
        public const float HalfBeam = 1.5f, HalfLength = 3f, Gunwale = 0.8f;       // floor top is y = 0
        public const float WallThickness = 0.1f;                                   // the inner face of a side is this far in from HalfBeam / HalfLength
        public static readonly Vector3[] HoleSites = { new(-0.7f, 0, 1.2f), new(0.7f, 0, -1.2f), new(-1.5f, 0.1f, -0.5f), new(1.5f, 0.1f, 0.8f) };
        public static readonly Vector3 LadderOutside = new(-1.9f, 0, -2.4f), LadderTop = new(-0.9f, 0.1f, -2.4f), Spawn = new(0, 0.1f, -2f);

        // Bilge surface height above the floor at the hull centre: 100% flooded sits just below the gunwale.
        public const float BilgeFullHeight = Gunwale - 0.05f;
        public static float BilgeHeight(float flood01) => Mathf.Min(Mathf.Clamp01(flood01) * BilgeFullHeight, Gunwale);

        // A small open boat rides the swell (DinghyTests pins what these must achieve).
        public static readonly SeaResponse SeaResponse = new SeaResponse { Roll = 0.6f, Pitch = 0.4f, Heave = 0.3f };

        // Free props slide with this slosh exaggeration on every machine (the host simulates them). A player's own
        // stagger uses the local comfort setting instead.
        public const float PropSlosh = 2f;

        // How fast the boat leaves swimmers and floaters behind while the voyage is under way, m/s.
        public const float CruiseSpeed = 2.5f;

        // M1 placeholder until a life ring exists: a swimmer is dragged along in the wake, so swimming hard at the boat
        // (2.2 m/s) still closes on it while an idle swimmer falls behind; one left this far from the boat for 3 s is
        // washed back aboard at the ladder top.
        public const float SwimmerDriftFactor = 0.6f;
        public const float SwimmerRescueDistance = 40f;

        public static bool InFootprint(Vector3 p) => Mathf.Abs(p.x) < HalfBeam && Mathf.Abs(p.z) < HalfLength;

        // In the sea: at least depth below the sea surface at p, and either outside the hull footprint or where the
        // sea stands over the gunwale (the rim is under water there). Inside the dry hull below the outside waterline
        // is the normal state of an open boat, not the sea.
        public static bool InSea(in SeaPose pose, Vector3 p, float depth)
        {
            float w = pose.WaterHeightAt(p.x, p.z);
            if (p.y > w - depth) return false;
            return !InFootprint(p) || w > Gunwale;
        }
    }
}
