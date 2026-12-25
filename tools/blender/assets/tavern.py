"""The tavern (tavern lobby): the room and its fixed furniture. Each model is authored at the size of the code-built
body it hangs under (Game/TavernBuilder.cs, where Unity's y is Blender's z and Unity's +z is Blender's -y), so the game
never scales one.

The shell is mirror-symmetric across x (the door and both windows are on the north wall), and so is every piece of
furniture, so the x mirror between Blender and Unity's glTF import never decides where anything lands. Walls are named
by the game's compass: WallN is Blender -y (the game's +z, the door), WallS Blender +y (the notice board), WallE
Blender -x (the game's +x), WallW Blender +x (the game's -x, the bar).

The room shell and the bar are textured models (art direction B): a dark plank floor of separate uneven boards,
timber-framed walls with stained plaster panels between dark posts above a boarded dado, heavy hewn beams on knee
braces, a ledged plank door and window frames. The furniture below them is still in the palette look.

Only what a player inside the room sees is modelled: no outside of the walls, no top of the ceiling (the game's
shadow blockers keep the sun out, and the shell casts no shadow).
"""

import math

from mathutils import Matrix, Vector

import bmesh

from sf_kit import shapes, timber

# The room's interior (TavernBuilder.HalfWidth, HalfDepth, Height): x, Blender y (Unity z), z.
HW, HD, H = 7.0, 5.0, 3.6          # half width (x), half depth (y in Blender, z in Unity), height
FLOOR_T, BOARD_T = 0.04, 0.06      # unchanged
Z0 = FLOOR_T        # the interior floor, in model space
DOOR_W, DOOR_H = 1.2, 2.2
WINDOW_X, WINDOW_W, WINDOW_H, WINDOW_Z = 3.6, 1.0, 0.9, 1.4
BEAM_Y = (-3.75, -1.25, 1.25, 3.75)

SHELL = {"look": "textured", "budget": 12000, "size": (2 * (HW + BOARD_T), 2 * (HD + BOARD_T), FLOOR_T + H + BOARD_T),
         "centre": "base", "parts": ("Floor", "WallN", "WallS", "WallE", "WallW", "Ceiling", "Beams", "Door", "Windows")}

# How the walls are framed (the game copies what it needs by hand). Depths are into the room from the interior plane
# (x = +-HW, y = +-HD); heights are above the floor's top.
POST_U_NS = (-4.65, -2.35, 2.35, 4.65)     # posts along the north and south walls (x); the middle stays clear
POST_U_EW = BEAM_Y                         # posts along the east and west walls (y), one under each beam end
POST_W, POST_IN = 0.22, 0.08               # post width, and how far its face stands into the room
CORNER_W, CORNER_IN = 0.3, 0.28            # corner posts, turned 45 degrees: width, face distance from the corner
DADO_H = 0.95                              # top of the boarded dado; a rail sits on it
RAIL_W, RAIL_IN = 0.12, 0.05               # the dado rail's height and depth into the room
PLATE_W, PLATE_IN = 0.2, 0.06              # the wall plate under the ceiling
PLASTER_BACK = 0.02                        # plaster panels sit this far behind the interior plane
PLASTER_TILE_M = 2.4                       # one plaster texture tile per this many metres (timber keeps TILE_M)
PLASTER_DARK = 0.82                        # the plaster panels' tint
PLASTER_TINT = (1.0, 0.9, 0.9)             # and a colour multiply on top: less yellow under lantern light
BACKING_BACK = 0.055                       # the near-black backing behind each wall's face, inside BOARD_T
BACKING_TINT = (0.16, 0.12, 0.09)          # backings and underlays: near-black, shown only through joints
DADO_IN = 0.0                              # the dado boards' face is on the interior plane
BEAM_W, BEAM_D = 0.26, 0.3                 # beams: width (y) and depth below the ceiling
BRACE_REACH = 0.75                         # knee braces: from the post face to the beam, this far out and down
FRAME_W, FRAME_IN = 0.12, 0.07             # door and window frame members: width, depth into the room
SILL_IN = 0.14                             # the window sill's depth into the room
GLASS_BACK = 0.045                         # behind the window bars; where the game's pane can stand


def _rim_panel(wu, wv, nu, nv, t):
    """A flat grid nu x nv over [-wu/2, wu/2] x [-wv/2, wv/2] at z = t with a rim down to z = 0, so face normals
    recalculate outward (+z). The grid's inner points give the crevice darkening somewhere to land."""
    bm = bmesh.new()
    grid = [[bm.verts.new((-wu / 2 + wu * i / nu, -wv / 2 + wv * j / nv, t)) for j in range(nv + 1)] for i in range(nu + 1)]
    for i in range(nu):
        for j in range(nv):
            bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]))
    ring = [grid[i][0] for i in range(nu)] + [grid[nu][j] for j in range(nv)] + \
           [grid[i][nv] for i in range(nu, 0, -1)] + [grid[0][j] for j in range(nv, 0, -1)]
    low = [bm.verts.new((v.co.x, v.co.y, 0.0)) for v in ring]
    n = len(ring)
    for k in range(n):
        bm.faces.new((low[k], low[(k + 1) % n], ring[(k + 1) % n], ring[k]))
    return bm


