using UnityEngine;
using UnityEngine.Rendering;

namespace Shipfaced.Game
{
    // The tavern room (tavern lobby, stage 1): a sealed interior 9 x 7 x 3.2 m whose floor centre is Origin, 60 m above the
    // boat and 20 m to one side (the sea is a plane that tilts about the world origin, so it never reaches up there), built
    // from code like the dinghy and switched off until a player goes ashore (Tavern).
    //   walls and openings: the door on the +z wall (centred, it does not open), a glowing window either side of it
    //   -x wall: the bar counter with a bottle shelf behind it        -z wall: the notice board, left of centre (NoticeBoard)
    //   +x, -z corner: the looks chest (LooksChest)                   tables along +x and in the -x, +z corner; barrels in corners
    //   four lanterns hang from the beams, each with a point light; the middle of the floor is left clear for 8 players
    // Every body is a primitive with its collider (none on the lanterns and windows); a Blender model hangs under it and the
    // primitive stops drawing. The floor, walls and ceiling cast shadows so the sun does not reach inside: with the art look
    // they draw nothing else (the tavern_shell model under the floor draws the room and casts no shadow of its own).
    public static class TavernBuilder
    {
        public static readonly Vector3 Origin = new Vector3(20f, 60f, 0f);    // floor centre, world space
        public const float HalfWidth = 4.5f, HalfDepth = 3.5f, Height = 3.2f; // x, z, y
        public const int Spots = 8;
        const float Wall = 0.3f;                 // thickness of the floor, walls and ceiling bodies, outside the interior
        const float ShellPlank = 0.04f;          // tavern_shell's base is this far below the floor's top (tavern.py FLOOR_T)
        const float CounterModelBack = 0.45f;    // tavern_counter's origin is this far behind the counter (tavern.py COUNTER_Y)
        const float LampRange = 7f, LampIntensity = 1.6f;
        static readonly Color LampColour = new Color(1f, 0.87f, 0.68f);

        // Arrival spots near the door: two rows of four just inside it, facing into the room, 0.7 m apart. Spot 0 is
        // nearest the door's middle; any index wraps onto the eight.
        static readonly float[] SpotX = { -0.35f, 0.35f, -1.05f, 1.05f };
        const float FrontRowZ = 2.75f, BackRowZ = 2.05f, SpotLift = 0.1f;

        public static Vector3 Spot(int index)
        {
            int i = ((index % Spots) + Spots) % Spots;
            return Origin + new Vector3(SpotX[i % 4], SpotLift, i < 4 ? FrontRowZ : BackRowZ);
        }

        // The notice board's middle (at shoulder height on the -z wall) and the middle of the top of the looks chest's lid.
        public static readonly Vector3 BoardCentre = Origin + new Vector3(-0.6f, 1.5f, -HalfDepth + 0.04f);
        public static readonly Vector3 ChestCentre = Origin + new Vector3(3.85f, 0.6f, -3.05f);
        static readonly Vector3 BoardSize = new Vector3(1.6f, 1.1f, 0.08f), ChestSize = new Vector3(0.9f, 0.6f, 0.6f);

        // The room's interior, world space.
        public static Bounds Inside => new Bounds(Origin + Vector3.up * (Height * 0.5f), new Vector3(2f * HalfWidth, Height, 2f * HalfDepth));

        static readonly Vector3[] TableAt = { new Vector3(3.3f, 0f, 1.3f), new Vector3(3.3f, 0f, -0.7f), new Vector3(-2.3f, 0f, 2.6f) };
        static readonly Vector3[] BarrelAt = { new Vector3(-4.05f, 0f, 2.95f), new Vector3(-3.35f, 0f, 3.05f), new Vector3(4.05f, 0f, 2.95f), new Vector3(-4.05f, 0f, -2.95f) };
        static readonly Vector3[] LanternAt = { new Vector3(-1.8f, 0f, -0.7f), new Vector3(1.8f, 0f, -0.7f), new Vector3(-1.8f, 0f, 0.7f), new Vector3(1.8f, 0f, 0.7f) };

