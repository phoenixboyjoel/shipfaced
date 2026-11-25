# Art style slice: decisions made on Joel's behalf

Written by the agent that built the slice (2026-11-24) on branch `art/style-slice`. The plan it worked from is
`2026-11-24-art-style-slice.md` in this folder. Wherever the plan was silent, wrong, or not followed to the
letter, the call was made on the spot. This is the full list, each with what it costs if it was the wrong call.
Reverse any of them.

## Look at these first

1. **The models are registered as proprietary, AI-generated, and held at "review".** Joel chose the licence id
   (`LicenseRef-PFS-Proprietary`) on 2026-11-24. The six models now have sidecars under `Q:\PFS-Media\source` and
   are in the media index. The rest of the licence block was filled by the agent:
   - `origin: self` with `ai_involvement: generated` (an agent wrote the generator scripts; no human modelled
     anything). Bellwrought's script-built models were filed as `assisted`; this is the stricter reading.
   - `status: review`, because the library's rule is that an AI-generated asset is not "released" until a human
     authorship pass is recorded (`Q:\PFS-Media\LICENSING.md` section 6). Joel settled how that applies on
     2026-11-24: he reviews each model himself, and that review is the human pass (item 36).
   - `commercial_use: true`, `redistributable: false`, `nft_or_ai_training_restricted: true`, as Bellwrought's.
   Cost if wrong: edit `LICENSE` in `tools/blender/register_art.py` and run `pwsh tools/art.ps1 register`.
2. **The Scuttler is a little wider than its capsule.** After the polish pass, variant a is 0.30 m wide against
   a 0.26 m capsule, so its hands can dip about 2 cm into a crate or wall it stands against. (It was 0.37 m.)
   Variants b and c, not in the game, reach further with ears and pincers. The collider was not changed, because
   the rules and the network depend on it. Cost if wrong: thin the arms further, or accept it.
3. **`-greybox` is not pixel-identical to the M1 build.** It draws the primitives, the M1 sea, sky, light colours
   and no post-processing, but soft shadows, a larger shadow map and 4x edge smoothing are set once for the whole
   project and apply either way. The `before-*.png` pictures were taken with `-greybox` on this branch, so they
   are slightly kinder than what testers have in the playtest zip. Cost if wrong: none for the checks (31 of 31
   pass that way); the pictures understate the difference a little.
4. **The review pictures are committed in the repo** (`docs/art/review`, stored through Git LFS like every PNG
   here) so you can open them from the project. Cost if wrong: move them to `Q:` and remove them from git.
5. **A scenario-only switch was added to the network code**: `BailSync.ScenarioFill` sets what a bucket holds, and
   does nothing unless the game was started with `-autotest`. It exists so a full bucket can be photographed.
   Cost if wrong: one method to delete and one check to rewrite the long way.

## Blender side

6. Tangents are not exported, though the studio preset says to. Nothing in this game has a normal map.
   Cost if wrong: one flag.
7. Models carry no materials. The plan said one shared material; there are two, because clouds are drawn unlit
   (`Palette` and `PaletteUnlit`, same texture). Cost if wrong: one material.
8. Cloud shading is painted on by which way each face points, since unlit things have no other shading.
   A swatch `cloud_mid` was added at the end of the palette for it. Cost if wrong: three swatch names.
9. The "never perfectly square" rule is applied lightly: the crate's pieces are turned 0.8 degrees, clouds
   1.5, Scuttler variants b and c 2 to 3. The bucket and variant a are not turned at all, because a turned
   lathe or a turned smooth ball looked broken rather than hand-made. Cost if wrong: one number per model.
10. The bucket has two rope lugs and no arched handle. A handle would stand above the collider, and the water
    disc sits at the collider's top. Cost if wrong: remodel once the bucket's body is allowed to change.
11. The Scuttler's feet are part of its body, not separate parts. Nothing moves them yet. Cost if wrong: split
    them when walking gets feet.
