"""Builds Shipfaced's models. Run by tools/art.ps1 in a fresh background Blender:

    blender -b --factory-startup -P tools/blender/build_art.py -- <verb> [--only a,b] --glb DIR --media DIR --review DIR --palette FILE

Verbs: build (validate, export .glb, save .blend into the media library's source tree, render the review sheet, and
write tools/blender/models.json, the facts tools/blender/register_art.py files each model under), validate (no files written),
selftest (proves each validator rule catches a model built to break it).
Prints one SF_ART line per model and a final SF_ART_RESULT line; exits 1 if anything failed.
"""

import hashlib
import json
import math
import os
import struct
import sys
import tempfile
import time
import traceback

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)

import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

from sf_kit import export, palette, render, shapes, textures, timber, validate  # noqa: E402
from assets import hats, props, sailor, scuttler, sky, tavern  # noqa: E402

# name -> (builder, spec, exported to the game, folder under Q:\PFS-Media\source that holds its .blend and sidecar)
MODELS = {
    "crate": (props.crate, props.CRATE, True, "props/shipfaced_crate"),
    "bucket": (props.bucket, props.BUCKET, True, "props/shipfaced_bucket"),
    "scuttler": (scuttler.build, scuttler.SPEC, True, "creatures/shipfaced_scuttler"),
    "cloud_1": (sky.cloud(1), sky.CLOUD, True, "environments/sky/shipfaced_cloud"),
    "cloud_2": (sky.cloud(2), sky.CLOUD, True, "environments/sky/shipfaced_cloud"),
    "cloud_3": (sky.cloud(3), sky.CLOUD, True, "environments/sky/shipfaced_cloud"),
    "sailor": (sailor.build, sailor.SPEC, True, "characters/shipfaced_sailor"),
}
for _hat in hats.ORDER:
    MODELS["hat_" + _hat] = (hats.BUILDERS[_hat], hats.SPECS.get(_hat, hats.SPEC), True, "props/shipfaced_hats")
for _name, (_builder, _spec) in tavern.MODELS.items():
    MODELS[_name] = (_builder, _spec, True, "environments/tavern/shipfaced_tavern")
# Render-only sheets, a row per variant, for the owner to pick from: sheet name -> the module with VARIANTS and SPEC.
VARIANT_SHEETS = {"scuttler_variants": scuttler, "sailor_variants": sailor}
MANIFEST = os.path.join(HERE, "models.json")


def args_after_dashes():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    verb = argv[0] if argv else "build"
    opts = {}
    i = 1
    while i < len(argv):
        if argv[i].startswith("--") and i + 1 < len(argv):
            opts[argv[i][2:]] = argv[i + 1]
            i += 2
        else:
            raise SystemExit("bad argument %r" % argv[i])
    return verb, opts


def facts(name, root, folder):
    """What the media library's sidecar needs to know about a built model. Nothing here changes from run to run."""
    lo, hi = validate.bounds(root)
    size = hi - lo
    return {
        "library_id": root["library_id"],
        "folder": folder,
        "blend": "shipfaced_%s.blend" % name,
        "tris": validate.triangles(root),
        "verts": sum(len(o.data.vertices) for o in shapes.meshes(root)),
        # glTF axes: x across, y up, z along (Blender's x, z, y).
        "bounds_m": [round(size.x, 4), round(size.z, 4), round(size.y, 4)],
        "parts": sorted(o.name for o in shapes.family(root) if o is not root),
        "blender": "%s %s" % (bpy.app.version_string, bpy.app.build_hash.decode()),
    }


