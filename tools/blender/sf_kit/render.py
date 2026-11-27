"""Review sheets: one PNG a person can judge a model from. Front, side and three-quarter views (a taken-in model's
sheet adds its back) in daylight on a pale backdrop, tiled left to right. EEVEE, Standard view transform, so the colours are the palette's.

Each model draws with the materials it was built with, under the same light: a palette model with its flat swatch
materials (shapes.material), a textured model with its shared-texture materials (textures.material: the image times
the vertex colour "Color"). Nothing here depends on which look a model has.

The PNG tiling (load_rgba8, write_png_rgba8, sheet) follows bellwrought/Tools/blender/bw_pipeline/bw_preview.py.
"""

import math
import os
import struct
import zlib

import bpy
from mathutils import Vector

from . import validate

VIEWS = (("front", 0.0, 12.0), ("side", 90.0, 12.0), ("tq", 35.0, 22.0))
# A taken-in model's sheet adds its back, which a picture-to-3D service invents (design 5.2): a plain or broken back
# must be seen by a person. The sun moves round with the back view so the back is lit as the front is.
INTAKE_VIEWS = (("front", 0.0, 12.0), ("side", 90.0, 12.0), ("back", 180.0, 12.0), ("tq", 35.0, 22.0))
# The measure verb's sheet: four sides straight on, no pitch, to read a raw model's proportions and pose from.
SIDES_VIEWS = (("front", 0.0, 0.0), ("side", 90.0, 0.0), ("back", 180.0, 0.0), ("side2", 270.0, 0.0))
FOV = 30.0
PREFIX = "SF_RENDER_"


def _dir(yaw_deg, pitch_deg):
    yaw, pitch = math.radians(yaw_deg), math.radians(pitch_deg)
    return Vector((math.sin(yaw) * math.cos(pitch), -math.cos(yaw) * math.cos(pitch), math.sin(pitch)))


def _aim(ob, target):
    ob.rotation_euler = (Vector(target) - ob.location).normalized().to_track_quat("-Z", "Y").to_euler()


def setup(size):
    scn = bpy.context.scene
    scn.render.engine = "BLENDER_EEVEE"
    scn.eevee.taa_render_samples = 32
    scn.render.resolution_x = size
    scn.render.resolution_y = size
    scn.render.resolution_percentage = 100
    scn.render.image_settings.file_format = "PNG"
    scn.render.image_settings.color_mode = "RGBA"
    scn.render.film_transparent = False
    scn.view_settings.view_transform = "Standard"
    scn.view_settings.look = "None"
    world = bpy.data.worlds.get(PREFIX + "World") or bpy.data.worlds.new(PREFIX + "World")
    scn.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg is not None:
        bg.inputs[0].default_value = (0.62, 0.74, 0.86, 1.0)   # pale sky, also the fill light
        bg.inputs[1].default_value = 0.9
    return scn


def _object(name, data):
    ob = bpy.data.objects.new(PREFIX + name, data)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def stills(root_ob, out_dir, name, size=384, views=VIEWS, frame=None):
    """Renders each view of the model under root_ob. Returns the PNG paths in the order of `views`. `frame`, a
    (centre, radius) pair in world space, frames a close view of part of the model instead of the whole of it."""
    scn = setup(size)
    if frame is None:
        lo, hi = validate.bounds(root_ob)
        centre = (lo + hi) * 0.5
        radius = max(0.05, (hi - lo).length * 0.5)
    else:
        centre, radius = Vector(frame[0]), float(frame[1])

    cam = _object("Camera", bpy.data.cameras.new(PREFIX + "Camera"))
    cam.data.lens_unit = "FOV"
    cam.data.angle = math.radians(FOV)
    scn.camera = cam
    sun = _object("Sun", bpy.data.lights.new(PREFIX + "Sun", "SUN"))
    sun.data.energy = 3.2
    sun.data.color = (1.0, 0.96, 0.88)
    sun.data.angle = math.radians(6.0)
    sun.location = centre + _dir(-40.0, 50.0) * 5.0
    _aim(sun, centre)

    paths = []
    try:
        for view, yaw, pitch in views:
            if view == "back":
                sun.location = centre + _dir(140.0, 50.0) * 5.0
            else:
                sun.location = centre + _dir(-40.0, 50.0) * 5.0
            _aim(sun, centre)
            dist = radius * 1.2 / math.sin(math.radians(FOV) * 0.5)
            cam.location = centre + _dir(yaw, pitch) * dist
            _aim(cam, centre)
            cam.data.clip_start = max(0.01, dist * 0.05)
            cam.data.clip_end = dist * 4.0
            path = os.path.join(out_dir, "_tiles", "%s_%s.png" % (name, view))
            os.makedirs(os.path.dirname(path), exist_ok=True)
            scn.render.filepath = path
            result = bpy.ops.render.render(write_still=True)
            if "FINISHED" not in result or not os.path.isfile(path):
                raise RuntimeError("render failed: %s" % path)
            paths.append(path)
    finally:
        for ob in (cam, sun):
            data = ob.data
            bpy.data.objects.remove(ob, do_unlink=True)
            (bpy.data.cameras if isinstance(data, bpy.types.Camera) else bpy.data.lights).remove(data)
    return paths


# ---- PNG tiling (numpy + zlib; Blender has no PIL) ----------------------------------------------

def load_rgba8(path):
    import numpy as np

    img = bpy.data.images.load(path, check_existing=False)
    try:
        img.colorspace_settings.name = "Non-Color"
        w, h = img.size
        buf = np.empty(w * h * 4, dtype=np.float32)
        img.pixels.foreach_get(buf)
        arr = (np.clip(buf, 0.0, 1.0) * 255.0 + 0.5).astype(np.uint8).reshape(h, w, 4)
        return arr[::-1].copy()
    finally:
        bpy.data.images.remove(img)


def write_png_rgba8(path, arr):
    import numpy as np

    h, w = arr.shape[0], arr.shape[1]
    rows = np.concatenate([np.zeros((h, 1), dtype=np.uint8), arr.reshape(h, w * 4)], axis=1)

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
    png += chunk(b"IDAT", zlib.compress(rows.tobytes(), 6)) + chunk(b"IEND", b"")
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    with open(path, "wb") as f:
        f.write(png)
    return path


def sheet(paths, out_path, cols, gutter=6, bg=(245, 245, 245, 255)):
    import numpy as np

    tiles = [load_rgba8(p) for p in paths]
    h, w = tiles[0].shape[0], tiles[0].shape[1]
    rows = (len(tiles) + cols - 1) // cols
    out = np.zeros((rows * h + (rows + 1) * gutter, cols * w + (cols + 1) * gutter, 4), dtype=np.uint8)
    out[:, :] = np.array(bg, dtype=np.uint8)
    for i, tile in enumerate(tiles):
        r, c = divmod(i, cols)
        y, x = gutter + r * (h + gutter), gutter + c * (w + gutter)
        out[y:y + h, x:x + w] = tile
    return write_png_rgba8(out_path, out)
