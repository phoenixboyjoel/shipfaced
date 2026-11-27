# Crate Salvage, First Build: Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Salvage crates drift past the dinghy; a hand at the rail or the crew's one loaner harpoon brings them aboard; each crate on deck at arrival adds a flat bonus to the pay.

**Architecture:** The host owns a `SalvageCrew` that spawns crates as floaters from a seeded schedule and tells every window, the way `NibblerCrew` does. Hands gain a host-checked path for taking a floater. A `GadgetSync` holds one gadget per player; a stowed harpoon is the harpoon prop itself in a new prop mode, carried on its owner's back. The existing hook is unchanged except that the host refuses a salvage crate to a player without the harpoon. The pay sum is a pure function in `Sim`.

**Tech Stack:** Unity 6000.3.21f1 (URP Forward+), C#, FishNet broadcasts through `NetSession`, PowerShell 7 tooling (`tools/unity.ps1`).

**Spec:** `docs/superpowers/specs/2026-11-27-crate-salvage-design.md` (approved by Joel 2026-11-27). This plan: `docs/superpowers/plans/2026-11-27-crate-salvage.md`.

## Global Constraints

- Branch `feature/crate-salvage`, cut from `art/direction-b`. One concern per commit. Never push. Do not touch `m1/dinghy-greybox`, `art/style-slice`, `feature/tavern-lobby`, `art/direction-b`, `spike/art-b-test` or `game/Builds/shipfaced-m1-*`.
- **Repairs do not change.** Grab, drop, throw, jam, fix, bail and the free hook on the crew's own gear behave as today. The 35 existing scenario rows pass with art and with `-Greybox`, and the 96 existing EditMode tests pass.
- The host decides everything: spawning, removing, every grab and hook, who has the harpoon, the count, the pay. A joiner's window asks and shows.
- **In an `-autotest` run no salvage crate appears unless the scenario asks.** A person playing always gets them.
- Ids: scene props keep ids 0 to 13 in today's order. The harpoon is appended as loose prop 14. Salvage crates use `SalvageCrew.FirstId = 2000000` to `LastId = 3000000` (Nibblers use 10000 to 1010000).
- Numbers from the design, in `Sim/SalvageRules.cs` only: appear 30 m ahead of the bow; removed 40 m astern; first crate no sooner than 15 s of sailing; none in the last 15 s; gaps 20 to 30 s; near lane 0.5 to 1.5 m outside the hull's side; far lane 4 to 12 m; a hand at the rail reaches 1.5 m out and not 2.5 m. Crate: 0.6 m cube, 12 kg.
- **The bonus per crate is `TODO(joel)`.** `SalvageRules.CrateBonus = 40` is a marked stand-in. No other dollar amount is added.
- Every new player-facing word goes in `Game/Copy.cs` with a `// TODO(joel):` line. Stand-in words are given in the tasks.
- No model is generated, bought, taken in or registered. The harpoon is primitives with art and in grey box. `tools/art.ps1 approve` is never run. Blender is not needed by this plan.
- A scenario key counts only after it has been shown failing under the break its table names. Report the failing value.
- Only one Unity or player run at a time. Every automated launch goes through `tools/unity.ps1` with `-autotest`. Never create a Steam lobby, open the overlay, or send or accept an invite. Never weaken `LobbiesPermitted` in `Net/SteamLobby.cs`.
- New `.cs` files get their `.meta` from Unity (a `test` or `build` run makes it); commit both together. Never hand-write a `.meta`.
- After any `pwsh tools/unity.ps1 setup`: `git checkout` the nine old `.mat` files (Bucket, BucketWater, Bung, Hole, Jet, Paste, Plank, Progress, Tape).
- A committed picture must not show this PC's LAN address: crop or patch the HUD, as the earlier review pictures do.
- Stage files by name. Never commit `AGENTS.md`, `.claude/`, or `game/Assets/Shipfaced/Game/Copy.cs` unless the task changed it (it shows as modified with an empty diff today).
- Read `C:\PFS\library\INDEX.md` before writing a general-purpose helper, and say what was found. No modules named Utils, Helpers, Common, Shared or Misc. Cache `GetComponent` in `Awake`.

## Review Focus

1. **A hook and a hand on the same crate in the same moment.** Expected: one outcome, held or landed; never a crate that is both in flight and in someone's hands, and never two crates. Test: Task 5, `oneCrateOneOutcome`.
2. **The harpoon lost astern.** It floats away faster than anyone can hook it. Expected: gone for that voyage, back on the deck for the next. Test: Task 4, `harpoonBackAfterLossAstern`.
3. **A crate in the air on the hook when the pay is worked out.** Expected: it does not pay, and the count on the screen agrees. Test: Task 6, `hookingCrateNotAboard`.
4. **A window leaving, or the session ending, with crates in the sea and a harpoon stowed.** Expected: nothing left behind on that window, no exception, and the next session starts clean. Tests: Task 2, `joinerLeftNoCratesBehind`; Task 4, `slotsClearedAtSessionEnd`.
5. **Host and joiner disagreeing on the count aboard.** Each window counts from its own copy of the props. Expected: the same number on both once things are at rest, and the pay screen showing the host's number on both. Test: Task 6, `hudCountAgreesAtRest`, `payoutNumbersIdentical`.

Already exercised, so not in the five: a player who leaves with the harpoon stowed (Task 4, `leaverDropsHarpoon`); a request sent straight to the host past the window's own checks (Tasks 3 and 5, the `hostRefuses...` keys); a voyage that never asks for crates (Task 2, `noCratesUnasked`).

## File Structure

Paths like `Game/X.cs` are under `game/Assets/Shipfaced/`.

