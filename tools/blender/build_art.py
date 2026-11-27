"""Builds Shipfaced's models. Run by tools/art.ps1 in a fresh background Blender:

    blender -b --factory-startup -P tools/blender/build_art.py -- <verb> [--only a,b] --glb DIR --media DIR --review DIR --palette FILE

Verbs: build (validate, export .glb, save .blend into the media library's source tree, render the review sheet, and
write tools/blender/models.json, the facts tools/blender/register_art.py files each model under), validate (no files written),
selftest (proves each validator rule catches a model built to break it), intake (takes in each GLB made elsewhere named
by a spec in tools/blender/intake/, with the same outputs as build; needs --library, the media library root; a spec
with "parts" is also cut into rigid parts, sf_kit/parts.py), measure (a raw GLB's numbers and a four-sides sheet
before any spec number is written; needs --specs and --review, writes nothing else).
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

from sf_kit import crew_tint, export, intake, palette, parts, render, shapes, textures, timber, validate  # noqa: E402
from assets import hats, props, sky, tavern  # noqa: E402

# name -> (builder, spec, exported to the game, folder under Q:\PFS-Media\source that holds its .blend and sidecar)
MODELS = {
    "crate": (props.crate, props.CRATE, True, "props/shipfaced_crate"),
    "bucket": (props.bucket, props.BUCKET, True, "props/shipfaced_bucket"),
    "cloud_1": (sky.cloud(1), sky.CLOUD, True, "environments/sky/shipfaced_cloud"),
    "cloud_2": (sky.cloud(2), sky.CLOUD, True, "environments/sky/shipfaced_cloud"),
    "cloud_3": (sky.cloud(3), sky.CLOUD, True, "environments/sky/shipfaced_cloud"),
}
for _hat in hats.ORDER:
    MODELS["hat_" + _hat] = (hats.BUILDERS[_hat], hats.SPECS.get(_hat, hats.SPEC), True, "props/shipfaced_hats")
for _name, (_builder, _spec) in tavern.MODELS.items():
    MODELS[_name] = (_builder, _spec, True, "environments/tavern/shipfaced_tavern")
# Render-only sheets, a row per variant, for the owner to pick from: sheet name -> the module with VARIANTS and SPEC.
VARIANT_SHEETS = {}
MANIFEST = os.path.join(HERE, "models.json")
INTAKE_DIR = os.path.join(HERE, "intake")       # <name>.json specs for models made elsewhere (intake/README.md)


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
    record(name, built, opts.get("manifest", MANIFEST))
    tiles = render.stills(root, opts["review"], name)
    render.sheet(tiles, os.path.join(opts["review"], name + ".png"), cols=len(tiles))
    return True


def record(name, built, path):
    """Writes one model's facts into the manifest (tools/blender/models.json), keeping the others."""
    manifest = json.load(open(path, encoding="utf-8")) if os.path.isfile(path) else {}
    manifest[name] = built
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(dict(sorted(manifest.items())), f, indent=2)
        f.write("\n")


def prune(path, builders):
    """Removes from the manifest every scripted model no builder makes any more (its name not in `builders`), and
    prints each one removed. Never removes a taken-in model ("origin": "external"): those come from the intake, not a
    builder. Returns the removed names. Run by a full build only; a -Only build removes nothing."""
    if not os.path.isfile(path):
        return []
    manifest = json.load(open(path, encoding="utf-8"))
    gone = sorted(n for n, built in manifest.items() if n not in builders and built.get("origin") != "external")
    for name in gone:
        del manifest[name]
        print("SF_ART_PRUNED %s: no builder makes it any more; removed from %s (its sidecar and .blend on the media "
              "library are the owner's to retire)" % (name, path))
    if gone:
        with open(path, "w", encoding="utf-8", newline="\n") as f:
            json.dump(dict(sorted(manifest.items())), f, indent=2)
            f.write("\n")
    return gone


def intake_specs(folder):
    """name -> spec path for every tools/blender/intake/<name>.json."""
    if not os.path.isdir(folder):
        return {}
    return {f[:-5]: os.path.join(folder, f) for f in sorted(os.listdir(folder)) if f.endswith(".json")}


def intake_spec_problems(name, spec, library):
    """What the intake verb refuses before taking a model in: a source outside the media library (incoming GLBs wait
    there, never in the repo or on C:), a name a scripted model already has, and a spec without its records."""
    problems = []
    src = os.path.normcase(os.path.abspath(spec.get("source", "")))
    lib = os.path.normcase(os.path.abspath(library))
    try:
        inside = os.path.commonpath([src, lib]) == lib
    except ValueError:      # another drive
        inside = False
    if not inside:
        problems.append("source %s is not under the media library %s; incoming GLBs wait there (README)"
                        % (spec.get("source"), library))
    if name in MODELS or name in VARIANT_SHEETS:
        problems.append("%s is already a scripted model's name; give the taken-in model its own" % name)
    for key in ("folder", "made_with"):
        if not spec.get(key):
            problems.append("the spec has no %r" % key)
    if "crew" in spec:
        problems += crew_tint.check_spec(spec["crew"])
    return problems


def intake_model(spec):
    """Takes spec["source"] in and, with a "parts" section, cuts it into its parts: take_in at parts.body_budget, then
    parts.cut. Without "parts", plain take_in. Returns the root; raises intake.IntakeError (parts.PartsError is one)."""
    if "parts" not in spec:
        return intake.take_in(spec)
    root = intake.take_in(dict(spec, budget=spec["parts"].get("body_budget")))
    parts.cut(root, spec)
    return root


def intake_problems(root, spec):
    """What the intake verb checks on a taken-in model: check_textured against the spec; with "parts", against the
    posed size and the required names instead, then check_parts."""
    if "parts" not in spec:
        return validate.check_textured(root, spec, own_texture=True)
    P = spec["parts"]
    checks = dict(budget=spec["budget"], size=P["size"], centre="origin",
                  centre_slack=P.get("centre_slack", validate.CENTRE_SLACK), parts=P["requires"])
    return validate.check_textured(root, checks, own_texture=True) + validate.check_parts(root, spec)


def intake_one(name, path, opts):
    """Takes in one spec's GLB: intake_model, intake_problems, then the same outputs as a built model (GLB, .blend,
    review sheet with the back view, manifest entry marked "origin": "external" with the spec's made_with). A model
    with parts also gets <name>_moved.png: the same views with each part turned by its swing_deg."""
    spec = json.load(open(path, encoding="utf-8"))
    spec["name"] = name
    problems = intake_spec_problems(name, spec, opts["library"])
    if not problems:
        shapes.reset_scene()
        try:
            root = intake_model(spec)
        except intake.IntakeError as e:
            problems = [str(e)]
    if problems:
        print("SF_ART %s refused problems=%d" % (name, len(problems)))
        for p in problems:
            print("SF_ART_PROBLEM %s: %s" % (name, p))
        return False
    problems = intake_problems(root, spec)
    lo, hi = validate.bounds(root)
    size = hi - lo
    print("SF_ART %s tris=%d size=%.3fx%.3fx%.3f problems=%d" % (name, validate.triangles(root), size.x, size.y, size.z,
                                                                 len(problems)))
    for p in problems:
        print("SF_ART_PROBLEM %s: %s" % (name, p))
    if problems:
        return False
    crew = None
    if "crew" in spec:      # before the GLB, so a refused crew run writes nothing at all (it reads, never changes, root)
        try:
            crew = crew_textures(root, spec, name, opts["glb"])
        except intake.IntakeError as e:
            print("SF_ART %s refused problems=1" % name)
            print("SF_ART_PROBLEM %s: %s" % (name, e))
            return False
    glb = export.glb_textured(root, os.path.join(opts["glb"], name + ".glb"))
    with open(glb, "rb") as f:
        print("SF_ART_INTAKE %s glb=%s sha256=%s" % (name, glb, hashlib.sha256(f.read()).hexdigest()))
    built = facts(name, root, spec["folder"])
    built["origin"] = "external"
    built["source"] = spec["source"].replace("\\", "/")
    built["made_with"] = spec["made_with"]
    export.blend(os.path.join(opts["media"], *spec["folder"].split("/"), built["blend"]))
    record(name, built, opts.get("manifest", MANIFEST))
    tiles = render.stills(root, opts["review"], name, views=render.INTAKE_VIEWS)
    render.sheet(tiles, os.path.join(opts["review"], name + ".png"), cols=len(tiles))
    if "parts" in spec:
        with parts.swung(root, spec):
            tiles = render.stills(root, opts["review"], name + "_moved", views=render.INTAKE_VIEWS)
        render.sheet(tiles, os.path.join(opts["review"], name + "_moved.png"), cols=len(tiles))
    if crew:
        crew_sheets(root, name, crew, opts["review"])
    return True


def _image_node(root):
    """The image node of the taken-in model's one material."""
    for ob in shapes.meshes(root):
        for mat in ob.data.materials:
            if mat is not None and mat.node_tree is not None:
                for node in mat.node_tree.nodes:
                    if node.type == "TEX_IMAGE" and node.image is not None:
                        return node
    raise intake.IntakeError("%s: its material has no image" % root.name)


def _eye_texels(root, spec):
    """{"white": uv, "pupil": uv}: the one UV EyeL and PupilL are painted with (parts.cut puts every corner on it)."""
    if not spec.get("parts", {}).get("eyes"):
        return {}
    return {label: tuple(_named(root, part).data.uv_layers[0].data[0].uv)
            for label, part in (("white", "EyeL"), ("pupil", "PupilL"))}


def crew_textures(root, spec, name, out_dir):
    """A spec with "crew": the model's image in the eight crew colours, written and checked in a temporary folder and
    only then copied into out_dir (crew_tint.write_checked: the eye white and pupil texels read from each, refused if
    either moved, and a refusal writes nothing). One SF_ART_CREW line with its hash each, then one "kept" line each.
    The GLB is not touched. Returns the eight paths."""
    image = _image_node(root).image
    texels = _eye_texels(root, spec)
    paths, found = crew_tint.write_checked(image, spec["crew"], out_dir, name, crew_tint.pixels(image), texels)
    for n, path in enumerate(paths):
        with open(path, "rb") as f:
            print("SF_ART_CREW %s %d sha256=%s" % (name, n, hashlib.sha256(f.read()).hexdigest()))
    for n, got in enumerate(found):
        print("SF_ART_CREW %s %d kept %s" % (name, n, " ".join(
            "%s=(%d,%d,%d)" % ((label,) + got[label]) for label in texels)))
    return paths


# Close views on the crew sheet: (label, centre above the model's origin, radius), front and a little above.
CREW_CLOSE = (("head", (0.0, 0.0, 0.32), 0.48), ("belt", (0.0, 0.0, -0.5), 0.42))
CREW_CLOSE_COLOURS = (1, 2, 6, 7)       # blue, yellow, cyan, navy: the hard ones against cream, shading and brown


def crew_sheets(root, name, paths, review):
    """docs/art/review/<name>_crew.png: the front view once per crew texture, in a row. <name>_crew_close.png: the
    head and shoulders (top row) and the belt and boots (bottom row), close, for the painted image and then crews
    1, 2, 6 and 7. The model's own image is put back afterwards."""
    node = _image_node(root)
    own = node.image
    tiles, close = [], {label: [] for label, _, _ in CREW_CLOSE}
    try:
        for label, centre, radius in CREW_CLOSE:
            close[label] += render.stills(root, review, "%s_crew_close_painted_%s" % (name, label),
                                          views=(("front", 0.0, 8.0),), frame=(centre, radius))
        for n, path in enumerate(paths):
            img = bpy.data.images.load(path, check_existing=False)
            node.image = img
            tiles += render.stills(root, review, "%s_crew_%d" % (name, n), views=(("front", 0.0, 12.0),))
            if n in CREW_CLOSE_COLOURS:
                for label, centre, radius in CREW_CLOSE:
                    close[label] += render.stills(root, review, "%s_crew_close_%d_%s" % (name, n, label),
                                                  views=(("front", 0.0, 8.0),), frame=(centre, radius))
            node.image = own
            bpy.data.images.remove(img)
    finally:
        node.image = own
    render.sheet(tiles, os.path.join(review, name + "_crew.png"), cols=len(tiles))
    rows = [t for label, _, _ in CREW_CLOSE for t in close[label]]
    render.sheet(rows, os.path.join(review, name + "_crew_close.png"), cols=1 + len(CREW_CLOSE_COLOURS))


