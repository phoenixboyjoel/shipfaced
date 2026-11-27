# Blender processes for Shipfaced

Scripted models are Python scripts, run in a fresh background Blender by `tools/art.ps1`. Nobody models by hand
(Joel's choice, 2026-11-24). Since art direction B (2026-11-26) there is a second way in: a model made elsewhere
(Tripo, picture to 3D) is taken in by a script that brings it to game size (`intake`, below). Joel approves the
render sheets in `docs/art/review/` and the in-game pictures.

There are two looks. **Palette** models (characters, hats, knife, lantern, the older props) paint every face with a
swatch of the one palette texture. **Textured** models (the tavern shell and counter today; Stage B's props) carry
painted base-colour textures. The rules for each are in `docs/art/style-sheet.md` (v1).

```
pwsh tools/art.ps1 build [-Only crate,bucket]   # validate, export .glb, save .blend, render the sheet (scripted models)
pwsh tools/art.ps1 validate                     # checks only (scripted models)
pwsh tools/art.ps1 selftest                     # proves each validator and intake rule can fail (59 cases today)
pwsh tools/art.ps1 intake [-Only a,b] [-Specs DIR] [-OutDir DIR]
                                                # take in GLBs made elsewhere, from tools/blender/intake/<name>.json
pwsh tools/unity.ps1 setup                      # after a build: imports the models and the palette
pwsh tools/art.ps1 register                     # writes each model's sidecar in Q:\PFS-Media (needs blake3, jsonschema)
                                                # (fails in an agent's sandboxed PowerShell; from Git Bash use
                                                #  python tools/blender/register_art.py --repo C:/PFS/projects/shipfaced --media Q:/PFS-Media)
pwsh tools/art.ps1 approve -Only crate,bucket   # Joel only: records his review of these models, then registers
```

A model is done when `art.ps1 build` (or `intake`) says `failed=0`, its sheet has been looked at, and the scenario
that shows it passes with it in the game, with art and with `-Greybox` (`art-slice` for the props at sea,
`tavern-room` for the tavern). It can ship only after Joel has approved it: his review is the human pass the media
library requires for AI-generated assets, and until then its sidecar says "review".

## The processes

| # | Process | What it produces | When | State |
|---|---|---|---|---|
| B0 | Rails | `tools/blender/sf_kit`, `tools/art.ps1`, validators, render sheets | Slice | Done; the validator does not check pivots or facing |
| B1 | Palette, shared textures and style sheet | `sf_palette.png`, `tools/blender/textures/`, `docs/art/style-sheet.md` | Slice; v1 in direction B | Style sheet v1 written 2026-11-26; its calls await Joel |
| B2 | Hard-surface props | crate, bucket; then plank, tape roll, paste tub, bung | Slice, then after the playtest | Crate and bucket done |
| B3 | Rigid-part creature | the Scuttler | Slice | Done: Joel picked variant a, the bean |
| B4 | Rigid-part sailor | bean body, head, eyes, jaw, floppy two-part arms, hands, cosmetic sockets | Tavern stage 1 | Built (`tools/blender/assets/sailor.py`): three variants, a in the game, awaiting Joel's pick and approval; one socket so far (`HatSocket`) plus `HandR` |
| B5 | Hole and fix kit | splintered hole, crack, tape cross, paste splat, bung in place, plank patch | After the playtest | Not started |
| B6 | Dinghy hull | pram-style hull round the existing collision box, painted line, ladder | After the playtest | Not started |
| B7 | Boat authoring kit | each boat from one spec file shared with Unity | M2 | Not started |
| B8 | Sea-space dressing | clouds; then islands, rocks, buoys, dock and port kit, seagull | Clouds in the slice; rest M2 | Clouds done |
| B9 | Cosmetics factory | hats, eyepatches, peg legs, hooks, beards, shoulder birds, shop icons | M3 and M5 | Six starter looks only (no hat plus five hats in `tools/blender/assets/hats.py`), awaiting approval. The factory itself is not started |
| B14 | Tavern set | shell, counter with shelves, lantern, notice board, knife | Tavern stage 1; shell and counter rebuilt in direction B | Built (`tools/blender/assets/tavern.py`), awaiting approval. Shell and counter are textured at 14 x 10 x 3.6 m (Stage A); lantern, board and knife are still palette models. The scripted chest, table and barrel left the build in Stage B (their builders stay in the file, unused) |
| B15 | Taken-in props | the dressed end: chest, barrels, crate, stools, table, tankards, bottles, rope | Direction B Stage B | Thirteen taken in from Tripo, all at "review"; twelve placed in the bar end (`TavernBuilder.Dressing`), barrel B not placed (mirrored tap; two barrel A's stand in the corner instead). Not registered: waits on Joel's licence facts |
| B10 | Threat creatures | shark, kraken tentacle, pirate boat and crew | M3 | Not started |
| B11 | Loot, cargo, shop goods | prop variants | M2 | Not started |
| B12 | Marketing renders | Steam capsule and key art from the same models | M4 | Not started |
| B13 | Registration | sidecars and the media index | Every process | Working: `python tools/blender/register_art.py --repo C:/PFS/projects/shipfaced --media Q:/PFS-Media` from Git Bash, then `pfs asset index`. `pwsh tools/art.ps1 register` fails on this PC (module not found) |

## What each later process must respect

- **B4 sailor.** The design wants wobble simulated on each player's own machine (spec line 312) and the player's
  own body visible in first person (spec line 222). Both are code, not Blender. The jaw is its own part so it can
  flap with voice loudness once voice chat exists. As built: one smooth lathe body painted `crew_0` (the game swaps
  the colour), size 0.724 x 0.520 x 1.695 m with arms outside the 0.6 m capsule, feet on z = -0.85. `L` parts are on
  the character's own right. Feet pivot at the hip; `HandR` is the middle of the right mitten. `PICK = "a"` in
  `sailor.py` chooses the variant the game loads. Any new socket (eyepatch, shoulder bird) is an empty child of `Body`
  with a name the game looks up.
- **B9 hats.** A hat is one `Body` part, its underside centre at the origin on z = 0, enclosing `hats.ROOM`, painted
  with `crew_0` where it should take the wearer's colour. Hat numbers are `hats.ORDER` (1 bandana, 2 tricorn, 3 cap,
  4 pot, 5 bucket); the game and the network use those numbers, so add new hats at the end. Budget 300; the default
  size is 0.5 x 0.5 x 0.4 m, with per-hat exceptions in `hats.SPECS` (tricorn, bandana).
- **B14 tavern.** Each model is built at its code-built body's size in `Game/TavernBuilder.cs`; the bodies keep the
  colliders. The shell's beams (`BEAM_Y`, at -3.75, -1.25, 1.25, 3.75) and the lantern positions in `TavernBuilder`
  (under the two inner beams) move together. Room sizes the game copies by hand from `tavern.py`: `HW, HD, H` 7.0,
  5.0, 3.6; door 1.2 x 2.2 m on Blender -y (Unity +z); windows at x = +-3.6, 1.0 x 0.9 m from 1.4 m; counter 4.6 m
  long. The game attaches the shell and counter with `ownMaterials: true`. The knife's origin is its tip and its
  handle is `crew_0`. The shell's sheet shows only the outside of a closed box, so judge the interior from the
  in-game pictures (`docs/art/review/direction-b/stage-a-*.png`). Posts stand up to 0.08 m into the room, corner posts
  about 0.2 m; the wall colliders stay on the wall plane. The counter has 43 triangles left in its budget.
- **B15 taken-in props.** The game size of each prop is in its spec, `tools/blender/intake/<name>.json`. The chest is
  0.9 x 0.65 x 0.7 m (Blender) and its body in `TavernBuilder` matches. Every dressing body with a collider is built
  at its spec's size (`TavernBuilder.BodySize`), and `modelsFitTheirBodies` checks model against body within 2 cm.
  Change a size in the spec and in `BodySize` together.
- **B5 holes and fixes.** `Game/HoleView.cs` places every marker from `Sim/Dinghy.cs`. Models go in at the
  marker sizes used today.
- **B6 hull.** The sea and bilge shaders hide water inside an axis-aligned box, and physics, hole placement and
  the scenarios all use that box. The inside of the hull must keep the floor at y = 0 and the inner walls at
  x = +/-1.4 and z = +/-2.9. A pointed bow would show sea through the corners; a pram (blunt both ends) does not.
- **B7 boats.** Needs the M1 reviewer's advice done first: turn the fixed `Dinghy` numbers into a boat
  description, and replace the box clip with a mask mesh exported with the hull.
- **B8 islands.** The sea pattern now slides aft under way, but nothing else in sea space moves yet. Islands need
  the ocean root (or their own root) to travel.
- **Loose props in general.** `DinghyBuilder.LooseProps` order is the prop ids on the network. Art replaces
  shapes; it never inserts or reorders entries.

## The textured path (scripted models with the shared textures)

- **Kit.** `sf_kit/timber.py`: `TexturedModel(name, seed, library_id=None, cull=True)`, with `emit(...)` for each
  plank, slab, bevelled box (`cbox`) or stud, `rivet(...)`, and `build(parent=None)`. Helpers `plank_outline`, `slab`,
  `cbox`, `stud`, `frame`, `bend`, `box_uv`. `sf_kit/textures.py`: `NAMES` (the six textures), `TILE_M = 0.6` (metres
  per tile), `MAX_PX = 1024`, `material(name)` gives `tex_<name>` (the image times the vertex colour, roughness 0.9,
  metallic 0). A spec says `"look": "textured"`; `build_art.py` then validates with `validate.check_textured` and
  exports with `export.glb_textured`.
- **One mesh per material.** `build()` makes one mesh object per material used, named `<name>_<material>`, in
  `textures.NAMES` order. Blender 5.2's glTF exporter writes vertex colours correctly only when each mesh has one
  material; with several materials on one mesh, the colours after the first came out white. A spec's `parts` list
  names the meshes (or, for a room, its part empties).
- **Give every model a `library_id`.** `check_textured` reports a root without one. The `.blend` refers to the textures
  by absolute path; they are not packed into it.
- **One random stream per model.** Adding, removing or reordering any `emit`, `rivet` or random call shifts every
  later part of that model. Put a new part after the existing ones if nothing else should move.
- **Culling, and when to turn it off.** With `cull=True`, `build()` casts rays 5 m long from every triangle and drops a
  triangle whose rays all hit the model. That suits a prop seen from outside. **Turn it off (`cull=False`) for any
  part seen from inside, or with a backing or underlay behind gaps**: culling counts the backing as hidden and deletes
  it, and the sky then shows through every gap (this happened to the tavern's floor, ceiling and door). In the shell
  the floor, the four walls, the ceiling and the door have culling off; the beams and windows keep it. The counter
  and shelves have it off. Culling is slow on parts with many truly hidden triangles: 18,044 triangles with 18,000
  hidden took 9.2 s with culling, 2.8 s without.
- **Other things the kit does.** `build()` lifts any vertex below z = 0 to z = 0, so keep a floor's top at or above
  z = 0. Crevice darkening uses a ground plane that covers the model's footprint plus 1 m, and darkens the bottom
  quarter of the model's own height, so one `TexturedModel` per room part (floor, each wall, beams) keeps it sensible.
  Per-part tint: the three woods get brightness and a warm/cool shift; plaster, iron and brass get brightness only;
  `emit(tint=, dark=)` overrides it.
- **Same bytes every build, and why it matters.** The media library ties a model's approval and version to its GLB's
  hash, so a model whose bytes change on a rebuild of unchanged code loses Joel's approval. `bmesh.ops.bevel` (used by
  `cbox`) leaves holes in the face pool and triangulation fills them in a different order from run to run, so the
  same triangles came out in a different order. `emit` now packs every part's bmesh before triangulating. The
  selftest case `tex_repeatable` builds pieces three times and compares hashes; separate `art.ps1 selftest` runs
  (each a fresh Blender) gave the same hashes. Shown on this PC with Blender 5.2.0 only. The palette models
  `scuttler`, `sailor`, `hat_bandana` and `hat_cap` still change bytes on every build; restore them with
  `git checkout` unless you changed them.

### The shared textures

Six tileable 1024 px JPEGs in `tools/blender/textures/`: `timber_dark`, `timber_light`, `plaster`, `paint_green`,
`iron`, `brass`, made with Higgsfield's image model on 2026-11-26. The README there lists each job, the prompt frame
and the tiling check. `plaster.jpg` and `timber_light.jpg` were then toned down with `tone_textures.py` in the same
folder (`python -I tone_textures.py <dir with the original two files> <out_dir>`; the originals are in git at commit
49c6b2d). Never run it on the toned files: it would tone them twice. Their licence is not confirmed (Joel to read the
Higgsfield terms). To replace a texture, keep the file name and rebuild every textured model.
Until `tools/blender/intake_licences.json` has a `higgsfield` entry that passes the same gate as a taken-in model's
service, `register` holds every textured scripted model at review and writes no sidecar for it, and `approve` refuses it.

### A room model must be closed from inside

A room is seen from inside, where every gap between boards shows whatever is behind the wall: in the game that is the
sky. So:
- every wall has a near-black backing just behind its interior plane (inside the board thickness), with holes only at
  the window openings; the floor and ceiling have underlays; the counter has a dark box inside it and the shelves a
  panel behind their back boards;
- those parts are built with `cull=False` (see above);
- the game's check is `shellShowsNoBackground` in `tavern-room`: everything but the room is hidden, the camera clears
  to pure green, and from six camera spots no pixel may be near that green. It is the check that counts.
  The Blender check used while building the shell (a magenta world, 19 camera spots, `gaps.py`) was a scratch script
  and is not in the repo.

## Taking in a model made elsewhere

`pwsh tools/art.ps1 intake` reads one spec per model from `tools/blender/intake/<name>.json` (game size, front yaw,
budget, source GLB in the media library, where it was made). For each it calls `sf_kit.intake.take_in(spec)`, which
refuses with a plain reason (an extension Blender cannot read, no UV map, no colour image, proportions more than
15 percent off, a reduction that shrank it more than 2 percent, and others), then turns it, puts the base centre at
the origin, scales and stretches it to the game size, reduces it to its budget and makes its image a JPEG of at most
1024 px. It writes `Resources/Models/<name>.glb`, a `.blend` in the media library, a `models.json` entry with
`"origin": "external"`, and a review sheet with front, side, back and three-quarter views. Same input, same GLB bytes,
also in a fresh Blender (`intake_repeatable`). `-Specs` and `-OutDir` run a trial that writes nothing into the game,
the docs or the media library. `build` and `validate` skip taken-in models. Only yaw is corrected; check the front
tile of every sheet, because Tripo's front is not always +Z. Full details: `tools/blender/intake/README.md`.

Registration of a taken-in model refuses until Joel's licence facts are in `tools/blender/intake_licences.json`
(the file does not exist yet), the `made_with` fields are filled, an evidence file exists and the source GLB has left
the `_intake` folder.

### What the first real intake taught (Stage B, thirteen Tripo props)

- **Sizes follow the pictures.** Tripo keeps the proportions of the picture it is given. Three of thirteen were
  refused against the plan's sizes (a table 31 percent too wide, a tankard 39 percent, a bottle 86 to 90 percent), and
  no yaw rescued them. The pictures were what Joel approved, so the sizes changed to match them; after that all three
  went through with no stretch above 1.5 percent. Set a prop's size from its approved picture, not before it.
- **The stretch and shrink limits in practice.** Of the ten that went through first time, the largest stretch was
  bottle C's, to put its label in front: 12.2 percent by the rule's own measure (|measured - spec| / spec, in
  `sf_kit/intake.py`), inside the 15 percent rule. (Earlier notes said 13.9 percent: that is spec divided by
  measured, the factor it was stretched by.) The next was barrel A at 11.2 percent by the rule's measure, and the
  rest were within 9 percent.
  The 2 percent shrink limit bit once: the rope at 1,500, 2,000 and 2,500 triangles, because the reduction collapsed
  its frayed tip, which sets its bounding box. It went in unreduced at 3,000.
- **Which budgets held.** Every Tripo model arrived at 2,652 to 2,982 triangles (face limit 3,000). The chest, barrels,
  crate and table went in unreduced at 3,000. Stools came down to 1,470 and tankards and bottles to 784 with no damage
  that shows on the sheets. 24,042 triangles for the thirteen.
- **Single-picture generation can mirror a detail onto the back.** Barrel B came with a second tap directly behind
  the first, and bottle C with its label on both sides. One picture says nothing about the back, so Tripo may copy the
  front. Look at the back and top tiles of every sheet. Where the back matters, generate from a front and a back
  picture.
- **Tripo's front is not always +Z.** The chest's lock came out on +X, so its yaw is -90. A frontless prop's yaw is the
  best fit from a sweep in 5-degree steps.
- **A taken-in model's handle or label sits where the size puts it.** Both tankards are deeper than wide, so their
  handles point front to back in the model; where the handle faces in the room is set by each row's yaw.
- **Re-intake is byte-identical.** Every intake run of the thirteen gave the same hashes run after run. The same
  hashes from a trial folder and from the repo were shown for the crate only. Shown on this PC with Blender 5.2.0 only.

`register` carries on past a model whose `.glb` or `.blend` is missing (it names the command that makes it: `build`
or `intake`) and fails at the end. It refuses a model whose library id already has a sidecar in another folder of
`Q:\PFS-Media\source`, naming both paths: the owner retires the old sidecar first. A full `build` (no `-Only`) removes
from `models.json` every scripted model no builder makes any more and prints each one; it never removes a taken-in one.

## Adding a palette model

1. Write a builder in `tools/blender/assets/` using `sf_kit.shapes` (`box`, `cyl`, `ico`, `ball`, `lathe`,
   `cut_below`). Colours are swatch names from `sf_kit/palette.py`; add a swatch only at the end of the list.
2. Give it a spec: triangle budget, the size it must fit in, where its centre sits, the part names the game needs.
3. Register it in `MODELS` in `tools/blender/build_art.py`.
4. `pwsh tools/art.ps1 build -Only <name>`, look at `docs/art/review/<name>.png`.
5. `pwsh tools/unity.ps1 setup`, then attach it with `ArtLibrary.Attach` at the place the primitive is built, and
   switch the primitive's renderer off.
6. Extend `Game/Scenarios/ArtScenarios.cs`, build, and run `art-slice` with and without `-Greybox`.
7. Give it a library folder in `MODELS` and an entry in `ABOUT` in `tools/blender/register_art.py`, run
   `pwsh tools/art.ps1 register` (or the `python` line at the top, from Git Bash), then `pfs asset index`. Commit the
   `.glb` you registered: the sidecar holds its hash.

## Adding a textured model

1. Write a builder in `tools/blender/assets/` with one `TexturedModel` per part, each with a `library_id` on the root
   and `cull=False` on any part seen from inside or with a backing.
2. Give it a spec with `"look": "textured"`: budget (3,000 for a prop, 12,000 for a room shell), size, centre, parts.
3. `pwsh tools/art.ps1 build -Only <name>` three times; the GLB's hash must be the same each time.
4. `pwsh tools/unity.ps1 setup`, then attach it with `ArtLibrary.Attach(..., ownMaterials: true)` under its body.
   With `-greybox` it must not load.
5. Look at it in the game's own light (the review sheet's daylight is not the tavern's), and run the scenario that shows
   it with and without `-Greybox`.
6. Register as above. Its sidecar records that its textures were made with Higgsfield.

A model taken in from Tripo follows `tools/blender/intake/README.md` instead of steps 1 to 3.
