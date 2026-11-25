"""Hard-surface props. Each is authored at exactly the size of the game's collider for it (DinghyBuilder.LooseProps,
where Unity's y is Blender's z), centred on the origin, because the game hangs the model under the grey-box body
without moving or scaling it."""

from sf_kit import shapes


def crate():
    """0.6 m cargo crate: slatted sides in two tones inside a darker frame, a brace across each side, iron nails."""
    root = shapes.root("crate", "shipfaced.prop.crate")
    p = shapes.Part("Body", seed=11, wonk_deg=0.8)
    outer, beam = 0.585, 0.075
    inner = outer - 0.09
    p.box((inner, inner, inner), swatch="wood_dark")       # what shows through the gaps between slats
    edge = (outer - beam) * 0.5
    for a in (-1, 1):
        for b in (-1, 1):
            p.box((beam, beam, outer), at=(a * edge, b * edge, 0), swatch="crate_dark")
            p.box((outer - 2 * beam, beam, beam), at=(0, a * edge, b * edge), swatch="crate_dark")
            p.box((beam, outer - 2 * beam, beam), at=(a * edge, 0, b * edge), swatch="crate_dark")
    # Three slats on each of the six faces, alternating tone, with a thin gap between them.
    open_span = outer - 2 * beam
    slat = open_span / 3.0 - 0.008
    face = inner * 0.5 + 0.004
    tones = ("crate", "crate_light", "crate")
    for k in range(3):
        off = (k - 1) * (open_span / 3.0)
        for s in (-1, 1):
            p.box((slat, 0.012, open_span), at=(off, s * face, 0), swatch=tones[k])       # front and back
            p.box((0.012, slat, open_span), at=(s * face, off, 0), swatch=tones[k])       # sides
            p.box((slat, open_span, 0.012), at=(off, 0, s * face), swatch=tones[k])       # top and bottom
    # A brace across each of the four sides, alternating direction, nailed at both ends.
    span = open_span * 1.3
    out = face + 0.010
    reach = open_span * 0.42
    for i, (x, y, along_x) in enumerate(((0, -out, True), (out, 0, False), (0, out, True), (-out, 0, False))):
        tilt = 0.785 if i % 2 == 0 else -0.785
        if along_x:
            p.box((span, 0.016, 0.06), at=(x, y, 0), rot=(0, tilt, 0), swatch="plank")
        else:
            p.box((0.016, span, 0.06), at=(x, y, 0), rot=(tilt, 0, 0), swatch="plank")
        for end_ in (-1, 1):
            # The brace runs corner to corner; which corner is up depends on the tilt and the side.
            rise = -end_ * (1 if tilt > 0 else -1) if along_x else end_ * (1 if tilt > 0 else -1)
            nx = x + (end_ * reach if along_x else (0.008 if x > 0 else -0.008))
            ny = y + ((0.008 if y > 0 else -0.008) if along_x else end_ * reach)
            p.box((0.028, 0.028, 0.028), at=(nx, ny, rise * reach), swatch="iron_dark")
    p.finish(root)
    return root


CRATE = dict(budget=900, size=(0.6, 0.6, 0.6), centre="origin", parts=["Body"])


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
