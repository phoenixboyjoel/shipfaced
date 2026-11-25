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
| World and props | Flat-shaded facets. Thick, chunky proportions. Never perfectly square: each piece is turned a degree or two. |
| Characters | Smooth simple volumes. Separate rigid parts with the pivot at the joint. No skeleton, no skinning, no animation clips: code moves the parts. |
| Eyes | A white ball with a black pupil as its own part, about a quarter of the head's height. The game rattles the pupils. |
| Colour | One palette, one texture, one material (`tools/blender/sf_kit/palette.py`). A face is one swatch. No other textures, no normal maps. |
| Learned colours | Players already know these from the grey box, so they stay: tape silver, paste cream, bung red, bucket green, Scuttler purple, crate tan. |
| Light | Warm sun, cool sky light, soft shadows, gentle tonemapping. No pixel filter. |
| Sea | Faceted and sun-lit, foam where it meets the hull, a wake under way. The facets are shading on a flat plane, because the flat plane is what the rules use. |
| Far things | Clouds are drawn unlit; their shading is painted on by which way each face points. |

## Triangle budgets

| Kind | Budget | Built so far |
|---|---|---|
| Small prop | 100 to 600 | crate 204, bucket 168 |
| Scuttler | 1,500 | variant a 1,244, b 540, c 624 |
| Cloud | 700 | 128 to 160 |
| Sailor | 2,000 | not built |
| Dinghy | 4,000 | not built |
| Island | 3,000 | not built |

## Contracts with the game

A model never replaces a body. It hangs under the grey-box object, which keeps its name, scale, collider and
rigidbody (`Game/ArtLibrary.cs`). So:

- A prop is modelled at exactly the size of its collider, centred on the origin.
- The front of a model is -Y in Blender, which is +Z in Unity.
- A character's parts carry exact names the game looks up. The Scuttler's are `Body`, `EyeL`, `EyeR`, `PupilL`,
  `PupilR`, `Jaw`, `ArmL`, `ArmR`.
- Starting the game with `-greybox` draws the primitives and the M1 look instead.

## Open choices for Joel

1. **Which Scuttler.** `docs/art/review/scuttler_variants.png` has three: a (bean, the one in the game now),
   b (gremlin with bat ears and one big eye), c (stalk-eyed crab). Pick one, mix them, or reject all three.
2. **Is this the look.** Compare `before-*.png` with `after-*.png` in `docs/art/review/`.
3. **Licence for scripted models.** The media library needs a licence id on every registered asset, and that is
   the owner's call. Until then the `.blend` files wait in `Q:\PFS-Media\source\_intake\shipfaced_art` and nothing is
   registered.
