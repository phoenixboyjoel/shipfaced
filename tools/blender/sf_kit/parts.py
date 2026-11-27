"""Cutting a taken-in model into rigid named parts the game can move: cut(root, spec) works on what intake.take_in
returns, driven by the spec's "parts" section. What each field means and what each refusal says:
tools/blender/intake/README.md, "Cutting a character into parts".

Every point in the spec is in the sized frame take_in leaves (metres; x across, -y the front, z up from the floor; the
centre of the base at 0, 0, 0; limbs as drawn). In order, cut():
  1. renames the mesh "Body" and, with "widen", scales x and y of every vertex under below_z about the vertical axis;
  2. reads the texels under eyes.white_at and eyes.pupil_at (before any cut, on the whole model); with eyes.cover,
     moves the UVs of the painted eye's faces onto one body-coloured texel (cover);
  3. makes each cut in turn: the faces of `from` (inside `within`, if given) on the normal's side of the plane become
     the part; both holes are capped with a dome painted with one texel from a corner beside the cut;
  4. turns each part with a `rest`, and everything under it, about its joint (baked into the vertices);
  5. makes the eyes, pupils, HatSocket and markers;
  6. moves everything so `origin` is 0, 0, 0, gives each part its joint as its origin, and parents them.

Same source and spec give the same mesh every time (an approval is tied to the GLB's hash): everything is done in the
order the spec and the mesh give, with bmesh's own operators; sets are used only to ask "is it in", never to order.
"""

import math
from contextlib import contextmanager

import bmesh
import bpy
from mathutils import Matrix, Quaternion, Vector, geometry

from . import intake, shapes

PUPIL_REST = 0.72               # a pupil's centre sits this fraction of its eye's radius straight ahead (-y)
# A pupil's radii, as fractions of its eye's radius (x, y, z). Deep enough in y that its front stands 0.08 of the
# radius proud of the eye (0.72 + 0.36), clear of the eye ball's flat facets (they dip to about 0.95 of the radius);
# at 0.3 deep it stood only 0.02 proud and the facets notched its edge. Narrow enough in x and z that the disc seen
# where it leaves the eye is about 0.33 of the radius across, as before.
PUPIL_RADII = (0.26, 0.36, 0.26)
BALL_SEGMENTS = (12, 7)         # an eye or pupil ball unless eyes.ball / eyes.pupil_ball say: around, top to bottom
CAP_BULGE = 0.5                 # a cap's middle stands out from its cut by this times the rim's mean radius
CAP_RINGS = 3                   # bands of a cap's dome from rim to apex; 1 is a fan of triangles about the apex
CAP_LAYER = "sf_cap"            # the face attribute marking cap faces (check_parts reads it)
PLANE_EPS = 1e-4                # a vertex this close to a cut plane is on it, so no sliver faces are made
BOX_EPS = 1e-6
NEAR_M = 0.02                   # white_at and pupil_at must be this close to a face
TOP_TIE_M = 1e-3                # vertices this close to the highest one share the hat socket's line (their mean x, y)
COVER_SAMPLES = 4               # eyes.cover reads each face's texels on a triangular grid of this many steps a side
COVER_MAX_SHARE = 0.08          # eyes.cover refuses to take more than this share of the mesh's faces (both eyes)
_REGION = "sf_region"           # a scratch face layer marking the faces a cut may take; removed before writing

_POSED = {}                     # spec name -> {part name: the turn its rest and its parents' rests gave it}; cut fills it


class PartsError(intake.IntakeError):
    """A model that cannot be cut into its parts, with a plain reason that starts with the model's name."""


# ---- the spec -----------------------------------------------------------------------------------