| File | Responsibility |
|---|---|
| `Sim/SalvageRules.cs` (new) | Every salvage number, and the stand-in bonus |
| `Sim/SalvagePlan.cs` (new) | The seeded schedule of crates for one voyage |
| `Sim/Payout.cs` | The pay sum with crates |
| `Sim/GadgetKind.cs` (new) | The list of gadgets: `None`, `Harpoon` |
| `Game/SalvageCrew.cs` (new) | Host: spawn from the schedule, remove astern, clear on reset. Every window: build crates from the roster, count those aboard |
| `Game/SalvageCrate.cs` (new) | Builds one crate body, with art and in grey box |
| `Net/GadgetSync.cs` (new) | Who has which gadget stowed; stow, take out, drop on leaving; carries a stowed prop on its owner's back |
| `Net/Messages.cs` | `SalvageRosterMsg`, `FloaterGrabMsg`, `GadgetRequestMsg`, `GadgetStateMsg`; two new `PayoutMsg` fields |
| `Net/PropSync.cs` | `PropMode.Stowed`; `HostGive`; `NetProp.Gadget` |
| `Net/FloaterSync.cs` | `HostPutInSea`; the host's hand-grab path; `HookAllowed` |
| `Game/Carry.cs` | Hand aim at a floater; the hook's aim rule; the gadget key; prompts |
| `Game/DinghyBuilder.cs`, `Game/Boot.cs`, `Editor/BuildTools.cs` | The harpoon as loose prop 14; wiring; two materials |
| `Game/RunFlow.cs`, `Game/PayoutScreen.cs`, `Game/VoyageHud.cs`, `Game/Copy.cs` | The pay, its line, the count on the top line, the words |
| `Game/NibblerCrew.cs` | One condition: a gadget is not a hiding spot |
| `Game/Scenarios/SalvageScenarios.cs` (new, `partial class FixScenarios`) | The new scenario rows |
| `Tests/EditMode/SalvagePlanTests.cs` (new), `Tests/EditMode/PayoutTests.cs` | Unit tests |
| `tools/unity.ps1` | The new rows in `$AllScenarios` |

---

### Task 1: The schedule and the pay sum

**Files:**
- Create: `Sim/SalvageRules.cs`, `Sim/SalvagePlan.cs`, `Tests/EditMode/SalvagePlanTests.cs`
- Modify: `Sim/Payout.cs:39`, `Tests/EditMode/PayoutTests.cs`

**Interfaces:**
- Consumes: `Payout.Pay(int fee, in ConditionReport r, bool sunk)` and `ConditionReport`, as they are.
- Produces:
  ```csharp
  namespace Shipfaced.Sim
  {
      public static class SalvageRules
      {
          public const float SpawnAheadM = 30f, RemoveAsternM = 40f;
          public const float FirstAfterS = 15f, QuietBeforeEndS = 15f, GapMinS = 20f, GapMaxS = 30f;
          public const float NearMinM = 0.5f, NearMaxM = 1.5f, FarMinM = 4f, FarMaxM = 12f;
          public const float HandYesM = 1.5f, HandNoM = 2.5f;
          public const float CrateSizeM = 0.6f, CrateMassKg = 12f;
          // TODO(joel): the bonus per crate is yours to set. 40 is a stand-in against the fee of 500.
          public const int CrateBonus = 40;
      }
      public struct SalvageDrop { public float AtSeconds; public bool Starboard; public bool Far; public float OutM; }
      public static class SalvagePlan { public static List<SalvageDrop> Draw(int seed, float voyageSeconds); }
      // in Payout:
      public static int Pay(int fee, in ConditionReport r, bool sunk, int crates, int bonusPerCrate);
  }
  ```
  `AtSeconds` is real seconds of sailing since cast-off. `OutM` is metres outside the hull's side.

- [ ] **Step 1: Write the failing tests**

`SalvagePlanTests.cs` (NUnit, same asmdef and style as `NibblerBrainTests.cs`):

```csharp
[Test] public void SameSeedSamePlan()          // Draw(7, 300f) twice: same count, every field equal
[Test] public void DifferentSeedsDiffer()      // Draw(7, 300f) and Draw(8, 300f) are not field-for-field equal
[Test] public void TimesKeepTheEdgesAndTheGaps()
// for seed 0..49, p = Draw(seed, 300f):
//   p.Count in 9..14; p[0].AtSeconds in [15, 25]; last.AtSeconds <= 285;
//   every p[i+1].AtSeconds - p[i].AtSeconds in [20, 30]
[Test] public void OutDistanceMatchesTheLane() // Far: OutM in [4, 12]; near: OutM in [0.5, 1.5]; seeds 0..49
[Test] public void BothLanesAndBothSidesOccur()
// over every drop of seeds 0..49: share of Far in [0.35, 0.65]; share of Starboard in [0.35, 0.65]
[Test] public void AShortVoyageHasAtMostOne()  // Draw(seed, 40f).Count <= 1 for seeds 0..49; Draw(seed, 29.9f).Count == 0
```

Added to `PayoutTests.cs`:

```csharp
[Test] public void CratesAddAFlatBonus()
// r = new ConditionReport { ConditionPct = 86 }; Payout.Pay(500, r, false, 3, 40) == 550
[Test] public void SunkPaysNothingWhateverTheCrates()   // Payout.Pay(500, r, true, 5, 40) == 0
[Test] public void NoCratesIsTodaysPay()
// for pct in { 0, 37, 86, 100 }: Pay(500, r, false, 0, 40) == Pay(500, r, false)
```

- [ ] **Step 2: Run them and see them fail**

Run: `pwsh tools/unity.ps1 test`
Expected: a compile failure naming `SalvagePlan` and the five-argument `Pay`.

- [ ] **Step 3: Write `SalvageRules`, `SalvagePlan.Draw` and the `Pay` overload**

`Draw` uses one `System.Random(seed)`. The first time is `FirstAfterS` plus a draw in `[0, GapMaxS - GapMinS)`. Each later time adds a draw in `[GapMinS, GapMaxS)`. A drop is kept while its time is at most `voyageSeconds - QuietBeforeEndS`. Side and lane are a coin each; `OutM` is drawn evenly inside its lane. The new `Pay` is the old `Pay` plus `crates * bonusPerCrate`, and 0 when sunk.

- [ ] **Step 4: Run the tests**

Run: `pwsh tools/unity.ps1 test`
Expected: `passed=105 failed=0 total=105`.

- [ ] **Step 5: Commit**

