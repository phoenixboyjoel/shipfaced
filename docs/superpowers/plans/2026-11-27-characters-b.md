# Characters in Art Direction B: Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Put the two Tripo character models into the game: the bobblehead sailor in eight crew colours with the five hats, and the creature, renamed from Scuttler to Nibbler, both moving exactly as today.

**Architecture:** The Blender intake gains a step that cuts a taken-in model into rigid named parts, adds scripted eyes and empties, poses it and moves its origin, all from numbers in the model's spec. A second script makes eight crew-colour copies of the sailor's texture. In the game the two models are attached with their own materials, each sailor's painted material draws its crew's texture, and the palette swap is left to the hats. The rename follows the model swap in its own commits.

**Tech Stack:** Unity 6000.3.21f1 (URP Forward+, glTFast 6.20.0), C#, headless Blender 5.2 with Python and numpy, PowerShell 7 tooling (`tools/unity.ps1`, `tools/art.ps1`).

**Spec:** `docs/superpowers/specs/2026-11-27-characters-b-design.md`. Method notes: `tools/blender/intake/README.md`, `docs/art/style-sheet.md`, `docs/art/blender-processes.md`. This plan: `docs/superpowers/plans/2026-11-27-characters-b.md`.

## Global Constraints

- Branch `art/characters-b`, cut from `art/direction-b`. One concern per commit. Never push. Do not touch `m1/dinghy-greybox`, `art/style-slice`, `feature/tavern-lobby`, `art/direction-b`, `spike/art-b-test` or `game/Builds/shipfaced-m1-*`.
- **Grey box does not change.** With `-greybox`: capsules and primitives, no textured model loads, no crew texture loads. Every scenario passes with art and with `-Greybox`.
- No skeleton, no skinned mesh, no animation clips. Parts are rigid and moved by code. No change to colliders, speeds, reach, eye height (1.6) or what a network message means.
- The player is a capsule 1.7 tall, radius 0.3, centre 0.85 above the feet. The creature is a capsule radius 0.13, height 0.5. A model's origin is its capsule's centre.
- Budgets: sailor 6,000 triangles, Nibbler 3,000. Images at most 1024 px, base colour only, roughness 0.9, metallic 0, no normal map.
- Crew colours, 0 to 7: d7261e, 2463eb, ffe033, 6ad14a, ff8c1a, ff4f9e, 7fe8f5, 1c2c78 (`palette.py` `crew_0` to `crew_7`).
- The hats are not repainted. They stay palette models.
- **Implementers generate nothing and spend nothing.** The two GLBs are in place. A model that cannot be cut cleanly is reported, with its sheet. The design's fallback is a scripted model; a second generation costs money and is the owner's call. Neither is the implementer's.
- Never run `tools/art.ps1 approve` or `register_art.py --approve`. Registration is `--dry-run` only: the licence facts do not exist. Never edit `Q:\PFS-Media\index\` by hand. Never edit `tools/blender/reviews.json`.
- `scuttler.glb` holds an approval tied to its bytes. No task rebuilds it. **Never run a full `pwsh tools/art.ps1 build`**: build with `-Only`, take in with `intake -Only`.
- `.blend` files and incoming GLBs live under `Q:\PFS-Media`, never in the repo. Nothing under `C:\Users\phoen\OneDrive`.
- A scenario key must be shown failing under the break its task names before it counts. A validator rule must be shown rejecting a broken model in `art.ps1 selftest`.
- Only one Unity, player or Blender run at a time. Every automated launch goes through `tools/unity.ps1` with `-autotest`. Never create a Steam lobby, open the overlay, or send or accept an invite.
- The only new player-facing word is "Nibbler". The plural "Nibblers" carries `TODO(joel):`. No other on-screen word changes.
- Do not create modules named Utils, Helpers, Common, Shared or Misc. Read `C:\PFS\library\INDEX.md` before writing a general-purpose utility. Never commit secrets.
- After any `setup`: `git checkout` the nine old `.mat` files (Bucket, BucketWater, Bung, Hole, Jet, Paste, Plank, Progress, Tape). After any Blender run: `git checkout` `scuttler.glb`, `sailor.glb`, `hat_bandana.glb`, `hat_cap.glb` if they show as modified and still exist.

## Review Focus

1. **A sailor drawn as the grey capsule in an art build**, because one of the thirteen part names is missing. Expected: every sailor, this window's own included, is the model. Tests: Task 2 (validator `missing part`), Task 4 (`otherSailorHasAllParts`, `ownSailorIsModelledUnlessGreybox`).
2. **Two crew colours that read the same in the tavern's warm light.** Expected: eight colours a person can tell apart at the chest. Test: Task 4 (`crewColoursDifferInTavernLight`, read from rendered pixels under the lanterns).
3. **A joiner seeing a different colour or hat than the host**, for example because one crew texture is missing from the build. Expected: both windows draw what the host's table says. Tests: Task 4 (`crewTexturesLoadUnlessGreybox`, `otherDrawsItsCrewPaint`, on both windows of `looks`).
4. **A hat or the ball head out of the looks-chest picture.** The head is bigger and the hats are 1.25 times bigger. Expected: hat top to feet inside the frame at the narrowest field of view. Test: Task 4 (`chestCameraFramesEveryHat`).
5. **The Nibbler's pupils leaving its eyes when it squashes and rattles.** Expected: pupils stay inside the eye whites through the wind-up, and the arms flail. Tests: Task 6 (`pupilFarthestInEyeRadii`, `armsFlailInWindUp`).

Already exercised, so not in the five: the local player seeing inside their own head (the local sailor is hidden outside the chest: `ownSailorHiddenAgain`, `chestClosesWhenTheBoardSaysGo`); a dark or grey cap at a cut (Task 1's cap rule, and the "moved" sheet a person looks at).

## File Structure

| File | Responsibility |
|---|---|
| `tools/blender/sf_kit/parts.py` (new) | Cuts a taken-in model into rigid parts; eyes, empties, rest pose, origin |
| `tools/blender/sf_kit/crew_tint.py` (new) | Eight crew-colour copies of a model's texture |
| `tools/blender/sf_kit/validate.py`, `render.py`, `intake.py` | `check_parts`; four-side and "moved" sheets; `library_id` from the spec |
| `tools/blender/build_art.py`, `tools/art.ps1` | `intake` runs the cut and the tint; new verb `measure`; selftest cases |
| `tools/blender/intake/sailor_b.json`, `nibbler.json` (new) | The two specs |
| `Game/Sailors.cs` | The new sailor, crew textures, hat scale |
| `Game/Scuttler.cs` (later `Nibbler.cs`) | The new creature model |
| `Editor/BuildTools.cs` | Import settings of the crew textures; the material's name |
| `Game/Scenarios/TavernScenarios.cs`, `ArtScenarios.cs`, `ScuttlerScenarios.cs` | Keys and pictures |

Paths like `Game/X.cs` are under `game/Assets/Shipfaced/`. `Resources/Models/` is `game/Assets/Shipfaced/Resources/Models/`.

---

### Task 1: The branch, the design, and cutting a taken-in model into parts

**Files:**
- Create: `docs/superpowers/specs/2026-11-27-characters-b-design.md` (copied), `tools/blender/sf_kit/parts.py`
- Modify: `tools/blender/sf_kit/validate.py`, `render.py`, `intake.py` (`library_id` only), `tools/blender/build_art.py`, `tools/art.ps1`, `tools/blender/intake/README.md`

**Interfaces:**
- Consumes: `intake.take_in(spec)`, `validate.check_textured`, `export.glb_textured`, `render.stills` and `render.sheet`, as they are.
- Produces the spec's new fields. Every point is in **the sized frame**: what `take_in` leaves (metres; x across, -y the front, z up from the floor; the centre of the base at 0, 0, 0; limbs as drawn). `L` is x below 0, `R` is x above 0, as in the scripted models.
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
  | `library_id` (optional, top level) | Replaces `intake.library_id(name)`. Must match `^shipfaced(\.[a-z0-9]+)+$`. |
  | `requires` | The names the game looks up. The validator fails on any that the spec does not make. |
  | `body_budget` | What `take_in` reduces the whole mesh to before cutting. The spec's own `budget` is checked after eyes and caps are added. |
  | `size`, `centre_slack` | Extents the finished, posed model must fit, and how far its bounds centre may sit from the origin. The spec's top-level `size` stays what `take_in` fits the model to, as drawn. |
  | `origin` | The point that becomes 0, 0, 0 of the finished model. |
  | `widen` (optional) | Before cutting, vertices under `below_z` are scaled by `x` and `y` about the vertical line through 0, 0. |
  | `cuts[]` | In order. The part is the faces of `from` on the normal's side of `plane`. With `within`, only geometry inside that box is cut or taken. `from` is also its parent. Both holes are capped. `joint` becomes the part's origin. |
  | `cap_bulge` | A cap is a dome: its middle stands out from the cut by this times the rim's mean radius. 0 is flat. Default 0.5. |
  | `rest` (optional) | After all cuts, the part and everything under it turns about `joint` by the shortest turn that brings the line from `joint` to the centroid of the part's own vertices onto `dir`, then `roll_deg` about `dir`. Baked into the vertices: no object carries a rotation. |
  | `swing_deg` (optional) | Used only for the "moved" sheet: the part is drawn turned by this (Blender XYZ degrees about its origin). Not exported. |
  | `eyes` | `L`, `R`: eye centres. Each eye is a ball of `radius` (12 by 7) named `EyeL`, `EyeR`, child of `Body`, origin at its centre. Each pupil is a ball 0.42, 0.3, 0.42 of the radius, named `PupilL`, `PupilR`, child of its eye, origin and centre 0.72 of the radius straight ahead (-y). `lid` (optional, `{at, normal}`): the eye whites are cut away on the normal's side and capped. |
  | `white_at`, `pupil_at` | Points on the model's surface. The eye whites and the pupils are painted with the one texel under each (every corner's UV on that texel's centre), so they wear the model's own material. |
  | `hat_room` (optional) | Makes the empty `HatSocket`, child of `Body`, on the vertical line through the highest `Body` vertex, at the lowest height where every `Body` vertex above it is inside the half-ellipsoid of this radius and height. |
  | `markers[]` | Empties, child of `parent`, at `at`. They follow their parent's rest pose. |

  The mesh `take_in` returns is renamed `Body`. Cap faces carry the face attribute `sf_cap`. A cap is painted with one texel taken from a corner beside its cut.
  ```python
  # sf_kit/parts.py
  PUPIL_REST = 0.72
  class PartsError(intake.IntakeError)       # a plain reason that starts with the model's name
  def cut(root, spec) -> None                # root from take_in; makes everything above; raises PartsError
  def names(spec) -> list                    # every object name the spec makes, "Body" first
  def joint(spec, name) -> Vector            # where a cut part's origin must be in the finished model
  def swung(root, spec)                      # context manager: parts turned by swing_deg, restored on exit

  # sf_kit/validate.py
  def check_parts(root_ob, spec) -> list     # same return form as check()

  # sf_kit/render.py
  SIDES_VIEWS = (("front", 0.0, 0.0), ("side", 90.0, 0.0), ("back", 180.0, 0.0), ("side2", 270.0, 0.0))

  # build_art.py
  def intake_model(spec)                     # take_in(dict(spec, budget=body_budget)) then parts.cut; plain take_in without "parts"
  def measure_main(opts) -> bool             # verb "measure"
  ```
- `intake_one` and `intake_child` both call `intake_model`. With `parts`, `intake_one` checks `check_textured(root, {budget, size: parts.size, centre: "origin", centre_slack, parts: requires}, own_texture=True)` plus `check_parts(root, spec)`, and writes a second sheet `docs/art/review/<name>_moved.png` (the `INTAKE_VIEWS`, drawn inside `parts.swung`).
- `check_parts` problems, exact words:
  | Rule | Problem text |
  |---|---|
  | A mesh part has no faces | `ArmL has no faces` |
  | A cut part's origin is over 1 mm from `parts.joint` | `ArmL origin is 0.050 m from its joint` |
  | Any mesh has a boundary edge | `ArmL has 12 open edges; a cut must be capped` |
  | A cap face's corners are not all on one UV that a corner beside the cut also uses | `ArmL cap is not painted from beside its cut` |
  | A part with `rest` points over 20 degrees off `dir` | `ArmL points 90 degrees off its rest direction` |
  | A pupil's origin is not 0.72 (within 0.02) of the eye radius from its eye's origin | `PupilL rests 0.50 of its eye's radius out, wants 0.72` |
  | A `Body` vertex above `HatSocket` is over 1 mm outside `hat_room` | `head pokes 0.031 m out of the hat room above HatSocket` |
