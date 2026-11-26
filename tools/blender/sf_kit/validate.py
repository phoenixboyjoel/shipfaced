"""Checks every model must pass before it is exported. Returns a list of problems; empty means it passed.

spec keys: budget (max triangles), size (x, y, z extents the model must fit inside, model space, metres),
centre ("origin": bounds centred on the root; "base": sits on z = 0), parts (object names that must exist).
"""

import bpy
from mathutils import Vector

from . import palette, shapes, textures

SIZE_SLACK = 0.002   # metres over the allowed extent before it counts
CENTRE_SLACK = 0.02  # metres the bounds centre may be off


def triangles(root_ob):
    return sum(len(o.data.polygons) for o in shapes.meshes(root_ob))


def bounds(root_ob):
    bpy.context.view_layer.update()
    lo = Vector((1e9, 1e9, 1e9))
    hi = -lo
    for o in shapes.meshes(root_ob):
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            lo = Vector((min(lo.x, w.x), min(lo.y, w.y), min(lo.z, w.z)))
            hi = Vector((max(hi.x, w.x), max(hi.y, w.y), max(hi.z, w.z)))
    return lo, hi


def _placement(root_ob, spec, problems):
    """Budget, named parts, and no scale or rotation on anything: the same for both looks."""
    tris = triangles(root_ob)
    if tris > spec["budget"]:
        problems.append("triangles %d over budget %d" % (tris, spec["budget"]))

    names = {o.name for o in shapes.family(root_ob)}
    for want in spec.get("parts", []):
        if want not in names:
            problems.append("missing part %r" % want)

    for o in shapes.family(root_ob):
        if any(abs(s - 1.0) > 1e-5 for s in o.scale):
            problems.append("%s scale is %s, not 1" % (o.name, tuple(round(s, 4) for s in o.scale)))
        if any(abs(r) > 1e-5 for r in o.rotation_euler):
            problems.append("%s has a rotation; parts are placed, never turned" % o.name)


def _mesh_basics(o, problems):
    """Triangles only and exactly one UV set. Returns False if the UV set count is wrong."""
    mesh = o.data
    if any(len(p.vertices) != 3 for p in mesh.polygons):
        problems.append("%s is not triangulated" % o.name)
    if len(mesh.uv_layers) != 1:
        problems.append("%s has %d UV sets, wants 1" % (o.name, len(mesh.uv_layers)))
        return False
    return True


def check(root_ob, spec):
    problems = []
    all_meshes = shapes.meshes(root_ob)
    if not all_meshes:
        return ["no meshes"]

    _placement(root_ob, spec, problems)

    for o in all_meshes:
        mesh = o.data
        if not _mesh_basics(o, problems):
            continue
        bad = 0
        for uv in mesh.uv_layers[0].data:
            name = palette.swatch_at(uv.uv.x, uv.uv.y)
            if name is None:
                bad += 1
                continue
            cu, cv = palette.uv(name)
            if abs(uv.uv.x - cu) > 1e-4 or abs(uv.uv.y - cv) > 1e-4:
                bad += 1
        if bad:
            problems.append("%s has %d UVs off a swatch centre" % (o.name, bad))

    _extent_and_centre(root_ob, spec, problems)
    return problems


def _images(mat):
    return [n.image for n in mat.node_tree.nodes if n.type == "TEX_IMAGE" and n.image is not None] \
        if mat.node_tree else []


def check_textured(root_ob, spec, own_texture=False):
    """The checks for a "look": "textured" model. Shared-set models (timber.py) may wear only the shared textures'
    materials and must carry the vertex colour "Color". own_texture=True is for a taken-in model: one material with
    its own image instead of the shared set. Either way: no image over textures.MAX_PX, nothing metallic, no normal
    map. The root must carry a library_id (TexturedModel(..., library_id=...)); build_art's manifest needs it.
    Same return form as check()."""
    problems = []
    all_meshes = shapes.meshes(root_ob)
    if not all_meshes:
        return ["no meshes"]

    if "library_id" not in root_ob:
        problems.append("root %s has no library_id" % root_ob.name)
    _placement(root_ob, spec, problems)

    shared = {"tex_" + n for n in textures.NAMES}
    mats = []
    for o in all_meshes:
        mesh = o.data
        _mesh_basics(o, problems)
        slots = list(mesh.materials) or [None]
        for mat in slots:
            if mat is not None and mat not in mats:
                mats.append(mat)
            if not own_texture and (mat is None or mat.name not in shared):
                problems.append("%s uses material %r, not a shared texture" % (o.name, mat.name if mat else None))
        if not own_texture and mesh.color_attributes.get("Color") is None:
            problems.append("%s has no vertex colour layer 'Color'" % o.name)

    if own_texture and len(mats) != 1:
        problems.append("model has %d materials, wants 1 with its own texture" % len(mats))
    for mat in mats:
        images = _images(mat)
        if own_texture and not images:
            problems.append("material %r has no image" % mat.name)
        for img in images:
            w, h = img.size
            if max(w, h) > textures.MAX_PX:
                problems.append("material %r image %r is %dx%d, over %d px" % (mat.name, img.name, w, h, textures.MAX_PX))
        nodes = list(mat.node_tree.nodes) if mat.node_tree else []
        bsdfs = [n for n in nodes if n.type == "BSDF_PRINCIPLED"]
        for bsdf in bsdfs:
            metal = bsdf.inputs["Metallic"]
            if metal.is_linked or metal.default_value > 0.0:
                problems.append("material %r is metallic (%s); wants 0"
                                % (mat.name, "mapped" if metal.is_linked else "%.2f" % metal.default_value))
        if any(n.type == "NORMAL_MAP" for n in nodes) or any(b.inputs["Normal"].is_linked for b in bsdfs):
            problems.append("material %r has a normal map" % mat.name)

    _extent_and_centre(root_ob, spec, problems)
    return problems


def _extent_and_centre(root_ob, spec, problems):
    lo, hi = bounds(root_ob)
    extent = hi - lo
    size = Vector(spec["size"])
    for axis, label in enumerate("xyz"):
        if extent[axis] > size[axis] + SIZE_SLACK:
            problems.append("%s extent %.3f over %.3f" % (label, extent[axis], size[axis]))
    mid = (lo + hi) * 0.5
    slack = spec.get("centre_slack", CENTRE_SLACK)
    if spec.get("centre", "origin") == "origin":
        if max(abs(mid.x), abs(mid.y), abs(mid.z)) > slack:
            problems.append("bounds centre %s is off the origin" % (tuple(round(c, 3) for c in mid),))
    else:
        if abs(lo.z) > CENTRE_SLACK or max(abs(mid.x), abs(mid.y)) > slack:
            problems.append("base is not on z = 0 at the origin (lo.z %.3f)" % lo.z)
    return problems
