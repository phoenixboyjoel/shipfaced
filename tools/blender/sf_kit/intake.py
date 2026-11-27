"""Taking in a model made elsewhere (a GLB from Tripo's picture-to-3D, or any other): take_in(spec) imports it and brings
it to the game's rules: one mesh with one material and one image, turned to face -Y, at the spec's size, origin at the
centre of its base, within the triangle budget, the image a JPEG no larger than textures.MAX_PX, drawn rough and
non-metallic with no normal map. What a spec holds and what each refusal means: tools/blender/intake/README.md.

Same source and spec give the same mesh and image every time (the media library ties an approval to the GLB's hash):
everything below is plain arithmetic, Blender's Decimate in collapse mode and its image scaler, which repeat exactly.
"""

import json
import math
import os
import re
import struct
import tempfile

import bmesh
import bpy
from mathutils import Matrix, Vector

from . import textures

STRETCH_MAX = 0.15          # width or depth may be stretched by up to this fraction to fit; past it, refuse
# Reduction may pull the outline in by up to this fraction on any axis (then it is scaled back to the spec); past it,
# refuse. Measured: the real Tripo chest cut from 2,709 to a 1,500 budget lost 0.2% of its depth (re-fitted); cut to a
# 1,000 budget it lost 2.5% of width and depth (refused); the selftest box cut by 75% lost nothing. 2% of a 0.9 m
# chest is 18 mm, about where a gap to its collider starts to show, and a model losing that much has lost its shape.
SHRINK_MAX = 0.02
SMOOTH_DEG = 50.0           # edges sharper than this shade hard (as timber.py)
JPEG_QUALITY = 90           # as the shared textures were saved
MERGE_M = 1e-5              # vertices closer than this are welded after joining (glTF splits them at UV seams)
NAME_CHARS = set("abcdefghijklmnopqrstuvwxyz0123456789_")
FIX = "gltf-transform copy in.glb out.glb"


class IntakeError(Exception):
    """A model that cannot be taken in, with a plain reason that starts with the model's name."""


LIBRARY_ID = re.compile(r"^shipfaced(\.[a-z0-9]+)+$")


def library_id(name):
    """The media library id of a taken-in model, from its spec's file name: tavern_stool -> shipfaced.tavern.stool.
    A spec's own "library_id" replaces it (take_in)."""
    return "shipfaced." + ".".join(p for p in name.split("_") if p)


def take_in(spec):
    """Imports spec["source"] into the current scene and returns the model's root empty (named spec["name"], carrying
    its library_id) with one mesh under it. Raises IntakeError with a plain reason if the model cannot be taken in."""
    name = _check_spec(spec)
    source = spec["source"]
    if not os.path.isfile(source):
        raise IntakeError("%s: source %s does not exist" % (name, source))
    _check_extensions(name, source)

    before = set(bpy.data.objects)
    images_before = set(bpy.data.images)
    result = bpy.ops.import_scene.gltf(filepath=source, import_shading="SMOOTH", merge_vertices=True,
                                       import_scene_as_collection=False)
    if "FINISHED" not in result:
        raise IntakeError("%s: Blender could not import %s (%s)" % (name, source, result))
    imported = [o for o in bpy.data.objects if o not in before]
    meshes = sorted((o for o in imported if o.type == "MESH" and len(o.data.polygons)), key=lambda o: o.name)
    if not meshes:
        raise IntakeError("%s: the GLB has no mesh" % name)
    for o in meshes:
        if not len(o.data.uv_layers):
            raise IntakeError("%s: mesh %r has no UV map, so its image cannot be placed; export it again with UVs"
                              % (name, o.name))
    image = _one_image(name, meshes)

    bpy.context.view_layer.update()
    me = _joined(name, meshes)
    for o in imported:
        data = o.data
        bpy.data.objects.remove(o, do_unlink=True)
        if isinstance(data, bpy.types.Mesh) and data.users == 0:
            bpy.data.meshes.remove(data)
    for mat in [m for m in bpy.data.materials if m.users == 0]:
        bpy.data.materials.remove(mat)
    for img in [i for i in bpy.data.images if i not in images_before and i != image]:
        bpy.data.images.remove(img)       # the dropped metallic-roughness and normal maps

    _turn_and_size(name, me, spec)
    _triangulate(me)
    ob = bpy.data.objects.new(name + "_body", me)
    bpy.context.scene.collection.objects.link(ob)
    if _reduce(name, ob, int(spec["budget"])):
        _refit(name, ob.data, [float(v) for v in spec["size"]])
    _to_base(ob.data)
    _shade(ob.data)
    ob.data.materials.clear()
    ob.data.materials.append(_material(name, _jpeg(name, image)))

    root = bpy.data.objects.new(name, None)
    root.empty_display_size = 0.1
    root["library_id"] = spec.get("library_id") or library_id(name)
    bpy.context.scene.collection.objects.link(root)
    ob.parent = root
    bpy.context.view_layer.update()
    return root


