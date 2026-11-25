"""Checks every model must pass before it is exported. Returns a list of problems; empty means it passed.

spec keys: budget (max triangles), size (x, y, z extents the model must fit inside, model space, metres),
centre ("origin": bounds centred on the root; "base": sits on z = 0), parts (object names that must exist).
"""

import bpy
from mathutils import Vector

from . import palette, shapes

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


def check(root_ob, spec):
    problems = []
    all_meshes = shapes.meshes(root_ob)
    if not all_meshes:
        return ["no meshes"]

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

    for o in all_meshes:
        mesh = o.data
        if any(len(p.vertices) != 3 for p in mesh.polygons):
            problems.append("%s is not triangulated" % o.name)
        if len(mesh.uv_layers) != 1:
            problems.append("%s has %d UV sets, wants 1" % (o.name, len(mesh.uv_layers)))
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
