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

It prints `SF_ART_INTAKE <name> glb=<path> sha256=<hash>` for each model taken in (and, for a spec with `crew`,
eight crew-colour copies of its image: "Crew colours" below). Look at the review sheet before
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
  `[x, y, z]` is the body's `(x, z, y)`. Spec and body must agree; `ChestSize` is 0.9 x 0.7 x 0.65 in Unity
  axes, which is the chest spec's 0.9 x 0.65 x 0.7.
- **Its concept picture.** It belongs beside the subject it describes, as the library's `source\README.md` says
  ("`ref/` photo and concept reference beside the subject it belongs to"):
  `Q:\PFS-Media\source\props\shipfaced_tavern_props\ref\<name>_concept.png` (lowercase, no spaces). Stage B's
  thirteen pictures are there now (listed on 2026-11-27). `made_with.picture` gives that path.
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
| file name | The model's name: lowercase letters, digits and underscores. It names the GLB and the review sheet, and gives the media library id: `tavern_stool` becomes `shipfaced.tavern.stool` (`intake.library_id`), unless the spec gives its own `library_id` (see "Cutting a character into parts"). It must not be a scripted model's name (`crate`, `tavern_chest`, ...): the verb refuses, because two sources would fight over one GLB and one manifest entry. To replace a scripted model, take it out of `build_art.MODELS` first. |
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
| verb only: `crew has no 'soft'` / `crew 'hue_deg' is 'x', not a number` | The `crew` section is incomplete, or `reference_percentile` / `edge_px` is out of range. | Give all five numbers; the two optional ones as "Crew colours" says. |
| verb only: `<name>_crew_N.jpg moved the pupil texel ...` (or `white`) | A crew texture repainted a texel the eyes are painted from. | Narrow the crew spec (usually `min_value`). |
| verb only: `no specs (<name>.json) in DIR` / `-Only asked for 'X', but DIR has no X.json; have: ...` | Nothing to take in, or a misspelt name. | Check the folder and the names. |

## Cutting a character into parts

A character or creature is one mesh when it arrives (Tripo makes it in a T-pose), but the game moves its arms, feet,
eyes and so on as rigid named parts. A spec with a `parts` section is taken in at `parts.body_budget`, then cut by
`sf_kit/parts.py` (`parts.cut`, called from `build_art.intake_model`). The verb then checks it with
`check_textured` (against `parts.size`, `"centre": "origin"`, `parts.centre_slack` and `parts.requires`) and
`validate.check_parts`, and writes a second sheet, `docs/art/review/<name>_moved.png`: the same four views with each
part turned by its `swing_deg`. Look at both: the first shows the rest pose, the second whether a moved part leaves a
gap or a step at its joint.

Every point is in **the sized frame**: what `take_in` leaves (metres; x across, -y the front, z up from the floor;
the centre of the base at 0, 0, 0; limbs as drawn). `L` is x below 0, `R` is x above 0, as in the scripted models.
Use `measure` (below) to read these numbers off the raw model before writing any of them.

```json
{ "library_id": "shipfaced.creature.nibbler",
  "parts": {
    "requires": ["Body", "..."],
    "body_budget": 5400,
    "size": [0.74, 0.74, 1.70],
    "origin": [0, 0, 0.85],
    "centre_slack": 0.06,
    "widen": { "below_z": 1.0, "x": 1.0, "y": 1.0 },
    "cuts": [ { "name": "ArmL", "from": "Body",
                "plane": { "at": [-0.2, 0, 1.0], "normal": [-1, 0, 0] },
                "within": { "min": [-1, -1, 0.9], "max": [-0.1, 1, 1.1] },
                "joint": [-0.2, 0, 1.0], "cap_bulge": 0.5,
                "rest": { "dir": [-0.27, 0, -0.96], "roll_deg": 0 },
                "swing_deg": [50, 0, 0] } ],
    "eyes": { "radius": 0.09, "L": [-0.1, -0.3, 1.4], "R": [0.1, -0.3, 1.4],
              "white_at": [0, 0, 0], "pupil_at": [0, 0, 0], "lid": null },
    "hat_room": { "radius": 0.2375, "height": 0.275 },
    "markers": [ { "name": "HandR", "parent": "ForearmR", "at": [0, 0, 0] } ] } }
```

