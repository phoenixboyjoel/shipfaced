# M1 Dinghy Greybox Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A greybox build in which 1 to 6 friends crew one leaky dinghy over Steam for a five-minute voyage, patch and bail against a Scuttler, and see a payout screen, so four people can answer "is this funny?"

**Architecture:** Gameplay rules live in a pure C# sim assembly with no scene dependencies, tested in EditMode. The host runs that sim and physics; clients send requests and render snapshots, over hand-rolled FishNet broadcasts (the approach spike B measured). The boat is static at the world origin and the sea moves around it (spike A, kept).

**Tech Stack:** Unity 6000.3.21f1, URP, FishNet 4.7.2 (embedded copy), Tugboat (LAN), FishyFacepunch + Facepunch.Steamworks (Steam relay, app id 480), Unity Test Framework, Mono backend.

**Spec:** `docs/superpowers/specs/2026-11-22-shipfaced-design.md` (sections 4, 5, 6, 8, 9, 12a). Spike code in `prototypes/` is reference only. Rewrite, do not copy files.

## Global Constraints

- Unity project lives in `game/` (the repo root `.gitignore` ignores a root-level `/Packages/`).
- Editor version exactly `6000.3.21f1`. Scripting backend Mono. Windows x64 only.
- Work on branch `m1/dinghy-greybox`. Commit per task. Never push. Never run git across repos.
- No purchases, no paid services, no asset store downloads. Primitives only for art.
- Nothing under `C:\Users\phoen\OneDrive`. No raw media on `C:`. Paths under 200 characters, lowercase-kebab file names outside Unity's `Assets/`.
- Before writing a utility, read `C:\PFS\library\INDEX.md`. Do not create modules named Utils, Helpers, Common, Shared or Misc.
- 1 to 6 players. Friends-only. No host migration, no anti-cheat, no public matchmaking.
- Horizon lock is a local camera setting, default 100. The sea pose is identical on every client.
- Gravity stays straight down. Rocking aboard is a slosh force, never a tilted hull.
- Holes grow only when hit, never on a timer. Point of no return at 70% flooded; the boat is gone 25 s later.
- Steam app id 480 for development. Lag simulation needs a development build.
- Voice chat is out of scope for M1. Playtesters use Discord.
- A milestone passes only on a recorded human session. Passing tests do not pass M1.

## M1 calls that go beyond the spec (Joel to confirm on review)

1. **Planks take 3 hits to break.** The spec says permanent. A dinghy has 4 hole sites, so permanent planks end the game once all four are done.
2. **Paste costs 3 condition points.** The spec's payout table omits paste.
3. **One carried item at a time.** A bung needs no separate mallet. A plank is nailed by its holder in 10 s, or in 3 s when any second player holds Use on the same hole.
4. **Voyage is a 300 s timer with auto-sailing.** No oars or steering in M1.
5. **No death in M1.** Overboard players swim and climb back. If the boat sinks, the voyage ends with zero delivery fee. Seagulls come in M2.
6. **Sync stays on FishNet broadcasts**, behind `NetSession`, with no NetworkObjects. Revisit at M2.

## Review Focus

1. **Host quits mid-voyage:** clients return to the menu with "host left" and can host or join again without restarting the game. (Task 5)
2. **Two players act on the same thing in the same tick** (grab one crate, fix one hole): exactly one succeeds, the other is told no and keeps control of their character. (Tasks 5, 8)
3. **A player disconnects while holding a prop or mid-fix:** the prop drops where it was and the fix progress is cancelled; nothing stays locked. (Tasks 5, 8)
4. **Low or uneven frame rate (15 fps host):** flooding, tape expiry and the sink timer advance by real seconds, not frames. (Task 3)
5. **A body leaves the playable volume** (flung prop, player clipped through the hull): props become floaters, players become swimmers, nothing falls forever. (Task 7)

---

## File Structure

```
tools/unity.ps1                         batch wrapper: setup | test | build | selftest | pair
game/Packages/manifest.json             URP, test-framework, newtonsoft; FishNet embedded beside it
game/Assets/Shipfaced/
  Sim/        Shipfaced.Sim.asmdef      pure rules, no MonoBehaviours
    SeaMath.cs  HullModel.cs  Payout.cs  ScuttlerBrain.cs  VoyageClock.cs
  Net/        Shipfaced.Net.asmdef      FishNet session, messages, sync
    NetSession.cs  Messages.cs  PropSync.cs  PlayerSync.cs  SimSync.cs  SteamLobby.cs
  Game/       Shipfaced.Game.asmdef     scene construction, input, views
    Boot.cs  DinghyBuilder.cs  OceanRig.cs  CameraRig.cs  PlayerController.cs  Carry.cs
    HoleView.cs  ToolItem.cs  Bucket.cs  Scuttler.cs  RunFlow.cs  PayoutScreen.cs
    GameSettings.cs  AutoTest.cs
  Shaders/    Ocean.shader  Bilge.shader   (URP unlit, HLSL)
  Tests/EditMode/  Shipfaced.Sim.Tests.asmdef
    SeaMathTests.cs  HullModelTests.cs  PayoutTests.cs  ScuttlerBrainTests.cs  VoyageClockTests.cs
  Editor/     BuildTools.cs             Setup, Build, material and URP asset creation
```

Verification has two forms. Pure rules: `pwsh tools/unity.ps1 test`. Everything else: `pwsh tools/unity.ps1 pair <scenario>`, which launches a host and a joining window of the built player with `-autotest <scenario>`, waits for both to exit, and fails unless every key in both `selftest/*.json` files is `true` or a number inside the stated range. `selftest <scenario>` is the single-window form and also saves screenshots to read.

---

### Task 1: Project scaffold and batch tooling

**Files:**
- Create: `tools/unity.ps1`, `game/Packages/manifest.json`, `game/ProjectSettings/ProjectVersion.txt`, the four `.asmdef` files, `game/Assets/Shipfaced/Editor/BuildTools.cs`, `game/Assets/Shipfaced/Game/Boot.cs`, `game/Assets/Shipfaced/Game/AutoTest.cs`, `game/Assets/Shipfaced/Tests/EditMode/SmokeTests.cs`
- Copy (local, no download): `prototypes/spike-b-relay-grab/Packages/com.firstgeargames.fishnet` to `game/Packages/`, and `Assets/Plugins/Facepunch`, `Assets/FishNet/Plugins/FishyFacepunch` to the same paths under `game/Assets/`