def build_one(name, opts, write):
    builder, spec, exported, folder = MODELS[name]
    shapes.reset_scene()
    root = builder()
    textured = spec.get("look") == "textured"
    problems = validate.check_textured(root, spec) if textured else validate.check(root, spec)
    lo, hi = validate.bounds(root)
    size = hi - lo
    print("SF_ART %s tris=%d size=%.3fx%.3fx%.3f problems=%d" % (name, validate.triangles(root), size.x, size.y, size.z, len(problems)))
    for p in problems:
        print("SF_ART_PROBLEM %s: %s" % (name, p))
    if problems or not write:
        return not problems
    if exported:
        (export.glb_textured if textured else export.glb)(root, os.path.join(opts["glb"], name + ".glb"))
    built = facts(name, root, folder)
    export.blend(os.path.join(opts["media"], *folder.split("/"), built["blend"]))
    manifest = json.load(open(MANIFEST, encoding="utf-8")) if os.path.isfile(MANIFEST) else {}
    manifest[name] = built
    with open(MANIFEST, "w", encoding="utf-8", newline="\n") as f:
        json.dump(dict(sorted(manifest.items())), f, indent=2)
        f.write("\n")
    tiles = render.stills(root, opts["review"], name)
    render.sheet(tiles, os.path.join(opts["review"], name + ".png"), cols=len(tiles))
    return True


def variant_sheet(sheet, opts):
    """Not exported: one sheet, a row per variant of the sheet's module, for the owner to pick from."""
    module = VARIANT_SHEETS[sheet]
    stem = sheet[:-len("_variants")]
    tiles = []
    for key in sorted(module.VARIANTS):
        shapes.reset_scene()
        root = module.VARIANTS[key]()
        problems = validate.check(root, module.SPEC)
        print("SF_ART %s_%s tris=%d problems=%d" % (stem, key, validate.triangles(root), len(problems)))
        for p in problems:
            print("SF_ART_PROBLEM %s_%s: %s" % (stem, key, p))
        if problems:
            return False
        tiles += render.stills(root, opts["review"], "%s_%s" % (stem, key))
    render.sheet(tiles, os.path.join(opts["review"], sheet + ".png"), cols=len(render.VIEWS))
    return True


def selftest():
    """Each case breaks one rule on a small box model; the validator must name it. A clean box must pass."""
    spec = dict(budget=12, size=(0.2, 0.2, 0.2), centre="origin", parts=["Body"])

    def clean():
        root = shapes.root("t", "test")
        p = shapes.Part("Body")
        p.box((0.2, 0.2, 0.2), swatch="crate")
        return root, p.finish(root)

    def over_budget():
        root = shapes.root("t", "test")
        p = shapes.Part("Body")
        p.box((0.2, 0.2, 0.2), swatch="crate")
        p.box((0.1, 0.1, 0.1), swatch="crate")
        p.finish(root)
        return root

    def too_big():
        root = shapes.root("t", "test")
        p = shapes.Part("Body")
        p.box((0.2, 0.2, 0.3), swatch="crate")
        p.finish(root)
        return root

    def off_centre():
        root = shapes.root("t", "test")
        p = shapes.Part("Body")
        p.box((0.1, 0.1, 0.1), at=(0.05, 0, 0), swatch="crate")
        p.finish(root)
        return root

    def wrong_name():
        root = shapes.root("t", "test")
        p = shapes.Part("Lump")
        p.box((0.2, 0.2, 0.2), swatch="crate")
        p.finish(root)
        return root

    def scaled():
        root, body = clean()
        body.scale = (0.5, 0.5, 0.5)
        return root

    def turned():
        root, body = clean()
        body.rotation_euler = (0.0, 0.0, 0.3)
        return root

    def stray_uv():
        root, body = clean()
        body.data.uv_layers[0].data[0].uv = (0.999, 0.001)   # an unused cell
        return root

    def off_centre_uv():
        root, body = clean()
        u, v = palette.uv("crate")
        body.data.uv_layers[0].data[0].uv = (u + 0.03, v)    # inside the swatch, off its centre
        return root

    def two_uv_sets():
        root, body = clean()
        body.data.uv_layers.new(name="Second")
        return root

    cases = [
        ("clean", lambda: clean()[0], None),
        ("over_budget", over_budget, "over budget"),
        ("too_big", too_big, "extent"),
        ("off_centre", off_centre, "off the origin"),
        ("wrong_name", wrong_name, "missing part"),
        ("scaled", scaled, "scale is"),
        ("turned", turned, "has a rotation"),
        ("stray_uv", stray_uv, "off a swatch centre"),
        ("off_centre_uv", off_centre_uv, "off a swatch centre"),
        ("two_uv_sets", two_uv_sets, "UV sets"),
    ]
    results = []
    for name, make, want in cases:
        shapes.reset_scene()
        problems = validate.check(make(), spec)
        if want is None:
            good = not problems
        else:
            good = any(want in p for p in problems)
        print("SF_ART_SELFTEST %s %s %s" % (name, "ok" if good else "FAIL", problems))
        results.append(good)
    results += textured_selftest()
    results.append(textured_test_piece())
    results.append(textured_repeatable())
    results += textured_room_parts()
    print("SF_ART_RESULT blender=%s selftest ok=%d failed=%d"
          % (bpy.app.version_string, results.count(True), results.count(False)))
    return all(results)


