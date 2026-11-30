# Hurt and the Barrels (threats, stage 2): Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Players have five points of health that the arm and the Nibblers take and the barrels give back; at none a player is out cold for ten seconds (or until a crew member brings them round); a swig heals two and raises a wobble everyone can see; a Nibbler thrown in the sea, jammed in a hole or held too long comes back with a bite.

**Architecture:** Every number lives in pure code in `Shipfaced.Sim`: two new rule files with their small state classes (`VitalsRules` with `Vitals`, `WobbleRules` with `Wobble`), one for what E is aimed at (`UseRules`), and the lunge's numbers in the existing `NibblerBrain`. The host owns each player's health, out-cold state and wobble level and each barrel's swigs in one new component on the Net object (`CrewVitals`), and tells every window when one changes (`VitalsMsg`, `BarrelsMsg`, `SwiggedMsg`); a swig and a bring-round are requests the host checks from its own records. What a player's own window does with that state (cannot move, the view lies down, the view sways, the edge flashes red) is local and cosmetic, as the knock-back's cue is. The Nibbler's lunge is two new phases in its host brain, sent in the existing state message. Under `-autotest` nothing hurts and no Nibbler bites until a check turns it on, as the arm's plan is off until a check turns it on.

**Tech Stack:** Unity 6000.3.21f1 (URP Forward+), C#, FishNet broadcasts through `Net/NetSession.cs`, PowerShell 7 tooling (`tools/unity.ps1`).

**Spec:** `docs/superpowers/specs/2026-11-29-threats-health-drinking-design.md` (approved by Joel 2026-11-29), **stage 2** (its section 6): 5.2 (all but the last bullet, built in stage 1), 5.3, 5.4, the bites column of 5.6, the E row of 5.7, and "the slam and the sweep take health" from 5.5. Stage 1 as built: `docs/superpowers/plans/2026-11-29-fists-and-the-arm-rulings.md`. This plan: `docs/superpowers/plans/2026-11-30-hurt-and-the-barrels.md`. Joel's go-ahead for stage 2: "start stage 2" (2026-11-30). He kept stage 1 as it is and has given no yes or no on its 35 decisions; this plan builds on them as they stand.

## Global Constraints