def intake_main(opts):
    for key in ("glb", "media", "review", "library"):
        if key not in opts:
            raise SystemExit("intake needs --" + key)
    folder = opts.get("specs", INTAKE_DIR)
    specs = intake_specs(folder)
    asked = [n for n in opts.get("only", "").split(",") if n]
    have = ", ".join(specs) or "none"
    passed = failed = 0
    if not specs and not asked:     # taking in nothing is a mistake, not a pass
        print("SF_ART_PROBLEM intake: no specs (<name>.json) in %s; have: none" % folder)
        failed = 1
    for name in asked or list(specs):
        if name not in specs:
            print("SF_ART_PROBLEM intake: -Only asked for %r, but %s has no %s.json; have: %s"
                  % (name, folder, name, have))
            failed += 1
            continue
        good = intake_one(name, specs[name], opts)
        passed += good
        failed += not good
    print("SF_ART_RESULT blender=%s intake ok=%d failed=%d" % (bpy.app.version_string, passed, failed))
    return failed == 0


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
    results += intake_selftest()
    results += parts_selftest()
    results += crew_selftest()
    results.append(prune_selftest())
    results.append(review_selftest())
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


# ---- taken-in models (sf_kit/intake.py) ---------------------------------------------------------

INTAKE_OUT = os.path.join(tempfile.gettempdir(), "shipfaced_art_selftest", "intake")


def _fx_box(name, size=(1.0, 0.3, 0.75), nub=0.1, cuts=0, at=(0.0, 0.0, 0.0)):
    """A box mesh object facing -Y: `size` is width (x) by body depth (y) by height (z), base on z = 0 at `at`. A nub
    0.2 of the width wide and tall sticks `nub` out of the front face at mid height, so which way is front can be told
    from the shape alone. UVs are a planar projection inside 0..1. cuts > 0 subdivides the box (for the budget case)."""
    W, D, H = size
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Diagonal((W, D, H, 1.0)) @ Matrix.Translation((0, 0, 0.5)))
    if cuts:
        bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=cuts, use_grid_fill=True)
    if nub > 0:
        M = Matrix.Translation((0, -D / 2 - nub / 2, H / 2)) @ Matrix.Diagonal((0.2 * W, nub, 0.2 * H, 1.0))
        bmesh.ops.create_cube(bm, size=1.0, matrix=M)
    uv = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        for loop in f.loops:
            co = loop.vert.co
            loop[uv].uv = (0.05 + 0.9 * (co.x / W + 0.5) % 1.0, 0.05 + 0.9 * (co.z / max(H, 1e-6)) % 1.0)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    ob.location = at
    bpy.context.scene.collection.objects.link(ob)
    return ob


def _fx_material(name, image=None, pbr=False, vcol=False):
    """A fixture material: `image` (a bpy image, or None for none) into Base Color, optionally times the vertex colour
    "Color" (vcol) and with a metallic-roughness and a normal map (pbr), the way an outside model may arrive."""
    mat = bpy.data.materials.new(name)
    try:
        mat.use_nodes = True
    except Exception:  # noqa: BLE001 - always on in newer Blender
        pass
    nt = mat.node_tree
    bsdf = _bsdf(mat)
    bsdf.inputs["Roughness"].default_value = 0.4
    if image is not None:
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = image
        if vcol:
            vc = nt.nodes.new("ShaderNodeVertexColor")
            vc.layer_name = "Color"
            mix = nt.nodes.new("ShaderNodeMix")
            mix.data_type = "RGBA"
            mix.blend_type = "MULTIPLY"
            mix.inputs["Factor"].default_value = 1.0
            nt.links.new(tex.outputs["Color"], mix.inputs[6])
            nt.links.new(vc.outputs["Color"], mix.inputs[7])
            nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
        else:
            nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    if pbr:
        mr = nt.nodes.new("ShaderNodeTexImage")
        mr.image = _fx_image(name + "_mr", 256, 256)
        mr.image.colorspace_settings.name = "Non-Color"
        sep = nt.nodes.new("ShaderNodeSeparateColor")
        nt.links.new(mr.outputs["Color"], sep.inputs["Color"])
        nt.links.new(sep.outputs["Green"], bsdf.inputs["Roughness"])
        nt.links.new(sep.outputs["Blue"], bsdf.inputs["Metallic"])
        nm_tex = nt.nodes.new("ShaderNodeTexImage")
        nm_tex.image = _fx_image(name + "_n", 256, 256)
        nm_tex.image.colorspace_settings.name = "Non-Color"
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(nm_tex.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


def _fx_image(name, w, h):
    img = bpy.data.images.new(name, w, h)
    img.generated_type = "UV_GRID"
    return img


def _fx_export(objs, path, **settings):
    """Writes the objects (and their parents) as a GLB the way an outside service might: materials and images in,
    transforms kept as they are (not applied)."""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    for o in bpy.data.objects:
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    kw = dict(export.GLTF_TEXTURED_SETTINGS)
    kw.update(settings)
    result = bpy.ops.export_scene.gltf(filepath=path, **kw)
    if "FINISHED" not in result:
        raise RuntimeError("fixture export failed: %s" % path)
    return path


def _fx_glb(case, image_px=(512, 512), nub=0.1, cuts=0, turn_deg=90.0, at=(3.0, -2.0, 1.5), vcol=False, pbr=False,
            image=True, **settings):
    """The standard fixture: one 1 m textured box with its front nub, turned `turn_deg` about up (so with 90 its front
    faces +X) and off at `at`. Written to INTAKE_OUT/<case>.glb; returns the path."""
    shapes.reset_scene()
    ob = _fx_box("fx_box", nub=nub, cuts=cuts)
    ob.rotation_euler = (0.0, 0.0, math.radians(turn_deg))
    ob.location = at
    img = _fx_image("fx_colour", *image_px) if image else None
    ob.data.materials.append(_fx_material("fx_mat", img, pbr=pbr, vcol=vcol))
    if vcol:
        col = ob.data.color_attributes.new(name="Color", type="BYTE_COLOR", domain="CORNER")
        for i, c in enumerate(col.data):
            c.color = (0.5 + 0.5 * (i % 2), 0.7, 0.9, 1.0)
    return _fx_export([ob], os.path.join(INTAKE_OUT, case + ".glb"), **settings)


def _fx_sphere_glb(case, segments=64, rings=32):
    """A textured UV sphere 1 m across, off the origin: round, so a reduction pulls its outline in (unlike the box).
    Written to INTAKE_OUT/<case>.glb; returns the path."""
    shapes.reset_scene()
    bm = bmesh.new()
    bm.loops.layers.uv.new("UVMap")            # calc_uvs fills an existing layer
    bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=rings, radius=0.5, calc_uvs=True)
    me = bpy.data.meshes.new("fx_sphere")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("fx_sphere", me)
    ob.location = (1.0, 2.0, 3.0)
    bpy.context.scene.collection.objects.link(ob)
    me.materials.append(_fx_material("fx_mat", _fx_image("fx_colour", 512, 512)))
    return _fx_export([ob], os.path.join(INTAKE_OUT, case + ".glb"))


def _fx_spec(source, size=(0.8, 0.32, 0.6), yaw=-90.0, budget=3000):
    """Spec for the standard fixture: scaled to 0.6 m tall it is exactly 0.8 wide and 0.32 deep (body and nub)."""
    return dict(name="fx", source=source, size=list(size), front_yaw_deg=yaw, centre="base", budget=budget,
                folder="props/selftest", made_with=dict(service="selftest", account="", job="", picture="", prompt=""))


def _faces_front(root):
    """True if the model's front (its nub) points -Y: every vertex within 1 mm of the front-most plane lies in the
    middle 30 percent of the width, which a full box face would not."""
    lo, hi = validate.bounds(root)
    width = hi.x - lo.x
    mid = (lo.x + hi.x) / 2
    front = [(o.matrix_world @ v.co) for o in shapes.meshes(root) for v in o.data.vertices]
    front = [w for w in front if w.y < lo.y + 1e-3]
    return bool(front) and all(abs(w.x - mid) < 0.15 * width for w in front)


def _extent(root):
    lo, hi = validate.bounds(root)
    return hi - lo


def _jpeg_size(data):
    """(width, height) from a JPEG's first SOF marker, or None."""
    i = 2
    while i + 9 < len(data):
        if data[i] != 0xFF:
            return None
        marker, length = data[i + 1], struct.unpack_from(">H", data, i + 2)[0]
        if marker in (0xC0, 0xC1, 0xC2):
            h, w = struct.unpack_from(">HH", data, i + 5)
            return w, h
        i += 2 + length
    return None


def _glb_images(path):
    """[(mimeType, bytes)] for each image embedded in a GLB."""
    js, blob = _glb_parts(path)
    out = []
    for img in js.get("images", []):
        view = js["bufferViews"][img["bufferView"]]
        start = view.get("byteOffset", 0)
        out.append((img.get("mimeType"), blob[start:start + view["byteLength"]]))
    return out


def _raw_glb(path, gltf):
    """Writes a GLB holding only the JSON `gltf` (no binary chunk)."""
    body = json.dumps(gltf).encode("utf-8")
    body += b" " * (-len(body) % 4)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, 12 + 8 + len(body)) + struct.pack("<II", len(body), 0x4E4F534A) + body)
    return path


CHILD_HASHSEED = "20261127"


def intake_in_child(jobs):
    """Takes each job's spec in and exports it to job["out"] in a fresh headless Blender (this executable, factory
    startup), with its own explicit PYTHONHASHSEED, so anything that depends on the process (hash order, a process id,
    an unseeded random value) shows as different bytes. Returns (the child's hash('shipfaced') as text, problems)."""
    import subprocess

    path = os.path.join(INTAKE_OUT, "child_jobs.json")
    with open(path, "w", encoding="utf-8") as f:
        json.dump(jobs, f)
    for job in jobs:
        if os.path.isfile(job["out"]):
            os.remove(job["out"])
    env = {k: v for k, v in os.environ.items() if not k.upper().startswith("PYTHON")}
    env.update(PYTHONHASHSEED=CHILD_HASHSEED, PYTHONNOUSERSITE="1")
    cmd = [bpy.app.binary_path, "--background", "--factory-startup", "--python-use-system-env", "--python-exit-code",
           "1", "-P", os.path.abspath(__file__), "--", "intake_child", "--jobs", path]
    run = subprocess.run(cmd, env=env, capture_output=True, text=True, errors="replace", timeout=600)
    lines = (run.stdout + run.stderr).splitlines()
    seen = [ln.split("=", 1)[1] for ln in lines if ln.startswith("SF_ART_CHILD hash=")]
    problems = [] if run.returncode == 0 and seen else \
        ["child Blender failed (exit %d): %s" % (run.returncode, " | ".join(lines[-8:]))]
    return (seen[0] if seen else "?"), problems


def intake_child(opts):
    """The child side of intake_in_child: no checks, just take_in and export each job."""
    print("SF_ART_CHILD hash=%d" % hash("shipfaced"))
    for job in json.load(open(opts["jobs"], encoding="utf-8")):
        shapes.reset_scene()
        export.glb_textured(intake_model(job["spec"]), job["out"])
    return True


# ---- measure: a raw model's numbers, before any spec number is written ---------------------------

SLICE_M = 0.05      # one slice line per this much height, and per this much across


def _section(edges, axis, value):
    """The points where the edges (pairs of points) cross the plane `axis` = value; an edge lying in it gives both
    ends."""
    pts = []
    for a, b in edges:
        da, db = a[axis] - value, b[axis] - value
        if abs(da) <= 1e-7 and abs(db) <= 1e-7:
            pts += [a, b]
        elif (da <= 0.0 <= db) or (db <= 0.0 <= da):
            t = da / (da - db)
            pts.append(a + (b - a) * t)
    return pts