def _parts(spec):
    name = spec.get("name", "?")
    P = spec.get("parts")
    if not isinstance(P, dict):
        raise PartsError("%s: the spec has no 'parts'" % name)
    for key in ("requires", "body_budget", "size", "origin"):
        if key not in P:
            raise PartsError("%s: parts has no %r" % (name, key))
    for key in ("size", "origin"):
        if len(P[key]) != 3:
            raise PartsError("%s: parts.%s %r must be three numbers" % (name, key, P[key]))
    for c in P.get("cuts", []):
        for key in ("name", "from", "plane", "joint"):
            if key not in c:
                raise PartsError("%s: cut %r has no %r" % (name, c.get("name"), key))
        if "cap_rings" in c and (not isinstance(c["cap_rings"], int) or isinstance(c["cap_rings"], bool)
                                 or c["cap_rings"] < 1):
            raise PartsError("%s: %s: cap_rings %r must be a whole number, 1 or more" % (name, c["name"], c["cap_rings"]))
        if "rest" in c and "dir" not in c["rest"]:
            raise PartsError("%s: %s: rest has no 'dir'" % (name, c["name"]))
    eyes = P.get("eyes")
    if eyes:
        for key in ("radius", "L", "R", "white_at", "pupil_at"):
            if key not in eyes:
                raise PartsError("%s: eyes has no %r" % (name, key))
        cover = eyes.get("cover")
        if cover is not None:
            for key in ("box", "cover_at", "white_min", "white_spread", "dark_max"):
                if key not in cover:
                    raise PartsError("%s: eyes.cover has no %r" % (name, key))
            if "min" not in cover["box"] or "max" not in cover["box"]:
                raise PartsError("%s: eyes.cover.box needs 'min' and 'max'" % name)
        for key in ("ball", "pupil_ball"):
            ball = eyes.get(key, list(BALL_SEGMENTS))
            if (not isinstance(ball, (list, tuple)) or len(ball) != 2
                    or any(not isinstance(k, int) or isinstance(k, bool) for k in ball) or ball[0] < 3 or ball[1] < 2):
                raise PartsError("%s: eyes.%s %r must be [segments, rings], whole numbers, at least [3, 2]"
                                 % (name, key, ball))
    made = names(spec)
    twice = sorted({n for n in made if made.count(n) > 1})
    if twice:
        raise PartsError("%s: the spec makes %s more than once" % (name, ", ".join(twice)))
    return P


def names(spec):
    """Every object name the spec makes, "Body" first, then the cuts in order, the eyes and pupils, HatSocket and the
    markers."""
    P = spec["parts"]
    out = ["Body"] + [c["name"] for c in P.get("cuts", [])]
    if P.get("eyes"):
        out += ["EyeL", "EyeR", "PupilL", "PupilR"]
    if P.get("hat_room"):
        out.append("HatSocket")
    out += [m["name"] for m in P.get("markers", [])]
    return out


def _cuts(spec):
    return {c["name"]: c for c in spec["parts"].get("cuts", [])}


def _turn(spec, part):
    """The turn that the rests gave `part` (its own rest and those of every part above it). Known for any part once
    cut() has run on this spec's model; before that, only for a part with no rest above or on it."""
    posed = _POSED.get(spec.get("name"), {})
    if part in posed:
        return posed[part]
    cuts = _cuts(spec)
    up = part
    while up in cuts:
        if cuts[up].get("rest"):
            raise PartsError("%s: %s rests, so where %s ends up is known only after cut()" % (spec.get("name"), up, part))
        up = cuts[up]["from"]
    return Matrix.Identity(4)


def joint(spec, name):
    """Where the cut part `name`'s origin must be in the finished model: its joint, turned by the rests of the parts
    above it, less the spec's origin."""
    cuts = _cuts(spec)
    if name not in cuts:
        raise PartsError("%s: %s is not a cut part" % (spec.get("name"), name))
    c = cuts[name]
    return _turn(spec, c["from"]) @ Vector(c["joint"]) - Vector(spec["parts"]["origin"])


# ---- cutting ------------------------------------------------------------------------------------

