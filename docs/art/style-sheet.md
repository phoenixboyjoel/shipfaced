# Shipfaced style sheet (v0, style slice)

Status: a proposal built by an agent for the owner to judge. Nothing here is final until Joel says so.
The pictures to judge it by are in `docs/art/review/`.

## The look in one line

Bright daylight, chunky low-poly, flat colours, googly eyes. Sunny slapstick, not spooky.

## Where it comes from

- **Design doc 9.5:** "Chunky low-poly, flat colors, googly eyes, bean-shaped sailors with floppy arms."
- **How to Fish** (five store-page images looked at on 2026-11-24, game not played): faceted trees, rocks, sand
  and creatures; smooth simple people with big white eyes; one flat colour per surface; soft shadows; gradient sky;
  faceted water with a white foam edge.
- **R.E.P.O.** (from the agent's memory, not checked this session; the game is installed on `D:`): characters are
  rigid parts moved by code, the eyes track, the head hinges open when the player talks.

Shipfaced borrows the family resemblance only. No character, prop or layout is copied from either game.

## Rules

| Thing | Rule |
|---|---|
| World and props | Flat-shaded facets. Thick, chunky proportions. Boxy pieces are turned a degree or so, so nothing is perfectly square; turned shapes (the bucket) and smooth balls are left true. |
| Characters | Smooth simple volumes. Separate rigid parts with the pivot at the joint. No skeleton, no skinning, no animation clips: code moves the parts. |
| Eyes | A white ball with a black pupil as its own part, about a quarter of the head's height. The game rattles the pupils. |
| Colour | One palette, one texture (`tools/blender/sf_kit/palette.py`). A face is one swatch. Two materials use it: lit for everything near, unlit for the clouds. No other textures, no normal maps. One exception: `Mats/BoardText` (shader `Shipfaced/BoardText`) draws the notice board's clock digits with the font's texture, depth-tested so a sailor in front hides them. It is the only material outside this rule and is for text only, never for a model. |
| Learned colours | Players already know these from the grey box, so they stay: tape silver, paste cream, bung red, bucket green, Scuttler purple, crate tan. |
| Light | Warm sun, cool sky light, soft shadows, gentle tonemapping. No pixel filter. |
| Light indoors (the tavern) | Warm and bright, not a dim pub. The roof keeps the sun out, so a warm fill does most of the work and four lanterns add to it. Fill (trilight, `SceneLook.Ambient(true)`): sky (0.92, 0.87, 0.78), equator (0.84, 0.79, 0.71), ground (0.58, 0.52, 0.46). Lanterns (`TavernBuilder`): point lights, colour (1, 0.87, 0.68), intensity 1.6, range 7 m, no shadows. At sea the fill is sky (0.60, 0.72, 0.90), equator (0.52, 0.58, 0.62), ground (0.34, 0.31, 0.28). With `-greybox` it is the M1 flat ambient (0.45, 0.50, 0.58) everywhere. |
| Crew colours | Eight swatches, `crew_0` to `crew_7` (palette indexes 34 to 41): red, blue, yellow, green, orange, pink, pale cyan, navy. Only the sailor, the hats and the knife handle are painted with them, always in `crew_0`; a player's colour is a UV swap from `crew_0` to `crew_0 + colour` at run time (`Game/PaletteSwap.cs`). The game holds 34 as a constant, so the palette is append-only from here: new swatches go after the last one. |
| Sea | Faceted and sun-lit. Foam is small flecks: lapping at the hull, churn behind the stern, a V-shaped wake under way. All of it is shading on a flat plane, because the flat plane is what the rules use. |
| Far things | Clouds are drawn unlit; their shading is painted on by which way each face points. |

## Triangle budgets

| Kind | Budget | Built so far |
|---|---|---|
| Small prop | 100 to 600 | bucket 168 |
| Scuttler | 1,500 | variant a 1,244, b 540, c 624 |
| Crate | 900 | 516 |
| Cloud | 1,200 | 544 to 562 |
| Sailor | 2,000 | variant a 1,892 (in the game), b 1,956, c 1,964 |
| Hat | 300 | bandana 264, tricorn 208, cap 296, pot 216, bucket 300 |
| Tavern shell | 3,000 | 1,412 |
| Tavern counter | 1,600 | 872 |
| Tavern table, barrel | 300 each | table 140, barrel 180 |
| Lantern | 250 | 140 |
| Notice board | 400 | 372 |
| Knife | 120 | 56 |
| Chest | 700 | 216 |
| Tavern as placed | none set | 4,572 with the room's 3 tables, 4 barrels and 4 lanterns, plus 56 per knife in the poster |
| Dinghy | 4,000 | not built |
| Island | 3,000 | not built |

Counts are from `tools/blender/models.json` and the build output; the sailor variants b and c from Task 4's build
log, since only the picked variant is written to the manifest.

## Contracts with the game

A model never replaces a body. It hangs under the grey-box object, which keeps its name, scale, collider and
rigidbody (`Game/ArtLibrary.cs`). So:

- A prop is modelled to fit inside its collider, as close to its size as the shape allows, centred on the origin.
- The front of a model is -Y in Blender, which is +Z in Unity.
- A character's parts carry exact names the game looks up. The Scuttler's are `Body`, `EyeL`, `EyeR`, `PupilL`,
  `PupilR`, `Jaw`, `ArmL`, `ArmR`. The sailor's are `Body`, `EyeL`, `EyeR`, `PupilL`, `PupilR`, `Jaw`, `ArmL`, `ArmR`,
  `ForearmL`, `ForearmR`, `FootL`, `FootR`, plus two empties, `HatSocket` and `HandR`. As on the Scuttler, `L` parts are
  on the character's own right.
- **Hat socket.** `HatSocket` (a child of `Body`) is where a hat's underside goes, not the top of the head: about
  0.18 m below the crown on variant a (0.665 m up the body against a crown at 0.845 m), so a hat is worn down over the
  head. Each variant's socket height is computed from its head so that the head above it fits inside `hats.ROOM`
  (radius 0.19 m, height 0.22 m). Every hat is built with its underside centre at the origin on z = 0 and must enclose
  `ROOM`. Hats are cosmetic: they stand above the capsule and have no collider. The plan's hat size is 0.5 x 0.5 x
  0.4 m; the tricorn (0.84 x 0.67 m) and the bandana (0.6 m wide) are allowed more, so the tricorn is wider than the
  0.6 m capsule.
- Starting the game with `-greybox` draws the primitives with the M1 sea, sky and light, and no post-processing.
  It is not pixel-identical to the M1 build: soft shadows and edge smoothing are project-wide and stay on.

The calls the agent made while building this are in `docs/superpowers/plans/2026-11-24-art-slice-rulings.md`. The
calls made for the tavern, the sailor and the hats are in `docs/superpowers/plans/2026-11-25-tavern-stage-1-rulings.md`.

## Open choices for Joel

1. **Which Scuttler.** Decided by Joel on 2026-11-24: variant a, the bean. Variants b (gremlin) and c (stalk-eyed
   crab) stay in the script and on `docs/art/review/scuttler_variants.png` for reference; the game does not use them.
2. **Is this the look.** Compare `before-*.png` with `after-*.png` in `docs/art/review/`. The "before" pictures
   were taken with `-greybox` on this branch, so their shadows are a little softer than the playtest build's.
3. **Licence for scripted models.** Decided by Joel on 2026-11-24: `LicenseRef-PFS-Proprietary`. The six models
   are registered in the media library at status "review".
4. **The human pass.** Decided by Joel on 2026-11-24: he reviews each model himself, and that review is the
   pass the library asks for before an AI-generated asset is "released". He approved all six models of the slice
   that day ("Approve all six"); they are recorded in `tools/blender/reviews.json`. To approve a new or changed one:
   look at the model's sheet in `docs/art/review/` and in the game, then
   `pwsh tools/art.ps1 approve -Only crate,bucket -Note 'what you thought'` (or tell the agent which ones).
   Changing a model afterwards puts it back to "review".
5. **Which sailor.** Open. Three variants are on `docs/art/review/sailor_variants.png`; the game uses variant a
   until Joel picks. The sailor, the five hats and the eight tavern models are all at "review", not approved.
6. **The board's clock material** (`Mats/BoardText`, above). Open: keep it, build the digits from palette blocks, or
   drop the clock from the board.