| Field | Meaning |
|---|---|
| `library_id` (optional, top level) | Replaces `intake.library_id(name)`. Must match `^shipfaced(\.[a-z0-9]+)+$`; anything else is refused. Allowed with or without `parts`. |
| `requires` | The names the game looks up. The validator fails on any that the spec does not make (`missing part 'X'`). |
| `body_budget` | What `take_in` reduces the whole mesh to before cutting. The spec's own `budget` is checked after eyes and caps are added. |
| `size`, `centre_slack` | Extents the finished, posed model must fit, and how far its bounds centre may sit from the origin. The spec's top-level `size` stays what `take_in` fits the model to, as drawn. |
| `origin` | The point that becomes 0, 0, 0 of the finished model. `Body`'s origin is there. |
| `widen` (optional) | Before cutting, vertices under `below_z` are scaled by `x` and `y` about the vertical line through 0, 0. Arms and anything else under `below_z` move too, so cut planes and joints are where the parts are after widening. |
| `cuts[]` | In order. The part is the faces of `from` on the normal's side of `plane`. With `within`, only geometry inside that box (faces whose every corner is in it) is cut or taken. `from` is also its parent, and must be `Body` or a part cut earlier. Both holes are capped. `joint` becomes the part's origin. |
| `cap_bulge` | A cap is a dome: its middle stands out from the cut by this times the rim's mean radius. 0 is flat. Default 0.5. |
| `cap_rings` (optional) | How many bands the dome has from rim to apex, on a spherical-cap profile: a whole number, 1 or more (anything else is refused). Default 3. 1 is a fan of triangles about the apex (a low cone). Each band costs about two triangles per rim edge, on both caps of the cut. |
| `rest` (optional) | After all cuts, the part and everything under it turns about `joint` by the shortest turn that brings the line from `joint` to the centroid of the part's own vertices onto `dir`, then `roll_deg` about `dir`. Baked into the vertices: no object carries a rotation. Rests are applied in cut order, so a forearm's rest is measured after its upper arm's has moved it. |
| `swing_deg` (optional) | Used only for the "moved" sheet: the part is drawn turned by this (Blender XYZ degrees about its origin). Not exported. |
| `eyes` | `L`, `R`: eye centres. Each eye is a ball of `radius` (12 around by 7 top to bottom, or `ball`: `[segments, rings]`, whole numbers of at least 3 and 2, optional; a finer ball shows fewer flat facets, and 24 by 12 costs 528 triangles an eye against 144) named `EyeL`, `EyeR`, child of `Body`, origin at its centre. Each pupil is a ball 0.26, 0.36, 0.26 of the radius (12 by 7, or `pupil_ball`: `[segments, rings]`, optional, the same rules; 20 by 10 reads round at 1 m and costs 360 triangles against 144) (its front stands 0.08 of the radius proud of the eye, clear of the eye ball's flat facets; the disc that shows is about 0.33 of the radius across), named `PupilL`, `PupilR`, child of its eye, origin and centre 0.72 of the radius straight ahead (-y). `lid` (optional, `{at, normal}`): the eye whites are cut away on the normal's side and capped flat. The plane is given for `EyeL`; `EyeR`'s is its mirror across x = 0, so a slanted lid makes a V (a scowl). |
| `eyes.cover` (optional) | Covers the eyes painted on the model's image, for a model whose painted eye shows past the scripted balls (the Nibbler's white wraps 7 cm round its head). `box` (`min`, `max`, sized frame, given for `EyeL`; `EyeR` uses its mirror across x = 0): the region to look in. `cover_at`: a point on the surface whose texel is the body colour to paint with (`EyeR` reads the texel under its mirror). `white_min`, `white_spread`, `dark_max` (0..255): a texel is painted eye if every channel is at least `white_min` and they are within `white_spread` of each other, or every channel is at most `dark_max` (-1 turns the dark test off). Before any cut, every face whose centre is in the region and any of whose texels (read on a grid of `COVER_SAMPLES` 4 steps a side) passes the test has all its corners' UVs moved onto the centre of the `cover_at` texel. A face straddling the eye's edge is covered whole. The image is not changed. Prints `SF_ART_COVER <name> EyeL=n EyeR=n faces of N`. Without it nothing changes, byte for byte. |
| `white_at`, `pupil_at` | Points on the model's surface (as drawn, after `widen`, before any cut). The eye whites and the pupils are painted with the one texel under each (every corner's UV on that texel's centre), so they wear the model's own material. |
| `hat_room` (optional) | Makes the empty `HatSocket`, child of `Body`, on the vertical line through the highest `Body` vertex (if several are within 1 mm of the highest, the mean of their x, y), at the lowest height where every `Body` vertex above it is inside the half-ellipsoid of this radius and height. |
| `markers[]` | Empties, child of `parent` (any name the spec makes before it), at `at`. They follow their parent's rest pose. |

