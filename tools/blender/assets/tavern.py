"""The tavern (tavern lobby, stage 1): the room and its fixed furniture. Each model is authored at the size of the
code-built body it hangs under (Game/TavernBuilder.cs, where Unity's y is Blender's z and Unity's +z is Blender's -y),
so the game never scales one.

The shell is mirror-symmetric across x (the door and both windows are on the front wall), and so is every piece of
furniture, so the x mirror between Blender and Unity's glTF import never decides where anything lands.

Bright and warm, not a dark pub: pale cream boards above a tan dado, honey floor, dark beams for contrast, a yellow
glow in the lanterns and a near-white glow in the windows. Structural pieces are straight (a turned 9 m board would
open gaps at the corners); furniture is turned a little like the props.
"""

import math

from sf_kit import shapes

# The room's interior (TavernBuilder.HalfWidth, HalfDepth, Height): x, Blender y (Unity z), z.
HW, HD, H = 4.5, 3.5, 3.2
FLOOR_T = 0.04      # floor plank thickness; the game puts the model this far below the floor's top
BOARD_T = 0.06      # wall and ceiling boards, outside the interior (inside the wall bodies)
Z0 = FLOOR_T        # the interior floor, in model space
DOOR_W, DOOR_H = 1.1, 2.1
WINDOW_X, WINDOW_W, WINDOW_H, WINDOW_Z = 2.6, 0.9, 0.8, 1.3   # centre x, size, sill height above the floor
BEAM_Y = (-2.1, -0.7, 0.7, 2.1)                               # beams across the room (Unity z = -y)

SHELL = dict(budget=3000, size=(2 * (HW + BOARD_T), 2 * (HD + BOARD_T), Z0 + H + BOARD_T), centre="base",
             parts=["Floor", "Walls", "Ceiling", "Door", "Windows"])


