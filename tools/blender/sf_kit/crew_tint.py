"""The crew colours on a taken-in model's own image. A painted model (the bobblehead sailor, intake/sailor_b.json) has
its crew colour baked into its one texture as a red. The game has eight crew colours (palette crew_0 to crew_7,
Sim/Looks.cs colour 0 to 7), so the intake writes eight copies of the image, each with only the crew-red paint moved to
one crew colour and everything else (cream, brown, brass, white, black) left as it was.

A pixel is crew paint when its hue is within spec["hue_width_deg"] of spec["hue_deg"], its saturation is at least
spec["min_saturation"] and its value at least spec["min_value"] (HSV, on the sRGB numbers). Its weight ramps from 0 to 1
over spec["soft"] of saturation above that floor. Those of weight 0.5 or more are the core.

The edge (spec["edge_px"], default 2): a texel within edge_px of the core, not fully weighted and of value at least
min_value is often a blend of the paint
with what lies beside it (cream, brown), whose hue and saturation fall outside the test, so it would stay a red line.
Its paint share is measured instead: the local paint colour R is the mean of the core within 2 x edge_px, the local
other colour N the mean of the texels within 2 x edge_px that are more than edge_px from the core, and the share is
the texel's redness placed between N's and R's (clamped 0..1, under 0.1 counted as none), the larger of two
measures: r - (g + b) / 2, which sees the bright pink halo a red edge leaves on cream, and the same over the value,
which sees a dark shadowed red fading into bright brass (a measure gives nothing where R leans less than 0.1 further
to red than N on it). Only that share is replaced, so a
red-to-cream edge becomes a target-to-cream edge and a plain cream or brown texel beside the paint stays as it is.

A crew pixel's paint becomes the target colour times (the paint's value / the reference value), clamped, where the
reference is the spec["reference_percentile"] (default 95) percentile of the core's values: the brightest lit paint
lands on the target colour and everything darker is shaded below it.

weight and tinted are plain numpy (pixels float32 H x W x 3, sRGB 0..1); write_all needs Blender. The intake README
("Crew colours") says how to tune the numbers.
"""

import os

from . import palette

COLOURS = tuple(palette.rgb8("crew_%d" % n) for n in range(8))
KEYS = ("hue_deg", "hue_width_deg", "min_saturation", "min_value", "soft")     # required
REFERENCE_PERCENTILE = 95   # optional crew.reference_percentile
EDGE_PX = 2                 # optional crew.edge_px; 0 turns the edge rule off
MIN_SHARE = 0.1             # an edge texel with less paint share than this is left alone (JPEG noise in cream)
MIN_SPAN = 0.1              # the paint must lean this much further to red than its neighbour for the edge rule to act
JPEG_QUALITY = 90
KEEP_TOLERANCE = 2          # a texel that must not move may differ from the source by this much (of 255) per channel


def check_spec(spec):
    """The problems with a crew spec, as plain text (empty if it is good)."""
    if not isinstance(spec, dict):
        return ["crew must be an object with %s" % ", ".join(KEYS)]
    problems = ["crew has no %r" % k for k in KEYS if k not in spec]
    problems += ["crew %r is %r, not a number" % (k, spec[k]) for k in KEYS
                 if k in spec and (isinstance(spec[k], bool) or not isinstance(spec[k], (int, float)))]
    if not problems and spec["soft"] < 0:
        problems.append("crew 'soft' is %r; it must be 0 or more" % spec["soft"])
    p = spec.get("reference_percentile", REFERENCE_PERCENTILE)
    if isinstance(p, bool) or not isinstance(p, (int, float)) or not 0 < p <= 100:
        problems.append("crew 'reference_percentile' is %r; it must be a number over 0, at most 100" % (p,))
    e = spec.get("edge_px", EDGE_PX)
    if isinstance(e, bool) or not isinstance(e, int) or e < 0:
        problems.append("crew 'edge_px' is %r; it must be a whole number, 0 or more" % (e,))
    return problems