def _wide_uv(ou, ov, tile):
    """timber.box_uv at `tile` metres per texture tile instead of textures.TILE_M: big plaster panels at 0.6 m showed
    the same stains over and over."""
    def f(co, n):
        ax = max(range(3), key=lambda i: abs(n[i]))
        u, v = (co.x, co.y) if ax == 2 else ((co.z, co.y) if ax == 0 else (co.x, co.z))
        return (u / tile + ou, v / tile + ov)
    return f


def _hewn(r, w, h, L, segs=3, c=0.02, jit=0.01, closed=False, swell=0.05):
    """A hand-hewn timber along local y, length L, in `segs` lengths whose rings wander a little (by up to jit, and
    swell in proportion). Open (the default): a chamfered U standing on z = 0 (its back is against something) with its
    face at z = h. Closed: a chamfered tube centred on the axis. No end caps: ends always disappear into something.
    Chamfer faces carry slab's "edge" layer."""
    if closed:
        prof = [(-w / 2, -h / 2 + c), (-w / 2, h / 2 - c), (-w / 2 + c, h / 2), (w / 2 - c, h / 2),
                (w / 2, h / 2 - c), (w / 2, -h / 2 + c), (w / 2 - c, -h / 2), (-w / 2 + c, -h / 2)]
    else:
        prof = [(-w / 2, 0.0), (-w / 2, h - c), (-w / 2 + c, h), (w / 2 - c, h), (w / 2, h - c), (w / 2, 0.0)]
    bm = bmesh.new()
    lay = bm.faces.layers.int.new("edge")
    rings = []
    for k in range(segs + 1):
        y = -L / 2 + L * k / segs
        dx, dz, s = r.uniform(-jit, jit), r.uniform(-jit, jit) * (0.5 if not closed else 1.0), 1.0 + r.uniform(-swell, swell)
        if not closed:
            dz = abs(dz)          # an open timber's back stays on its surface
        rings.append([bm.verts.new((x * s + dx, y, z * s + (dz if (closed or z > 0) else 0.0))) for x, z in prof])
    n = len(prof)
    edges = n if closed else n - 1
    for a, b in zip(rings, rings[1:]):
        for i in range(edges):
            j = (i + 1) % n
            f = bm.faces.new((a[i], b[i], b[j], a[j]))
            f[lay] = 1 if (c > 0 and i % 2 == 1) else 0
    return bm


class _Wall:
    """Where things go on one wall: u along it, z up, d into the room from the interior plane."""

    def __init__(self, centre, along, inward, half):
        self.c, self.U, self.IN, self.half = Vector(centre), Vector(along), Vector(inward), half

    def at(self, u, z, d):
        return self.c + self.U * u + Vector((0.0, 0.0, z)) + self.IN * d


def _span_cut(lo, hi, gaps):
    """[lo, hi] minus the gaps, as a list of (a, b) pieces longer than 5 cm."""
    pieces = [(lo, hi)]
    for g0, g1 in gaps:
        nxt = []
        for a, b in pieces:
            if g1 <= a or g0 >= b:
                nxt.append((a, b))
                continue
            if g0 > a:
                nxt.append((a, g0))
            if g1 < b:
                nxt.append((g1, b))
        pieces = nxt
    return [(a, b) for a, b in pieces if b - a > 0.05]


