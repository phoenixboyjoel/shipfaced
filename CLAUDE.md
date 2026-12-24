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

- One-liner: Co-op friendslop boat delivery: patch, plug and bail while Nibblers punch holes in the hull.
  Design: `docs/superpowers/specs/2026-11-22-shipfaced-design.md` (kill criteria in section 11).
- **One branch: `main`** (made 2026-12-06 at `2144505`). It holds everything built so far. The older branch names
  (`m1/dinghy-greybox`, `art/*`, `feature/*`) are all contained in it and are history only; do not build on them.
- Unity project is in `game/`. The player build is `game/Builds/Shipfaced/Shipfaced.exe`.

### What is in the game

For a person playing (`Pressure.On`, never under `-autotest`) a voyage builds: calm, busy, bad, a sprint for the harbor.
`Sim/Ramp.cs` holds every number (voyage one is 3 minutes with one arm visit; later ones are longer with less calm), `Game/RampView.cs`
the darkening sky, thunder, wind, bell and harbor light, `Game/SeaBursts.cs` the big seas that burst the hull open whatever the crew
does, and a session starts on the brig (`-ship 1` for the sloop). The sprint ends with the boat ramming a harbor town (`Game/Harbor.cs`; the
town is KayKit's CC0 pack, put together by `tools/harbor_town.py`), and whoever is thrown is shown from outside (`Game/Tumble.cs`). `pwsh tools/film-ramp.ps1` films a
whole first voyage with sound, played by `Game/Scenarios/DeckHand.cs`; with `-Take 3` or `4` it stages the two clips Joel liked best at
their own seconds (`Sim/Take.cs`). Automation otherwise keeps the flat 5-minute voyage.

The brig (`Boats.Brig`) has two levels: a deck over a hold (`BoatSpec.DeckY`; the hold's floor is y = 0). Every hole, the water and
the Nibblers are below; the arm, the sea's crates and the wheel (`Game/Helm.cs`) are above; one stair joins them. Anything that
chooses by distance must ask `Dinghy.SameLevel` or `Dinghy.Below` first, and the way on foot is `Sim/HoldRoute.cs`.
`Game/HoldBuilder.cs` builds it; selftest `brig` checks it.

A tavern lobby (sailors in 8 colours and 6 hats, a look chest, start the voyage by stabbing the poster), the dinghy
voyage (tape, paste, bungs, planks, bailing), Nibblers that punch holes, salvage crates taken by hand or harpoon,
punching (F), a kraken arm, five health pips, being out cold and brought round, swigs from the barrels
and the wobble. A shop at the tavern's bar (E): the crew's purse buys six things for the next voyage only (`Game/Shop.cs`;
prices are stand-ins). Two places to stop: the tavern and a bare dock; each voyage ends at the other one (`RunFlow.Places`,
`TavernBuilder.SetPlace`: one set of working parts moves between sites and swaps its look). Two ships: the dinghy and a sloop (`Sim/BoatSpec.cs`;
Q at the board changes ship; `Dinghy.*` reads the boat in use, and the hull, sea cut-out and deck layout rebuild on
a change). The sloop has six hole sites, a 700 litre hull, 160% of the fee and seven extra tools (`DinghyBuilder.SloopExtras`);
the numbers are stand-ins. A person playing sees the rigged sailor (`Game/SailorRig.cs`, `pwsh tools/art.ps1 rig`: the same sailor on a
skeleton with 24 clips from the Quaternius library, and your own body when you look down); automated runs keep the
thirteen-part sailor, so no scenario covers the rigged one (`selftest own-body -ExtraArgs '-rig'` takes pictures). Art direction B look, with `-greybox` as the primitive fallback. The drink has no name: never name it.

### What is not known

- Joel has played once, before the tuning pass. Nobody has played anything built since, or heard any sound.
- Every model is at "review", none approved. Every sound is made in code.
- Each feature's notes list decisions made for Joel and open faults: `docs/superpowers/plans/*-rulings.md` (nine
  files, newest `2026-11-30-hurt-and-the-barrels-rulings.md`). Read one only when working on that feature.
- Known holes: throwing a Nibbler overboard and re-grabbing it is a free loop; a second player's carried thing can hurl
  loose things; a grab can drop out of the hand on a slow link.

### How to work here (Joel, 2026-12-06: keep it light)

- Work on `main` or one short branch off it. No stacks of branches.
- No rulings documents, no multi-agent review rounds, no full-suite runs unless Joel asks. Build the thing, run the
  quick check that covers it, say what was not checked.
- Joel playing the game is the test that matters. Prefer work that needs no game launches.

### Next steps, in order

1. Joel plays the current build (alone, then with friends: `docs/playtests/m1-protocol.md`).
2. Main menu in the style of friendslop games (R.E.P.O. and the like). Today's menu is `game/Assets/Shipfaced/Game/
   MenuScreen.cs`. Built on its own, design agreed with Joel first.
3. Fix what the play session turns up, biggest first.
4. Then, from the design: more boats and somewhere to sail to, something to spend pay on, voice chat.

### Tooling

- `pwsh tools/unity.ps1 setup | test | build | selftest <scenario> | pair <scenario> | all [-Greybox]`. Every automated
  launch goes through it with `-autotest`. Automated runs must never create a Steam lobby, open the overlay, or send or
  accept an invite. `test` is 176 EditMode tests (about a minute). `all` is 60 scenarios and takes about an hour a
  look: do not run it unasked. A failing scenario keeps its logs in `game/Builds/failed-rows/` (prune by hand).
- Some two-window scenarios fail about one run in twelve for reasons not found (`net-carry`, `overboard`,
  `salvage-drift`); see the newest rulings notes, section 10, before chasing one.
- Art: models are Python scripts run in headless Blender: `pwsh tools/art.ps1 build | validate | selftest`; a model made
  elsewhere (Tripo) comes in through `pwsh tools/art.ps1 intake`. Read `docs/art/style-sheet.md` and
  `docs/art/blender-processes.md` before making or changing a model.
- Never run `tools/art.ps1 approve` (or `register_art.py --approve`) on your own judgment. It records that Joel reviewed
  a model. Run it only for models Joel has named as approved, with his words as the note.
- Run `pfs card stamp-audit` from the library after a harvest so `used_in` stays true.
