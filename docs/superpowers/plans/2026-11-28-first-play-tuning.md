# First-Play Tuning Pass: Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The first leak comes about half a minute into a voyage, a held Nibbler struggles free, each voyage is a little harder than the last, and the three cargo crates are drawn as barrels.

**Architecture:** The Nibbler's numbers and its choice of spot live in the pure `Sim/NibblerBrain.cs` and gain a voyage number. `RunFlow` passes the voyage to `NibblerCrew` at cast-off. The struggle is a held-time rule on the host in `Game/Nibbler.cs`, with one new host check in `PropSync` so a dazed Nibbler cannot be grabbed. The barrels are a model swap on three existing loose props whose bodies do not change.

**Tech Stack:** Unity 6000.3.21f1 (URP Forward+, glTFast), C#, PowerShell 7 tooling (`tools/unity.ps1`).

**Spec:** `docs/superpowers/specs/2026-11-28-first-play-tuning-design.md` (approved by Joel 2026-11-28). This plan: `docs/superpowers/plans/2026-11-28-first-play-tuning.md`.

## Global Constraints

- Branch `feature/first-play-tuning`, cut from `feature/crate-salvage`. One concern per commit. Never push. Do not touch any other branch or `game/Builds/shipfaced-m1-*`.
- **Not in this pass:** player health, anything that hurts a player, a way to hit things, new creatures or sea events, drinking, sound, the shop, a shorter voyage, new models. No word on screen changes and no dollar amount is added.
- **Does not change:** the 1.5 s wind-up and its giggle; grabbing a Nibbler during the wind-up stops the punch; the first hit on a spot only cracks it; the hull, its four spots, leak rates and the 70% line; every repair and its time; bailing; crate salvage and the harpoon; the pay; the 300 s voyage; the 3 s rest that `-fast` and the scenarios use (`NibblerBrain.FastRestSeconds`).
- Every tuning number is a named constant in `Sim/NibblerBrain.cs` and nowhere else: first rest 4 to 8 s; voyage-one rest 16 to 24 s; 2 s off both ends per later voyage; floor 8 to 12 s; struggle after 4 s; one Nibbler for every two players rounded up; one more from voyage 3 and one more from voyage 5; never more than players plus one; never more than `MaxCount` (8).
- The host decides everything. A joiner's window asks and shows.
- An existing scenario's assertion may change only where a task names it (the recorded first picks of a seeded Nibbler; a step that holds a Nibbler longer than 4 s; the picture checks that look at the deck crates). Every such change is listed in the task's report with the old and the new value. Anything else that fails is a finding to report, not to patch.
- A new scenario key counts only after it has been shown failing under the break its table names, with the failing value in the report. Where a table says "none needed", the key reads behaviour that already existed or is a measurement: its value is reported, and the notes for Joel list it as a check that was never shown failing.
- Only one Unity or player run at a time. Every automated launch goes through `tools/unity.ps1` with `-autotest`. Never create a Steam lobby, open the overlay, or send or accept an invite.
- The barrel is the tavern's `tavern_barrel_a` model, which is at "review" and not approved. No model is generated, bought, taken in or registered, and `tools/art.ps1 approve` is never run. No Blender run is needed.
- New `.cs` files are committed with the `.meta` Unity made. Stage files by name. Never commit `AGENTS.md`. After any `pwsh tools/unity.ps1 setup`, `git checkout` every `.mat` under `Resources/Mats` that the task did not create.
- Read `C:\PFS\library\INDEX.md` before writing a general-purpose helper and say what was found. No modules named Utils, Helpers, Common, Shared or Misc. `GetComponent` cached in `Awake`; no allocation in per-frame code.

## Review Focus

1. **A Nibbler that struggles free while its holder is leaning out over the sea.** Expected: it falls in and swims back exactly as a thrown one does; it is not left hanging in the air or dazed in the water. Test: Task 2, `brokeFreeOverTheSeaSwimsBack`.
2. **A joiner holding the Nibbler when it struggles free, under lag.** Expected: the joiner's hands are empty within half a second and the Nibbler is not also still drawn in them. Test: Task 2, `joinerHeldBreaksFreeAtS`, `joinerHandsEmptyAfter`.
3. **The voyage count after Sail Again, and after a session ends.** Expected: the second voyage is voyage two; a new session starts again at voyage one. Tests: Task 1, `voyagePassedToCrew`, `voyageBackToOneInANewSession`.
4. **More Nibblers than there are spots to hit or barrels to hide beside** (five, for six players on voyage five). Expected: none stalls, none stands inside another, every one punches. Test: Task 1, `fiveNibblersNoStall`.
5. **A barrel drawn bigger than the body it stands for**, so things pass through it or a Nibbler hides inside it. Expected: the drawn barrel fits inside its 0.6 m body. Test: Task 3, `barrelFitsItsBody`.