def shell():
    """The room: honey floor planks, boarded walls (tan dado, pale cream above, dark skirting and rail, posts), a
    boarded ceiling with four dark beams, a ledged door that does not open and two windows that glow, all on the
    front wall. Its base is the underside of the floor planks."""
    root = shapes.root("tavern_shell", "shipfaced.tavern.shell")
    out_x, out_y = HW + BOARD_T, HD + BOARD_T

    floor = shapes.Part("Floor")
    n = 30
    w = 2 * out_x / n
    tones = ("deck", "crate_dark", "deck", "crate")
    for i in range(n):
        floor.box((w - 0.014, 2 * out_y, FLOOR_T - 0.004), at=(-out_x + (i + 0.5) * w, 0, 0.004 + (FLOOR_T - 0.004) * 0.5),
                  swatch=tones[i % 4])
    floor.box((2 * out_x, 2 * out_y, 0.006), at=(0, 0, 0.003), swatch="wood_dark")   # shows between the planks
    floor.finish(root)

    walls = shapes.Part("Walls")
    rows = [(0.0, 0.14, "rail", 0.025), (0.14, 0.57, "crate", 0.0), (0.57, 1.0, "crate_light", 0.0),
            (1.0, 1.08, "rail", 0.03), (1.08, 1.6, "plank", 0.0), (1.6, 2.12, "paste", 0.0),
            (2.12, 2.64, "plank", 0.0), (2.64, H, "paste", 0.0)]
    for lo, hi, swatch, proud in rows:
        h, zc = hi - lo, Z0 + (lo + hi) * 0.5
        t = BOARD_T + proud
        for s in (-1, 1):
            walls.box((2 * out_x, t, h), at=(0, s * (out_y - t * 0.5), zc), swatch=swatch)       # front and back
            walls.box((t, 2 * HD, h), at=(s * (out_x - t * 0.5), 0, zc), swatch=swatch)          # sides
    post, proud = 0.14, 0.03
    for sx in (-1, 1):
        for sy in (-1, 1):
            walls.box((post, post, H), at=(sx * (HW - post * 0.5 + proud), sy * (HD - post * 0.5 + proud), Z0 + H * 0.5),
                      swatch="rail")
        walls.box((post, BOARD_T + proud, H), at=(sx * 1.5, -(out_y - (BOARD_T + proud) * 0.5), Z0 + H * 0.5), swatch="rail")
        walls.box((post, BOARD_T + proud, H), at=(sx * 1.5, out_y - (BOARD_T + proud) * 0.5, Z0 + H * 0.5), swatch="rail")
        walls.box((BOARD_T + proud, post, H), at=(sx * (out_x - (BOARD_T + proud) * 0.5), 0, Z0 + H * 0.5), swatch="rail")
    walls.finish(root)

    ceiling = shapes.Part("Ceiling")
    strips = 9
    sw = 2 * out_x / strips
    for i in range(strips):
        ceiling.box((sw, 2 * out_y, BOARD_T), at=(-out_x + (i + 0.5) * sw, 0, Z0 + H + BOARD_T * 0.5),
                    swatch=("crate_light", "crate")[i % 2])
    for y in BEAM_Y:
        ceiling.box((2 * HW, 0.16, 0.2), at=(0, y, Z0 + H - 0.1), swatch="hull")
    for s in (-1, 1):   # a wall plate along each long wall, under the beams' ends
        ceiling.box((2 * HW, 0.12, 0.12), at=(0, s * (HD - 0.06), Z0 + H - 0.06), swatch="hull")
    ceiling.finish(root)

    door = shapes.Part("Door")
    face = -HD                       # the front wall's inside face; the door stands proud of it into the room
    planks = 4
    pw = DOOR_W / planks
    for i in range(planks):
        door.box((pw - 0.012, 0.05, DOOR_H), at=(-DOOR_W * 0.5 + (i + 0.5) * pw, face + 0.026, Z0 + DOOR_H * 0.5),
                 swatch=("rail", "wood_dark")[i % 2])
    door.box((DOOR_W, 0.046, 0.044), at=(0, face + 0.024, Z0 + DOOR_H * 0.5), swatch="wood_dark")   # shows between the planks
    for z in (0.35, DOOR_H - 0.35):  # ledges
        door.box((DOOR_W - 0.08, 0.04, 0.14), at=(0, face + 0.07, Z0 + z), swatch="hull")
    frame = 0.1
    for s in (-1, 1):
        door.box((frame, 0.08, DOOR_H + frame), at=(s * (DOOR_W + frame) * 0.5, face + 0.04, Z0 + (DOOR_H + frame) * 0.5), swatch="hull")
        for z in (0.35, DOOR_H - 0.35):   # strap hinges on the left, a matching strap on the right
            door.box((0.32, 0.012, 0.05), at=(s * (DOOR_W * 0.5 - 0.2), face + 0.096, Z0 + z), swatch="iron_dark")
    door.box((DOOR_W + 2 * frame, 0.08, frame), at=(0, face + 0.04, Z0 + DOOR_H + frame * 0.5), swatch="hull")
    door.ico((0.05, 0.02, 0.05), at=(0.36, face + 0.11, Z0 + 1.0), swatch="iron", detail=1)   # ring handle
    door.finish(root)

    win = shapes.Part("Windows")
    zc = Z0 + WINDOW_Z + WINDOW_H * 0.5
    bar = 0.08
    for s in (-1, 1):
        x = s * WINDOW_X
        win.box((WINDOW_W, 0.02, WINDOW_H), at=(x, face + 0.011, zc), swatch="foam")            # the glow
        win.box((0.04, 0.03, WINDOW_H), at=(x, face + 0.03, zc), swatch="rail")                # glazing bars
        win.box((WINDOW_W, 0.03, 0.04), at=(x, face + 0.03, zc), swatch="rail")
        for sx in (-1, 1):
            win.box((bar, 0.06, WINDOW_H + 2 * bar), at=(x + sx * (WINDOW_W + bar) * 0.5, face + 0.03, zc), swatch="rail")
        win.box((WINDOW_W + 2 * bar, 0.06, bar), at=(x, face + 0.03, zc + (WINDOW_H + bar) * 0.5), swatch="rail")
        win.box((WINDOW_W + 0.24, 0.12, 0.05), at=(x, face + 0.06, zc - (WINDOW_H + bar) * 0.5 - 0.02), swatch="rail")   # sill
    win.finish(root)
    return root


