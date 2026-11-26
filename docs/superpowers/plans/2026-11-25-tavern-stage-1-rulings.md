# Tavern lobby, stage 1: decisions made on Joel's behalf

Written by the agents that built stage 1 on branch `feature/tavern-lobby` (2026-11-25). The plan they worked from is
`2026-11-25-tavern-stage-1.md` in this folder; the design is `docs/superpowers/specs/2026-11-24-tavern-lobby-design.md`.
Wherever the plan was silent, wrong, or could not be followed to the letter, the call was made on the spot. This is the
full list, grouped by subject, each with what it costs if it was the wrong call. Reverse any of them.

The design's own list of calls made for you (sealed room and fade, the 15 s return, six free hats, F to whack, the
wobble, own body not drawn, placed knives, a bright room, who decides a whack, joiners taken along) is in section 12
of the design. It is not repeated here.

**No person has played any of this.** Every check below is an automated run on this PC. What no automated check
covers is listed near the end.

## Look at these first

These are the ones you are most likely to want reversed.

1. **One material outside the palette rule now exists: `Mats/BoardText`** (shader `Shipfaced/BoardText`), used only
   for the clock on the notice board. The first clock used the font's built-in material, which ignores depth, so the
   digits drew on top of any sailor standing in front of the board (seen in a picture: "0:27" across a blue sailor's
   body). The crew gathers at the board, so that would show in every session. The new material is depth-tested, so
   whoever stands in front hides the digits. A check reads rendered pixels to prove it.
   - Cost if wrong: one material that is not the palette. The palette rule exists to keep model colour in one
     texture; the font's own material was already outside it.
   - Alternatives: digits built from palette-coloured blocks, or no clock on the board at all, since the tavern panel
     shows the same countdown.
2. **The tricorn (0.84 x 0.67 m) and the bandana (0.6 m wide) are bigger than the plan's 0.5 x 0.5 m hat size.** A
   triangle with its point forward cannot hold a 0.19 m head inside 0.5 m; the 0.5 m figure was a guess made before any
   hat existed. The bandana's ties needed to reach past the cloth to read as a bandana.
   - Cost if wrong: the tricorn is wider than the 0.6 m player capsule, so it can poke through a wall or another
     player. Hats have no collider. To shrink: one spec line per hat in `tools/blender/assets/hats.py`.
3. **A refused colour request leaves the player's colour as it was.** If you ask for a colour another player has (or
   a colour that does not exist), you keep your old one. Before, you were moved to the lowest free colour. A newcomer
   still gets the first free colour. An existing check in the `looks` scenario, `joinerDidNotGetColour4`, changed
   meaning to match: it used to mean "the joiner was moved to the lowest free colour"; it now means "the joiner did not
   get colour 4 and kept the colour it had".
   - Cost if wrong: a player whose request is refused keeps a colour instead of getting a fresh one. The plan said no
     existing check should change meaning; this one did, on purpose.
4. **The tavern panel lost its title and moved from the centre of the screen to the top-left** (at 16, 100, below
   the controls hint, 560 px wide; 760 for a Steam host). In the centre it covered the board when you faced it. The old
   heading "Moored at the dock" is gone. It also gained a hint the plan did not have, "E: pull your knife out", shown
   when you are at the board and already signed.
   - Cost if wrong: layout only, in `Game/VoyageHud.cs`.
5. **Opening the chest turns you to whichever facing gives the camera 2.5 m of room**, starting from "straight away
   from the chest" and trying 10 degree steps either way. The camera then stands in front of you and you see your own
   sailor. Without the turn, the camera went into the corner, or (from the side of the chest) ended 0.2 to 0.5 m away,
   inside your own sailor. You turn back when it closes. **Opening Settings closes the chest**, and the chest will not
   open while Settings is open; before, both panels drew at once.
   - Cost if wrong: small. If you would rather keep your facing, the camera needs another rule.