Already exercised, so not in the five: a request sent straight to the host past the window's own checks (Task 2, `hostRefusesDazedGrab`); throwing or jamming a Nibbler inside four seconds (Task 2).

## File Structure

Paths like `Game/X.cs` are under `game/Assets/Shipfaced/`.

| File | Responsibility |
|---|---|
| `Sim/NibblerBrain.cs` | Every tuning number; the rest for a voyage; the first rest; how many Nibblers; which spot it picks |
| `Tests/EditMode/NibblerBrainTests.cs` | Unit tests for those rules |
| `Game/NibblerCrew.cs` | Carries the voyage number; the struggle time a scenario may lengthen; tells `PropSync` when a Nibbler may not be grabbed |
| `Game/Nibbler.cs` | First rest; rest by voyage; the held timer and breaking free; the short rest after |
| `Game/RunFlow.cs` | Passes the voyage number at cast-off |
| `Net/PropSync.cs` | A public way for the host to take a prop out of a holder's hands; a host check on who may be given a prop |
| `Game/DinghyBuilder.cs` | The three cargo props drawn as barrels |
| `Game/Scenarios/NibblerScenarios*.cs`, `RunScenarios.cs`, `ArtScenarios.cs`, `TavernScenarios.cs` | New rows and keys; the named updates to existing ones |
| `tools/unity.ps1` | Two new rows in `$AllScenarios` |

---

### Task 1: The Nibbler's new rules

**Files:**
- Modify: `Sim/NibblerBrain.cs`, `Tests/EditMode/NibblerBrainTests.cs`, `Game/Nibbler.cs` (:112, :444), `Game/NibblerCrew.cs` (:105-129), `Game/RunFlow.cs` (:243), `Game/Scenarios/TavernScenarios.cs` (:2114), `Game/Scenarios/NibblerScenarios.cs`, `Game/Scenarios/NibblerScenarios.Two.cs` (:21), `Game/Scenarios/RunScenarios.cs`, `tools/unity.ps1`

**Interfaces:**
- Consumes: `NibblerBrain.PickSite` (both overloads), `NextRest`, `CountFor`, `FastRestSeconds`, `MaxCount`; `NibblerCrew.HostSpawn(int)`, `FastRest`, `Seed`; `RunFlow.VoyagesDone`; `HoleState { Intact, Cracked, Small, Large }`, `FixKind`.
- Produces:
  ```csharp
  // Sim/NibblerBrain.cs
  public const float FirstRestMin = 4f, FirstRestMax = 8f;
  public const float RestMin = 16f, RestMax = 24f;                 // voyage one
  public const float RestStepPerVoyage = 2f, RestFloorMin = 8f, RestFloorMax = 12f;
  public const int ExtraFromVoyage = 3, SecondExtraFromVoyage = 5;
  public static float FirstRest(System.Random rng, bool fast);     // fast: exactly FastRestSeconds, draws nothing
  public static void RestRange(int voyage, out float min, out float max);
  public static float NextRest(System.Random rng, bool fast, int voyage);   // replaces NextRest(rng, fast)
  public static int CountFor(int players, int voyage);             // replaces CountFor(players)
  // PickSite, both overloads: the first group is now unfixed spots that are Cracked; then, as before, unfixed spots
  // below Large; then fixed spots; then any.

  // Game/NibblerCrew.cs
  public int Voyage { get; private set; } = 1;                     // the voyage the last HostSpawn was for
  public void HostSpawn(int n, int voyage = 1);
  ```
  A voyage below 1 counts as 1. `RestRange(v)`: `min = max(RestFloorMin, RestMin - RestStepPerVoyage * (v - 1))`, `max = max(RestFloorMax, RestMax - RestStepPerVoyage * (v - 1))`. `CountFor(p, v)`: `(p + 1) / 2`, plus 1 when `v >= ExtraFromVoyage`, plus 1 more when `v >= SecondExtraFromVoyage`, then at most `p + 1`, then at most `MaxCount`, and at least 1.

