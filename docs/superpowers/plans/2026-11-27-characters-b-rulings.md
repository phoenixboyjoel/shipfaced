# Characters in art direction B: decisions made on Joel's behalf

Written by the agents that built the slice on branch `art/characters-b` (2026-11-27, cut from `art/direction-b`). The
plan they worked from is `2026-11-27-characters-b.md` in this folder; the design is
`docs/superpowers/specs/2026-11-27-characters-b-design.md`, written by an agent from your picks of 2026-11-27
(creature "B, balanced"; sailor "B, Bobblehead, a bit wider"; "Tripo body, scripted moving parts"; the name Nibbler).
You have not read the design; you said "keep going". The branch is not merged and not pushed.

What was built: a new player model, the bobblehead sailor (`sailor_b`), in eight crew colours, and a new deck creature,
the Nibbler (`nibbler`). Both were made with Tripo from pictures drawn from your target picture, then cut by a script
into rigid parts the game already moves. The old scripted sailor and the old scripted Scuttler (the bean) left the
build. Everything a person reads now says Nibbler. The floor check in the tavern was reworked on a measurement of what
the player actually walks through.

**No person has looked at either character in the game, and nobody has played with them.** Every check below is an
automated run on this PC. Wherever the plan was silent, wrong, or could not be followed, an agent made the call. Each
item says what was decided, why, and what it costs if wrong. Where neither the ledger nor a task report gave a cost,
the item says "Cost if wrong: not assessed".

## Look at these first

These are the ones you are most likely to want changed, or that only you can decide.

1. **Walk the build and look at the two characters.** Nothing has been seen by a person. The best single picture of
   everything together is `docs/art/review/characters-b/after-tavern-full-crew.png`: eight sailors (one per colour,
   each in a hat) and four Nibblers in the tavern, from the door.
2. **The Nibbler's eyes are round with the pupils in the middle; your concept glares from under the brow.** This
   follows from a rule in the plan: a pupil must stay under the lid when it swings as far as the game moves it. With
   the pupil resting in the middle, the eye has to be round and tall enough to hold it. Item 14.
   - Cost if you want the glare: one kit change (a resting offset for the pupil and a brow that hides it) and a fresh
     intake of the Nibbler. Part names would not change, so the game code would not.
3. **The heads are big and crowd each other.** The sailor's head is about 0.80 m wide on a 0.6 m body capsule, so it
   overhangs by about 0.10 m a side, and the eyes stand about 0.15 m in front. The mitts reach about 0.25 m past the
   capsule a side. Two sailors 0.6 m apart merge heads by about 0.2 m; a mitt sinks up to 0.25 m into a wall. The full
   crew picture shows heads touching at 0.7 m apart. Items 6 and 7.
   - Cost if wrong: a smaller head undoes the "biggest head" you picked; the body capsule (0.6 m) is fixed by design.
4. **The hats are small on the big head and flat-coloured on a painted sailor.** Hats are the old faceted palette
   models scaled 1.25 times, sitting on top of the crown. Your target picture's tricorn comes down to the brows; a
   scale that reached the brows would make the tricorn about 1.4 m wide. The design left a hat pass for later.
   `TODO(joel):` say if small hats on a big head is wrong. Item 18.
5. **The Nibbler is raspberry in the tavern and pink-violet on deck; the concept is a dustier violet.** The style
   sheet's "learned colours" still says "Nibbler purple", and its swatch is the old bean's violet. Item 21.
6. **Two names and a plural are the agents' words, not yours.** The design's "Driller Scuttler" and "Thief Scuttler"
   are now "Driller Nibbler" and "Thief Nibbler", and the HUD reads "Nibblers aboard" (the plural is the agent's;
   `TODO(joel)` in `Game/Copy.cs`). Item 26.
7. **Licence facts and the word "paid".** No licence facts for Tripo or Higgsfield output are on file, so neither new
   model can be registered or approved to ship. Both intake specs say `made_with.account` "owner's paid Tripo
   account"; the generation log does not say paid. Confirm it, or it is trimmed. Section "Spend and licences".
