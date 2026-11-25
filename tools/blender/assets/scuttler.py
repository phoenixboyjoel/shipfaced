"""The Scuttler, the mascot. Rigid parts only: the game moves them (Game/Scuttler.cs). It stands in the game's
capsule for it (radius 0.13, height 0.5, centred on the origin), front toward -Y: its feet and head fit the capsule,
the hands of the variant in the game (a) reach about 2 cm past it, and the ears and pincers of b and c further
(the capsule is the body the rules use; the model is only drawn).

Parts every variant has, by these exact names: Body, EyeL, EyeR, PupilL (child of EyeL), PupilR (child of EyeR),
Jaw (hinge at its origin), ArmL, ArmR (shoulder at the origin). The game rattles the pupils, flaps the jaw and
flails the arms during the wind-up.

Three variants were made for the owner to choose between; Joel picked a, the bean, on 2026-11-24. PICK is the one
the game gets. b and c are kept for the review sheet only.
"""

import math

from sf_kit import shapes

PICK = "a"
PARTS = ["Body", "EyeL", "EyeR", "PupilL", "PupilR", "Jaw", "ArmL", "ArmR"]
SPEC = dict(budget=1500, size=(0.5, 0.36, 0.52), centre="origin", centre_slack=0.06, parts=PARTS)


def _eyes(root, at_x, at_y, at_z, radius_l, radius_r=None):
    """Two white eyeballs with a black pupil each. The pupil rests 0.72 of a radius in front of the eye's centre,
    which is where the grey-box pupil sat, so the game's rattle carries over."""
    radius_r = radius_l if radius_r is None else radius_r
    for name, side, radius in (("L", -1, radius_l), ("R", 1, radius_r)):
        eye = shapes.Part("Eye" + name, smooth=True)
        centre = (side * at_x, at_y, at_z)
        eye.ball((radius, radius, radius), at=centre, swatch="eye_white", u=10, v=6)
        eye_ob = eye.finish(root, pivot=centre)
        pupil = shapes.Part("Pupil" + name, smooth=True)
        rest = (0.0, -0.72 * radius, 0.0)
        pupil.ball((0.42 * radius, 0.3 * radius, 0.42 * radius), at=rest, swatch="black", u=8, v=4)
        pupil.finish(eye_ob, pivot=rest)


def _arm(root, name, side, shoulder, length, swatch, hand, faceted=False):
    arm = shapes.Part("Arm" + name, smooth=not faceted)
    sx, sy, sz = shoulder
    mid = (side * (abs(sx) + 0.01), sy, sz - length * 0.5)
    tip = (side * (abs(sx) + 0.014), sy - 0.012, sz - length)
    if faceted:
        arm.box((0.045, 0.045, length), at=mid, swatch=swatch, taper=0.8)
        arm.ico((0.045, 0.045, 0.04), at=tip, swatch=hand, detail=1)
    else:
        arm.ball((0.028, 0.03, length * 0.55), at=mid, swatch=swatch, u=8, v=5)
        arm.ball((0.033, 0.038, 0.033), at=tip, swatch=hand, u=8, v=5)
    arm.finish(root, pivot=(side * abs(sx), sy, sz))


def variant_a():
    """Bean: a smooth pear with a pale belly, two huge eyes, an underbite with two teeth, stubby arms."""
    root = shapes.root("scuttler", "shipfaced.creature.scuttler")
    b = shapes.Part("Body", smooth=True)
    b.ball((0.135, 0.12, 0.2), at=(0, 0, -0.03), swatch="scuttler", u=16, v=10, taper=0.72)
    b.ball((0.088, 0.05, 0.1), at=(0, -0.082, -0.1), swatch="scuttler_belly", u=10, v=6)
    b.ball((0.075, 0.03, 0.036), at=(0, -0.1, -0.005), swatch="black", u=10, v=5)          # the mouth behind the jaw
    for side in (-1, 1):
        b.ball((0.05, 0.075, 0.022), at=(side * 0.062, -0.035, -0.227), swatch="scuttler_dark", u=8, v=4)
    for x, z, lean in ((-0.035, 0.168, 0.35), (0.0, 0.178, 0.0), (0.035, 0.168, -0.35)):   # a tuft
        b.cyl(0.022, 0.085, at=(x, 0.0, z + 0.02), rot=(0, -lean, 0), swatch="scuttler_dark", sides=5, top=0.0)
    b.finish(root)
    _eyes(root, 0.064, -0.088, 0.085, 0.066)
    hinge = (0, -0.07, -0.03)
    j = shapes.Part("Jaw", smooth=True)
    j.ball((0.088, 0.055, 0.03), at=(0, -0.105, -0.04), swatch="scuttler_dark", u=10, v=5)
    for x in (-0.034, 0.034):
        j.box((0.024, 0.016, 0.034), at=(x, -0.142, -0.012), swatch="tooth", taper=0.6)
    j.finish(root, pivot=hinge)
    for name, side in (("L", -1), ("R", 1)):
        _arm(root, name, side, (0.104, -0.02, 0.0), 0.11, "scuttler", "scuttler_dark")
    return root