The mesh `take_in` returns is renamed `Body`. Cap faces carry the face attribute `sf_cap` (not exported). A cap is a
dome of `cap_rings` bands from the rim's own vertices up to one new vertex (the apex), following a spherical cap,
shaded smooth like the surface beside it, and painted with one texel taken from a corner beside its cut: the rim
corner of the largest face along that rim. The edge where a cap meets the surface is always hard (`sharp_edge`), so
the wall's corners at the rim take their normals from the wall's faces alone, as the uncut surface had there, and the
shading runs straight across the cut at rest; a smooth rim let the hidden cap's faces into those normals and tilted
them towards the cut's axis (a darker band at every cut). The cap is smooth among its own faces. Every mesh wears the
one material `own_<name>`.

### What check_parts refuses

| Rule | Problem text |
|---|---|
| A mesh part has no faces | `ArmL has no faces` |
| A cut part's origin is over 1 mm from `parts.joint` | `ArmL origin is 0.050 m from its joint` |
| Any mesh has a boundary edge | `ArmL has 12 open edges; a cut must be capped` |
| A cap face's corners are not all on one UV that a corner beside the cut also uses | `ArmL cap is not painted from beside its cut` |
| A part with `rest` points over 20 degrees off `dir` | `ArmL points 90 degrees off its rest direction` |
| A pupil's origin is not 0.72 (within 0.02) of the eye radius from its eye's origin | `PupilL rests 0.50 of its eye's radius out, wants 0.72` |
| A `Body` vertex above `HatSocket` is over 1 mm outside `hat_room` | `head pokes 0.031 m out of the hat room above HatSocket` |

Open edges count on every mesh, so a model that arrives with holes fails here even before a cut: check `measure`'s
`open_edges` first.

### What cut refuses

Each starts with the model's name. Nothing is written for a refused model.

| Message | Means | Do |
|---|---|---|
| `<name>: ArmL: its region holds no faces` | Nothing of `from` lies inside `within` on the normal's side of the plane. | Check the plane's normal points towards the part, and the box against `measure`'s slices. |
| `<name>: ArmL: 'Leg' is not a part to cut from` | `from` is neither `Body` nor a part cut earlier in `cuts`. | Fix the name, or move the cut after the one that makes its parent. |
| `<name>: no face within 0.02 m of white_at` (or `pupil_at`) | The point is not on the surface. | Take the point from `measure`'s slices. |
| `<name>: eyes.ball [2, 12] must be [segments, rings], whole numbers, at least [3, 2]` (or `eyes.pupil_ball ...`) | The eye's or pupil's ball resolution is not two whole numbers of at least 3 around and 2 top to bottom. | Give e.g. `[24, 12]` for eyes, `[20, 10]` for pupils, or leave it out for 12 by 7. |
| `<name>: eyes.cover: EyeL's region holds no eye-coloured face` (or `EyeR's`) | No face centred in that eye's box shows a texel that passes the colour test. | Check the box against `measure`'s slices (and, for `EyeR`, that the eyes are mirrored), or loosen `white_min` / `white_spread` / `dark_max`. |
| `<name>: eyes.cover would cover N of M faces, over 8% of the model; ...` | Both eyes together would take more than `COVER_MAX_SHARE` (0.08) of the mesh's faces: the box or the colour test is catching more than an eye. | Narrow the box or tighten the colour test. |
| `<name>: eyes.cover: cover_at lands on an eye-coloured texel (r, g, b)` (or `(mirrored for EyeR)`) | The paint point is itself white or dark, so the eye would be covered with eye colour. | Move `cover_at` onto the body's own colour beside the eye. |
| `<name>: eyes.cover has no 'box'` (or `'cover_at'`, a colour number), `eyes.cover.box needs 'min' and 'max'` | The cover section is incomplete. | Fill it in. |
| `<name>: ArmL: cap_rings 0 must be a whole number, 1 or more` | `cap_rings` is not a whole number of at least 1. | Give 1 (a fan) or more. |
| `<name>: library_id 'X' must be shipfaced followed by ...` | `library_id` has capitals, underscores or no `shipfaced.` start. | e.g. `shipfaced.creature.nibbler`. |
| `<name>: the spec has no 'parts'`, `parts has no 'requires'`, `cut 'X' has no 'joint'`, `eyes has no 'radius'`, `the spec makes X more than once`, `marker X: 'Y' is not a part` | The spec is incomplete. | Fill it in. |

