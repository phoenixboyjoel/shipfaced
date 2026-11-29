# First-play tuning pass: what changed, decisions made on Joel's behalf, and what to try

Written by the agents that built this pass on branch `feature/first-play-tuning` (2026-11-28, cut from
`feature/crate-salvage` at `42e0400`). The design you approved ("Approve and build", 2026-11-28) is
`docs/superpowers/specs/2026-11-28-first-play-tuning-design.md`. The plan the agents worked from is
`2026-11-28-first-play-tuning.md` in this folder. The branch is not merged and not pushed.

**Nobody has played this branch, and no person has seen it running.** The one human look so far: on 2026-11-28 the
controller showed you the three barrel pictures (see "The pictures") and you answered "Barrels look good, keep going".
That is your verdict on the look in those pictures. It is not an approval of the model `tavern_barrel_a`, which stays
at "review"; `tools/art.ps1 approve` was not run. Every number below is either measured
by an automated run on this PC (one run unless it says otherwise), worked out by arithmetic from the code's numbers, or
read from the code. Each says which. The agent running the plan is called the controller here; the agents that built
each part are called the builders.

## What changed

All of the Nibbler's numbers are in one file, `game/Assets/Shipfaced/Sim/NibblerBrain.cs` (read from the code).

| What | Before | Now | Where |
|---|---|---|---|
| A Nibbler's first rest after cast-off | 20 to 30 s | **4 to 8 s** | `FirstRestMin`, `FirstRestMax` |
| Rest between punches, voyage one | 20 to 30 s, every voyage | **16 to 24 s** | `RestMin`, `RestMax` |
| Rest on later voyages | the same | **2 s off both ends per voyage**, floor 8 to 12: voyage two 14 to 22, voyage five 8 to 16, voyage seven on 8 to 12 | `RestStepPerVoyage`, `RestFloorMin`, `RestFloorMax` |
| Which spot it picks | any unfixed spot below a large hole, then fixed, then any | **a cracked spot nobody fixed comes first**, then as before. The first hit on a spot still only cracks it | `PickSite` |
| How many come aboard | 1 for 1 or 2 players, 2 for 3 to 6 | **one per two players, rounded up; +1 from voyage three; +1 again from voyage five; never more than players + 1, never more than 8** | `CountFor`, `ExtraFromVoyage` (3), `SecondExtraFromVoyage` (5), `MaxCount` (8) |
| Holding a Nibbler | it could be held for the whole voyage | **it struggles free after 4 s** (only while sailing; at the dock it never does) | `StruggleSeconds`; the count is in `Game/Nibbler.cs` |
| After any release (let go, or struggled free) | dazed 1 s, could be grabbed, then a full rest | **dazed 1 s and cannot be grabbed in that second, then a short rest of 4 to 8 s** | `Game/Nibbler.cs` (`EnterHiding(shortRest: true)` draws `FirstRest`); the grab refusal is `PropSync.GrabAllowed`, set in `Game/DinghyBuilder.cs` |
| Thrown overboard / jammed in a hole | 30 s swim / 20 s jam, then a full rest | unchanged | |
| The three cargo crates on deck | drawn as tan crates | **drawn as the tavern's barrel A** with art; grey box keeps the cubes. Bodies unchanged | `Game/DinghyBuilder.cs`, `LooseProps` rows 0 to 2 |

By arithmetic from those numbers: one Nibbler on voyage one cracks a spot about 6 to 12 s after cast-off, makes the
first leak about 30 to 40 s after cast-off, then punches about every 22 s (the design's figures).

**The barrels.** The model is `tavern_barrel_a`, 0.62 x 0.9 x 0.62 m with its pivot at its base
(`tools/blender/models.json`, `bounds_m`). The body it hangs under stays the 0.6 m, 12 kg crate called `Crate0` to
`Crate2`, in the same place, with the same collider and prop id, so Nibblers still hide beside it and it can still be
jammed into a hole. To fit wholly inside that body the barrel is scaled evenly by 0.6 / 0.9 = **0.667**, stands upright
on the body's floor and keeps its own painted texture, as in the tavern. **Drawn, it is 0.600 m tall and 0.413 m
across** (measured in one `art-slice` run: its drawn bounds). That is small: in the tavern the same barrel is 0.9 m; a
sailor's body is 1.7 m tall (read from the code: `PlayerSync.BodyHalfHeight` 0.85 m; the drawn sailor model's height was
not measured), so the barrel is about a third of a sailor's height, a little taller than a Nibbler (0.5 m, `Nibbler.Height`)
and below the gunwale (0.8 m, `Dinghy.Gunwale`). In the pictures it reads as a small keg. You saw the three pictures and said
"Barrels look good, keep going" (2026-11-28); that is not an approval of the model, which stays at "review", and
`tools/art.ps1 approve` was not run. The body was not changed to make it bigger. Whether the size is right in play,
next to your own sailor, is still open (item 14).

## Try these first (your next play)

1. **The first half-minute, alone.** Cast off and do nothing. The first wind-up (the Nibbler shakes with a red "!" over
   it, `Game/Nibbler.cs`; the design calls it the giggle) should come about 5 to 12 s in, then a crack; the first leak should come about 30 to 40 s in. Measured once: wind-up at 9.06 s, leak at
   34.81 s (seed 10; see "Measured numbers").
2. **Hold a Nibbler past four seconds.** It should be pulled out of your hands at 4 s, sit dazed for a second during
   which you cannot pick it up, then walk off again within about 5 to 9 s. Try also letting go after one or two
   seconds: it gets the same short rest. Try throwing it overboard and jamming it in a hole inside the 4 s; those should
   behave as before.
3. **A second and a third voyage.** Rests get 2 s shorter each voyage; on voyage three a second Nibbler comes aboard
   when you are alone (the cap of players + 1 keeps a lone player at two). Whether two is too many alone is unknown.