- `cut` refusals: `<name>: ArmL: its region holds no faces`; `<name>: ArmL: 'Leg' is not a part to cut from`; `<name>: no face within 0.02 m of white_at`.
- `pwsh tools/art.ps1 measure -Only <name> -Specs <dir> -OutDir <dir>` (both folders required; nothing goes to the repo or the library). It reads only `source`, `front_yaw_deg` and `size[2]`. It prints, and writes `<OutDir>\review\<name>_measure.png` (`SIDES_VIEWS`):
  ```
  SF_ART_MEASURE <name> raw tris=N verts=N extent=X,Y,Z open_edges=N loose_parts=N image=WxH kind=jpeg|png
  SF_ART_MEASURE <name> sized width=W depth=D height=H     (turned by front_yaw_deg, scaled to size[2], nothing stretched or reduced)
  SF_ART_SLICE <name> z=0.85 x=-0.61..0.61 y=-0.12..0.14   (one line per 0.05 m of height)
  SF_ART_SLICE <name> x=-0.50 z=0.95..1.08 y=-0.05..0.06   (one line per 0.05 m across)
  SF_ART_RESULT blender=... measure ok=1 failed=0
  ```

- [ ] **Step 1: Branch and design.** `git status` must show a clean tree on `art/direction-b` (a stray `dev/` folder is deleted, never committed). If anything else is uncommitted, stop and report: it is another agent's. Then `git switch -c art/characters-b`. Copy `.superpowers/sdd/2026-11-26-art-direction-b-slice/next/2026-11-27-characters-b-design.md` to `docs/superpowers/specs/`, and this plan to `docs/superpowers/plans/2026-11-27-characters-b.md` as the controller hands it over. Commit `docs: characters in art direction B, design and plan`.
- [ ] **Step 2: Write the failing selftest cases** in `build_art.py`, in the style of `intake_selftest`. The fixture `_fx_tee_glb(case)`: one textured mesh, a body box 0.4 by 0.2 by 1.0 m, a head box 0.6 wide on top of it from z 1.0 to 1.4, and two arm boxes 0.3 long and 0.1 thick sticking out sideways at z 0.7 to 0.8, exported as the other fixtures are. `_fx_tee_spec(source)` cuts `ArmL` and `ArmR` (planes at x -0.2 and 0.2, `within` z 0.6 to 0.9, `rest.dir` 0, 0, -1), with eyes, `hat_room` radius 0.35 height 0.4, and `requires` Body, ArmL, ArmR, EyeL, EyeR, PupilL, PupilR, HatSocket.
  | Case | Asserts |
  |---|---|
  | `parts_clean` | No problem from either check. `Body`'s x extent above z 1.0 is still 0.6 (the head was not cut). `ArmL`'s centroid is below its origin. Triangles within budget. |
  | `parts_missing` | `requires` also names `ForearmL`: `missing part 'ForearmL'`. |
  | `parts_no_faces` | `ArmL`'s mesh emptied: `ArmL has no faces`. A `within` box in empty space: refused with `its region holds no faces`. |
  | `parts_unknown_from` | `from: "Leg"`: refused with `'Leg' is not a part to cut from`. |
  | `parts_origin_off` | `ArmL`'s origin moved 0.05 m (mesh moved back to match): `ArmL origin is 0.050 m from its joint`. |
  | `parts_uncapped` | `ArmL`'s cap faces deleted: `open edges; a cut must be capped`. |
  | `parts_cap_colour` | `ArmL`'s cap UVs moved to 0.001, 0.001: `cap is not painted from beside its cut`. |
  | `parts_rest_straight` | The spec without `ArmL`'s `rest`, checked against the spec with it: `ArmL points 90 degrees off its rest direction`. |
  | `parts_pupil_rest` | `PupilL` moved to 0.5 of the radius: `rests 0.50 of its eye's radius out, wants 0.72`. |
  | `parts_hat_room` | `HatSocket` lowered 0.2 m: `out of the hat room above HatSocket`. |
  | `parts_widen` | `widen` x 1.2 below z 1.0: `Body` is 0.48 wide at z 0.5 and still 0.6 wide at z 1.2. |
  | `parts_library_id` | `library_id` given: the root carries it. `shipfaced.Bad_Id`: refused. |
  | `parts_repeatable` | The tee taken in and cut here and in the child Blender: the same GLB bytes. |
  | `measure_reports` | `measure` on the tee prints `open_edges=0 loose_parts=1` and a sized height of the spec's. |
