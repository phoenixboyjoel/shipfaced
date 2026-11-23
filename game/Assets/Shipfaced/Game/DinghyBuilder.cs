using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // The greybox dinghy in ship space: static, level, at the world origin, with ordinary colliders.
    // Floor top at y = 0, walls up to the gunwale, a red stripe inside at the bilge height of the point of no return,
    // and a ladder marker outside the port wall by LadderOutside.
    public static class DinghyBuilder
    {
        public const float WallThickness = 0.1f;
        const float Bottom = -0.2f;   // underside of the floor; the calm sea (y = 0.25) stands above the floor top
        const float CapDepth = 0.05f;
        const float StripeHalfHeight = 0.025f;

        public static Transform Build()
        {
            var root = new GameObject("Dinghy").transform;
            Material deck = Load("Deck"), hull = Load("Hull"), rail = Load("Rail"), stripe = Load("Stripe"), marker = Load("Marker");
            float b = Dinghy.HalfBeam, l = Dinghy.HalfLength, g = Dinghy.Gunwale, w = WallThickness, top = g - CapDepth;

            Box("Floor", new Vector3(-b, Bottom, -l), new Vector3(b, 0f, l), deck, root, true);
            Box("WallPort", new Vector3(-b, Bottom, -l), new Vector3(-b + w, top, l), hull, root, true);
            Box("WallStarboard", new Vector3(b - w, Bottom, -l), new Vector3(b, top, l), hull, root, true);
            Box("WallBow", new Vector3(-b + w, Bottom, l - w), new Vector3(b - w, top, l), hull, root, true);
            Box("WallStern", new Vector3(-b + w, Bottom, -l), new Vector3(b - w, top, -l + w), hull, root, true);

            // Gunwale cap, so the top edge reads clearly.
            Box("GunwalePort", new Vector3(-b, top, -l), new Vector3(-b + w, g, l), rail, root, true);
            Box("GunwaleStarboard", new Vector3(b - w, top, -l), new Vector3(b, g, l), rail, root, true);
            Box("GunwaleBow", new Vector3(-b + w, top, l - w), new Vector3(b - w, g, l), rail, root, true);
            Box("GunwaleStern", new Vector3(-b + w, top, -l), new Vector3(b - w, g, -l + w), rail, root, true);

            // The point of no return: bilge height at 70% flooded, painted on the inside of the walls.
            float sy = HullModel.LineAt * OceanRig.BilgeFullHeight, lo = sy - StripeHalfHeight, hi = sy + StripeHalfHeight;
            float ib = b - w, il = l - w, t = 0.01f;
            Box("StripePort", new Vector3(-ib, lo, -il), new Vector3(-ib + t, hi, il), stripe, root, false);
            Box("StripeStarboard", new Vector3(ib - t, lo, -il), new Vector3(ib, hi, il), stripe, root, false);
            Box("StripeBow", new Vector3(-ib, lo, il - t), new Vector3(ib, hi, il), stripe, root, false);
            Box("StripeStern", new Vector3(-ib, lo, -il), new Vector3(ib, hi, -il + t), stripe, root, false);

            // Ladder marker on the outside of the port wall, where a swimmer climbs back (LadderOutside -> LadderTop).
            float lz = Dinghy.LadderOutside.z;
            Box("Ladder", new Vector3(-b - 0.08f, -0.6f, lz - 0.25f), new Vector3(-b, g + 0.05f, lz + 0.25f), marker, root, false);
            return root;
        }

        static Material Load(string name) => Resources.Load<Material>("Mats/" + name);

        static GameObject Box(string name, Vector3 min, Vector3 max, Material mat, Transform parent, bool collider)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = (min + max) * 0.5f;
            g.transform.localScale = max - min;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.Destroy(g.GetComponent<Collider>());
            return g;
        }
    }
}