# ---- steps --------------------------------------------------------------------------------------

def _check_spec(spec):
    name = spec.get("name")
    if not name or set(name) - NAME_CHARS:
        raise IntakeError("spec name %r must be lowercase letters, digits and underscores (the spec's file name)" % name)
    for key in ("source", "size", "front_yaw_deg", "centre", "budget"):
        if key not in spec:
            raise IntakeError("%s: the spec has no %r" % (name, key))
    size = spec["size"]
    if len(size) != 3 or any(not isinstance(v, (int, float)) or v <= 0 for v in size):
        raise IntakeError("%s: size %r must be three positive numbers (metres: width, depth, height)" % (name, size))
    if spec["centre"] != "base":
        raise IntakeError("%s: centre %r is not supported; a taken-in model always has its origin at the centre of "
                          "its base (\"base\")" % (name, spec["centre"]))
    if not isinstance(spec["budget"], int) or spec["budget"] < 12:
        raise IntakeError("%s: budget %r must be a whole number of triangles" % (name, spec["budget"]))
    if "library_id" in spec and not (isinstance(spec["library_id"], str) and LIBRARY_ID.match(spec["library_id"])):
        raise IntakeError("%s: library_id %r must be shipfaced followed by dot-separated parts of lowercase letters "
                          "and digits, like shipfaced.creature.nibbler" % (name, spec["library_id"]))
    return name


def supported_extensions():
    """The glTF extensions the installed importer can read, from the importer itself (io_scene_gltf2's glTFImporter
    lists them in extensions_managed; its checks() refuses a required extension not in that list)."""
    from io_scene_gltf2.io.imp.gltf2_io_gltf import glTFImporter

    return set(glTFImporter("", {"import_user_extensions": []}).extensions_managed)


def _check_extensions(name, source):
    """Reads the GLB's JSON chunk before importing: an extension it requires that this Blender cannot read is refused
    with the extension's name and the fix, instead of the importer's own error."""
    with open(source, "rb") as f:
        head = f.read(20)
        if len(head) < 20 or head[:4] != b"glTF":
            raise IntakeError("%s: %s is not a binary glTF (.glb) file" % (name, source))
        length, kind = struct.unpack_from("<II", head, 12)
        if kind != 0x4E4F534A:
            raise IntakeError("%s: %s has no JSON chunk first; it is not a valid .glb" % (name, source))
        gltf = json.loads(f.read(length).decode("utf-8"))
    missing = sorted(set(gltf.get("extensionsRequired", [])) - supported_extensions())
    if missing:
        raise IntakeError("%s: the GLB requires glTF extension %s, which Blender %s's importer cannot read; write it "
                          "out without that extension and take that file in instead (for example decode it with the "
                          "glTF Transform CLI: %s)" % (name, ", ".join(missing), bpy.app.version_string, FIX))


