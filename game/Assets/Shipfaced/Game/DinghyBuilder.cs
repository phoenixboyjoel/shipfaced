using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // The greybox dinghy in ship space: static, level, at the world origin, with ordinary colliders.
    // Floor top at y = 0, walls up to the gunwale, a red stripe inside at the bilge height of the point of no return,
    // and a ladder marker outside the port wall by LadderOutside. A HoleView at every hole site.
    // SpawnLoose puts the loose props on the floor: 3 crates, then 2 tape rolls, 1 paste tub, 3 bungs, 3 planks, 2 buckets and
    // the loaner harpoon.
    // AddNibblers puts the Nibbler crew beside them: 1 Nibbler, spawned by the host once it is hosting (Game/Nibbler.cs).
    public static class DinghyBuilder
    {
        public static float WallThickness => Dinghy.WallThickness;
        const float Bottom = -0.2f;   // underside of the floor; the calm sea (y = 0.25) stands above the floor top
        const float CapDepth = 0.05f;
        const float StripeHalfHeight = 0.025f;

        static Transform built;

        // Tears the hull down and builds it again for the boat now in use (Boat.Current).
        public static Transform Rebuild()
        {
            if (built != null) Object.Destroy(built.gameObject);
            return Build();
        }

        // Where a thing laid out for the dinghy lies on the boat in use: things along a side keep their distance from that
        // side, things in the middle spread with the beam, and everything spreads with the length.
        public static Vector3 Placed(Vector3 at)
        {
            float b = Dinghy.HalfBeam, l = Dinghy.HalfLength;
            float x = Mathf.Abs(at.x) > 0.75f ? Mathf.Sign(at.x) * (Mathf.Abs(at.x) + b - 1.5f) : at.x * b / 1.5f;
            return new Vector3(x, at.y, at.z * l / 3f);
        }

        // Every loose scene prop's spawn moves to its place on the boat in use (the next scene reset puts them there).
        public static void Relayout(PropSync props)
        {
            for (int i = 0; i < LooseProps.Length; i++) props.MoveSpawn(i, LooseAt(i));
            if (Keg.On) for (int k = 0; k < Keg.Mugs; k++) props.MoveSpawn(Keg.MugFirstId + k, MugPlace(k));
        }

        // Where loose prop i, and mug k, lie on the boat in use.
        static Vector3 LooseAt(int i) => Dinghy.HasHold ? HoldBuilder.LooseAt(i) : Placed(LooseProps[i].At);
        static Vector3 MugPlace(int k) => Dinghy.HasHold ? HoldBuilder.MugAt(k) : Placed(MugAt(k));

        // The mugs (Keg): in a row aft of the keg, clear of the hole sites. A small drum, drawn as the tavern's tankard.
        static Vector3 MugAt(int k) => new Vector3(-0.45f + 0.25f * k, 0.09f, 1.8f);
        static Loose MugLoose(int k) => new Loose { Name = "Mug", Shape = PrimitiveType.Cylinder, Size = new Vector3(0.14f, 0.16f, 0.14f), Mass = 0.4f, Mat = "Plank",
            Model = "tavern_tankard_a", Own = true, Mug = true, At = MugPlace(k), Fixed = true };
        // A fresh body for mug k at its place on deck, or null for no such mug; not registered.
        public static Rigidbody MakeMug(int k, PhysicsMaterial material) => Keg.On && k >= 0 && k < Keg.Mugs ? Make(MugLoose(k), "Mug" + k, material) : null;

        public static Transform Build()
        {
            var root = new GameObject("Dinghy").transform;
            built = root;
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
            float sy = HullModel.LineAt * Dinghy.BilgeFullHeight, lo = sy - StripeHalfHeight, hi = sy + StripeHalfHeight;
            float ib = b - w, il = l - w, t = 0.01f;
            Box("StripePort", new Vector3(-ib, lo, -il), new Vector3(-ib + t, hi, il), stripe, root, false);
            Box("StripeStarboard", new Vector3(ib - t, lo, -il), new Vector3(ib, hi, il), stripe, root, false);
            Box("StripeBow", new Vector3(-ib, lo, il - t), new Vector3(ib, hi, il), stripe, root, false);
            Box("StripeStern", new Vector3(-ib, lo, -il), new Vector3(ib, hi, -il + t), stripe, root, false);

            // Ladder marker on the outside of the port wall, where a swimmer climbs back (LadderOutside -> LadderTop).
            float lz = Dinghy.LadderOutside.z;
            Box("Ladder", new Vector3(-b - 0.08f, -0.6f, lz - 0.25f), new Vector3(-b, g + 0.05f, lz + 0.25f), marker, root, false);

            if (Dinghy.HasHold) HoldBuilder.Fit(root);

            for (int i = 0; i < Dinghy.HoleSites.Length; i++)
            {
                var view = new GameObject("HoleView" + i);
                view.transform.SetParent(root, false);
                view.AddComponent<HoleView>().Site = i;
            }
            return root;
        }

        // ---- loose props ---------------------------------------------------------------------

        // Fit: a model drawn in its own materials, scaled evenly by FitScale, standing on the body's base (its pivot is at
        // its base centre); otherwise drawn at real size in the palette, centred on the body.
        struct Loose { public bool Fixed; public string Name; public PrimitiveType Shape; public Vector3 Size; public float Mass; public string Mat; public ToolKind Tool; public Vector3 At; public bool Bail; public string Model; public GadgetKind Gadget; public bool Fit; public bool Own; public bool Mug; }

        // The cargo is drawn as the tavern's barrel A (at "review", not approved), 0.62 x 0.9 x 0.62 m with its pivot at the
        // base (tools/blender/models.json, bounds_m): its height sets the one even scale that keeps all of it inside the
        // 0.6 m body, so it is drawn 0.6 m tall and about 0.41 m across. The body stays the 0.6 m crate.
        const string CargoModel = "tavern_barrel_a";
        const float CargoModelHeightM = 0.9f, CargoBodyM = 0.6f;
        internal const float FitScale = CargoBodyM / CargoModelHeightM;

        // Kept clear of the hole sites, the spawn point, the ladder top and the middle of the floor. Each shape and colour
        // differs: a crate is a 0.6 m box (drawn as a barrel with art), a tape roll a flat silver disc, a paste tub a cream
        // drum, a bung a small red stub, a plank a long pale board, a bucket a green drum with a blue disc on top when it
        // holds water.
        static readonly Loose[] LooseProps =
        {
            new Loose { Name = "Crate", Shape = PrimitiveType.Cube, Size = new Vector3(0.6f, 0.6f, 0.6f), Mass = 12f, Mat = "Crate", Model = CargoModel, Fit = true, At = new Vector3(-0.5f, 0.3f, 2.3f) },
            new Loose { Name = "Crate", Shape = PrimitiveType.Cube, Size = new Vector3(0.6f, 0.6f, 0.6f), Mass = 12f, Mat = "Crate", Model = CargoModel, Fit = true, At = new Vector3(0.5f, 0.3f, 2.3f) },
            new Loose { Name = "Crate", Shape = PrimitiveType.Cube, Size = new Vector3(0.6f, 0.6f, 0.6f), Mass = 12f, Mat = "Crate", Model = CargoModel, Fit = true, At = new Vector3(0.9f, 0.3f, 1.6f) },
            new Loose { Name = "TapeRoll", Shape = PrimitiveType.Cylinder, Size = new Vector3(0.24f, 0.1f, 0.24f), Mass = 0.5f, Mat = "Tape", Tool = ToolKind.TapeRoll, At = new Vector3(-1.15f, 0.07f, -1.75f) },
            new Loose { Name = "TapeRoll", Shape = PrimitiveType.Cylinder, Size = new Vector3(0.24f, 0.1f, 0.24f), Mass = 0.5f, Mat = "Tape", Tool = ToolKind.TapeRoll, At = new Vector3(-1.15f, 0.07f, -1.45f) },
            new Loose { Name = "PasteTub", Shape = PrimitiveType.Cylinder, Size = new Vector3(0.26f, 0.2f, 0.26f), Mass = 1.5f, Mat = "Paste", Tool = ToolKind.PasteTub, At = new Vector3(-1.15f, 0.12f, -1.1f) },
            new Loose { Name = "Bung", Shape = PrimitiveType.Cylinder, Size = new Vector3(0.14f, 0.14f, 0.14f), Mass = 0.3f, Mat = "Bung", Tool = ToolKind.Bung, At = new Vector3(-1.15f, 0.09f, 0.0f) },
            new Loose { Name = "Bung", Shape = PrimitiveType.Cylinder, Size = new Vector3(0.14f, 0.14f, 0.14f), Mass = 0.3f, Mat = "Bung", Tool = ToolKind.Bung, At = new Vector3(-1.15f, 0.09f, 0.3f) },
            new Loose { Name = "Bung", Shape = PrimitiveType.Cylinder, Size = new Vector3(0.14f, 0.14f, 0.14f), Mass = 0.3f, Mat = "Bung", Tool = ToolKind.Bung, At = new Vector3(-1.15f, 0.09f, 0.6f) },
            new Loose { Name = "Plank", Shape = PrimitiveType.Cube, Size = new Vector3(0.25f, 0.05f, 1.1f), Mass = 4f, Mat = "Plank", Tool = ToolKind.Plank, At = new Vector3(1.15f, 0.045f, -2.25f) },
            new Loose { Name = "Plank", Shape = PrimitiveType.Cube, Size = new Vector3(0.25f, 0.05f, 1.1f), Mass = 4f, Mat = "Plank", Tool = ToolKind.Plank, At = new Vector3(0.85f, 0.045f, -2.25f) },
            new Loose { Name = "Plank", Shape = PrimitiveType.Cube, Size = new Vector3(0.25f, 0.05f, 1.1f), Mass = 4f, Mat = "Plank", Tool = ToolKind.Plank, At = new Vector3(0.55f, 0.045f, -2.25f) },
            new Loose { Name = "Bucket", Shape = PrimitiveType.Cylinder, Size = new Vector3(0.3f, 0.25f, 0.3f), Mass = 0.8f, Mat = "Bucket", Model = "bucket", Bail = true, At = new Vector3(1.05f, 0.14f, -0.2f) },
            new Loose { Name = "Bucket", Shape = PrimitiveType.Cylinder, Size = new Vector3(0.3f, 0.25f, 0.3f), Mass = 0.8f, Mat = "Bucket", Model = "bucket", Bail = true, At = new Vector3(1.05f, 0.14f, 0.3f) },
            // The loaner harpoon (HarpoonIndex): a teal pole with a grey point at its bow end, lying along the starboard wall
            // beside the plank row, clear of the planks, the hole sites and every spot a scenario stands a player.
            new Loose { Name = "Harpoon", Shape = PrimitiveType.Cube, Size = new Vector3(0.07f, 0.07f, 1.3f), Mass = 2f, Mat = "Harpoon", Gadget = GadgetKind.Harpoon, At = new Vector3(1.33f, 0.04f, -2.2f) },
        };

        // Spare things the shop sells (Shop): not on deck unless bought, built on every window at cast-off with ids from
        // SpareFirstId (index k has id SpareFirstId + k). Placed beside their own kind, clear of what is there already.
        static readonly Loose[] Spares =
        {
            new Loose { Name = "SpareTape", Shape = PrimitiveType.Cylinder, Size = new Vector3(0.24f, 0.1f, 0.24f), Mass = 0.5f, Mat = "Tape", Tool = ToolKind.TapeRoll, At = new Vector3(-1.15f, 0.07f, -2.05f) },
            new Loose { Name = "SparePaste", Shape = PrimitiveType.Cylinder, Size = new Vector3(0.26f, 0.2f, 0.26f), Mass = 1.5f, Mat = "Paste", Tool = ToolKind.PasteTub, At = new Vector3(-1.15f, 0.12f, -0.75f) },
            new Loose { Name = "SpareBucket", Shape = PrimitiveType.Cylinder, Size = new Vector3(0.3f, 0.25f, 0.3f), Mass = 0.8f, Mat = "Bucket", Model = "bucket", Bail = true, At = new Vector3(1.05f, 0.14f, 0.8f) },
            new Loose { Name = "SpareBungA", Shape = PrimitiveType.Cylinder, Size = new Vector3(0.14f, 0.14f, 0.14f), Mass = 0.3f, Mat = "Bung", Tool = ToolKind.Bung, At = new Vector3(-1.15f, 0.09f, 0.9f) },
            new Loose { Name = "SpareBungB", Shape = PrimitiveType.Cylinder, Size = new Vector3(0.14f, 0.14f, 0.14f), Mass = 0.3f, Mat = "Bung", Tool = ToolKind.Bung, At = new Vector3(-1.15f, 0.09f, 1.2f) },
            new Loose { Name = "SpareHarpoon", Shape = PrimitiveType.Cube, Size = new Vector3(0.07f, 0.07f, 1.3f), Mass = 2f, Mat = "Harpoon", Gadget = GadgetKind.Harpoon, At = new Vector3(1.33f, 0.04f, -0.75f) },
        };
        public const int SpareFirstId = 500;
        public static int SpareCount => Spares.Length;
        // A fresh body for spare k at its place on deck; not registered.
        public static Rigidbody MakeSpare(int k, PhysicsMaterial material) => Make(Spares[k], Spares[k].Name, material);

        // More tools aboard a bigger boat, at fixed places on its own deck (not the dinghy's layout stretched). Ids from
        // ExtraFirstId; scene props like the first fifteen, so a reset brings them back. SyncExtras puts the boat in use's
        // extras aboard on every window and takes the last boat's off.
        static readonly Loose[] SloopExtras =
        {
            new Loose { Name = "ExtraTape", Shape = PrimitiveType.Cylinder, Size = new Vector3(0.24f, 0.1f, 0.24f), Mass = 0.5f, Mat = "Tape", Tool = ToolKind.TapeRoll, At = new Vector3(-1.85f, 0.07f, 2.3f), Fixed = true },
            new Loose { Name = "ExtraTape", Shape = PrimitiveType.Cylinder, Size = new Vector3(0.24f, 0.1f, 0.24f), Mass = 0.5f, Mat = "Tape", Tool = ToolKind.TapeRoll, At = new Vector3(-1.85f, 0.07f, 2.65f), Fixed = true },
            new Loose { Name = "ExtraPaste", Shape = PrimitiveType.Cylinder, Size = new Vector3(0.26f, 0.2f, 0.26f), Mass = 1.5f, Mat = "Paste", Tool = ToolKind.PasteTub, At = new Vector3(-1.85f, 0.12f, 3.05f), Fixed = true },
            new Loose { Name = "ExtraBung", Shape = PrimitiveType.Cylinder, Size = new Vector3(0.14f, 0.14f, 0.14f), Mass = 0.3f, Mat = "Bung", Tool = ToolKind.Bung, At = new Vector3(-1.85f, 0.09f, 3.45f), Fixed = true },
            new Loose { Name = "ExtraBung", Shape = PrimitiveType.Cylinder, Size = new Vector3(0.14f, 0.14f, 0.14f), Mass = 0.3f, Mat = "Bung", Tool = ToolKind.Bung, At = new Vector3(-1.5f, 0.09f, 3.45f), Fixed = true },
            new Loose { Name = "ExtraBucket", Shape = PrimitiveType.Cylinder, Size = new Vector3(0.3f, 0.25f, 0.3f), Mass = 0.8f, Mat = "Bucket", Model = "bucket", Bail = true, At = new Vector3(1.75f, 0.14f, 2.0f), Fixed = true },
            new Loose { Name = "ExtraPlank", Shape = PrimitiveType.Cube, Size = new Vector3(0.25f, 0.05f, 1.1f), Mass = 4f, Mat = "Plank", Tool = ToolKind.Plank, At = new Vector3(1.2f, 0.045f, -3.4f), Fixed = true },
        };
        public const int ExtraFirstId = 600, ExtraMax = 32;
        static Loose[] brigExtras;
        static Loose[] ExtrasNow => Boat.Current == Boats.Sloop ? SloopExtras : Dinghy.HasHold ? brigExtras ??= BrigExtras() : System.Array.Empty<Loose>();

        // The brig's are the sloop's own kinds of thing at places of their own (HoldBuilder.Extras; no tool: a bucket).
        static Loose[] BrigExtras()
        {
            var list = new Loose[HoldBuilder.Extras.Length];
            for (int i = 0; i < list.Length; i++)
            {
                var (tool, at) = HoldBuilder.Extras[i];
                list[i] = System.Array.Find(SloopExtras, x => x.Tool == tool);
                list[i].At = at;
            }
            return list;
        }

        public static int ExtraCount => ExtrasNow.Length;
        // A fresh body for the boat in use's extra k, or null if it has none; not registered.
        public static Rigidbody MakeExtra(int k, PhysicsMaterial material) => k >= 0 && k < ExtrasNow.Length ? Make(ExtrasNow[k], ExtrasNow[k].Name + k, material) : null;

        public static void SyncExtras(PropSync props, PhysicsMaterial material, bool simulated)
        {
            for (int id = ExtraFirstId; id < ExtraFirstId + ExtraMax; id++)
            {
                props.ForgetScene(id);
                NetProp old = props.ById(id);
                if (old == null) continue;
                GameObject g = old.gameObject;
                props.Unregister(old);
                Object.Destroy(g);
            }
            for (int k = 0; k < ExtrasNow.Length; k++)
            {
                Rigidbody rb = MakeExtra(k, material);
                rb.isKinematic = !simulated;
                if (props.RegisterScene(rb, ExtraFirstId + k) == null) Object.Destroy(rb.gameObject);
            }
        }

        // Registers every loose prop with PropSync in a fixed order (prop ids must match in every window): crates first.
        // Adds each to spawned and its start position to spawns.
        public static void SpawnLoose(PropSync props, PhysicsMaterial material, List<NetProp> spawned, List<Vector3> spawns)
        {
            for (int i = 0; i < LooseProps.Length; i++)
            {
                spawned.Add(props.Register(MakeLoose(i, material)));
                spawns.Add(LooseAt(i));
            }
        }

        public static int LooseCount => LooseProps.Length;

        public const int CargoCount = 3;               // loose props 0 .. CargoCount - 1 are the cargo barrels
        // Whether the prop id is one of the cargo barrels (a swig request names one; checked before anything is indexed by it).
        public static bool IsCargo(int propId) => propId >= 0 && propId < CargoCount;

        // The loaner harpoon: the last loose prop, appended after the original fourteen so their ids are unchanged.
        public const int HarpoonIndex = 14;

        // The model loose prop i is drawn with when art is on, or null if it has none yet (scenarios).
        internal static string LooseModel(int i) => LooseProps[i].Model;
        internal static Vector3 LooseSize(int i) => LooseProps[i].Size;
        internal static bool LooseIsCylinder(int i) => LooseProps[i].Shape == PrimitiveType.Cylinder;
        // Whether loose prop i's model is drawn in its own materials at FitScale (the cargo barrels).
        internal static bool LooseFits(int i) => LooseProps[i].Fit;

        // A fresh body for loose prop i (in SpawnLoose's order) at its spawn, with its ToolItem or Bucket; not registered.
        // PropSync.Rebuild uses it to bring back a used-up tool.
        public static Rigidbody MakeLoose(int i, PhysicsMaterial material)
        {
            var l = LooseProps[i];
            int k = 0;
            for (int j = 0; j < i; j++) if (LooseProps[j].Name == l.Name) k++;
            // With the keg, only cargo prop 0 is a barrel (it gets a tap); the other two are drawn as plain crates.
            if (Keg.On && IsCargo(i) && i != Keg.KegProp) { l.Model = "tavern_crate"; l.Fit = false; l.Own = true; }
            l.At = LooseAt(i);
            l.Fixed = true;
            Rigidbody rb = Make(l, l.Name + k, material);
            if (Keg.On && i == Keg.KegProp) AddTap(rb.transform);
            return rb;
        }

        static Rigidbody Make(Loose l, string name, PhysicsMaterial material)
        {
            var g = GameObject.CreatePrimitive(l.Shape);
            g.name = name;
            g.transform.position = l.Fixed ? l.At : Placed(l.At);
            // Size is the real extent; the cylinder primitive is 2 units tall.
            g.transform.localScale = l.Shape == PrimitiveType.Cylinder ? new Vector3(l.Size.x, l.Size.y * 0.5f, l.Size.z) : l.Size;
            g.GetComponent<Renderer>().sharedMaterial = Load(l.Mat);
            if (l.Shape == PrimitiveType.Cylinder)
            {
                // The cylinder primitive's capsule collider turns a flat disc into a ball; a box sits flat.
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.AddComponent<BoxCollider>().size = new Vector3(1f, 2f, 1f);
            }
            g.GetComponent<Collider>().sharedMaterial = material;
            // A model, where there is one, hangs under the body (at real size, or fitted) and the primitive stops drawing.
            // The body itself (name, scale, collider) is the same either way.
            Transform model = ArtLibrary.Attach(l.Model, g.transform, ownMaterials: l.Fit || l.Own);
            if (model != null)
            {
                g.GetComponent<Renderer>().enabled = false;
                // A tavern model's pivot is at its base: down to the base of the body (a cylinder primitive is 2 tall).
                if (l.Own) model.localPosition = Vector3.down * (l.Shape == PrimitiveType.Cylinder ? 1f : 0.5f);
                if (l.Fit)
                {
                    model.localScale *= FitScale;
                    model.localPosition = Vector3.down * 0.5f;   // the base of the unit cube the body is scaled from
                }
            }
            var rb = g.AddComponent<Rigidbody>();
            rb.mass = l.Mass;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 0.6f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            if (l.Tool != ToolKind.None)
            {
                var item = g.AddComponent<ToolItem>();
                item.Kind = l.Tool;
                item.UsesLeft = ToolRules.StartingUses(l.Tool);
            }
            if (l.Bail)
            {
                g.AddComponent<Bucket>();
                g.AddComponent<BucketView>();
            }
            if (l.Mug) g.AddComponent<Mug>();
            if (l.Gadget != GadgetKind.None)
            {
                g.AddComponent<GadgetItem>().Kind = l.Gadget;
                AddPoint(g.transform, l.Size);
            }
            return rb;
        }

        // The keg's tap: a grey spout and a red handle low on its aft face, drawn only.
        static void AddTap(Transform keg)
        {
            void Part(string name, Vector3 at, Vector3 size, string mat)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.name = name;
                Object.DestroyImmediate(p.GetComponent<Collider>());
                p.transform.SetParent(keg, false);
                p.transform.localPosition = at;
                p.transform.localScale = size;
                p.GetComponent<Renderer>().sharedMaterial = Load(mat);
            }
            // In the body's own units (a 0.6 m cube scaled from 1): the barrel drawn inside it is about 0.41 m across.
            Part("Tap", new Vector3(0f, -0.2f, -0.42f), new Vector3(0.1f, 0.1f, 0.3f), "Tool");
            Part("TapHandle", new Vector3(0f, -0.08f, -0.5f), new Vector3(0.06f, 0.18f, 0.06f), "Bung");
        }

        // A gadget's point: a small grey block at the +z end of the pole, drawn only (no collider), the same with art and in
        // grey box.
        static void AddPoint(Transform pole, Vector3 size)
        {
            const float Across = 0.12f, Long = 0.18f;
            var point = GameObject.CreatePrimitive(PrimitiveType.Cube);
            point.name = "Point";
            Object.DestroyImmediate(point.GetComponent<Collider>());
            point.transform.SetParent(pole, false);
            point.transform.localPosition = new Vector3(0f, 0f, 0.5f + Long * 0.5f / size.z);
            point.transform.localScale = new Vector3(Across / size.x, Across / size.y, Long / size.z);
            point.GetComponent<Renderer>().sharedMaterial = Load("Tool");
        }

        // The Nibbler crew on the Net object: one Nibbler for now, hidden beside a crate. The host spawns it when it starts
        // hosting and respawns it after every hull reset; the other windows create theirs from the host's roster. The players
        // and the vitals are whom a Nibbler lunges at and bites.
        public static NibblerCrew AddNibblers(GameObject net, PropSync props, FloaterSync floaters, FixSync fixes, PhysicsMaterial material, List<NetProp> loose,
            PlayerSync players, CrewVitals vitals)
        {
            var crew = net.AddComponent<NibblerCrew>();
            crew.Session = net.GetComponent<NetSession>();
            crew.Props = props;
            crew.Floaters = floaters;
            crew.Fixes = fixes;
            crew.Material = material;
            crew.Crates = loose;
            crew.Players = players;
            crew.Vitals = vitals;
            crew.InitialCount = 1;
            return crew;   // Boot sets PropSync.GrabAllowed once the crew and the vitals both exist (a dazed or angry Nibbler: no)
        }

        // The salvage crates on the Net object: the host puts them in the sea from a seeded schedule while sailing and removes
        // them astern or on a reset; the other windows create theirs from the host's roster (Game/SalvageCrew.cs).
        public static SalvageCrew AddSalvage(GameObject net, PropSync props, FloaterSync floaters, PlayerSync players, PhysicsMaterial material)
        {
            var salvage = net.AddComponent<SalvageCrew>();
            salvage.Session = net.GetComponent<NetSession>();
            salvage.Props = props;
            salvage.Floaters = floaters;
            salvage.Players = players;
            salvage.Material = material;
            return salvage;
        }

        // The arm on the Net object: the host starts its visits and applies its landings; every window keeps its arms from the
        // host's messages and works their phases out from the sea clock (Game/ArmCrew.cs).
        public static CrewVitals AddVitals(GameObject net, PropSync props, PlayerSync players)
        {
            var vitals = net.AddComponent<CrewVitals>();
            vitals.Session = net.GetComponent<NetSession>();
            vitals.Props = props;
            vitals.Players = players;
            return vitals;
        }

        public static ArmCrew AddArms(GameObject net, PropSync props, PlayerSync players)
        {
            var arms = net.AddComponent<ArmCrew>();
            arms.Session = net.GetComponent<NetSession>();
            arms.Props = props;
            arms.Players = players;
            return arms;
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
