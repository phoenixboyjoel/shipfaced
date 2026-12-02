# Shipfaced (PRJ-shipfaced)

Engine: Unity 6.3 LTS (6000.3.21f1) - Repo: `C:\PFS\projects\shipfaced` - Vault note: `10-Projects/PRJ-shipfaced/PRJ-shipfaced.md`

## Retrieval protocol (follow in order, stop at the first good hit)

1. Read `C:\PFS\library\INDEX.md`. One Read beats twelve Greps. It lists every
   card, package and template with a one-line "use when", plus the stale and
   deprecated lists.
2. Alias / symbol grep, cards only, no bodies:
   `rg -i --glob "*.md" --glob "!INDEX.md" "<term>" C:\PFS\library\cards`
3. Code-body grep: `rg -i "<term>" C:\PFS\library\pkg C:\PFS\library\vendor`
4. Structural search when the shape matters more than the name:
   `ast-grep --pattern '<pattern>'`
5. Assets: read `Q:\PFS-Media\index\LIBRARY.md`, then
   `rg -i "<term>" Q:\PFS-Media\index\assets.jsonl` or `sqlite3` against
   `assets.sqlite`.
6. Only then write new code - and say out loud that you searched and found nothing.

## Rules

- Never copy a card whose `status` is draft, deprecated or tombstone without
  saying it is unverified.
- Check `engine_version` against this project before copying.
- Stamp every copy on the first line of the pasted block, in this language's
  comment syntax: `pfs: <runtime>/<file-stem> @ <YYYY-MM-DD>  (rev <short-sha>)`
- Cards are copied, not imported. Promotion to `pkg/` needs `used_in >= 3` AND
  human approval.
- Never add GPL / AGPL / LGPL / SSPL / CC-BY-NC / CC-BY-ND / Commons-Clause code
  to this repo.
- Do not create modules named `Utils`, `Helpers`, `Common`, `Shared` or `Misc`.
- Roblox only: code sharing is git + wally/pesde + Rojo. Studio Packages are for
  assets, never for code.

## This project

- One-liner: Co-op friendslop boat delivery: patch, plug and bail while Nibblers punch holes in the hull. Design: docs/superpowers/specs/2026-11-22-shipfaced-design.md
- Stage: M1 dinghy greybox is built (Unity project in `game/`, branch `m1/dinghy-greybox`) and is NOT passed: it passes only on
  the human playtest in `docs/playtests/m1-protocol.md`. M0 spikes are in `prototypes/` (throwaway). Kill criteria are in design
  section 11. The vault note above does not exist yet; a proposed one is at
  `C:\PFS\vault\99-Agent\proposals\PRJ-shipfaced-project-note.md`.
- Tavern lobby stage 1 is built on branch `feature/tavern-lobby` (not merged; it is cut from `art/style-slice`, so it carries the art look) and has NOT been played by a person: only automated
  scenarios have run it. Players wait in a tavern as sailors (8 colours, 6 hats), change their look at a chest, and start the
  voyage by stabbing a knife into the poster on the notice board; a fade takes the crew to the dinghy. Design:
  `docs/superpowers/specs/2026-11-24-tavern-lobby-design.md`. Decisions for Joel to confirm or reverse, the placeholder words and
  what no check covers: `docs/superpowers/plans/2026-11-25-tavern-stage-1-rulings.md`. Stage 2 (bottles, whacking, the wobble) is
  not started. The sailor (there, the old scripted one, since replaced by `sailor_b` in the characters slice), hats and
  tavern models are at "review", not approved.
