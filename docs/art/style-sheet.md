# Shipfaced style sheet (v1, art direction B)

Status: v1, written 2026-11-26 at the end of Stage A of the art direction B slice (branch `art/direction-b`), budgets
brought up to date at the end of Stage B, and the characters' rows and contracts at the end of the characters slice
(branch `art/characters-b`, 2026-11-27). It
replaces v0 ("bright daylight, chunky low-poly, flat colours"), which Joel rejected after seeing the style slice and
tavern stage 1. The design it comes from is `docs/superpowers/specs/2026-11-26-art-direction-b-design.md`,
section 3.

## What Joel has chosen, and what is still the agents' call

**Joel has seen and chosen these** (2026-11-26, in the design's section 8):
- The direction: "a little darker but cartoon-y"; low-poly is fine, blocky is not.
- Tavern concept B: his recorded word is "warmer" (design section 8). The picture is labelled "B: warmer, fuller,
  more painted", which is the design's description of it, not his words
  (`docs/art/review/direction-b/concept-room-a-vs-b.jpg`, right half).
- Both ways of making a model: scripted Blender, and picture to 3D on his own paid Tripo account.
- The tavern holds 60 frames a second or better on his current PC at 1600 x 900.
- The thirteen prop concept pictures for Stage B (twelve as drawn, the chest as option B, "taller trunk").

**Everything else below is an agent's call awaiting his look.** He approved the design that proposed most of them
("Approve, plan it"). That includes the one-line look as worded, the budgets, the texture size, the 15 percent
stretch rule, the room's 14 x 10 x 3.6 m size, every light number, the two toned textures and the bar-front and
plaster tints. He was shown the Stage A pictures (`docs/art/review/direction-b/stage-a-*.png`) and said "Yes, start
props"; the room's look questions (how dark, how many lanterns cast shadows, the lantern glass, the plaster colour)
are still open. He has not seen the dressed room: its pictures are `docs/art/review/direction-b/slice-*.png`. He has
not played either. The calls are listed with their costs in
`docs/superpowers/plans/2026-11-26-art-direction-b-rulings.md`.

## The look in one line

Warm, worn and a little dark; a cartoon pirate world. Low-poly, never boxy. Still silly. (Agent's wording.)

## Rules

| Thing | Rule |
|---|---|
| Shape | Facets are fine. Every edge is bevelled. Curved things are curved. Wood is separate planks or staves with gaps, each a little different in width, length and tilt. A few modelled chips. Nothing perfectly square. |
| Surface | Painted base-colour textures are allowed on props and the room. One colour texture per material, drawn rough (roughness 0.9) and non-metallic. No normal maps, no metal or gloss maps. Crevice darkening and per-plank tint live in vertex colours, multiplied with the texture. |
| Colour | Dark warm timber, stained and scuffed. Colour comes from the things in the room: bottles, cloth, brass, the crew. |
| Characters | Since the characters slice the sailor (`sailor_b`) and the Nibbler (`nibbler`) are taken in from Tripo with painted textures and cut by script into rigid parts (contracts below). A player's colour is one of eight copies of the sailor's texture, its red paint tinted to the crew colour (`Resources/Models/sailor_b_crew_<0-7>.jpg`). |
| Hats, the knife handle | Unchanged in method: they stay on the palette (`tools/blender/sf_kit/palette.py`), so a hat's crew colour is still a UV swap from `crew_0` (palette index 34) to `crew_0 + colour` (`Game/PaletteSwap.cs`). The palette is append-only. The hats are drawn 1.25 times their built size on the new head; a hat pass is later. |
| Learned colours | Unchanged: tape silver, paste cream, bung red, bucket green, Nibbler purple, crate tan. A textured prop keeps its learned colour as its main colour. |
| Light at sea | Unchanged: warm sun, cool sky, soft shadows, gentle tonemapping. Fill at sea: sky (0.60, 0.72, 0.90), equator (0.52, 0.58, 0.62), ground (0.34, 0.31, 0.28). |
| Light in the tavern | A tavern at night, lit by its lanterns, with shadows. Fill (`SceneLook.Ambient(true)`, trilight): sky (0.48, 0.33, 0.21), equator (0.39, 0.27, 0.18), ground (0.21, 0.15, 0.105). Eight lanterns (`TavernBuilder`, art look): point lights, colour (1, 0.8, 0.6), intensity 7.5, range 8 m, all eight casting soft shadows (URP fits them at 256 px a cube face, so the shadows are soft and blurry). Environment reflections are off ashore in the art look (`reflectionIntensity` 0, back to 1 at sea). The lantern glass is drawn unlit so it glows. No candles yet. The renderer is URP Forward+, so every lantern lights the room shell. |
| Lights in grey box | With `-greybox` the lanterns keep the light the room had before art direction B: colour (1, 0.87, 0.68), intensity 1.6, range 7 m, no shadows (`TavernBuilder` `GreyLamp*`); the count and positions are the same eight. Grey box keeps the M1 flat ambient (0.45, 0.50, 0.58) ashore and at sea. The first Stage A build used the art numbers in grey box too, which made the untoned grey-box room saturated orange with a near-clipped floor; the final review caught it. `tavern-room`'s `greyboxRoomIsReadable` reads the grey-box floor and far wall. |
| Triangles | A prop up to 3,000; a centrepiece up to 4,000; the room shell up to 12,000. The whole tavern as placed: aim under 150,000. |
| Texture size | 1024 px at most per texture, JPEG (PNG accepted; a taken-in model's image is saved as JPEG). Scripted models share six textures; a taken-in model has one texture of its own. |
| Grey box (`-greybox`) | Unchanged, and must stay so: primitives, M1 sea, sky and light, no post-processing, and nothing textured loaded. |
| Far things | Unchanged: clouds are drawn unlit, shading painted on by which way each face points. |
| Text | `Mats/BoardText` (shader `Shipfaced/BoardText`) draws the notice board's clock with the font's texture, depth-tested. It is for text only, never a model. |

## Triangle budgets

New budgets (agents' calls, design section 3) with what is built. Counts are from `tools/blender/models.json`.

| Kind | Budget | Built |
|---|---|---|
| Room shell (`tavern_shell`, textured) | 12,000 | 11,207 |
| Bar counter and shelves (`tavern_counter`, textured) | 3,000 (prop) | 2,957 (43 to spare) |
| Prop, scripted or taken in | 3,000 | Stage B's thirteen, taken in from Tripo (below) |
| Centrepiece | 4,000 | none yet |
| The tavern as placed | aim under 150,000 | 86,040 drawn under the room in the art look, of them the dressing 67,536 (`tavern-room`'s log line, the final fix wave's run). Sailors, the HUD and knives in the board are not counted |

Taken-in props as built (Stage B). Each arrived from Tripo at 2,652 to 2,982 triangles (face limit 3,000). Six
(the chest, both barrels, the crate, the table and the rope) arrived under their 3,000 budget and were not reduced;
the intake reduced the stools, tankards and bottles to their budgets. Budgets for the smaller props are agents' calls, lower than the prop ceiling.

| Prop | Budget | Built |
|---|---|---|
| chest (0.9 x 0.65 x 0.7 m) | 3,000 | 2,752 |
| barrel A, barrel B (0.62 x 0.62 x 0.9 m) | 3,000 | 2,918; 2,858 (barrel B not placed: two barrel A's stand in the corner past the counter's end) |
| crate (0.6 m) | 3,000 | 2,748 |
| round table (1.3 x 1.3 x 0.75 m) | 3,000 | 2,924 |
| rope coil (0.5 x 0.5 x 0.18 m) | 3,000 (lower budgets shrank it past the 2 percent limit) | 2,982 |
| stool A, stool B (0.38 x 0.38 x 0.48 m) | 1,500 | 1,470 each |
| tankard A (0.12 x 0.16 x 0.16 m), tankard B (0.165 x 0.2 x 0.16 m) | 800 | 784 each |
| bottle A, bottle C (0.09 x 0.09 x 0.30 m), bottle B (0.135 x 0.135 x 0.24 m) | 800 | 784 each |
| All thirteen, one of each | | 24,042 |

Characters as built (characters slice, taken in from Tripo, textured, cut into rigid parts). The plan's 6,000 and
3,000 were guesses; the bodies are not reduced, because reducing a Tripo body drew zigzags across the painted stripes
and turned limbs into prisms. The rest of each budget is cut caps, eye balls and pupils.

| Character | Budget | Built |
|---|---|---|
| Sailor (`sailor_b`; 1.7 m, 1.10 m across the mitts as posed) | 14,700 | 14,664: the body as it arrived, 9,894; eye balls and pupils 1,776 (two 24 by 12 balls at 528 and two 20 by 10 at 360, the intake README's counts); the rest, about 3,000, is cut caps and faces split by the cuts (subtraction, not counted) |
| Nibbler (`nibbler`; 0.5 m) | 7,500 | 7,366 (body 5,768, arms 282 and 360, eyes 358 each, pupils 120 each) |

Eight sailors and four Nibblers in view are about 149,000 triangles (`tavern-room`'s full-crew log line).

Models from before direction B, still on the palette and their old budgets until they are redone:

| Kind | Budget | Built |
|---|---|---|
| Small prop | 100 to 600 | bucket 168 |
| Crate | 900 | 516 |
| Scuttler (the old scripted bean, `assets/scuttler.py`) | 1,500 | variant a 1,244; left the build in the characters slice, replaced by the taken-in Nibbler (its approval record stays in `reviews.json` as history) |
| Cloud | 1,200 | 544 to 562 |
| Sailor (the old scripted sailor, `assets/sailor.py`) | 2,000 | variant a 1,892; left the build in the characters slice, replaced by `sailor_b` |
| Hat | 300 | bandana 264, tricorn 208, cap 296, pot 216, bucket 300 |
| Lantern | 250 | 140 |
| Notice board | 400 | 372 |
| Knife | 120 | 56 |
| Chest, table, barrel (old, palette) | 700; 300 each | 216, 140, 180; left the build in Stage B (the chest was replaced by the taken-in one) |

## The two ways of making a model

**1. Scripted in Blender with the six shared textures.** For the room shell, the bar counter and shelves, and
anything that must fit an exact game size. A Python builder in `tools/blender/assets/` uses
`sf_kit.timber.TexturedModel` (bevelled planks, staves and boxes with seeded variation, grain along each plank,
crevice darkening in vertex colours). The textures are `timber_dark`, `timber_light`, `plaster`, `paint_green`,
`iron` and `brass` in `tools/blender/textures/` (how each was made, and the two that were toned down, is in that
folder's README). `pwsh tools/art.ps1 build` validates, exports, saves the `.blend` and renders the sheet. How-to:
`docs/art/blender-processes.md`.

**2. Taken in from Tripo** (picture to 3D on Joel's account), for loose props and clutter: chest, barrels, crate,
stools, tables, tankards, bottles, rope. A concept picture per prop, Joel's keep or redo on a sheet, Tripo
image-to-3D (at most 3,000 faces, texture on, PBR off), then `pwsh tools/art.ps1 intake`, which turns it to face the
game's front, puts the base centre at the origin, scales it to the game height, stretches width and depth if each is
within 15 percent (refuses otherwise), reduces it to its budget, shrinks its image to 1024 px and writes a sheet with
front, side, back and three-quarter views. The spec format and every refusal are in `tools/blender/intake/README.md`.
Registration refuses a taken-in model until Joel's licence facts are in `tools/blender/intake_licences.json`. Stage B
took in thirteen props this way, all at "review" and none registered; what the first real intake taught is in
`docs/art/blender-processes.md`.

## Contracts with the game

- **A model hangs under a code-built body.** The body keeps its name, scale, collider and rigidbody
  (`Game/ArtLibrary.cs`). A model is made at its body's game size; it never changes the size players collide with.
  The front of a model is -Y in Blender, which is +Z in Unity.
- **Textured models keep their own materials.** `ArtLibrary.Attach(..., ownMaterials: true)` keeps the glTFast
  material (texture times vertex colour). Without it, a model is put on the palette, which is right only for palette
  models.
- **Grey box loads nothing textured.** With `-greybox` the primitives show, and no renderer under the tavern wears an
  art-only material (checked by `noTexturedModelInGreybox`). The window panes keep `Mats/Sky` in grey box.
- **A room model is closed from inside.** Every gap between boards has a near-black backing behind it, and parts seen
  from inside are built with culling off, so the sky never shows through (checked in the game by
  `shellShowsNoBackground` from six camera spots).
- **Same bytes every build.** Building the same textured model, or taking in the same file, gives the same GLB bytes
  in a fresh Blender (selftest cases `tex_repeatable` and `intake_repeatable`). The media library ties a model's
  approval to its GLB's hash, so a model whose bytes drift loses Joel's approval. Two older palette models
  (`hat_bandana`, `hat_cap`) still drift on every build; that is known and not fixed. (`scuttler` and `sailor` drifted
  too; both left the build in the characters slice.)
- **Character parts and sockets** (characters slice; read from `tools/blender/intake/sailor_b.json` and
  `nibbler.json`, `Game/Sailors.cs` and `Game/Nibbler.cs`). Each part is rigid, its origin is its joint (or its
  centre), and its rest pose is baked into its vertices: the game sets part rotations outright. The model's origin is
  the capsule's centre.
  - **Sailor** (`sailor_b`), all required, any missing and the game draws the grey-box capsule: `Body`, `HatSocket`,
    `ArmL`, `ArmR`, `ForearmL`, `ForearmR`, `HandR`, `FootL`, `FootR`, `EyeL`, `EyeR`, `PupilL`, `PupilR`. `HatSocket`
    and `HandR` are empties: `HatSocket` on the crown, 0.771 m above the origin (the kit computes it from the head's
    shape and `hat_room`; the figure is from Task 2's report, and the body has not changed since); `HandR` in the right mitt, child of
    `ForearmR`. Two more empties, `ProbeCrew` (top of the head) and `ProbeKept` (the belly's front), are read by scenarios only.
    Feet on z = -0.85. Cuts: shoulders at x = ±0.32, elbows at ±0.48, ankles 0.235 m above the feet.
  - **Nibbler** (`nibbler`): `Body`, `EyeL`, `EyeR`, `PupilL`, `PupilR`, `ArmL`, `ArmR`. No `Jaw` (tried once,
    rejected; the game's jaw is optional). Pupils required. Arms required by the intake (`ArmL` and `ArmR` are in
    `nibbler.json`'s `requires`), optional in the game (`Nibbler.cs` looks them up and copes without). Feet 0.25 m below the origin. Its painted
    eyes are covered by the kit's `eyes.cover`.
  - `L` parts are on the character's own right (Blender -x, with the front at Blender -y). Each pupil rests 0.72 of its
    eye's radius in front of the eye's centre, as the game's pupil motion expects.
  - **Hats.** Every hat encloses `hats.ROOM` (radius 0.19 m, height 0.22 m) at its built size and is drawn at
    `Sailors.HatScale` 1.25 under `HatSocket`, so it encloses the sailor's `hat_room` (radius 0.2375 m, height
    0.275 m). Change the scale and `hat_room` together. At 1.25 the hats sit on the crown, not down at the brows as in
    the target picture.
  - **Crew textures.** `Resources/Models/sailor_b_crew_<colour>.jpg`, eight 1024 px JPEGs written by the intake's crew
    step (`sf_kit/crew_tint.py`) from the sailor's own image. Only red paint is tinted; the texels under the eye white
    and the pupil are checked unchanged in all eight. Each sailor's materials are copies drawing its crew's texture
    (`Sailors.CrewMaterial`); the hats still take the colour by the palette swap.
  - Both models are attached with `ownMaterials: true`.

## Open choices for Joel

1. **Is this the slice.** Judge `docs/art/review/direction-b/slice-*.png` (before, stage A, now, concept B) and the
   build. On the Stage A pictures Joel said "Yes, start props"; the room's look questions (how dark, how many
   lanterns cast shadows, the lantern glass, the plaster colour) are still open, and the dressed bar end has not been
   judged.
2. **Darker or not, and how many lanterns cast shadows.** See the rulings document.
3. **Licences**: the Higgsfield terms (they cover the six shared textures) and the Tripo terms. `TODO(joel):`
4. **The new characters**, and approval of every model at "review" (none of the tavern's new models, nor `sailor_b`,
   `nibbler` or the hats, is approved). The old sailor variants are no longer a choice: that model left the build.

The calls made for the style slice, tavern stage 1, this slice and the characters slice are in
`docs/superpowers/plans/`: `2026-11-24-art-slice-rulings.md`, `2026-11-25-tavern-stage-1-rulings.md`,
`2026-11-26-art-direction-b-rulings.md`, `2026-11-27-characters-b-rulings.md`.
