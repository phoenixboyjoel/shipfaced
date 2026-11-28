# Crate salvage, first build: decisions made on Joel's behalf

Written by the agents that built crate salvage on branch `feature/crate-salvage` (2026-11-27, cut from `art/direction-b`
at `5bf152c`). The design you approved is `docs/superpowers/specs/2026-11-27-crate-salvage-design.md` ("Approve",
2026-11-27, which confirmed the fifteen calls in its section 11). The plan the agents worked from is
`2026-11-27-crate-salvage.md` in this folder. The branch is not merged and not pushed. After the seven tasks, a review
of the whole branch led to one fix wave, which changed two rules of the design (they need your yes or no: "Look at these
first", A1 and A2) and corrected this document; see "The whole-branch review, and what the fix wave did".

**No person has played this, and no person has looked at it in the game.** Every check below is an automated run on
this PC. Wherever the plan was silent, wrong, or could not be followed, an agent (or the agent running the plan, called
the controller here) made the call. Each item says what was decided, why, and what it costs if wrong.

## What was built

- **Crates in the sea.** While the boat sails, salvage crates appear 30 m ahead of the bow, one at a time, either side,
  in a near lane (0.5 to 1.5 m off the hull) or a far lane (4 to 12 m off). The schedule comes from a seed: 9 to 14 a
  300 s voyage, about 11 typically (worked out from `Sim/SalvagePlan.cs`, not counted over many seeds), the first 15 to
  25 s in, then one every 20 to 30 s, none in the last 15 s. A crate 40 m astern is gone for good. All these numbers are
  in `Sim/SalvageRules.cs`. The same file also holds the design's hand line (1.5 m yes, 2.5 m no) as `HandYesM` and
  `HandNoM`, but the game does not use them: the real hand reach is `Carry.HandFloaterReachM` (`Game/Carry.cs`), the
  ordinary 3.2 m from the eye. Since the fix wave the `salvage-hands` check uses `HandYesM` and `HandNoM` for its 1.5 m
  and 2.5 m distances.
  Automated runs get crates only when a check asks for them. A salvage crate is the cargo crate's size and weight (0.6 m,
  12 kg) and once aboard it behaves like any loose prop: carried, thrown, slid by the sea, jammed in a hole, lost over the
  side.
- **A hand at the rail.** Left mouse with empty hands, aimed at something floating within arm's reach, takes it straight
  into your hands. It works on anything floating (a lost tape roll too), not on a Nibbler in the water. A crate counts
  while you hold it as long as you stand on deck and are not swimming (changed in the fix wave; "Look at these first", A2).
- **The loaner harpoon and the gadget slot.** One harpoon lies on deck at the start of every voyage. G while holding it
  stows it in your slot (it rides on your back on every screen); G with empty hands takes it out again. With it stowed,
  E at a floater is today's free hook (16 m, 9 degrees, 0.9 s); a hooked salvage crate now lands clear of you (changed in
  the fix wave; "Look at these first", A1). Without it, E still hooks the crew's own lost gear but refuses a salvage
  crate ("Needs the harpoon"). It can be jammed into a hole like any non-tool prop.
- **The pay.** Each salvage crate aboard when the host works out the pay adds a flat bonus: pay = hull pay + 40 x crates.
  40 is a stand-in; the amount is yours. A sunk boat pays nothing, crates or not. The pay screen has a new line
  ("Crates salvaged: 2 x 40 = 80") and the voyage panel a new row ("Crates aboard: 2").
