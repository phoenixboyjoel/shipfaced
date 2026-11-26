"""Builds Shipfaced's models. Run by tools/art.ps1 in a fresh background Blender:

    blender -b --factory-startup -P tools/blender/build_art.py -- <verb> [--only a,b] --glb DIR --media DIR --review DIR --palette FILE

Verbs: build (validate, export .glb, save .blend into the media library's source tree, render the review sheet, and
write tools/blender/models.json, the facts tools/blender/register_art.py files each model under), validate (no files written),
selftest (proves each validator rule catches a model built to break it).
Prints one SF_ART line per model and a final SF_ART_RESULT line; exits 1 if anything failed.
"""

import json
import os
import sys
import traceback

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)

import bpy  # noqa: E402

from sf_kit import export, palette, render, shapes, validate  # noqa: E402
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
    problems = validate.check(root, spec)
    lo, hi = validate.bounds(root)
    size = hi - lo
    print("SF_ART %s tris=%d size=%.3fx%.3fx%.3f problems=%d" % (name, validate.triangles(root), size.x, size.y, size.z, len(problems)))
    for p in problems:
        print("SF_ART_PROBLEM %s: %s" % (name, p))
    if problems or not write:
        return not problems
    if exported:
        export.glb(root, os.path.join(opts["glb"], name + ".glb"))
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
    ok = True
    for name, make, want in cases:
        shapes.reset_scene()
        problems = validate.check(make(), spec)
        if want is None:
            good = not problems
        else:
            good = any(want in p for p in problems)
        print("SF_ART_SELFTEST %s %s %s" % (name, "ok" if good else "FAIL", problems))
        ok = ok and good
    return ok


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