**Interfaces:**
- Produces: `tools/unity.ps1 <setup|test|build|selftest|pair> [scenario] [-LagMs n] [-Filter name]`; `BuildTools.Setup()`, `BuildTools.Build()` (development build to `game/Builds/Shipfaced/Shipfaced.exe`); `AutoTest.Register(string scenario, Func<AutoTest, IEnumerator> body)`, `AutoTest.Report(string key, bool ok)`, `AutoTest.Report(string key, float value)`, `AutoTest.Shot(string name)`; materials loadable as `Resources.Load<Material>("Mats/<Name>")`.

- [ ] **Step 1:** Write `SmokeTests.cs` with `[Test] public void SimAssemblyLoads() => Assert.AreEqual("Shipfaced.Sim", typeof(Shipfaced.Sim.SeaMath).Assembly.GetName().Name);`
- [ ] **Step 2:** Write `tools/unity.ps1`. Launch Unity with `Start-Process -PassThru` and `$p.WaitForExit(ms)`; never `-Wait`. `test` runs `-runTests -testPlatform EditMode -testResults game/Logs/editmode.xml` and prints `passed/failed` from the XML, exit code 1 on any failure or compile error. `pair` starts the host, sleeps 4 s, starts the joiner, kills either after 90 s.
- [ ] **Step 3:** Run `pwsh tools/unity.ps1 test`. Expected: fails with `CS0246` for `Shipfaced.Sim.SeaMath`.
- [ ] **Step 4:** Add an empty `public static class SeaMath {}` in `Sim/SeaMath.cs`. Write `BuildTools.Setup()`: legacy input handler (`activeInputHandler = 0`), Mono, windowed 1600x900, create a `UniversalRenderPipelineAsset` plus renderer and assign it in Graphics and every Quality level, create the boot scene, create URP/Lit materials `Deck Hull Rail Crate Tool Scuttler Marker Stripe Held Avatar` and URP/Unlit `Sky Cloud`. `Boot.cs` spawns a lit cube and a camera. Register scenario `boot`: wait 1 s, `Shot("boot")`, `Report("rendered", true)`.
- [ ] **Step 5:** Run `pwsh tools/unity.ps1 setup; pwsh tools/unity.ps1 test; pwsh tools/unity.ps1 build; pwsh tools/unity.ps1 selftest boot`. Expected: 1 test passed; build succeeded; `boot.png` shows a shaded cube that is not magenta (read the image).
- [ ] **Step 6:** Commit: `chore: scaffold game project, batch tooling, URP`

### Task 2: Sea pose

**Files:** Create `Sim/SeaMath.cs`; Test `Tests/EditMode/SeaMathTests.cs`

**Interfaces:**
- Produces:
```csharp
public struct SeaInputs { public float Time, Intensity, Flood01, ListSide, SinkExtra, Heading; } // Intensity 0..3
public struct SeaPose { public float Roll, Pitch, Heave, WaterY; public Quaternion TiltInv; public Vector3 OceanUp;
    public Vector3 Slosh(float exaggeration); public float WaterHeightAt(float x, float z); }
public static class SeaMath { public const float Water0 = 0.25f, DraftPerFlood = 0.30f;
    public static SeaPose Evaluate(in SeaInputs i); }
```

- [ ] **Step 1: Write the failing tests**
```csharp
static SeaInputs In(float t, float k = 0, float flood = 0) => new SeaInputs { Time = t, Intensity = k, Flood01 = flood, ListSide = 1 };
[Test] public void CalmAtTimeZero() { var p = SeaMath.Evaluate(In(0));
    Assert.AreEqual(0.578f, p.Roll, 0.002f); Assert.AreEqual(0.506f, p.Pitch, 0.002f); Assert.AreEqual(0.039f, p.Heave, 0.001f); }
[Test] public void Deterministic() => Assert.AreEqual(SeaMath.Evaluate(In(12.3f, 2)).Roll, SeaMath.Evaluate(In(12.3f, 2)).Roll);
[Test] public void IntensityInterpolatesAmplitude() { // roll amplitude table 1.5, 5, 10, 16
    float a = SeaMath.Evaluate(In(1, 1)).Roll, b = SeaMath.Evaluate(In(1, 2)).Roll, mid = SeaMath.Evaluate(In(1, 1.5f)).Roll;
    Assert.AreEqual((a + b) / 2f, mid, 0.001f); }
[Test] public void FullFloodAddsEightDegreesListAndTwoTrim() { var d = SeaMath.Evaluate(In(3, 1, 1)); var n = SeaMath.Evaluate(In(3, 1, 0));
    Assert.AreEqual(8f, d.Roll - n.Roll, 0.001f); Assert.AreEqual(2f, d.Pitch - n.Pitch, 0.001f); }
[Test] public void WaterRisesWithFloodAndSinkExtra() { var i = In(0, 0, 0.5f); i.SinkExtra = 1f; var p = SeaMath.Evaluate(i);
    Assert.AreEqual(0.25f + 0.15f + 1f - p.Heave, p.WaterY, 0.0001f); Assert.AreEqual(p.WaterY, p.WaterHeightAt(0, 0), 0.0001f); }
[Test] public void SloshIsHorizontalAndScalesWithTilt() { var p = SeaMath.Evaluate(In(3, 3)); var s = p.Slosh(2f);
    Assert.AreEqual(0f, s.y); float tilt = Vector3.Angle(Vector3.up, p.OceanUp) * Mathf.Deg2Rad;
    Assert.AreEqual(9.81f * 2f * Mathf.Sin(tilt), s.magnitude, 0.01f); }
[Test] public void WaterIsHigherOnTheLowSide() { var p = SeaMath.Evaluate(In(3, 3));
    Assert.Less((p.WaterHeightAt(1, 0) - p.WaterY) * (p.WaterHeightAt(-1, 0) - p.WaterY), 0f); }
```
- [ ] **Step 2:** Run `pwsh tools/unity.ps1 test -Filter SeaMathTests`. Expected: compile error, `Evaluate` not defined.
- [ ] **Step 3:** Implement `Evaluate`. The wave sum is fixed by the spike:
```
roll  = Ar*(0.6 sin(0.9t) + 0.4 sin(1.7t + 1.3)) + flood*listSide*8
pitch = Ap*(0.6 sin(0.7t + 0.5) + 0.4 sin(1.3t + 2.1)) + flood*2
heave = Ah*sin(0.8t + 0.9)
Ar, Ap, Ah = linear interpolation by Intensity over {1.5, 5, 10, 16}, {0.8, 2.5, 5, 8}, {0.05, 0.2, 0.45, 0.8}
TiltInv = Inverse(Euler(pitch, 0, roll)); OceanUp = TiltInv * up; WaterY = Water0 + flood*DraftPerFlood + sinkExtra - heave
```
- [ ] **Step 4:** Run the same command. Expected: 7 passed.
- [ ] **Step 5:** Commit: `feat(sim): deterministic sea pose`