def _wall_model(name, seed, wall, posts, corners=(), door=False, windows=False):
    """One wall: a boarded dado, a rail, plaster panels between dark posts, a wall plate, and openings for the door or
    the windows (their frames are the Door and Windows parts). corners: (u, other-wall inward) pairs for the 45-degree
    corner posts this wall carries."""
    m = timber.TexturedModel(name, seed, cull=False)      # culling would drop the backing (all but hidden)
    r = m.r
    half = wall.half
    edges = [-half] + list(posts) + [half]
    door_gap = (-(DOOR_W / 2 + FRAME_W) + 0.02, DOOR_W / 2 + FRAME_W - 0.02) if door else None
    low_gaps = [door_gap] if door else []
    holes = []
    if door:
        holes.append((door_gap[0], door_gap[1], 0.0, DOOR_H + FRAME_W - 0.02))
    if windows:
        for s in (-1, 1):
            x = s * WINDOW_X
            holes.append((x - WINDOW_W / 2 - FRAME_W + 0.03, x + WINDOW_W / 2 + FRAME_W - 0.03,
                          WINDOW_Z - 0.04, WINDOW_Z + WINDOW_H + FRAME_W - 0.03))
    up = Vector((0, 0, 1))

    for a, b in zip(edges, edges[1:]):
        a0 = a + (POST_W / 2 if a > -half else 0.0)
        b0 = b - (POST_W / 2 if b < half else 0.0)
        # the dado: three horizontal boards, cut round the door
        for lo, hi in _span_cut(a0 - 0.02, b0 + 0.02, low_gaps):
            rows = [0.0, 0.31 + r.uniform(-0.03, 0.03), 0.63 + r.uniform(-0.03, 0.03), DADO_H]
            for z0, z1 in zip(rows, rows[1:]):
                L, bw = hi - lo, z1 - z0 - 0.006
                M = timber.frame(wall.U, wall.IN, wall.at((lo + hi) / 2, Z0 + (z0 + z1) / 2, DADO_IN - 0.03),
                                 spin=math.radians(r.uniform(-0.15, 0.15)))
                m.emit(timber.slab(timber.plank_outline(r, bw, L - 0.006, segs=0, chip=0.4, ding=0.3), 0.03, 0.006),
                       "timber_dark", M,
                       warp=timber.bend(L, bow=r.uniform(-0.004, 0.004)), dark=0.9)
            # the dado rail
            L = hi - lo
            M = timber.frame(wall.U, wall.IN, wall.at((lo + hi) / 2, Z0 + DADO_H + RAIL_W / 2, -0.03))
            m.emit(_hewn(r, RAIL_W, RAIL_IN + 0.03, L, segs=max(1, int(L / 1.2)), c=0.015, jit=0.006), "timber_dark", M,
                   dark=0.85)
        # plaster between the rail and the wall plate, round any opening, on a grid so corners darken
        z_lo, z_hi = DADO_H + RAIL_W, H - PLATE_W
        us = sorted({a0 - 0.02, b0 + 0.02} | {v for h in holes for v in (h[0], h[1]) if a0 < v < b0})
        zs = sorted({z_lo, z_hi} | {v for h in holes for v in (h[2], h[3]) if z_lo < v < z_hi})
        ou, ov = r.random(), r.random()          # one offset per bay, carried across its cells so no seam shows
        sx = up.cross(wall.IN).dot(wall.U)       # +-1: which way the panel's local x runs along the wall
        b = r.uniform(0.88, 1.06)                # and one brightness (timber's range for plaster), so the cells of
        bay_tint = (b, b, b)                     # a bay read as one panel
        for u0, u1 in zip(us, us[1:]):
            for z0, z1 in zip(zs, zs[1:]):
                uc, zc = (u0 + u1) / 2, (z0 + z1) / 2
                if any(h[0] <= uc <= h[1] and h[2] <= zc <= h[3] for h in holes):
                    continue
                wu, wz = u1 - u0, z1 - z0
                M = timber.frame(up, wall.IN, wall.at(uc, Z0 + zc, -PLASTER_BACK - 0.01))   # local x runs along the wall
                m.emit(_rim_panel(wu, wz, max(1, round(wu / 0.9)), max(1, round(wz / 0.9)), 0.01), "plaster", M,
                       uv=_wide_uv(ou + sx * uc / PLASTER_TILE_M, ov + zc / PLASTER_TILE_M, PLASTER_TILE_M),
                       tint=tuple(c * k for c, k in zip(bay_tint, PLASTER_TINT)), dark=PLASTER_DARK)
        # the wall plate under the ceiling
        L = b0 - a0 + 0.04
        M = timber.frame(wall.U, wall.IN, wall.at((a0 + b0) / 2, Z0 + H - PLATE_W / 2, -0.06))
        m.emit(_hewn(r, PLATE_W, PLATE_IN + 0.06, L, segs=max(1, int(L / 1.2)), c=0.02, jit=0.01), "timber_dark", M,
               dark=0.8)

    for u in posts:
        M = timber.frame(up, wall.IN, wall.at(u, Z0 + H / 2, -0.06))
        m.emit(_hewn(r, POST_W, POST_IN + 0.06, H, segs=4, c=0.025, jit=0.012), "timber_dark", M, dark=0.78)
        for z in (DADO_H + RAIL_W / 2, H - PLATE_W / 2):          # two pegs where the rail and plate meet it
            m.rivet(wall.at(u + r.uniform(-0.03, 0.03), Z0 + z, POST_IN - 0.002), wall.IN, radius=0.014, height=0.008)
    for u, other_in in corners:
        out = (wall.IN + Vector(other_in)).normalized()
        M = timber.frame(up, out, wall.at(u, Z0 + H / 2, 0.0) + out * 0.1)
        m.emit(_hewn(r, CORNER_W, CORNER_IN - 0.1, H, segs=4, c=0.03, jit=0.008, swell=0.02), "timber_dark", M,
               dark=0.75)
    # A near-black backing over the whole wall, floor to above the ceiling boards and past both corners, behind
    # everything else, so no joint between boards, panels and timbers shows what is behind the model. Only the window
    # openings are left open (the game draws the panes there); the door's planks have it behind them.
    opens = [(s * WINDOW_X - WINDOW_W / 2, s * WINDOW_X + WINDOW_W / 2, Z0 + WINDOW_Z, Z0 + WINDOW_Z + WINDOW_H)
             for s in ((-1, 1) if windows else ())]
    reach = half + BACKING_BACK
    us = sorted({-reach, reach} | {v for o in opens for v in o[:2]})
    zs = sorted({0.0, Z0 + H + 0.04} | {v for o in opens for v in o[2:]})
    for u0, u1 in zip(us, us[1:]):
        for z0, z1 in zip(zs, zs[1:]):
            uc, zc = (u0 + u1) / 2, (z0 + z1) / 2
            if any(o[0] <= uc <= o[1] and o[2] <= zc <= o[3] for o in opens):
                continue
            M = timber.frame(up, wall.IN, wall.at(uc, zc, -BACKING_BACK - 0.002))
            m.emit(_rim_panel(u1 - u0, z1 - z0, 1, 1, 0.002), "timber_dark", M, tint=BACKING_TINT, flat=True)
    return m