8. **The arms scissor in the wind-up.** One claw goes forward while the other goes back, about five times a second.
   The old bean did the same (the code swings the two arms opposite ways), so nothing changed, but your concept holds
   the claws together at the chest. The claws also rest by the hips, not the chest. Item 15.
9. **An `AGENTS.md` file appeared at the repo root** on 2026-11-27 at 06:01, a copy of the project's `CLAUDE.md` text.
   No task in this plan made it. It was left alone, untracked and uncommitted. Yours to keep or delete.

## Before, after and the target

Before is the old model at the branch point (`before-*.png`, taken by Task 4 before any change). After is the final
code (`after-*.png`, taken on commit `6a2316b` after the final run). The target is your picture
`docs/art/review/direction-b/concept-characters.jpg` (its bottom half, "TARGET"): it has a front and a three-quarter
view of each character, no side and no back, so those cells say so. The tavern pictures show the HUD; its line with
this PC's network address is covered with a flat patch in every committed picture.

The sailor's "front" is the looks chest's camera, which faces the sailor from a little to one side. Colours are in
the order of `Sim/Looks` (0 red, 1 blue, 2 yellow, 3 green, 4 orange, 5 pink, 6 cyan, 7 navy). In the after colour
pictures the sailor wears no hat; in the after hat pictures it is green.

| View | Before | After | Target |
|---|---|---|---|
| Sailor, front (chest camera) | ![](../../art/review/characters-b/before-chest-open.png) | ![](../../art/review/characters-b/after-chest-open.png) | ![](../../art/review/direction-b/concept-characters.jpg) (bottom left) |
| Sailor, side | ![](../../art/review/characters-b/before-sailor-side.png) | ![](../../art/review/characters-b/after-sailor-side.png) | three-quarter only (bottom, second) |
| Sailor, back | ![](../../art/review/characters-b/before-sailor-back.png) | ![](../../art/review/characters-b/after-sailor-back.png) | no back view |
| Nibbler, front, tavern light | ![](../../art/review/characters-b/before-creature-front.png) | ![](../../art/review/characters-b/after-creature-front.png) | bottom row, left |
| Nibbler, side, tavern light | ![](../../art/review/characters-b/before-creature-side.png) | ![](../../art/review/characters-b/after-creature-side.png) | three-quarter only (bottom row, right) |
| Nibbler, back, tavern light | ![](../../art/review/characters-b/before-creature-back.png) | ![](../../art/review/characters-b/after-creature-back.png) | no back view |
| Nibbler on the dinghy at 3 m | ![](../../art/review/characters-b/before-art-scuttler.png) | ![](../../art/review/characters-b/after-art-nibbler.png) | bottom row, left |
| Nibbler on the dinghy, far | ![](../../art/review/characters-b/before-art-creature-far.png) | ![](../../art/review/characters-b/after-art-creature-far.png) | bottom row, left |
| Colour 0, red | ![](../../art/review/characters-b/before-chest-colour-0.png) | ![](../../art/review/characters-b/after-chest-colour-0.png) | the target sailor is orange-red |
| Colour 1, blue | ![](../../art/review/characters-b/before-chest-colour-1.png) | ![](../../art/review/characters-b/after-chest-colour-1.png) | |
| Colour 2, yellow | ![](../../art/review/characters-b/before-chest-colour-2.png) | ![](../../art/review/characters-b/after-chest-colour-2.png) | |
| Colour 3, green | ![](../../art/review/characters-b/before-chest-colour-3.png) | ![](../../art/review/characters-b/after-chest-colour-3.png) | |
| Colour 4, orange | ![](../../art/review/characters-b/before-chest-colour-4.png) | ![](../../art/review/characters-b/after-chest-colour-4.png) | |
| Colour 5, pink | ![](../../art/review/characters-b/before-chest-colour-5.png) | ![](../../art/review/characters-b/after-chest-colour-5.png) | |
| Colour 6, cyan | ![](../../art/review/characters-b/before-chest-colour-6.png) | ![](../../art/review/characters-b/after-chest-colour-6.png) | |
| Colour 7, navy | ![](../../art/review/characters-b/before-chest-colour-7.png) | ![](../../art/review/characters-b/after-chest-colour-7.png) | |
| Hat 1, bandana | ![](../../art/review/characters-b/before-chest-hat-1.png) | ![](../../art/review/characters-b/after-chest-hat-1.png) | |
| Hat 2, tricorn | ![](../../art/review/characters-b/before-chest-hat-2.png) | ![](../../art/review/characters-b/after-chest-hat-2.png) | the target's hat (bottom left) |
| Hat 3, knitted cap | ![](../../art/review/characters-b/before-chest-hat-3.png) | ![](../../art/review/characters-b/after-chest-hat-3.png) | |
| Hat 4, cook's pot | ![](../../art/review/characters-b/before-chest-hat-4.png) | ![](../../art/review/characters-b/after-chest-hat-4.png) | |
| Hat 5, bucket | ![](../../art/review/characters-b/before-chest-hat-5.png) | ![](../../art/review/characters-b/after-chest-hat-5.png) | |
| Another player as seen on deck | ![](../../art/review/characters-b/before-host-looks-other.png) | ![](../../art/review/characters-b/after-host-looks-other.png) | |
| Another player holding a crate | ![](../../art/review/characters-b/before-joiner-looks-holding.png) | ![](../../art/review/characters-b/after-joiner-looks-holding.png) | |
| Everything together (new) | none | ![](../../art/review/characters-b/after-tavern-full-crew.png) | |