# ---- textured models ----------------------------------------------------------------------------

def _plank(material="timber_light", L=0.4, x=0.0, rivets=1, library_id="selftest"):
    """The textured selftest model: one upright plank facing -Y, base on z = 0, with iron rivets on its face.
    Meshes "t_<material>" and "t_iron" under the empty "t"."""
    m = timber.TexturedModel("t", seed=11, library_id=library_id)
    outline = timber.plank_outline(m.r, 0.12, L, segs=1)
    m.emit(timber.slab(outline, 0.024, 0.006), material, timber.frame((0, 0, 1), (0, -1, 0), (x, 0.0, L / 2)))
    for k in range(rivets):
        m.rivet(Vector((x, -0.024, L * (k + 1) / (rivets + 1))), (0, -1, 0))
    return m.build()


def _mesh(root, material):
    return next(o for o in root.children if o.name == "t_" + material)


def _bsdf(mat):
    return next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")


def _own_material(name, image=True):
    """A taken-in model's material: its own image times nothing, rough, not metallic."""
    mat = bpy.data.materials.new(name)
    try:
        mat.use_nodes = True
    except Exception:  # noqa: BLE001 - always on in newer Blender
        pass
    nt = mat.node_tree
    bsdf = _bsdf(mat)
    bsdf.inputs["Metallic"].default_value = 0.0
    if image:
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.new(name + "_image", 512, 512)
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    return mat


