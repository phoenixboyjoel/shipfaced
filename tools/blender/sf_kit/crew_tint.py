"""The crew colours on a taken-in model's own image. A painted model (the bobblehead sailor, intake/sailor_b.json) has
its crew colour baked into its one texture as a red. The game has eight crew colours (palette crew_0 to crew_7,
Sim/Looks.cs colour 0 to 7), so the intake writes eight copies of the image, each with only the crew-red paint moved to
one crew colour and everything else (cream, brown, brass, white, black) left as it was.

A pixel is crew paint when its hue is within spec["hue_width_deg"] of spec["hue_deg"], its saturation is at least
spec["min_saturation"] and its value at least spec["min_value"] (HSV, on the sRGB numbers). Its weight ramps from 0 to 1
over spec["soft"] of saturation above that floor. A crew pixel becomes the target colour times (its value / the median
value of the crew pixels), clamped, so the painted shading stays; the weight blends that with the pixel as it was.

weight and tinted are plain numpy (pixels float32 H x W x 3, sRGB 0..1); write_all needs Blender. The intake README
("Crew colours") says how to tune the five numbers.
"""

import os

from . import palette

COLOURS = tuple(palette.rgb8("crew_%d" % n) for n in range(8))
KEYS = ("hue_deg", "hue_width_deg", "min_saturation", "min_value", "soft")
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


def weight(rgb, spec):
    """H x W float32, 0..1: how much of each pixel is crew paint."""
    import numpy as np

    hue, sat, val = _hsv(rgb)
    off = np.abs(((hue - float(spec["hue_deg"])) + 180.0) % 360.0 - 180.0)
    soft = float(spec["soft"])
    over = sat - float(spec["min_saturation"])
    ramp = np.clip(over / soft, 0.0, 1.0) if soft > 0 else (over >= 0).astype(np.float32)
    ramp = np.where(over >= 0, ramp, 0.0)
    w = ramp * (off <= float(spec["hue_width_deg"])) * (val >= float(spec["min_value"]))
    return w.astype(np.float32)


def tinted(rgb, target_rgb8, spec):
    """The image with its crew paint moved to target_rgb8: a crew pixel becomes the target times (its value / the
    median value of the crew pixels, those of weight 0.5 or more), clamped to 0..1, blended by its weight; the others
    are unchanged."""
    import numpy as np

    w = weight(rgb, spec)
    val = rgb.max(axis=2)
    crew = val[w >= 0.5]
    if crew.size == 0:
        return rgb.copy()
    median = float(np.median(crew))
    target = np.array(target_rgb8, dtype=np.float32) / 255.0
    paint = np.clip(target[None, None, :] * (val / max(median, 1e-6))[..., None], 0.0, 1.0)
    out = rgb * (1.0 - w[..., None]) + paint * w[..., None]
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