def _hsv(rgb):
    import numpy as np

    mx = rgb.max(axis=2)
    mn = rgb.min(axis=2)
    d = mx - mn
    safe = np.where(d > 0, d, 1.0)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    hue = np.where(mx == r, ((g - b) / safe) % 6.0,
                   np.where(mx == g, (b - r) / safe + 2.0, (r - g) / safe + 4.0)) * 60.0
    hue = np.where(d > 0, hue, 0.0)
    sat = np.where(mx > 0, d / np.where(mx > 0, mx, 1.0), 0.0)
    return hue.astype(np.float32), sat.astype(np.float32), mx.astype(np.float32)


def _core_weight(rgb, spec):
    """The colour test alone: H x W float32, 0..1."""
    import numpy as np

    hue, sat, val = _hsv(rgb)
    off = np.abs(((hue - float(spec["hue_deg"])) + 180.0) % 360.0 - 180.0)
    soft = float(spec["soft"])
    over = sat - float(spec["min_saturation"])
    ramp = np.clip(over / soft, 0.0, 1.0) if soft > 0 else (over >= 0).astype(np.float32)
    ramp = np.where(over >= 0, ramp, 0.0)
    w = ramp * (off <= float(spec["hue_width_deg"])) * (val >= float(spec["min_value"]))
    return w.astype(np.float32)


def _box_sum(a, r):
    """Sum of `a` (H x W, or H x W x C) over the (2r + 1)-square window round each texel, zero outside the image.
    Summed-area table in float64: the same numbers every run."""
    import numpy as np

    a = np.asarray(a, dtype=np.float64)
    pad = np.pad(a, ((r + 1, r), (r + 1, r)) + ((0, 0),) * (a.ndim - 2))
    c = pad.cumsum(axis=0).cumsum(axis=1)
    k = 2 * r + 1
    return c[k:, k:] - c[:-k, k:] - c[k:, :-k] + c[:-k, :-k]


def _redness(rgb):
    """How far a colour leans to the paint's side: r - (g + b) / 2. Brightness alone barely moves it, so the pink halo
    a painted or compressed edge leaves on cream (cream with some red in it, brighter than the red) counts as paint."""
    return rgb[..., 0] - 0.5 * (rgb[..., 1] + rgb[..., 2])


def _hue_redness(rgb):
    """The same over the colour's value: (r - (g + b) / 2) / max. Brightness drops out, so a dark shadowed red still
    stands apart from a bright brass or orange beside it (where _redness alone sees them as equally red)."""
    import numpy as np

    mx = rgb.max(axis=-1)
    return _redness(rgb) / np.maximum(mx, 1e-3)


def _crew(rgb, spec):
    """(weight, paint, core): the weight of each texel; the colour of the paint in it (the texel itself in and beside
    the core where the colour test holds, the local paint colour R on an edge texel); the core mask."""
    import numpy as np

    w0 = _core_weight(rgb, spec)
    core = w0 >= 0.5
    e = int(spec.get("edge_px", EDGE_PX))
    if e <= 0 or not core.any():
        return w0, rgb, core
    near = _box_sum(core, e) > 0
    # Partly weighted core texels too (a red-brass blend is saturated enough to pass the colour test), but never one
    # under min_value: that is what keeps a very dark red such as the pupil texel as it is.
    zone = near & (w0 < 1.0) & (rgb.max(axis=2) >= float(spec["min_value"]))
    reach = 2 * e
    n_core = _box_sum(core, reach)
    far = (~near) & (w0 == 0)
    n_far = _box_sum(far, reach)
    R = _box_sum(core[..., None] * rgb, reach) / np.maximum(n_core, 1)[..., None]
    N = _box_sum(far[..., None] * rgb, reach) / np.maximum(n_far, 1)[..., None]
    share = np.zeros(w0.shape, dtype=np.float64)
    for measure in (_redness, _hue_redness):
        qp, qr, qn = measure(rgb), measure(R), measure(N)
        span = qr - qn
        part = np.clip((qp - qn) / np.where(span > MIN_SPAN, span, 1.0), 0.0, 1.0)
        share = np.maximum(share, np.where(span > MIN_SPAN, part, 0.0))
    share = np.where((share >= MIN_SHARE) & (n_core > 0) & (n_far > 0), share, 0.0)
    edge = zone & (share > w0)
    w = np.where(edge, share, w0).astype(np.float32)
    paint = np.where(edge[..., None], R, rgb).astype(np.float32)
    return w, paint, core


