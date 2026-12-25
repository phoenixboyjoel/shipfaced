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
    //   the half of the room where x is below 0 (the bar end) is dressed with taken-in props (Dressing)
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
        // Where the stop stands. The tavern is 60 m above the boat; the dock is an open pier 26 m to the boat's port side,
        // 1.6 m above the calm sea, its open side toward the boat. One set of working parts (floor and walls that collide,
        // spots, board, chest, bar) serves every place: SetPlace moves the whole root and swaps what is drawn around it.
        public const int TavernPlace = 0, DockPlace = 1, PlaceCount = 2;
        static readonly Vector3[] PlaceOrigin = { new Vector3(20f, 60f, 0f), new Vector3(-26f, 1.6f, 0f) };
        public static int Place { get; private set; }
        public static Vector3 Origin => PlaceOrigin[Place];    // floor centre, world space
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
        public static Vector3 BoardCentre => Origin + new Vector3(-1.0f, 1.5f, -HalfDepth + 0.04f);
        public static Vector3 ChestCentre => Origin + new Vector3(-6.25f, 0.7f, -4.45f);   // lid top; the -x, -z corner, the bar's end of the room
        // The chest's size is tavern_chest's (tools/blender/intake/tavern_chest.json), its lid facing into the room (+z).
        static readonly Vector3 BoardSize = new Vector3(1.6f, 1.1f, 0.08f), ChestSize = new Vector3(0.9f, 0.7f, 0.65f);

        // The floor board, to the left of whoever comes in by the door, its face turned to them and far enough in that the six
        // spots a crew can have see the whole code on arriving (75 degrees, 16:9 and 16:10; in a crew of five or six one may stand in another's way), so
        // the slate need not show it too.
        // It stands beside the ways from the spots to the notice board and the chest, its middle more than 0.6 m from the floor
        // under every lantern, and clear of the dock's table. Size: tavern_codeboard's (tavern.py CODEBOARD).
        public static readonly Vector3 FloorBoardAt = new Vector3(2.0f, 0f, 0.7f), FloorBoardSize = new Vector3(1.13f, 1.48f, 0.64f);
        public const float FloorBoardYaw = -35f;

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

        // ---- the bar end, dressed (art direction B, first slice) -----------------------------------------------------
        // Fixed set dressing from the props taken in from Tripo (tools/blender/intake), all in the half of the room where x
        // is below 0. A row with a collider is a body as the room's others are (a primitive at the prop's size with a box
        // collider, its model hung at the body's base: the taken-in models are base-centred); a row without is the model
        // alone, standing on a table, the counter, a shelf, a barrel or the floor, and is absent in grey box. Every model
        // keeps its own textured material. Children of "Dressing" under the root, named Dressing0, Dressing1, ...
        // Placement notes from the props' reviews (task 7):
        //   tavern_barrel_b is not placed: its second tap, mirrored on the diagonal behind its front one, showed from on top
        //     of the crate and of the barrel itself (both a jump up) even with its back in the -x wall and the crate beside it
        //     (task 8, fix round 1). Barrel A stands wherever a barrel is wanted until barrel B is made again.
        //   tavern_stool_a has a thin fused sliver at its back (its -z): the back is turned to the counter or the table.
        //   The tankards' handles stick out along their depth (their -z at yaw 0): yawed so the handle shows side-on.
        //   tavern_rope's frayed end (its -x, +z) is turned to the walls: into the -x, +z corner, and on the barrel toward the
        //     wall and the counter's end.
        // Stage A's reads in this half are kept at least 0.6 m clear of every prop: the floor under lanterns 0, 1, 4 and 5,
        // the shadow test box by lantern 1 and its floor point, the counter-front see-through pose and the spots. The ways
        // from the spots to the board's and the chest's stand points are kept clear for a standing player (tavern-room's
        // dressingLeavesTheWaysClear).
        public readonly struct Prop
        {
            public readonly string Model;    // a model in Resources/Models
            public readonly Vector3 At;      // the centre of its base, room frame: y is the top of what it stands on
            public readonly float Yaw;       // degrees about y; at 0 the model's front faces +z
            public readonly bool Collider;   // a body of its own (stools, tables, barrels, crates) or none (small things)

            public Prop(string model, float x, float y, float z, float yaw, bool collider)
            {
                Model = model;
                At = new Vector3(x, y, z);
                Yaw = yaw;
                Collider = collider;
            }
        }

        public const string DressingGroup = "Dressing";
        public static string DressingName(int index) => "Dressing" + index;

        // The tops of the shelf unit's three boards above the floor (tavern.py SHELF_Z; the model's base is the floor). The
        // shelf body is one box from ShelfLow to ShelfHigh, so small props stand on these, not on a body's top.
        public const float ShelfTopLow = 1.2f, ShelfTopMiddle = 1.6f, ShelfTopHigh = 2.0f;
        public static readonly float[] ShelfTops = { ShelfTopLow, ShelfTopMiddle, ShelfTopHigh };
        // What the small props stand on: the counter's top, the round table's top, the crate's and a barrel's lid.
        const float OnFloor = 0f, OnCounter = 1.1f, OnTable = 0.75f, OnCrate = 0.6f, OnBarrel = 0.9f;
        // The shelf boards' middle, x (the shelf body's: ShelfOffWall + ShelfD / 2 off the -x wall).
        const float ShelfX = -HalfWidth + 0.1f + 0.12f;

        const string BarrelA = "tavern_barrel_a", Crate = "tavern_crate", StoolA = "tavern_stool_a",
            StoolB = "tavern_stool_b", Table = "tavern_table_round", TankardA = "tavern_tankard_a", TankardB = "tavern_tankard_b",
            BottleA = "tavern_bottle_a", BottleB = "tavern_bottle_b", BottleC = "tavern_bottle_c", Rope = "tavern_rope";

        public static readonly Prop[] Dressing =
        {
            // The -x, +z corner past the counter's end: two barrel A's along the -x wall, the first showing the room a plain side
            // (yaw 0), the second turned a quarter so its cracked, weathered front faces the room (yaw 90) and the two do not read
            // as clones; the crate, a bottle on it, the rope coil on the floor in the corner.
            new Prop(BarrelA, -6.65f, OnFloor, 2.64f, 0f, true),
            new Prop(BarrelA, -6.65f, OnFloor, 3.28f, 90f, true),
            new Prop(Crate, -6.66f, OnFloor, 3.92f, 0f, true),
            new Prop(BottleB, -6.62f, OnCrate, 3.85f, 20f, false),
            new Prop(Rope, -6.62f, OnFloor, 4.6f, 0f, false),
            // The round table under the -x window (x -3.6), four stools round it (stool A's back to the table), two tankards and a
            // bottle. The table's collider stands 0.85 m (corner to corner) from the counter stool at z 1.95, so the floor
            // between the table and the corner barrels opens to the room there (at x -4.0 that gap was 0.58 m and the floor
            // was walled in); the gap between its north stool and the door wall is only about 0.63 m.
            new Prop(Table, -3.6f, OnFloor, 3.3f, 0f, true),
            new Prop(StoolA, -4.45f, OnFloor, 3.3f, -90f, true),
            new Prop(StoolA, -2.75f, OnFloor, 3.3f, 90f, true),
            new Prop(StoolB, -3.6f, OnFloor, 2.45f, 8f, true),
            new Prop(StoolB, -3.6f, OnFloor, 4.15f, -10f, true),
            new Prop(TankardA, -3.4f, OnTable, 3.1f, 25f, false),
            new Prop(TankardB, -3.85f, OnTable, 3.45f, 200f, false),
            new Prop(BottleA, -3.65f, OnTable, 3.6f, 100f, false),
            // Three stools along the counter's front, clear of the floor under lanterns 0 and 4 (stool A's back to the counter).
            new Prop(StoolA, -5.12f, OnFloor, -0.55f, 90f, true),
            new Prop(StoolB, -5.12f, OnFloor, 0.05f, 5f, true),
            new Prop(StoolA, -5.12f, OnFloor, 1.95f, 90f, true),
            // The counter's top: tankards (handles side-on to the room) and bottles.
            new Prop(TankardB, -5.62f, OnCounter, -0.9f, 180f, false),
            new Prop(BottleC, -5.85f, OnCounter, -0.2f, 70f, false),
            new Prop(TankardA, -5.6f, OnCounter, 0.6f, 15f, false),
            new Prop(BottleB, -5.8f, OnCounter, 1.0f, 40f, false),
            new Prop(TankardB, -5.65f, OnCounter, 1.6f, 0f, false),
            new Prop(BottleA, -5.9f, OnCounter, 2.0f, 110f, false),
            // The -x, -z end of the counter: a barrel against the wall, the second rope coil on its lid.
            new Prop(BarrelA, -6.65f, OnFloor, -2.64f, 0f, true),
            new Prop(Rope, -6.65f, OnBarrel, -2.64f, 0f, false),
            // Behind each end of the counter, a crate fills the floor between the wall, the counter's back, the shelf's end and
            // the end barrel (the floor left round it is 0.15 m wide or less), so nobody can drop into a pit there. A player
            // on its lid (0.6 m) hops 0.5 m up to the counter or 0.3 m up to the barrel; the shelf starts 0.9 m up, above it.
            new Prop(Crate, -6.55f, OnFloor, 2.0f, 0f, true),
            new Prop(Crate, -6.55f, OnFloor, -2.0f, 90f, true),
            // The shelves: ten things on each board, labels to the room (yaw about 90), clear of the uprights at z 0 and +-1.73.
            new Prop(BottleA, ShelfX, ShelfTopLow, -1.5f, 90f, false),
            new Prop(BottleC, ShelfX, ShelfTopLow, -1.25f, 95f, false),
            new Prop(BottleB, ShelfX, ShelfTopLow, -0.95f, 30f, false),
            new Prop(TankardA, ShelfX, ShelfTopLow, -0.5f, 0f, false),
            new Prop(BottleA, ShelfX, ShelfTopLow, -0.25f, 80f, false),
            new Prop(BottleC, ShelfX, ShelfTopLow, 0.3f, 90f, false),
            new Prop(BottleB, ShelfX, ShelfTopLow, 0.55f, 120f, false),
            new Prop(BottleA, ShelfX, ShelfTopLow, 0.95f, 100f, false),
            new Prop(BottleC, ShelfX, ShelfTopLow, 1.2f, 85f, false),
            new Prop(TankardB, ShelfX, ShelfTopLow, 1.5f, 180f, false),
            new Prop(BottleB, ShelfX, ShelfTopMiddle, -1.5f, 0f, false),
            new Prop(BottleA, ShelfX, ShelfTopMiddle, -1.2f, 95f, false),
            new Prop(BottleA, ShelfX, ShelfTopMiddle, -1.0f, 85f, false),
            new Prop(BottleC, ShelfX, ShelfTopMiddle, -0.6f, 90f, false),
            new Prop(BottleB, ShelfX, ShelfTopMiddle, -0.3f, 60f, false),
            new Prop(BottleA, ShelfX, ShelfTopMiddle, 0.25f, 90f, false),
            new Prop(BottleC, ShelfX, ShelfTopMiddle, 0.5f, 100f, false),
            new Prop(BottleB, ShelfX, ShelfTopMiddle, 0.9f, 150f, false),
            new Prop(BottleA, ShelfX, ShelfTopMiddle, 1.25f, 80f, false),
            new Prop(BottleC, ShelfX, ShelfTopMiddle, 1.5f, 90f, false),
            new Prop(BottleC, ShelfX, ShelfTopHigh, -1.45f, 90f, false),
            new Prop(BottleB, ShelfX, ShelfTopHigh, -1.2f, 10f, false),
            new Prop(BottleA, ShelfX, ShelfTopHigh, -0.8f, 90f, false),
            new Prop(BottleC, ShelfX, ShelfTopHigh, -0.55f, 80f, false),
            new Prop(BottleA, ShelfX, ShelfTopHigh, -0.3f, 100f, false),
            new Prop(BottleB, ShelfX, ShelfTopHigh, 0.3f, 75f, false),
            new Prop(BottleA, ShelfX, ShelfTopHigh, 0.6f, 85f, false),
            new Prop(BottleC, ShelfX, ShelfTopHigh, 0.8f, 95f, false),
            new Prop(BottleB, ShelfX, ShelfTopHigh, 1.2f, 140f, false),
            new Prop(BottleA, ShelfX, ShelfTopHigh, 1.5f, 90f, false),
        };

        // A collider prop's body: its spec's size (tools/blender/intake/<model>.json: Blender [x, y, z] is Unity (x, z, y))
        // and the primitive that draws it in grey box (round things a cylinder, with a box collider all the same).
        static Vector3 BodySize(string model) => model switch
        {
            BarrelA => new Vector3(0.62f, 0.9f, 0.62f),
            Crate => new Vector3(0.6f, 0.6f, 0.6f),
            StoolA or StoolB => new Vector3(0.38f, 0.48f, 0.38f),
            Table => new Vector3(1.3f, 0.75f, 1.3f),
            _ => throw new System.ArgumentException("no body size for " + model),
        };

        static PrimitiveType BodyShape(string model) => model == Crate || model == StoolB ? PrimitiveType.Cube : PrimitiveType.Cylinder;

        // Every body whose model is attached with ownMaterials (the textured models), as paths under the root.
        public static IEnumerable<string> TexturedBodies()
        {
            yield return "Floor";
            yield return "Counter";
            yield return "Chest";
            yield return "CodeBoard";
            for (int i = 0; i < Dressing.Length; i++) yield return DressingGroup + "/" + DressingName(i);
        }

        // Root "Tavern", every body and model under it, switched off.
        public static Transform Build()
        {
            var root = new GameObject("Tavern").transform;
            Place = TavernPlace;
            root.position = Origin;
            tavernOnly.Clear();
            greyWalls.Clear();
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
                if (!modelled && c != floor) greyWalls.Add(c.GetComponent<Renderer>());
            }
            if (modelled) tavernOnly.Add(shell.gameObject);
            int mark = root.childCount;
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

            // The sun blockers, the door and the window panes belong to the tavern alone.
            for (int i = mark; i < root.childCount; i++) tavernOnly.Add(root.GetChild(i).gameObject);

            // The bar: the counter along the -x wall facing into the room, the shelf against the wall behind it.
            var counter = Body("Counter", PrimitiveType.Cube, CounterCentre, CounterSize, 90f, crate, root, "tavern_counter", ownMaterials: true);
            Transform counterModel = counter.transform.Find("Model");
            if (counterModel != null) counterModel.position = counter.transform.position + Vector3.down * (CounterSize.y * 0.5f) - counter.transform.forward * CounterModelBack;
            var shelf = Body("Shelf", PrimitiveType.Cube, new Vector3(-w + ShelfOffWall + ShelfD * 0.5f, (ShelfLow + ShelfHigh) * 0.5f, CounterCentre.z),
                new Vector3(ShelfL, ShelfHigh - ShelfLow, ShelfD), 90f, rail, root, null);
            Draw(shelf, counterModel == null);

            // The board as a person uses it: knives, the clock and the use key (NoticeBoard), added once its model hangs under it.
            Body("Board", PrimitiveType.Cube, BoardCentre - Origin, BoardSize, 0f, plank, root, "tavern_board").AddComponent<NoticeBoard>();
            // The chest as a person uses it: the looks picker and the camera pulled back (LooksChest). Its taken-in model is
            // base-centred, so it hangs at the body's base.
            var chest = Body("Chest", PrimitiveType.Cube, ChestCentre - Origin + Vector3.down * (ChestSize.y * 0.5f), ChestSize, 0f, marker, root, "tavern_chest",
                ownMaterials: true);
            chest.AddComponent<LooksChest>();
            Transform chestModel = chest.transform.Find("Model");
            if (chestModel != null) chestModel.position = chest.transform.position + Vector3.down * (ChestSize.y * 0.5f);

            // The floor board with the boat's code (CodeBoard), in both places; it stands only while there is a code to show.
            var floorBoard = Body("CodeBoard", PrimitiveType.Cube, FloorBoardAt + Vector3.up * (FloorBoardSize.y * 0.5f), FloorBoardSize, FloorBoardYaw, rail, root, "tavern_codeboard",
                ownMaterials: true);
            Transform floorBoardModel = floorBoard.transform.Find("Model");
            if (floorBoardModel != null) floorBoardModel.position = floorBoard.transform.position + Vector3.down * (FloorBoardSize.y * 0.5f);
            new GameObject("CodeBoardChalk").AddComponent<CodeBoard>().Stand(floorBoard.transform, root);

            mark = root.childCount;
            Dress(root, hull, plank, crate);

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

            // The dressing and the lanterns are the tavern's too; the dock has its own look, off until the crew lands there.
            for (int i = mark; i < root.childCount; i++) tavernOnly.Add(root.GetChild(i).gameObject);
            dockLook = BuildDock(root, plank, hull, crate);
            dockLook.SetActive(false);

            root.gameObject.SetActive(false);
            return root;
        }

        static readonly List<GameObject> tavernOnly = new List<GameObject>();
        static readonly List<Renderer> greyWalls = new List<Renderer>();
        static GameObject dockLook;

        // Moves the stop to a place and shows that place's look. The working parts keep their positions in the room's frame.
        public static void SetPlace(int place, Transform root)
        {
            Place = Mathf.Clamp(place, 0, PlaceCount - 1);
            if (root == null) return;
            root.position = Origin;
            bool tavern = Place == TavernPlace;
            foreach (var g in tavernOnly) if (g != null) g.SetActive(tavern);
            foreach (var r in greyWalls) if (r != null) r.enabled = tavern;
            if (dockLook != null) dockLook.SetActive(!tavern);
            Physics.SyncTransforms();
        }

        // The bare dock: a plank pier on piles over the sea in daylight, a rail on three sides and open toward the boat (+x),
        // posts behind the notice board, an awning over the bar, and a few barrels, crates and rope. The room's own floor and
        // walls do the colliding, and so do the dock's barrels, crates, table, stools, lamp posts and bollards. Built from primitives and the tavern's taken-in props.
        static GameObject BuildDock(Transform root, Material plank, Material timber, Material crate)
        {
            var dock = new GameObject("DockLook");
            dock.transform.SetParent(root, false);
            float w = HalfWidth, d = HalfDepth;
            GameObject Piece(string name, Vector3 min, Vector3 max, Material mat)
            {
                var g = Box(name, min, max, mat, dock.transform);
                Object.Destroy(g.GetComponent<Collider>());
                return g;
            }
            // The deck, with a dark line between planks, and the piles under it.
            Piece("Deck", new Vector3(-w - 0.3f, -0.3f, -d - 0.3f), new Vector3(w + 0.3f, 0f, d + 0.3f), Load("Deck"));
            for (float z = -d; z <= d + 0.01f; z += 0.5f)
                Piece("Seam", new Vector3(-w - 0.3f, -0.02f, z - 0.015f), new Vector3(w + 0.3f, 0.004f, z + 0.015f), timber);
            for (int ix = -2; ix <= 2; ix++)
                for (int iz = -1; iz <= 1; iz++)
                    Piece("Pile", new Vector3(ix * 3.4f - 0.2f, -5f, iz * 4.9f - 0.2f), new Vector3(ix * 3.4f + 0.2f, ix == 2 || ix == -2 || iz != 0 ? 0.9f : -0.3f, iz * 4.9f + 0.2f), timber);
            // The rail: posts and a top rail along -z, +z and -x; +x is open toward the boat.
            for (float x = -w; x <= w + 0.01f; x += 2f)
                foreach (float z in new[] { -d - 0.1f, d + 0.1f })
                    Piece("RailPost", new Vector3(x - 0.07f, 0f, z - 0.07f), new Vector3(x + 0.07f, 1.05f, z + 0.07f), timber);
            foreach (float z in new[] { -d - 0.1f, d + 0.1f })
                Piece("Rail", new Vector3(-w, 0.98f, z - 0.05f), new Vector3(w, 1.08f, z + 0.05f), timber);
            Piece("RailW", new Vector3(-w - 0.15f, 0.98f, -d), new Vector3(-w - 0.05f, 1.08f, d), timber);
            // Posts and a backing for the notice board on the -z side.
            Vector3 board = BoardCentre - Origin;
            Piece("BoardBack", new Vector3(board.x - 1.0f, 0.75f, -d - 0.12f), new Vector3(board.x + 1.0f, 2.25f, -d - 0.02f), Load("Deck"));
            foreach (float x in new[] { board.x - 1.0f, board.x + 1.0f })
                Piece("BoardPost", new Vector3(x - 0.08f, 0f, -d - 0.16f), new Vector3(x + 0.08f, 2.5f, -d), timber);
            // The awning over the bar: four posts and a sloped red cloth.
            foreach (float z in new[] { -2.5f, 2.5f })
            {
                Piece("AwningPostBack", new Vector3(-w + 0.05f, 0f, z - 0.06f), new Vector3(-w + 0.17f, 3.0f, z + 0.06f), timber);
                Piece("AwningPostFront", new Vector3(-4.75f, 0f, z - 0.06f), new Vector3(-4.63f, 2.5f, z + 0.06f), timber);
            }
            var cloth = Piece("Awning", new Vector3(-1.25f, -0.03f, -2.7f), new Vector3(1.25f, 0.03f, 2.7f), Load("Bung"));
            cloth.transform.localPosition = new Vector3(-5.8f, 2.78f, 0f);
            cloth.transform.localRotation = Quaternion.Euler(0f, 0f, -12f);
            // Dressing from the tavern's props, along the +z rail and by the open side.
            void Prop(string model, float x, float z, float yaw, float y = 0f, bool own = true)
            {
                var h = new GameObject(model).transform;
                h.SetParent(dock.transform, false);
                h.localPosition = new Vector3(x, y, z);
                h.localRotation = Quaternion.Euler(0f, yaw, 0f);
                ArtLibrary.Attach(model, h, ownMaterials: own);
                // The big things stand in the way (a box as big as the tavern's body for the same model); only where the
                // model is drawn, so grey box has no unseen obstacles.
                if ((model == BarrelA || model == Crate || model == Table || model == StoolA || model == StoolB) && ArtLibrary.Has(model))
                {
                    Vector3 size = BodySize(model);
                    if (BodyShape(model) == PrimitiveType.Cylinder) { size.x *= 0.85f; size.z *= 0.85f; }
                    var box = h.gameObject.AddComponent<BoxCollider>();
                    box.size = size;
                    box.center = Vector3.up * (size.y * 0.5f);
                }
            }
            GameObject Solid(string name, Vector3 min, Vector3 max, Material mat) => Box(name, min, max, mat, dock.transform);
            Prop(BarrelA, 5.6f, 4.3f, 0f);
            Prop(BarrelA, 4.8f, 4.4f, 70f);
            Prop(Crate, 3.7f, 4.3f, 15f);
            Prop(Crate, 6.3f, -4.2f, 40f);
            Prop(Rope, 6.4f, 3.2f, 0f);
            Prop(Rope, 2.6f, 4.4f, 120f);
            Prop(BarrelA, -2.9f, 4.4f, 30f);
            // The bar is stocked: bottles and tankards along the counter's top, a crate of bottles at its end.
            const float counterTop = 1.1f;
            Prop(BottleA, -5.7f, -1.7f, 20f, counterTop);
            Prop(BottleC, -5.85f, -1.35f, 80f, counterTop);
            Prop(TankardA, -5.6f, -0.7f, 30f, counterTop);
            Prop(BottleB, -5.8f, 0.2f, 140f, counterTop);
            Prop(TankardB, -5.6f, 0.9f, 200f, counterTop);
            Prop(BottleA, -5.85f, 1.5f, 60f, counterTop);
            Prop(TankardA, -5.65f, 1.95f, 310f, counterTop);
            Prop(Crate, -4.6f, 3.1f, 10f);
            Prop(BottleC, -4.7f, 3.05f, 0f, 0.6f);
            Prop(BottleB, -4.5f, 3.2f, 90f, 0.6f);
            // A stack by the board, and a table to sit at.
            Prop(Crate, 2.4f, -4.3f, 5f);
            Prop(Crate, 3.05f, -4.35f, 80f);
            Prop(Crate, 2.7f, -4.3f, 30f, 0.6f);
            Prop(BarrelA, 3.9f, -4.4f, 0f);
            Prop(Table, 3.6f, 1.6f, 0f);
            Prop(StoolA, 2.75f, 1.6f, 90f);
            Prop(StoolB, 4.45f, 1.6f, -80f);
            Prop(TankardB, 3.5f, 1.5f, 40f, 0.75f);
            Prop(BottleA, 3.8f, 1.75f, 10f, 0.75f);
            // Lamp posts at the two seaward corners, a lantern on each (unlit: it is daylight).
            foreach (float z in new[] { -4.5f, 4.5f })
            {
                Solid("LampPost", new Vector3(6.55f, 0f, z - 0.06f), new Vector3(6.67f, 1.9f, z + 0.06f), timber);
                Prop("tavern_lantern", 6.61f, z, 0f, 1.9f, own: false);   // the lantern is painted from the shared palette
            }
            // Bollards with a rope coil each on the open side.
            foreach (float z in new[] { -2.2f, 2.2f })
            {
                Solid("Bollard", new Vector3(6.75f, 0f, z - 0.14f), new Vector3(7.03f, 0.55f, z + 0.14f), timber);
                Piece("BollardCap", new Vector3(6.71f, 0.55f, z - 0.18f), new Vector3(7.07f, 0.63f, z + 0.18f), timber);
                Prop(Rope, 6.3f, z + 0.45f, z * 40f);
            }
            foreach (var r in dock.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.On;
            return dock;
        }

        static Material Load(string name) => Resources.Load<Material>("Mats/" + name);

        // The Dressing table, under a "Dressing" child of the root. Grey box draws the collider rows as primitives (barrels
        // in barrelMat, the crate in crateMat, the table and stools in woodMat) and leaves the rest out.
        static void Dress(Transform root, Material barrelMat, Material woodMat, Material crateMat)
        {
            var group = new GameObject(DressingGroup).transform;
            group.SetParent(root, false);
            for (int i = 0; i < Dressing.Length; i++)
            {
                Prop p = Dressing[i];
                if (p.Collider)
                {
                    Vector3 size = BodySize(p.Model);
                    Material mat = p.Model == BarrelA ? barrelMat : p.Model == Crate ? crateMat : woodMat;
                    var body = Body(DressingName(i), BodyShape(p.Model), p.At + Vector3.up * (size.y * 0.5f), size, p.Yaw, mat, group, p.Model,
                        ownMaterials: true);
                    Transform model = body.transform.Find("Model");
                    if (model != null) model.position = body.transform.position + Vector3.down * (size.y * 0.5f);
                }
                else if (ArtLibrary.Has(p.Model))
                {
                    var holder = new GameObject(DressingName(i)).transform;
                    holder.SetParent(group, false);
                    holder.localPosition = p.At;
                    holder.localRotation = Quaternion.Euler(0f, p.Yaw, 0f);
                    ArtLibrary.Attach(p.Model, holder, ownMaterials: true);
                }
            }
        }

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
