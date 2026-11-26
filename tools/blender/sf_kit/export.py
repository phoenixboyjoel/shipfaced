"""GLB export: the studio preset (Q:\\PFS-Media\\PIPELINE-3D.md section 4.1) for a static model, with one
difference for palette models (glb): materials are not exported, since every face already carries its palette UV and
Unity gives every palette model the one Palette material. Textured models (glb_textured) export theirs.
Settings as proven on Blender 5.2 in bellwrought/Tools/blender/bw_pipeline/bw_export.py.
"""

import os

import bpy

from . import shapes

GLTF_SETTINGS = dict(
    export_format="GLB",
    use_selection=True,
    export_extras=True,
    export_cameras=False,
    export_lights=False,
    export_yup=True,
    export_apply=True,
    export_texcoords=True,
    export_normals=True,
    export_tangents=False,          # no normal maps anywhere in this game
    use_mesh_edges=False,
    use_mesh_vertices=False,
    export_materials="NONE",
    export_morph=False,
    export_skins=False,
    export_animations=False,
    export_draco_mesh_compression_enable=False,
)


# A textured model (timber.py) keeps its materials, embeds its images as they are on disk (the shared set is JPEG),
# and writes its vertex colours. "MATERIAL" writes the colour each material reads; on Blender 5.2 "ACTIVE" wrote
# white for every material after the first. The model is one mesh per material for the same exporter's sake.
GLTF_TEXTURED_SETTINGS = dict(
    GLTF_SETTINGS,
    export_materials="EXPORT",
    export_image_format="AUTO",
    export_vertex_color="MATERIAL",
)


def glb(root_ob, path):
    return _export(root_ob, path, GLTF_SETTINGS)


def glb_textured(root_ob, path):
    """As glb(), but with materials, the vertex colours they read, and their images embedded as JPEG."""
    return _export(root_ob, path, GLTF_TEXTURED_SETTINGS)


def _export(root_ob, path, settings):
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    for o in bpy.data.objects:
        o.select_set(False)
    for o in shapes.family(root_ob):
        o.hide_set(False)
        o.select_set(True)
    bpy.context.view_layer.objects.active = root_ob
    result = bpy.ops.export_scene.gltf(filepath=path, **settings)
    if "FINISHED" not in result or not os.path.isfile(path) or os.path.getsize(path) == 0:
        raise RuntimeError("glb export failed: %s -> %s" % (result, path))
    return path


def blend(path):
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    bpy.context.preferences.filepaths.save_version = 0   # no .blend1 beside it
    bpy.ops.wm.save_as_mainfile(filepath=path, check_existing=False, compress=True)
    return path