- [ ] **Step 3: Run and see them fail.** `pwsh tools/art.ps1 selftest`. Expected: `ART FAIL`, the new cases crashing on `parts`.
- [ ] **Step 4: Implement** `parts.py`, `check_parts`, `intake_model`, the `library_id` field, the "moved" sheet, the `measure` verb (`art.ps1` `ValidateSet` and arguments). Use `bmesh.ops.bisect_plane` on the geometry inside `within` only, as `shapes.Part.cut_below` does for one plane.
- [ ] **Step 5: Run the selftest twice.** `pwsh tools/art.ps1 selftest`. Expected: `SF_ART_RESULT ... failed=0`, `ART PASS`, and the same `parts_repeatable` hashes in both runs. Report the new case count (it was 59).
- [ ] **Step 6: Prove the props did not move.** `pwsh tools/art.ps1 intake -Only tavern_chest,tavern_rope`. Expected: `failed=0`, and `git status` shows no change to either `.glb` or to `models.json`.
- [ ] **Step 7: Look.** Open the tee's `parts_clean` sheet and "moved" sheet (write them beside the other selftest pictures in the temp folder). Say whether the caps read as the colour beside the cut.
- [ ] **Step 8: Write the README section** "Cutting a character into parts": the table above, `measure`, the refusals.
- [ ] **Step 9: Commit** `feat(art): cut a taken-in model into rigid parts`.

### Task 2: The sailor model

**Files:**
- Create: `tools/blender/intake/sailor_b.json`, `Resources/Models/sailor_b.glb` (+ `.meta`), `docs/art/review/sailor_b.png`, `sailor_b_moved.png`
- Modify: `tools/blender/models.json` (by the intake), `tools/blender/register_art.py` (one `ABOUT` entry)

**Interfaces:**
- Consumes: Task 1. Source `Q:/PFS-Media/source/_intake/shipfaced_characters/sailor.glb`, sha256 `48bf8681a5163559a2d533d07eb230e5d22fb04f2fb59827a1d2a7fbbfa5a622` (`generation-log.json` beside it). Target: `docs/art/review/direction-b/concept-characters.jpg`; the pictures it was made from: `Q:\PFS-Media\source\characters\shipfaced_sailor\ref\`.
- Produces the model `sailor_b`, library id `shipfaced.character.sailor.b`, folder `characters/shipfaced_sailor`. Fixed values:
  - `size[2]` 1.7; `budget` 6000; `body_budget` 5400; `origin` [0, 0, 0.85]; `parts.size` [0.74, 0.74, 1.70] (the head may overhang the 0.6 m capsule by 0.07 m a side, no more).
  - `requires`: `Body`, `HatSocket`, `ArmL`, `ArmR`, `ForearmL`, `ForearmR`, `HandR`, `FootL`, `FootR`, `EyeL`, `EyeR`, `PupilL`, `PupilR` (the thirteen `Sailors.Build` needs).
  - Cuts, in order: `ArmL`, `ArmR` from `Body` at the shoulder, each with a `within` box that stops below the head; `ForearmL` from `ArmL` and `ForearmR` from `ArmR` at the elbow (they carry the mitts); `FootL`, `FootR` from `Body` at the ankle (the boots), each with a `within` box on its own side.
  - `rest`: `ArmL` dir [-0.27, 0, -0.96], `ArmR` [0.27, 0, -0.96]. Forearms and feet have none.
  - `swing_deg`: `ArmL` [50, 0, 0], `ArmR` [-80, 0, 0], `ForearmL` [25, 0, 0], `FootL` [22, 0, 0], `FootR` [-22, 0, 0].
  - `eyes.radius` starts at 0.09. `hat_room` radius 0.2375, height 0.275 (`hats.ROOM` times 1.25).
  - `markers`: `HandR` (parent `ForearmR`, the middle of the right mitt); `ProbeCrew` (parent `Body`, on the forehead above the brows, on the centre line, on the surface); `ProbeKept` (parent `Body`, on the belt at the front, beside the buckle).
  - `made_with`: service `tripo`; account `owner's paid Tripo account`; model `hd v3.1-20260211`; job `01a21c45-4d0f-7510-9d25-505e32ca1c9e`; picture `Q:/PFS-Media/source/characters/shipfaced_sailor/ref/sailor_b_tpose_concept.png`; prompt `""` (not recorded); date `2026-11-27`; settings: one line from `generation-log.json` (tool `tripo_multiview_to_model`, the settings block, face limit 10000, the back picture's path, and what arrived).
  - `ABOUT["sailor_b"]`: subkind `character`, pivot `center`, script `intake`, tags as the props' with `character`, `player`, `rigid-parts`; a summary that says only what the sheet shows.