def _floor():
    """Separate dark boards of uneven width running the room's depth, butt joints staggered, a dark underlay
    showing between them."""
    m = timber.TexturedModel("Floor", 4101, cull=False)
    r = m.r
    X, Y = HW + BOARD_T - 0.006, HD + BOARD_T - 0.006     # a little in, so a turned board stays inside the size
    m.emit(_rim_panel(2 * (HW + BOARD_T) - 0.002, 2 * (HD + BOARD_T) - 0.002, 1, 1, 0.002), "timber_dark",
           tint=(0.22, 0.17, 0.13), flat=True)                       # the underlay, under every gap
    x = -X
    while x < X - 0.05:
        w = min(r.uniform(0.29, 0.38), X - x)
        if X - x - w < 0.15:
            w = X - x
        y = -Y
        first = r.uniform(1.0, 3.6)
        while y < Y - 0.05:
            L = min(first if y == -Y else r.uniform(2.8, 4.6), Y - y)
            if Y - y - L < 0.6:
                L = Y - y
            dark = 0.82 * (0.8 if r.random() < 0.18 else 1.0)
            M = timber.frame((0, 1, 0), (0, 0, 1), (x + w / 2, y + L / 2, 0.0), spin=math.radians(r.uniform(-0.1, 0.1)))
            m.emit(timber.slab(timber.plank_outline(r, w - 0.008, L - 0.008, segs=0, chip=0.45, ding=0.3), FLOOR_T,
                               0.006),
                   "timber_dark", M, warp=timber.bend(L, twist=math.radians(r.uniform(-0.6, 0.6))), dark=dark)
            y += L
        x += w
    return m


def _ceiling():
    """Boards across the beams (along y), their undersides at the room's height, a dark underlay above the gaps."""
    m = timber.TexturedModel("Ceiling", 4102, cull=False)
    r = m.r
    X, Y = HW + BOARD_T, HD + BOARD_T
    top = Z0 + H + 0.035
    M = Matrix.Translation((0, 0, top)) @ Matrix.Rotation(math.pi, 4, "X")
    m.emit(_rim_panel(2 * X - 0.002, 2 * Y - 0.002, 1, 1, 0.002), "timber_dark", M, tint=BACKING_TINT, flat=True)
    x = -X
    while x < X - 0.05:
        w = min(r.uniform(0.34, 0.46), X - x)
        if X - x - w < 0.15:
            w = X - x
        split = r.uniform(-2.5, 2.5)
        for y0, y1 in ((-Y, split), (split, Y)):
            L = y1 - y0
            M = timber.frame((0, 1, 0), (0, 0, -1), (x + w / 2, (y0 + y1) / 2, top))
            m.emit(timber.slab(timber.plank_outline(r, w - 0.01, L - 0.01, segs=0, chip=0.3, ding=0.3), 0.035, 0.0),
                   "timber_dark", M, dark=0.62)
        x += w
    return m


def _beams():
    """Four heavy hewn beams across the room at BEAM_Y, each on a knee brace at both walls."""
    m = timber.TexturedModel("Beams", 4103)
    r = m.r
    top = Z0 + H
    for y in BEAM_Y:
        M = timber.frame((1, 0, 0), (0, 0, -1), (0, y, top))
        m.emit(_hewn(r, BEAM_W, BEAM_D, 2 * HW, segs=8, c=0.03, jit=0.018), "timber_dark", M,
               warp=timber.bend(2 * HW, bow=0.025), dark=0.72)
    under = top - BEAM_D + 0.02
    for y in BEAM_Y:
        for s in (-1, 1):
            wall_face = s * (HW - POST_IN)
            a = Vector((wall_face + s * 0.06, y, under - BRACE_REACH - 0.06))
            b = Vector((wall_face - s * (BRACE_REACH + 0.06), y, under + 0.06))
            mid = (a + b) / 2
            M = timber.frame(b - a, (0, 1, 0), mid)
            m.emit(_hewn(r, 0.14, 0.15, (b - a).length, segs=2, c=0.02, jit=0.006, closed=True), "timber_dark", M,
                   dark=0.72)
    return m


