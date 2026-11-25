"""The sailor, every player's body (design 6.6, process B4). Rigid parts only, like the Scuttler: the game moves them
(bob, floppy arms, a jaw that drops, rattling pupils). It stands in the player's capsule (1.7 m tall, radius 0.3,
centred on the origin), front toward -Y: feet flat at z = -0.85, the top of the head at or under z = +0.85. The arms
hang a little wider than the capsule, which is why SPEC's x is 0.75 (the capsule is the body the rules use; the
model is only drawn).

Parts every variant has, by these exact names, each with its origin at its joint: Body (origin at the model's
origin), EyeL, EyeR (eye centre), PupilL, PupilR (children of their eye, resting 0.72 of the eye's radius in front
of its centre, as the Scuttler's do), Jaw (hinge), ArmL, ArmR (shoulder), ForearmL, ForearmR (children of their arm,
elbow), FootL, FootR (where the leg leaves the body; a foot carries its own short leg). Empties: HatSocket, a child
of Body on top of the head, where a hat's origin goes (see hats.ROOM), and HandR, a child of ForearmR at the middle
of the right hand.

Colour: the parts that take the player's colour (the body, arms and feet) are painted crew_0 and the game swaps that
swatch for crew_<colour>. Face, hands and eyes are fixed colours; the shirt stripes and the belt are clothing.

Three variants for the owner to choose between, as with the Scuttler; PICK is the one the game gets. a: a plain bean.
b: taller and thinner with a big jaw. c: short and wide with tiny legs.
"""

import math

from mathutils import Vector

from assets import hats
from sf_kit import shapes

PICK = "a"
PARTS = ["Body", "EyeL", "EyeR", "PupilL", "PupilR", "Jaw", "ArmL", "ForearmL", "ArmR", "ForearmR", "FootL", "FootR",
         "HatSocket", "HandR"]
SPEC = dict(budget=2000, size=(0.75, 0.6, 1.7), centre="origin", centre_slack=0.06, parts=PARTS)
FLOOR = -0.85
C, BELT, SHIRT = "crew_0", "wood_dark", "canvas"


def _rot_to(direction):
    return tuple(Vector(direction).normalized().to_track_quat("Z", "Y").to_euler())


def _limb(part, a, b, radius, swatch, u=8, v=5):
    """A smooth sausage from a to b."""
    a, b = Vector(a), Vector(b)
    part.ball((radius, radius, (b - a).length * 0.5 + radius * 0.5), at=(a + b) * 0.5, rot=_rot_to(b - a),
              swatch=swatch, u=u, v=v)


def _radius_at(profile, z):
    pts = [(r, pz) for r, pz, _ in profile]
    for (r0, z0), (r1, z1) in zip(pts, pts[1:]):
        if z0 <= z <= z1 and z1 > z0:
            return r0 + (r1 - r0) * (z - z0) / (z1 - z0)
    return 0.0


def socket_height(profile, room=hats.ROOM, step=0.005):
    """The lowest height at which the head above it fits inside a hat's ROOM (radius across, height up)."""
    radius, height = room
    pts = [(r, z) for r, z, _ in profile]
    samples = [(r0 + (r1 - r0) * k / 8.0, z0 + (z1 - z0) * k / 8.0)
               for (r0, z0), (r1, z1) in zip(pts, pts[1:]) for k in range(9)]
    top = max(z for _, z in pts)

    def fits(base):
        for r, z in samples:
            h = z - base
            if h <= 0:
                continue
            if h >= height or r > radius * math.sqrt(1.0 - (h / height) ** 2):
                return False
        return True

    base = top
    while fits(base - step):
        base -= step
    return round(base, 4)