# ---- the bar ------------------------------------------------------------------------------------------------------

COUNTER_L, COUNTER_H, COUNTER_D = 3.2, 1.1, 0.7
COUNTER_BACK = 1.6          # from the counter's front to the wall behind the shelf
SHELF_D, SHELF_L, SHELF_Z = 0.28, 2.6, (1.3, 1.75)
COUNTER = dict(budget=1600, size=(COUNTER_L, COUNTER_BACK, 2.25), centre="base", parts=["Body"])
# The counter's own centre, in this model (y): the game offsets the model this far behind the counter body.
COUNTER_Y = -COUNTER_BACK * 0.5 + COUNTER_D * 0.5


def counter():
    """The bar: a boarded counter with a dark top, a plinth and an iron foot rail, and behind it (against the wall) a
    back board with two shelves of bottles in several colours. The bottles are fixed: part of the shelf in stage 1."""
    root = shapes.root("tavern_counter", "shipfaced.tavern.counter")
    p = shapes.Part("Body", seed=62, wonk_deg=0.1)
    cy, front = COUNTER_Y, COUNTER_Y - COUNTER_D * 0.5
    p.box((COUNTER_L - 0.1, COUNTER_D - 0.14, COUNTER_H - 0.1), at=(0, cy + 0.03, (COUNTER_H - 0.1) * 0.5), swatch="crate_dark")
    p.box((COUNTER_L - 0.08, 0.06, 0.12), at=(0, front + 0.08, 0.06), swatch="wood_dark")       # plinth
    n = 10
    bw = (COUNTER_L - 0.08) / n
    for i in range(n):
        p.box((bw - 0.012, 0.04, COUNTER_H - 0.22), at=(-(COUNTER_L - 0.08) * 0.5 + (i + 0.5) * bw, front + 0.06, 0.12 + (COUNTER_H - 0.22) * 0.5),
              swatch=("crate", "crate_light")[i % 2])
    p.box((COUNTER_L - 0.03, COUNTER_D - 0.03, 0.08), at=(0, cy, COUNTER_H - 0.045), swatch="rail")           # the top
    p.box((COUNTER_L - 0.3, 0.035, 0.035), at=(0, front + 0.02, 0.2), swatch="iron")           # foot rail
    for s in (-1, 0, 1):
        p.box((0.03, 0.05, 0.03), at=(s * (COUNTER_L - 0.4) * 0.5, front + 0.045, 0.2), swatch="iron_dark")
    # The back wall: a board behind the shelves, the shelves and their brackets.
    back = COUNTER_BACK * 0.5
    p.box((SHELF_L + 0.1, 0.03, 1.0), at=(0, back - 0.025, 1.2 + 0.5), swatch="rail")
    bottles = ("bucket", "water", "bung", "marker", "bucket_dark", "tape", "stripe")
    k = 0
    for z in SHELF_Z:
        p.box((SHELF_L, SHELF_D, 0.04), at=(0, back - SHELF_D * 0.5, z - 0.02), swatch="crate_dark")
        for s in (-1, 0, 1):
            p.box((0.04, SHELF_D - 0.04, 0.12), at=(s * (SHELF_L - 0.3) * 0.5, back - (SHELF_D - 0.04) * 0.5, z - 0.1), swatch="hull")
        for i in range(7):
            x = -SHELF_L * 0.5 + 0.22 + i * (SHELF_L - 0.44) / 6
            r, h = (0.045, 0.2) if (i + k) % 3 else (0.055, 0.16)
            swatch = bottles[(i * 3 + k) % len(bottles)]
            p.cyl(r, h, at=(x, back - SHELF_D * 0.5, z + h * 0.5), swatch=swatch, sides=6)
            p.cyl(0.017, 0.08, at=(x, back - SHELF_D * 0.5, z + h + 0.04), swatch=swatch, sides=6)
        k += 1
    p.finish(root)
    return root


