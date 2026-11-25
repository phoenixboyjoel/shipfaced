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
ORDER = ["bandana", "tricorn", "cap", "pot", "bucket"]   # hat number 1 to 5


def _rot_to(direction):
    """The rotation that turns a shape's +z toward `direction`."""
    return tuple(Vector(direction).normalized().to_track_quat("Z", "Y").to_euler())


def _bar(part, a, b, thick, swatch):
    """A square bar from a to b."""
    a, b = Vector(a), Vector(b)
    part.box((thick, thick, (b - a).length + thick), at=(a + b) * 0.5, rot=_rot_to(b - a), swatch=swatch)


def bandana():
    """A pirate's head scarf in the player's colour with pale spots, knotted at the back with two short tails flying."""
    root = shapes.root("hat_bandana", "shipfaced.hat.bandana")
    p = shapes.Part("Body", smooth=True)
    rx, ry, rz, fwd = 0.207, 0.222, 0.235, -0.02
    p.ball((rx, ry, rz), at=(0, fwd, 0), swatch="crew_0", u=12, v=8)
    p.cut_below(0.0, "crew_0")
    for az, el in ((-90, 35), (-40, 62), (-140, 62), (0, 25), (180, 25)):
        a, e = math.radians(az), math.radians(el)
        n = Vector((math.cos(e) * math.cos(a) / rx, math.cos(e) * math.sin(a) / ry, math.sin(e) / rz))
        at = Vector((rx * math.cos(e) * math.cos(a), ry * math.cos(e) * math.sin(a) + fwd, rz * math.sin(e)))
        p.ico((0.026, 0.026, 0.009), at=at, rot=_rot_to(n), swatch="canvas", detail=1)
    p.ball((0.055, 0.042, 0.048), at=(0, 0.198, 0.07), swatch="crew_0", u=8, v=4)
    for side in (-1, 1):
        p.box((0.065, 0.012, 0.11), at=(side * 0.12, 0.17, 0.05), rot=(0.75, 0, side * 1.2), swatch="crew_0", taper=0.5)
    p.finish(root)
    return root


def tricorn():
    """A dark felt three-cornered hat, one corner forward, its band, top trim and cockade in the player's colour."""
    root = shapes.root("hat_tricorn", "shipfaced.hat.tricorn")
    p = shapes.Part("Body", seed=31, wonk_deg=0.6)
    p.cyl(0.2, 0.16, at=(0, 0, 0.08), swatch="felt", sides=10, top=0.168)              # the crown
    p.ball((0.168, 0.168, 0.08), at=(0, 0, 0.16), swatch="felt", u=10, v=4)
    p.cyl(0.182, 0.03, at=(0, 0, 0.13), swatch="crew_0", sides=10, top=0.176, caps=False)  # its band
    # The brim turned up into three walls, each bowed a little and dipping in the middle so the corners curl up,
    # one corner pointing forward (-y), trimmed along the top in the player's colour. Shifted back a touch so the
    # bounds stay centred on the crown.
    corner_r, mid_r, height, lean, curl = 0.232, 0.204, 0.11, math.radians(16), math.radians(15)
    back = Vector((0, 0.012, 0))
    corners = [Vector((corner_r * math.cos(math.radians(a)), corner_r * math.sin(math.radians(a)), 0)) + back
               for a in (-90, 30, 150)]
    cockade = None
    for i in range(3):
        a, b = corners[i], corners[(i + 1) % 3]
        normal = math.radians(-30 + 120 * i)
        mid = Vector((mid_r * math.cos(normal), mid_r * math.sin(normal), 0)) + back
        for start, end, tilt in ((a, mid, curl), (mid, b, -curl)):
            d = end - start
            rot = (lean, tilt, math.atan2(d.y, d.x))
            turn = Euler(rot, "XYZ").to_matrix()
            centre = (start + end) * 0.5 + Vector((0, 0, 0.004 + height * 0.5 + d.length * 0.5 * math.sin(curl)))
            p.box((d.length + 0.016, 0.022, height), at=centre, rot=rot, swatch="felt")
            p.box((d.length + 0.022, 0.03, 0.02), at=centre + turn @ Vector((0, 0, height * 0.5)), rot=rot,
                  swatch="crew_0")
            if i == 2 and end is b:     # the front-left wall, near the front corner
                cockade = (centre + turn @ Vector((0.02, -0.011, 0.0)), turn @ Vector((0, -1, 0)))
    at, out = cockade
    p.ico((0.042, 0.042, 0.014), at=at + out * 0.006, rot=_rot_to(out), swatch="crew_0", detail=1)
    p.ico((0.015, 0.015, 0.008), at=at + out * 0.018, rot=_rot_to(out), swatch="canvas", detail=1)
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


BUILDERS = {"bandana": bandana, "tricorn": tricorn, "cap": cap, "pot": pot, "bucket": bucket}