## Measured numbers

| What | Number | Where it comes from |
|---|---|---|
| Sailor triangles | 14,664 (budget 14,700); the Tripo body is not reduced (9,894 as it arrived); the rest is cut caps, eye balls and pupils | `tools/blender/models.json`; Task 2 |
| Nibbler triangles | 7,366 (budget 7,500): body 5,768, arms 282 and 360, eyes 358 each, pupils 120 each; body not reduced (5,986 as it arrived) | Task 5 |
| Sailor size | 1.70 m tall; 1.096 m across the mitts as posed; head alone about 0.80 m wide; 0.88 m front to back with the eyes | intake spec `sailor_b.json`; Task 2 |
| Sailor's overhang past its 0.6 m capsule | head about 0.10 m a side; eyes about 0.15 m in front; mitts about 0.25 m a side | Task 2 |
| Nibbler size | 0.50 m tall; 0.333 m wide; 0.469 m front to back | Task 5 |
| Nibbler's reach past its capsule (radius 0.13, height 0.5) | cheeks, barnacles and claws about 0.037 m a side; nose about 0.02 m in front; tail about 0.19 m behind | Task 5 |
| Hat socket | 0.771 m above the capsule centre (1.621 m above the feet); hats at 1.25 times; the room every hat must enclose is radius 0.2375 m, height 0.275 m | intake spec; `Sailors.HatScale` |
| Smallest gap between two crew colours in the tavern's light | 0.246 (yellow and orange); next blue and navy 0.390, yellow and green 0.436 (Task 4's run). The key wants at least 0.08 | `crewColoursSmallestGap` |
| `tavernFrameMs` (from the door, all lanterns lit, no character on screen), art | 2.646 ms before (old models, Task 4 Step 2); 2.69 ms after (final run) | `tavern-room` |
| `tavernFrameMs`, grey box | 1.20 ms after (final run); not measured before | `tavern-room -Greybox` |
| `tavernFrameMsFullCrew` (the same camera with eight sailors and four Nibblers in view), art | 2.50 ms in the final run; 2.68 ms against 2.70 without them on the first run of the key. The figures add 148,828 triangles to the room's 86,040 | `tavern-room`, new in this task |

**What the frame times mean.** On this PC at 1600 x 900 the full crew costs nothing that shows over the run-to-run
noise: in the final run the reading with the crew (2.50 ms) was even lower than the one without (2.69 ms), and the
deliberate break with no crew read 2.50 against 2.58. Differences of 0.2 ms either way are noise here. The design's floor is 16.6 ms (60 frames a second). This says nothing about a slower PC, about
characters moving, or about sixteen of anything. Before against after for `tavernFrameMs` is noise: that number has
no character in view.

## Decisions, by subject

### Names, and what left the build

