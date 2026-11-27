# Taking in a model made elsewhere

`pwsh tools/art.ps1 intake [-Only name,name]` takes a GLB made outside this repo (Tripo's picture-to-3D, or
anything else) and brings it to the game's rules: one mesh, one material with its own image, facing the game's front,
at the game's size, origin at the centre of its base, within the triangle budget, the image a JPEG of at most
1024 px, drawn rough (0.9) and non-metallic with no normal map. The code is `tools/blender/sf_kit/intake.py`
(`take_in(spec)`); the verb is `build_art.py intake`. Each model has a spec here, `tools/blender/intake/<name>.json`.

For each spec the verb writes what `art.ps1 build` writes for a scripted model:

| Output | Where |
|---|---|
| The game's model | `game/Assets/Shipfaced/Resources/Models/<name>.glb` |
| The review sheet: front, side, **back**, three-quarter | `docs/art/review/<name>.png` |
| The `.blend` | `Q:\PFS-Media\source\<folder>\shipfaced_<name>.blend` |
| The manifest entry, with `"origin": "external"`, the spec's `made_with` and `source` | `tools/blender/models.json` |

It prints `SF_ART_INTAKE <name> glb=<path> sha256=<hash>` for each model taken in. Look at the review sheet before
anything else: a picture-to-3D service invents the back, and a plain or broken back shows only there.

`intake` is the only verb for taken-in models: `art.ps1 build` and `art.ps1 validate` work from `build_art.MODELS`
(the scripted models) and skip them. To check or rebuild one, run `intake -Only <name>`. `intake` with no specs, or
with an `-Only` name that has no spec, fails and lists the specs it has.

