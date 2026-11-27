# Shared painted textures

Six tileable 1024 px base-colour textures used by every scripted model with `"look": "textured"`
(`tools/blender/sf_kit/textures.py`). Grain runs vertically in the three wood textures.

| File | What it is | Higgsfield job |
|---|---|---|
| `timber_dark.jpg` | Old dark timber, deep warm brown | `efa34c6a-de86-4b05-9433-f8f474b04f11` |
| `timber_light.jpg` | Lighter wood, honey brown (toned, see below) | `5e0bfcf0-cec5-4f26-8252-c01ed87f4b05` |
| `plaster.jpg` | Stained dusty cream wall plaster (toned, see below) | `cde68847-5ea2-4d12-bfdc-6c6341dc12ad` |
| `paint_green.jpg` | Wood painted deep sea green, chipped | `976d6c51-24f8-480d-80a8-7914d01fa369` |
| `iron.jpg` | Dark forged iron with a little rust | `ccb15e93-fa2a-4838-b6b6-e2c0ce335432` |
| `brass.jpg` | Worn brass | `a1febfa6-4655-475b-8341-cba246888584` |

## How they were made

- Generated on 2026-11-26 with Higgsfield's image model `gpt_image_2_6` (quality medium, 1024 x 1024, no
  reference image), from Joel's Higgsfield account, by the agent. Saved from PNG to JPEG at quality 90. Nothing
  else was done to four of them.
- `plaster.jpg` and `timber_light.jpg` were toned down the same day with `tone_textures.py` in this folder, after
  the first room built with them: the plaster was the brightest, yellowest thing in the room with stains that
  repeated from panel to panel, and the light timber was a loud orange beside the dark timber. The script lowers
  saturation and brightness and keeps 40% of the plaster's large stains. Mean colour went from (226, 174, 103) to
  (189, 161, 130) for the plaster and from (230, 134, 32) to (152, 111, 60) for the timber. The files as generated
  are in git at commit 49c6b2d. This was the agent's call on a render in Blender, not Joel's on the game.
- Every prompt had the same frame, with one line describing the material:
  "Seamless tileable game texture, flat top-down view, evenly lit with no shadows or highlights: stylized
  hand-painted <material>. One continuous surface with no plank gaps, no nails <and so on>. Simple painterly
  brushwork for a stylized low-poly game, not photorealistic. Edges must tile seamlessly."
- Checked for tiling by laying each out two by two and looking for a seam, and by comparing opposite edges
  (mean difference under 5 of 255 on every one). No seam was seen.

## Licence

Not confirmed. These ship in the game on every textured scripted model.
`TODO(joel):` read the Higgsfield terms before any model that uses them is approved to ship. If the terms are
wrong for this, replace the files (same names) and rebuild: `pwsh tools/art.ps1 build`.
`register_art.py` enforces this: until `tools/blender/intake_licences.json` has a `higgsfield` entry from Joel that
passes the same check as a taken-in model's service, a model wearing these textures is held at review with no sidecar
written, and `approve` refuses it.
