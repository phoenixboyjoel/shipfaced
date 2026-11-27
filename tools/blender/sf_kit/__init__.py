"""sf_kit - Shipfaced's Blender kit. Every model in the game is built by a script that uses this package,
in a fresh background Blender (tools/art.ps1). Nothing here opens or saves a user's .blend.

Conventions (Q:\\PFS-Media\\PIPELINE-3D.md): metres, unit scale 1, the model faces -Y in Blender, which is +Z in
Unity. Two looks. A palette model (shapes.py): every face's UVs sit on one swatch of the one palette texture
(palette.py); it carries no materials into the .glb and Unity gives it the one Palette material. A textured model
(timber.py, spec "look": "textured"): parts wear the shared painted textures (textures.py), one mesh per material,
and its materials, images and vertex colours go into the .glb. A taken-in model (intake.py) is a GLB made elsewhere,
brought to the same rules with one material and its own image.
"""

from . import palette, shapes, validate, export, render, textures, timber, intake  # noqa: F401
