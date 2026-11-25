"""Building blocks. A Part is one rigid piece of a model: geometry added shape by shape, each shape painted with one
palette swatch, then finished into one mesh object whose origin is the part's pivot. A model is a root empty with
Parts under it. Characters are several Parts (code in the game moves them); a prop is usually one.

Chunky and a little wonky: every shape takes a taper, and a Part made with a seed turns each shape a degree or two
so nothing is perfectly square. The seed makes the result the same on every run.
"""

import math
import random

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

from . import palette

_MATS = {}


def reset_scene():
    """Empty the factory-startup scene. Refuses to run in a Blender someone has open."""
    if not bpy.app.background:
        raise RuntimeError("sf_kit builds only in a background Blender (tools/art.ps1)")
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    for block in (bpy.data.meshes, bpy.data.materials, bpy.data.cameras, bpy.data.lights, bpy.data.images):
        for item in list(block):
            block.remove(item)
    _MATS.clear()


def material(swatch):
    """A plain Blender material in the swatch's colour, for the render sheet and the .blend. Not exported."""
    m = _MATS.get(swatch)
    if m is None:
        m = bpy.data.materials.new("sf_" + swatch)
        rgb = palette.linear(swatch)
        m.diffuse_color = (*rgb, 1.0)
        m.use_nodes = True
        bsdf = m.node_tree.nodes.get("Principled BSDF")
        if bsdf is not None:
            bsdf.inputs["Base Color"].default_value = (*rgb, 1.0)
            bsdf.inputs["Roughness"].default_value = 0.85
        m.use_backface_culling = True
        _MATS[swatch] = m
    return m


def root(name, library_id):
    ob = bpy.data.objects.new(name, None)
    ob.empty_display_size = 0.1
    ob["library_id"] = library_id
    bpy.context.scene.collection.objects.link(ob)
    return ob


