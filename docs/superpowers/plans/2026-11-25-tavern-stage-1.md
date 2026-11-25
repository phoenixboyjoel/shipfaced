# Tavern Lobby, Stage 1: A Place to Gather. Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** In port the crew stands in a tavern as sailors with their own colour and hat, signs on at a notice board to start the voyage, comes to on the dinghy, and is back in the tavern after the payout.

**Architecture:** The tavern is a sealed room built in code in the existing scene, 60 m above the boat, switched on per window while that window's player is ashore. Rules (sign-on, looks) are pure code in `Shipfaced.Sim`; the host decides them and every window shows the same. The existing run flow keeps its phases: "Dock" now means "ashore in the tavern", and leaving it is a host-driven fade that moves every player onto the dinghy and only then casts off.

**Tech Stack:** Unity 6000.3.21f1 (URP, Mono), FishNet broadcasts through `NetSession`, NUnit EditMode tests, scenarios through `tools/unity.ps1`, models from Blender 5.2 scripts through `tools/art.ps1`, glTFast 6.20.0.

**Spec:** `docs/superpowers/specs/2026-11-24-tavern-lobby-design.md` (sections 6.1, 6.2, 6.3, 6.6, 6.9, 6.11 are stage 1). Parent: `docs/superpowers/specs/2026-11-22-shipfaced-design.md`.

## Global Constraints

- Branch `feature/tavern-lobby`. Commit per task, one concern per commit. Never push. Never run git outside this repo.
- The playtest zip and branch `m1/dinghy-greybox` are not touched.
- No purchases, paid services or asset store downloads. No sound in stage 1.
- `Shipfaced.Sim` holds pure rules: UnityEngine math types only, no MonoBehaviours, no scene access, no `Time`, no `UnityEngine.Random`.
- The host owns state. A request's sender comes from the session, never from the message. The host checks requests against its own records.
- The rules of the voyage do not change: nothing a player can do at sea, nothing the hull, props or Scuttlers do, and no existing scenario check changes meaning. `PlayerSync.AvatarOf(id)` keeps returning a transform 0.85 m above the player's feet.
- With the run flow off (`AutoTest.RunFlowActive` false) no tavern is built and every window starts where it does today.
- The tavern is on in a window only when the run flow is active, the window is in a session and its player is ashore. At the menu the dinghy shows as today.
- Nothing in the tavern is moved by the sea; nobody in it can swim; the camera's horizon lock is off there. A player outside the room is put back at their tavern spot, never on the dinghy.
- The tavern floor is at least 40 m above the highest the sea can stand at that spot, and the room is outside `Dinghy.InFootprint`.
- Colour is the one palette texture and the two palette materials. A player's colour is a UV swap. No new materials.
- Every tavern body is a code-built primitive with its collider; a model hangs under it (`ArtLibrary.Attach`). `-greybox` draws the primitives.
- On-screen words go in `Game/Copy.cs` as placeholders. The tavern, the drink and the contract are not named.
- Automated runs never create a Steam lobby, open the overlay, or send or accept an invite. Every launch goes through `tools/unity.ps1` with `-autotest`.
- A scenario check must be shown failing under a deliberate break before it counts (the repo's honest-keys rule).
- Never run `tools/art.ps1 approve`. New models stay at status "review" until Joel approves them.
- Unity runs one at a time, in the foreground or as a tracked background job; `build` before any scenario run.

## Review Focus

1. **Returning from a voyage that sank.** Players are swimming when the payout ends. Expected: every player arrives ashore dry, at their spot, with the sea's effects off. Test in Task 7 (`tavern-signon`: `ashoreAndDryAfterSinking`). (Arriving at sea holding a tavern prop is stage 2's case: stage 1 has nothing to hold ashore.)
2. **A player who joins during the countdown or the fade.** Expected: a join cancels the 5 s countdown; once the fade starts joins are closed. Tests in Task 1 (`AJoinerCancelsTheCountdown`) and Task 7 (`acceptingJoinsDuringFade`).
3. **A player outside the room** (fell through, teleported by a bug). Expected: back at their tavern spot within a frame, never swimming, never on the dinghy. Test in Task 6 (`tavern-room`: `strayPlayerReturned`).
4. **The host's window is not special.** Expected: the host cannot start a voyage except through the board, and a client's knife counts the same as the host's. Tests in Task 1 and Task 7 (`oldKeysDoNothing`, `clientAloneStartsLastCall`).
5. **Session ends while ashore, mid-fade, or at sea.** Expected: every window is back at the menu on the dinghy with the tavern off, the fade cleared and no knife or look left over. Test in Task 7 (`session-end-clean` additions).

---

## File structure

| File | Responsibility |
|---|---|
| `Sim/SignOn.cs` | Sign-on rules: who is enough, countdown, last call, go. |
| `Sim/Looks.cs` | Colour and hat lists; a joiner's colour; correcting a bad look. |
| `Net/LookSync.cs` | Looks over the wire: request, host table, late joiners. |
| `Net/Messages.cs` | `LookRequestMsg`, `LooksMsg`, `DepartMsg`; `RunStateMsg` gains sign-on fields. |
| `Net/PlayerSync.cs` | Raises `AvatarCreated` / `AvatarRemoved`; exposes `HandTargetOf`. No drawing change of its own. |
| `Game/Sailors.cs` | Draws a sailor on every avatar: model, colour, hat, bob, arms; grey-box colour. Owns the local sailor. |
| `Game/PaletteSwap.cs` | A mesh with one palette swatch moved to another, cached. Reads swatch colours from the palette texture. |
| `Game/TavernBuilder.cs` | Builds the room, furniture, board and chest bodies and their models. Positions and sizes live here. |
| `Game/Tavern.cs` | On/off for this window, each player's spot, bringing a stray back, the fill light swap. |
| `Game/NoticeBoard.cs` | The board: knives drawn per signer, the clock text, the use-key action. |
| `Game/LooksChest.cs` | The picker and the pulled-back camera. |
| `Game/ScreenFade.cs` | A black full-screen fade. |
| `Game/RunFlow.cs` | Ready becomes signed; the board decides departure; depart and return sequences; the 15 s return. |
| `Game/PlayerController.cs`, `Game/CameraRig.cs` | `Ashore`: no slosh, no swim, no horizon lock; use-key routing ashore. |
| `Game/VoyageHud.cs`, `Game/Copy.cs` | The tavern panel in place of the dock panel. |
| `Game/Scenarios/TavernScenarios.cs` | `looks`, `tavern-room`, `tavern-signon`. |
| `tools/blender/assets/sailor.py`, `hats.py`, `tavern.py` | The models. |

Paths are under `game/Assets/Shipfaced/` unless they start with `tools/` or `docs/`.

---

### Task 1: Sign-on rules

**Files:** Create `Sim/SignOn.cs`, `Tests/EditMode/SignOnTests.cs`

**Interfaces:**
- Produces:
  ```csharp
  namespace Shipfaced.Sim {
    public enum SignOnState : byte { Waiting, LastCall, Countdown, Go }
    public sealed class SignOn {
      public const float CountdownSeconds = 5f, LastCallSeconds = 30f;
      public SignOnState State { get; }
      public float SecondsLeft { get; }             // of the clock that is showing; 0 when Waiting or Go
      public static int Needed(int crew);            // (crew + 1) / 2, 0 for an empty crew
      public void Tick(float dt, int signed, int crew);
      public void Reset();
    }
  }
  ```