- Art direction B, first slice: branch `art/direction-b` (cut from `feature/tavern-lobby`, not merged). Stage A (the room
  only: a textured Blender kit, a 14 x 10 x 3.6 m timbered room and bar, eight shadow-casting lanterns, an intake for models
  made elsewhere) and Stage B (thirteen props taken in from Tripo, all at "review", none registered; twelve placed in the
  bar end, the chest on its own body and eleven kinds in 56 dressing rows; barrel B is in the repo but not placed, its tap
  mirrored, and two barrel A's stand in the corner) are built and await Joel's verdict on the pictures in
  `docs/art/review/direction-b/slice-*.png`. Stage A's own pictures are `stage-a-*.png`. Design: `docs/superpowers/specs/2026-11-26-art-direction-b-design.md`.
  Decisions for Joel, frame times and what no check covers: `docs/superpowers/plans/2026-11-26-art-direction-b-rulings.md`.
  The renderer is URP Forward+ with lantern shadows on.
- Characters in art direction B: built on branch `art/characters-b`, which Joel had merged into `art/direction-b` on
  2026-11-27 (a fast-forward; the `art/characters-b` name is deleted, its last commit was `6127115`). The player is the
  bobblehead sailor `sailor_b` (eight crew textures) and the deck creature is the Nibbler `nibbler`, both taken in from
  Tripo and cut by script into rigid parts; the old scripted sailor and Scuttler left the build, and the creature is
  `Nibbler` in code and on screen. Both models are at "review", none registered, and nobody has played them. Plan:
  `docs/superpowers/plans/2026-11-27-characters-b.md`. Design: `docs/superpowers/specs/2026-11-27-characters-b-design.md`.
  Decisions for Joel, the before/after/target table, frame times and what no check covers:
  `docs/superpowers/plans/2026-11-27-characters-b-rulings.md`.
- Crate salvage, first build: branch `feature/crate-salvage` (cut from `art/direction-b`, not merged) and NOT played by a
  person: only automated scenarios have run it. Salvage crates drift past the dinghy. A hand at the rail takes a near crate
  out of the water into the hands (automated checks have done it to a drifting crate, and lifted one over the rail and set
  it on deck from a standing start; no person has), and with the crew's one loaner harpoon stowed (G) the hook flies a far
  crate aboard, landing it clear of the player who hooked it. A crate counts while it is loose on deck or held by someone
  standing on deck; each one aboard when the host works out the pay adds a flat bonus (40, a stand-in). Two of those
  rules change the approved design (where a hooked crate lands; a held crate counted by where its holder stands): they
  are rulings made on Joel's behalf during the whole-branch review and await his yes or no, recorded in section 16 of
  the design. Design: `docs/superpowers/specs/2026-11-27-crate-salvage-design.md`. Decisions for Joel to confirm or reverse,
  the placeholder words and what no check covers: `docs/superpowers/plans/2026-11-27-crate-salvage-rulings.md`. Pictures:
  `docs/art/review/crate-salvage/` (`art-` and `greybox-`). The salvage crate (red) and the harpoon (primitives) are
  stand-in looks.
- First-play tuning pass, after Joel's first play: branch `feature/first-play-tuning` (cut from `feature/crate-salvage`, not
  merged) and NOT played by a person: only automated scenarios have run it. A Nibbler's first rest after cast-off is 4 to 8 s,
  it finishes a cracked spot first, rests get 2 s shorter each voyage (16 to 24 s on voyage one, floor 8 to 12), more come
  aboard on later voyages (capped at players + 1), and a held Nibbler struggles free after 4 s; any release is followed by a
  dazed second (no grab) and a 4 to 8 s rest. The numbers are in `Sim/NibblerBrain.cs`. The three cargo crates are drawn as
  the tavern's barrel A (at "review", not approved), scaled to fit their unchanged 0.6 m bodies; grey box keeps the cubes.
  Ways to keep a Nibbler from punching are still open (listed in the decisions). Design:
  `docs/superpowers/specs/2026-11-28-first-play-tuning-design.md`. Decisions for Joel to confirm or reverse, what to try
  first and what no check covers: `docs/superpowers/plans/2026-11-28-first-play-tuning-rulings.md`. Pictures:
  `docs/art/review/first-play-tuning/`.
