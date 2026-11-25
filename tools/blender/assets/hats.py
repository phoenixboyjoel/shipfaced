"""The five starter hats (design 6.6). Each is one part, Body, sitting on z = 0 with its origin at the middle of its
underside: the game puts that point on the sailor's HatSocket. The hat a player wears is Sim/Look.cs's hat number:
1 bandana, 2 tricorn, 3 cap, 4 pot, 5 bucket (0 is no hat).

ROOM is the fit contract with the sailor. Every hat's outside encloses the half-ellipsoid ROOM above z = 0 (radius
across, height up), and sailor.py puts each variant's HatSocket at the lowest height where its head above the socket
fits inside ROOM. So any hat covers any variant's crown without the head poking through, whatever the head's width.

Each hat has a part painted crew_0, the player's colour (the game swaps it for crew_<colour>). Cloth hats are smooth;
hard ones are faceted like the props.
"""

import math

from mathutils import Euler, Vector

from sf_kit import shapes

ROOM = (0.19, 0.22)
SPEC = dict(budget=300, size=(0.5, 0.5, 0.4), centre="base", parts=["Body"])
# The tricorn's three-sided brim cannot hold the head inside 0.5 m: a triangle round a 0.19 m head with its point
# forward is about 0.75 m across, and its bounds sit forward of the head.
TRICORN = dict(SPEC, size=(0.84, 0.67, 0.4), centre_slack=0.1)
# The bandana's tails must reach past the cloth's 0.45 m width to be seen from the front.
BANDANA = dict(SPEC, size=(0.6, 0.5, 0.4))
ORDER = ["bandana", "tricorn", "cap", "pot", "bucket"]   # hat number 1 to 5


def _rot_to(direction):
    """The rotation that turns a shape's +z toward `direction`."""
    return tuple(Vector(direction).normalized().to_track_quat("Z", "Y").to_euler())


def _bar(part, a, b, thick, swatch):
    """A square bar from a to b."""
    a, b = Vector(a), Vector(b)
    part.box((thick, thick, (b - a).length + thick), at=(a + b) * 0.5, rot=_rot_to(b - a), swatch=swatch)


def bandana():
    """A pirate's head scarf in the player's colour: a close skullcap with a rolled band across the forehead and a
    pale stripe above it, knotted at the back, two long tails flaring out sideways past the cloth so they show from the front.
    Wider than the cap (BANDANA) for those tails."""
    root = shapes.root("hat_bandana", "shipfaced.hat.bandana")
    p = shapes.Part("Body", smooth=True)
    p.lathe([
        (0.0, 0.0, "crew_0"),
        (0.214, 0.0, "crew_0"),      # the rolled band round the brow
        (0.224, 0.022, "crew_0"),
        (0.214, 0.046, "canvas"),    # a pale stripe
        (0.208, 0.062, "crew_0"),    # the cloth over the crown: broad shoulders, a flat top
        (0.2, 0.12, "crew_0"),
        (0.178, 0.172, "crew_0"),
        (0.135, 0.208, "crew_0"),
        (0.07, 0.226, "crew_0"),
        (0.0, 0.231, "crew_0"),
    ], sides=12)
    knot = Vector((0, 0.205, 0.06))
    p.ball((0.05, 0.04, 0.045), at=knot, swatch="crew_0", u=8, v=4)
    for side in (-1, 1):
        tip = Vector((side * 0.272, 0.245, 0.058))
        d = tip - knot
        p.box((0.012, 0.05, d.length), at=(knot + tip) * 0.5, rot=_rot_to(d), swatch="crew_0", taper=2.0)
    p.finish(root)
    return root


def tricorn():
    """A dark felt three-cornered hat: a low round crown and a wide brim folded up on three sides into solid flaps,
    one point forward, the flaps' top edges trimmed and a cockade on the front-left flap in the player's colour.
    Wider than the other hats (TRICORN), because a triangle that holds the head is that wide."""
    root = shapes.root("hat_tricorn", "shipfaced.hat.tricorn")
    p = shapes.Part("Body", seed=31, wonk_deg=0.0)
    p.lathe([
        (0.0, 0.0, "felt"),
        (0.2, 0.0, "felt"),          # the crown, low and round
        (0.19, 0.13, "felt"),
        (0.165, 0.192, "felt"),
        (0.1, 0.232, "felt"),
        (0.0, 0.24, "felt"),
    ], sides=12)
    # The flaps stand on the brim's three edges, leaning out. The head sits nearer the back edge than the front
    # point, as on a real tricorn; each flap's outer face clears the crown.
    height, thick, lean, overrun = 0.14, 0.03, math.radians(24), 0.03
    corners = [Vector((0.0, -0.325, 0.0)), Vector((0.33, 0.188, 0.0)), Vector((-0.33, 0.188, 0.0))]
    cockade = None
    for i in range(3):
        a, b = corners[i], corners[(i + 1) % 3]
        d = b - a
        yaw = math.atan2(d.y, d.x)
        rot = (lean, 0.0, yaw)
        turn = Euler(rot, "XYZ").to_matrix()
        outward = Vector((math.sin(yaw), -math.cos(yaw), 0.0))
        centre = (a + b) * 0.5 + outward * (math.sin(lean) * height * 0.5) + Vector((0, 0, math.cos(lean) * height * 0.5))
        length = d.length + 2 * overrun
        p.box((length, thick, height), at=centre, rot=rot, swatch="felt")
        p.box((length, thick + 0.008, 0.026), at=centre + turn @ Vector((0, 0, height * 0.5 - 0.012)), rot=rot,
              swatch="crew_0")
        if i == 2:                   # the front-left flap, near the front point
            cockade = (centre + turn @ Vector((length * 0.5 - 0.1, -thick * 0.5, -0.005)), turn @ Vector((0, -1, 0)))
    at, out = cockade
    p.ico((0.045, 0.045, 0.014), at=at + out * 0.006, rot=_rot_to(out), swatch="crew_0", detail=1)
    p.ico((0.016, 0.016, 0.008), at=at + out * 0.018, rot=_rot_to(out), swatch="canvas", detail=1)
    p.finish(root)
    return root