- Rules `Tick` implements: `crew <= 0` or `signed < Needed(crew)` gives Waiting and clears both clocks. `signed >= Needed(crew)` runs the last-call clock from 30 s; it keeps running, without restarting, for as long as that holds. `signed == crew` also runs the countdown from 5 s; anything that makes `signed != crew` clears the countdown. State is Countdown while the countdown runs, else LastCall. Either clock reaching 0 gives Go, and Go stays until `Reset`.

- [ ] **Step 1: Write the failing tests**

```csharp
using NUnit.Framework;

namespace Shipfaced.Sim.Tests
{
    public class SignOnTests
    {
        static SignOn After(float seconds, int signed, int crew, SignOn s = null)
        { s ??= new SignOn(); for (float t = 0; t < seconds - 1e-4f; t += 0.1f) s.Tick(0.1f, signed, crew); return s; }

        [Test] public void NeededIsHalfRoundedUp() { Assert.AreEqual(0, SignOn.Needed(0)); Assert.AreEqual(1, SignOn.Needed(1)); Assert.AreEqual(1, SignOn.Needed(2)); Assert.AreEqual(2, SignOn.Needed(3)); Assert.AreEqual(3, SignOn.Needed(6)); Assert.AreEqual(4, SignOn.Needed(8)); }
        [Test] public void NobodySignedWaitsForever() { var s = After(120f, 0, 4); Assert.AreEqual(SignOnState.Waiting, s.State); Assert.AreEqual(0f, s.SecondsLeft); }
        [Test] public void EveryoneSignedCountsDownFiveSeconds() { var s = After(4.8f, 3, 3); Assert.AreEqual(SignOnState.Countdown, s.State); Assert.AreEqual(0.2f, s.SecondsLeft, 0.11f); s = After(0.4f, 3, 3, s); Assert.AreEqual(SignOnState.Go, s.State); }
        [Test] public void ACrewOfOneCountsDown() { var s = After(1f, 1, 1); Assert.AreEqual(SignOnState.Countdown, s.State); s = After(4.2f, 1, 1, s); Assert.AreEqual(SignOnState.Go, s.State); }
        [Test] public void OneOfTwoStartsLastCall() { var s = After(1f, 1, 2); Assert.AreEqual(SignOnState.LastCall, s.State); Assert.AreEqual(29f, s.SecondsLeft, 0.11f); s = After(29.2f, 1, 2, s); Assert.AreEqual(SignOnState.Go, s.State); }
        [Test] public void OneOfThreeIsNotEnough() { Assert.AreEqual(SignOnState.Waiting, After(60f, 1, 3).State); }
        [Test] public void PullingAKnifeCancelsTheCountdownButNotLastCall() { var s = After(3f, 3, 3); s = After(1f, 2, 3, s); Assert.AreEqual(SignOnState.LastCall, s.State); Assert.AreEqual(26f, s.SecondsLeft, 0.11f); s = After(1f, 3, 3, s); Assert.AreEqual(SignOnState.Countdown, s.State); Assert.AreEqual(4f, s.SecondsLeft, 0.11f); }
        [Test] public void AJoinerCancelsTheCountdown() { var s = After(4f, 2, 2); s = After(2f, 2, 3, s); Assert.AreEqual(SignOnState.LastCall, s.State); Assert.AreNotEqual(SignOnState.Go, s.State); }
        [Test] public void AJoinerDoesNotRestartLastCall() { var s = After(10f, 2, 3); s = After(1f, 2, 4, s); Assert.AreEqual(SignOnState.LastCall, s.State); Assert.AreEqual(19f, s.SecondsLeft, 0.11f); }
        [Test] public void DroppingBelowHalfStopsAndResetsLastCall() { var s = After(10f, 2, 3); s = After(1f, 1, 3, s); Assert.AreEqual(SignOnState.Waiting, s.State); s = After(1f, 2, 3, s); Assert.AreEqual(29f, s.SecondsLeft, 0.11f); }
        [Test] public void GoStaysUntilReset() { var s = After(6f, 1, 1); s.Tick(1f, 0, 1); Assert.AreEqual(SignOnState.Go, s.State); s.Reset(); Assert.AreEqual(SignOnState.Waiting, s.State); }
        [Test] public void OneBigStepEqualsManySmallSteps() { var a = new SignOn(); a.Tick(5.5f, 2, 2); Assert.AreEqual(SignOnState.Go, a.State); var b = new SignOn(); b.Tick(31f, 1, 2); Assert.AreEqual(SignOnState.Go, b.State); }
    }
}
```

- [ ] **Step 2: Run them and see them fail.** `pwsh tools/unity.ps1 test -Filter SignOnTests`. Expected: compile errors naming `SignOn`.
- [ ] **Step 3: Implement `Sim/SignOn.cs`** to the Interfaces block.
- [ ] **Step 4: Run them and see them pass.** `pwsh tools/unity.ps1 test -Filter SignOnTests`. Expected: `passed=12 failed=0`.
- [ ] **Step 5: Run the whole suite.** `pwsh tools/unity.ps1 test`. Expected: `passed=80 failed=0`.
- [ ] **Step 6: Commit** `feat(sim): sign-on rules for the notice board`.

---

### Task 2: Look rules

**Files:** Create `Sim/Looks.cs`, `Tests/EditMode/LooksTests.cs`

**Interfaces:**
- Produces:
  ```csharp
  namespace Shipfaced.Sim {
    public struct Look : System.IEquatable<Look> { public byte Colour, Hat; }
    public static class Looks {
      public const int Colours = 8, Hats = 6;        // hat 0 is no hat
      public static byte FirstFreeColour(System.Collections.Generic.ICollection<byte> taken);   // lowest index not taken; 0 if all are
      public static Look Settle(Look wanted, System.Collections.Generic.ICollection<byte> takenByOthers);
    }
  }
  ```
- `Settle`: a hat of `Hats` or more becomes 0. A colour of `Colours` or more, or one in `takenByOthers`, becomes `FirstFreeColour(takenByOthers)`. Otherwise unchanged.

- [ ] **Step 1: Write the failing tests**