4. **The barrels in play.** You have seen them in three pictures ("Barrels look good, keep going"); not yet in the
   running game. Still open: is a 0.6 m barrel too small next to your own sailor, and does the red bonus crate stand
   apart from orange barrels while you play? (The colour check says it does, but by much less than before: item 15.)
   Also knock one over: by arithmetic a tipped barrel is drawn about 0.09 m above the deck and slides instead of
   rolling, because a 0.41 m barrel hangs inside a 0.6 m box (nobody has seen it; the size check measures them upright).
5. **Try to switch a Nibbler off**, because six ways were found and all are still open. Fewest actions first, counted
   the same way for each (actions, and how often); the shove is placed after the jam for the reason given there. None has
   been tried by a person. Checks have run a single jam, a single throw and a scripted shove, and the grab ways; none has
   been run repeated as a loop (see the next section for which is which):
   - **Throw it back the moment it returns.** A grab and a throw about every 31 s.
   - **The jam loop.** Jam it in a leaking hole (instant on Use). When it pops out after 20 s it is not dazed and its
     hole is leaking again, so grab it and jam it straight back: a grab and a Use every 20 s. More actions than the
     throw; its gain is that the hole stays plugged about 95% of the time (arithmetic: 20 s plugged out of about 21).
   - **The shove.** Walk a carried barrel into it during its 1.5 s wind-up. Pushed more than 1.1 m from its spot, it
     loses the punch and takes the voyage's full rest (16 to 24 s on voyage one), with no dazed second: one parry about
     every 22 s. Fewer actions than either, but your hands hold a barrel the whole time and each parry must land inside
     the 1.5 s wind-up; whether a player can do that is unknown.
   - **Grab it at every wind-up** (about every 7 s on voyage one, staying within grab reach, 3.2 m). Each grab stops
     that punch.
   - **Grab and drop it on a rhythm of 5 s or less, in any phase.** A grab works while it hides and walks too, and every
     release restarts the 1 s daze and the 4 to 8 s rest, so it never gets to wind up. This needs no reaction to the
     giggle, only a rhythm. About the same effort as grabbing at each wind-up.
   - **Hold it, and re-grab it after each dazed second.** It never punches, but both your hands are taken for good.