def cut(root, spec):
    """Cuts the model under `root` (as take_in returned it) into the parts the spec names and adds its eyes, pupils,
    HatSocket and markers. Raises PartsError with a plain reason if it cannot."""
    name = spec["name"]
    P = _parts(spec)
    meshes = shapes.meshes(root)
    if len(meshes) != 1:
        raise PartsError("%s: cut wants the one mesh take_in makes, found %d" % (name, len(meshes)))
    body = meshes[0]
    _rename(name, body, "Body")
    mat = body.data.materials[0] if len(body.data.materials) else None
    image = _image(mat)
    if image is None:
        raise PartsError("%s: its material has no image to paint caps and eyes from" % name)

    if P.get("widen"):
        _widen(body.data, P["widen"])
    eyes = P.get("eyes")
    if eyes:
        white = _texel(name, body.data, image, eyes["white_at"], "white_at")
        pupil = _texel(name, body.data, image, eyes["pupil_at"], "pupil_at")
        if eyes.get("cover"):           # after the eye texels are read, before any cut (cuts copy the UVs)
            cover(name, body.data, image, eyes["cover"])

    objs = {"Body": body}
    parent = {}
    cuts = P.get("cuts", [])
    for c in cuts:
        src = objs.get(c["from"])       # Body or a part cut before this one
        if src is None:
            raise PartsError("%s: %s: %r is not a part to cut from" % (name, c["name"], c["from"]))
        objs[c["name"]] = _cut_one(name, src, c, mat)
        parent[c["name"]] = c["from"]

    turns = {n: Matrix.Identity(4) for n in objs}
    for c in cuts:
        if not c.get("rest"):
            continue
        T = _rest_turn(name, c, objs[c["name"]].data, turns[c["from"]] @ Vector(c["joint"]))
        for n in _under(c["name"], cuts):
            objs[n].data.transform(T)
            turns[n] = T @ turns[n]
    _POSED[name] = dict(turns)

    origin = Vector(P["origin"])
    world = {"Body": Vector((0.0, 0.0, 0.0))}
    body.data.transform(Matrix.Translation(-origin))
    for c in cuts:
        at = turns[c["from"]] @ Vector(c["joint"])
        objs[c["name"]].data.transform(Matrix.Translation(-at))
        world[c["name"]] = at - origin

    if eyes:
        r = float(eyes["radius"])
        lid = eyes.get("lid")
        for side, mirror in (("L", 1.0), ("R", -1.0)):
            centre = Vector(eyes[side])
            plane = None
            if lid:
                at, no = Vector(lid["at"]), Vector(lid["normal"])
                if mirror < 0:          # the lid is given for EyeL; EyeR's is its mirror across x = 0
                    at, no = Vector((-at.x, at.y, at.z)), Vector((-no.x, no.y, no.z))
                plane = (at - centre, no.normalized())
            objs["Eye" + side] = _ball(name, "Eye" + side, (r, r, r), white, mat, plane,
                                       tuple(eyes.get("ball", BALL_SEGMENTS)))
            objs["Pupil" + side] = _ball(name, "Pupil" + side, tuple(k * r for k in PUPIL_RADII), pupil, mat, None,
                                         tuple(eyes.get("pupil_ball", BALL_SEGMENTS)))
            world["Eye" + side] = centre - origin
            world["Pupil" + side] = world["Eye" + side] + Vector((0.0, -PUPIL_REST * r, 0.0))
            parent["Eye" + side] = "Body"
            parent["Pupil" + side] = "Eye" + side

    if P.get("hat_room"):
        objs["HatSocket"] = _empty(name, "HatSocket")
        world["HatSocket"] = _hat_socket(body.data, P["hat_room"])
        parent["HatSocket"] = "Body"

    for m in P.get("markers", []):
        if m.get("parent") not in objs:
            raise PartsError("%s: marker %s: %r is not a part" % (name, m["name"], m.get("parent")))
        objs[m["name"]] = _empty(name, m["name"])
        world[m["name"]] = turns.get(m["parent"], Matrix.Identity(4)) @ Vector(m.get("at", (0, 0, 0))) - origin
        parent[m["name"]] = m["parent"]

    for n in names(spec)[1:]:
        ob = objs[n]
        ob.parent = objs[parent[n]]
        ob.location = world[n] - world[parent[n]]
    for n in names(spec):
        ob = objs[n]
        if ob.type == "MESH":
            _triangulate(ob.data)
            intake._shade(ob.data)
            _sharp_rims(ob.data)
    bpy.context.view_layer.update()


