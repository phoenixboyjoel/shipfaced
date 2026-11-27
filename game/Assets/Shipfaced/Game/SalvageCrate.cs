using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // A salvage crate's body, built in code in every window: a cube the size and weight of the cargo crates on deck, with the
    // loose props' rigidbody settings (DinghyBuilder.MakeLoose), registered with PropSync under the host's id. It is told apart
    // from the cargo crates by colour alone: in grey box the Salvage material (red); with art the cargo crate's model with its
    // three wood swatches moved to reds (crate -> stripe, crate_light -> alarm, crate_dark -> bung). A client builds it
    // kinematic; the host's FloaterSync puts it in the sea.
    internal static class SalvageCrate
    {
        // Palette swatches (tools/blender/sf_kit/palette.py INDEX): the crate's woods, and the reds they become.
        const int CrateWood = 3, CrateDark = 4, CrateLight = 33;
        const int Stripe = 31, Bung = 12, Alarm = 23;

        static Material greybox;

        internal static NetProp Create(PropSync props, PhysicsMaterial material, int id, Vector3 at, bool simulated)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = "Salvage" + id;
            g.transform.position = at;
            g.transform.localScale = Vector3.one * SalvageRules.CrateSizeM;
            if (greybox == null) greybox = Resources.Load<Material>("Mats/Salvage");
            g.GetComponent<Renderer>().sharedMaterial = greybox;
            g.GetComponent<Collider>().sharedMaterial = material;
            Transform model = ArtLibrary.Attach("crate", g.transform);
            if (model != null)
            {
                g.GetComponent<Renderer>().enabled = false;
                foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    Mesh m = PaletteSwap.Recoloured(f.sharedMesh, CrateWood, Stripe);
                    m = PaletteSwap.Recoloured(m, CrateLight, Alarm);
                    f.sharedMesh = PaletteSwap.Recoloured(m, CrateDark, Bung);
                }
            }
            var rb = g.AddComponent<Rigidbody>();
            rb.mass = SalvageRules.CrateMassKg;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 0.6f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.isKinematic = !simulated;
            NetProp p = props.Register(rb, id);
            if (p == null) { Object.Destroy(g); return null; }
            return p;
        }
    }
}