1. **The new sailor's model is `sailor_b`** (library id `shipfaced.character.sailor.b`), not `sailor`. The intake
   refuses a scripted model's name, and overwriting `sailor.glb` would have left the game drawing it wrongly between
   tasks.
   - Cost if wrong: a rename of one model key, its intake spec, its eight textures and one constant (`Sailors.Model`).
2. **The old scripted sailor left the build** (commit `b660018`) after the new one passed in the game, and **the old
   scripted Scuttler, the bean, left the build** (commit `7512978`) after the Nibbler passed. Their builders
   (`tools/blender/assets/sailor.py`, `scuttler.py`) stay in the repo, unused. The bean was the one model here you had
   approved: its approval record stays in `tools/blender/reviews.json` as history, untouched, and the old palette
   swatch names stay. The old sailor was never approved.
   - Cost if wrong: to bring either back, add it back to `MODELS` in `build_art.py`, build it with `-Only`, and point
     the game at it. The bean's bytes drifted on every build, so a rebuilt bean would not match its approval anyway.
3. **The creature's library id is `shipfaced.creature.nibbler`**, set by a new optional `library_id` field in the
   intake spec (the default would have given `shipfaced.nibbler`). Cost if wrong: one field.

### Making the two models

4. **Cut positions.** The sailor is cut at the shoulders (x ±0.32), elbows (x ±0.48) and ankles (0.235 m up); the
   Nibbler only at the shoulders, on slanted planes (normal (∓1, 0, -0.6)), found after nine trials. Each cut is
   limited to a box (`within`) so a shoulder plane does not slice the big head too.
   - Cost if wrong: the elbow sits near the shoulder (upper arm 0.16 m, forearm 0.38 m), so it bends nearer the
     shoulder than a real elbow. The Nibbler's arm root is slanted, which shows only from below on a swung arm. Any
     change is a spec edit and a fresh intake.
5. **Cap method.** A cut is closed by a dome of rings (`cap_rings`, default 3), painted with the texel beside the
   cut, and the rim edges are hard so the body's shading does not band at every joint. Feet use a flat fan (hidden at
   rest); the Nibbler's arms use 2 rings to fit its budget. The plan had a fan cap everywhere; on the first real model
   it read as blocky.
   - Cost if wrong: about 3,000 of the sailor's triangles are caps. Fans at elbows and feet and coarser eyes would
     bring the sailor to about 12,300.
6. **The sailor's head is wider than the design's 0.74 m.** As modelled it is about 0.80 m; the posed model is
   1.096 m across the mitts. You picked the biggest head, and the capsule and the 1.7 m height are fixed; shrinking only
   the head would undo the pick. An earlier width limit of 0.82 m was written for the whole posed model when it was
   meant for the head (see "Where the controller got it wrong").
   - Cost if wrong: heads clip into walls and each other more than planned (see "Look at these first", 3).
7. **The body is not widened** (`widen` not set) after the sailor was seen in the game. "A bit wider" was judged
   already met by the Tripo body.
   - Cost if wrong: if the body reads thin, a `widen` line in the spec and a fresh intake; the model's bytes change.
8. **Triangle budgets: the Tripo bodies are not reduced.** The sailor's budget went 6,000, 7,000, 12,500, 14,500,
   then 14,700; the Nibbler's 3,000, 4,500, then 7,500. Reducing a Tripo body drew zigzags across the painted stripes
   and turned limbs into square prisms, and your first complaint about the old characters was "too polygonal". Eight
   sailors are about 117,000 triangles, more than the whole dressed tavern (86,040).
   - Cost if wrong: frame time on a slower PC. Measured here: nothing that shows (above). If it bites, the fix is a
     reduced model for far distances, not a blocky near one.
9. **Eye sizes.** The sailor's eye whites are balls of radius 0.149 m at 24 by 12 segments, pupils 20 by 10; the
   Nibbler's are radius 0.031 m at 20 by 10, pupils 12 by 6. They were raised from the plan's 12 by 7 because corners
   showed at 1 m. Pupils stand a little proud of the eye's facets so no white notch shows through them.
   - Cost if wrong: a few hundred triangles each way; the eye outlines are still faintly cornered at 1 m.