def _components(me):
    """How many separate pieces the mesh's faces make (faces joined through shared vertices)."""
    up = {}

    def find(i):
        while up.setdefault(i, i) != i:
            up[i] = up[up[i]]
            i = up[i]
        return i

    for p in me.polygons:
        vs = list(p.vertices)
        for v in vs[1:]:
            a, b = find(vs[0]), find(v)
            if a != b:
                up[max(a, b)] = min(a, b)
    return len({find(p.vertices[0]) for p in me.polygons})


def measure_one(name, spec, review):
    """Imports spec["source"] as take_in would (joined, welded; nothing stretched or reduced), prints its raw numbers,
    then turned by front_yaw_deg and scaled to size[2] with its base centre at the origin: its size and its outline
    slice by slice, up and across. Renders <review>/<name>_measure.png (render.SIDES_VIEWS). Reads only source,
    front_yaw_deg and size[2]. Returns (passed, the lines printed)."""
    lines = []

    def say(line):
        print(line)
        lines.append(line)

    shapes.reset_scene()
    try:
        source = spec["source"]
        if not os.path.isfile(source):
            raise intake.IntakeError("%s: source %s does not exist" % (name, source))
        intake._check_extensions(name, source)
        before = set(bpy.data.objects)
        result = bpy.ops.import_scene.gltf(filepath=source, import_shading="SMOOTH", merge_vertices=True,
                                           import_scene_as_collection=False)
        if "FINISHED" not in result:
            raise intake.IntakeError("%s: Blender could not import %s (%s)" % (name, source, result))
        imported = [o for o in bpy.data.objects if o not in before]
        meshes = sorted((o for o in imported if o.type == "MESH" and len(o.data.polygons)), key=lambda o: o.name)
        if not meshes:
            raise intake.IntakeError("%s: the GLB has no mesh" % name)
        for o in meshes:
            if not len(o.data.uv_layers):
                raise intake.IntakeError("%s: mesh %r has no UV map" % (name, o.name))
        images = []
        for o in meshes:
            for mat in o.data.materials:
                images += [img for img in intake._base_colour_images(mat) if img not in images]
        bpy.context.view_layer.update()
        me = intake._joined(name, meshes)
        for o in imported:
            bpy.data.objects.remove(o, do_unlink=True)
    except intake.IntakeError as e:
        say("SF_ART_PROBLEM %s: %s" % (name, e))
        return False, lines

    lo, hi = intake._bounds(me)
    ext = hi - lo
    tris = sum(len(p.vertices) - 2 for p in me.polygons)
    use = {}
    for p in me.polygons:
        for key in p.edge_keys:
            use[key] = use.get(key, 0) + 1
    open_edges = sum(1 for n in use.values() if n == 1)
    if images:
        img = images[0]
        data = bytes(img.packed_file.data[:8]) if img.packed_file else b""
        kind = "jpeg" if data[:3] == b"\xff\xd8\xff" else "png" if data[:4] == b"\x89PNG" else "other"
        image = "%dx%d kind=%s" % (img.size[0], img.size[1], kind)
    else:
        image = "none kind=none"
    say("SF_ART_MEASURE %s raw tris=%d verts=%d extent=%.3f,%.3f,%.3f open_edges=%d loose_parts=%d image=%s"
        % (name, tris, len(me.vertices), ext.x, ext.y, ext.z, open_edges, _components(me), image))

    me.transform(Matrix.Rotation(math.radians(float(spec.get("front_yaw_deg", 0.0))), 4, "Z"))
    lo, hi = intake._bounds(me)
    me.transform(Matrix.Scale(float(spec["size"][2]) / (hi - lo).z, 4))
    intake._to_base(me)
    lo, hi = intake._bounds(me)
    size = hi - lo
    say("SF_ART_MEASURE %s sized width=%.3f depth=%.3f height=%.3f" % (name, size.x, size.y, size.z))
    edges = [(me.vertices[a].co.copy(), me.vertices[b].co.copy()) for a, b in (e.vertices for e in me.edges)]
    for k in range(int(math.floor(size.z / SLICE_M + 1e-6)) + 1):
        z = k * SLICE_M
        pts = _section(edges, 2, z)
        if pts:
            say("SF_ART_SLICE %s z=%.2f x=%.2f..%.2f y=%.2f..%.2f" % (name, z, min(p.x for p in pts),
                max(p.x for p in pts), min(p.y for p in pts), max(p.y for p in pts)))
    for k in range(int(math.ceil(lo.x / SLICE_M - 1e-6)), int(math.floor(hi.x / SLICE_M + 1e-6)) + 1):
        x = k * SLICE_M
        pts = _section(edges, 0, x)
        if pts:
            say("SF_ART_SLICE %s x=%.2f z=%.2f..%.2f y=%.2f..%.2f" % (name, x, min(p.z for p in pts),
                max(p.z for p in pts), min(p.y for p in pts), max(p.y for p in pts)))

    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    ob = bpy.data.objects.new(name + "_body", me)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = root
    if images:
        me.materials.append(intake._material(name, images[0]))
    tiles = render.stills(root, review, name + "_measure", views=render.SIDES_VIEWS)
    sheet = render.sheet(tiles, os.path.join(review, name + "_measure.png"), cols=len(tiles))
    say("SF_ART_MEASURE %s sheet=%s" % (name, sheet))
    return True, lines


def measure_main(opts):
    """The measure verb: measure_one for each spec in --specs (or those --only names), the sheet into --review. Writes
    nothing to the repo or the media library."""
    for key in ("specs", "review"):
        if key not in opts:
            raise SystemExit("measure needs --" + key)
    specs = intake_specs(opts["specs"])
    asked = [n for n in opts.get("only", "").split(",") if n]
    passed = failed = 0
    if not specs and not asked:
        print("SF_ART_PROBLEM measure: no specs (<name>.json) in %s; have: none" % opts["specs"])
        failed = 1
    for name in asked or list(specs):
        if name not in specs:
            print("SF_ART_PROBLEM measure: -Only asked for %r, but %s has no %s.json; have: %s"
                  % (name, opts["specs"], name, ", ".join(specs) or "none"))
            failed += 1
            continue
        good, _ = measure_one(name, json.load(open(specs[name], encoding="utf-8")), opts["review"])
        passed += good
        failed += not good
    print("SF_ART_RESULT blender=%s measure ok=%d failed=%d" % (bpy.app.version_string, passed, failed))
    return failed == 0