### Task 3: Hull, holes, fixes, flooding

**Files:** Create `Sim/HullModel.cs`; Test `Tests/EditMode/HullModelTests.cs`

**Interfaces:**
- Produces:
```csharp
public enum HoleState : byte { Intact, Cracked, Small, Large }
public enum FixKind : byte { None, Jam, Tape, Paste, Bung, Plank }
public sealed class HoleSite { public int Id; public Vector3 LocalPos; public HoleState State; public FixKind Fix; public float FixAge; public int FixHitsLeft;
    public bool IsHole => State >= HoleState.Small; public bool Leaking => IsHole && Fix == FixKind.None; }
public sealed class HullModel {
    public const float CapacityLitres = 400f, LineAt = 0.70f, SinkSeconds = 25f, TapeLifeSeconds = 90f, JamScuttlerSeconds = 20f;
    public HullModel(IReadOnlyList<Vector3> siteLocalPositions);
    public IReadOnlyList<HoleSite> Sites { get; } public float Flood01 { get; } public bool PastTheLine { get; } public bool Sunk { get; }
    public void Hit(int siteId);                       // damage one step, or wear down the fix
    public bool ApplyFix(int siteId, FixKind kind);    // false when there is no leaking hole, or Bung on a Large hole
    public bool RemoveFix(int siteId);                 // a jammed prop pulled back out
    public void Bail(float litres);
    public float InflowLitresPerSecond(Func<HoleSite, bool> underWater);
    public void Tick(float dt, Func<HoleSite, bool> underWater); }
public static class FixRules { public static float Seconds(FixKind k, bool helped); public static int Hits(FixKind k); }
```
Rates: Small 2.0 L/s under water, 0.5 above. Large 5.0 and 1.25. `FixRules.Hits`: Jam 1, Tape 1, Paste 2, Bung 2, Plank 3. `FixRules.Seconds`: Jam 0, Tape 2, Paste 4, Bung 5, Plank 10, or 3 when helped.

- [ ] **Step 1: Write the failing tests**
```csharp
static HullModel New() => new HullModel(new[] { Vector3.zero, Vector3.right, Vector3.left, Vector3.forward });
static readonly Func<HoleSite, bool> Wet = _ => true, Dry = _ => false;
[Test] public void TwoHitsOpenASmallHoleThreeALarge() { var h = New(); h.Hit(0); Assert.AreEqual(HoleState.Cracked, h.Sites[0].State);
    h.Hit(0); Assert.AreEqual(HoleState.Small, h.Sites[0].State); h.Hit(0); h.Hit(0); Assert.AreEqual(HoleState.Large, h.Sites[0].State); }
[Test] public void HolesNeverGrowOnTheirOwn() { var h = New(); h.Hit(0); h.Hit(0); h.Tick(600, Dry); Assert.AreEqual(HoleState.Small, h.Sites[0].State); }
[Test] public void SmallHoleUnderWaterFloodsFivePercentInTenSeconds() { var h = New(); h.Hit(0); h.Hit(0);
    Assert.AreEqual(2f, h.InflowLitresPerSecond(Wet)); h.Tick(10, Wet); Assert.AreEqual(0.05f, h.Flood01, 0.0001f); }
[Test] public void AboveWaterlineLeaksAtAQuarter() { var h = New(); for (int i = 0; i < 3; i++) h.Hit(0); Assert.AreEqual(1.25f, h.InflowLitresPerSecond(Dry)); }
[Test] public void BungRefusedOnLargeHoleAndOnIntactSite() { var h = New(); Assert.False(h.ApplyFix(1, FixKind.Bung)); for (int i = 0; i < 3; i++) h.Hit(0); Assert.False(h.ApplyFix(0, FixKind.Bung)); Assert.True(h.ApplyFix(0, FixKind.Tape)); }
[Test] public void SecondFixOnAFixedHoleIsRefused() { var h = New(); h.Hit(0); h.Hit(0); Assert.True(h.ApplyFix(0, FixKind.Tape)); Assert.False(h.ApplyFix(0, FixKind.Plank)); }
[Test] public void TapePeelsAfterNinetySecondsOrOneHit() { var h = New(); h.Hit(0); h.Hit(0); h.ApplyFix(0, FixKind.Tape);
    h.Tick(89, Wet); Assert.AreEqual(0f, h.Flood01); h.Tick(2, Wet); Assert.True(h.Sites[0].Leaking);
    h.ApplyFix(0, FixKind.Tape); h.Hit(0); Assert.True(h.Sites[0].Leaking); Assert.AreEqual(HoleState.Small, h.Sites[0].State); }
[Test] public void PasteSurvivesOneHitPlankSurvivesTwo() { var h = New(); for (int i = 0; i < 2; i++) { h.Hit(0); h.Hit(1); }
    h.ApplyFix(0, FixKind.Paste); h.Hit(0); Assert.False(h.Sites[0].Leaking); h.Hit(0); Assert.True(h.Sites[0].Leaking);
    h.ApplyFix(1, FixKind.Plank); h.Hit(1); h.Hit(1); Assert.False(h.Sites[1].Leaking); h.Hit(1); Assert.True(h.Sites[1].Leaking); }
[Test] public void BailRemovesWaterAndClampsAtZero() { var h = New(); h.Hit(0); h.Hit(0); h.Tick(10, Wet); h.Bail(8); Assert.AreEqual(0.03f, h.Flood01, 0.0001f); h.Bail(999); Assert.AreEqual(0f, h.Flood01); }
[Test] public void PastTheLineLatchesAndSinksIn25SecondsEvenIfFixed() { var h = New(); for (int i = 0; i < 3; i++) h.Hit(0);
    h.Tick(57, Wet);   // 5 L/s reaches 280 L (70%) at 56 s Assert.True(h.PastTheLine); h.ApplyFix(0, FixKind.Plank); h.Bail(999); Assert.True(h.PastTheLine);
    h.Tick(24, Wet); Assert.False(h.Sunk); h.Tick(2, Wet); Assert.True(h.Sunk); }
[Test] public void OneBigStepEqualsManySmallSteps() { var a = New(); var b = New(); for (int i = 0; i < 2; i++) { a.Hit(0); b.Hit(0); }
    a.Tick(30, Wet); for (int i = 0; i < 450; i++) b.Tick(1f / 15f, Wet); Assert.AreEqual(a.Flood01, b.Flood01, 0.002f); }
```
- [ ] **Step 2:** Run `pwsh tools/unity.ps1 test -Filter HullModelTests`. Expected: compile error.
- [ ] **Step 3:** Implement `HullModel` and `FixRules`. Damage steps are Intact, Cracked, Small, Large, one per hit, and a Large hole stays Large. `Hit` on a fixed site decrements `FixHitsLeft` and clears the fix at zero without changing `State`. `Tick` ages tape, integrates inflow, latches `PastTheLine` at `Flood01 >= 0.70`, then counts `SinkSeconds`. Once latched, `Flood01` only rises (to 1.0 over the 25 s).
- [ ] **Step 4:** Run the same command. Expected: 11 passed.
- [ ] **Step 5:** Commit: `feat(sim): hull damage, fixes, flooding, point of no return`