# ---- furniture ----------------------------------------------------------------------------------------------------

TABLE_R, TABLE_H = 0.5, 0.75
TABLE = dict(budget=300, size=(2 * TABLE_R, 2 * TABLE_R, TABLE_H), centre="origin", parts=["Body"])


def table():
    """A round tavern table: a thick top with a darker apron, a turned post and crossed feet."""
    root = shapes.root("tavern_table", "shipfaced.tavern.table")
    p = shapes.Part("Body", seed=63, wonk_deg=0.4)
    top = TABLE_H * 0.5
    p.cyl(TABLE_R - 0.01, 0.06, at=(0, 0, top - 0.036), swatch="crate", sides=12)
    p.cyl(TABLE_R - 0.06, 0.05, at=(0, 0, top - 0.085), swatch="crate_dark", sides=12)
    p.cyl(0.07, TABLE_H - 0.17, at=(0, 0, -top + 0.06 + (TABLE_H - 0.17) * 0.5), swatch="rail", sides=8)
    p.box((0.82, 0.1, 0.06), at=(0, 0, -top + 0.03), swatch="hull")
    p.box((0.1, 0.82, 0.06), at=(0, 0, -top + 0.03), swatch="hull")
    p.finish(root)
    return root


BARREL_R, BARREL_H = 0.3, 0.9
BARREL = dict(budget=300, size=(2 * BARREL_R, 2 * BARREL_R, BARREL_H), centre="origin", parts=["Body"])


def barrel():
    """A bellied barrel standing on end: two-tone staves, four dark iron hoops, a pale lid."""
    root = shapes.root("tavern_barrel", "shipfaced.tavern.barrel")
    p = shapes.Part("Body", seed=64, wonk_deg=0.0)
    z = BARREL_H * 0.5
    p.lathe([
        (0.0, -z, "wood_dark"),          # underside
        (0.25, -z, "iron_dark"),         # bottom hoop
        (0.256, -z + 0.06, "crate_dark"),
        (0.284, -0.17, "iron_dark"),     # lower belly hoop
        (0.29, -0.12, "crate_dark"),
        (0.295, 0.0, "crate"),
        (0.29, 0.12, "iron_dark"),       # upper belly hoop
        (0.284, 0.17, "crate_dark"),
        (0.256, z - 0.06, "iron_dark"),  # top hoop
        (0.25, z, "crate_light"),        # the lid
        (0.0, z, "crate_light"),
    ], sides=10)
    p.finish(root)
    return root


LANTERN_W, LANTERN_H = 0.26, 0.6
LANTERN = dict(budget=250, size=(LANTERN_W, LANTERN_W, LANTERN_H), centre="origin", parts=["Body"])


def lantern():
    """A hanging lantern: yellow glowing glass in a dark iron frame with a peaked cap, hung on a rod from a beam. The
    game puts a point light just under it."""
    root = shapes.root("tavern_lantern", "shipfaced.tavern.lantern")
    p = shapes.Part("Body", seed=65, wonk_deg=0.0)
    z = LANTERN_H * 0.5
    glass_lo, glass_hi = -z + 0.04, -z + 0.29
    p.box((0.17, 0.17, glass_hi - glass_lo), at=(0, 0, (glass_lo + glass_hi) * 0.5), swatch="marker")
    p.box((LANTERN_W - 0.02, LANTERN_W - 0.02, 0.04), at=(0, 0, -z + 0.02), swatch="iron_dark")
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.box((0.025, 0.025, glass_hi - glass_lo), at=(sx * 0.095, sy * 0.095, (glass_lo + glass_hi) * 0.5), swatch="iron_dark")
    p.box((LANTERN_W - 0.04, LANTERN_W - 0.04, 0.03), at=(0, 0, glass_hi + 0.015), swatch="iron_dark")
    p.cyl(0.12, 0.09, at=(0, 0, glass_hi + 0.075), swatch="iron_dark", sides=4, top=0.03, rot=(0, 0, math.radians(45)))
    p.ico((0.03, 0.01, 0.03), at=(0, 0, glass_hi + 0.15), swatch="iron", detail=1)
    p.box((0.018, 0.018, z - glass_hi - 0.17), at=(0, 0, (glass_hi + 0.17 + z) * 0.5), swatch="iron_dark")
    p.box((0.08, 0.08, 0.02), at=(0, 0, z - 0.01), swatch="iron_dark")   # where it meets the beam
    p.finish(root)
    return root