def _door():
    """A ledged and braced plank door in a hewn frame, on the north wall (Blender -y), with iron strap hinges, studs
    and a ring pull. It does not open."""
    m = timber.TexturedModel("Door", 4104, cull=False)
    r = m.r
    face = -HD                                 # the north wall's interior plane; +y is into the room
    inward = Vector((0, 1, 0))
    planks = 5
    pw = DOOR_W / planks
    for i in range(planks):
        xc = -DOOR_W / 2 + (i + 0.5) * pw
        M = timber.frame((0, 0, 1), inward, (xc, face - 0.054, Z0 + DOOR_H / 2), spin=math.radians(r.uniform(-0.3, 0.3)))
        m.emit(timber.slab(timber.plank_outline(r, pw - 0.006, DOOR_H - 0.01, segs=2), 0.035, 0.006), "timber_dark", M,
               warp=timber.bend(DOOR_H, bow=r.uniform(-0.003, 0.003)), dark=0.9)
    m.emit(_rim_panel(DOOR_W, DOOR_H, 1, 1, 0.002), "timber_dark",
           timber.frame((0, 0, 1), inward, (0, face - 0.058, Z0 + DOOR_H / 2)),
           tint=(0.15, 0.11, 0.08), flat=True)                       # shows between the planks
    ledge_z = (0.32, DOOR_H - 0.32)
    for z in ledge_z:
        M = timber.frame((1, 0, 0), inward, (0, face - 0.025, Z0 + z))
        m.emit(timber.slab(timber.plank_outline(r, 0.15, DOOR_W - 0.1, segs=2), 0.03, 0.007), "timber_dark", M, dark=1.0)
    lo = Vector((-DOOR_W / 2 + 0.12, face - 0.025, Z0 + ledge_z[0] + 0.08))
    hi = Vector((DOOR_W / 2 - 0.12, face - 0.025, Z0 + ledge_z[1] - 0.08))
    M = timber.frame(hi - lo, inward, (lo + hi) / 2)
    m.emit(timber.slab(timber.plank_outline(r, 0.13, (hi - lo).length, segs=2), 0.028, 0.007), "timber_dark", M)
    for z in ledge_z:                           # strap hinges over the ledges, studded
        M = timber.frame((1, 0, 0), inward, (-DOOR_W / 2 + 0.36, face + 0.005, Z0 + z))
        m.emit(timber.slab([(-0.03, -0.38), (0.03, -0.38), (0.022, 0.34), (0.0, 0.4), (-0.022, 0.34)], 0.006, 0.0),
               "iron", M)
        for k in range(4):
            m.rivet(Vector((-DOOR_W / 2 + 0.06 + k * 0.2, face + 0.011, Z0 + z)), inward, radius=0.012, height=0.008)
    m.rivet(Vector((DOOR_W / 2 - 0.2, face + 0.005, Z0 + 1.05)), inward, radius=0.035, height=0.012)       # pull plate
    ring = timber.frame((0, 0, 1), inward, (DOOR_W / 2 - 0.2, face + 0.02, Z0 + 0.97))
    m.emit(_hewn(r, 0.016, 0.016, 0.12, segs=1, c=0.003, jit=0.0, closed=True, swell=0.0), "iron", ring, flat=True)
    # the frame: two jambs and a lintel, proud of the wall
    for s in (-1, 1):
        M = timber.frame((0, 0, 1), inward, (s * (DOOR_W + FRAME_W) / 2, face - BOARD_T, Z0 + (DOOR_H + FRAME_W) / 2))
        m.emit(_hewn(r, FRAME_W, BOARD_T + FRAME_IN, DOOR_H + FRAME_W, segs=3, c=0.02), "timber_dark", M, dark=0.78)
    M = timber.frame((1, 0, 0), inward, (0, face - BOARD_T, Z0 + DOOR_H + FRAME_W / 2))
    m.emit(_hewn(r, FRAME_W, BOARD_T + FRAME_IN + 0.01, DOOR_W + 2 * FRAME_W + 0.1, segs=2, c=0.02), "timber_dark", M,
           dark=0.78)
    return m


def _windows():
    """Two window frames on the north wall either side of the door: hewn jambs, head and sill, a cross of glazing
    bars. The opening is empty: the game draws the pane behind the bars (GLASS_BACK)."""
    m = timber.TexturedModel("Windows", 4105)
    r = m.r
    face = -HD
    inward = Vector((0, 1, 0))
    zc = Z0 + WINDOW_Z + WINDOW_H / 2
    for s in (-1, 1):
        x = s * WINDOW_X
        for sx in (-1, 1):
            M = timber.frame((0, 0, 1), inward, (x + sx * (WINDOW_W + FRAME_W) / 2, face - BOARD_T, zc))
            m.emit(_hewn(r, FRAME_W, BOARD_T + FRAME_IN, WINDOW_H + 2 * FRAME_W, segs=2, c=0.02), "timber_dark", M,
                   dark=0.78)
        M = timber.frame((1, 0, 0), inward, (x, face - BOARD_T, zc + (WINDOW_H + FRAME_W) / 2))
        m.emit(_hewn(r, FRAME_W, BOARD_T + FRAME_IN, WINDOW_W + 2 * FRAME_W + 0.06, segs=2, c=0.02), "timber_dark", M,
               dark=0.78)
        M = timber.frame((1, 0, 0), (0, 0, 1), (x, face - BOARD_T + (BOARD_T + SILL_IN) / 2, Z0 + WINDOW_Z - 0.05))
        m.emit(timber.slab(timber.plank_outline(r, BOARD_T + SILL_IN, WINDOW_W + 2 * FRAME_W + 0.14, segs=2), 0.05,
                           0.008, back=True), "timber_dark", M, dark=0.85)
        bar_y = face - GLASS_BACK + 0.022
        M = timber.frame((0, 0, 1), (0, 1, 0), (x, bar_y, zc))
        m.emit(_hewn(r, 0.035, 0.04, WINDOW_H + 0.04, segs=1, c=0.008, jit=0.0, closed=True), "timber_dark", M, dark=0.7)
        M = timber.frame((1, 0, 0), (0, 1, 0), (x, bar_y, zc))
        m.emit(_hewn(r, 0.035, 0.04, WINDOW_W + 0.04, segs=1, c=0.008, jit=0.0, closed=True), "timber_dark", M, dark=0.7)
    return m