def textured_selftest():
    """One textured model per check_textured rule, each broken in one way; the validator must name it. A clean plank
    must pass, and with own_texture a plank wearing one material with its own image (and no vertex colours) must pass."""
    shapes.reset_scene()
    budget = validate.triangles(_plank())          # the clean plank is exactly on budget
    spec = dict(look="textured", budget=budget, size=(0.13, 0.04, 0.42), centre="base",
                parts=["t_timber_light", "t_iron"])
    own_spec = dict(spec, parts=["t_timber_light"])

    def edit(fn, **kw):
        def make():
            root = _plank(**kw)
            fn(root)
            return root
        return make

    def untriangulate(root):
        me = _mesh(root, "timber_light").data
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.join_triangles(bm, faces=bm.faces[:], angle_face_threshold=math.pi, angle_shape_threshold=math.pi)
        bm.to_mesh(me)
        bm.free()

    def set_scale(root):
        _mesh(root, "timber_light").scale = (0.5, 0.5, 0.5)

    def set_turn(root):
        _mesh(root, "timber_light").rotation_euler = (0.0, 0.0, 0.3)

    def second_uv(root):
        _mesh(root, "timber_light").data.uv_layers.new(name="Second")

    def foreign_material(root):
        _mesh(root, "timber_light").data.materials[0] = bpy.data.materials.new("sf_crate")

    def big_image(root):
        mat = _mesh(root, "timber_light").data.materials[0]
        node = next(n for n in mat.node_tree.nodes if n.type == "TEX_IMAGE")
        node.image = bpy.data.images.new("big", 2048, 16)

    def metallic(root):
        _bsdf(_mesh(root, "timber_light").data.materials[0]).inputs["Metallic"].default_value = 0.4

    def normal_map(root):
        mat = _mesh(root, "timber_light").data.materials[0]
        nm = mat.node_tree.nodes.new("ShaderNodeNormalMap")
        mat.node_tree.links.new(nm.outputs["Normal"], _bsdf(mat).inputs["Normal"])

    def no_colour(root):
        me = _mesh(root, "timber_light").data
        me.color_attributes.remove(me.color_attributes["Color"])

    def own(root):
        me = _mesh(root, "timber_light").data
        me.materials[0] = _own_material("taken_in")
        me.color_attributes.remove(me.color_attributes["Color"])

    def own_two(root):
        own(root)
        _mesh(root, "timber_light").data.materials.append(_own_material("taken_in_2"))

    def own_no_image(root):
        own(root)
        _mesh(root, "timber_light").data.materials[0] = _own_material("taken_in_bare", image=False)

    # (case, model, spec, own_texture, problem text that must appear; None means it must pass)
    cases = [
        ("tex_clean", _plank, spec, False, None),
        ("tex_no_meshes", lambda: shapes.root("t", "test"), spec, False, "no meshes"),
        ("tex_over_budget", lambda: _plank(rivets=2), spec, False, "over budget"),
        ("tex_missing_part", lambda: _plank(material="paint_green"), spec, False, "missing part 't_timber_light'"),
        ("tex_scaled", edit(set_scale), spec, False, "scale is"),
        ("tex_turned", edit(set_turn), spec, False, "has a rotation"),
        ("tex_not_triangles", edit(untriangulate), spec, False, "is not triangulated"),
        ("tex_two_uv_sets", edit(second_uv), spec, False, "has 2 UV sets, wants 1"),
        ("tex_foreign_material", edit(foreign_material), spec, False, "not a shared texture"),
        ("tex_big_image", edit(big_image), spec, False, "is 2048x16, over 1024 px"),
        ("tex_metallic", edit(metallic), spec, False, "is metallic"),
        ("tex_normal_map", edit(normal_map), spec, False, "has a normal map"),
        ("tex_no_colour", edit(no_colour), spec, False, "no vertex colour layer 'Color'"),
        ("tex_too_big", lambda: _plank(L=0.6), spec, False, "z extent"),
        ("tex_off_centre", lambda: _plank(x=0.1), spec, False, "base is not on z = 0 at the origin"),
        ("tex_no_library_id", lambda: _plank(library_id=None), spec, False, "root t has no library_id"),
        ("own_clean", edit(own, rivets=0), own_spec, True, None),
        ("own_two_materials", edit(own_two, rivets=0), own_spec, True, "2 materials, wants 1"),
        ("own_no_image", edit(own_no_image, rivets=0), own_spec, True, "has no image"),
    ]
    results = []
    for name, make, case_spec, own_texture, want in cases:
        shapes.reset_scene()
        problems = validate.check_textured(make(), case_spec, own_texture=own_texture)
        good = not problems if want is None else any(want in p for p in problems)
        print("SF_ART_SELFTEST %s %s %s" % (name, "ok" if good else "FAIL", problems))
        results.append(good)
    return results