- [ ] **Step 1: Write the failing unit tests** in `NibblerBrainTests.cs`, in the file's one-test-per-line style.

```csharp
[Test] public void FirstRestStaysInRangeOrIsExactlyFast()
// rng = new System.Random(3); 1000 times: FirstRest(rng, false) in [4, 8]; FirstRest(rng, true) == FastRestSeconds
[Test] public void RestRangeByVoyage()
// (v -> min, max): 1 -> 16, 24;  2 -> 14, 22;  5 -> 8, 16;  7 -> 8, 12;  9 -> 8, 12;  0 -> 16, 24
[Test] public void RestsStayInTheVoyagesRangeOrAreExactlyFast()   // replaces RestsStayInRangeOrAreExactlyFast
// for v in { 1, 4, 7 }: 1000 draws of NextRest(rng, false, v) lie inside RestRange(v); NextRest(rng, true, v) == FastRestSeconds
[Test] public void HeadCount()                                    // replaces the old HeadCount
// (players, voyage) -> n:  (1,1) 1  (1,3) 2  (1,5) 2  (2,1) 1  (2,2) 1  (2,3) 2  (2,5) 3  (3,1) 2  (4,1) 2  (4,3) 3  (4,5) 4  (6,1) 3  (6,3) 4  (6,5) 5
[Test] public void HeadCountStaysWithinTheCaps()                  // replaces HeadCountStaysWithinTheCap
// for p in 1..6, v in 1..12: 1 <= CountFor(p, v) <= min(MaxCount, p + 1)
[Test] public void PrefersACrackedSpotNobodyHasFixed()
// sites: (Intact, None), (Cracked, None), (Small, None), (Intact, None); seeds 0..49: PickSite == 1
[Test] public void PrefersACrackedSpotAmongTheUnclaimed()
// sites: (Cracked, None), (Cracked, None), (Intact, None); claimed {0}: always 1; claimed {0, 1}: always 2
```

The helper `Run(seed, fast)` and every other existing test move to the new signatures with voyage 1 and must still pass unchanged in what they assert.

- [ ] **Step 2: Run them and see them fail.** Run: `pwsh tools/unity.ps1 test`. Expected: a compile failure naming `FirstRest` and the new signatures.
- [ ] **Step 3: Write the rules in `NibblerBrain.cs`.**
- [ ] **Step 4: Run the tests.** Expected: `passed=109 failed=0 total=109`.
- [ ] **Step 5: Wire the game.** `Nibbler.HostInit` uses `FirstRest`; `EnterHiding` uses `NextRest(rng, NibblerCrew.FastRest, crew.Voyage)`; `HostSpawn(n, voyage)` records `Voyage`; `RunFlow.HostCastOff` passes `VoyagesDone + 1` to both `CountFor` and `HostSpawn`; `TavernScenarios.cs:2114` and any other caller move to the two-argument `CountFor` with voyage 1. The reset path (`HostWasReset`) respawns for the same voyage.
- [ ] **Step 6: Write the scenario `nibbler-opening` (pair)**, row `@{ N = 'nibbler-opening'; M = 'pair'; A = @{ TimeoutSec = 200 } }`, registered beside the other Nibbler rows. Sea intensity 0, `NibblerCrew.FastRest = false`, a pinned seed, `sim.HostCastOff()` directly.

| Key | Passes when | Break that must fail it |
|---|---|---|
| `firstWindUpAfterCastOffS` | one Nibbler, voyage 1: its first wind-up starts 4 to 12 s after cast-off | `HostInit` uses the full rest |
| `firstHitOnlyCracks` | after the first punch the spot is `Cracked` and nothing leaks | none needed: an existing rule; report the value |
| `secondPunchHitsTheCrackedSpot` | its second walk targets the spot it cracked; run on three pinned seeds whose second pick differs without the rule | remove the cracked-first group |
| `secondWindUpAfterFirstS` | 16 to 30 s after the first (the 16 to 24 s rest plus the walk) | `NextRest` uses the floor range |
| `firstLeakAfterCastOffS` | reported, with bounds 20 to 45 | first rest back to the full rest |
| `restAtVoyageSevenS` | after `HostSpawn(1, 7)` and a new cast-off: the gap between its first and second wind-ups is 8 to 17 s | `EnterHiding` passes voyage 1 |
| `fiveNibblersNoStall` | `HostSpawn(5, 5)` with `FastRest` true, 25 s under way: every one of the five has punched at least once, no two stand within 0.2 m of each other for more than a second, no exception | none needed: report each one's punch count |
| `joinerSeesTheSame` | the joiner has the same Nibbler ids and sees each wind-up within 0.5 s of the host | none needed: an existing path; report the gap |

