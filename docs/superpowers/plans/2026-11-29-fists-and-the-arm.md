# Fists and the Arm (threats, stage 1): Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** F with empty hands throws a punch that shoves loose things and knocks a Nibbler away, and from voyage two a kraken arm comes over the rail, slams, sweeps players about and squeezes a hole into the hull until the crew punches it off. No health yet.

**Architecture:** Every number lives in five new pure files in `Shipfaced.Sim` (`KnockRules`, `PunchRules`, `ArmRules`, `ArmTimeline`, `ArmPlan`). The puncher's own window picks what a punch landed on and asks; the host refuses what cannot be true and applies the result. A knock-back is a new message from the host to one player, which that player's own window applies to its own movement. The arm is not a prop and has no collider: the host keeps each visit as a place, a start time on the shared sea clock (`SimSync.SeaTime`) and its points, sends that when it changes, and every window works the phase out from the clock, so the shapes to punch sit in the same place in every window. The plan of visits copies the salvage crates' shape: drawn seeded at cast-off, counted in real seconds under way, off under `-autotest`.

**Tech Stack:** Unity 6000.3.21f1 (URP Forward+), C#, FishNet broadcasts through `Net/NetSession.cs`, PowerShell 7 tooling (`tools/unity.ps1`).

**Spec:** `docs/superpowers/specs/2026-11-29-threats-health-drinking-design.md` (approved by Joel 2026-11-29), **stage 1 only** (its section 6): 5.1, the last bullet of 5.2, 5.5, the arm column of 5.6, the F row of 5.7. This plan: `docs/superpowers/plans/2026-11-29-fists-and-the-arm.md`.

## Global Constraints