- Fists and the arm, stage 1 of two of the threats design: branch `feature/threats-health-drinking` (cut from
  `feature/first-play-tuning`, not merged) and NOT played by a person: only automated scenarios have run it. F with empty
  hands punches (0.7 s apart, 1.8 m measured along the deck, a 20 degree cone): a punched Nibbler is knocked about 2 m,
  dazed 1 s and takes the short rest; a loose thing is shoved; the shove off a Nibbler's spot now buys only the short
  rest. From voyage two a kraken arm visits (1, 1, 2, then 3 a voyage): warning, slam, sweeps every 8 s, three squeezes on
  its hull spot, beaten off by punches (5 points plus 4 a player, 24 at most: raised during the build from the approved
  3 plus 2, awaiting Joel's yes or no). The slam and sweep knock players back but take no health. The arm is a stand-in
  (eight capsules, not solid) and can be punched from anywhere within reach (the inside-the-sweep rule was reversed after
  the whole-branch review). A thrown player hears a grunt and gets a short shake. Its six sounds (groan, slam, creak,
  squeal, whip, swish), the punch's two (thump, whoosh) and the knock's one (oof) are made in code and built when the
  scene starts; nobody has heard them. Health, bites, the barrels and
  the wobble are stage 2, built on `feature/hurt-and-barrels` (see below). Numbers are in `Sim/PunchRules.cs`, `KnockRules.cs`, `ArmRules.cs`,
  `ArmTimeline.cs`, `ArmPlan.cs`. Design: `docs/superpowers/specs/2026-11-29-threats-health-drinking-design.md` (stage 1 is
  section 6). Plan: `docs/superpowers/plans/2026-11-29-fists-and-the-arm.md`. Decisions for Joel to confirm or reverse,
  what to try first, the placeholder words and what no check covers:
  `docs/superpowers/plans/2026-11-29-fists-and-the-arm-rulings.md`. Pictures: `docs/art/review/fists-and-the-arm/`.
- Hurt and the barrels, stage 2 of two of the threats design: branch `feature/hurt-and-barrels` (cut from
  `feature/threats-health-drinking` at `fbabc60`, not merged) and NOT played by a person: only automated scenarios have run
  it, and nobody has heard its sounds. Joel has not said whether he played stage 1. Five points of health shown as pips; a
  bite, a struggle bite or the sweep takes 1, the slam 2; at none a player is out cold 10 s (lying flat, looking only),
  wakes with 2, or is brought round sooner by a crewmate holding E for 2 s; into the sea while out cold wakes at once with
  1. Nothing about health ends a voyage or changes the pay; off the voyage everyone is full and awake. A Nibbler lunges
  (3 m/s, a 1 s growl, a bite of 1, a miss past 1.5 m): when it comes back from the sea or a hole (angry, cannot be
  grabbed), and of its own accord from voyage four; holding one past 4 s or pulling one out of a hole bites the hand.
  E on a free cargo barrel with empty hands is a swig (+2 health, 4 a barrel, full at cast-off); each swig raises the
  wobble (0 to 5, down 1 per 30 s): the drinker's view rolls and bobs, the walk drifts, hiccups; others see a sway; a
  comfort setting (full, reduced, off). The drink has no name. Under `-autotest` nothing hurts and no Nibbler bites
  unless a row turns `CrewVitals.Hurting` and `NibblerCrew.Biting` on; `arm-voyage` (a 40 s fast voyage one with the player
  idle, then the full 300 s voyage two alone) has both on. The throw-it-back loop is free as built: thrown over, swum back,
  its angry lunge punched, grabbed in the short rest and thrown again, twice round, gave 0 hull punches, 0 health lost and
  rounds of 33.6 s (art and grey box, in the fix wave and again in both full runs, `bites` `reThrow` keys), and nothing in
  the rules stops it being repeated (by reading), so the design's goal that throwing costs something is not met; the
  levers are for Joel (rulings section 7). At wobble 5 the drawn crosshair sits up to about 0.03 m above or below the line
  the game aims along, plus up to 0.03 m more above in a hiccup (by arithmetic; the direction is exact);
  `crosshairCameraOffEyeM`, a distance, read 0.030 m in both looks in the full runs, 0.051 m in one earlier grey-box run.
  Numbers are in `Sim/VitalsRules.cs`, `WobbleRules.cs`, `UseRules.cs`, `NibblerBrain.cs`. Design:
  `docs/superpowers/specs/2026-11-29-threats-health-drinking-design.md` (stage 2 is section 6). Plan:
  `docs/superpowers/plans/2026-11-30-hurt-and-the-barrels.md`. Decisions for Joel to confirm or reverse, what to try
  first, the placeholder words and what no check covers: `docs/superpowers/plans/2026-11-30-hurt-and-the-barrels-rulings.md`.
  Pictures: `docs/art/review/hurt-and-the-barrels/`. Joel read the hand-over on `799f08b` and said "Mend it now"
  (2026-12-01): the `fixes` check only; everything after that mend is agents' rulings for him (notes section 6, rulings
  85 to 109). Head of the code is `b8aa7b0`; every commit after `799f08b` is check code (scenarios, `AutoTest.cs`,
  `tools/unity.ps1`) or documents, no game rule. Full run on `b8aa7b0` (the controller's, 2026-12-02; logs
  `.superpowers/sdd/2026-11-30-hurt-and-the-barrels/full-b8aa7b0-*.txt`): EditMode 176 of 176; 57 of 57 with art and 57
  of 57 in grey box, once. Three checks mended: `fixes` (`2fa4a04`, `f4ed5a9`: carries lifted over heads, things put
  down clear; keys `pasteTubOffItsSpotM`, `raceTapeOffItsDropM`, `raceTapeNearestPropM`, measurement
  `untouchedToolsFarthestOffSpotM`; time limit 120 s), `bail-bad-input` (`1f92522`: nothing carried past a loose crate,
  a settle wait before the press; keys `controlBucketFromHoldPointM`, `controlLoosePropPeakSpeedMps`, `controlDipReady`,
  measurement `controlHostDipMarginM`), `salvage-drift` (`b8aa7b0`: the host spawns only after the joiner has counted;
  key `joinerCountedBeforeSpawn`). Rare failures measured, not explained: `overboard` 1 of 12 (`floaterPositionGapM`),
  `salvage-drift` 1 of 32 after its mend (`cratePositionGapM`), `net-carry` 2 of 24 (a grab; the throw's rest test, a
  check fault by reading, its mend parked), `carry-fling` and `lunge` once each in a full run, 0 of 12 since; one green
  run does not show them gone. Front runner, by a read-only reading (a fast clock shown for one failure only; that it
  is the cause is a guess): Unity's frame clock
  leaving the real clock in one window when it switches frame timing (vsync on, windowed); a probe and vsync off under
  `-autotest` are proposed, neither done. For Joel to decide, no game code changed: a second player's carried thing is
  moved on the host as an immovable body at up to 14 m/s and hurls loose things (a crate thrown overboard at 10.9 m/s,
  which lifted the player 0.7 m); a grab drops out of the hand when a stale "nobody holds it" message lands
  after the grace (seen once at 250 ms of added lag, where the let-go came early, explained only by the clock reading),
  and the grace's 0.9 s cap is shorter than a round trip above about 0.75 s (seen once at 600 ms);
  things and a standing player slide to starboard on a flooded deck in a calm sea, cause not found. All of it is in the
  rulings notes (section 2, items J to R; section 10 for every run); diagnosis reports and logs are in
  `.superpowers/sdd/2026-11-30-hurt-and-the-barrels/`; failing rows' files since `433efb7`: `game/Builds/failed-rows/`.
  Earlier full runs: `799f08b` (art 56 of 57, the old `fixes`), `346a6c2` (art 56 of 57, `wobble`; its key now allows
  the eye 0.00001 m, `8dd499a`), `2fa4a04` (one row each look), `1f92522` (five rows): notes section 10.
