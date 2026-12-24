using UnityEngine;

namespace Shipfaced.Sim
{
    // The way on foot between two places on a boat with a hold: round the hatch on the deck, round the stair below, and by the
    // stair (or a jump down the hatch) from one to the other. On an open boat it is always straight there.
    public static class HoldRoute
    {
        const float SideM = 0.6f;      // how far outside the hatch's edge the way round it runs
        const float ClearM = 0.35f;    // a body's half width
        const float ReachedM = 0.35f;

        static BoatSpec B => Boat.Current;

        // Just aft of the hatch, where the stair comes up; just forward of the stair's foot, on the floor.
        public static Vector3 StairTop => new Vector3(0f, B.DeckY, B.HatchAftZ - 0.5f);
        public static Vector3 StairFoot => new Vector3(0f, 0f, B.StairFootZ + 0.5f);

        // Feet on the stair: over it and off the floor, its last step (level with the deck) included.
        public static bool OnStair(Vector3 feet) =>
            B.HasHold && Mathf.Abs(feet.x) <= B.HatchHalfX && feet.z > B.HatchAftZ - 0.1f && feet.z < B.StairFootZ + 0.1f && feet.y > 0.15f
            && feet.y < B.DeckY + (feet.z < B.HatchAftZ + 0.5f ? 0.05f : -0.05f);

        // Where to head now, from these feet, to end up at `to`. jump: down the hatch rather than by the stair.
        public static Vector3 Next(Vector3 from, Vector3 to, bool jump = false)
        {
            if (!B.HasHold) return to;
            bool toBelow = Dinghy.Below(to);
            if (OnStair(from)) return toBelow ? StairFoot : StairTop;
            if (!Dinghy.Below(from))
            {
                if (!toBelow) return Round(from, to, B.HatchAftZ - ClearM, B.HatchForwardZ + ClearM);
                if (jump) return new Vector3(0f, B.DeckY, Mathf.Clamp(from.z, B.HatchAftZ + 0.6f, B.HatchForwardZ - 0.4f));
                if (Mathf.Abs(from.x) < 0.3f && from.z <= B.HatchAftZ + 0.1f) return StairFoot;
                return Round(from, StairTop, B.HatchAftZ - ClearM, B.HatchForwardZ + ClearM);
            }
            if (toBelow) return Round(from, to, B.HatchAftZ - ClearM, B.StairFootZ + ClearM);
            // Square onto the stair before climbing, or a body catches its side.
            if (Mathf.Abs(from.x) < 0.3f && from.z >= B.StairFootZ - 0.35f) return StairTop;
            return Round(from, StairFoot, B.HatchAftZ - ClearM, B.StairFootZ + ClearM);
        }

        // Straight there, or by the nearer side of the thing in the middle that spans aft..forward.
        static Vector3 Round(Vector3 from, Vector3 to, float aft, float forward)
        {
            float half = B.HatchHalfX + ClearM;
            if (!Crosses(from, to, half, aft, forward)) return to;
            float x = B.HatchHalfX + SideM, low = aft - 0.05f, high = forward + 0.05f;
            float side = from.x < 0f || (from.x == 0f && to.x < 0f) ? -1f : 1f;
            if (from.z > aft && from.z < forward)
            {
                // Abeam of it: out to the side first, then along to whichever end is the shorter way.
                if (Mathf.Abs(from.x) < half - 0.02f) return new Vector3(side * x, from.y, from.z);
                bool byLow = Mathf.Abs(from.z - low) + Mathf.Abs(to.z - low) < Mathf.Abs(from.z - high) + Mathf.Abs(to.z - high);
                return new Vector3(side * x, from.y, byLow ? low : high);
            }
            float here = from.z >= forward ? high : low, there = from.z >= forward ? low : high;
            bool abeam = to.z > aft && to.z < forward;
            if (abeam) side = to.x < 0f ? -1f : 1f;
            // To the corner on this end; once out there, along the side.
            if (from.x * side < x - ReachedM) return new Vector3(side * x, from.y, here);
            return new Vector3(side * x, from.y, abeam ? to.z : there);
        }

        // Whether the straight line between them passes over the box |x| < half, aft < z < forward (sampled: it is a few metres).
        static bool Crosses(Vector3 a, Vector3 b, float half, float aft, float forward)
        {
            const int Steps = 24;
            for (int i = 0; i <= Steps; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, i / (float)Steps);
                if (Mathf.Abs(p.x) < half - 0.02f && p.z > aft + 0.02f && p.z < forward - 0.02f) return true;
            }
            return false;
        }
    }
}