def shell():
    """The room, as nine textured parts under the root "tavern_shell": Floor, WallN (the door), WallS (the notice
    board), WallE, WallW (the bar), Ceiling, Beams, Door, Windows. Its base is the underside of the floor boards and
    the floor's top is at z = FLOOR_T."""
    root = shapes.root("tavern_shell", "shipfaced.tavern.shell")
    walls = {
        "WallN": (_Wall((0, -HD, 0), (1, 0, 0), (0, 1, 0), HW), POST_U_NS, (), True, True),
        "WallS": (_Wall((0, HD, 0), (1, 0, 0), (0, -1, 0), HW), POST_U_NS, (), False, False),
        "WallE": (_Wall((-HW, 0, 0), (0, 1, 0), (1, 0, 0), HD), POST_U_EW,
                  ((-HD, (0, 1, 0)), (HD, (0, -1, 0))), False, False),
        "WallW": (_Wall((HW, 0, 0), (0, 1, 0), (-1, 0, 0), HD), POST_U_EW,
                  ((-HD, (0, 1, 0)), (HD, (0, -1, 0))), False, False),
    }
    seeds = {"WallN": 4111, "WallS": 4112, "WallE": 4113, "WallW": 4114}
    _floor().build(root)
    for name in ("WallN", "WallS", "WallE", "WallW"):
        wall, posts, corners, door, windows = walls[name]
        _wall_model(name, seeds[name], wall, posts, corners, door, windows).build(root)
    _ceiling().build(root)
    _beams().build(root)
    _door().build(root)
    _windows().build(root)
    return root


# ---- the bar ------------------------------------------------------------------------------------------------------

COUNTER_L, COUNTER_H, COUNTER_D = 4.6, 1.1, 0.7
COUNTER_BACK = 1.6          # from the counter's front to the wall behind the shelf
COUNTER = {"look": "textured", "budget": 3000, "size": (COUNTER_L, 1.6, 2.25), "centre": "base",
           "parts": ("Counter", "Shelves")}
# The counter's own centre, in this model (y): the game offsets the model this far behind the counter body.
COUNTER_Y = -COUNTER_BACK * 0.5 + COUNTER_D * 0.5
# The shelves: three flat empty boards (bottles are separate props), their tops at SHELF_Z above the model's base,
# SHELF_D deep, SHELF_L long between end uprights, with a middle upright. Their back board's back face is SHELF_GAP in
# front of the model's back edge, so wall posts standing POST_IN proud fit behind it, except where the three
# uprights (UPRIGHT_X, 0.06 wide) run back to the wall.
SHELF_D, SHELF_L, SHELF_Z, SHELF_T = 0.24, 3.4, (1.2, 1.6, 2.0), 0.035
SHELF_GAP = 0.1
UPRIGHT_X = (-SHELF_L / 2 - 0.03, 0.0, SHELF_L / 2 + 0.03)
# The counter's planks: the texture, and how much darker. With the toned timber_light (8991fef), 0.9 reads honey-brown:
# clearly lighter than the dark timber, duller than the plaster.
COUNTER_FRONT, COUNTER_FRONT_DARK = "timber_light", 0.9
COUNTER_FRONT_TINT = (0.9, 0.8, 1.0)       # a colour multiply on the planks' own wood tint: darker, less yellow


def _front_paint(r):
    """emit() arguments for a counter plank: the UV offset and the per-part wood tint drawn from r exactly as
    TexturedModel.emit draws them for a wood texture (two draws for the offset, then brightness and hue), so the
    random stream is unchanged, times COUNTER_FRONT_TINT (emit's dark is one factor for all three channels)."""
    uv = timber.box_uv(r.random(), r.random())
    b, h = r.uniform(0.80, 1.06), r.uniform(-0.05, 0.05)
    tint = (b * (1 + h) * COUNTER_FRONT_TINT[0], b * COUNTER_FRONT_TINT[1], b * (1 - h) * COUNTER_FRONT_TINT[2])
    return {"uv": uv, "tint": tint, "dark": COUNTER_FRONT_DARK}