class Part:
    def __init__(self, name, smooth=False, seed=None, wonk_deg=2.0):
        self.name = name
        self.smooth = smooth
        self.bm = bmesh.new()
        self.layer = self.bm.faces.layers.int.new("swatch")
        self.rng = random.Random(seed) if seed is not None else None
        self.wonk = math.radians(wonk_deg)

    # ---- shapes: size and place are in model space (metres, Blender axes, -Y is the front) ----

    def box(self, size, at=(0, 0, 0), swatch="crate", rot=(0, 0, 0), taper=1.0):
        """A box size (x, y, z) centred on `at`. taper scales the top face in x and y."""
        made = bmesh.ops.create_cube(self.bm, size=1.0)
        return self._place(made["verts"], Vector(size), at, rot, swatch, taper)

    def cyl(self, radius, height, at=(0, 0, 0), swatch="crate", rot=(0, 0, 0), sides=8, top=None, caps=True):
        """A prism along z, `sides` flat faces round. top is the top radius (a cone or a tapered tub)."""
        made = bmesh.ops.create_cone(self.bm, cap_ends=caps, cap_tris=False, segments=sides,
                                     radius1=radius, radius2=radius if top is None else top, depth=height)
        return self._place(made["verts"], Vector((1, 1, 1)), at, rot, swatch, 1.0)

    def ico(self, radii, at=(0, 0, 0), swatch="crate", rot=(0, 0, 0), detail=1, taper=1.0):
        """A faceted blob: an icosphere stretched to radii (x, y, z)."""
        made = bmesh.ops.create_icosphere(self.bm, subdivisions=detail, radius=1.0)
        return self._place(made["verts"], Vector(radii), at, rot, swatch, taper)

    def ball(self, radii, at=(0, 0, 0), swatch="crate", rot=(0, 0, 0), u=12, v=8, taper=1.0):
        """A round ball (use on a smooth Part): a UV sphere stretched to radii (x, y, z)."""
        made = bmesh.ops.create_uvsphere(self.bm, u_segments=u, v_segments=v, radius=1.0)
        return self._place(made["verts"], Vector(radii), at, rot, swatch, taper)

    def lathe(self, profile, at=(0, 0, 0), sides=8, rot=(0, 0, 0)):
        """A shape turned round the z axis. profile is a closed outline as (radius, z, swatch) points; each point's
        swatch colours the band from it to the next point, and the last band joins back to the first. A radius of 0
        is a single point on the axis. A cup, a tub, a roll of tape and a barrel are all one profile."""
        rings = []
        for radius, z, _ in profile:
            if radius <= 1e-6:
                rings.append([self.bm.verts.new((0.0, 0.0, z))])
            else:
                rings.append([self.bm.verts.new((radius * math.cos(math.tau * k / sides),
                                                 radius * math.sin(math.tau * k / sides), z)) for k in range(sides)])
        made = [v for ring in rings for v in ring]
        faces = []
        for i, (_, _, swatch) in enumerate(profile):
            a, b = rings[i], rings[(i + 1) % len(rings)]
            if len(a) == 1 and len(b) == 1:
                continue
            index = palette.INDEX[swatch]
            for k in range(sides):
                n = (k + 1) % sides
                if len(a) == 1:
                    corners = (a[0], b[n], b[k])
                elif len(b) == 1:
                    corners = (a[k], a[n], b[0])
                else:
                    corners = (a[k], a[n], b[n], b[k])
                face = self.bm.faces.new(corners)
                face[self.layer] = index
                faces.append(face)
        e = Euler(rot, "XYZ")
        bmesh.ops.transform(self.bm, matrix=Matrix.Translation(Vector(at)) @ e.to_matrix().to_4x4(), verts=made)
        return made

    def _place(self, verts, scale, at, rot, swatch, taper):
        if swatch not in palette.INDEX:
            raise KeyError("no swatch %r" % swatch)
        zs = [v.co.z for v in verts]
        lo, hi = min(zs), max(zs)
        span = (hi - lo) or 1.0
        for v in verts:
            k = 1.0 + (taper - 1.0) * (v.co.z - lo) / span
            v.co = Vector((v.co.x * scale.x * k, v.co.y * scale.y * k, v.co.z * scale.z))
        e = Euler(rot, "XYZ")
        if self.rng is not None:
            e = Euler((rot[0] + self.rng.uniform(-self.wonk, self.wonk),
                       rot[1] + self.rng.uniform(-self.wonk, self.wonk),
                       rot[2] + self.rng.uniform(-self.wonk, self.wonk)), "XYZ")
        m = Matrix.Translation(Vector(at)) @ e.to_matrix().to_4x4()
        bmesh.ops.transform(self.bm, matrix=m, verts=verts)
        index = palette.INDEX[swatch]
        fresh = set(verts)
        for f in self.bm.faces:
            if all(v in fresh for v in f.verts):
                f[self.layer] = index
        return verts

    def cut_below(self, z, swatch):
        """Slices off everything under height z and closes the cut with a flat face in `swatch`."""
        geom = self.bm.verts[:] + self.bm.edges[:] + self.bm.faces[:]
        before = set(self.bm.faces)
        bmesh.ops.bisect_plane(self.bm, geom=geom, plane_co=(0, 0, z), plane_no=(0, 0, 1), clear_inner=True)
        rim = [e for e in self.bm.edges if e.is_boundary]
        made = bmesh.ops.holes_fill(self.bm, edges=rim, sides=0)
        index = palette.INDEX[swatch]
        for f in made.get("faces", []):
            f[self.layer] = index
        for f in self.bm.faces:
            if f not in before and f.calc_center_median().z <= z + 1e-5:
                f[self.layer] = index

    def shade_by_up(self, top, side, under):
        """Repaints every face by which way it faces: up, sideways or down. For things drawn unlit (clouds), where
        this is all the shading there is, and it holds whichever way the model is turned about the vertical."""
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces[:])
        for f in self.bm.faces:
            f.normal_update()
            name = top if f.normal.z > 0.35 else under if f.normal.z < -0.35 else side
            f[self.layer] = palette.INDEX[name]

    # ---- finish --------------------------------------------------------------------------------

    def finish(self, parent, pivot=(0, 0, 0)):
        """One triangulated mesh object named after the part, origin at `pivot` (model space), child of `parent`."""
        bm = self.bm
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        p = Vector(pivot)
        for v in bm.verts:
            v.co -= p
        uv_layer = bm.loops.layers.uv.new("UVMap")
        used = []
        for f in bm.faces:
            name = palette.SWATCHES[f[self.layer]][0]
            if name not in used:
                used.append(name)
            f.material_index = used.index(name)
            f.smooth = self.smooth
            u, v = palette.uv(name)
            for loop in f.loops:
                loop[uv_layer].uv = (u, v)
        mesh = bpy.data.meshes.new(self.name)
        bm.to_mesh(mesh)
        bm.free()
        for name in used:
            mesh.materials.append(material(name))
        ob = bpy.data.objects.new(self.name, mesh)
        bpy.context.scene.collection.objects.link(ob)
        ob.parent = parent
        ob.location = p
        return ob


def marker(name, parent, at):
    """A named empty: a point the game looks up (a socket, a pivot with no mesh)."""
    ob = bpy.data.objects.new(name, None)
    ob.empty_display_size = 0.03
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = parent
    ob.location = Vector(at)
    return ob


def family(root_ob):
    """The root and everything under it."""
    out = [root_ob]
    for child in root_ob.children:
        out += family(child)
    return out


def meshes(root_ob):
    return [o for o in family(root_ob) if o.type == "MESH"]