### Crew colours

A painted character arrives with its crew colour baked into its one image (the sailor's head, mitts and jersey
stripes are red). The game has eight crew colours (`crew_0` to `crew_7` in `sf_kit/palette.py`, `Sim/Looks.cs`
colour 0 to 7). A spec with a `crew` section gets eight copies of the image, each with only the crew paint moved to one
crew colour (`sf_kit/crew_tint.py`):

```json
"crew": { "hue_deg": 2, "hue_width_deg": 9, "min_saturation": 0.5, "min_value": 0.15, "soft": 0.3,
          "reference_percentile": 99, "edge_px": 3 }
```

| Field | Meaning |
|---|---|
| `hue_deg`, `hue_width_deg` | A pixel is crew paint only if its hue (HSV, on the sRGB numbers) is within `hue_width_deg` of `hue_deg`. |
| `min_saturation`, `soft` | ...and its saturation is at least `min_saturation`. Its weight ramps from 0 at that floor to 1 at `min_saturation + soft`. Pixels of weight 0.5 or more are the core. |
| `min_value` | ...and its value (the largest channel) is at least `min_value`. This is what keeps a very dark red (the sailor's pupil texel, RGB about 25, 10, 5) as it is; the edge rule below never touches a texel under it either. |
| `reference_percentile` (optional, default 95) | The core's value at this percentile is the reference: paint that bright lands on the target colour itself, darker paint is shaded below it. Tune it so the lit top of a head is the palette colour or a touch under it, never clamped. |
| `edge_px` (optional, default 2; 0 turns it off) | The edge rule's reach, in texels from the core. |

A crew pixel's paint becomes the target colour times (the paint's value / the reference), clamped, and only the
pixel's share of paint is replaced: out = pixel + weight x (new paint - paint). Every other pixel is unchanged.

**The edge rule.** A texel where the paint meets cream or brown is a blend of the two, so its hue and saturation fall
outside the test and it would stay a red line. For each texel within `edge_px` of the core, not fully weighted and at
least `min_value`: the local paint R is the mean of the core within 2 x `edge_px`; the local neighbour N is the mean of
the texels within 2 x `edge_px` that are more than `edge_px` from the core; its paint share is its redness placed
between N's and R's, the larger of two measures (r - (g + b) / 2, which sees the bright pink halo a red edge leaves on
cream; and the same over the value, which sees a dark shadowed red fading into bright brass). A share under 0.1 counts
as none; a measure on which R leans less than 0.1 further to red than N gives none. Where the share is more than the
colour test's weight, the texel's paint is R and its weight the share, so a red-to-cream edge becomes a
target-to-cream edge. A texel that is not on the way from N to R (more than 0.25 in RGB from N moved by its share
towards R) is its own colour, not a blend, and is never repainted: a plain brown or brass texel right beside the
paint stays as it is, whatever lies further off (selftest `crew_edge_keeps_brown_and_brass`).

**Shadow specks.** A texel that is still not paint, leans to red ((r - (g + b) / 2) / max at least 0.55), and either
has paint over 0.6 of its neighbourhood (within `edge_px`) or lies in a patch so small that nothing but paint is in
reach (no texel more than `edge_px` from the paint within 2 x `edge_px`, so the edge rule has no N) takes the crew
colour at its own brightness. This is the deep painted shadow where the value falls under `min_value` or the hue
drifts, and small painted marks on the paint. A dark red with little paint round it (the pupil's texel on the boot
band) is left alone (`crew_fills_shadow_specks`). Summed-area tables in float64: the same bytes every run.