def counter():
    """The bar: a counter of upright planks between dark corner posts, a thick dark top of three boards, a plinth,
    two studded iron bands; behind it, against the wall, a boarded back with three empty shelves. Two parts under the
    root "tavern_counter": Counter and Shelves."""
    root = shapes.root("tavern_counter", "shipfaced.tavern.counter")
    front = COUNTER_Y - COUNTER_D / 2           # -0.8, the model's front edge
    back = COUNTER_Y + COUNTER_D / 2
    half = COUNTER_L / 2
    out = Vector((0, -1, 0))

    m = timber.TexturedModel("Counter", 4201, cull=False)
    r = m.r
    face = front + 0.05                          # the planks' face, under the top's overhang
    x = -half + 0.11
    planks = []
    while x < half - 0.11 - 0.05:
        w = min(r.uniform(0.18, 0.24), half - 0.11 - x)
        if half - 0.11 - x - w < 0.1:
            w = half - 0.11 - x
        planks.append((x + w / 2, w))
        x += w
    plank_lo, plank_hi = 0.12, COUNTER_H - 0.07
    for xc, w in planks:
        L = plank_hi - plank_lo
        M = timber.frame((0, 0, 1), out, (xc, face + 0.03, (plank_lo + plank_hi) / 2), spin=math.radians(r.uniform(-0.4, 0.4)))
        m.emit(timber.slab(timber.plank_outline(r, w - 0.006, L, segs=1), 0.03, 0.006), COUNTER_FRONT, M,
               warp=timber.bend(L, bow=r.uniform(-0.003, 0.003)), **_front_paint(r))
    for s in (-1, 1):                            # ends: three planks facing +-x
        depth_lo, depth_hi = front + 0.12, back - 0.02
        n = 3
        for k in range(n):
            w = (depth_hi - depth_lo) / n
            yc = depth_lo + (k + 0.5) * w
            L = plank_hi - plank_lo
            M = timber.frame((0, 0, 1), (s, 0, 0), (s * (half - 0.05), yc, (plank_lo + plank_hi) / 2))
            m.emit(timber.slab(timber.plank_outline(r, w - 0.006, L, segs=1), 0.03, 0.006), COUNTER_FRONT, M,
                   **_front_paint(r))
        m.emit(_hewn(r, 0.11, 0.11, COUNTER_H - 0.07, segs=2, c=0.015, jit=0.003, closed=True, swell=0.02), "timber_dark",
               Matrix.Translation((s * (half - 0.06), front + 0.11, (COUNTER_H - 0.07) / 2)) @
               Matrix.Rotation(-math.pi / 2, 4, "X"), dark=0.75)
    # the bartender's side: one dark board face
    M = timber.frame((1, 0, 0), (0, 1, 0), (0, back - 0.03, (COUNTER_H - 0.07) / 2))
    m.emit(_rim_panel(COUNTER_H - 0.07, COUNTER_L - 0.2, 1, 6, 0.02), "timber_dark", M, dark=0.6)   # local x is up
    # the top: three thick boards along x, overhanging the planks
    ys = [front, front + 0.25, front + 0.5, back]
    for y0, y1 in zip(ys, ys[1:]):
        M = timber.frame((1, 0, 0), (0, 0, 1), (0, (y0 + y1) / 2, COUNTER_H - 0.07))
        m.emit(timber.slab(timber.plank_outline(r, y1 - y0 - 0.006, COUNTER_L - 0.02, segs=3, skew=0.002), 0.07, 0.01,
                           back=True), "timber_dark", M, dark=0.85)
    # plinth
    M = timber.frame((1, 0, 0), out, (0, face + 0.06, 0.06))
    m.emit(_hewn(r, 0.12, 0.08, COUNTER_L - 0.24, segs=3, c=0.015, jit=0.004), "timber_dark", M, dark=0.65)
    # iron bands across the front, a stud on every other plank
    for z in (0.3, COUNTER_H - 0.24):
        M = timber.frame((1, 0, 0), out, (0, face, z))
        m.emit(timber.slab(timber.plank_outline(r, 0.055, COUNTER_L - 0.24, segs=3, chip=0.0, ding=0.0), 0.006, 0.0),
               "iron", M)
        for xc, _w in planks[::2]:
            m.rivet(Vector((xc, face - 0.006, z)), out, radius=0.011, height=0.007)
    # a closed near-black box inside, just behind the planks, the ends, the bartender's board and under the top, so no
    # joint shows what is behind the counter
    y0, y1 = face + 0.035, back - 0.035
    m.emit(timber.cbox((COUNTER_L - 0.11, y1 - y0, COUNTER_H - 0.072), 0.0), "timber_dark",
           Matrix.Translation((0, (y0 + y1) / 2, (COUNTER_H - 0.072) / 2)), tint=BACKING_TINT, flat=True)
    m.build(root)

    s_ = timber.TexturedModel("Shelves", 4202, cull=False)
    r = s_.r
    wall = COUNTER_BACK / 2 - SHELF_GAP          # the back board's back face
    lo_z, hi_z = SHELF_Z[0] - 0.3, 2.24
    rows = 5
    for k in range(rows):
        z0 = lo_z + (hi_z - lo_z) * k / rows
        z1 = lo_z + (hi_z - lo_z) * (k + 1) / rows
        M = timber.frame((1, 0, 0), out, (0, wall, (z0 + z1) / 2))
        s_.emit(timber.slab(timber.plank_outline(r, z1 - z0 - 0.006, SHELF_L + 0.12, segs=2), 0.025, 0.006),
                "timber_dark", M, dark=0.7)
    board_face = wall - 0.025
    for z in SHELF_Z:
        M = timber.frame((1, 0, 0), (0, 0, 1), (0, board_face - SHELF_D / 2, z - SHELF_T))
        s_.emit(timber.slab(timber.plank_outline(r, SHELF_D, SHELF_L, segs=2, chip=0.4, ding=0.0), SHELF_T, 0.008,
                            back=True), "timber_dark", M, dark=0.9)
    # uprights: the ends and the middle, from the shelves' front edge back to the wall
    y0, y1 = board_face - SHELF_D, COUNTER_BACK / 2 - 0.005
    for xu in UPRIGHT_X:
        L = hi_z - lo_z
        M = Matrix.Translation((xu, (y0 + y1) / 2, (lo_z + hi_z) / 2))
        s_.emit(_hewn(r, 0.06, y1 - y0, L, segs=2, c=0.01, jit=0.0, closed=True, swell=0.0), "timber_dark",
                M @ Matrix.Rotation(-math.pi / 2, 4, "X"), dark=0.75)
    # a near-black backing behind the back boards' joints
    M = timber.frame((1, 0, 0), out, (0, wall + 0.004, (lo_z + hi_z) / 2))
    s_.emit(_rim_panel(hi_z - lo_z, SHELF_L + 0.2, 1, 1, 0.002), "timber_dark", M, tint=BACKING_TINT, flat=True)
    s_.build(root)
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


