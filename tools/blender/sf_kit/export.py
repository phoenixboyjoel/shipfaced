"""GLB export: the studio preset (Q:\\PFS-Media\\PIPELINE-3D.md section 4.1) for a static model, with one
difference. Materials are not exported: every face already carries its palette UV, and Unity gives every model the
one Palette material. Settings as proven on Blender 5.2 in bellwrought/Tools/blender/bw_pipeline/bw_export.py.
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


def glb(root_ob, path):
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    for o in bpy.data.objects:
        o.select_set(False)
    for o in shapes.family(root_ob):
        o.hide_set(False)
        o.select_set(True)
    bpy.context.view_layer.objects.active = root_ob
    result = bpy.ops.export_scene.gltf(filepath=path, **GLTF_SETTINGS)
    if "FINISHED" not in result or not os.path.isfile(path) or os.path.getsize(path) == 0:
        raise RuntimeError("glb export failed: %s -> %s" % (result, path))
    return path


def blend(path):
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    bpy.context.preferences.filepaths.save_version = 0   # no .blend1 beside it
    bpy.ops.wm.save_as_mainfile(filepath=path, check_existing=False, compress=True)
    return path
