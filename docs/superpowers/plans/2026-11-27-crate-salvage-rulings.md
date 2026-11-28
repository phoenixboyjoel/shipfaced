# Crate salvage, first build: decisions made on Joel's behalf

Written by the agents that built crate salvage on branch `feature/crate-salvage` (2026-11-27, cut from `art/direction-b`
at `5bf152c`). The design you approved is `docs/superpowers/specs/2026-11-27-crate-salvage-design.md` ("Approve",
2026-11-27, which confirmed the fifteen calls in its section 11). The plan the agents worked from is
`2026-11-27-crate-salvage.md` in this folder. The branch is not merged and not pushed.

**No person has played this, and no person has looked at it in the game.** Every check below is an automated run on
this PC. Wherever the plan was silent, wrong, or could not be followed, an agent (or the agent running the plan, called
the controller here) made the call. Each item says what was decided, why, and what it costs if wrong.

## What was built

- **Crates in the sea.** While the boat sails, salvage crates appear 30 m ahead of the bow, one at a time, either side,
  in a near lane (0.5 to 1.5 m off the hull) or a far lane (4 to 12 m off). The schedule comes from a seed: about ten a
  voyage, the first 15 to 25 s in, then one every 20 to 30 s, none in the last 15 s. A crate 40 m astern is gone for good (all these numbers are in `Sim/SalvageRules.cs`).
  Automated runs get crates only when a check asks for them. A salvage crate is the cargo crate's size and weight (0.6 m,
  12 kg) and once aboard it behaves like any loose prop: carried, thrown, slid by the sea, jammed in a hole, lost over the
  side.
- **A hand at the rail.** Left mouse with empty hands, aimed at something floating within arm's reach, takes it straight
  into your hands. It works on anything floating (a lost tape roll too), not on a Nibbler in the water.
- **The loaner harpoon and the gadget slot.** One harpoon lies on deck at the start of every voyage. G while holding it
  stows it in your slot (it rides on your back on every screen); G with empty hands takes it out again. With it stowed,
  E at a floater is today's free hook (16 m, 9 degrees, 0.9 s). Without it, E still hooks the crew's own lost gear but
  refuses a salvage crate ("Needs the harpoon"). It can be jammed into a hole like any non-tool prop.
- **The pay.** Each salvage crate aboard when the host works out the pay adds a flat bonus: pay = hull pay + 40 x crates.
  40 is a stand-in; the amount is yours. A sunk boat pays nothing, crates or not. The pay screen has a new line
  ("Crates salvaged: 2 x 40 = 80") and the voyage panel a new row ("Crates aboard: 2").
- **Checks.** Six new scenarios, seven new rows in the full run (`salvage-drift`, `salvage-hands`, `salvage-gadget`,
  `salvage-harpoon`, `salvage-pay`, and `art-salvage` twice, once in grey box), so 42 rows in all, each also run in grey
  box by `all -Greybox`; nine new unit tests, 105 in all. Every key in them was shown failing under a deliberate break,
  but for three of them the failure came only by a side route, and one break was not rerun after its check was tightened;
  see "Checks that are weaker than they look", which also names one behaviour that has no check at all.

## Look at these first

These are the ones you are most likely to want changed, or that only you can decide.

