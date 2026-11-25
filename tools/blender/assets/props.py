"""Hard-surface props. Each is authored at exactly the size of the game's collider for it (DinghyBuilder.LooseProps,
where Unity's y is Blender's z), centred on the origin, because the game hangs the model under the grey-box body
without moving or scaling it."""

from sf_kit import shapes


def crate():
    """0.6 m cargo crate: a pale box inside a darker frame, a diagonal brace on each side, an iron corner or two."""
    root = shapes.root("crate", "shipfaced.prop.crate")
    p = shapes.Part("Body", seed=11, wonk_deg=0.8)
    outer, beam = 0.585, 0.075
    inner = outer - 0.05
    p.box((inner, inner, inner), swatch="crate")
    edge = (outer - beam) * 0.5
    for a in (-1, 1):
        for b in (-1, 1):
            p.box((beam, beam, outer), at=(a * edge, b * edge, 0), swatch="crate_dark")
            p.box((outer - 2 * beam, beam, beam), at=(0, a * edge, b * edge), swatch="crate_dark")
            p.box((beam, outer - 2 * beam, beam), at=(a * edge, 0, b * edge), swatch="crate_dark")
    # A brace across each of the four sides, alternating direction.
    span = (outer - 2 * beam) * 1.3
    face = inner * 0.5 + 0.008
    for i, (x, y, yaw) in enumerate(((0, -face, 0.0), (face, 0, 1.5708), (0, face, 0.0), (-face, 0, 1.5708))):
        tilt = 0.785 if i % 2 == 0 else -0.785
        rot = (0, tilt, 0) if yaw == 0.0 else (tilt, 0, 0)
        size = (span, 0.02, 0.06) if yaw == 0.0 else (0.02, span, 0.06)
        p.box(size, at=(x, y, 0), rot=rot, swatch="plank")
    p.finish(root)
    return root


CRATE = dict(budget=600, size=(0.6, 0.6, 0.6), centre="origin", parts=["Body"])


def bucket():
    """A green pail, 0.30 m across and 0.25 m tall: tapered, open, dark inside, an iron band and two rope lugs."""
    root = shapes.root("bucket", "shipfaced.prop.bucket")
    p = shapes.Part("Body", seed=7, wonk_deg=0.0)
    h, wall = 0.25, 0.014
    base, rim = 0.108, 0.138
    z0, z1 = -h * 0.5, h * 0.5
    floor = z0 + 0.02
    p.lathe([
        (0.0, z0, "bucket_dark"),            # underside
        (base, z0, "bucket"),                # outer wall, lower
        (base + 0.012, z0 + 0.085, "iron"),  # the band
        (base + 0.02, z0 + 0.12, "bucket"),  # outer wall, upper
        (rim, z1, "bucket"),                 # rim top
        (rim - wall, z1, "bucket_dark"),     # inner wall
        (base - wall, floor, "bucket_dark"), # inner floor
        (0.0, floor, "bucket_dark"),
    ], sides=10)
    for side in (-1, 1):
        p.box((0.022, 0.05, 0.05), at=(side * (rim - 0.004), 0, z1 - 0.045), swatch="iron_dark")
        p.box((0.014, 0.085, 0.014), at=(side * (rim + 0.004), 0, z1 - 0.065), swatch="rope")
    p.finish(root)
    return root


BUCKET = dict(budget=400, size=(0.3, 0.3, 0.25), centre="origin", parts=["Body"])