Before the GLB is written (the crew step only reads the model; the GLB's bytes do not change), the verb writes the
eight textures (the image's size, JPEG quality 90) into
a temporary folder. With `eyes`, it reads the texel the eye whites and the pupils are painted from (`white_at`,
`pupil_at`) in each of the eight and refuses the model if either moved by more than 2 of 255 in any channel
(`<name>: <name>_crew_3.jpg moved the pupil texel at uv (...) from (...) to (...)`). Only when every check passes are
they copied beside the GLB as `<name>_crew_0.jpg` to `_7.jpg`, so a refusal writes nothing: no texture
(`crew_refused_leaves_nothing`) and no GLB. It prints `SF_ART_CREW <name> <n>
sha256=<hash>` for each, then `SF_ART_CREW <name> <n> kept white=(r,g,b) pupil=(r,g,b)`. It also writes two sheets:
`docs/art/review/<name>_crew.png` (the front view once per texture, in a row) and `<name>_crew_close.png` (head and
shoulders, then belt and boots, close: the painted image, then crews 1, 2, 6 and 7). `Editor/BuildTools.cs`
(`ConfigureCrewTextures`) gives every `Resources/Models/*_crew_*.jpg` its import settings on `unity.ps1 setup`.

Tuning, from the sailor (2026-11-27): look at the close sheet at full size, not only the row. On the sailor the lit
red is hue -2 to 10 and saturation 0.85 or more; the belt and boot browns are hue 10 to 22, saturation 0.5 to 0.72 and
dark (value 0.1 to 0.35); the buckle's brass is hue 16 to 28; the dark painted shadow on the red keeps saturation 0.85
or more at value 0.15 to 0.4. The brief's starting values (hue 0 +- 18, saturation 0.5 over 0.1) painted most of the
browns. Without the edge rule no setting of the five numbers removes the one-texel red line at the stripe edges
without painting the browns or leaving the shadowed red unpainted; the edge rule removes it. The brief's median
reference (0.64 here, where the shadow is much of the paint) put lit paint at 1.4 times the target and clamped it;
percentile 95 put the lit head top at 1.02 times; 99 (value 0.965) puts it at 0.99 times with nothing clamped.

### Before cutting: measure

`pwsh tools/art.ps1 measure -Only <name> -Specs <dir> -OutDir <dir>` (both folders required; nothing goes to the repo
or the library). It reads only `source`, `front_yaw_deg` and `size[2]` from `<dir>\<name>.json`, imports the GLB as
`take_in` does (joined, welded at 0.01 mm) and stretches and reduces nothing. It prints, and writes
`<OutDir>\review\<name>_measure.png` (front, side, back and the other side, straight on):

```
SF_ART_MEASURE <name> raw tris=N verts=N extent=X,Y,Z open_edges=N loose_parts=N image=WxH kind=jpeg|png
SF_ART_MEASURE <name> sized width=W depth=D height=H     (turned by front_yaw_deg, scaled to size[2], nothing stretched or reduced)
SF_ART_SLICE <name> z=0.85 x=-0.61..0.61 y=-0.12..0.14   (one line per 0.05 m of height)
SF_ART_SLICE <name> x=-0.50 z=0.95..1.08 y=-0.05..0.06   (one line per 0.05 m across)
SF_ART_RESULT blender=... measure ok=1 failed=0
```

`raw extent` is in Blender axes before any turn. The `sized` numbers and the slices are in the sized frame. A slice
gives the overall range where the surface crosses that height (or that x): two pieces at one height (an arm and the
body) show as one range from the outer edge of one to the outer edge of the other, so read gaps off the sheet.

### Same bytes

The cut keeps the intake's rule: the same source and spec give the same GLB. The selftest case `parts_repeatable`
takes the tee in and cuts it here and in a fresh Blender with a different hash seed, once with planes through
existing vertices and once mid-arm (where `bisect_plane` makes new vertices), and requires the same bytes; two runs of
the selftest gave the same hashes. Two Blender 5.2 operators were found to give a different mesh from call to call
and are not used here: `bmesh.ops.create_uvsphere` (the eye balls are built vertex by vertex instead) and
`bmesh.ops.extrude_face_region` (the tee fixture is built from cells instead). `shapes.Part.ball` still uses
`create_uvsphere`, which is a likely reason the scripted models that use it change bytes on every build.

## Tripo settings

From the design (`docs/superpowers/specs/2026-11-26-art-direction-b-design.md`, section 5.2): image-to-3D on Joel's
own Tripo account, **at most 3,000 faces, texture on, PBR off**, standard quality. PBR off matters: with it on, Tripo
adds metallic-roughness and normal maps, which the intake drops anyway. Texture on is required (no image is refused).
Generating costs money on Joel's account: what the slice may spend there is not decided (`TODO(joel)` in the design,
section 7). Ask before generating.

## The same bytes every time

The media library ties Joel's approval of a model to the GLB's hash, and for a spec with `crew` to its eight crew
textures' hashes too (`tools/blender/reviews.json`; Registration below). Taking in the same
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
`reviews.json`. For a spec with `crew`, the record also carries the hash of each `<name>_crew_<n>.jpg` (the game
draws those, not the GLB's own image), and a change to any of them puts the model back to "review" just as a changed
GLB does; a missing one stops `approve` and registration (selftest `review_covers_crew`). Only Joel approves: never run `tools/art.ps1 approve` or `register_art.py --approve` for a model he has
not named as approved, in his words.
