# Characters in art direction B: the Nibbler and the new sailor

Status: written by the agent, 2026-11-27, from Joel's picks; not yet read by him. Joel's picks are quoted; everything else is a call for him to reverse.

## Why

The tavern and its props are in the new painted look. The two things players look at most, each other and the
creature, are still the old flat-colour sausage and bean. Joel, 2026-11-27: "make sure that the new models have made
it in. that chipmunk model for the Scuttler and then rename it to Nibbler, and then make sure that those new player
models are in ... we want this to feel and give the right vibe of friendslop, but with a little more polish,
something a little more fun."

## What Joel decided (question box, 2026-11-27)

- Creature: mockup **B, balanced** (the target picture: cheek pouches, seven-spike crest, paddle tail, barnacles).
- Its name is **Nibbler**.
- Sailor: mockup **B, Bobblehead, a bit wider** (biggest head, short legs, dark brows).
- How made: **Tripo body, scripted moving parts**. Up to 100 Tripo credits by the reference rule and up to 6
  Higgsfield credits. Fall back to script only if the first try fails.
- Earlier, standing: "commit to the color thing, axe this weird fleshy bit. the golf ball heads are fine, they just
  need to be consistent" (so: head, hands and jersey all in the crew colour; no nose, no skin); "darker but
  cartoon-y"; "not blocky".

## Goals

1. In an art build, every sailor is the new sailor and every creature is the new Nibbler, in the painted look of the
   Tripo props, moving exactly as today (pupils, arms, pointing arm, jaw, squash and stretch, hats, eight colours).
2. The word a person reads is Nibbler everywhere: on screen, in living documents, in code and file names.
3. Grey box is unchanged: capsules and primitives, no textured model loads.

## Not goals

- No skeleton, no skinned mesh, no animation clips. Parts stay rigid and moved by code (style rule since the slice).
- No new behaviour for the creature or the player. No change to colliders, speeds, reach, eye height or network messages'
  meaning.
- The hats are not repainted here. They stay the old flat-colour models, refitted to the new head. A hat pass is later.
- Nothing is approved or registered by an agent. Both models end at "review".

## What would make this a failure even if it works

- Characters that look pasted in from another game beside the props (flat parts on a painted body, visible seams
  where parts were cut, grey or black caps at the cuts).
- Eight crew colours that cannot be told apart at a glance, or a "red" sailor in every colour slot.
- The Nibbler losing its comedy beats (pupils that do not move; no wind-up flail).
- The approved old model being changed or deleted without Joel knowing.

## What the code needs (read 2026-11-27; re-check before building)

**Creature** (`Game/Scuttler.cs`, `Game/ArtLibrary.cs`, `Game/Scenarios/ArtScenarios.cs`)
- Model name looked up: `"scuttler"`. Parts by name at any depth: `PupilL`, `PupilR` required (missing: model destroyed,
  primitives used); `Jaw`, `ArmL`, `ArmR` optional (null-checked; they just do not move).
- Pupils: `localPosition = rest + jiggle * pupilUnit`; rest must be 0.72 of the eye radius in front of the eye centre
  (`PupilRest` magnitude 0.36 in eye-radius-0.5 units). Jaw: `Euler(open,0,0)`, hinge at the part origin. Arms:
  `Euler(±swing,0,0)`, shoulder at the part origin.
- Capsule: radius 0.13, height 0.5, origin at the capsule centre. `art-slice` keys: feet 0.21 to 0.27 below the origin,
  head top 0.17 to 0.29 above it, eyes 0.05 to 0.25 forward. Model faces its local forward.
- It is attached with the single Palette material today; a textured model needs `ownMaterials: true`.
- Approval: `tools/blender/reviews.json` holds Joel's approval of `scuttler` tied to the GLB's hash. Any change to
  `scuttler.glb` voids it.

**Sailor** (`Game/Sailors.cs`, `Game/PaletteSwap.cs`, `tools/blender/assets/sailor.py`, `hats.py`)
- Parts, all required (any missing: model destroyed, capsule used): `Body`, `HatSocket`, `ArmL`, `ArmR`, `ForearmL`,
  `ForearmR`, `HandR`, `FootL`, `FootR`, `EyeL`, `EyeR`, `PupilL`, `PupilR`. Each part's origin is its joint. `HatSocket`
  is an empty on top of the head; `HandR` an empty in the right hand. The right arm turns so `HandR` points at what is
  held (`armPointsAtHeldThing`, under 25 degrees).