```bash
git add game/Assets/Shipfaced/Sim/SalvageRules.cs* game/Assets/Shipfaced/Sim/SalvagePlan.cs* game/Assets/Shipfaced/Sim/Payout.cs game/Assets/Shipfaced/Tests/EditMode/SalvagePlanTests.cs* game/Assets/Shipfaced/Tests/EditMode/PayoutTests.cs
git commit -m "feat(sim): a seeded schedule of salvage crates and the pay sum with crates"
```

---

### Task 2: Crates in the sea

**Files:**
- Create: `Game/SalvageCrew.cs`, `Game/SalvageCrate.cs`, `Game/Scenarios/SalvageScenarios.cs`
- Modify: `Net/Messages.cs`, `Net/FloaterSync.cs`, `Game/DinghyBuilder.cs` (after `AddNibblers`, :147-158), `Game/Boot.cs` (:235, :265-271), `Editor/BuildTools.cs` (`CreateMaterials`, :163), `tools/unity.ps1` (`$AllScenarios`)

**Interfaces:**
- Consumes: `SalvagePlan.Draw`, `SalvageRules` (Task 1); `PropSync.Register(Rigidbody rb, int id)`, `PropSync.Unregister`; `SimSync.HostWasReset`, `SimSync.PhaseChanged`, `SimSync.Sailing`, `SimSync.ClockScale`; `NetSession.PlayerJoined`, `SessionEnded`. Pattern to copy: `Game/NibblerCrew.cs:54-148, 224-272` and `Game/Nibbler.cs:81-106`.
- Produces:
  ```csharp
  // Net/Messages.cs. Host to all, reliable, whenever crates are added or removed (and to a joiner on join).
  public struct SalvageRosterMsg : IBroadcast { public int[] Props; public Vector3[] At; }

  // Net/FloaterSync.cs. Host: this free prop is a floater at this world position from now.
  internal void HostPutInSea(NetProp p, Vector3 world);

  // Game/SalvageCrew.cs, on the Net object
  public sealed class SalvageCrew : MonoBehaviour
  {
      public const int FirstId = 2000000, LastId = FirstId + 1000000;
      public static SalvageCrew Instance { get; private set; }
      public static bool IsSalvageId(int id);
      internal NetSession Session; internal PropSync Props; internal FloaterSync Floaters; internal PhysicsMaterial Material;
      public bool Auto;                       // crates from the schedule. False in an -autotest run until a scenario sets it
      public int? Seed;                       // pinned by -seed n or a scenario; null draws a fresh one each voyage
      public int? SeedInUse { get; private set; }
      public float SailedSeconds { get; private set; }   // host: real seconds under way this voyage
      public IReadOnlyList<SalvageDrop> Plan { get; }    // host: this voyage's schedule (empty before cast-off)
      public IReadOnlyList<NetProp> All { get; }         // every live salvage crate on this window
      public NetProp HostSpawnAt(bool starboard, float outM, float aheadM);
      public void HostRemoveAll();
  }
  // Game/SalvageCrate.cs
  internal static NetProp Create(PropSync props, PhysicsMaterial material, int id, Vector3 at, bool simulated);
  // Game/DinghyBuilder.cs
  public static SalvageCrew AddSalvage(GameObject net, PropSync props, FloaterSync floaters, PhysicsMaterial material);
  ```
  `HostSpawnAt` puts a crate at world x = ±(`Dinghy.HalfBeam` + `outM`), z = `Dinghy.HalfLength` + `aheadM`, on the surface, as a floater. `aheadM` may be negative (a scenario placing a crate abeam).

**What the code must do:**
- Host, on the change to `VoyagePhase.Sailing`: zero `SailedSeconds`, draw `Plan` with `voyageSeconds = VoyageClock.Seconds / sim.ClockScale`, log `Salvage seed n (k crates)`. While `sim.Sailing`, `SailedSeconds` grows by `Time.fixedDeltaTime`; with `Auto` on, each drop whose time has come is spawned with `aheadM = SalvageRules.SpawnAheadM`.
- Host, every physics step: a floating salvage crate whose world z is below `-(Dinghy.HalfLength + SalvageRules.RemoveAsternM)` is unregistered and destroyed, and the roster is sent.
- Host, on `SimSync.HostWasReset`, and every window on `SessionEnded`: every salvage crate is removed and `Plan` is emptied.
- `Auto` starts true, and false when the game was started with `-autotest` (use the existing way the code asks that).
- `SalvageCrate.Create` builds a cube with the rigidbody settings of `DinghyBuilder.MakeLoose` (:124-129), name `Salvage<id>`. Grey box: material `Mats/Salvage`. With art: the `crate` model attached as for the cargo crate, recoloured so it is plainly not the cargo crate's colour (`PaletteSwap.Recoloured`, `Game/PaletteSwap.cs:48`, is the existing way to recolour a palette model). Choose the colour and record it with what it costs if wrong.
- `BuildTools.CreateMaterials` gains `Mat("Salvage", LitShader, <colour>)`. That needs one `pwsh tools/unity.ps1 setup` (then the nine `.mat` checkouts).
- Scenarios are a `partial class FixScenarios`, registered where the Nibbler rows are.

**Scenario `salvage-drift` (pair), in `$AllScenarios` as** `@{ N = 'salvage-drift'; M = 'pair'; A = @{ TimeoutSec = 200 } }`

The host sets sea intensity 0, casts off with `sim.HostCastOff()`, and watches. Steps: 26 s under way with nothing asked; then `HostSpawnAt(true, 1.0f, 30f)` and `HostSpawnAt(false, 8f, 30f)` watched until both are gone; then `sim.HostReset()`, `sim.ClockScale = 7.5f`, `Seed = 7`, `Auto = true`, cast off, wait for the first crate; then the joiner leaves.

