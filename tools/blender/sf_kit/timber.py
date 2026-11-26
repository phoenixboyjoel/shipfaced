"""Textured models: bevelled, uneven planks, staves, straps and rivets that wear the shared painted textures
(textures.py). Promoted from the art direction B test (spike_models.py, "way 1"); same behaviour, and the same seed
gives the same mesh.

A TexturedModel is assembled from parts. Each part is built in its own local frame where local y runs along the grain
and local z points out of the surface, so one box-projection rule (box_uv) gives every part grain along its length at
one tile per textures.TILE_M metres, with a random offset per part. All random variation (widths, lengths, tilt, warp,
chips, tint) comes from the model's one seeded generator, so a build repeats exactly.

build() then drops triangles no ray can leave, ray-casts the model against itself and a ground plane at z = 0 to darken
crevices, and stores that occlusion and a small per-part tint in the vertex colour "Color", which the material (and
glTF) multiplies into the texture. Shading is smooth with face-area weighted normals, so big faces stay flat and the
45-degree chamfers read as rounded edges; rivets are flat. Axes as the rest of sf_kit: Blender Z up, front faces -Y.
"""

import math
import random

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

from . import textures

SMOOTH_DEG = 50.0    # edges sharper than this stay hard; chamfers are 45 degrees so they shade round
FACE = 0.84          # vertex-colour value on flat faces; chamfers keep 1.0, so edges read as painted highlights
WOOD = ("timber_dark", "timber_light", "paint_green")
GRADE = {name: (1.0, 1.0, 1.0) for name in textures.NAMES}   # per-texture colour grade (multiplies; can only darken)


# ---- 2D outlines --------------------------------------------------------------------------------

def _signed_area(poly):
    return 0.5 * sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1]
                     for i in range(len(poly)))


def _ccw(poly):
    return list(poly) if _signed_area(poly) > 0 else list(reversed(poly))


def _inset(poly, d):
    """Offsets a CCW polygon inward by d (miter, clamped so sharp notches do not explode)."""
    n = len(poly)
    out = []
    for i in range(n):
        p0, p1, p2 = Vector(poly[i - 1]), Vector(poly[i]), Vector(poly[(i + 1) % n])
        e1, e2 = (p1 - p0), (p2 - p1)
        if e1.length < 1e-9 or e2.length < 1e-9:
            out.append(tuple(p1))
            continue
        e1.normalize()
        e2.normalize()
        n1, n2 = Vector((-e1.y, e1.x)), Vector((-e2.y, e2.x))
        m = n1 + n2
        if m.length < 1e-6:
            m = n1
        m.normalize()
        k = d / max(0.35, m.dot(n1))
        out.append(tuple(p1 + m * k))
    return out


def _dedupe(poly, eps=1e-4):
    out = []
    for p in poly:
        if not out or (abs(p[0] - out[-1][0]) > eps or abs(p[1] - out[-1][1]) > eps):
            out.append(p)
    if len(out) > 1 and abs(out[0][0] - out[-1][0]) < eps and abs(out[0][1] - out[-1][1]) < eps:
        out.pop()
    return out