- [ ] **Step 7: Two keys in the existing `full-run` row** (it sails twice): `voyagePassedToCrew` (after the second cast-off `NibblerCrew.Instance.Voyage == 2`; break: `RunFlow` passes 1), and `voyageBackToOneInANewSession` in whichever existing row hosts a second session in one window (`full-run` or `session-end-clean`; say which): after the new session's first cast-off, `Voyage == 1`; break: do not reset on session end. `full-run`'s existing `nibblersSpawnedForCrew` (1 for two players on voyage one) must still pass untouched.
- [ ] **Step 8: Run it** with art and with `-Greybox`: `pwsh tools/unity.ps1 build`, then `pwsh tools/unity.ps1 pair nibbler-opening -TimeoutSec 200`. Expected: `OK: pair nibbler-opening` both times. Show each key with a break failing.
- [ ] **Step 9: The existing Nibbler rows.** Run `pwsh tools/unity.ps1 all -Only nibbler,nibbler-loop,nibbler-two,full-run,session-end-clean,tavern-signon,salvage-pay,salvage-hands`. `nibbler-two` records the first four spots a seed-7 pair picks (`TwoSeedFirstTargets`, `NibblerScenarios.Two.cs:21`); the cracked-first rule changes them. Record the new four from two runs that agree, replace the constant, and give the old and new values in the report. Any other failure is a finding.
- [ ] **Step 10: Commit** in three commits: `feat(sim): the Nibbler rests less at first, finishes a cracked spot, and gets harder each voyage`; `feat(game): the voyage number reaches the Nibblers at cast-off`; `test(game): nibbler-opening, and the voyage count in full-run`.

---

### Task 2: A held Nibbler struggles free

**Files:**
- Modify: `Sim/NibblerBrain.cs`, `Net/PropSync.cs` (:162, :304), `Game/Nibbler.cs` (:369-383, :441-448), `Game/NibblerCrew.cs`, `Game/DinghyBuilder.cs` (`AddNibblers`, :147-158) or `Game/Boot.cs`, `Game/Scenarios/NibblerScenarios.cs` (and its partial files), `tools/unity.ps1`

**Interfaces:**
- Consumes: `NibblerBrain.FirstRest`, `NextRest(rng, fast, voyage)`, `NibblerCrew.Voyage` (Task 1); `PropSync.HostTakeFromHolder` and `HostGive` as they are; `Nibbler.StunSeconds` (1 s).
- Produces:
  ```csharp
  // Sim/NibblerBrain.cs
  public const float StruggleSeconds = 4f;

  // Net/PropSync.cs
  public void HostTakeFromHolder(NetProp p);        // was internal; its body does not change
  public Func<int, NetProp, bool> GrabAllowed;      // host: may this player be given this prop? null means yes

  // Game/NibblerCrew.cs
  public static float StruggleSeconds = NibblerBrain.StruggleSeconds;   // a scenario may lengthen it for a step, as with FastRest
  internal bool IsDazed(NetProp p);                 // true for a Nibbler's prop during its dazed second

  // Game/Nibbler.cs
  public bool Dazed { get; }                        // host: let go or broken free, and its dazed second is still running
  public int BreakFrees { get; private set; }       // host: how many times it has struggled free
  ```