        // Root "Tavern", every body and model under it, switched off.
        public static Transform Build()
        {
            var root = new GameObject("Tavern").transform;
            root.position = Origin;
            float w = HalfWidth, d = HalfDepth, h = Height, t = Wall;
            Material deck = Load("Deck"), rail = Load("Rail"), hull = Load("Hull"), crate = Load("Crate"), plank = Load("Plank");
            Material marker = Load("Marker"), sky = Load("Sky"), lamp = Load("Cloud");

            // The shell: shadow casters (drawn too in grey box), the model under the floor.
            var floor = Box("Floor", new Vector3(-w - t, -t, -d - t), new Vector3(w + t, 0f, d + t), deck, root);
            var casters = new[]
            {
                floor,
                Box("Ceiling", new Vector3(-w - t, h, -d - t), new Vector3(w + t, h + t, d + t), hull, root),
                Box("WallW", new Vector3(-w - t, -t, -d - t), new Vector3(-w, h + t, d + t), rail, root),
                Box("WallE", new Vector3(w, -t, -d - t), new Vector3(w + t, h + t, d + t), rail, root),
                Box("WallS", new Vector3(-w, -t, -d - t), new Vector3(w, h + t, -d), rail, root),
                Box("WallN", new Vector3(-w, -t, d), new Vector3(w, h + t, d + t), rail, root),
            };
            Transform shell = ArtLibrary.Attach("tavern_shell", floor.transform);
            bool modelled = shell != null;
            if (modelled)
            {
                shell.position = Origin + Vector3.down * ShellPlank;
                foreach (var r in shell.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            foreach (var c in casters) c.GetComponent<Renderer>().shadowCastingMode = modelled ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            Draw(Box("Door", new Vector3(-0.55f, 0f, d - 0.08f), new Vector3(0.55f, 2.1f, d), hull, root), !modelled);
            for (int s = -1; s <= 1; s += 2)
            {
                var pane = Box("Window" + (s < 0 ? "W" : "E"), new Vector3(s * 2.6f - 0.45f, 1.3f, d - 0.02f), new Vector3(s * 2.6f + 0.45f, 2.1f, d), sky, root);
                Object.Destroy(pane.GetComponent<Collider>());
                Draw(pane, !modelled);
            }

            // The bar: the counter along the -x wall facing into the room, the shelf against the wall behind it.
            var counter = Body("Counter", PrimitiveType.Cube, new Vector3(-3.25f, 0.55f, -0.2f), new Vector3(3.2f, 1.1f, 0.7f), 90f, crate, root, "tavern_counter");
            Transform counterModel = counter.transform.Find("Model");
            if (counterModel != null) counterModel.position = counter.transform.position + Vector3.down * 0.55f - counter.transform.forward * CounterModelBack;
            var shelf = Body("Shelf", PrimitiveType.Cube, new Vector3(-w + 0.15f, 1.7f, -0.2f), new Vector3(2.6f, 1f, 0.3f), 90f, rail, root, null);
            Draw(shelf, counterModel == null);

            for (int i = 0; i < TableAt.Length; i++)
                Body("Table" + i, PrimitiveType.Cylinder, TableAt[i] + Vector3.up * 0.375f, new Vector3(1f, 0.75f, 1f), 0f, deck, root, "tavern_table");
            for (int i = 0; i < BarrelAt.Length; i++)
                Body("Barrel" + i, PrimitiveType.Cylinder, BarrelAt[i] + Vector3.up * 0.45f, new Vector3(0.6f, 0.9f, 0.6f), 0f, rail, root, "tavern_barrel");

            // The board as a person uses it: knives, the clock and the use key (NoticeBoard), added once its model hangs under it.
            Body("Board", PrimitiveType.Cube, BoardCentre - Origin, BoardSize, 0f, plank, root, "tavern_board").AddComponent<NoticeBoard>();
            // The chest as a person uses it: the looks picker and the camera pulled back (LooksChest).
            Body("Chest", PrimitiveType.Cube, ChestCentre - Origin + Vector3.down * (ChestSize.y * 0.5f), ChestSize, 0f, marker, root, "tavern_chest").AddComponent<LooksChest>();

            // Lanterns hang from the beams (tavern.py BEAM_Y), the top of each 0.2 m under the ceiling; a light in the glass.
            for (int i = 0; i < LanternAt.Length; i++)
            {
                var lantern = Body("Lantern" + i, PrimitiveType.Cube, LanternAt[i] + Vector3.up * (h - 0.2f - 0.3f), new Vector3(0.26f, 0.6f, 0.26f), 0f, lamp, root, "tavern_lantern");
                Object.Destroy(lantern.GetComponent<Collider>());
                var glow = new GameObject("Light").AddComponent<Light>();
                glow.transform.SetParent(lantern.transform, false);
                glow.transform.position = lantern.transform.position + Vector3.down * 0.18f;
                glow.type = LightType.Point;
                glow.range = LampRange;
                glow.intensity = LampIntensity;
                glow.color = LampColour;
                glow.shadows = LightShadows.None;
            }

            root.gameObject.SetActive(false);
            return root;
        }

        static Material Load(string name) => Resources.Load<Material>("Mats/" + name);

        // A box from min to max in the room's frame (relative to Origin), with its collider.
        static GameObject Box(string name, Vector3 min, Vector3 max, Material mat, Transform parent)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = (min + max) * 0.5f;
            g.transform.localScale = max - min;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            return g;
        }

        // A furniture body: centre and real size in the room's frame, turned yaw degrees about y (its +z faces into the
        // room), with a box collider (also on a cylinder, which would otherwise get a capsule). Its model, if there is one,
        // hangs under it and the primitive stops drawing.
        static GameObject Body(string name, PrimitiveType shape, Vector3 centre, Vector3 size, float yaw, Material mat, Transform parent, string model)
        {
            var g = GameObject.CreatePrimitive(shape);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = centre;
            g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            bool cyl = shape == PrimitiveType.Cylinder;
            g.transform.localScale = cyl ? new Vector3(size.x, size.y * 0.5f, size.z) : size;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            if (cyl)
            {
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.AddComponent<BoxCollider>().size = new Vector3(1f, 2f, 1f);
            }
            if (ArtLibrary.Attach(model, g.transform) != null) g.GetComponent<Renderer>().enabled = false;
            return g;
        }

        static void Draw(GameObject g, bool on) => g.GetComponent<Renderer>().enabled = on;
    }
}