- Size: the player is a capsule 1.7 tall, radius 0.3, centre 0.85 above the feet; the model's origin is the capsule
  centre, feet at -0.85. Camera eye 1.6. `ArmLength = 0.5`.
- Colours: today every part painted `crew_0` has its UVs moved to `crew_n` (`PaletteSwap.Recoloured`, applied to every
  mesh). Eight colours: d7261e, 2463eb, ffe033, 6ad14a, ff8c1a, ff4f9e, 7fe8f5, 1c2c78. Key `eightCrewSwatchesDiffer`.
- Hats: six (`null`, bandana, tricorn, cap, pot, bucket), palette models attached at `HatSocket`, sized for the old head.
- No first-person body: the local sailor shows only at the looks chest.
- Not approved: neither the sailor nor any hat has a record in `reviews.json`.

## Approaches considered

1. **One Tripo model per character in a T-pose, cut into rigid parts by script (chosen).** The picture shows arms
   straight out with a gap under them, so plane cuts at the shoulder, elbow and ankle give clean parts that keep the
   body's own paint. Eyes are scripted spheres and pupils laid over the painted eyes, because pupils must move. Cost: one
   generation each. Risk: caps at the cuts, and a jaw is hard to cut.
2. Tripo body with scripted flat-colour arms, feet and jaw. Simpler cuts, but flat parts on a painted body is the
   "pasted in" failure above.
3. Tripo's own part segmentation (40 credits each by the reference rule) or auto-rig with a skinned mesh. Either spends
   more, and rigging changes how the game moves characters. Not now.
4. Script only, smoothed. No spend; plainer than the props. This is the fallback if 1 fails for a character.

## Design