| Key | Passes when | Break that must fail it |
|---|---|---|
| `noCratesUnasked` | 26 s sailing, `All.Count == 0` on both windows | `Auto` true under `-autotest` |
| `crateAppearsAheadM` | 29.5 to 30.5 | `SpawnAheadM = 20` |
| `crateDriftMps` | 2.3 to 2.7 | spawn it as a free prop above the water |
| `nearCrateOutM`, `farCrateOutM` | 0.9 to 1.1; 7.9 to 8.1, measured alongside | add `HalfBeam` twice |
| `crateGoneAsternM` | last seen 38 to 43 m astern of the stern, then `All.Count == 0` | no removal |
| `joinerSeesSameCrates` | same ids on the joiner while both float | roster not sent |
| `cratePositionGapM` | 0 to 0.75 (joiner against host, by wall clock, as `nibbler-two` does) | roster sent, crate left where it was built |
| `crateIsACrate` | size 0.6 and mass 12 on the host | size 0.3 |
| `scheduledFirstCrateAtS` | within 0.25 s of `Plan[0].AtSeconds`, in real seconds, with `ClockScale` 7.5 | count clock seconds |
| `pinnedSeedSamePlan` | `Plan` equals `SalvagePlan.Draw(7, 40f)` | ignore `Seed` |
| `resetClearsCrates` | after `sim.HostReset()`, `All.Count == 0` on both | no `HostWasReset` handler |
| `joinerLeftNoCratesBehind` | the joiner leaves with a crate afloat; its `All.Count == 0` and its log has no exception | no `SessionEnded` handler |

- [ ] **Step 1: Write the scenario with every key, and add the row.** Build: `pwsh tools/unity.ps1 build`. Run: `pwsh tools/unity.ps1 pair salvage-drift -TimeoutSec 200`. Expected: FAIL (compile failure, then keys false).
- [ ] **Step 2: Write `SalvageRosterMsg`, `HostPutInSea`, `SalvageCrate`, `SalvageCrew`, `AddSalvage`, the Boot wiring and the material.** Run `setup` once for the material; check out the nine `.mat` files.
- [ ] **Step 3: Run it.** `pwsh tools/unity.ps1 build`, then `pwsh tools/unity.ps1 pair salvage-drift -TimeoutSec 200` and again with `-Greybox`. Expected: `OK: pair salvage-drift` both times.
- [ ] **Step 4: Show each key failing under its break**, one break at a time, and put the failing values in the report. Restore the code after each.
- [ ] **Step 5: Run what this could have disturbed.** `pwsh tools/unity.ps1 test`, then `pwsh tools/unity.ps1 all -Only nibbler,nibbler-loop,overboard,full-run,session-end-clean`. Expected: all pass.
- [ ] **Step 6: Commit** in two commits, staging by name: `feat(game): salvage crates drift past from a seeded schedule`, then `test(game): salvage-drift, a crate appears ahead and is gone astern`.

---

### Task 3: A hand at the rail takes a floater

**Files:**
- Modify: `Net/Messages.cs`, `Net/PropSync.cs` (:281-302), `Net/FloaterSync.cs`, `Game/Carry.cs` (:54-64, :229-238), `Game/Copy.cs`, `Game/Boot.cs`, `Game/Scenarios/SalvageScenarios.cs`, `tools/unity.ps1`

**Interfaces:**
- Consumes: `SalvageCrew.HostSpawnAt`, `SalvageCrew.All` (Task 2); `PropSync.InReach` and the body of `HostOnGrab`; `FloaterSync.SetMode`; `NibblerCrew.IsNibblerId`.
- Produces:
  ```csharp
  // Net/Messages.cs. Client to host: take this floating prop into my hands.
  public struct FloaterGrabMsg : IBroadcast { public int Prop; }

  // Net/PropSync.cs. Host: the grant half of HostOnGrab. False if p is held or not Free, or the player holds something.
  internal bool HostGive(NetProp p, int player);
  internal bool HostInReach(int player, Vector3 at);   // today's private InReach, made callable

  // Net/FloaterSync.cs
  public void RequestHandGrab(NetProp p);
  internal Func<NetProp, bool> HandCanTake;            // set by Boot; null means every floater

  // Game/Carry.cs
  public const float HandFloaterReachM = ReachM, HandFloaterConeDeg = HookConeDeg;
  public NetProp AimedHandFloater();                   // the floater nearest the crosshair inside both, or null

  // Game/Copy.cs
  // TODO(joel): placeholder
  public const string TakeFromSea = "Click: take it out of the water";
  ```

**What the code must do:**
- `HostOnGrab` is rewritten to call `HostGive` after its own checks, with no change in what it grants or refuses.
- `Carry.TryGrab`: when the ray finds no prop, and `AimedHandFloater()` is not null, call `Floaters.RequestHandGrab` and return true. Hands full or swimming: no request, as today.
- `AimedHandFloater` skips a floater for which `HandCanTake` says no. Boot sets `floaters.HandCanTake = p => !NibblerCrew.IsNibblerId(p.Id)`.
- Host, on `FloaterGrabMsg`: the prop is floating; `HandCanTake` allows it; the sender is not swimming; `HostInReach(sender, where it floats)`; the sender holds nothing. Then the prop leaves the sea where it floats (mode `Free`) and `HostGive` grants it. If `HostGive` says no, the prop goes back to floating where it was.
- `Carry.Prompt` order: the Use prompt, then `Copy.TakeFromSea` when `AimedHandFloater()` is not null and hands are empty, then the hook prompt.
- The reach starts at `Carry.ReachM` (3.2 m from the eye). By arithmetic that is about 2.3 m outside the hull's side for a player against the rail on a flat sea. The scenario decides: if 1.5 m is refused or 2.5 m is granted, change `HandFloaterReachM` alone and record the number and why.

**Scenario `salvage-hands` (pair), row** `@{ N = 'salvage-hands'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 150 } }`

Sea intensity 0, not under way (so nothing drifts). The player stands against the starboard rail amidships, looking at the crate. Crates are placed with `HostSpawnAt(true, out, -Dinghy.HalfLength)`.