### Task 4: Payout and voyage clock

**Files:** Create `Sim/Payout.cs`, `Sim/VoyageClock.cs`; Test `PayoutTests.cs`, `VoyageClockTests.cs`

**Interfaces:**
- Consumes: `HullModel`, `HoleSite`, `FixKind` (Task 3)
- Produces:
```csharp
public struct ConditionReport { public int OpenSmall, OpenLarge, Jammed, Taped, Pasted, Bunged, Planked, FloodPoints, ConditionPct; }
public static class Payout { public static ConditionReport Assess(HullModel hull); public static int Pay(int fee, in ConditionReport r, bool sunk); }
public enum VoyagePhase : byte { Dock, Sailing, Arrived, Sunk }
public sealed class VoyageClock { public const float Seconds = 300f; public VoyagePhase Phase { get; } public float Progress01 { get; }
    public void CastOff(); public void Tick(float dt, bool sunk); public void Reset(); }
```
Condition lost: open small 8, open large 15, jammed 5, taped 3, pasted 3, bunged 2, planked 1, and 1 per full 5% flooded. Floor 0.

- [ ] **Step 1: Write the failing tests**
```csharp
[Test] public void SpecTableExample() { var h = new HullModel(new Vector3[5]);
    for (int s = 0; s < 4; s++) for (int i = 0; i < (s == 0 ? 3 : 2); i++) h.Hit(s);        // site 0 large, 1 to 3 small
    h.ApplyFix(1, FixKind.Tape); h.ApplyFix(2, FixKind.Tape); h.ApplyFix(3, FixKind.Plank);
    h.Tick(18.4f, _ => true);                                                                // 5 L/s -> 92 L -> 23%
    var r = Payout.Assess(h); Assert.AreEqual(15 + 3 + 3 + 1 + 4, 100 - r.ConditionPct); Assert.AreEqual(370, Payout.Pay(500, r, false)); }
[Test] public void PristineHullPaysInFull() => Assert.AreEqual(500, Payout.Pay(500, Payout.Assess(new HullModel(new Vector3[4])), false));
[Test] public void ConditionNeverGoesBelowZero() { var h = new HullModel(new Vector3[9]); for (int s = 0; s < 9; s++) for (int i = 0; i < 3; i++) h.Hit(s); Assert.AreEqual(0, Payout.Assess(h).ConditionPct); }
[Test] public void SunkPaysNothing() => Assert.AreEqual(0, Payout.Pay(500, Payout.Assess(new HullModel(new Vector3[4])), true));
[Test] public void ClockArrivesAfter300Seconds() { var c = new VoyageClock(); c.CastOff(); c.Tick(299, false); Assert.AreEqual(VoyagePhase.Sailing, c.Phase); c.Tick(2, false); Assert.AreEqual(VoyagePhase.Arrived, c.Phase); }
[Test] public void SinkingEndsTheVoyage() { var c = new VoyageClock(); c.CastOff(); c.Tick(10, true); Assert.AreEqual(VoyagePhase.Sunk, c.Phase); c.Tick(500, false); Assert.AreEqual(VoyagePhase.Sunk, c.Phase); }
```
- [ ] **Step 2:** Run `pwsh tools/unity.ps1 test -Filter "PayoutTests|VoyageClockTests"`. Expected: compile error.
- [ ] **Step 3:** Implement both classes.
- [ ] **Step 4:** Run the same command. Expected: 6 passed.
- [ ] **Step 5:** Commit: `feat(sim): damage-deposit payout and voyage clock`

### Task 5: Network session, player and prop sync

**Files:** Create `Net/NetSession.cs`, `Net/Messages.cs`, `Net/PlayerSync.cs`, `Net/PropSync.cs`; Modify `Game/Boot.cs`, `Game/AutoTest.cs`