def cap():
    """A knitted watch cap in the player's colour: a pale turned-up cuff, one pale stripe, a bobble on top."""
    root = shapes.root("hat_cap", "shipfaced.hat.cap")
    p = shapes.Part("Body", smooth=True)
    p.lathe([
        (0.0, 0.0, "crew_0"),
        (0.216, 0.0, "canvas"),      # the cuff
        (0.226, 0.042, "canvas"),
        (0.218, 0.085, "crew_0"),
        (0.2, 0.09, "crew_0"),       # the knit above it
        (0.198, 0.15, "canvas"),     # a stripe
        (0.19, 0.178, "crew_0"),
        (0.166, 0.24, "crew_0"),
        (0.12, 0.29, "crew_0"),
        (0.06, 0.316, "crew_0"),
        (0.0, 0.324, "crew_0"),
    ], sides=12)
    p.ball((0.058, 0.058, 0.052), at=(0, 0, 0.336), swatch="canvas", u=8, v=6)
    p.finish(root)
    return root


def pot():
    """A cook's iron pot worn upside down: a rolled lip, an enamel band in the player's colour, two ear handles."""
    root = shapes.root("hat_pot", "shipfaced.hat.pot")
    p = shapes.Part("Body", seed=41, wonk_deg=0.0)
    p.lathe([
        (0.0, 0.0, "iron_dark"),     # the open mouth, seen from under
        (0.228, 0.0, "iron"),        # the lip
        (0.228, 0.026, "iron"),
        (0.205, 0.032, "iron"),
        (0.205, 0.085, "crew_0"),    # enamel band
        (0.205, 0.13, "iron"),
        (0.198, 0.228, "iron_dark"), # the pot's bottom, now its top
        (0.0, 0.232, "iron_dark"),
    ], sides=12)
    for side in (-1, 1):                    # a loop handle each side
        loop = [(0.2, -0.05), (0.234, -0.036), (0.234, 0.036), (0.2, 0.05)]
        for (x0, y0), (x1, y1) in zip(loop, loop[1:]):
            _bar(p, (side * x0, y0, 0.18), (side * x1, y1, 0.18), 0.02, "iron_dark")
    p.finish(root)
    return root


def bucket():
    """A tin bucket worn upside down, not the green bailing bucket: tapered, a band in the player's colour, a dark
    hoop, and its wire handle standing up over the top."""
    root = shapes.root("hat_bucket", "shipfaced.hat.bucket")
    p = shapes.Part("Body", seed=51, wonk_deg=0.0)
    p.lathe([
        (0.0, 0.0, "iron_dark"),     # the open mouth, seen from under
        (0.214, 0.0, "tin"),         # rolled rim
        (0.219, 0.018, "tin"),
        (0.209, 0.03, "tin"),
        (0.2, 0.075, "crew_0"),      # painted band
        (0.188, 0.14, "tin"),
        (0.172, 0.215, "iron_dark"), # hoop
        (0.17, 0.23, "tin"),
        (0.158, 0.29, "tin"),        # the bucket's bottom, now its top
        (0.0, 0.294, "tin"),
    ], sides=12)
    lug = 0.215
    for side in (-1, 1):
        p.box((0.02, 0.04, 0.04), at=(side * lug, 0, 0.05), swatch="iron_dark")
    path = [(lug + 0.008, 0.05), (0.198, 0.2), (0.17, 0.3), (0.06, 0.335)]
    path = path + [(-x, z) for x, z in reversed(path)]
    for (x0, z0), (x1, z1) in zip(path, path[1:]):
        _bar(p, (x0, 0, z0), (x1, 0, z1), 0.012, "iron_dark")
    p.finish(root)
    return root


SPECS = {"bandana": BANDANA, "tricorn": TRICORN}   # any hat not named here uses SPEC
BUILDERS = {"bandana": bandana, "tricorn": tricorn, "cap": cap, "pot": pot, "bucket": bucket}