def _sharp_rims(me):
    """Marks every edge between a cap face and a face of the surface hard. At rest a cap is hidden inside the next
    part, but a smooth edge would let its faces into the rim vertices' normals and tilt the wall's shading towards the
    cut's axis (a band at every cut). Hard, the wall's corners at the rim take their normals from the wall's faces
    alone, as the uncut surface did there, and the cap stays smooth among its own faces."""
    caps = me.attributes.get(CAP_LAYER)
    if caps is None:
        return
    flags = [bool(d.value) for d in caps.data]
    seen = {}
    for p in me.polygons:
        for key in p.edge_keys:
            seen.setdefault(key, set()).add(flags[p.index])
    rims = {key for key, kinds in seen.items() if len(kinds) == 2}
    if not rims:
        return
    sharp = me.attributes.get("sharp_edge") or me.attributes.new("sharp_edge", "BOOLEAN", "EDGE")
    values = [False] * len(me.edges)
    sharp.data.foreach_get("value", values)
    for e in me.edges:
        if e.key in rims:
            values[e.index] = True
    sharp.data.foreach_set("value", values)


def _triangulate(me):
    """Triangulates every face that is not a triangle (BEAUTY, as take_in). Face normals are brought up to date first:
    BEAUTY projects each face on its normal, and a stale one gave different triangles from run to run (measured on
    the eye balls: two runs, two GLB hashes)."""
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.normal_update()
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3], quad_method="BEAUTY",
                          ngon_method="BEAUTY")
    bm.to_mesh(me)
    bm.free()


def _rename(name, ob, want):
    ob.name = want
    ob.data.name = want
    if ob.name != want:
        raise PartsError("%s: an object named %s is already in the scene" % (name, want))


def _image(mat):
    if mat is None or mat.node_tree is None:
        return None
    return next((n.image for n in mat.node_tree.nodes if n.type == "TEX_IMAGE" and n.image is not None), None)


def _widen(me, widen):
    below = float(widen["below_z"])
    kx, ky = float(widen.get("x", 1.0)), float(widen.get("y", 1.0))
    for v in me.vertices:
        if v.co.z < below:
            v.co = Vector((v.co.x * kx, v.co.y * ky, v.co.z))


def _texel(name, me, image, at, label):
    """The UV at the centre of the texel under the point `at` on the mesh's surface (the nearest face, within NEAR_M)."""
    p = Vector(at)
    uvs = me.uv_layers[0].data
    best = None
    for poly in me.polygons:
        vs = [me.vertices[i].co for i in poly.vertices]
        li = list(poly.loop_indices)
        for k in range(1, len(vs) - 1):
            tri = (vs[0], vs[k], vs[k + 1])
            q = geometry.closest_point_on_tri(p, *tri)
            d = (q - p).length
            if best is None or d < best[0]:
                best = (d, q, tri, (li[0], li[k], li[k + 1]))
    if best is None or best[0] > NEAR_M:
        raise PartsError("%s: no face within %.2f m of %s" % (name, NEAR_M, label))
    _, q, tri, loops = best
    corners = [Vector((uvs[i].uv[0], uvs[i].uv[1], 0.0)) for i in loops]
    uv = geometry.barycentric_transform(q, *tri, *corners)
    w, h = image.size
    u = (min(w - 1, math.floor((uv.x % 1.0) * w)) + 0.5) / w
    v = (min(h - 1, math.floor((uv.y % 1.0) * h)) + 0.5) / h
    return (u, v)


def eye_coloured(rgb, cover):
    """True for a texel (0..255 numbers) the cover treats as painted eye: white or pale grey (every channel at least
    cover.white_min and no more than cover.white_spread apart) or very dark (every channel at most cover.dark_max)."""
    lo, hi = min(rgb), max(rgb)
    return (lo >= cover["white_min"] and hi - lo <= cover["white_spread"]) or hi <= cover["dark_max"]


def _mirror_box(box):
    lo, hi = box["min"], box["max"]
    return [-hi[0], lo[1], lo[2]], [-lo[0], hi[1], hi[2]]