**Interfaces:**
- Produces:
```csharp
public sealed class NetSession : MonoBehaviour {
    public const int HostId = 0;                       // joiners are FishNet ClientId + 1
    public static NetSession Instance { get; }
    public bool IsHost { get; } public bool IsClient { get; } public bool InSession { get; } public int LocalId { get; } public IReadOnlyCollection<int> PlayerIds { get; }
    public event Action<int> PlayerJoined, PlayerLeft; public event Action<string> SessionEnded;   // reason text
    public bool HostLan(); public bool JoinLan(string ip); public bool HostSteam(); public bool JoinSteam(string hostSteamId); public void Leave();
    public void OnHost<T>(Action<int, T> handler) where T : struct, IBroadcast;      // sender id supplied by the session, never by the message
    public void OnClient<T>(Action<T> handler) where T : struct, IBroadcast;
    public void ToHost<T>(T m, bool reliable) where T : struct, IBroadcast;           // on the host this calls the handler directly
    public void ToAll<T>(T m, bool reliable) where T : struct, IBroadcast; public void To<T>(int id, T m, bool reliable) where T : struct, IBroadcast;
    public int SimulatedLagMs { get; set; } public float RoundTripSeconds { get; } }
public sealed class NetProp : MonoBehaviour { public int Id; public Rigidbody Body; public int Holder; }   // Holder -1 when free
public sealed class PropSync : MonoBehaviour { public NetProp Register(Rigidbody rb); public void Unregister(NetProp p);
    public void RequestGrab(NetProp p); public void RequestRelease(NetProp p, Vector3 velocity); public NetProp HeldByLocal { get; }
    public event Action<NetProp, int> HolderChanged; public Func<Vector3> LocalHoldPoint; }
public sealed class PlayerSync : MonoBehaviour { public Transform LocalBody; public Func<Vector3> LocalHand; public Transform AvatarOf(int id); }
```
Rules: max 6 players, a 7th connection is refused. Host simulates free props at 60 Hz and sends at 30 Hz. The grabber simulates what it holds and sends its pose; the host moves a kinematic body to that pose. A grab is granted to the first request the host receives; a refused client gets its prop back from the next host state within 1 s. On `PlayerLeft` every prop that player held becomes free and non-kinematic on the host.

- [ ] **Step 1:** Register scenario `net-carry` in `AutoTest`. Joiner: wait for `InSession`, walk to crate 0, grab, swing the view for 5 s measuring mean distance from hold point to crate, release, then report. Host: record crate 0's travel and holder changes. Keys: joiner `connected`, `grabGranted`, `meanGapM` (must be under 0.25), `propsSyncedCount` (8); host `clientJoined`, `sawGrabberHold`, `crateMovedM` (over 1.0), `releasedOnLeave`, `loggedErrors` (0).
- [ ] **Step 2:** Register scenario `net-contend`: host and joiner both request crate 0 in the same second. Keys on each: `exactlyOneHolder` true, `loserKeptControl` true (the loser can still move and can grab crate 1).
- [ ] **Step 3:** Register scenario `net-host-quits`: host calls `Application.Quit()` at 6 s. Joiner keys: `sessionEndedFired`, `reasonMentionsHost`, `backAtMenu`, `canHostAgain` (calls `HostLan()` and gets true).
- [ ] **Step 4:** Run `pwsh tools/unity.ps1 build; pwsh tools/unity.ps1 pair net-carry`. Expected: fails, scenario bodies reference missing types.
- [ ] **Step 5:** Implement the four files. Create the `NetworkManager` on an inactive GameObject, assign `SpawnablePrefabs = ScriptableObject.CreateInstance<DefaultPrefabObjects>()`, add `Tugboat` or `FishyFacepunch.FishyFacepunch`, then activate. `Boot` builds a flat test deck with 8 crates when started with `-scene netlab`.
- [ ] **Step 6:** Run `pwsh tools/unity.ps1 build` then `pair net-carry -LagMs 100`, `pair net-contend`, `pair net-host-quits`. Expected: all keys pass; `meanGapM` under 0.25 at 100 ms.
- [ ] **Step 7:** Commit: `feat(net): session, player sync, grabber-simulated props`

### Task 6: Dinghy, sea and camera

**Files:** Create `Game/DinghyBuilder.cs`, `Game/OceanRig.cs`, `Game/CameraRig.cs`, `Game/GameSettings.cs`, `Shaders/Ocean.shader`, `Shaders/Bilge.shader`, `Net/SimSync.cs`; Modify `Game/Boot.cs`, `Editor/BuildTools.cs`

**Interfaces:**
- Consumes: `SeaMath.Evaluate`, `HullModel`, `VoyageClock`, `NetSession`
- Produces:
```csharp
public static class Dinghy { public const float HalfBeam = 1.5f, HalfLength = 3f, Gunwale = 0.6f;       // floor top is y = 0
    public static readonly Vector3[] HoleSites = { new(-0.7f, 0, 1.2f), new(0.7f, 0, -1.2f), new(-1.5f, 0.1f, -0.5f), new(1.5f, 0.1f, 0.8f) };
    public static readonly Vector3 LadderOutside = new(-1.9f, 0, -2.4f), LadderTop = new(-0.9f, 0.1f, -2.4f), Spawn = new(0, 0.1f, -2f); }
public sealed class SimSync : MonoBehaviour { public static SimSync Instance { get; } public HullModel Hull { get; } public VoyageClock Clock { get; }
    public SeaPose Pose { get; } public float SeaIntensity { get; set; }        // host sets
    public event Action<int> SiteChanged; public event Action<VoyagePhase> PhaseChanged; }
public sealed class OceanRig : MonoBehaviour { public Transform Root { get; } public bool InSea(Vector3 worldPos, float depth); public Vector3 ToOcean(Vector3 world); public Vector3 ToWorld(Vector3 oceanLocal); }
public static class GameSettings { public static float HorizonLock01; public static float SloshExaggeration; public static float Fov; public static bool CameraShake; }   // defaults 1, 2, 75, true; saved to PlayerPrefs
```
`SimSync` on the host ticks `Hull` and `Clock` in `FixedUpdate` and sends `SimSnapshot` (sea time, intensity, flood, sink extra, phase, progress, per-site state, fix, hits left) reliably at 10 Hz and on every change. Clients keep a local sea time that advances with `Time.deltaTime` and eases toward the snapshot value. `siteUnderWater` is `site.LocalPos.y < Pose.WaterHeightAt(x, z)`.