10. **The Nibbler's eyes have lids** (a brow plane clips the top of each eye ball, slope -0.4) so the scowl survives.
    The left lid's plane is mirrored for the right eye. Cost if wrong: a steeper lid scowls more but pushes the eye
    lower; the two painted eyes are not exact mirrors.
11. **The Nibbler's painted eyes are covered.** Tripo painted eye whites onto the head that wrap about 7 cm round the
    side; no scripted eye small enough to look right could cover them. The kit gained an option, `eyes.cover`, that
    moves the painted eye's faces onto one body-coloured texel (no image changes).
    - Cost if wrong: a flat, slightly darker band under each brow from the side (reads as shadow), a small flat lilac
      facet between the left eye and the nose close up, and thin dark lines beside the nose from below. The fallback
      is repainting the image at intake.
12. **No `Jaw` on the Nibbler.** It was tried once: a jagged flap at rest and a torn wedge when open. The game's
    code already allows a creature without one. Cost if wrong: the creature cannot open its mouth; a jaw would need a
    cleaner cut or a scripted jaw.
13. **The Nibbler arrived in two closed pieces, and the second is kept in `Body`.** It is one 76-face barnacle shell,
    about 4 cm, at the side of the head just above the arm, touching the head. Cost if wrong: one barnacle that looks
    as if it floats.
14. **The Nibbler's pupils rest in the middle of round whites** (item 2 under "Look at these first").
15. **The arms scissor and the claws rest by the hips** (item 8 above). The rest direction from the plan, on arms only
    0.11 m long, puts the claws by the hips. Cost if wrong: a spec change (rest direction) and a fresh intake for the
    claws; a code change in `Nibbler.cs` for arms that swing together.