def variant_b():
    """Gremlin: a faceted lump with big bat ears, one eye much larger than the other, one snaggle tooth."""
    root = shapes.root("scuttler", "shipfaced.creature.scuttler")
    b = shapes.Part("Body", seed=3, wonk_deg=3.0)
    b.ico((0.13, 0.115, 0.19), at=(0, 0, -0.04), swatch="scuttler", detail=2, taper=0.8)
    b.ico((0.08, 0.045, 0.085), at=(0, -0.08, -0.1), swatch="scuttler_belly", detail=1)
    b.ico((0.07, 0.03, 0.034), at=(0, -0.098, -0.01), swatch="black", detail=1)
    for side in (-1, 1):
        b.cyl(0.05, 0.17, at=(side * 0.15, 0.01, 0.13), rot=(0, side * 0.95, 0), swatch="scuttler_dark", sides=4, top=0.0)
        b.box((0.085, 0.12, 0.035), at=(side * 0.06, -0.03, -0.232), swatch="scuttler_dark", taper=0.7)
    b.finish(root)
    _eyes(root, 0.06, -0.086, 0.08, 0.078, 0.05)
    hinge = (0, -0.07, -0.03)
    j = shapes.Part("Jaw", seed=5, wonk_deg=2.0)
    j.box((0.16, 0.085, 0.04), at=(0, -0.1, -0.045), swatch="scuttler_dark", taper=0.8)
    j.box((0.03, 0.018, 0.05), at=(0.03, -0.138, -0.008), swatch="tooth", taper=0.4)
    j.finish(root, pivot=hinge)
    for name, side in (("L", -1), ("R", 1)):
        _arm(root, name, side, (0.118, -0.01, -0.01), 0.12, "scuttler", "scuttler_dark", faceted=True)
    return root


def variant_c():
    """Stalk-eye: a low wide body with a spiked back, eyes up on stalks, and two pincers."""
    root = shapes.root("scuttler", "shipfaced.creature.scuttler")
    b = shapes.Part("Body", seed=9, wonk_deg=2.0)
    b.ico((0.145, 0.125, 0.125), at=(0, 0, -0.115), swatch="scuttler", detail=2)
    b.ico((0.09, 0.05, 0.07), at=(0, -0.085, -0.14), swatch="scuttler_belly", detail=1)
    b.ico((0.08, 0.03, 0.03), at=(0, -0.11, -0.085), swatch="black", detail=1)
    for side in (-1, 1):
        b.cyl(0.02, 0.2, at=(side * 0.07, -0.03, 0.06), rot=(0, side * 0.12, 0), swatch="scuttler_dark", sides=6)
        b.box((0.08, 0.11, 0.03), at=(side * 0.07, -0.03, -0.234), swatch="scuttler_dark", taper=0.7)
    for i in range(4):
        angle = math.radians(40 + i * 33)
        b.cyl(0.028, 0.08, at=(0.11 * math.cos(angle), 0.06, -0.11 + 0.13 * math.sin(angle)),
              rot=(-0.5, math.pi * 0.5 - angle, 0), swatch="scuttler_dark", sides=4, top=0.0)
    b.finish(root)
    _eyes(root, 0.082, -0.04, 0.175, 0.06)
    hinge = (0, -0.075, -0.1)
    j = shapes.Part("Jaw", seed=4, wonk_deg=2.0)
    j.box((0.17, 0.08, 0.035), at=(0, -0.11, -0.115), swatch="scuttler_dark", taper=0.8)
    for x in (-0.05, 0.0, 0.05):
        j.box((0.022, 0.016, 0.03), at=(x, -0.145, -0.088), swatch="tooth", taper=0.4)
    j.finish(root, pivot=hinge)
    for name, side in (("L", -1), ("R", 1)):
        arm = shapes.Part("Arm" + name, seed=20 + side, wonk_deg=2.0)
        shoulder = (side * 0.13, -0.02, -0.1)
        arm.box((0.09, 0.04, 0.04), at=(side * 0.175, -0.04, -0.1), swatch="scuttler")
        arm.box((0.03, 0.09, 0.03), at=(side * 0.215, -0.1, -0.08), swatch="scuttler_dark", taper=0.5)
        arm.box((0.03, 0.08, 0.025), at=(side * 0.215, -0.095, -0.125), swatch="scuttler_dark", taper=0.5)
        arm.finish(root, pivot=shoulder)
    return root


VARIANTS = {"a": variant_a, "b": variant_b, "c": variant_c}


def build():
    return VARIANTS[PICK]()