```csharp
using System.Collections.Generic;
using NUnit.Framework;

namespace Shipfaced.Sim.Tests
{
    public class LooksTests
    {
        static readonly byte[] None = new byte[0];
        [Test] public void FirstJoinerGetsColourZero() { Assert.AreEqual(0, Looks.FirstFreeColour(None)); }
        [Test] public void AJoinerGetsTheLowestFreeColour() { Assert.AreEqual(1, Looks.FirstFreeColour(new byte[] { 0, 2 })); Assert.AreEqual(3, Looks.FirstFreeColour(new byte[] { 0, 1, 2 })); }
        [Test] public void WithEveryColourTakenAJoinerSharesColourZero() { Assert.AreEqual(0, Looks.FirstFreeColour(new byte[] { 0, 1, 2, 3, 4, 5, 6, 7 })); }
        [Test] public void AFreeColourAndARealHatAreKept() { var l = Looks.Settle(new Look { Colour = 5, Hat = 3 }, new byte[] { 0, 1 }); Assert.AreEqual(5, l.Colour); Assert.AreEqual(3, l.Hat); }
        [Test] public void ATakenColourIsReplaced() { Assert.AreEqual(2, Looks.Settle(new Look { Colour = 1, Hat = 0 }, new byte[] { 0, 1 }).Colour); }
        [Test] public void AMadeUpColourIsReplaced() { Assert.AreEqual(0, Looks.Settle(new Look { Colour = 200, Hat = 0 }, None).Colour); }
        [Test] public void AMadeUpHatBecomesNoHat() { Assert.AreEqual(0, Looks.Settle(new Look { Colour = 0, Hat = 6 }, None).Hat); Assert.AreEqual(5, Looks.Settle(new Look { Colour = 0, Hat = 5 }, None).Hat); }
        [Test] public void SixPlayersNeverShareAColour() { var taken = new List<byte>(); for (int i = 0; i < 6; i++) { byte c = Looks.Settle(new Look { Colour = 0, Hat = 0 }, taken).Colour; CollectionAssert.DoesNotContain(taken, c); taken.Add(c); } }
    }
}
```

- [ ] **Step 2: Run them and see them fail.** `pwsh tools/unity.ps1 test -Filter LooksTests`. Expected: compile errors naming `Looks`.
- [ ] **Step 3: Implement `Sim/Looks.cs`.**
- [ ] **Step 4: Run them and see them pass.** Expected: `passed=8 failed=0`; whole suite `passed=88 failed=0`.
- [ ] **Step 5: Commit** `feat(sim): look rules, eight colours and six hats`.

---

### Task 3: Looks over the wire

**Files:** Create `Net/LookSync.cs`. Modify `Net/Messages.cs`, `Game/Boot.cs` (`BuildNet` adds it after `PlayerSync`), `Game/GameSettings.cs`. Create `Game/Scenarios/TavernScenarios.cs`; modify `Game/Boot.cs` (register), `tools/unity.ps1` (table row).

**Interfaces:**
- Consumes: `Looks.Settle`, `Looks.FirstFreeColour`; `NetSession.OnHost/OnClient/ToHost/ToAll/To`, `PlayerJoined`, `PlayerLeft`, `SessionEnded`, `InSession`, `LocalId`, `PlayerIds`.
- Produces:
  ```csharp
  // Net/Messages.cs
  public struct LookRequestMsg : IBroadcast { public byte Colour, Hat; }                    // client to host, reliable
  public struct LooksMsg : IBroadcast { public int[] Ids; public byte[] Colours, Hats; }   // host to all, reliable: the whole table
  // Net/LookSync.cs
  public sealed class LookSync : MonoBehaviour {
    public static LookSync Instance { get; }
    public Look LookOf(int id);                       // a default Look (colour 0, no hat) for an unknown id
    public event System.Action Changed;               // any player's look changed, or the table was cleared
    public void Request(Look wanted);                 // this window asks for a look; the host settles it
    public Look Wanted;                               // what this window asks for on joining; Game sets it from GameSettings
  }
  // Game/GameSettings.cs
  public static int LookColour = -1, LookHat = 0;     // -1: no saved colour, take the first free one. Keys "lookColour", "lookHat".
  ```
- Behaviour: when this window finds itself in a session (first `FixedUpdate` with `InSession` true since the last session end) it sends `Request(Wanted)`; the host does the same for itself directly. The host settles each request against the colours of the other players, stores it, and sends the whole table to all; it also sends the table to all on `PlayerJoined` and drops a leaver on `PlayerLeft`. A `LooksMsg` whose arrays differ in length, or longer than 16, is ignored. A request from a player who has no look yet with `Colour >= Looks.Colours` (what `LookColour = -1` sends as 255) gets the first free colour. On `SessionEnded` the table clears and `Changed` fires.
- Scenario `looks` (pair, run flow off, dinghy scene). Game sets `LookSync.Wanted` from `GameSettings` in `Boot.BuildDinghy` and `BuildNetLab`. A paired scenario's session starts before its body runs, so the scenario changes looks with `Request`, not `Wanted`.