def _sailor(v):
    root = shapes.root("sailor", "shipfaced.character.sailor")
    profile, depth = v["profile"], v["depth"]

    def front(z):
        """How far forward the body's surface is at height z (the body is a little shallower than it is wide)."""
        return _radius_at(profile, z) * depth

    # ---- body: one bean from the hips to the crown, a belt and a striped shirt, a pale face ----
    b = shapes.Part("Body", smooth=True)
    for vert in b.lathe(profile, sides=16):
        vert.co.y *= depth
    fx, fy, fz = v["face"]
    face_z = v["face_z"]
    face_y = -front(face_z) + fy - 0.02
    b.ball((fx, fy, fz), at=(0, face_y, face_z), swatch="skin", u=10, v=6)

    def surface(z):
        """The face's front at height z, or the body's where the face does not reach."""
        t = (z - face_z) / fz
        on_face = face_y - fy * math.sqrt(1.0 - t * t) if abs(t) < 1.0 else 0.0
        return min(-front(z), on_face)

    mz, (mx, my, mh) = v["mouth_z"], v["mouth"]
    b.ball((mx, my, mh), at=(0, surface(mz) + my - 0.012, mz), swatch="black", u=10, v=5)
    for x in v.get("buck_teeth", ()):
        b.box((0.034, 0.016, 0.04), at=(x, surface(mz) - 0.006, mz + mh * 0.35), swatch="tooth", taper=0.75)
    nz = v["nose_z"]
    b.ball((0.034, 0.03, 0.03), at=(0, surface(nz) - 0.012, nz), swatch="skin_dark", u=8, v=4)
    body = b.finish(root)
    shapes.marker("HatSocket", body, (0, 0, socket_height(profile)))

    # ---- eyes: big googly balls on the face, pupils as the Scuttler's ----
    ex, ez, er = v["eyes"]
    for name, side in (("L", -1), ("R", 1)):
        centre = (side * ex, surface(ez) + er * 0.3, ez)
        eye = shapes.Part("Eye" + name, smooth=True)
        eye.ball((er, er, er), at=centre, swatch="eye_white", u=12, v=7)
        eye_ob = eye.finish(root, pivot=centre)
        pupil = shapes.Part("Pupil" + name, smooth=True)
        rest = (0.0, -0.72 * er, 0.0)
        pupil.ball((0.42 * er, 0.3 * er, 0.42 * er), at=rest, swatch="black", u=8, v=4)
        pupil.finish(eye_ob, pivot=rest)

    # ---- jaw: the chin, hinged behind the mouth ----
    jx, jy, jh = v["jaw"]
    jz = mz - mh * 0.55
    hinge = (0, surface(mz) + 0.07, mz + 0.01)
    j = shapes.Part("Jaw", smooth=True)
    j.ball((jx, jy, jh), at=(0, surface(jz) + jy - v["jaw_out"], jz), swatch="skin", u=10, v=6)
    for x in v.get("under_teeth", ()):
        j.box((0.036, 0.018, 0.05), at=(x, surface(jz) - v["jaw_out"] + 0.02, jz + jh * 0.9), swatch="tooth", taper=0.6)
    j.finish(root, pivot=hinge)

    # ---- arms: shoulder to elbow, elbow to a mitten hand, hanging loose ----
    shoulder, elbow, wrist = (Vector(p) for p in v["arm"])
    up_r, fore_r, hand_r = v["arm_r"]
    for name, side in (("L", -1), ("R", 1)):
        flip = Vector((side, 1, 1))
        s, e, w = (p * flip for p in (shoulder, elbow, wrist))
        hand = w + (w - e).normalized() * hand_r * 0.6
        arm = shapes.Part("Arm" + name, smooth=True)
        _limb(arm, s, e, up_r, C)
        arm_ob = arm.finish(root, pivot=s)
        fore = shapes.Part("Forearm" + name, smooth=True)
        _limb(fore, e - s, w - s, fore_r, C)
        fore.ball((hand_r, hand_r * 0.8, hand_r * 1.1), at=hand - s, swatch="skin", u=8, v=5)
        fore_ob = fore.finish(arm_ob, pivot=e - s)
        if name == "R":
            shapes.marker("HandR", fore_ob, hand - e)

    # ---- feet: a shoe each, flat on the floor, on a short leg where the variant has one ----
    hip, ankle = (Vector(p) for p in v["leg"])
    (sx, sy, sz), leg_r = v["shoe"], v["leg_r"]
    for name, side in (("L", -1), ("R", 1)):
        flip = Vector((side, 1, 1))
        h, a = hip * flip, ankle * flip
        f = shapes.Part("Foot" + name, smooth=True)
        if leg_r:
            _limb(f, h, a, leg_r, C, u=6, v=5)
        f.ball((sx, sy, sz), at=(a.x, a.y - sy * 0.35, FLOOR + sz * 0.8), swatch=C, u=10, v=6)
        f.cut_below(FLOOR, BELT)
        f.finish(root, pivot=h)
    return root