def cover(name, me, image, spec):
    """Covers a model's painted eyes: in each eye's region (cover.box for EyeL, its mirror across x = 0 for EyeR), every
    face whose centre is in the region and any of whose sampled texels is eye-coloured (eye_coloured) has all its
    corners' UVs moved onto the centre of the texel under cover.cover_at (EyeR: under its mirror). Faces are taken in
    mesh order and nothing else changes, so the result is the same every time; the image is not touched. A face that
    straddles the eye's edge is covered whole. Refuses a region with no eye-coloured face, a cover that would take more
    than COVER_MAX_SHARE of the mesh's faces, and a cover_at whose texel is itself eye-coloured. Returns the number of
    faces covered for EyeL and EyeR."""
    import numpy as np

    w, h = image.size
    px = np.empty(w * h * 4, dtype=np.float32)
    image.pixels.foreach_get(px)
    px = np.round(px.reshape(h, w, 4)[:, :, :3] * 255.0).astype(np.int32)

    def rgb(u, v):
        return tuple(int(c) for c in px[min(h - 1, int(math.floor((v % 1.0) * h))),
                                        min(w - 1, int(math.floor((u % 1.0) * w)))])

    uvs = me.uv_layers[0].data
    picks = []
    for side, mirror in (("L", 1.0), ("R", -1.0)):
        lo, hi = (spec["box"]["min"], spec["box"]["max"]) if mirror > 0 else _mirror_box(spec["box"])
        at = list(spec["cover_at"])
        if mirror < 0:
            at[0] = -at[0]
        faces = []
        for poly in me.polygons:
            if not _inside(poly.center, lo, hi):
                continue
            li = list(poly.loop_indices)
            corners = [uvs[i].uv for i in li]
            hit = False
            for k in range(1, len(corners) - 1):
                tri = (corners[0], corners[k], corners[k + 1])
                for a in range(COVER_SAMPLES + 1):
                    for b in range(COVER_SAMPLES + 1 - a):
                        s, t = a / COVER_SAMPLES, b / COVER_SAMPLES
                        u = tri[0][0] * (1 - s - t) + tri[1][0] * s + tri[2][0] * t
                        v = tri[0][1] * (1 - s - t) + tri[1][1] * s + tri[2][1] * t
                        if eye_coloured(rgb(u, v), spec):
                            hit = True
                            break
                    if hit:
                        break
                if hit:
                    break
            if hit:
                faces.append(poly.index)
        if not faces:
            raise PartsError("%s: eyes.cover: Eye%s's region holds no eye-coloured face" % (name, side))
        picks.append((side, at, faces))
    total = sum(len(f) for _, _, f in picks)
    if total > COVER_MAX_SHARE * len(me.polygons):
        raise PartsError("%s: eyes.cover would cover %d of %d faces, over %d%% of the model; narrow its box or its "
                         "colour test" % (name, total, len(me.polygons), round(COVER_MAX_SHARE * 100)))
    paint = []                      # both texels are read before any UV moves
    for side, at, faces in picks:
        uv = _texel(name, me, image, at, "eyes.cover.cover_at" + ("" if side == "L" else " (mirrored)"))
        got = rgb(*uv)
        if eye_coloured(got, spec):
            raise PartsError("%s: eyes.cover: cover_at%s lands on an eye-coloured texel %s; pick a point on the body's "
                             "own colour" % (name, "" if side == "L" else " (mirrored for EyeR)", got))
        paint.append(uv)
    counts = []
    for (side, at, faces), uv in zip(picks, paint):
        for f in faces:
            for li in me.polygons[f].loop_indices:
                uvs[li].uv = uv
        counts.append(len(faces))
    print("SF_ART_COVER %s EyeL=%d EyeR=%d faces of %d" % (name, counts[0], counts[1], len(me.polygons)))
    return counts


def _inside(co, lo, hi):
    return all(lo[i] - BOX_EPS <= co[i] <= hi[i] + BOX_EPS for i in range(3))


def _geom(faces):
    """The faces with their edges and vertices, each once, in the order the faces give them."""
    verts, edges, seen = [], [], set()
    for f in faces:
        for v in f.verts:
            if v not in seen:
                seen.add(v)
                verts.append(v)
        for e in f.edges:
            if e not in seen:
                seen.add(e)
                edges.append(e)
    return verts + edges + list(faces)


