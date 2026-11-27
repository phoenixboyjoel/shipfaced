"""Checks every model must pass before it is exported. Returns a list of problems; empty means it passed.

spec keys: budget (max triangles), size (x, y, z extents the model must fit inside, model space, metres),
centre ("origin": bounds centred on the root; "base": sits on z = 0), parts (object names that must exist).
"""

import math

import bpy
from mathutils import Vector

from . import palette, parts, shapes, textures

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


REST_MAX_DEG = 20.0     # a part with a rest may point this far off its rest direction
JOINT_SLACK = 0.001     # metres a cut part's origin may be from its joint (and a vertex outside the hat room)
PUPIL_SLACK = 0.02      # fraction of the eye's radius a pupil may sit off PUPIL_REST


def _open_edges(mesh):
    use = {}
    for poly in mesh.polygons:
        for key in poly.edge_keys:
            use[key] = use.get(key, 0) + 1
    return sum(1 for n in use.values() if n == 1)


def _caps_painted(mesh):
    """True if every cap face (face attribute parts.CAP_LAYER) has all its corners on one UV, and a corner of a
    non-cap face at a vertex on that cap's rim uses the same UV. Caps are told apart by the vertices they share."""
    attr = mesh.attributes.get(parts.CAP_LAYER)
    if attr is None:
        return True
    caps = [p for p in mesh.polygons if attr.data[p.index].value]
    if not caps:
        return True
    uv = mesh.uv_layers[0].data
    beside = {}
    for p in mesh.polygons:
        if not attr.data[p.index].value:
            for li in p.loop_indices:
                beside.setdefault(mesh.loops[li].vertex_index, []).append(tuple(uv[li].uv))
    up = {}

    def find(i):
        while up.setdefault(i, i) != i:
            up[i] = up[up[i]]
            i = up[i]
        return i

    for p in caps:
        vs = list(p.vertices)
        for v in vs[1:]:
            a, b = find(vs[0]), find(v)
            if a != b:
                up[max(a, b)] = min(a, b)
    groups = {}
    for p in caps:
        groups.setdefault(find(p.vertices[0]), []).append(p)
    for faces in groups.values():
        allowed = [u for p in faces for v in p.vertices for u in beside.get(v, [])]
        for p in faces:
            corners = [tuple(uv[li].uv) for li in p.loop_indices]
            first = corners[0]
            if any(abs(c[0] - first[0]) > 1e-6 or abs(c[1] - first[1]) > 1e-6 for c in corners):
                return False
            if not any(abs(a[0] - first[0]) <= 1e-6 and abs(a[1] - first[1]) <= 1e-6 for a in allowed):
                return False
    return True


def check_parts(root_ob, spec):
    """The checks for a model cut into parts (sf_kit/parts.py; spec["parts"]): every mesh has faces and no open edge,
    every cap is painted from beside its cut, every cut part's origin is on its joint and a part with a rest points
    along it, each pupil rests PUPIL_REST of its eye's radius out, and nothing of Body pokes out of the hat room above
    HatSocket. Missing objects are check_textured's to report (spec parts.requires). Same return form as check()."""
    bpy.context.view_layer.update()
    P = spec["parts"]
    obs = {o.name: o for o in shapes.family(root_ob)}
    problems = []
    for o in shapes.meshes(root_ob):
        mesh = o.data
        if not len(mesh.polygons):
            problems.append("%s has no faces" % o.name)
            continue
        n = _open_edges(mesh)
        if n:
            problems.append("%s has %d open edges; a cut must be capped" % (o.name, n))
        if not _caps_painted(mesh):
            problems.append("%s cap is not painted from beside its cut" % o.name)

    for c in P.get("cuts", []):
        o = obs.get(c["name"])
        if o is None or o.type != "MESH" or not len(o.data.polygons):
            continue
        origin = o.matrix_world.translation
        off = (origin - parts.joint(spec, c["name"])).length
        if off > JOINT_SLACK:
            problems.append("%s origin is %.3f m from its joint" % (c["name"], off))
        if c.get("rest"):
            pts = [o.matrix_world @ v.co for v in o.data.vertices]
            line = sum(pts, Vector()) / len(pts) - origin
            want = Vector(c["rest"]["dir"])
            angle = math.degrees(line.angle(want)) if line.length > 1e-9 and want.length > 1e-9 else 180.0
            if angle > REST_MAX_DEG:
                problems.append("%s points %.0f degrees off its rest direction" % (c["name"], angle))

    eyes = P.get("eyes")
    if eyes:
        r = float(eyes["radius"])
        for side in "LR":
            eye, pupil = obs.get("Eye" + side), obs.get("Pupil" + side)
            if eye is None or pupil is None:
                continue
            out = (pupil.matrix_world.translation - eye.matrix_world.translation).length / r
            if abs(out - parts.PUPIL_REST) > PUPIL_SLACK:
                problems.append("Pupil%s rests %.2f of its eye's radius out, wants %.2f" % (side, out, parts.PUPIL_REST))

    room = P.get("hat_room")
    if room and "HatSocket" in obs and "Body" in obs:
        poke = parts.hat_poke(obs["Body"], obs["HatSocket"], room)
        if poke > JOINT_SLACK:
            problems.append("head pokes %.3f m out of the hat room above HatSocket" % poke)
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