- [ ] **Step 1:** Register scenario `dinghy-look` (single window): intensity 2, then shots `lock100`, `lock0`, `flooded50` (host sets flood by hitting site 0 three times and ticking), `awash` (past the line plus 20 s). Keys: `oceanClippedInsideHull` (sample the rendered pixel at the hull floor centre: not sea blue), `bilgeVisibleAt50` true, `loggedErrors` 0.
- [ ] **Step 2:** Register scenario `sea-agrees` (pair): after 8 s both windows report `Pose.Roll` at the same sea time. Key on joiner: `rollDifferenceDeg` under 0.3.
- [ ] **Step 3:** Run `pwsh tools/unity.ps1 build; pwsh tools/unity.ps1 selftest dinghy-look`. Expected: fails, types missing.
- [ ] **Step 4:** Implement. Ocean shader (URP unlit HLSL): discard fragments with `abs(x) < HalfBeam && abs(z) < HalfLength && y < Gunwale` in world space. Bilge plane: one quad at `y = Flood01 * 0.55`, rotated by `Pose.TiltInv`, clipped to the interior. Stripe at bilge height for 70%. Camera rotation is `Slerp(identity, Pose.TiltInv, HorizonLock01) * Euler(pitch, yaw, 0)`.
- [ ] **Step 5:** Run `selftest dinghy-look` and `pair sea-agrees`. Read all four screenshots: level horizon with a tilted boat at 100, tilted horizon at 0, water inside at 50, sea over the gunwale when awash.
- [ ] **Step 6:** Commit: `feat(game): static dinghy, moving sea, horizon lock`

### Task 7: Player, slosh, overboard, carrying

**Files:** Create `Game/PlayerController.cs`, `Game/Carry.cs`; Modify `Net/PlayerSync.cs`, `Net/PropSync.cs`, `Game/Boot.cs`

**Interfaces:**
- Consumes: `OceanRig.InSea`, `SimSync.Pose`, `PropSync`, `GameSettings`
- Produces:
```csharp
public sealed class PlayerController : MonoBehaviour { public bool Swimming { get; } public Vector3 Eye { get; } public float Yaw, Pitch; public bool InputEnabled;
    public void TeleportToDeck(Vector3 p); public event Action WentOverboard, ClimbedAboard; }
public sealed class Carry : MonoBehaviour { public NetProp Held { get; } public bool TryGrab(); public void Drop(); public void Throw(); public Vector3 HoldPoint { get; } }   // reach 3.2 m, hold 1.9 m ahead, throw 10 m/s
```
Walk 4 m/s, run 6.5, jump 5.2 m/s, swim 2.2 m/s. Stagger accelerates by `Slosh * 0.6` on the ground and `0.9` in the air. A player whose chest is in the sea becomes a swimmer in ocean space and drifts aft at the boat's speed (2.5 m/s cruising). Climb back within 2.6 m of `LadderOutside`. A prop in the sea becomes a floater: kinematic, ocean-space position synced by the host, drifting aft, hookable with Use within 16 m and 9 degrees of the crosshair. Anything below `y = -20` is forced to that same conversion.

- [ ] **Step 1:** Register scenario `overboard` (pair). Joiner: step off the side, wait 3 s, swim to the ladder, climb. Then throw crate 0 over the side, wait 3 s, hook it back. Keys on joiner: `becameSwimmer`, `leftBehindM` (over 3 in 2 s), `climbedBack`, `crateBecameFloater`, `crateHookedBack`; on host: `sawJoinerSwimming`, `floaterPositionGapM` (under 0.5 between the two windows), `nothingBelowMinus20`.
- [ ] **Step 2:** Add to `net-carry`: joiner throws crate 1; both windows report where it came to rest. Key: `throwRestGapM` under 0.5.
- [ ] **Step 3:** Run `pwsh tools/unity.ps1 build; pwsh tools/unity.ps1 pair overboard`. Expected: fails, types missing.
- [ ] **Step 4:** Implement. `Carry` uses `PropSync.RequestGrab` and never moves a prop the host has not granted.
- [ ] **Step 5:** Run `pair overboard -LagMs 100` and `pair net-carry -LagMs 100`. Expected: all keys pass.
- [ ] **Step 6:** Commit: `feat(game): player, slosh stagger, overboard handoff, carrying`

### Task 8: Holes and the five fixes

**Files:** Create `Game/HoleView.cs`, `Game/ToolItem.cs`; Modify `Net/SimSync.cs`, `Net/Messages.cs`, `Game/DinghyBuilder.cs`

**Interfaces:**
- Consumes: `HullModel.ApplyFix`, `FixRules`, `Carry.Held`, `SimSync.SiteChanged`
- Produces:
```csharp
public enum ToolKind : byte { None, TapeRoll, PasteTub, Bung, Plank }
public sealed class ToolItem : MonoBehaviour { public ToolKind Kind; public int UsesLeft; }      // TapeRoll 5, PasteTub 4, Bung 1, Plank 1
// SimSync additions
public void RequestFixProgress(int siteId, bool holdingUse);   // sent while Use is held on a site, 10 Hz
public float FixProgress01(int siteId); public int FixerOf(int siteId);                          // -1 when nobody
```
The host owns fix progress. The first player to hold Use on a leaking site with a tool becomes its fixer; others holding Use on that site count as helpers. Progress rate is `1 / FixRules.Seconds(kind, helped)`. Releasing Use, moving beyond 2 m, or disconnecting resets progress to 0. On completion the host calls `ApplyFix`, spends one use, and destroys the tool at zero uses. Holding any other carried prop against a leaking site and pressing Use jams it instantly: the prop is parked in the hole and returns as a free prop when the fix is knocked loose or pulled out with Use. `HoleView` shows state by scale and a water jet when leaking, a flat marker for each fix kind, and a progress ring.

- [ ] **Step 1:** Register scenario `fixes` (pair). Host opens all four sites. Joiner tapes site 0 (expect about 2 s), jams a crate into site 1, starts a plank on site 2 alone and reports progress after 3 s (expect 0.3), then the host holds Use on site 2 (expect done within 3 more seconds). Both hold Use on site 3 with tape in the same tick. Keys: `tapeSeconds` 1.8 to 2.4, `jamInstant`, `soloPlankProgressAt3s` 0.25 to 0.35, `helpedPlankDone`, `exactlyOneFixerOnSite3`, `loserStillMoves`, `crateReturnedWhenJamKnockedOut` (host calls `Hull.Hit(1)`).
- [ ] **Step 2:** Register scenario `fix-abandon` (pair): joiner starts a plank, quits at 50%. Host keys: `progressResetToZero`, `siteStillLeaking`, `plankDroppedAsProp`.
- [ ] **Step 3:** Run `pwsh tools/unity.ps1 build; pwsh tools/unity.ps1 pair fixes`. Expected: fails.
- [ ] **Step 4:** Implement. Spawn on the dinghy: 2 tape rolls, 1 paste tub, 3 bungs, 3 planks, 3 crates.
- [ ] **Step 5:** Run `pair fixes -LagMs 100` and `pair fix-abandon`. Expected: all keys pass.
- [ ] **Step 6:** Commit: `feat(game): holes, five fixes, jam-anything`

