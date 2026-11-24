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

- One-liner: Co-op friendslop boat delivery: patch, plug and bail while Scuttlers punch holes in the hull. Design: docs/superpowers/specs/2026-11-22-shipfaced-design.md
- Stage: M1 dinghy greybox is built (Unity project in `game/`, branch `m1/dinghy-greybox`) and is NOT passed: it passes only on
  the human playtest in `docs/playtests/m1-protocol.md`. M0 spikes are in `prototypes/` (throwaway). Kill criteria are in design
  section 11. The vault note above does not exist yet; a proposed one is at
  `C:\PFS\vault\99-Agent\proposals\PRJ-shipfaced-project-note.md`.
- Tooling: `pwsh tools/unity.ps1 setup | test | build | selftest <scenario> | pair <scenario> | all`. Every automated launch goes
  through it with `-autotest`. Automated runs must never create a Steam lobby, open the overlay, or send or accept an invite.
- Decisions agents made during the M1 build, for Joel to confirm or reverse: `docs/superpowers/plans/2026-11-23-m1-rulings.md`.
- Run `pfs card stamp-audit` from the library after a harvest so `used_in` stays
  true.