1. **Can a crate be seen at 30 m? The evidence is mixed, and the first answer was no.**
   - **The first picture said no.** In Task 2's picture (`host-salvage-drift-ahead.png`, with art, not committed), the
     agent that took it reported that a crate 30 m ahead "cannot be told apart from the crosshair at that size": a tiny
     red-and-white speck at the crosshair and nothing else it could identify. That picture was aimed straight at the
     crate, so the crate sat under the crosshair, and the joiner's sailor filled the right half of the frame.
   - **The new pictures say: findable on a still frame if you scan for it; it does not stand out.** In this task's
     pictures (`docs/art/review/crate-salvage/art-crate-near-30m.png`, `art-crate-far-30m.png`, and the same with
     `greybox-`), taken in a 1600 x 900 window facing the bow, the crate is a red dash a few pixels tall just under the
     horizon. The `art-salvage` check counted 49 pixels in a box 15 x 4 for the near lane with art and 53 (16 x 5) in grey
     box; 38 pixels (14 x 3) for the far lane in both looks (its log, final runs on `783e4bd`). I (the Task 7 agent) could
     find it in each picture by scanning the horizon. `art-crates-30m-15m-enlarged.png` shows the four distant crates cut
     out and enlarged four times. One bias: in the near-lane picture the dash sits about 45 pixels right of the crosshair,
     so the eye is led near it.
   - **At 15 m it reads as a crate**: 290 pixels (30 x 13) near and 145 (33 x 5) far with art, 312 and 190 in grey box
     (same log); the near one shows its frame and brace with art. **Alongside** it fills much of the frame (20,123 pixels
     near, 1,234 far, with art).
   - **Why it is so thin at 30 m, and a lever you have.** A floating prop is placed with its centre 0.12 m under the
     surface, bobbing 0.1 m either way (`Net/FloaterSync.cs`, `LateUpdate`: `local.y = -0.12 + 0.1 x sin(...)`), and rocks
     up to 8 degrees. So of a 0.6 m crate only the top 0.08 to 0.28 m stands above that surface, 0.18 m on average, about
     a third of it. (The controller, looking at five of the art pictures, put it as "the top fifth or so"; the figure from
     the code is a third on average and between an eighth and a half. Whether the drawn waves sit exactly at that surface
     was not checked.) **How high a salvage crate floats is one number that could be raised without adding any marker.**
     This is offered to you; nothing was changed.
   - As the design asked, **no marker, flag or glow was added.** What no picture tells you: whether you would notice it
     while patching a leak, with the sea moving, in a rougher sea (all are at the cast-off sea), in other light, or in a
     smaller window (by arithmetic, at half the window size about 7 x 2 pixels).
2. **The bonus per crate is a stand-in: 40** (against the fee of 500). `TODO(joel)` in `Sim/SalvageRules.cs`
   (`CrateBonus`). With the hull at 92% and two crates, the pay was 460 + 80 = 540 (the `salvage-pay` check, its pay
   screen picture).
3. **Every word on screen for this build is a placeholder** (each with `TODO(joel)` in `Game/Copy.cs`): see "Words on
   screen" at the end. The design also left you the name of the thing: these words say "crate".