- Measured values (front yaw, `size` width and depth, every cut, joint, eye and marker) come from Step 1. Write `size` width and depth as measured, so nothing is stretched.

- [ ] **Step 1: Measure and look, before any cut number.** Check the source's sha256 against the value above (`Get-FileHash`). Write a spec with only `source`, `size` [1, 1, 1.7], `front_yaw_deg` 0, `centre`, `budget`, `folder`, `made_with` into a scratch folder. `pwsh tools/art.ps1 measure -Only sailor_b -Specs <scratch> -OutDir <scratch>`. Open the sheet. Report: the raw axes, scale and triangle count, `open_edges`, `loose_parts`, the image's size, which way it faces, and from the slices where the shoulders, elbows, ankles and neck are.
- [ ] **Step 2: Decide whether it can be cut.** It cannot if: an arm is not straight out or has no clear gap under it; the legs are one lump; `open_edges` is not 0; `loose_parts` is over 1; the head is over 0.74 m wide at 1.7 m tall. Then stop: report BLOCKED with the sheet, the numbers and which rule failed. Do not regenerate, do not loosen a rule, do not start a scripted model.
- [ ] **Step 3: Write the failing spec.** `tools/blender/intake/sailor_b.json` with everything fixed above and the measured size and yaw, but no `cuts`, `eyes`, `hat_room` or `markers`. `pwsh tools/art.ps1 intake -Only sailor_b`. Expected: `ART FAIL` with twelve `missing part` lines.
- [ ] **Step 4: Add the cuts, eyes, hat room and markers.** Run again. Expected: `SF_ART sailor_b tris=<= 6000 ... problems=0`, `SF_ART_INTAKE sailor_b ... sha256=...`, `ART PASS`.
- [ ] **Step 5: Look at both sheets** beside the target picture and the T-pose pictures. Check each: the scripted eyes cover the painted ones and the pupils sit in the middle; no cap is grey, black or a wrong colour; the arms hang without a gap or a step at the shoulder, at rest and swung; the boots meet the legs; the back is whole. Fix what the spec can fix (`joint`, `cap_bulge`, eye numbers); stop when another pass stops helping, and say plainly what still falls short.
- [ ] **Step 6: Same bytes.** Run Step 4's command again. Expected: the same sha256.
- [ ] **Step 7: Registration, dry.** Add the `ABOUT` entry. From Git Bash: `python tools/blender/register_art.py --repo C:/PFS/projects/shipfaced --media Q:/PFS-Media --dry-run`. Expected: `SF_REGISTER sailor_b REFUSED` naming the missing Tripo licence facts and the `_intake` source, and no `no entry in ABOUT` line for it. The run as a whole fails, as before this task.
- [ ] **Step 8: Import.** `pwsh tools/unity.ps1 setup`, then `build`, then `test`. Expected: `OK: setup`, `OK: build`, `passed=96 failed=0`. Restore the nine `.mat` files and the four drifting GLBs.
- [ ] **Step 9: Commit** `feat(art): the bobblehead sailor, taken in from Tripo and cut into parts`.

### Task 3: Eight crew-colour textures

**Files:**
- Create: `tools/blender/sf_kit/crew_tint.py`, `Resources/Models/sailor_b_crew_0.jpg` to `_7.jpg` (+ `.meta`), `docs/art/review/sailor_b_crew.png`
- Modify: `tools/blender/build_art.py`, `tools/blender/intake/sailor_b.json`, `tools/blender/intake/README.md`, `Editor/BuildTools.cs`

**Interfaces:**
- Consumes: Task 2's model and its 1024 px image.
- Produces:
  ```json
  "crew": { "hue_deg": 0, "hue_width_deg": 18, "min_saturation": 0.5, "min_value": 0.15, "soft": 0.1 }
  ```
  A pixel is crew paint when its hue is within `hue_width_deg` of `hue_deg`, its saturation at least `min_saturation` and its value at least `min_value`; the weight ramps from 0 to 1 over `soft` of saturation above the floor. These are starting values.
  ```python
  # sf_kit/crew_tint.py   (numpy; pixels are float32 H x W x 3, sRGB 0..1)
  COLOURS = tuple(palette.rgb8("crew_%d" % n) for n in range(8))
  def weight(rgb, spec)                       # H x W float, 0..1
  def tinted(rgb, target_rgb8, spec)          # crew pixels become the target colour times (their value / the median value of crew pixels), clamped; others unchanged
  def write_all(image, spec, out_dir, name)   # <out_dir>/<name>_crew_<n>.jpg for n 0..7, the image's size, JPEG quality 90; returns the paths
  ```
  All eight are written, colour 0 too: the painted red is not exactly `d7261e`.
- `intake_one`, for a spec with `crew`: after the GLB, calls `write_all` on the model's image into the `--glb` folder, prints `SF_ART_CREW <name> <n> sha256=...` for each, and writes `docs/art/review/<name>_crew.png` (the front view eight times, one per texture, in a row). The GLB's own bytes do not change.
- `BuildTools.Setup` calls a new `ConfigureCrewTextures()`: every `Resources/Models/*_crew_*.jpg` is imported sRGB, mipmaps on, wrap Repeat, Bilinear, max size 1024, `TextureImporterCompression.CompressedHQ`, not readable.

- [ ] **Step 1: Write the failing selftest cases.** The fixture image: 64 px, six flat patches: red d7261e, a dark red at 0.55 of it, cream f1ead6, brown 5a3a22, brass c9a24a, white, black.
  | Case | Asserts |
  |---|---|
  | `crew_red_becomes_each` | For each of the eight targets, the red patch is within 0.08 (RGB distance, 0..1) of the target. |
  | `crew_keeps_others` | Cream, brown, brass, white and black are unchanged within 2/255 for every target. |
  | `crew_keeps_shading` | The dark red patch comes out darker than the red patch for every target, and within 0.12 of 0.55 times it. |
  | `crew_eight_differ` | The eight red patches are pairwise over 0.15 apart. |
  | `crew_repeatable` | `write_all` twice gives the same bytes for all eight files. |