- **Checks.** Six new scenarios, seven new rows in the full run (`salvage-drift`, `salvage-hands`, `salvage-gadget`,
  `salvage-harpoon`, `salvage-pay`, and `art-salvage` twice, once in grey box), so 42 rows in all, each also run in grey
  box by `all -Greybox`. Nine new unit tests, 105 in all; three of them (the pay sum) never had a failing run of their
  own, because the compiler stopped first. Every scenario key with a pass condition was shown failing under a deliberate
  break except one: `handLiftsCrateAboard` (the fix wave's lift over the rail) is a measurement and was never run against
  a break (its early failures were earlier versions of the check letting go too soon, not a break of the game). The
  numbers reported with no pass bound (the lift times, the drifting crates' speeds) cannot fail and were not broken.
  Of the keys that were broken, three from earlier tasks failed only by a side route, one break was not rerun after its
  check was tightened, and three fix-wave keys failed under their breaks only in some runs: `hookedFromRailStaysAboard`
  in 1 of 7, `joinerHookedFromRailStaysAboard` in 2 of 7, `secondCrateFromSameSpotStaysAboard` in 2 of 3. See "Checks
  that are weaker than they look", which also names behaviours that have no check at all.

## Look at these first

These are the ones you are most likely to want changed, or that only you can decide. The first two change the design
you approved; both are written into it as section 16, "Amendments after the whole-branch review".

A1. **A hooked salvage crate now lands clear of the player who hooked it, and of what is already there.** The design
    says the harpoon's hook "does exactly what today's hook does": land the thing 1.2 m in front of the player, kept
    0.45 m inside the hull. Hooked from the rail facing the sea, that put a 0.6 m crate inside the player. Now, for
    salvage crates only: if that spot is less than 0.8 m (measured flat) from the player, the crate lands 1.2 m from the
    player toward the middle of the deck; and if a box the crate's size at the landing spot touches anything, it is let
    go 0.65 m higher (its height plus 5 cm), up to three times, and falls onto what is there (`Net/FloaterSync.cs`,
    `LandClear`). The crew's own gear lands exactly as before (key `ownGearLandsWhereItDid`: a tape roll hooked from the
    rail landed 0.04 m from the old spot). Cost if wrong: you wanted the hook untouched; it is one rule to take out
    (`FloaterSync.HookLandsClear`, set in `Game/Boot.cs`).
A2. **A crate in the hands of someone standing on deck now counts as aboard, wherever the crate itself is.** It rides
    1.9 m in front of the eyes and the hull is 1.5 m from its middle to its side, so a player on deck facing a side held
    it out over the water and the count dropped as they turned. Now a held crate counts when its holder is not swimming
    and stands inside the hull's outline (`Game/SalvageCrew.cs`, `AboardCount`). In the check, the host at the rail
    holding a crate out over the sea (its centre at x = 2.97, the hull's side at 1.5) is counted on both windows; in the
    24 frames between the host stepping off the deck and the crate being let go, it was counted in none. Cost if wrong:
    a player on deck holding a crate out over the sea at arrival is paid for it; a few lines put it back.
A3. **"Harpoon stowed. G: take it out" sits in the middle of the screen whenever the player carrying it has empty hands
    on deck** (`Game/Carry.cs`, the prompt line; visible in `art-top-line.png`), and it is the only sign on their own
    window that they have it (others see it on their back). You may find it nags, or want it smaller or elsewhere.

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
     (same log); the near one shows its frame and brace with art. **Alongside** it is plain to see: 20,123 pixels near
     (1.4% of the 1,440,000 in the frame) and 1,234 far, with art.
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
7. **A crate taken by hand comes out of the water outside the hull, at sea level, and you lift it in by turning.** The
   fix wave measured it (key `handLiftsCrateAboard`, `salvage-hands`, not under way, flat sea): the host took a crate
   1.0 m out at the starboard rail and turned to face inboard, looking level. What the check measured (nobody watched
   it happen): the crate's centre spent 0.22 s in a zone just outside the starboard side, below the top of the rail plus
   0.3 m (key `handLiftAtRailSeconds`), which suggests the hull held it back briefly; its centre was inside the hull's
   outline after 0.25 s, the whole crate inside the hull after 0.28 s, and it was at rest in front of the host after
   0.58 s, its highest point 1.64 m up (the check's log); let go there, it was free on the deck 1 s later. Three ways of
   letting go too soon lost it, in the check's own first runs (the positions are from those runs' logs; nobody watched):
   as soon as its centre crossed the side (half of it still over the gunwale; it ended floating about 0.9 m outside the
   starboard side); while it was still passing through the host's own body (it ended floating about 6.6 m off the port
   side); and on reaching the hold point but not yet at rest (a drop keeps the crate's speed, and it ended floating about
   1.3 m off the port side; that run did not record its speed). **How carrying works was not changed**: only the moment
   at which the check lets go. A person turning and clicking quickly may meet all three. Nobody has tried it by hand, and
   nothing has tried it on a moving sea. Item 16.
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
12. **The left click at the rail takes a floater a little more often than the plan's words say.** It falls back to a
    floater whenever the click does not land on a loose prop (it misses, or hits the rail or the hull), and at the rail
    the rail itself is usually under the crosshair. The fallback only takes a floater within 9 degrees of the crosshair
    and 3.2 m of the eyes (`Game/Carry.cs`, `AimedHandFloater`). So a click near the rail that misses a prop on deck can
    take something out of the sea, but only something you are looking almost straight at, close by. A click on a prop
    someone else holds does not fall back: in the code a held prop is in the same state as a loose one (`Free`), so the
    click asks for it (the host refuses) and stops there. Item 17.
13. **A lost tool within arm's reach now shows "Click: take it out of the water" rather than "E: hook it aboard".** The
    hand's prompt comes before the hook's (the plan ordered it). E still hooks it. Say if you want the hook's prompt
    back for your own gear.

## The whole-branch review, and what the fix wave did

After the seven tasks a reviewer read the whole branch (it ran nothing). It found no critical fault, four important
ones and about twenty minor ones, and agreed with every earlier ruling. The important four, and what was done:

1. **A crate hooked from the rail landed inside the player who hooked it**, and one built during the work was seen
   thrown out of the boat (it ended 24 m astern; it had landed inside the host and on a cargo crate, so two causes were
   mixed). The fix then went only into the check, which hooked from the middle of the deck. Hooking twice from one spot
   landed the second crate on the first. **Done:** the landing rule changed for salvage crates ("Look at these first",
   A1), with new keys in `salvage-harpoon`: `hookedFromRailStaysAboard`, `joinerHookedFromRailStaysAboard`,
   `secondCrateFromSameSpotStaysAboard`, `ownGearLandsWhereItDid`, and the two landing-distance keys (item 52).
2. **A crate in a player's hands often did not count, though the player stood on deck**: it was judged by its own
   position, 1.9 m in front of the eyes. The design's words led there, so this was a gap in the design. **Done:** a held
   crate is judged by where its holder stands ("Look at these first", A2), with new keys in `salvage-pay`:
   `heldCrateCountsFacingTheSea` (both windows) and `heldCrateNotAboardWhenHolderLeavesTheDeck`. This also closes the
   earlier deferred item about a crate held by a swimmer.
3. **No check took a moving crate by hand**, and this document did not say so: `salvage-hands` ran with the boat
   stopped. **Done:** new keys in `salvage-hands`, under way at 2.5 m/s on a flat sea: `handTakesDriftingCrate` (the host
   took a crate 1.0 m out drifting past at 2.50 m/s, held 0.02 s after asking) and `joinerHandTakesDriftingCrate` (the
   joiner, with 100 ms of simulated lag, at 2.51 m/s; the host saw the joiner holding it 0.17 s after the ask). These
   numbers are from one run with art, just before the full runs, which passed the same keys.
4. **The project's notes (`CLAUDE.md`) said a hand at the rail brings crates aboard**, which no check and no person had
   done. **Done:** the fix wave measured it (key `handLiftsCrateAboard`, "Look at these first", 7) and the note was
   reworded to say what has and has not been done.

The minor findings about this document are corrected in place. The minor findings about the code were not fixed; they
are listed under "Smaller faults left".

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
| `top-line` | The voyage panel top left: "Voyage", the progress bar, "Flooded: 0%", "Purse: 0", "Crew: 2   Nibblers aboard: 0" and on its own row "Crates aboard: 2", all inside the panel. The joiner's blue sailor in front; the prompt "Harpoon stowed. G: take it out" in the middle of the screen. With art, one red salvage crate and two tan cargo crates can be seen; the joiner's head hides the middle of the deck, and the second salvage crate the count names cannot be seen (the fix-wave agent and the last reviewer each opened the art picture). |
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
| Where a crate hooked from the rail lands, from the hooker (fix wave) | 1.20 m, host and joiner | `salvage-harpoon`, keys `hookLandsFromHostM`, `joinerHookLandsFromJoinerM`, one run with art before the full runs |
| Where a tape roll hooked from the rail lands, from the old spot (fix wave) | 0.04 m | `salvage-harpoon`, key `ownGearLandsWhereItDid` (passes within 0.1 m), its log, same run |
| Lifting a hand-taken crate over the rail by turning (fix wave) | inside the outline 0.25 s, wholly inside 0.28 s, at rest in the hands 0.58 s; 0.22 s with its centre in a zone just outside the side, below the rail top plus 0.3 m (nobody watched it) | `salvage-hands`, keys `handLiftSeconds`, `handLiftClearSeconds`, `handLiftSettleSeconds`, `handLiftAtRailSeconds`, one run with art before the full runs |
| A drifting crate taken by hand (fix wave) | host: 2.50 m/s, held 0.02 s after asking; joiner: 2.51 m/s, the host saw it held 0.17 s after the ask | `salvage-hands`, keys `handDriftSpeedMps`, `joinerHandDriftSpeedMps` and the log, same run |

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
4. **A window holds at most 64 live crates**, as a guard against a corrupt message. A voyage has 9 to 14. The host's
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
11. **The host's check on a hand grab allows 6 m from the player's body or hand** (`Net/PeerInput.cs`, `MaxReachM`;
    `Net/PropSync.cs`, `HostInReach`), the same slack as every other grab (the asking window holds the exact reach). A
    crate moves 2.5 m in a second. Cost if wrong: a modified joiner could take crates by hand roughly 5.5 to 7.5 m off
    the hull with no harpoon (the reviewer's estimate from those numbers, not run), which is about half the far lane;
    the host still decides who gets each one. Left as it is in the fix wave ("Smaller faults left").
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
    ("Look at these first", 7, where the fix wave's measurement of lifting one over the rail is described). Cost if it
    plays badly: lift it to the hold point first, a small change.
17. **The left click falls back to a floater whenever its ray does not hit a loose prop** (it misses, or hits the rail
    or hull); only a floater within 9 degrees of the crosshair and 3.2 m of the eyes can be taken that way
    (`Game/Carry.cs`, `AimedHandFloater`). A click on a prop someone holds does not fall back, because a held prop is
    `Free` in the code, so the click asks for that prop and stops (`Game/Carry.cs`, `TryGrab`). The plan said "when the
    ray finds no prop". Cost if wrong: a stray click near the rail takes a floater you were looking almost straight at;
    a narrower rule is a few lines.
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
24. **The network call that stows (`GadgetSync.RequestStow`) asks the host without checking first**, so the host's
    refusals (a tape roll, empty hands) can be tested by calling it straight. The G key itself does check first: it asks
    to stow only when you hold a gadget and your slot is empty (`Game/Carry.cs`, `ToggleGadget`). Taking out also checks
    first (slot full, hands empty), because the asking window must get ready to receive it. A press of G with full hands
    sends nothing. Before stowing, the held harpoon's collision with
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
    a crate. (Design calls 2 and 13.) The hook's range, cone and flight time are unchanged; its landing spot is unchanged
    for everything but salvage crates, which since the fix wave land clear of the hooker ("Look at these first", A1).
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
34. **A crate is aboard when it is loose inside the hull's outline, or held by someone who is not swimming and stands
    inside the hull's outline**; not floating, not flying on the hook, not jammed. (Before the fix wave a held crate was
    judged by its own position; "Look at these first", A2.) If a window draws no body for the holder, the crate's own
    position decides (fix-wave agent's call; cost if wrong: for a moment after a player joins, a window could judge a
    held crate the old way). The host counts once, at arrival, and every window shows the host's numbers.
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

### The fix wave's own decisions

50. **The two amendments** ("Look at these first", A1 and A2) are the controller's rulings after the whole-branch review,
    with the costs given there.
51. **The landing rule's numbers came from the controller's ruling**: 0.8 m from the hooker, 1.2 m toward the middle of
    the deck, a hooker within 0.1 m of the middle keeps the old spot, lift by the crate's height plus 0.05 m, at most three
    times. The box test ignores trigger volumes and uses the crate's own turn as it floats. In the passing runs the
    first crate hooked from the rail was lifted once, by a bucket the check had moved into the middle of the deck
    (found with a one-off log line, since removed), and dropped 0.65 m onto the deck. The box test applies only to a
    prop whose collider is a box; salvage crates are. Cost if wrong: a crate let go higher than it needs to be bounces a
    little more.
52. **Two keys were added that the controller's list did not name**, `hookLandsFromHostM` and
    `joinerHookLandsFromJoinerM` in `salvage-harpoon`: how far, measured flat, the crate landed from the player who
    hooked it (passes from 0.8 to 2.5 m; 1.20 m both in the passing runs). Without them the fix had no check that shows
    it: with the old landing rule tried three times from the rail, the host's crate stayed aboard every time (2 s after
    the landing the host's body was 0.67 to 0.68 m up, by the logged positions, presumably standing on the crate; nobody
    watched), so "it stays aboard" passed; and a joiner has no collider on the host's window, so the host never sees the
    crate land inside the joiner. On the joiner's own window the joiner was moved, by the joiner's positions as the host
    received them: in the three old-rule runs it ended 0.50 to 0.68 m up, and in two of them also 0.5 to 0.6 m inboard;
    in the six runs with only the first part of the new rule left out it ended 0.85 to 0.96 m from where it stood. Cost if wrong: two more numbers in the check; they fail whenever the crate lands within 0.8 m of the hooker.
53. **The lift check lets go once the crate is wholly inside the hull and at rest in front of the host** (within 0.25 m
    of the hold point and slower than 0.5 m/s), because its first three runs let go sooner and lost the crate each time
    ("Look at these first", 7). It reports four measurements with no pass bound: `handLiftSeconds` (inside the
    outline), `handLiftClearSeconds` (wholly inside), `handLiftSettleSeconds` (at rest in the hands) and
    `handLiftAtRailSeconds` (time the crate's centre spent in a zone just outside the starboard side, below the rail top
    plus 0.3 m; it does not show contact). Carrying itself was not changed. Cost if wrong: the check shows that a
    careful player can lift a crate in, not that a hasty one can.
54. **The joiner's drifting-crate speed is measured from the host's positions**, by wall clock over the quarter second
    before the joiner asked. Measured on the joiner's own window, where the crate is drawn from lagged states, one run
    gave 2.90 m/s (outside the 2.3 to 2.7 m/s the controller set); the next runs gave 2.50 there. Both numbers are
    reported (`joinerHandDriftSpeedMps` from the host, `joinerHandDriftDrawnSpeedMps` from the joiner, no bound). Cost
    if wrong: a joiner's window that draws the crate jumping about would not fail this check (`salvage-drift` checks the
    joiner's crate position, within 0.75 m).
55. **The break that shows the drifting-crate keys can fail** is a host that refuses any hand grab while the voyage is
    under way: the simplest refusal that touches only moving crates, so it shows the keys notice a host that will not
    hand over a drifting crate. Both failed: neither crate was ever held.
56. **One commit more than the controller listed**: the two landing-distance keys went in their own commit after the
    planned `salvage-harpoon` commit, because the need for them was found while running that commit's breaks.

## Checks that are weaker than they look

Every scenario key with a pass condition failed under a deliberate break, except `handLiftsCrateAboard`, which is a
measurement and was never run against a break. The numbers reported with no pass bound cannot fail. The keys below
failed only by a side route, only in some runs, or were not rerun. None is a fault a player would meet today.
- `handLiftsCrateAboard` has no break run at all (the controller ruled it a measurement). If lifting a crate in stopped
  working, it would fail; nothing has shown that it can.
- The joiner's crate-position check has only failed through "no samples", never through a measured gap: a crate that
  floats on the joiner's screen in the wrong place is untested.
- The check that the harpoon comes back after being lost 25 m astern fails under its break only because the first reset
  already loses it; the "back at its spawn" half was never shown failing by itself.
- One of the race check's breaks was not rerun after the check was tightened (item 32).
- Two checks first written from the plan could not fail at all; both were rewritten and then failed under their breaks
  (items 29 and 32).
- **The three older keys that hook a crate from the rail** (`joinerHooksWithHarpoon`, `hookBringsFarCrate`,
  `withHarpoonNearestWins`) stop on the frame the crate lands and then remove it, so they pass whether or not it stays
  aboard. They are unchanged; the fix wave's keys below read the crate 2 s after it lands.
- **The fix wave's "stays aboard" keys fail under their breaks only some of the time**, because the physics does not
  throw the crate every time. With the "move it away from the hooker" part of the rule left out: `hookedFromRailStaysAboard`
  failed in 1 of 7 runs (the crate still moving at 0.58 m/s 2 s after landing). Of the six runs where it passed, five
  have logs: in each, the crate was let go 2.44 m up, straight above where the host stood (the "lift it clear" part had
  found the host's body), and 2 s later it lay at rest, speed 0.00 to 0.05 m/s, about 1.0 m inboard of the host. That
  it fell onto the host and rolled off is inferred from those two positions; nobody watched. The sixth passing run's log
  was overwritten, so nothing is known of it beyond the pass. `joinerHookedFromRailStaysAboard` failed in 2 of 7 (still
  moving at 1.10 and 0.89 m/s). With the old rule (both parts left out) the host's crate stayed aboard in 3 of 3 runs,
  the host's body ending about 0.67 m up, presumably on it. With
  the "lift it clear" part left out, `secondCrateFromSameSpotStaysAboard` failed in 2 of 3 runs (the second crate still
  moving at 1.49 and 0.66 m/s; in the third it was at 0.45 m/s, under the 0.5 limit). The landing-distance keys (item
  52) failed in every run that had them under either break: `joinerHookLandsFromJoinerM` 10 of 10 (0.03 m from the
  joiner without the first part, 0.12 m with the old rule), `hookLandsFromHostM` 3 of 3 (0.03 m). All numbers from the
  fix-wave agent's break runs, read from the check's log, its results file or the run's printed result lines.
- `harpoonFromBackM` allows 0.6 m against a 0.25 m offset, so it cannot tell the harpoon on the back from the harpoon in
  front; the picture (`art-harpoon-stowed-back.png`) is what shows it on the back.

Not weak keys but missing ones:
- **G with full hands sends nothing, and nothing checks that.** A check cannot tell it apart from the host refusing, so
  none was written.
- **In the race check, a hook-first trial does not confirm the hook was accepted**: it passes on "the joiner has it or
  it is on deck". The logs show the right outcome for each order, but no key checks it.
- **The design asked that an existing row which sails a voyage meet no crates.** No existing row was given that check;
  a new key does it instead (`noCratesUnasked` in `salvage-drift`: 26 s under way with nothing asked, no crate).

## Smaller faults left (deferred)

From the task reviews and the whole-branch review, each judged minor by its effect, with what a player gets if it bites:
- (Closed in the fix wave.) A crate held by a swimmer now has a rule of its own: it does not count ("Look at these
  first", A2). Still no check has a joiner holding a crate at the moment of arrival.
- The landing rule's box test (A1) counts the hull's own side wall as something already there. A crate that has turned
  about 45 degrees while afloat, landing at the edge of the allowed area (0.45 m inside the hull), reaches the wall, so
  it can be lifted once and let go about 1.15 m up beside the rail; this happens when someone hooks from mid-deck facing
  a side. A player gets a crate that drops by the rail and may roll in or tip out. Worked out by the last reviewer from
  the code; not run.
- The box test uses the crate's turn at the moment of the hook request. Whether it keeps that turn through the 0.9 s
  flight was not checked. A player gets, at worst, a crate let go a little higher or lower than it needed to be.
- The lift over what is already at the landing spot has no check that cannot pass without it: its one key
  (`secondCrateFromSameSpotStaysAboard`) failed in 2 of 3 runs with the lift left out. A check on the height at which
  the crate is let go would settle it; none exists. If the lift broke, a player could see a second crate land inside
  the first and be thrown, and the checks might not notice.
- The design (in two places, sections 5.1 and 15) and one code comment (`Game/SalvageCrew.cs`, at `MaxAlive`) still say
  about or roughly ten crates a voyage; the schedule gives 9 to 14, about 11. A player gets nothing from it; a reader
  of those places gets the old figure.
- The host's 6 m slack on a hand grab (item 11): a modified joiner could take crates by hand about half-way into the
  far lane without the harpoon. An honest player gets nothing from it.
- The hand and hook aim walk the prop list up to four times a frame (`Carry.Update`), allocating a little each time.
  About twenty props; a player would not notice today, and it grows with the number of props.
- Five pairs of near-copied code that will drift apart if one side changes: the joiner's hand-grab bookkeeping and the
  ordinary grab's (`PropSync.ExpectGrant` and `RequestGrab`); the hand grab request and the harpoon take-out request
  (`FloaterSync.RequestHandGrab` and `GadgetSync.RequestTakeOut`); putting a crate in the sea and a prop falling in
  (`FloaterSync.HostPutInSea` and `MakeFloater`); the salvage crate's body settings and the deck props'
  (`SalvageCrate.Create` and `DinghyBuilder.MakeLoose`); and the two aim functions in `Carry`. If one copy is changed and
  the other is not, a player gets a grab, a fall or a crate that behaves differently, with no error.
- On a joiner's take-out, the harpoon can stay hidden or on the back for a few frames after the host's yes (about 50 ms
  at 100 ms of simulated lag). A possible fix is written down in the Task 4 notes.
- The longer controls line (now naming G) was never checked to fit its box in a small window.
- The check of the count row reads the whole line of words, not the two rows drawn.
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
- Three scenario helpers are near-copies of ones in the run-flow checks (`PayEveryFrame`, `PaySignAtBoard` and the
  joiner's join loop in `salvage-pay`), and one slosh setting is not put back after the pay check.
- Compiler warnings: the build log (`game/Logs/build.log`) was searched on these builds only, with no line found each
  time: Task 4's final build (for `warning CS`; its report does not say `error CS` was searched), the first build of
  Task 7's check and the build of `783e4bd` that the earlier full runs used (`warning CS` and `error CS`), and every
  build of the fix wave (`warning CS` and `error CS`). The other tasks' builds were not searched. Nobody has confirmed
  that this log records compiler warnings at all, so "no line found" may not mean "no warnings".
- The library of shared code was not searched by Tasks 1, 3, 5, 6 and 7, each saying it wrote no general-purpose
  helper; Tasks 2 and 4 searched it and found nothing to use. The fix wave wrote no general-purpose helper either and
  looked in the library's index for landing, overlap and carrying code: nothing.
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
- **Whether 9 to 14 crates a voyage is right**, or the gap between them.
- **Spotting a crate while doing something else**, in motion, in a rougher sea than cast-off, at night or in any other
  light, or in a window other than 1600 x 900.
- **Lifting a hand-taken crate over the rail by hand, or quickly** (item 16): the one check that lifts one turns
  instantly, on a flat sea with the boat stopped, and lets go only once the crate is at rest. Reaching on a rolling sea
  (the reach was measured on a flat one), and taking a drifting crate on a rolling sea (the drifting checks are on a flat
  one).
- **A hooked crate landing clear in a rough sea, at the bow or stern, or among other things on deck**: the landing checks
  hook from amidships at the starboard and port rails on a flat sea.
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

### Things nobody looked at (the reviewer declined to judge them, and nobody else has)

- Whether crates are fun, and every tuning number (the schedule, the lanes, the bonus): the playtest's and yours.
- The colours, the harpoon's look and where it lies, G as the key, and the stand-in words: yours.
- The sunk screen's Leave button is cut off on the earlier branches. It is fixed on this branch only, because the pay
  screen grew here (item 35).
- How much a joiner's window is trusted: it starts its own drop when it goes overboard, and the host accepts its hold
  pose within 6 m. This is older than this branch.
- The hook's landing rule for the crew's own gear: unchanged, and nobody judged whether it is right.
- Steam, three or more players, other PCs, and frame time with a deck full of crates.
- Nibblers punching holes while salvage crates are aboard: the pay and picture checks take the Nibblers off.

## The final run

**After the fix wave**, on a build of commit `ed3db51` (the fix wave's last code commit; nothing under `game/` changed
after it), on this PC, run by the fix-wave agent:
- EditMode tests: 105 of 105 (`passed=105 failed=0 total=105`).
- `all` with art: 42 of 42 (`ALL DONE: passed=42 failed=0 total=42`; the rows' own times add up to 24.3 minutes).
- `all -Greybox`, run after the first had finished: 42 of 42 (`ALL DONE: passed=42 failed=0 total=42`, 24.3 minutes by
  the clock).

Other Unity processes running on this PC during both runs, listed before each: one Unity editor for another project
(`C:\Dev\TrivialViolence`, window "TrivialViolence - Greenroom", Unity 6.3) with its two asset import workers, and two
processes started as `unity.exe mcp` from the user's Unity folder. None was touched, and none had this project open.

**Before the fix wave** (these runs no longer cover the branch's head): on a build of commit `783e4bd`, on this PC, run
by the Task 7 agent:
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