def _cut_one(name, src, c, mat):
    """Cuts the part `c` out of the mesh object `src`. Returns the new part's object; caps both holes."""
    at = Vector(c["plane"]["at"])
    n = Vector(c["plane"]["normal"]).normalized()
    within = c.get("within")
    bm = bmesh.new()
    bm.from_mesh(src.data)
    region = bm.faces.layers.int.new(_REGION)
    if within:
        lo, hi = Vector(within["min"]), Vector(within["max"])
        faces = [f for f in bm.faces if all(_inside(v.co, lo, hi) for v in f.verts)]
    else:
        faces = list(bm.faces)
    for f in faces:
        f[region] = 1
    if faces:
        bmesh.ops.bisect_plane(bm, geom=_geom(faces), dist=PLANE_EPS, plane_co=at, plane_no=n)
    taken = [f for f in bm.faces if f[region] and (f.calc_center_median() - at).dot(n) > PLANE_EPS]
    if not taken:
        bm.free()
        raise PartsError("%s: %s: its region holds no faces" % (name, c["name"]))
    bm.verts.index_update()
    bm.faces.index_update()
    took = {f.index for f in taken}
    del taken, faces
    bm.faces.layers.int.remove(region)      # this reallocates face data: no face reference may be used past here
    pairs = []
    for e in bm.edges:
        sides = [f.index in took for f in e.link_faces]
        if any(sides) and not all(sides):
            pairs.append((e.verts[0].index, e.verts[1].index))
    bulge = float(c.get("cap_bulge", CAP_BULGE))
    rings = int(c.get("cap_rings", CAP_RINGS))

    part_bm = bm.copy()
    _cap(part_bm, _keep(part_bm, took, pairs, True), -n, bulge, rings)
    _cap(bm, _keep(bm, took, pairs, False), n, bulge, rings)

    me = bpy.data.meshes.new(c["name"])
    part_bm.to_mesh(me)
    part_bm.free()
    bm.to_mesh(src.data)
    bm.free()
    if mat is not None:
        me.materials.append(mat)
    ob = bpy.data.objects.new(c["name"], me)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = src.parent
    if ob.name != c["name"]:
        raise PartsError("%s: an object named %s is already in the scene" % (name, c["name"]))
    return ob


def _keep(bm, took, pairs, keep_taken):
    """Deletes from bm the faces not taken (keep_taken) or the faces taken (not keep_taken); returns the rim: the edges
    of `pairs` (vertex indices) that are left with one face."""
    bm.verts.index_update()
    bm.faces.index_update()
    bm.verts.ensure_lookup_table()
    rim = [bm.edges.get((bm.verts[a], bm.verts[b])) for a, b in pairs]
    gone = [f for f in bm.faces if (f.index in took) != keep_taken]
    bmesh.ops.delete(bm, geom=gone, context="FACES")
    return [e for e in rim if e is not None and e.is_valid and len(e.link_loops) == 1]


def _dome_point(v, centre, outward, a, h, t):
    """The point a fraction t of the way from rim vertex v (t = 0) to the apex (t = 1) along a spherical cap of base
    radius a and height h about the axis through `centre` along `outward`. The rim's own unevenness (its distance from
    the axis and its offset along it) fades out towards the apex, so ring 0 is the rim itself."""
    d = v - centre
    along = d.dot(outward)
    perp = d - outward * along
    if h < 1e-6 or a < 1e-9:                    # flat: straight in towards the centre
        return centre + d * (1.0 - t)
    rs = (a * a + h * h) / (2.0 * h)            # the sphere's radius; its centre is centre + outward * (h - rs)
    phi = math.atan2(a, rs - h) * (1.0 - t)     # polar angle from the axis, rim to apex
    scale = perp.length / a if perp.length > 1e-12 else 0.0
    u = perp.normalized() if perp.length > 1e-12 else Vector((0.0, 0.0, 0.0))
    return (centre + outward * (h - rs + rs * math.cos(phi)) + u * (rs * math.sin(phi) * scale)
            + outward * (along * (1.0 - t)))