def intake_selftest():
    """One case per thing take_in must do or refuse (sf_kit/intake.py, tools/blender/intake/README.md). Each case writes
    a small GLB the way an outside model may arrive, takes it in, and checks the result or the refusal's words."""
    def took(spec):
        shapes.reset_scene()
        root = intake.take_in(spec)
        return root, validate.check_textured(root, spec, own_texture=True)

    def refused(spec, *words):
        shapes.reset_scene()
        try:
            intake.take_in(spec)
        except intake.IntakeError as e:
            msg = str(e)
            return [] if all(w in msg for w in words) else ["refused with %r, wanted %s" % (msg, words)]
        return ["was taken in, wanted a refusal naming %s" % (words,)]

    def sizes(root, want, problems):
        got = _extent(root)
        for axis, label in enumerate("xyz"):
            if abs(got[axis] - want[axis]) > 0.002:
                problems.append("%s extent %.4f, want %.4f" % (label, got[axis], want[axis]))

    def clean():
        spec = _fx_spec(_fx_glb("clean"))
        root, problems = took(spec)
        sizes(root, spec["size"], problems)
        if not _faces_front(root):
            problems.append("does not face front (-Y)")
        if validate.triangles(root) > spec["budget"]:
            problems.append("over budget")
        return problems

    def too_narrow():   # 31 percent narrower than the spec once scaled to its height
        return refused(_fx_spec(_fx_glb("narrow"), size=(0.8 / 0.69, 0.32, 0.6)),
                       "fx: width 0.80 m is 31% under 1.16 m; redo the picture at the game's proportions")

    def too_deep():     # 20 percent deeper than the spec
        return refused(_fx_spec(_fx_glb("deep"), size=(0.8, 0.32 / 1.2, 0.6)), "depth 0.32 m is 20% over 0.27 m")

    def side_on():      # front to one side (yaw 0 on the fixture that needs -90): refused, with the quarter turn named
        return refused(_fx_spec(_fx_glb("side_on"), yaw=0.0), "fx: width 0.32 m is 60% under 0.80 m",
                       "turned a quarter it would fit", "try front_yaw_deg 90 or -90")

    def side_on_turned():   # a spec that already has a yaw (-90 on a fixture already facing front): the hint is relative
        return refused(_fx_spec(_fx_glb("side_on_turned", turn_deg=0.0), yaw=-90.0), "turned a quarter it would fit",
                       "try front_yaw_deg 0 or 180")

    def stretched():    # 10 percent narrower than the spec: stretched to fit
        spec = _fx_spec(_fx_glb("stretch"), size=(0.8 / 0.9, 0.32, 0.6))
        root, problems = took(spec)
        sizes(root, spec["size"], problems)
        return problems

    def reduced():      # about 2,000 triangles in, budget 500: reduced to it, still sized and facing front
        spec = _fx_spec(_fx_glb("reduce", cuts=12), budget=500)
        root, problems = took(spec)
        tris = validate.triangles(root)
        if not 250 <= tris <= 500:
            problems.append("triangles %d, want 250..500" % tris)
        if not _faces_front(root):
            problems.append("does not face front after reduction")
        sizes(root, spec["size"], problems)   # re-fitted after the reduction: exact, within the 2 mm the others allow
        return problems

    def refit_through_take_in():
        # A sphere of about 4,000 triangles reduced to 300 through take_in: Decimate pulls its width in by about 0.6% (6 mm at
        # 1 m), past the 2 mm every size check here allows, so only the re-fit brings the exported model to the spec.
        # Reduced to 20 it loses 2.5% of its height (measured), past SHRINK_MAX: refused, also through take_in.
        path = _fx_sphere_glb("refit_sphere")
        spec = _fx_spec(path, size=(1.0, 1.0, 1.0), yaw=0.0, budget=300)
        root, problems = took(spec)
        if validate.triangles(root) > 300:
            problems.append("triangles %d over 300" % validate.triangles(root))
        js, blob = _glb_parts(export.glb_textured(root, os.path.join(INTAKE_OUT, "refit_sphere_out.glb")))
        pos = [js["accessors"][p["attributes"]["POSITION"]] for m in js["meshes"] for p in m["primitives"]]
        lo = [min(a["min"][i] for a in pos) for i in range(3)]
        hi = [max(a["max"][i] for a in pos) for i in range(3)]
        got = [hi[0] - lo[0], hi[2] - lo[2], hi[1] - lo[1]]     # glTF x, y up, z -> Blender x, y, z
        for axis, label in enumerate("xyz"):
            if abs(got[axis] - spec["size"][axis]) > 0.002:
                problems.append("exported %s extent %.4f, want %.4f" % (label, got[axis], spec["size"][axis]))
        problems += refused(_fx_spec(path, size=(0.4, 0.4, 0.4), yaw=0.0, budget=20),
                            "fx: reducing it to its budget shrank it (height")
        return problems

    def reduce_shrunk():    # what reduction may cost: 1% short is scaled back to the spec, 5% short is refused
        problems = []
        want = [0.8, 0.32, 0.6]
        for short, refuse in ((0.01, False), (0.05, True)):
            shapes.reset_scene()
            me = _fx_box("fx_shrunk", size=(0.8 * (1 - short), 0.32, 0.6), nub=0.0).data
            try:
                intake._refit("fx", me, want)
                lo, hi = intake._bounds(me)
                if refuse:
                    problems.append("%.0f%% short was re-fitted, wanted a refusal" % (short * 100))
                elif abs((hi - lo).x - want[0]) > 1e-4:
                    problems.append("1%% short came out %.4f wide, want %.4f" % ((hi - lo).x, want[0]))
            except intake.IntakeError as e:
                if not refuse:
                    problems.append("1%% short was refused: %s" % e)
                elif "reducing it to its budget shrank it (width 0.760 m is 5.0% under 0.800 m)" not in str(e):
                    problems.append("refused with %r" % str(e))
        return problems

    def image_shrunk():
        spec = _fx_spec(_fx_glb("image_2048", image_px=(2048, 1024)))
        root, problems = took(spec)
        mat = shapes.meshes(root)[0].data.materials[0]
        imgs = [n.image for n in mat.node_tree.nodes if n.type == "TEX_IMAGE"]
        got = tuple(imgs[0].size) if imgs else None
        if got != (1024, 512):
            problems.append("image is %s, want (1024, 512)" % (got,))
        return problems

    def jpeg_out():     # a PNG in, exported: one JPEG no larger than textures.MAX_PX
        spec = _fx_spec(_fx_glb("png_in", image_px=(2048, 1024)))
        root, problems = took(spec)
        js, _ = _glb_parts(spec["source"])
        if [i.get("mimeType") for i in js.get("images", [])] != ["image/png"]:
            problems.append("fixture is not a PNG: %s" % js.get("images"))
        images = _glb_images(export.glb_textured(root, os.path.join(INTAKE_OUT, "png_in_out.glb")))
        if len(images) != 1 or images[0][0] != "image/jpeg" or not images[0][1].startswith(b"\xff\xd8\xff"):
            problems.append("exported images %s, want one JPEG" % [m for m, _ in images])
        elif _jpeg_size(images[0][1]) != (1024, 512):
            problems.append("exported JPEG is %s, want (1024, 512)" % (_jpeg_size(images[0][1]),))
        return problems

    def unreadable():
        path = _raw_glb(os.path.join(INTAKE_OUT, "basisu.glb"),
                        {"asset": {"version": "2.0"}, "extensionsUsed": ["KHR_texture_basisu"],
                         "extensionsRequired": ["KHR_texture_basisu"]})
        return refused(_fx_spec(path), "KHR_texture_basisu", "gltf-transform copy")

    def meshopt():      # the installed importer reads EXT_meshopt_compression: such a file is taken in
        path = _fx_glb("meshopt", export_meshopt_compression_enable=True)
        js, _ = _glb_parts(path)
        problems = [] if "EXT_meshopt_compression" in js.get("extensionsUsed", []) else \
            ["fixture is not meshopt-compressed: %s" % js.get("extensionsUsed")]
        spec = _fx_spec(path)
        root, more = took(spec)
        sizes(root, spec["size"], more)
        return problems + more

    def joined():       # two meshes, two materials, one shared image: one mesh, one material, one image
        shapes.reset_scene()
        img = _fx_image("fx_colour", 512, 512)
        body = _fx_box("fx_body", size=(1.0, 0.3, 0.5), nub=0.1)
        lid = _fx_box("fx_lid", size=(1.0, 0.3, 0.25), nub=0.0, at=(0, 0, 0.5))
        body.data.materials.append(_fx_material("fx_body_mat", img))
        lid.data.materials.append(_fx_material("fx_lid_mat", img))
        for o in (body, lid):
            o.rotation_euler = (0, 0, math.radians(90))
            o.location += Vector((2.0, 1.0, 0.0))
        spec = _fx_spec(_fx_export([body, lid], os.path.join(INTAKE_OUT, "joined.glb")))
        root, problems = took(spec)
        sizes(root, spec["size"], problems)
        meshes = shapes.meshes(root)
        mats = {m for o in meshes for m in o.data.materials}
        imgs = {n.image for m in mats for n in m.node_tree.nodes if n.type == "TEX_IMAGE"}
        if len(meshes) != 1 or len(mats) != 1 or len(imgs) != 1:
            problems.append("%d meshes, %d materials, %d images; want 1 each" % (len(meshes), len(mats), len(imgs)))
        return problems

    def two_images():
        shapes.reset_scene()
        body = _fx_box("fx_body", size=(1.0, 0.3, 0.5))
        lid = _fx_box("fx_lid", size=(1.0, 0.3, 0.25), nub=0.0, at=(0, 0, 0.5))
        body.data.materials.append(_fx_material("fx_body_mat", _fx_image("fx_a", 256, 256)))
        lid.data.materials.append(_fx_material("fx_lid_mat", _fx_image("fx_b", 128, 128)))
        spec = _fx_spec(_fx_export([body, lid], os.path.join(INTAKE_OUT, "two_images.glb")))
        return refused(spec, "different images")

    def no_image():
        return refused(_fx_spec(_fx_glb("no_image", image=False)), "has no image")

    def no_uv():
        return refused(_fx_spec(_fx_glb("no_uv", export_texcoords=False)), "no UV map")

    def no_mesh():
        shapes.reset_scene()
        empty = bpy.data.objects.new("fx_empty", None)
        bpy.context.scene.collection.objects.link(empty)
        return refused(_fx_spec(_fx_export([empty], os.path.join(INTAKE_OUT, "no_mesh.glb"))), "no mesh")

    def pbr_dropped():
        spec = _fx_spec(_fx_glb("pbr", pbr=True))
        js, _ = _glb_parts(spec["source"])
        src_mat = js["materials"][0]
        problems = [] if "normalTexture" in src_mat and "metallicRoughnessTexture" in src_mat.get(
            "pbrMetallicRoughness", {}) else ["fixture lacks the maps: %s" % src_mat]
        root, more = took(spec)
        problems += more
        mat = shapes.meshes(root)[0].data.materials[0]
        bsdf = _bsdf(mat)
        if bsdf.inputs["Roughness"].is_linked or abs(bsdf.inputs["Roughness"].default_value - 0.9) > 1e-6:
            problems.append("roughness is not a plain 0.9")
        js_out, _ = _glb_parts(export.glb_textured(root, os.path.join(INTAKE_OUT, "pbr_out.glb")))
        out_mat = js_out["materials"][0]
        if "normalTexture" in out_mat or "metallicRoughnessTexture" in out_mat.get("pbrMetallicRoughness", {}) \
                or len(js_out.get("images", [])) != 1:
            problems.append("exported material still has maps: %s, %d images" % (out_mat, len(js_out.get("images", []))))
        return problems

    def colours_dropped():
        spec = _fx_spec(_fx_glb("vcol", vcol=True))
        js, _ = _glb_parts(spec["source"])
        problems = [] if any("COLOR_0" in p["attributes"] for m in js["meshes"] for p in m["primitives"]) else \
            ["fixture has no COLOR_0"]
        root, more = took(spec)
        problems += more
        me = shapes.meshes(root)[0].data
        if len(me.color_attributes):
            problems.append("mesh keeps colour layers %s" % [c.name for c in me.color_attributes])
        js_out, _ = _glb_parts(export.glb_textured(root, os.path.join(INTAKE_OUT, "vcol_out.glb")))
        if any("COLOR_0" in p["attributes"] for m in js_out["meshes"] for p in m["primitives"]):
            problems.append("exported GLB still has COLOR_0")
        return problems

    def transforms():   # a non-uniformly scaled, turned parent over a turned child: applied, then sized and faced
        shapes.reset_scene()
        parent = bpy.data.objects.new("fx_parent", None)
        bpy.context.scene.collection.objects.link(parent)
        parent.location = (-1.0, 4.0, 2.0)
        parent.rotation_euler = (0, 0, math.radians(30))
        parent.scale = (2.0, 1.0, 0.5)
        child = _fx_box("fx_child", size=(1.0, 0.3, 0.75), nub=0.1)
        child.data.materials.append(_fx_material("fx_mat", _fx_image("fx_colour", 256, 256)))
        child.parent = parent
        child.rotation_euler = (0, 0, math.radians(90))
        child.location = (0.3, -0.2, 0.1)
        # child front -Y -> +X (child turn) -> parent's x (doubled: depth 0.4 -> 0.8) -> 30 degrees: yaw -120 fronts it
        spec = _fx_spec(_fx_export([parent, child], os.path.join(INTAKE_OUT, "transforms.glb")),
                        size=(0.8, 0.64, 0.3), yaw=-120.0)
        root, problems = took(spec)
        sizes(root, spec["size"], problems)
        if not _faces_front(root):
            problems.append("does not face front (-Y)")
        return problems

    def repeatable():   # same source and spec in this process and in a fresh Blender: the same GLB bytes
        jobs, here = [], {}
        for case, kw, budget in (("rep_clean", {}, 3000), ("rep_reduce", dict(cuts=12, image_px=(2048, 1024)), 500),
                                 ("rep_sphere", None, 300)):
            if kw is None:      # the sphere whose reduction moves its outline, so the re-fit runs (intake_refit_through_take_in)
                spec = _fx_spec(_fx_sphere_glb(case), size=(1.0, 1.0, 1.0), yaw=0.0, budget=budget)
            else:
                spec = _fx_spec(_fx_glb(case, **kw), budget=budget)
            root, _ = took(spec)
            with open(export.glb_textured(root, os.path.join(INTAKE_OUT, "%s_here.glb" % case)), "rb") as f:
                here[case] = f.read()
            jobs.append(dict(spec=spec, out=os.path.join(INTAKE_OUT, "%s_child.glb" % case)))
        start = time.perf_counter()
        child_hash, problems = intake_in_child(jobs)
        took_s = time.perf_counter() - start
        print("SF_ART_INTAKE_HASH this process (hash('shipfaced')=%d) vs child (PYTHONHASHSEED=%s, hash('shipfaced')=%s)"
              " in %.1fs" % (hash("shipfaced"), CHILD_HASHSEED, child_hash, took_s))
        for job in jobs:
            case = os.path.basename(job["out"])[:-len("_child.glb")]
            mine = hashlib.sha256(here[case]).hexdigest()
            theirs = hashlib.sha256(open(job["out"], "rb").read()).hexdigest() if os.path.isfile(job["out"]) else None
            print("SF_ART_INTAKE_HASH %s here=%s child=%s" % (case, mine, theirs))
            if mine != theirs:
                problems.append("%s: this process %s, child %s" % (case, mine[:12], (theirs or "none")[:12]))
        return problems

    def outside_library():
        return [] if any("not under" in p for p in intake_spec_problems(
            "fx", _fx_spec("C:/elsewhere/fx.glb"), "Q:/PFS-Media")) else ["a source outside the library was allowed"]

    def scripted_name():
        return [] if any("scripted model" in p for p in intake_spec_problems(
            "crate", _fx_spec("Q:/PFS-Media/source/_intake/fx.glb"), "Q:/PFS-Media")) else \
            ["a spec named like a scripted model was allowed"]

    cases = [("intake_clean", clean), ("intake_too_narrow", too_narrow), ("intake_too_deep", too_deep),
             ("intake_side_on", side_on), ("intake_side_on_turned", side_on_turned), ("intake_stretched", stretched),
             ("intake_reduced", reduced), ("intake_reduce_shrunk", reduce_shrunk),
             ("intake_refit_through_take_in", refit_through_take_in), ("intake_image_shrunk", image_shrunk),
             ("intake_jpeg_out", jpeg_out), ("intake_unreadable", unreadable), ("intake_meshopt", meshopt),
             ("intake_joined", joined), ("intake_two_images", two_images), ("intake_no_image", no_image),
             ("intake_no_uv", no_uv), ("intake_no_mesh", no_mesh), ("intake_pbr_dropped", pbr_dropped),
             ("intake_colours_dropped", colours_dropped), ("intake_transforms", transforms),
             ("intake_repeatable", repeatable), ("intake_outside_library", outside_library),
             ("intake_scripted_name", scripted_name)]
    results = []
    for name, case in cases:
        try:
            problems = case()
        except Exception as e:  # noqa: BLE001 - a crash in one case is that case's failure
            problems = ["crashed: %s: %s" % (type(e).__name__, e)]
        print("SF_ART_SELFTEST %s %s %s" % (name, "ok" if not problems else "FAIL", problems))
        results.append(not problems)
    return results