### Task 9: Bailing

**Files:** Create `Game/Bucket.cs`; Modify `Net/SimSync.cs`, `Game/DinghyBuilder.cs`

**Interfaces:**
- Consumes: `HullModel.Bail`, `Carry.Held`, `OceanRig`
- Produces: `public sealed class Bucket : MonoBehaviour { public float Litres { get; } public const float Capacity = 8f; }` and `SimSync.RequestScoop(int bucketPropId)`, `SimSync.RequestDump(int bucketPropId, Vector3 where)`.

A held bucket dipped below the bilge surface with Use scoops `8 * clamp01(0.5 + Flood01)` litres from the hull. Use again empties it: outside the gunwale the water is gone; inside, it goes back into the hull. The bucket's fill shows as a blue disc.

- [ ] **Step 1:** Register scenario `bail` (pair). Host floods to 30% and then planks every hole so nothing is leaking. Joiner scoops and dumps over the side three times, then scoops and dumps inside once. Keys: `floodAfterThreeDumps` 0.24 to 0.26 (each scoop at 30% is 6.4 L, 1.6%), `dumpInsideChangedNothing`, `bucketShowsFull`.
- [ ] **Step 2:** Run `pwsh tools/unity.ps1 build; pwsh tools/unity.ps1 pair bail`. Expected: fails.
- [ ] **Step 3:** Implement. Spawn 2 buckets.
- [ ] **Step 4:** Run `pair bail`. Expected: all keys pass.
- [ ] **Step 5:** Commit: `feat(game): bucket bailing`

### Task 10: The Scuttler

**Files:** Create `Sim/ScuttlerBrain.cs`, `Game/Scuttler.cs`; Test `Tests/EditMode/ScuttlerBrainTests.cs`; Modify `Net/Messages.cs`, `Game/HoleView.cs`

**Interfaces:**
- Consumes: `HullModel.Hit`, `NetProp`, `PropSync`, `OceanRig`
- Produces:
```csharp
public enum ScuttlerPhase : byte { Hiding, Walking, WindUp, Held, Overboard, Jammed }
public static class ScuttlerBrain { public const float WindUpSeconds = 1.5f, RestMin = 20f, RestMax = 30f, SwimBackSeconds = 30f, JamSeconds = 20f;
    public static int PickSite(IReadOnlyList<HoleSite> sites, System.Random rng);          // -1 only when sites is empty
    public static int CountFor(int players); }                                             // 1 for 1 to 2 players, 2 for 3 to 6
```
`PickSite` prefers, in order: an unfixed site that is not yet Large, then any fixed site, then any site. The Scuttler is a host-simulated `NetProp` capsule: it hides in a crate, walks to its site at 1.6 m/s, giggles and winds up for 1.5 s (the tell), then calls `Hull.Hit`. Grabbing it interrupts the wind-up. Thrown in the sea it swims back after 30 s and climbs the ladder. Jammed in a hole it holds for 20 s, then pops out and rests.

- [ ] **Step 1: Write the failing tests**
```csharp
static List<HoleSite> Sites(params (HoleState s, FixKind f)[] v) { var l = new List<HoleSite>(); for (int i = 0; i < v.Length; i++) l.Add(new HoleSite { Id = i, State = v[i].s, Fix = v[i].f }); return l; }
[Test] public void PrefersUnfixedSitesThatCanStillGetWorse() { var s = Sites((HoleState.Large, FixKind.None), (HoleState.Small, FixKind.Plank), (HoleState.Intact, FixKind.None));
    for (int seed = 0; seed < 50; seed++) Assert.AreEqual(2, ScuttlerBrain.PickSite(s, new System.Random(seed))); }
[Test] public void AttacksFixesWhenNothingElseIsLeft() { var s = Sites((HoleState.Large, FixKind.None), (HoleState.Small, FixKind.Plank));
    for (int seed = 0; seed < 50; seed++) Assert.AreEqual(1, ScuttlerBrain.PickSite(s, new System.Random(seed))); }
[Test] public void NeverStallsWhenEverythingIsWrecked() { var s = Sites((HoleState.Large, FixKind.None), (HoleState.Large, FixKind.None)); Assert.GreaterOrEqual(ScuttlerBrain.PickSite(s, new System.Random(1)), 0); }
[Test] public void EmptyHullGivesMinusOne() => Assert.AreEqual(-1, ScuttlerBrain.PickSite(new List<HoleSite>(), new System.Random(1)));
[Test] public void HeadCount() { Assert.AreEqual(1, ScuttlerBrain.CountFor(2)); Assert.AreEqual(2, ScuttlerBrain.CountFor(3)); Assert.AreEqual(2, ScuttlerBrain.CountFor(6)); }
```
- [ ] **Step 2:** Run `pwsh tools/unity.ps1 test -Filter ScuttlerBrainTests`. Expected: compile error.
- [ ] **Step 3:** Implement `ScuttlerBrain`. Run again. Expected: 5 passed.
- [ ] **Step 4:** Register scenario `scuttler` (pair), with rest shortened to 3 s by `-fast`. Keys on host: `punchLandedAfterWindUp`, `windUpSeconds` 1.4 to 1.7, `grabCancelledPunch`, `thrownOverboardBecameSwimmer`, `returnedAfterSeconds` 29 to 32 (use real 30 s here), `jamHeldSeconds` 19 to 21, `poppedOutAfterJam`; on joiner: `sawGiggleEvent`, `scuttlerPositionGapM` under 0.5.
- [ ] **Step 5:** Run `pwsh tools/unity.ps1 build; pwsh tools/unity.ps1 pair scuttler`. Expected: fails. Implement `Scuttler.cs`. Run again. Expected: all keys pass.
- [ ] **Step 6:** Commit: `feat(game): scuttler brain and body`