def weight(rgb, spec):
    """H x W float32, 0..1: how much of each pixel is crew paint (the colour test, then the edge rule)."""
    return _crew(rgb, spec)[0]


def tinted(rgb, target_rgb8, spec):
    """The image with its crew paint moved to target_rgb8. The paint P in a texel (the texel itself, or the local
    paint colour on an edge) becomes the target times (P's value / the reference value), clamped to 0..1, and the
    texel's weight of P is replaced by that: out = rgb + weight x (new paint - P). The reference is the
    reference_percentile percentile of the core's values. Texels of weight 0 are unchanged."""
    import numpy as np

    w, paint, core = _crew(rgb, spec)
    if not core.any():
        return rgb.copy()
    val = rgb.max(axis=2)
    ref = float(np.percentile(val[core], float(spec.get("reference_percentile", REFERENCE_PERCENTILE))))
    target = np.array(target_rgb8, dtype=np.float32) / 255.0
    new = np.clip(target[None, None, :] * (paint.max(axis=2) / max(ref, 1e-6))[..., None], 0.0, 1.0)
    out = np.clip(rgb + w[..., None] * (new - paint), 0.0, 1.0)
    return out.astype(np.float32)


def pixels(image):
    """A Blender image's pixels as float32 H x W x 3, rows bottom-up as Blender keeps them."""
    import numpy as np

    w, h = image.size
    buf = np.empty(w * h * 4, dtype=np.float32)
    image.pixels.foreach_get(buf)
    return buf.reshape(h, w, 4)[..., :3].copy()


def read(path):
    """A JPEG on disk as float32 H x W x 3 (Blender's rows, bottom-up)."""
    import bpy

    img = bpy.data.images.load(path, check_existing=False)
    try:
        return pixels(img)
    finally:
        bpy.data.images.remove(img)


def write_all(image, spec, out_dir, name):
    """<out_dir>/<name>_crew_<n>.jpg for n 0..7, each the image tinted to COLOURS[n], the image's size, JPEG quality
    90. Colour 0 is written too: the painted red is not exactly crew_0. Returns the eight paths in order."""
    import bpy
    import numpy as np

    rgb = pixels(image)
    h, w = rgb.shape[0], rgb.shape[1]
    os.makedirs(out_dir, exist_ok=True)
    paths = []
    for n, colour in enumerate(COLOURS):
        out = np.ones((h, w, 4), dtype=np.float32)
        out[..., :3] = tinted(rgb, colour, spec)
        path = os.path.join(out_dir, "%s_crew_%d.jpg" % (name, n))
        img = bpy.data.images.new("%s_crew_%d_encode" % (name, n), w, h, alpha=False)
        try:
            img.pixels.foreach_set(out.ravel())
            img.filepath_raw = path
            img.file_format = "JPEG"
            img.save(quality=JPEG_QUALITY)
        finally:
            bpy.data.images.remove(img)
        paths.append(path)
    return paths


def texel(rgb, uv):
    """The 8-bit colour of the texel under uv (Blender's rows, bottom-up, as pixels and read give them)."""
    h, w = rgb.shape[0], rgb.shape[1]
    x = min(w - 1, int((uv[0] % 1.0) * w))
    y = min(h - 1, int((uv[1] % 1.0) * h))
    return tuple(int(round(float(c) * 255.0)) for c in rgb[y, x])


def kept(name, source_rgb, paths, texels):
    """Each texel in `texels` ({label: uv}) read from every written texture, against the source image. Returns one
    {label: colour} per path; raises intake.IntakeError naming the texture, the texel and both colours if any channel
    moved by more than KEEP_TOLERANCE."""
    from .intake import IntakeError

    want = {label: texel(source_rgb, uv) for label, uv in texels.items()}
    found = []
    for path in paths:
        rgb = read(path)
        got = {label: texel(rgb, uv) for label, uv in texels.items()}
        for label in texels:
            if max(abs(a - b) for a, b in zip(got[label], want[label])) > KEEP_TOLERANCE:
                raise IntakeError("%s: %s moved the %s texel at uv (%.4f, %.4f) from %s to %s; it must not change "
                                  "(more than %d of 255): narrow the crew spec" % (
                                      name, os.path.basename(path), label, texels[label][0], texels[label][1],
                                      want[label], got[label], KEEP_TOLERANCE))
        found.append(got)
    return found