# ---- the notice board and the knife --------------------------------------------------------------------------------

BOARD_W, BOARD_H, BOARD_D = 1.6, 1.1, 0.08
BOARD = dict(budget=400, size=(BOARD_W, BOARD_D, BOARD_H), centre="origin", parts=["Body"])
POSTER_W, POSTER_H = 0.42, 0.6


def board():
    """The notice board on the wall: a dark frame round a tan backing, one cream contract poster in the middle (a red
    title bar, lines of writing, a little boat on blue water, a seal) and a pale empty space on each side of it, pinned
    at the corners, where more posters will go."""
    root = shapes.root("tavern_board", "shipfaced.tavern.board")
    p = shapes.Part("Body", seed=66, wonk_deg=0.0)
    d = BOARD_D * 0.5
    p.box((BOARD_W - 0.1, 0.04, BOARD_H - 0.1), at=(0, d - 0.02, 0), swatch="crate")            # backing
    f = 0.07
    for s in (-1, 1):
        p.box((f, BOARD_D, BOARD_H), at=(s * (BOARD_W - f) * 0.5, 0, 0), swatch="rail")
        p.box((BOARD_W - 2 * f, BOARD_D, f), at=(0, 0, s * (BOARD_H - f) * 0.5), swatch="rail")
    face = d - 0.04                 # the backing's front face
    p.box((POSTER_W, 0.006, POSTER_H), at=(0, face - 0.003, 0), swatch="paste")                # the poster
    p.box((POSTER_W - 0.06, 0.004, 0.06), at=(0, face - 0.008, POSTER_H * 0.5 - 0.07), swatch="stripe")
    for i in range(4):
        p.box((POSTER_W - 0.12 - (0.06 if i % 2 else 0.0), 0.004, 0.018), at=(0, face - 0.008, 0.13 - i * 0.05), swatch="black")
    p.box((POSTER_W - 0.08, 0.004, 0.07), at=(0, face - 0.008, -0.16), swatch="water")
    p.box((0.12, 0.006, 0.04), at=(0, face - 0.012, -0.12), swatch="hull")                      # the boat
    p.box((0.008, 0.006, 0.07), at=(0, face - 0.012, -0.07), swatch="hull")                     # its mast
    p.ico((0.03, 0.004, 0.03), at=(0.13, face - 0.009, -0.25), swatch="bung", detail=1)        # wax seal
    for s in (-1, 1):
        x = s * 0.52
        p.box((POSTER_W - 0.04, 0.003, POSTER_H - 0.04), at=(x, face - 0.0015, 0), swatch="crate_light")
        for px in (-1, 1):
            for pz in (-1, 1):
                p.ico((0.012, 0.008, 0.012), at=(x + px * (POSTER_W * 0.5 - 0.04), face - 0.006, pz * (POSTER_H * 0.5 - 0.04)),
                      swatch="iron_dark", detail=1)
    p.finish(root)
    return root


KNIFE_L = 0.31
# Its origin is the tip (where it goes into the poster), so its bounds sit behind the origin along -y.
KNIFE = dict(budget=120, size=(0.03, KNIFE_L, 0.075), centre="origin", centre_slack=0.16, parts=["Body"])