def plank_outline(r, w, L, segs=2, chip=0.5, ding=0.45, wobble=0.0015, skew=0.004):
    """CCW outline of a plank, x across [-w/2, w/2], y along [-L/2, L/2], drawn from the random generator r. Ends
    slightly skewed, long edges slightly wobbly (their `segs` mid points also give bend() something to bend), random
    chipped corners, V notches in the ends and small dings bitten out of the long edges."""
    hw = w * 0.5
    yb = {s: -L * 0.5 + r.uniform(-skew, skew) for s in (-1, 1)}
    yt = {s: L * 0.5 + r.uniform(-skew, skew) for s in (-1, 1)}

    def corner(p, toward_a, toward_b):
        # returns the points that replace corner p (going from edge a into edge b)
        if r.random() < chip * 0.5:
            d1, d2 = r.uniform(0.008, 0.028), r.uniform(0.006, min(0.02, w * 0.3))
            pa = (p[0] + toward_a[0] * d1, p[1] + toward_a[1] * d1)
            pb = (p[0] + toward_b[0] * d2, p[1] + toward_b[1] * d2)
            return [pa, pb]
        return [p]

    def end_notch(x0, x1, y, inward):
        if r.random() < chip * 0.35 and w > 0.05:
            xm = r.uniform(x0 + (x1 - x0) * 0.3, x0 + (x1 - x0) * 0.7)
            a, dep = r.uniform(0.006, 0.014), r.uniform(0.006, 0.016)
            s = 1 if x1 > x0 else -1
            return [(xm - s * a, y), (xm, y + inward * dep), (xm + s * a, y)]
        return []

    def long_edge(x, ys, outward):
        pts = [(x + outward * r.uniform(-wobble, wobble), y) for y in ys]
        if r.random() < ding and len(pts) >= 1:
            i = r.randrange(len(pts) + 1)
            ylo = yb[1] if outward > 0 else yt[-1]
            yhi = yt[1] if outward > 0 else yb[-1]
            seq = [ylo] + ys + [yhi]
            ya, yb_ = seq[i], seq[i + 1]
            ym = ya + (yb_ - ya) * r.uniform(0.3, 0.7)
            a, dep = r.uniform(0.008, 0.02), r.uniform(0.004, min(0.012, w * 0.15))
            s = 1 if yb_ > ya else -1
            notch = [(x, ym - s * a), (x - outward * dep, ym), (x, ym + s * a)]
            pts = pts[:i] + notch + pts[i:]
        return pts

    inner = [(-L * 0.5 + L * k / (segs + 1)) for k in range(1, segs + 1)]
    pts = []
    pts += corner((-hw, yb[-1]), (0, 1), (1, 0))                       # BL
    pts += end_notch(-hw, hw, (yb[-1] + yb[1]) * 0.5, +1)
    pts += corner((hw, yb[1]), (-1, 0), (0, 1))                        # BR
    pts += long_edge(hw, inner, +1)
    pts += corner((hw, yt[1]), (0, -1), (-1, 0))                       # TR
    pts += end_notch(hw, -hw, (yt[-1] + yt[1]) * 0.5, -1)
    pts += corner((-hw, yt[-1]), (1, 0), (0, -1))                      # TL
    pts += long_edge(-hw, list(reversed(inner)), -1)
    return _ccw(_dedupe(pts))


# ---- part builders (each returns a bmesh in the part's local space) -----------------------------

def slab(outline, t, c, back=False):
    """Extrudes an outline from z=0 to z=t, with a c-wide 45-degree chamfer round the front face. No back face
    unless back=True (a plank against something needs none)."""
    outline = _ccw(outline)
    n = len(outline)
    bm = bmesh.new()
    rings = [[bm.verts.new((x, y, 0.0)) for x, y in outline]]
    if c > 0:
        rings.append([bm.verts.new((x, y, t - c)) for x, y in outline])
        rings.append([bm.verts.new((x, y, t)) for x, y in _inset(outline, c)])
    else:
        rings.append([bm.verts.new((x, y, t)) for x, y in outline])
    lay = bm.faces.layers.int.new("edge")
    for k, (a, b) in enumerate(zip(rings, rings[1:])):
        for i in range(n):
            j = (i + 1) % n
            f = bm.faces.new((a[i], a[j], b[j], b[i]))
            f[lay] = 1 if (c > 0 and k == 1) else 0
    bm.faces.new(rings[-1])
    if back:
        bm.faces.new(list(reversed(rings[0])))
    return bm