16. **The sailor's shoulder still shows a double lump and a small notch at rest, and a crisp arc on the arm-top dome
    when the arm is raised.** Five tunings did not improve it. Visible at 1 m, not at 3 m. Left for your look.
    - Cost if wrong: one kit round (a per-cap choice of hard or smooth edges, or a flatter dome on the body's side).

### Colours and textures

17. **Eight crew textures, one per colour**, made by tinting only the red paint of the sailor's image: hue 2 ± 9
    degrees, saturation from 0.5 (fading in over 0.3), value from 0.15, brightness matched to the 99th percentile of
    the red pixels, red edges grown by 3 texels. The pixels under the eye white and the pupil are checked unchanged in
    all eight (the pupil's texel is a very dark red on the boot band, inside the red hue). The plan's median for
    brightness was replaced by a high percentile because the median flattened yellow and cyan.
    - Cost if wrong: one number each. Left over: a thin pale line along stripe edges, a slightly jagged belt top, a
      small tan group on the belt ledge; the yellow jersey is mustard-olive.
18. **The textures live beside the model**: `game/Assets/Shipfaced/Resources/Models/sailor_b_crew_<0-7>.jpg` (under
    Git LFS), 1024 px. Each sailor's body material is a copy that draws its crew's texture; the hat meshes still take
    the crew colour by the palette swap. Cost if wrong: a path change in `Sailors.CrewTexture`.
19. **`Sailors.ColourOf` now means "the crew of the texture the body draws"** (the crew swatch of that texture), or
    in grey box the capsule's tint. Before, it read a colour off the material. Other checks depend on it.
    - Cost if wrong: a check that reads "the colour of a player" now reads what texture is drawn, not pixels; the
      pixel checks are separate (`crewColoursNearTheirSwatch`, `crewColoursSmallestGap`).
20. **Two colours sit close in the tavern's light: yellow and orange** (smallest gap above, three times the key's
    0.08). In the pictures they are lemon against orange. Cyan reads mint in the warm light. Read at one spot, at the
    chest, on the head; dim corners and moving sailors were not read.
21. **The Nibbler's colour** is Tripo's paint, pinkish magenta, not the bean's violet. The colour key only asks for
    "purple" and passes. Cost if wrong: a tint at intake, like the sailor's, and a fresh intake.

### Hats

22. **`HatScale` is 1.25**, set from the head's hat room (radius 0.2375 m) against the hats' (0.19 m). The hats sit on
    the crown, smaller beside the head than in the target picture, which brings the tricorn down to the brows (that
    would make it about 1.4 m wide). Cost if wrong: one constant in `Sailors.cs` and the spec's `hat_room` together.
23. **The hats stay the old flat-colour models**, as the design said. Faceted flat colour on a smooth painted sailor
    is the "pasted in" look the design warned about. A hat pass is later.

### In the game

24. **The checks that read a hat's framing at the looks chest use each hat's own box, not the world box.** A hat
    turned 45 degrees has a world box that stands 0.7 m in front of the head. The margin is thin: the cap is 19.7 px
    inside the edge where 18 are wanted. Cost if wrong: if it trips, change the chest camera's framing, not the hats.
25. **The paint checks also refuse the palette's shader**, so a model wrongly put on the palette cannot pass as
    painted. Cost if wrong: none seen.

### Words on screen and in documents

26. **"Nibblers", "Driller Nibbler", "Thief Nibbler".** The HUD's line is `Crew: N   Nibblers aboard: N`
    (`Copy.CrewLine`, a placeholder under its `TODO(joel)` header). "Driller Nibbler" and "Thief Nibbler" replace the
    design's Scuttler variants (`docs/superpowers/specs/2026-11-22-shipfaced-design.md`). Cost if wrong: words only.
27. **Documents left as written:** every dated plan and rulings document (they are records), the art direction B
    design, `docs/playtests/m1-protocol.md` and the M1 playtest zip (that build still says Scuttler), and old pictures
    under `docs/art/review/` keep their file names. Two sentences in the previous rulings document's item 71 were
    corrected in this slice because they said more than was shown (below).
28. **Three sentences the rename made false were rewritten** in the style sheet and the Blender processes: the
    Nibbler's part list (it has no `Jaw`), the old bean's budget row, and row B3 (you picked the bean for the old
    Scuttler; the taken-in Nibbler replaced it).

### The tavern's floor check

29. **The player walks through a 0.62 m gap, not 0.76 m.** The plan assumed 0.76 m. It was measured on the real
    player (radius 0.30, skin 0.08, step 0.30, height 1.70), moved by the game's own walking under scripted input,
    widths bisected to 0.02 m: it walks a 0.62 m gap and not a 0.60 m one, and drops into a 0.62 m slot but perches on
    a 0.60 m one. A new scenario, `controller-gaps` (the 35th row), measures this again on every full run.
30. **The floor check (`noFloorIsWalledIn`) now samples every centimetre** with radii set from that measurement, so
    a pocket a player could drop into but not walk out of is found wherever it sits. It takes about a second.
    - Cost if wrong: a slot under about 0.616 m or a round pit under about 0.620 m can still pass (inside the
      unmeasured band between 0.60 and 0.62 m). A long or bent corridor 0.62 to 0.64 m wide counts as walkable and was
      never driven. The check looks at the floor only, not hollows on top of furniture.
31. **Item 71 of the previous rulings document was rewritten.** The two crates behind the counter's ends were needed:
    the pockets were 0.63 m wide (from collider positions), wider than the 0.62 m the player drops into. The table move
    likely was not: the player walks the 0.630 m strip by the north stool both ways (measured). It stays; it does no
    harm. In this slice two of its sentences were corrected: "without touching either side" now says "without being
    deflected" (contact is likely), and that the first key's 222-point failure came from the grid is now marked as
    inference.

### Where the controller got it wrong

The agent running the plan (the controller) made three mistakes that cost rework. They are listed so the numbers are
not trusted for the wrong reasons.
- **A width limit meant for the head was written for the whole posed model** (0.82 m), which the arms broke at once.
  Task 2 stopped on it; the limit was rewritten (head alone at most 0.82 m, whole model up to 1.10 m).
- **The triangle budgets were guessed three times** before the bodies were left unreduced (item 8).
- **The 0.76 m walking gap was an assumption**, never measured; three readings reasoned about it by arithmetic before
  it was measured at 0.62 m (item 29).

## Smaller faults left (deferred)

From the task reviews, each judged minor by its effect:
- The swung sailor shows a flat red lens at the shoulder, a saw-tooth rim and stepped knuckle at the elbow, and a
  thin dark sliver at a swung boot's cuff. The head's outline is faceted at 1 m (Tripo's source). Eye whites stand
  proud of the head's outline from the side.
- About 800 of the sailor's triangles are never seen (inner halves of eye balls, pupils inside eyes, foot caps).
- The swung right claw of the Nibbler shows a flat slanted cap in a slightly different shade and passes into the cheek
  and barnacle. Its pupils are polygonal close up.
- In daylight on the shadow side, the cyan sailor's eye whites read grey-blue (sky light).
- Pink padding patches between the texture's islands could bleed a faint line at seams at distance; crew 7 keeps 171
  strongly red texels, unexplained.
- Some checks are weak: a few art selftest cases were never shown failing (the winding check in `parts_cap_rings`; the
  palette clause of `creatureDrawsItsPaint`); `parts_eye_cover` asserts "some" faces covered, not every one.
- `register_art.py` still has entries (`ABOUT`) for the two models that left the build.
- `TavernScenarios.cs` is about 2,700 lines and `build_art.py` about 2,250.
- The Nibbler's measured pupil travel reads 0.78 to 0.80 eye radii against 0.77 expected; unexplained (likely how
  the eye's centre is read).

## What no check covers

- **A person walking it.** No one has played with these characters.
- **Whether the bigger head reads well** from the camera at 1.6 m with other players' eyes at about 1.4 m.
- **Hats of neighbours at the 0.9 m arrival spots.** The tricorn at 1.25 times is about 1.02 m wide, so two
  neighbours' tricorns overlap; never staged.
- **Heads and mitts in contact.** Two sailors side by side merge heads; a mitt sinks into a wall or barrel. Seen in
  pictures, not prevented.
- **The Nibbler's tail and cheeks against a rail, crate or wall.** The tail reaches about 0.19 m behind its capsule;
  never placed against anything.
- **More than two players.** Every paired scenario has two windows. The full-crew picture uses display figures, not
  players.
- **A seam seen in motion.** Joints were judged in still pictures.
- **The look on another PC**, and frame time anywhere but this one.
- **The licence of Tripo and Higgsfield output** (below).
- **The floor check's limits** (item 30): gaps between 0.60 and 0.62 m, angled or running approaches, drops from a run
  or jump, long narrow corridors, hollows on furniture.

## Spend and licences

- Tripo: 50 credits for the two models by the reference rule (425 of the 500 cap used in all). The connection cannot
  read the real balance, so the count is the agents' own.
- Higgsfield: 3.75 credits for the concept pictures (about 21.75 of the 60 cap).
- No licence facts for either service are on file (`tools/blender/intake_licences.json` does not exist), so nothing
  made with them can be registered. The dry registration refuses both new models for that, for an empty prompt, and
  because their source GLBs are still in the `_intake` folder. `TODO(joel):` the licence facts, and whether "paid" in
  `made_with.account` is right.

## The final run

On commit `6a2316b` (the last code commit; nothing in `game/` changed after it), on this PC:
- EditMode tests: 96 of 96 (`passed=96 failed=0`).
- `all` with art: 35 of 35 (`ALL DONE: passed=35 failed=0 total=35`, 19 minutes).
- `all -Greybox`: 35 of 35 (`ALL DONE: passed=35 failed=0 total=35`, 19 minutes).
- Art selftest: 88 of 88 (`ok=88 failed=0`).

## Models awaiting your look

`sailor_b`, `nibbler`, the eight crew textures (`sailor_b_crew_0` to `_7`) and the five hats at their new size
(`hat_bandana`, `hat_tricorn`, `hat_cap`, `hat_pot`, `hat_bucket`, unchanged models drawn 1.25 times larger). Their
sheets are `docs/art/review/sailor_b.png`, `sailor_b_moved.png`, `sailor_b_crew.png`, `nibbler.png` and
`nibbler_moved.png`. **Nothing is registered and nothing is approved.** No agent ran `approve`.
To approve: `pwsh tools/art.ps1 approve -Only <models> -Note 'what you thought'`, or tell an agent which ones in your
own words. Registration will still refuse the two Tripo models until the licence facts exist.

## Words on screen

One line changed: the HUD's crew line says "Nibblers aboard" (`Copy.CrewLine`). Nothing else in `Game/Copy.cs`
changed on this branch.
