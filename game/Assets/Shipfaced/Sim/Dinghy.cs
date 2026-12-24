using UnityEngine;

namespace Shipfaced.Sim
{
    // The boat in use, in ship space: static at the world origin, +z is the bow, +x is starboard. Every value is read from
    // Boat.Current (a BoatSpec; today always the dinghy), under the names the rest of the game has always used.
    // Lives in Sim so the host's hull model (Net) and the scene builder (Game) read one set of numbers.
    public static class Dinghy
    {
        public static float HalfBeam => Boat.Current.HalfBeam;                     // floor top is y = 0
        public static float HalfLength => Boat.Current.HalfLength;
        public static float Gunwale => Boat.Current.Gunwale;
        public static float WallThickness => Boat.Current.WallThickness;           // the inner face of a side is this far in from HalfBeam / HalfLength
        public static Vector3[] HoleSites => Boat.Current.HoleSites;
        public static Vector3 LadderOutside => Boat.Current.LadderOutside;
        public static Vector3 LadderTop => Boat.Current.LadderTop;
        public static Vector3 Spawn => Boat.Current.Spawn;

        // Bilge surface height above the floor at the hull centre: 100% flooded sits just below the gunwale.
        public static float BilgeFullHeight => Boat.Current.BilgeFullHeight;
        public static float BilgeHeight(float flood01) => Mathf.Min(Mathf.Clamp01(flood01) * BilgeFullHeight, WaterCeiling);

        // A small open boat rides the swell (DinghyTests pins what these must achieve).
        public static SeaResponse SeaResponse => Boat.Current.SeaResponse;

        // Free props slide with this slosh exaggeration on every machine (the host simulates them). A player's own
        // stagger uses the local comfort setting instead.
        public static float PropSlosh => Boat.Current.PropSlosh;

        // How fast the boat leaves swimmers and floaters behind while the voyage is under way, m/s.
        public static float CruiseSpeed => Boat.Current.CruiseSpeed;

        // M1 placeholder until a life ring exists: a swimmer is dragged along in the wake, so swimming hard at the boat
        // (2.2 m/s) still closes on it while an idle swimmer falls behind; one left this far from the boat for 3 s is
        // washed back aboard at the ladder top.
        public static float SwimmerDriftFactor => Boat.Current.SwimmerDriftFactor;
        public static float SwimmerRescueDistance => Boat.Current.SwimmerRescueDistance;

        // The deck over a hold (BoatSpec.DeckY; 0 on an open boat, whose one deck is the floor).
        public static bool HasHold => Boat.Current.HasHold;
        public static float DeckY => Boat.Current.DeckY;
        const float LevelSlackM = 0.4f;   // something this far under the deck's top, on the stair's last steps, still counts as up there

        // Aboard and under the deck: always false on an open boat.
        public static bool Below(Vector3 p) => HasHold && InFootprint(p) && p.y < DeckY - LevelSlackM;
        // Nothing but the stair joins the two: what is on one level neither reaches nor sees the other. Always true on an open boat.
        public static bool SameLevel(Vector3 a, Vector3 b) => !HasHold || Below(a) == Below(b);
        // A point on the highest deck at this height above it (the floor of an open boat).
        public static Vector3 OnTop(Vector3 p, float above) => new Vector3(p.x, DeckY + above, p.z);
        // How high water in the hull can stand: the rim, or the underside of the deck.
        public static float WaterCeiling => HasHold ? DeckY - BoatSpec.DeckThickness - 0.02f : Gunwale;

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