def _test_wall():
    """A 1.2 m wall section that wears all six shared textures: plaster behind, dark posts and rail, upright light
    planks with one painted green, iron studs, a brass plate. Exists only to prove the textured path end to end."""
    m = timber.TexturedModel("wall", seed=2611, library_id="selftest")
    r = m.r
    W, H, LOW = 1.2, 1.0, 0.55
    m.emit(timber.cbox((W, 0.08, H), 0.01), "plaster", Matrix.Translation((0, 0.04, H / 2)), auto_edges=True)
    for s in (-1, 1):
        m.emit(timber.cbox((0.1, 0.1, H), 0.008), "timber_dark", Matrix.Translation((s * (W / 2 - 0.05), -0.01, H / 2)),
               auto_edges=True)
    weights = [r.uniform(0.8, 1.2) for _ in range(7)]
    x = -(W / 2 - 0.1)
    for i, k in enumerate(weights):
        w = (W - 0.2) * k / sum(weights)
        xc = x + w / 2
        x += w
        L = LOW + r.uniform(-0.012, 0.0)
        outline = timber.plank_outline(r, w - 0.005, L, segs=2)
        M = timber.frame((0, 0, 1), (0, -1, 0), (xc, 0.0, L / 2), spin=math.radians(r.uniform(-0.6, 0.6)))
        m.emit(timber.slab(outline, 0.024, 0.006), "paint_green" if i == 3 else "timber_light", M,
               warp=timber.bend(L, bow=r.uniform(-0.003, 0.003), twist=math.radians(r.uniform(-1.0, 1.0))))
        for z in (0.12, 0.42):
            m.rivet(Vector((xc, -0.024, z)), (0, -1, 0))
    rail_L = W - 0.2
    m.emit(timber.slab(timber.plank_outline(r, 0.07, rail_L, segs=2), 0.03, 0.007), "timber_dark",
           timber.frame((1, 0, 0), (0, -1, 0), (0, 0, LOW + 0.035)))
    pw, ph, c = 0.16, 0.1, 0.02
    plate = [(-pw / 2 + c, -ph / 2), (pw / 2 - c, -ph / 2), (pw / 2, -ph / 2 + c), (pw / 2, ph / 2 - c),
             (pw / 2 - c, ph / 2), (-pw / 2 + c, ph / 2), (-pw / 2, ph / 2 - c), (-pw / 2, -ph / 2 + c)]
    Mp = timber.frame((0, 0, 1), (0, -1, 0), (0, 0, 0.8))
    m.emit(timber.slab(plate, 0.012, 0.004), "brass", Mp)
    for qx, qy in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
        m.rivet(Mp @ Vector((qx * (pw / 2 - 0.018), qy * (ph / 2 - 0.018), 0.012)), (0, -1, 0), "brass", 0.008, 0.006)
    root = m.build()
    return root


def _beams():
    """A cbox-heavy textured piece: twelve bevelled blocks of assorted sizes in three textures, side by side."""
    m = timber.TexturedModel("beams", seed=77, library_id="selftest")
    r = m.r
    for i in range(12):
        size = (r.uniform(0.1, 0.4), r.uniform(0.1, 0.4), r.uniform(0.1, 0.5))
        m.emit(timber.cbox(size, 0.01), ("timber_dark", "iron", "brass")[i % 3],
               Matrix.Translation((i * 0.5 - 2.75, 0.0, size[2] / 2)), auto_edges=True)
    root = m.build()
    return root


def textured_repeatable():
    """Builds the cbox-heavy beams and the test wall three times in this process, exporting each with glb_textured, and
    requires the same bytes every time. Prints each piece's SHA-256 so two runs of the selftest (two processes) can be
    compared."""
    out = os.path.join(tempfile.gettempdir(), "shipfaced_art_selftest")
    digests = {}
    for run in range(3):
        for name, make in (("beams", _beams), ("test_wall", _test_wall)):
            shapes.reset_scene()
            path = export.glb_textured(make(), os.path.join(out, "repeat_%s.glb" % name))
            with open(path, "rb") as f:
                digests.setdefault(name, []).append(hashlib.sha256(f.read()).hexdigest())
    good = all(len(set(d)) == 1 for d in digests.values())
    print("SF_ART_SELFTEST tex_repeatable %s %s" % ("ok" if good else "FAIL",
          " ".join("%s=%s" % (k, ",".join(sorted(set(d)))) for k, d in digests.items())))
    return good


def _block(name, size, cull=True):
    """One bevelled block of `size`, standing on z = 0 at the origin, dark timber, seed 5 (so two blocks of different
    sizes get the same tint)."""
    m = timber.TexturedModel(name, seed=5, library_id="selftest", cull=cull)
    m.emit(timber.cbox(size, 0.01), "timber_dark", Matrix.Translation((0, 0, size[2] / 2)), auto_edges=True)
    return m, m.build()