def _cap(bm, rim, outward, bulge, rings=CAP_RINGS):
    """Closes each loop of rim edges with a dome: `rings` bands from the rim up to one new vertex, the apex, at the
    loop's centre moved `outward` by bulge times the loop's mean radius, the bands following a spherical cap of that
    height (rings 1 is a fan of triangles about the apex). Ring vertices are made by arithmetic, in the order of the
    rim's vertices, so the mesh is the same every time. Each cap face is marked CAP_LAYER, shaded smooth and painted
    with the UV of one corner beside the cut (the rim corner of the largest face along the loop). Faces run against
    their neighbours' winding, so the cap faces out as the surface does."""
    rings = max(1, int(rings))
    cap = bm.faces.layers.int.get(CAP_LAYER) or bm.faces.layers.int.new(CAP_LAYER)
    uv = bm.loops.layers.uv.active
    bm.verts.index_update()
    up = {}

    def find(i):
        while up.setdefault(i, i) != i:
            up[i] = up[up[i]]
            i = up[i]
        return i

    for e in rim:
        a, b = find(e.verts[0].index), find(e.verts[1].index)
        if a != b:
            up[max(a, b)] = min(a, b)
    loops = {}
    for e in rim:
        loops.setdefault(find(e.verts[0].index), []).append(e)
    for edges in loops.values():
        verts, seen = [], set()
        for e in edges:
            for v in e.verts:
                if v.index not in seen:
                    seen.add(v.index)
                    verts.append(v)
        centre = sum((v.co for v in verts), Vector()) / len(verts)
        radius = sum((v.co - centre).length for v in verts) / len(verts)
        height = bulge * radius
        ring = {v.index: [v] for v in verts}    # rim vertex -> its vertex on ring 0 (itself), 1, ..., rings - 1
        for k in range(1, rings):
            for v in verts:
                ring[v.index].append(bm.verts.new(_dome_point(v.co, centre, outward, radius, height, k / rings)))
        apex = bm.verts.new(centre + outward * height)
        best = None
        for e in edges:
            loop = e.link_loops[0]
            area = loop.face.calc_area()
            if best is None or area > best[0]:
                best = (area, loop)
        paint = best[1][uv].uv.copy() if uv is not None else None
        for e in edges:
            loop = e.link_loops[0]
            a, b = ring[loop.vert.index], ring[loop.link_loop_next.vert.index]
            tris = []
            for k in range(rings - 1):
                tris.append((b[k], a[k], a[k + 1]))
                tris.append((b[k], a[k + 1], b[k + 1]))
            tris.append((b[-1], a[-1], apex))
            for corners in tris:
                f = bm.faces.new(corners)
                f[cap] = 1
                f.material_index = loop.face.material_index
                f.smooth = True
                if paint is not None:
                    for corner in f.loops:
                        corner[uv].uv = paint


def _under(part, cuts):
    """`part` and every part cut from it, at any depth, in cut order."""
    out = [part]
    for c in cuts:
        if c["from"] in out and c["name"] not in out:
            out.append(c["name"])
    return out


def _rest_turn(name, c, me, at):
    """The turn about `at` by the shortest turn that brings the line from `at` to the centroid of the mesh's vertices
    onto rest.dir, then rest.roll_deg about rest.dir."""
    centroid = sum((v.co for v in me.vertices), Vector()) / max(1, len(me.vertices))
    line = centroid - at
    if line.length < 1e-6:
        raise PartsError("%s: %s: its centroid is on its joint, so it has no direction to rest" % (name, c["name"]))
    d = Vector(c["rest"]["dir"]).normalized()
    q = line.normalized().rotation_difference(d)
    roll = float(c["rest"].get("roll_deg", 0.0))
    if roll:
        q = Quaternion(d, math.radians(roll)) @ q
    return Matrix.Translation(at) @ q.to_matrix().to_4x4() @ Matrix.Translation(-at)


def _ball(name, ob_name, radii, paint, mat, lid, segments=BALL_SEGMENTS):
    """An eye or pupil: a ball of `radii` (`segments`: around, and top to bottom) about its own origin, every corner
    painted with `paint`. With lid (a point and normal in the ball's frame), the ball is cut away on the normal's side
    and capped flat."""
    bm = _sphere(radii, segments)
    layer = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        for corner in f.loops:
            corner[layer].uv = paint
    if lid is not None:
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=PLANE_EPS, plane_co=lid[0],
                               plane_no=lid[1], clear_outer=True)
        _cap(bm, [e for e in bm.edges if e.is_boundary], lid[1], 0.0, 1)     # flat: a fan is enough
    me = bpy.data.meshes.new(ob_name)
    bm.to_mesh(me)
    bm.free()
    if mat is not None:
        me.materials.append(mat)
    ob = bpy.data.objects.new(ob_name, me)
    bpy.context.scene.collection.objects.link(ob)
    if ob.name != ob_name:
        raise PartsError("%s: an object named %s is already in the scene" % (name, ob_name))
    return ob