- [ ] **Step 2: Run and see them fail.** `pwsh tools/art.ps1 selftest`. Expected: `ART FAIL` naming `crew_tint`.
- [ ] **Step 3: Implement** `crew_tint.py`, the call in `intake_one`, the sheet.
- [ ] **Step 4: Selftest.** Expected: `failed=0`.
- [ ] **Step 5: Make them.** Add `crew` to `sailor_b.json`. `pwsh tools/art.ps1 intake -Only sailor_b`. Expected: eight `SF_ART_CREW` lines, and the same `SF_ART_INTAKE` sha256 as Task 2.
- [ ] **Step 6: Look at `sailor_b_crew.png`.** For each colour: head, mitts and jersey stripes took it; cream stripes, belt, buckle, boots, eye whites and teeth did not; no red fringe is left at an edge. Tune the five numbers and rerun; report the numbers you end with. If brown cannot be kept apart from red, report it; do not paint by hand.
- [ ] **Step 7: Import settings.** Add `ConfigureCrewTextures`. `pwsh tools/unity.ps1 setup`. Expected: `OK: setup`, eight `.jpg.meta` files. Restore the nine `.mat` files.
- [ ] **Step 8: Commit** `feat(art): the sailor's texture in the eight crew colours`.

### Task 4: The new sailor in the game

**Files:** Modify `Game/Sailors.cs`, `Game/PaletteSwap.cs` (comment), `Game/Scenarios/TavernScenarios.cs`, `Game/Scenarios/ArtScenarios.cs`, `tools/unity.ps1` (one row). Second commit: `tools/blender/build_art.py`, `tools/blender/models.json`, delete `Resources/Models/sailor.glb` and its `.meta`. Create `docs/art/review/characters-b/before-*.png`.

**Interfaces:**
- Consumes: `sailor_b.glb` with its thirteen parts, `ProbeCrew` and `ProbeKept`; the eight textures.
- Produces:
  ```csharp
  // Game/Sailors.cs
  internal const string Model = "sailor_b";
  internal const float HatScale = 1.25f;                     // hat_room.radius / hats.ROOM radius (0.2375 / 0.19); change both together
  internal static int CrewTexturesLoaded { get; }            // how many CrewTexture has loaded; 0 in grey box
  internal static Texture2D CrewTexture(int colour);         // Resources "Models/sailor_b_crew_<colour>", cached; null if missing
  internal static Material CrewMaterial(Material painted, int colour);   // cached copy of the model's painted material with every texture property that held a texture now holding CrewTexture(colour); `painted` itself if that is null
  public Color ColourOf(int id);                             // with a model: PaletteSwap.Swatch(Crew0 + c) for the crew texture c the Body renderer draws, else clear. Grey box: as today.
  ```
- The sailor is attached with `ArtLibrary.Attach(Model, s.Root, ownMaterials: true)`. `ApplyLook` gives every sailor renderer `CrewMaterial(its imported material, colour)` and runs `PaletteSwap.Recoloured` on the hat's meshes only. `BuildHat` multiplies the hat's `localScale` by `HatScale`. Nothing else in `Sailors` changes: `ArmLength`, the pendulums, the pointing arm and the pupils are as they are.
- glTFast's material property names are not assumed. `CrewMaterial` walks `GetTexturePropertyNames()`. If you need a name, read it from `game/Library/PackageCache/com.unity.cloud.gltfast@*/Runtime/Scripts/Material/MaterialProperty.cs` or log it at run time; say which.
- `ArtScenarios.SliceModels`: `"sailor"` becomes `"sailor_b"`. New picture `art-creature-far`: the creature on open deck from a standing player 3 m away.
- `tools/unity.ps1`: the `tavern-room` row gains `A = @{ TimeoutSec = 150 }`. The table stays at 34 rows.
- New keys. "Art only" keys report `true` with `-greybox`.
  | Scenario | Key | Passes when |
  |---|---|---|
  | `looks`, both windows | `otherSailorHasAllParts` (art only) | All thirteen names are found under the other player's avatar. |
  | `looks`, both windows | `crewTexturesLoadUnlessGreybox` | Art: `CrewTexture(c)` is not null for c 0 to 7. Grey box: `CrewTexturesLoaded` is 0. |
  | `looks`, both windows | `otherDrawsItsCrewPaint` (art only) | Every renderer of the other's sailor, the hat aside: not Palette or PaletteUnlit, shader supported and not `Hidden/InternalErrorShader`, and its texture is `CrewTexture(look.Colour)`. Every hat renderer wears Palette. |
  | `looks`, both windows | `sailorMeshesNotRecoloured` (art only) | No sailor mesh's name contains `_swatch`. |
  | `looks`, both windows | `hatScaledAndOnTheSocket` (art only) | With a hat: its `lossyScale` is `HatScale` within 0.001 on each axis, and it stands on `HatSocket` within 1 mm. |
  | `looks`, both windows | `headInsideTheHatRoom` (art only) | Every `Body` mesh vertex above `HatSocket` is inside the half-ellipsoid 0.19 by 0.22 m times the hat's own `lossyScale.x`, within 2 mm. |
  | `tavern-room`, chest open | `ownSailorIsModelledUnlessGreybox` | `Sailors.Modelled(me)` equals art. |
  | `tavern-room`, chest open | `crewColoursNearTheirSwatch` (art only) | For c 0 to 7 (`sync.Request`, no hat): the pixel at `ProbeCrew`, with the lanterns and sun off, one white shadowless test light from the camera and post-processing off. After one brightness factor fitted to all eight readings, each is nearer its own swatch than any other, and within 0.2 of it. None is within 0.3 of magenta. |
  | `tavern-room`, chest open | `crewColoursSmallestGap` (art only) | The same eight pixels under the tavern's own light, as played: `t.Report(key, smallestPairwiseDistance, 0.08f, 2f)`. Log all eight readings. |
  | `tavern-room`, chest open | `crewColoursDifferInTavernLight` | `crewColoursSmallestGap_ok`, reported under this name too. |
  | `tavern-room`, chest open | `keptPaintStaysPut` (art only) | The pixel at `ProbeKept` moves less than 0.03 across the eight colours, under the test light. |
  | `tavern-room`, chest open | `chestCameraFramesEveryHat` | At `GameSettings.Fov` 50 (restored after): for hats 0 to 5, every corner of the hat's renderer bounds, the top of the head and the feet are on screen, at least 2 percent of the height inside the edge. |
- Pictures from `tavern-room`, chest open: `chest-colour-0` to `-7`; `chest-hat-1` to `-5`; `sailor-side` and `sailor-back` (the scenario sets `rig.Yaw` 90 and 180 degrees off the player's after the player's `Update`; `CameraRig` runs at order 100 in `LateUpdate`); and a display creature (`ArtLibrary.Attach` of a constant model name, `"scuttler"` for now, on an empty holder standing on the floor 1.5 m into the room from spot 0) as `creature-front`, `creature-side`, `creature-back` from 1.2 m.
- Existing keys that must still pass and are re-proved by the breaks below: `otherIsModelledUnlessGreybox`, `otherColourMatchesLook`, `otherHatMatchesLook`, `armPointsAtHeldThing`, `knifeIsTheSignersColour`, `ownSailorShown`, `ownSailorHiddenAgain`, `chestCameraSeesTheSailor`.