6. **Deck places after the fade are rows of three, not the plan's single alternating row.** The plan's "0.6 m
   sideways per place, alternating" puts the fourth player outside the hull. Now places go across in threes (centre,
   +0.6 m, -0.6 m), and each further row is 0.7 m toward the bow, never past the bow's inner face.
   - Cost if wrong: players 4 to 6 stand 0.7 m forward of the old spawn line, possibly near loose props. Never checked
     with more than two players.

## The room

7. **Layout.** Door in the middle of the +z wall with a window either side. Bar along the -x wall, with the bottle
   shelves behind it. Board on the -z wall, facing the door, 0.6 m off centre toward the bar. Chest in the +x, -z corner. Three
   tables, four barrels in corners, four lanterns under the beams. About 5 x 3.8 m of floor is left clear for the crew.
   Cost if wrong: moving furniture is a constants edit in `Game/TavernBuilder.cs`, but the beams in
   `tools/blender/assets/tavern.py` and the lantern positions must move together, and the board and chest positions
   are used by the board and chest code.
8. **Where you arrive.** Eight spots in two rows of four near the door, 0.7 m apart, facing the board. A ninth player
   would wrap to spot 0. Cost if wrong: 0.7 m leaves only 0.1 m between 0.6 m capsules, so neighbours can touch on
   arrival. Widen in `TavernBuilder` if arrivals shove (none seen with two players).
9. **The light.** The room has its own warm fill light and four lanterns. The roof keeps the sun out: in the art look
   the floor, walls and ceiling bodies cast shadow but are not drawn, and the shell model casts none. The first tuning
   was too orange (cream walls rendered gold) and was moved toward neutral warm. The values are in the style sheet's
   indoor rule. Cost if wrong: purely a look.
10. **The chest is painted the bailing-bucket green.** No new swatch. Cost if wrong: green is the bucket's learned
    colour; there is no bucket ashore, but a new swatch can go at the end of the palette.
11. **How "the sun does not reach the floor" is checked.** The plan's check ("lanterns on vs off differ by 0.1") could
    not fail under its own stated break. It was redefined: with the lanterns off, the floor's middle is no brighter
    with the sun on than with the sun off, within 0.03. It measured 0.0000. Cost if wrong: none.
12. **"Outside the boat's footprint" also checks the reverse** (no corner of the boat inside the room), because the
    room is bigger than the boat and the plan's version could never fail. Cost if wrong: none.
13. **The room's own check pauses the run flow for 6 s** to test a rough sea, because the run flow holds the dock sea
    calm every frame. Cost if wrong: if the scenario aborts in that loop, the run flow stays off for that test run.
14. **The tavern exists only while the run flow is on** (the normal game). The older test scenes have no tavern.

## The board and signing on

15. **The host decides who has signed, and refuses a sign from anyone more than 3.7 m (feet to the board's middle,
    in 3D) from where that player last said they were.** Your own window lets you press only within 2.2 m and when
    you look within 35 degrees of the poster. Cost if wrong: if reach is measured from the eye or flat, the numbers
    differ slightly; 3.7 m is generous. The host measures from the last pose it was sent, not from where the player
    is now, so a check that teleports a player to the board must wait about 0.8 s before signing.
16. **Pressing does nothing while the crew is departing or away from the dock.** The host would refuse anyway.
17. **Knives go in two rows of four across the poster's middle**, one slot per arrival spot. A player's knife moves if
    a lower-ranked player leaves, because ranks shift. Adjacent knives are 9 cm apart and can look crossed from an
    angle. Cost if wrong: knife placement only, in `Game/NoticeBoard.cs`.
18. **The board's clock reads minutes and seconds, "m:ss"**, on the pale space to the left of the poster as you face
    it. The scenarios read it back in that form. Cost if wrong: if your final words change the format, the scenario's
    reader must change with it.