# ---- the floor board ------------------------------------------------------------------------------------------------

# A pub's folding chalkboard: two leaves hinged at the top, the front one framed round a slate. The game draws the chalk
# on the slate (Game/CodeBoard.cs), which copies LEAF_L, LEAF_LEAN_DEG, LEAF_FOOT and SLATE_W/H/UP/PROUD by hand.
LEAF_W, LEAF_L, LEAF_LEAN_DEG, LEAF_FOOT = 1.08, 1.5, 11.0, 0.3
SLATE_W, SLATE_H, SLATE_UP, SLATE_PROUD = 0.89, 1.155, 0.79, 0.012
CODEBOARD = {"look": "textured", "budget": 900, "size": (1.135, 0.645, 1.5), "centre": "base", "parts": ("Body",)}


def codeboard():
    """The boat's code for the room to read: a folding chalkboard that stands on the floor. Its front leans back and faces
    -y (the game's +z); the back leaf is two legs and two rails. Worn planks, a shade darker than the bar's front."""
    root = shapes.root("tavern_codeboard", "shipfaced.tavern.codeboard")
    m = timber.TexturedModel("Body", 4268, cull=False)
    r = m.r
    lean = math.radians(LEAF_LEAN_DEG)

    def on(side, x, up, proud):
        """A point on a leaf: up it from the floor, proud of its middle. side -1 is the front leaf, 1 the back one."""
        y = side * (LEAF_FOOT - up * math.sin(lean) + proud * math.cos(lean))
        return Vector((x, y, up * math.cos(lean) + proud * math.sin(lean)))

    def leaf(side):
        """(up the leaf, out of its face)"""
        return Vector((0, -side * math.sin(lean), math.cos(lean))), Vector((0, side * math.cos(lean), math.sin(lean)))

    def bar(side, x, up, proud, w, length, t, across=False, dark=0.78):
        """A timber lying on a leaf: its back face `proud` of the leaf's middle."""
        upward, out = leaf(side)
        M = timber.frame((1, 0, 0) if across else upward, out, on(side, x, up, proud))
        m.emit(timber.slab(timber.plank_outline(r, w, length, segs=2, skew=0.003), t, 0.007, back=True), "timber_light", M, dark=dark)

    f = 0.105                                                   # the frame's timbers
    for s in (-1, 1):
        bar(-1, s * (LEAF_W - f) * 0.5, LEAF_L * 0.5 + 0.006, -0.025, f, LEAF_L - 0.006, 0.05)
        bar(1, s * (LEAF_W - 0.2) * 0.5, LEAF_L * 0.5, -0.02, 0.06, LEAF_L - 0.03, 0.04, dark=0.6)
    top, foot = SLATE_UP + SLATE_H * 0.5, SLATE_UP - SLATE_H * 0.5
    bar(-1, 0, top + f * 0.4, -0.026, f, LEAF_W + 0.045, 0.06, across=True)
    bar(-1, 0, foot - f * 0.4, -0.026, f, LEAF_W + 0.025, 0.06, across=True)
    for up in (0.36, 1.2):
        bar(1, 0, up, -0.016, 0.05, LEAF_W - 0.2, 0.03, across=True, dark=0.6)
    upward, out = leaf(-1)
    m.emit(timber.cbox((SLATE_W + 0.02, SLATE_H + 0.04, 0.02), 0.0), "timber_dark", timber.frame(upward, out, on(-1, 0, SLATE_UP, 0)),
           tint=BACKING_TINT, flat=True)                         # behind the chalk
    for s in (-1, 1):
        for up in (top + f * 0.4, foot - f * 0.4):              # a nail at each corner
            m.rivet(on(-1, s * (LEAF_W - f) * 0.5, up, 0.034), out, radius=0.015, height=0.010)
        m.emit(timber.cbox((0.05, 0.07, 0.03), 0.004), "iron",
               Matrix.Translation((s * 0.3, 0, on(-1, 0, top + f * 0.9, 0).z + 0.004)))                 # the hinges
    m.build(root)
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


# name -> (builder, spec), in the order build_art.py registers them. table(), barrel() and chest() are no longer built:
# tavern_chest is taken in from Tripo (tools/blender/intake/tavern_chest.json) under the same name, and the table and
# barrel are replaced by the taken-in tavern_table_round and tavern_barrel_a/_b. The builders stay, unused, until Joel
# accepts the slice.
MODELS = {
    "tavern_shell": (shell, SHELL),
    "tavern_counter": (counter, COUNTER),
    "tavern_lantern": (lantern, LANTERN),
    "tavern_board": (board, BOARD),
    "tavern_knife": (knife, KNIFE),
    "tavern_codeboard": (codeboard, CODEBOARD),
}