**What the code must do:**
- `HostGive` returns false when `GrabAllowed` says no. That one place covers an ordinary grab, a hand taking a floater, and taking a gadget out. `AddNibblers` (or Boot) sets `props.GrabAllowed = (player, p) => !crew.IsDazed(p)`. The Net assembly names no Game type.
- Host, while a Nibbler is held: count the seconds it has been held without a break. At `NibblerCrew.StruggleSeconds` call `Props.HostTakeFromHolder`, count one `BreakFrees`, and let today's "let go" path run (dazed for `StunSeconds`). The count starts from zero on every new hold.
- When the dazed second ends: after a break-free its rest is `NibblerBrain.FirstRest(rng, NibblerCrew.FastRest)` (4 to 8 s); after being let go by the player it is the full rest for the voyage, as today.
- A Nibbler is dazed for `StunSeconds` after any release, and `IsDazed` is true for exactly that time. Nothing else about holding, throwing, jamming or the wind-up changes. A jammed or floating Nibbler is not held and the count does not run.
- If it breaks free outside the hull's outline it falls into the sea and today's overboard path takes it.

**Scenario `nibbler-struggle` (pair)**, row `@{ N = 'nibbler-struggle'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 200 } }`. Sea intensity 0, under way, one Nibbler, `FastRest` false unless a row says otherwise.

| Key | Passes when | Break that must fail it |
|---|---|---|
| `heldBreaksFreeAtS` | the host grabs it and keeps holding: `Holder == -1` again 3.7 to 4.5 s after the grab; `BreakFrees == 1`; the host's hands are empty | never take it from the holder |
| `joinerHeldBreaksFreeAtS` | the same with the joiner holding, timed on the host: 3.7 to 4.6 s | time only the host's own holds |
| `joinerHandsEmptyAfter` | on the joiner's window `carry.Held == null` within 0.5 s of the host's break-free, and the Nibbler is more than 0.5 m from the joiner's hold point 1 s later | leave `HeldByLocal` set on a client (skip the state that clears it) |
| `dazedCannotBeGrabbed` | `TryGrab` at it 0.3 s after it breaks free: not held; again 1.5 s after: held | `GrabAllowed` left null |
| `hostRefusesDazedGrab` | the joiner sends `GrabRequestMsg` for it straight during the dazed second: `Holder` stays -1 | check `GrabAllowed` in `HostOnGrab` only for the host's own player |
| `letGoIsDazedToo` | the host lets go at 2 s; a grab 0.3 s later is refused | daze only after a break-free |
| `restAfterBreakFreeS` | from the break-free to its next walk: 4.5 to 9.5 s | use the voyage's full rest |
| `letGoRestsInFull` | let go at 2 s: its next walk is not before 16 s later | use the short rest after every release |
| `secondHoldAlsoFourSeconds` | grabbed again after the break-free: free again 3.7 to 4.5 s after that grab | do not clear the count on release |
| `thrownInsideFourSecondsGoesOverboard` | grabbed and thrown over the rail at 2 s: phase `Overboard`, `BreakFrees` unchanged, back aboard after the 30 s swim | none needed: an existing path; report the times |
| `jammedInsideFourSecondsStays` | grabbed and jammed into a leaking hole at 2 s: still `Jammed` 6 s later, pops out at 20 s as today | run the count while `Jammed` |
| `brokeFreeOverTheSeaSwimsBack` | the host holds it out over the sea from the rail until it breaks free: it becomes a floater within 2 s, phase `Overboard`, and is back aboard after the swim | none needed: report what was seen; if it is left hanging or dazed in the water that is a defect to fix |

- [ ] **Step 1: Write the scenario and the row.** Build and run `pwsh tools/unity.ps1 pair nibbler-struggle -LagMs 100 -TimeoutSec 200`. Expected: FAIL.
- [ ] **Step 2: Write the constant, the two `PropSync` changes, the held count, `Dazed`, `BreakFrees`, `IsDazed`, the short rest, and the wiring.**
- [ ] **Step 3: Run it** with art and with `-Greybox`. Expected: `OK: pair nibbler-struggle` both times.
- [ ] **Step 4: Show each key failing under its break.**
- [ ] **Step 5: The existing rows that hold a Nibbler.** Run `pwsh tools/unity.ps1 test`, then `pwsh tools/unity.ps1 all -Only nibbler,nibbler-loop,nibbler-two,nibbler-opening,full-run,net-carry,net-contend,fixes,salvage-hands,salvage-gadget,salvage-harpoon,salvage-pay`. Where an existing step holds a Nibbler for longer than 4 s on purpose, set `NibblerCrew.StruggleSeconds` high for that step and put it back after, and list each such step in the report. Any other failure is a finding.
- [ ] **Step 6: Commit:** `feat(game): a held Nibbler struggles free after four seconds`, then `test(game): nibbler-struggle`.

