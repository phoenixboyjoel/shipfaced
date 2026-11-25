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
| Colour | One palette, one texture (`tools/blender/sf_kit/palette.py`). A face is one swatch. Two materials use it: lit for everything near, unlit for the clouds. No other textures, no normal maps. |
| Learned colours | Players already know these from the grey box, so they stay: tape silver, paste cream, bung red, bucket green, Scuttler purple, crate tan. |
| Light | Warm sun, cool sky light, soft shadows, gentle tonemapping. No pixel filter. |
| Sea | Faceted and sun-lit. Foam is small flecks: lapping at the hull, churn behind the stern, a V-shaped wake under way. All of it is shading on a flat plane, because the flat plane is what the rules use. |
| Far things | Clouds are drawn unlit; their shading is painted on by which way each face points. |

## Triangle budgets

| Kind | Budget | Built so far |
|---|---|---|
| Small prop | 100 to 600 | bucket 168 |
| Scuttler | 1,500 | variant a 1,244, b 540, c 624 |
| Crate | 900 | 516 |
| Cloud | 1,200 | 544 to 562 |
| Sailor | 2,000 | not built |
| Dinghy | 4,000 | not built |
| Island | 3,000 | not built |

## Contracts with the game

A model never replaces a body. It hangs under the grey-box object, which keeps its name, scale, collider and
rigidbody (`Game/ArtLibrary.cs`). So:

- A prop is modelled to fit inside its collider, as close to its size as the shape allows, centred on the origin.
- The front of a model is -Y in Blender, which is +Z in Unity.
- A character's parts carry exact names the game looks up. The Scuttler's are `Body`, `EyeL`, `EyeR`, `PupilL`,
  `PupilR`, `Jaw`, `ArmL`, `ArmR`.
- Starting the game with `-greybox` draws the primitives with the M1 sea, sky and light, and no post-processing.
  It is not pixel-identical to the M1 build: soft shadows and edge smoothing are project-wide and stay on.

The calls the agent made while building this are in `docs/superpowers/plans/2026-11-24-art-slice-rulings.md`.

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