# ---- cutting a taken-in model into parts (sf_kit/parts.py) ---------------------------------------

TEE_COLOURS = ((0.80, 0.20, 0.20), (0.90, 0.60, 0.10), (0.90, 0.90, 0.20), (0.30, 0.75, 0.30),
               (0.20, 0.65, 0.80), (0.20, 0.30, 0.90), (0.60, 0.30, 0.80), (0.90, 0.40, 0.70))


def _fx_stripes(name, w=256, h=256):
    """An image of eight upright stripes of plain colour (one per eighth of u), the rows above v 0.69 (the tee's head)
    lighter, so a cap's colour can be told against the colour beside its cut."""
    import numpy as np

    px = np.ones((h, w, 4), dtype=np.float32)
    for x in range(w):
        px[:, x, :3] = TEE_COLOURS[x * len(TEE_COLOURS) // w]
    top = int(h * 0.69)
    px[top:, :, :3] = px[top:, :, :3] * 0.5 + 0.5
    img = bpy.data.images.new(name, w, h)
    img.pixels.foreach_set(px.ravel())
    img.pack()
    return img


def _fx_tee_glb(case):
    """The parts fixture: one closed textured mesh, a body box 0.4 x 0.2 x 1.0 m, a head box 0.6 wide on top of it from
    z 1.0 to 1.4, and two arm boxes 0.3 long and 0.1 thick sticking out sideways at z 0.7 to 0.8. Built as one
    connected surface: the outer faces of the filled cells of one grid, each quad as two triangles. UVs a planar
    projection (u across, v up), turned 90 degrees and moved off the origin as the other fixtures are. Written to
    INTAKE_OUT/<case>.glb; returns the path. Built vertex by vertex: bmesh.ops.extrude_face_region gave a different
    mesh on alternate calls (measured on Blender 5.2), and the fixture must be the same in every run."""
    shapes.reset_scene()
    grid = ((-0.5, -0.3, -0.2, 0.2, 0.3, 0.5), (-0.1, -0.05, 0.05, 0.1), (0.0, 0.7, 0.8, 1.0, 1.4))

    def filled(cell):
        if any(not 0 <= cell[a] < len(grid[a]) - 1 for a in range(3)):
            return False
        x, y, z = ((grid[a][cell[a]] + grid[a][cell[a] + 1]) / 2 for a in range(3))
        return (abs(x) < 0.2 and z < 1.0) or (abs(y) < 0.05 and 0.7 < z < 0.8) or (abs(x) < 0.3 and z > 1.0)

    bm = bmesh.new()
    verts = {}

    def vert(i, j, k):
        if (i, j, k) not in verts:
            verts[(i, j, k)] = bm.verts.new((grid[0][i], grid[1][j], grid[2][k]))
        return verts[(i, j, k)]

    for i in range(len(grid[0]) - 1):
        for j in range(len(grid[1]) - 1):
            for k in range(len(grid[2]) - 1):
                if not filled((i, j, k)):
                    continue
                for a in range(3):
                    b, c = (a + 1) % 3, (a + 2) % 3        # b x c = a
                    for side in (0, 1):
                        nb = [i, j, k]
                        nb[a] += 1 if side else -1
                        if filled(nb):
                            continue
                        corners = []
                        for db, dc in ((0, 0), (1, 0), (1, 1), (0, 1)):
                            idx = [i, j, k]
                            idx[a] += side
                            idx[b] += db
                            idx[c] += dc
                            corners.append(vert(*idx))
                        if not side:
                            corners.reverse()
                        bm.faces.new(corners[:3])
                        bm.faces.new((corners[0], corners[2], corners[3]))
    uv = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        for loop in f.loops:
            co = loop.vert.co
            loop[uv].uv = (0.05 + 0.9 * (co.x / 1.0 + 0.5), 0.05 + 0.9 * (co.z / 1.4))
    me = bpy.data.meshes.new("fx_tee")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("fx_tee", me)
    bpy.context.scene.collection.objects.link(ob)
    ob.rotation_euler = (0.0, 0.0, math.radians(90.0))
    ob.location = (3.0, -2.0, 1.5)
    me.materials.append(_fx_material("fx_mat", _fx_stripes("fx_stripes")))
    return _fx_export([ob], os.path.join(INTAKE_OUT, case + ".glb"))


def _fx_tee_arm(side):
    s = -1 if side == "L" else 1
    return {"name": "Arm" + side, "from": "Body",
            "plane": {"at": [0.2 * s, 0.0, 0.75], "normal": [s, 0.0, 0.0]},
            "within": {"min": [-1.0 if s < 0 else 0.1, -1.0, 0.6], "max": [-0.1 if s < 0 else 1.0, 1.0, 0.9]},
            "joint": [0.2 * s, 0.0, 0.75], "cap_bulge": 0.5,
            "rest": {"dir": [0.0, 0.0, -1.0], "roll_deg": 0},
            "swing_deg": [-60.0, 0.0, 0.0] if s < 0 else [45.0, 0.0, 0.0]}


def _fx_tee_spec(source):
    """Spec for the tee: drawn 1.0 wide (arms out), 0.2 deep, 1.4 tall; ArmL and ArmR cut at x -0.2 and 0.2 inside
    z 0.6 to 0.9 and hung straight down; eyes on the head's front with a slanted lid; a hat room of radius 0.35 and
    height 0.4; a marker HandR at the right arm's tip."""
    return dict(name="tee", source=source, size=[1.0, 0.2, 1.4], front_yaw_deg=-90.0, centre="base", budget=1500,
                folder="creatures/selftest", made_with=dict(service="selftest", account="", job="", picture="", prompt=""),
                parts={"requires": ["Body", "ArmL", "ArmR", "EyeL", "EyeR", "PupilL", "PupilR", "HatSocket"],
                       "body_budget": 1000, "size": [0.7, 0.4, 1.5], "origin": [0.0, 0.0, 0.7], "centre_slack": 0.06,
                       "cuts": [_fx_tee_arm("L"), _fx_tee_arm("R")],
                       "eyes": {"radius": 0.05, "L": [-0.1, -0.1, 1.25], "R": [0.1, -0.1, 1.25],
                                "white_at": [0.0, -0.1, 1.32], "pupil_at": [0.0, -0.1, 0.3],
                                "lid": {"at": [-0.1, -0.1, 1.28], "normal": [0.3, 0.0, 1.0]}},
                       "hat_room": {"radius": 0.35, "height": 0.4},
                       "markers": [{"name": "HandR", "parent": "ArmR", "at": [0.5, 0.0, 0.75]}]})


def _named(root, name):
    return next(o for o in shapes.family(root) if o.name == name)


def _world_verts(ob):
    return [ob.matrix_world @ v.co for v in ob.data.vertices]


def _width_at(ob, z):
    """The x extent of a mesh object's cross-section at world height z."""
    pts = _section([(ob.matrix_world @ ob.data.vertices[a].co, ob.matrix_world @ ob.data.vertices[b].co)
                    for a, b in (e.vertices for e in ob.data.edges)], 2, z)
    return (max(p.x for p in pts) - min(p.x for p in pts)) if pts else 0.0


def parts_selftest():
    """One case per thing parts.cut and check_parts must do or refuse (sf_kit/parts.py, the README's "Cutting a
    character into parts"), on the tee fixture."""
    source = _fx_tee_glb("tee")

    def made(spec):
        shapes.reset_scene()
        bpy.context.view_layer.update()
        return intake_model(spec)

    def refused(spec, words):
        try:
            made(spec)
        except intake.IntakeError as e:
            return [] if words in str(e) else ["refused with %r, wanted %r" % (str(e), words)]
        return ["was cut, wanted a refusal naming %r" % words]

    def wants(problems, words):
        return [] if any(words in p for p in problems) else ["no problem naming %r in %s" % (words, problems)]

    def spec_with(**over):
        spec = _fx_tee_spec(source)
        spec["parts"].update(over)
        return spec

    def clean():
        spec = _fx_tee_spec(source)
        root = made(spec)
        problems = intake_problems(root, spec)
        origin_z = spec["parts"]["origin"][2]
        body = _named(root, "Body")
        head = [w for w in _world_verts(body) if w.z > 1.0 - origin_z + 1e-4]
        width = max(w.x for w in head) - min(w.x for w in head) if head else 0.0
        if abs(width - 0.6) > 0.002:
            problems.append("Body is %.4f wide above z 1.0, want 0.6 (the head was cut)" % width)
        arm = _named(root, "ArmL")
        pts = _world_verts(arm)
        centroid = sum(pts, Vector()) / len(pts)
        if centroid.z >= arm.matrix_world.translation.z:
            problems.append("ArmL's centroid z %.3f is not below its origin z %.3f"
                            % (centroid.z, arm.matrix_world.translation.z))
        if validate.triangles(root) > spec["budget"]:
            problems.append("triangles %d over budget %d" % (validate.triangles(root), spec["budget"]))
        hand = _named(root, "HandR").matrix_world.translation
        want = Vector((0.2, 0.0, 0.75 - 0.3 - origin_z))      # the arm's tip, hung straight down from its joint
        if (hand - want).length > 0.002:
            problems.append("HandR at %s, want %s (it follows ArmR's rest)" % (tuple(round(c, 3) for c in hand),
                                                                              tuple(want)))
        tiles = render.stills(root, INTAKE_OUT, "tee", views=render.INTAKE_VIEWS)
        render.sheet(tiles, os.path.join(INTAKE_OUT, "tee.png"), cols=len(tiles))
        with parts.swung(root, spec):
            tiles = render.stills(root, INTAKE_OUT, "tee_moved", views=render.INTAKE_VIEWS)
        render.sheet(tiles, os.path.join(INTAKE_OUT, "tee_moved.png"), cols=len(tiles))
        print("SF_ART_PARTS tee tris=%d sheets=%s,%s" % (validate.triangles(root), os.path.join(INTAKE_OUT, "tee.png"),
                                                         os.path.join(INTAKE_OUT, "tee_moved.png")))
        return problems

    def missing():
        spec = _fx_tee_spec(source)
        spec["parts"]["requires"] = spec["parts"]["requires"] + ["ForearmL"]
        return wants(intake_problems(made(spec), spec), "missing part 'ForearmL'")

    def no_faces():
        spec = _fx_tee_spec(source)
        root = made(spec)
        _named(root, "ArmL").data.clear_geometry()
        problems = wants(validate.check_parts(root, spec), "ArmL has no faces")
        empty = spec_with()
        empty["parts"]["cuts"][0]["within"] = {"min": [-1.0, -1.0, -1.0], "max": [-0.9, -0.9, -0.9]}
        return problems + refused(empty, "tee: ArmL: its region holds no faces")

    def unknown_from():
        spec = spec_with()
        spec["parts"]["cuts"][0]["from"] = "Leg"
        return refused(spec, "tee: ArmL: 'Leg' is not a part to cut from")

    def origin_off():
        spec = _fx_tee_spec(source)
        root = made(spec)
        arm = _named(root, "ArmL")
        arm.location.x += 0.05
        arm.data.transform(Matrix.Translation((-0.05, 0.0, 0.0)))
        return wants(validate.check_parts(root, spec), "ArmL origin is 0.050 m from its joint")

    def uncapped():
        spec = _fx_tee_spec(source)
        root = made(spec)
        me = _named(root, "ArmL").data
        caps = me.attributes["sf_cap"]
        bm = bmesh.new()
        bm.from_mesh(me)
        layer = bm.faces.layers.int.get("sf_cap")
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[layer]], context="FACES_ONLY")
        bm.to_mesh(me)
        bm.free()
        problems = [] if caps else ["ArmL has no sf_cap faces"]
        return problems + wants(validate.check_parts(root, spec), "open edges; a cut must be capped")

    def cap_colour():
        spec = _fx_tee_spec(source)
        root = made(spec)
        me = _named(root, "ArmL").data
        caps = me.attributes["sf_cap"].data
        uv = me.uv_layers[0].data
        for poly in me.polygons:
            if caps[poly.index].value:
                for li in poly.loop_indices:
                    uv[li].uv = (0.001, 0.001)
        return wants(validate.check_parts(root, spec), "ArmL cap is not painted from beside its cut")

    def cap_rings():
        # A cap is a dome of rings: with the default (3) ArmL's cap has two rings of new vertices between its rim and
        # its apex (2n + 1 vertices that only cap faces use, for a rim of n), standing out as a spherical cap; with
        # cap_rings 1 it is a fan about one apex.
        def inner_and_rim(spec):
            me = _named(made(spec), "ArmL").data
            caps = me.attributes["sf_cap"].data
            on_cap, off_cap = set(), set()
            for p in me.polygons:
                (on_cap if caps[p.index].value else off_cap).update(p.vertices)
            return len(on_cap - off_cap), len(on_cap & off_cap)
        problems = []
        inner, rim = inner_and_rim(_fx_tee_spec(source))
        if rim < 3 or inner != 2 * rim + 1:
            problems.append("default cap: %d inner vertices for a rim of %d, want %d" % (inner, rim, 2 * rim + 1))
        fan = _fx_tee_spec(source)
        for c in fan["parts"]["cuts"]:
            c["cap_rings"] = 1
        inner, rim = inner_and_rim(fan)
        if inner != 1:
            problems.append("cap_rings 1: %d inner vertices, want 1 (a fan)" % inner)
        bad = _fx_tee_spec(source)
        bad["parts"]["cuts"][0]["cap_rings"] = 0
        problems += refused(bad, "cap_rings 0 must be a whole number, 1 or more")

        # Its shape, on ArmL left as drawn (no rest): the rim lies in the plane x = -0.2 and the cap faces the body
        # (+x). Every inner vertex stands on the outward side, no higher than the apex; the apex stands cap_bulge
        # times the rim's mean radius out; the rings stand part way up (not flat); every cap face faces outward.
        drawn = _fx_tee_spec(source)
        del drawn["parts"]["cuts"][0]["rest"]
        arm = _named(made(drawn), "ArmL")
        me = arm.data
        caps = me.attributes["sf_cap"].data
        on_cap, off_cap = set(), set()
        for p in me.polygons:
            (on_cap if caps[p.index].value else off_cap).update(p.vertices)
        world = {i: arm.matrix_world @ me.vertices[i].co for i in on_cap}
        rim = [world[i] for i in sorted(on_cap & off_cap)]
        inner = [world[i] for i in sorted(on_cap - off_cap)]
        plane_x = drawn["parts"]["cuts"][0]["plane"]["at"][0]
        centre = sum(rim, Vector()) / max(1, len(rim))
        radius = sum((v - centre).length for v in rim) / max(1, len(rim))
        h = drawn["parts"]["cuts"][0]["cap_bulge"] * radius
        heights = [v.x - plane_x for v in inner]
        if any(z <= 1e-5 or z > h + 1e-4 for z in heights):
            problems.append("cap vertices stand %.4f..%.4f out from the cut, want inside (0, %.4f]"
                            % (min(heights), max(heights), h))
        if abs(max(heights) - h) > 1e-4:
            problems.append("apex stands %.4f out, want %.4f (cap_bulge times the rim's mean radius)" % (max(heights), h))
        if sum(1 for z in heights if 1e-4 < z < h - 1e-4) < 2 * len(rim):
            problems.append("the rings do not stand part way up the dome (flat profile?)")
        rot = arm.matrix_world.to_3x3()
        backwards = [p.index for p in me.polygons if caps[p.index].value and (rot @ p.normal).x <= 0.0]
        if backwards:
            problems.append("%d cap faces face into the arm (wrong winding)" % len(backwards))
        return problems

    def rim_normals():
        # At rest a cap is hidden inside the next part, so it must not bend the shading of the wall beside the cut:
        # a cut through the tee's flat-sided arm box leaves every wall-side corner normal at the rim exactly its
        # face's normal (not tilted towards the cut's axis by the cap's faces).
        problems = []
        root = made(_fx_tee_spec(source))
        for side in "LR":
            me = _named(root, "Arm" + side).data
            caps = me.attributes["sf_cap"].data
            on_cap, off_cap = set(), set()
            for p in me.polygons:
                (on_cap if caps[p.index].value else off_cap).update(p.vertices)
            rim = on_cap & off_cap
            normals = me.corner_normals
            worst = 0.0
            for p in me.polygons:
                if caps[p.index].value:
                    continue
                for li in p.loop_indices:
                    if me.loops[li].vertex_index in rim:
                        worst = max(worst, math.degrees(Vector(normals[li].vector).angle(p.normal, 0.0)))
            if worst > 0.5:
                problems.append("Arm%s: a wall corner at the rim is tilted %.1f degrees off its face" % (side, worst))
        return problems

    def eye_ball():
        # eyes.ball sets the eye whites' resolution; the pupils keep parts.BALL_SEGMENTS unless eyes.pupil_ball.
        def tris(spec):
            root = made(spec)
            return len(_named(root, "EyeL").data.polygons), len(_named(root, "PupilL").data.polygons)
        eye0, pupil0 = tris(_fx_tee_spec(source))
        fine = _fx_tee_spec(source)
        fine["parts"]["eyes"]["ball"] = [24, 12]
        eye1, pupil1 = tris(fine)
        problems = []
        if eye1 < 3 * eye0:
            problems.append("EyeL has %d triangles with ball [24, 12], %d with the default; want about 4 times" % (eye1, eye0))
        if pupil1 != pupil0:
            problems.append("PupilL changed with eyes.ball (%d, was %d)" % (pupil1, pupil0))
        bad = _fx_tee_spec(source)
        bad["parts"]["eyes"]["ball"] = [2, 12]
        problems += refused(bad, "eyes.ball [2, 12] must be [segments, rings]")
        # eyes.pupil_ball sets the pupils' resolution and leaves the whites alone.
        round_ = _fx_tee_spec(source)
        round_["parts"]["eyes"]["pupil_ball"] = [20, 10]
        eye2, pupil2 = tris(round_)
        if pupil2 < 2 * pupil0:
            problems.append("PupilL has %d triangles with pupil_ball [20, 10], %d with the default; want about 2.6 times"
                            % (pupil2, pupil0))
        if eye2 != eye0:
            problems.append("EyeL changed with eyes.pupil_ball (%d, was %d)" % (eye2, eye0))
        bad = _fx_tee_spec(source)
        bad["parts"]["eyes"]["pupil_ball"] = [12, 1]
        return problems + refused(bad, "eyes.pupil_ball [12, 1] must be [segments, rings]")

    def eye_cover():
        # eyes.cover moves the UVs of the painted eye's faces onto one texel of the body's own colour. On the tee the
        # "painted eye" is the head's two pale middle stripes (u 0.375..0.625: x -0.139..0.139, above z 1.0), caught by
        # white_min 150 / white_spread 80; cover_at (x -0.22) is on the pale yellow stripe, its mirror (x 0.22) on the
        # pale blue one, neither of which passes that test.
        def spec_cover(**over):
            spec = _fx_tee_spec(source)
            cover = {"box": {"min": [-0.3, -0.2, 1.05], "max": [-0.02, -0.08, 1.4]}, "cover_at": [-0.22, -0.1, 1.2],
                     "white_min": 150, "white_spread": 80, "dark_max": -1}
            cover.update(over)
            spec["parts"]["eyes"]["cover"] = cover
            return spec

        def flat_faces(root):
            # Body faces (caps aside) whose corners all sit on one UV, with that UV and the face's centre in the
            # sized frame. The tee's planar UVs give every uncovered face corners on different UVs.
            body = _named(root, "Body")
            me = body.data
            caps = me.attributes["sf_cap"].data if "sf_cap" in me.attributes else None
            uv = me.uv_layers[0].data
            out = []
            for p in me.polygons:
                if caps is not None and caps[p.index].value:
                    continue
                corners = {tuple(round(c, 6) for c in uv[li].uv) for li in p.loop_indices}
                if len(corners) == 1:
                    out.append((next(iter(corners)), body.matrix_world @ p.center + Vector(spec0["parts"]["origin"])))
            return out

        spec0 = _fx_tee_spec(source)
        problems = []
        if flat_faces(made(spec0)):
            problems.append("without eyes.cover the tee already has faces on one UV")
        root = made(spec_cover())
        flat = flat_faces(root)
        left = [(u, c) for u, c in flat if c.x < 0]
        right = [(u, c) for u, c in flat if c.x > 0]
        if not left or not right:
            problems.append("eyes.cover covered EyeL %d, EyeR %d faces; want some on each side" % (len(left), len(right)))
        for (u, v), c in left:
            if not (0.25 <= u < 0.375 and c.z > 1.0 and c.y < -0.08):
                problems.append("an EyeL face at %s is on uv %s, want the pale yellow stripe (cover_at)"
                                % (tuple(round(k, 3) for k in c), (round(u, 3), round(v, 3))))
        for (u, v), c in right:
            if not (0.625 <= u < 0.75 and c.z > 1.0 and c.y < -0.08):
                problems.append("an EyeR face at %s is on uv %s, want the pale blue stripe (cover_at mirrored)"
                                % (tuple(round(k, 3) for k in c), (round(u, 3), round(v, 3))))
        problems += refused(spec_cover(box={"min": [-0.3, -0.2, 0.2], "max": [-0.02, -0.08, 0.5]}),
                            "tee: eyes.cover: EyeL's region holds no eye-coloured face")
        problems += refused(spec_cover(cover_at=[-0.07, -0.1, 1.2]),
                            "tee: eyes.cover: cover_at lands on an eye-coloured texel")
        problems += refused(spec_cover(box={"min": [-1.0, -1.0, -1.0], "max": [-0.0001, 1.0, 2.0]}, white_min=0,
                                       white_spread=255), "tee: eyes.cover would cover")
        bad = spec_cover()
        del bad["parts"]["eyes"]["cover"]["cover_at"]
        return problems + refused(bad, "tee: eyes.cover has no 'cover_at'")

    def rest_straight():
        spec = _fx_tee_spec(source)
        straight = _fx_tee_spec(source)
        del straight["parts"]["cuts"][0]["rest"]
        return wants(validate.check_parts(made(straight), spec), "ArmL points 90 degrees off its rest direction")

    def pupil_rest():
        spec = _fx_tee_spec(source)
        root = made(spec)
        _named(root, "PupilL").location = (0.0, -0.5 * spec["parts"]["eyes"]["radius"], 0.0)
        return wants(validate.check_parts(root, spec), "PupilL rests 0.50 of its eye's radius out, wants 0.72")

    def hat_room():
        spec = _fx_tee_spec(source)
        root = made(spec)
        _named(root, "HatSocket").location.z -= 0.2
        return wants(validate.check_parts(root, spec), "out of the hat room above HatSocket")

    def widen():
        spec = spec_with(widen={"below_z": 1.0, "x": 1.2, "y": 1.0})
        root = made(spec)
        body = _named(root, "Body")
        bpy.context.view_layer.update()
        oz = spec["parts"]["origin"][2]
        problems = []
        for z, want in ((0.5, 0.48), (1.2, 0.6)):
            got = _width_at(body, z - oz)
            if abs(got - want) > 0.002:
                problems.append("Body is %.4f wide at z %.1f, want %.2f" % (got, z, want))
        return problems

    def library_id():
        spec = _fx_tee_spec(source)
        spec["library_id"] = "shipfaced.creature.tee"
        root = made(spec)
        problems = [] if root.get("library_id") == "shipfaced.creature.tee" else \
            ["root carries %r, want 'shipfaced.creature.tee'" % root.get("library_id")]
        bad = _fx_tee_spec(source)
        bad["library_id"] = "shipfaced.Bad_Id"
        return problems + refused(bad, "library_id")

    def repeatable():
        # The tee as specified (its arm planes run through existing vertices), and the tee cut mid-arm (x -0.32 and
        # 0.32), where bisect_plane splits faces and makes new vertices: each here and in a fresh Blender.
        mid = _fx_tee_spec(source)
        for c in mid["parts"]["cuts"]:
            s = 1.0 if c["joint"][0] > 0 else -1.0
            c["plane"]["at"][0] = c["joint"][0] = 0.32 * s
        jobs, here = [], {}
        for case, spec in (("tee", _fx_tee_spec(source)), ("tee_mid", mid)):
            path = export.glb_textured(made(spec), os.path.join(INTAKE_OUT, "%s_here.glb" % case))
            here[case] = hashlib.sha256(open(path, "rb").read()).hexdigest()
            jobs.append(dict(spec=spec, out=os.path.join(INTAKE_OUT, "%s_child.glb" % case)))
        child_hash, problems = intake_in_child(jobs)
        for (case, mine), job in zip(here.items(), jobs):
            theirs = hashlib.sha256(open(job["out"], "rb").read()).hexdigest() if os.path.isfile(job["out"]) else None
            print("SF_ART_PARTS_HASH %s here=%s child=%s (child hash('shipfaced')=%s)" % (case, mine, theirs, child_hash))
            if mine != theirs:
                problems.append("%s: this process %s, child %s" % (case, mine[:12], (theirs or "none")[:12]))
        return problems

    def measure_reports():
        spec = _fx_tee_spec(source)
        good, lines = measure_one("tee", spec, os.path.join(INTAKE_OUT, "measure"))
        problems = [] if good else ["measure failed: %s" % lines]
        raw = [ln for ln in lines if ln.startswith("SF_ART_MEASURE tee raw ")]
        sized = [ln for ln in lines if ln.startswith("SF_ART_MEASURE tee sized ")]
        if not raw or "open_edges=0 loose_parts=1" not in raw[0]:
            problems.append("raw line %s lacks open_edges=0 loose_parts=1" % raw)
        if not sized or "height=%.3f" % spec["size"][2] not in sized[0]:
            problems.append("sized line %s lacks height=%.3f" % (sized, spec["size"][2]))
        if not any(ln.startswith("SF_ART_SLICE tee z=") for ln in lines) or \
                not any(ln.startswith("SF_ART_SLICE tee x=") for ln in lines):
            problems.append("no slices across and up")
        return problems

    cases = [("parts_clean", clean), ("parts_missing", missing), ("parts_no_faces", no_faces),
             ("parts_unknown_from", unknown_from), ("parts_origin_off", origin_off), ("parts_uncapped", uncapped),
             ("parts_cap_colour", cap_colour), ("parts_cap_rings", cap_rings), ("parts_rim_normals", rim_normals), ("parts_eye_ball", eye_ball),
             ("parts_eye_cover", eye_cover),
             ("parts_rest_straight", rest_straight), ("parts_pupil_rest", pupil_rest),
             ("parts_hat_room", hat_room), ("parts_widen", widen), ("parts_library_id", library_id),
             ("parts_repeatable", repeatable), ("measure_reports", measure_reports)]
    results = []
    for name, case in cases:
        try:
            problems = case()
        except Exception as e:  # noqa: BLE001 - a crash in one case is that case's failure
            problems = ["crashed: %s: %s" % (type(e).__name__, e)]
        print("SF_ART_SELFTEST %s %s %s" % (name, "ok" if not problems else "FAIL", problems))
        results.append(not problems)
    return results


