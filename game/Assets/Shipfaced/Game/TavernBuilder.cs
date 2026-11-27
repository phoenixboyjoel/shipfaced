using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shipfaced.Game
{
    // The tavern room (tavern lobby, stage 1): a sealed interior 14 x 10 x 3.6 m whose floor centre is Origin, 60 m above the
    // boat and 20 m to one side (the sea is a plane that tilts about the world origin, so it never reaches up there), built
    // from code like the dinghy and switched off until a player goes ashore (Tavern).
    //   +z wall: the door (centred, it does not open), a night window either side of it; the eight spots just inside it
    //   -x wall: the bar counter with a bottle shelf behind it        -z wall: the notice board, left of centre (NoticeBoard)
    //   -x, -z corner (the bar's end of the room): the looks chest (LooksChest)
    //   eight lanterns hang from the two inner beams, each with a point light (with art, strong and casting shadows; in grey
    //   box, the room's earlier soft light without shadows); the middle of the floor is left clear. It is night: the
    //   lanterns light the room over a warm fill (SceneLook).
    // Every body is a primitive with its collider (none on the lanterns and windows); a Blender model hangs under it and the
    // primitive stops drawing. The floor, walls and ceiling bodies stand outside the interior planes. In grey box they are
    // the room, drawn and casting shadows so the sun does not reach inside. With the art look they only collide: the
    // tavern_shell model under the floor draws the room in its own painted materials and casts no shadow of its own, and
    // shadow-only sun blockers stand SunBlockerGap further out (SunBlockers). The shell's posts stand up to 0.2 m into the
    // room; nothing collides with them, and the spots, stand points, chest and board are placed clear of them (tavern.py).
    public static class TavernBuilder
    {
        public static readonly Vector3 Origin = new Vector3(20f, 60f, 0f);    // floor centre, world space
        public const float HalfWidth = 7f, HalfDepth = 5f, Height = 3.6f;     // x, z, y (tavern.py HW, HD, H)
        public const int Spots = 8;
        const float Wall = 0.3f;                 // thickness of the floor, walls and ceiling bodies, outside the interior
        const float ShellPlank = 0.04f;          // tavern_shell's base is this far below the floor's top (tavern.py FLOOR_T)
        const float CounterModelBack = 0.45f;    // tavern_counter's origin is this far behind the counter (tavern.py COUNTER_Y)
        // With art the lanterns light the room at night. The first ShadowLanterns of the eight cast soft shadows, as many as
        // hold 60 frames a second (the shadow switch itself is project-wide: Editor/BuildTools.cs). Tuned against concept B
        // (docs/art/review/direction-b/concept-room-a-vs-b.jpg): strong enough that the floor under a lantern reads as warm
        // mid-brown, reaching the walls 5 m off, a warm white rather than orange (the timber and plaster bring the orange).
        // These numbers are for the toned art look; in grey box (no tonemapping, flat fill) they clip the floor.
        const float LampRange = 8f, LampIntensity = 7.5f;
        static readonly Color LampColour = new Color(1f, 0.8f, 0.6f);
        public const int ShadowLanterns = 8;
        // In grey box the lanterns keep the light the room had before art direction B (726f791), with no shadows.
        const float GreyLampRange = 7f, GreyLampIntensity = 1.6f;
        static readonly Color GreyLampColour = new Color(1f, 0.87f, 0.68f);
        // With art the sun is kept out by shadow-only boxes this far outside the interior planes, apart from the bodies that
        // collide: a lantern's shadow map then never holds a caster on the very surface it lights.
        const float SunBlockerGap = 0.25f;
        const int GlassSwatch = 15;   // palette.INDEX["marker"]: the lantern's glass

        // Arrival spots near the door: two rows of four just inside it, facing into the room, 0.9 m apart. Spot 0 is
        // nearest the door's middle; any index wraps onto the eight.
        static readonly float[] SpotX = { -0.45f, 0.45f, -1.35f, 1.35f };   // 0.9 m apart
        const float FrontRowZ = 4.25f, BackRowZ = 3.45f, SpotLift = 0.1f;

        public static Vector3 Spot(int index)
        {
            int i = ((index % Spots) + Spots) % Spots;
            return Origin + new Vector3(SpotX[i % 4], SpotLift, i < 4 ? FrontRowZ : BackRowZ);
        }

        // The notice board's middle (at shoulder height on the -z wall, clear of the posts at x = +-2.35) and the middle of
        // the top of the looks chest's lid.
        public static readonly Vector3 BoardCentre = Origin + new Vector3(-1.0f, 1.5f, -HalfDepth + 0.04f);
        public static readonly Vector3 ChestCentre = Origin + new Vector3(-6.25f, 0.6f, -4.45f);   // lid top; the -x, -z corner, the bar's end of the room
        static readonly Vector3 BoardSize = new Vector3(1.6f, 1.1f, 0.08f), ChestSize = new Vector3(0.9f, 0.6f, 0.6f);

        // The room's interior, world space.
        public static Bounds Inside => new Bounds(Origin + Vector3.up * (Height * 0.5f), new Vector3(2f * HalfWidth, Height, 2f * HalfDepth));

        // The door and window openings in the +z wall (tavern.py DOOR_W, DOOR_H, WINDOW_X, WINDOW_W, WINDOW_H, WINDOW_Z).
        const float DoorW = 1.2f, DoorH = 2.2f, WindowX = 3.6f, WindowW = 1.0f, WindowH = 0.9f, WindowSill = 1.4f;
        // With art the pane sits behind the shell's glazing bars, which reach 0.043 m behind the wall's plane (GLASS_BACK).
        const float PaneBackFrom = 0.045f, PaneBackTo = 0.06f;

        // The bar (tavern.py COUNTER_L, COUNTER_H, COUNTER_D; the shelf unit SHELF_L, SHELF_D, from 0.9 to 2.24 m high, its
        // back board 0.1 m off the wall). The counter is centred on the room's depth so the shelf's uprights (at counter
        // x 0 and +-1.73) fall clear of the -x wall's posts at z = +-1.25.
        static readonly Vector3 CounterCentre = new Vector3(-5.75f, 0.55f, 0f), CounterSize = new Vector3(4.6f, 1.1f, 0.7f);
        const float ShelfL = 3.4f, ShelfD = 0.24f, ShelfLow = 0.9f, ShelfHigh = 2.24f, ShelfOffWall = 0.1f;

        // Lanterns hang from the two inner beams (tavern.py BEAM_Y +-1.25), 2.5 m and more from the walls so clear of the
        // knee braces. The beam's underside is 3.3 m up at the walls and sags to about 3.275 mid-span; each lantern's top
        // (tavern.py: the plate where it meets the beam, LANTERN_H 0.6 tall about its middle) is hung at LanternTop.
        static readonly Vector3[] LanternAt =
        {
            new Vector3(-4.5f, 0f, -1.25f), new Vector3(-1.5f, 0f, -1.25f), new Vector3(1.5f, 0f, -1.25f), new Vector3(4.5f, 0f, -1.25f),
            new Vector3(-4.5f, 0f, 1.25f), new Vector3(-1.5f, 0f, 1.25f), new Vector3(1.5f, 0f, 1.25f), new Vector3(4.5f, 0f, 1.25f),
        };
        const float LanternTop = 3.28f, LanternH = 0.6f;
        public static int LanternCount => LanternAt.Length;   // children Lantern0 .. Lantern(LanternCount - 1)

        // Root "Tavern", every body and model under it, switched off.
        public static Transform Build()
        {
            var root = new GameObject("Tavern").transform;
            root.position = Origin;
            float w = HalfWidth, d = HalfDepth, h = Height, t = Wall;
            Material deck = Load("Deck"), rail = Load("Rail"), hull = Load("Hull"), crate = Load("Crate"), plank = Load("Plank");
            Material marker = Load("Marker"), sky = Load("Sky"), night = Load("WindowNight"), lamp = Load("Cloud");

            // The shell: the bodies that collide, the model under the floor in its own materials.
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
            Transform shell = ArtLibrary.Attach("tavern_shell", floor.transform, ownMaterials: true);
            bool modelled = shell != null;
            if (modelled)
            {
                shell.position = Origin + Vector3.down * ShellPlank;
                foreach (var r in shell.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            // Grey box: the bodies are the room, drawn and casting. Art: the bodies only collide, and the sun blockers stand
            // SunBlockerGap further out, closed at the corners.
            foreach (var c in casters)
            {
                c.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
                Draw(c, !modelled);
            }
            if (modelled) SunBlockers(root, hull);
            // In grey box the door is drawn 0.08 m into the room. With art the drawn door is recessed into the wall (its frame
            // stands FRAME_IN proud, too narrow to stand on), so the door's collider sits flush with the interior plane, inside
            // the wall body, and adds no invisible step.
            float doorFrom = modelled ? d : d - 0.08f;
            Draw(Box("Door", new Vector3(-DoorW * 0.5f, 0f, doorFrom), new Vector3(DoorW * 0.5f, DoorH, doorFrom + 0.08f), hull, root), !modelled);
            // The window panes are always drawn: in grey box sky-blue just inside the wall; with art the night colour behind
            // the model's glazing bars, in the opening of the wall boards.
            for (int s = -1; s <= 1; s += 2)
            {
                float zFrom = modelled ? d + PaneBackFrom : d - 0.02f, zTo = modelled ? d + PaneBackTo : d;
                var pane = Box("Window" + (s < 0 ? "W" : "E"), new Vector3(s * WindowX - WindowW * 0.5f, WindowSill, zFrom),
                    new Vector3(s * WindowX + WindowW * 0.5f, WindowSill + WindowH, zTo), modelled ? night : sky, root);
                Object.Destroy(pane.GetComponent<Collider>());
            }

            // The bar: the counter along the -x wall facing into the room, the shelf against the wall behind it.
            var counter = Body("Counter", PrimitiveType.Cube, CounterCentre, CounterSize, 90f, crate, root, "tavern_counter", ownMaterials: true);
            Transform counterModel = counter.transform.Find("Model");
            if (counterModel != null) counterModel.position = counter.transform.position + Vector3.down * (CounterSize.y * 0.5f) - counter.transform.forward * CounterModelBack;
            var shelf = Body("Shelf", PrimitiveType.Cube, new Vector3(-w + ShelfOffWall + ShelfD * 0.5f, (ShelfLow + ShelfHigh) * 0.5f, CounterCentre.z),
                new Vector3(ShelfL, ShelfHigh - ShelfLow, ShelfD), 90f, rail, root, null);
            Draw(shelf, counterModel == null);

            // The board as a person uses it: knives, the clock and the use key (NoticeBoard), added once its model hangs under it.
            Body("Board", PrimitiveType.Cube, BoardCentre - Origin, BoardSize, 0f, plank, root, "tavern_board").AddComponent<NoticeBoard>();
            // The chest as a person uses it: the looks picker and the camera pulled back (LooksChest).
            Body("Chest", PrimitiveType.Cube, ChestCentre - Origin + Vector3.down * (ChestSize.y * 0.5f), ChestSize, 0f, marker, root, "tavern_chest").AddComponent<LooksChest>();

            // Lanterns hang from the beams, a light in the glass. The lantern itself casts no shadow (the light is inside it);
            // with art its glass is drawn unlit so it glows.
            for (int i = 0; i < LanternAt.Length; i++)
            {
                var lantern = Body("Lantern" + i, PrimitiveType.Cube, LanternAt[i] + Vector3.up * (LanternTop - LanternH * 0.5f), new Vector3(0.26f, LanternH, 0.26f), 0f, lamp, root, "tavern_lantern");
                Object.Destroy(lantern.GetComponent<Collider>());
                foreach (var r in lantern.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
                Transform lanternModel = lantern.transform.Find("Model");
                if (lanternModel != null) GlowingGlass(lanternModel);
                var glow = new GameObject("Light").AddComponent<Light>();
                glow.transform.SetParent(lantern.transform, false);
                glow.transform.position = lantern.transform.position + Vector3.down * 0.18f;
                glow.type = LightType.Point;
                bool art = SceneLook.Art;
                glow.range = art ? LampRange : GreyLampRange;
                glow.intensity = art ? LampIntensity : GreyLampIntensity;
                glow.color = art ? LampColour : GreyLampColour;
                // Eight point lights are 48 shadow faces; URP scales their resolution down to fit the 2048 atlas.
                glow.shadows = art && i < ShadowLanterns ? LightShadows.Soft : LightShadows.None;
            }

            root.gameObject.SetActive(false);
            return root;
        }

        static Material Load(string name) => Resources.Load<Material>("Mats/" + name);

        // Shadow-only boxes round the room SunBlockerGap outside its interior planes (no collider): the floor, ceiling and
        // four walls, overlapping at the corners so no sunlight slips in.
        static void SunBlockers(Transform root, Material mat)
        {
            float w = HalfWidth + SunBlockerGap, d = HalfDepth + SunBlockerGap, lo = -SunBlockerGap, hi = Height + SunBlockerGap, t = Wall;
            var blockers = new[]
            {
                Box("SunBlockerFloor", new Vector3(-w - t, lo - t, -d - t), new Vector3(w + t, lo, d + t), mat, root),
                Box("SunBlockerCeiling", new Vector3(-w - t, hi, -d - t), new Vector3(w + t, hi + t, d + t), mat, root),
                Box("SunBlockerW", new Vector3(-w - t, lo - t, -d - t), new Vector3(-w, hi + t, d + t), mat, root),
                Box("SunBlockerE", new Vector3(w, lo - t, -d - t), new Vector3(w + t, hi + t, d + t), mat, root),
                Box("SunBlockerS", new Vector3(-w, lo - t, -d - t), new Vector3(w, hi + t, -d), mat, root),
                Box("SunBlockerN", new Vector3(-w, lo - t, d), new Vector3(w, hi + t, d + t), mat, root),
            };
            foreach (var b in blockers)
            {
                Object.Destroy(b.GetComponent<Collider>());
                b.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
        }

        // The lantern model's glass (its faces painted the marker swatch) drawn with PaletteUnlit, the rest with Palette: a
        // run-time copy of its mesh with those faces in a second submesh, made once per source mesh. The model is unchanged.
        static readonly Dictionary<Mesh, Mesh> glassMeshes = new Dictionary<Mesh, Mesh>();

        static void GlowingGlass(Transform model)
        {
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh source = filter.sharedMesh;
                if (source == null || !source.isReadable) continue;
                if (!glassMeshes.TryGetValue(source, out Mesh split))
                {
                    var uv = new List<Vector2>();
                    source.GetUVs(0, uv);
                    var lit = new List<int>();
                    var glass = new List<int>();
                    for (int s = 0; s < source.subMeshCount; s++)
                    {
                        int[] tris = source.GetTriangles(s);
                        for (int k = 0; k + 2 < tris.Length; k += 3)
                        {
                            bool isGlass = uv.Count > 0 && PaletteSwap.SwatchAt(uv[tris[k]]) == GlassSwatch
                                && PaletteSwap.SwatchAt(uv[tris[k + 1]]) == GlassSwatch && PaletteSwap.SwatchAt(uv[tris[k + 2]]) == GlassSwatch;
                            (isGlass ? glass : lit).AddRange(new[] { tris[k], tris[k + 1], tris[k + 2] });
                        }
                    }
                    split = null;
                    if (glass.Count > 0)
                    {
                        split = Object.Instantiate(source);
                        split.name = source.name + "_glass";
                        split.subMeshCount = 2;
                        split.SetTriangles(lit, 0);
                        split.SetTriangles(glass, 1);
                    }
                    glassMeshes[source] = split;
                }
                if (split == null) continue;
                filter.sharedMesh = split;
                var r = filter.GetComponent<MeshRenderer>();
                if (r != null) r.sharedMaterials = new[] { ArtLibrary.Palette, ArtLibrary.PaletteUnlit };
            }
        }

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
        // hangs under it (in its own materials with ownMaterials) and the primitive stops drawing.
        static GameObject Body(string name, PrimitiveType shape, Vector3 centre, Vector3 size, float yaw, Material mat, Transform parent, string model,
            bool ownMaterials = false)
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
            if (ArtLibrary.Attach(model, g.transform, ownMaterials: ownMaterials) != null) g.GetComponent<Renderer>().enabled = false;
            return g;
        }

        static void Draw(GameObject g, bool on) => g.GetComponent<Renderer>().enabled = on;
    }
}