- [ ] **Step 1: Write the keys and the pictures.** A missing `ProbeCrew` reports the key `false` and the scenario carries on. So that this compiles and still draws the old sailor, add the new `Sailors` members as stand-ins that change nothing: `Model = "sailor"`, `HatScale = 1f`, `CrewTexture` returning null, `CrewTexturesLoaded` 0, `CrewMaterial` returning `painted`. Leave `SliceModels` alone until Step 3.
- [ ] **Step 2: Run on the old model, see the keys fail, and keep the pictures.** `pwsh tools/unity.ps1 build`, then `all -Only looks,tavern-room,art-slice`. Expected: compile clean; FAIL on `crewTexturesLoadUnlessGreybox`, `otherDrawsItsCrewPaint`, `crewColoursNearTheirSwatch` and `keptPaintStaysPut` at least (no crew texture, no probe, the Palette on the sailor). The two hat keys may pass here: the old head fits the old hats. Copy `chest-colour-*`, `chest-hat-*`, `chest-open`, `sailor-side`, `sailor-back`, `creature-*`, `art-scuttler`, `art-creature-far`, `host-looks-other` and `joiner-looks-holding` from `game/Builds/Shipfaced/selftest/` to `docs/art/review/characters-b/` with `before-` in front of each name. These are the old models as they were at the branch point.
- [ ] **Step 3: Implement** the `Sailors.cs` changes.
- [ ] **Step 4: Run both ways.** `pwsh tools/unity.ps1 build`; `all -Only looks,tavern-room,tavern-signon,full-run,session-end-clean,art-slice`; the same with `-Greybox`. Expected: every row PASS. Report how long `tavern-room` took.
- [ ] **Step 5: Show the keys can fail.** Breaks may share a build when they fail different keys; record the FAIL lines for each, restore with `git checkout -- game`, rebuild.
  | Break | Must fail |
  |---|---|
  | `Sailors.Build` looks up `"FootX"` | `otherSailorHasAllParts`, `otherIsModelledUnlessGreybox`, `ownSailorIsModelledUnlessGreybox` |
  | `ApplyLook` always passes colour 0 to `CrewMaterial` | `otherDrawsItsCrewPaint`, `otherColourMatchesLook`, `crewColoursNearTheirSwatch`, `crewColoursDifferInTavernLight` |
  | `sailor_b_crew_5.jpg` and its `.meta` moved out, then `setup` and `build` | `crewTexturesLoadUnlessGreybox` |
  | `sailor_b_crew_0.jpg` copied over `sailor_b_crew_4.jpg`, then `setup` and `build` | `crewColoursNearTheirSwatch`, `crewColoursDifferInTavernLight` |
  | Attached without `ownMaterials` | `otherDrawsItsCrewPaint` |
  | `Recoloured` run on the sailor's meshes again | `sailorMeshesNotRecoloured` |
  | The `HatScale` multiply removed | `hatScaledAndOnTheSocket`, `headInsideTheHatRoom` |
  | `LooksChest.PullBackM` 1.2 | `chestCameraFramesEveryHat` |
  | The pointing block skipped (`s.Point` held at 0) | `armPointsAtHeldThing` |
  | The kept probe read at `ProbeCrew` | `keptPaintStaysPut` (this shows the key reads pixels; the mask's own proof is `crew_keeps_others`) |
  | `ArtLibrary.Source` ignores `Greybox` for `sailor_b`, run with `-Greybox` | `ownSailorIsModelledUnlessGreybox`, `crewTexturesLoadUnlessGreybox` |
- [ ] **Step 6: Look.** Open `chest-colour-*`, `chest-hat-*`, `sailor-side`, `sailor-back`, `host-looks-other`, `joiner-looks-holding` beside the target. Say: whether each hat sits on the head without the head showing through; whether the body reads narrower than the target (if so set `widen` in the spec, take the sailor in again, and say so); whether any two colours are hard to tell apart; whether a seam shows at the raised arm. If `HatScale` should change, change `hat_room` with it, take in again, and rerun Step 4.
- [ ] **Step 7: Commit** `feat(game): the bobblehead sailor, in the eight crew colours`.
- [ ] **Step 8: The old sailor leaves the build, in its own commit.** Take `sailor` out of `build_art.MODELS`, `sailor_variants` out of `VARIANT_SHEETS` and `sailor` out of the import line (`assets/sailor.py` stays in the tree, unused). `git rm` `sailor.glb` and its `.meta`. Remove the `sailor` entry from `models.json` by hand (a `-Only` build prunes nothing). `pwsh tools/art.ps1 selftest`, `pwsh tools/unity.ps1 setup`, `build`, `all -Only looks,art-slice,tavern-room`. Expected: all PASS. Commit `chore(art): the scripted sailor leaves the build`.

### Task 5: The Nibbler model

**Files:**
- Create: `tools/blender/intake/nibbler.json`, `Resources/Models/nibbler.glb` (+ `.meta`), `docs/art/review/nibbler.png`, `nibbler_moved.png`
- Modify: `tools/blender/models.json` (by the intake), `tools/blender/register_art.py` (one `ABOUT` entry)

**Interfaces:**
- Consumes: Task 1. Source `Q:/PFS-Media/source/_intake/shipfaced_characters/nibbler.glb`, sha256 `3c319b0b6d3b2a8873cbaefcff0967bb5d2ae14b7fdc304e89641c6744ef527c`. Pictures: `Q:\PFS-Media\source\creatures\shipfaced_nibbler\ref\`.
- Produces the model `nibbler`, `library_id` `shipfaced.creature.nibbler`, folder `creatures/shipfaced_nibbler`. Fixed values:
  - `size[2]` 0.50 (feet to the tip of the crest); `origin` z 0.25, x 0, y at the middle of the body, not of the bounds (the tail drags the bounds back); `budget` 3000; `body_budget` 2500.
  - `requires`: `Body`, `EyeL`, `EyeR`, `PupilL`, `PupilR`, `ArmL`, `ArmR`. `Jaw` is added only by Step 5.
  - `ArmL`, `ArmR` cut from `Body` at the shoulder, each `within` a box that stops short of the cheeks. `rest`: `ArmL` dir [0.3, -0.7, -0.65], `ArmR` [-0.3, -0.7, -0.65] (forward and down, hands at the chest). `swing_deg`: `ArmL` [75, 0, 0], `ArmR` [-75, 0, 0].
  - Eyes: the painted eyes sit under heavy brows. Give each eye a `lid` plane along its brow, so the eye white keeps the brow's flat top, and place the pupil low enough that it stays under the lid when it moves 0.28 of the radius.
  - The tail, the crest and the barnacles stay part of `Body`. No `hat_room`. No markers.
  - `made_with`: as the sailor's, with job `01a21c46-1686-7cf0-9d1b-44caf6cfce39`, picture `Q:/PFS-Media/source/creatures/shipfaced_nibbler/ref/nibbler_tpose_concept.png`, face limit 6000, and the back and side pictures named in `settings`.
  - `ABOUT["nibbler"]`: subkind `creature`, pivot `center`, script `intake`.
- The game's keys it must meet (Task 6): feet 0.21 to 0.27 below the origin, top 0.17 to 0.29 above it (the game swells it 3 percent as it breathes), pupils 0.05 to 0.25 ahead of the origin.

- [ ] **Step 1: Measure and look**, as Task 2 Step 1, with `size` [1, 1, 0.5].
- [ ] **Step 2: Decide whether it can be cut**, by Task 2 Step 2's rules less the head width. BLOCKED goes to the controller the same way.
- [ ] **Step 3: Write the failing spec** (no cuts or eyes). `pwsh tools/art.ps1 intake -Only nibbler`. Expected: `ART FAIL` with six `missing part` lines.
- [ ] **Step 4: Add the arms and eyes.** Expected: `problems=0`, `ART PASS`.
- [ ] **Step 5: Try the jaw once.** Add a `Jaw` cut from `Body`: a plane under the teeth, `within` a box that takes the chin and not the cheeks, `joint` on the hinge line behind the mouth, `swing_deg` [28, 0, 0], and `Jaw` in `requires`. Look at `nibbler_moved.png`. Keep it only if the open mouth shows a clean cap, the teeth stay on the upper lip and the cheeks are not split. Otherwise take the cut and the name out and say so in the report: the game allows a creature with no `Jaw`.
- [ ] **Step 6: Look at both sheets** beside the target: the eyes still read as scowling; the arms meet the body at rest and swung; no cap is off colour; the tail and crest are whole; the body is still the purple players have learned.
- [ ] **Step 7: Same bytes**, **Step 8: registration, dry**, **Step 9: import** (`setup`, `build`, `test`), as Task 2 Steps 6 to 8, for `nibbler`.
- [ ] **Step 10: Commit** `feat(art): the Nibbler, taken in from Tripo and cut into parts`.

### Task 6: The Nibbler in the game

**Files:** Modify `Game/Scuttler.cs`, `Game/Scenarios/ArtScenarios.cs`, `Game/Scenarios/ScuttlerScenarios.cs`, `Game/Scenarios/TavernScenarios.cs` (the display creature's model name). Second commit: `tools/blender/build_art.py`, `tools/blender/models.json`, delete `Resources/Models/scuttler.glb` and its `.meta`.

**Interfaces:**
- Consumes: `nibbler.glb`.
- Produces: `Scuttler.BuildModel` uses `internal const string Model = "nibbler"` and `ArtLibrary.Attach(Model, visual, ownMaterials: true)`. Nothing else in the file changes: `PupilRest`, the jaw and arm angles, the squash, the breath and the capsule are as they are. `ArtScenarios.SliceModels`: `"scuttler"` becomes `"nibbler"`. The display creature in `tavern-room` uses `"nibbler"` with `ownMaterials`.
- Keys.
  | Scenario | Key | Passes when |
  |---|---|---|
  | `art-slice` | `creatureDrawsItsPaint` (art only) | Every renderer under the creature's `Looks/Model`: not Palette, shader supported and not the error shader, a texture set. |
  | `art-slice` | `creatureReadsPurple` (both looks) | From the `art-scuttler` pose, the pixel at the creature's middle has red and blue each over 0.04 above green, and is over 0.3 from magenta. |
  | `art-slice` | `creatureHasItsArms` (art only) | `ArmL` and `ArmR` are found. Also `t.Report("creatureHasJaw", 0 or 1)`, no range. |
  | `scuttler-loop`, both windows | `pupilFarthestInEyeRadii` (both looks) | Over every frame of one wind-up: the largest distance of a pupil from its eye's centre, in the eye's own space, over the eye's radius (half its mesh's width; 0.5 on the grey box). `t.Report(key, value, 0f, 1f)`. |
  | `scuttler-loop`, both windows | `armsFlailInWindUp` (art only) | At some frame of that wind-up `ArmL`'s `localRotation` is over 20 degrees from rest. |
- Existing `art-slice` keys that must pass on the new model: `sliceModelsLoadedUnlessGreybox`, `scuttlerModelledUnlessGreybox`, `scuttlerBodyUnchanged`, `scuttlerEyesForwardM`, `scuttlerFeetBelowCentreM`, `scuttlerHeadAboveCentreM`.

- [ ] **Step 1: Write the keys.**
- [ ] **Step 2: Build and run and see them fail.** `pwsh tools/unity.ps1 build`, `all -Only art-slice,scuttler-loop`. Expected: `creatureDrawsItsPaint` FAIL (the palette model is still attached).
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run both ways.** `build`; `all -Only art-slice,scuttler,scuttler-loop,scuttler-two,full-run,tavern-room`; the same with `-Greybox`. Expected: every row PASS. If a feet, head or eyes key is out of range, fix `origin` or `size[2]` in `nibbler.json`, take it in again, and say so; do not widen a range.
- [ ] **Step 5: Show the keys can fail.**
  | Break | Must fail |
  |---|---|
  | `Model = "nibblr"` | `scuttlerModelledUnlessGreybox`, `creatureHasItsArms` |
  | Attached without `ownMaterials` | `creatureDrawsItsPaint` |
  | `pupilUnit` multiplied by 4 | `pupilFarthestInEyeRadii` |
  | The arms looked up as `"ArmX"` | `creatureHasItsArms`, `armsFlailInWindUp` |
  | The purple probe moved 1 m to one side | `creatureReadsPurple` |
  | `ArtLibrary.Source` ignores `Greybox` for `nibbler`, run with `-Greybox` | `scuttlerModelledUnlessGreybox` |
- [ ] **Step 6: Look** at `art-scuttler`, `art-creature-far`, `creature-front`, `-side`, `-back` and the `windup` pictures beside the target. Say whether the pupils move, whether the squash shows a gap at an arm or the jaw, and whether it reads at 3 m.
- [ ] **Step 7: Commit** `feat(game): the Nibbler model replaces the bean`.
- [ ] **Step 8: The old model leaves the build, in its own commit, only now.** Take `scuttler` out of `build_art.MODELS`, `scuttler_variants` out of `VARIANT_SHEETS` and `scuttler` out of the import line (`assets/scuttler.py` stays, unused). `git rm` `scuttler.glb` and its `.meta`. Remove the `scuttler` entry from `models.json` by hand. Do not touch `reviews.json`, `ABOUT["scuttler"]` or the palette. Run `pwsh tools/art.ps1 selftest`; the dry registration (if it objects to the approval record with no model, report its words and change nothing); `pwsh tools/unity.ps1 setup`, `build`, `all -Only art-slice,scuttler-loop`. Expected: all PASS. Commit `chore(art): the scripted Scuttler model leaves the build; its approval record stays`.

### Task 7: Scuttler becomes Nibbler

**Files:** every `.cs` under `game/Assets/Shipfaced/` that says Scuttler, `Resources/Mats/Scuttler.mat`, `tools/unity.ps1`, and five documents. Nothing under `tools/blender/`.

**Interfaces:**
- Consumes: Tasks 4 and 6 committed and passing.
- Produces, exactly:
  | What | From | To |
  |---|---|---|
  | Types | `Scuttler`, `ScuttlerCrew`, `ScuttlerBrain`, `ScuttlerPhase`, `ScuttlerRosterMsg`, `ScuttlerStateMsg`, `ScuttlerBrainTests` | `Nibbler`, `NibblerCrew`, `NibblerBrain`, `NibblerPhase`, `NibblerRosterMsg`, `NibblerStateMsg`, `NibblerBrainTests` |
  | Files, each with its `.meta`, by `git mv` | `Game/Scuttler.cs`, `Game/ScuttlerCrew.cs`, `Sim/ScuttlerBrain.cs`, `Tests/EditMode/ScuttlerBrainTests.cs`, `Game/Scenarios/ScuttlerScenarios.cs`, `Game/Scenarios/ScuttlerScenarios.Two.cs` | the same with `Nibbler` |
  | Material, with its `.meta`, by `git mv` | `Resources/Mats/Scuttler.mat` (`m_Name`, `BuildTools.Mat("Scuttler", ...)`, `Load("Scuttler")`) | `Nibbler` |
  | Scenario names and `$AllScenarios` rows | `scuttler`, `scuttler-loop`, `scuttler-two`, and the label `scuttler-loop host -greybox` | `nibbler`, `nibbler-loop`, `nibbler-two`, `nibbler-loop host -greybox` |
  | Everything else in those `.cs` files: members, parameters, locals, report keys, picture names, object names (`"Scuttler" + id`), the log line `Scuttler seed`, the clip name, comments | `Scuttler`, `scuttler` | `Nibbler`, `nibbler` |
- Left as written: `tools/blender/assets/scuttler.py` and `sailor.py`, the palette's `scuttler*` swatch names (only the old script uses them), `ABOUT["scuttler"]`, `reviews.json`, every dated plan and rulings document, `docs/superpowers/specs/2026-11-26-art-direction-b-design.md`, `docs/playtests/m1-protocol.md`, the M1 playtest zip, old pictures under `docs/art/review/`.

- [ ] **Step 1: The code, one commit.** Do the moves with `git mv`, then the replacement, in every `.cs` under `game/Assets/Shipfaced/` except `Game/Copy.cs`, in `Scuttler.mat` and in `tools/unity.ps1`. Change nothing else in the same commit: no reformatting, no reordering.
- [ ] **Step 2: Check it is only a rename.** Search `game/Assets/Shipfaced` and `tools/unity.ps1` for `scuttler`, any case. Expected: one line, in `Game/Copy.cs`. `git diff --cached -M --stat`: the six files and the material show as renames.
- [ ] **Step 3: Run.** `pwsh tools/unity.ps1 setup`, `build`, `test`. Expected: `passed=96 failed=0`. `pwsh tools/unity.ps1 test -Filter NibblerBrainTests`: `passed=13 failed=0`. `pwsh tools/unity.ps1 all -Only scuttler`: `FAIL: -Only names unknown scenario(s): scuttler`. `pwsh tools/unity.ps1 all -Only nibbler,nibbler-loop,nibbler-two,art-slice,full-run,tavern-signon,session-end-clean`, then with `-Greybox`: every row PASS.
- [ ] **Step 4: Commit** `refactor: the Scuttler is the Nibbler in the code`.
- [ ] **Step 5: The word a player reads, its own commit.** `Game/Copy.cs`:
  ```csharp
  // TODO(joel): "Nibbler" is your word; the plural "Nibblers" is the agent's.
  public static string CrewLine(int players, int nibblers) => "Crew: " + players + "   Nibblers aboard: " + nibblers;
  ```
  `build`, `selftest menu-look`. Open the `hud` picture and confirm the line. Commit `feat(game): the HUD says Nibblers`.
- [ ] **Step 6: The living documents, their own commit.** In `CLAUDE.md`, `docs/superpowers/specs/2026-11-22-shipfaced-design.md`, `docs/superpowers/specs/2026-11-24-tavern-lobby-design.md`, `docs/art/style-sheet.md` and `docs/art/blender-processes.md`: the creature is the Nibbler. Read each file fresh first; another agent has been editing them. Where a sentence is about the old model's file (`scuttler.glb`, `scuttler.py`), keep the file name. "Driller Scuttler" and "Thief Scuttler" in the 2026-11-22 design become "Driller Nibbler" and "Thief Nibbler"; list that for Joel in Task 8's rulings. Commit `docs: the creature is the Nibbler`.

### Task 8: The slice, handed over

**Files:** Modify `docs/art/style-sheet.md`, `docs/art/blender-processes.md`, `CLAUDE.md`. Create `docs/superpowers/plans/2026-11-27-characters-b-rulings.md`, `docs/art/review/characters-b/after-*.png`.

- [ ] **Step 1: The final run, on the last code commit.** `pwsh tools/unity.ps1 setup`, `build`, `test`, then `all` and `all -Greybox` as tracked background jobs, one after the other. Expected: `passed=96 failed=0`; `ALL DONE: passed=34 failed=0 total=34` both times. `pwsh tools/art.ps1 selftest`: `failed=0`.
- [ ] **Step 2: Pictures.** From the art run, copy the pictures Task 4 Step 2 named (now `art-nibbler` for `art-scuttler`) to `docs/art/review/characters-b/` with `after-` in front. Keep the network address out of every picture.
- [ ] **Step 3: The rulings document**, in the form of `2026-11-26-art-direction-b-rulings.md`:
  - A table with a row per view and three pictures across: before, after, the target (`concept-characters.jpg`). Views: each character from the front, side and back in the tavern's light; the sailor in each of the eight colours; the sailor in each hat; the Nibbler on the dinghy at 3 m.
  - Every decision made for Joel in Tasks 1 to 7, each with what it costs if wrong. At least: the model name `sailor_b`; the old sailor and old Scuttler model leaving the build; cut positions and cap method; eye sizes and the Nibbler's lids; `Jaw` kept or left out; `HatScale` and how high the hats sit beside the target picture; the tint numbers and any two colours that sit close (with `crewColoursSmallestGap`); where the textures live; `ColourOf`'s new meaning; "Nibblers", "Driller Nibbler", "Thief Nibbler"; the documents left as written.
  - Measured numbers: triangles, sizes, the head's overhang past the capsule, the Nibbler's reach past its capsule, `tavernFrameMs` before and after.
  - What no check covers: a person walking it; whether the bigger head reads well from 1.6 m with other players' eyes at about 1.4 m; hats of neighbours overlapping at the 0.9 m spots; more than two players; a seam seen in motion; the look on another PC; the licence of Tripo and Higgsfield output.
  - The models awaiting Joel's look: `sailor_b`, `nibbler`, the eight textures, the five hats at their new size. Nothing is registered or approved.
- [ ] **Step 4: Notes.** `style-sheet.md`: the budgets table (sailor 6,000 and Nibbler 3,000, as built), the contracts (parts, sockets, `L` and `R`, the hat room at 1.25, crew textures, the drift list now two GLBs). `blender-processes.md`: rows B3 and B4, and "Cutting a character into parts" with what the two real cuts taught. `CLAUDE.md`: the stage lines, the art selftest's case count, `Nibbler`, the branch, this plan and the rulings.
- [ ] **Step 5: Commit** `docs: characters in art direction B, notes, pictures and decisions`.
- [ ] **Step 6 (controller): show Joel** the table, the build to walk, the rulings and the models awaiting his look.

---