12. The validator checks size, centre, scale, rotation, triangle count, part names and palette UVs. It does not
    check where a part's pivot is, which way a model faces, whether it is inside-out, or that it is not far
    smaller than its collider. The in-game `art-slice` scenario covers facing and standing height for the
    Scuttler only. Cost if wrong: a bad model could pass the Blender check and be caught later, or by eye.
13. `tools/art.ps1` has `build`, `validate` and `selftest`. The plan also listed `render` and `all`; `build`
    does both jobs. Cost if wrong: two verbs to add.
14. The PNG tiling in `tools/blender/sf_kit/render.py` and the export settings in `export.py` follow Bellwrought's
    pipeline closely and say so in a comment. They carry no `pfs:` stamp because Bellwrought is a project, not a
    library card. Cost if wrong: add the stamp, or promote that code to a card first.
15. `pfs` still pins Blender 4.5 (`C:\PFS\library\tools\pfs\config.py:61`) while the machine has 5.2. The slice
    calls Blender directly and did not touch the library. Proposed: change that one line. Cost if wrong: none.

## Unity side

16. glTFast 6.20.0 was added, the version two other studio projects already run on this Unity version.
    Cost if wrong: one line in the manifest.
17. Models (`.glb`) live in the repo under `Resources/Models`, not in a `Q:` pack. Cost if wrong: move them into
    a pack and change one load path.
18. The library's model-postprocessor card is not used. Colliders stay code-built from the rules' numbers.
    Cost if wrong: none.
19. The post-processing volume is built in code when the scene starts, not saved as an asset. Bloom was added
    to it beyond the plan's "tonemapping and gentle colour adjustment". Cost if wrong: delete three lines for
    the bloom; make it an asset if post-processing shader stripping is ever switched on.
20. The art sea and sky materials are reset to their shader's defaults on every setup, so tuning the look is an
    edit to the shader file alone. Cost if wrong: one helper.
21. Running setup again rewrites one unused legacy line in nine existing material files. Those rewrites were
    not committed. Whether that started on this branch was not checked. Cost if wrong: they show as changed
    after each setup until someone commits or fixes them.
22. With the model drawn, a bucket's water rides 3 cm under the rim and is at most 0.234 m across, so it stays
    inside the pail. On the grey box it is as it was. Cost if wrong: three numbers.
23. The pixel-reading helper used by `dinghy-look` was moved to its own file so `art-slice` can use it too.
    Cost if wrong: none; `dinghy-look` passes unchanged.

## Polish pass (2026-11-24, after Joel said "a little unpolished, but it's getting there")

24. Foam became a second, finer grid of flecks (0.3 m) instead of whole sea facets: lapping round the hull, churn
    behind the stern, and a V-shaped wake that is brightest along its two edges. Cost if wrong: one block of the
    sea shader.
25. Shadows use four cascades, the first ending 3 m from the eye, with the high soft filter. This is project-wide,
    so it applies with `-greybox` too. Cost if wrong: three numbers; a little more GPU time.
26. Clouds are rounder and taller (544 to 562 triangles each; budget raised to 1,200) and are no longer flattened
    in the game. Cost if wrong: one script.
27. The crate has slatted sides in two tones, a darker inside showing through the gaps, and iron nails on its
    braces (516 triangles; small-prop budget raised from 600 to 900). A swatch `crate_light` was added.
    Cost if wrong: one script.
28. The Scuttler breathes (a 3% swell) and its eyes drift and dart when it stands still. Model only; nothing a
    rule or the network reads. Cost if wrong: a dozen lines.
29. The wake check now reads a band 6 m wide astern (0.082 measured over four runs, 0.024 with the wake
    deliberately broken, limit 0.05). Cost if wrong: one number.

## Registration (2026-11-24, after Joel chose the licence)

30. Sidecars are written by `tools/blender/register_art.py` straight against the library's schema, because
    `pfs asset new` cannot place these ids and `pfs asset validate` and `export` do not exist in the installed
    `pfs`. The index was rebuilt with `pfs asset index` (1,207 to 1,213 assets). Cost if wrong: six JSON files.