| Key | Passes when | Break that must fail it |
|---|---|---|
| `handTakesNearCrate` | crate 1.5 m out; after left mouse the host holds it, mode `Free` | host handler returns at once |
| `handRefusedAt2p5M` | crate 2.5 m out; not held after 1 s; `AimedHandFloater()` null | reach 6 m |
| `handReachOutM` | farthest distance out that is granted, stepping 0.1 m: 1.5 to 2.4 | reach 6 m |
| `promptSaysTake` | `carry.Prompt == Copy.TakeFromSea` at 1.5 m with empty hands | prompt order reversed |
| `handTakesFloatingTape` | a tape roll put in the sea 1 m out is taken | allow salvage ids only |
| `handRefusedNibbler` | a Nibbler floating 1 m out is not taken | `HandCanTake` left null |
| `handRefusedWhenFull` | holding a bung: no request, crate still floating | drop the held check in `TryGrab` |
| `joinerHandTakesCrate` | the joiner at the rail takes a crate; the host sees `Holder == joiner` | host uses `LocalId` for the grant |
| `hostRefusesFarRequest` | the joiner sends `FloaterGrabMsg` for a crate 10 m out; not granted after 1 s | no `HostInReach` |
| `hostRefusesSwimmer` | the joiner, swimming, sends `FloaterGrabMsg` for a crate 1 m away; not granted | no swimming check |
| `refusedCrateStillFloats` | after each refusal above the crate is mode `Floating` | leave it `Free` on refusal |
| `twoHandsOneCrate` | host and joiner ask for the same crate in the same frame, five times: one holds it, the other holds nothing, and it is never left `Free` in the sea | grant without the `Floating` check |

- [ ] **Step 1: Write the scenario and the row.** Build and run `pwsh tools/unity.ps1 pair salvage-hands -TimeoutSec 150`. Expected: FAIL.
- [ ] **Step 2: Write `FloaterGrabMsg`, `HostGive`, `HostInReach`, the host handler, `AimedHandFloater`, the `TryGrab` fallback, the prompt and the Boot line.**
- [ ] **Step 3: Run it** with art and with `-Greybox`. Expected: `OK: pair salvage-hands` both times.
- [ ] **Step 4: Show each key failing under its break.**
- [ ] **Step 5: Run what this could have disturbed.** `pwsh tools/unity.ps1 all -Only net-carry,net-contend,net-bad-input,overboard,carry-fling,fixes,nibbler`. Expected: all pass.
- [ ] **Step 6: Commit:** `feat(game): a hand at the rail takes a floating prop`, then `test(game): salvage-hands`.

---

### Task 4: The gadget slot and the harpoon on deck

**Files:**
- Create: `Sim/GadgetKind.cs`, `Net/GadgetSync.cs`, a `GadgetItem` component beside `ToolItem`
- Modify: `Net/PropSync.cs` (:10, :12-22, `Register`), `Net/FloaterSync.cs` (:224, the clamp), `Net/Messages.cs`, `Game/DinghyBuilder.cs` (:61-81, `MakeLoose`), `Game/NibblerCrew.cs:157`, `Game/Carry.cs`, `Game/Copy.cs` (and `ControlsHint`, :15-18), `Game/Boot.cs` (`BuildNet` :136-150, `BuildPlayer` :162-182), `Editor/BuildTools.cs`, `Game/Scenarios/SalvageScenarios.cs`, `tools/unity.ps1`

**Interfaces:**
- Consumes: `PropSync.HostGive` (Task 3); `PropSync.HeldBy(int)`, `HostTakeFromHolder(NetProp)`, `SetKinematic`, `ScenePropsReset`; `FloaterSync.SetMode`; `PlayerSync.AvatarOf(int)`; `NetSession.PlayerLeft`.
- Produces:
  ```csharp
  // Sim/GadgetKind.cs
  public enum GadgetKind : byte { None, Harpoon }

  // beside ToolItem
  public sealed class GadgetItem : MonoBehaviour { public GadgetKind Kind; }

  // Net/PropSync.cs
  public enum PropMode : byte { Free, Floating, Hooking, Jammed, Stowed }
  // NetProp: set in Register from the object's GadgetItem, like Tool and Bucket
  public GadgetItem Gadget;

  // Net/Messages.cs
  public struct GadgetRequestMsg : IBroadcast { public bool Stow; }            // client to host
  public struct GadgetStateMsg : IBroadcast { public int[] Players; public int[] Props; }   // host to all, reliable

  // Net/GadgetSync.cs, on the Net object, added after PlayerSync
  public sealed class GadgetSync : MonoBehaviour
  {
      public static GadgetSync Instance { get; private set; }
      public GadgetKind Of(int player);
      public GadgetKind Local { get; }
      public NetProp PropOf(int player);        // the stowed prop, or null
      public event Action<int, GadgetKind> Changed;
      public void RequestStow();                // this window's player: stow what I hold
      public void RequestTakeOut();             // this window's player: take my gadget into my hands
  }

  // Game/DinghyBuilder.cs
  public const int HarpoonIndex = 14;           // the 15th loose prop, appended

  // Game/Carry.cs
  public const KeyCode GadgetKey = KeyCode.G;
  internal GadgetSync Gadgets;
  public void ToggleGadget();                   // stow when holding a gadget with an empty slot; take out with empty hands

  // Game/Copy.cs, each with TODO(joel): placeholder
  public static string StowIt(string key) => key + ": stow the harpoon";
  public static string GadgetStowed(string key) => "Harpoon stowed. " + key + ": take it out";
  ```

**What the code must do:**
- `DinghyBuilder.LooseProps` gains one last entry: name `Harpoon`, a cube pole lying flat like the plank's row (about 0.07 by 0.07 by 1.3 m, 2 kg), material `Mats/Harpoon`, no model, with a `GadgetItem` of kind `Harpoon`, and one small child primitive without a collider at one end as the point. It draws the same with art and in grey box. Its place on the deck is the implementer's: clear of every other prop's spawn and of every spot a scenario stands a player or teleports to. `props.Rebuild` already covers ids below `LooseCount`.
- `NibblerCrew.cs:157` gains `&& p.Gadget == null`.
- Host, stow request: the sender holds a prop with a `GadgetItem`, and has nothing stowed. Then `HostTakeFromHolder`, mode `Stowed`, kinematic, and the state goes to all.
- Host, take-out request: the sender has a gadget stowed, holds nothing and is not swimming. Then mode `Free` and `HostGive`. If `HostGive` says no, it stays stowed.
- A `Stowed` prop has `Holder == -1`, no collider, and is skipped by the sea like any prop that is not `Free`. `FloaterSync.ClientOnState` clamps the mode to `Stowed`, not `Jammed`.
- Every window, each `LateUpdate`: a stowed prop is placed on its owner's back (`PlayerSync.AvatarOf`), about 0.25 m behind the middle of the back in world metres, the same with art and in grey box. On the owner's own window its renderers are off while stowed.
- Host, `PlayerLeft`: a prop stowed by that player becomes `Free` and not kinematic where it is, and the state goes to all. It reads the prop's own position, not the player's last state (which may already be gone).
- Every window, `ScenePropsReset` and `SessionEnded`: all slots empty. (`FloaterSync` already sets every prop `Free` on reset, and loose prop 14 goes back to its spawn.)
- `Carry.Update` reads `GadgetKey` beside the mouse buttons and calls `ToggleGadget`. Prompt order: Use prompt; `StowIt` when holding a gadget with an empty slot; `TakeFromSea`; the hook prompt; `GadgetStowed` when nothing else applies and a gadget is stowed.
- `Copy.ControlsHint` gains the gadget key.

