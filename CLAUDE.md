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
- Stage: M0 spikes (prototypes/, throwaway). No game project exists yet - kill criteria are in the vault note, and they were written
  before anyone was attached to this.
- Run `pfs card stamp-audit` from the library after a harvest so `used_in` stays
  true.