**Pictures and models (done by the controller, 2026-11-27).** Front and back pictures of the sailor and front, back and
side pictures of the Nibbler, drawn from Joel's target picture with arms out, are in
`Q:\PFS-Media\source\characters\shipfaced_sailor\ref\` and `Q:\PFS-Media\source\creatures\shipfaced_nibbler\ref\`.
Tripo: multi-view, HD v3.1, 2K texture, PBR off; face limit 10,000 (sailor) and 6,000 (Nibbler); keys
`shipfaced-sailor-b-v1`, `shipfaced-nibbler-v1`. GLBs land in `Q:\PFS-Media\source\_intake\shipfaced_characters\`.

**A kit step that cuts a taken-in model into rigid parts.** New module in `tools/blender/sf_kit/` (not named utils or
helpers), driven by a `parts` section in the model's intake spec: for each part a name, the region it is cut from (a
plane or a box in the sized model's frame), its joint (the part's origin), its parent, and its rest pose (arms hang
down in the game; they are drawn straight out). Cut holes are capped, and a cap takes the colour beside the cut, never
grey, black or magenta. Scripted additions (eye whites, pupils, empties) are placed from numbers in the same spec.
Everything else the intake already does still applies: size, reduce to budget, byte-identical re-runs, review sheet.
The art selftest gains cases that prove each new rule can fail (a missing part, a part with no faces, an origin off
its joint, an uncapped hole, a rest pose that leaves the arm straight out).

**Sailor.** Parts as listed above; forearms carry the mitts; feet are the boots, cut at the ankle. Size: the whole
character scaled so feet-to-crown is 1.7. The ball head is wider than the capsule (about 0.72 against 0.6); it may
overhang the collider by up to 0.07 m a side. Budget 6,000 triangles (was 2,000): eight sailors is 48,000.
"A bit wider": if the body reads narrower than the target picture once in the game, widen it in the spec (x and y
scale on `Body` below the neck), not by regenerating.

**Eight crew colours.** The body's paint is a texture, so the swatch swap cannot colour it. A script makes eight
copies of the body texture, remapping only the crew-red pixels (head, jersey stripes, sleeves, mitts) to each crew
colour and leaving cream, brown, brass, white and black alone. They are saved at 1024 px beside the model. In the game
each sailor's body material draws its crew's texture; `PaletteSwap` runs only on palette meshes (hats). A check reads
rendered pixels on each of the eight sailors and requires eight distinct colours, each near its crew colour.

**Hats.** One scale and one socket height chosen on renders so each of the five hats sits on the ball head without the
head poking through (start at 1.25 times; the target picture's tricorn is a little wider than the head). The hats stay
flat-colour.

**Nibbler.** New model key `nibbler` (library id `shipfaced.creature.nibbler`, folder `creatures/shipfaced_nibbler`).
Scaled so feet-to-head fits the keys above; arms and tail may reach past the capsule. Parts: `Body`, `EyeL`, `EyeR`,
`PupilL`, `PupilR`, `ArmL`, `ArmR`; `Jaw` if a clean cut can be made, otherwise left out and said so (the code allows
it). Arms rest forward and down, as hands at the chest. Budget 3,000 triangles (was 1,500). Attached with its own
materials. The grey-box creature is unchanged.

**The old model.** `scuttler.glb`, its script and its approval record are not touched until the Nibbler is in the game
and passing. Then the old model leaves the build in its own commit, like the scripted chest did; its approval record
stays in `reviews.json` as history unless registration objects, in which case the builder reports rather than edits it.

**The rename.** Its own commits, after the model swap. Player-facing: `Copy.CrewLine` becomes "Nibblers aboard"
(`TODO(joel):` the plural is the agent's). Code: the eight types, six files, members, the three scenario names and four
table rows, two message types, the material, palette swatches still used. Living documents: `CLAUDE.md`, the design
(`2026-11-22-shipfaced-design.md`), the tavern design, the style sheet, the Blender processes. Left as written: dated
plans and rulings (they are records), `docs/playtests/m1-protocol.md` and the M1 playtest zip (that build still says
Scuttler).

## Left to the builder

Cut positions, cap method, eye sizes, the hat scale, the texture remap's thresholds, where the eight textures live and
how the material is told which to draw. Each with a render or a reading in the report.

## Checks

- `art-slice`: the creature keys, re-pointed at `nibbler`; the model loads unless grey box; parts present.
- Tavern and looks scenarios: all thirteen sailor parts found; `armPointsAtHeldThing`; hats sit on the socket; eight
  colours differ on screen; no renderer on a sailor or Nibbler wears the error shader or the Palette where paint is
  meant.
- Both looks: `all` and `all -Greybox`, 34 rows each, and the EditMode tests.
- Every new key shown failing under a deliberate break.

## Not known

- Whether Tripo's models cut cleanly. Not known until they are opened.
- Licence facts for Tripo and Higgsfield output: Joel's, still not given. Nothing here can be registered or approved
  to ship until they are.
- Whether the bigger head reads well with the camera at 1.6 m and other players' eyes at about 1.4 m. A person has to
  look.

## Amendments from planning (2026-11-27, the agent's; each is a call for Joel to reverse)

Writing the plan showed these points of the design could not work as first written. The plan
(`docs/superpowers/plans/2026-11-27-characters-b.md`) is built on the amended versions.

1. The new sailor's model is named `sailor_b` (library id `shipfaced.character.sailor.b`), not `sailor`: the intake
   refuses a scripted model's name, and overwriting `sailor.glb` would leave the game drawing it wrongly between tasks.
   The old sailor leaves the build in its own commit after the new one passes. It was never approved.
2. The Nibbler's library id is set by a new optional `library_id` field in the spec; the intake's default would give
   `shipfaced.nibbler`.
3. A part's rest pose is baked into its vertices, not stored as a rotation: the validator rejects rotations and the
   game sets part rotations outright.
4. The spec carries two sizes (as drawn, arms out; and as posed) and a body budget, so the eyes and caps fit inside the
   real budget.
5. Eye whites, pupils and cut caps are painted with single texels of the model's own texture, so there is one material
   and the whites match the paint. This leans on the crew tint leaving white and black alone.
6. A cut can be limited to a box (`within`), because a plane at the sailor's shoulder also passes through the big head.
7. The Nibbler's eye balls can be clipped by a brow plane (`lid`), so the scowl survives.
8. `Sailors.ColourOf` is redefined as the crew of the texture the body draws; other checks depend on it.
9. Hats at 1.25 times sit on the top of the ball head, not down at the brows as in the target picture. A scale that
   reached the brows would make the tricorn about 1.4 m wide. `TODO(joel):` say if small hats on a big head is wrong.
10. The Nibbler is 0.50 m tall, not 0.52: with its 3 percent breathing it would otherwise pass the head-height limit.
11. The eight crew textures are `Resources/Models/sailor_b_crew_<n>.jpg`; colour 0 is remapped like the others.
12. The old `scuttler*` palette swatches, `scuttler.py` and the approval record stay as the approved model's history.