- Branch `feature/hurt-and-barrels` (checked out; cut from `feature/threats-health-drinking` at `fbabc60`, so stage 1 stays as Joel kept it). One concern per commit. Never push, never amend. No other branch and no `game/Builds/shipfaced-m1-*` is touched.
- **Not in stage 2, and not to be built:** the seagull or any death; health or drinking in the tavern (bottles, mugs, whacking: the tavern's own stage 2); a punch that moves or hurts a crew member; anything one crew member does that hurts, stuns or stops another; hit-stop; a wider sweep or a protected tip (stage 1's note 26 offered them; the design does not ask); a new creature; a new model, a bought or downloaded sound; a name for the drink; any change to the pay, to the 300 s voyage, to the arm's plan, points or timings, to the punch's reach, cone or gap, to the Nibbler's rests, wind-up, struggle time or counts.
- **Does not change:** grab, drop, throw, jam, fix, bail, the hooks, the harpoon, and what E does when no barrel and no out-cold sailor is in reach and in view. A press of E with a hole nearest the middle of the view does exactly what it did (`Carry.PressUseOnSite` and `PressUseWithBucket` keep their bodies).
- Assemblies: `Shipfaced.Sim` is pure (UnityEngine math types only; no MonoBehaviour, `Time`, `UnityEngine.Random`). `Shipfaced.Net` references Sim, names no Game type, and has no InternalsVisibleTo: whatever Game calls or sets in Net is `public`. `Shipfaced.Game` references both. Rule tests are EditMode NUnit in `Shipfaced.Sim.Tests` (`Tests/EditMode/`), in the one-test-per-line style of `NibblerBrainTests.cs`; there are 143 today and this plan ends with 176.
- Every number from the design is a named constant in a `Sim/` file and nowhere else. Unit tests assert the design's literal numbers, never a constant against itself. The design's values, verbatim: 5 points of health, full at every cast-off, never back by itself; a bite 1, a struggle bite 1, the sweep 1, under the slam 2; out cold 10 seconds, then awake with 2; brought round by E held 2 seconds within 2 m, awake with 2; nothing hurts an out-cold player or one in the 3 seconds after waking; into the sea while out cold: awake at once, swimming, with 1; a swig gives 2, up to 5, and raises the wobble by 1; 4 swigs a barrel, 3 barrels, 12 a voyage whatever the crew, full again at cast-off; E on a barrel within 2 m with empty hands; the wobble is 0 to 5, falls by 1 every 30 seconds, is 0 at every cast-off, and waking does not clear it; the comfort setting has full, reduced and off, default full; the lunge runs at 3 m/s, stops within about a metre, growls 1 second, misses beyond 1.5 m and then lies dazed 1 second, gives up after 4 seconds, and every outcome ends in the short rest (4 to 8 s); of its own accord 1 rest in 5 on voyage four and 1 in 3 from voyage five, never on voyages one to three.
- The host decides everything except what a punch landed on. Each window owns its own player's movement. Other players have no collider. A crew member can never hurt, stun, move or stop another at sea.
- **The wobble is a joke, not a handicap (Joel's words).** It never blocks or delays a key and never changes what a punch, a throw, a grab or a repair takes: `PlayerController.Eye` and `LookDirection` are not touched by it. The view rolls and bobs; it does not turn.
- **Nothing about health ends a voyage, changes the pay, or follows a player to the next voyage.** Only sinking loses a voyage. In the tavern and at the dock there is no health: nothing is shown and nothing can change it.
- **(plan's ruling) Under `-autotest` nothing hurts and no Nibbler bites until a check turns it on:** `CrewVitals.Hurting` and `NibblerCrew.Biting` are false in an `-autotest` run until a scenario sets them (and it puts them back), exactly as `ArmCrew.Auto` and `SalvageCrew.Auto` are. The 50 existing rows were written for players who cannot be hurt and Nibblers that do not lunge; they keep testing what they tested. With both off the game behaves as stage 1 did, to the frame: no new random number is drawn, no new phase is entered, no health is lost. A real launch has both on.
- Scenario checks: 50 rows today in `$AllScenarios` (`tools/unity.ps1:53-104`); this plan ends with 57. A new key counts only after it has been shown failing under the break its table names, with the failing value in the report. "None needed" marks a measurement or behaviour that already existed: its value is reported and the notes for Joel list it as never shown failing. Waits on anything the game counts in its own time (a rest, an out-cold count, a wobble's decay, a growl) use `AutoTest.UntilGameTime`, not `Until`. Anything that draws is run with art and with `-Greybox`.
- An existing scenario's assertion may change only where a task names it, with old and new values in the task's report. Anything else that fails is a finding to report, not to patch.
- Sounds are made in code in `Game/CodeSounds.cs`, as stage 1's are, and built by `CodeSounds.Warm()` at scene start (`ClipCount` goes up with each clip added). No audio file, no model, nothing generated, bought, taken in or registered; no Blender run; `tools/art.ps1 approve` is never run. Looks are primitives and instances of materials the build already has (as `Nibbler.AlarmMaterial` is), so no `setup` run is needed; if one is run, `git checkout` every `.mat` under `Resources/Mats` the task did not create.
- On-screen words go in `Game/Copy.cs` exactly as a task gives them, each a placeholder with a `// TODO(joel):` line. The drink is never named: no word for what is in the barrel. No date, no amount.
- Per-frame code: no allocation, no `GetComponent` in `Update`, `FixedUpdate` or `LateUpdate`. No module named Utils, Helpers, Common, Shared or Misc. Read `C:\PFS\library\INDEX.md` before writing a general-purpose helper and say what was found.
- New `.cs` files are committed with the `.meta` Unity made (never hand-written). Stage files by name. Never commit `AGENTS.md`. Never commit secrets.
- Only one Unity or player at a time. Every automated launch goes through `tools/unity.ps1` with `-autotest`. Automated runs never create a Steam lobby, open the overlay, send or accept an invite, or set rich presence. `build` after changing C# and before any scenario run.

## Review Focus

1. **A hurt for a player the host no longer has, or in the same instant as a wake.** A player leaves or goes over the side between the sweep's reach test and the hurt; a bite lands on the frame a player wakes. Expected: nothing happens, health never goes below 0 or above 5, no error. Tests: Task 2 `hurtForAGonePlayerDoesNothing`; Task 3 `noHurtInTheSafeSeconds`.
2. **Out cold when the voyage ends or the hull is reset.** Expected: the player is awake and can walk the moment the boat stops sailing; nobody arrives at the pay screen or the tavern lying down. Test: Task 3 `awakeWhenTheVoyageEnds`.
3. **A lunge whose target stops being one** (goes over the side, goes out cold, leaves the session) or was never there (everyone swimming or out cold). Expected: the lunge ends in the short rest; a swimmer and a sleeper are never bitten; the Nibbler is never left in the lunge. Tests: Task 7 `targetOverboardEndsTheLunge`, `noLungeAtASwimmerOrASleeper`; Task 8 `nobodyToLungeAtTakesTheShortRest`.
4. **A swig at a barrel whose state changed on the host a moment before** (just jammed into a hole, just gone over the side, its last swig taken by another window in the same instant). Expected: no health, no wobble, the hollow sound; a barrel never holds fewer than 0. Tests: Task 5 `lastSwigGoesToOne`, `jammedBarrelNoDrink`, `overboardBarrelNoDrink`.
5. **E with a hole, a barrel and an out-cold sailor all in reach.** Expected: the one nearest the middle of the view takes the press, and every old use of E still works when the hole is that one: a crate still jams, empty hands still pull a jam out and still help a fix on the hold, a bucket still scoops. Tests: Task 4 `holeStillWinsWhenNearestTheMiddle`, `fullHandsCanRevive`; Task 5 `swigBesideALeakingHole`; and the E rows named in Task 4, Step 5.

Already exercised, so not in the five: a vitals message with a value out of range (Task 2, `badVitalsIsClamped`); requests sent straight to the host past the window's own checks (Task 3, three `hostRefusesAnOutCold...` keys; Task 4, `hostRefusesAFarRevive`; Task 5, four `hostRefuses...` keys); the whole crew out cold at once (Task 3, `wholeCrewOutColdWakes`); the comfort setting on off (Task 6).

## File Structure

Paths like `Game/X.cs` are under `game/Assets/Shipfaced/`.

| File | Responsibility |
|---|---|
| `Sim/VitalsRules.cs` (new) | Health's numbers; `Vitals`: one player's health, out-cold count and safe seconds |
| `Sim/WobbleRules.cs` (new) | The barrels' and the wobble's numbers; `Wobble`: one player's level and its decay; how strong each effect is at a level and a comfort position |
| `Sim/UseRules.cs` (new) | What E is aimed at: in reach and in view, and the one nearest the middle |
| `Sim/NibblerBrain.cs` | The lunge's numbers, the two new phases, the chance of a lunge by voyage, the nearest player |
| `Tests/EditMode/VitalsTests.cs`, `WobbleRulesTests.cs`, `UseRulesTests.cs`, `VoyageTableTests.cs` (new), `NibblerBrainTests.cs` | Unit tests from the design's numbers |
| `Net/Messages.cs` | `VitalsMsg`, `ReviveHoldMsg`, `SwigRequestMsg`, `SwiggedMsg`, `BarrelsMsg`; `NibblerStateMsg` gains two fields |
| `Net/PropSync.cs` | The host can empty one player's hands |
| `Net/FixSync.cs` | A hook for "may this player act", and an event when a player pulls a jam out |
| `Game/CrewVitals.cs` (new) | Every window's health, out-cold state, wobble level and barrel swigs; the host's hurts, counts, swigs and bring-rounds |
| `Game/VitalsView.cs` (new) | This window's own player: cannot act and the view lies down while out cold, the red flash, the out-cold line; every sailor lying or swaying; the sounds |
| `Game/WobbleView.cs` (new) | This window's own wobble: the view's roll and bob, the walk's drift, the hiccup |
| `Game/PlayerController.cs`, `Game/CameraRig.cs`, `Game/Carry.cs`, `Game/Fists.cs` | Out cold: no moving or acting. The camera lying down, rolling and bobbing. E's new aim. The punch's out-cold refusal |
| `Game/Sailors.cs` | A sailor lying flat; a sailor swaying |
| `Game/Nibbler.cs`, `Game/NibblerCrew.cs` | The lunge, the growl, the snap; anger; the bites; the state message |
| `Game/ArmCrew.cs` | The slam takes 2 and the sweep 1 (the two stage 1 comments) |
| `Game/VoyageHud.cs`, `Game/MenuScreen.cs`, `Game/GameSettings.cs`, `Game/Copy.cs`, `Game/CodeSounds.cs` | The pips; the comfort setting; the words; six sounds |
| `Game/DinghyBuilder.cs`, `Game/Boot.cs`, `Game/RunFlow.cs` | Wiring; everyone full and the barrels full at cast-off |
| `Game/Scenarios/VitalsScenarios.cs`, `VitalsScenarios.Revive.cs`, `BarrelScenarios.cs`, `BarrelScenarios.Wobble.cs`, `BiteScenarios.cs`, `BiteScenarios.Roads.cs` (new, `partial class FixScenarios`), `RunScenarios.cs`, `RunScenarios.ArmVoyage.cs` | New rows; named new keys in `full-run` and `arm-voyage` |
| `tools/unity.ps1` | Seven new rows in `$AllScenarios` |

Decisions this plan makes that the design leaves open or that depart from its words are marked **(plan's ruling)** or **(plan's choice)** where they bind; each goes to the notes for Joel with what it costs if wrong.

---

### Task 1: The rules, pure

**Files:**
- Create: `Sim/VitalsRules.cs`, `Sim/WobbleRules.cs`, `Sim/UseRules.cs`, `Tests/EditMode/VitalsTests.cs`, `WobbleRulesTests.cs`, `UseRulesTests.cs`, `VoyageTableTests.cs`
- Modify: `Sim/NibblerBrain.cs`, `Tests/EditMode/NibblerBrainTests.cs`

**Interfaces:**
- Consumes: `NibblerBrain.CountFor`; `ArmPlan.VisitsFor`.
- Produces:
  ```csharp
  // Sim/VitalsRules.cs
  public static class VitalsRules
  {
      public const int MaxHealth = 5;
      public const int BiteDamage = 1, StruggleBiteDamage = 1, SweepDamage = 1, SlamDamage = 2;
      public const float OutColdSeconds = 10f, SafeAfterWakeSeconds = 3f;
      public const int WakeHealth = 2, WakeInSeaHealth = 1;
      public const float ReviveHoldSeconds = 2f;
      public const float ReviveHoldTimeoutSeconds = 1f;   // (plan's choice) a hold with no request for this long has been let go, as FixSync.HoldTimeoutSeconds
  }
  // One player's health. The host keeps one for each player; nothing in it reads a clock.
  public sealed class Vitals
  {
      public int Health { get; private set; }              // starts at MaxHealth
      public bool OutCold { get; private set; }
      public float OutColdLeft { get; private set; }       // seconds until it wakes by itself; 0 when awake
      public float SafeLeft { get; private set; }          // seconds of the safe time after waking still to run
      public bool Hurtable { get; }                        // awake and SafeLeft <= 0
      public bool Hurt(int points, float outColdSeconds = VitalsRules.OutColdSeconds);
      public int Heal(int points);                         // the points it gave
      public bool Tick(float dt);                          // true on the step it woke by itself
      public bool Revive();                                // brought round
      public bool IntoSea();                               // went into the sea
      public void Reset();                                 // full, awake, not safe
  }

  // Sim/WobbleRules.cs
  public enum WobbleComfort : byte { Full, Reduced, Off }
  public static class WobbleRules
  {
      public const int MaxLevel = 5;
      public const float DecaySeconds = 30f;
      public const int SwigHeal = 2, SwigsPerBarrel = 4, Barrels = 3;
      public const float SwigGapSeconds = 0.8f, HostSwigGapSeconds = 0.6f;   // (plan's choice) "it takes under a second"; the host's has slack, as the punch's gap has
      // (plan's choice) how strong each effect is at level 1 with comfort full; each grows in step with the level.
      public const float RollDegPerLevel = 1f, RollHz = 0.5f;         // the drinker's view rolls about its own forward axis
      public const float BobMPerLevel = 0.006f, BobHz = 0.9f;         // and lifts and drops
      public const float DriftPerLevel = 0.04f, DriftHz = 0.35f;      // sideways speed as a fraction of the walking speed, while walking
      public const float HiccupBaseSeconds = 24f, HiccupJoltM = 0.03f, HiccupJoltSeconds = 0.15f;
      public const float SwayDegPerLevel = 2f, SwayHz = 0.5f;         // what the others see of the sailor
      public static float Scale(WobbleComfort comfort);               // 1, 0.5, 0
      public static float RollDeg(int level, WobbleComfort comfort, float t);
      public static float BobM(int level, WobbleComfort comfort, float t);
      public static float Drift(int level, WobbleComfort comfort, float t);
      public static float HiccupEvery(int level);                     // seconds between hiccups; +infinity at level 0
      public static float SwayDeg(int level, float t);                // comfort does not apply: others always see it
  }
  // One player's wobble level and the count toward its next fall.
  public sealed class Wobble
  {
      public int Level { get; private set; }
      public int Swig();                                              // the level after: one more, MaxLevel at most
      public bool Tick(float dt, float decaySeconds = WobbleRules.DecaySeconds);   // true on a step the level fell
      public void Clear();
  }

  // Sim/UseRules.cs
  public static class UseRules
  {
      public const float BarrelReachM = 2f, SailorReachM = 2f;
      public const float ConeDeg = 30f;        // (plan's choice) the cone the holes use (FixSync.ClientConeDeg)
      public const float HostReachM = 3f;      // (plan's choice) the host's check for a swig and a bring-round, as FixSync.HostReachM is to ClientReachM
      public static bool InView(Vector3 body, Vector3 eye, Vector3 look, Vector3 point, float reachM, float coneDeg);
      public static int NearestTheMiddle(Vector3 eye, Vector3 look, IReadOnlyList<Vector3> points);   // index of the least angle from the look, -1 for none
  }

  // Sim/NibblerBrain.cs
  public enum NibblerPhase : byte { Hiding, Walking, WindUp, Held, Overboard, Jammed, Lunging, Growling }
  // Lunging: running at a player. Growling: stopped by them, the tell before the snap.
  public const float LungeSpeed = 3f, LungeStopM = 1f, GrowlSeconds = 1f, BiteReachM = 1.5f, LungeGiveUpSeconds = 4f, MissDazeSeconds = 1f;
  public const int LungesFromVoyage = 4, LungeOneInOnFour = 5, LungeOneInLater = 3;
  public static int LungeOneIn(int voyage);                           // 0: never
  public static bool PicksPlayer(System.Random rng, int voyage);      // draws nothing when LungeOneIn(voyage) is 0
  public static bool BiteLands(float flatDistanceM);
  public static int NearestPlayer(Vector3 from, IReadOnlyList<Vector3> onDeck);   // by distance along the deck (x and z); -1 for none
  ```

**Decisions the signatures do not carry:**
- `Vitals.Hurt`: false, and nothing changes, when `points <= 0` or not `Hurtable`. Otherwise `Health` drops by `points`, never below 0, and at 0 it is `OutCold` with `OutColdLeft = outColdSeconds`. Returns true.
- `Vitals.Tick`: while out cold `OutColdLeft` counts down, and on the step it reaches 0 the player wakes with `WakeHealth` and `SafeLeft = SafeAfterWakeSeconds` (true). Awake, `SafeLeft` counts down to 0 (false). A wake and the start of the safe count happen in one step: the same `Tick` does not also count the safe time down.
- `Revive` and `IntoSea`: only when out cold (else false, nothing changes): awake with `WakeHealth` or `WakeInSeaHealth`, `OutColdLeft = 0`, `SafeLeft = SafeAfterWakeSeconds`.
- `Heal`: 0 when out cold or `points <= 0`; else `Health` rises to at most `MaxHealth` and the rise is returned.
- `Wobble`: the count toward a fall starts when the level leaves 0 and runs on; a swig does not restart it **(plan's choice)**. `Tick` at level 0 does nothing. A `dt` longer than one decay drops one level only (the host steps at 60 Hz).
- `RollDeg` is `RollDegPerLevel * level * Scale(comfort) * sin(2 pi RollHz t)`; `BobM` and `Drift` the same with their own two constants; `SwayDeg` is `SwayDegPerLevel * level * sin(2 pi SwayHz t)`. A level above `MaxLevel` counts as `MaxLevel`, below 0 as 0. `HiccupEvery(level)` is `HiccupBaseSeconds / level`.
- `InView`: `Vector3.Distance(body, point) <= reachM` (from the feet, as `Carry.AimedSite` measures a hole) and the angle between `look` and `point - eye` is at most `coneDeg`; false when the point is the eye.
- `NearestTheMiddle`: ties go to the lower index.
- `LungeOneIn`: 0 below voyage 4, 5 on voyage 4, 3 from voyage 5. `PicksPlayer`: `LungeOneIn(voyage)` of 0 returns false without touching `rng`; else `rng.Next(oneIn) == 0`. `BiteLands`: `flatDistanceM <= BiteReachM`.
- The six existing phase values keep their numbers; the two new ones follow `Jammed`.

- [ ] **Step 1: Write the failing tests** (33 tests; `const float Eps = 1e-4f` where a float is compared).

```csharp
// VitalsTests (12)
[Test] public void TheNumbers()
// MaxHealth 5; BiteDamage 1; StruggleBiteDamage 1; SweepDamage 1; SlamDamage 2; OutColdSeconds 10f; SafeAfterWakeSeconds 3f; WakeHealth 2;
// WakeInSeaHealth 1; ReviveHoldSeconds 2f
[Test] public void StartsFullAndAwake()              // new Vitals(): Health 5, OutCold false, Hurtable true, OutColdLeft 0, SafeLeft 0
[Test] public void AHurtTakesItsPoints()             // Hurt(1) true -> 4; Hurt(2) true -> 2; Hurt(0) false -> 2; Hurt(-3) false -> 2; OutCold false
[Test] public void AtNoneOutColdForTen()
// Hurt(2), Hurt(2), Hurt(1): Health 0, OutCold true, OutColdLeft 10 within Eps, Hurtable false.
// A fresh one: Hurt(2), Hurt(2), Hurt(2): Health 0 (never -1), OutCold true
[Test] public void NothingHurtsOutCold()             // out cold: Hurt(1) false, Health 0, OutColdLeft unchanged
[Test] public void WakesAfterTenWithTwo()
// out cold: Tick(9.9f) false, still OutCold; Tick(0.2f) true: OutCold false, Health 2, OutColdLeft 0, SafeLeft 3 within Eps
[Test] public void SafeForThreeAfterWaking()
// woken as above: Hurt(1) false; Tick(2.9f) false; Hurt(1) false; Tick(0.2f) false; Hurtable true; Hurt(1) true -> 1
[Test] public void BroughtRoundWakesWithTwo()
// out cold, Tick(3f): Revive() true: awake, Health 2, SafeLeft 3; Revive() again false; on a fresh one Revive() false and Health 5
[Test] public void IntoTheSeaWakesWithOne()
// out cold: IntoSea() true: awake, Health 1, SafeLeft 3; on a fresh one IntoSea() false, Health 5
[Test] public void HealGivesUpToFull()
// at 3: Heal(2) == 2 -> 5; at 4: Heal(2) == 1 -> 5; at 5: Heal(2) == 0; Heal(0) == 0; out cold: Heal(2) == 0 and Health 0
[Test] public void ResetIsFullAndAwake()             // out cold, then Reset(): Health 5, OutCold false, Hurtable true
[Test] public void AShorterOutColdForChecks()        // Hurt(5, 3f): OutColdLeft 3 within Eps; Tick(3.1f) true

// WobbleRulesTests (9)
[Test] public void TheNumbers()                      // MaxLevel 5; DecaySeconds 30f; SwigHeal 2; SwigsPerBarrel 4; Barrels 3; SwigsPerBarrel * Barrels == 12
[Test] public void EachSwigRaisesItToFive()          // new Wobble(): Level 0; five Swig() return 1, 2, 3, 4, 5; a sixth returns 5
[Test] public void FallsOneEveryThirty()
// at 3: Tick(29.9f) false, 3; Tick(0.2f) true, 2; Tick(30f) true, 1; Tick(30f) true, 0; Tick(100f) false, 0
[Test] public void ASwigDoesNotRestartTheCount()     // at 1: Tick(20f); Swig() -> 2; Tick(10.1f) true -> 1
[Test] public void ClearIsZero()                     // at 4: Clear(): Level 0; Tick(40f) false
[Test] public void AShorterDecayForChecks()          // at 2: Tick(3.1f, 3f) true -> 1
[Test] public void NothingAtLevelZero()
// for t in { 0, 0.3f, 1.7f, 9f }: RollDeg(0, Full, t), BobM(0, Full, t), Drift(0, Full, t) and SwayDeg(0, t) are all 0;
// HiccupEvery(0) is float.PositiveInfinity
[Test] public void GrowsWithTheLevelAndStaysSmall()
// peak over t = 0, 0.01f, ... 4f of |RollDeg(L, Full, t)| is L within 0.02f for L = 1..5; of |BobM(5, Full, t)| is 0.03f within 0.001f;
// of |Drift(5, Full, t)| is 0.2f within 0.005f; RollDeg(9, Full, 0.5f) == RollDeg(5, Full, 0.5f); RollDeg(-2, Full, 0.5f) == 0
[Test] public void ComfortScales()
// Scale: Full 1, Reduced 0.5f, Off 0.  At level 4, t = 0.4f: RollDeg, BobM and Drift with Reduced are each half of Full within Eps,
// and with Off are 0.  Peak of |SwayDeg(5, t)| over the same t is 10 within 0.05f.  HiccupEvery(5) == 4.8f; HiccupEvery(1) == 24f

// UseRulesTests (4)
[Test] public void TheNumbers()                      // BarrelReachM 2f; SailorReachM 2f; ConeDeg 30f; HostReachM 3f
[Test] public void InViewNeedsReachAndCone()
// body (0, 0, 0), eye (0, 1.6f, 0).  Point (0, 0.3f, 1.9f), look straight at it, reach 2, cone 30: true.  Point (0, 0.3f, 2.1f), look
// straight at it: false (2.12 m from the feet).  Point (0, 0.3f, 1.5f) (1.53 m from the feet): look turned 29 degrees from it true, 31 degrees false.
// The eye itself: false
[Test] public void NearestTheMiddleWins()
// eye (0, 1.6f, 0), look (0, 0, 1): three points 2 m away at 5, 2 and 12 degrees off -> 1; an empty list -> -1; two at the same angle -> the first
[Test] public void DistanceDoesNotDecide()           // a point 6 m away 2 degrees off beats one 1 m away 10 degrees off

// NibblerBrainTests (7 more)
[Test] public void TheLungeNumbers()                 // LungeSpeed 3f; LungeStopM 1f; GrowlSeconds 1f; BiteReachM 1.5f; LungeGiveUpSeconds 4f; MissDazeSeconds 1f
[Test] public void ThePhasesKeepTheirNumbers()       // (byte)Hiding 0 ... (byte)Jammed 5; (byte)Lunging 6; (byte)Growling 7
[Test] public void LungesOnlyFromVoyageFour()        // LungeOneIn: 0 -> 0, 1 -> 0, 2 -> 0, 3 -> 0, 4 -> 5, 5 -> 3, 9 -> 3
[Test] public void NoDrawBeforeVoyageFour()
// a = new System.Random(7), b = new System.Random(7): PicksPlayer(a, 3) false ten times; then a.Next() == b.Next()
[Test] public void OneInFiveThenOneInThree()
// rng = new System.Random(1): of 10000 PicksPlayer(rng, 4) the true share is 0.18 to 0.22; of 10000 PicksPlayer(rng, 5) it is 0.31 to 0.36
[Test] public void ABiteLandsWithinOnePointFive()    // BiteLands(0f) true; BiteLands(1.5f) true; BiteLands(1.51f) false
[Test] public void NearestPlayerAlongTheDeck()
// from (0, 0.25f, 0): { (2, 0, 0), (0, 5, 1), (-3, 0, 0) } -> 1 (height does not count); an empty list -> -1

// VoyageTableTests (1): the table in the design's 5.6, alone
[Test] public void EachVoyageAddsOneStep()
// for voyages 1..6: NibblerBrain.CountFor(1, v) is 1, 1, 2, 2, 2, 2; NibblerBrain.LungeOneIn(v) is 0, 0, 0, 5, 3, 3;
// ArmPlan.VisitsFor(v) is 0, 1, 1, 2, 3, 3
```

- [ ] **Step 2: Run them.** `pwsh tools/unity.ps1 test`. Expected: a compile failure naming `Vitals`.
- [ ] **Step 3: Write the three files and the `NibblerBrain` additions.** `NibblerCrew.ClientOnState` clamps a phase to `Jammed` today (`NibblerCrew.cs:269`); leave it (Task 7 raises it).
- [ ] **Step 4: Run them.** `pwsh tools/unity.ps1 test`. Expected: `passed=176 failed=0`.
- [ ] **Step 5: Commit:** `feat(sim): health, the wobble and what E is aimed at, as rules`; `feat(sim): the lunge's numbers and when a Nibbler picks a player`.

---

### Task 2: Health, the pips and the flash

**Files:**
- Create: `Game/CrewVitals.cs`, `Game/VitalsView.cs`, `Game/Scenarios/VitalsScenarios.cs`
- Modify: `Net/Messages.cs`, `Game/ArmCrew.cs` (:291, :297), `Game/VoyageHud.cs` (`DrawVoyage`), `Game/Copy.cs`, `Game/DinghyBuilder.cs`, `Game/Boot.cs` (`BuildDinghy`), `Game/RunFlow.cs` (`HostCastOff`), `Game/Scenarios/FixScenarios.cs` (`Register`), `Game/Scenarios/RunScenarios.cs` (`full-run`), `tools/unity.ps1`

**Interfaces:**
- Consumes: `Vitals`, `VitalsRules` (Task 1); `PlayerSync.TryGetLastState`; `SimSync.Sailing`, `HostWasReset`; `NetSession.PlayerIds`, `PlayerLeft`, `SessionEnded`; `ArmCrew.HostThrow`.
- Produces:
  ```csharp
  // Net/Messages.cs
  // Host to all, reliable, whenever a player's health, out-cold state or wobble level changes, and for every player at cast-off.
  // WakeIn: seconds until an out-cold player wakes by itself (0 when awake). Wobble is 0 until the barrels are built.
  public struct VitalsMsg : IBroadcast { public int Player; public byte Health; public bool OutCold; public float WakeIn; public byte Wobble; }

  // Game/CrewVitals.cs   on the Net object (DinghyBuilder.AddVitals)
  public sealed class CrewVitals : MonoBehaviour
  {
      public static CrewVitals Instance { get; private set; }
      public static bool Hurting;                                   // false in an -autotest run until a scenario sets it: HostHurt does nothing
      public static float OutColdSeconds = VitalsRules.OutColdSeconds;   // a scenario may shorten it for a step, as NibblerCrew.StruggleSeconds
      internal NetSession Session; internal PlayerSync Players; internal PropSync Props;
      public int HealthOf(int player);                              // what this window was last told; MaxHealth for a player it has not heard of
      public bool IsOutCold(int player);
      public float WakeInOf(int player);                            // seconds left by this window's own count; 0 when awake
      public event Action<int, int, int> HealthChanged;             // every window: (player, before, after)
      public event Action<int, bool> OutColdChanged;                // every window: (player, out cold now)
      public bool HostHurt(int player, int points);                 // host: true when it took health
      public void HostBeginVoyage();                                // host, at cast-off: everyone full and awake, every window told
      public int HostHurts { get; private set; }                    // host: hurts that took health
  }

  // Game/VitalsView.cs   on the camera rig's object, beside FistView
  public sealed class VitalsView : MonoBehaviour
  {
      public const float FlashSeconds = 0.5f;
      internal CrewVitals Vitals; internal NetSession Session;
      public int Flashes { get; private set; }                      // red flashes this window has started
      public float FlashAlpha { get; private set; }                 // what is drawn this frame, 0 at rest
  }

  // Game/VoyageHud.cs
  public int PipsShown { get; private set; }                        // the filled pips the voyage panel drew this frame; -1 when it drew none
  internal CrewVitals Vitals;

  // Game/Copy.cs
  // TODO(joel): placeholder word, the agent's.
  public const string HealthLabel = "Health";
  ```

**What the code must do:**
- **`CrewVitals`, host.** One `Vitals` for each id in `Session.PlayerIds`, made when first needed and forgotten on `PlayerLeft`. `Hurting` is set in `Awake` to `AutoTest.Arg("-autotest") == null`.
- **`HostHurt`** is false, and nothing changes, unless: hosting, `Hurting`, `SimSync.Instance.Sailing`, `points > 0`, the player is in `Session.PlayerIds`, and its `Vitals.Hurt(points, OutColdSeconds)` is true. Then `HostHurts` counts one and a `VitalsMsg` goes to all.
- **Each physics step, host:** while not `Sailing`, any player whose `Vitals` is not full and awake is `Reset()` and sent (so at the dock, on arrival, on sinking and after a reset there is no health to lose and nobody lies down) **(plan's ruling:** the design says only that health is full at cast-off and that there is none in the tavern). While `Sailing`, every `Vitals.Tick(Time.fixedDeltaTime)`; one that woke is sent.
- **`HostBeginVoyage`:** every `Vitals` `Reset()`, each sent. `RunFlow.HostCastOff` calls it after `Crew.HostSpawn` (`RunFlow.cs:247`). `SimSync.HostWasReset` does the same.
- **Every window** (`Session.OnClient<VitalsMsg>`; the host applies its own change at once and ignores its own broadcast, as `ArmCrew.HostSend` does): `Health` is clamped to 0..`MaxHealth`, a non-finite or negative `WakeIn` counts as 0, a player not in `Session.PlayerIds` is ignored; then `HealthChanged` and `OutColdChanged` are raised for what changed. `SessionEnded` forgets everyone (and raises `OutColdChanged(player, false)` for any that were out cold).
- **The arm** (`ArmCrew.HostThrow`, the two stage 1 comments): after the slam's knock `Vitals.HostHurt(id, VitalsRules.SlamDamage)`, after the sweep's `Vitals.HostHurt(id, VitalsRules.SweepDamage)`. `ArmCrew` gets `internal CrewVitals Vitals;` and the calls are skipped when it is null. The knock is sent first, so a player the hurt puts out cold is still thrown.
- **The pips** (`VoyageHud.DrawVoyage`): one more row at the bottom of the voyage panel (the panel 30 taller): `Copy.HealthLabel` and five small squares, the first `HealthOf(local)` filled (`Ui`'s bar fill colour) and the rest empty (its bar back colour). `PipsShown` is that number while the row is drawn, -1 otherwise. Nothing at the dock, on the menu or on the pay screen.
- **The flash** (`VitalsView`, `OnGUI`): when `HealthChanged` reports this window's own player lower than before, `Flashes` counts one and four red bands along the screen's edges (each 6% of the screen's shorter side) are drawn at an alpha that falls linearly from 0.6 to 0 over `FlashSeconds`. A rise, or another player's fall, draws nothing. Not drawn while a full screen covers the view (`PlayerController.ShowHud` false).
- `DinghyBuilder.AddVitals(GameObject net, PropSync props, PlayerSync players)` adds and wires `CrewVitals`, as `AddArms` does. `Boot.BuildDinghy` calls it before `AddArms`, sets `fists.Arms.Vitals`, `hud.Vitals` and `run.Vitals` (`RunFlow` gets `internal CrewVitals Vitals;`), and adds `VitalsView` to the rig's object.

**Scenario `health` (pair)**, row `@{ N = 'health'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 200 } }`, after `arm-voyage`. Sea intensity 0, under way (`sim.HostCastOff()`), slosh off in both windows, `CrewVitals.Hurting = true` for the run (put back), `vitals.HostBeginVoyage()` before the first key. Arm visits are started with `ArmCrew.HostStartVisit`; "straight" means a message sent with `session.To` or `session.ToAll` past the host's own code.

| Key | Passes when | Break that must fail it |
|---|---|---|
| `fullAtCastOff` (both) | after `HostBeginVoyage`: `HealthOf` is 5 for both players in both windows | `HostBeginVoyage` skips `Reset` (run it after a hurt) |
| `aHurtTakesOne` (both) | `HostHurt(joiner, 1)` is true; within 0.5 s `HealthOf(joiner)` is 4 in both windows; `HostHurts` rose by 1 | the host skips `ToAll` |
| `flashOnLosingOne` (joiner) | on that hurt `Flashes` rose by 1 and `FlashAlpha` was above 0.3 within 0.2 s and is 0 one second later | `VitalsView` ignores `HealthChanged` |
| `noFlashForSomeoneElse` (host) | the host's `Flashes` did not change on the joiner's hurt | `VitalsView` flashes for any player |
| `hostHurtsItself` (host) | `HostHurt(HostId, 2)`: its own `HealthOf` is 3 at once and its `Flashes` rose by 1 | `HostHurt` skips the host's own apply |
| `fiveMakesOutCold` (both) | hurt down to 0: `IsOutCold(joiner)` true in both windows within 0.5 s, `HealthOf` 0, and a further `HostHurt` is false | `Vitals.Hurt` never sets `OutCold` |
| `nothingHurtsWhileOff` (host) | `Hurting = false`: `HostHurt(joiner, 1)` false and `HealthOf` unchanged 0.5 s later; put back | drop the `Hurting` test |
| `noHurtAtTheDock` (host) | after `sim.HostReset()` (not sailing): `HostHurt` false; both players read 5 and awake within 0.5 s in both windows | drop the `Sailing` test in `HostHurt` |
| `hurtForAGonePlayerDoesNothing` (host) | `HostHurt(99, 1)` false, `HostHurts` unchanged, no logged error | drop the `PlayerIds` test |
| `badVitalsIsClamped` (joiner) | the host sends `VitalsMsg { Player = joiner, Health = 200 }` straight: the joiner reads 5; then one for player 99: nothing changes and no logged error | apply `m.Health` unclamped |
| `slamTakesTwo` (both) | under way again, the joiner standing in the slam strip of a started visit: at the slam its health falls by exactly 2 and its `KnocksApplied` rose by 1 | `ArmCrew` passes `SweepDamage` for the slam |
| `sweepTakesOne` (both) | the joiner put back inside the sweep's reach and outside the strip before the first sweep lands: its health falls by exactly 1 at that sweep | remove the sweep's `HostHurt` |
| `outOfReachTakesNothing` (host) | the host, standing at the far end of the deck through that visit, still reads 5 | none needed: the reach tests are stage 1's; report it |
| `swimmerTakesNothing` (joiner) | the joiner in the sea beside the rail through the next sweep: health unchanged | none needed: stage 1 leaves a swimmer out; report it |

**`full-run`, named new keys** (it runs the real flow, where the voyage panel is drawn): `pipsShownFive` (both windows, sailing on voyage one: `hud.PipsShown == 5`; break: the row is not drawn), `pipsFollowAHurt` (with `Hurting` on for the step, `HostHurt(joiner, 1)`: the joiner's `PipsShown` is 4 within 0.5 s; break: draw `MaxHealth`), `noPipsAtTheDock` (both, at the dock after the pay screen: -1; break: draw it in `DrawDock`), `fullAgainOnVoyageTwo` (both, after the second cast-off: `HealthOf` 5 and `PipsShown` 5; break: `HostCastOff` skips `HostBeginVoyage`). Put `Hurting` back to false after the step.

- [ ] **Step 1: Write the scenario, its registration (`RegisterVitals(get)` in `FixScenarios.Register`) and the row.** Build. Expected: a compile failure naming `CrewVitals`.
- [ ] **Step 2: Write the message, `CrewVitals`, `VitalsView`, the two `ArmCrew` lines, the pips, the word and the wiring.**
- [ ] **Step 3: Run it** with art and with `-Greybox`: `pwsh tools/unity.ps1 pair health -LagMs 100 -TimeoutSec 200`, and `pwsh tools/unity.ps1 pair full-run -LagMs 100 -TimeoutSec 300`. Expected: `OK` for each, both looks. Shots: `health-pips` (the joiner's view with 3 of 5) and `health-flash` (mid-flash), opened and described in the report.
- [ ] **Step 4: Show each key failing under its break.**
- [ ] **Step 5: The rows the arm and the panel touch.** `pwsh tools/unity.ps1 test` (176), then `pwsh tools/unity.ps1 all -Only arm,arm-plan,arm-look,knock-back,punch,art-salvage,session-end-clean`. Any failure is a finding (with `Hurting` off under `-autotest` none is expected; `art-salvage` measures the panel's top line, which does not move).
- [ ] **Step 6: Commit:** `feat(net): a message for a player's health`; `feat(game): the host keeps each player's health, and the arm takes it`; `feat(game): five pips in the voyage panel and a red flash when you lose one`; `test(game): health`.

---

### Task 3: Out cold

**Files:**
- Modify: `Net/PropSync.cs`, `Net/FixSync.cs`, `Game/CrewVitals.cs`, `Game/VitalsView.cs`, `Game/PlayerController.cs`, `Game/CameraRig.cs`, `Game/Carry.cs`, `Game/Fists.cs`, `Game/Sailors.cs`, `Game/CodeSounds.cs`, `Game/Copy.cs`, `Game/Boot.cs`, `Game/Scenarios/VitalsScenarios.cs`, `tools/unity.ps1`

**Interfaces:**
- Consumes: Task 2's `CrewVitals`, `VitalsView`; `PunchRules.HostAccepts`'s `outCold` argument (passed `false` today, `Fists.cs:179`); `PropSync.GrabAllowed`; `FloaterSync.HookAllowed`.
- Produces:
  ```csharp
  // Net/PropSync.cs
  public void HostDropHeldBy(int player);        // host: what that player holds is let go where it is, not kinematic, at rest

  // Net/FixSync.cs
  public Func<int, bool> CanAct;                 // host: may this player fix, help, jam or pull out? Null means yes. (An out-cold player: no.)

  // Game/CrewVitals.cs
  public int HostOutColds { get; private set; }  // host: times a player went out cold

  // Game/PlayerController.cs
  internal bool OutCold;                         // VitalsView sets it: no walking, running, jumping or use; looking is left alone

  // Game/CameraRig.cs
  public const float LyingEyeM = 0.35f, LyingRollDeg = 80f, LyingRate = 4f;   // (plan's choice)
  public bool Lying;                             // VitalsView sets it
  public float Lying01 { get; private set; }     // eased toward 1 while Lying, 0 otherwise

  // Game/Sailors.cs
  internal void SetLying(int id, bool lying);
  internal bool LyingOf(int id);
  internal float TiltFromUprightDeg(int id);     // what is drawn: the angle between the drawn sailor's own up and the world's up

  // Game/VitalsView.cs
  internal PlayerController Player; internal Carry Carry; internal CameraRig Rig;
  public string OutColdLineShown { get; private set; }   // "" unless this window's player is out cold

  // Game/CodeSounds.cs
  public static AudioClip Thud { get; }          // a body hitting the deck: about 0.25 s, low, peak under 0.6

  // Game/Copy.cs
  // TODO(joel): placeholder words, the agent's.
  public static string OutColdLine(int seconds) => "Out cold. Waking in " + seconds;
  ```

**What the code must do:**
- **Out cold, in the player's own window** (`VitalsView`, on `OutColdChanged` for the local player): `Player.OutCold` and `Rig.Lying` follow it; on going out cold `Carry.Drop()` and `CodeSounds.Thud` at the camera. `PlayerController.Update` treats `OutCold` as it treats `Frozen` for movement (no input, no run, no jump) but `ReadInput` still turns the view, frees and locks the cursor; E does nothing and `Carry.UseHeld` is false. `PlayerController.Knock` is unchanged: a knock still moves an out-cold player. `Carry.TryGrab`, `TryHook`, `ToggleGadget` and `PressUse`, and `Fists.TryPunch`, return false while `OutCold`; `Carry.Update` reads no mouse button or gadget key. No crosshair prompt while out cold; instead `Copy.OutColdLine(ceil(WakeInOf(local)))` is drawn centred and is `OutColdLineShown`. **(plan's choice)** Looking is allowed: the design says "watch the deck from where you lie".
- **The view lies down** (`CameraRig.LateUpdate`): `Lying01` moves toward its target at `LyingRate` a second; the eye stands at `Lerp(EyeHeight, LyingEyeM, Lying01)` above the body and the view rolls a further `LyingRollDeg * Lying01` about its own forward axis (added to the shake's roll). Not while `OrbitTarget` is set.
- **Every window** (`VitalsView`, on `OutColdChanged` for anyone): `Sailors.SetLying(player, on)`. The drawn sailor lies flat on the deck where the body stands: with a model, the model turned 90 degrees about the sailor's own left-right axis and lowered so its back rests on the deck; in grey box the drawn capsule lies flat (drawn by a child in the capsule's place, the capsule's own renderer off meanwhile). The body transform that `PlayerSync` owns is never turned, moved or scaled.
- **The host** (`CrewVitals`): when a `Hurt` puts a player out cold, `Props.HostDropHeldBy(player)` and `HostOutColds` counts one. Each physics step under way, an out-cold player the host has as swimming (`Players.TryGetLastState`) gets `IntoSea()` and is sent.
- **What the host refuses from an out-cold player:** a punch (`Fists.HostOnPunch` passes `Vitals != null && Vitals.IsOutCold(sender)` where it passes `false`; `Fists` gets `internal CrewVitals Vitals;`); a grab, a hand at the rail, a gadget taken out (`props.GrabAllowed`, set once in `Boot.BuildDinghy` after the crew and the vitals exist, becomes "not a dazed Nibbler, and the player is not out cold"); a hook (`floaters.HookAllowed` gains the same test); a fix hold, a help, a jam, a pull-out (`fixes.CanAct = id => !vitals.IsOutCold(id)`, tested at the top of `FixSync.InReach`).
- `PropSync.HostDropHeldBy` is the body of `FreeHeldBy` for one player, host only; `FreeHeldBy` calls it.

**Scenario `out-cold` (pair)**, row `@{ N = 'out-cold'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 240 } }`, after `health`. As `health`: under way, calm, slosh off, `Hurting` on. `CrewVitals.OutColdSeconds` is 10 for `outColdLastsS` and 4 for the other steps (put back). "Out cold" is reached with `HostHurt(player, 5)`.

| Key | Passes when | Break that must fail it |
|---|---|---|
| `outColdLastsS` (joiner, game time) | from `IsOutCold` true to false in its own window: 9.6 to 10.6 | `OutColdSeconds` 20 |
| `wakesWithTwo` (both) | on waking `HealthOf(joiner)` is 2 in both windows | `WakeHealth` 5 |
| `cannotMoveOutCold` (joiner) | out cold, `MoveInput` forward and `Jump()` for 1 s: it moves under 0.1 m and rises under 0.05 m; awake again the same input moves it over 1 m | drop the `OutCold` test in `PlayerController.Update` |
| `cannotActOutCold` (joiner) | out cold beside a bung: `TryGrab()` false, `Fists.Local.TryPunch()` false, `carry.PressUse()` false | drop the three tests |
| `dropsWhatItHolds` (both) | holding a tape roll when it goes out cold: within 0.5 s the host has the roll held by nobody and `Free`, and the joiner's `carry.Held` is null | skip `HostDropHeldBy` and the window's own `Drop` |
| `hostRefusesAnOutColdPunch` (host) | the out-cold joiner sends a `PunchMsg` straight at a bung in reach: `HostRefused` +1, the bung does not move | pass `false` for `outCold` |
| `hostRefusesAnOutColdGrab` (host) | it sends a `GrabRequestMsg` straight for that bung: 0.5 s later the holder is -1 | drop the out-cold test from `GrabAllowed` |
| `hostRefusesAnOutColdPullOut` (host) | a crate jammed in a leaking hole beside it, a `SiteUseMsg` straight: 0.5 s later the site still has its jam | leave `FixSync.CanAct` null |
| `viewLiesDown` (joiner) | 1 s after going out cold `rig.Lying01 >= 0.95` and the camera is under 0.6 m above the deck; 1 s after waking it is over 1.4 m and `Lying01 <= 0.05` | `VitalsView` does not set `Rig.Lying` |
| `outColdLineShown` (joiner) | out cold: `OutColdLineShown` is `Copy.OutColdLine(n)` for an n from 1 to 4; awake: "" | draw it for every player |
| `sailorLiesInTheOtherWindow` (host) | `Sailors.Instance.LyingOf(joiner)` true and `TiltFromUprightDeg(joiner)` 60 to 120 while out cold; under 15 after waking. Shot `out-cold-seen` | `VitalsView` skips `SetLying` |
| `aKnockStillMovesASleeper` (joiner) | out cold at the stern, `HostKnock(joiner, (0, 2.5, 5.5))`: it moves 2.3 to 3.8 m and is still out cold | `Knock` refuses while `OutCold` |
| `nothingHurtsASleeper` (host) | `HostHurt(joiner, 1)` while out cold: false | none needed: `fiveMakesOutCold` showed it; report it |
| `noHurtInTheSafeSeconds` (host, game time) | 1 s after it wakes `HostHurt(joiner, 1)` is false; 3.3 s after, true, and the joiner reads 1 | `SafeAfterWakeSeconds` 0 |
| `intoTheSeaWakesWithOne` (both) | out cold at the rail, knocked over the side by a `HostKnock`: within 1.5 s of swimming it is awake, `HealthOf` is 1 in both windows, and it can swim (`MoveInput` moves it) | skip the into-the-sea step |
| `wholeCrewOutColdWakes` (both) | both players out cold at once: `HostOutColds` rose by 2, and both are awake with 2 after the count | none needed: each wakes by its own count; report it |
| `awakeWhenTheVoyageEnds` (both) | the joiner out cold, then `sim.HostReset()`: within 0.5 s it is awake with 5 in both windows, `Player.OutCold` false, `Lying01` back to 0 within 1 s, and `MoveInput` moves it | skip the not-sailing reset in the host's step |
| `sessionEndWakesTheWindow` (joiner) | out cold when the host stops the session (the row's last step): `player.OutCold` false within 0.5 s | `SessionEnded` forgets without raising `OutColdChanged` |

- [ ] **Step 1: Write the scenario and the row.** Build. Expected: a compile failure naming `HostDropHeldBy`.
- [ ] **Step 2: Write the Net hooks, the host's out-cold steps, `VitalsView`'s out-cold half, the `PlayerController`, `CameraRig`, `Carry`, `Fists` and `Sailors` changes, the thud, the line and the wiring.** `CodeSounds.ClipCount` 9 to 10.
- [ ] **Step 3: Run it** with art and with `-Greybox`. Expected: `OK: pair out-cold` both times. Open `out-cold-seen` in both looks and a shot of the joiner's own lying view (`out-cold-view`) and describe them: does the sailor read as lying on the deck, and is the lying view the deck and not the inside of the hull?
- [ ] **Step 4: Show each key failing under its break.**
- [ ] **Step 5: The rows that move, grab, fix or hook.** `pwsh tools/unity.ps1 test` (176), then `pwsh tools/unity.ps1 all -Only health,overboard,slosh,shove,input-idle,net-carry,net-contend,fixes,fix-bad-input,knock-back,punch,salvage-hands,salvage-harpoon,controller-gaps,looks`. Any failure is a finding.
- [ ] **Step 6: Commit:** `feat(net): the host can empty a player's hands, and ask whether a player may act`; `feat(game): at no health a player is out cold, wakes after ten seconds, and the host refuses what a sleeper asks`; `feat(game): an out-cold sailor lies on the deck and sees it from there`; `test(game): out cold`.

---

### Task 4: E takes what is nearest the middle, and bringing a sailor round

**Files:**
- Create: `Game/Scenarios/VitalsScenarios.Revive.cs`
- Modify: `Net/Messages.cs`, `Game/Carry.cs` (:150-208), `Game/CrewVitals.cs`, `Game/Copy.cs`, `Game/Boot.cs`, `tools/unity.ps1`

**Interfaces:**
- Consumes: `UseRules` (Task 1); `CrewVitals.IsOutCold`; `PlayerSync.AvatarOf`, `TryGetLastState`; `Carry.AimedSite`, `PressUseOnSite`, `PressUseWithBucket`, `UpdateHold`.
- Produces:
  ```csharp
  // Net/Messages.cs
  // Client to host at 10 Hz while the sender holds Use on an out-cold player; Holding false, reliable, when it lets go.
  public struct ReviveHoldMsg : IBroadcast { public int Target; public bool Holding; }

  // Game/Carry.cs
  public enum UseKind : byte { None, Site, Barrel, Sailor }
  public UseKind AimedUse(out int id);          // what E would act on now: a hole site id, a barrel's prop id (Task 5), a player id; -1 with None
  public int RevivingPlayer { get; private set; }      // the out-cold player this window is holding Use on, -1 for none
  internal CrewVitals Vitals;

  // Game/CrewVitals.cs
  public void RequestRevive(int target, bool holding);
  public int HostRevives { get; private set; }  // host: players brought round

  // Game/Copy.cs
  // TODO(joel): placeholder words, the agent's.
  public const string BringRound = "Hold E: bring them round";
  ```

**What the code must do:**
- **`AimedUse`** gathers up to three kinds of candidate into lists made once and reused, and `UseRules.NearestTheMiddle(eye, look, points)` picks:
  - the hole site `AimedSite()` gives (its own reach and cone, unchanged), at the site's position;
  - (Task 5 adds barrels here);
  - every other player that `Vitals.IsOutCold` and whose drawn body (`Players.AvatarOf(id)`) is on this boat, at the point 0.3 m above its feet, when `UseRules.InView(body, eye, look, point, SailorReachM, ConeDeg)`.
  None while swimming or out cold.
- **`PressUse`** becomes: by `AimedUse`: `Site`: `PressUseOnSite() || PressUseWithBucket()`, as today; `Sailor`: true and nothing else (the hold does the work; a bucket in hand is not tipped, a crate is not jammed); `None`: `PressUseWithBucket()`, as today. With no out-cold sailor in view this is today's behaviour exactly.
- **The hold** (`UpdateHold`): a site already being held is kept while it stays holdable, as today. Otherwise, while `UseHeld`, by `AimedUse`: a `Site` starts a fix hold as today; a `Sailor` sets `RevivingPlayer` and `Vitals.RequestRevive(id, true)` goes at 10 Hz (unreliable), with one `RequestRevive(id, false)` (reliable) when the hold ends, moves to another target, or the target wakes. No fix hold is sent while reviving.
- **The prompt:** `Copy.BringRound` when `AimedUse` gives `Sailor` (before the site and bucket prompts are tried); otherwise as today.
- **The host** (`CrewVitals`, `Session.OnHost<ReviveHoldMsg>`): a hold counts when the sender is known, on deck, not swimming, not out cold, the target is out cold, and the two bodies are within `UseRules.HostReachM` by the host's last word of each. The host notes when a sender's unbroken hold on a target began; a `Holding` false, a different target, a refused request, or no request for `VitalsRules.ReviveHoldTimeoutSeconds` ends it. In the physics step, a hold unbroken for `VitalsRules.ReviveHoldSeconds` brings the target round (`Revive()`, sent, `HostRevives` counts one) and ends. Whatever is in the sender's hands. Holds are forgotten on `PlayerLeft`, on a reset and at session end.

**Scenario `revive` (pair)**, row `@{ N = 'revive'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 200 } }`, after `out-cold`. As `out-cold`, with `CrewVitals.OutColdSeconds = 60` so nobody wakes by the count (put back). Holds go through `carry.UseHeld = true` after `player.LookAt`; "straight" as before.

| Key | Passes when | Break that must fail it |
|---|---|---|
| `aimsAtTheSleeper` (host) | the joiner out cold 1.5 m ahead, the host looking at the point 0.3 m above its feet: `AimedUse` gives `Sailor` and the joiner's id, and `carry.Prompt` is `Copy.BringRound` | leave sailors out of the candidates |
| `awakeSailorNotATarget` (host) | the same look after the joiner wakes: `AimedUse` gives `None` | drop the `IsOutCold` test |
| `tooFarIsNotATarget` (host) | out cold 2.4 m ahead, looked at straight: `None`; from 1.8 m: `Sailor` | `SailorReachM` 20 |
| `holdTwoSecondsWakes` (both, game time) | the host holds E on it: from the first hold to the joiner awake, 1.9 to 2.7 s; it reads 2; `HostRevives` +1 | `ReviveHoldSeconds` 6 |
| `letGoEarlyDoesNotWake` (both) | hold 1 s, let go 1.5 s: still out cold; a fresh hold then takes 1.9 to 2.7 s again | the host ignores `Holding` false |
| `lookingAwayEndsTheHold` (host) | holding, then turned 90 degrees away for 1.5 s with E still held: `RevivingPlayer` is -1 and the joiner is still out cold | `UpdateHold` keeps the first target |
| `fullHandsCanRevive` (both) | the host holding a bucket with water in it brings the joiner round, and the bucket's litres are unchanged | `PressUse` falls through to the bucket for a `Sailor` |
| `joinerRevivesTheHost` (both) | the other way round: the host out cold, the joiner holds E: the host wakes in 1.9 to 3.0 s | the host's handler returns for a sender other than `HostId` |
| `hostRefusesAFarRevive` (host) | the joiner, 4.5 m from the out-cold host, sends `ReviveHoldMsg { Holding = true }` straight at 10 Hz for 3 s: the host is still out cold | `HostReachM` 30 |
| `aSleeperCannotRevive` (host) | both out cold; the joiner sends the same straight for 3 s: the host is still out cold | drop the sender's out-cold test |
| `holeStillWinsWhenNearestTheMiddle` (host) | a leaking site and the out-cold joiner both in reach; looking at the site with a crate in hand: `AimedUse` gives `Site`, E jams the crate; looking at the joiner: `Sailor` | `AimedUse` always prefers a sailor |
| `emptyHandsStillHelpAFix` (both) | the joiner fixing a site with tape, the host (awake, empty hands, nobody out cold) holding E on it: the fix completes in the helped time, as `fixes` measures it | none needed: the old path; report the time |

- [ ] **Step 1: Write the scenario and the row.** Build. Expected: a compile failure naming `AimedUse`.
- [ ] **Step 2: Write the message, `AimedUse`, the new `PressUse` and hold, the host's side, the prompt and the wiring** (`carry.Vitals`).
- [ ] **Step 3: Run it** with art and with `-Greybox`. Expected: `OK: pair revive` both times. Shot `revive-prompt` (the host's view of the sleeper with the prompt), opened and described.
- [ ] **Step 4: Show each key failing under its break.**
- [ ] **Step 5: Every row that presses or holds E.** `pwsh tools/unity.ps1 test` (176), then `pwsh tools/unity.ps1 all -Only fixes,fix-abandon,fix-bad-input,carry-fling,bail,bail-bad-input,bail-reset,nibbler,nibbler-loop,overboard,salvage-harpoon,salvage-gadget,full-run,controller-gaps,out-cold`. Any failure is a finding: with nobody out cold E must do exactly what it did.
- [ ] **Step 6: Commit:** `feat(game): E acts on the thing nearest the middle of the view`; `feat(game): hold E on an out-cold crew member to bring them round`; `test(game): bringing a sailor round`.

---

### Task 5: The barrels

**Files:**
- Create: `Game/Scenarios/BarrelScenarios.cs`
- Modify: `Net/Messages.cs`, `Game/CrewVitals.cs`, `Game/Carry.cs`, `Game/VitalsView.cs`, `Game/DinghyBuilder.cs`, `Game/CodeSounds.cs`, `Game/Copy.cs` (the E line of `ControlsHint` and two prompts), `Game/Scenarios/FixScenarios.cs`, `tools/unity.ps1`

**Interfaces:**
- Consumes: `Wobble`, `WobbleRules`, `UseRules` (Task 1); `Carry.AimedUse` (Task 4); `VitalsMsg.Wobble` (Task 2); `PropSync.ById`, `HeldBy`; the cargo, loose props 0 to 2 (`DinghyBuilder.LooseProps`).
- Produces:
  ```csharp
  // Net/Messages.cs
  // Client to host, reliable: a swig from this barrel (its prop id).
  public struct SwigRequestMsg : IBroadcast { public int Prop; }
  // Host to all, reliable, for every swig it allowed: who, which barrel, what the barrel holds now, and whether it gave anything
  // (false: it was empty).
  public struct SwiggedMsg : IBroadcast { public int Player, Prop; public byte Left; public bool Gave; }
  // Host to all, reliable, at cast-off and on a reset: the swigs in each barrel, by prop id 0, 1, 2.
  public struct BarrelsMsg : IBroadcast { public byte[] Left; }

  // Game/DinghyBuilder.cs
  public const int CargoCount = 3;               // loose props 0 .. CargoCount - 1 are the cargo barrels
  public static bool IsCargo(int propId);

  // Game/CrewVitals.cs
  public static float WobbleDecaySeconds = WobbleRules.DecaySeconds;   // a scenario may shorten it for a step
  public int WobbleOf(int player);               // what this window was last told; 0 for a player it has not heard of
  public int SwigsLeft(int barrelProp);          // what this window was last told; SwigsPerBarrel before any word
  public void RequestSwig(int barrelProp);
  public event Action<int, int, bool> Swigged;   // every window: (player, barrel, gave)
  public int HostSwigs { get; private set; }     // host: swigs that gave something
  public int HostSwigsRefused { get; private set; }

  // Game/CodeSounds.cs
  public static AudioClip Gulp { get; }          // about 0.3 s
  public static AudioClip Hollow { get; }        // a knock on an empty barrel, about 0.25 s

  // Game/Copy.cs
  // TODO(joel): placeholder words, the agent's. The drink has no name.
  public const string Swig = "E: take a swig";
  public const string BarrelEmpty = "Empty";
  ```

**What the code must do:**
- **A barrel as E's target** (`Carry.AimedUse`): with empty hands, each cargo barrel lying free (`Mode` `Free`, holder -1) when `UseRules.InView(body, eye, look, its position, BarrelReachM, ConeDeg)`, at its position. A full barrel and an empty one are both candidates. `PressUse` for a `Barrel`: when `Time.time` is at least `WobbleRules.SwigGapSeconds` past this window's last swig request, `Vitals.RequestSwig(id)`; true either way. The prompt for a `Barrel`: `Copy.Swig`, or `Copy.BarrelEmpty` when `SwigsLeft(id)` is 0.
- **The host** (`Session.OnHost<SwigRequestMsg>`): refused (`HostSwigsRefused` counts one, nothing sent) unless: under way; the sender is known, on deck, not swimming, not out cold, holding nothing (`Props.HeldBy(sender) == null`); the prop is cargo, `Free`, held by nobody; `Vector3.Distance` from the sender's body to it is at most `UseRules.HostReachM`; and `WobbleRules.HostSwigGapSeconds` have passed since that sender's last allowed swig. Allowed with swigs left: one fewer, `Heal(WobbleRules.SwigHeal)`, the wobble's `Swig()`, `HostSwigs` counts one, a `VitalsMsg` and a `SwiggedMsg` with `Gave` true. Allowed with none left: a `SwiggedMsg` with `Gave` false and nothing else. **(plan's ruling)** A barrel in someone's hands cannot be drunk from: the design names only a jammed one and one over the side; a held one would let two players drink on the run with no walk to the bow.
- **The wobble level** lives in `CrewVitals` beside each `Vitals`: ticked each physics step under way with `WobbleDecaySeconds`, sent in `VitalsMsg` when it changes, cleared by `HostBeginVoyage` and by the not-sailing reset **(plan's ruling:** the design says only that it is 0 at every cast-off; the tavern has no wobble yet, so it ends when the boat stops sailing). Going out cold and waking do not touch it.
- **The barrels' swigs:** `HostBeginVoyage` and a reset fill all three and send `BarrelsMsg`. A window ignores a `BarrelsMsg` whose array is not `WobbleRules.Barrels` long and clamps each entry to 0..`SwigsPerBarrel`.
- **Every window** on `SwiggedMsg`: `SwigsLeft` for that barrel, `Swigged` raised, and `VitalsView` plays `Gulp` (gave) or `Hollow` (did not) at the barrel.
- **Copy:** the E line of `Copy.ControlsHint` gains ", take a swig from a barrel, hold on a knocked-out crewmate to bring them round" before "climb the ladder", under a new `// TODO(joel):` line.

**Scenario `barrels` (pair)**, row `@{ N = 'barrels'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 240 } }`, after `revive`. Under way, calm, slosh off, `Hurting` on, `vitals.HostBeginVoyage()` first. Swigs go through `carry.PressUse()` after `player.LookAt(barrel)`, at least 0.9 s apart unless a key says otherwise.

| Key | Passes when | Break that must fail it |
|---|---|---|
| `twelveForTheBoat` (both) | after `HostBeginVoyage`: `SwigsLeft` is 4 for props 0, 1 and 2 in both windows | `HostBeginVoyage` does not fill them (run it after two swigs) |
| `aimsAtTheBarrel` (host) | empty hands, 1.5 m from barrel 0, looking at it: `AimedUse` gives `Barrel` and 0, and the prompt is `Copy.Swig` | leave barrels out of the candidates |
| `swigGivesTwo` (both) | the host at 2 health swigs: 4 in both windows within 0.5 s, `HostSwigs` +1, `SwigsLeft(0)` 3 in both | `SwigHeal` 0 |
| `neverAboveFive` (host) | at 4, a swig: 5 | `Heal` not capped (set health straight to the sum) |
| `fullHealthStillWobbles` (host) | at 5, a swig: health 5, `WobbleOf(host)` one higher, the barrel one lower | refuse a swig at full health |
| `wobbleUpToFive` (both) | six swigs in all by the host across two barrels: `WobbleOf(host)` is 5 in both windows | the host skips the wobble's `Swig()` |
| `fourSwigsABarrel` (both) | a fifth swig at a barrel that gave four: `Swigged` fires with gave false in both windows, health and wobble unchanged, `SwigsLeft` 0, and the prompt is `Copy.BarrelEmpty` | `SwigsPerBarrel` 40 |
| `swigGapS` (host) | two `PressUse()` 0.3 s apart at a full barrel: one swig; two straight `SwigRequestMsg` 0.1 s apart from the joiner: `HostSwigs` +1 and `HostSwigsRefused` +1 | drop both gap tests |
| `swigBesideALeakingHole` (host) | site 3 leaking, the host standing where the site and barrel 2 are both in reach, empty hands: looking at the barrel `AimedUse` gives `Barrel` and a swig is taken; looking at the site it gives `Site` and no swig is taken | `AimedUse` returns the site whenever one is in reach |
| `fullHandsNoSwig` (host) | holding a tape roll, looking at a barrel: `AimedUse` does not give `Barrel`; a straight request from the joiner holding a tape roll is refused | drop both hands tests |
| `jammedBarrelNoDrink` (both) | barrel 1 jammed into a leaking hole: not a candidate, a straight request refused; pulled out again it gives, and it holds what it held | the host skips the `Mode` test |
| `overboardBarrelNoDrink` (both) | barrel 1 thrown over the side: a straight request refused while it floats; hooked back aboard it gives, and it holds what it held | none needed beyond the row above (the same test); report it |
| `heldBarrelNoDrink` (host) | the joiner holding barrel 2, the host looking at it from 1 m: not a candidate; a straight request refused | the host skips the holder test |
| `lastSwigGoesToOne` (both) | a barrel with one swig left; both windows send a request in the same 0.1 s: exactly one `Swigged` with gave true, `SwigsLeft` 0 in both windows | allow a swig at 0 left |
| `hostRefusesAFarSwig` (host) | the joiner 4.5 m from a full barrel sends one straight: refused, nothing changes | `HostReachM` 30 |
| `hostRefusesASleepersSwig` (host) | the joiner out cold beside a full barrel sends one straight: refused | drop the out-cold test |
| `hostRefusesASwimmersSwig` (host) | the joiner in the sea within 3 m of a barrel by the rail sends one straight: refused | drop the swimming test |
| `wobbleFallsS` (both, game time) | `WobbleDecaySeconds = 3`, the host at level 2: it reads 1 after 2.8 to 3.5 s and 0 after as long again, in both windows | the host never ticks the wobble |
| `wakingKeepsTheWobble` (host) | at level 3 with the decay back at 30, out cold and brought round: still 3 | `Revive` clears the wobble |
| `castOffClearsTheWobble` (both) | at level 2, `HostBeginVoyage`: 0 in both windows | `HostBeginVoyage` leaves the wobble |
| `noSwigAtTheDock` (host) | after `sim.HostReset()`: a swig request is refused | drop the under-way test |

- [ ] **Step 1: Write the scenario, `RegisterBarrels(get)` and the row.** Build. Expected: a compile failure naming `RequestSwig`.
- [ ] **Step 2: Write the three messages, the host's swig, the wobble level, the barrels' swigs, the barrel in `AimedUse`, the two sounds, the words and `IsCargo`.** `CodeSounds.ClipCount` 10 to 12.
- [ ] **Step 3: Run it** with art and with `-Greybox`. Expected: `OK: pair barrels` both times. Shot `swig-prompt`, opened and described.
- [ ] **Step 4: Show each key failing under its break.**
- [ ] **Step 5:** `pwsh tools/unity.ps1 test` (176), then `pwsh tools/unity.ps1 all -Only health,out-cold,revive,fixes,fix-abandon,bail,nibbler,nibbler-loop,salvage-harpoon,full-run,controller-gaps`. Any failure is a finding. `nibbler` and `nibbler-loop` jam and pull the cargo with E: say in the report whether any step now stands with empty hands looking at a barrel.
- [ ] **Step 6: Commit:** `feat(net): messages for a swig and for what the barrels hold`; `feat(game): E on a barrel takes a swig: two points back and one more wobble, four to a barrel`; `test(game): the barrels`.

---

### Task 6: The wobble, seen and felt

**Files:**
- Create: `Game/WobbleView.cs`, `Game/Scenarios/BarrelScenarios.Wobble.cs`
- Modify: `Game/CameraRig.cs`, `Game/PlayerController.cs` (`Walk`), `Game/Sailors.cs` (`Move`), `Game/VitalsView.cs`, `Game/GameSettings.cs`, `Game/MenuScreen.cs` (`DrawSettings`), `Game/Copy.cs`, `Game/CodeSounds.cs`, `Game/Boot.cs`, `tools/unity.ps1`

**Interfaces:**
- Consumes: `WobbleRules` (Task 1); `CrewVitals.WobbleOf`, `HealthChanged` (Tasks 2, 5); `CameraRig`'s roll and lift (Task 3 added the lying roll).
- Produces:
  ```csharp
  // Game/GameSettings.cs
  public static WobbleComfort Wobble = WobbleComfort.Full;      // PlayerPrefs "shipfaced.wobble": 0 full, 1 reduced, 2 off

  // Game/CameraRig.cs
  public float WobbleRollDeg, WobbleLiftM;                       // WobbleView sets them every frame; 0 at rest

  // Game/PlayerController.cs
  internal float DriftFraction;                                  // WobbleView sets it: sideways speed as a fraction of the walking speed

  // Game/WobbleView.cs   [DefaultExecutionOrder(90)], on the camera rig's object
  public sealed class WobbleView : MonoBehaviour
  {
      internal CrewVitals Vitals; internal NetSession Session; internal PlayerController Player; internal CameraRig Rig;
      public int Hiccups { get; private set; }                   // hiccups this window's own player has had
  }

  // Game/Sailors.cs
  internal void SetWobble(int id, int level);
  internal float SwayDegOf(int id);                              // the roll drawn on that sailor this frame

  // Game/CodeSounds.cs
  public static AudioClip Hiccup { get; }                        // about 0.15 s, a rising squeak

  // Game/Copy.cs
  // TODO(joel): placeholder words, the agent's.
  public static string WobbleSetting(WobbleComfort c) => "Wobble: " + (c == WobbleComfort.Full ? "full" : c == WobbleComfort.Reduced ? "reduced" : "off") + "  (click to change)";
  ```

**What the code must do:**
- **`WobbleView.Update`**, from `Vitals.WobbleOf(local)`, `GameSettings.Wobble` and `Time.time`: `Rig.WobbleRollDeg = WobbleRules.RollDeg(...)`; `Rig.WobbleLiftM = WobbleRules.BobM(...)` plus the hiccup's jolt while one runs; `Player.DriftFraction = WobbleRules.Drift(...)`. A hiccup comes every `WobbleRules.HiccupEvery(level)` seconds counted from the last one (or from the level leaving 0): `Hiccups` counts one, `CodeSounds.Hiccup` plays at the camera, and for `HiccupJoltSeconds` the view lifts by up to `HiccupJoltM * Scale(comfort)` (up and back). With comfort off there is no jolt and no count, and all three values are 0. Level 0, out of a session, or ashore: all 0.
- **(plan's ruling) The hiccup lifts the view, not the body.** The design says a hiccup "hops them". A real hop takes the feet off the deck for a moment, and a jump pressed in that moment would be lost, which the same design forbids ("it never blocks or delays a key"). Others see the sailor hop (below).
- **`CameraRig.LateUpdate`:** `WobbleRollDeg` joins the roll about the view's own forward axis (with the shake's and the lying roll) and `WobbleLiftM` joins the eye's lift. Neither is applied while `OrbitTarget` is set. `PlayerController.Eye`, `LookDirection`, `Yaw` and `Pitch` are not touched.
- **`PlayerController.Walk`:** while the walking input is not zero, `move` gains `DriftFraction * move.magnitude` along the player's own right. Standing still nothing is added. Nothing while swimming.
- **What the others see** (`VitalsView`, on `VitalsMsg` for anyone, through a `CrewVitals` event or by reading `WobbleOf` each frame without allocating): `Sailors.SetWobble(id, level)`. In `Sailors.Move` the drawn sailor (the model, or in grey box the capsule's stand-in child from Task 3 or the tint's owner; never the body `PlayerSync` owns) rolls by `WobbleRules.SwayDeg(level, Time.time + Seat)` about its own forward axis at the feet, and every `HiccupEvery(level)` seconds hops 0.04 m up and back over `HiccupJoltSeconds` **(plan's choice)**. A lying sailor does not sway. The viewer's comfort setting does not apply to other sailors.
- **The setting:** `GameSettings.Load` and `Save` carry `Wobble` (an unknown stored value counts as full). `MenuScreen.DrawSettings` gets one button after the camera-shake button, `Copy.WobbleSetting(GameSettings.Wobble)`, that steps full, reduced, off, full; the panel grows by what the button needs.

**Scenario `wobble` (pair)**, row `@{ N = 'wobble'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 200 } }`, after `barrels`. Under way, calm, slosh off, camera shake off for the run, `GameSettings.Wobble` set per step and put back (never saved). A level is reached with swigs; the decay is left at 30 s.

| Key | Passes when | Break that must fail it |
|---|---|---|
| `viewRollsWithTheLevel` (host) | at level 5, comfort full, over 3 s the largest `abs(rig.WobbleRollDeg)` is 4.5 to 5.5 and the camera's own roll matches it within 0.2 degrees on the frame of the peak; at level 1 it is 0.8 to 1.2 | `WobbleView` does not set the roll |
| `crosshairStaysTrue` (host) | at level 5 over 3 s standing still: `player.LookDirection` and `player.Eye` do not change at all, the angle between the camera's forward and `LookDirection` stays under 0.05 degrees, and `Fists.Local.Aim` at a bung 1.5 m ahead names the bung on every frame | add the wobble's roll to `Yaw` |
| `walkDriftsOffLine` (host) | at level 5, `MoveInput` forward along the deck for 2 s from the stern on the centre line: its greatest sideways distance from the line is 0.1 to 1.0 m; at level 0 under 0.05 m | `Walk` ignores `DriftFraction` |
| `standingStillDoesNotDrift` (host) | at level 5, no input for 3 s: it moves under 0.03 m | add the drift without the input test |
| `keysAreNotDelayed` (host) | at level 5: `Jump()` lifts it over 0.2 m within 0.4 s on each of five tries spread over 6 s; `TryPunch()` is true 0.75 s after the last; `TryGrab()` takes a bung in front | make the hiccup a real hop (`Jump()` inside it) |
| `hiccupsCome` (host) | at level 5 for 12 s: `Hiccups` rose by 2 or 3; at level 0 for 6 s: by 0 | `HiccupEvery` infinite |
| `reducedIsHalf` (host) | level 5, comfort reduced: the largest roll over 3 s is 2.2 to 2.8 | `Scale(Reduced)` 1 |
| `offLeavesMyViewAlone` (host) | level 5, comfort off, over 3 s: roll, lift and `DriftFraction` are exactly 0 and `Hiccups` does not change | `Scale(Off)` 1 |
| `othersStillSeeTheSway` (joiner) | while the host's comfort is off at level 5: over 3 s the largest `abs(SwayDegOf(host))` in the joiner's window is 8 to 12; at level 0 it is 0. Shot `wobble-seen` at a peak | `VitalsView` skips `SetWobble` |
| `aSleeperDoesNotSway` (joiner) | the host at level 5 and out cold: `SwayDegOf(host)` is 0 and `TiltFromUprightDeg(host)` is still 60 to 120 | sway while lying |
| `settingStepsThroughThree` (host) | three clicks of the setting's own step function go reduced, off, full, and `Copy.WobbleSetting` names each | none needed: three assignments; report it |

- [ ] **Step 1: Write the scenario and the row.** Build. Expected: a compile failure naming `WobbleView`.
- [ ] **Step 2: Write `WobbleView`, the `CameraRig`, `PlayerController` and `Sailors` changes, the setting, the hiccup and the wiring.** `CodeSounds.ClipCount` 12 to 13.
- [ ] **Step 3: Run it** with art and with `-Greybox`; also `pwsh tools/unity.ps1 selftest menu-look -TimeoutSec 100` and open its settings shot to see the new button. Expected: `OK` each. Open `wobble-seen` in both looks and say whether the sway reads.
- [ ] **Step 4: Show each key failing under its break.**
- [ ] **Step 5:** `pwsh tools/unity.ps1 test` (176), then `pwsh tools/unity.ps1 all -Only barrels,out-cold,knock-back,punch,slosh,shove,input-idle,overboard,menu-look,looks,arm-look,controller-gaps`. Any failure is a finding.
- [ ] **Step 6: Commit:** `feat(game): the drinker's view rolls and bobs and the walk drifts, with full, reduced and off`; `feat(game): everyone sees a drinker sway and hiccup`; `test(game): the wobble`.

---

### Task 7: The lunge

**Files:**
- Create: `Game/Scenarios/BiteScenarios.cs`
- Modify: `Net/Messages.cs` (`NibblerStateMsg`), `Game/Nibbler.cs`, `Game/NibblerCrew.cs`, `Game/CodeSounds.cs`, `Game/DinghyBuilder.cs` (`AddNibblers`), `Game/Boot.cs`, `Game/Scenarios/FixScenarios.cs`, `tools/unity.ps1`

**Interfaces:**
- Consumes: `NibblerBrain`'s lunge members (Task 1); `CrewVitals.HostHurt`, `IsOutCold` (Tasks 2, 3); `PlayerSync.TryGetLastState`, `AvatarOf`; `Nibbler.HostKnocked`, `Steer`, `EnterHiding`, the `Held` daze.
- Produces:
  ```csharp
  // Net/Messages.cs
  // ... Player is the player a Lunging or Growling Nibbler is after (-1 otherwise); Angry is true while it cannot be grabbed.
  public struct NibblerStateMsg : IBroadcast { public int Prop; public byte Phase; public int Site; public int Player; public bool Angry; }

  // Game/NibblerCrew.cs
  public static bool Biting;                     // false in an -autotest run until a scenario sets it: no lunge, no anger, no bite
  internal PlayerSync Players; internal CrewVitals Vitals;
  internal bool IsAngry(NetProp p);              // host: an angry Nibbler's prop (nobody can grab it)

  // Game/Nibbler.cs
  public int TargetPlayer { get; private set; } = -1;     // every window
  public bool Angry { get; private set; }                 // every window
  public int GrowlStarts { get; private set; }            // every window: growls this window has started
  public bool AlarmShown { get; }                         // every window: the "!" is drawn now
  public int Lunges { get; private set; }                 // host
  public int Bites { get; private set; }                  // host: snaps that landed
  public int Misses { get; private set; }                 // host: snaps that did not
  public int GaveUp { get; private set; }                 // host: lunges that ran out of time
  internal bool HostStartLunge(bool angry);               // host: false when it does not lie free, Biting is off, or nobody can be lunged at

  // Game/CodeSounds.cs
  public static AudioClip Growl { get; }         // 1.0 s, a low rasp that rises; the lunge's warning
  public static AudioClip Chomp { get; }         // about 0.15 s, the snap
  ```

**What the code must do:**
- **Who can be lunged at:** a player in the session that the host has on deck (`TryGetLastState`: not swimming, `Dinghy.InFootprint`) and that is not out cold. `HostStartLunge` takes the nearest of them along the deck (`NibblerBrain.NearestPlayer`); with none, or with `Biting` off, or unless the Nibbler lies free on deck, it returns false and nothing changes.
- **Lunging** (host, each physics step): steer at the target's last known position at `NibblerBrain.LungeSpeed`. If the target stops being one (above), or the session loses it: the lunge ends, `EnterHiding(shortRest: true)`, anger spent. When the flat distance is at most `LungeStopM`: `Growling`. After `LungeGiveUpSeconds` in `Lunging`: `GaveUp` counts one, `EnterHiding(shortRest: true)`, anger spent.
- **Growling:** stand still for `GrowlSeconds`, then snap. The target still one and `NibblerBrain.BiteLands(flat distance)`: `Bites` counts one, `Vitals.HostHurt(target, VitalsRules.BiteDamage)` (a bite on a player in the safe seconds takes nothing and still counts as the snap), then `EnterHiding(shortRest: true)`. Otherwise `Misses` counts one and it lies dazed: the existing dazed state (`Held` with no holder, `stun = NibblerBrain.MissDazeSeconds`), which runs out into the short rest as a punch's daze does. Either way the anger is spent.
- **A punch or the arm** (`HostKnocked`, where stage 1 left the comment): the lunge or the growl ends there and the anger is spent; the rest is as stage 1 built it.
- **A grab:** a Nibbler in an ordinary lunge or growl can be grabbed, and the grab ends it (the existing `Held` path). An angry one cannot: `props.GrabAllowed` (Boot, Task 3) gains "and not `crew.IsAngry(p)`".
- **Of its own accord** (`case NibblerPhase.Hiding`, when the rest runs out): `if (NibblerCrew.Biting && NibblerBrain.PicksPlayer(rng, crew.Voyage) && HostStartLunge(false)) break;` before `StartWalking()`. With `Biting` off no number is drawn. With nobody to lunge at it goes to the hull, as the design says.
- **Every window:** `SetPhase` takes the target player and the anger as well; `NibblerCrew.ClientOnState` clamps a phase to `Growling`, a player not in the session to -1. Entering `Growling` plays `CodeSounds.Growl` from the Nibbler and counts `GrowlStarts`; leaving it stops the growl. The "!" is drawn through `Lunging` and `Growling` as well as the wind-up, and while `Angry` it is doubled (a second mark beside the first). During `Growling` the body shakes as in the wind-up; during both the looks face the target's drawn body. On the host a bite plays `Chomp` from the Nibbler in every window (through the phase change out of `Growling` with the target's health lower: `VitalsView` or the Nibbler may own it, but it must sound in every window, once).
- **`Biting`** is set in `NibblerCrew.Awake` to `AutoTest.Arg("-autotest") == null`. `DinghyBuilder.AddNibblers` gains the `players` and `vitals` it wires.

**Scenario `lunge` (pair)**, row `@{ N = 'lunge'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 300 } }`, after `wobble`. Under way, calm, bilge kept dry, slosh off, one Nibbler (`crew.HostSpawn(1, 1)` unless a key says otherwise), a pinned seed, `NibblerCrew.Biting = true` and `CrewVitals.Hurting = true` for the run (put back), `NibblerCrew.FastRest` as each step needs. Lunges are started with `HostStartLunge` on a Nibbler lying free at a named spot, unless the key is about one of its own accord.

| Key | Passes when | Break that must fail it |
|---|---|---|
| `lungeRunsAtThreeMps` (host) | the host 4.5 m away along the deck: the Nibbler's flat speed, averaged over the second second of the lunge, is 2.5 to 3.3 | `LungeSpeed` 1.6 |
| `stopsAboutAMetreShort` (host) | the target standing still: on the step it enters `Growling` its flat distance to the target is 0.7 to 1.3 | `LungeStopM` 0.2 |
| `growlLastsOneSecondS` (host, game time) | from `Growling` to the next phase: 0.9 to 1.2 | `GrowlSeconds` 3 |
| `standingStillIsBitten` (both) | the target (the joiner) stands still through it: its health falls by exactly 1 in both windows, `Bites` +1, and the Nibbler is `Hiding` within 0.2 s of the snap | skip the `HostHurt` |
| `steppingBackIsAMiss` (both) | the joiner moved 2.5 m away 0.5 s into the growl: health unchanged, `Misses` +1, the Nibbler `Dazed` within 0.2 s of the snap and `Hiding` 0.9 to 1.3 s after it | `BiteReachM` 15 |
| `outrunGivesUpS` (host, game time) | the target moved every 0.4 s so it is never within 2 m: from `Lunging` to leaving it, 3.9 to 4.4 s; `GaveUp` +1, no bite, the phase was never `Growling` | `LungeGiveUpSeconds` 40 |
| `runFromALungeBackAtTheHullS` (host, game time) | that lunge, real rests (`FastRest` false): from its start to its next `Walking`, 7.9 to 12.8 s | take the full rest after giving up |
| `punchEndsTheLunge` (both) | punched by the host mid-lunge: its phase is `Held` and `Dazed` within 0.15 s, no bite follows, the joiner's health is unchanged 3 s later | `HostKnocked` returns while `Lunging` |
| `punchEndsTheGrowl` (both) | the same in the growl, 0.5 s in: no snap, no bite | `HostKnocked` returns while `Growling` |
| `grabEndsAnOrdinaryLunge` (both) | an ordinary lunge at the host; the joiner grabs the Nibbler as it passes: held, phase `Held`, no bite 3 s later | none needed: the existing held path; report it |
| `angryCannotBeGrabbed` (both) | an angry lunge (`HostStartLunge(true)`): the target's `TryGrab()` at it leaves the holder -1, and a `GrabRequestMsg` sent straight by the joiner is refused | drop `IsAngry` from `GrabAllowed` |
| `aPunchSpendsTheAnger` (host) | an angry one punched: `Angry` false at once, and after its daze a grab takes it | `HostKnocked` leaves `Angry` |
| `targetOverboardEndsTheLunge` (both) | the target put in the sea mid-lunge: within 0.3 s the Nibbler has left `Lunging` for `Hiding`, and the swimmer's health is unchanged 3 s later | skip the test that the target is still one |
| `noLungeAtASwimmerOrASleeper` (host) | the host swimming and the joiner out cold: `HostStartLunge(false)` false and the phase unchanged. The host swimming and the joiner awake on deck: true and `TargetPlayer` is the joiner | leave swimmers in the list |
| `lungesAtTheNearest` (host) | both on deck, the joiner 1.5 m from it and the host 4 m: `TargetPlayer` is the joiner | take the first player in the session |
| `joinerSeesTheLunge` (joiner) | its copy reads `Lunging` then `Growling` with `TargetPlayer` and `Angry` as the host has them, `GrowlStarts` +1, `AlarmShown` through both. Shot `lunge-growl` | `ClientOnState` still clamps to `Jammed` |
| `noLungeWithBitingOff` (host) | `Biting = false`: `HostStartLunge(false)` false; put back | drop the `Biting` test |
| `noneOfItsOwnAccordOnVoyageThree` (host) | `HostSpawn(1, 3)`, `FastRest`, the host standing on deck: over its next 10 rests `Lunges` stays 0 | `LungeOneIn(3)` 1 |
| `ofItsOwnAccordOnVoyageFive` (host) | `HostSpawn(1, 5)`, `FastRest`, a pinned seed: within its next 12 rests `Lunges` is 1 or more and it also walked to the hull at least once (report both counts and the seed) | `PicksPlayer` always false |

- [ ] **Step 1: Write the scenario, `RegisterBites(get)` and the row.** Build. Expected: a compile failure naming `HostStartLunge`.
- [ ] **Step 2: Write the message's two fields, the two phases in the brain, the looks and the two sounds, `IsAngry`, `Biting` and the wiring.** `CodeSounds.ClipCount` 13 to 15.
- [ ] **Step 3: Run it** with art and with `-Greybox`. Expected: `OK: pair lunge` both times. Open `lunge-growl` in both looks: does a growling Nibbler read as about to bite, and differently from the giggle before a punch on the hull?
- [ ] **Step 4: Show each key failing under its break.**
- [ ] **Step 5: Every row with a Nibbler in it.** `pwsh tools/unity.ps1 test` (176), then `pwsh tools/unity.ps1 all -Only nibbler,nibbler-loop,nibbler-two,nibbler-opening,nibbler-struggle,punch,arm,arm-plan,fixes,full-run,session-end-clean,art-slice`. With `Biting` off under `-autotest` no existing assertion is expected to change; any failure is a finding.
- [ ] **Step 6: Commit:** `feat(net): a Nibbler's state names the player it is after and whether it is angry`; `feat(game): a Nibbler can lunge at a player: a run, a growl, a snap that takes one point`; `feat(game): from voyage four a rested Nibbler sometimes picks a player`; `test(game): the lunge`.

---

### Task 8: What brings a bite on

**Files:**
- Create: `Game/Scenarios/BiteScenarios.Roads.cs`
- Modify: `Net/FixSync.cs` (`HostOnUse`), `Game/Nibbler.cs` (`HostStep`), `Game/NibblerCrew.cs`, `tools/unity.ps1`

**Interfaces:**
- Consumes: Task 7's `HostStartLunge`, `Angry`, `Biting`; `CrewVitals.HostHurt`; `FixSync.HostPopJam`, `ReturnJammed`; `FloaterSync.HostReturnAboard`; `ArmCrew.HostStartVisit`.
- Produces:
  ```csharp
  // Net/FixSync.cs
  public event Action<int, int, int> JamPulled;   // host: (site, the prop's id, the player) just after a player pulls a jammed prop out by hand

  // Game/Nibbler.cs
  internal void HostPulledOut(int player);        // host: pulled out of a hole by hand
  public int StruggleBites { get; private set; }  // host
  public int HandBites { get; private set; }      // host: bites for pulling it out
  public int AngryReturns { get; private set; }   // host: times it came back to the deck angry
  ```

**What the code must do, all of it only while `NibblerCrew.Biting` and under way** (with `Biting` off, or at the dock, every road below behaves as it did before this plan, the hop out of a hole included):
- **It comes back angry.** In `Nibbler.HostStep`, where a Nibbler found free on deck in the `Jammed` or the `Overboard` phase takes `EnterHiding()` today (`Nibbler.cs:406-412`): `AngryReturns` counts one and `HostStartLunge(true)`; if that is false (nobody to lunge at) the anger is spent and it takes `EnterHiding(shortRest: true)` **(plan's ruling:** the design says "it goes to the hull instead"; the short rest first is what every other spent anger gets, and going straight for the hull would punish a crew that is already all in the water or out cold). This one place covers every road the design lists: swum back after its 30 seconds, hooked back early, popped out after its 20 seconds, knocked out of the hole by a hit (a Nibbler's punch or the arm's squeeze), and pushed out by a new jam.
- **Pulled out by hand.** `FixSync.HostOnUse` raises `JamPulled(site, prop id, sender)` after `ReturnJammed` in its empty-hands branch. `NibblerCrew` listens: for a Nibbler's prop, `HostPulledOut(player)`: `Vitals.HostHurt(player, VitalsRules.BiteDamage)`, `HandBites` counts one, and it drops dazed (the existing dazed state, `stun = NibblerBrain.MissDazeSeconds`), its anger spent, so the `Jammed` case above never runs for it. Then the short rest.
- **It bites the hand that holds it.** Where a held Nibbler struggles free (`Nibbler.cs:386-395`): the holder is read before `HostTakeFromHolder`, then `Vitals.HostHurt(holder, VitalsRules.StruggleBiteDamage)` and `StruggleBites` counts one. Thrown, dropped or jammed inside the four seconds there is no bite.

**Scenario `bites` (pair)**, row `@{ N = 'bites'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 300 } }`, after `lunge`. As `lunge`: `Biting` and `Hurting` on, one Nibbler on voyage one, a pinned seed, `FastRest` on except where a rest is measured. The roads that wait on the game's own counts (30 s in the sea, 20 s in a hole) are each run once in full; the others use the quick road (a hook, a hit).

| Key | Passes when | Break that must fail it |
|---|---|---|
| `hookedBackComesBackAngry` (both) | thrown over the side and hooked back by the host: on landing free it is `Lunging`, `Angry`, after the nearest player on deck, in both windows; `AngryReturns` +1 | the `Overboard` case takes `EnterHiding()` |
| `theAngryBiteLands` (both) | that player standing still: health down by 1, then the Nibbler `Hiding`, `Angry` false | none needed: Task 7's snap; report it |
| `swumBackComesBackAngry` (host, game time) | thrown over and left: 29 to 33 s later it is back on deck and `Lunging`, `Angry` | none needed: the same case as the hook; report the time |
| `poppedOutComesBackAngry` (host, game time) | jammed into a leaking hole and left: 19.5 to 21.5 s later it is out and `Lunging`, `Angry` | the `Jammed` case takes `EnterHiding()` |
| `knockedOutByAHitComesBackAngry` (host) | jammed, then `sim.HostHit(site)` until the jam goes: on the next steps it is `Lunging`, `Angry` | none needed: the same case as the pop; report it |
| `theSqueezeKnocksItOutAngry` (host) | jammed in the hull spot of a started arm visit: after the first squeeze lands it is out and `Lunging`, `Angry` | none needed: the same case; report it (stage 1's note 8 said this waited for stage 2) |
| `pulledOutBitesTheHandAtOnce` (both) | the joiner pulls it out with E and empty hands: within 0.5 s the joiner's health is down by 1 in both windows, `HandBites` +1, the Nibbler is `Dazed`, not `Lunging`, `Angry` false; it is `Hiding` 0.9 to 1.3 s later | `FixSync` does not raise `JamPulled` |
| `aCratePulledOutBitesNobody` (both) | a cargo barrel jammed and pulled out by the joiner: health unchanged | `HostPulledOut` for any prop |
| `struggleBitesTheHolder` (both, game time) | the joiner holds it 4 s: when it breaks free the joiner's health is down by 1, `StruggleBites` +1 | skip the struggle's `HostHurt` |
| `thrownInTimeNoBite` (both) | held 3 s and dropped on deck: health unchanged 2 s later, `StruggleBites` unchanged | bite on any release |
| `nobodyToLungeAtTakesTheShortRest` (host, game time) | both players in the sea when it lands from a hook-back the host started before jumping: it is `Hiding`, `Angry` false, and with real rests its next `Walking` is 3.9 to 8.6 s after landing | `HostStartLunge` false leaves it `Angry` |
| `atTheDockNoAnger` (host) | not under way: a jammed one pulled out or popped is `Hiding`, `Angry` false, `AngryReturns` and `HandBites` unchanged | drop the under-way test |
| `withBitingOffAsBefore` (host) | `Biting = false`: hooked back it is `Hiding` with no lunge; held 4 s it breaks free and no health is lost; put back | drop the `Biting` tests |
| `aBiteCanPutYouOutCold` (both) | the joiner at 1 health holds it 4 s: out cold in both windows; the Nibbler takes the short rest and does not lunge at the sleeper | none needed: Tasks 2 and 7; report it |
| `throwLoopNowCostsS` (host, measurement) | throw it over, hook it back, punch the lunge, three times with real rests: report the seconds between its punches on the hull and the health lost (the loop the first-play notes found; no pass mark) | none needed |

- [ ] **Step 1: Write the scenario and the row.** Build. Expected: a compile failure naming `JamPulled`.
- [ ] **Step 2: Write the event, the three roads and the counters.**
- [ ] **Step 3: Run it** with art and with `-Greybox`. Expected: `OK: pair bites` both times.
- [ ] **Step 4: Show each key failing under its break.**
- [ ] **Step 5:** `pwsh tools/unity.ps1 test` (176), then `pwsh tools/unity.ps1 all -Only lunge,nibbler,nibbler-loop,nibbler-two,nibbler-opening,nibbler-struggle,fixes,fix-abandon,arm,punch,full-run,session-end-clean`. Any failure is a finding.
- [ ] **Step 6: Commit:** `feat(net): the host says when a player pulls a jam out`; `feat(game): a Nibbler back from the sea or out of a hole comes back angry, and bites the hand that holds it too long or pulls it out`; `test(game): what brings a bite on`.

---

### Task 9: The whole voyage, the pictures and the notes

**Files:**
- Create: `docs/superpowers/plans/2026-11-30-hurt-and-the-barrels-rulings.md`, `docs/art/review/hurt-and-the-barrels/` (pictures)
- Modify: `Game/Scenarios/RunScenarios.ArmVoyage.cs`, `Game/Scenarios/RunScenarios.cs`, `docs/superpowers/specs/2026-11-29-threats-health-drinking-design.md` (the status line; a marked sentence wherever this plan's rulings changed what a section says), `CLAUDE.md`

**Interfaces:**
- Consumes: everything above.
- Produces: nothing a later task uses.

**What the code must do:**
- **`arm-voyage` becomes the voyage a person will play first:** voyage two alone, the real 300 s, the arm's plan on, and now `CrewVitals.Hurting` and `NibblerCrew.Biting` on for the row (put back). The player still does nothing. Its existing keys stay; where one changes because the idle player is now hurt and lies out cold for some of the voyage, say which, with old and new values (this is the one existing row this task may change, and only for that reason). New keys:

| Key | Passes when | Break that must fail it |
|---|---|---|
| `healthNeverEndsTheVoyage` | the voyage arrives at 300 s (299 to 302) and the pay is what stage 1's run of this row paid | make out cold stop the clock (a temporary edit in the row's own setup is enough) |
| `outColdsOnTheIdleVoyage` (measurement) | `HostOutColds` over the voyage, and the health at arrival: reported, no pass mark | none needed |
| `longestOutColdS` | the longest the player lay out cold: 10.6 s or less | `OutColdSeconds` 30 |
| `awakeAtThePayScreen` | on the pay screen `player.OutCold` is false, `rig.Lying01` is 0 and `hud.PipsShown` is -1 | skip the not-sailing reset |

- **`full-run`:** one new key at its second cast-off, `barrelsFullOnVoyageTwo` (both windows: after a swig on voyage one, `SwigsLeft` reads 4 for all three after the second cast-off; break: `HostBeginVoyage` leaves the barrels).
- **Pictures** into `docs/art/review/hurt-and-the-barrels/`, each with art (`art-`) and in grey box (`greybox-`), copied from the rows' shots: `health-pips`, `health-flash`, `out-cold-view`, `out-cold-seen`, `revive-prompt`, `swig-prompt`, `wobble-seen`, `lunge-growl`. No picture may show this PC's network address. Open each and describe it in the notes; say plainly where one does not read.
- **The notes for Joel** (`...-rulings.md`), in plain English, in the shape of stage 1's notes: what he can now do and how to try it (with what to try first); what changed from what he approved; what was measured; what nobody has checked; every decision made on his behalf with what it costs if wrong (from this plan's rulings and choices, each task's report and the controller's ledger); the ways a player can still make a threat harmless, re-read now that bites exist (the six from the first-play notes and stage 1's two); what a second window may see differently; smaller faults left; the final run; existing checks that changed and keys never shown failing; the pictures; the placeholder words.
- **The design's status line** says stage 2 is built on `feature/hurt-and-barrels`, not merged and not played by a person. **`CLAUDE.md`:** a bullet for this branch in the style of the others, and the tooling line's counts (57 rows, the minutes the full run took, 176 tests).

- [ ] **Step 1: Change `arm-voyage` and `full-run`.** Build; run both, with art and with `-Greybox`.
- [ ] **Step 2: Show each new key failing under its break.**
- [ ] **Step 3: The whole suite on the last commit with code.** `pwsh tools/unity.ps1 test`, `build` (no `warning CS` or `error CS` line), then `pwsh tools/unity.ps1 all` and `pwsh tools/unity.ps1 all -Greybox`, each as a tracked background job. Expected: 176 of 176; 57 of 57 both ways. Report anything that failed or was rerun, with its output.
- [ ] **Step 4: Copy the pictures, write the notes, the status line and the `CLAUDE.md` bullet.**
- [ ] **Step 5: Commit:** `test(game): the first voyage a person will play, with health and bites on`; `docs: hurt and the barrels, pictures`; `docs: hurt and the barrels, the notes for Joel`.