# ---- crew colours on a taken-in model's image (sf_kit/crew_tint.py) ------------------------------

CREW_SPEC = {"hue_deg": 0, "hue_width_deg": 18, "min_saturation": 0.5, "min_value": 0.15, "soft": 0.1}
# The fixture's flat patches, each one 16 px cell of a 4 x 4 grid, so a JPEG macroblock (16 px, with its colour
# halved in size) never straddles two of them; on 8 px cells a white cell beside a tinted one moved 5 of 255. Red holds
# the other cells and is the brightest paint, so the reference value (a high percentile of the crew pixels' values) is
# the red's: red lands on the target and the dark red at 0.55 of it.
CREW_PATCHES = (("red", (0xd7, 0x26, 0x1e)), ("dark_red", tuple(round(c * 0.55) for c in (0xd7, 0x26, 0x1e))),
                ("cream", (0xf1, 0xea, 0xd6)), ("brown", (0x5a, 0x3a, 0x22)), ("brass", (0xc9, 0xa2, 0x4a)),
                ("white", (255, 255, 255)), ("black", (0, 0, 0)), ("pupil", (27, 7, 6)))


def _crew_cells():
    """cell index (0..15 on the 4 x 4 grid of 16 px cells) -> patch name: every patch but red one cell, red the rest."""
    cells = {(i * 5) % 16: name for i, (name, _) in enumerate(CREW_PATCHES[1:])}
    return {c: cells.get(c, "red") for c in range(16)}


