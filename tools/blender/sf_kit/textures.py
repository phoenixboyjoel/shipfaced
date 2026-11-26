"""The shared painted textures a textured model wears (tools/blender/textures/, how they were made is in its README).

A textured model is built from parts in timber.py. Each part's UVs run the grain along its length at one texture tile
per TILE_M metres. Its material multiplies the shared image by the vertex colour "Color", which carries the per-part
tint and the crevice darkening. Drawn rough and non-metallic, with no normal map (art direction B, section 5.3).
"""

import os

import bpy

NAMES = ("timber_dark", "timber_light", "paint_green", "plaster", "iron", "brass")
TILE_M = 0.6                       # one texture tile per 0.6 m
MAX_PX = 1024
DIR = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "textures"))


def path(name):
    """Absolute path of the shared texture; raises KeyError for an unknown name."""
    if name not in NAMES:
        raise KeyError("no shared texture %r (have: %s)" % (name, ", ".join(NAMES)))
    return os.path.join(DIR, name + ".jpg")


def material(name):
    """The bpy material "tex_<name>": the image times the vertex colour "Color", roughness 0.9, metallic 0.

    Found by name, so a scene reset (shapes.reset_scene removes every material) never leaves a stale one cached.
    The colour is wired the way Blender's glTF importer builds it. With the colour wired into every material,
    export_vertex_color="MATERIAL" writes COLOR_0 for every mesh ("ACTIVE" wrote white for all but the first
    material on Blender 5.2)."""
    file = path(name)
    mat = bpy.data.materials.get("tex_" + name)
    if mat is not None:
        return mat
    mat = bpy.data.materials.new("tex_" + name)
    try:
        mat.use_nodes = True
    except Exception:  # noqa: BLE001 - always on in newer Blender
        pass
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(file, check_existing=True)
    vc = nt.nodes.new("ShaderNodeVertexColor")
    vc.layer_name = "Color"
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.blend_type = "MULTIPLY"
    mix.inputs["Factor"].default_value = 1.0
    nt.links.new(tex.outputs["Color"], mix.inputs[6])        # A (colour)
    nt.links.new(vc.outputs["Color"], mix.inputs[7])         # B (colour)
    nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])  # Result (colour)
    bsdf.inputs["Metallic"].default_value = 0.0
    bsdf.inputs["Roughness"].default_value = 0.9
    return mat