---

### Task 3: Barrels, pictures, the full run both ways, and the notes for Joel

**Files:**
- Create: `docs/art/review/first-play-tuning/*.png`, `docs/superpowers/plans/2026-11-28-first-play-tuning-rulings.md`
- Modify: `Game/DinghyBuilder.cs` (:61-71, `MakeLoose` :104-143), `Game/Scenarios/ArtScenarios.cs`, `CLAUDE.md`

**Interfaces:**
- Consumes: `ArtLibrary.Attach(string model, Transform parent, bool realSize = true, bool distant = false, bool ownMaterials = false)`; how `Game/TavernBuilder.cs` attaches `tavern_barrel_a` (its own textured material); everything from Tasks 1 and 2.
- Produces: the first three rows of `DinghyBuilder.LooseProps` draw `tavern_barrel_a` with art. Their name (`Crate`), place, size (0.6 m), mass (12 kg), collider, id and order do not change. In grey box they are the same cubes as today. `SalvageCrate` keeps using the `crate` model.

**What the code must do:**
- The barrel stands upright on the body's base and is scaled evenly so that all of it lies inside the 0.6 m body. It keeps its own textured material, as it does in the tavern.
- Nothing that reads those three props by name, id or size changes.

**Keys**, added to the existing `art-slice` rows (which already run with art and with `-greybox`):

| Key | Passes when | Break that must fail it |
|---|---|---|
| `cargoIsBarrelsUnlessGreybox` | with art, each of the three cargo props has a `tavern_barrel_a` model under it and its cube renderer is off; in grey box, no model and the cube renderer on | leave the model as `crate` |
| `barrelFitsItsBody` | with art, the drawn barrel's bounds lie inside its body's collider bounds grown by 0.02 m, for all three | scale it to 1.5 times |
| `cargoBodiesUnchanged` | name, collider size and mass of the three equal today's values (0.6 m, 12 kg) with art and in grey box | change the row's `Size` |

Existing keys in `art-slice` and `art-salvage` that count modelled deck props, expect the palette material on the cargo crates, or compare a salvage crate's colour with a cargo crate's are updated for barrels; give each old and new expectation in the report.

- [ ] **Step 1: Add the three keys; build and run `pwsh tools/unity.ps1 selftest art-slice` and with `-Greybox`.** Expected: FAIL on the new keys.
- [ ] **Step 2: Make the three rows draw the barrel.**
- [ ] **Step 3: Run `art-slice` and `art-salvage` both ways; show the three keys failing under their breaks.**
- [ ] **Step 4: Pictures**, with art: the deck from the stern showing the three barrels, the tools and a red bonus crate set beside a barrel; a Nibbler hiding beside a barrel; one close picture of a barrel. Copy them to `docs/art/review/first-play-tuning/` and describe what is in each. None may show this PC's LAN address.
- [ ] **Step 5: The full run.** `pwsh tools/unity.ps1 test` (109), `pwsh tools/unity.ps1 build`, `pwsh tools/unity.ps1 all`, then `pwsh tools/unity.ps1 all -Greybox`: every row passes both times, 44 rows, on the commit that holds all game code. Each `all` is a tracked background job; never two at once. Say which other Unity processes were open.
- [ ] **Step 6: Write `docs/superpowers/plans/2026-11-28-first-play-tuning-rulings.md`** in plain English for a reader who was not there: what changed, with every number and where it lives; a "try these first" list for Joel's next play (the first half-minute alone, holding a Nibbler past four seconds, a second and a third voyage, the barrels); every decision an implementer or the controller made, each with what it costs if wrong; the measured values from the new keys beside the arithmetic the design gave; every existing check that was changed, with old and new values; and what no check covers (a person playing, whether it is fun, two Nibblers alone, any PC but this one). Every number with its source; nothing described as seen unless someone looked.
- [ ] **Step 7: Update `CLAUDE.md`:** one bullet under "This project" for this pass (branch, not merged, not played, where the design and decisions are), and the new counts of scenario rows and EditMode tests. No rule changes.
- [ ] **Step 8: Commit:** `feat(game): the three cargo crates are drawn as barrels`, `test(game): art-slice, the cargo props are barrels that fit their bodies`, `docs: first-play tuning pass, pictures, decisions and notes`.