- Branch `feature/threats-health-drinking` (checked out; cut from `feature/first-play-tuning`). One concern per commit. Never push, never amend. No other branch and no `game/Builds/shipfaced-m1-*` is touched.
- **Not in stage 1, and not to be built:** health, pips, the red flash, out cold, bringing a sailor round, bites, lunges, angry Nibblers, unprovoked lunges, the barrels, swigs, the wobble, the comfort setting, any change to what E does (`Carry.PressUse`, `PressUseOnSite`, `PlayerController.ReadInput`'s E branch stay as they are), a punch that moves a crew member, an arm that grabs anything, more than two arms at once, any change to the pay. The slam and the sweep throw players about and take nothing.
- **Stage 2 hooks, one line each and nothing built for them:** `PunchRules.HostAccepts` has an `outCold` argument that every stage 1 caller passes `false`; `ArmCrew` has one comment where the slam and one where the sweep will take health; `Nibbler.HostPunched` is where a lunge or anger will end; new Nibbler phases go after `NibblerPhase.Jammed` (`NibblerCrew.ClientOnState` clamps to it today); `Carry.PressUse` is where E's "nearest the middle of the view" will go.
- **Does not change:** grab, drop, throw, jam, fix, bail, the hooks, the harpoon, the pay, the 300 s voyage, the Nibbler's rests, wind-up, struggle and counts, except the one line the design names: a Nibbler shoved off its spot in a wind-up now takes the short rest (`NibblerBrain.FirstRest`), not the voyage's full one.
- Assemblies: `Shipfaced.Sim` is pure (UnityEngine math types only; no MonoBehaviour, `Time`, `UnityEngine.Random`). `Shipfaced.Net` references Sim, names no Game type, and has no InternalsVisibleTo: whatever Game calls or sets in Net is `public`. `Shipfaced.Game` references both. Rule tests are EditMode NUnit in `Shipfaced.Sim.Tests` (`Tests/EditMode/`), in the one-test-per-line style of `NibblerBrainTests.cs`; there are 110 today.
- Every number from the design is a named constant in one of the five Sim files and nowhere else. Unit tests assert the design's literal numbers, never a constant against itself. The design's values, verbatim: one punch every 0.7 s; reach 1.8 m; within 20 degrees; the host refuses more than 3.5 m; a punched Nibbler is knocked about 2 m, dazed 1 s, then the short rest (4 to 8 s); the arm has 3 points plus 2 for each player aboard at cast-off, 12 at most (5 alone, 7 for two, 11 for four); it lies 1.5 m in from the rail and is 0.8 m across; the sweep reaches 2.2 m from the place it crosses the rail; the knock-back is 5.5 m/s along the deck and 2.5 m/s up; warning 0 s, up 3 s, slam 4 s, sweep warnings at 8, 16, 24 s landing 1 s later, squeeze warnings at 12, 20, 28 s landing 1.2 s later, three squeezes then it goes; visits by voyage 0, 1, 1, 2, 3; none in the first 60 s or the last 30 s, 50 s between, on the 300 s voyage, shrinking in proportion on a shorter one; with four or more players from voyage five one visit is two arms, one each side.
- The host decides everything except what a punch landed on. Each window owns its own player's movement. Other players have no collider.
- **(controller's ruling) A punch's reach is measured along the deck.** A thing is in reach when its centre is within 1.8 m of the puncher's body measured flat (x and z only; height ignored). The cone is unchanged: 20 degrees between the view direction and the line from the eye to the thing's centre. The host's 3.5 m is flat too. Reason: the two things a punch is for, a Nibbler (0.25 m high) and an arm lying on the deck, are both on the floor; measured from the eye a player would have to stand within about 1 m and look steeply down, and the design's "reaches 1.8 m" would be false in practice.
- Implementers on this branch work under a rules file the controller provides for this branch (it allows sound clips made in code; no audio files; nothing bought), not the previous branch's file.
- Under `-autotest` the arm's plan starts nothing (`ArmCrew.Auto` false, as `SalvageCrew.Auto`); a check starts a visit itself with `ArmCrew.HostStartVisit`.
- Scenario checks: 44 rows today in `$AllScenarios` (`tools/unity.ps1:53-97`); this plan ends with 49. A new key counts only after it has been shown failing under the break its table names, with the failing value in the report. "None needed" marks a measurement or behaviour that already existed: its value is reported and the notes for Joel list it as never shown failing. Waits on anything the game counts in its own time use `AutoTest.UntilGameTime`, not `Until`. Anything that draws is run with art and with `-Greybox`.
- An existing scenario's assertion may change only where a task names it, with old and new values in the task's report. Anything else that fails is a finding to report, not to patch. By reading, the shove's short rest changes no existing assertion (see Task 3) and no existing row presses F.
- The arm is a stand-in built in code from primitives in both looks. Sounds are made in code with `AudioClip.Create`, as `Nibbler.GiggleClip` is (`Game/Nibbler.cs:216-249`). No audio file, no model, nothing generated, bought, taken in or registered; no Blender run; `tools/art.ps1 approve` is never run. Materials are instances made in code from materials the build already has (as `Nibbler.AlarmMaterial` is), so no `setup` run is needed; if one is run, `git checkout` every `.mat` under `Resources/Mats` the task did not create.
- On-screen words: stage 1 adds one phrase (the F key in `Copy.ControlsHint`), a placeholder with a `// TODO(joel):` line. No other word, no date, no amount.
- Per-frame code: no allocation, no `GetComponent` in `Update`, `FixedUpdate` or `LateUpdate`. No module named Utils, Helpers, Common, Shared or Misc. Read `C:\PFS\library\INDEX.md` before writing a general-purpose helper and say what was found.
- New `.cs` files are committed with the `.meta` Unity made (never hand-written). Stage files by name. Never commit `AGENTS.md`. Never commit secrets.
- Only one Unity or player at a time. Every automated launch goes through `tools/unity.ps1` with `-autotest`. Automated runs never create a Steam lobby, open the overlay, send or accept an invite, or set rich presence. `build` after changing C# and before any scenario run.

## Review Focus

1. **A punch at a thing whose state changed on the host a moment before** (another player has just grabbed it, or it went over the side). Expected: nothing happens to it and nobody's hands are emptied. Test: Task 3, `hostRefusesAPunchOnAHeldThing`.
2. **A knock-back that reaches a swimmer, or two in the same instant** (a slam and a sweep, or two arms). Expected: a swimmer is not moved; two knocks do not add up to a launch across the sea. Tests: Task 2, `swimmerIsNotKnocked`, `twoKnocksAtOnceStayCapped`.
3. **A player in the water beside the rail when the next sweep lands** (the last sweep put them there). Expected: the sweep reaches the deck only; the swimmer is left alone. Test: Task 5, `swimmerInReachIsNotSwept`.
4. **A punch at an arm that has already let go by the host's clock** (lag: the puncher's window still draws it). Expected: nothing, no error, its points stay at none. Test: Task 5, `punchAfterItLetGoDoesNothing`.
5. **An arm aboard when the voyage ends, or a visit that comes due while one is still aboard** (a shortened voyage squeezes the gaps below a visit's length). Expected: the arm is gone the moment the boat arrives or sinks and no squeeze lands after; the later visit is dropped, never a second arm beside the first. Tests: Task 7, `armGoneWhenArrived`, `noSqueezeAfterArrival`, `visitDroppedWhileAnArmIsAboard`.

Already exercised, so not in the five: a knock message with a non-finite or huge value (Task 2, `badKnockIsClamped`); requests sent straight to the host past the window's own checks (Task 3, five `hostRefuses...` keys; Task 5, `hostRefusesFarArmPunch`); the camera-shake setting off (Task 6); a second visit at a place that has an arm (Task 5).

## File Structure

Paths like `Game/X.cs` are under `game/Assets/Shipfaced/`. "The arm" is the tentacle throughout; a sailor's limb is `ArmR` in `Game/Sailors.cs`.

| File | Responsibility |
|---|---|
| `Sim/KnockRules.cs` (new) | The knock-back's speeds, the cap, the direction away from a place |
| `Sim/PunchRules.cs` (new) | The punch's numbers, the cone, the pick, what the host refuses, the shove |
| `Sim/ArmRules.cs` (new) | Points by crew size; the four rail places and their hull spots; the slam strip, the sweep's reach, the throws, the shapes to punch |
| `Sim/ArmTimeline.cs` (new) | The phases and the landings of one visit, by seconds since its warning began |
| `Sim/ArmPlan.cs` (new) | The seeded plan of visits for a voyage, a crew size and a voyage length |
| `Tests/EditMode/KnockRulesTests.cs`, `PunchRulesTests.cs`, `ArmRulesTests.cs`, `ArmTimelineTests.cs`, `ArmPlanTests.cs` (new) | Unit tests from the design's numbers |
| `Net/Messages.cs` | `KnockMsg`, `PunchMsg`, `PunchedMsg`, `ArmStateMsg` |
| `Net/PlayerSync.cs` | The host tells one player to move; that window raises it |
| `Net/PropSync.cs` | `ById` and `HeldBy` become public (bodies unchanged) |
| `Game/PlayerController.cs` | Applies a knock to its own movement |
| `Game/Fists.cs` (new) | The F key, the gap, the pick, the request; the host's judgement and what a punch does |
| `Game/FistView.cs` (new) | The first-person fist, the flash, the thump and the whoosh, the other sailors' swing |
| `Game/CodeSounds.cs` (new) | Clips built in code and a small ring of sources to play them at a point |
| `Game/Sailors.cs` | A sailor's right-arm swing; the hand the fist borrows |
| `Game/Nibbler.cs` | Punched: knocked, dazed, wind-up lost, short rest. Shoved off its spot: short rest |
| `Game/ArmCrew.cs` (new) | Every window's arms: the host's visits, landings, points and plan; the state message |
| `Game/ArmView.cs` (new) | The stand-in segments per phase, the warning patch, the arm's four sounds, the shake on the slam |
| `Game/CameraRig.cs` | The shake, read from `GameSettings.CameraShake` |
| `Game/RunFlow.cs`, `Game/DinghyBuilder.cs`, `Game/Boot.cs` | Wiring; the plan drawn at cast-off |
| `Game/Copy.cs` | The F key in the controls hint |
| `Game/Scenarios/FistScenarios.cs`, `ArmScenarios.cs` (new, `partial class FixScenarios`), `FixScenarios.cs`, `RunScenarios.cs` | New rows; named new keys in `full-run` and `session-end-clean` |
| `tools/unity.ps1` | Five new rows in `$AllScenarios` |

Why these cuts differ from the brief's shape: none in order or count. One addition: the first-person fist and the sounds get their own two files (`FistView`, `CodeSounds`) instead of growing `Fists.cs` and `Carry.cs`, so a reviewer can reject the look without touching the rules.

---

### Task 1: The rules, pure

**Files:**
- Create: `Sim/KnockRules.cs`, `Sim/PunchRules.cs`, `Sim/ArmRules.cs`, `Sim/ArmTimeline.cs`, `Sim/ArmPlan.cs`, and the five test files above

**Interfaces:**
- Consumes: `Dinghy.HalfBeam` (1.5), `HalfLength` (3), `Gunwale` (0.8), `HoleSites`, `InFootprint`; `VoyageClock.Seconds` (300).
- Produces:
  ```csharp
  // Sim/KnockRules.cs
  public static class KnockRules
  {
      public const float FlatSpeed = 5.5f, UpSpeed = 2.5f;          // the tavern whack's
      public const float MaxFlatSpeed = 8f, MaxUpSpeed = 5f;        // (plan's choice) what one window will ever apply
      public static Vector3 Away(Vector3 from, Vector3 body);       // flat direction from -> body times FlatSpeed, y = UpSpeed
      public static Vector3 Clamp(Vector3 v);                       // non-finite -> zero; flat length <= MaxFlatSpeed; y in [0, MaxUpSpeed]
  }

  // Sim/PunchRules.cs
  public enum PunchTarget : byte { Nothing, Prop, Arm }
  public static class PunchRules
  {
      public const float GapSeconds = 0.7f, ReachM = 1.8f, ConeDeg = 20f;
      public const float HostMaxRangeM = 3.5f;
      public const float HostGapSlackSeconds = 0.15f;               // (plan's ruling) see Task 3
      public const float NibblerDazeSeconds = 1f;
      public const float NibblerKnockSpeed = 2.5f, NibblerKnockUp = 1.5f;   // (plan's choice) "about 2 m" in its dazed second
      public const float ShoveSpeed = 3f, ShoveUp = 1f;             // (plan's choice) "a gentle throw"; a throw is Carry.ThrowSpeed, 10
      public static bool Ready(float now, float lastPunchAt);       // now - lastPunchAt >= GapSeconds
      public static float FlatDistance(Vector3 a, Vector3 b);       // along the deck: x and z only
      // (controller's ruling) In reach: FlatDistance(eye, point) <= ReachM (the eye stands over the body, so this is the body's
      // distance along the deck; height does not count). In the cone: point != eye and angle(look, point - eye) <= ConeDeg.
      public static bool InCone(Vector3 eye, Vector3 look, Vector3 point);   // in reach and in the cone
      public static int Pick(Vector3 eye, Vector3 look, IReadOnlyList<Vector3> points);   // index of the InCone point nearest by FlatDistance, -1 for none
      public static bool HostAccepts(bool handsEmpty, bool swimming, bool outCold, float sinceLastAccepted, float distanceM);   // distanceM: a FlatDistance
      public static Vector3 Shove(Vector3 from, Vector3 to, float speed, float up);       // flat direction from -> to times speed, y = up
  }

  // Sim/ArmTimeline.cs
  public enum ArmPhase : byte { Warning, Up, Grip, SweepTell, SqueezeTell, Leaving, Gone }
  public enum ArmEnd : byte { None, Done, BeatenOff, Removed }      // Done: after the third squeeze. Removed: the voyage ended or was reset
  public enum ArmEventKind : byte { Slam, Sweep, Squeeze }
  public struct ArmEvent { public float At; public ArmEventKind Kind; }
  public static class ArmTimeline
  {
      public const float UpAt = 3f, SlamAt = 4f;
      public const float FirstSweepTellAt = 8f, FirstSqueezeTellAt = 12f, CycleSeconds = 8f;
      public const float SweepTellSeconds = 1f, SqueezeTellSeconds = 1.2f;
      public const int Squeezes = 3;
      public const float LetGoAt = 29.2f;                           // the third squeeze's landing
      public const float LeaveSeconds = 1.5f;                       // (plan's choice) sliding back into the sea; it does nothing meanwhile
      public static readonly ArmEvent[] Events;                     // the seven landings, in time order
      public static int LandingsDue(float t);                       // how many Events have At <= t
      public static ArmPhase PhaseAt(float t, float endedAt = -1f); // endedAt >= 0: it let go then (seconds since the warning began)
      public static bool Punchable(float t, float endedAt = -1f);   // from SlamAt until it lets go
  }

  // Sim/ArmRules.cs
  public static class ArmRules
  {
      public const int BasePoints = 3, PointsPerPlayer = 2, MaxPoints = 12;
      public const float LieInM = 1.5f, AcrossM = 0.8f, SweepReachM = 2.2f;
      public const float SlamScatterM = 0.6f, ScatterSpeed = 3f, ScatterUp = 2f;   // (plan's choice) loose things near the slam
      public const int PlaceCount = 4, PunchPointCount = 4, MaxAtOnce = 2;
      public static int PointsFor(int players);                     // players below 1 count as 1
      public static Vector3 RailPoint(int place);                   // (-1.5 or +1.5, 0.8, z)
      public static bool Starboard(int place);
      public static int SiteOf(int place);                          // the hull spot it squeezes
      public static int Opposite(int place);                        // the second arm's place in a two-arm visit
      public static bool InSlamStrip(int place, Vector3 p);         // height ignored
      public static bool InSlamScatter(int place, Vector3 p);       // the strip grown by SlamScatterM along the rail
      public static bool InSweep(int place, Vector3 p);             // flat distance to RailPoint <= SweepReachM and Dinghy.InFootprint(p)
      public static Vector3 SlamThrow(int place, Vector3 body);     // along the rail, away from the arm's centre line; KnockRules speeds
      public static Vector3 SlamScatter(int place, Vector3 at);     // the same direction at ScatterSpeed, y = ScatterUp
      public static Vector3 SweepThrow(int place, Vector3 body);    // KnockRules.Away(RailPoint(place), body)
      public static Vector3 PunchPoint(int place, int i);           // i in 0..3, from the rail inward
  }

  // Sim/ArmPlan.cs
  public struct ArmVisit { public float AtSeconds; public int Place; public bool Two; }   // AtSeconds: real seconds under way
  public static class ArmPlan
  {
      public const float QuietAtStartS = 60f, QuietAtEndS = 30f, GapS = 50f;   // on the full voyage (VoyageClock.Seconds)
      public const int TwoArmsFromVoyage = 5, TwoArmsFromPlayers = 4;
      public static int VisitsFor(int voyage);
      public static List<ArmVisit> Draw(int seed, int voyage, int players, float voyageSeconds);
  }
  ```

**Decisions the signatures do not carry:**
- **The four places (plan's choice;** the design leaves "which rail place goes with which hull spot" to the builder). Each sits 0.7 m along the rail from its spot, toward the nearer end of the boat, so the arm lies beside the hole it squeezes and never on it:

  | Place | Side | z | Hull spot (`Dinghy.HoleSites`) | `Opposite` |
  |---|---|---|---|---|
  | 0 | port (x = -1.5) | +1.9 | 0, at (-0.7, 0, 1.2) | 3 |
  | 1 | port | -1.2 | 2, at (-1.5, 0.1, -0.5) | 2 |
  | 2 | starboard (x = +1.5) | +1.5 | 3, at (1.5, 0.1, 0.8) | 1 |
  | 3 | starboard | -1.9 | 1, at (0.7, 0, -1.2) | 0 |

  `Opposite` is the diagonal (the other side and the other end), so a two-arm visit leaves deck out of both sweeps (plan's choice).
- The slam strip of a place: x from the rail to 1.5 m inboard (the centre line), z within 0.4 m of the place's z. `PunchPoint(place, i)`: 0.15, 0.55, 0.95 and 1.35 m in from the rail on the place's z, at heights 0.80, 0.65, 0.50 and 0.40 m (plan's choice: they sit on the drawn arm's back, so a player looking at the arm has one inside the 20 degree cone; with reach measured along the deck their height does not limit who can reach them).
- `SlamThrow`: z component +5.5 when the body is on the bow side of the place's z, -5.5 on the stern side, and toward z = 0 when exactly on it; y 2.5; x 0. `Away` with the body exactly over `from`: toward the centre line (x away from `from.x`'s sign; +z if `from.x` is 0).
- `PhaseAt(t)`: before 3 Warning (also for negative t); 3 to 4 Up; then Grip, except SweepTell for the 1 s before each sweep's landing and SqueezeTell for the 1.2 s before each squeeze's; from 29.2 Leaving for 1.5 s; then Gone. With `endedAt >= 0`: as above until `endedAt`, then Leaving for 1.5 s, then Gone.
- `HostAccepts`: true only when hands are empty, not swimming, not out cold, `distanceM <= 3.5` (a flat distance, the caller's `FlatDistance`), and `sinceLastAccepted >= GapSeconds - HostGapSlackSeconds`.
- `VisitsFor`: 0, 1, 1, 2 for voyages 1 to 4, then 3; below 1 counts as 1.
- `Draw` (one `System.Random(seed)`, in this order, so a seed's plan never depends on anything else): `k = voyageSeconds / VoyageClock.Seconds`; `n = VisitsFor(voyage)`; the free room is `(300 - 60 - 30) * k - (n - 1) * 50 * k`; draw n doubles, each times the free room, sort them ascending, and visit i is at `60 * k + sorted[i] + i * 50 * k`; then n places, each `rng.Next(4)`; then, when `voyage >= 5` and `players >= 4`, `rng.Next(n)` is the visit with `Two`. Empty when `voyageSeconds` is not a positive finite number or n is 0.

- [ ] **Step 1: Write the failing tests** (33 tests; `const float Eps = 1e-4f` where a float is compared).

```csharp
// KnockRulesTests (3)
[Test] public void TheWhacksSpeeds()                 // FlatSpeed == 5.5f; UpSpeed == 2.5f
[Test] public void AwayPointsFromThePlace()
// Away((-1.5, 0.8, 0), (0, 0.1, 0)) == (5.5, 2.5, 0);  Away((1.5, 0.8, 2), (1.5, 0.1, 0)) == (0, 2.5, -5.5);
// Away((-1.5, 0.8, 0), (-1.5, 0.1, 0)) == (5.5, 2.5, 0)   (straight under it: toward the centre line)
[Test] public void ClampKeepsItSane()
// Clamp((500, 500, 0)) == (8, 5, 0); Clamp((0, -3, 0)) == zero; Clamp((3, 2, 4)) == (3, 2, 4); Clamp((NaN, 1, 1)) == zero; Clamp((+Infinity, 0, 0)) == zero

// PunchRulesTests (8)
[Test] public void TheNumbers()                      // GapSeconds 0.7f; ReachM 1.8f; ConeDeg 20f; HostMaxRangeM 3.5f; NibblerDazeSeconds 1f
[Test] public void OnePunchEverySevenTenths()        // Ready(10f, 9.2f) true; Ready(10f, 9.4f) false; Ready(0.1f, float.NegativeInfinity) true
[Test] public void ConeAndReach()
// eye (0, 1.6, 0), look (0, 0, 1): (0, 1.6, 1.7) in; (0, 1.6, 1.9) out; 1 m away 19 degrees off in; 1 m away 21 degrees off out;
// (0, 1.6, -1) out; the eye itself out
[Test] public void ReachIsAlongTheDeckNotFromTheEye()
// eye (0, 1.6, 0), point (0, 0.2, 1.7): 1.7 m away along the deck, 1.4 m below the eye, 2.2 m from the eye. With look = (point - eye).normalized
// InCone is true; FlatDistance(eye, point) == 1.7 within Eps; the same point with look (0, 0, 1) is false (39 degrees below the view)
[Test] public void BeyondReachAlongTheDeckIsOut()
// eye (0, 1.6, 0): point (0, 0.2, 1.9) with look straight at it is false; point (0, 1.6, 1.9) with look (0, 0, 1) is false;
// Pick over { (0, 0.2, 1.9), (0, 0.2, 1.7) } with look straight at the second -> 1
[Test] public void PicksTheNearestInTheCone()
// same eye and look; points { (0,1.6,1.5), (0.1,1.6,0.9), (1.5,1.6,0.2), (0,1.6,2.5) } -> 1; an empty list -> -1; the last two alone -> -1
[Test] public void WhatTheHostRefuses()
// HostAccepts(true, false, false, 0.7f, 3.5f) true.  One thing wrong each time is false: hands full; swimming; out cold; distance 3.51f;
// sinceLast 0.5f.  sinceLast 0.56f is true (0.15 s of slack)
[Test] public void ShovePointsAway()
// Shove((0,0,0), (0,0.3,2), 3, 1) == (0, 1, 3); Shove((1,0,1), (1,5,1), 3, 1): flat length 3, y 1, every part finite

// ArmRulesTests (9)
[Test] public void PointsByCrewSize()                // 1 -> 5, 2 -> 7, 3 -> 9, 4 -> 11, 5 -> 12, 6 -> 12, 0 -> 5
[Test] public void FourPlacesTwoEachSide()
// PlaceCount == 4; RailPoint(p).x is -1.5 for exactly two places and +1.5 for two; y == 0.8; |z| <= 2.6; Starboard(p) == (x > 0);
// the four SiteOf values are 0, 1, 2 and 3, each once
[Test] public void EachPlaceBelongsToItsNearestSpot()
// for each p: SiteOf(p) is the index in Dinghy.HoleSites with the least flat (x, z) distance to RailPoint(p)
[Test] public void TheArmLiesBesideItsSpotNotOnIt()  // for each p: !InSlamStrip(p, Dinghy.HoleSites[SiteOf(p)])
[Test] public void SlamStripIsHalfTheDeckAndPointEightAcross()
// p = 1 (x -1.5, z0 = RailPoint(1).z): (-0.01, 0, z0) in; (0.01, 0, z0) out; (-1, 0, z0 + 0.39) in; (-1, 0, z0 + 0.41) out;
// (-1.6, 0, z0) out; (-1, 5, z0) in.  InSlamScatter: (-1, 0, z0 + 0.99) in; (-1, 0, z0 + 1.01) out
[Test] public void SweepReachesTwoPointTwo()
// p = 1, r = RailPoint(1): r + (0.3, 0, 2.15) in; r + (0.3, 0, 2.25) out; r + (-0.5, 0, 1) out (over the side); (1.4, 0, r.z) out (the far rail, 2.9 m)
[Test] public void ThrowsUseTheKnockSpeeds()
// SweepThrow(p, b) == KnockRules.Away(RailPoint(p), b) for p 0..3 and two bodies; p = 1: SlamThrow(1, (-1, 0.1, z0 + 0.2)) == (0, 2.5, 5.5);
// SlamThrow(1, (-1, 0.1, z0 - 0.2)) == (0, 2.5, -5.5); SlamThrow(1, (-1, 0.1, z0)).z == +5.5 (z0 is negative: toward midships);
// SlamScatter(1, (-1, 0.1, z0 + 0.2)) == (0, 2, 3)
[Test] public void PunchPointsLieAlongTheArm()
// for each p: 4 points, each InSlamStrip(p, point); heights within [0.3, 0.9]; point 0 nearest the rail; no two closer than 0.3 m;
// PunchRules.InCone(eye (point.x, 1.6, point.z + 1.7), look straight at the point, the point) is true
[Test] public void OppositeIsTheOtherSideAndTheOtherEnd()
// for each p: Starboard(Opposite(p)) != Starboard(p); sign of RailPoint(Opposite(p)).z != sign of RailPoint(p).z; Opposite(Opposite(p)) == p

// ArmTimelineTests (5)
[Test] public void LandingsInOrder()
// Events (At within Eps): (4, Slam) (9, Sweep) (13.2, Squeeze) (17, Sweep) (21.2, Squeeze) (25, Sweep) (29.2, Squeeze); exactly 7;
// LetGoAt == 29.2f; LandingsDue: 3.9 -> 0, 4.1 -> 1, 13.1 -> 2, 13.3 -> 3, 40 -> 7
[Test] public void PhaseThroughAVisit()
// -1 Warning; 2.9 Warning; 3.1 Up; 3.9 Up; 4.1 Grip; 7.9 Grip; 8.1 SweepTell; 8.9 SweepTell; 9.1 Grip; 11.9 Grip; 12.1 SqueezeTell;
// 13.1 SqueezeTell; 13.3 Grip; 16.1 SweepTell; 17.1 Grip; 20.1 SqueezeTell; 21.3 Grip; 24.1 SweepTell; 25.1 Grip; 28.1 SqueezeTell;
// 29.1 SqueezeTell; 29.3 Leaving; 30.6 Leaving; 30.8 Gone
[Test] public void PunchableFromTheSlamUntilItLetsGo()   // 3.9 false; 4.1 true; 8.5 true; 12.5 true; 29.1 true; 29.3 false
[Test] public void BeatenOffItLeavesAtOnce()
// PhaseAt(9.9f, 10f) Grip; PhaseAt(10.1f, 10f) Leaving; PhaseAt(11.4f, 10f) Leaving; PhaseAt(11.6f, 10f) Gone; Punchable(10.1f, 10f) false;
// Punchable(9.9f, 10f) true
[Test] public void EachTellLastsItsWarning()
// every Sweep event e: PhaseAt(e.At - 0.95f) SweepTell and PhaseAt(e.At - 1.05f) Grip; every Squeeze: PhaseAt(e.At - 1.15f) SqueezeTell
// and PhaseAt(e.At - 1.25f) Grip

// ArmPlanTests (8)
[Test] public void VisitsByVoyage()                  // 0 -> 0, 1 -> 0, 2 -> 1, 3 -> 1, 4 -> 2, 5 -> 3, 9 -> 3
[Test] public void TimesKeepTheEdgesAndTheGap()
// seeds 0..49, voyages 2..6, players 1 and 4, 300 s: Count == VisitsFor(voyage); ascending; first >= 60 - Eps; last <= 270 + Eps;
// each gap >= 50 - Eps; every Place in 0..3
[Test] public void AShortenedVoyageShrinksTheThreeMargins()
// seeds 0..49, voyage 5: 40 s: first >= 8 - Eps, last <= 36 + Eps, each gap >= 6.6666f - Eps;  150 s: 30, 135, 25
[Test] public void OneTwoArmVisitFromVoyageFiveWithFourPlayers()
// seeds 0..49: (voyage 5, players 4) and (6, 6): exactly one visit has Two; (5, 3), (4, 6), (2, 4): none
[Test] public void SameSeedSamePlan()                // Draw(7, 5, 4, 300) twice: equal field by field
[Test] public void DifferentSeedsDiffer()            // Draw(7, 5, 4, 300) and Draw(8, 5, 4, 300) are not equal
[Test] public void EveryPlaceAndBothEndsOfTheWindowTurnUp()
// seeds 0..199, voyage 2, players 1, 300 s: each place 0..3 at least 25 times; some visit before 100 s and some after 230 s
[Test] public void NoVoyageNoPlan()                  // Draw(1, 5, 4, 0f), Draw(1, 5, 4, float.NaN) and Draw(1, 1, 6, 300f) are all empty
```

- [ ] **Step 2: Run them and see them fail.** Run: `pwsh tools/unity.ps1 test`. Expected: a compile failure naming `KnockRules`.
- [ ] **Step 3: Write the five Sim files.**
- [ ] **Step 4: Run the tests.** Expected: `passed=143 failed=0 total=143`.
- [ ] **Step 5: Commit** in two commits, each with its tests and `.meta` files: `feat(sim): the punch's and the knock-back's rules`; `feat(sim): the arm's places, timeline and plan of visits`.

---

### Task 2: The knock-back

**Files:**
- Create: `Game/Scenarios/FistScenarios.cs` (`sealed partial class FixScenarios`, with `static void RegisterFists(Func<FixScenarios> get)`)
- Modify: `Net/Messages.cs` (the players section, after :26), `Net/PlayerSync.cs`, `Game/PlayerController.cs` (:64-66, :92-100, :209-224), `Game/Boot.cs` (`BuildPlayer`, :165-186), `Game/Scenarios/FixScenarios.cs` (:52-60, one line: `RegisterFists(get);`), `tools/unity.ps1`

**Interfaces:**
- Consumes: `KnockRules.Clamp`, `MaxFlatSpeed` (Task 1); `NetSession.To`, `OnClient<T>`; `PlayerSync.TryGetLastState`.
- Produces:
  ```csharp
  // Net/Messages.cs
  // Host to one player, reliable: move. That player's own window applies it to its own movement; nobody else hears it.
  public struct KnockMsg : IBroadcast { public Vector3 Velocity; }

  // Net/PlayerSync.cs
  public void HostKnock(int id, Vector3 velocity);   // host only, id must be in the session: sends KnockRules.Clamp(velocity)
  public event Action<Vector3> Knocked;              // in the window the knock was for: the clamped velocity
  public int KnocksSent { get; private set; }        // host; 0 again when the session ends

  // Game/PlayerController.cs
  public void Knock(Vector3 velocity);
  public int KnocksApplied { get; private set; }
  public float StaggerSpeed { get; }                 // the flat length of the stagger velocity right now
  ```

**What the code must do:**
- `PlayerSync` registers `session.OnClient<KnockMsg>` in `Awake` and raises `Knocked(KnockRules.Clamp(m.Velocity))` unless the clamped value is zero. `Boot.BuildPlayer` adds `players.Knocked += player.Knock;`.
- `PlayerController.Knock`: does nothing while `Swimming` or `Ashore`. Otherwise the flat part is added to the private `stagger` (the slosh velocity, :64) and the sum's flat length is capped at `KnockRules.MaxFlatSpeed`; the upward part is kept as a pending value that `Walk` applies as `vy = max(vy, pending)` after its grounded reset (:213-217), the way `jumpRequested` survives it (a plain `vy =` set between frames is overwritten by `vy = -1f` on the next grounded frame); `KnocksApplied` counts one. `TeleportToDeck` clears the pending value. Nothing is dropped from the hands; going over the side still drops through `WentOverboard` as today.
- Nothing else in `Walk`, `Swim` or the input changes. No allocation.

**Scenario `knock-back` (pair)**, row `@{ N = 'knock-back'; M = 'pair'; A = @{ LagMs = 100 } }`, after `overboard`. Sea intensity 0, not under way, `GameSettings.SloshExaggeration = 0f` in both windows for the run (put back, never saved). The host sends each knock with `players.HostKnock`; each window reports its own movement.

| Key | Passes when | Break that must fail it |
|---|---|---|
| `knockAlongTheDeckM` (joiner) | from (0, 0.1, -2.5), knocked (0, 2.5, 5.5): it has moved 2.3 to 3.8 m in +z when it stops (3.0 by arithmetic: 0.36 s in the air, then the stagger's 4 /s damping) | `Knock` adds half the flat part |
| `knockLiftM` (joiner) | its highest point in that knock is 0.15 to 0.30 m above where it stood (0.22 by arithmetic with the player's gravity of 14) | set `vy` directly in `Knock` (the grounded reset eats it) |
| `joinerPinnedAtTheFarRail` (joiner) | from (-1.0, 0.1, 0), knocked (5.5, 2.5, 0): 1.5 s later x is within 0.15 m of 1.1, on deck, not swimming | none needed: the walls already stop a player; report x |
| `joinerKnockSeenOnHostM` (host) | the host's drawn copy of the joiner moved at least 1.5 m within 2 s of that knock | none needed: the existing pose sync; report it |
| `hostKnocked` (host) | `HostKnock(NetSession.HostId, (0, 2.5, 5.5))` from (0, 0.1, -2.5): the host's own player moves 2.3 to 3.8 m and `KnocksApplied` rose by 1 | `HostKnock` skips `HostId` |
| `onlyTheNamedPlayerMoves` (both) | during the host's own knock the joiner's `KnocksApplied` does not change, and the other way round | send with `ToAll` |
| `swimmerIsNotKnocked` (joiner) | the joiner in the sea beside the hull: a knock leaves `KnocksApplied` unchanged and it moves under 0.2 m in 1 s | drop the `Swimming` test in `Knock` |
| `twoKnocksAtOnceStayCapped` (joiner) | two `HostKnock(joiner, (0, 2.5, 5.5))` in one host frame: on the frame after both arrived `StaggerSpeed` is 7 to 8.05 | drop the cap in `Knock` |
| `badKnockIsClamped` (joiner) | `session.To(joiner, new KnockMsg { Velocity = (NaN, 0, 0) })`: `KnocksApplied` unchanged; then `(500, 500, 0)`: `StaggerSpeed <= 8.05` and the peak height under 1.2 m | `PlayerSync` raises `m.Velocity` unclamped |
| `heldThingStaysInHand` (joiner) | holding a tape roll through the pinned knock: still held 2 s later | none needed: nothing lets go on a knock; report it |

- [ ] **Step 1: Write the scenario, its registration and the row.** `pwsh tools/unity.ps1 build`, then `pwsh tools/unity.ps1 pair knock-back -LagMs 100`. Expected: a compile failure naming `HostKnock`.
- [ ] **Step 2: Write `KnockMsg`, the three `PlayerSync` members, the three `PlayerController` members and the wiring.**
- [ ] **Step 3: Run it** with art and with `-Greybox`. Expected: `OK: pair knock-back` both times.
- [ ] **Step 4: Show each key failing under its break.**
- [ ] **Step 5: The rows that move a player.** `pwsh tools/unity.ps1 test` (143), then `pwsh tools/unity.ps1 all -Only overboard,slosh,shove,input-idle,net-carry,controller-gaps`. Any failure is a finding.
- [ ] **Step 6: Commit:** `feat(net): the host can tell one player's window to move`; `feat(game): a player's own window applies a knock-back`; `test(game): knock-back`.

---

### Task 3: The punch, rules and effects

**Files:**
- Create: `Game/Fists.cs`
- Modify: `Net/Messages.cs`, `Net/PropSync.cs` (:153, :156: `internal` to `public`, nothing else), `Game/Nibbler.cs` (:398-401, :436-440), `Game/Boot.cs` (`BuildPlayer`, and `BuildDinghy` after :239), `Game/Copy.cs` (:15-17), `Game/Scenarios/FistScenarios.cs`, `tools/unity.ps1`

**Interfaces:**
- Consumes: `PunchRules` (Task 1); `PlayerSync.TryGetLastState`; `PropSync.All`, `ById`, `HeldBy`; `NibblerCrew.IsNibblerId`, `ById`; `Nibbler.Dazed`, `StunSeconds`; `Carry.Held`; `PlayerController.Eye`, `LookDirection`, `Swimming`, `Ashore`, `Frozen`, `InputEnabled`, `CursorJustLocked`.
- Produces:
  ```csharp
  // Net/Messages.cs
  // Client to host, reliable: I threw a punch and my window says it landed on this. Kind is a PunchTarget; Target is a prop id
  // or an arm id (unused for Nothing). The host checks what it can from its own records and applies the result.
  public struct PunchMsg : IBroadcast { public byte Kind; public int Target; }
  // Host to all, reliable, once for every punch it accepted: who swung, what it landed on by the host's judgement (Nothing: a
  // miss), and where.
  public struct PunchedMsg : IBroadcast { public int Player; public byte Kind; public int Target; public Vector3 At; }

  // Net/PropSync.cs
  public NetProp ById(int id);
  public NetProp HeldBy(int player);

  // Game/Fists.cs   [DefaultExecutionOrder(20)] [RequireComponent(typeof(PlayerController))], on the local body beside Carry
  public sealed class Fists : MonoBehaviour
  {
      public const KeyCode PunchKey = KeyCode.F;
      public static Fists Local { get; private set; }
      internal NetSession Session; internal PropSync Props; internal PlayerSync Players; internal Carry Carry;
      internal NibblerCrew Nibblers;                 // null in the netlab scene
      public bool TryPunch();                        // the F key and scenarios; true when a punch was thrown and sent
      public bool Aim(out PunchTarget kind, out int id, out Vector3 at);   // what a punch thrown now would land on
      public int Thrown { get; private set; }        // punches this window has thrown
      public int HostAccepted { get; private set; }  // host
      public int HostRefused { get; private set; }   // host
      // Every window, once per punch: at once in the puncher's own window (from its own pick), and in every other window when
      // the host's PunchedMsg arrives. (player, what it landed on, its id, where)
      public event Action<int, PunchTarget, int, Vector3> Swung;
  }

  // Game/Nibbler.cs
  internal void HostPunched(Vector3 velocity);       // host: knocked away, wind-up lost, dazed, then the short rest
  public int TimesPunched { get; private set; }      // host
  ```

**What the code must do:**
- **The key.** `Fists.Update`: with `player.InputEnabled`, the cursor locked and not `CursorJustLocked`, `Input.GetKeyDown(PunchKey)` calls `TryPunch()`.
- **`TryPunch`** returns false, sending nothing, when not in a session, `Carry.Held != null` (with something in your hands F does nothing), `Swimming`, `Ashore`, `Frozen`, or `!PunchRules.Ready(Time.time, lastPunchAt)`. Otherwise it stamps `lastPunchAt`, counts `Thrown`, takes `Aim`, sends `PunchMsg` reliably, and raises `Swung` for the local player at once.
- **`Aim`** gathers candidate points into lists made once and reused: every prop in `Props.All` whose `Mode` is `Free` and `Holder` is -1, at `transform.position`. `PunchRules.Pick(player.Eye, player.LookDirection, points)` chooses (reach along the deck from the body, the cone from the eye: the controller's ruling, Global Constraints); none gives `Nothing` at `Eye + LookDirection * ReachM`. Anything in someone's hands, jammed, stowed, floating or flying on a hook is not a candidate, and neither is a crew member (nothing here can aim at a player): the punch passes to the next thing in the cone or is a miss **(plan's choice** for "it lands on ... nothing happens").
- **The host** (`Session.OnHost<PunchMsg>`, registered in `Start`): from `Players.TryGetLastState(sender, ...)` and `Props.HeldBy(sender)` it calls `PunchRules.HostAccepts(handsEmpty, swimming, false /* stage 2: out cold */, Time.time - lastAccepted[sender], distance)`, the distance being `PunchRules.FlatDistance` from the sender's body to the named prop's body (along the deck, height ignored; 0 for `Nothing`; an unknown id counts as `Nothing`). A sender with no known position is refused. Refused: `HostRefused` counts one and nothing is sent. Accepted: `lastAccepted[sender]` is stamped (a miss uses up the gap too), `HostAccepted` counts one, and:
  - a Nibbler's prop that is `Free` with holder -1: `Nibblers.ById(id).HostPunched(PunchRules.Shove(senderBody, propPos, NibblerKnockSpeed, NibblerKnockUp))`;
  - any other prop that is `Free` with holder -1 and not kinematic: its `linearVelocity` becomes `PunchRules.Shove(senderBody, propPos, ShoveSpeed, ShoveUp)`;
  - anything else (held, jammed, stowed, floating, hooking): nothing happens and the kind sent on is `Nothing`.
  Then `Session.ToAll(new PunchedMsg { ... }, true)`. `lastAccepted` forgets a player who leaves and empties when the session ends.
- **Every window** (`Session.OnClient<PunchedMsg>`): raises `Swung` unless `m.Player` is the local player (its own window already did).
- **`Nibbler.HostPunched`**: only for a prop that is `Free` with holder -1. It enters `NibblerPhase.Held` with no holder (the existing dazed state: a wind-up ends there unpunched, and `Dazed` is true so nobody grabs it), sets `stun = PunchRules.NibblerDazeSeconds`, sets the body's velocity, counts `TimesPunched`. The existing `case NibblerPhase.Held` (:398-401) then runs the daze out and takes `EnterHiding(shortRest: true)`. `// stage 2: a lunge and anger end here.`
- **The shove's short rest** (design 5.2, last bullet): `Nibbler.cs:438` becomes `EnterHiding(shortRest: true)`. Both rests draw one number, or none with `FastRest`, so no seed's picks move.
- **(plan's ruling) The host's gap has 0.15 s of slack.** The design has the host refuse a punch when "the 0.7 seconds [are] not up". A joiner's punches thrown 0.7 s apart can reach the host less than 0.7 s apart, so as written the host would refuse honest punches under lag. The puncher's own window enforces 0.7 s exactly; the host refuses under 0.55 s.
- **Copy:** line two of `Copy.ControlsHint` becomes `"Left mouse grab or drop, right mouse throw, F punch with empty hands, G stow or take out the harpoon, Esc frees the mouse\n"`, with `// TODO(joel): placeholder words for the punch key (Fists.PunchKey), the agent's.` above it. No prompt line is added.
- `Boot`: `BuildPlayer` adds `Fists` after `Carry` and sets `Session`, `Props`, `Players`, `Carry`; `BuildDinghy` sets `Nibblers` once the crew exists.

**Existing rows, by reading (confirm by running, Step 5):** the only step that shoves a Nibbler off its spot is `nibbler` 1b (`NibblerScenarios.cs:181-205`), which runs with `NibblerCrew.FastRest = true`, where both rests are 3 s; its key `shovedAwayCancelsPunch` asserts the cancel and not the rest. `nibbler-opening` and `nibbler-struggle` run real rests and shove nothing. No existing row presses F (scripted windows have `InputEnabled` false) and stage 1 leaves E alone. So no existing assertion is expected to change; if one does, stop and report.

**Scenario `punch` (pair)**, row `@{ N = 'punch'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 200 } }`, after `nibbler-struggle`. Sea intensity 0, under way (`sim.HostCastOff()`), bilge kept dry, one Nibbler on voyage one (`crew.HostSpawn(1, 1)`), `NibblerCrew.FastRest = false`, a pinned seed. Punches go through `Fists.Local.TryPunch()` after `player.LookAt`; "straight" means `session.ToHost(new PunchMsg { ... }, true)` past the window's own checks. Where a step has another player hold the Nibbler for longer than 4 s, set `NibblerCrew.StruggleSeconds` high for that step and put it back.

| Key | Passes when | Break that must fail it |
|---|---|---|
| `looseThingShoved` | host, empty hands, a bung set on open deck 1.5 m ahead and looked at (2.1 m from the eye: in reach only because reach is along the deck): `Aim` gives `Prop` and its id, `TryPunch()` true and the bung is 0.5 m or more from where it lay within 1.5 s, still `Free`, held by nobody | the host skips the velocity for a plain prop |
| `shoveSpeedMps` | its flat speed on the physics step after the punch: 2.5 to 3.5 | `ShoveSpeed` 10 |
| `fullHandsDoNothing` | holding a tape roll: `TryPunch()` false, `Thrown` unchanged, `HostAccepted` unchanged | drop the hands test in `TryPunch` |
| `gapIsSevenTenths` | a second `TryPunch()` 0.3 s after one is false; one 0.75 s after is true | `Ready` always true |
| `missSwingsOnly` | looking at the sky with a bung lying 0.5 m from the host's feet (inside the reach, outside the cone): `Aim` gives `Nothing`, `TryPunch()` true, `HostAccepted` +1, and neither that bung nor any other loose prop moves more than 0.02 m in 1 s | `Pick` ignores the cone |
| `beyondReachIsAMiss` | a bung 2.0 m ahead along the deck, looked at straight: `Aim` gives `Nothing` and the bung does not move after `TryPunch()`; from 1.7 m `Aim` gives it | `ReachM` 5 |
| `nibblerKnockedM` | the Nibbler loose at mid-deck, punched along the boat's length with room: 1 s later it is 1.5 to 2.5 m from where it stood, on deck, not a floater | `NibblerKnockSpeed` 0 |
| `punchedNibblerIsDazed` | 0.3 s after the punch `Dazed` is true and a `TryGrab` at it is refused; it is `Hiding` 0.9 to 1.3 s after the punch; `TimesPunched` rose by 1 | `HostPunched` does not set `stun` |
| `punchLosesTheWindUp` | punched in a wind-up: its phase left `WindUp` within 0.1 s (host time) of the punch, `Punches` unchanged, and the target site unchanged 3 s after the wind-up began | `HostPunched` only sets the velocity |
| `restAfterPunchS` | from that punch to its next `Walking`: 4.9 to 9.6 s (the dazed second, then 4 to 8) | `:400` takes the full rest |
| `shovedOffItsSpotRestsShortS` | shoved off its spot by velocity in a wind-up, as `nibbler` 1b does: its next `Walking` is 3.9 to 8.6 s after the cancel (16 to 24 before this branch) | `:438` back to `EnterHiding()` |
| `joinerPunchLands` (host, timed by wall clock) | the joiner aims at the Nibbler (`Aim` gives `Prop` and its id in the joiner's window) and punches: on the host it is dazed within 0.5 s | the host handler returns for a sender other than `HostId` |
| `joinerSeesTheHostsPunch` (joiner) | `Swung` fires in the joiner's window with the host's id and `Prop` within 0.5 s of a host punch that landed, and with `Nothing` for the host's miss | the host skips `ToAll` |
| `heldThingNotATarget` | the joiner holds the Nibbler 1 m in front of the host, the host looks at it: `Aim` does not give that prop; after `TryPunch()` the joiner still holds it 1 s later | `Aim` takes held props |
| `hostRefusesAPunchOnAHeldThing` | the joiner sends a `PunchMsg` straight for a crate the host is holding, from 1 m: the host's `Swung` for that punch names `Nothing`, the holder is unchanged and the crate is still in the host's hands 1 s later (the `Swung` kind is what the break changes: the hold spring overwrites a velocity set on a held prop) | the host skips the holder test |
| `hostRefusesFarPunch` | the joiner, 4.5 m along the deck from a bung, sends one straight: the bung moves under 0.02 m, `HostRefused` +1 | `HostMaxRangeM` 35 |
| `hostRefusesFastPunch` | two straight from the joiner 0.1 s apart at a bung in reach: `HostAccepted` +1 and `HostRefused` +1 | the host ignores the gap |
| `hostRefusesFullHands` | the joiner holding a tape roll sends one straight at a bung in reach: refused, the bung does not move | the host skips the hands test |
| `hostRefusesASwimmer` | the joiner in the sea within 3.5 m of a bung by the rail sends one straight: refused | the host skips the swimming test |
| `jammedAndFloatingNotTargets` | a crate jammed in a leaking hole, and a crate afloat 1 m off the rail, each looked at straight from within 1.8 m along the deck: `Aim` gives neither | `Aim` ignores `Mode` |
| `crewMemberNotATarget` | the host looks at the joiner's sailor from 1 m and punches: `Aim` gives `Nothing`; the joiner's `KnocksApplied` and position do not change | none needed: nothing can aim at a player; report it |

- [ ] **Step 1: Write the scenario and the row.** Build. Expected: a compile failure naming `Fists`.
- [ ] **Step 2: Write the two messages, the two `PropSync` visibility changes, `Fists`, `HostPunched`, the `:438` change, the copy and the wiring.**
- [ ] **Step 3: Run it** with art and with `-Greybox`: `pwsh tools/unity.ps1 pair punch -LagMs 100 -TimeoutSec 200`. Expected: `OK: pair punch` both times. Before the first run, read `game/ProjectSettings/DynamicsManager.asset` and state its `m_Gravity` in the report: the rigidbodies' gravity was not read when `NibblerKnockSpeed` (2.5) and `NibblerKnockUp` (1.5) were chosen, so do not assume 9.81. Then tune `NibblerKnockSpeed`, and nothing else, until `nibblerKnockedM` measures 1.5 to 2.5 m, and report the old and new values (no change is also a result to report).
- [ ] **Step 4: Show each key failing under its break.**
- [ ] **Step 5: The rows that hold, shove or sync a Nibbler or a prop.** `pwsh tools/unity.ps1 test` (143), then `pwsh tools/unity.ps1 all -Only nibbler,nibbler-loop,nibbler-two,nibbler-opening,nibbler-struggle,net-carry,net-contend,fixes,salvage-hands,knock-back`. Any failure is a finding.
- [ ] **Step 6: Commit:** `feat(net): punch messages, and props found by id from the game`; `feat(game): F with empty hands punches, and the host judges it`; `feat(game): a punched Nibbler is knocked away and dazed, and a shove off its spot buys the short rest`; `test(game): punch`.

---

### Task 4: The punch, what you see and hear

**Files:**
- Create: `Game/FistView.cs`, `Game/CodeSounds.cs`, `docs/art/review/fists-and-the-arm/` (two pictures)
- Modify: `Game/Sailors.cs` (`Sailor` :99-124, `Move` :412-489), `Game/Boot.cs` (`BuildPlayer`), `Game/Scenarios/FistScenarios.cs`

**Interfaces:**
- Consumes: `Fists.Swung`, `Fists.Local` (Task 3); `Sailors.Instance`; `CameraRig.Camera`; `PlayerSync.AvatarOf`; `Nibbler.AlarmMaterial` as the pattern for a material made in code; `Nibbler.GiggleClip` as the pattern for a clip.
- Produces:
  ```csharp
  // Game/CodeSounds.cs   every clip is built once, in code, mono at 44100 Hz; noise comes from a System.Random with a fixed seed
  internal static class CodeSounds
  {
      internal static AudioClip Thump { get; }      // about 0.12 s: a sine falling 140 to 60 Hz with a 20 ms noise burst at the front, peak 0.6
      internal static AudioClip Whoosh { get; }     // about 0.18 s: low-passed noise under a bell envelope, peak 0.3
      internal static void PlayAt(AudioClip clip, Vector3 at, float volume);   // the next of a ring of 8 sources made once (3D, the giggle's roll-off)
      internal static int Played(AudioClip clip);   // times PlayAt has started this clip in this window
      internal static float Peak(AudioClip clip);   // its largest sample, for checks
  }

  // Game/Sailors.cs
  internal const float SwingSeconds = 0.3f;
  internal void Swing(int id);                      // starts this player's right-arm swing in this window
  internal int SwingsOf(int id);
  internal Transform SwingPartOf(int id);           // ArmR with a model; the grey-box fist sphere without
  internal bool TryGetHand(int id, out Mesh mesh, out Material material);   // HandR's mesh and the material it draws now; false without a model

  // Game/FistView.cs   on the Camera object, [DefaultExecutionOrder(110)] so it runs after CameraRig
  public sealed class FistView : MonoBehaviour
  {
      public const float JabSeconds = 0.3f, FlashSeconds = 0.12f;
      public static FistView Local { get; private set; }
      internal Fists Fists; internal NetSession Session;
      public Transform Fist { get; }                // the first-person fist, a child of the camera
      public bool FistShown { get; }
      public Transform Flash { get; }               // the latest flash
      public bool FlashShown { get; }
  }
  ```

**What the code must do (plan's choices; the design leaves "how the fist is drawn, how the arm swings, how every sound is made" to the builder):**
- **The fist.** One object under the camera, hidden at rest. On the local player's `Swung` it takes, with art, the local sailor's `HandR` mesh and current material (`Sailors.TryGetHand`, read at each jab so a change of colour follows), and in grey box a 0.14 m sphere in `Mats/Avatar`; it travels from low right of the view to 0.45 m ahead of the camera and a little below centre in the first 0.08 s and back in the rest of `JabSeconds`, then hides. No collider.
- **The swing others see.** `Sailors.Swing(id)`: with a model, for `SwingSeconds` the right arm (`ArmR`, `ForearmR`) is driven forward and up to about 100 degrees and back, blended over the pendulum the way the holding pose is (:460-476); in grey box a 0.14 m sphere under that sailor's capsule shows at chest height 0.6 m ahead for the same time. `FistView` calls it on `Swung` for every player but the local one.
- **Sound and flash, in every window on `Swung`:** landed on a prop or an arm: `CodeSounds.PlayAt(Thump, at, 0.6f)` and a flash at `at` (an unlit pale-yellow sphere growing from 0.1 to 0.3 m over `FlashSeconds`, then hidden; a ring of 3 made once); a miss: `PlayAt(Whoosh, at, 0.4f)` and no flash.
- The puncher's own window plays all of it at once from its own pick and does not wait for the host **(plan's choice:** on a lagging connection the thump would otherwise trail the key press; the cost is a thump for a punch the host then refuses).
- Per frame: no allocation, no `GetComponent`.

**Keys**, added to the `punch` row:

| Key | Passes when | Break that must fail it |
|---|---|---|
| `fistJabsIntoView` | on the frame after the host's `TryPunch()`, `FistShown` is true and the fist's centre is inside the camera's view (viewport x and y in 0 to 1, in front of the near plane); it is hidden again 0.25 to 0.45 s later | `FistView` ignores `Swung` for the local player |
| `fistIsTheSailorsHandUnlessGreybox` | with art the fist draws `TryGetHand`'s mesh and material; in grey box a sphere | never take the hand's mesh |
| `otherSeesTheSwing` (joiner) | when the host punches, `SwingsOf(host)` rises by 1 within 0.5 s and, during `SwingSeconds`, `SwingPartOf(host)` is more than 40 degrees from its pose just before (art), or active (grey box) | `FistView` does not call `Swing` |
| `hitThumpsMissWhooshes` (both) | a punch that lands: `Played(Thump)` +1 and `Played(Whoosh)` unchanged; a miss: the reverse | play `Whoosh` for both |
| `punchClipsAreAudible` | each of the two: 0.05 to 0.5 s long, `Peak` 0.2 to 1.0 | fill the clip with zeros |
| `flashAtTheContact` (both) | a hit: `FlashShown` within 0.3 m of the thing punched, for 0.05 to 0.3 s; a miss: none | never show it |

- [ ] **Step 1: Add the six keys.** Build and run `pwsh tools/unity.ps1 pair punch -LagMs 100 -TimeoutSec 200`. Expected: a compile failure naming `FistView`.
- [ ] **Step 2: Write `CodeSounds`, the four `Sailors` members, `FistView` and the wiring.**
- [ ] **Step 3: Run it** with art and with `-Greybox`. Expected: `OK: pair punch` both times.
- [ ] **Step 4: Show each key failing under its break.**
- [ ] **Step 5: Pictures**, with art and in grey box: the host's view mid-jab at a Nibbler (`punch-fist`), and the joiner's view of the host's sailor mid-swing with the flash (`punch-seen`). Open each PNG and describe what is in it. Copy them to `docs/art/review/fists-and-the-arm/`.
- [ ] **Step 6: The rows that draw a sailor.** `pwsh tools/unity.ps1 all -Only looks,art-slice,tavern-room,tavern-signon` and the same with `-Greybox`. Any failure is a finding.
- [ ] **Step 7: Commit:** `feat(game): sounds built in code, a thump and a whoosh`; `feat(game): the fist in first person, the sailor's swing, and the flash where a punch lands`; `test(game): punch, what you see and hear`.

---

### Task 5: The arm, the host's logic and the net

**Files:**
- Create: `Game/ArmCrew.cs`, `Game/Scenarios/ArmScenarios.cs` (`sealed partial class FixScenarios`, with `static void RegisterArm(Func<FixScenarios> get)`)
- Modify: `Net/Messages.cs`, `Game/Fists.cs`, `Game/DinghyBuilder.cs` (a new `AddArms` beside `AddSalvage`, :208-219), `Game/Boot.cs` (`BuildDinghy`, after :245), `Game/Scenarios/FixScenarios.cs` (:52-60, one line), `tools/unity.ps1`

**Interfaces:**
- Consumes: `ArmRules`, `ArmTimeline`, `ArmPhase`, `ArmEnd`, `ArmEventKind` (Task 1); `PlayerSync.HostKnock`, `KnocksSent`, `TryGetLastState` (Task 2); `Fists` and `PunchMsg` (Task 3); `SimSync.SeaTime`, `Sailing`, `HostHit`, `PhaseChanged`, `HostWasReset`; `PropSync.All`.
- Produces:
  ```csharp
  // Net/Messages.cs
  // Host to all, reliable, whenever an arm starts, loses a point or lets go. StartedAt and EndedAt are the host's sea time
  // (SimSync.SeaTime); every window works the phase out from its own copy of that clock. End is an ArmEnd.
  public struct ArmStateMsg : IBroadcast { public int Id; public byte Place; public float StartedAt; public byte Points, MaxPoints; public byte End; public float EndedAt; }

  // Game/ArmCrew.cs   on the Net object, like SalvageCrew
  public sealed class ArmCrew : MonoBehaviour
  {
      public sealed class Arm
      {
          public int Id, Place, Points, MaxPoints;
          public float StartedAt, EndedAt;           // sea time; EndedAt only when End != None
          public ArmEnd End;
          public int Landed;                         // how many of ArmTimeline.Events this window has passed for it
          public int Squeezes;                       // host: squeezes landed
      }
      public static ArmCrew Instance { get; private set; }
      internal NetSession Session; internal PropSync Props; internal PlayerSync Players;
      public bool Auto;                              // visits from the plan (Task 7); false in an -autotest run until a scenario sets it
      public IReadOnlyList<Arm> All { get; }         // every arm this window knows, until its phase is Gone
      public Arm ById(int id);
      public float TimeOf(Arm a);                    // SimSync.SeaTime - a.StartedAt
      public ArmPhase PhaseOf(Arm a);                // Gone for End == Removed; else ArmTimeline.PhaseAt(TimeOf(a), ended ? a.EndedAt - a.StartedAt : -1)
      public bool Punchable(Arm a);
      public Arm HostStartVisit(int place, int points);   // null unless hosting, sailing, place in 0..3 and free, fewer than ArmRules.MaxAtOnce aboard
      public bool HostPunch(int armId);              // one point off; at none it lets go at once (BeatenOff). False if it cannot be punched now
      public void HostRemoveAll();                   // every arm Removed, every window told
      public event Action<Arm> Started, Flinched, Ended;        // every window
      public event Action<Arm, ArmEventKind> Landed;            // every window, as its own clock passes each landing of an arm still aboard
  }

  // Game/Fists.cs
  internal ArmCrew Arms;                             // null in the netlab scene

  // Game/DinghyBuilder.cs
  public static ArmCrew AddArms(GameObject net, PropSync props, PlayerSync players);
  ```

**What the code must do:**
- **(plan's choice) The arm's clock is the sea clock.** `SimSync.SeaTime` runs in every window and a joiner's copy is eased to the host's, so "the phase and the time, which every window knows" needs no new clock. A window never restarts an arm's clock: `StartedAt` is whatever the host sent.
- **The host, each physics step while hosting:** if the boat is not `Sailing`, every arm is removed (`HostRemoveAll`) **(plan's ruling:** the design resets the arm on Sail Again, on sinking and at session end; it must also go on arrival, or a squeeze could land under the pay screen**)**. Otherwise, for each arm with `End == None`, while `arm.Landed < ArmTimeline.LandingsDue(TimeOf(arm))` it applies `ArmTimeline.Events[arm.Landed++]`:
  - **Slam:** every player in the session the host has on deck (`TryGetLastState`, not swimming, `Dinghy.InFootprint`) and `ArmRules.InSlamStrip`: `Players.HostKnock(id, ArmRules.SlamThrow(place, pos))`. `// stage 2: the slam takes 2 health here.` Every prop that is `Free`, held by nobody, not kinematic and `InSlamScatter`: its velocity becomes `ArmRules.SlamScatter(place, pos)`.
  - **Sweep:** every such player `InSweep`: `HostKnock(id, ArmRules.SweepThrow(place, pos))`. `// stage 2: the sweep takes 1 health here.` Every such prop `InSweep`: its velocity becomes `SweepThrow`. Nibblers are props and are thrown like the rest; nothing else is done to them.
  - **Squeeze:** `SimSync.Instance.HostHit(ArmRules.SiteOf(place))`, so a fix soaks it exactly as it soaks a Nibbler's punch and a jammed prop is knocked out by the existing path. After the third, `End = Done`, `EndedAt = StartedAt + ArmTimeline.LetGoAt`.
- `HostPunch`: refused unless `End == None` and `ArmTimeline.Punchable(TimeOf(arm))`. One point off; at none `End = BeatenOff`, `EndedAt = SeaTime`, so no later landing is applied **(plan's ruling:** the design says "beaten off before 12 seconds, it never squeezes"; the squeeze lands at 13.2 s, and an arm at no points any time before a landing never makes it**)**. Every change sends `ArmStateMsg` to all.
- **Every window** (the host's own included): `ArmStateMsg` creates the arm if the id is new and `End` is `None`, else updates it; `Started`, `Flinched` (points fell) and `Ended` (`End` left `None`) fire accordingly. A message with a place of 4 or more, a non-finite time, or that would make a third arm in a window is ignored. Each frame a window raises `Landed` for each landing its own clock passes while the arm is aboard, and drops an arm whose phase is `Gone`. `SimSync.HostWasReset` (host) calls `HostRemoveAll`; `Session.SessionEnded` clears this window's arms.
- No message is sent to a joiner on joining: the run closes joins while a voyage is under way, and a scenario starts visits after its joiner is in.
- **`Fists` gains the arm as a target.** `Aim` adds, for each arm with `Arms.Punchable(a)`, its four `ArmRules.PunchPoint(a.Place, i)`; a pick among them is `PunchTarget.Arm` with the arm's id. The host's distance is `PunchRules.FlatDistance` from the sender's body to the nearest of that arm's punch points (along the deck, like every punch); accepted, it calls `Arms.HostPunch(id)`, and a false sends the punch on as `Nothing`.
- **(plan's ruling) An arm is offered as a target only to a puncher standing inside its sweep.** `Aim` adds an arm's points only when `ArmRules.InSweep(a.Place, transform.position)`. With reach measured along the deck (1.8 m) the tip's punch point (1.35 m in from the rail) could otherwise be punched from a strip about 0.4 m wide against the far rail, 2.2 to 2.6 m from the rail point and so outside the sweep, and the design's "the sweep is the reason not to stand still" would be false there. The host does not repeat this test (it refuses only what cannot be true by its own records: 3.5 m). Cost if wrong: from that strip a player looking at the tip gets a miss.
- `AddArms` sets the three fields; `Boot.BuildDinghy` calls it after `AddSalvage` and sets `fists.Arms`. `Auto = AutoTest.Arg("-autotest") == null`.
- The arm has no collider and nothing here makes one. Per step: no allocation.

**Scenario `arm` (pair)**, row `@{ N = 'arm'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 240 } }`, after `punch`. Sea intensity 0, under way, bilge kept dry, no Nibblers (`crew.HostSpawn(0)`) except where a step spawns one. Times are seconds since `HostStartVisit`, on the host's game clock. Three visits:

**Visit 1, place 1 (port aft, spot 2, sound), 7 points, nobody punches.** The host stands in the slam strip; the joiner stands 1.8 m from the rail point, outside the strip.

| Key | Passes when | Break that must fail it |
|---|---|---|
| `nothingBeforeTheSlam` | until 3.8 s: no knock sent, no site changed, no prop moved | apply the slam at `UpAt` |
| `slamLandsAtS` | the host's `Landed(Slam)`: 3.9 to 4.2 | `SlamAt` 6 |
| `slamThrowsThePlayerUnderIt` | the host's own `KnocksApplied` +1 at the slam and it ends 1 m or more along the rail from the strip; the joiner is not knocked by the slam | the slam uses `InSweep` |
| `slamScattersLooseThings` | a bung laid in the strip has moved 0.5 m or more 1 s after the slam; one 2.5 m along the rail has moved under 0.05 m | skip the props at the slam |
| `joinerSwept` (joiner, wall clock) | at the first sweep (8.9 to 9.2 s on the host) the joiner's `KnocksApplied` rises within 0.5 s and it ends 1.0 m or more farther from the rail point | the sweep knocks only `HostId` |
| `sweepReachIsTwoPointTwo` | at the second sweep (16.9 to 17.2 s): the joiner 2.0 m from the rail point is knocked, the host 2.5 m from it is not | `SweepReachM` 5 |
| `swimmerInReachIsNotSwept` | at the third sweep (24.9 to 25.2 s) the joiner is in the sea within 2.2 m (flat) of the rail point and the host out of reach: `KnocksSent` unchanged | the sweep skips the swimming test |
| `squeezesLandAtS` | spot 2 changes at 13.0 to 13.5, 21.0 to 21.5 and 29.0 to 29.5 s, and at no other time | `SqueezeTellSeconds` 3 |
| `leftAloneEndsLarge` | spot 2 goes `Intact`, `Cracked`, `Small`, `Large`; no other spot changes | stop after two squeezes |
| `letsGoAfterTheThird` | `End == Done`; both windows have no arm by 31.5 s | never set `Done` |
| `joinerPhasesMatch` (joiner, wall clock) | through visits 1 and 2, every change of `PhaseOf` in the joiner's window is within 0.3 s of the host's | a window stamps `StartedAt` with its own sea time on every `ArmStateMsg` |

**Visit 2, place 0 (port fore, spot 0).** Before it: spot 0 opened to `Small`; one Nibbler spawned (`crew.HostSpawn(1, 1)`), grabbed by the host and jammed into spot 0; the joiner picks up a tape roll. After it the Nibbler is removed (`crew.HostSpawn(0)`).

| Key | Passes when | Break that must fail it |
|---|---|---|
| `pointsForTwoPlayers` | `HostStartVisit(0, ArmRules.PointsFor(2))`: `MaxPoints == 7` in both windows | none needed: Task 1 pins it; report it |
| `fixSoaksTheSqueeze` | after the first squeeze spot 0 is still `Small` (not `Large`) and its jam is gone | the squeeze raises the spot's state itself instead of `HostHit` |
| `squeezeKnocksAJammedNibblerOut` | the Nibbler is `Free` on deck and no longer `Jammed` within 1 s of that squeeze | shown failing under the same break; report both |
| `fixableWhileGripped` (joiner) | after the second sweep has landed (17 s) and before the second squeeze (21.2 s) the joiner tapes spot 0 from `WorkSpot[0]` (`UseHeld`; that spot is 2.16 m from the rail point, just inside the sweep, so it stays clear of it until 17 s): `Fix == Tape` while the arm is still aboard | none needed: nothing in the fix path knows of the arm; report the time it took |
| `secondSqueezeTakesTheNewFix` | after the second squeeze: `Fix == None`, still `Small` | shown failing under `fixSoaksTheSqueeze`'s break |
| `eachPunchTakesOne` | the host's first punch at it (`Aim` gives `Arm` and its id): `Points == 6` on the host at once and in the joiner's window within 0.5 s | `HostPunch` takes two |
| `joinerPunchCounts` | the joiner's window aims at the arm from its own side of it (`Aim` gives `Arm`) and its punch takes a point on the host | `Aim` in a joiner's window skips arms |
| `beatenOffLetsGoAtOnce` | the seventh accepted punch: `End == BeatenOff` on the same physics step; both windows have no arm 2 s later | let go only at the next landing |
| `noSqueezeAfterBeatenOff` | spot 0 does not change from the beating-off until 31 s | keep applying landings after `End` is set |
| `punchAfterItLetGoDoesNothing` | the joiner sends `PunchMsg { Arm, id }` straight 0.2 s after it let go: `Points` stays 0, no new `ArmStateMsg`, no logged error | `HostPunch` skips the `End` test |

**Visit 3, place 3 (starboard aft, spot 1), 7 points.**

| Key | Passes when | Break that must fail it |
|---|---|---|
| `cannotBePunchedInTheWarning` | at 1.5 s, standing where it will lie and looking at a punch point: `Aim` does not give `Arm`; a straight `PunchMsg { Arm, id }`: `Points` unchanged | `Punchable` always true |
| `secondArmAtTheSamePlaceRefused` | `HostStartVisit(3, 7)` while that one is aboard returns null; still one arm | drop the place test |
| `hostRefusesFarArmPunch` | in the grip, the joiner at (-1.0, 0.1, 2.5), 4.5 m along the deck from its nearest punch point, sends one straight: `Points` unchanged | measure to the puncher's own position (distance 0) |
| `armPunchedOnlyFromInsideItsSweep` | in the grip, the host against the far rail at (-1.1, 0.1, -1.9), looking at the tip's punch point (1.25 m from it along the deck, 2.6 m from the rail point): `Aim` does not give `Arm`; from (-0.6, 0.1, -1.9), 2.1 m from the rail point, it does | drop the `InSweep` test in `Aim` |
| `beatenOffBeforeTheFirstSqueeze` | both punch from 4 s: `End == BeatenOff` before 12 s, `Squeezes == 0`, spot 1 unchanged at 15 s | `MaxPoints` ignored (start at 40) |

- [ ] **Step 1: Write the scenario, its registration and the row.** Build. Expected: a compile failure naming `ArmCrew`.
- [ ] **Step 2: Write `ArmStateMsg`, `ArmCrew`, the arm in `Fists`, `AddArms` and the wiring.**
- [ ] **Step 3: Run it** with art and with `-Greybox`: `pwsh tools/unity.ps1 pair arm -LagMs 100 -TimeoutSec 240`. Expected: `OK: pair arm` both times (nothing is drawn for the arm yet; that is Task 6).
- [ ] **Step 4: Show each key failing under its break.**
- [ ] **Step 5: Regression.** `pwsh tools/unity.ps1 test` (143), then `pwsh tools/unity.ps1 all -Only punch,knock-back,fixes,nibbler,salvage-drift,full-run,session-end-clean`. Any failure is a finding.
- [ ] **Step 6: Commit:** `feat(net): the arm's state message`; `feat(game): the arm visits, slams, sweeps and squeezes, and is punched off`; `test(game): arm`.

---

### Task 6: The arm, look and sound

**Files:**
- Create: `Game/ArmView.cs`, pictures under `docs/art/review/fists-and-the-arm/`
- Modify: `Game/CodeSounds.cs`, `Game/CameraRig.cs` (:51-65), `Game/Boot.cs`, `Game/Scenarios/ArmScenarios.cs`, `tools/unity.ps1`

**Interfaces:**
- Consumes: `ArmCrew.All`, `PhaseOf`, `TimeOf`, and its four events (Task 5); `ArmRules.RailPoint`, `PunchPoint`, `LieInM`; `CodeSounds.PlayAt`, `Played`, `Peak` (Task 4); `GameSettings.CameraShake` (:12, read by nothing today); `SimSync.Pose.WaterHeightAt`, `Pose.TiltInv`; `ArtLibrary.Greybox`.
- Produces:
  ```csharp
  // Game/CodeSounds.cs
  internal static AudioClip ArmGroan { get; }   // 3.0 s (the warning's length): a sine rising 45 to 90 Hz with a 5 Hz wobble and a second harmonic, swelling, peak 0.5
  internal static AudioClip ArmSlam { get; }    // about 0.4 s: a 55 Hz sine dying away under a 60 ms noise burst, peak 0.8
  internal static AudioClip ArmCreak { get; }   // 1.2 s (the squeeze's warning): stick-slip pulses quickening from 12 to 30 a second, each a short 300 to 500 Hz ring, peak 0.45
  internal static AudioClip ArmSqueal { get; }  // about 0.5 s: a chirp falling 1400 to 500 Hz with a 25 Hz wobble, peak 0.5

  // Game/CameraRig.cs
  public void Shake(float strength01, float seconds);   // does nothing while GameSettings.CameraShake is false
  public float ShakeRollDeg { get; }                    // the roll the shake adds this frame (0 at rest)

  // Game/ArmView.cs   one on the Net object, [DefaultExecutionOrder(60)] (after OceanRig); draws every arm in ArmCrew.All
  public sealed class ArmView : MonoBehaviour
  {
      public const int Segments = 8;
      public const float SlamShake01 = 1f, SlamShakeSeconds = 0.5f;
      public static ArmView Instance { get; private set; }
      internal ArmCrew Arms; internal CameraRig Rig; internal PlayerController Player;
      public Transform SegmentOf(int armId, int i);     // 0 and 1 are outboard, 2 to 7 lie on the deck (7 is the tip); null when that arm is not drawn
      public Transform PatchOf(int armId);              // the warning patch; null unless shown
      public bool Flinching(int armId);
  }
  ```

**What the code must do (plan's choices; the design leaves the poses, the sounds and the shake's strength to the builder, "as long as each phase reads at a glance and the warning is plain"):**
- **The stand-in, the same shape in both looks.** Eight capsule primitives with no colliders, diameters stepping evenly from 0.60 m (segment 0) to 0.20 m (segment 7, the tip), laid end to end along a line of nine points the view computes each frame into an array made once. **Which segments are where, in the grip:** segment 0 rises from the water up the outside of the hull; segment 1 crosses the gunwale at the rail point; segments 2 to 7 lie on the deck and end 1.5 m in from the rail. "The deck part" below means segments 2 to 7. With art: two material instances made once from `Mats/Nibbler`, a dark red-purple (0.45, 0.12, 0.30) and a lighter one (0.55, 0.18, 0.36), on alternate segments, and a pale sucker sphere (`Mats/Cloud`) under each. In grey box: plain capsules in `Mats/Avatar`, no suckers.
- **The poses.** `Warning`: the segments are hidden and a dark disc 1.8 m across (an instance of `Mats/Hole`) lies on the sea 0.9 m outside the rail at the place, at `Pose.WaterHeightAt` and tilted with the sea as the bilge is, with six small pale spheres bobbing on it. `Up`: the arm rises from that patch to stand 2.2 m above the gunwale, then tips inboard over the last 0.3 s. `Grip`: as just described, a segment's centre passing within 0.5 m of each `PunchPoint` (point 0 sits over the gunwale on segment 1, points 1 to 3 over the deck part). `SweepTell`: the last three segments lift 0.8 m and curl back toward the rail over the second; at the landing they whip across in 0.25 s. `SqueezeTell`: every segment 15% thicker and the deck part pressed down and trembling by 2 cm. A flinch (0.25 s after `Flinched`): the deck part jumps 0.15 m and thins by 10%. `Leaving`: it slides back out along its own length over `ArmTimeline.LeaveSeconds`. `Gone`: its objects are destroyed.
- **Sounds, in every window:** `Started`: `ArmGroan` at the patch; `Landed(Slam)`: `ArmSlam` at the middle of the strip; entering `SqueezeTell`: `ArmCreak` at the hull spot; `Ended` with `BeatenOff`: `ArmSqueal` at the rail point. Nothing for `Done` or `Removed`.
- **The shake.** On `Landed(Slam)`, in a window whose player is not swimming and not ashore, `Rig.Shake(SlamShake01, SlamShakeSeconds)`. `CameraRig.Shake` rolls the view about its own forward axis by up to 3 degrees and lifts it by up to 0.04 m, flipping at 25 Hz and dying away linearly; it never turns the view, so the crosshair goes on pointing at exactly what a punch or a grab will take. `LateUpdate` reads `GameSettings.CameraShake` every frame, so switching it off stops a shake at once.
- Nothing in the view has a collider. Per frame: no allocation, no `GetComponent`.

**Scenario `arm-look` (one window, hosting a session of one as `art-slice` does)**, row `@{ N = 'arm-look'; M = 'selftest'; A = @{ TimeoutSec = 150 } }`, after `art-salvage -greybox`. Sea intensity 0, under way, bilge kept dry. Visit A at place 1 with 5 points, left alone, the shake setting on. Visit B at place 2 with 5 points, the shake setting off through the slam (put back after, never saved), then punched off.

| Key | Passes when | Break that must fail it |
|---|---|---|
| `eightTaperingSegments` | in the grip: 8 segments, each no wider than the one before, the first 0.55 to 0.65 m and the last 0.15 to 0.25 m across | build one segment |
| `colouredUnlessGreybox` | with art the segments draw the two made materials and have suckers; in grey box `Mats/Avatar` and none | use `Mats/Avatar` always |
| `armHasNoCollider` | no object the view made has a `Collider`, in any phase | leave the capsules' colliders on |
| `warningPatchOnTheWater` | at 1.5 s: the patch is shown, outside the hull, within 0.3 m (flat) of 0.9 m off the rail at the place, within 0.1 m of the water's height there; no segment is shown | never show the patch |
| `rearsOverTheRail` | at 3.5 s: the tip is more than 0.8 m above the gunwale | draw `Up` as `Grip` |
| `liesOnTheDeckInGrip` | at 6 s: the centres of segments 2 to 7 are inside the slam strip grown by 0.1 m and below 0.9 m; segments 0 and 1 have their centres at or outside the rail's inner face; the tip (segment 7's far end) is 1.2 to 1.6 m in from the rail | lie 3 m in |
| `punchShapesOnTheDrawnArm` | at 6 s: each `ArmRules.PunchPoint` is within 0.5 m of a segment's centre | shift the view 1 m along the rail |
| `tipLiftsBeforeTheSweep` | at 8.7 s the tip is 0.6 m or more above where it lay at 6 s | no `SweepTell` pose |
| `tightensInTheSqueeze` | at 12.8 s each segment is 10% or more thicker than at 6 s | no `SqueezeTell` pose |
| `slidesBackAndGoes` | from 29.4 to 30.5 s the tip moves outboard without turning back; after 31.5 s `SegmentOf` and `PatchOf` are null and no object the view made is left | never destroy them |
| `groanInTheWarning` | `Played(ArmGroan)` +1 within 0.2 s of the start | do not play it on `Started` |
| `slamSound` | `Played(ArmSlam)` +1 at 3.9 to 4.3 s | do not play it on `Landed(Slam)` |
| `creakBeforeEachSqueeze` | three over visit A, starting within 0.2 s of 12, 20 and 28 s | play it only before the first squeeze |
| `squealOnlyWhenBeatenOff` | visit A (left alone): `Played(ArmSqueal)` unchanged; visit B: +1 within 0.2 s of the last punch | two breaks, each shown failing: never play it (fails the visit B half); play it on every `Ended` (fails the visit A half) |
| `armClipsAreAudible` | each of the four: `Peak` 0.2 to 1.0; the groan 2.5 to 3.5 s long and the creak 1.0 to 1.4 s | fill one with zeros |
| `shakeOnTheSlam` | visit A: `ShakeRollDeg` passes 0.5 degrees within 0.3 s of the slam and is 0 again 1 s after | never call `Shake` |
| `crosshairStaysTrue` | through that shake the camera's forward stays within 0.01 degrees of `player.LookDirection` | shake the pitch instead of the roll |
| `noShakeWithTheSettingOff` | visit B: `ShakeRollDeg` stays under 0.01 through the slam and the camera's height does not move | `Shake` ignores the setting |
| `flinchOnAPunch` | visit B: within 0.1 s of a punch `Flinching` is true and the deck part is 0.1 m or more above its grip pose | ignore `Flinched` |
| `frameMsWithTheArm` | the mean frame time over visit A's grip, beside the mean over the 5 s before it | none needed: a measurement; report both |

- [ ] **Step 1: Write the scenario and the row.** Build. Expected: a compile failure naming `ArmView`.
- [ ] **Step 2: Write the four clips, `CameraRig.Shake`, `ArmView` and the wiring** (`Boot.BuildDinghy` adds `ArmView` to the Net object and sets `Arms`, `Rig`, `Player`).
- [ ] **Step 3: Run it** with art and with `-Greybox`: `pwsh tools/unity.ps1 selftest arm-look -TimeoutSec 150`. Expected: `OK` both times.
- [ ] **Step 4: Show each key failing under its break.**
- [ ] **Step 5: Pictures**, taken by the scenario in both looks, from a standing player 2.5 m along the deck: `arm-warning`, `arm-up`, `arm-grip`, `arm-sweep-tell`, `arm-squeeze`, `arm-flinch`, `arm-leaving`. Open each PNG and say what is in it and whether the phase reads at a glance; a phase that does not read is a finding to fix here. Copy them to `docs/art/review/fists-and-the-arm/` (`art-` and `greybox-` prefixes).
- [ ] **Step 6: Regression, both ways.** `pwsh tools/unity.ps1 all -Only arm,punch,dinghy-look,menu-look,art-slice,art-salvage,overboard` and the same with `-Greybox`. Any failure is a finding.
- [ ] **Step 7: Commit:** `feat(game): the camera shake, read from its setting`; `feat(game): the arm's stand-in, its warning on the water and its four sounds`; `test(game): arm-look`.

---

### Task 7: The plan in the run

**Files:**
- Modify: `Game/ArmCrew.cs`, `Game/RunFlow.cs` (:89-96, `HostCastOff` :233-250), `Game/Boot.cs` (:254-262), `Game/Scenarios/ArmScenarios.cs`, `Game/Scenarios/RunScenarios.cs` (`full-run`, `session-end-clean`), `tools/unity.ps1`

**Interfaces:**
- Consumes: `ArmPlan.Draw`, `ArmVisit`, `ArmRules.PointsFor`, `Opposite` (Task 1); `ArmCrew.HostStartVisit`, `HostRemoveAll`, `Auto` (Task 5); `RunFlow.VoyagesDone`; `SimSync.ClockScale`; `VoyageClock.Seconds`; `SalvageCrew` as the model (`Game/SalvageCrew.cs:79-119`).
- Produces:
  ```csharp
  // Game/ArmCrew.cs
  public int? Seed;                                  // a pinned seed every voyage uses (-seed n, or a scenario); null draws a fresh one
  public int? SeedInUse { get; private set; }
  public IReadOnlyList<ArmVisit> Plan { get; }       // host: this voyage's plan (empty before HostDraw)
  public int PlanVoyage { get; private set; }        // host: 0 before the first HostDraw of a session
  public int PlanPlayers { get; private set; }
  public float SailedSeconds { get; private set; }   // host: real seconds under way this voyage
  public int VisitsStarted { get; private set; }     // host: arms the plan has started this voyage
  public void HostDraw(int voyage, int players);     // host: replaces the plan; called at cast-off

  // Game/RunFlow.cs
  internal ArmCrew Arms;
  ```

**What the code must do:**
- `HostDraw`: `ArmPlan.Draw(Seed ?? a fresh seed, voyage, players, VoyageClock.Seconds / sim.ClockScale)`, logged once as `"Arm seed n (k visits, voyage v, p players)"`; `SailedSeconds`, `VisitsStarted` and the next-visit index go to zero. It may be called at the dock or just after cast-off.
- `RunFlow.HostCastOff` calls `Arms.HostDraw(voyage, crew)` with the same `voyage` (`VoyagesDone + 1`) and `crew` (`Session.PlayerIds.Count`) it gives `NibblerCrew.HostSpawn`, after `sim.ClockScale = ClockScale`. `Boot` sets `run.Arms`.
- The host, each physics step while `Sailing`: `SailedSeconds` grows by the step; every visit whose `AtSeconds` has passed is used up, in order, whether or not it starts. It starts only when `Auto` is on and no arm with `End == None` is aboard: `HostStartVisit(v.Place, ArmRules.PointsFor(PlanPlayers))`, and for a `Two` visit also `HostStartVisit(ArmRules.Opposite(v.Place), ...)`.
- **(plan's ruling) A visit that comes due while an arm is aboard is dropped.** On the 300 s voyage this never happens (50 s between starts, about 31 s a visit). On a shortened voyage the design shrinks the gaps (6.7 s on the 40 s voyage `-fast` uses) but a visit still takes its real 31 s, so as written three arms could be aboard at once, which the design rules out.
- When the boat stops sailing (arrived or sunk) every arm goes (Task 5's rule) and the plan stays as it is, used up or not, as the crates' plan does. The plan is emptied, and `PlanVoyage` and `PlanPlayers` go to 0, only on `SimSync.HostWasReset` (Sail Again, or a scenario's `sim.HostReset()`) and when the session ends.

**Scenario `arm-plan` (pair)**, row `@{ N = 'arm-plan'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 240 } }`, after `arm`. Sea intensity 0, bilge kept dry, no Nibblers. The pinned seeds are found by replaying `ArmPlan.Draw` over seeds 1 upward and are given in the report with the plans they draw: seed A (voyage 2, 2 players, 40 s) starts its visit between 19 and 24.5 s, so that its second squeeze (21.2 s in) would land within the 6 s after the 40 s arrival if the arm were not removed; seed B (voyage 5, 4 players, 40 s) has its `Two` visit first; seed C (voyage 5, 2 players, 40 s) draws its three visits at three different places.

| Key | Passes when | Break that must fail it |
|---|---|---|
| `planVoyage1None` | clock scale 1, `HostDraw(1, 2)`: `Plan.Count == 0` | `VisitsFor(1)` returns 1 |
| `planVoyage2One` | `HostDraw(2, 2)`: 1 visit, at 60 to 270 s | `HostDraw` passes `voyage - 1` |
| `planVoyage3One` | `HostDraw(3, 2)`: 1 | `VisitsFor(3)` returns 2 |
| `planVoyage4Two` | `HostDraw(4, 2)`: 2, 50 s or more apart | `VisitsFor(4)` returns 1 |
| `planVoyage5Three` | `HostDraw(5, 2)`: 3, each 50 s or more apart, none `Two` | `VisitsFor` never passes 2 |
| `planVoyage5FourPlayersOneTwoArmVisit` | `HostDraw(5, 4)`: 3, exactly one `Two`; `HostDraw(5, 3)`: none | `TwoArmsFromPlayers` 5 |
| `noArmsUnasked` (both) | seed A, clock scale 7.5, `HostDraw(2, 2)`, cast off, `Auto` off: 2 s after `Plan[0].AtSeconds` no window has an arm and `VisitsStarted == 0` | `Auto` starts true under `-autotest` |
| `shortVoyageShrinksTheMargins` | that plan: `Plan[0].AtSeconds` is 8 to 36 s | `HostDraw` passes 300 whatever the clock scale |
| `scheduledVisitStartsAtS` | a fresh voyage, the same, `Auto` on: the arm appears within 0.25 s of `Plan[0].AtSeconds` (real seconds from cast-off), at `Plan[0].Place`, with `MaxPoints == 7` | count `SailedSeconds` at twice the step |
| `armGoneWhenArrived` (both) | that arm is aboard when the clock reaches `Arrived`: both windows have none within 1 s | keep the arms when the phase is `Arrived` |
| `noSqueezeAfterArrival` | its hull spot does not change in the 6 s after arrival | shown failing under the same break; report both |
| `twoArmsOneEachSide` (both) | seed B, `HostDraw(5, 4)`, `Auto` on: at the first visit's time two arms are aboard in both windows, at a place and its `Opposite`, one port and one starboard, each `MaxPoints == 11` | the plan's start ignores `Two` |
| `visitDroppedWhileAnArmIsAboard` | its own 40 s voyage: seed C, `HostDraw(5, 2)`, `Auto` on, nobody punches. All three visits come due; over the whole voyage the most aboard at once is 1 and `VisitsStarted == 1`. (Not measured on seed B's voyage: there `HostStartVisit`'s own cap of two hides the break.) | drop the "no arm aboard" test |
| `armsLeaveWhenSunk` (both) | an arm started by the check 12 s after the hull is put past the line (`HostAddWater`): when the clock reaches `Sunk` both windows have none within 1 s | remove arms only on `Arrived` |
| `resetClearsThePlanAndTheArms` (both) | a plan drawn and an arm aboard, then `sim.HostReset()`: no window has an arm, `Plan.Count == 0`, `PlanVoyage == 0` | `HostWasReset` leaves the plan |

**New keys in existing rows** (new steps only; no existing assertion changes, and if one does, stop and report):

| Row | Key | Passes when | Break that must fail it |
|---|---|---|---|
| `full-run` (host) | `armPlanVoyageOneEmpty` | after the first cast-off: `PlanVoyage == 1`, `PlanPlayers == 2`, `Plan.Count == 0` | `RunFlow` passes `voyage + 1` |
| `full-run` (host) | `armPlanVoyageTwoHasOne` | after the second cast-off: `PlanVoyage == 2`, `Plan.Count == 1`, its time 8 to 36 s (the 40 s voyage), and no arm ever appears (`Auto` is off) | `RunFlow` never calls `HostDraw` |
| `full-run` (host) | `armPlanClearedBySailAgain` | after each Sail Again: `Plan.Count == 0`, `PlanVoyage == 0` and no arm (the plan is still there at the pay screen: after the second voyage ends `Plan.Count == 1` until Sail Again) | `HostWasReset` leaves the plan |
| `session-end-clean` (joiner) | `noArmAfterSessionEnd` | the host starts a visit itself 2 s or less before it quits the second voyage (still in its warning, so nothing else is touched); the joiner had one arm before and has none after the session ends | `SessionEnded` leaves this window's arms |
| `session-end-clean` (joiner) | `newSessionVoyageOneHasNoPlan` | the joiner's own session, after its cast-off: `PlanVoyage == 1`, `Plan.Count == 0` | none needed: this window never held a plan, and the voyage count's reset is already pinned by `voyageBackToOneInANewSession`; report the values |

- [ ] **Step 1: Write the scenario, the row and the five keys in the two existing rows.** Build. Expected: a compile failure naming `HostDraw`.
- [ ] **Step 2: Write the plan in `ArmCrew`, the `RunFlow` call and the wiring.**
- [ ] **Step 3: Run** `pwsh tools/unity.ps1 pair arm-plan -LagMs 100 -TimeoutSec 240`, then `pwsh tools/unity.ps1 all -Only full-run,session-end-clean`, each with art and with `-Greybox`. Expected: `OK` every time.
- [ ] **Step 4: Show each key failing under its break.**
- [ ] **Step 5: Regression.** `pwsh tools/unity.ps1 test` (143), then `pwsh tools/unity.ps1 all -Only arm,arm-look,salvage-drift,salvage-pay,tavern-signon,nibbler-opening`. Any failure is a finding.
- [ ] **Step 6: Commit:** `feat(game): the arm's plan is drawn at cast-off from the voyage and the crew, and cleared with the voyage`; `test(game): arm-plan, and the arm's plan in full-run and session-end-clean`.

---

### Task 8: Pictures, the full run both ways, and the notes for Joel

**Files:**
- Create: `docs/superpowers/plans/2026-11-29-fists-and-the-arm-rulings.md`; any picture still missing from `docs/art/review/fists-and-the-arm/`
- Modify: `CLAUDE.md`

**Interfaces:**
- Consumes: everything from Tasks 1 to 7 and their reports. Produces no code.

Like every task in this plan, this one is done under the rules file the controller provides for this branch (sound clips made in code are allowed; no audio files; nothing bought), not the previous branch's file.

- [ ] **Step 1: The pictures are all there and safe to show.** `docs/art/review/fists-and-the-arm/` holds, with `art-` and `greybox-` prefixes: the arm in each phase (warning, up, grip, sweep tell, squeeze, flinch, leaving) and a punch landing (the fist, and the swing seen by another player). Open every PNG and write one line on what is in it. None may show this PC's LAN address: the address is drawn only on the dock panel (`VoyageHud.DrawDock`), so every picture is taken at sea; look for it anyway and retake any that shows it.
- [ ] **Step 2: The full run**, on the last commit that holds game code: `pwsh tools/unity.ps1 test` (expected `passed=143 failed=0 total=143`), `pwsh tools/unity.ps1 build`, `pwsh tools/unity.ps1 all`, then `pwsh tools/unity.ps1 all -Greybox`. Every row passes both times, 49 rows. Each `all` is a tracked background job (about 29 minutes each way with 44 rows; expect longer with the new rows; report the measured time); never two at once. Say which other Unity processes were open. A row that fails is fixed in the task that owns it, and both runs are repeated on the new last commit.
- [ ] **Step 3: Write `docs/superpowers/plans/2026-11-29-fists-and-the-arm-rulings.md`** in plain English for a reader who was not there:
  - what changed, with every number and the Sim file and constant it lives in;
  - "try these first" for Joel's next play: punch a barrel, a tape roll and a Nibbler in its wind-up; sail a second voyage alone and meet the arm; stand under the slam and in a sweep with "Camera shake" on and off; let it squeeze three times; fix the spot while it grips; a third and a fifth voyage; walk through the arm;
  - one entry for each ruling in "Choices and rulings, in one place" below, in the owner's words, each with what it costs if wrong (the costs are given there): the controller's ruling that reach is measured along the deck; the 0.15 s slack on the host's punch gap; a visit that falls due while an arm is aboard is dropped; arms go the moment the boat stops sailing; "beaten off before a squeeze lands"; a visit lasting 29.2 s plus 1.5 s leaving; the knock-back lifting 0.22 m under the game's gravity of 14; a squeeze knocking a jammed Nibbler out by today's path, not angry; an arm punched only from inside its sweep. Then every "(plan's choice)", and every decision an implementer or the controller made during the build, each with what it costs if wrong;
  - measured values beside the design's arithmetic: the knock's travel and lift (the design says about 0.3 m; the player's own gravity of 14 gives 0.22 m), the rigidbodies' gravity as read from `DynamicsManager.asset`, how far a punched Nibbler goes ("about 2 m") and the `NibblerKnockSpeed` that gives it, the shove's speed, each landing's time, the frame time with the arm aboard, how long each full run took;
  - every existing check that was changed, with old and new values (by this plan: none in what they assert; five new keys in `full-run` and `session-end-clean`), and every key marked "none needed" as a check never shown failing;
  - what no check covers: a person playing, whether any of it is fun, whether a lone player can deal with an arm and a leak together, how the punch feels over a real connection, the F key itself (checks call `TryPunch`; no check presses a key), the controls hint's new words on screen, what the sounds are like to hear, whether the stand-in arm reads to a person, a crew of more than two (four-player points and the two-arm visit are driven by numbers given to the host, not by four windows), any PC but this one.
  Every number with its source; nothing described as seen unless someone looked.
- [ ] **Step 4: Update `CLAUDE.md`:** one bullet under "This project" for this build (branch `feature/threats-health-drinking`, not merged, stage 1 of two, not played by a person; what a player can now do; the stand-in arm and code-made sounds; where the design, this plan and the notes are), and the new counts wherever the file gives them: 49 rows in `$AllScenarios` and 143 EditMode tests. No rule changes.
- [ ] **Step 5: Commit:** `docs: fists and the arm, pictures, decisions and notes`.

---

## Choices and rulings, in one place

**(plan's ruling)**: where the design and the code disagree, or the design could not work as written.
1. **The host's punch gap has 0.15 s of slack** (Task 3). As written the host would refuse honest punches from a joiner under lag. Cost if wrong: a cheating window could punch every 0.55 s.
2. **A visit that falls due while an arm is aboard is dropped** (Task 7). The design shrinks the plan's gaps on a shortened voyage (6.7 s on the 40 s one) but a visit still takes its real 31 s, so as written three arms could be aboard. Cost if wrong: on `-fast` voyages the later visits are usually lost; on the full voyage nothing changes.
3. **Arms go the moment the boat stops sailing** (Task 5). The design names sinking, Sail Again and the session's end, not arrival; without this a squeeze could land under the pay screen. Cost if wrong: an arm aboard at arrival vanishes without sliding off.
4. **"Beaten off before 12 seconds" is "beaten off before a squeeze lands"** (Task 5): the first lands at 13.2 s, and a punch in its 1.2 s of warning can still save the hull. Cost if wrong: the crew has 1.2 s more than the design's sentence gives.
5. **A visit lasts 29.2 s to its last squeeze plus 1.5 s leaving**, not the 28 s the design's risks mention; a visit starting at the latest allowed second (270) lands its last squeeze at 299.2 s, inside the voyage. Cost if wrong: none to play; the notes must not promise 28 s.
6. **The knock-back lifts a player 0.22 m, not "about 0.3 m"**: the design's arithmetic used 9.81; `PlayerController.Gravity` is 14. The speeds stay the design's; its conclusion (a sweep usually pins, and puts over the side only someone already in the air) holds. Cost if wrong: going over the side by a sweep is rarer than Joel pictured.
7. **A squeeze on a spot with a Nibbler jammed in it knocks the Nibbler out by today's path, not angry.** Anger is stage 2. Cost if wrong: until stage 2, jamming a Nibbler under the arm costs nothing extra.
8. **An arm is offered as a target only to a puncher standing inside its sweep** (Task 5). It follows from the controller's ruling below: with reach along the deck the tip could be punched from a strip against the far rail that the sweep does not reach. Cost if wrong: from that strip, about 0.4 m wide, a punch at the tip is a miss. To reverse it, strike the bullet and the key `armPunchedOnlyFromInsideItsSweep` in Task 5.

**(controller's ruling)**: **reach is measured along the deck** (Global Constraints; Tasks 1, 3 and 5): 1.8 m flat from the puncher's body to the thing's centre, the cone still 20 degrees from the eye, the host's 3.5 m flat too. Cost if wrong: a thing high above or far below the puncher (a prop on the gunwale, a Nibbler in mid-hop) is in reach at a flat 1.8 m however far it is from the eye.

**(plan's choice)**: what the design left to the builder (its section 11) and a later task had to know.
1. The four rail places, 0.7 m along the rail from their spots, and the diagonal `Opposite` (Task 1).
2. The punch points' positions and heights; the slam's throw is along the rail; loose things near the slam scatter at 3 m/s within 0.6 m of the strip (Task 1).
3. The speeds behind "about 2 m" (2.5 and 1.5 m/s) and "a gentle throw" (3 and 1 m/s); the cap on what one window applies (8 and 5 m/s) (Task 1).
4. The draw order of `ArmPlan.Draw` (Task 1).
5. A thing in someone's hands, jammed, stowed or afloat is not a target at all; the punch passes to the next thing or misses (Task 3).
6. The puncher's own window plays the swing, sound and flash at once, before the host answers (Task 4).
7. Message shapes; the arm's clock is the sea clock; no arm state is sent on join (Task 5).
8. Every pose, sound recipe and the shake (a roll and a lift, never a turn) (Tasks 4 and 6).
9. In grey box another player's swing is a fist sphere, since the capsule has no arm (Task 4).
10. A thing's centre stands for the whole thing in the reach and cone tests, as in `Carry`'s aim helpers; "nearest" is nearest along the deck (Task 1).
11. `ArmView`'s split of its eight segments: two outboard, six on the deck (Task 6).

**Stage 1 sentences of the design left for stage 2, with no task here:** "an angry one stops being angry" (5.1); the host refusing a puncher who is out cold (5.1: the argument exists, always false); the squeeze knocking a jammed Nibbler out "angry" (5.5); the health the slam and the sweep take (5.5).