def _base_colour_images(mat):
    """Images feeding the material's Base Color, followed upstream through any nodes between."""
    if mat is None or mat.node_tree is None:
        return []
    bsdfs = [n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"]
    seen, found, todo = set(), [], [link.from_node for b in bsdfs for link in b.inputs["Base Color"].links]
    while todo:
        node = todo.pop()
        if node.name in seen:
            continue
        seen.add(node.name)
        if node.type == "TEX_IMAGE" and node.image is not None and node.image not in found:
            found.append(node.image)
        todo += [link.from_node for sock in node.inputs for link in sock.links]
    return found


def _one_image(name, meshes):
    """The one image every material of the model shows as its colour. Refuses a material without one, and materials
    that show different images (they would need baking into one, which this does not do)."""
    images = []
    for o in meshes:
        mats = [m for m in o.data.materials] or [None]
        for mat in mats:
            found = _base_colour_images(mat)
            if not found:
                raise IntakeError("%s: material %r has no image for its colour; take in a model made with its "
                                  "texture on" % (name, mat.name if mat else None))
            images += [img for img in found if img not in images]
    if len(images) > 1:
        raise IntakeError("%s: its materials use different images (%s); it must arrive with one texture, so make it "
                          "again as one textured model" % (name, ", ".join(sorted(img.name for img in images))))
    return images[0]


def _joined(name, meshes):
    """One new mesh holding every mesh's faces in world space (parents, rotation, non-uniform scale applied; mirrored
    transforms turned back the right way out), with the first UV map only, no vertex colours and no materials."""
    verts, faces, uvs = [], [], []
    for o in meshes:
        M = o.matrix_world.copy()
        flip = M.to_3x3().determinant() < 0
        src = o.data
        uv_data = src.uv_layers[0].data
        base = len(verts)
        verts += [tuple(M @ v.co) for v in src.vertices]
        for poly in src.polygons:
            idx = [base + i for i in poly.vertices]
            loop_uv = [tuple(uv_data[li].uv) for li in poly.loop_indices]
            if flip:
                idx.reverse()
                loop_uv.reverse()
            faces.append(idx)
            uvs.append(loop_uv)
    me = bpy.data.meshes.new(name + "_body")
    me.from_pydata(verts, [], faces)
    layer = me.uv_layers.new(name="UVMap")
    for poly, loop_uv in zip(me.polygons, uvs):
        for li, uv in zip(poly.loop_indices, loop_uv):
            layer.data[li].uv = uv
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=MERGE_M)
    bm.to_mesh(me)
    bm.free()
    return me


def _bounds(me):
    xs, ys, zs = ([v.co[i] for v in me.vertices] for i in range(3))
    return Vector((min(xs), min(ys), min(zs))), Vector((max(xs), max(ys), max(zs)))


def _turn_and_size(name, me, spec):
    """Turns the mesh by front_yaw_deg about up, scales it uniformly to the spec's height, then stretches width and
    depth to the spec if each is within STRETCH_MAX of it; refuses if either is further off."""
    me.transform(Matrix.Rotation(math.radians(float(spec["front_yaw_deg"])), 4, "Z"))
    lo, hi = _bounds(me)
    ext = hi - lo
    want = [float(v) for v in spec["size"]]
    if min(ext) <= 0:
        raise IntakeError("%s: the mesh is flat (extent %.4f x %.4f x %.4f)" % (name, ext.x, ext.y, ext.z))
    k = want[2] / ext.z
    me.transform(Matrix.Scale(k, 4))
    ext = ext * k
    off = []
    for axis, label in ((0, "width"), (1, "depth")):
        got, goal = ext[axis], want[axis]
        diff = abs(got - goal) / goal
        if diff > STRETCH_MAX:
            off.append("%s %.2f m is %.0f%% %s %.2f m" % (label, got, diff * 100, "under" if got < goal else "over", goal))
    if off:
        if all(abs(ext[1 - axis] - want[axis]) / want[axis] <= STRETCH_MAX for axis in (0, 1)):
            a, b = quarter_turns(float(spec["front_yaw_deg"]))
            raise IntakeError("%s: %s; turned a quarter it would fit, so its front is probably to one side: try "
                              "front_yaw_deg %g or %g and check the review sheet" % (name, "; ".join(off), a, b))
        raise IntakeError("%s: %s; redo the picture at the game's proportions" % (name, "; ".join(off)))
    me.transform(Matrix.Diagonal((want[0] / ext.x, want[1] / ext.y, 1.0, 1.0)))


def quarter_turns(yaw):
    """The two front_yaw_deg values a quarter turn either way from `yaw`, in (-180, 180]: 0 -> (90, -90),
    -90 -> (0, 180)."""
    out = []
    for v in (yaw + 90.0, yaw - 90.0):
        v = (v + 180.0) % 360.0 - 180.0
        out.append(180.0 if v == -180.0 else v)
    return tuple(out)


