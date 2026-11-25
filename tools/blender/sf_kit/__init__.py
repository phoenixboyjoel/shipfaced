"""sf_kit - Shipfaced's Blender kit. Every model in the game is built by a script that uses this package,
in a fresh background Blender (tools/art.ps1). Nothing here opens or saves a user's .blend.

Conventions (Q:\\PFS-Media\\PIPELINE-3D.md): metres, unit scale 1, the model faces -Y in Blender, which is +Z in
Unity. Colour is one shared palette texture: every face's UVs sit on one swatch (palette.py). Models carry no
materials of their own into the .glb; Unity gives them all the one Palette material.
"""

from . import palette, shapes, validate, export, render  # noqa: F401