4. **The crate is red**, the same red family as the bungs, the deck stripe and the alarm. On deck it reads as clearly not
   a cargo crate (`art-crates-on-deck.png`, looked at by the Task 7 agent and the controller: a bright red crate with a
   dark red frame and the same cream brace, beside a tan cargo crate, with three red bungs next to it). Measured 0.55
   apart in colour with art and 0.56 in grey box (key `salvageUnlikeCargoColour`, final `art-salvage` runs; the check
   wants 0.25). The risk is the other way: red already means "repair item" (bungs) and "danger" (the stripe, the
   Nibbler's "!"). Item 8.
5. **The stow key is G.** Q, F, G and R were free; the agent picked G. The controls line in the code (`Game/Copy.cs`)
   names it; nobody has seen that line on screen. Item 23.
6. **A hand reaches a floater 2.3 m out from the hull, not 1.5.** The design asked for "1.5 m yes, 2.5 m no". Measured at
   the starboard rail on a flat sea by the `salvage-hands` check (key `handReachOutM` = 2.3 with art and in grey box):
   2.3 m out taken, 2.4 m refused, because the hand reach is the normal 3.2 m from the eye. That meets the design's two lines but takes the near lane plus a little more. Item 14.
7. **A crate taken by hand comes out of the water outside the hull, at sea level.** You must look up and inward to lift
   it over the 0.8 m rail (`Sim/Dinghy.cs`, `Gunwale`); straight in, it presses against the hull's outside (the Task 3
   agent's reading of the code). No check lifts one aboard and nobody has tried it. Item 16.
8. **The harpoon is a stand-in made of two boxes**: a teal pole with a grey block for a point. On deck it lies along the
   starboard wall in the stern corner, beside the three planks, in the wall's shadow (`art-harpoon-on-deck.png`); the
   Task 4 controller judged it easy to miss there. Stowed, it runs diagonally across the sailor's back from the left hip
   to past the right side of the head, point up; in grey box the middle of the pole is inside the body
   (`art-harpoon-stowed-back.png`, `greybox-harpoon-stowed-back.png`). The controller, looking at the art picture in this
   task, judged that it lies behind the head and reads acceptably there. Items 20 to 22.
9. **The voyage panel's top line did not fit, so "Crates aboard" has its own row.** Two measurements, of different words,
   both in the panel's text style at 1600 x 900 against 298 pixels of room: Task 6's `salvage-pay` run measured "Crew: 2
   Nibblers aboard: 0   Crates aboard: 2" at 352 pixels (rows 212 and 127); this task's `art-salvage` measured "Crew: 4
   Nibblers aboard: 3   Crates aboard: 12" at 362 pixels (key `topLineWidthPx` = 361.87; widest row 212, key
   `topLineWidestRowPx` = 211.64; the crates row 136, from the same run's log). The panel grew from 170 to 196 pixels
   high (`art-top-line.png`). You may want the count hidden at zero. Item 33.
10. **The pay screen now always shows the crates line, "Crates salvaged: 0 x 40 = 0" included.** The plan asked for that.
    Hide it at zero, or keep it as a reminder that crates pay: your call (`art-pay-no-crates.png`). In Task 6 the screen
    grew from 700 to 744 pixels high (`Game/PayoutScreen.cs`) so the Leave button fits; the Task 7 agent looked at the
    delivered and sunk screens after that change, with and without crates, and every line and both buttons are inside the
    panel (`art-sunk-holding-a-crate.png`). Item 35.
11. **On a sinking boat, loose crates float off before it goes under.** It does not change the pay (sunk pays nothing),
    but you will see crates leave a sinking boat. Item 39.
12. **The left click at the rail takes a floater more often than the plan's words say.** It falls back to the nearest
    floater whenever the click does not land on a prop it can grab, and at the rail the rail itself is usually under the
    crosshair. So a click that misses a prop on deck near the rail can take something out of the sea. Item 17.

## The pictures

All in `docs/art/review/crate-salvage/`, each once with art (`art-`) and once in grey box (`greybox-`), taken on this
PC in a 1600 x 900 window: the `art-salvage` pictures on a build of `783e4bd` (the last code commit), the others on
builds of `447df0e` (which `783e4bd` changed only in `art-salvage`). The Task 7 agent looked at every one; the controller
looked at five of the art ones and sent them to you. The words "Development Build" in the bottom right
corner are Unity's, not the game's. **None of them shows this PC's network address**: that line appears only on the
dock panel, and no picture here shows the dock panel, so none needed a patch (earlier review pictures covered it where
the dock panel was in view).

| Picture | What is in it (both looks unless said) |
|---|---|
| `crate-near-30m` | Standing in the middle of the deck near the bow, facing ahead and a little down. The bow and its red stripe fill the bottom, two cargo crates below. A red dash sits on the sea just right of the crosshair, near the horizon: the crate, 30 m ahead, 1 m off the starboard side. Art: a low-poly blue sea. Grey box: a dark blue sea with a light grid; the dash is the same red. |
| `crate-far-30m` | The same view. The red dash is to the left of the crosshair (8 m off the port side), a little smaller. |
| `crate-near-15m`, `crate-far-15m` | The same view with the crate 15 m ahead. A red box is clearly readable on the right (near) or left (far); with art, the cream brace and dark frame show on the near one. |
| `crates-30m-15m-enlarged` | The four distant crates above, cut out of the frame and enlarged four times, with the pixel counts. |
| `crate-near-alongside` | At the starboard rail looking down at a crate 1 m out, amidships: the whole crate fills the middle of the frame, with the prompt "Click: take it out of the water". With art, white foam from the bow wave shows along the hull. |
| `crate-far-alongside` | At the port rail looking out at a crate 8 m out: a small red crate on open sea under the crosshair, and the prompt "Needs the harpoon" (nobody holds it in this picture). |
| `crates-on-deck` | Looking forward along the deck: a red salvage crate beside a tan cargo crate in the middle of the deck, the other two cargo crates behind, three red bungs to the left, two green buckets to the right. |
| `harpoon-on-deck` | From the spawn point, looking into the stern-starboard corner: the teal pole with its grey point lies along the wall next to the three cream planks, in the wall's shadow. A green bucket lies on its side at the left edge. The Task 7 agent thinks the crate hooked aboard earlier in the run for the colour check knocked it over; that was not confirmed. |
| `harpoon-stowed-back` | The joiner's window looking at the host's red sailor from close behind and above. The big head hides much of the pole; the pole runs from the left hip up past the right of the head, point at the top right. Grey box: the red capsule, the pole entering it at the lower left and leaving at the right shoulder. A Nibbler is visible by a crate. |
| `top-line` | The voyage panel top left: "Voyage", the progress bar, "Flooded: 0%", "Purse: 0", "Crew: 2   Nibblers aboard: 0" and on its own row "Crates aboard: 2", all inside the panel. The joiner's blue sailor in front; the prompt "Harpoon stowed. G: take it out". With art, two red salvage crates on deck. |
| `pay-two-crates` | "Delivered!", the eight condition rows, "Condition: 92%", "Delivery fee: 500", "Crates salvaged: 2 x 40 = 80", "Your pay: 540", "Purse: 540", and both buttons inside the panel. |
| `pay-no-crates` | An ordinary voyage (the `full-run` check) with no crates: "Condition: 73%", "Delivery fee: 500", "Crates salvaged: 0 x 40 = 0", "Your pay: 365", "Purse: 365"; both buttons inside the panel. |
| `sunk-holding-a-crate` | "Sunk.", the condition rows, "Condition: 72%", "Delivery fee: 500", "Sunk: no delivery fee", "Your pay: 0", "Purse: 540", no crates line though a crate was held aboard; both buttons inside the panel. |

## Measured numbers

| What | Number | Where it comes from |
|---|---|---|
| Pixels a crate draws, 30 m ahead, near lane (1 m out) | 49 art, 53 grey box (a box 15 x 4 and 16 x 5) | `art-salvage`, keys `crateShowsAt30MPixelsNear/Far` and the other pixel keys, final runs on `783e4bd` (boxes from its log): the frame rendered twice in one moment, with and without the crate, and the changed pixels counted. Two renders with nothing changed differ in 0 pixels |
| The same, far lane (8 m out) | 38 and 38 (about 14 x 3) | as above |
| 15 m ahead, near / far | 290 / 145 art, 312 / 190 grey box | as above |
| Alongside, near (2.4 m from the eye) / far (8.5 m) | 20,123 / 1,234 art, 24,172 / 1,365 grey box | as above |
| Colour distance, salvage crate to cargo crate on deck | 0.5498 art, 0.5554 grey box (the check wants at least 0.25) | `art-salvage`, key `salvageUnlikeCargoColour`, five points on each crate's front face |
| Top line in the panel's style, "Crew: 4 ... Crates aboard: 12" | whole line 361.87 px, widest row 211.64 px, crates row 136.1 px; room 298 px | `art-salvage`: keys `topLineWidthPx`, `topLineWidestRowPx`, `panelInnerWidthPx`; the crates row from the same run's log line, art and grey box alike |
| The same, "Crew: 2 ... Crates aboard: 2" | whole line 352.4 px, rows 211.6 and 126.6 px | Task 6's `salvage-pay` run, its log |
| Hand reach out of the sea | 2.3 m off the hull taken, 2.4 m refused | `salvage-hands` (Task 3), key `handReachOutM` = 2.3, art and grey box, flat sea, starboard rail |
| Crate drift | 2.500 m/s with art, 2.500 in grey box (the check allows 2.3 to 2.7; the cruise speed is 2.5) | `salvage-drift` (Task 2), key `crateDriftMps` = 2.50010276 and 2.50008869 |
| Crate gone astern | 39.999 m with art, 39.959 in grey box (the check allows 38 to 43; the rule is 40 m) | `salvage-drift` (Task 2), key `crateGoneAsternM` = 39.99916 and 39.9585953 |
| Crate's height in the water | centre 0.12 m under the surface, bobbing 0.1 m either way, rocking up to 8 degrees | `Net/FloaterSync.cs`, `LateUpdate` (read, not measured) |

## Decisions, by subject

### Crates in the sea

1. **Automated runs get crates only when a check asks.** A person playing always gets them. (Design call 11.) This keeps
   the older rows free of crates they never expected. Cost if wrong: none to play; a check that wants scheduled crates
   must turn them on (one does: `salvage-drift`). Two choices inside that check: one extra crate is put in the sea just
   before the voyage reset, because without a crate afloat the check "a reset clears the crates" could not fail
   (controller ruling; cost: about 2 s a run); and the salvage checks are registered in the same place as the Nibbler
   checks, a file the plan did not list (one line each; cost: none).
2. **A scheduled crate whose time has passed is used up whether or not crates are switched on**, so switching them on
   part-way through a voyage does not release every past crate at once. Cost if wrong: a check that switches crates on
   late and expects the past ones would get none.
3. **Crate ids sit in a range of their own (2,000,000 up)**, above the Nibblers' range, so they never clash with the deck
   props or the Nibblers. Cost if wrong: none seen.
4. **A window holds at most 64 live crates**, as a guard against a corrupt message. A voyage has about ten. The host's
   count also includes crates already aboard; it cannot be reached in a voyage. Cost if wrong: none in play.
5. **A crate aboard is never removed astern, only a floating one**; all are removed on a voyage reset. That is the
   design. Not checked: a crate jammed in a hole when the voyage is reset is removed, and whether the hole's own record
   then points at a crate that no longer exists was not looked at.
6. **The function that puts a crate in the sea is public**, not internal as the plan wrote, because the game's code
   lives in a different assembly and could not call it otherwise. Every network member the game calls is public for the
   same reason. Cost if wrong: none seen. Left as a small fault: that function returns without a word when the crate is
   not free or is held, while the spawning code would still list the crate and tell every window about it. It cannot
   happen with a freshly built crate; if it ever did, windows would list a crate that is not in the sea.
7. **The drift checks time by game time**, which is what moves the sea, so a frame hitch does not make them flaky. Cost
   if wrong: none of these checks would catch drift in the wrong kind of time, but the schedule check already does.

8. **The salvage crate is red.** Grey box (0.85, 0.10, 0.10), the deck stripe's red; with art, the cargo crate's model
   with its three wood colours moved to the palette's stripe, alarm and bung reds, which keeps its two tones and dark
   frame. Red is farthest from the cargo crates' tan and the sea's blue among the colours an agent may use (crew colours
   are reserved; green is the buckets, purple the Nibbler). Cost if wrong: red is also the bungs, the stripe and the
   Nibbler's "!", so a red crate may read as a repair item or a warning ("Look at these first", 4); a new colour is
   three constants in `Game/SalvageCrate.cs`, one line in the editor setup and a `setup` run.

### A hand at the rail

9. **Hands take anything floating, not only salvage crates.** (Design call 1.) A tape roll beside the hull comes out by
   hand. Cost if wrong: one rule to narrow.
10. **Hands cannot take a Nibbler out of the water.** (Design call 15.) It swims back by its own rules.
11. **The host's check on a hand grab allows 6 m from the player's body or hand** (`Net/PeerInput.cs`, `MaxReachM`), the same slack as every other grab
    (the asking window holds the exact reach). A crate moves 2.5 m in a second. Cost if wrong: a cheating client could
    take a crate a few metres farther than a fair one; the host still decides who gets it.
12. **When the host refuses a hand grab, the crate is put back in the sea in the same step.** The "holds nothing" check is
    left to the hand-over step rather than repeated earlier, so this put-back path can be tested. Cost: a refused grab
    lifts the crate out of the sea and back inside one step; nobody sees it.
13. **A joiner who asks for a floater counts it as held from the moment it asks**, the way an ordinary grab does; without
    this the joiner would drop it the instant the host said yes. It copies four lines of the ordinary grab's bookkeeping
    (left as a small fault; if one copy changes and the other does not, a hand grab breaks without an error).
14. **The hand reach is the normal 3.2 m from the eye**, which works out at 2.3 m off the hull at the rail ("Look at these
    first", 6). Cost if wrong: if you want exactly 1.5 m, a shorter reach number for floaters, and the near lane then
    needs a careful lean.
15. **The take prompt also needs you on your feet**, as the hook prompt does, since a swimmer's click does nothing.
16. **A hand-taken crate comes out where it floats**, outside the hull at sea level, and is pulled toward your hands
    ("Look at these first", 7). Cost if it plays badly: lift it to the hold point first, a small change.
17. **The left click falls back to the nearest floater whenever it does not hit a prop it can grab** (it misses, hits the
    rail or hull, or hits a prop someone holds). The plan said "when the ray finds no prop". Cost if wrong: a stray click
    near the rail takes a floater; a narrower rule is a few lines.
18. **The collision between a held prop and its holder is set again when the prop's collider comes back on.** A floater
    is held on a joiner before its collider is on; otherwise a crate held close would bump its holder. For ordinary grabs
    nothing changes. Cost if wrong: four lines to revert.

### The harpoon and the gadget slot

19. **The harpoon is a plain prop, not a repair tool.** (Design call 12.) It can plug a hole; Nibblers do not hide beside
    it. It was added as the last of the loose deck props so the older props' ids do not change.
20. **Where it lies: along the starboard wall in the stern corner, beside the planks** (1.33, 0.04, -2.2; `Game/DinghyBuilder.cs`), clear of every
    spot a check stands a player except one retry spot for grabbing a plank. Cost if wrong: it is in shadow and easy to
    miss; moving it is one line, checked against the stand spots.
21. **On the back: 0.25 m behind the middle of the body, 1.1 m up, leaning 40 degrees toward the right shoulder, point
    up** (`Net/GadgetSync.cs`). The first try ran through the bobblehead and was changed after the agent looked at the picture. In grey box the
    capsule half-buries the pole. Cost if wrong: one constant each. To place it on another player's sailor, one value in
    the player code (`PlayerSync.BodyHalfHeight`, the body's half height) went from private to internal, a file the plan
    did not list, so the slot uses the same number rather than a copy. Cost if wrong: none seen.
22. **Colours: the pole teal (0.12, 0.52, 0.56), the point the tools' grey** (`Editor/BuildTools.cs`). Teal is used by no other prop. Cost if
    wrong: one material.
23. **The key is G**, the same key to stow and to take out. Cost if wrong: one constant (the controls line follows it).
24. **Stowing asks the host without checking first on the asking window**, so the host's refusals (a tape roll, empty
    hands) are what the checks test. Taking out does check first (slot full, hands empty), because the asking window must
    get ready to receive it. A press of G with full hands sends nothing. Before stowing, the held harpoon's collision with
    your own body is switched back on, because Unity cannot undo that setting once the harpoon's collider is off (it
    would log an error and the setting would outlive the hold); if the host refuses, it is set again on the next step.
    Cost if wrong: none seen.
25. **Taken out, the harpoon starts at your hands, not on your back**, so it is not dragged through your body. If the host
    refuses, it goes back where it was.
26. **The "Harpoon stowed. G: take it out" prompt shows only with empty hands on deck**, the only time G does something.
    The plan said "when nothing else applies". Cost if wrong: one line.
27. **When a session ends, every slot empties; a Sail Again empties them too.** Two separate handlers own the two cases
    so each can be tested failing. Cost: none in play.
28. **If the player with the harpoon stowed leaves, it drops on the deck where they stood.** (Design call 14.) Not
    checked: a player who leaves while swimming or with their back to the sea, where it would drop in the sea and float.
29. **Two plan breaks could never fail their checks, so the checks were changed** (controller rulings): the check that
    the host refuses a take-out with full hands now sends the request straight to the host and checks the harpoon stays
    stowed; and a new check makes a joiner take the harpoon out of its own slot, the one path that relies on item 13's
    bookkeeping, since half the players are joiners. Cost: one more scenario run each.

### Only the harpoon hooks a crate

30. **Without the harpoon, E still hooks the crew's own gear and refuses a crate**, and the crew's gear wins the aim over
    a crate. (Design calls 2 and 13.) The hook's range, cone, flight time and landing spot are unchanged.
31. **"Needs the harpoon" shows when a crate is the only floater aimed at.** It now appears in a picture
    (`art-crate-far-alongside.png`); it had only been read in code before.
32. **The race check (a hand and the hook going for one crate in the same frame) gained a condition** (controller
    ruling): once a crate is seen flying on the hook, nobody may hold it before it lands. The plan's wording let a hand
    snatch it out of the air, the very thing the check was for. Cost: one more build and run. The other break of this
    check (dropping the hook path's own "is it still floating" test) failed it before this condition was added and was
    not run again after.

### The pay and the count

33. **The voyage panel's count has its own row** ("Look at these first", 9). The two rows are cut from the one line of
    words at its last triple space. Cost if wrong: if you reword the line without those three spaces before the crates
    part, it goes back on one row and runs past the panel.
34. **A crate is aboard when it is loose or held, and inside the hull's outline**; not floating, not flying on the hook,
    not jammed. The host counts once, at arrival, and every window shows the host's numbers.
35. **The pay screen grew from 700 to 744 high**, which the plan did not mention: the new line pushed the Leave button off
    the bottom. It also cured the sunk screen, whose Leave button was already cut off before this build.
36. **On a sunk screen there is no crates line and no crate numbers.** Cost if wrong: one line to show them.
37. **The pay check sets the voyage clock itself, every frame**, to get the deck time it needs (controller ruling; the
    run flow resets the clock speed every frame). Cost: the check relies on the order Unity runs things in; if that
    changes, it fails loudly rather than passing wrongly.
38. **The count at arrival is read while a crate is flying on the hook and already over the deck**, so a count that
    wrongly included flying crates would be caught. It was caught every time it was tried; how often it misses was not
    measured.
39. **In the sinking check the host holds a crate on the high side**, because loose crates slid off the low side and
    floated away before she sank, and then the check "a sunk boat pays nothing even with crates aboard" could not fail.
    Cost: if a later change drops what players hold as she sinks, this check needs another way to keep a crate aboard.
40. **The pay checks take the Nibblers off**, so the count row is only checked beside a Nibbler count of 0.

### This task's own decisions (the pictures and the last checks)

41. **The voyage panel's width (330) and the way its line is cut into rows got names in the code**, so the top-line check
    measures the real panel. Nothing changes on screen; it is a separate commit (`2bdbe96`), outside the plan's file
    list. Cost if wrong: none.
42. **The crate's pixel count renders the same moment twice**, with and without the crate, and counts what changed. The
    sea moves between frames, so two separate frames would differ everywhere. Two renders with nothing changed differ in
    0 pixels (logged in every `art-salvage` run, not checked by a key). The count excludes the screen's words and
    crosshair. Left as a small fault: the key passes on any crate that draws one pixel and does not check how far away
    the crate was.
43. **The pictures at 30 m and 15 m face the bow**, with the crate wherever it falls, rather than putting the crate under
    the crosshair, because a centred crate tells the viewer where to look. It does not remove that bias entirely: in
    `crate-near-30m` the dash sits about 45 pixels right of the crosshair (the check's log puts the crate's box at x 837
    to 851 against the frame's middle at 800), so the eye is led near it; in `crate-far-30m` it is about 175 pixels left (box x 619 to 632).
    Cost if wrong: a reader may want a view that does not point near the crate at all; one constant.
44. **The pictures are taken under way at the cast-off sea**, standing in the middle of the deck near the bow, the crates
    1 m out (near lane) and 8 m out (far lane), with the Nibbler taken off so it does not wander into frame.
45. **The colour check refuses a crate that draws nothing**: with the crate hidden (the break run for the pixel key, with
    art), the deck behind it read 0.255 from the cargo crate (key `salvageUnlikeCargoColour` = 0.255314) and passed. Now a hidden crate gives no number and fails (commit `783e4bd`).
46. **The 0-crate pay screen and the sunk screen come from the existing `full-run` and `salvage-pay` checks**, which
    already take those pictures; no capture was added to any other check.

### Words and numbers left to you

47. Every placeholder in "Words on screen".
48. The bonus per crate (40).
49. The starting numbers of the schedule
    (30 m ahead, every 20 to 30 s, half near and half far, gone 40 m astern; design call 9), all in one place,
    `Sim/SalvageRules.cs`.

## Checks that are weaker than they look

Every key failed under a deliberate break, but these failed only by a side route, or were not rerun. None is a fault a
player would meet today.
- The joiner's crate-position check has only failed through "no samples", never through a measured gap: a crate that
  floats on the joiner's screen in the wrong place is untested.
- The check that the harpoon comes back after being lost 25 m astern fails under its break only because the first reset
  already loses it; the "back at its spawn" half was never shown failing by itself.
- In the race check, a hook-first trial passes on "the joiner has it or it is on deck" and does not confirm the hook was
  accepted; the logs show the right outcome for each order. One of this check's breaks was not rerun after the check was
  tightened (item 32).
- Two checks first written from the plan could not fail at all; both were rewritten and then failed under their breaks
  (items 29 and 32).

A different matter, not a weak key but a missing one: **G with full hands sends nothing, and nothing checks that.** A check
cannot tell it apart from the host refusing, so none was written.

## Smaller faults left (deferred)

From the task reviews, each judged minor by its effect:
- A crate held by a swimmer is not excluded from the count by a rule of its own (the design says it should not count).
  Falling in drops what you hold, so it should not arise, but under lag a joiner's drop could still be in flight at the
  arrival moment. No check has a joiner holding a crate at the count. Named for the whole-branch review.
- On a joiner's take-out, the harpoon can stay hidden or on the back for a few frames after the host's yes (about 50 ms
  at 100 ms of simulated lag). A possible fix is written down in the Task 4 notes.
- The longer controls line (now naming G) was never checked to fit its box in a small window.
- The check of the count row reads the whole line of words, not the two rows drawn.
- The hand and hook aim each walk the prop list every frame and allocate a little garbage doing it (a report said "no
  allocation"; that was wrong). About twenty props.
- The left-click returns "took it" after a hand request even when the host refused at once; nothing reads that value.
- A random draw in the schedule can land exactly on a gap's upper bound (about one in 30 million draws).
- The pay sum has no guard against a negative crate count or bonus; the host is its only caller.
- Three unit tests of the pay sum never had a failing run of their own (the compiler stopped first).
- A refused hand grab raises the "floating changed" event twice; only a test listens.
- The prompt that says the harpoon is needed can read true while swimming or with full hands; the prompt itself guards
  this, a later reader might not.
- The gadget slot's "changed" event has nobody listening yet (the plan asked for it).
- After a session ends, the slot reads the last session's state until the next one starts; no player sees it.
- One race check's message handler is never removed (harmless in a one-check process).
- Two scenario helpers are near-copies of ones in the run-flow checks, and one slosh setting is not put back after the
  pay check.
- Compiler warnings: the build log (`game/Logs/build.log`) was searched for `warning CS` and `error CS` on three builds
  only, with no line found each time: Task 4's final build, the first build of this task's check, and the build of
  `783e4bd` that both full runs used (searched after the runs). The other tasks' builds were not searched. Nobody has
  confirmed that this log records compiler warnings at all, so "no line found" may not mean "no warnings".
- Latent, not in this build's paths: a prop registered by id without a spawn point that is kinematic during a scene
  reset stays kinematic after it. Only a deliberate break made the harpoon such a prop.

## What the playtest should answer

From the design, section 13:
- Does anyone leave a leak for a crate, and is there shouting?
- Does anyone fall in reaching for one?
- Is the harpoon passed around, hoarded, or left on the deck?
- Are too many crates caught (a chore) or too few (ignored)? Is a far crate too easy with a hook that cannot miss?
- Does a deck full of crates get in the way of repairs, and is that funny or annoying?

Keep, change or kill is your call after people have played it.

## What no check covers

- **A person playing it.** Nobody has. Whether the crates are fun, and whether they pull people off repairs at all.
- **Whether about ten crates a voyage is right**, or the gap between them.
- **Spotting a crate while doing something else**, in motion, in a rougher sea than cast-off, at night or in any other
  light, or in a window other than 1600 x 900.
- **Lifting a hand-taken crate over the rail** (item 16), and reaching on a rolling sea (the reach was measured on a flat
  one).
- **A real key press.** Every check calls the stow and grab code directly; G and the mouse buttons are untested as keys.
- **The prompts on screen**, except "Click: take it out of the water", "Needs the harpoon" and "Harpoon stowed. G: take it
  out", which appear in pictures the Task 7 agent looked at. "G: stow the harpoon" and the controls line (which names G)
  are in the code; nobody has seen them on screen.
- **Three or more players.** Every paired check has two windows.
- **A joiner's take-out refused by the host**, and a session where the joiner, not the host, takes the harpoon out first.
- **A player leaving with the harpoon stowed while swimming** or with their back to the sea.
- **A joiner holding a crate at the moment of arrival.**
- **Steam.** All paired checks ran over the local network only.
- **Any PC but this one.**
- **Raft and Sea of Thieves**, the two games the design resembles, were described from memory and not looked at.

## The final run

On a build of commit `783e4bd` (the last code commit; nothing under `game/` changed after it), on this PC, run by the
Task 7 agent:
- EditMode tests: 105 of 105 (`passed=105 failed=0 total=105`).
- `all` with art: 42 of 42 (`ALL DONE: passed=42 failed=0 total=42`, 24.0 minutes).
- `all -Greybox`, run after the first had finished: 42 of 42 (`ALL DONE: passed=42 failed=0 total=42`, 24.3 minutes).

Other Unity processes were running on this PC during both full runs, listed before each run: one Unity editor whose
window title names another project ("TrivialViolence - Greenroom", Unity 6.3), and four more Unity processes with no
window title (started on 22, 23 and 26 November). Nobody established what those four are or which project they belong
to. None was touched.

## Words on screen

All placeholders, each with `TODO(joel)` in `Game/Copy.cs`; the agents wrote them:
- Taking a floater by hand: "Click: take it out of the water"
- E at a crate without the harpoon: "Needs the harpoon"
- Holding the harpoon: "G: stow the harpoon"; with it stowed: "Harpoon stowed. G: take it out"
- The controls line gained: "G stow or take out the harpoon"
- The voyage panel: "Crew: 2   Nibblers aboard: 0   Crates aboard: 2" (the last part on its own row)
- The pay screen: "Crates salvaged: 2 x 40 = 80"