def _fx_crew_image():
    """64 px fixture image of flat patches (CREW_PATCHES). Returns (bpy image, {patch: uv of a cell centre})."""
    import numpy as np

    colours = dict(CREW_PATCHES)
    px = np.ones((64, 64, 4), dtype=np.float32)
    where = {}
    for cell, name in _crew_cells().items():
        row, col = divmod(cell, 4)
        px[row * 16:row * 16 + 16, col * 16:col * 16 + 16, :3] = np.array(colours[name], dtype=np.float32) / 255.0
        where.setdefault(name, ((col * 16 + 8) / 64.0, (row * 16 + 8) / 64.0))
    img = bpy.data.images.new("fx_crew", 64, 64, alpha=False)
    img.pixels.foreach_set(px.ravel())
    img.pack()
    return img, where


def crew_selftest():
    """One case per thing sf_kit/crew_tint.py must do (the README's "Crew colours"), on a fixture of flat patches."""
    import numpy as np

    shapes.reset_scene()
    image, where = _fx_crew_image()
    rgb = crew_tint.pixels(image)

    def at(arr, patch):
        return np.array(crew_tint.texel(arr, where[patch]), dtype=np.float32) / 255.0

    def dist(a, b):
        return float(np.linalg.norm(np.asarray(a, dtype=np.float32) - np.asarray(b, dtype=np.float32)))

    outs = [crew_tint.tinted(rgb, c, CREW_SPEC) for c in crew_tint.COLOURS]
    targets = [np.array(c, dtype=np.float32) / 255.0 for c in crew_tint.COLOURS]

    def red_becomes_each():
        return ["crew %d: red became %s, want %s (%.3f off)" % (n, at(o, "red"), t, dist(at(o, "red"), t))
                for n, (o, t) in enumerate(zip(outs, targets)) if dist(at(o, "red"), t) > 0.08]

    def keeps_others():
        problems = []
        for n, o in enumerate(outs):
            for patch in ("cream", "brown", "brass", "white", "black"):
                if np.abs(at(o, patch) - at(rgb, patch)).max() > 2.0 / 255.0:
                    problems.append("crew %d: %s became %s, was %s" % (n, patch, at(o, patch), at(rgb, patch)))
        return problems

    def keeps_shading():
        problems = []
        for n, (o, t) in enumerate(zip(outs, targets)):
            dark, red = at(o, "dark_red"), at(o, "red")
            if dark.sum() >= red.sum():
                problems.append("crew %d: dark red %s is not darker than red %s" % (n, dark, red))
            if dist(dark, 0.55 * red) > 0.12:
                problems.append("crew %d: dark red %s is %.3f from 0.55 x red %s" % (n, dark, dist(dark, 0.55 * red),
                                                                                    0.55 * red))
        return problems

    def eight_differ():
        reds = [at(o, "red") for o in outs]
        return ["crews %d and %d: reds only %.3f apart" % (a, b, dist(reds[a], reds[b]))
                for a in range(8) for b in range(a + 1, 8) if dist(reds[a], reds[b]) <= 0.15]

    def repeatable():
        hashes = []
        for k in (0, 1):
            paths = crew_tint.write_all(image, CREW_SPEC, os.path.join(INTAKE_OUT, "crew_%d" % k), "fx")
            hashes.append([hashlib.sha256(open(p, "rb").read()).hexdigest() for p in paths])
        problems = [] if len(hashes[0]) == 8 else ["write_all wrote %d files, want 8" % len(hashes[0])]
        return problems + ["fx_crew_%d.jpg differs between two writes" % n
                           for n, (a, b) in enumerate(zip(*hashes)) if a != b]

    def keeps_eye_texels():
        # The pupil texel is a very dark red, inside the crew hue: only min_value keeps it. The spec as given keeps
        # both texels; a deliberately wide one (min_value 0.05) repaints the pupil and must be refused.
        texels = {"white": where["white"], "pupil": where["pupil"]}
        out = os.path.join(INTAKE_OUT, "crew_eyes")
        problems = []
        try:
            crew_tint.kept("fx", rgb, crew_tint.write_all(image, CREW_SPEC, out, "fx"), texels)
        except intake.IntakeError as e:
            problems.append("the spec as given was refused: %s" % e)
        wide = dict(CREW_SPEC, min_value=0.05)
        try:
            crew_tint.kept("fx", rgb, crew_tint.write_all(image, wide, out, "fx_wide"), texels)
            problems.append("min_value 0.05 repainted nothing the check saw; want a refusal naming the pupil texel")
        except intake.IntakeError as e:
            if "pupil texel" not in str(e) or "fx_wide_crew_" not in str(e):
                problems.append("refused with %r, want the texture and the pupil texel named" % str(e))
        return problems

    def no_red_fringe():
        # Red paint beside cream, joined by one texel that is a blend of the two, 0.55 red (as a painted, compressed
        # edge is; not 0.5, where it would be exactly as close to red as to cream). Tinted to blue, no texel of the
        # edge may be closer to the source red than to both blue and cream. With the edge rule off (edge_px 0) the
        # blend fails the colour test and stays reddish: the case can fail.
        red, cream = np.array((0xd7, 0x26, 0x1e), np.float32) / 255.0, np.array((0xf1, 0xea, 0xd6), np.float32) / 255.0
        blue = np.array(crew_tint.COLOURS[1], np.float32) / 255.0
        img = np.empty((8, 32, 3), np.float32)
        img[:, :15] = red
        img[:, 15] = 0.55 * red + 0.45 * cream
        img[:, 16:] = cream
        problems = []

        def reddish(out, x):
            t = out[4, x]
            return dist(t, red) < min(dist(t, blue), dist(t, cream))
        out = crew_tint.tinted(img, crew_tint.COLOURS[1], CREW_SPEC)
        for x in (14, 15, 16):
            if reddish(out, x):
                problems.append("texel %d became %s: closer to red %s than to blue %s and cream %s"
                                % (x, out[4, x], red, blue, cream))
        if not reddish(crew_tint.tinted(img, crew_tint.COLOURS[1], dict(CREW_SPEC, edge_px=0)), 15):
            problems.append("with edge_px 0 the blended texel is not reddish, so this case could not fail")
        return problems

    def strip(*bands):
        """8 rows of plain bands, left to right: (colour 8-bit, width)."""
        img = np.empty((8, sum(wd for _, wd in bands), 3), np.float32)
        x = 0
        for colour, wd in bands:
            img[:, x:x + wd] = np.array(colour, np.float32) / 255.0
            x += wd
        return img

    def edge_keeps_brown_and_brass():
        # A brown or brass texel right beside the paint is not a blend of paint and anything: the edge rule must leave
        # it, even where its far neighbourhood is another colour (the reviewer's case: brown 5a3a22 between red and
        # cream measured a paint share of about 0.55 and went blue-green).
        red, brown, brass, cream = (0xd7, 0x26, 0x1e), (0x5a, 0x3a, 0x22), (0xc9, 0xa2, 0x4a), (0xf1, 0xea, 0xd6)
        problems = []
        for label, img, cols in (("red|brown|cream", strip((red, 12), (brown, 2), (cream, 18)), (12, 13)),
                                 ("red|brass|brown", strip((red, 12), (brass, 2), (brown, 18)), (12, 13, 14, 15))):
            for n, colour in enumerate(crew_tint.COLOURS):
                out = crew_tint.tinted(img, colour, CREW_SPEC)
                for x in cols:
                    moved = float(np.abs(out[4, x] - img[4, x]).max())
                    if moved > 2.0 / 255.0:
                        problems.append("%s crew %d: texel %d moved %d/255, %s -> %s" % (
                            label, n, x, round(moved * 255), np.round(img[4, x] * 255), np.round(out[4, x] * 255)))
        return problems[:6] + (["... %d more" % (len(problems) - 6)] if len(problems) > 6 else [])

    def reference_is_the_lit_paint():
        # Shadow (0.55 of the red) is most of the paint here, as on the sailor: the brightest paint must still land on
        # the target, not the shadow (a median reference puts the lit red at 1.8 times the target, clamped).
        red = (0xd7, 0x26, 0x1e)
        dark = tuple(round(c * 0.55) for c in red)
        img = strip((red, 4), (dark, 28))
        return ["crew %d: lit red became %s, want %s" % (n, np.round(out * 255), c)
                for n, c in enumerate(crew_tint.COLOURS)
                for out in [crew_tint.tinted(img, c, CREW_SPEC)[4, 1]]
                if dist(out, np.array(c, np.float32) / 255.0) > 0.08]

    def fills_shadow_specks():
        # A texel darker than min_value inside the paint (the deep painted shadow) takes the crew colour; the same
        # dark red with no paint round it (the pupil's texel on the boot band) stays as it is.
        red, brown = np.array((0xd7, 0x26, 0x1e), np.float32) / 255.0, np.array((0x5a, 0x3a, 0x22), np.float32) / 255.0
        speck = np.array((30, 6, 4), np.float32) / 255.0
        pupil = np.array((27, 7, 6), np.float32) / 255.0
        img = np.empty((24, 48, 3), np.float32)
        img[:, :24] = red
        img[:, 24:] = brown
        img[12, 12] = speck
        img[12, 36] = pupil
        problems = []
        ref = float(red.max())
        for n, c in enumerate(crew_tint.COLOURS):
            out = crew_tint.tinted(img, c, CREW_SPEC)
            want = np.clip(np.array(c, np.float32) / 255.0 * (speck.max() / ref), 0, 1)
            if dist(out[12, 12], want) > 0.03:
                problems.append("crew %d: speck became %s, want %s" % (n, np.round(out[12, 12] * 255), np.round(want * 255)))
            if np.abs(out[12, 36] - pupil).max() > 2.0 / 255.0:
                problems.append("crew %d: lone dark red became %s, was %s" % (n, np.round(out[12, 36] * 255),
                                                                              np.round(pupil * 255)))
        return problems

    def refused_leaves_nothing():
        # A refused crew run writes nothing where the textures go (the README: nothing is written for a refused
        # model); a passing one writes all eight there.
        texels = {"white": where["white"], "pupil": where["pupil"]}
        out = tempfile.mkdtemp(prefix="sf_crew_out_")
        problems = []
        try:
            crew_tint.write_checked(image, dict(CREW_SPEC, min_value=0.05), out, "fx_wide", rgb, texels)
            problems.append("min_value 0.05 was not refused")
        except intake.IntakeError:
            pass
        left = sorted(os.listdir(out))
        if left:
            problems.append("a refused run left %s in the output folder" % left)
        paths, _ = crew_tint.write_checked(image, CREW_SPEC, out, "fx", rgb, texels)
        if sorted(os.path.basename(p) for p in paths) != ["fx_crew_%d.jpg" % n for n in range(8)] or \
                not all(os.path.dirname(p) == out and os.path.isfile(p) for p in paths):
            problems.append("a passing run gave %s, want the eight in %s" % (paths, out))
        return problems

    cases = [("crew_red_becomes_each", red_becomes_each), ("crew_keeps_others", keeps_others),
             ("crew_keeps_shading", keeps_shading), ("crew_eight_differ", eight_differ),
             ("crew_repeatable", repeatable), ("crew_keeps_eye_texels", keeps_eye_texels),
             ("crew_no_red_fringe", no_red_fringe), ("crew_edge_keeps_brown_and_brass", edge_keeps_brown_and_brass),
             ("crew_reference_is_the_lit_paint", reference_is_the_lit_paint),
             ("crew_fills_shadow_specks", fills_shadow_specks), ("crew_refused_leaves_nothing", refused_leaves_nothing)]
    results = []
    for name, case in cases:
        try:
            problems = case()
        except Exception as e:  # noqa: BLE001 - a crash in one case is that case's failure
            problems = ["crashed: %s: %s" % (type(e).__name__, e)]
        print("SF_ART_SELFTEST %s %s %s" % (name, "ok" if not problems else "FAIL", problems))
        results.append(not problems)
    return results