- Tooling: `pwsh tools/unity.ps1 setup | test | build | selftest <scenario> | pair <scenario> | all [-Greybox]`. Every automated
  launch goes through it with `-autotest`. Automated runs must never create a Steam lobby, open the overlay, or send or accept an
  invite. `all` runs the 57 rows of `$AllScenarios` in `tools/unity.ps1` (on `b8aa7b0` the rows' own times
  added up to 55.7 min with art and 55.4 min in grey box); `test` runs 176 EditMode tests. A failing `selftest` or
  `pair` run copies its player logs and result files to `game/Builds/failed-rows/<scenario>-<art|greybox>-<UTC time>/`
  and prints `kept: <folder>` (git-ignored; nothing there is ever deleted, so prune it by hand); a passing run keeps
  nothing.
  Every row reports `maxFrameS` and `framesOver100ms` (the real clock between frames; `Time.unscaledDeltaTime` reads
  wrongly in this player). `fixes` has a 120 s time limit.
- Decisions agents made during the M1 build, for Joel to confirm or reverse: `docs/superpowers/plans/2026-11-23-m1-rulings.md`.
- Art: a style slice is on branch `art/style-slice` (not merged, awaiting Joel's verdict; the playtest zip is still the grey
  box). Models are Python scripts run in headless Blender: `pwsh tools/art.ps1 build | validate | selftest` (the art selftest
  proves each validator and intake rule can fail; 89 cases). A model made elsewhere (Tripo) is brought to game size by
  `pwsh tools/art.ps1 intake` (`tools/blender/intake/README.md`). Read
  `docs/art/style-sheet.md` and `docs/art/blender-processes.md` before making or changing a model. `-Greybox` on
  `tools/unity.ps1` runs any scenario with primitives and the M1 sea, sky and light; after changing anything that draws, run
  `all` both ways. Decisions made during the slice: `docs/superpowers/plans/2026-11-24-art-slice-rulings.md`.
- Never run `tools/art.ps1 approve` (or `register_art.py --approve`) on your own judgment. It records that Joel reviewed a
  model, which is the human pass that lets an AI-generated model ship. Run it only for models Joel has named as approved, with
  his words as the note.
- Run `pfs card stamp-audit` from the library after a harvest so `used_in` stays
  true.