def _crown(r0, z0, top, steps=6):
    """The top of the head: a quarter ellipse from (r0, z0), where the side is upright, round to the crown at `top`."""
    return [(r0 * math.cos(math.pi * 0.5 * k / steps), z0 + (top - z0) * math.sin(math.pi * 0.5 * k / steps), C)
            for k in range(steps + 1)]


def _shirt(r_belt, z_belt, stripes):
    """The belt band and the shirt stripes for a profile: (r, z, swatch) points."""
    out = [(r_belt, z_belt, BELT), (r_belt, z_belt + 0.07, C)]
    for r, z in stripes:
        out += [(r, z, SHIRT), (r - 0.003, z + 0.04, C)]
    return out


def variant_a():
    """A plain bean: one smooth jelly bean in the player's colour, a pale face, two big eyes, two buck teeth."""
    profile = ([(0.0, -0.78, C), (0.15, -0.765, C), (0.225, -0.715, C), (0.262, -0.62, C), (0.272, -0.47, C)]
               + _shirt(0.276, -0.33, [(0.262, -0.13), (0.25, 0.03)])
               + [(0.232, 0.26, C), (0.218, 0.44, C)] + _crown(0.212, 0.54, 0.845))
    return _sailor(dict(
        profile=profile, depth=0.9,
        face=(0.18, 0.12, 0.2), face_z=0.43,
        eyes=(0.082, 0.51, 0.09),
        mouth_z=0.3, mouth=(0.085, 0.035, 0.04), buck_teeth=(-0.02, 0.02), nose_z=0.4,
        jaw=(0.1, 0.06, 0.04), jaw_out=0.012,
        arm=((0.205, 0.0, 0.16), (0.29, 0.0, -0.14), (0.305, -0.03, -0.44)), arm_r=(0.042, 0.038, 0.058),
        leg=((0.1, -0.02, -0.74), (0.11, -0.02, -0.79)), leg_r=0.0, shoe=(0.085, 0.13, 0.065),
    ))


def variant_b():
    """Lanky: taller and thinner, long arms, legs showing, and a big underbitten jaw with two teeth up."""
    profile = ([(0.0, -0.63, C), (0.12, -0.615, C), (0.18, -0.56, C), (0.2, -0.45, C)]
               + _shirt(0.205, -0.32, [(0.2, -0.13), (0.195, 0.03)])
               + [(0.188, 0.3, C), (0.18, 0.5, C)] + _crown(0.176, 0.6, 0.85))
    return _sailor(dict(
        profile=profile, depth=0.95,
        face=(0.15, 0.11, 0.19), face_z=0.47,
        eyes=(0.07, 0.56, 0.078),
        mouth_z=0.37, mouth=(0.1, 0.04, 0.045), nose_z=0.47,
        jaw=(0.14, 0.1, 0.07), jaw_out=0.05, under_teeth=(-0.045, 0.045),
        arm=((0.17, 0.0, 0.2), (0.245, 0.0, -0.08), (0.265, -0.03, -0.36)), arm_r=(0.034, 0.031, 0.055),
        leg=((0.085, 0.0, -0.58), (0.09, 0.0, -0.78)), leg_r=0.04, shoe=(0.075, 0.12, 0.06),
    ))


def variant_c():
    """Tubby: short and wide on tiny legs, eyes far apart, a wide chin."""
    profile = ([(0.0, -0.72, C), (0.17, -0.71, C), (0.25, -0.665, C), (0.29, -0.57, C), (0.305, -0.44, C)]
               + _shirt(0.31, -0.33, [(0.3, -0.15), (0.288, 0.0)])
               + [(0.27, 0.2, C), (0.258, 0.36, C)] + _crown(0.25, 0.46, 0.74))
    return _sailor(dict(
        profile=profile, depth=0.8,
        face=(0.21, 0.1, 0.17), face_z=0.3,
        eyes=(0.1, 0.37, 0.092),
        mouth_z=0.18, mouth=(0.12, 0.035, 0.04), nose_z=0.27,
        jaw=(0.14, 0.06, 0.042), jaw_out=0.015,
        arm=((0.24, -0.03, 0.08), (0.29, -0.1, -0.12), (0.3, -0.14, -0.32)), arm_r=(0.042, 0.038, 0.058),
        leg=((0.12, 0.0, -0.68), (0.125, 0.0, -0.78)), leg_r=0.035, shoe=(0.085, 0.12, 0.06),
    ))


VARIANTS = {"a": variant_a, "b": variant_b, "c": variant_c}


def build():
    return VARIANTS[PICK]()