def prune_selftest():
    """prune() on a scratch manifest: a scripted entry no builder makes goes, a taken-in entry with no builder stays,
    an entry a builder makes stays."""
    path = os.path.join(tempfile.mkdtemp(prefix="sf_prune_"), "models.json")
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        json.dump({"crate": {"folder": "props/shipfaced_crate"}, "tavern_gone": {"folder": "x"},
                   "fx_taken_in": {"folder": "y", "origin": "external"}}, f)
    gone = prune(path, MODELS)
    left = sorted(json.load(open(path, encoding="utf-8")))
    problems = []
    if gone != ["tavern_gone"]:
        problems.append("removed %s, expected ['tavern_gone']" % gone)
    if left != ["crate", "fx_taken_in"]:
        problems.append("left %s, expected ['crate', 'fx_taken_in']" % left)
    print("SF_ART_SELFTEST prune %s %s" % ("ok" if not problems else "FAIL", problems))
    return not problems


# The checks of review_selftest, as source so they also run as a script in the system Python with the real modules
# (`python <file> <tools/blender> <scratch repo> <scratch records>`). They work on a scratch repo and a scratch records
# file: the real tools/blender/reviews.json is never read or written. Names are real ABOUT keys because approve()
# refuses others; the files are stand-in bytes (approve() only hashes them).
REVIEW_DRIVER = r'''
import json, os, sys
args = globals().get("ARGS") or sys.argv[1:4]
sys.path.insert(0, args[0])
import register_art as ra

repo, reviews = args[1], args[2]
models = os.path.join(repo, "game", "Assets", "Shipfaced", "Resources", "Models")
specs = os.path.join(repo, "tools", "blender", "intake")
os.makedirs(models)
os.makedirs(specs)
problems = []


def put(path, data):
    with open(path, "wb") as f:
        f.write(data)


def crew(n):
    return os.path.join(models, "sailor_b_crew_%d.jpg" % n)


put(os.path.join(models, "sailor_b.glb"), b"sailor glb")
put(os.path.join(models, "nibbler.glb"), b"nibbler glb")
for n in range(8):
    put(crew(n), b"crew %d" % n)
with open(os.path.join(specs, "sailor_b.json"), "w") as f:
    json.dump({"crew": {"hue_deg": 2}}, f)
with open(os.path.join(specs, "nibbler.json"), "w") as f:
    json.dump({"budget": 1}, f)
manifest = {"sailor_b": {"origin": "external"}, "nibbler": {"origin": "external"}}

ra.approve(["sailor_b", "nibbler"], repo, "selftest", "fixture", reviews, "2026-01-01", manifest, {}, "")
rec = json.load(open(reviews))
want = {"sailor_b_crew_%d.jpg" % n: ra.b3(crew(n)) for n in range(8)}
if rec["sailor_b"].get("crew") != want:
    problems.append("sailor_b's record carries crew %r, not the eight textures' hashes" % rec["sailor_b"].get("crew"))
if "crew" in rec["nibbler"]:
    problems.append("nibbler (no crew in its spec) got a crew field")

state = getattr(ra, "review_state", None)
now = getattr(ra, "reviewed_now", None)
if state is None or now is None:
    problems.append("register_art has no review_state / reviewed_now to say whether a review still holds")
else:
    def check(label, name, review, expect):
        got = state(review, now(repo, name))
        if got != expect:
            problems.append("%s: %s, expected %s" % (label, got, expect))

    check("as approved", "sailor_b", rec["sailor_b"], "approved")
    check("nibbler as approved", "nibbler", rec["nibbler"], "approved")
    put(crew(3), b"crew 3 retuned")
    check("crew_3 retuned", "sailor_b", rec["sailor_b"], "changed")
    put(crew(3), b"crew 3")
    check("crew_3 put back", "sailor_b", rec["sailor_b"], "approved")
    put(os.path.join(models, "sailor_b.glb"), b"sailor glb, changed")
    check("glb changed", "sailor_b", rec["sailor_b"], "changed")
    put(os.path.join(models, "sailor_b.glb"), b"sailor glb")
    old = {k: v for k, v in rec["sailor_b"].items() if k != "crew"}
    check("a crew model's record without crew hashes", "sailor_b", old, "changed")
    plain = {"by": "Joel Z", "on": "2026-11-24", "glb": rec["nibbler"]["glb"], "note": "an old-shape record"}
    check("an old-shape record of a model without crew", "nibbler", plain, "approved")
    check("no record", "sailor_b", None, "none")

before = open(reviews, "rb").read()
os.remove(crew(5))
try:
    ra.approve(["sailor_b"], repo, "selftest", "fixture", reviews, "2026-01-02", manifest, {}, "")
    problems.append("approve recorded sailor_b with sailor_b_crew_5.jpg missing")
except SystemExit as e:
    if "sailor_b_crew_5.jpg" not in str(e):
        problems.append("approve refused without naming the missing texture: %s" % e)
if open(reviews, "rb").read() != before:
    problems.append("a refused approve changed the records file")
print("SF_REVIEW_PROBLEMS " + json.dumps(problems))
'''


def review_selftest():
    """register_art.py: a review of a model whose intake spec has a `crew` section records each of its eight crew
    textures' hashes beside the GLB's; a later change to any of them reads as changed, as a changed GLB does; a record
    of the old shape (no crew field) still holds for a model without crew; approve refuses, recording nothing, when a
    crew texture is missing.

    register_art.py imports blake3 and jsonschema at the top. Blender's Python has neither, and the system Python's
    copies cannot be reached from `art.ps1` on this PC (under pwsh its user site-packages folder does not show), so a
    module this Python lacks is stood in for here: blake3 by hashlib's blake2b (the checks compare a file's hash with a
    later hash of the same file, never with a known value), jsonschema by an empty module (approve and the review
    checks do not use it). The real modules are used when present."""
    import shutil
    import types

    stood_in = []
    for mod in ("blake3", "jsonschema"):
        try:
            __import__(mod)
        except ImportError:
            stub = types.ModuleType(mod)
            if mod == "blake3":
                stub.blake3 = lambda: hashlib.blake2b(digest_size=32)
            sys.modules[mod] = stub
            stood_in.append(mod)
    work = tempfile.mkdtemp(prefix="sf_review_")
    ns = {"__name__": "sf_review_driver", "ARGS": [HERE, os.path.join(work, "repo"), os.path.join(work, "reviews.json")]}
    try:
        exec(compile(REVIEW_DRIVER, "<review_driver>", "exec"), ns)  # noqa: S102 - our own source, above
        problems = ns["problems"]
    except Exception as e:  # noqa: BLE001 - a crash in the checks is this case failing
        problems = ["the checks crashed: %r" % e]
    shutil.rmtree(work, ignore_errors=True)
    print("SF_ART_SELFTEST review_covers_crew %s %s%s" % ("ok" if not problems else "FAIL", problems,
                                                         (" (stood in: %s)" % ", ".join(stood_in)) if stood_in else ""))
    return not problems


def main():
    verb, opts = args_after_dashes()
    if verb == "selftest":
        return selftest()
    if verb == "intake":
        return intake_main(opts)
    if verb == "intake_child":
        return intake_child(opts)
    if verb == "measure":
        return measure_main(opts)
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
    if write and not opts.get("only"):
        prune(opts.get("manifest", MANIFEST), MODELS)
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