def _end_shade(root, side):
    """Mean vertex colour (red channel) at the bottom corners of the block's end face on side -1 (-x) or +1 (+x).
    Those corners sit a chamfer above the ground, so the ground plane darkens them."""
    ob = root.children[0]
    me = ob.data
    col = me.color_attributes["Color"].data
    picks = []
    for poly in me.polygons:
        if poly.normal.x * side < 0.99:
            continue
        zs = [me.vertices[me.loops[li].vertex_index].co.z for li in poly.loop_indices]
        for li, z in zip(poly.loop_indices, zs):
            if z < min(zs) + 1e-4:
                picks.append(col[li].color[0])
    return sum(picks) / len(picks) if picks else 1.0


def textured_room_parts():
    """Room-sized parts: a 14 x 10 m floor and a 14 x 0.2 x 3.6 m wall. Each must keep all 44 triangles of a bevelled
    block (nothing culled) and be darkened by the ground at both ends exactly as a 2 m block of the same height is.
    Then times the build of a ~3,000-triangle plank wall 14 m long with culling on and off."""
    results = []
    for name, size, ref in (("tex_room_floor", (14.0, 10.0, 0.05), (2.0, 2.0, 0.05)),
                            ("tex_room_wall", (14.0, 0.2, 3.6), (2.0, 0.2, 3.6))):
        shapes.reset_scene()
        _, small = _block("ref", ref)
        want = [_end_shade(small, s) for s in (-1, 1)]     # per end: the ray spiral turns with the face normal
        m, root = _block("big", size)
        spec = dict(look="textured", budget=44, size=size, centre="base", parts=["big_timber_dark"])
        problems = validate.check_textured(root, spec)
        tris = validate.triangles(root)
        if tris != 44 or m.culled:
            problems.append("triangles %d (culled %d), want 44 and none culled" % (tris, m.culled))
        ends = [_end_shade(root, s) for s in (-1, 1)]
        for s, got, ref_shade in zip((-1, 1), ends, want):
            if abs(got - ref_shade) > 0.01:
                problems.append("end %+d shade %.3f, a 2 m block's is %.3f" % (s, got, ref_shade))
        good = not problems
        print("SF_ART_SELFTEST %s %s tris=%d culled=%d ends=%.3f,%.3f ref=%.3f,%.3f %s"
              % (name, "ok" if good else "FAIL", tris, m.culled, ends[0], ends[1], want[0], want[1], problems))
        results.append(good)

    times = {}
    for cull in (True, False):
        shapes.reset_scene()
        m = timber.TexturedModel("planks", seed=31, library_id="selftest", cull=cull)
        r = m.r
        x, L = -7.0, 3.6
        while x < 7.0 - 0.1:
            w = min(r.uniform(0.2, 0.26), 7.0 - x)
            outline = timber.plank_outline(r, w - 0.005, L, segs=1)
            m.emit(timber.slab(outline, 0.03, 0.006), "timber_light",
                   timber.frame((0, 0, 1), (0, -1, 0), (x + w / 2, 0.0, L / 2)))
            x += w
        start = time.perf_counter()
        root = m.build()
        times[cull] = (time.perf_counter() - start, validate.triangles(root), m.culled, len(m.verts))
    tris_on, tris_off = times[True][1], times[False][1]
    good = 2500 <= tris_off <= 3500 and tris_on <= tris_off
    print("SF_ART_SELFTEST tex_room_timing %s cull_on=%.1fs tris=%d culled=%d | cull_off=%.1fs tris=%d"
          % ("ok" if good else "FAIL", times[True][0], tris_on, times[True][2], times[False][0], tris_off))
    results.append(good)
    return results


def _glb_parts(path):
    with open(path, "rb") as f:
        data = f.read()
    n = struct.unpack_from("<I", data, 12)[0]
    js = json.loads(data[20:20 + n])
    m = struct.unpack_from("<I", data, 20 + n)[0]
    return js, data[28 + n:28 + n + m]