def knife():
    """A sailor's knife stuck point first into the board: tin blade, dark guard and pommel, a handle painted crew_0
    (the game swaps it for the signer's colour). The tip is the origin; the knife runs back along -y, toward whoever
    stuck it in."""
    root = shapes.root("tavern_knife", "shipfaced.tavern.knife")
    p = shapes.Part("Body")
    p.box((0.006, 0.034, 0.17), at=(0, -0.085, 0), rot=(math.radians(-90), 0, 0), taper=0.15, swatch="tin")
    p.box((0.014, 0.014, 0.07), at=(0, -0.177, 0), swatch="iron_dark")
    p.box((0.022, 0.1, 0.026), at=(0, -0.234, 0), swatch="crew_0")
    p.ico((0.016, 0.016, 0.016), at=(0, -0.294, 0), swatch="iron_dark", detail=1)
    p.finish(root)
    return root


# ---- the looks chest -----------------------------------------------------------------------------------------------

CHEST_W, CHEST_D, CHEST_H = 0.9, 0.6, 0.6
CHEST = dict(budget=700, size=(CHEST_W, CHEST_D, CHEST_H), centre="origin", parts=["Body"])


def chest():
    """The looks chest: a green-painted sea chest with a stepped lid, two dark iron straps over it, brass corners and a
    brass lock plate on the front, so it reads apart from the tan board across the room."""
    root = shapes.root("tavern_chest", "shipfaced.tavern.chest")
    p = shapes.Part("Body", seed=67, wonk_deg=0.25)
    z = CHEST_H * 0.5
    p.box((CHEST_W - 0.04, CHEST_D - 0.04, 0.06), at=(0, 0, -z + 0.03), swatch="wood_dark")       # base
    p.box((CHEST_W - 0.06, CHEST_D - 0.06, 0.32), at=(0, 0, -z + 0.06 + 0.16), swatch="bucket")
    p.box((CHEST_W - 0.04, CHEST_D - 0.04, 0.03), at=(0, 0, -z + 0.395), swatch="wood_dark")     # the lid's lip
    p.box((CHEST_W - 0.05, CHEST_D - 0.05, 0.1), at=(0, 0, -z + 0.46), swatch="bucket")
    p.box((CHEST_W - 0.07, CHEST_D - 0.16, 0.05), at=(0, 0, -z + 0.535), swatch="bucket")
    p.box((CHEST_W - 0.09, CHEST_D - 0.3, 0.03), at=(0, 0, -z + 0.575), swatch="bucket")
    for s in (-1, 1):
        x = s * 0.27
        p.box((0.06, CHEST_D - 0.03, 0.56), at=(x, 0, -z + 0.29), swatch="iron_dark")
        p.box((0.06, CHEST_D - 0.14, 0.04), at=(x, 0, -z + 0.56), swatch="iron_dark")
        p.box((0.06, CHEST_D - 0.28, 0.02), at=(x, 0, -z + 0.585), swatch="iron_dark")
        for sy in (-1, 1):
            p.box((0.06, 0.06, 0.36), at=(s * (CHEST_W * 0.5 - 0.036), sy * (CHEST_D * 0.5 - 0.036), -z + 0.24), swatch="marker")
    p.box((0.12, 0.02, 0.14), at=(0, -CHEST_D * 0.5 + 0.02, -z + 0.39), swatch="marker")          # lock plate
    p.box((0.03, 0.01, 0.05), at=(0, -CHEST_D * 0.5 + 0.007, -z + 0.37), swatch="black")          # keyhole
    p.finish(root)
    return root


# name -> (builder, spec), in the order build_art.py registers them
MODELS = {
    "tavern_shell": (shell, SHELL),
    "tavern_counter": (counter, COUNTER),
    "tavern_table": (table, TABLE),
    "tavern_barrel": (barrel, BARREL),
    "tavern_lantern": (lantern, LANTERN),
    "tavern_board": (board, BOARD),
    "tavern_knife": (knife, KNIFE),
    "tavern_chest": (chest, CHEST),
}
