# Blender processes for Shipfaced

Every model is a Python script, run in a fresh background Blender by `tools/art.ps1`. Nobody models by hand
(Joel's choice, 2026-11-24); Joel approves the render sheets in `docs/art/review/`.

```
pwsh tools/art.ps1 build [-Only crate,bucket]   # validate, export .glb, save .blend, render the sheet
pwsh tools/art.ps1 validate                     # checks only
pwsh tools/art.ps1 selftest                     # proves each validator rule can fail
pwsh tools/unity.ps1 setup                      # after a build: imports the models and the palette
pwsh tools/art.ps1 register                     # writes each model's sidecar in Q:\PFS-Media (needs blake3, jsonschema)
                                                # (fails in an agent's sandboxed PowerShell; from Git Bash use
                                                #  python tools/blender/register_art.py --repo C:/PFS/projects/shipfaced --media Q:/PFS-Media)
pwsh tools/art.ps1 approve -Only crate,bucket   # Joel only: records his review of these models, then registers
```

A model is done when `art.ps1 build` says `failed=0`, its sheet has been looked at, and the `art-slice` scenario
passes with it in the game. It can ship only after Joel has approved it: his review is the human pass the media
library requires for AI-generated assets, and until then its sidecar says "review".

## The processes

| # | Process | What it produces | When | State |
|---|---|---|---|---|
| B0 | Rails | `tools/blender/sf_kit`, `tools/art.ps1`, validators, render sheets | Slice | Done; the validator does not check pivots or facing |
| B1 | Palette and style sheet | `sf_palette.png`, `docs/art/style-sheet.md` | Slice | Done, awaiting Joel |
| B2 | Hard-surface props | crate, bucket; then plank, tape roll, paste tub, bung | Slice, then after the playtest | Crate and bucket done |
| B3 | Rigid-part creature | the Scuttler | Slice | Done: Joel picked variant a, the bean |
| B4 | Rigid-part sailor | bean body, head, eyes, jaw, floppy two-part arms, hands, cosmetic sockets | Tavern stage 1 | Built (`tools/blender/assets/sailor.py`): three variants, a in the game, awaiting Joel's pick and approval; one socket so far (`HatSocket`) plus `HandR` |
| B5 | Hole and fix kit | splintered hole, crack, tape cross, paste splat, bung in place, plank patch | After the playtest | Not started |
| B6 | Dinghy hull | pram-style hull round the existing collision box, painted line, ladder | After the playtest | Not started |
| B7 | Boat authoring kit | each boat from one spec file shared with Unity | M2 | Not started |
| B8 | Sea-space dressing | clouds; then islands, rocks, buoys, dock and port kit, seagull | Clouds in the slice; rest M2 | Clouds done |
| B9 | Cosmetics factory | hats, eyepatches, peg legs, hooks, beards, shoulder birds, shop icons | M3 and M5 | Six starter looks only (no hat plus five hats in `tools/blender/assets/hats.py`), awaiting approval. The factory itself is not started |
| B14 | Tavern set | shell, counter with bottles, table, barrel, lantern, notice board, knife, chest | Tavern stage 1 | Built (`tools/blender/assets/tavern.py`), awaiting approval |
| B10 | Threat creatures | shark, kraken tentacle, pirate boat and crew | M3 | Not started |
| B11 | Loot, cargo, shop goods | prop variants | M2 | Not started |
| B12 | Marketing renders | Steam capsule and key art from the same models | M4 | Not started |
| B13 | Registration | sidecars and the media index | Every process | Working: `pwsh tools/art.ps1 register`, then `pfs asset index` |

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
  colliders. The shell's beams (`BEAM_Y`) and the lantern positions in `TavernBuilder` move together. The knife's
  origin is its tip and its handle is `crew_0`. The shell's sheet shows only the outside of a closed box, so judge the
  interior from the in-game `tavern-*.png` pictures. The room reuses existing swatches (the chest is bucket green).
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

## Adding a model

1. Write a builder in `tools/blender/assets/` using `sf_kit.shapes` (`box`, `cyl`, `ico`, `ball`, `lathe`,
   `cut_below`). Colours are swatch names from `sf_kit/palette.py`; add a swatch only at the end of the list.
2. Give it a spec: triangle budget, the size it must fit in, where its centre sits, the part names the game needs.
3. Register it in `MODELS` in `tools/blender/build_art.py`.
4. `pwsh tools/art.ps1 build -Only <name>`, look at `docs/art/review/<name>.png`.
5. `pwsh tools/unity.ps1 setup`, then attach it with `ArtLibrary.Attach` at the place the primitive is built, and
   switch the primitive's renderer off.
6. Extend `Game/Scenarios/ArtScenarios.cs`, build, and run `art-slice` with and without `-Greybox`.
7. Give it a library folder in `MODELS` and an entry in `ABOUT` in `tools/blender/register_art.py`, run
   `pwsh tools/art.ps1 register`, then `pfs asset index`. Commit the `.glb` you registered: the sidecar holds its hash.