19. **The use key is shared:** an open chest closes first; else the board takes the press if you are in its reach;
    else the chest. This is wired in `Game/Tavern.cs` (not in the plan's file list). Cost if wrong: moving a few lines.
20. **The wire messages kept their old names** (`ReadyMsg`, `RunStateMsg.Ready`); only their meaning is now "signed
    on". Cost if wrong: a rename.
21. **`PlayerSync.TryGetLastState` became public** so the board code can read where a player last was. Cost if
    wrong: nothing functional; a wider public surface.
22. **The check "the clock started after the black" is stricter than the plan's.** The plan said under 1 s; that
    passes a cast-off anywhere from 0.1 s after Go. It is now under 0.3 s and reads a number even when broken. A
    correct build reads 0.017 to 0.067 s. Cost if wrong: a slow host frame at cast-off could fail it; widen it then,
    with evidence.
23. **"Hands empty at sea" has no check.** The plan's key could never fail, because nothing can be held ashore in
    stage 1. The drop on departure is still in the code. Stage 2, which adds things to hold ashore, owns the check.
    Cost if wrong: the drop is unproven until stage 2.
24. **The check for "spots differ" had a race in the scenario, not the game**, and was fixed by making the two windows
    wait for each other. It passed 8 runs after the fix; that is not statistical proof.

## The fade and coming to

25. **The fade is drawn above every on-screen panel** (it is an IMGUI layer at depth -1000), so during the 1.9 s fade
    the panels are hidden too. It is cleared when a session ends, so it can never sit over the menu. Cost if wrong: if
    a panel should stay visible during the fade, the depths change. If the game later moves to a different UI system,
    the fade must be revisited.
26. **Your deck place is your position in the host's sorted list of players.** A player missing from the list would
    go after everyone. Cannot happen with joins closed.
27. **The fade back in waits for both the black time and the voyage clock leaving the dock.** That is what lets the
    check above catch an early cast-off.
28. **Arriving ashore is re-armed whenever you are out of a session**, so a host who leaves and hosts again in the
    same frame still arrives in the tavern. That same-frame case is not run by any scenario.
29. **Some scenarios switch the fast sign-on timer off for parts of a run**, so that a payout or both knives can be
    seen before things move on. The normal 15 s return is exercised only by `tavern-signon`'s second voyage.
30. **The session-end checks sample during the fade-out** (alpha about 0.2 to 0.5), not strictly in the black,
    because once it is black the player has already gone to sea and the tavern is off anyway.

## Sailors and hats

31. **Eight crew colours**, swatches `crew_0` to `crew_7` (palette indexes 34 to 41): red, blue, yellow, green,
    orange, pink, pale cyan, navy. Red is first because a joiner gets colour 0 first. They were checked against each
    other as seen and under two colour-blindness simulations (a model, not a person). The weakest pair under
    simulation is orange and green. Cost if wrong: swatch values in `tools/blender/sf_kit/palette.py`.
32. **The palette is now append-only after `crew_7`.** The game's code has crew_0's index (34) as a constant, so
    inserting a swatch earlier would make every sailor the wrong colour. A check (`eightCrewSwatchesDiffer`) catches
    it.
33. **Five more swatches were added after the crew colours**: `skin`, `skin_dark`, `canvas`, `felt`, `tin`.
34. **The sailor is 0.75 m wide**, over the 0.6 m capsule, because the arms hang outside it. The capsule is still the
    body that collides.
35. **"Left" parts are on the character's own right**, as on the Scuttler. So `ArmR` (which points at a held thing) is
    the sailor's anatomical left, and in one picture it reaches across the body. Cost if wrong: swap a side flag in
    `tools/blender/assets/sailor.py`.
36. **The hat socket is about 0.18 m below the crown, not on top of the head.** It is where a hat's underside goes, so
    a hat is worn down over the head. A socket on the crown would perch every hat on top. The plan's words "top of the
    head" were loose. Cost if wrong: one number per variant.
37. **Feet pivot at the hip** (where the short leg leaves the body), and the hand point is the middle of the mitten.
    Cost if wrong: a few centimetres of offset in walking and pointing.
38. **Library ids** are `shipfaced.character.sailor`, `shipfaced.hat.<name>` and `shipfaced.tavern.<name>`. The
    library says ids are permanent once indexed; now is the time to object.
39. **A player's colour is a UV swap** on the drawn meshes, from `crew_0` to `crew_0 + colour`. Colour numbers of 8 or
    more draw as 0, and hat numbers of 6 or more draw as no hat, in case the host sends something out of range.
40. **In grey box, hats are small primitives** tinted a darker shade of the player's colour, so the hat checks can run
    without models. Cost if wrong: a few lines.
41. **Arm swing was tuned by eye from still pictures** (inward swing capped, damping raised) after an arm swung into
    the body for over a second after a teleport. Walking motion has not been watched.
42. **Your own sailor is not drawn in first person.** It shows only while the chest is open (design 6.6).
43. **The lighting class was renamed `SceneLook`**, because the plan used `Look` for two different things. A rename
    only.

## The looks chest

44. **Reach is 2.2 m from your feet, with no look-direction condition**, unlike the board. Pressing E near the chest
    while turned away opens it. The board is about 4.5 m away, so it never competes. Stage 2's bottles may need the
    cone. Cost if wrong: small.
45. **The camera looks at a point 1.1 m above your feet, from 2.5 m away at the same height**, so the whole sailor is in
    frame even at the narrowest field of view the settings allow (50 degrees).
46. **The chest closes on the first frame of the departure fade**, not at the black, so the picker never sits under the
    black and the camera is back at the eye before you come to.
47. **Choosing a colour another player has is not possible in the picker** (it is greyed with an "x"). If two players
    click the same free colour at once, the host keeps the later one's old colour, and for 2 s after a choice the saved
    look follows what the host decided. That race is not tested. If the crew goes to sea inside those 2 s, the room
    (and the chest with it) is switched off, so the 2 s wait pauses. Until then this PC's saved colour can hold the
    lost one. The wait finishes on the first frame the room is next on: the saved look then becomes whatever the
    host's table says for this player at that moment. If that is a new session, it is the new session's look; if the
    table has no look for this player then, nothing is saved.
48. **Escape closes the chest and leaves the mouse free**; E closes it and locks the mouse again if it was locked.
49. **The tavern panel stays on the left while the chest is open**; the picker is on the right.
50. **A scenario-only switch is in the game code**: `LooksChest.DrawPicker` draws the picker without opening a chest,
    for the "taken colour" picture in a scene that has no tavern. Cost if wrong: one flag to delete and a picture to
    take another way.

## The checks themselves

51. **`modelsLoadedUnlessGreybox` checks that the models ship**, not that they are attached to their bodies.
52. **Every scenario key was shown failing under a deliberate break**, apart from the ones listed under known small
    issues below.
53. **One gap the plan knew about:** "a joiner is refused after the fade starts" is checked by the host's joins being
    closed while departing, not by a third window trying to join, because the tool runs only two windows.
54. **`neverInWaterAfterDockReset` (in `RunScenarios.cs`) can no longer fail for the reason it was written.** It was
    written to catch players dropped into the sea by a dock reset. Players now go ashore on a dock reset, and nobody can
    swim ashore. Only `noStaleHullAfterDockReset` still guards the order of the reset (no old, sunk hull seen after
    it). Nobody had said so until the final review. The key was kept.

## Changed after the final review

55. **A joiner never stops last call; a leaver or an unsign can.** Last call now remembers how many signatures it
    needed when it started. It stops only when signatures fall below both that number and half the crew now. So with
    1 of 2 signed, a third player joining keeps the 30 s running and it still sails when the clock runs out; the same
    for 2 of 4 when a fifth joins. An unsigned player leaving keeps it running; a signer leaving 2 of 4 stops it. Once
    stopped, a new last call needs half the crew there at that moment. Before, a joiner who tipped the count below
    half stopped it and threw the clock away, against the design's "does not stop last call" (6.3, decision 10).
    Unit tests pin each case.
    - Cost if wrong: a crew that grows during last call sails with fewer than half signed (1 of 3, say). That is what
      the design asks for.
    - One case where the rule and the design's words disagree: if the crew shrinks during last call and then someone
      joins, the remembered number can be higher than half the crew just before, so that joiner stops it. Example:
      2 of 4 start it; an unsigned player leaves (2 of 3), then a signer leaves (1 of 2, still running); a third
      player joins: stopped. No test covers it. Lowering the remembered number whenever the crew shrinks would fix it;
      that was not done, because it is a different rule from the one the review gave.
56. **Other players' sailors jump, instead of gliding, when their position changes by more than 32 m in height.**
    Before, a sailor slid 60 m through the floor in about 0.3 s each time the crew went ashore, and a joiner whose
    first position was sent from the dinghy did the same. Height only, because at sea a wash-back from 40 m out (the
    "rescue") moves a swimmer 40 to about 55 m in all but under 20 m in height, and that must keep looking as it did. The most
    any position at sea changes in height in one step is about 25 m (the fall-below-20 m fallback); the room floor is
    60 m above the deck. Cost if wrong: if something at sea ever moves a player more than 32 m up or down at once, it
    jumps instead of gliding. Checked by `otherSailorSnapsAshore`.
57. **The fade now lands exactly on its target** (it set the value by blending, which is exact only from 0 or 1).
    The departure waits for the fade to reach full black, so a fade started part way could have waited forever. No run
    reaches that case today, and no check covers it.
58. **A new check, `noLookLeftAfterSessionEnd`**, in `session-end-clean` on both windows: after a session ends, the
    looks table is empty. The clearing was already in the code; nothing read it before.

## Words on screen

Every word added in this stage is a placeholder written by an agent, under the `TODO(joel)` header in
`game/Assets/Shipfaced/Game/Copy.cs`. Rewrite any of them there. Removed in this stage: "Moored at the dock", the
ready and cast-off hints, and "ready / not ready".

| Where | Name in `Copy.cs` | Placeholder |
|---|---|---|
| Tavern panel, one line per player | `SignedEntry` | "<name>: signed on" / "<name>: not signed on" |
| Hint, at the board, not signed | `SignHint` | "E: stick your knife in the poster to sign on" |
| Hint, at the board, signed | `UnsignHint` | "E: pull your knife out" |
| Hint, anywhere else | `GoToBoardHint` | "Sign on at the notice board to sail." |
| Last call line | `LastCallLine` | "Last call: <clock>. Then she sails with everyone." |
| Countdown line | `CountdownLine` | "Everyone's signed. Sailing in <clock>" |
| The board's clock | `BoardClock` | "m:ss", for example "0:29" |
| Hint, near the chest | `ChestHint` | "E: open the chest and change your look" |
| Hint, chest open (panel and picker) | `CloseChestHint` | "E or Esc: close the chest" |
| Picker title | `ChestTitle` | "Your look" |
| Picker headings | `ColourHeading`, `HatHeading` | "Colour", "Hat" |
| Mark on a taken colour | `ColourTakenMark` | "x" |
| Hat names | `HatNames` | "No hat", "Bandana", "Tricorn", "Knitted cap", "Cook's pot", "Bucket" |

The player names ("You", "Host", "Player 2") and "Friends join at:" were there before this stage.

Words from before this stage that are now out of date (not rewritten; they are yours):

| Where | Name in `Copy.cs` | Words today | Why out of date |
|---|---|---|---|
| Payout, host's button | `SailAgainButton` | "Sail again (Enter)" | The crew now goes back to the tavern, by itself after 15 s or on the host's Enter. It no longer sails straight away. |
| Payout, joiner's line | `WaitingForSailAgain` | "Waiting for the host to sail again." | The same: the crew returns to the tavern, it does not sail. |

## Models awaiting your approval

All read from the sidecars under `Q:\PFS-Media\source\` on 2026-11-25. Every one is at status **review**. None has been
approved; no agent ran `approve`.

| Model | Library id | Version | Notes |
|---|---|---|---|
| Sailor | `shipfaced.character.sailor` | 0.1.0 | Three variants were built (`docs/art/review/sailor_variants.png`). **Variant a is the one in the game; you have not picked.** a: plain bean, buck teeth. b: lanky with legs and an underbite. c: short and wide on tiny legs. |
| Bandana | `shipfaced.hat.bandana` | 0.1.1 | Rebuilt once (it read as a spotted toadstool). **Never seen in the game.** |
| Tricorn | `shipfaced.hat.tricorn` | 0.1.1 | Rebuilt once; now 0.84 m wide (item 2). |
| Knitted cap | `shipfaced.hat.cap` | 0.1.0 | |
| Cook's pot | `shipfaced.hat.pot` | 0.1.0 | |
| Bucket hat | `shipfaced.hat.bucket` | 0.1.0 | |
| Tavern shell | `shipfaced.tavern.shell` | 0.1.0 | Its sheet shows only the outside of a closed box; judge it from the in-game pictures. |
| Counter | `shipfaced.tavern.counter` | 0.1.0 | |
| Table | `shipfaced.tavern.table` | 0.1.0 | |
| Barrel | `shipfaced.tavern.barrel` | 0.1.0 | |
| Lantern | `shipfaced.tavern.lantern` | 0.1.0 | |
| Notice board | `shipfaced.tavern.board` | 0.1.0 | |
| Knife | `shipfaced.tavern.knife` | 0.1.0 | |
| Chest | `shipfaced.tavern.chest` | 0.1.0 | |

Sheets are in `docs/art/review/` (`sailor*.png`, `hat_*.png`, `tavern_*.png`); in-game pictures are the
`tavern-*.png` files there. To approve: `pwsh tools/art.ps1 approve -Only <models> -Note 'what you thought'`, or tell
an agent which ones in your own words.

## What no automated check covers

Nothing in this list has been done by anyone. Every scenario runs with real input switched off and calls the game's
functions directly.

- **A person walking the room with a keyboard and mouse.**
- **Real key presses:** E at the board and at the chest, Escape at the chest, Tab for Settings while the chest is open.
  The path from the key to the code was checked by reading only.
- **Mouse clicks on the picker** (colour squares, hat buttons), and the mouse lock being freed and restored.
- **More than two players:** arrival spots beyond the first two, deck places in the second row, three or more knives,
  colours other than the few the scenarios use, a departure message with three or more ids.
- **Lag other than 100 ms.** `looks` was never run with lag.
- **A real Steam session with a friend**, and the tavern panel on a Steam host.
- **How the fade looks mid-way.** No picture was taken during it.
- **Walking motion of other sailors** over time: bob, feet, arm swing. Only stills were seen.
- **The bandana seen in game.** No scenario picture shows a sailor wearing it.
- **Frame-rate cost of the four lantern point lights.** Looked smooth; not measured.
- **Text sizes at resolutions other than 1600 x 900**, and the picker and Settings overlapping on narrower screens.
- **Whether colour 6 (pale cyan) and colour 1 (blue) can be told apart in shade.** In one picture cyan read as mid
  teal on the shaded side.
- **A joiner refused after the fade starts**, tried by a third window (see item 53).
- **The hint switching** between "sign on", "pull your knife out" and "go to the board" as you walk in and out of reach.
- **The chest open during a session end, or on a joiner when the departure arrives.** Only the host alone was tested.
- **Opening the chest while holding something** (nothing can be held ashore yet).
- **Jumping and mouse look while the chest is open.**
- **The local sailor's position reset** when it is first shown (implemented, no check).
- **The same-frame leave-and-host case** that arrival re-arming guards.
- **No picture shows the door or the windows.** `tavern-door.png` is taken from just inside the door looking at the
  board.
- **The board's clock after the picker has been open.** They likely share a font atlas, and the clock was never
  checked after the picker drew.
- **Loose props on the unattended dinghy during a long tavern wait.** Nobody is aboard to see them drift or fall.
- **Frame rate in the tavern.** The sea and sky still draw behind the walls, plus four lights. Not measured.
- **Whether a player can squeeze behind the bar.**
- **A modified client can sign on without walking to the board.** The host does not check that the positions a client
  reports are believable, so a client that lies about where it is passes the 3.7 m rule. Accepted for a friends-only
  game.

## Known small issues at the time of writing

Found in review and not fixed. A whole-branch review follows this document and may fix some of them.

The sign-on and look rules (pure code):
- The sign-on clock does not guard against a negative or not-a-number time step (the host controls the step).
- No unit test for more signed players than crew. (Tests for the crew growing and shrinking during last call were
  added after the final review, item 55.) The unit tests were not mutation-tested.
- The equality members of `Look` are untested. Settling at the colour-8 boundary is tested only with 200. Settling with
  all eight colours taken is untested (it gives colour 0, so two players can share it then). A null list of taken
  colours throws; an empty one works (the host always builds the list).

Looks over the network:
- The test deck (netlab) never loads saved settings, so it always asks for "any colour".
- An unused field in the tavern scenarios.
- The 16-entry cap on the looks message has no test.
- `joinerDidNotGetColour4` can pass with the keep-my-colour fix reverted, when this PC's saved colour happens to be the
  lowest free one. `refusedColourKept` covers that case.

The sailor and hats (Blender):
- "Left" parts are the character's anatomical right; the foot pivot is the hip; one rotation helper is duplicated in
  `sailor.py` and `hats.py`.
- Nothing checks automatically that a hat encloses the head; it was checked by hand.
- The tricorn's and bucket's earlier builds were exactly at the 300-triangle budget (the rebuilt tricorn is 208; the
  bucket is still 300). Variant c's centre is within 0.005 m of its allowed slack.
- `crew_0` is nearly the same red as the `stripe` and `alarm` swatches; `crew_3` is close to `leaf`.
- Pupils render as thin dashes, so the eyes look half-lidded.
- The tricorn's bounds sit about 6.5 cm forward of the socket (allowed for that hat only). Its leaning flaps may dip
  about 6 mm below the base (the build reported no problem; the tolerance was not confirmed).
- The bandana's cloth is the wearer's colour, so on a sailor only the stripe and ties separate hat from head; its
  outline is close to the cap's.

Sailors in the game:
- Only the body mesh's colour is checked; a hat or arm recolour regression would show only in pictures.
- The grey-box tint and primitive-hat paths were never shown failing.
- `avatarStillAtChestHeight` checks only the capsule's height.
- The host's second hat check ignores whether its wait timed out, so it can pass without testing the rebuild.
- No catch-up for players created before the sailors start (unreachable today); the client-side range clamps are never
  exercised; a new property block is made per hat change; one field is set twice; the grey-box tint scales alpha too.

The room:
- The grey-box branches of `warmFillAshoreUnlessGreybox` and `ambientRestored` were never run broken.
  `ambientRestored` compares only the sky colour in the art look.
- `floorAboveAnySeaM` uses a copy of a private sinking constant (3 m); if that changes, the copy goes stale silently.
- `ChestCentre`'s height is the lid top (0.6 m), not chest height.
- Windows and lanterns lose their colliders one way, cylinders another (harmless).
- Spots are 0.7 m apart for 0.6 m capsules (item 8).
- No picture shows the door or the windows.
- The old dock panel covered the top third of every room picture. The panel has since moved to the top-left (item 4);
  it still covers the top-left of every picture.

The board, signing on, the fade:
- Keys **not shown failing** (no break was run; they were judged able to fail by reading the code): `fadeCleared`, `voyageUnderWay`, `scuttlersAboard`,
  `joinsClosed`, `unsignStopsLastCall`, `payoutShown`, `castOffRefusedWithoutTheBoard`, `ashoreWhileHostingOnSteam`.
- `nobodySignedAfterReturn` does not cover the clearing done by Sail Again.
- The host's copy of `deckSpotsDiffer` passed under its break (physics pushed the players apart); only the joiner's copy
  caught it.
- The key `playersBackAtSpawn` now means "at the tavern spot".
- The deck-place code repeats the capsule radius as a bare 0.3.
- The fade component exists even with the run flow off, and checks every frame at alpha 0.
- The normal 15 s return is exercised only by one voyage (item 29).
- `ashoreAfterRejoining`'s break cannot separate "sailed" from "ashore".
- The host's own signed set and its reset at session end are proven only through the joiner's copy.
- `clockTextShowsDuringLastCall` checks that the two windows agree, not that the time is right.
- The panel's "address shown" flag is sticky, so `joinAddressStillShown` can pass on a panel drawn earlier.
- The hint and clock-line fields are built but no check reads them.
- The panel offers sign or unsign by reach alone, also while departing, when the press is refused.
- Small per-frame string garbage during last call and the countdown.
- A comment says the clock is on the poster's right; seen from the room it is on the left.
- No knife break was run in grey box.
- The scenario turns the static fast sign-on switch off and on; an aborted run leaves it off for that process.
- `clockHiddenBehindASailor` needs under 0.03 change between two frames; sailor sway between reads could flake it (it
  read 0.000 in both looks).
- The board clock's font-atlas rebuild handler was never seen to fire; if the material is missing it falls back to the
  font's own material with a warning.
- The board-text shader reads vertex colour and the text colour is set in gamma; colour space was not checked beyond
  the pictures.
- The clock occlusion check runs on the host window only.

The looks chest:
- `ColourTaken` boxes an enumerator several times per GUI event.
- `tavern-room` now leaves the session mid-departure, so `offAfterLeaving`, `backOnTheDinghy` and `ambientRestored` no
  longer test leaving from an idle tavern, and nothing checks the fade is clear after that leave.
- No check that your facing and pitch are restored when the chest closes.
- Test-only code in the game: the `DrawPicker` flag and the stand-alone chest the `looks` scene builds.
- The local sailor's position reset has no check.
- Hat names are not checked against the number of hats; the close hint shows twice (panel and picker); the 2 s confirm
  can write back the old look if the host answers later than 2 s; one badly wrapped comment in the `looks` scenario.
- The Settings guard on opening the chest has no check (probably unreachable). The scenario sets Settings open
  directly, so the real Tab key and the mouse path are not exercised.

## From the final review, not fixed

- Nothing takes over if a window's place (ashore or at sea) and the voyage clock ever disagree. No way to reach that
  was found.
- Ending a session with the chest open leaves the menu camera facing the way the tavern faced.
- A joiner who was moved off their saved colour, and then changes only their hat, saves the assigned colour over the
  one they preferred.
- Look changes are not rate-limited. Only a hostile client could make a nuisance of that.
- The board and the panel rebuild strings every frame, so there is a little garbage every frame for the whole stay in
  the tavern.
- The automated runs write this PC's real saved look and put it back at the end. A run that is stopped part way leaves
  it changed.
- The committed host-side pictures show a LAN address (a private 192.168 address) on the panel.

Known flaky runs, carried from before this stage:
- `sea-agrees` failed once in about 14 runs with the art look (the joiner's sea clock briefly 0.18 s off). Cause
  unknown.