def _refit(name, me, want):
    """After a reduction: Decimate pulls the outline in a little. Within SHRINK_MAX on every axis the mesh is scaled
    back to the spec's size exactly; further, the reduction ate the shape and the model is refused."""
    lo, hi = _bounds(me)
    ext = hi - lo
    short = []
    for axis, label in enumerate(("width", "depth", "height")):
        lost = (want[axis] - ext[axis]) / want[axis]
        if lost > SHRINK_MAX:
            short.append("%s %.3f m is %.1f%% under %.3f m" % (label, ext[axis], lost * 100, want[axis]))
    if short:
        raise IntakeError("%s: reducing it to its budget shrank it (%s); give it a larger budget or generate it with "
                          "fewer faces" % (name, "; ".join(short)))
    me.transform(Matrix.Diagonal((want[0] / ext.x, want[1] / ext.y, want[2] / ext.z, 1.0)))


def _triangulate(me):
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method="BEAUTY", ngon_method="BEAUTY")
    bm.to_mesh(me)
    bm.free()


def _reduce(name, ob, budget):
    """If over budget, collapses edges (Blender's Decimate, which keeps UV seams) until it is within budget. Returns
    True if it reduced anything."""
    tris = len(ob.data.polygons)
    ratio = 1.0
    for n in range(8):
        if tris <= budget:
            return n > 0
        ratio *= budget / tris * 0.98
        mod = ob.modifiers.new("reduce", "DECIMATE")
        mod.decimate_type = "COLLAPSE"
        mod.ratio = ratio
        mod.use_collapse_triangulate = True
        depsgraph = bpy.context.evaluated_depsgraph_get()
        reduced = bpy.data.meshes.new_from_object(ob.evaluated_get(depsgraph))
        ob.modifiers.remove(mod)
        old = ob.data
        ob.data = reduced
        reduced.name = old.name
        bpy.data.meshes.remove(old)
        ratio = 1.0
        tris = len(ob.data.polygons)
    raise IntakeError("%s: could not reduce it to %d triangles (still %d)" % (name, budget, tris))


def _to_base(me):
    """Moves the mesh so the centre of its base sits at the origin."""
    lo, hi = _bounds(me)
    me.transform(Matrix.Translation((-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z)))


def _shade(me):
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    me.set_sharp_from_angle(angle=math.radians(SMOOTH_DEG))
    for attr in list(me.color_attributes):
        me.color_attributes.remove(attr)


def _jpeg(name, src):
    """The model's image as a packed JPEG named "<name>_texture", no larger than textures.MAX_PX on its long side. A
    JPEG already within size keeps its bytes; anything else is scaled down (aspect kept) and saved at JPEG_QUALITY."""
    w, h = src.size
    if w == 0 or h == 0:
        raise IntakeError("%s: its image %r could not be read" % (name, src.name))
    data = bytes(src.packed_file.data) if src.packed_file else None
    folder = os.path.join(tempfile.gettempdir(), "shipfaced_intake")
    os.makedirs(folder, exist_ok=True)
    path = os.path.join(folder, name + ".jpg")
    if data and data[:3] == b"\xff\xd8\xff" and max(w, h) <= textures.MAX_PX:
        with open(path, "wb") as f:
            f.write(data)
    else:
        k = min(1.0, textures.MAX_PX / max(w, h))
        nw, nh = max(1, round(w * k)), max(1, round(h * k))
        if (nw, nh) != (w, h):
            src.scale(nw, nh)
        out = bpy.data.images.new(name + "_encode", nw, nh, alpha=False)
        try:
            import numpy as np

            buf = np.empty(nw * nh * 4, dtype=np.float32)
            src.pixels.foreach_get(buf)
            buf[3::4] = 1.0
            out.pixels.foreach_set(buf)
            out.filepath_raw = path
            out.file_format = "JPEG"
            out.save(quality=JPEG_QUALITY)
        finally:
            bpy.data.images.remove(out)
    bpy.data.images.remove(src)
    img = bpy.data.images.load(path, check_existing=False)
    img.name = name + "_texture"
    img.pack()
    img.filepath_raw = ""
    os.remove(path)
    return img


def _material(name, image):
    """The model's own material "own_<name>": its image into Base Color and nothing else, roughness 0.9, metallic 0,
    backface culling on (Q:\\PFS-Media\\PIPELINE-3D.md section 3, rule 5)."""
    mat = bpy.data.materials.new("own_" + name)
    try:
        mat.use_nodes = True
    except Exception:  # noqa: BLE001 - always on in newer Blender
        pass
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = image
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Metallic"].default_value = 0.0
    bsdf.inputs["Roughness"].default_value = 0.9
    mat.use_backface_culling = True
    return mat
