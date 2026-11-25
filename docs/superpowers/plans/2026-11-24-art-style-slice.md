# Shipfaced: where we go from here, and the Blender processes

## Context

M1 (the grey-box dinghy) is built and reviewed but **not passed**: the four-person playtest has not
happened. Joel wants the game to look nicer, in the family of R.E.P.O. and How to Fish, and wants the
Blender processes earmarked. His three decisions (2026-11-24):

- **Timing:** style slice first. Testers still get the existing grey-box zip. The full art pass waits
  for the playtest verdict.
- **Look:** bright and clean (How to Fish end), with googly-eyed characters built from rigid parts.
- **Who models:** agents script everything in Blender; Joel approves renders.

What exists today: every object on screen is a Unity primitive built in code; there are no meshes,
textures, prefabs, post-processing or fog; one sound. The design doc already says "Blender to GLB to
glTFast" and "Chunky low-poly, flat colors, googly eyes, bean-shaped sailors with floppy arms"
(spec 9.4, 9.5). The M1 plan's "primitives only" rule is lifted for the new branch only.

## Order of work

1. **Joel, unchanged:** the three pre-checks and the four-person session in
   `docs/playtests/m1-protocol.md`, using `game/Builds/shipfaced-m1-20261124.zip` as it is.
2. **Agent, in parallel:** the style slice below, on a new branch `art/style-slice` cut from
   `m1/dinghy-greybox`. Nothing on the M1 branch or in the zip changes.
3. **Two gates, both Joel's:** the playtest verdict (laughs) and the style verdict (before/after
   screenshots and render sheets). Only if both are yes does the full dinghy art pass start.
4. **Then:** full dinghy pass (B2 rest, B4, B5, B6), and the M2 plan absorbs B7, B8, B11.

Not in this plan: the Steam start-up lockout fix (still open, workaround stands), and Joel's
yes/no on the 41 rulings.

## Style sheet v0 (to be written to `docs/art/style-sheet.md` in the slice)

Observed today on How to Fish's store page (5 images, not played): faceted trees, rocks, sand and
creatures; smooth simple tube-bodied people with big white eyes and heavy lids; one flat colour per
surface, no visible textures; soft real-time shadows; gradient sky; faceted moving water with a white
foam edge; square-pixel particles. R.E.P.O. (from memory, not sourced this session; it is installed on
`D:` for Joel to check): characters are rigid parts moved by code, eyes track, the head hinges open
when the player talks.

Rules for Shipfaced:

- **World and props:** flat-shaded facets, thick chunky proportions, slightly wonky (2 to 5 degrees of
  taper or skew, never perfectly square).
- **Characters:** smooth-shaded simple volumes, separate rigid parts with pivots at the joints, no
  skeleton, no weight painting, no animation clips. Code moves the parts.
- **Eyes:** white spheres with black pupils as separate parts, about a quarter of head height.
- **Colour:** one shared palette texture (small swatch grid, point-filtered) and one shared Unity
  material. Models carry UVs into the palette, nothing else. No normal maps, no per-model textures.
  Start from the grey-box colours players already learned (tape silver, paste cream, bung red, bucket
  green, Scuttler purple).
- **Budgets (triangles):** small prop 100 to 600, Scuttler 1,500, sailor 2,000, dinghy 4,000,
  island 3,000.
- **No pixel filter.** Daylight, warm sun, cool ambient, light haze.

## The style slice (do now)

Scope: Blender rails, the Scuttler, one bucket, one crate, plus lighting, sky and sea. The hull,
other props, hole markers and the player stay grey-box.

### S1. Blender rails

- `tools/blender/sf_kit/` (Python, in the repo): palette-UV helper, facet/smooth shading, the
  "wonk" pass, apply-transforms, triangulate, GLB export per `Q:\PFS-Media\PIPELINE-3D.md` section 4.1,
  validators (triangle budget, scale 1, pivot, names, one UV set inside the palette), and a
  contact-sheet render (front, side, three-quarter on a neutral backdrop).
