using UnityEngine;

namespace Shipfaced.Sim
{
    // The M1 dinghy, in ship space: static at the world origin, +z is the bow, +x is starboard.
    // Lives in Sim so the host's hull model (Net) and the scene builder (Game) read one set of numbers.
    public static class Dinghy
    {
        public const float HalfBeam = 1.5f, HalfLength = 3f, Gunwale = 0.8f;       // floor top is y = 0
        public static readonly Vector3[] HoleSites = { new(-0.7f, 0, 1.2f), new(0.7f, 0, -1.2f), new(-1.5f, 0.1f, -0.5f), new(1.5f, 0.1f, 0.8f) };
        public static readonly Vector3 LadderOutside = new(-1.9f, 0, -2.4f), LadderTop = new(-0.9f, 0.1f, -2.4f), Spawn = new(0, 0.1f, -2f);

        // Bilge surface height above the floor at the hull centre: 100% flooded sits just below the gunwale.
        public const float BilgeFullHeight = Gunwale - 0.05f;
        public static float BilgeHeight(float flood01) => Mathf.Min(Mathf.Clamp01(flood01) * BilgeFullHeight, Gunwale);

        // A small open boat rides the swell (DinghyTests pins what these must achieve).
        public static readonly SeaResponse SeaResponse = new SeaResponse { Roll = 0.6f, Pitch = 0.4f, Heave = 0.3f };
    }
}