**Scenario `salvage-gadget` (pair), row** `@{ N = 'salvage-gadget'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 200 } }`

| Key | Passes when | Break that must fail it |
|---|---|---|
| `harpoonOnDeckAtStart` | prop 14 is `Free`, in the hull's outline, on both windows; all slots empty | leave the entry out of `LooseProps` |
| `stowed` | host grabs it, `ToggleGadget()`: `Gadgets.Local == Harpoon`, mode `Stowed`, `Holder == -1`, hands empty | host handler returns at once |
| `stowedShowsOnJoiner` | joiner: `Of(host) == Harpoon` | state not sent |
| `harpoonFromBackM` | joiner: the prop is 0 to 0.6 m from the point behind the host's back, sampled for 3 s while the host walks | place it once, not every frame |
| `canGrabWhileStowed` | host grabs a tape roll with the harpoon stowed | keep `Holder` set while stowed |
| `takeOutRefusedWhenFull` | holding the tape roll, `ToggleGadget()`: still stowed | drop the held check on the host |
| `takenOut` | empty hands, `ToggleGadget()`: host holds prop 14, slot empty on both | never clear the slot |
| `stowRefusedForATapeRoll` | holding a tape roll, `RequestStow()`: slot stays empty | drop the `GadgetItem` check |
| `stowRefusedWithoutHolding` | joiner sends `GadgetRequestMsg { Stow = true }` holding nothing: slot empty | drop the held check |
| `harpoonJamsAndComesOut` | holding it at a leaking hole, `PressUse()`: mode `Jammed`; pulled out, it is `Free` | give it a `ToolItem` |
| `stowedSurvivesOverboard` | host stows, goes into the sea, climbs back: still `Local == Harpoon` | clear the slot on `WentOverboard` |
| `threeHidingProps` | the props a Nibbler may hide beside number 3, as before | remove the `Gadget == null` condition |
| `resetReturnsHarpoon` | stowed; `sim.HostReset(); props.HostResetScene()`: slots empty on both, prop 14 `Free` within 0.3 m of its spawn | no `ScenePropsReset` handler |
| `harpoonBackAfterLossAstern` | thrown overboard under way and left 10 s (25 m astern, still registered); after the reset it is at its spawn | register it by id so it does not respawn |
| `leaverDropsHarpoon` | joiner stows and leaves; host: prop 14 `Free`, in the hull's outline, slot gone, within 2 s | no `PlayerLeft` handler |
| `slotsClearedAtSessionEnd` | host stows, ends the session: `Gadgets.Local == None`, no exception in the log | no `SessionEnded` handler |

- [ ] **Step 1: Write the scenario and the row.** Build and run `pwsh tools/unity.ps1 pair salvage-gadget -TimeoutSec 200`. Expected: FAIL.
- [ ] **Step 2: Write `GadgetKind`, `GadgetItem`, `PropMode.Stowed`, the two messages, `GadgetSync`, the harpoon entry and its material, the Nibbler condition, `Carry.ToggleGadget`, the key, the prompts and the Boot wiring.** One `setup` for the material; check out the nine `.mat` files.
- [ ] **Step 3: Run it** with art and with `-Greybox`. Expected: `OK: pair salvage-gadget` both times.
- [ ] **Step 4: Show each key failing under its break.**
- [ ] **Step 5: Run everything that counts props or resets them.** `pwsh tools/unity.ps1 test`, then `pwsh tools/unity.ps1 all -Only net-carry,net-contend,fixes,fix-abandon,bail,bail-bad-input,bail-reset,nibbler,nibbler-loop,nibbler-two,full-run,session-end-clean,art-slice`. Expected: all pass. A row that fails because it assumed 14 loose props is fixed in the scenario only if the assumption was about the count; say so in the report.
- [ ] **Step 6: Commit:** `feat(game): a gadget slot for each player and a loaner harpoon on deck`, then `test(game): salvage-gadget`.

---

### Task 5: Only the harpoon hooks a crate

**Files:**
- Modify: `Net/FloaterSync.cs` (`HostOnHook`, :146-161), `Game/Carry.cs` (`AimedFloater` :203-217, `TryHook` :77-84, `Update` :234), `Game/Copy.cs`, `Game/Boot.cs`, `Game/Scenarios/SalvageScenarios.cs`, `tools/unity.ps1`

**Interfaces:**
- Consumes: `SalvageCrew.IsSalvageId`, `HostSpawnAt` (Task 2); `GadgetSync.Of`, `Local` (Task 4); `FloaterSync.RequestHandGrab` (Task 3).
- Produces:
  ```csharp
  // Net/FloaterSync.cs. Host: may this player hook this floater? Null means yes.
  internal Func<int, NetProp, bool> HookAllowed;
  // Game/Carry.cs
  public bool AimedCrateNeedsHarpoon { get; }   // a salvage crate is the only floater aimed at, and no harpoon is stowed
  // Game/Copy.cs
  // TODO(joel): placeholder
  public const string NeedsHarpoon = "Needs the harpoon";
  ```