6. **Pick up a resting Nibbler and only hold it.** Every release, whatever rest was running, is followed by the short
   rest (`Game/Nibbler.cs:398-400`). So a Nibbler picked up during its ordinary 16 to 24 s rest, or during the long rest
   after a swim or a jam, and then dropped or struggling free, winds up again 5 to 9 s after it gets free (1 s dazed plus
   4 to 8 s). A player who grabs and holds by habit gets a punch about every 13 s instead of about every 22 s (the
   whole-branch reviewer's arithmetic, not measured). Watch whether voyage one alone turns frantic this way.

## What a player can still do to keep a Nibbler from punching

From the builders' runs and the reviews; nobody has tried these by hand, and none has been run repeated as a loop.
Fewest actions first, counted the same way (actions, and how often), with the shove placed after the jam for the reason
given in its entry. The cheap ways are the throw, the jam and the shove, not the grab. The throw and the jam are
behaviour this pass was told not to change: the design says they work as today (decision 23). The design does not
mention the shove; it was left as it is by the controller's decision after the whole-branch review (decision 21).
- **Throw it back the moment it returns**: a grab and a throw about every 31 s (by reading; not run as a loop). A single
  throw is run by a check: back on deck after 30.92 s; it then takes a full rest.
- **The jam loop**: a grab and a Use every 20 s (by reading the code, whole-branch review; not run as a loop). More
  actions than the throw; it is listed here because the hole it sits in stays plugged about 95% of the time
  (arithmetic: 20 s plugged out of about 21). A jam is instant on Use; when the Nibbler pops out after 20 s (a single jam
  is run by a check: 20.02 s) it is not dazed, so it can be grabbed at once, and the hole it left is leaking, so it can
  go straight back in.
- **The shove**: a Nibbler pushed more than 1.1 m from its spot during its 1.5 s wind-up loses the punch and takes the
  voyage's full rest, with no dazed second (`Game/Nibbler.cs:436-440`, older behaviour). One parry about every 22 s:
  fewer actions than the throw or the jam, but it needs a barrel in your hands the whole time and each parry inside the
  1.5 s wind-up. Walking a carried barrel into it should do that (inferred from the code and the weights; nobody has run
  it). The check `nibbler` runs a scripted shove: during a wind-up it sets the Nibbler's sideways speed to 3 m/s away
  from its spot on every physics step for up to 0.6 s (`Game/Scenarios/NibblerScenarios.cs:181-205`), and checks the
  wind-up is lost and no punch lands. That shows the rule, not that a player or a carried barrel can do it in time.
- **Grab at every wind-up and let go**: a reaction about every 7 s. One seeded run measured 7.38 s from the release to
  the next wind-up (`grabOnlyDelayS`, `nibbler-struggle`, seed 10, voyage one); by arithmetic 5.5 to 11 s (1 s dazed, a
  4 to 8 s rest, then the walk). Under the rule before the change below it measured 21.2 s.
- **Grab-and-drop on a rhythm of 5 s or less, in any phase**: needs no reaction to the giggle (found by reading the code
  in the Task 2 review; not run).
- **Hold it and re-grab after each dazed second**: both hands, for good. A grab 1.50 to 1.52 s after it struggled free
  was granted (three runs, Task 2).

And one that works against the crew: **picking it up when it is resting.** The short rest follows every release,
whatever rest was running (`Game/Nibbler.cs:398-400`). Grab a Nibbler during its ordinary 16 to 24 s rest, or the long
rest after a swim or a jam, and only hold it, and its next attack comes 5 to 9 s after it gets free. Grabbing and holding
by habit gives a punch about every 13 s instead of about every 22 s (the whole-branch reviewer's arithmetic, not
measured). So a hold is now a mistake unless it ends in a throw or a jam.

So a grab is a parry, not a cure. With two Nibblers, keeping both off by grabbing alone needs a reaction about every
3.5 s on average (arithmetic, Task 2 builder).

## Look at these first

These change or interpret what the design said. Each is a decision made on your behalf.

A. **The short rest and the dazed second now follow any release, not only a struggle.** (Task 2, the controller.) The
   first build kept today's full rest for a Nibbler you let go, which an earlier decision had chosen (item 3 below).
   The builder then showed in a run that this left a cheap off-switch: grab and let go at once, and it stayed quiet for
   16 s or more (measured `letGoQuietForS` 16.02 s). Under the break that brings the full rest back after a let-go,
   `letGoRestsShortToo` read 19.40 s; under the break that brings it back after any release, `restAfterBreakFreeS` read
   22.57 s and `letGoRestsShortToo` 19.40 s. So now picking a Nibbler up only stops the punch it was winding up. To be
   rid of it for a while there are three ways: throw it, jam it, or shove it off its spot during the wind-up (see "What a
   player can still do"). The design is amended to the any-release rule (section 3, item 5); it names only the throw
   and the jam, since the shove was found later. Cost if wrong: grabbing feels too weak,
   or a lone player on voyage one is too busy; one line to put back.
   **The whole truth, found after the build** (whole-branch review): the short rest follows every release, whatever
   rest was running (`Game/Nibbler.cs:398-400`). So picking up a Nibbler during its ordinary 16 to 24 s rest and only
   holding it also brings its next attack to 5 to 9 s after it gets free. A player who grabs and holds by habit gets a
   punch about every 13 s instead of about every 22 s (the reviewer's arithmetic, not measured). This bears on the
   design's own failure test ("voyage one alone became frantic") and on your yes or no to this decision. The reviewer's
   alternative, for the retune: let the rest keep running while it is held, and give the short rest only when the grab
   interrupted a walk or a wind-up. That would also remove the grab-and-drop rhythm trick. It was not built: it is a
   new rule (decision 22).
B. **A dazed Nibbler cannot be grabbed for that second, after any release.** (Before the build, the controller.) The
   design's sentence reads that way, and otherwise letting go just before four seconds and grabbing again would hold it
   for ever. Cost if wrong: a player who drops a Nibbler by mistake cannot pick it straight back up for a second.
C. **The barrel is drawn small** (0.6 m tall, 0.41 m across) because the body stays the 0.6 m crate. See "What changed".

## Every decision, with what it costs if wrong

### Before the build (the controller)

1. **The rest's floor is reached at voyage seven, not five.** The design first said the floor of 8 to 12 s comes "at
   voyage five"; the 2 s step you were shown reaches 8 at voyage five for the low end and 12 only at voyage seven for
   the high end. The design was corrected (voyage five 8 to 16, voyage seven 8 to 12) and the 2 s step kept, since the
   step is what you approved; "voyage five" was the controller's arithmetic slip. Cost if wrong: voyages five and six
   are slightly easier than you might expect; two constants to change.
2. **A Nibbler is dazed, and cannot be grabbed, for one second after any release** ("Look at these first", B).
3. **A Nibbler you let go keeps today's full rest; only one that struggles free takes the short rest.** *Later reversed
   by item 7.* The reasoning then: the design says grabbing during the wind-up stays the counter and nothing else about
   holding changes. The cost it named (a player can reset a Nibbler's rest by grabbing briefly every twenty seconds or
   so) is what the build then showed, which led to item 7.

### The Nibbler's rules (Task 1)

4. **A shared unit-test setup was changed, not its checks.** The fixture `Run(seed, fast)` held an unfixed cracked spot;
   with "cracked first" that spot wins every pick, so the test `NeighbouringSeedsDiffer` could not pass. That spot is
   now a small unfixed hole, which sits in the same pick group as before, so the old pick sequence is unchanged and both
   assertions are untouched. The plan said tests stay "unchanged in what they assert" and did not foresee the fixture.
   Cost if wrong: one fixture line to put back and another way to make that test meaningful.
5. **When a Nibbler's walk is blocked for 3 s, its next pick leaves the blocked spot out, unless it is the only spot.**
   (Controller, after the Task 1 review found that "cracked first" could let a player park a Nibbler by standing in its
   way.) The design wants a Nibbler that cannot be switched off; "finishes what it started" must not become "can be
   parked". Cost if wrong: a blocked Nibbler may start a fresh spot and leave a crack unfinished a little longer.
6. **No running check covers that rule; one unit test does.** The builder found that one player standing still cannot
   block a Nibbler at all: standing on the spot's standing point, the Nibbler wound up 0.59 m from the spot right beside
   the player (reach 0.6 m) and punched it, in two runs. So the planned check `blockedNibblerGoesElsewhere` was dropped
   rather than built round a wall of props. The rule stays because a wedged prop or two players could still block a
   walk. Cost if wrong: the blocked path is untested in a running game, so a mistake in how `Game/Nibbler.cs` passes the
   blocked spot would not be caught.

### Holding a Nibbler (Task 2)

7. **The short rest follows any release** ("Look at these first", A). This reverses item 3.
8. **The 4 s count runs only while sailing**, like the jam and swim timers (builder). At the dock a held Nibbler never
   struggles free. Cost if wrong: a player can carry one round the dock, where it does nothing anyway; one word to change.
9. **Its speed is zeroed when it struggles free**, so it drops rather than flying off with the hold's spring speed
   (builder). Cost if wrong: cosmetic.
10. **"Dazed" is tied to its state on deck** (builder). A Nibbler that struggles free over the sea stops being dazed the
    moment it floats, so the harpoon's hook (which does not go through the grab check) could take it back in what would
    have been its dazed second. Hands cannot take a Nibbler from the sea anyway. Cost if wrong: minor; the hook takes 0.9 s.
11. **A Nibbler struggling free from a joiner's hands is made a normal moving body again on the host** (builder; the
    host's copy of something a joiner holds is fixed in place, and without this it would hang in the air). Cost if wrong:
    none seen.
12. **The check `nibbler-struggle` waits up to 27 s and 32 s for the next walk or wind-up** (builder, a third commit), so
    a break shows a real number rather than nothing. A passing run is not slowed, because each wait ends at the walk.
    Since decision 19 these limits count game time.

### The barrels and the last checks (Task 3, this document's author)

13. **One even scale, set by the barrel's height**: 0.6 / 0.9 = 0.667, upright, base on the body's floor, centred
    (controller's ruling, built as given). The scale is worked out from the model's recorded height (0.9 m in
    `tools/blender/models.json`), written into the code, not read from the model when the game runs. Cost if wrong: if
    the model is ever re-made at another height, the barrel would no longer fit its body; the check `barrelFitsItsBody`
    would fail and say so.
14. **The body stays 0.6 m, so the barrel is small** (controller's ruling). You saw it at that size in the three
    pictures and said "Barrels look good, keep going" (2026-11-28); that is a verdict on the pictures, not an approval
    of the model (still at "review"; `tools/art.ps1 approve` was not run). Its size beside your own sailor in play has
    not been seen. Cost if wrong: you may want a bigger barrel once you play; that means a bigger or taller body, which
    changes how Nibblers hide beside it, what fits through a hole, and three existing checks' expectations.
15. **The colour check between the red salvage crate and a cargo prop now reads points on the barrel's own side.** The
    old check read five points on the face of a 0.6 m crate; against a 0.41 m barrel those points would hang in front of
    it. It now finds the side facing the camera from what is drawn and keeps the side points on the barrel (0.08 m
    either side of the middle instead of 0.15). Measured with art: **0.285** (two runs: 0.2848 and 0.2849; before the
    barrels it was 0.5498), against a pass mark of 0.25. Grey box: 0.5555, the same as before. So the red crate is
    still told apart from the barrels by the check, but only just: the barrel's orange (read as about 0.64, 0.35, 0.05) is
    nearer to the crate's red (about 0.85, 0.23, 0.19) than the tan crate was. Cost if wrong: a reader might want the
    old face points; on a barrel they would read the deck behind it on the side points.
16. **The deck picture from the stern is taken by the `art-salvage` check, after its colour check.** That check had moved
    one barrel next to the red crate in the middle of the deck, so in that picture the third barrel is not where it
    starts the voyage. Cost if wrong: none to the game; a picture of the starting layout is `art-props` in `art-slice`
    (not committed here).
17. **The three new picture views were added to the existing `art-slice` and `art-salvage` checks**: `art-cargo-close`,
    `art-nibbler-hiding` and `salvage-deck-from-stern`. They are pictures only, with no pass mark. The two in `art-slice`
    are taken last, after the boat is reset to the dock (a fresh Nibbler, the props back at their spawns), and the hiding
    picture waits up to 6 s for the Nibbler to settle at its hiding spot. They were first taken in the middle of the
    check, and that shifted the moment an older key, `wakeBrightensTheSeaAstern`, is measured: it wants at least 0.05
    and read about 0.050 (0.0496, 0.04968, 0.04968 failing; 0.0511, 0.0513, 0.0521 passing, across this task's runs),
    so it failed in both full runs with art on that commit. With the old check against the barrels it read 0.061 and
    0.066, and on the code before this task 0.065 three times, so the barrels were not the cause. Moved to the end, it
    read 0.073 in three runs of that check alone and 0.064 in the full run with art. Cost if wrong: about 2 s more per run; and the wake key is sensitive to when it is
    measured, which nobody has looked into.
18. **The existing checks for model size and paint now expect the barrels' scale and own paint** (see "Existing checks
    that changed"). The key names (`modelsAtRealSize`, `modelsWearThePalette`) were kept, though the barrels are not at
    real size and do not wear the palette, so the earlier branches' results still line up by name. Cost if wrong: a
    reader of the names alone is misled; a rename is a few lines.

### After the whole-branch review (the controller)

A last review read the whole branch (nothing was run by the reviewer). It found the game code sound against the design,
with no defect a player would hit as a bug, and agreed with every decision above, with two reservations on decision 7
(in "Look at these first", A, and decision 22 here).

19. **Some of two checks' waits now count game time** (see "The final run"). In `nibbler-struggle`: its waits for a
    struggle, a rest, a swim back and a jam. In the older `nibbler` check: only its swim-back and jam waits
    (`Game/Scenarios/NibblerScenarios.cs:245`, `:264`); its two waits for a wind-up after a rest (`:182` and `:208`,
    25 s each) still count wall-clock time, left because their margin is large and they were outside the fix's scope.
    A wait limit is not a pass mark: every pass mark stays as it was, and a
    flaky check costs a 29-minute full run each time it trips. Cost if wrong: an existing check's timing was touched
    outside what the plan named; if the game's clock ever stopped altogether such a wait would not end by itself (the
    check's own overall time limit still ends it).
20. **After that change the full 44-row run was not repeated.** The two checks it touched were rerun with art and in
    grey box, with the unit tests and a build. The change touches only waits inside those two checks and adds a new
    wait helper beside the old one without altering it. Cost if wrong: a break in another check from this change would
    be missed until the next full run.
21. **The shove is left as it is, for you to try** ("Try these first", 5). It is older behaviour the design does not
    mention, nobody has shown a player can do it in time, and knocking a creature away with a barrel is close to the
    "way to hit things" you want designed next. Cost if wrong: one Nibbler on voyage one can be kept quiet with a parry
    about every 22 s; one argument at `Game/Nibbler.cs:438` gives it the short rest instead.
22. **Decision 7 stands, with its cost restated**: grabbing a resting Nibbler and only holding it makes the next punch
    come sooner (about every 13 s against 22 s, arithmetic), so a hold is now a mistake unless it ends in a throw or a
    jam. The reviewer's alternative (let the rest keep running while held; the short rest only when the grab
    interrupted a walk or a wind-up) is a better rule for the retune, but it is a new rule, not this pass. Cost if
    wrong: voyage one alone is busier than the design's "not frantic" test allows, for a player who grabs by habit.
23. **The jam loop and the throw-back loop are left as they are**, and costed plainly in "What a player can still do".
    Both are behaviour the design says does not change; what a jammed or thrown Nibbler does when it comes back belongs
    to the threat design. Cost if wrong: a lone player can still switch one Nibbler off for one grab and one Use every 20 s.
24. **The number of Nibblers is fixed at cast-off and does not drop if players leave mid-voyage** (declined to judge).
    The design says nothing about leavers, and taking one away needs a rule for which. Cost if wrong: a player whose
    friends drop is left with up to five Nibblers until the voyage ends, against the cap's stated purpose.
25. **A sunk voyage still counts toward the voyage number, so the next one is harder** (declined to judge). The design
    defines "voyage" as the count the game already keeps. Cost if wrong: a crew that keeps sinking faces a rising
    threat.
26. **The dazed second has no on-screen tell, and a joiner's refused grab shows in their hands for 0.3 to 0.9 s**
    (declined to judge). Words and sound are outside this pass, and the brief hold is how `Net/PropSync.cs` already
    shows a refused grab. Cost if wrong: a grab in the dazed second looks like a bug to the player.
27. **Set aside without action** (declined to judge): whether the numbers are fun (your play); the narrower barrel
    hiding a Nibbler less than the crate did (you saw the picture); the cap of eight Nibblers, which six players cannot
    reach (harmless); Task 1's first commit not compiling on its own (rewriting history is worse); boxing a Nibbler in
    with barrels (by the reviewer's arithmetic it pushes a 12 kg barrel aside; not tried). Cost if wrong: none of these
    is checked.

## Measured numbers beside the design's arithmetic

| What | Design's arithmetic | Measured | Where it comes from |
|---|---|---|---|
| First wind-up after cast-off, alone, voyage one | 5 to 12 s (the check allows 4 to 12, the plan's figure) | 9.06 s art, 9.06 grey box | `nibbler-opening`, key `firstWindUpAfterCastOffS`, seed 10, one run each look (Task 1). Arithmetic for that seed: first rest 7.80 + walk about 1.3 |
| First leak after cast-off | 30 to 40 s | 34.81 s, both looks | `firstLeakAfterCastOffS` (check allows 20 to 45), same run |
| Second wind-up after the first | about 22 s (16 to 24 rest + 1.5 wind-up + walk) | 24.23 s, both looks | `secondWindUpAfterFirstS` (allows 16 to 30), same run |
| The gap between wind-ups at voyage seven | 8 to 12 rest + 1.5 + walk | 12.88 s | `restAtVoyageSevenS` (allows 8 to 17), same run |
| Old first rest put back (a deliberate break) | | first wind-up 24.88 s, first leak 50.63 s | Task 1, break A |
| The second punch goes back to the cracked spot | yes | yes for seeds 10, 2 and 3 (spot 3, 3 and 1) | `secondPunchHitsTheCrackedSpot` |
| Five Nibblers on voyage five, fast rests | none stalls | each punched 2 to 4 times in 25 s; none stood within 0.2 m of another | `fiveNibblersNoStall` |
| A held Nibbler struggles free | 4 s | 4.013 s art, 4.015 grey box (host holding); 4.013 / 4.015 (joiner holding, 100 ms lag) | `nibbler-struggle`, `heldBreaksFreeAtS`, `joinerHeldBreaksFreeAtS` (Task 2) |
| Dazed time after a release | 1 s | 1.020 s art, 1.018 grey box | `hostRefusesDazedGrab` log, Task 2 |
| A grab in the dazed second | refused | refused at 0.3 s; granted at 1.503 s (1.516 grey box) | `dazedCannotBeGrabbed` |
| Rest after struggling free | 4 to 8 s (+ walk) | 7.80 s, both looks | `restAfterBreakFreeS` (allows 4.5 to 9.5) |
| Rest after letting go at 2 s | 4 to 8 s (+ walk) | 6.22 s art (6.216), 6.214 grey box | `letGoRestsShortToo` (allows 4.5 to 9.5), Task 2 fix |
| Grab at the start of a wind-up, then drop: time to the next wind-up | 5.5 to 11 s | 7.38 s (7.382 art, 7.381 grey box) | `grabOnlyDelayS`, no pass mark, seed 10 |
| Thrown overboard inside 4 s | 30 s away | back on deck after 30.92 s | `thrownInsideFourSecondsGoesOverboard` |
| Jammed inside 4 s | 20 s | popped at 20.02 s | `jammedInsideFourSecondsStays` |
| Barrel scale | 0.6 / 0.9 = 0.667 | drawn 0.600 m tall, 0.413 m across, inside its body on every side | `art-slice`, its log, this task |
| Colour gap, red salvage crate to cargo prop on deck | at least 0.25 | 0.285 art (0.5498 before the barrels); 0.5555 grey box | `art-salvage`, `salvageUnlikeCargoColour`, this task |

Task 1's numbers are from one seeded run with art, matched in grey box within 0.05 s. Task 2's are from one run per
look after the change to "any release" unless a range of runs is given.

### The new keys in this task

All three are in `art-slice`, which runs with art and with `-greybox`. Each was shown failing under its break with art
(a temporary edit, built and run, then undone and rebuilt).

| Key | With art | Grey box | Break, and what it gave |
|---|---|---|---|
| `cargoIsBarrelsUnlessGreybox` | true (a `tavern_barrel_a` model under each of the three, cube renderer off) | true (no model, cube on) | Model left as `crate`: false. `barrelFitsItsBody` failed too (no barrel) |
| `barrelFitsItsBody` | true (each 0.413 x 0.600 x 0.413 m, inside its body grown by 0.02 m) | true (nothing drawn to fit) | Scaled 1.5 times: false (drawn 0.620 x 0.900 x 0.620 m against a 0.6 m body). `modelsAtRealSize` and `modelsInsideTheirBodies` failed too |
| `cargoBodiesUnchanged` | true (names `Crate0` to `Crate2`, 0.6 m colliders, 12 kg) | true | First row's size 0.62 m: false with art and in grey box |

Before the barrels were drawn (the first run, step 1): with art `cargoIsBarrelsUnlessGreybox` and `barrelFitsItsBody`
were false and `cargoBodiesUnchanged` true (nothing had changed yet); in grey box all three were true.

## Existing checks that changed

| Check | Key | Old | New | Why |
|---|---|---|---|---|
| `nibbler-two` | `sameSeedSameFirstTargets` (the list `TwoSeedFirstTargets`) | spots 1, 3, 0, 3 | spots 1, 3, 1, 3 | "cracked first": each of the pair goes back to the spot it cracked (same in two runs; Task 1) |
| unit tests | fixture `Run(seed, fast)`, one spot | cracked, unfixed | small hole, unfixed | item 4; assertions unchanged |
| `full-run` | new key `voyagePassedToCrew` | | true | the voyage number reaches the Nibblers (Task 1) |
| `session-end-clean` | new key `voyageBackToOneInANewSession` | | true | the voyage goes back to one in a new session (Task 1) |
| `nibbler-struggle` (new this pass) | `letGoRestsInFull` | no walk for 16 s after a let-go | replaced by `letGoRestsShortToo`: next walk 4.5 to 9.5 s after a let-go | item 7 |
| `art-slice` | `modelsAtRealSize` | every prop model at scale 1 | the three barrels at 0.667, the buckets at 1 | the barrels are fitted to their bodies |
| `art-slice` | `modelsWearThePalette` | every prop model wears the one palette material | the buckets wear the palette; each barrel wears its own textured material (not the palette, a working shader, a texture set) | the barrels keep the tavern's paint |
| `art-slice` | `modelledLooseProps` | 5 (3 crates, 2 buckets) | 5 (3 barrels, 2 buckets): unchanged number | |
| `art-salvage` | `salvageUnlikeCargoColour` | five points on the face of a 0.6 m crate, 0.15 m apart | five points on the drawn side facing the camera, side points at most 0.15 m and at most 40% of the half-width (0.08 m on a barrel); pass mark unchanged (0.25) | item 15. Measured 0.5498 before, 0.285 now with art |

Two new rows were added in this pass, `nibbler-opening` and `nibbler-struggle`: 44 rows in all. EditMode tests went from
105 to 110.

## The pictures

In `docs/art/review/first-play-tuning/`, with art, taken on this PC in a 1600 x 900 window: `art-deck-from-stern` from
a build of `93bb75f`, the other two from a build of `22c3698` (the last commit with game code when the full run was
done; `8b5ca13` later changed only some waits in two checks, see "The final run"; `22c3698` itself changed only when
`art-slice` takes its pictures; `art-salvage`, which takes the stern picture, is the same in both). The Task 3 builder opened each one, and on 2026-11-28 the controller showed all three to you; your
answer was "Barrels look good, keep going". That is your verdict on these pictures, not an approval of the model
`tavern_barrel_a` (it stays at "review"; `tools/art.ps1 approve` was not run). The words "Development Build" in the bottom right
corner are Unity's. **None shows this PC's network address**: that appears only on the dock panel, and none of these
shows it.

| Picture | What is in it |
|---|---|
| `art-deck-from-stern.png` | From the stern, looking forward and down along the deck: two barrels against the bow wall, a third barrel in the middle of the deck with the red salvage crate (cream diagonal brace, dark red frame) just to its left, three red bungs left of the crate, two green buckets to the right, a white paste tub and a white tape roll on the lower left (grey-box shapes; they have no models), and the corner of the teal harpoon with its grey point at the bottom right. The planks are behind the camera, out of frame. Calm, low-poly blue sea, pale sky. |
| `art-nibbler-hiding.png` | Looking forward and down at the bow end of the deck: the purple Nibbler stands between the two bow barrels, facing the camera, in its hiding state (the check's log for that run: at (0.01, 0.25, 2.31), 0.49 m from the nearest barrel's centre). The third barrel stands nearer the camera on the right, with its shadow. The Nibbler's head comes up to about the barrels' upper hoop. The red stripe runs along the inside of the walls. |
| `art-barrel-close.png` | The port bow barrel from closer and steeply above: its plank staves with painted cracks, dark iron hoops with rivets, and its lid; the Nibbler just to its right. The second bow barrel at the right looks tilted, which is the wide lens at the frame's edge, not the barrel (the check measured all three upright); the edge of the third shows at the bottom right. |

How they look, as the builder judged: the barrels read clearly as barrels, bright orange wood with dark hoops, the same
cartoony painted look as the Nibbler. They look small: a 0.6 m barrel in a boat whose gunwale is 0.8 m high. The red
salvage crate stands apart from them by shape (a box against a round keg) more than by colour (both are warm). Your
words ("Barrels look good, keep going") are your verdict on the look in these pictures; they do not say whether the size is right in
play or whether the red crate stands out against orange barrels while you play, which stay open.

## Smaller faults left (deferred)

From the reviews, each judged minor; none was fixed.
- **Keeping a Nibbler quiet needs only a rhythm.** A grab works in every phase and every grab restarts 1 s dazed plus a
  4 to 8 s rest, so grabbing and dropping it every 5 s or less never lets it wind up, with no tell needed (Task 2 review).
- **Grabbing a resting Nibbler cuts its rest to 5 to 9 s**, whatever rest was running: the long rest after a swim or a
  jam (Task 2 review) and also its ordinary 16 to 24 s rest (whole-branch review; decision 22). It only hurts the crew.
- The comment on `TwoSeedFirstTargets` argues for four recorded picks; with "cracked first", picks three and four mostly
  follow from the first two, so the key adds little beyond two seeded picks (Task 1 review).
- `nibbler-loop` switches to the real rest so the Nibbler is still around for the joiner, who has 30 s to jam it; the
  rest is now 16 to 24 s, not 20 to 30, so the margin is 4 s smaller. It passed in both looks; some risk of a flaky row
  (Task 1 review).
- The first of Task 1's three commits (`fc3b281`) does not compile the Game assembly on its own; the plan's split asked
  for it (Task 1 review).
- The unit test `HeadCountStaysWithinTheCaps` covers 1 to 6 players, so the cap of eight is never reached in a test
  (Task 1 review).
- `Game/Scenarios/NibblerScenarios.cs` has grown to about 900 lines (Task 1 review).
- The "leave the blocked spot out" rule combined with other Nibblers' claims is reasoned, not unit-tested; the code in
  `Game/Nibbler.cs` that passes the blocked spot is covered by reading only (Task 1 re-review).
- After the change to "any release", seven rows (`net-carry`, `net-contend`, `fixes`, `salvage-hands`, `salvage-gadget`,
  `salvage-harpoon`, `salvage-pay`) had last run before it. *Closed:* the full runs below cover them.
- Build warnings were not read in Task 2. *Closed as far as it goes:* read in this task (see "The final run").
- One comment line in `Net/PropSync.cs` is wider than the file's usual width (Task 2 review).
- `wakeBrightensTheSeaAstern` in `art-slice` (an older key) depends on the moment it is measured: adding about 1 s of
  pictures earlier in the check moved it from about 0.065 to about 0.050, on its 0.05 mark (item 17, where the pictures
  were moved instead). Nothing in this pass touches the wake itself. A future change to that check's timing can make it
  fail again for no reason in the game (Task 3).
- `nibbler-struggle` failed once in four full runs with art: a Nibbler that struggled free over the sea was not back
  within the check's 36 s wait. It passed alone and in three full runs since. The likely cause, by elimination from
  reading, not shown, is that the wait counted wall-clock time on a slow run; the waits now count game time. One run
  cannot show a one-in-four failure gone. Details in "The final run" (Task 3, whole-branch review).
- **The fix may move that failure rather than remove it** (by reading; not seen). In `nibbler-struggle` the second
  window still waits a fixed 170 s of wall-clock time for the first to finish
  (`Game/Scenarios/NibblerScenarios.Struggle.cs:85`), and the host's overall limit is 200 s of wall-clock time. The
  host's waits now follow game time, so on a slow run they take longer in real time, and a slow enough run could fail
  at the joiner's wait or the overall limit instead (fix-wave re-review).
- The older `nibbler` check's two waits for a wind-up after a rest (`Game/Scenarios/NibblerScenarios.cs:182`, `:208`,
  25 s each) still count wall-clock time; their margin is large (fix-wave re-review).
- `SliceModels` in `ArtScenarios` does not list `tavern_barrel_a`, though `art-slice` says it requires every model of
  the slice; `cargoIsBarrelsUnlessGreybox` covers it in effect (Task 3 review).
- A comment in `ArtScenarios` still says "3 crates and 2 buckets" (Task 3 review).
- The colour check `salvageUnlikeCargoColour` passes by 0.035 (0.285 against 0.25), so a change of paint or light could
  tip it (Task 3 review).
- A tipped barrel is drawn about 0.09 m above the deck and slides instead of rolling (a 0.41 m barrel in a 0.6 m box;
  arithmetic, not seen). `barrelFitsItsBody` measures them only upright. For you to look for (whole-branch review).
- One pair of numbers, `FirstRestMin` and `FirstRestMax`, sets both the opening rest after cast-off and the short rest
  after any release (`Game/Nibbler.cs:463`), so retuning one retunes the other. A second pair would be safer
  (whole-branch review).
- `HostSpawn(n, voyage = 1)` falls back to voyage one when the voyage is left out; a future caller that forgets it would
  drop the crew to voyage one without a sign (`Game/NibblerCrew.cs:121`; whole-branch review).
- `NibblerCrew.StruggleSeconds` is a public value anything can change, though no check changes it (whole-branch review).
- `fiveNibblersNoStall` passes on one punch in 25 s with 3 s rests, so a 15 s stall would not show (whole-branch
  review).
- The plan's Task 2 table still names the replaced key `letGoRestsInFull`; the plan is kept as the record of what was
  planned, and this document lists the replacement ("Existing checks that changed"; whole-branch review).
- The first wind-up key allows 4 to 12 s (the plan); the design says 5 to 12 s. Measured 9.06 s (Task 1 note).
- Three keys in Task 1 (`firstHitOnlyCracks`, `fiveNibblersNoStall`, `joinerSeesTheSame`) and two in Task 2
  (`thrownInsideFourSecondsGoesOverboard`, `brokeFreeOverTheSeaSwimsBack`) read behaviour that already existed or are
  measurements, and were never shown failing.

## What no check covers

- **A person playing it.** Nobody has. Whether it is fun, whether voyage one alone is now busy enough or too busy, and
  whether four seconds feels fair.
- **Two Nibblers with one player** (voyage three on). No check has a lone player against two.
- **A real key press, or a person's reactions**: every check calls the grab code directly.
- **The barrels in the running game.** You have seen three pictures ("Barrels look good, keep going"); nobody has seen
  them in motion, in other light, or beside your own sailor in play. The model is still at "review".
- **A player or prop blocking a Nibbler's walk** in a running game (item 6).
- **Boxing a Nibbler in with barrels** was not tried. By the whole-branch reviewer's arithmetic it would push a 12 kg
  barrel aside (decision 27).
- **The shove, the jam loop and the throw-back loop** as a player would do them (decisions 21 and 23).
- **Three or more players**; **Steam** (all paired checks ran over the local network); **any PC but this one**.

## Words on screen

No word on screen changed. The controls hint still says "jam a crate in", which stays true of the bonus crates
(design, section 6). The bonus per crate (40) and every word left from earlier branches are still placeholders with
`TODO(joel)` in the code.

## The final run

**Which commit each result covers.** The full run of all 44 checks with art and in grey box, and the 110 unit tests,
were on `22c3698`. After that only documents changed until the final fix wave. That wave's one game-folder commit,
`8b5ca13`, changed only some waits (and one comment) inside two checks, `nibbler-struggle` and `nibbler` (decision 19),
and added a new
wait helper beside the old one without changing the old one. On `8b5ca13` the unit tests, the build, and those two
checks with art and in grey box were run; the full run was not repeated on it (decision 20), because nothing else the
other 42 checks use changed. So every other check's latest result is from `22c3698`.

**On `8b5ca13`**, on this PC, by the fix-wave builder, one after the other:
- EditMode tests: 110 of 110 (`passed=110 failed=0 total=110`).
- Build: `OK: build`. The build log has no line with `warning CS`, `error CS` or the word "warning"; as below, nobody
  has confirmed the log would show compiler warnings.
- `nibbler-struggle` with art: passed, 144 s (143 s when it passed before; 171 s in the failed run). The Nibbler that
  struggled free over the sea was back after 30.92 s (`seaSwimBackS`); round trips 314 ms (host) and 310 ms (joiner).
- `nibbler-struggle` in grey box: passed, 147 s; `seaSwimBackS` 30.92 s; round trips 355 ms and 346 ms.
- `nibbler` with art: passed, 93 s; swim back 30.92 s (`returnedAfterSeconds`), jam 20.02 s (`jamHeldSeconds`).
- `nibbler` in grey box: passed, 90 s; the same two values.

Times are each command's whole wall-clock time, including starting both windows. Every value counted in game time matched the
earlier runs (the swims, the jams, the struggles, the rests and `grabOnlyDelayS`). The round trips are not expected to
match: in grey box they were 355 ms and 346 ms, a little above the 300 to 345 ms the Task 2 runs saw.
These are single runs: they show the new waits do not break the checks, not that a one-in-four failure is gone.

**On a build of `22c3698`** (the last commit with game code when the full run was done; `8b5ca13` came later), on
this PC, run by the Task 3 builder, one after the other:
- EditMode tests: 110 of 110 (`passed=110 failed=0 total=110`).
- Build: `OK: build`. The build log (`game/Logs/build.log`) has no line with `warning CS` or `error CS`, and no line with
  the word "warning" at all, on this build and on the build of `93bb75f`. The log does record that the scripts were
  recompiled for the player, but nobody has confirmed it prints compiler warnings, so "none found" may not mean "none".
- `all` with art: 44 of 44 (`ALL DONE: passed=44 failed=0 total=44`; the rows' own times add up to 29.0 minutes).
- `all -Greybox`: 44 of 44 (`ALL DONE: passed=44 failed=0 total=44`; 28.8 minutes by the rows' own times).

**Earlier full runs, on `93bb75f`** (before the pictures were moved; these no longer cover the head):
- `all` with art, first time: 42 of 44. `art-slice` failed on `wakeBrightensTheSeaAstern` (0.04968; item 17, since
  fixed). `nibbler-struggle` failed on `brokeFreeOverTheSeaSwimsBack` and `seaSwimBackS` (no number): the Nibbler that
  struggled free over the sea fell in (it was floating 0.60 s after breaking free) but was not back on deck within the
  check's 36 s wait. Every other key of that row passed, including the thrown one's swim back (30.92 s). That run was
  slow: the host's round trip was 550 ms and the joiner's 1,057 ms, against 300 to 355 ms in the passing runs recorded (Task 2 and the fix wave), and the row
  took 171 s against 143 s. A wait that ran out accounts for only about 5 s of that (36 s against 31); the other 23 s
  say the whole row ran slow. **It failed once in four full runs with art, and passed alone straight after
  (`seaSwimBackS` 30.92 s) and in the three full runs since.** The failed run's log was overwritten by later rows, so
  the cause is found by elimination from reading the code, not shown.
  **Likely cause:** the check waited 36 s of wall-clock time for a swim that takes 30.9 s of game time
  (`Game/AutoTest.cs:120-124`), and that run was slow. The game's clock falls behind the wall clock only when a frame
  takes longer than 0.333 s (`game/ProjectSettings/TimeManager.asset:12`), which a slow run can do.
  **Ruled out, by reading the code** (not by a run):
  - Stuck overboard for good. When its 30 s swim ends, the host starts its flight back to the ladder top
    (`Game/Nibbler.cs:370-373`); the flight is a fixed path that always ends with it free on deck
    (`Net/FloaterSync.cs:162-172`); a prop only becomes a floater again from free on deck in the sea or already afloat
    (`Net/FloaterSync.cs:126-128`, `:147`, `:243`, `:280`); on its first free step it leaves the overboard state
    (`Game/Nibbler.cs:406-408`); and any later fall starts a fresh swim (`Game/Nibbler.cs:367`). An earlier version of
    this note guessed otherwise; that guess was wrong.
  - "Not sailing", which would stop the swim's count (`Game/Nibbler.cs:369`): the row lasted 171 s of a 300 s voyage,
    and the check bails the boat every frame.
  - "Landed and floated again", which would cost another 30 s: a landing sets the Nibbler hiding in the same physics
    step, which would have ended the wait with a number, and the failed run had none.
  **What was done about it** (the final fix wave, `8b5ca13`): in `nibbler-struggle` the waits for a struggle, a rest, a
  swim back and a jam now count game time; in the older `nibbler` check, which had the same swim and jam waits, only
  those two were converted, and its two waits for a wind-up after a rest still count wall-clock time (decision 19).
  No pass mark changed. Both checks were rerun with art and in grey box and passed (above). One run each cannot show a
  one-in-four failure gone. The barrels are at the bow, nowhere near the ladder.
  **The change may move the failure rather than remove it** (by reading; nobody has seen it happen). In
  `nibbler-struggle` the second window still waits a fixed 170 s of wall-clock time for the first to finish
  (`Game/Scenarios/NibblerScenarios.Struggle.cs:85`), and the host's overall limit is 200 s of wall-clock time. Because
  the host's waits now follow game time, on a slow run they take longer in real time, so a slow enough run could now
  fail at the joiner's wait or at the overall limit instead of at the swim wait.
- `all -Greybox`: 44 of 44.
- `all` with art, second time: 43 of 44; `art-slice` failed on `wakeBrightensTheSeaAstern` (0.04968); `nibbler-struggle`
  passed.

The seven rows last run before the change to "any release" (`net-carry`, `net-contend`, `fixes`, `salvage-hands`,
`salvage-gadget`, `salvage-harpoon`, `salvage-pay`) passed in every one of these full runs, with art and in grey box.

Other Unity processes on this PC, listed before the runs: one Unity editor with another project open
(`C:\Dev\TrivialViolence`, Unity 6.3) and its two asset import workers, and three to five processes started as
`unity.exe mcp` from the user's Unity folder (their number changed between runs). None had this project open and none
was touched.
