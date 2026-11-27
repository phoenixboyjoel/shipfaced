# Art direction B, first slice (Stage A and Stage B): decisions made on Joel's behalf

Written by the agents that built the slice on branch `art/direction-b` (2026-11-26). The plan they worked from is
`2026-11-26-art-direction-b-slice.md` in this folder; the design is
`docs/superpowers/specs/2026-11-26-art-direction-b-design.md`, which you approved ("Approve, plan it"). Stage A is
the room only: a textured kit in Blender, a 14 x 10 m timbered room and bar, the room in the game, the room at night
under eight shadow-casting lanterns, and an intake for models made elsewhere. Stage B, which you started after seeing
Stage A ("Yes, start props"), is the bar end of the room dressed with props made with Tripo from your approved
concept pictures. Thirteen models were made; twelve are placed: the chest on the chest's own body, and eleven kinds
in 56 dressing rows (14 with colliders, 42 without). Barrel B is not placed. Items 1 to 52 are Stage A's; items 53 onward are Stage B's and the handover's (under
"Stage B: the props and the dressed end"). The branch is not merged and not pushed.

Wherever the plan was silent, wrong, or could not be followed to the letter, the call was made on the spot. This is the
list, grouped by subject. Each item says what it costs if wrong and, where it is not obvious, how to reverse it. The
costs come from the agents' ledger and the task reports; where neither gave one, the item says "Cost if wrong: not
assessed" rather than guess. The design's own calls (its section 8) are not repeated here unless building them
changed something. Items 45 and 46 were added after the first review, and items 47 to 52 after the final review's fix
wave; they are numbered last so that references to the other items stay right. Item 71 was added after the final
review of Stage B.

**No person has looked at this room in the game, and nobody has played it, empty or dressed.** Every check below is
an automated run on this PC. The pictures for the whole slice are `docs/art/review/direction-b/slice-door.png`,
`slice-bar-end.png`, `slice-board.png` and `slice-back.png`: each is "before" (the old 9 x 7 m room, where a picture
from that view exists), "stage A" (the empty room), "now" (the dressed room, from the final run) and "concept B".
`slice-bar-end` and `slice-back` have no "before" panel, because no picture of the old room was ever taken from
there; `slice-bar-end`'s "stage A" panel is the nearest Stage A view, the bar, since Stage A had no bar-end view. The
HUD in the game panels shows this PC's local network address; it is covered with a flat patch, as in Stage A's
pictures. Stage A's own pictures are `docs/art/review/direction-b/stage-a-*.png`: each shows the old room, the
new room and concept B side by side. Three of the five "before" panels show the same view as "now" (from the door,
the bar, the board wall). Two do not, because no picture of the old room was ever taken from there: for the chest
corner the "before" panel is the old chest corner with the chest open (the camera faces the sailor, not the corner);
for "looking back at the door" it is the old room seen from the door, facing the other way. Their captions say so.
`stage-a-overview.png` has the five new pictures on one sheet.

## Look at these first

These are the ones you are most likely to want changed.

1. **The room is warm and dim, not dark.** The design's starting light gave a floor far too dark and too orange, so
   the fill was raised to three times its starting values and the lanterns made stronger and whiter (numbers under
   "The light"). The aim was concept B, which is bright and warm. It is less "night" than the earlier night test.
   - Cost if wrong: the room reads cosier than you want. Two constants files: `Game/SceneLook.cs` (fill) and
     `Game/TavernBuilder.cs` (lanterns). Two checks would need their margins retuned if the room goes much darker
     (`wallsAreLitByLanterns`, `shellDrawsItsTexture`).
2. **All eight lanterns cast shadows, at 256 px a cube face.** URP fits 48 shadow faces into one 2048 px map, so each
   is small, and the shadows are soft and blurry. Fewer shadow lanterns would give crisper shadows. Eight cost about
   1.2 ms a frame on this PC, far inside the 60 frames a second you asked for.
   - Cost if wrong: blurry shadows. Reverse: lower `ShadowLanterns` in `TavernBuilder.cs`. The development build also
     prints an info line ("Reduced additional punctual light shadows resolution...") whenever the set of shadowed
     lights changes.