- `tools/art.ps1 build | validate | render | all [-Only name]`: runs
  `blender.exe -b --factory-startup -P <script>` (Blender 5.2 at
  `C:\Program Files\Blender Foundation\Blender 5.2`), foreground, one at a time.
- Reuse, read before writing: the primitive helpers and "fresh background session only" guard in
  `Q:\Projects\Infini-Golf\tools\build-cozy-kit.py`; `bw_validate.py`, `bw_preview.py` and
  `bw_export.py` in `C:\PFS\projects\bellwrought\Tools\blender\bw_pipeline\` (FBX-first, adapt to GLB).
  Stamp anything copied as the repo rules require.
- Outputs: generated `.blend` and sidecar to `Q:\PFS-Media\source\<kind>\shipfaced_<name>\`
  (licence block: original, script-generated, `dcc_version` 5.2). GLB to
  `game/Assets/Shipfaced/Resources/Models/`. Review sheets (small PNGs) to `docs/art/review/`.

### S2. Unity seam

- Add `com.unity.cloud.gltfast` to `game/Packages/manifest.json` (version to be checked against
  Unity 6000.3.21f1 in its docs before adding).
- New `Game/ArtLibrary.cs`: `Load(name)` returns an instantiated model from `Resources/Models/`, or
  null if missing or if the game was started with `-greybox`. One shared `Resources/Mats/Palette`
  material is assigned to every loaded model (created in `Editor/BuildTools.cs` `CreateMaterials`,
  next to the existing ones). Imported GLB materials are ignored.
- Swap rule, the same everywhere: **the physics object does not change.** The model is a child; the
  primitive's renderer is switched off; root name, root scale, collider and rigidbody stay.
  - Props: `Game/DinghyBuilder.cs` `MakeLoose` (lines 99-135). `LooseProps[]` order and sizes are
    not touched (prop ids depend on the order). Models are authored at exactly the `Size` in the
    table. `Game/BucketView.cs` reads the root scale, so the root scale stays.
  - Scuttler: `Game/Scuttler.cs` `BuildLooks` (lines 109-139). The model goes under `Looks`; the
    `pupils[]` and `alarm` references are filled from named parts (`PupilL`, `PupilR`), looked up
    once at build. Root stays `Scuttler<id>` with its capsule.

### S3. Models

- **B2 prop generator:** crate and bucket (handle, rim, open top so the water disc reads).
- **B3 Scuttler:** squat body, oversized eyes, separate pupils, hinged jaw part, two stubby arms and
  feet as parts. Fits inside the existing capsule (radius 0.13, height 0.5). The mascot gets three
  variants on one render sheet for Joel to pick from.

### S4. Look in Unity (no Blender; the biggest gain per hour)

- `Editor/BuildTools.cs`: soft shadows on in the URP asset, a global Volume profile with neutral
  tonemapping and gentle colour adjustment; `Game/CameraRig.cs` turns post-processing on.
- `Game/Boot.cs`: gradient ambient (sky, equator, ground) instead of flat.
- `Game/OceanRig.cs` and `Shaders/Ocean.shader`: sky gradient on the dome; faceted, sun-lit water
  with small visual-only ripples (well under the 0.25 m calm waterline so it never disagrees with
  `Sim/SeaMath.cs`), a foam edge around the hull footprint, and a pattern that scrolls aft at
  `Dinghy.CruiseSpeed` while under way. Today the sea does not scroll at all, so sailing shows no
  forward motion from the deck.
- Low-poly cloud meshes replace the 16 stretched spheres (generated by B8's cloud script, first use).

## Earmarked Blender processes

| # | Process | What it produces | When |
|---|---|---|---|
| B0 | Rails | `sf_kit`, `tools/art.ps1`, validators, render sheets | Slice |
| B1 | Palette and style sheet | palette PNG, swatch names, `docs/art/style-sheet.md` | Slice |
| B2 | Hard-surface prop generator | crate, bucket now; plank, tape roll, paste tub, bung later | Slice, then after playtest |
| B3 | Rigid-part creature | Scuttler | Slice |
| B4 | Rigid-part sailor | bean body, head, eyes, jaw, floppy two-part arms, hands; cosmetic sockets as named empties; needs local wobble code (spec line 312) and the first-person own body (spec line 222) | After playtest |
| B5 | Hole and fix kit | splintered hole, crack, tape cross, paste splat, bung in place, plank patch | After playtest |
| B6 | Dinghy hull | pram-style hull (blunt both ends) wrapped around the existing collision box, painted line, ladder | After playtest |
| B7 | Boat authoring kit | each boat generated from one spec file shared with Unity: hole sites, ladder, spawn, collider boxes, a water-mask mesh | M2 (three boats) |
| B8 | Sea-space dressing | clouds, seeded island generator, rocks, buoys, dock and port kit, seagull | Clouds in slice; rest M2 |
| B9 | Cosmetics factory | one script per family (hats, eyepatches, peg legs, hooks, beards, shoulder birds), batch build, shop icons | M3 (30), M5 (60+) |
| B10 | Threat creatures | shark, kraken tentacle, pirate boat and crew, all rigid-part | M3 |
| B11 | Loot, cargo, shop goods | prop generator variants | M2 |
| B12 | Marketing renders | Steam capsule and key art from the same models | M4 |
| B13 | Registration | sidecars, `pfs asset validate/index/thumb`, `pfs card stamp-audit` | Every process |

Constraints already known for the later rows:

- **B6:** the sea and bilge shaders clip to an axis-aligned box, and physics, hole placement and the
  scenarios all use the box in `Sim/Dinghy.cs`. The hull interior must keep the floor at y = 0 and
  inner walls at x = +/-1.4, z = +/-2.9. A tapered bow would show sea through the corners.
- **B7:** needs the reviewer's M2 advice done first (turn the static `Dinghy` class into a boat
  description) and the box clip replaced by the exported mask mesh.
- **B8 islands:** need the ocean root to scroll, which S4 starts.
- **B4:** the jaw is a separate part so it can flap with voice loudness once voice chat exists
  (Dissonance, about $110, still unapproved).

## Calls made here, for Joel to reverse

- GLBs live in the repo (`Resources/Models/`), not in a `Q:` pack. They are small build outputs and
  this keeps the repo self-building; sources and sidecars still go to `Q:\PFS-Media`. Promote to a
  pack only if a second project wants them.
- The library's model postprocessor card is not used: colliders stay code-built from `Sim/Dinghy.cs`.
  (Also unverified: its callbacks may not fire for GLB imports at all.)
- `pfs` pins Blender 4.5 in `C:\PFS\library\tools\pfs\config.py:61`; the machine has 5.2. The slice
  calls Blender directly and proposes the one-line pin change rather than editing the library.
- No spend: no asset packs, no AI 3D services, no Asset Store. The Last Boat Out proxy models are
  licensed to that project only and are not reused.

## Verification

- `pwsh tools/art.ps1 all`: every model builds, passes validators, and writes its render sheet.
  The agent opens each PNG and describes it; Joel approves the sheets.
- `pwsh tools/unity.ps1 test`: 68 of 68 still pass (rules untouched).
- `pwsh tools/unity.ps1 build`, then `all` twice: once with `-greybox` (must match today's 28 of 28)
  and once with art on.
- New scenario `art-slice`: models loaded rather than fallback; each swapped prop's root name, scale
  and collider size equal the grey-box values; Scuttler root name and capsule unchanged. Each key
  shown failing under a deliberate break (the repo's honest-keys rule).
- `dinghy-look` reads real pixels at the deck centre and the open sea
  (`Game/Scenarios/DinghyScenarios.cs:91-159`). Lighting and tonemapping will move those colours:
  re-measure, keep the deck warm and the sea blue, and re-prove any threshold that changes.
- Before/after screenshots of the same four camera views into `docs/art/review/`.

## Not verified at planning time

- Blender 5.2 was not launched; glTFast was not installed; whether a GLB under `Resources/` loads
  with `Resources.Load<GameObject>` in a player build is untested and is the first thing S2 proves.
- R.E.P.O.'s look is described from memory. How to Fish's look is judged from five store images.
- Whether script-built characters come out charming is the open risk of "agents script everything";
  the three-variant Scuttler sheet is the check.