### Task 11: Run flow and payout screen

**Files:** Create `Game/RunFlow.cs`, `Game/PayoutScreen.cs`; Modify `Game/Boot.cs`, `Net/SimSync.cs`

**Interfaces:**
- Consumes: `VoyageClock`, `Payout.Assess`, `Payout.Pay`, `NetSession`, `ScuttlerBrain.CountFor`
- Produces: `public sealed class RunFlow : MonoBehaviour { public const int DeliveryFee = 500; public int Purse { get; } public int VoyagesDone { get; } public void RequestReady(bool ready); public void HostCastOff(); public void HostSailAgain(); }`

Flow: menu (Host LAN, Join LAN, Host on Steam, Join Steam ID, settings sliders) to dock (boat moored, players ready up, joining allowed) to sailing (joining refused, sea intensity ramps 1 to 2 over the voyage, Scuttlers spawned by head count) to arrived or sunk. Then the payout screen on every client: one line per `ConditionReport` field with its points, condition percent, fee, pay, and running purse. The host presses Sail Again and everything resets to the dock with fresh props.

- [ ] **Step 1:** Register scenario `full-run` (pair), with the voyage shortened to 40 s by `-fast`. Host readies and casts off, both idle, host opens site 0 fully and tapes site 1. Keys: `joinRefusedWhileSailing` (a third window is not needed; the joiner leaves and tries to rejoin at 10 s, then the test continues with the host alone), `arrived`, `payoutShownOnHost`, `conditionPctMatchesAssess`, `purseAfter` equals the computed pay, `sailAgainResetHull` (all sites Intact, flood 0), and a second voyage where the host floods past the line: `sunkPaysZero`.
- [ ] **Step 2:** Run `pwsh tools/unity.ps1 build; pwsh tools/unity.ps1 pair full-run`. Expected: fails.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run `pair full-run`, then `selftest dinghy-look` and every earlier `pair` scenario as a regression pass. Expected: all pass. Read the payout screenshot.
- [ ] **Step 5:** Commit: `feat(game): run flow and payout screen`

### Task 12: Steam lobby and invites

**Files:** Create `Net/SteamLobby.cs`; Modify `Net/NetSession.cs`, `Game/RunFlow.cs`

**Interfaces:**
- Consumes: `NetSession.HostSteam`, `NetSession.JoinSteam`
- Produces: `public sealed class SteamLobby : MonoBehaviour { public bool SteamReady { get; } public string LocalSteamId { get; } public Task<bool> CreateFriendsLobby(int maxMembers); public bool OpenInviteOverlay(); public void Leave(); public event Action<string> JoinRequested; }` (argument is the host's Steam ID, read from lobby data key `hostSteamId`).

Adapt, do not copy, `C:\PFS\projects\fur-ever-yours\Assets\Game\Scripts\Networking\SteamLobbyService.cs`. Hosting on Steam creates a friends-only lobby of 6, stores the host's Steam ID on it, and shows an Invite Friends button on the dock. Accepting an invite from the Steam overlay joins the lobby and connects. If Steam is not running, the Steam buttons are disabled with "Steam is not running" and LAN still works.

- [ ] **Step 1:** Register scenario `steam-init` (single window): keys `steamReadyOrCleanMessage` (true when Steam initialised, or when it did not and the menu shows the message with no logged errors), `lanStillWorks`.
- [ ] **Step 2:** Run `pwsh tools/unity.ps1 build; pwsh tools/unity.ps1 selftest steam-init`. Expected: fails. Implement. Run again with Steam running and again with `-nosteam`. Expected: pass both ways.
- [ ] **Step 3 (needs Joel and a second Steam account on a second PC):** host on Steam, invite, friend accepts, both carry a crate and fix a hole. Record round trip shown on the HUD. Write the result into `docs/playtests/2026-xx-xx-steam-relay.md`. This step cannot be automated and blocks Task 13.
- [ ] **Step 4:** Commit: `feat(net): steam lobby and invites`

### Task 13: Playtest build and protocol

**Files:** Create `docs/playtests/m1-protocol.md`, `tools/package-playtest.ps1`; draft `C:\PFS\vault\99-Agent\proposals\adr-shipfaced-static-ship.md` and `adr-shipfaced-netcode.md`

- [ ] **Step 1:** Write `m1-protocol.md`: four players, 30 minutes, Discord voice, screen recording on the host. Say nothing about controls beyond the on-screen help. Afterwards each tester answers separately: what was the funniest moment, what was boring, would you play again tonight. The observer counts unprompted laughs and "one more" requests. Pass: at least three distinct unprompted laughs and at least three of four ask for another run. Fail means stop and rethink before M2.
- [ ] **Step 2:** Write `tools/package-playtest.ps1`: build, copy `game/Builds/Shipfaced` to `game/Builds/shipfaced-m1-<yyyyMMdd>`, add a one-page `HOW-TO-PLAY.txt`, zip it. Run it. Expected: a zip under 200 MB that launches on a PC without Unity.
- [ ] **Step 3:** Run every scenario once more from the packaged build. Expected: all pass.
- [ ] **Step 4:** Read `C:\PFS\vault\70-Meta\schema\` for the ADR note type, then draft the two ADRs into the proposals folder with complete frontmatter and `origin: agent`. Append the operations log line the vault constitution requires. Tell Joel they are proposals.
- [ ] **Step 5:** Commit: `docs: m1 playtest protocol and packaging`. Report to Joel that M1 is ready for the human session and is not passed.

---

## Self-review notes

- Spec coverage for M1 ("holes, all five fixes, bucket, flooding, sinking, one Scuttler, payout screen"): Tasks 3, 8, 9, 3, 3 and 6, 10, 4 and 11. Comfort setting (spec section 8): Task 6 and the Task 11 menu. Steam, 1 to 6 players, grabber authority, no host migration: Tasks 5 and 12.
- Deliberately not in M1: port, shop, harbor fee, job board, loot, cosmetics, storms, pirates, kraken, sharks, seagulls, voice, steering. They are M2 and M3 in the spec.
- Review Focus lines map to: 1 `net-host-quits`, 2 `net-contend` and `fixes`, 3 `net-carry` and `fix-abandon`, 4 `OneBigStepEqualsManySmallSteps`, 5 `overboard`.