def _sphere(radii, segments=BALL_SEGMENTS):
    """A UV ball of `radii`, `segments` around and top to bottom, in triangles, built vertex by vertex. Not
    bmesh.ops.create_uvsphere: on Blender 5.2 that gave its vertices in a different order on every call (measured:
    three calls in one process, three different meshes), which would change the GLB's bytes."""
    around, down = segments
    bm = bmesh.new()
    top = bm.verts.new((0.0, 0.0, radii[2]))
    rings = []
    for j in range(1, down):
        polar = math.pi * j / down
        rings.append([bm.verts.new((radii[0] * math.sin(polar) * math.cos(math.tau * k / around),
                                    radii[1] * math.sin(polar) * math.sin(math.tau * k / around),
                                    radii[2] * math.cos(polar))) for k in range(around)])
    bottom = bm.verts.new((0.0, 0.0, -radii[2]))
    for k in range(around):
        n = (k + 1) % around
        bm.faces.new((top, rings[0][k], rings[0][n]))
        for a, b in zip(rings, rings[1:]):
            bm.faces.new((a[k], b[k], b[n]))
            bm.faces.new((a[k], b[n], a[n]))
        bm.faces.new((rings[-1][k], bottom, rings[-1][n]))
    bm.normal_update()
    return bm


def _empty(name, ob_name):
    ob = bpy.data.objects.new(ob_name, None)
    ob.empty_display_size = 0.03
    bpy.context.scene.collection.objects.link(ob)
    if ob.name != ob_name:
        raise PartsError("%s: an object named %s is already in the scene" % (name, ob_name))
    return ob


def _hat_socket(me, room):
    """On the vertical line through the highest vertex (the mean x, y of those within TOP_TIE_M of it), the lowest
    height where every vertex above it is inside the half-ellipsoid of room.radius and room.height."""
    r, h = float(room["radius"]), float(room["height"])
    cos = [v.co.copy() for v in me.vertices]
    top = max(c.z for c in cos)
    tied = [c for c in cos if c.z >= top - TOP_TIE_M]
    x0 = sum(c.x for c in tied) / len(tied)
    y0 = sum(c.y for c in tied) / len(tied)
    low = -math.inf
    for c in cos:
        d2 = ((c.x - x0) ** 2 + (c.y - y0) ** 2) / (r * r)
        low = max(low, c.z if d2 >= 1.0 else c.z - h * math.sqrt(1.0 - d2))
    return Vector((x0, y0, low))


def hat_poke(body_ob, socket_ob, room):
    """How far (metres) the furthest Body vertex above the socket lies outside the hat room's half-ellipsoid, measured
    along the line from the socket; 0 if none does."""
    r, h = float(room["radius"]), float(room["height"])
    s = socket_ob.matrix_world.translation
    worst = 0.0
    for v in body_ob.data.vertices:
        w = body_ob.matrix_world @ v.co
        if w.z <= s.z + 1e-6:
            continue
        k = math.sqrt(((w.x - s.x) ** 2 + (w.y - s.y) ** 2) / (r * r) + ((w.z - s.z) / h) ** 2)
        if k > 1.0:
            worst = max(worst, (w - s).length * (1.0 - 1.0 / k))
    return worst


# ---- the "moved" sheet --------------------------------------------------------------------------

@contextmanager
def swung(root, spec):
    """Inside the block, each cut part with swing_deg is turned by it (Blender XYZ degrees about its origin, its
    children with it); on leaving, every one is put back to no rotation. For the review sheet only: never exported."""
    obs = {o.name: o for o in shapes.family(root)}
    turned = []
    try:
        for c in spec["parts"].get("cuts", []):
            if c.get("swing_deg") and c["name"] in obs:
                ob = obs[c["name"]]
                ob.rotation_euler = [math.radians(float(a)) for a in c["swing_deg"]]
                turned.append(ob)
        bpy.context.view_layer.update()
        yield root
    finally:
        for ob in turned:
            ob.rotation_euler = (0.0, 0.0, 0.0)
        bpy.context.view_layer.update()