- [ ] **Step 1: Write the scenario** `looks` in `TavernScenarios.cs` and add its row `@{ N = 'looks'; M = 'pair' }` to `$AllScenarios`. Keys (each window reports its own unless marked):
  - `connected`
  - `initialColoursDiffer`: within 3 s of connecting both ids have a look and their colours differ (each window joined asking for whatever its settings held).
  - Then each window asks for colour 4, hat 2: the host at once, the joiner one second later.
  - `coloursDiffer`: the two ids' colours still differ.
  - `hostKeptColour4` and `joinerDidNotGetColour4`: the host has 4; the joiner, who asked second, has the lowest colour that is not 4.
  - `hatsAre2`: both hats are 2.
  - joiner then requests colour 6, hat 5: `changeShownHere` (this window sees 6 and 5 within 3 s), host reports `changeSeenByHost`.
  - joiner sends a raw `LookRequestMsg { Colour = 4, Hat = 99 }` (the host's colour, a made-up hat): `takenColourRefused` (joiner's colour is not 4), `madeUpHatBecameNone` (joiner's hat is 0).
  - `tableSizeIs2`.
  - joiner leaves; host reports `leaverDropped` (the joiner's id reads as the default look and `tableSizeIs1`).
- [ ] **Step 2: Build and run it and see it fail.** `pwsh tools/unity.ps1 build` then `pwsh tools/unity.ps1 pair looks`. Expected: compile errors naming `LookSync`.
- [ ] **Step 3: Implement** the messages, `LookSync`, the `GameSettings` fields (loaded and saved with the others), and the `Boot` wiring.
- [ ] **Step 4: Build and run it and see it pass.** Expected: `OK: pair looks`, every key true, `loggedErrors = 0` in both files.
- [ ] **Step 5: Show the keys can fail.** One temporary break build: make the host skip `Looks.Settle` and store the request as sent, and make it not send on `PlayerLeft`. Expected FAIL on `coloursDiffer`, `joinerDidNotGetColour4`, `takenColourRefused`, `madeUpHatBecameNone`, `leaverDropped`. Restore with `git checkout -- game`, rebuild, re-run green.
- [ ] **Step 6: Regressions.** `pwsh tools/unity.ps1 test` (88 pass) and `pwsh tools/unity.ps1 all -Only net-carry,net-host-quits,net-full,full-run,session-end-clean`. Expected: all PASS.
- [ ] **Step 7: Commit** `feat(net): players have a look the host settles`.

---

### Task 4: The sailor and the hats (Blender)

**Files:** Create `tools/blender/assets/sailor.py`, `tools/blender/assets/hats.py`. Modify `tools/blender/sf_kit/palette.py`, `tools/blender/build_art.py` (`MODELS`), `tools/blender/register_art.py` (`ABOUT`).

**Interfaces:**
- Produces, as `.glb` files under `Resources/Models/`:
  - `sailor`: root `sailor`; parts `Body`, `EyeL`, `EyeR`, `PupilL` (child of `EyeL`), `PupilR` (child of `EyeR`), `Jaw`, `ArmL`, `ForearmL` (child of `ArmL`), `ArmR`, `ForearmR` (child of `ArmR`), `FootL`, `FootR`; empties `HatSocket` (top of the head) and `HandR` (end of `ForearmR`). Each part's origin is its joint. Centred on the origin, front toward -Y, inside 0.6 x 0.6 x 1.7 m (the capsule), so the feet are at z = -0.85.
  - `hat_bandana`, `hat_tricorn`, `hat_cap`, `hat_pot`, `hat_bucket`: one part `Body` each, origin where it meets `HatSocket`, sitting on z = 0.
  - Hat index to model: 1 bandana, 2 tricorn, 3 cap, 4 pot, 5 bucket (0 is no hat).
- Palette: append, in this order and after every existing swatch, `crew_0` to `crew_7`. `crew_0` is the swatch the sailor's body, arms and feet and every hat's "crew" trim are painted with; nothing else may use any `crew_*` swatch. Colours: eight clearly different, saturated colours, none close to the Scuttler purple, the bucket green or the crate tan.
- Specs: sailor budget 2000 triangles, `size=(0.6, 0.6, 1.7)`, `centre="origin"`, `centre_slack=0.06`, `parts` as listed. Hats budget 300 each, `size=(0.5, 0.5, 0.4)`, `centre="base"`.
- Three sailor variants `a`, `b`, `c` in `sailor.VARIANTS` with a `PICK`, as `scuttler.py` does; `sailor_variants` is a render-only sheet. Variant a: a plain bean. b: taller and thinner with a big jaw. c: short and wide with tiny legs. All share the part names.

- [ ] **Step 1: Add the swatches**, then `pwsh tools/art.ps1 selftest`. Expected: `ART PASS` (palette still valid).
- [ ] **Step 2: Write `sailor.py` and `hats.py`** and register them in `MODELS` (folders `characters/shipfaced_sailor` and `props/shipfaced_hats`) and in `ABOUT`.
- [ ] **Step 3: Build.** `pwsh tools/art.ps1 build -Only sailor,sailor_variants,hat_bandana,hat_tricorn,hat_cap,hat_pot,hat_bucket`. Expected: `failed=0`.
- [ ] **Step 4: Look at every sheet** in `docs/art/review/` with the image tool and describe each in the task report: does the sailor read as a bean with eyes on the front; is each hat recognisable.
- [ ] **Step 5: Rebuild everything and confirm nothing else moved.** `pwsh tools/art.ps1 build`, then `git status --short game/Assets/Shipfaced/Resources/Models`. Expected: only new files and `sf_palette.png` changed, plus `scuttler.glb` (known to differ between builds: `git checkout` it).
- [ ] **Step 6: Import and register.** `pwsh tools/unity.ps1 setup`; `python tools/blender/register_art.py --repo <repo> --media Q:/PFS-Media`. Expected: `OK: setup`; `SF_REGISTER_RESULT ok=12 failed=0`, the six new ones at `review`.
- [ ] **Step 7: Commit** `feat(art): the sailor, three variants, and five starter hats`.

---

### Task 5: Sailors on players

**Files:** Create `Game/Sailors.cs`, `Game/PaletteSwap.cs`. Modify `Net/PlayerSync.cs`, `Game/Boot.cs`, `Editor/BuildTools.cs` (palette texture readable), `Game/Scenarios/TavernScenarios.cs`, `Game/Scenarios/ArtScenarios.cs` (`SliceModels` gains the sailor and hats).

**Interfaces:**
- Consumes: `LookSync.LookOf`, `LookSync.Changed`; `ArtLibrary.Attach`, `ArtLibrary.Part`, `ArtLibrary.Has`; sailor part names from Task 4.
- Produces:
  ```csharp
  // Net/PlayerSync.cs (additions only; nothing it draws changes)
  public event System.Action<int, Transform, Transform> AvatarCreated;   // id, body capsule, hand sphere
  public event System.Action<int> AvatarRemoved;
  public bool TryGetShown(int id, out Vector3 handTarget, out bool holding);   // the smoothed hand position this window draws
  // Game/PaletteSwap.cs
  public static class PaletteSwap {
    public const int Crew0 = 34;                              // palette.INDEX["crew_0"]; `eightCrewSwatchesDiffer` fails if they drift apart
    public static Color Swatch(int index);                    // read from the palette texture
    public static Mesh Recoloured(Mesh source, int fromSwatch, int toSwatch);   // cached per (mesh, to)
  }
  // Game/Sailors.cs
  public sealed class Sailors : MonoBehaviour {
    public static Sailors Instance { get; }
    internal PlayerSync Players; internal LookSync Looks; internal NetSession Session;
    public bool Modelled(int id);                             // a sailor model is drawn for this player
    public Transform HatOf(int id);                           // the hat drawn on this player, null for none
    public Color ColourOf(int id);
    internal Transform LocalSailor { get; }                   // this window's own sailor; hidden unless shown
    internal void ShowLocal(bool show);
  }
  ```
- Behaviour:
  - On `AvatarCreated`: with a model, attach `sailor` under the capsule at real size, switch the capsule's renderer off and keep the hand sphere hidden; in grey box, tint the capsule with a `MaterialPropertyBlock` (`_BaseColor` = the player's swatch colour) and leave the sphere as it is.
  - Colour: every mesh of the sailor and its hat is replaced by `PaletteSwap.Recoloured(mesh, Crew0, Crew0 + colour)`.
  - Hat: the model for the look's hat under `HatSocket`; none for 0. Rebuilt on `LookSync.Changed`.
  - Motion, per window, in `LateUpdate`, no allocation: a walk bob (the model rises and falls up to 3 cm at a rate set by ground speed), feet alternating, both arms hanging and swinging as damped pendulums driven by the body's acceleration, pupils lagging as the Scuttler's do. While holding, `ArmR` and `ForearmR` turn so `HandR` points at the hand target; the hand need not reach it.
  - The local sailor follows `Players.LocalBody`, is built the same way and is hidden until `ShowLocal(true)`.
  - `AvatarOf` is untouched.

- [ ] **Step 1: Extend the scenario `looks`** (both windows) with: `otherIsModelledUnlessGreybox` (`Modelled(other) == !ArtLibrary.Greybox`), `otherColourMatchesLook` (`ColourOf(other)` equals `PaletteSwap.Swatch(Crew0 + LookOf(other).Colour)` within 0.02), `otherHatMatchesLook` (`HatOf(other)` is null exactly when the hat is 0, and with art on its name is the hat model's), `avatarStillAtChestHeight` (`AvatarOf(other).position.y - other's feet y` is 0.85 within 0.05 while standing), `eightCrewSwatchesDiffer` (the eight swatch colours are pairwise more than 0.15 apart and none is magenta), `armPointsAtHeldThing` (after the other window grabs a crate: the angle between `HandR`'s direction from `ArmR` and the direction to the hand target is under 25 degrees; art only), and pictures `looks-other` and `looks-holding`.
- [ ] **Step 2: Build and run and see the new keys fail.** Expected: compile errors naming `Sailors`.
- [ ] **Step 3: Implement.** `BuildTools.CreatePalette` sets `importer.isReadable = true`.
- [ ] **Step 4: Setup, build, run.** `pwsh tools/unity.ps1 setup`, `build`, `pair looks`, `pair looks -Greybox`. Expected: both OK. Open `host-looks-other.png` and `joiner-looks-holding.png` and describe them.
- [ ] **Step 5: Show the new keys can fail.** One break build: skip the recolour, attach hat 1 whatever the look, offset the attached model by 0.4 m up, and do not turn the arm. Expected FAIL on `otherColourMatchesLook`, `otherHatMatchesLook`, `armPointsAtHeldThing`; `avatarStillAtChestHeight` must stay true (it reads the capsule, which did not move). Then a second break moving the capsule itself 0.3 m: expected FAIL on `avatarStillAtChestHeight`. Restore, rebuild.
- [ ] **Step 6: Regressions, both ways.** `pwsh tools/unity.ps1 all -Only looks,art-slice,net-carry,net-contend,fixes,overboard,scuttler-loop,full-run` and the same with `-Greybox`. Expected: all PASS.
- [ ] **Step 7: Commit** `feat(game): other players are sailors with their colour and hat`.

---

### Task 6: The room

**Files:** Create `tools/blender/assets/tavern.py`, `Game/TavernBuilder.cs`, `Game/Tavern.cs`. Modify `tools/blender/build_art.py`, `tools/blender/register_art.py`, `Game/PlayerController.cs`, `Game/CameraRig.cs`, `Game/SceneLook.cs`, `Game/Boot.cs`, `Game/Scenarios/TavernScenarios.cs`, `tools/unity.ps1`.

**Interfaces:**
- Consumes: `ArtLibrary`, `SceneLook.Art`.
- Produces:
  ```csharp
  // Game/TavernBuilder.cs
  public static class TavernBuilder {
    public static readonly Vector3 Origin = new Vector3(20f, 60f, 0f);    // floor centre, world space
    public const float HalfWidth = 4.5f, HalfDepth = 3.5f, Height = 3.2f; // x, z, y
    public const int Spots = 8;
    public static Vector3 Spot(int index);            // where player number index arrives, on the floor near the door
    public static readonly Vector3 BoardCentre, ChestCentre;              // world space, at about chest height
    public static Bounds Inside { get; }               // the room's interior, world space
    public static Transform Build();                   // root "Tavern", every body and model, switched off
  }
  // Game/Tavern.cs
  public sealed class Tavern : MonoBehaviour {
    public static Tavern Instance { get; }
    internal NetSession Session; internal PlayerController Player; internal CameraRig Rig;
    public bool Ashore { get; }                        // this window's player is in the tavern
    internal void GoAshore();                          // room on, player to their spot, sea effects off
    internal void GoToSea(Vector3 deckPoint);          // room off, player to the deck point, sea effects on
    internal int SpotIndexOf(int playerId);            // the player's rank among PlayerIds, ascending
  }
  // Game/PlayerController.cs
  internal bool Ashore;                                 // no slosh, no swimming, no ladder or wash-back
  internal System.Func<Vector3> AshoreHome;            // where to put a player found outside AshoreBounds
  internal Bounds AshoreBounds;
  // Game/CameraRig.cs
  public bool Ashore;                                   // HorizonRotation is identity while true
  // Game/SceneLook.cs
  public static void Ambient(bool ashore = false);      // the tavern's warm fill when ashore and Art; unchanged otherwise
  ```
- Bodies (`TavernBuilder`, all boxes with colliders unless said): floor, four walls, ceiling, a door slab on the +z wall, two window panels (no collider), the bar counter (3.2 x 1.1 x 0.7 m) along the -x wall with a shelf slab behind it, three round tables as short cylinders with box colliders, four barrels, the notice board (1.6 x 1.1 m slab on the -z wall), the looks chest (0.9 x 0.6 x 0.6 m) in the +x, -z corner, four lanterns (no collider) each with a point light. The ceiling, walls and floor cast shadows so the sun does not light the room.
- Models (`tavern.py`), each at its body's size: `tavern_shell` (floor planks, wall boards, beams, door, window frames; `centre="base"`), `tavern_counter` (with the shelf and fixed bottles), `tavern_table`, `tavern_barrel`, `tavern_lantern`, `tavern_board` (frame and one poster, with two blank spaces), `tavern_knife` (blade and a `crew_0` handle, origin at the tip), `tavern_chest`.
- `Tavern.GoAshore`/`GoToSea` are the only things that switch the root, `PlayerController.Ashore`, `CameraRig.Ashore` and the ambient. In this task nothing in the game calls `GoAshore`: only the scenario does, so every existing scenario still starts on the dinghy and stays green. `Tavern` itself calls `GoToSea(Dinghy.Spawn)` when its session ends. Task 7 makes arriving ashore automatic.
- Scenario `tavern-room` (solo, `runFlow: true`), row `@{ N = 'tavern-room'; M = 'selftest' }`.

- [ ] **Step 1: Write the scenario.** Keys:
  - `offAtTheMenu`: before hosting, `Tavern.Instance.Ashore` is false, the root is inactive, and the player is within 0.5 m of `Dinghy.Spawn`.
  - host a LAN session: `stillOnTheDinghyUntilTold` (not ashore). Then the scenario calls `Tavern.Instance.GoAshore()`: `ashore`, `roomOn`, `playerAtSpot0` (within 0.3 m of `Spot(0)`), `insideTheRoom`.
  - `floorAboveAnySeaM`: the floor's y minus the highest `WaterHeightAt` over the room's four corners for intensity 3, flood 1 and list on either side, sampled over 60 s of sea time. Range 40 to 200.
  - `outsideTheBoatFootprint`: no corner of the room is inside `Dinghy.InFootprint`.
  - with `HostSetSeaIntensity(3)` for 6 s: `playerHeldStillM` (the player's horizontal drift, range 0 to 0.02), `notSwimming`, `cameraLevel` (the angle between the camera's up and world up with pitch and yaw taken off, range 0 to 0.1 degrees).
  - `strayPlayerReturned`: teleport the player 30 m below the room; within 0.5 s they are within 0.3 m of `Spot(0)` and `notSwimmingAfterStray`.
  - `sunDoesNotReachTheFloor`: art only, a pixel on the floor centre is darker with the lanterns' lights switched off than on by at least 0.1 (so the lanterns, not the sun, light it); `-greybox` reports the same check on the grey-box floor.
  - `warmFillAshoreUnlessGreybox`: `RenderSettings.ambientMode` and sky colour are the tavern's when art is on, the M1 flat ambient in grey box.
  - `modelsLoadedUnlessGreybox`: each of the eight tavern models `ArtLibrary.Has` exactly when art is on.
  - leave the session: `offAfterLeaving`, `backOnTheDinghy`, `ambientRestored`.
  - Pictures: `tavern-door` (from the door looking in), `tavern-bar`, `tavern-board`, `tavern-chest`.
- [ ] **Step 2: Build and run and see it fail.** Expected: compile errors naming `Tavern`.
- [ ] **Step 3: Write `tavern.py`, register the models** (folder `environments/tavern/shipfaced_tavern`), build them, look at each sheet and describe it.
- [ ] **Step 4: Implement** `TavernBuilder`, `Tavern`, the `Ashore` paths in `PlayerController` (`Walk` skips the slosh and the swim entry and applies `AshoreBounds`; `TryClimb` and the wash-back do nothing) and `CameraRig`, and `SceneLook.Ambient(bool)`.
- [ ] **Step 5: Setup, build, run both ways.** `pwsh tools/unity.ps1 setup`, `build`, `selftest tavern-room`, `selftest tavern-room -Greybox`. Expected: both OK. Open the four pictures from the art run and describe them: is it a bright, warm room; can the board and the chest be told apart.
- [ ] **Step 6: Show the keys can fail.** Break build 1: `Origin` at (20, 2, 0) and `PlayerController` ignoring `Ashore`. Expected FAIL on `floorAboveAnySeaM_ok`, `playerHeldStillM_ok` or `notSwimming`, `cameraLevel_ok`, `strayPlayerReturned`. Break build 2: the ceiling casts no shadow, the root left on at the menu, `SceneLook.Ambient` ignoring its argument. Expected FAIL on `sunDoesNotReachTheFloor`, `offAtTheMenu`, `warmFillAshoreUnlessGreybox`. Restore, rebuild.
- [ ] **Step 7: Regressions.** `pwsh tools/unity.ps1 test`; `pwsh tools/unity.ps1 all -Only tavern-room,looks,dinghy-look,slosh,overboard,menu-look,steam-init,full-run,session-end-clean`. Expected: all PASS.
- [ ] **Step 8: Register the models** as in Task 4 Step 6. Commit `feat(game): the tavern room, on while a player is ashore`.

---

### Task 7: The board decides, and the crew comes to

**Files:** Modify `Game/RunFlow.cs`, `Net/Messages.cs`, `Game/Tavern.cs`, `Game/Boot.cs`, `Game/Scenarios/RunScenarios.cs`, `Game/Scenarios/SteamScenarios.cs`, `Game/Scenarios/TavernScenarios.cs`, `tools/unity.ps1`. Create `Game/ScreenFade.cs`.

**Interfaces:**
- Consumes: `SignOn`; `Tavern.GoAshore/GoToSea/SpotIndexOf`; `TavernBuilder.BoardCentre`; `PlayerSync.TryGetLastState`; `PropSync` (the local hold is released through `Carry.Drop()`).
- Produces:
  ```csharp
  // Net/Messages.cs
  public struct DepartMsg : IBroadcast { public int Epoch; public int[] Ids; }      // host to all, reliable: fade and come to
  // RunStateMsg gains: public byte Sign; public float SignLeft;                    // SignOnState and its clock
  // Game/RunFlow.cs (renames: RequestReady -> RequestSign, IsReady -> HasSigned, ReadyKey and CastOffKey removed)
  public const float BoardReachM = 2.2f, HostBoardSlackM = 1.5f;
  public const float FadeOutSeconds = 0.6f, BlackSeconds = 0.5f, FadeInSeconds = 0.8f, ReturnAfterPayoutSeconds = 15f;
  public static bool FastSignOn;                     // scenarios: the board's clocks run 10 times as fast
  public SignOnState Sign { get; }                   // as last sent by the host; the host's own state on the host
  public float SignSecondsLeft { get; }              // counted down locally between host updates
  public bool Departing { get; }                     // between the board's Go and the cast-off
  public void RequestSign(bool signed);
  public bool HasSigned(int id);
  public void HostSailAgain();                       // unchanged name: after the payout, everyone back to port
  // Game/ScreenFade.cs
  public sealed class ScreenFade : MonoBehaviour { public static ScreenFade Instance { get; } public float Alpha { get; } public void Out(float seconds); public void In(float seconds); public void Clear(); }
  ```
- Behaviour:
  - **Signing.** The host accepts a sign or unsign only at Dock, not while departing, and only from a player whose last known position is within `BoardReachM + HostBoardSlackM` of `TavernBuilder.BoardCentre`. It ticks a `SignOn` every frame with the signed count and `Session.PlayerIds.Count` (dt times 10 with `FastSignOn`), and sends `RunStateMsg` when the state changes and once a second while a clock runs.
  - **Departing**, when the `SignOn` reaches Go: the host closes joins, sets `Departing`, and sends `DepartMsg` with the player ids in ascending order. Every window, on `DepartMsg`: drops what it holds, starts `ScreenFade.Out(FadeOutSeconds)`, and when black calls `Tavern.GoToSea(deck point)`, where the deck point is `Dinghy.Spawn` moved 0.6 m sideways per place in `Ids` (alternating sides, kept inside the hull). The host, `FadeOutSeconds + BlackSeconds` after sending, runs the existing cast-off body (clock scale, `CastOffIntensity`, `sim.HostCastOff()`, Scuttlers, clear signed, `SignOn.Reset()`, clear `Departing`, send state). Every window fades in when it sees the clock leave Dock.
  - `HostCastOff()` stays public and does nothing unless `Departing` is set and the fade time has passed, so nothing else can start a voyage.
  - **Returning.** The payout stays until the host's `SailAgainKey` or `ReturnAfterPayoutSeconds` after the host's `View` first reads Payout; then `HostSailAgain()` as today. `OnDockReset` calls `Tavern.GoAshore()` instead of `PutPlayerAtSpawn()`.
  - **Arriving.** With the run flow active, a window that finds itself in a session at Dock (`Session.InSession` turned true) calls `GoAshore()`.
  - **Fast clocks.** With `FastSignOn`, the board's clocks and `ReturnAfterPayoutSeconds` run 10 times as fast. Nothing else does.
  - **Session end.** `Tavern.GoToSea(Dinghy.Spawn)`, `ScreenFade.Clear()`, `Departing` and the `SignOn` cleared; the rest as today.
  - While at Dock and not departing the host keeps joins open, as today; while departing they stay closed.
  - The old ready and cast-off keys are removed from `ReadKeys`.
- Scenario `tavern-signon` (pair, `runFlow: true`, `FastSignOn` and `FastVoyage` set): row `@{ N = 'tavern-signon'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 150 } }`. Scenarios stand a player at the board with `player.TeleportToDeck(TavernBuilder.BoardCentre + offset)` before signing.

- [ ] **Step 1: Write `tavern-signon`.** Keys (host H, joiner J, both where unmarked):
  - `bothAshore`, `spotsDiffer` (the two are at different spots, each within 0.3 m of its own).
  - J signs away from the board: `signFarFromBoardRefused` (H: not signed after 2 s).
  - J signs at the board: `clientAloneStartsLastCall` (`Sign == LastCall` in both, `SignSecondsLeft` between 1 and 3.1 with the fast clock).
  - J unsigns: `unsignStopsLastCall` (`Waiting` in both).
  - H calls `HostCastOff()` and presses nothing else: `oldKeysDoNothing` (still Dock after 1 s, nobody signed).
  - both sign: `countdownRuns` (`Countdown`), then J unsigns and signs again: `countdownRestarted` (seconds left back above 0.4 with the fast clock).
  - at Go: `fadeWentBlack` (`ScreenFade.Alpha` reached 1), `atSeaOnTheDinghy` (not ashore, inside the hull footprint, not swimming), `deckSpotsDiffer` (H and J more than 0.4 m apart), `voyageUnderWay` (`Sailing`), `handsEmptyAtSea`, `scuttlersAboard` (H: count as `ScuttlerBrain.CountFor(2)`), `clockStartedAfterTheBlack` (H: sea time under way at fade-in is under 1 s), `joinsClosed` (H).
  - `fadeCleared` (alpha 0 within 2 s of sailing).
  - the voyage ends (fast): `payoutShown`, then with no key pressed `returnedByItself` (both ashore again within 5 s, the 15 s timer running fast), `backAtOwnSpot`, `nobodySignedAfterReturn`, `joinsOpenAgain` (H).
  - a second voyage: both sign, come to, and H sinks the hull (`HullModel` ticked past the line and 25 s, as `dinghy-look` does). Both are swimming at the payout: `swimmingAtThePayout`. After the return: `ashoreAndDryAfterSinking` (ashore, at their own spot, not swimming, camera level).
  - `acceptingJoinsDuringFade` (H): false, sampled while `Departing`. This stands in for "a joiner is refused once the fade starts": the tool runs two windows, so no third can try.
  - `ashoreByItselfAfterHosting` and `ashoreByItselfAfterJoining`: each window is ashore at its spot within 2 s of being in the session, with nothing calling `GoAshore` by hand.
- [ ] **Step 2: Build and run and see it fail.** Expected: compile errors naming `RequestSign`.
- [ ] **Step 3: Implement** `ScreenFade`, the messages, and the `RunFlow` changes.
- [ ] **Step 4: Change `tavern-room`** (it no longer calls `GoAshore` by hand: `stillOnTheDinghyUntilTold` is replaced by `ashoreByItselfAfterHosting`) **and the four run-flow scenarios** so they pass for the right reason:
  - `full-run`, `session-end-clean`: replace each `RequestReady(true)` with a helper `SignAtBoard()` (stand at the board, `RequestSign(true)`); replace `IsReady` with `HasSigned`; delete direct `HostCastOff()` calls that were meant to start the voyage and wait for `Sailing` instead; keep the one that proves a refused cast-off and reword its key to `castOffRefusedWithoutTheBoard`. Replace `AtSpawn(pc)` after a return with `AtTavernSpot(pc)`; keep `AtSpawn` where a session has ended. Set `RunFlow.FastSignOn = true` at the start of each.
  - `session-end-clean`: add `tavernOffAfterSessionEnd`, `fadeClearAfterSessionEnd`, `noSignedLeftAfterSessionEnd`, and a session ended by the host during the black (`Departing`): `endedMidFadeIsClean` (joiner back at the menu on the dinghy, alpha 0, tavern off).
  - `menu-look`: the dock picture becomes the tavern picture; `dock-ready`/`dock-not-ready` pictures are taken after signing at the board.
  - `steam-init`: `run.Current == RunFlow.View.Dock` still holds ashore; add `ashoreWhileHostingOnSteam` when the Steam host starts. No lobby, overlay or invite call is added.
- [ ] **Step 5: Build and run.** `pwsh tools/unity.ps1 build`; `pair tavern-signon -LagMs 100 -TimeoutSec 150`; then `all -Only tavern-signon,full-run,session-end-clean,menu-look,steam-init,tavern-room`. Expected: all PASS.
- [ ] **Step 6: Show the keys can fail.** Break build 1: the host skips the board-distance check, casts off at Go without waiting for the fade, leaves joins open while departing, and `GoToSea` puts every player at `Dinghy.Spawn`. Expected FAIL on `signFarFromBoardRefused`, `clockStartedAfterTheBlack`, `acceptingJoinsDuringFade`, `deckSpotsDiffer`. Break build 2: `HostCastOff` works without `Departing`, `OnDockReset` puts players on the dinghy, the return timer never fires, the session-end path does not clear the fade, and nothing calls `GoAshore` on arriving. Expected FAIL on `oldKeysDoNothing`, `backAtOwnSpot`, `ashoreAndDryAfterSinking`, `returnedByItself`, `endedMidFadeIsClean`, `ashoreByItselfAfterJoining`. Restore, rebuild.
- [ ] **Step 7: Regressions, both ways.** `pwsh tools/unity.ps1 test` (88 pass), then `pwsh tools/unity.ps1 all` and `pwsh tools/unity.ps1 all -Greybox` as tracked background jobs. Expected: every run PASS in both.
- [ ] **Step 8: Commit** `feat(game): the notice board starts the voyage and the crew comes to at sea`.

---

### Task 8: The board and the tavern panel a person uses

**Files:** Create `Game/NoticeBoard.cs`. Modify `Game/TavernBuilder.cs` (adds the component to the board body), `Game/PlayerController.cs` (use key ashore), `Game/VoyageHud.cs`, `Game/Copy.cs`, `Game/Scenarios/TavernScenarios.cs`.

**Interfaces:**
- Consumes: `RunFlow.HasSigned/RequestSign/Sign/SignSecondsLeft`, `Sailors.ColourOf`, `PaletteSwap`, `TavernBuilder.BoardCentre`, `RunFlow.BoardReachM`.
- Produces:
  ```csharp
  public sealed class NoticeBoard : MonoBehaviour {
    public static NoticeBoard Instance { get; }
    public bool InReach(PlayerController p);          // within BoardReachM of the board and looking within 35 degrees of the poster
    public bool PressUse(PlayerController p);         // signs or unsigns when InReach; false otherwise
    public int KnivesShown { get; }                   // knives drawn in the poster right now
    public Color KnifeColourOf(int playerId);         // Color.clear if that player has no knife in
    public string ClockText { get; }                  // what the board shows: "" when Waiting
  }
  // Game/PlayerController.cs: internal System.Func<PlayerController, bool> AshoreUse;   // tried first on E while Ashore
  ```
- Behaviour: one knife per signed player, at a fixed slot per spot index so knives never overlap, recoloured to the player's colour (model) or a tinted thin box (grey box). The clock text is drawn on the board with a `TextMesh` and repeated in the HUD. `VoyageHud`'s dock panel becomes the tavern panel: one line per player (name, signed or not), the hint line (`Copy.SignHint` when in reach, `Copy.GoToBoardHint` otherwise), the last-call or countdown line, and the LAN address and Steam lines exactly as today. New `Copy` entries are placeholders under the existing header.

- [ ] **Step 1: Extend `tavern-signon`** with: `notInReachFromTheDoor` (J at its spot: `InReach` false and `PressUse` false, nobody signed), `inReachAtTheBoard`, `useKeySigns` (J `PressUse` true and H sees J signed), `oneKnifeShown` then both sign `twoKnivesShown`, `knifeIsTheSignersColour` (both windows: `KnifeColourOf(J)` equals `Sailors.ColourOf(J)` within 0.02 and differs from H's by more than 0.15), `useKeyUnsigns` (`knivesBackToOne`), `clockTextShowsDuringLastCall` (non-empty and equal in both windows to within one second), `clockTextEmptyWhileWaiting`, `hudListsBothPlayers`, `joinAddressStillShown` (H: the HUD's LAN address line is non-empty ashore). Pictures `board-two-knives`, `tavern-hud`.
- [ ] **Step 2: Build and run and see the new keys fail.** Expected: compile errors naming `NoticeBoard`.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Build and run both ways.** `pair tavern-signon -LagMs 100 -TimeoutSec 150` and with `-Greybox`. Expected: OK. Open `host-board-two-knives.png` and describe it: two knives, two colours, a readable clock.
- [ ] **Step 5: Show the keys can fail.** Break build: `InReach` always true, knives all drawn in `crew_0`, the clock text never cleared, the HUD address line dropped ashore. Expected FAIL on `notInReachFromTheDoor`, `knifeIsTheSignersColour`, `clockTextEmptyWhileWaiting`, `joinAddressStillShown`. Restore, rebuild.
- [ ] **Step 6: Regressions.** `pwsh tools/unity.ps1 all -Only tavern-signon,tavern-room,full-run,menu-look,steam-init,fixes,bail`. Expected: all PASS (the last two prove E still works at sea).
- [ ] **Step 7: Commit** `feat(game): knives in the poster and the tavern panel`.

---

### Task 9: The looks chest

**Files:** Create `Game/LooksChest.cs`. Modify `Game/TavernBuilder.cs`, `Game/CameraRig.cs`, `Game/PlayerController.cs`, `Game/Copy.cs`, `Game/Scenarios/TavernScenarios.cs`.

**Interfaces:**
- Consumes: `LookSync.Request/LookOf`, `Looks.Colours/Hats`, `Sailors.ShowLocal/LocalSailor`, `GameSettings.LookColour/LookHat`, `PaletteSwap.Swatch`, `TavernBuilder.ChestCentre`, `TavernBuilder.Inside`.
- Produces:
  ```csharp
  public sealed class LooksChest : MonoBehaviour {
    public static LooksChest Instance { get; }
    public const float ReachM = 2.2f, PullBackM = 2.5f;
    public bool Open { get; }
    public bool InReach(PlayerController p);
    public bool PressUse(PlayerController p);         // opens when in reach; closes when open
    public void Choose(int colour, int hat);          // what a click in the picker does: asks the host, saves on this PC
    public bool ColourTaken(int colour);              // by another player; the picker greys it
  }
  // Game/CameraRig.cs: public Vector3? OrbitTarget;  // when set, the camera stands PullBackM in front of this point looking at it
  ```
- Behaviour: while open, the player cannot move or look, the cursor is free, the local sailor is shown, and the camera stands in front of the player, pulled in so it stays inside `TavernBuilder.Inside` with 0.2 m to spare. The picker is IMGUI: eight colour squares, six hat names. Closing (the use key, Escape, or `Tavern.GoToSea`) hides the local sailor and returns the camera. Use-key order ashore: the board if in reach, else the chest.

- [ ] **Step 1: Extend `tavern-room`** with: `chestOutOfReachFromSpot`, `chestOpens`, `ownSailorShown` (the local sailor's renderers are enabled exactly while open), `cameraInFrontOfMe` (the camera is 1 to 2.6 m from the player, inside `Inside`, and the player's forward points at it within 30 degrees), `cannotWalkWhileOpen` (scripted `MoveInput` moves the player less than 0.05 m), `choosingChangesMyLook` (`Choose(3, 2)` then `LookOf(local)` is colour 3, hat 2 within 2 s), `choiceSaved` (`GameSettings.LookColour == 3`, `LookHat == 2`, and `PlayerPrefs` holds them), `chestCloses`, `ownSailorHiddenAgain`, `cameraBackInFirstPerson`. Picture `chest-open`. And extend `looks` (pair): `takenColourGreyedInPicker` (J: `ColourTaken(H's colour)` true and `ColourTaken(own)` false).
- [ ] **Step 2: Build and run and see them fail.** Expected: compile errors naming `LooksChest`.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Build and run both ways.** `selftest tavern-room`, `selftest tavern-room -Greybox`, `pair looks`. Expected: OK. Open `chest-open.png` and describe it: the player's own sailor from the front with its hat, and the picker.
- [ ] **Step 5: Show the keys can fail.** Break build: the local sailor never shown, the camera placed 6 m back, `Choose` not saving, movement left on while open. Expected FAIL on `ownSailorShown`, `cameraInFrontOfMe`, `choiceSaved`, `cannotWalkWhileOpen`. Restore, rebuild.
- [ ] **Step 6: Regressions.** `pwsh tools/unity.ps1 all -Only tavern-room,tavern-signon,looks,full-run,menu-look`. Expected: all PASS.
- [ ] **Step 7: Commit** `feat(game): the looks chest shows you your sailor and changes it`.

---

### Task 10: Notes, pictures, and the whole thing run both ways

**Files:** Modify `docs/art/style-sheet.md` (the indoor rule; crew colours; sailor and tavern budgets), `docs/art/blender-processes.md` (B4 and B9 state; the tavern set), `CLAUDE.md` (stage line: tavern stage 1 built on `feature/tavern-lobby`, not played by a person), `docs/playtests/m1-protocol.md` is **not** changed. Create `docs/superpowers/plans/2026-11-25-tavern-stage-1-rulings.md`, `docs/art/review/tavern-*.png`.

- [ ] **Step 1: Copy the pictures** from the last art runs of `tavern-room`, `tavern-signon` and `looks` into `docs/art/review/` as `tavern-door.png`, `tavern-bar.png`, `tavern-board.png`, `tavern-chest-open.png`, `tavern-two-knives.png`, `tavern-sailors.png`.
- [ ] **Step 2: Write the rulings doc**: every decision made during the build, each with what it costs if wrong, in the form of `2026-11-24-art-slice-rulings.md`; and a list of what no automated check covers.
- [ ] **Step 3: Update the three notes.**
- [ ] **Step 4: Final run on the committed code.** `pwsh tools/unity.ps1 setup`, `build`, `test`, `all`, `all -Greybox`. Expected: `passed=88 failed=0`; every scenario run PASS both ways (34 rows: the 31 before, `looks`, `tavern-room`, `tavern-signon`).
- [ ] **Step 5: Commit** `docs: tavern stage 1 notes, pictures and decisions`.
- [ ] **Step 6: Report to Joel**: what is built, the pictures, what a person has not yet done (walk it with a keyboard, play it with a friend), the new models awaiting his approval (the sailor variants first), and the rulings.

---

## Self-review notes

- **Spec coverage, stage 1.** 6.1 flow: Tasks 6 and 7. 6.2 room: Task 6. 6.3 board: Tasks 1, 7, 8. 6.6 sailors and looks: Tasks 2, 3, 4, 5, 9. 6.7 controls (stage 1 rows): Tasks 7, 8, 9. 6.8 rules: Tasks 1, 2. 6.9 grey box: every scenario runs with `-Greybox`. 6.11: releasing holds and closing joins at the fade are in Task 7; dormant tavern props and smashed bottles are stage 2 (stage 1 has no loose props ashore). Section 7 art: Tasks 4, 6. Section 8 checks: Tasks 3, 5, 6, 7, 8, 9, 10.
- **Deliberately not in this plan:** whacking, bottles, mugs, stools, the wobble, sound, the comfort setting, the whack key (design 6.4, 6.5, 6.10). They are stage 2 and get their own plan.
- **Review Focus lines map to:** 1 `ashoreAndDryAfterSinking`; 2 `AJoinerCancelsTheCountdown`, `acceptingJoinsDuringFade`; 3 `strayPlayerReturned`; 4 `oldKeysDoNothing`, `clientAloneStartsLastCall`; 5 `endedMidFadeIsClean` and the `session-end-clean` additions.
- **A gap this plan knows about:** "a joiner is refused after the fade starts" is checked by the host's joins being closed while departing, not by a third window trying to join, because the tool runs two windows.