For a trial, `-Specs <dir> -OutDir <dir>` reads specs from one folder and writes the GLB, sheet, manifest **and the
`.blend`** (under `<OutDir>\source\<folder>\`) into the other, so nothing reaches the game, the docs,
`tools/blender/models.json` or the media library. `-Media` then only says where sources must be.

## Before you start: what each prop needs

- **Its game size.** From the plan's Task 7 table (`docs/superpowers/plans/2026-11-26-art-direction-b-slice.md`):
  chest 0.9 x 0.65 x 0.7, barrels 0.62 x 0.62 x 0.9, crate 0.6 x 0.6 x 0.6, stools 0.38 x 0.38 x 0.48, round table
  1.3 x 1.3 x 0.75, tankard A 0.12 x 0.16 x 0.16, tankard B 0.165 x 0.2 x 0.16, bottles A and C 0.09 x 0.09 x 0.30,
  bottle B 0.135 x 0.135 x 0.24, rope 0.5 x 0.5 x 0.18 (Blender axes:
  width, depth, height). The model hangs under a code-built body in `game/Assets/Shipfaced/Game/TavernBuilder.cs`
  that keeps the collider (`Body(...)`, e.g. `ChestSize`); that body is in Unity axes (x, **y up**, z), so a spec's
  `[x, y, z]` is the body's `(x, z, y)`. Spec and body must agree; today's `ChestSize` is still the old
  0.9 x 0.6 x 0.6 until Task 8 changes it.
- **Its concept picture.** It belongs beside the subject it describes, as the library's `source\README.md` says
  ("`ref/` photo and concept reference beside the subject it belongs to"):
  `Q:\PFS-Media\source\props\shipfaced_tavern_props\ref\<name>_concept.png` (lowercase, no spaces). The pictures
  sit in a session scratch folder today; the controller moves them. `made_with.picture` gives that path.
- **Its `ABOUT` entry** in `tools/blender/register_art.py`, which registration needs (the incoming `_intake` folder
  itself needs no sidecar: nothing in `_intake` is registered). For example:
  ```python
  "tavern_stool_a": dict(name="Shipfaced Tavern: Stool A", subkind="prop", pivot="base-center", script="intake",
                         summary="Three-legged tavern stool for Shipfaced, 0.38 m across and 0.48 m tall, made with Tripo from a concept picture.",
                         tags=["model", "prop", "stylized-hand-painted", "tavern", "furniture", "stool", "shipfaced"]),
  ```
  (The summary must be 20 to 200 characters and say only what is true of the model.)
- **A clean model.** Only yaw is corrected: a model that arrives tilted stays tilted (and probably fails the
  proportions check). The fit uses the bounding box of everything in the file, so a loose part, a stray triangle or
  a ground plane changes the measured size and the fit. Look at the raw file if a refusal's numbers look wrong.

## Where incoming GLBs wait

**`Q:\PFS-Media\source\_intake\shipfaced_tavern_props\`**, under their own names (`chest.glb`, `barrel.glb`, ...).

Why there: `Q:\PFS-Media\source\_intake\README.md` says what belongs in `_intake` is "Anything you are not yet ready to
write a license block for", and an incoming Tripo GLB is exactly that: its licence facts are not given yet. It may not
go in the repo (raw media never lands on `C:`, studio rule 3) or into `source\_thirdparty\` (that folder's README: it
holds "the download exactly as it arrived", and "Anything whose `evidence[]` is empty" must never go there; there is
no evidence file for Tripo yet).

`_intake` is a waiting room, not a home. The same README says a folder still there after 30 days "is either promoted
or deleted", and that nothing there may become a build dependency. So: once Joel has given the licence facts (see
Registration), move each incoming GLB, unchanged and under its own name, to
`Q:\PFS-Media\source\_thirdparty\tripo\shipfaced\`, point the spec's `source` there and run the intake again.
`register_art.py` refuses a model whose `source` is still under `_intake`.

The verb refuses a `source` that is not under `Q:\PFS-Media` (the `-Media` root). `take_in` itself takes any path.

## The spec: `tools/blender/intake/<name>.json`

```json
{
  "source": "Q:/PFS-Media/source/_intake/shipfaced_tavern_props/chest.glb",
  "size": [0.9, 0.65, 0.7],
  "front_yaw_deg": -90,
  "centre": "base",
  "budget": 3000,
  "folder": "props/shipfaced_tavern_props",
  "made_with": {
    "service": "tripo",
    "account": "owner's paid Tripo account",
    "model": "",
    "job": "",
    "picture": "",
    "prompt": "",
    "date": ""
  }
}
```

| Field | What it is |
|---|---|
| file name | The model's name: lowercase letters, digits and underscores. It names the GLB and the review sheet, and gives the media library id: `tavern_stool` becomes `shipfaced.tavern.stool` (`intake.library_id`). It must not be a scripted model's name (`crate`, `tavern_chest`, ...): the verb refuses, because two sources would fight over one GLB and one manifest entry. To replace a scripted model, take it out of `build_art.MODELS` first. |
| `source` | The incoming GLB, under `Q:/PFS-Media` (above). Forward slashes. |
| `size` | The game size in metres, Blender axes: `[width (x), depth (y, front to back), height (z)]`. |
| `front_yaw_deg` | Degrees to turn the model about up (counter-clockwise seen from above) so its front faces the game's front (Blender -Y, glTF +Z). `0` if it already does. |
| `centre` | Always `"base"`: the origin goes to the centre of the base, on the ground. |
| `budget` | Most triangles allowed. A prop 3000, a centrepiece 4000 (design section 3). |
| `folder` | Where the `.blend` and, later, the sidecar go under `Q:\PFS-Media\source`, e.g. `props/shipfaced_tavern_props`. |
| `made_with.service` | `tripo` for Tripo. Also the key of the licence facts (Registration). |
| `made_with.account` | Whose account made it: `owner's paid Tripo account`. |
| `made_with.model` | The service's model name and version, as the service reports it. |
| `made_with.job` | The service's job or task id. |
| `made_with.picture` | The concept picture it was made from: its path under `Q:/PFS-Media`. |
| `made_with.prompt` | The text prompt that made the concept picture (Tripo's image-to-3D takes no prompt of its own). The concept pictures are made with Higgsfield's image model `gpt_image_2_6`. |
| `made_with.date` | The day the model was made, `YYYY-MM-DD`. It becomes the licence block's `acquired`. |
| `made_with.settings` | Optional. One line of the generation settings as they were sent to the service (for Tripo: the tool, family, model version, texture, texture quality, PBR, face limit, quad), and what arrived (the image's size and kind). A record only: registration does not read it. |

`made_with` is copied into the manifest as it is and becomes the sidecar's origin and AI detail; empty fields do not
stop the intake but do stop registration. Write only what is known. Never fill one in from memory or by guessing.

## What take_in does, in order

1. Reads the GLB's JSON chunk. An extension in `extensionsRequired` that this Blender's importer cannot read is refused
   (the list comes from the installed importer: `io_scene_gltf2/io/imp/gltf2_io_gltf.py`, `extensions_managed`).
   Blender 5.2's importer reads `EXT_meshopt_compression`, `KHR_meshopt_compression`, `KHR_mesh_quantization` and
   `KHR_draco_mesh_compression`, so a Meshopt-compressed Tripo file goes in as it is (selftest `intake_meshopt`).
2. Imports it, then joins every mesh into one in world space: parents, rotations and non-uniform or mirrored scales
   are applied. Only the first UV map is kept. Vertex colours, metallic-roughness maps, normal maps and every
   material are dropped; the one image every material shows as its colour is kept.
3. Turns it by `front_yaw_deg`, scales it uniformly to the spec's height, then compares width and depth with the spec.
   Within 15 percent (`STRETCH_MAX`) each is stretched to fit; further off, it is refused.
4. Triangulates, and if over `budget` reduces it with Blender's Decimate (collapse, which keeps UV seams). Decimate
   can pull the outline in: if any axis lost 2% or less (`SHRINK_MAX`) the model is scaled back to the spec's size
   exactly; more, and it is refused. Measured on the real Tripo chest: to a 1,500 budget it lost 0.2% (re-fitted),
   to 1,000 it lost 2.5% (refused).
5. Puts the centre of its base at the origin, shades it smooth with edges over 50 degrees hard.
6. Makes the image a JPEG no larger than 1024 px on its long side (a JPEG already that small keeps its bytes;
   anything else is scaled, aspect kept, and saved at quality 90), and gives the model one material `own_<name>`:
   that image into Base Color, roughness 0.9, metallic 0, backface culling on.

Then the verb runs `validate.check_textured(root, spec, own_texture=True)`; any problem stops the export.

## Refusals: what each means and what to do

Every refusal starts with the model's name. Nothing is written for a refused model.

| Message (shape) | Means | Do |
|---|---|---|
| `width 0.52 m is 31% under 0.76 m; redo the picture at the game's proportions` (or `depth ...`, `over`) | Scaled to the game height, it is more than 15% too narrow, wide, shallow or deep. | Make the concept picture again at the game's proportions and generate again. Do not raise `STRETCH_MAX` for one model. |
| `...; turned a quarter it would fit, so its front is probably to one side: try front_yaw_deg A or B and check the review sheet` | Width and depth fit if swapped: the model faces sideways. A and B are a quarter turn either way from the spec's current `front_yaw_deg` (from 0: 90 or -90; from -90: 0 or 180). Tripo does not always put the front at +Z: the test chest arrived with its lock facing +X and needed `-90`. | Try one, run again, and check the front tile of the sheet shows the front; if it shows the back, use the other. |
| `reducing it to its budget shrank it (width ... is N% under ...)` | Decimate lost more than 2% of the outline getting to the budget. | Give it a larger budget (up to the design's limits) or generate it with fewer faces. |
| `the GLB requires glTF extension X, which Blender 5.2.0 LTS's importer cannot read; ... gltf-transform copy in.glb out.glb` | The file needs an extension this Blender cannot decode. | Write the file out without it, for example with the glTF Transform CLI, put that file in the intake folder, point `source` at it. Nobody has run gltf-transform here; check its output loads before trusting it. |
| `material 'M' has no image for its colour; take in a model made with its texture on` | A material shows no image. | Generate again with texture on. |
| `its materials use different images (A, B); it must arrive with one texture` | Several textures. Baking them into one is not done here. | Generate again as one textured model. |
| `mesh 'M' has no UV map` | No UVs, so the image cannot be placed. | Export again with UVs. |
| `the GLB has no mesh` | Nothing to take in. | Check the file. |
| `source ... does not exist` / `is not a binary glTF (.glb) file` | Wrong path, or a `.gltf` or something else. | Fix `source`; take in `.glb` only. |
| `could not reduce it to N triangles` | Decimate stopped short after eight passes. | Generate with fewer faces (Tripo: at most 3,000). |
| verb only: `source ... is not under the media library` | The incoming file is outside `Q:\PFS-Media`. | Move it to the intake folder above. |
| verb only: `NAME is already a scripted model's name` | See the file name row above. | Rename the spec. |
| verb only: `the spec has no 'folder'` / `'made_with'` | Records missing. | Fill them in. |
| verb only: `no specs (<name>.json) in DIR` / `-Only asked for 'X', but DIR has no X.json; have: ...` | Nothing to take in, or a misspelt name. | Check the folder and the names. |

## Tripo settings

From the design (`docs/superpowers/specs/2026-11-26-art-direction-b-design.md`, section 5.2): image-to-3D on Joel's
own Tripo account, **at most 3,000 faces, texture on, PBR off**, standard quality. PBR off matters: with it on, Tripo
adds metallic-roughness and normal maps, which the intake drops anyway. Texture on is required (no image is refused).
Generating costs money on Joel's account: what the slice may spend there is not decided (`TODO(joel)` in the design,
section 7). Ask before generating.

## The same bytes every time

The media library ties Joel's approval of a model to the GLB's hash (`tools/blender/reviews.json`). Taking in the same
source with the same spec must give the same GLB, byte for byte. What has been shown, on this machine with Blender
5.2.0: the selftest case `intake_repeatable` takes two fixtures in (one with reduction and an image resize) in its own
process and again in a fresh headless Blender with a different hash seed, and the bytes match; three separate runs of
the verb on one source gave one hash; the real Tripo chest gave one hash in two processes. Nothing has shown it holds
on another machine or another Blender version, so treat either as a change. Anything that changes the GLB (a new source, a changed spec, a change
to `intake.py` or the exporter settings, a Blender upgrade) puts an approved model back to "review" until Joel
approves it again. If two runs ever give two hashes, stop and find out why before anyone approves.

## Registration

`python tools/blender/register_art.py --repo C:/PFS/projects/shipfaced --media Q:/PFS-Media --dry-run` (Git Bash).
A model with `"origin": "external"` gets a sidecar whose origin (`ai-generated`), origin detail and AI detail come from
its `made_with`, never from the scripted models' template. Its licence block comes only from facts Joel has given,
kept per service in **`tools/blender/intake_licences.json`** (it does not exist until he gives them):

```json
{
  "tripo": {
    "spdx": "TODO(joel): SPDX id or LicenseRef-* for Tripo outputs on his plan",
    "source_url": "TODO(joel): https address of the terms that apply",
    "order_ref": "TODO(joel): order or invoice id of the paid plan, or null if there is none",
    "seat_bound": "TODO(joel): true or false",
    "commercial_use": "TODO(joel): true or false",
    "modification_allowed": "TODO(joel): true or false",
    "redistributable": "TODO(joel): true or false",
    "attribution_required": "TODO(joel): true or false",
    "attribution_text": "TODO(joel): the credit line, or null if none is required",
    "engine_restrictions": "TODO(joel): [] or a list of unity, godot, roblox, web",
    "nft_or_ai_training_restricted": "TODO(joel): true or false",
    "evidence": ["TODO(joel): source/_library/provenance/... file that shows the terms or the plan"],
    "reviewed_by": "TODO(joel): who read the terms",
    "reviewed_on": "TODO(joel): YYYY-MM-DD",
    "given_by": "TODO(joel): who gave these facts",
    "given_on": "TODO(joel): YYYY-MM-DD",
    "words": "TODO(joel): what he said, in his words"
  }
}
```

Every value above is a placeholder, and a copied template is refused field by field. Each fact must be of its real
type with a real value: text non-empty and not starting with `TODO`, the yes/no facts `true` or `false` (not text),
dates real `YYYY-MM-DD` dates, `source_url` an http(s) address, `evidence` at least one existing file under
`Q:\PFS-Media\source\_library\provenance\`; `order_ref` may be `null`, and `attribution_text` may be `null` only when
`attribution_required` is `false`. Never write, guess or default one; never copy another asset's block. Until every
fact passes, the model has an `ABOUT` entry in `register_art.py`, every `made_with` field is filled and the incoming
file has left `_intake`, the script refuses the model and lists each problem, for example:

```
SF_REGISTER tavern_stool REFUSED: a model made elsewhere is filed only from facts Joel has given; missing:
SF_REGISTER tavern_stool   - no entry in ABOUT (name, summary, subkind, pivot, tags) in tools/blender/register_art.py
SF_REGISTER tavern_stool   - made_with in its spec (tools/blender/intake/tavern_stool.json) lacks model, job, picture, prompt, date
SF_REGISTER tavern_stool   - no licence facts for service 'tripo' in C:/PFS/projects/shipfaced/tools/blender/intake_licences.json; Joel gives them: spdx, source_url, order_ref, seat_bound, commercial_use, modification_allowed, redistributable, attribution_required, attribution_text, engine_restrictions, nft_or_ai_training_restricted, evidence, reviewed_by, reviewed_on, and who gave them (given_by, given_on, words)
SF_REGISTER tavern_stool   - its incoming file ... is still in source/_intake; move it to source/_thirdparty/<service>/shipfaced/, point the spec's source there and take it in again (README)
```

What is known today, for wording only and not a licence: the props are generated on Joel's own paid Tripo account
through the Tripo Studio MCP server; the concept pictures are made with Higgsfield's image model `gpt_image_2_6`;
no agent has read either service's terms.

A taken-in model is filed at status "review" and is never "released" without Joel's approval recorded in
`reviews.json`. Only Joel approves: never run `tools/art.ps1 approve` or `register_art.py --approve` for a model he has
not named as approved, in his words.