def _accessor(js, blob, index):
    a = js["accessors"][index]
    view = js["bufferViews"][a["bufferView"]]
    comps = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[a["type"]]
    fmt, size, scale = {5126: ("f", 4, 1.0), 5123: ("H", 2, 65535.0), 5121: ("B", 1, 255.0)}[a["componentType"]]
    stride = view.get("byteStride", size * comps)
    start = view.get("byteOffset", 0) + a.get("byteOffset", 0)
    return [[v / scale for v in struct.unpack_from("<%d%s" % (comps, fmt), blob, start + i * stride)]
            for i in range(a["count"])]


def textured_test_piece():
    """Builds the test wall, validates it, exports it with glb_textured to a temporary folder and reads the file back:
    every primitive must carry a material with an embedded JPEG and real (not all white) vertex colours. Then renders
    its review sheet beside it for a person to look at. Not a game model: never in MODELS or Resources/Models."""
    out = os.path.join(tempfile.gettempdir(), "shipfaced_art_selftest")
    shapes.reset_scene()
    root = _test_wall()
    spec = dict(look="textured", budget=8000, size=(1.21, 0.15, 1.01), centre="base",
                parts=["wall_" + n for n in textures.NAMES])
    problems = validate.check_textured(root, spec)
    path = export.glb_textured(root, os.path.join(out, "test_wall.glb"))
    js, blob = _glb_parts(path)
    prims = [p for mesh in js["meshes"] for p in mesh["primitives"]]
    for p in prims:
        if "material" not in p:
            problems.append("a primitive has no material")
        if "COLOR_0" not in p["attributes"]:
            problems.append("a primitive has no COLOR_0")
            continue
        lowest = min(min(c[:3]) for c in _accessor(js, blob, p["attributes"]["COLOR_0"]))
        if lowest > 0.98:
            mat = js["materials"][p["material"]]["name"] if "material" in p else "?"
            problems.append("%s exported all-white vertex colours" % mat)
    mimes = [img.get("mimeType") for img in js.get("images", [])]
    if len(prims) != len(textures.NAMES) or len(mimes) != len(prims) or any(m != "image/jpeg" for m in mimes):
        problems.append("wanted %d primitives each with its own JPEG, got %d primitives, images %s"
                        % (len(textures.NAMES), len(prims), mimes))
    tiles = render.stills(root, out, "test_wall")
    sheet = render.sheet(tiles, os.path.join(out, "test_wall.png"), cols=len(tiles))
    print("SF_ART_SELFTEST test_piece %s tris=%d glb=%s bytes=%d sheet=%s %s"
          % ("ok" if not problems else "FAIL", validate.triangles(root), path, os.path.getsize(path), sheet, problems))
    return not problems


def main():
    verb, opts = args_after_dashes()
    if verb == "selftest":
        return selftest()
    names = [n for n in opts.get("only", "").split(",") if n] or list(MODELS) + list(VARIANT_SHEETS)
    write = verb == "build"
    if write:
        for key in ("glb", "media", "review", "palette"):
            if key not in opts:
                raise SystemExit("build needs --" + key)
        os.makedirs(os.path.dirname(os.path.abspath(opts["palette"])), exist_ok=True)
        palette.write_png(opts["palette"])
    passed = failed = 0
    for name in names:
        if name in VARIANT_SHEETS:
            good = variant_sheet(name, opts) if write else True
        elif name in MODELS:
            good = build_one(name, opts, write)
        else:
            raise SystemExit("no model named %r (have: %s)" % (name, ", ".join(list(MODELS) + list(VARIANT_SHEETS))))
        passed += good
        failed += not good
    print("SF_ART_RESULT blender=%s ok=%d failed=%d" % (bpy.app.version_string, passed, failed))
    return failed == 0


if __name__ == "__main__":
    try:
        good = main()
    except SystemExit:
        raise
    except Exception:  # noqa: BLE001 - a crash must be a failed run, not a zero exit
        traceback.print_exc()
        print("SF_ART_RESULT crashed")
        good = False
    sys.exit(0 if good else 1)