def cbox(size, c):
    """Box of size (x, y, z) centred on the origin with every edge chamfered by c."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
    if c > 0:
        bmesh.ops.bevel(bm, geom=bm.edges[:] + bm.verts[:], offset=c, offset_type="OFFSET", segments=1,
                        affect="EDGES", clamp_overlap=True, profile=0.5)
    return bm


def stud(radius, height, sides=6, r=None):
    """Faceted rivet head: a low frustum with a flat top, base at z = 0 (sunk a millimetre). r turns it randomly."""
    bm = bmesh.new()
    rot = r.uniform(0, math.tau) if r else 0.0
    base = [bm.verts.new((radius * math.cos(rot + i * math.tau / sides), radius * math.sin(rot + i * math.tau / sides),
                          -0.001)) for i in range(sides)]
    top = [bm.verts.new((0.5 * radius * math.cos(rot + i * math.tau / sides),
                         0.5 * radius * math.sin(rot + i * math.tau / sides), height)) for i in range(sides)]
    for i in range(sides):
        j = (i + 1) % sides
        bm.faces.new((base[i], base[j], top[j], top[i]))
    bm.faces.new(top)
    return bm


def frame(along, out, origin, spin=0.0):
    """Matrix whose local y is `along`, local z is `out` (along is made orthogonal to it), placed at origin.
    spin rotates the part about its own normal."""
    out = Vector(out).normalized()
    along = Vector(along)
    along = (along - out * along.dot(out)).normalized()
    if spin:
        along = Matrix.Rotation(spin, 3, out) @ along
    x = along.cross(out)
    m = Matrix((x, along, out)).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


def bend(L, bow=0.0, twist=0.0, sweep=0.0):
    """Warp in local space for a part of length L: bow pushes the middle out along z, sweep bends it sideways along x,
    twist rotates the cross-section about the length axis, growing towards the ends."""
    def f(co):
        s = (2.0 * co.y / L) if L > 0 else 0.0
        k = 1.0 - s * s
        a = twist * s
        x, z = co.x, co.z
        x, z = x * math.cos(a) - z * math.sin(a), x * math.sin(a) + z * math.cos(a)
        return Vector((x + sweep * k, co.y, z + bow * k))
    return f


def box_uv(ou, ov):
    """Box projection in a part's local space, one tile per TILE_M, offset by (ou, ov). Grain runs along local y."""
    def f(co, n):
        ax = max(range(3), key=lambda i: abs(n[i]))
        if ax == 2:
            u, v = co.x, co.y
        elif ax == 0:
            u, v = co.z, co.y
        else:
            u, v = co.x, co.z
        return (u / textures.TILE_M + ou, v / textures.TILE_M + ov)
    return f


# ---- model assembly -----------------------------------------------------------------------------