31. Ids are `shipfaced.prop.crate`, `shipfaced.prop.bucket`, `shipfaced.creature.scuttler` and
    `shipfaced.sky.cloud.1` to `.3`. The library says ids are permanent. Clouds are filed as `prop` under
    `source/environments/sky/` because the schema has no sky kind. Cost if wrong: deprecate and re-file.
32. Each sidecar's export path points into this repo (`C:/PFS/projects/shipfaced/...`), not a pack, and its Unity
    block is empty, because the schema's Unity block only describes studio packages. Cost if wrong: move the
    models into a pack.
33. No thumbnails and no vault registry notes were made. The sidecars name a registry note path because the
    schema requires one; the notes do not exist. Cost if wrong: two small follow-ups.
34. The six `.blend` copies the agent had parked in `source/_intake/shipfaced_art` were deleted after the new ones
    were written to their proper folders. They were the agent's own build outputs. Cost if wrong: none; a build
    rewrites them.
35. A sidecar's version goes up only when the `.glb` changes, because a `.blend` is not byte-stable between
    builds. Cost if wrong: one line.

36. **Joel's review is the human pass** (his decision, 2026-11-24: "I'll review each one"). How it is recorded is
    the agent's design: `pwsh tools/art.ps1 approve -Only <models> [-Note '...']` writes his approval of the model
    as it is at that moment (the `.glb`'s hash, the date, his note) to `tools/blender/reviews.json`, and the
    sidecar then says "released" and describes the pass. If the `.glb` changes afterwards, the model goes back to
    "review" until he approves it again. Joel approved all six models of the slice on 2026-11-24 ("Approve all
    six"); the note stored with each approval is his words and the question he was answering. Two things to know:
    - An agent must run `approve` only for a model Joel has named as approved in his own words.
    - The library's text says "human-authorship pass". A review is not authorship. Whether reviewed, script-built
      models are protected by copyright is a legal question this does not answer.
    Cost if wrong: delete `reviews.json` and the models are all back at "review".

## Not fixed, on purpose (small things the reviewer found)

- The jaw and arms are set to absolute angles. Safe only while models arrive with no turned parts, which the
  Blender validator enforces for props and `art-slice` checks for props, not for the Scuttler.
- The pupil rattle is sized from the left eye. Variant b has unequal eyes, so its small eye rattles too far.
- The sea's facet pattern repeats every 460 m (512 facets) and the foam flecks every 154 m. The earlier worry
  that it coarsens on a long voyage is fixed by wrapping the grid before the arithmetic; a long voyage has still
  not been watched.
- `art.ps1 validate` reports the Scuttler variant sheet as fine without building variants b and c.
- `looseBodiesAreTheGreyBoxBodies` does not check mass or stray child colliders.
- Setup stops with an error if the palette PNG is missing. It is committed, so this needs a deletion to happen.
- `docs/art/review/_tiles` is left behind if a Blender build fails. It is not git-ignored.
- `all -Greybox` runs `art-slice` twice (both table rows become the same run).
- Which way the sea slides was checked by reading the shader, not by a test.
- **`sea-agrees` failed once in 14 runs with the art look** (the joiner's sea clock was 0.18 s off the host's for a
  moment; the limit is 0.05 s). The other 13 runs measured about 0.01 s. It passed 2 of 2 with `-greybox` and in
  every M1 run on record. Not reproduced, cause unknown; it could be the heavier picture or a hiccup on the PC.
  Worth watching before the art look goes to players.
- `scuttler.glb` is not byte-for-byte the same from one Blender build to the next (the other models are), so it
  shows as changed in git after every `art.ps1 build`, and re-registering then raises its version. Only the order
  of triangles in its smooth parts differs; the shape is the same. Forcing fixed triangulation did not cure it.
  Rebuild it only when its script changes.
- `pwsh tools/art.ps1 register` failed in the agent's sandboxed PowerShell with "No module named jsonschema"
  although the module is installed for that Python; the same script ran from Git Bash. Whether it runs from
  Joel's own PowerShell was not checked.