3. **Two shared textures were toned down, and the bar front and plaster tinted, by agents, without you.** The plaster
   was the brightest, yellowest thing in the room with stains repeating panel to panel; the light timber was loud
   orange. `tone_textures.py` (in `tools/blender/textures/`) lowered both. Then, from pixel readings against
   concept B, one modest colour pass: bar front multiplied by (0.9, 0.8, 1.0), plaster by (1.0, 0.9, 0.9), half of the
   measured gap (the full gap would put the bar at the floor's colour and the counter would melt into the room).
   What that pass did in the game is under "The colour pass, measured".
   - Cost if wrong: a look. The original textures are in git at commit 49c6b2d; the tints are `COUNTER_FRONT_TINT` and
     `PLASTER_TINT` in `tools/blender/assets/tavern.py`. Any change is a rebuild.
4. **The lantern glass is drawn unlit,** so it glows in the dark room. The model is unchanged: at run time the glass
   faces are drawn with the unlit palette material. It glows, but it is the palette's flat saturated yellow and does
   not look like glass, and it does not bloom.
   - Cost if wrong: one line back in `TavernBuilder.cs` (the glass goes dull under the dark fill). A glass that reads
     as glass needs the lantern remade, which the design left as it is on your word.
5. **Environment reflections are off in the tavern** (art look only; they come back at sea). Without this, the dark
   timber reflected the daytime sky and a blue cast lay over every dark surface. A check proves they come back at sea
   and at the menu.
   - Cost if wrong: a later shiny prop (tin tankards, glass bottles) shows no reflections ashore; it would need a
     reflection probe in the room.

From Stage B:
- **The round table is 1.3 m across**, because its picture is wide and low (item 53). It reads large beside the
  stools to one agent and normal to another. A smaller table means a new generation.
- **Barrel B is not in the room** (item 57). Its tap was mirrored onto its back, and the second tap shows from on top
  of the crate. Two barrel A's stand in its place. Making it again needs your say on the spend.
- **The dressed end is much emptier than concept B.** No candles, rugs, hanging nets or wall dressing exist as
  models, no candle lights were added (item 60), and the walls are bare. Only the bar half of the room (x below 0)
  is dressed; the half opposite the bar (+x) is as Stage A left it. The door is in the middle of the +z wall, so it
  sits between the two halves.
- **Five placed props are "usable with a note"**: tankard A (its handle points front to back, so yaw sets where it
  faces), stool A (a fused sliver by one leg, a dished seat), bottle B (duller and
  darker than its picture), bottle C (a mirrored label with small fins) and the rope (a blob for a frayed end, turned
  away). The grades are in the Stage B part.

## The look

6. **No colour grade on the six textures** (the test's grades were tuned to its old textures). Cost if wrong: one dict
   in `sf_kit/timber.py`; every textured model's colours change on rebuild.
7. **Which surfaces get a hue shift per part:** the three woods get brightness and a warm or cool shift; plaster, iron
   and brass get brightness only. Cost if wrong: plaster may want hue variation too.
8. **Plaster is tiled at 2.4 m** (the kit's 0.6 m made its stains repeat visibly; 1.7 m still repeated on the widest
   bay). It is tinted 0.82. The floor is tinted 0.82, ceiling 0.62, posts 0.78, beams 0.72, the counter front 0.9.
   Cost if wrong: constants in `tavern.py`.
9. **The counter front stays a distinct lighter wood than the floor**, against concept B, where the bar front sits
   near the floor's colour. This was deliberate: when it matched the floor, the counter melted into the room. Cost if
   wrong: two constants (`COUNTER_FRONT_DARK`, `COUNTER_FRONT_TINT` in `tavern.py`) and a rebuild.
10. **The window panes are a flat dark blue at night** (`Mats/WindowNight`), set just behind the window frame. In grey
    box they keep `Mats/Sky` exactly as before. Cost if wrong: none seen (the ledger and Task 3 both say none); the
    colour is one line in `Editor/BuildTools.cs`.

## The room and its sizes

11. **The door is on the Blender model's -y side**, which is the game's +z, as the existing code and importer have it.
    The plan's dispatch said +y; that was a mistake. The first in-game picture proved the axes. Cost if wrong: the door
    and windows would land on the notice-board wall; a few-line sign swap in `tavern.py`.
12. **Lanterns hang under the two inner beams,** at z = -1.25 and +1.25, x at -4.5, -1.5, 1.5 and 4.5. The plan put
    them at z = +-2.0, where there is no beam to hang from. Cost if wrong: the room's ends are 3.75 m from a lantern;
    lanterns and beams (`BEAM_Y` in `tavern.py`) move together.
13. **The bar counter's centre is at z = 0, not the plan's 0.5,** because at 0.5 a shelf upright poked through a wall
    post. Cost if wrong: the bar sits half a metre nearer the chest corner (still 1.85 m from the counter's end to the
    chest); one constant.
14. **The windows keep their glazing bars** (the dispatch said frames only). Cost if wrong: delete five lines in
    `tavern.py` and rebuild.
15. **Wall colliders stay on the wall plane.** Posts along the walls stand 0.08 m into the room, so a player can sink
    8 cm into one. The corner posts are turned 45 degrees with their face 0.28 m from the corner (`tavern.py`
    `CORNER_IN`): a player's capsule (radius 0.3 m) pushed into a corner overlaps the corner post by roughly 0.16 m.
    Braces are only above 2.5 m. Spots and stand points were kept clear of posts. Cost if wrong: thin collider boxes on
    the posts.
16. **The shelf unit is 3.4 m long** (not the full 4.6 m of the counter), 0.24 m deep, 0.1 m off the wall, and its
    body in the game covers the shelves only, not the uprights back to the wall. Cost: a thrown prop could pass
    through the 0.1 m behind it. Nothing is thrown ashore yet.
17. **The old flat-colour tables and barrels are out of the room** (as the design said). Their models still exist.
    The old chest, lantern, board and knife stay. The far end is nearly empty until Stage B. (Stage B: the scripted
    table, barrel and chest left the build; the bar end is dressed with taken-in props, item 59.) Cost if wrong: not
    assessed. To reverse, the table and barrel bodies go back into `TavernBuilder.cs` (Task 3's report: "`TableAt`,
    `BarrelAt` and their bodies removed"); how long that takes was not assessed.
18. **The chest keeps its old size (0.9 x 0.6 x 0.6 m) for now.** You picked option B, "taller trunk", for the new
    chest; the controller read that picture as 0.9 wide, 0.65 deep and 0.7 tall. You chose a shape, not numbers, so
    the 0.65 depth is the controller's reading. The new size goes in with the new chest in Stage B. Cost if wrong: one
    spec line and one constant. (Stage B: done; the new chest and its body are 0.9 x 0.65 x 0.7 m, item 61.)
19. **The chest camera refuses a spot where something hides your sailor.** The plan's stand point beside the chest
    put the camera behind the bar's end, with the sailor hidden. It now also checks its line of sight and turns
    further if needed. Cost: where room is tight, opening the chest may turn you further than before.
20. **The room is closed from inside.** The first room in the game showed bright sky through the floor's middle, the
    ceiling and between dado boards: the kit's culling had deleted the dark underlays, and the dado and counter had
    nothing behind them. Every wall now has a near-black backing, the counter a dark box inside, the shelves a back
    panel, and those parts are built with culling off. Cost: a few dozen triangles.
21. **Board, chest and spots in the bigger room**: the board on the -z wall 1.0 m off centre toward the bar, the chest
    in the -x, -z corner, the eight spots in two rows of four near the door. Cost if wrong: constants in
    `TavernBuilder.cs`.

## The light

Final numbers. Fill (trilight, ashore, art look): sky (0.48, 0.33, 0.21), equator (0.39, 0.27, 0.18), ground
(0.21, 0.15, 0.105). The design's starting values were a third of these. Eight lanterns: colour (1, 0.8, 0.6),
intensity 7.5, range 8 m (starting values 1, 0.66, 0.36 / 2.6 / 6). No candles were added (item 45).

22. **The renderer is now Forward+, for the whole game.** This is the biggest project-wide call in the stage, and an
    agent's. The old Forward path lights each object with at most four extra lights, and the room shell is one
    object: with eight lanterns, the four outer ones added exactly nothing to the floor. Forward+ has no such limit.
    - What it changes for the whole game: every scene, at sea and ashore, now draws through Forward+ (the renderer's
      `m_RenderingMode` 0 to 2, set by `BuildTools.TunePipeline`). The project URP asset also gained lantern-shadow
      support and three shader-variant filter lines that the editor writes from these settings. The project's own
      shaders (`Ocean`, `OceanArt`, `SkyArt`, `Bilge`, `BoardText`) do not use extra lights, so Forward+ should change
      nothing for them. glTFast's shaders, which draw the textured shell and counter, were never read (see "What no
      check covers").
    - What was checked at sea: all 34 scenarios passed both ways in Task 4's runs; the final run's one grey-box
      failure (a sea scenario) is under "The final run". One sea picture was compared with the build before
      Forward+, at five points: sky and deck identical, the sea a few levels apart where the waves had moved. Not
      checked at sea: a frame time, and any other picture.
    - Cost if wrong: if Forward+ draws something wrong on another GPU, or glTFast's shaders misbehave under it, the
      whole game is affected, not just the tavern. Nothing wrong was seen on this PC.
    - Way back: it is not one line. Setting the renderer back to Forward in `BuildTools.TunePipeline` and running
      `setup` gives the shell light from four lanterns only again, because `TunePipeline` does not set the per-object
      light limit and the project URP asset says 4 (`m_AdditionalLightsPerObjectLimit: 4` in
      `Settings/ShipfacedURP.asset`). The plan's fallback was the Forward path with the per-object limit raised to 8
      (one per lantern), relying on the shell being nine separate pieces so that each piece takes its own nearest
      lights. It was never tried: neither whether eight lights per object would be enough once Stage B adds candle
      lights, nor what it costs in frame time, was assessed.
    - Measured at sea in the final review's fix wave (the frame-time table below): on this PC the sea frame is not
      slower on Forward+ by anything like 1 ms.
23. **Grey box keeps its old lantern light.** With `-greybox` the eight lanterns (same count and places) use the
    numbers the room had before this stage: colour (1, 0.87, 0.68), intensity 1.6, range 7 m, no shadows; the art
    numbers and shadows apply with the art look only. Grey box keeps the M1 flat ambient. The first Stage A build did
    not do this: it used the art numbers in both looks, and since grey box has no tonemapping its tavern came out a
    saturated orange room with a near-clipped floor (`task-4-grey/tavern-back.png` in the working folder). An earlier
    version of this item called that "darker and warmer"; the final review caught it from that picture and the
    controller reversed its own pre-flight ruling. A grey-box key now reads the room (`greyboxRoomIsReadable`, item
    51). Cost if wrong: none for the art look; grey box is back to what it was.
24. **The roof keeps the sun out with shadow-only boxes 0.25 m outside the room's planes** (art look), separate from
    the colliders, which did not move. A test showed blockers flush with the planes did no visible harm, so this is a
    precaution. No check guards the 0.25 m. Cost if wrong: none found (Task 4).
25. **Lanterns cast no shadow themselves.** The light sits inside the glass box, so a lantern that cast shadows would
    black out its own light. Every renderer of a lantern has shadow casting off (`TavernBuilder.cs`, the lantern loop),
    so its body throws no shadow on the beam or ceiling either. Cost if wrong: not assessed.
45. **No candles.** The design's section 6 asked for "more lanterns than today's four, and a few candles that are
    lights without shadows", tuned against concept B. Stage A has only the eight lanterns. Concept B's candles,
    sconces and table clutter add many small warm points of light; Stage A has none of them. Stage B's plan allows a few candle lights without shadows on
    the tables if the dressed end reads dark. Cost if wrong: a look; candles are lights added in `TavernBuilder.cs`.
    (Stage B added none, item 60.)

### Frame times, before and after

The median of 240 frames in the tavern, looking from the door at the board. **From this PC only** (RTX 4070 Ti
SUPER, Direct3D 12), **windowed at 1600 x 900, with one player.** No other PC, resolution or crowd was measured.

| | Before (Task 3: no shadows, Forward) | After (eight shadowed lanterns, Forward+) |
|---|---|---|
| Art look | 1.00 ms | 2.28 to 2.82 ms over 8 runs in Task 4; 2.60 ms in this task's picture run |
| Grey box | 1.40 ms | 2.48 and 2.68 ms in Task 4 |

60 frames a second is 16.6 ms, so the room is far inside your floor on this PC. With lantern shadows off, the art
look read 1.33 and 1.28 ms: the eight shadowed lights cost about 1.2 ms. Single slow frames of 12 to 25 ms happened
before the change too. Whether other windows covered the game window during the measurement was not controlled.

After the final review's fix wave, grey box went back to its old lantern light (item 23), so its tavern frame time
was measured again, three runs in a row: 1.48, 1.19, 1.50 ms (median 1.48). Art, the same way: 2.73, 2.85, 3.12 ms
(median 2.85). Single runs during the wave read grey 1.36, 1.43, 1.34 and art 2.36, 2.77, 3.47, 3.91; two other
agents were rendering in headless Blender on this PC's GPU during part of the wave, so a set whose readings differed
by more than 0.5 ms was taken again. The sea, before and after Forward+, measured by the new key `seaFrameMs` in
`dinghy-look` (standing on the dinghy looking over the bow at the open sea; same method, three runs each):

| Sea, median of 240 (ms) | Forward, additional-light shadows off (a break build) | Forward+, as committed |
|---|---|---|
| Art look | 1.31, 1.50, 1.30 (median 1.31) | 1.53, 1.54, 1.11 (median 1.53) |
| Grey box | 0.83, 1.11, 1.04 (median 1.04; a first set, 1.19, 0.67, 1.25, spread 0.58 and was re-taken) | 1.32, 1.24, 1.18 (median 1.24) |

On this PC Forward+ costs the sea about 0.2 ms a frame in both looks, against a 16.6 ms floor; the run-to-run spread
is nearly as large as the difference.

These are Stage A's readings, the empty room. The dressed room's are under "The dressed end, in numbers" in the
Stage B part.

## The colour pass, measured

9 x 9 pixel means from the 1600 x 900 pictures, at the same camera spots and pixels before and after the colour pass
(before: Task 4's pictures; after: this task's), and from the original concept B picture. Red, green, blue, 0 to 255.

| Surface | Concept B | Before the pass | After the pass |
|---|---|---|---|
| Plaster, close (board wall) | 138-201, 74-119, 35-62 (brighter near candles) | 159, 103, 46 | 159, 98, 43 |
| Plaster, far wall (looking back at the door) | as above | 159, 105, 50 | 160, 100, 47 |
| Plaster, side wall (bar) | as above | 173, 116, 54 | 173, 111, 50 |
| Bar front (bar picture, two spots) | 87-118, 38-51, 23-25 | 135, 73, 21 / 118, 60, 18 | 129, 66, 23 / 113, 53, 19 |
| Bar front (chest picture) | as above | 143, 78, 22 | 138, 69, 23 |
| Floor, mid-room (door; back) | 129, 64, 34 | 116, 58, 27; 117, 57, 25 | unchanged |
| Beam face (door; back) | 67-73, 32-33, 22-28 | 83, 42, 21; 85, 42, 20 | unchanged |

What the agent sees, in plain words (a reading of the pictures, not yours):
- **The plaster does not read pink.** It reads warm tan, a little ochre under the lanterns. The pass took about 5 off
  its green and 3 to 4 off its blue; red did not move. It is now nearer concept B's plaster, which is more orange
  still. The worry from the Blender render (that it would turn rosy) did not happen in the game's light.
- **The bar front still reads as a distinct, lighter wood**: honey-brown planks with grey iron bands, lighter than the
  floor and posts. It lost about 5 red and 7 to 9 green. In concept B the bar front is darker than the floor; ours is
  lighter, by choice (item 9).
- **What looks wrong:** the lantern glass is flat yellow with white edges (item 4); beam faces and the ceiling beyond
  the first beam go near black at the top of the door and back pictures; the board's yellow backing looks bright and
  flat; the old green-and-yellow chest looks out of place (it is replaced in Stage B); the room is bare next to
  concept B, which is full of candles, sconces and clutter that add small warm lights; the dado and floor are close
  in tone; the HUD panel covers a lantern in the top-left of every picture.

The network address on the HUD panel is covered with a flat patch in every picture, old and new, and each caption
says so. The pictures are otherwise as the game drew them.

## The kit and the intake

26. **Textured models build the same bytes every time.** The test's kit did not: the same model came out with its
    triangles in a different order on each build. The media library ties a model's approval to its file's hash, so a
    drifting model would lose your approval on every rebuild. Fixed in the kit and proven in a fresh Blender. Four
    older palette models (the Scuttler, the sailor, the bandana, the knitted cap) still drift; that was not this
    plan's work. Cost if wrong: one fix round, already spent; nothing to reverse.
27. **The kit was made safe for room-sized parts** (up to 15 m): the floor darkening and culling had assumed a small
    prop. Cost if wrong: a little kit work that the room would have needed anyway.
28. **One mesh per material** when exporting. Blender's exporter otherwise wrote the vertex colours white after the
    first material. Cost if wrong: not assessed (a model is several mesh objects, one per material, instead of one).
29. **Taking in a model gives the same bytes every time,** also in a fresh Blender with a different hash seed. Same
    reason as item 26. Shown on this PC and Blender 5.2.0 only. Cost if wrong: one selftest case, which takes about
    2.6 s of every art selftest.
30. **A taken-in model's library id comes from its file name** (`tavern_stool` becomes `shipfaced.tavern.stool`).
    The library treats ids as permanent once indexed; now is the time to object. Cost if wrong: renaming a model
    changes its id, as it already does for scripted models.
31. **Incoming GLBs wait in `Q:\PFS-Media\source\_intake\shipfaced_tavern_props\`** and move to
    `source\_thirdparty\tripo\shipfaced\` once licence facts and an evidence file exist. Registration refuses while a
    source is in `_intake`. Cost if wrong: the specs and the registration check point at the wrong place; a path change
    in two spots.
32. **Licence facts are per service, in `tools/blender/intake_licences.json`** (not created; you fill it). Cost if
    wrong: if you want licence facts per model, the script needs a per-model override. What the file's check can and
    cannot catch is under "Things only you can decide or supply".
33. **A prop more than 15 percent off its game proportions is refused, not stretched** (the design's call). When its
    width and depth would fit swapped, the refusal says its front is probably to one side and names the yaw to try:
    in the trial, a Tripo chest arrived facing sideways. Cost if wrong: not assessed. The limit is `STRETCH_MAX` in
    `sf_kit/intake.py`.
34. **Reducing a model to its budget may not shrink it by more than 2 percent;** within that it is scaled back to its
    game size, past it refused. 2 percent of a 0.9 m chest is 18 mm, about where a gap to the collider starts to
    show. How it got here: the first version did not check size after reduction at all. Review added the 2 percent
    rule, and the next review found that no test reached the step that scales the model back: the selftest's box
    loses nothing when reduced, and the shrink case called the scaling function directly, so deleting the step from
    the real entry point would still have passed. Task 5's second fix round (commit bc79cf2) added a case,
    `intake_refit_through_take_in`, that takes a test sphere of about 4,000 triangles through the real entry point
    (`take_in`) down to 300 and checks it comes out at its game size within 2 mm. With the scaling step removed it
    fails (6 mm short across). The refusal past 2 percent is now reached the same way (the sphere at a budget of 20
    shrinks 2.5 percent in height and is refused). The same round removed four unreachable lines from
    `register_art.py`.
    - Still not proven: the 2 percent limit rests on one real model (the trial chest) and one test shape (the
      sphere). Reduction can also make an axis grow (up to 4.5 percent on the sphere); growth is scaled back like a
      shrink and never refused. The refusal case depends on how this Blender version reduces the sphere; another
      version could reduce it differently, and the case would then fail and say so.
    - Cost if wrong: a prop that loses more than 2 percent is refused when it could have been scaled back, or a
      larger growth is hidden by the scaling (`sf_kit/intake.py` `_refit` refuses only a loss over `SHRINK_MAX` and
      scales any growth back to the spec's size). The limit is `SHRINK_MAX` in `sf_kit/intake.py`.
35. **The intake refuses a GLB that needs an extension Blender cannot read.** The plan's reason was wrong: Blender 5.2
    reads Meshopt and Draco, so the refusal applies only to other extensions. A real Tripo file using Meshopt was
    not tried. Cost if wrong: a few lines and one test file.
36. **Only the turn (yaw) is corrected.** A model that arrives tilted is not straightened; it shows on the sheet and
    probably fails the proportions check. Tripo's own normals are not kept (smooth shading, edges over 50 degrees
    hard); if they carried detail it is lost, though nothing in the trial sheets looked worse for it. An image's
    transparency is dropped; fine for these props, but a cut-out texture would lose it. Cost if wrong: as said, per
    point; none was assessed further.
37. **A trial (`-OutDir`) never writes into the media library,** and an intake run with nothing to do fails instead of
    printing a pass. Cost if wrong: a few lines each.
38. **One selftest case per rejection rule**, whatever the count (the plan said eleven; the list had more). Cost if
    wrong: none.
39. **The design's plan for textures (Higgsfield) and generated props (Tripo) is unchanged.** Higgsfield spend for the
    slice so far, as the controller's ledger records it: 18 credits (3 textures, 15 concept pictures) against the
    design's cap of 60. No Tripo model has been made for the game. This is a record, not a decision. (Stage B: thirteen
    Tripo models were made, 325 credits by the reference rule against your cap of 500; see the Stage B part. No
    further Higgsfield spend is recorded in the ledger for Stage B.)
46. **Task 5 was allowed to change the review-sheet code (`sf_kit/render.py`) to add a back view,** though its file
    list left that file out: its own step required a back view. The sheet for a taken-in model now has front, side,
    back and three-quarter views; scripted models' sheets are unchanged. Cost if wrong: none (the ledger's own words).

## The checks themselves

40. **`shellDrawsItsTexture` was redefined** because, as the plan wrote it, it passed on the palette. It now reads
    eight floor points under a test light: all must be dark warm timber (no channel above 0.6, red above blue, not
    magenta) and not all one colour. Cost if wrong: retune if the floor texture or tint changes.
41. **`wallsAreLitByLanterns` now needs the lanterns to add more than 0.1 to the wall** (today they add 0.36). The fill
    alone already passes the plan's "brighter than 0.08". Cost: retune if the light goes darker.
42. **`sunDoesNotReachTheFloor` reads 0.6 m to one side of the screen centre.** Its old readings were mostly the white
    crosshair. Same world point, same meaning. Cost if wrong: none (Task 4).
43. **New keys:** `shellShowsNoBackground` (from six camera spots, no pixel of the sky shows through the room),
    `chestCameraSeesTheSailor`, `spotsAreClearOfBodies`, `noTexturedModelInGreybox`, `everyLanternLightsTheFloor`,
    `propsCastLanternShadows`, `tavernFrameMs`, and `seaLookRestored` (the sea's light comes back after the tavern, in
    `full-run` and `session-end-clean`). Each was shown failing under a deliberate break, except as listed under known
    small issues. Cost if wrong: for `chestCameraSeesTheSailor`, a little more code in the chest; for the others, not
    assessed. The final review's fix wave added `greyboxRoomIsReadable`, `modelsFitTheirBodies` and `seaFrameMs` and
    made `shellShowsNoBackground` stricter (items 49 to 51, and the frame-time table).
44. **The three lantern keys are measured with art only;** grey box reports them true. Since the final review's fix
    wave, grey box's lantern light is read by `greyboxRoomIsReadable` (item 51): the floor under each of the eight
    lanterns and the far wall, each against an upper bound (not blown out) and a lower bound of 0.15 (not black). Cost
    if wrong: the lower bound was never shown failing, and grey box's flat ambient alone reads above it, so a single
    grey-box lantern gone dark would not be caught.

## After the final review

The final whole-branch review found no critical issue and five important ones. One fix pass made these changes; each
new or changed key was shown failing under a deliberate break, except where the item says otherwise.

47. **A textured model stays at review until its textures' licence is given.** The shell and counter wear the shared
    textures made with Higgsfield, but registration used to file them with the in-house licence block (made by the
    studio, commercial use yes), which says nothing true about the textures. The library's schema has no honest way to
    say "not known": origin `unknown` still needs a source address and an evidence file, and a yes/no fact has no third
    value. So until `tools/blender/intake_licences.json` has a `higgsfield` entry that passes the same check as a
    taken-in model's service, `register_art.py` writes no sidecar for a textured scripted model and prints what is
    missing, and `approve` refuses it, recording nothing. Once the entry passes, the sidecar names both licences
    (`LicenseRef-PFS-Proprietary AND <the Higgsfield id>`), each yes/no fact is the stricter of the two, and the
    model still needs your approval to be released. Proven in a scratch copy with a made-up entry; never run against
    the real library. The eighteen palette sidecars come out byte-identical. The shell's and counter's summaries now
    describe the room as built (14 x 10 x 3.6 m; a 4.6 m counter with three empty shelves). Cost if wrong: the two
    textured models cannot be filed until you give the Higgsfield facts; their sidecars on Q: today still describe the
    old 9 x 7 m room.
48. **Registration carries on past a missing model, a full build prunes, and a duplicate library id is refused.** A
    missing `.glb` or `.blend` is that model's failure (the message names `build`, or `intake` for a taken-in model)
    and the rest are still filed. A full `art.ps1 build` removes from `models.json` every scripted model no builder
    makes any more and prints it; it never removes a taken-in model, and a `-Only` build removes nothing (selftest
    case `prune`). Registration refuses a model whose library id already has a sidecar in another folder of
    `Q:\PFS-Media\source`, naming both paths: Stage B's new chest would otherwise be filed beside the old chest's
    sidecar under the same id. The search covers `source` only, not the whole media drive. Cost if wrong: you retire
    the old tavern sidecars before Stage B's chest can be filed.
49. **`modelsFitTheirBodies` (art) checks that the Blender models still fit the bodies players collide with.** The
    shell model's bounds must match the room's inside grown by what the model may stand outside it, and the counter
    model's must match the counter and shelf bodies, each face within 2 cm; every lantern's top must be within 5 cm of
    the beam straight above it. The allowances are named constants copied from `tavern.py`: 0.06 m behind each wall
    (`BOARD_T`), 0.04 m below the floor (`FLOOR_T`), 0.04 m above the ceiling (the wall backings reach `Z0 + H +
    0.04`; the brief said `BOARD_T` for every plane, which would put that face exactly on the 2 cm edge), and 0.095 m
    behind the shelf body (the shelf uprights run back to the wall; the brief named no counter allowance, and without
    it the key fails on today's correct models). Breaks: the room 0.1 m wider, the counter body 0.1 m longer, one
    lantern moved 0.5 m along z: each fails. Cost if wrong: each allowance is an exact expected offset, not slack, so a
    wrong one makes the key fail on correct models; it does not hide drift. What the key leaves unchecked is the
    inside of each model: the shelves' back board against the shelf body, the shelf-top heights, and the posts.
50. **`shellShowsNoBackground` counts green-dominant pixels**, green above both red and blue by more than 0.05,
    instead of pixels within 0.1 of pure green, so a hairline seam blended by 4x MSAA still counts. The old palette
    chest (the only green thing in the room) is hidden for the read. Today's room reads at most 0.0000 green excess
    at every pose; the gappy models of commit 40cc8f6 count 2,965 to 5,109 pixels a pose at a margin of 0.1 (48 to
    1,896 with the old rule) and leave blended pixels up to 0.094 below it, hence 0.05. Cost if wrong: none seen.
51. **`greyboxRoomIsReadable` (grey box)**: the floor directly under each lantern must read with its brightest channel
    between 0.15 and 0.65, and the far wall at 1.5 m from the door between 0.15 and 0.37. As committed they read 0.455
    to 0.486 and 0.266; with the art lamp numbers in grey box (the break) 0.828 to 0.901 and 0.471, and the key fails.
    (Its first version read a floor point between lantern pools with a 0.85 ceiling and did not fail under that break;
    the coordinator had the bounds re-chosen from the readings.) Cost if wrong: none seen.
52. **The tavern door's collider sits flush with the wall** (art look). It stood 0.08 m into the room in front of the
    recessed drawn door, an invisible step. With art it now sits inside the wall body, its face on the interior plane;
    grey box is unchanged. `spotsAreClearOfBodies` still passes. No key reads the door's position. Cost if wrong:
    none seen.

## Stage B: the props and the dressed end

You said "Yes, start props" on 2026-11-26 after seeing the Stage A room, and set the Tripo cap for this stage at
500 credits ("Up to 500 (Recommended)").

**What was made.** Thirteen props, each from one of your approved concept pictures, by Tripo: HD v3.1, single image,
2K texture, PBR off, face limit 3,000, one try each, no redos. Spend: 325 credits counted by the reference rule (15
for the model plus 10 for the 2K texture, a prop), against your cap of 500. What Tripo actually charged is not known:
no response showed a price, and the connection cannot read the balance. `TODO(joel):` the real charge, if you want it
recorded. All thirteen were taken in by the intake, each twice with identical bytes. Twelve stand in the room; barrel B
does not (item 57).

**Grades** (the Task 7 implementer's, from the review sheets beside each picture; the reviewer agreed except for
barrel B and the rope):

| Prop | Size as built, w x d x h (m) | Triangles (budget) | Grade, and the note |
|---|---|---|---|
| chest | 0.9 x 0.65 x 0.7 | 2,752 (3,000) | good as is |
| barrel A | 0.62 x 0.62 x 0.9 | 2,918 (3,000) | good as is |
| barrel B | 0.62 x 0.62 x 0.9 | 2,858 (3,000) | usable with a note: Tripo mirrored its tap onto the back. Not placed (item 57) |
| crate | 0.6 x 0.6 x 0.6 | 2,748 (3,000) | good as is |
| stool A | 0.38 x 0.38 x 0.48 | 1,470 (1,500) | usable with a note: a thin fused sliver by one leg; its seat planks smoothed into a dish |
| stool B | 0.38 x 0.38 x 0.48 | 1,470 (1,500) | good as is |
| round table | 1.3 x 1.3 x 0.75 | 2,924 (3,000) | good as is |
| tankard A | 0.12 x 0.16 x 0.16 | 784 (800) | usable with a note: the handle points front to back in the model, so the front view is a plain stave body |
| tankard B | 0.165 x 0.2 x 0.16 | 784 (800) | good as is (handle front to back, as tankard A) |
| bottle A | 0.09 x 0.09 x 0.30 | 784 (800) | good as is |
| bottle B | 0.135 x 0.135 x 0.24 | 784 (800) | usable with a note: duller and darker than its picture |
| bottle C | 0.09 x 0.09 x 0.30 | 784 (800) | usable with a note: the diamond label is mirrored on the back and its edges stand out as small fins; the most stretched prop (stretched by a factor of 1.139 wide; 12.2 percent off the spec by the intake rule's measure) |
| rope | 0.5 x 0.5 x 0.18 | 2,982 (3,000) | good as is to the implementer; to the reviewer the frayed end is a blob (usable with a note), so it is turned away in both placements; the coil on the barrel by the chest reads like a basket rim |

Both tankards' handles point front to back in the model, so the yaw each one is placed at sets where its handle faces.
Thirteen props out: 24,042 triangles, one of each. None was graded "needs a new generation".

### Decisions on the props

53. **Three props follow their pictures, not the plan's first sizes.** The intake refused the round table, tankard B
    and bottle B: each was more than 15 percent off the plan's size (table +31 percent wide; tankard B +39 and +26;
    bottle B +86 and +90). The plan's sizes were the controller's numbers; the pictures are what you approved ("they
    look good ... for now, perfect"). This set aside one of the design's own calls, its call 4: "A generated prop
    within 15 percent of its game size is stretched to fit; outside that it is redone." Redoing would have meant new
    pictures at the plan's sizes and new generations, against pictures you had approved; changing three numbers cost
    nothing. So the sizes changed to the pictures' proportions: table 1.3 x 1.3 x 0.75 m,
    tankard B 0.165 x 0.2 x 0.16 m, bottle B 0.135 x 0.135 x 0.24 m. All three still fit where they go (the shelves
    are 0.24 m deep with 0.365 m clear). The table reads large to the implementer, beside 0.48 m stools, and normal to
    the reviewer (a 0.48 m seat to a 0.75 m top is a normal ratio). A smaller table means a new generation. Cost if
    wrong: three spec lines and the table's body; no credits were spent.
54. **Budgets as built:** chest, barrels, crate and table 3,000 (none needed reducing); stools 1,500; tankards and
    bottles 800; the rope 3,000, because at 1,500, 2,000 and 2,500 the reduction collapsed its frayed tip and the
    intake refused it for shrinking. Lower budgets for the chest, barrels and crate were not tried. Cost if wrong:
    about 1,400 more triangles per barrel or crate than needed.
55. **Which way each prop faces** came from a sweep in 5-degree steps for the best fit: barrel A -95, stool A -95,
    stool B 0; the rope -90 and barrel B -135 for the picture's view among equal fits; tankard A 0 (handle back)
    rather than 180. Cost if wrong: a new GLB with a new hash; nothing is approved yet.
56. **A spec now records the generation settings** (`made_with.settings`), which the spec format did not have. It
    holds the settings sent to Tripo and what arrived; registration does not read it. The spec table in
    `tools/blender/intake/README.md` now names it. Cost if wrong: an unused field; deleting it changes no GLB.
57. **Barrel B is not in the room.** Tripo mirrored its tap: the model has a second tap directly behind the first.
    The first placement hid it between the wall and the crate. The reviewer asked whether it shows from on top of the
    crate or a barrel (a player jumps 0.97 m; the crate top is 0.6 m, a barrel top 0.9 m). The rule, set before
    looking: pictures from eye height on the crate, on barrel B and on barrel A; if the tap shows in any, barrel B
    goes. It showed from on top of the crate and from on top of barrel B itself. Two barrel A's now stand in the
    corner, the second turned 90 degrees so it shows a different face. `tavern_barrel_b.glb` stays in the repo,
    unplaced. Making it again is your decision: the sound way is a back-view picture and a two-view generation, about
    25 Tripo credits by the reference rule plus one or two Higgsfield credits; a second try from the same single
    picture may mirror the tap again. Cost if wrong: the bar end has one barrel shape instead of two.
58. **Between the Task 7 and Task 8 commits the game drew the new chest wrongly** (palette colours, sunk into the
    floor). Task 8 fixed it straight after. Cost if wrong: one broken-looking chest in any picture taken on 4b46d95 or
    3e26483.

### Decisions on the dressed end

59. **The layout.** 56 rows in `TavernBuilder.Dressing`, all in the bar half of the room (54 as first handed over;
    the final fix wave added two crates, item 71):
    - 14 with colliders, which players bump into: three barrels and three crates (two barrels and a crate in the
      corner past the counter's far end, one barrel by the chest, a crate behind each end of the counter), the round
      table under the window on that side with four stools round it, and three stools at the counter front.
    - 42 without colliders: 30 bottles and tankards on the three shelves, 6 on the counter top, 3 on the table, a
      bottle on the crate, and two ropes (one on the floor in the corner, one on the barrel by the chest).
    - The middle of the room and the chest's corner are left open, so the chest's camera keeps its room. A counter
      stool that came within 0.3 m of the way from a spot to the chest was left out.
    Cost if wrong: placement only; rows are data. A collider row moved into a way or onto a spot is caught by a key;
    the 0.6 m clearances round Stage A's light read points are not.
60. **No candle lights.** The plan allowed a few, without shadows, if the dressed end read dark. It did not read dark
    to the implementer, and no candle model exists, so none were added. Cost if wrong: a look; candle lights are a
    few lines in `TavernBuilder.cs`.
61. **The chest is 0.9 wide, 0.65 deep and 0.7 m tall now**, and the stand points beside it moved up with its lid
    (offset 0.65, was 0.55), so a player arrives 0.05 m above the floor as before. Cost if wrong: none seen; left at
    0.55 the player would drop 0.15 m on arrival.
62. **The chest's camera now checks its sight from knee to head** (0.2 to 2.0 m above the feet, was 0.85 to 1.35),
    and its key looks at the sailor's knee, middle and head. This changed `LooksChest.cs`, which the plan's file list
    left out but its own step required. The fallback facing, used when no facing is clear, still ignores sight. Cost
    if wrong: where the corner is crowded, opening the chest may turn you further than before.
63. **Grey box shows the dressing's bodies as plain shapes** (barrels in the hull colour, the crate in crate tan, the
    table and stools in plank colour) and nothing that has no collider. Cost if wrong: colours only.

### The checks added in Stage B

64. **Four new keys in `tavern-room`:** `dressingLoadedUnlessGreybox` (every row is there, with its model in the art
    look), `dressingLeavesTheWaysClear` (straight lines from the eight spots to the board and the chest hit nothing),
    `smallPropsRestOnSomething` (each prop without a collider stands on a body) and `dressingDrawsItsTexture` (every
    prop wears its own textured material, and from the bar-end picture's pose at least 10 prop middles show and none
    is magenta). Each was shown failing under a deliberate break. Cost if wrong: their weak halves are under "What no
    check covers".
65. **`shellShowsNoBackground` hides the chest and every dressing prop for its read.** It counts green-dominant
    pixels, and the new chest is green. It is a check on the shell and the bar; it was proved again with one wall part
    switched off. Cost if wrong: a gap behind a prop would not be seen, which the prop hides from the player anyway.
66. **`modelsFitTheirBodies` also checks the chest and every dressing body with a collider** (model against body,
    2 cm, in the body's own frame). Every face measured 0.0000. Cost if wrong: one more loop in a key.

### Decisions made while handing over

67. **Registration was a dry run only.** None of the three things it needs exists yet: your licence facts, the
    incoming files moved out of `_intake`, the old tavern sidecars retired. Licence facts are yours alone. Cost if
    wrong: nothing is filed in the media library until you supply them, which is the rule.
68. **The concept pictures' prompts were not filled into the specs.** Their Higgsfield job ids are listed instead
    (under "Registration: the state you inherit"). Registration is blocked on you anyway. Cost if wrong: one more step
    at registration time.
69. **The four `slice-*.png` pictures** have panels "before", "stage A", "now" and "concept B". "Before" is left out
    where no picture of the old room from that view exists: there is none for the bar end or for looking back at the
    door. The old bar picture was not used for the bar end, because it is a different view. "Stage A" is the empty
    room as built at the end of Stage A's final fix wave (a `tavern-room` run on that build, the same room and light
    as the `stage-a-*.png` pictures), taken at full size rather than cropped from those sheets; for the bar end it
    is Stage A's bar view, the nearest pose. "Now" comes from a `tavern-room` run with art, on the build the final
    run used. It was run on its own straight after the full run, because the full run clears each scenario's
    pictures when the next one starts. Since the final fix wave, "now" shows the room with the fix wave's layout
    (item 71). The HUD's network address is covered with a flat patch in every game panel,
    as in Stage A. Cost if wrong: four pictures recomposed.
70. **The small clean-up from Task 7's review** (two dead register entries for the old scripted table and barrel, which
    left two entries both named "Round Table"; the spec table now names `made_with.settings`) was its own commit,
    af200ea. Cost if wrong: one small commit.

### The final fix wave: walled-in floor

71. **The dressed room as first handed over had two pits, and a walled-in patch of floor.** They were found by the
    final review, by arithmetic on the colliders, not by any check. Behind each end of the counter, past the shelf's
    end, was a 0.9 m wide pocket of floor between the wall and the counter's back. The end barrels closed each one, so
    a player who stepped off the back of the counter there (from a stool to the counter, then off) dropped into a
    0.9 x 0.63 m pit. The counter (1.1 m) is above the 0.97 m jump, so the only way out was onto the 0.9 m barrel top.
    A new key, `noFloorIsWalledIn` in `tavern-room`, was written for this. As first written it took points 0.1 m
    apart over the floor and one capsule, the controller's bare radius (0.3 m) and height, for both questions: a point
    was standable when that capsule fitted there, and every standable point had to be reachable from spot 0. On the layout as handed over it failed in both looks and found three regions: the two
    pits (2 points each, about (-6.55, 0, -2.0) and (-6.55, 0, 2.0)) and one the review had not named, 222 points
    about (-5.50, 0, 3.79). That third one is the floor between the corner barrels and the round table. The counter
    stool at z 1.95 stood 0.58 m (corner to corner) from the table's collider, so the only walking way in or out was
    the 0.63 m gap between the table's north stool and the door wall. (The stools are 0.48 m, so a player could also
    hop over.) The fix is rows only:
    - a crate behind each end of the counter, at (-6.55, 0, +-2.0), filling the pocket. The floor left round it is
      0.15 m wide or less, so nobody can stand there. From its lid (0.6 m) the counter is a 0.5 m hop up and the
      barrel a 0.3 m hop. The shelf starts 0.9 m up, above the crate. The end barrels did not move.
    - the round table, its four stools and the three things on it moved 0.4 m toward the room's middle (table at
      x -3.6, under the window). The gap from the counter stool to the table is now 0.85 m.
    After the change that key found every standable point reachable in both looks (10,803 of 10,803).
    Cost if wrong: two crates and a table 0.4 m further out are a look you may not want; any other layout must keep
    the key true.
    **What that first key missed (run, characters plan task 4b):** it found the three regions because grid points
    happened to land in them: each pit's patch a capsule fits on was only centimetres wide, and the grid's points at
    z +-2.0 sat on its edge. The same pit moved 5 cm (the shelf's end at 1.75, the end barrel at 2.69, no crate) passed
    it, and so did a patch closed but for a 0.68 m gap.
    **Measured, and re-measured on every run by the `controller-gaps` scenario** (2026-11-27; the scenario's header
    gives the method): the real player, its CharacterController (radius 0.30, skinWidth 0.08, stepOffset 0.30, height
    1.70) moved by the game's own walking and gravity under scripted input, between temporary boxes on the tavern's
    clear floor, widths bisected in 0.02 m steps. It walked through a 0.62 m gap between two 2 m boxes and not a 0.60 m
    one, centred and 0.1 m off centre alike. Placed just above two 1.2 m boxes with no input, it fell into a 0.62 m
    slot and stayed perched on the edges of a 0.60 m one, for a slot 1.5 m long and open at both ends and for one closed
    to 0.9 m alike. Dropped into the open 1.5 m slot 0.62 m wide, it walked out of either end. The skin does not narrow
    what it walks through; the line lies between 0.60 and 0.62 m for both.
    **Measured on the room:** the real player, put at one end of the strip between the round table's north stool and
    the door wall (feet at z 4.685) and driven along it, walked through to the other end, both ways, without being
    deflected (its z never changed; with its centre 0.315 m from each side and a 0.08 m skin it likely touched them).
    It did so on the room as it now stands and on the layout as first handed over.
    **What the key does now:** points every 0.01 m and two capsules of the player's height. Walkable is radius 0.31
    (half the 0.62 m walked), flood-filled from the walkable point nearest spot 0. Might hold a body is 0.3029 (half
    the 0.62 m dropped into, less half the grid's diagonal, so a sample lands wherever the player was measured to fit,
    within the measurement's 0.02 m resolution). Every point that might hold a body must lie within 0.05 m (flat) of a
    reached walkable point. `tavern-room` also reports the controller's radius and skin (`controllerRadiusM`,
    `controllerSkinM`); `controller-gaps` reports those with its step, height and scale, and fails if the two gaps it
    measures move more than 0.011 m from the key's. Results (run): the room as it now stands passes in both looks; the
    layout as first handed over fails with the two pits only (168 points each about (-6.50, 0, +-1.98)), and its corner
    floor passes. A closed pocket 0.66 m wide off the old grid, a patch whose only way out is 0.58 m, and the review's
    trap (a 0.58 m mouth in a thin wall, an alcove 0.42 m deep behind it) fail it; a patch whose only way in is 0.66 m,
    square to the grid or at 45 degrees, passes it.
    **What that says, marked:**
    - The strip is 0.630 m at its narrowest by arithmetic (one rotated box corner of the north stool, at yaw -10,
      against the door wall's plane). That the player walks it is measured (above).
    - So the corner region on the layout as first handed over had a walking way in and out along that strip, and was
      never walled in (measured). Its failure under the 0.05 m key (1,072 points) came from the grid: no row of samples
      fell in the strip's narrow band of walkable centres (0.01 m wide for that key's 0.31 radius; arithmetic), and the
      same layout passes the corner floor under the 0.01 m key (run on `6965675`). That the first key's failure (222
      points) came from the grid too is inference, not measured: that key sampled every 0.1 m and was never re-run on a
      finer grid (its band was 0.03 m wide for its 0.30 radius; arithmetic). Moving the table group
      0.4 m was therefore likely not needed; it stays, it does no harm.
    - The two pockets behind the counter's ends were 0.63 m wide by arithmetic from the colliders, wider than the
      0.62 m slot the player was measured to drop into, so a player could have dropped in, and the two crates were
      needed. The margin is only 0.01 to 0.03 m, and the measured slot had level 1.2 m sides where the pocket's are the
      counter (1.1 m), the barrel (0.9 m) and the wall; that shape was not measured.
    - The corner region's other opening, 0.58 m from the counter stool to the table (arithmetic), is narrower than the
      0.60 m that stopped a walk (measured), so it was no way in.

### The dressed end, in numbers

- **56 rows**, 14 with colliders (3 barrels, 3 crates, 1 table, 7 stools) and 42 without (30 on the shelves, 6 on
  the counter, 3 on the table, 1 on the crate, 2 ropes). Twelve models are placed: eleven kinds in the rows, and the
  chest, which is not a row but hangs on the chest's own body. Barrel B is the one taken-in model not used.
- **Triangles as placed:** 86,040 drawn under the room in the art look, of them the dressing 67,536 (the log line of
  `tavern-room` in the final fix wave's run). Before that wave's two crates it was 80,544 and 62,040. The style
  sheet's aim is under 150,000. The count is every mesh under the tavern's root; sailors, the HUD and knives in the
  board are not in it.
- **Frame time in the tavern** (`tavernFrameMs`, median of 240 frames from the door, 1600 x 900 windowed, one player,
  this PC only):

| | Before dressing (Task 8, three runs on 3e26483) | After dressing (Task 8, three runs on 794dc4c) | Task 8's fix round, one run (88f8f65) | Task 9's final run (af200ea), one run each | Final fix wave's run (3035e1d), one run each |
|---|---|---|---|---|---|
| Art look | median 2.61 (2.58, 2.61, 2.85) | median 2.92 (2.92, 2.98, 2.63) | 2.75 | 3.03 in `all`; 2.84 in the picture run | 2.35 in `all`; 2.29 in the picture run |
| Grey box | median 1.55 (1.80, 1.55, 1.47) | median 1.83 (1.99, 1.77, 1.83) | 1.35 | 1.61 in `all -Greybox` | 1.23 in `all -Greybox` |

  By Task 8's retaken medians the dressing costs about 0.3 ms a frame in both looks. Task 8's first after-dressing
  art set (2.57, 2.57, 3.44) was thrown out for its spread; it showed almost no cost. So the cost is about 0.3 ms or
  less, and not well measured. Each reading is the median of 240 frames; the columns marked "one run each" are one
  run, not a median of three runs. Run-to-run spread on this PC is up to about 0.9 ms. All are far inside the
  16.6 ms of 60 frames a second.
- **Frame time at sea** (`seaFrameMs` in `dinghy-look`, one run each): art 1.16, grey box 0.94 in the final fix
  wave's full runs (Task 9's read 1.20 and 0.71; Task 8's 1.76 and 0.69). The tavern is off at sea.

### Fullness against concept B

Concept B is full of things the slice does not have. No candles, rugs, hanging nets or wall dressing (maps, the
ship's wheel, flags) exist as models, no candle lights were added (item 60), and the walls are bare plaster. The
concept also packs props tighter and higher: barrels stacked against the bar, a barrel on the counter's end, crates
in the foreground. Only the bar half of the room is dressed; the middle and the half opposite the bar (+x) are open
floor, as Stage A left them. The concept's camera is lower and closer than any of the game's pictures.

### Registration: the state you inherit

The registration dry run on this task's code (`register_art.py --dry-run`, nothing written): **15 filed, 15
failed.**
- The 15 palette models would be filed as before (bucket, three clouds, crate, five hats, sailor, Scuttler, board,
  knife, lantern), each keeping its status.
- `tavern_shell` and `tavern_counter` are held at review with no sidecar: no `higgsfield` licence facts (item 47).
- Twelve taken-in props are refused, each for three reasons: `made_with.prompt` is empty; there are no licence facts
  for `tripo` in `tools/blender/intake_licences.json` (the file does not exist); the incoming file is still under
  `Q:\PFS-Media\source\_intake\shipfaced_tavern_props\`.
- The chest is refused first for another reason: its library id `shipfaced.tavern.chest` is already filed by the old
  scripted chest's sidecar under `Q:\PFS-Media\source\environments\tavern\shipfaced_tavern\`. The dry run stops at that
  reason for the chest; by Task 7's reading of the script, the three reasons above would refuse it next.

`made_with.prompt` is empty in every spec because picture-to-3D has no text prompt. Registration wants the prompt
of the concept picture instead. Those prompts can be read back from Higgsfield by job id; they have not been filled
in. Sheet order 1 to 13: 7b41aaf7, 958cf452, b8763a7c, b9d87240, 69461708, 5f6d2a01, 3023e365, 700a1a26, 27fad02b,
9cb35bdf, aa38b61b, 71f08dfb, 263fb890. The chest as built is option B, job c6010b0e.

What you must supply to unblock it is under "Things only you can decide or supply".

### The final run of the slice

All on commit 3035e1d, the final fix wave's code commit (`build` on it; no `setup`, since no model, shader or
material changed). The commit after it changed documents and pictures only.
- EditMode tests: **96 of 96**.
- `all` with art: **34 of 34**. `tavernFrameMs` 2.35, `seaFrameMs` 1.16.
- `tavern-room` with art on its own, for the pictures: passed. `tavernFrameMs` 2.29. Triangles 86,040, of them the
  dressing 67,536. `noFloorIsWalledIn`: 13,761 floor points tried, 10,803 standable, 10,803 reached from spot 0.
- `all -Greybox`: **34 of 34**. `tavernFrameMs` 1.23, `seaFrameMs` 0.94.
- `carry-fling`, which failed once in Stage A, passed in both full runs, so it was not re-run.
- Not run again in the fix wave: the art selftest and the registration dry run (no art tool or model changed). Their
  last results are 59 of 59, and the dry run as above.

Earlier: Task 9's final run, on af200ea: tests 96 of 96, `all` 34 of 34 both ways, art selftest 59 of 59.

## Things only you can decide or supply

- `TODO(joel):` what Tripo actually charged for the thirteen props. You set the cap at 500 credits; 325 were counted by
  the reference rule. No response showed a price and the connection cannot read the balance, so the real charge is
  not known to the agents.
- `TODO(joel):` is the 1.3 m round table right, or should it be smaller (a new generation)? (Item 53.)
- `TODO(joel):` make barrel B again or not (about 25 Tripo credits by the reference rule plus one or two Higgsfield
  credits, from a back-view picture and a two-view generation). (Item 57.)
- `TODO(joel):` the five "usable with a note" props (tankard A, stool A, bottles B and C, the rope): keep, or redo.
- `TODO(joel):` should the room be fuller, like concept B? Candles, rugs, nets and wall dressing would be new models
  and new spend; candle lights are code. (Item 60.)
- `TODO(joel):` to let registration file the thirteen props, all of these (none can be done by an agent):
  1. licence facts for `tripo` (and `higgsfield`, below) in `tools/blender/intake_licences.json`, with an evidence
     file under `Q:\PFS-Media\source\_library\provenance\`;
  2. the thirteen incoming files moved from `Q:\PFS-Media\source\_intake\shipfaced_tavern_props\` to
     `source\_thirdparty\tripo\shipfaced\` (then the specs are pointed there and the intake run again);
  3. the old tavern sidecars retired (below), which frees the chest's library id;
  4. the concept pictures' prompts in each spec's `made_with.prompt`; an agent can read them back from Higgsfield by
     job id once you say so (listed under "Registration: the state you inherit").
- `TODO(joel):` read the Higgsfield terms. They cover the six shared textures, which ship on every textured model
  (the room shell and the counter today). No textured model should be approved to ship until then.
- `TODO(joel):` a `higgsfield` entry in `tools/blender/intake_licences.json` is now what lets any textured model be
  filed or approved at all (item 47); the shell and counter wait on it.
- `TODO(joel):` retire the old tavern sidecars on Q: (`source/environments/tavern/shipfaced_tavern/`, filed
  2026-11-25 for the old room) before Stage B's new chest can be filed under the same library id (item 48). No agent
  touches them.
- `TODO(joel):` read the Tripo terms for your plan. The agents read only Tripo's help pages, not its binding terms.
  Thirteen Tripo models are now in the repo and twelve stand in the room; none should be approved to ship until then.
- `TODO(joel):` fill `tools/blender/intake_licences.json` with the licence facts per service (the template is in
  `tools/blender/intake/README.md`). No agent may invent one. The check stops blanks and placeholders; whether the
  facts are true is yours to know.
  - What registration checks: every fact is present and of the right type; text is not empty and does not start
    with "TODO"; the yes/no facts are true or false; the dates are real dates; the terms address starts with http://
    or https://; the engine list uses known engine names; each evidence file named under
    `source/_library/provenance/` exists in the media library; an unknown key is reported as a likely typo.
  - What it cannot check: that the words match what the service's terms say; that the address is the right page;
    that the spdx text is a real licence name; an evidence path that climbs out of the folder with "..". A licence
    entry of the wrong shape (not a set of named facts) makes the script crash with an error instead of refusing
    with a reason.
- `TODO(joel):` name the weakest PC the game must run on. Frame times exist for this PC only.
- `TODO(joel):` should the room be darker? (Item 1.)
- `TODO(joel):` how many lanterns should cast shadows? Eight at 256 px a face are soft and blurry; fewer would be
  crisper. (Item 2.)
- `TODO(joel):` the lantern glass: keep the glowing flat yellow, or remake the lantern so it reads as glass. (Item 4.)
- `TODO(joel):` the plaster and bar-front colour, from the pictures. (Item 3 and "The colour pass, measured".)
- `TODO(joel):` yes, no, or what to change, on the slice as a whole: the room and the dressed bar end, from the
  `slice-*.png` pictures and the build. On the Stage A pictures your words were "Yes, start props". The room's look
  questions (how dark, how many lanterns cast shadows, the lantern glass, the plaster colour) are still open, and the
  dressed end has not been judged.

## What no check covers

No automated check covers anything in this list. Most of it has not been done by anyone at all. Entries marked
**partly checked** had something less than a check: a trial run, a reading of the code, or a look at pictures; the
entry says what.

- **A person walking the new room**, with real keys and mouse, and how the bigger room feels to wait in.
- **More than one player in the room's light**: how lanterns light and shadow a crowd of eight sailors, and the frame
  time with them. Frame time was measured with one player.
- **Any PC but this one**, any resolution but 1600 x 900 windowed, and fullscreen.
- **The sea under Forward+ beyond the scenarios passing.** Partly checked: one sea picture compared with the build
  before Forward+ at five points (item 22), and the sea frame time before and after (the frame-time table).
- **glTFast's own shaders under Forward+.** Nobody read their source: reads under `game/Library` were refused to the
  implementer and to the reviewer. The only evidence is that every lantern measurably lights the floor and the wall.
- **Gaps in the room from camera spots other than the six the check uses**, and from behind the bar. A player cannot
  stand between the counter's back and the shelves (0.56 m, less than the player's 0.6 m). Behind each end of the
  counter, past the shelf's end, there was room to stand until the final fix wave; a crate now fills it (item 71).
- **A picture of a sailor lit and shadowed by the lanterns.** The five room pictures have no sailor in them.
- **The host leaving a session from ashore** is checked for the ambient light only, not reflections.
- **A real Tripo model in the game, seen by a person.** Partly checked: since Stage B, twelve stand in the room and
  pass every key; they have been seen only in automated pictures, by agents.
- **Registration of a taken-in model into the real media library.** Partly checked: dry runs only, the passing one in
  a scratch library with test values. The real dry run refuses all thirteen props today (see "Registration: the
  state you inherit").
- **Whether the same bytes hold on another machine or another Blender version.**
- **Whether every way a session ends raises the event that restores the sea's light.** Partly checked: the paths were
  traced by reading the code; the two paths the scenarios pass through are checked by `seaLookRestored`.

Added in Stage B:
- **A person walking the dressed room**: snagging on the stools and the table, and whether the gap between the corner
  barrels and the table is comfortable to walk through.
- **Whether a 0.9 m barrel top can be reached** with the 0.97 m jump from the floor, and what a player sees standing
  on it. Since the final fix wave nothing depends on it: no floor is walled in, and the crates behind the counter's
  ends are a 0.3 m hop below the barrels.
- **Props seen from on top of furniture, in general.** Only barrel B's corner was looked at from above (that is how
  its mirrored tap was found).
- **More than two players in the bigger room**: every scenario has one or two.
- **The look on another PC.**
- **The 0.6 m clearances between the props and Stage A's light read points** were set and checked by hand (a reviewer
  recomputed 0.667, 0.667 and 0.68 m); no key holds them. Stools 8 and 9 overlap the table's collider by 0.015 to
  0.02 m at their corners (static bodies, harmless).
- **The weak half of `dressingDrawsItsTexture`**: its pixel half has never been shown catching magenta, reads prop
  middles that may be hidden behind something else, and depends on the bar-end picture's pose. The material half is
  the real guard.
- **The weak half of `smallPropsRestOnSomething`**: its shelf branch accepts any of the three shelf heights anywhere
  in the shelf's footprint (the wrong shelf, or inside an upright, would pass); its ray tests only under the middle
  of a prop's base. The shelf branch was shown failing once, in the final fix wave: a shelf bottle lifted 0.1 m.
- **A prop hanging over a table's edge** passes, as long as the middle of its base is over the table.
- **Tankard handles "side-on to the room"** is by yaw arithmetic; in the pictures the handles are too small to judge.
- **Whether the two barrel A's side by side read as clones** to a person walking past. Judged from one picture.
- **The grey-box pictures of the dressed room** were not all opened by anyone.

## Known small issues

Found in review and not fixed.

The kit and the textures:
- `glb_textured`'s docstring says JPEG, but a PNG image passes through as PNG (taken-in images are saved as JPEG, so
  this matters only for a scripted model given a PNG texture).
- Two comments still say "ACTIVE wrote white"; the fact that matters is one mesh per material.
- Some `check_textured` branches were never exercised alone (metallic by link, bump into Normal, zero UV sets); the
  shared-texture check is by material name only.
- `textures.material` reuses any material named `tex_<name>`.
- `build_art.py` holds several hundred lines of selftest fixtures and a GLB reader.
- `tex_room_timing` asserts no time limit.
- `check_textured` requires a library id for taken-in models too (the intake sets it).
- The validator's centre-rule message prints the height (`lo.z`) when the failure was in x (older code).

The room model:
- `_wide_uv` repeats the kit's projection to change the tile size; `_front_paint` copies the kit's private wood-tint
  ranges, so the counter will not follow a change to them.
- The validator's parts check accepts a named part empty with no meshes.
- The plaster's stains are faint; big panels look a little flat.
- The Blender gap check is not in the repo; the in-game check replaces it.
- The counter has 43 triangles left in its budget.
- A stale comment at `tavern.py` lines 419 and 420 ("0.9 reads honey-brown").
- Comments say every backing uses `BACKING_TINT`, though the floor underlay keeps its own colour; `_wall_model`'s
  docstring does not mention the backing.
- If the plaster reads rosy in the game, Task 2's implementer suggested a tint of (1.0, 0.92, 0.88) between the two
  tried. (In the Stage A pictures it reads tan, not rosy.)

The game:
- `shellShowsNoBackground` puts the sky back outside a try/finally, so a cut-off run would leave it hidden for later
  pictures.
- The chest camera's fallback facing, used when no facing has a clear sight of the sailor, ignores sight. (Since
  Stage B the sight check runs from knee to head, 0.2 to 2.0 m, and the key casts three rays: item 62.)
- Commit `e9c6b34` was never compiled on its own.
- No key guards the sun blockers' 0.25 m offset; art casters keep shadow casting on with the renderer off.
- The glass swatch index 15 is copied from the palette (append-only, so it holds); the glass-mesh cache is never
  cleared; the lantern-light and frame-time reads have no finally-style restore.
- `seaLookRestored` cannot fail in grey box; one literal is duplicated; the session-end copy is reported by the
  joiner only.

The intake:
- Image shrinking assumes 8-bit images.
- Some messages are confusing: a ratio line in the reduction, a budget message that says "whole number" but refuses
  under 12, sidecar notes that always say "reduced to budget".
- `supported_extensions()` leans on the importer's internals and could crash outside the intake's own error after a
  Blender upgrade.
- `-Only ","` takes in every spec instead of none.
- Reduction can make an axis grow (up to 4.5 percent on the test sphere); growth is scaled back and never refused
  (item 34).
- The refusal case at budget 20 depends on this Blender's reduction output (item 34).
- The licence check accepts an evidence path containing "..", any http(s) address as the terms address, and any
  non-TODO text as the spdx name and the words; a licence entry that is not a set of named facts crashes instead of
  being refused.
- Welding vertices after the join dropped 6 triangles from one trial barrel (harmless; counts are not kept exactly).
- An awkward `kw is None` sentinel in the repeatability test's fixtures.

Stage B (found in review and not fixed):
- The rope's frayed end became a blob (turned away from view in both placements); stool A's seat planks smoothed into
  a dish.
- The rope coil on the barrel by the chest reads like a basket rim (cosmetic).
- `art.ps1 validate` reports ok=19 against 17 scripted entries in the manifest. Explained in the final fix wave by
  reading `tools/blender/build_art.py`: it counts the 17 scripted models plus the two variant sheets
  (`scuttler_variants`, `sailor_variants`), which count as passed when nothing is written. Not a fault.
- `ChestLidTop = 0.65f` in `TavernScenarios.cs` is a second copy of the chest's height, and its comment still says
  the stand points follow the chest. It should be derived from `ChestCentre`.
- The magenta half of `dressingDrawsItsTexture` has never been shown catching magenta and reads hidden middles; the
  material half is the real guard. Its dependence on the picture pose is noted where it is called, not at `BarEndAt`.
- The shelf branch of `smallPropsRestOnSomething` accepts any shelf height anywhere in the shelf's footprint (a
  bottle lifted 0.1 m fails it, as the final fix wave showed; one lifted 0.4 m, onto the next board's height, would
  pass); its ray branch tests only under the middle of the base.
- The 0.6 m clearances from Stage A's read points are by hand; stools 8 and 9 overlap the table's collider by 0.015 to
  0.02 m at their corners (static bodies, harmless).
- The lantern panes draw as flat saturated yellow (item 4; a reviewer noticed it again in Stage B).
- The main body of the Task 8 report still describes barrel B as placed; its fix-round section supersedes it.
- Three grey-box pictures retaken in Task 8's fix round were not opened by anyone.

Found in the final review of Stage B and not fixed:
- The round table's box collider overhangs its round top by 0.27 m at each corner (barrels 0.13 m, stools 0.08 m).
  A player bumps air on the diagonals and can stand on air at the table's corners. It matters more once things are
  thrown.
- Gaps in the keys: no key checks a collider row's base height (a floating barrel passes every key); a small prop
  over a round body's box corner passes while drawn in mid-air; the ways are straight lines; no key keeps a row
  inside the room; the grey-box branch of `dressingLoadedUnlessGreybox` was never broken.
- `ShelfX` in `TavernBuilder.cs` retypes two numbers that exist as `ShelfOffWall` and `ShelfD`.
- `register_art.py --approve` refuses a textured scripted model without licence facts, but would record an approval
  for a taken-in one. Nothing is filed, so "released" stays out of reach either way.
- `docs/art/review/tavern_table.png` and `tavern_barrel.png` are sheets for models no longer built.
- `tavern_barrel_b.glb` is under `Resources/`, so it ships in every player build unused (314 KB as a file; its size
  once imported was not measured).
- The gap between the table's north stool and the door wall is about 0.63 m. It looks passable and is at the
  player's width.
- The floor rope, the bottle on the crate and the rope on the barrel have no collider, in places a player can stand.
- `tools/package-playtest.ps1` has no gate against packaging models that are still at "review".

Mistakes in the agents' own reports, not in the game or tools (kept so the record is complete):
- Task 2's second fix report says turning culling off "added almost nothing", but hidden triangles came back (one
  wall +150, the counter +129); its first fix report has one confusing sentence, and `models.json` was not in that
  fix's commit because it had not changed.
- Task 4's report said a comment fix was lost (it was committed) and called the render-settings rewrite one line (it
  is four).

## Stage A's final run, and the one row that failed

The final run of the whole slice is under "The final run of the slice" in the Stage B part. This section is
Stage A's record.

On 38bd042 (the player built from it in this task; only these documents changed afterwards):
- EditMode tests: **96 of 96**.
- `all` with art: **34 of 34**.
- `all -Greybox`: **33 of 34.** The row that failed is `pair carry-fling`, on the host's key
  `bystanderInPathBeforeJump`. The scenario puts a loose bung in the middle of the dinghy's floor, waits 0.4 s, and
  needs it still within 0.1 m of where it was put, so that the crate flung through that spot a moment later really
  crosses it. In the failing run it was **0.70 m** away. Every other key in that run passed, including the ones the
  scenario exists for (the flung crate's speed is capped at 14 m/s; the bung stayed aboard).
- Art selftest **57 of 57** (58 after a later case was added); art validate **22 of 22**.

Run again on the same build, one at a time, after the full run: **3 of 3** passes in grey box straight after, then
**10 of 10** in grey box and **5 of 5** with art. In all 18 of those runs the bung sat 0.010 m from its spot. So it
failed once in 14 grey-box runs on this PC, and never in 6 art runs. The failing run's game logs were overwritten by
later rows before anyone saved them, so the only record of it is its result file (its readings are below). The 15
measured runs' result files and logs were copied to a working folder on this PC
(`.superpowers/sdd/2026-11-26-art-direction-b-slice/carry-fling-runs/`). That folder is not in the repository and a
cleanup can remove it; the logs are not committed because they can contain this PC's network address. Everything
that matters from them is in this table:

| Run | Result | Bung's distance from its spot after 0.4 s (m) | Bung moved in all (m) | Bung's top speed (m/s) |
|---|---|---|---|---|
| Full grey-box run's row | fail | 0.6999 | 1.877 | 4.32 |
| Three reruns, grey box | pass x3 | 0.0100 each | not saved | not saved |
| Grey box 1 to 10 | pass x10 | 0.0100 each (0.009998 to 0.010006) | 2.175 to 3.105 | 12.64 to 15.01 |
| Art 1 to 5 | pass x5 | 0.0100 each (0.009998 to 0.010005) | 2.633 to 3.127 | 12.70 to 14.28 |

What could move the bung 0.7 m in 0.4 s, from reading the scenario (`Game/Scenarios/FixScenarios.CarryFling.cs`):
- **The fling starting early: ruled out.** The other window flings only after a hand-over file the host writes after
  this reading, and the test tool empties the folder of hand-over files before each run.
- **A player: unlikely.** Both players stand still at least 1 m from the spot (their bodies are 0.3 m in radius).
- **The boat or the sea: ruled out.** The boat does not move, and nothing tilts the props' gravity.
- **Late network state: unlikely.** The host owns every loose prop that nobody holds; the other window holds only the
  crate, which was where it should be (0.012 m from its start).
- **Another loose prop already lying at the spot: the most likely cause.** The bung is moved there instantly, not
  dropped. If setup or carrying the crate to its start had knocked a tape roll, the paste tub or another bung to the
  middle of the floor, the two would start overlapping and physics would push the bung out at speed. The failing
  run's other readings fit this: the crate then hit the bung only a glancing blow (the bung's top speed 4.3 m/s,
  against 12.6 to 15.0 in the 15 measured passes, and it moved 1.9 m in all, against 2.2 to 3.1).
- How sure: **not sure.** It fits the numbers, but no log shows it, and the test does not record where the other
  props were.

Could Stage A bear on it? Probably not, but that is not proven. This scenario has no tavern in it (the tavern exists
only with the run flow on), and no lanterns, so the grey-box room's bodies and lantern shadows are not in its scene.
Stage A changed no prop, physics, network or carrying code. What it did change for the whole game is the renderer
(Forward+) and frame time, which do not move physics bodies; the earlier full runs in this stage (Task 4's, 34 of
34 both ways) passed it.

This needs no decision from you. It is a known fault for the next task that touches carrying: the scenario should
pick a clear spot or check it is clear before placing the bung, and log where the other props are.

### After the final review's fix wave

On commit 8432568 (the fix wave's code before its last change): EditMode tests **96 of 96**; `all` with art
**34 of 34**; `all -Greybox` **34 of 34**. One more code commit came after those runs, 9d4e584, which changed only
the grey-box key in `tavern-room`; after it, only `tavern-room` was run again, with art and in grey box, and passed.
The full run has not been repeated on the final commit. Art selftest **59 of 59** (the new case is `prune`); art validate **22 of 22**.
Registration dry run: 18 filed, the shell and counter held at review (item 47). The art readings in `tavern-room`
equal those of 05f27f2 exactly: the eight floor pairs as in Task 4, and the +x wall on 0.4646, off 0.1156. (Task 4's
0.4765 / 0.1187 were taken before the plaster tint of commit 0c1d4f5; a build of 05f27f2 itself reads 0.4646 /
0.1156.)

## Models awaiting your approval

`tavern_shell` and `tavern_counter` were rebuilt in this stage (textured, new size). No agent ran `approve`. Every
tavern model, the sailor and the hats are at "review". The media library's sidecars for the shell and counter were
not updated in this stage: they are dated 2026-11-25 and still describe the old 9 x 7 m room. Registration now holds
both until the Higgsfield licence facts exist, and `approve` refuses them until then (item 47).

Stage B: the thirteen taken-in props (chest, barrels A and B, crate, stools A and B, round table, tankards A and B,
bottles A, B and C, rope) are at "review". None is approved and none is registered: registration refuses all
thirteen until the things under "Registration: the state you inherit" exist. Their review sheets are
`docs/art/review/tavern_<name>.png`. No agent ran `approve`.
To approve: `pwsh tools/art.ps1 approve -Only <models> -Note 'what you thought'`, or tell an agent which ones in your
own words.

## Words on screen

None were added or changed in Stage A or Stage B (`Game/Copy.cs` is untouched on this branch since the plan).