**What the code must do:**
- Boot: `floaters.HookAllowed = (player, p) => !SalvageCrew.IsSalvageId(p.Id) || gadgets.Of(player) == GadgetKind.Harpoon;`. `HostOnHook` returns when it says no.
- `Carry.AimedFloater`: with the harpoon stowed, exactly as today. Without it, salvage crates are left out, so the crew's own gear wins the aim.
- `Carry.Prompt`: where today's hook prompt would show, `Copy.NeedsHarpoon` shows instead when `AimedCrateNeedsHarpoon`.
- Range, cone, flight time, landing spot and the empty-hands rule are untouched.

**Scenario `salvage-harpoon` (pair), row** `@{ N = 'salvage-harpoon'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 200 } }`

Sea intensity 0, not under way.

| Key | Passes when | Break that must fail it |
|---|---|---|
| `hookBringsFarCrate` | harpoon stowed, crate 8 m out: E, and within 2 s it is `Free` inside the hull's outline | `HookAllowed` always false |
| `needsHarpoonPrompt` | no harpoon, crate alone in the aim: `Prompt == Copy.NeedsHarpoon`, `TryHook()` false | leave crates in the aim |
| `hostRefusesCrateWithoutHarpoon` | `Floaters.RequestHook(crate)` sent straight: still floating after 1.5 s | `HookAllowed` left null |
| `hookStillTakesOwnGear` | no harpoon stowed; a tape roll floating 6 m out is hooked aboard, and so is the harpoon itself after it is thrown overboard | refuse every hook without the harpoon |
| `ownGearWinsTheAim` | no harpoon; a tape roll and a crate both inside the cone, the crate nearer the crosshair: the tape roll comes aboard; `Prompt == Copy.HookAboard` | nearest wins |
| `withHarpoonNearestWins` | the same two, harpoon stowed: the crate comes aboard | always leave crates out |
| `hookRefusedWithFullHands` | harpoon stowed, holding a bung: `TryHook()` false | drop the held check |
| `joinerHooksWithHarpoon` | the joiner stows and hooks a crate 8 m out; the host sees it `Free` within 2 m of the joiner | host checks `LocalId`'s gadget |
| `oneCrateOneOutcome` | five times: the host hooks a crate 1.5 m off the joiner's rail in the frame the joiner's hand asks for it. Each time, at rest, it is either held by the joiner or `Free` on deck; no sampled frame has mode `Hooking` with `Holder != -1`; `SalvageCrew.All.Count` never changes | the hand path skips the `Floating` check |

- [ ] **Step 1: Write the scenario and the row.** Build and run. Expected: FAIL.
- [ ] **Step 2: Write `HookAllowed`, the aim rule, `AimedCrateNeedsHarpoon`, the prompt and the Boot line.**
- [ ] **Step 3: Run it** with art and with `-Greybox`. Expected: `OK: pair salvage-harpoon` both times.
- [ ] **Step 4: Show each key failing under its break.**
- [ ] **Step 5: Run the rows that hook.** `pwsh tools/unity.ps1 all -Only overboard,net-bad-input,nibbler,nibbler-loop,full-run`. Expected: all pass.
- [ ] **Step 6: Commit:** `feat(game): a salvage crate needs the harpoon to be hooked`, then `test(game): salvage-harpoon`.

---

### Task 6: The pay and the count

**Files:**
- Modify: `Game/SalvageCrew.cs`, `Net/Messages.cs` (:131-136), `Game/RunFlow.cs` (:87-93, :349-363), `Game/PayoutScreen.cs` (:55-62), `Game/VoyageHud.cs` (:181-189), `Game/Copy.cs` (:147), `Game/Boot.cs` (:244-251), `Game/Scenarios/SalvageScenarios.cs`, `tools/unity.ps1`

**Interfaces:**
- Consumes: `Payout.Pay(fee, r, sunk, crates, bonusPerCrate)`, `SalvageRules.CrateBonus` (Task 1); `SalvageCrew.All`, `HostSpawnAt` (Task 2); hand and hook (Tasks 3, 5).
- Produces:
  ```csharp
  // Game/SalvageCrew.cs. Any window: salvage crates that are Free (loose or held) and inside Dinghy.InFootprint.
  public int AboardCount();
  // Net/Messages.cs, PayoutMsg gains:
  public int Crates, CrateBonus;                // Pay includes Crates * CrateBonus
  // Game/RunFlow.cs
  internal SalvageCrew Salvage;
  // Game/Copy.cs, each with TODO(joel): placeholder
  public static string CratesLine(int crates, int bonus) => "Crates salvaged: " + crates + " x " + bonus + " = " + crates * bonus;
  public static string CrewLine(int players, int nibblers, int crates) => "Crew: " + players + "   Nibblers aboard: " + nibblers + "   Crates aboard: " + crates;
  ```

**What the code must do:**
- `RunFlow.HostPayout`: count once with `Salvage.AboardCount()` (0 when `Salvage` is null), pay with the five-argument `Pay`, and send `Crates` and `CrateBonus`.
- `PayoutScreen.Build`: when not sunk, `Copy.CratesLine(m.Crates, m.CrateBonus)` goes after the fee line and before the pay line, and `Numbers` gains `m.Crates` and `m.Crates * m.CrateBonus` before the pay. When sunk, no crates line.
- `VoyageHud`: the top line uses the three-argument `CrewLine` with `Salvage.AboardCount()`. The whole line must be readable inside the panel; if it is not, give it its own row and grow the panel, and record that.
- The two-argument `CrewLine` is removed; every caller moves to the new one.
- A crate held by a swimmer cannot happen: going overboard drops what is held (`Carry.cs:49`). The scenario proves that, and `AboardCount` needs no rule for it.

**Scenario `salvage-pay` (pair, through the real run as `full-run` is: `runFlow: true`, `RunFlow.FastVoyage = true`), row** `@{ N = 'salvage-pay'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 240 } }`

First voyage: crate A hooked aboard and left loose; crate B held by the host on deck; crate C left in the sea; crate D taken aboard and jammed into a leaking hole; crate E hooked just before the count is read. Second voyage: two crates on deck, then the hull is holed until it sinks, as `full-run` does.

