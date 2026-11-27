# Art Direction B, First Slice: Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Rebuild the tavern room to art direction B (bigger, dark timber, night light with lantern shadows) and stand up two ways of making models (scripted with painted textures; taken in from Tripo), so Joel can judge the direction from in-game screenshots.

**Architecture:** The Blender kit gains painted-texture models and an intake step for outside GLBs; both export GLBs that keep their own materials. The game's `ArtLibrary` gains a way to keep a model's own material, the tavern's sizes and light change in `TavernBuilder`, `SceneLook` and the render settings, and every body stays a code-built primitive with its collider. Stage A (Tasks 1 to 6) needs nothing from Joel and ends with the new empty room. Stage B (Tasks 7 to 9) dresses one end with Tripo props and waits on Joel.

**Tech Stack:** Unity 6000.3.21f1 (URP, glTFast), C#, headless Blender 5.2 with Python, PowerShell 7 tooling (`tools/unity.ps1`, `tools/art.ps1`).

**Spec:** `docs/superpowers/specs/2026-11-26-art-direction-b-design.md`. Parent: `docs/superpowers/specs/2026-11-24-tavern-lobby-design.md`.

## Global Constraints

- Branch `art/direction-b`. One concern per commit, a commit per task. Never push. Do not touch `m1/dinghy-greybox`, `art/style-slice`, `feature/tavern-lobby`, `spike/art-b-test` or `game/Builds/shipfaced-m1-*`.
- **Grey box does not change.** With `-greybox` no textured model is loaded, the primitives draw, and the sea, sky and ambient are M1's. Every scenario passes both with art and with `-greybox`.
- **The rules of the lobby and the voyage do not change.** Only sizes, positions, light and looks move. `PlayerSync.AvatarOf(id)` still returns a transform 0.85 m above the feet.
- Every tavern body is a code-built primitive with its collider; a model hangs under it. A prop keeps its game size; the model is made to fit.
- Characters, hats and the knife stay on the palette material. Nothing in this plan changes them, the notice board or the panels.
- Painted textures: base colour only, at most 1024 px, drawn rough and non-metallic. No normal maps, no metal or gloss maps.
- Budgets: a prop up to 3,000 triangles, a centrepiece up to 4,000, the room shell up to 12,000, the tavern as placed under 150,000.
- The tavern holds 60 frames a second or better on this PC at 1600 by 900.
- A scenario check must be shown failing under a deliberate break before it counts. A new validator check must be shown rejecting a broken model in `art.ps1 selftest`.
- Only one Unity or game window at a time. Automated runs go through `tools/unity.ps1` with `-autotest`, and never create a Steam lobby, open the overlay, or send or accept an invite.
- **Implementers generate nothing and spend nothing.** Pictures, textures and Tripo models are inputs the controller or Joel puts in place (see "Inputs"). No downloads, no asset store, no network.
- Never run `tools/art.ps1 approve` or `register_art.py --approve`. Never edit `Q:\PFS-Media\index\` by hand. Never invent a licence fact: where one is unknown, leave `TODO(joel):`.
- `.blend` files, source pictures and incoming GLBs live under `Q:\PFS-Media`, never in the repo. The repo holds GLBs under `Resources/Models/`, the shared textures and small review pictures.
- On-screen words are placeholders under the `TODO(joel)` header in `Game/Copy.cs`. Do not create modules named Utils, Helpers, Common, Shared or Misc. Never commit secrets.

## Review Focus

1. **A player outside or stuck in the bigger room.** Expected: arriving, straying and the chest camera all work at the new size; nobody spawns inside the bar or a wall. Tests in Task 3 (`tavern-room`: `playerAtSpot0`, `strayPlayerReturned`, `spotsAreClearOfBodies`, `chestCameraHasRoomFromTheSide`).
2. **Lanterns that do not light the room.** The Forward path lights an object with at most a few extra lights. Expected: every lantern lights the floor under it. Test in Task 4 (`tavern-room`: `everyLanternLightsTheFloor`).
3. **The sun leaking in, or lantern shadows blacking out the walls.** The room hides the sun with shadow-only boxes that sit exactly on the walls. Expected: no sun on the floor, and the walls are lit by the lanterns. Tests in Task 4 (`sunDoesNotReachTheFloor`, `wallsAreLitByLanterns`).
4. **A textured model drawn without its texture in the built game** (magenta, black or flat). Expected: the shell draws its timber. Test in Task 3 (`shellDrawsItsTexture`).
5. **Grey box quietly changing.** Expected: with `-greybox` no textured model loads and the ambient is M1's. Test in Task 3 (`noTexturedModelInGreybox`) and the full run both ways in Tasks 6 and 9.

## Inputs (not implementer work)

| Input | Who | Needed by | Where it lands |
|---|---|---|---|
| Six shared painted textures, 1024 px: `timber_dark`, `timber_light`, `paint_green`, `plaster`, `iron`, `brass` | Controller, with Higgsfield's image model (inside the design's 60-credit limit), checked against concept B and for tiling | Task 1 | `tools/blender/textures/<name>.jpg`, plus `tools/blender/textures/README.md` saying how each was made (service, model, prompt, date, job id) |
| Concept pictures for thirteen props (Stage A review) on one sheet, at each prop's game proportions | Controller makes them; **Joel marks each keep or redo** | Task 7 | `Q:\PFS-Media` (reference only; never shipped) |
| Thirteen Tripo GLBs (Stage A review) from Joel's paid Tripo account (at most 3,000 faces, texture on, PBR off) | Joel, or the controller once it can reach the account | Task 7 | An incoming folder under `Q:\PFS-Media\source\`, chosen in Task 5 from that drive's own rules |
| What the slice may spend on Tripo; the Higgsfield terms read | Joel | Tasks 7 and 9 | Recorded in the rulings document |

## File Structure

| File | Responsibility |
|---|---|
| `tools/blender/sf_kit/textures.py` (new) | The shared texture set and the material that draws one |
| `tools/blender/sf_kit/timber.py` (new) | Bevelled planks, staves, studs and the textured-model builder, promoted from the test's `spike_models.py` |
| `tools/blender/sf_kit/export.py`, `validate.py`, `render.py` | Gain a textured path beside the palette path |
| `tools/blender/sf_kit/intake.py` (new) | Takes an outside GLB to game size, facing, origin and budget |
| `tools/blender/intake/<name>.json` (new) | One spec per taken-in prop |
| `tools/blender/build_art.py`, `tools/art.ps1` | Route a model by its look; new `intake` verb |
| `tools/blender/assets/tavern.py` | The room shell and bar at the new size, textured |
| `tools/blender/register_art.py` | Sidecars that tell the truth about textured and taken-in models |
| `Game/ArtLibrary.cs` | Keep a model's own material when asked |
| `Game/TavernBuilder.cs` | Sizes, layout, lanterns, dressing |
| `Game/SceneLook.cs`, `Editor/BuildTools.cs` | Night fill; render settings for lantern shadows and light count |
| `Game/Scenarios/TavernScenarios.cs` (+ `RunScenarios.cs`) | Checks that follow the room |

Paths like `Game/X.cs` are under `game/Assets/Shipfaced/`.

---

## Stage A: the room, the light and the two pipelines

### Task 1: Painted-texture models in the Blender kit

**Files:**
- Create: `tools/blender/sf_kit/textures.py`, `tools/blender/sf_kit/timber.py`
- Modify: `tools/blender/sf_kit/export.py`, `tools/blender/sf_kit/validate.py`, `tools/blender/sf_kit/render.py`, `tools/blender/build_art.py`
- Read first: the test's script, `C:\Users\phoen\AppData\Local\Temp\claude\616f2a3ef20a097a\0b33e5fa-d7e6-492f-bd43-62d6e4d2c971\scratchpad\concepts\test\spike_models.py`, and its renders in `docs/art/review/direction-b/test-*-two-ways.jpg`

**Interfaces:**
- Consumes: `tools/blender/textures/<name>.jpg` (Inputs).
- Produces:
  ```python
  # sf_kit/textures.py
  NAMES = ("timber_dark", "timber_light", "paint_green", "plaster", "iron", "brass")
  TILE_M = 0.6                       # one texture tile per 0.6 m
  MAX_PX = 1024
  def path(name: str) -> str         # absolute path of the shared texture; raises KeyError for an unknown name
  def material(name: str)            # bpy material "tex_<name>": the image times the vertex colour "Color", roughness 0.9, metallic 0

  # sf_kit/timber.py  (bodies promoted from spike_models.py; same behaviour, same seeds give the same mesh)
  def plank_outline(r, w, L, segs=2, chip=0.5, ding=0.45, wobble=0.0015, skew=0.004)
  def slab(outline, t, c, back=False)
  def cbox(size, c)
  def stud(radius, height, sides=6, r=None)
  def frame(along, out, origin, spin=0.0)
  def bend(L, bow=0.0, twist=0.0, sweep=0.0)
  def box_uv(ou, ov)
  class TexturedModel:
      def __init__(self, name: str, seed: int)
      def emit(self, bm, mat, M=None, tint=None, flat=False, uv=None, warp=None, dark=1.0, auto_edges=False)
      def rivet(self, pos, normal, mat="iron", radius=0.009, height=0.007, up=(0, 0, 1))
      def build(self, parent=None)   # one mesh object per material, named "<name>_<material>", under an empty "<name>"; returns the empty

  # sf_kit/export.py
  def glb_textured(root_ob, path)    # as glb(), but export_materials="EXPORT", export_vertex_color="MATERIAL", images embedded as JPEG

  # sf_kit/validate.py
  def check_textured(root_ob, spec, own_texture=False)   # same return form as check()
  ```
- A model spec gains `"look": "textured"`. `build_art.build_one` uses `check_textured` and `glb_textured` for it and `check` and `glb` otherwise. `own_texture=True` is for taken-in models (Task 5): one material with its own image instead of the shared set.
- `check_textured` rejects: no meshes; triangles over `budget`; a missing `part`; a scale that is not 1 or a rotation that is not 0; a polygon that is not a triangle; not exactly one UV set; a material that is not one of `textures.NAMES` (or, with `own_texture`, more than one material or a material with no image); an image larger than `MAX_PX` on either side; a metallic value above 0 or a normal map; no vertex colour layer `Color` (shared-set models only); extent beyond `size` plus `SIZE_SLACK`; the centre rule as in `check`.

- [ ] **Step 1: Write the failing selftest cases.** In `build_art.selftest()`, add one deliberately broken textured model per rejection above (eleven cases) and one good one, each asserting the exact problem text that `check_textured` must return, in the style of the existing palette cases.
- [ ] **Step 2: Run it and see it fail.** `pwsh tools/art.ps1 selftest`. Expected: FAIL naming `check_textured`.
- [ ] **Step 3: Implement** `textures.py`, `timber.py` (move the bodies from `spike_models.py`; keep the two-part vertex-colour workaround: one mesh per material, and the colour wired into every material), `glb_textured`, `check_textured`.
- [ ] **Step 4: Teach the review sheet to draw textures.** `render.stills` and `render.sheet` draw a textured model with its own materials under the same light they use today. The palette path is unchanged.
- [ ] **Step 5: Run the selftest.** `pwsh tools/art.ps1 selftest`. Expected: `SF_ART_RESULT ... failed=0`.
- [ ] **Step 6: Prove nothing moved for palette models.** `pwsh tools/art.ps1 build`, then `git status`: no `.glb` under `Resources/Models/` changed except `scuttler.glb` (known to change bytes every build; `git checkout` it).
- [ ] **Step 7: Commit** `feat(art): painted-texture models in the Blender kit`.

### Task 2: The room shell and the bar, at the new size

**Files:** Modify `tools/blender/assets/tavern.py`, `tools/blender/build_art.py` (registry only if a name changes).

**Interfaces:**
- Consumes: Task 1.
- Produces (constants the game copies by hand in Task 3):
  ```python
  HW, HD, H = 7.0, 5.0, 3.6          # half width (x), half depth (y in Blender, z in Unity), height
  FLOOR_T, BOARD_T = 0.04, 0.06      # unchanged
  DOOR_W, DOOR_H = 1.2, 2.2
  WINDOW_X, WINDOW_W, WINDOW_H, WINDOW_Z = 3.6, 1.0, 0.9, 1.4
  BEAM_Y = (-3.75, -1.25, 1.25, 3.75)
  COUNTER_L, COUNTER_H, COUNTER_D = 4.6, 1.1, 0.7
  ```
- `tavern_shell`: `{"look": "textured", "budget": 12000, "size": (2*(HW+BOARD_T), 2*(HD+BOARD_T), FLOOR_T+H+BOARD_T), "centre": "base", "parts": ("Floor", "WallN", "WallS", "WallE", "WallW", "Ceiling", "Beams", "Door", "Windows")}`. Each part is its own `TexturedModel` under the shell's root, so the game can treat the pieces separately. `Windows` is the frames only: the game draws the panes.
- `tavern_counter`: `{"look": "textured", "budget": 3000, "size": (COUNTER_L, 1.6, 2.25), "centre": "base", "parts": ("Counter", "Shelves")}`, origin where it is today (`COUNTER_Y`). Three shelves, empty: bottles arrive as props in Stage B.
- The look, from the design and `docs/art/review/direction-b/concept-room-a-vs-b.jpg` (B, the right half): a dark plank floor of separate uneven boards; timber-framed walls with stained plaster panels between dark posts; heavy beams; a ledged plank door; window frames. Nothing perfectly square. `timber_dark` for floor, posts, beams and door; `plaster` for wall panels; `timber_light` for the counter front; `iron` for hinges and studs.

- [ ] **Step 1: Build and see the budget and parts checks fail** on the old shell spec edited to the new one. `pwsh tools/art.ps1 build -Only tavern_shell,tavern_counter`. Expected: FAIL (missing parts `WallN`...).
- [ ] **Step 2: Implement** `shell()` and `counter()` with `TexturedModel` parts.
- [ ] **Step 3: Build.** `pwsh tools/art.ps1 build -Only tavern_shell,tavern_counter`. Expected: `failed=0`; triangle counts reported.
- [ ] **Step 4: Look.** Open `docs/art/review/tavern_shell.png` and `tavern_counter.png` with your image-reading tool, beside concept B. Say plainly where they fall short; fix what a script can fix; stop when another pass stops helping.
- [ ] **Step 5: Commit** `feat(art): the tavern shell and bar in dark timber, at 14 by 10 m`.

### Task 3: The game keeps a model's own look, and the room grows

**Files:** Modify `Game/ArtLibrary.cs`, `Game/TavernBuilder.cs`, `Editor/BuildTools.cs` (one material), `Game/Scenarios/TavernScenarios.cs`, `Game/Scenarios/RunScenarios.cs`, `Game/LooksChest.cs` (a comment only).

**Interfaces:**
- Consumes: Task 2's GLBs and constants.
- Produces:
  ```csharp
  // Game/ArtLibrary.cs: one new optional parameter, last.
  public static Transform Attach(string model, Transform parent, bool realSize = true, bool distant = false, bool ownMaterials = false);
  // ownMaterials: the model keeps the materials it was imported with; shadows on, colliders removed, as today.

  // Game/TavernBuilder.cs
  public const float HalfWidth = 7f, HalfDepth = 5f, Height = 3.6f;
  static readonly float[] SpotX = { -0.45f, 0.45f, -1.35f, 1.35f };   // 0.9 m apart
  const float FrontRowZ = 4.25f, BackRowZ = 3.45f;
  public static readonly Vector3 BoardCentre = Origin + new Vector3(-1.0f, 1.5f, -HalfDepth + 0.04f);
  public static readonly Vector3 ChestCentre = Origin + new Vector3(-6.25f, 0.6f, -4.45f);   // lid top; the -x, -z corner, the bar's end of the room
  // Counter body: centre (-5.75, 0.55, 0.5), size (4.6, 1.1, 0.7), yaw 90. Shelf body: against the -x wall behind it.
  // Door (1.2 x 2.2) centred on the +z wall. Window panes at x = +-3.6, 1.0 x 0.9, bottom at 1.4.
  static readonly Vector3[] LanternAt;   // eight: x in {-4.5, -1.5, 1.5, 4.5}, z in {-2.0, 2.0}
  ```
- `TableAt` and `BarrelAt` and their bodies are removed. The chest keeps today's `tavern_chest` model until Task 8 replaces it. The shell and counter are attached with `ownMaterials: true`.
- Window panes are always drawn, with a new unlit material `Mats/WindowNight`, colour (0.10, 0.14, 0.24), made in `BuildTools.CreateMaterials`.
- Scenario stand points are written as offsets from `TavernBuilder.ChestCentre` and `BoardCentre`, not from `Origin`, so a later move does not break them: `AtChest = ChestCentre + (1.05, -0.55, 1.05)`; `BesideChest = { ChestCentre + (-0.35, -0.55, 0.85), ChestCentre + (1.05, -0.55, -0.15) }`. `TavernModels` becomes the six the room uses: shell, counter, lantern, board, knife, chest.
- New keys in `tavern-room`:
  - `spotsAreClearOfBodies`: a capsule of radius 0.3 and height 1.7 at each of the eight spots overlaps no collider but the floor.
  - `shellDrawsItsTexture` (art only; `true` in grey box): two floor pixels 0.5 m apart, read with `PixelProbe` under a fixed test light, differ by more than 0.02 and neither is magenta.
  - `noTexturedModelInGreybox`: with `-greybox`, no renderer under the tavern root has a material other than the grey-box ones; with art, the shell's renderers do not use `Mats/Palette`.
  - Pictures `tavern-door`, `tavern-bar`, `tavern-board`, `tavern-chest`, `tavern-back` re-aimed for the new room.

- [ ] **Step 1: Write the three new keys and move the stand points.** Leave every existing key's meaning alone.
- [ ] **Step 2: Build and run and see them fail.** `pwsh tools/unity.ps1 setup`, `build`, `selftest tavern-room`. Expected: compile error on `ownMaterials`.
- [ ] **Step 3: Implement** `ArtLibrary`, the builder's sizes and layout, the material.
- [ ] **Step 4: Run the tavern scenarios both ways.** `pwsh tools/unity.ps1 all -Only tavern-room,tavern-signon,looks,full-run,session-end-clean,menu-look,steam-init`, then the same with `-Greybox`. Expected: all PASS.
- [ ] **Step 5: Show the new keys can fail.** Break 1: a spot moved inside the counter (`spotsAreClearOfBodies`). Break 2: the shell attached without `ownMaterials` (`shellDrawsItsTexture`, `noTexturedModelInGreybox` art side). Break 3: `Greybox` ignored for textured models (`noTexturedModelInGreybox` grey-box side). Record the FAIL lines; restore; rebuild.
- [ ] **Step 6: Look.** Open the five pictures in both looks and describe them. The room will look flat: the light is Task 4.
- [ ] **Step 7: Commit** `feat(game): the tavern is 14 by 10 m and its shell keeps its painted look`.

### Task 4: A tavern at night, with shadows

**Files:** Modify `Game/SceneLook.cs`, `Game/TavernBuilder.cs`, `Editor/BuildTools.cs`, `Game/Scenarios/TavernScenarios.cs`. Read `Game/Scenarios/SpikeArtScenarios.cs` on branch `spike/art-b-test` (`git show spike/art-b-test:game/Assets/Shipfaced/Game/Scenarios/SpikeArtScenarios.cs`) for the test's night light.

**Interfaces:**
- Consumes: Task 3.
- Produces:
  ```csharp
  // Game/SceneLook.cs: starting values; tune against concept B and say what you ended with.
  TavernSky = (0.16, 0.11, 0.07), TavernEquator = (0.13, 0.09, 0.06), TavernGround = (0.07, 0.05, 0.035)
  // Game/TavernBuilder.cs
  const float LampRange = 6f, LampIntensity = 2.6f;  LampColour = (1f, 0.66f, 0.36f)
  public const int ShadowLanterns;            // how many of the eight cast shadows: as many as hold 60 frames a second
  // Editor/BuildTools.cs TunePipeline
  m_AdditionalLightShadowsSupported = 1, m_AdditionalLightsShadowmapResolution = 2048
  ```
- **The light count.** The project draws Forward with `m_AdditionalLightsPerObjectLimit: 4`. Unity's manual says Forward allows at most 8 extra lights an object, and that Forward+ has no per-object limit and ignores that setting. Do this, in order: set the renderer data's rendering path to Forward+ through `TunePipeline` (check the enum value in the installed URP package source first, and check the project's own shaders, `Ocean`, `OceanArt`, `SkyArt`, `Bilge`, `BoardText`, for extra-light code that Forward+ changes); run `all` both ways. If anything breaks or the tavern drops under 60 frames a second, go back to Forward, set the per-object limit to 8, and rely on the shell being nine pieces.
- **The sun blockers.** Today the floor, walls and ceiling boxes are shadow-only casters whose inner faces lie exactly on the shell's. With lantern shadows on they can shadow the shell itself. Keep the colliders where they are and move the shadow-only casters at least 0.2 m outward (separate objects from the colliders), or use URP's shadow layers so lanterns ignore them. Say which.
- New keys in `tavern-room` (art only; `true` in grey box where noted):
  - `everyLanternLightsTheFloor`: for each lantern, the floor pixel under it is brighter with that lantern on than off, by more than 0.03.
  - `wallsAreLitByLanterns`: a wall pixel at 1.5 m height near a lantern is brighter than 0.08 with lanterns on, and darker with them off.
  - `propsCastLanternShadows`: a test box on the floor beside a shadow lantern leaves a floor pixel in its shadow darker by more than 0.03 than with the box removed.
  - `tavernFrameMs`: `t.Report("tavernFrameMs", median, 0f, 16.6f)`: median frame time over 240 frames looking from the door, with vertical sync off for the sample and restored after. Measured in both looks.
- Existing keys that move with the light and must be re-proved, not loosened: `warmFillAshoreUnlessGreybox` (follows the constants), `sunDoesNotReachTheFloor`, `clockDrawnWhenNothingInFront` (threshold 0.1; the digits may need a lighter colour in the dark room, which is allowed), `clockHiddenBehindASailor`.

- [ ] **Step 1: Record today's frame time.** `selftest tavern-room` with a temporary `tavernFrameMs` report on the Task 3 build, both looks. Write the numbers in your report.
- [ ] **Step 2: Write the four keys.**
- [ ] **Step 3: Run and see the three light keys fail** (no shadows yet; lantern count unchanged).
- [ ] **Step 4: Implement** the fill, the lanterns, the render settings (`setup` after changing `TunePipeline`), the blockers.
- [ ] **Step 5: Run.** `pwsh tools/unity.ps1 all -Only tavern-room,tavern-signon,full-run,menu-look`, both ways. Expected: all PASS, `tavernFrameMs` at or under 16.6.
- [ ] **Step 6: Show the keys can fail.** Break 1: per-object limit 1 on Forward, or one lantern's light disabled (`everyLanternLightsTheFloor`). Break 2: blockers back on the walls with shadows on (`wallsAreLitByLanterns`, if that is how it fails; if not, say what does fail). Break 3: lantern shadows off (`propsCastLanternShadows`). Break 4: a frame-time floor of 1 ms (`tavernFrameMs`). Record; restore; rebuild.
- [ ] **Step 7: Look.** Open the five room pictures beside concept B. Tune the fill and lantern numbers against it, within the 60 frames a second floor. Describe what falls short.
- [ ] **Step 8: Run everything both ways.** `pwsh tools/unity.ps1 test`, then `all` and `all -Greybox` as tracked background jobs, one after the other. Expected: every row PASS in both.
- [ ] **Step 9: Commit** `feat(game): the tavern at night, lit by lanterns that cast shadows`.

### Task 5: Taking in a model made elsewhere

**Files:**
- Create: `tools/blender/sf_kit/intake.py`, `tools/blender/intake/README.md`
- Modify: `tools/blender/build_art.py`, `tools/art.ps1`, `tools/blender/register_art.py`
- Read first: `Q:\PFS-Media\CLAUDE.md` and `Q:\PFS-Media\PIPELINE-3D.md`, to choose where incoming GLBs wait.

**Interfaces:**
- Consumes: Task 1 (`check_textured`, `glb_textured`, the review sheet).
- Produces:
  ```python
  # tools/blender/intake/<name>.json
  { "source": "<path under Q:/PFS-Media to the incoming GLB>", "size": [x, y, z],   # game size, metres, Blender axes
    "front_yaw_deg": 0, "centre": "base", "budget": 3000, "folder": "<media library folder>",
    "made_with": { "service": "tripo", "account": "owner's paid Tripo account", "job": "", "picture": "", "prompt": "" } }

  # sf_kit/intake.py
  STRETCH_MAX = 0.15
  def take_in(spec: dict)      # imports spec["source"], returns the model's root; raises IntakeError with a plain reason
  class IntakeError(Exception)
  ```
- `take_in`: joins the GLB into one mesh with one material and its image; turns it by `front_yaw_deg`; scales it uniformly to the spec's height; then, if width or depth is off by up to `STRETCH_MAX`, stretches to fit, and if by more, raises `IntakeError("<name>: width 0.52 m is 31% under 0.76 m; redo the picture at the game's proportions")`; puts the origin at the centre of the base; reduces triangles to the budget if over; shrinks the image to `textures.MAX_PX`; sets roughness 0.9, metallic 0, no normal map.
- `tools/art.ps1 intake -Only a,b`: runs `build_art.py intake`, which for each spec calls `take_in`, then `check_textured(root, spec, own_texture=True)`, exports `Resources/Models/<name>.glb`, saves the `.blend` to the media library, writes `docs/art/review/<name>.png` with **front, side and back** views, and adds the model to `tools/blender/models.json` with `"origin": "external"` and the spec's `made_with`.
- `register_art.py`: a model with `"origin": "external"` gets a sidecar whose origin and AI detail come from `made_with`, never from the script template. Its licence block is written only from facts Joel has given; until then the script refuses to register it and prints what is missing. A textured scripted model's `origin_detail` says its textures were generated with Higgsfield's image model. Neither is ever "released" without an approval in `reviews.json`.

- [ ] **Step 1: Write the failing selftest cases.** In `build_art.selftest()`, build a small throwaway GLB in Blender (a textured box, 1 unit long, lying on its side, off-centre) and assert: it comes out at the spec's size, on the ground, facing front, within budget; a box 31 percent too narrow raises `IntakeError` naming the width; a box 10 percent too narrow is stretched; an image of 2048 px comes out at 1024.
- [ ] **Step 2: Run and see it fail.** `pwsh tools/art.ps1 selftest`. Expected: FAIL naming `intake`.
- [ ] **Step 3: Implement** `intake.py`, the verb, the manifest entry.
- [ ] **Step 4: Run the selftest.** Expected: `failed=0`.
- [ ] **Step 5: Registration.** Change `register_art.py` as above. Run it with `--dry-run` on the current manifest: the eighteen palette models are unchanged, the two textured ones carry the new origin text, and a made-up external entry is refused with the missing licence facts named.
- [ ] **Step 6: Write `tools/blender/intake/README.md`**: where incoming GLBs wait (the path you chose, and the rule from `Q:\PFS-Media` it follows), the spec fields, and the Tripo settings from the design (at most 3,000 faces, texture on, PBR off).
- [ ] **Step 7: Commit** `feat(art): take in a model made elsewhere and bring it to game size`.

### Task 6: Stage A notes, pictures and the full run

**Files:** Modify `docs/art/style-sheet.md` (rewritten to the design's section 3), `docs/art/blender-processes.md`, `CLAUDE.md` (stage and tooling lines). Create `docs/superpowers/plans/2026-11-26-art-direction-b-rulings.md`, `docs/art/review/direction-b/stage-a-*.png`.

- [ ] **Step 1: Pictures.** From a fresh art run of `tavern-room`: door, bar, board wall, chest corner, looking back at the door. For each, a side-by-side with today's room (`docs/art/review/tavern-*.png`) and with concept B. Keep the network address out of every picture.
- [ ] **Step 2: The style sheet** becomes v1: the design's table of rules, the new budgets with what was built, the two ways of making a model, the contracts with the game.
- [ ] **Step 3: The rulings document**: every decision made during Stage A with what it costs if wrong, in the form of `2026-11-25-tavern-stage-1-rulings.md`; the frame times before and after; what no check covers.
- [ ] **Step 4: Final run on the committed code.** `setup`, `build`, `test`, `all`, `all -Greybox`. Expected: all PASS both ways.
- [ ] **Step 5: Commit** `docs: art direction B stage A, notes and pictures`.
- [ ] **Step 6 (controller): show Joel** the side-by-sides and the frame times. Stage B does not start on a no.

---

## Stage B: one dressed end (waits on Joel's inputs)

### Task 7: Thirteen props taken in (Stage A review)

**Files:** Create `tools/blender/intake/tavern_<prop>.json` (thirteen, Stage A review), the GLBs they produce, their review sheets. Modify `tools/blender/register_art.py` (Stage A review): thirteen new `ABOUT` entries, one per prop, and the stale `tavern_chest` entry (it describes the old green palette chest) rewritten for the new chest. `tools/blender/models.json` (Stage A review): Step 0's builders leave the manifest only through the prune a full `art.ps1 build` runs (final review fix A3: a full build removes entries no builder makes, never a taken-in one, and a `-Only` build removes nothing), so after Step 0 remove the three entries from `models.json` by hand and say so (Stage A review: no full build in this task; a full build rewrites the four drifting palette GLBs, and `scuttler.glb` holds an approval tied to its bytes).

**Interfaces:**
- Consumes: Task 5; the approved concept sheet; the thirteen incoming GLBs (Stage A review).
- Produces models, each `centre: "base"`, at these game sizes (x, y, z in metres, Blender axes):

  | Name | Size | Collider in Task 8 |
  |---|---|---|
  | `tavern_chest` (replaces today's) | 0.9, 0.65, 0.7 | yes |
  | `tavern_barrel_a`, `tavern_barrel_b` | 0.62, 0.62, 0.9 | yes |
  | `tavern_crate` | 0.6, 0.6, 0.6 | yes |
  | `tavern_stool_a`, `tavern_stool_b` | 0.38, 0.38, 0.48 | yes |
  | `tavern_table_round` | 1.3, 1.3, 0.75 (ruled 2026-11-26: follows the approved picture) | yes |
  | `tavern_tankard_a` | 0.12, 0.16, 0.16 | no |
  | `tavern_tankard_b` | 0.165, 0.2, 0.16 (ruled 2026-11-26: follows the approved picture) | no |
  | `tavern_bottle_a`, `tavern_bottle_c` | 0.09, 0.09, 0.30 | no |
  | `tavern_bottle_b` | 0.135, 0.135, 0.24 (ruled 2026-11-26: follows the approved picture) | no |
  | `tavern_rope` | 0.5, 0.5, 0.18 | no |

  Task 8 builds the round table's body at 1.3 m across.

  The chest's size is Joel's pick of 2026-11-26 ("B, taller trunk": 0.9 wide, 0.7 tall). The 0.65 depth is the
  controller's reading of that picture, not a number Joel gave. Its concept picture is `01-chest-b.png`.

- [ ] **Step 0: Stop the scripted versions being rebuilt over the new ones.** Take `tavern_chest`, `tavern_table` and `tavern_barrel` out of `tavern.MODELS` (their builders stay in the file, unused, until Joel accepts the slice), so `art.ps1 build` no longer writes those three GLBs. `git rm` `tavern_table.glb` and `tavern_barrel.glb` with their `.meta` files; the room stopped using them in Task 3. Build with `-Only` (Stage A review), never a full build here: a full build rewrites the four palette GLBs that change bytes on every build. `pwsh tools/art.ps1 build -Only tavern_shell,tavern_counter,tavern_lantern,tavern_board,tavern_knife`: expected `failed=0` and no `tavern_chest.glb` written; then `git checkout` `scuttler.glb`, `sailor.glb`, `hat_bandana.glb` and `hat_cap.glb` if any shows as modified.
- [ ] **Step 1: Write the thirteen specs** (Stage A review), each with its `made_with` filled from what the controller hands over.
- [ ] **Step 2: Take them in.** `pwsh tools/art.ps1 intake`. A prop that raises `IntakeError` goes back to the controller for a new picture; do not widen `STRETCH_MAX`.
- [ ] **Step 3: Look at every review sheet**, back view included. List each prop with a plain or broken back, a drifted style or a wrong colour; those go back to the controller too.
- [ ] **Step 4: `pwsh tools/unity.ps1 setup`** so the editor imports them; `git checkout` the nine old `.mat` files and the four drifting palette GLBs, `scuttler.glb`, `sailor.glb`, `hat_bandana.glb` and `hat_cap.glb` (Stage A review).
- [ ] **Step 5: Commit** `feat(art): thirteen tavern props taken in from Tripo` (Stage A review).

### Task 8: The bar end, dressed

**Files:** Modify `Game/TavernBuilder.cs`, `Game/Scenarios/TavernScenarios.cs`.

**Interfaces:**
- Consumes: Task 7's models; `ArtLibrary.Attach(..., ownMaterials: true)`.
- Produces: a `Dressing` table in `TavernBuilder` (model, position, yaw, collider or not), all within the half of the room where x is below 0. Bodies with colliders are primitives as today; a prop without a collider is a model on a table, the counter or a shelf with no body of its own. The chest body draws the new `tavern_chest` and takes its size: `ChestSize` becomes `(0.9f, 0.7f, 0.65f)` and `ChestCentre`'s height (the lid top) becomes 0.7; the stand points are offsets from `ChestCentre`, so re-prove every chest key after the change. A few candle lights without shadows may be added on tables if the end reads dark.
- (Stage A review) Taken-in models are base-centred (the intake puts the base centre at the origin), unlike today's palette chest, which is centred. So the new chest's model hangs at the chest body's base, not its centre, and is attached with `ownMaterials: true`. It touches two places in `TavernBuilder.cs`: the `Body("Chest", ...)` call, which passes `ownMaterials: true`, and a new line after it that moves the chest's `Model` child down to the body's base, as the counter's model is placed today (`counterModel.position = ...`). Every dressing model is base-centred too.
- (Stage A review) The counter has 43 triangles to spare in its 3,000 budget. Any change to the counter in Stage B takes its triangles from the centrepiece budget, and says so.
- (Stage A review) The dressed half of the room (x below 0) already holds Stage A's reads: the floor points under lanterns 0, 1, 4 and 5 (`everyLanternLightsTheFloor`), the shadow test box beside lantern 1 and its floor point (`propsCastLanternShadows`), the `counter-front` pose of `shellShowsNoBackground`, and spots 0 and 2. Dressing keeps 0.6 m clear of each, or the read moves to the other half and is re-proved there; the implementer says which, for each one, in the report.
- (Stage A review) The chest camera's sight check sweeps only 0.85 to 1.35 m high and its fallback ignores sight (ledger, Task 3 deferred minor). With barrels, a crate and stools by the chest this goes live: extend the sweep to cover the sailor from knee to head, and give `chestCameraSeesTheSailor` a low body to fail on in Step 5.
- New keys in `tavern-room`:
  - `dressingLoadedUnlessGreybox`: every `Dressing` model is found.
  - `dressingLeavesTheWaysClear`: a capsule can be swept from each of the eight spots to the board stand point and to the chest stand point without hitting a dressing collider.
  - `smallPropsRestOnSomething`: each prop without a collider has a body within 0.02 m under it. (Stage A review) As first written this cannot pass on the shelves, because the shelf body is one solid box. The shelf stays one collider; the builder copies the three shelf-top heights from the model (`tavern.py` `SHELF_Z`) as named constants, and the key accepts a prop resting within 0.02 m of a body's top or of a named shelf top.
  - (Stage A review, for Review Focus 4) `dressingDrawsItsTexture`: every dressing model draws its own texture (no renderer wears the Palette material, none reads magenta). The existing check that textured models keep their materials (`TexturedModelsKeepTheirMaterials`) stops hard-coding "Floor" and "Counter" and covers every model attached with `ownMaterials: true`.
  - `tavernFrameMs` still at or under 16.6.
  - Pictures: the five from Task 3, plus `tavern-bar-end`.

- [ ] **Step 1: Write the keys.**
- [ ] **Step 2: Build and run and see them fail.** `pwsh tools/unity.ps1 build`, `selftest tavern-room`. Expected: compile error on `Dressing`.
- [ ] **Step 3: Implement** the table and its bodies.
- [ ] **Step 4: Run** the tavern scenarios both ways: `pwsh tools/unity.ps1 all -Only tavern-room,tavern-signon,looks,full-run,session-end-clean,menu-look,steam-init`, then with `-Greybox`. Expected: all PASS.
- [ ] **Step 5: Show the keys can fail.** A barrel placed on the path from the door to the board; a tankard lifted 0.1 m; a model name misspelt; (Stage A review) one dressing model attached without `ownMaterials`; a low box between the chest camera and the sailor's legs. Record; restore; rebuild.
- [ ] **Step 6: Look** at the six pictures beside concept B and say what falls short.
- [ ] **Step 7: Commit** `feat(game): the bar end of the tavern, dressed`.

### Task 9: The slice, handed over

**Files:** Modify `docs/art/style-sheet.md`, `docs/art/blender-processes.md`, `CLAUDE.md`, the rulings document. Create `docs/art/review/direction-b/slice-*.png`.

**Inputs before Step 2 (Stage A review)**, none of them implementer work:
- `tools/blender/intake_licences.json` with Joel's real licence facts for Tripo and for Higgsfield (the `higgsfield` entry is what lets any textured model, the shell and counter included, be filed at all), and an evidence file from Joel under `Q:\PFS-Media\source\_library\provenance\`.
- The incoming GLBs moved out of `source\_intake\` to `source\_thirdparty\tripo\shipfaced\`, the specs pointed there, and a re-intake (`pwsh tools/art.ps1 intake`).
- The old tavern sidecars on Q: (`environments/tavern/shipfaced_tavern/`) retired by Joel: registration refuses a model whose library id already has a sidecar in another folder, and the new chest's id is the old chest's.

- [ ] **Step 1: Pictures.** Door, bar end, board wall, back at the door: each beside today's room and concept B.
- [ ] **Step 2: Registration.** With the licence facts Joel has given, `python tools/blender/register_art.py --repo C:/PFS/projects/shipfaced --media Q:/PFS-Media` (from Git Bash). Every new model at "review". The controller runs `pfs asset index`.
- [ ] **Step 3: Notes.** Budgets as built, the triangle total for the tavern as placed, frame times, the rulings, what no check covers (a person walking it; more than two players in the bigger room; the look on another PC).
- [ ] **Step 4: Final run on the committed code.** `setup`, `build`, `test`, `all`, `all -Greybox`. Expected: all PASS both ways.
- [ ] **Step 5: Commit** `docs: art direction B slice, notes, pictures and decisions`.
- [ ] **Step 6 (controller): hand Joel** the pictures, the build to walk, the models awaiting his look, and the rulings.