class TexturedModel:
    def __init__(self, name, seed, library_id=None, cull=True):
        """library_id: stored on the root empty by build() (the media library's id; build_art needs it).
        cull: drop hidden triangles in build(). Turn it off for a part that encloses a space seen from inside, where
        every inner face would count as hidden, or to save time on a big part (see _cull_hidden)."""
        self.name = name
        self.r = random.Random(seed)
        self.library_id = library_id
        self.cull = cull
        self.verts = []
        self.faces = []        # (vert indices, loop uvs, material, tint, flat)
        self.parts = 0
        self.culled = 0

    def _tint(self, kind):
        r = self.r
        if kind in WOOD:
            b, h = r.uniform(0.80, 1.06), r.uniform(-0.05, 0.05)
            return (b * (1 + h), b, b * (1 - h))
        b = r.uniform(0.88, 1.06)
        return (b, b, b)

    def emit(self, bm, mat, M=None, tint=None, flat=False, uv=None, warp=None, dark=1.0, auto_edges=False):
        """Adds one part: triangulates the bmesh (consumed), UVs it from its unwarped local shape (box_uv with a random
        offset unless uv is given), warps it in local space, and places it with matrix M. mat is a textures.NAMES
        name. tint (r, g, b) replaces the random per-part tint; dark scales it. flat: shaded flat, no edge highlight.
        Chamfer faces (slab's "edge" layer, or with auto_edges any face with no dominant axis) keep full brightness."""
        if mat not in textures.NAMES:
            raise KeyError("no shared texture %r" % mat)
        r = self.r
        bm = _compact(bm)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method="BEAUTY", ngon_method="EAR_CLIP")
        bm.verts.index_update()
        bm.normal_update()
        uvf = uv or box_uv(r.random(), r.random())
        loop_uvs = [[uvf(lp.vert.co.copy(), f.normal.copy()) for lp in f.loops] for f in bm.faces]
        lay = bm.faces.layers.int.get("edge")
        if lay is not None:
            edges = [f[lay] for f in bm.faces]
        elif auto_edges:       # chamfer faces of a box have no dominant axis
            edges = [1 if max(abs(c) for c in f.normal) < 0.9 else 0 for f in bm.faces]
        else:
            edges = [0] * len(bm.faces)
        if warp:
            for v in bm.verts:
                v.co = warp(v.co)
        M = M or Matrix.Identity(4)
        base = len(self.verts)
        for v in bm.verts:
            self.verts.append(M @ v.co)
        t = tint or self._tint(mat)
        t = tuple(c * dark for c in t)
        g = GRADE[mat]
        for f, uvs, e in zip(bm.faces, loop_uvs, edges):
            k = 1.0 if (e or flat) else FACE
            ft = (t[0] * g[0] * k, t[1] * g[1] * k, t[2] * g[2] * k)
            self.faces.append((tuple(base + lp.vert.index for lp in f.loops), uvs, mat, ft, flat))
        bm.free()
        self.parts += 1

    def rivet(self, pos, normal, mat="iron", radius=0.009, height=0.007, up=(0, 0, 1)):
        """A faceted stud at pos standing out along normal, shaded flat."""
        up = Vector(up)
        if abs(up.dot(Vector(normal).normalized())) > 0.95:
            up = Vector((1, 0, 0))
        self.emit(stud(radius, height, 6, self.r), mat, frame(up, normal, pos), flat=True)

    # ---- the finished model ----

    def _cull_hidden(self, rays=48):
        """Drops triangles no ray can leave: the insides of overlapping parts, backs of planks against a core. Each
        triangle is tested from its centroid and three points near its corners, rays 5 m long; one escaping ray keeps
        it. The ground is not part of this test, so undersides survive."""
        verts = list(self.verts)
        bvh = BVHTree.FromPolygons(verts, [f[0] for f in self.faces], all_triangles=True)
        hemi = _hemisphere(rays)
        keep = []
        for f in self.faces:
            a, b, c = (verts[i] for i in f[0])
            n = (b - a).cross(c - a)
            if n.length < 1e-12:
                continue
            n.normalize()
            tx = n.orthogonal().normalized()
            ty = n.cross(tx)
            ctr = (a + b + c) / 3.0
            seen = False
            for p in (ctr, ctr.lerp(a, 0.8), ctr.lerp(b, 0.8), ctr.lerp(c, 0.8)):
                p = p + n * 0.0005
                for hx, hy, hz in hemi:
                    if bvh.ray_cast(p, tx * hx + ty * hy + n * hz, 5.0)[0] is None:
                        seen = True
                        break
                if seen:
                    break
            if seen:
                keep.append(f)
        culled = len(self.faces) - len(keep)
        self.faces = keep
        return culled

    def _occlusion(self, rays=24, dist=0.11, strength=0.85):
        """Per-corner ambient occlusion by ray casting against the model and a ground plane at z = 0. The plane covers
        the model's footprint plus a metre all round, and never less than the 10 x 10 m the test used, so a part of any
        length is darkened along all of it (and a small prop gets exactly what it got before)."""
        tris = [f[0] for f in self.faces]
        verts = list(self.verts)
        g = len(verts)
        x0 = min([-5.0] + [v.x - 1.0 for v in verts])
        x1 = max([5.0] + [v.x + 1.0 for v in verts])
        y0 = min([-5.0] + [v.y - 1.0 for v in verts])
        y1 = max([5.0] + [v.y + 1.0 for v in verts])
        verts += [Vector((x0, y0, 0)), Vector((x1, y0, 0)), Vector((x1, y1, 0)), Vector((x0, y1, 0))]
        tris = tris + [(g, g + 1, g + 2), (g, g + 2, g + 3)]
        bvh = BVHTree.FromPolygons(verts, tris, all_triangles=True)
        hemi = _hemisphere(rays)
        out = []
        for idx, _uvs, _m, _t, _f in self.faces:
            a, b, c = (self.verts[i] for i in idx)
            n = (b - a).cross(c - a)
            if n.length < 1e-12:
                out.append([1.0, 1.0, 1.0])
                continue
            n.normalize()
            tx = n.orthogonal().normalized()
            ty = n.cross(tx)
            corner = []
            for i in idx:
                p = self.verts[i] + n * 0.002
                occ = 0.0
                for hx, hy, hz in hemi:
                    hit = bvh.ray_cast(p, tx * hx + ty * hy + n * hz, dist)
                    if hit[0] is not None:
                        occ += 1.0 - hit[3] / dist
                corner.append(max(0.25, 1.0 - strength * occ / rays))
            out.append(corner)
        return out

    def build(self, parent=None):
        """One mesh object per material, named "<name>_<material>", under an empty "<name>"; returns the empty.
        Vertices a warp pushed below z = 0 are lifted to it, so a model is meant to stand on the ground.

        One mesh per material because Blender 5.2's glTF exporter wrote real COLOR_0 values only for the first
        primitive of a multi-material mesh (white for the rest)."""
        for v in self.verts:
            if v.z < 0.0:
                v.z = 0.0
        self.culled = self._cull_hidden() if self.cull else 0
        used = sorted({i for f in self.faces for i in f[0]})
        remap = {o: k for k, o in enumerate(used)}
        self.verts = [self.verts[i] for i in used]
        self.faces = [(tuple(remap[i] for i in f[0]),) + tuple(f[1:]) for f in self.faces]
        ao = self._occlusion()
        zmax = max(v.z for v in self.verts) if self.verts else 1.0
        root = bpy.data.objects.new(self.name, None)
        root.empty_display_size = 0.1
        if self.library_id is not None:
            root["library_id"] = self.library_id
        bpy.context.scene.collection.objects.link(root)
        if parent is not None:
            root.parent = parent
        for mat in textures.NAMES:
            sel = [(f, o) for f, o in zip(self.faces, ao) if f[2] == mat]
            if not sel:
                continue
            used = sorted({i for f, _ in sel for i in f[0]})
            remap = {o: k for k, o in enumerate(used)}
            me = bpy.data.meshes.new("%s_%s" % (self.name, mat))
            me.from_pydata([tuple(self.verts[i]) for i in used], [], [tuple(remap[i] for i in f[0]) for f, _ in sel])
            uvl = me.uv_layers.new(name="UVMap")
            col = me.color_attributes.new(name="Color", type="BYTE_COLOR", domain="CORNER")
            me.materials.append(textures.material(mat))
            for poly, ((idx, uvs, _m, tint, flat), occ) in zip(me.polygons, sel):
                poly.use_smooth = not flat
                for k, li in enumerate(poly.loop_indices):
                    uvl.data[li].uv = uvs[k]
                    z = self.verts[idx[k]].z
                    ground = 0.82 + 0.18 * min(1.0, z / (0.25 * zmax))      # a little darker near the floor
                    g = occ[k] * ground
                    col.data[li].color = (tint[0] * g, tint[1] * g, tint[2] * g, 1.0)
            me.color_attributes.active_color = col
            me.update()
            bm = bmesh.new()                       # hard edges: anything sharper than SMOOTH_DEG
            bm.from_mesh(me)
            lim = math.radians(SMOOTH_DEG)
            for e in bm.edges:
                if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > lim:
                    e.smooth = False
            bm.to_mesh(me)
            bm.free()
            ob = bpy.data.objects.new(me.name, me)
            bpy.context.scene.collection.objects.link(ob)
            ob.parent = root
            wn = ob.modifiers.new("WeightedNormal", "WEIGHTED_NORMAL")
            wn.mode = "FACE_AREA"
            wn.weight = 50
            wn.keep_sharp = True
        return root


def _compact(bm):
    """Returns a fresh copy of bm with its elements packed in order, and frees bm.

    Why: bmesh.ops.bevel (in cbox) frees faces and leaves holes in the bmesh's face pool. bmesh.ops.triangulate then
    puts the faces it makes into those holes in an order that differs from run to run, and bm.faces walks the pool
    slot by slot, so the same triangles came out in a different order on each build and the .glb bytes changed. A
    round trip through a mesh rebuilds the pool with no holes; triangulating that gives the same order every time."""
    me = bpy.data.meshes.new("_sf_compact")
    try:
        bm.to_mesh(me)
        bm.free()
        out = bmesh.new()
        out.from_mesh(me)
    finally:
        bpy.data.meshes.remove(me)
    return out


def _hemisphere(rays):
    """Fixed cosine-weighted spiral of directions over the +z hemisphere."""
    golden = math.pi * (3.0 - math.sqrt(5.0))
    out = []
    for i in range(rays):
        s = (i + 0.5) / rays
        rr, phi = math.sqrt(s), i * golden
        out.append((rr * math.cos(phi), rr * math.sin(phi), math.sqrt(max(0.0, 1.0 - s))))
    return out