| Key | Passes when | Break that must fail it |
|---|---|---|
| `jammedCrateNotAboard` | with D jammed, `AboardCount() == 2` on the host | count every salvage crate |
| `pulledOutCrateAboard` | D pulled out and set down: 3 | count only `Holder == -1` and never recount |
| `heldCrateAboard` | B in the host's hands on deck is one of the 3 | require `Holder == -1` |
| `overboardDropsTheCrate` | the host walks off the deck holding B: `Holder == -1`, B floating, count 2 | take out the drop on going overboard (`Carry.cs:49`) |
| `hookingCrateNotAboard` | E in flight (mode `Hooking`): the count read in that frame does not include it | count `Hooking` |
| `hudCountAgreesAtRest` | 1 s after the last change the joiner's `AboardCount()` equals the host's, and `hud` shows `Copy.CrewLine(2, n, count)` on both | hard-code 0 on the joiner |
| `payoutCrates`, `payoutCrateBonus` | at arrival the message carries the host's count and 40 | send 0 |
| `payIncludesCrates` | `Pay == 500 * ConditionPct / 100 + Crates * 40`; `Purse` grew by `Pay` | old `Pay` |
| `payoutLineShown` | `payout.Lines` has `Copy.CratesLine(Crates, 40)` directly after the fee line | put it after the pay line |
| `payoutNumbersIdentical` | the joiner's `Numbers` equal the host's, as in `full-run` | leave the crates out of `Numbers` on one side |
| `sailAgainClearsSalvage` | after `HostSailAgain()`: `All.Count == 0` on both, slots empty, prop 14 at its spawn | remove on `SessionEnded` only |
| `sunkPaysNothingWithCrates` | second voyage: `Sunk`, `Pay == 0`, purse unchanged, no crates line in `payout.Lines` | add the bonus after the sunk test |

- [ ] **Step 1: Write the scenario and the row.** Build and run `pwsh tools/unity.ps1 pair salvage-pay -TimeoutSec 240`. Expected: FAIL.
- [ ] **Step 2: Write `AboardCount`, the two message fields, the `HostPayout` change, the pay screen line, the HUD count, the words and the Boot wiring.**
- [ ] **Step 3: Run it** with art and with `-Greybox`. Expected: `OK: pair salvage-pay` both times.
- [ ] **Step 4: Show each key failing under its break.**
- [ ] **Step 5: Run the rows that read the pay or the top line.** `pwsh tools/unity.ps1 test`, then `pwsh tools/unity.ps1 all -Only full-run,session-end-clean,menu-look,nibbler`. Expected: all pass; `full-run`'s `purseAfter` is unchanged because that row asks for no crates.
- [ ] **Step 6: Commit:** `feat(game): crates on deck at arrival add a flat bonus to the pay`, then `test(game): salvage-pay`.

---

### Task 7: Pictures, the full run both ways, and the notes for Joel

**Files:**
- Create: `docs/art/review/crate-salvage/*.png`, `docs/superpowers/plans/2026-11-27-crate-salvage-rulings.md`
- Modify: `Game/Scenarios/SalvageScenarios.cs` or `ArtScenarios.cs`, `tools/unity.ps1`, `CLAUDE.md`

**Interfaces:**
- Consumes: everything above; the picture and pixel helpers the art scenarios use (`Game/Scenarios/ArtScenarios.cs`, `PixelProbe.cs`).
- Produces: scenario `art-salvage` (selftest), in `$AllScenarios` twice as `art-slice` is: `@{ N = 'art-salvage'; M = 'selftest'; A = @{ TimeoutSec = 150 } }` and the same with `ExtraArgs = '-greybox'; L = 'art-salvage -greybox'`.

**Scenario `art-salvage`** takes pictures from the eye of a player on deck, sea intensity as at cast-off, and reports:

| Key | Passes when | Break that must fail it |
|---|---|---|
| `crateShowsAt30MPixels` | the number of pixels that differ between the frame with a near crate 30 m ahead and the same frame without it. Reported for near and far lane. Lower bound 1 | hide the crate's renderer |
| `salvageUnlikeCargoColour` | the drawn colour of a salvage crate and of a cargo crate, side by side on deck, differ by at least 0.25 in RGB distance | give it the cargo crate's material |
| `topLineFitsPanel` | the measured width of `Copy.CrewLine(4, 3, 12)` in the HUD's style is at most the panel's inner width, or the line has its own row. Both widths are reported | set the panel 200 wide |

Pictures, each with art and in grey box, LAN address patched or cropped: a near crate and a far crate at 30 m, at 15 m and alongside; the deck with the harpoon lying on it; a sailor seen from behind with the harpoon stowed (taken on the joiner's window in a `pair salvage-gadget` run with a picture flag, since a player's own sailor is hidden); the pay screen with the crates line; the top line with the count.

- [ ] **Step 1: Write `art-salvage` and its two rows; add the picture capture.** Run `pwsh tools/unity.ps1 selftest art-salvage -TimeoutSec 150`, then with `-Greybox`. Expected: `OK` both times; show each of the three keys failing under its break.
- [ ] **Step 2: Look at every picture and describe what is in it.** If a crate cannot be picked out at 30 m, say so plainly in the rulings document with the picture; do not add a marker, a flag or a glow.
- [ ] **Step 3: The full run, both ways.** `pwsh tools/unity.ps1 test`, `pwsh tools/unity.ps1 build`, `pwsh tools/unity.ps1 all`, `pwsh tools/unity.ps1 all -Greybox`. Expected: every row passes both times, and the test count is 105.
- [ ] **Step 4: Write `docs/superpowers/plans/2026-11-27-crate-salvage-rulings.md`** in plain English for a reader who was not there: what was built; a "look at these first" list (the pictures, the stand-in bonus, the stand-in words, the stow key, the hand reach that was measured, the harpoon's place on deck, the crate's colour); every decision an implementer or the controller made, each with what it costs if wrong; the five playtest questions from the design's section 13; and what no check covers (a person playing, whether the crates are fun, whether ten a voyage is right, any PC but this one).
- [ ] **Step 5: Update `CLAUDE.md`:** one bullet under "This project" for the crate salvage build (branch, not merged, not played, where the design and the decisions are), and the new counts of scenario rows and EditMode tests. No rule changes.
- [ ] **Step 6: Commit:** `test(game): art-salvage, pictures of the crates and the harpoon`, then `docs: crate salvage first build, pictures, decisions and notes`.
