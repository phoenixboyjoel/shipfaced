# Hurt and the barrels (stage 2): what you can do, the decisions made for you, and what is not known

Written by the agents that built stage 2 of the threats design on branch `feature/hurt-and-barrels` (2026-11-30 to
2026-12-01, cut from `feature/threats-health-drinking` at `fbabc60`, so stage 1 is in it as you kept it). The design you
approved ("Approve and build", 2026-11-29) is `docs/superpowers/specs/2026-11-29-threats-health-drinking-design.md`;
stage 2 is its section 6. Where this build changed what a section of the design says, the design now carries a
sentence marked "[Stage 2 ruling]". The plan the agents worked from is `2026-11-30-hurt-and-the-barrels.md` in this
folder. The branch is not merged and not pushed. Your words that started it: "start stage 2" (2026-11-30).

**Nobody has played this branch. No person has seen it running, and nobody has heard any of its sounds** (the thud,
the gulp, the hollow knock, the hiccup, the growl, the chomp), nor any of stage 1's. **You have not said whether you
played stage 1**, and you have given no yes or no on its 35 decisions; stage 2 is built on stage 1's numbers as they
stand.

Every number below is one of three kinds, and each says which: measured by an automated check on this PC (one run
unless it says otherwise), worked out by arithmetic from the code's numbers, or read from the code ("by reading"). The
agent running the plan is called the controller; the agents that built each part are the builders; the agents that
checked their work are the reviewers. The build was split into nine tasks: Task 1 the rules, Task 2 health and the
pips, Task 3 out cold, Task 4 what E aims at and bringing a sailor round, Task 5 the barrels, Task 6 the wobble, Task 7
the lunge, Task 8 what brings a bite on, Task 9 the full voyage, the full runs and these notes. A "check" is one of the
automated scenarios in `tools/unity.ps1`; a "key" is one true-or-false or measured value a check reports.

A few words used throughout:
- A **window** is one player's running copy of the game. The **host** window decides everything; a **second window**
  (a joiner's) asks and shows what the host tells it. Every check runs one or two windows on this PC.
- **Out cold**: at no health a sailor lies flat for 10 s and cannot move or act.
- **Bringing round**: a crewmate holding E on an out-cold sailor wakes them early.
- A **swig**: E on a barrel. The drink has no name, on screen or here.
- The **wobble**: a level from 0 to 5 that each swig raises; it makes the drinker's view roll and bob.
- A **lunge**: a Nibbler running at a player, growling for a second, then snapping. An **angry** Nibbler is one that
  has just come back from the sea or out of a hole: it lunges first and cannot be grabbed until the lunge ends.
- The **short rest** is a Nibbler's 4 to 8 s rest; the **full rest** is the voyage's longer one (16 to 24 s on voyage one).

## 1. What you can now do, and how to try it

Everything below is at sea. In the tavern and at the dock there is no health and no wobble: nothing is shown and
nothing can change it.

**Health.** You have five points, shown as five pips in the top-left panel under "Crates aboard". You are full at every
cast-off. Health never comes back by itself. When you lose a point the edge of the screen flashes red for half a
second. What takes it: a Nibbler's bite (1), a Nibbler struggling free of your hands (1), the arm's sweep (1), being
under the arm's slam (2). Nothing a crew member does takes it.

**Out cold.** At no health you fall flat on your back, drop what you hold, and see the deck from where you lie: the
view drops to 0.35 m and rolls 80 degrees onto its side. You can look around but not move, act or punch. The line
"Out cold. Waking in 9" counts down in the middle of the screen. After 10 s you wake with 2 points. Nothing can hurt
you while you lie there or for 3 s after you wake. A sweep can still push you across the deck or over the side; if
you go into the sea out cold you wake at once, swimming, with 1 point. A Nibbler does not lunge at a sleeper or a
swimmer. Others see your sailor lying on its back. You hear a low thud as you go down.

**Bringing someone round.** Look at an out-cold crewmate within 2 m and hold E for 2 s, whatever is in your hands. The
prompt reads "Hold E: bring them round". They wake with 2. Letting go, looking away or walking off ends the hold.

**The barrels.** With empty hands, look at one of the three cargo barrels within 2 m and press E ("E: take a swig").
A swig gives 2 points (never above 5) and raises your wobble by 1. You can drink at full health; you just get the
wobble. Each barrel holds 4 swigs a voyage (12 for the boat, whatever the crew), and all three are full again at the
next cast-off. An empty barrel knocks hollow, gives nothing, and its prompt reads "Empty". A barrel jammed in a hole,
floating in the sea, or held in someone's hands cannot be drunk from. You hear a gulp for a swig.

**The wobble.** Level 0 to 5. It falls by 1 every 30 s and is 0 at every cast-off and whenever the boat stops sailing.
Going out cold and waking do not clear it. At level 5 with the setting on full: your view rolls up to 5 degrees side to
side and bobs, your walk drifts a little off line while you walk (never while you stand still), and every 24/level
seconds (about every 5 s at level 5) a hiccup sounds and lifts your view a few centimetres. No key is ever blocked or
delayed, and the crosshair points in exactly the direction a punch, a grab or a throw is aimed. It is not drawn from
exactly the same place: the bob moves the view up and down and the hiccup lifts it, while the eye the game aims from
stays put. So at level 5 on full the drawn crosshair sits up to about 0.03 m above or below the line the game uses (the
bob is a wave, below as often as above), and up to about 0.03 m more above during a hiccup (by arithmetic). Measured
over 3 s as a distance with no direction (`wobble`, `crosshairCameraOffEyeM`): 0.030 m in both looks in the full runs on
`799f08b`, and 0.051 m in one earlier grey-box run; whether a hiccup fell inside a window was not recorded. Others see your sailor lean up
to 10 degrees side to side and hop at each hiccup. The settings panel has a new button, "Wobble: full (click to
change)", which steps full, reduced (half) and off. On off your own view and walk are untouched and you hear no hiccup;
others still see you sway.

**Bites.** A Nibbler can now go for you. It always warns you.

| What brings it on | What happens |
|---|---|
| It comes back from the sea (swum back after 30 s, or hooked back early) or out of a hole (popped out after 20 s, or knocked out by a hit or the arm's squeeze) | It comes back angry and lunges at the nearest player on deck. While angry it cannot be grabbed. With nobody on deck to lunge at (all swimming or out cold) it takes the short rest instead |
| You hold it past 4 s | It struggles free and bites your hand: 1 point |
| You pull a jammed one out of a hole by hand | It bites at once: 1 point. It drops dazed, its anger spent |
| Voyage four on (alone or with a crew) | After a rest, 1 time in 5 on voyage four and 1 in 3 from voyage five, it picks a player instead of the hull. Never on voyages one to three |

The lunge: it runs at 3 m/s (you walk at 4), stops about a metre short, growls and shakes for 1 s with a red "!" over
its head (two "!" side by side while angry), then snaps. If you are more than 1.5 m away when it snaps it misses and
lies dazed for 1 s. A punch at any moment of the run or the growl knocks it away and ends it. If it has not caught you
after 4 s it gives up. Every ending (bite, miss, punch, giving up) is followed by the short rest. You hear a growl
from the Nibbler and a chomp when a bite lands.

**Try these first**, on your next play. Each is something no person has done.
1. **Sail voyage two alone and let the arm sweep you.** Watch the pips and the red flash. Stand under the slam: two
   points at once.
2. **Get knocked out.** Let the arm take your last point. How does the rolled, low view feel? Is the countdown clear?
   The lying view can be filled by whatever you land next to (a barrel filled a third of the screen in one picture).
3. **With a friend, bring each other round** with E held for 2 s, then try holding E on them while holding a bucket.
4. **Take a swig beside a leaking hole.** Two barrels start about a metre from one; whichever is nearer the middle of
   your view wins.
5. **Drink five swigs and walk the deck**, then try the wobble setting on reduced and off. Is level 5 funny or
   sickening? (Design section 10 names motion sickness as a risk.)
6. **Throw a Nibbler over and hook it straight back.** It lunges at once. Punch it, or step back past 1.5 m. Then see
   how soon it is back at the hull (section 2, item A).
7. **Hold a Nibbler and count to five.** It should bite your hand at 4 s.
8. **Jam a Nibbler in a hole, then pull it out by hand.** It should bite you at once.
9. **Watch an ordinary growl next to a wind-up** (section 2, item B).
10. **Sail voyages four and five.** Lunges of its own accord start there. No check has sailed those voyages in the
    game's own run flow.
11. **Listen.** None of the six new sounds (thud, gulp, hollow knock, hiccup, growl, chomp) has been heard by anyone.
12. **Look at the controls hint** (shown while the mouse is free). Its E line is now much longer and was made to wrap;
    nobody has looked at it on screen.
13. **Throw a Nibbler over each time it comes back.** Punch its angry lunge, grab it in the rest that follows, throw it
    again. Over the two rounds the check ran, it never reached the hull and no health was lost (section 2, A); does it
    feel like a chore that costs something, or a free trick?
14. **Hook a floater while a barrel is near the middle of your view.** A free barrel within 2 m and 30 degrees takes E
    first, so the press swigs (one of the twelve swigs, a point of wobble) and does not hook. By reading; no check. The
    prompt does say "E: take a swig".
15. **Bail beside an out-cold crewmate.** A sleeper within 2 m and 30 degrees takes E from a bucket, so scooping and
    tipping do nothing while you look that way, until you look away or hold E 2 s to bring them round. By reading; the
    plan has it so.
16. **Stand behind a barrel or a sleeper when a Nibbler lunges.** Whether the body in between stops its straight-line
    run was not checked by anyone.
17. **Carry something and whip round fast.** A carried thing is moved toward the hands at up to 14 m/s and is not
    slowed by what it hits, so turning quickly while carrying can throw loose things across the deck or over the side
    (measured in the `fixes` check's own runs: a carried tape roll hit the paste tub at 2 to 15 m/s; section 10). This
    is older than stage 2. Whether a player should be able to do it is a design call nobody has made.

**Words on screen.** Every word stage 2 added is the agents' placeholder, each with a `TODO(joel)` line in
`game/Assets/Shipfaced/Game/Copy.cs`. The full list is in section 13. No dollar amount or date was added. The drink has
no name anywhere.

**Where each number lives.** Every number is a named value in one file under `game/Assets/Shipfaced/Sim/` (read from the
code), except the two looks noted at the end.

| What | Value | File and name |
|---|---|---|
| Health | 5 | `VitalsRules.MaxHealth` |
| A bite, a struggle bite, the sweep, the slam | 1, 1, 1, 2 | `VitalsRules.BiteDamage`, `StruggleBiteDamage`, `SweepDamage`, `SlamDamage` |
| Out cold; safe after waking | 10 s; 3 s | `VitalsRules.OutColdSeconds`, `SafeAfterWakeSeconds` |
| Wake with; wake in the sea with | 2; 1 | `VitalsRules.WakeHealth`, `WakeInSeaHealth` |
| Bringing round: hold; a hold with no word for this long is let go | 2 s; 1 s (plan's choice) | `VitalsRules.ReviveHoldSeconds`, `ReviveHoldTimeoutSeconds` |
| Reach for a barrel and a sleeper; cone | 2 m; 30 degrees (plan's choice: the holes' cone) | `UseRules.BarrelReachM`, `SailorReachM`, `ConeDeg` |
| What the host still accepts for a swig or a bring-round | 3 m (plan's choice) | `UseRules.HostReachM` |
| A swig; swigs a barrel; barrels | +2; 4; 3 | `WobbleRules.SwigHeal`, `SwigsPerBarrel`, `Barrels` |
| Gap between swigs (your window; the host's slack) | 0.8 s; 0.6 s (plan's choice) | `WobbleRules.SwigGapSeconds`, `HostSwigGapSeconds` |
| Wobble: top level; falls by 1 every | 5; 30 s | `WobbleRules.MaxLevel`, `DecaySeconds` |
| Wobble strengths per level (plan's choice) | view roll 1 degree, bob 0.006 m, walk drift 4% of the walking speed, others' sway 2 degrees; hiccup every 24/level s, lifting the view 0.03 m for 0.15 s | `WobbleRules.RollDegPerLevel`, `BobMPerLevel`, `DriftPerLevel`, `SwayDegPerLevel`, `HiccupBaseSeconds`, `HiccupJoltM`, `HiccupJoltSeconds` |
| The comfort setting | full 1, reduced 0.5, off 0 | `WobbleRules.Scale` |
| The lunge | 3 m/s; stops 1 m short; growl 1 s; misses past 1.5 m; gives up after 4 s; dazed 1 s on a miss | `NibblerBrain.LungeSpeed`, `LungeStopM`, `GrowlSeconds`, `BiteReachM`, `LungeGiveUpSeconds`, `MissDazeSeconds` |
| Lunges of its own accord | from voyage 4; 1 in 5 on voyage 4, 1 in 3 after | `NibblerBrain.LungesFromVoyage`, `LungeOneInOnFour`, `LungeOneInLater` |
| The lying view (a look) | eye 0.35 m, roll 80 degrees, eases in a quarter second | `Game/CameraRig.cs` (`LyingEyeM`, `LyingRollDeg`, `LyingRate`) |
| Others see a hiccup as a hop of (a look) | 0.04 m | `Game/Sailors.cs` (`HiccupHopM`) |

## 2. For your call: two things measured that you may want changed

These are not faults. Each is the design working as written, measured, and the agents set no pass mark.

**A. Throwing a Nibbler over and hooking it straight back now hurries the hull damage.** In the check `bites`
(key `throwLoopNowCostsS`), three loops each: the Nibbler thrown over, hooked straight back, its angry lunge punched,
then left to its real rests. Its punches on the hull came **about 10 s apart: 10.9 s on average with art** (11.37,
10.02, 11.22) **and 9.8 s in grey box** (9.90, 8.77, 10.63). Left alone on voyage one a Nibbler rests **16 to 24 s**
after each hull punch (the brain's numbers, not measured here). The reason: every lunge ends in the short rest (4 to
8 s), as the design fixes. No health was lost in those loops only because the check's punch never misses; a miss costs
a point. Cost if you want it otherwise: an angry return's rest would become the full rest (one line in
`Game/Nibbler.cs`), which makes throwing a Nibbler over worth doing again.

**And throwing it back each time it returns, with no hook, is still free.** Measured after the whole-branch review in
the same check (keys `reThrowHullPunches`, `reThrowHealthLost`, `reThrowGrabsAsked`, `reThrowGrabsGiven`,
`reThrowRound1S`, `reThrowRound2S`; commit `31b3507`), twice round, art and grey box, one run each: the host grabbed the
Nibbler, threw it over the port rail with the real throw, it swam back in its own time and lunged at the host, angry;
the host punched the lunge; after the dazed second, in the short rest, the host asked for it through the ordinary grab
request (so the host's own rule on what may be grabbed decided), and threw it again. Result in both looks: **0 hull
punches, 0 health lost, 2 of 2 grabs given, rounds of 33.6 s** (art 33.63 and 33.62 s; grey box 33.62 and 33.60 s).
The full runs on `799f08b` repeated it in both looks: 0 hull punches, 0 health lost, 2 of 2 grabs, rounds of 33.6 s
(art 33.62 and 33.60 s; grey box 33.58 and 33.60 s). The check's punch never missed. So over the two rounds measured,
the loop kept the Nibbler off the hull for one punch every 34 s or so, and nothing in the rules stops a player
repeating it (by reading; section 7). Whether that is price enough is yours to judge; the two smallest levers are in section 7.

**B. An ordinary growl looks like a wind-up in a still.** An angry growl shows two "!" side by side. An ordinary growl
(a lunge of its own accord, voyage four on) shows one "!", as the wind-up at the hull does, so in a still picture the
two differ only by the pupils (held low in a glare instead of rattling) and, on the model, the raised arms. The growl
has its own sound; the wind-up has the giggle. The builder of the lunge would not call it clearly distinct. Cost if
you want it otherwise: a second look for the growl (for example the doubled "!" always), a few lines in
`Game/Nibbler.cs`.

## 3. Decisions that changed something you approved, most important first

**C. Off the voyage, everyone is full, awake and at wobble 0, at once.** The design says only "full at the start of
every voyage" and "the level is 0 at every cast-off". As built, the moment the boat stops sailing (arrival, sinking,
Sail Again, a reset) every player is made full and awake and every wobble cleared. Without it a player knocked out a
few seconds before arrival would lie on the pay screen. Cost if wrong: the sway stops the moment the boat arrives.

**D. An angry Nibbler with nobody to lunge at takes the short rest first.** The design says "it goes to the hull
instead". As built it rests 4 to 8 s first, as every other spent anger does; going straight to the hull would punish a
crew that is already all in the water or out cold. Measured: the next walk came 5.90 s after it landed (both looks).
Cost if wrong: a crew all in the water gets 4 to 8 s more before its next punch than the design's words give.

**E. A hiccup lifts the drinker's view, not their body.** The design says a hiccup "hops them". A real hop would lose a
jump pressed in that moment, which the same design forbids ("it never blocks or delays a key"). Others see the drawn
sailor hop 0.04 m. Cost if wrong: the drinker's own body never leaves the deck; one function to change.

**F. A barrel in someone's hands cannot be drunk from.** The design names only a jammed one and one over the side. A
held one would let two players drink on the run with no walk to the bow. Cost if wrong: one crew member cannot hold
the barrel for another.

**G. The wobble's 30 s count starts when the level leaves 0, and a swig does not restart it.** So a second swig late
in the count buys almost no extra time at the higher level: in the check (its count shortened from 30 s to 3 s),
level 2 fell to 1 3.01 s after the first swig, about 2.1 s after the second. Cost if wrong: you may read "falls by 1 every 30 seconds" as restarting at
each swig; a one-line change in `Sim/WobbleRules.cs`.

**H. E on a hole counts only when E has something to do there.** The design's rule is "the thing nearest the middle of
the view wins, among a hole, a barrel and an out-cold sailor". All four holes always exist, so an intact hole nearer
the middle would have taken the aim from a sleeper or a barrel and done nothing. As built a hole is a candidate only
when it leaks, or holds a jam and your hands are empty. With no sleeper or barrel in view, E does exactly what it did.
Cost if wrong: an intact hole no longer hides a sleeper or a barrel; one test to drop.

**I. Not built: a wider sweep or a protected arm tip** (stage 1's note 26 offered them; the design does not ask).
Health now gives the sweep a cost everywhere except the crescent beyond it against the far rail, where the tip can
still be punched with no risk (stage 1's notes, section 2, G). Cost if wrong: that spot stays free.

## 4. What was measured

Each value is from an automated check on this PC, in a development build, one run in each look unless it says
otherwise. "Art" and "grey box" are the two looks every check runs in.

| What | The design's figure | Measured | Where |
|---|---|---|---|
| A hurt seen in the second window | | 0.147 s (art), 0.182 s (grey box), with 100 ms of staged lag | `health`, `hurtSeenAfterS` |
| The flash | red edges, half a second | peak strength 0.6, gone by 1 s | `health`, `flashOnLosingOne` |
| The slam; the sweep | 2; 1 | 5 to 3; then 3 to 2 | `health`, `slamTakesTwo`, `sweepTakesOne` |
| The pips after a hurt (second window) | | 4 pips 0.20 s after the host's hurt, both looks | `full-run`, `pipsFourAfterS` |
| Out cold | 10 s | 10.033 s, both looks | `out-cold`, `outColdLastsS` |
| Into the sea out cold | awake at once with 1 | the host woke it 0.011 s (art) / 0.014 s (grey box) after it saw it swim; the second window saw it 0.38 / 0.35 s after | `out-cold`, `intoTheSeaWakesWithOne` |
| Asleep when the boat arrives (no Sail Again) | awake | awake 0.017 s after sailing stopped (host) | `out-cold`, `awakeWhenTheBoatArrives` |
| Bringing round | 2 s | 2.03 s on the host; 2.18 s seen in the second window | `revive`, `hostReviveS`, `joinerReviveS` |
| A sleeper too far away | 2 m | not a target at 2.42 m, a target at 1.83 m | `revive`, `tooFarIsNotATarget` |
| A swig's heal | +2 | 2 to 4 at once on the host; seen 0.20 / 0.18 s later in the second window | `barrels`, `swigGivesTwo` |
| Swigs from a barrel | 4 | the fifth gave nothing and knocked hollow | `barrels`, `fourSwigsABarrel` |
| A swig beside a leaking hole | the barrel nearest the middle wins | barrel and hole 27 degrees apart from the eye: the swig went to the barrel | `barrels`, `swigBesideALeakingHole` |
| The wobble's fall (with its count shortened to 3 s for the check) | | 3.01 s and 3.02 s, both looks | `barrels`, `wobbleFallsS` |
| The view's roll at level 1 and 5 | 1 and 5 degrees | 1.000 and 5.000 (art); half on reduced (2.500); exactly 0 on off | `wobble`, `viewRollsWithTheLevel`, `reducedIsHalf`, `offLeavesMyViewAlone` |
| The crosshair while the view rolls | stays true | camera against look 0.000012 degrees (art, Task 6's run) at a 5 degree roll, with horizon lock 0 for the check. **In the final art run on `346a6c2` `crosshairStaysTrue` failed** on the eye moving 0.00000012 m; after a diagnosis the key allows 0.00001 m (section 10, ruling 50). In the full runs on `799f08b` it passed in both looks, the eye moving 0 | `wobble`, `crosshairStaysTrue` |
| How far the drawn view sits off the eye the game aims from, level 5 on full, 3 s (fix wave, commit `65365f3`) | | a distance, no direction: 0.030 m (art) and 0.051 m (grey box) in the fix wave's runs; 0.030 m in both looks in the full runs on `799f08b`. By arithmetic up to about 0.03 m above or below, plus up to 0.03 m more above in a hiccup. A measurement with no pass mark beyond 0 to 0.08 m, never broken | `wobble`, `crosshairCameraOffEyeM` |
| Walking sideways drift at level 5 (half walking input, 2 s) | | 0.35 m (art), 0.34 m (grey box); 0 at level 0; 0 standing still | `wobble`, `walkDriftsOffLine`, `standingStillDoesNotDrift` |
| Jumps pressed during hiccups | never lost | every jump rose 0.92 m or more | `wobble`, `keysAreNotDelayed` |
| Others' sway at level 5 | 10 degrees | 10.0 degrees; a sleeper 0 | `wobble`, `othersStillSeeTheSway`, `aSleeperDoesNotSway` |
| The lunge's speed while it runs | 3 m/s | 2.864 m/s, both looks (from 0.3 s after the start to the growl) | `lunge`, `lungeRunsAtThreeMps` |
| Where it stops; the growl | about 1 m; 1 s | 0.98 m; 1.017 s | `lunge`, `stopsAboutAMetreShort`, `growlLastsOneSecondS` |
| Outrun | gives up after 4 s | gave up at 4.017 s; the host hopping away came no nearer than 1.64 m | `lunge`, `outrunGivesUpS` |
| Running from a lunge: back at the hull after | "a few seconds at most" | 9.62 s from the lunge's start | `lunge`, `runFromALungeBackAtTheHullS` |
| Lunges of its own accord | none on 1 to 3; 1 in 3 from 5 | voyage three: 10 rests, 0 lunges; voyage five (one pinned seed): 3 rests, 1 lunge | `lunge` |
| Hooked back: into a lunge | at once | 0.90 s (art) / 0.91 s (grey box) after the hook | `bites`, `hookedBackComesBackAngry` |
| Swum back; popped out | 30 s; 20 s | 30.917 s; 20.017 s, both angry | `bites` |
| Held too long | bite at 4 s | broke free 4.018 s after the grab, 5 to 4 | `bites`, `struggleBitesTheHolder` |
| Pulled out by hand | bitten at once | 5 to 4 inside the pull; seen 0.33 / 0.35 s later in the second window | `bites`, `pulledOutBitesTheHandAtOnce` |
| Thrown over and hooked back, punched: gap between hull punches | 16 to 24 s left alone | about 10 s (section 2, A) | `bites`, `throwLoopNowCostsS` |
| Thrown over, swum back, the angry lunge punched, grabbed in the short rest and thrown again, twice round (fix wave) | "costs something" (goal 4) | 0 hull punches, 0 health lost, 2 of 2 grabs given, rounds 33.6 s, both looks (section 2, A) | `bites`, the `reThrow` keys |
| The full-length voyage two (300 s) alone, standing still, health and bites on | | see below | `arm-voyage` |
| How long each full run took | | see section 10 | |

**The full-length voyage two, as a check.** `arm-voyage` first sails a 40 s fast voyage one with the player standing
idle, then sails voyage two alone on the real 300 s clock with the
arm's plan on (seed 14: one visit at 68.44 s at the starboard stern), the Nibbler aboard as the game spawns it, the
player standing still at the far corner from the arm, and the check keeping the bilge dry. Stage 2 turned health and
bites on for it. With art (the run before the full runs): **standing there, the player was never hurt** (no hurt, no
out cold, health 5 at 265 s: measured). Why, by reading only (not measured): the spot is chosen far from the arm,
beyond its sweep by the arm's numbers, and the Nibbler was never thrown by the arm (`nibblerAndArmShareTheVoyage` 0,
measured) and nobody throws or jams it in that check, so it had no road back to the deck that makes it angry. So on
that spot the voyage looks as it did in stage 1. Its
existing values: the arm appeared at 68.44 s with 9 points; landings 4.02 to 29.22 s after; arrived at 300.02 s; paid
200, the same as stage 1. To make the voyage's health keys able to fail, the check itself then puts the player out
cold twice (at 266 s, and at 295 s so that it is still lying when the boat arrives): the first lie lasted 9.99 s; at
the second the boat arrived with the player lying, and on the pay screen the player was up, the view level and no
pips shown, 0.25 s after the pay screen came up. Since fix round 1 (commits `d342b92`, which did not compile, and `cee45d6`, which fixed a clash of names) the three health keys also need
both knock-outs to have put an awake player out cold, the first lie must last 9.5 to 10.6 s, and the player must still
have been lying when the boat arrived (first lie 10.00 s with art and 9.98 s in grey box on `cee45d6`). Grey box and the full runs:
section 10.

The sounds' lengths and recipes below are from the builders' reports, which built each one to a recipe; only that
each is built, and that some played once where expected, was checked. Nobody has heard them.

| Sound | When | Length | What it is made of |
|---|---|---|---|
| Thud | you go out cold, at your own head | 0.25 s | a low tone falling 75 to 45 Hz with a short burst of noise |
| Gulp | a swig, at the barrel | 0.3 s | two rising bubbles over a low wash |
| Hollow | an empty barrel | 0.25 s | a click and a 120 Hz body with two faster parts |
| Hiccup | the drinker's hiccup (not on "off") | 0.15 s | a tiny click, then a tone rising 450 to 1100 Hz |
| Growl | a Nibbler's growl | 1.0 s | from the Nibbler's own voice |
| Chomp | a bite that took a point | 0.15 s | |

All are made in code (`game/Assets/Shipfaced/Game/CodeSounds.cs`) and built when the scene starts, as stage 1's are;
no sound file was added and nothing was bought or downloaded. The chomp's and growl's recipes were not described in
the builder's report beyond their lengths.

## 5. What nobody has checked

- **A person playing any of it.** Nobody has. Whether health makes the voyage better, whether 5 points is right,
  whether out cold for 10 s alone on a leaking boat is fun or dull.
- **Any of the sounds**: the thud, gulp, hollow knock, hiccup, growl and chomp, and stage 1's nine. Only that each is
  built and, for some, played once where expected.
- **The keys themselves.** Every check calls the actions directly; no check presses E, F or a mouse button.
- **The controls hint on screen.** Its E line is now about 210 characters and was made to wrap and grow (Task 6). No
  automated picture can show it (it is drawn only while you can type, which a check never is).
- **Motion in any picture.** The lying view easing in, the sway, the hiccup hop, the lunge, the growl's shake: all
  measured or posed, never watched.
- **Whether the lying view reads.** Next to a wall or a barrel the view is mostly that object.
- **The second window's own view of its own wobble.** Every view key is the host's window.
- **More than two players**: two people bringing one sleeper round, one switching between two sleepers, a crew of four
  against the arm with health on.
- **Voyages three, four and five in the game's own run flow**, with health and bites on. Lunges of its own accord were
  checked only by giving the Nibbler crew a voyage number in the `lunge` check.
- **A player who moves on the full voyage.** `arm-voyage` stands still in one corner, where it took no hurt in any run
  (measured: 0 hurts); that the arm's sweep does not reach that corner is by reading only.
- **The player's own hook with bites on.** The `bites` check hooks with the host's quick road; a player's hook lands
  the Nibbler 1.2 m in front of the hooker, who is then likely the one it lunges at. (A real throw over the rail with
  bites on has now run, in the fix wave's throw-it-back loop; a second window throwing has not.)
- **Whether a barrel or a sleeper between a Nibbler and its target stops the straight-line lunge.** Nobody checked.
- **"Pushed out by a new jam"** (a jam into a hole that still holds a Nibbler): by reading only.
- **Sinking with a sleeper aboard.** Arrival is checked; sinking reaches the same reset, by reading.
- **The comfort setting saved and loaded** between runs of the game.
- **A rough sea, a real network, Steam, any PC but this one.** Paired checks are two windows on one PC with staged lag.
- **The settings panel with the "Leave the session" button** in it (photographed only out of a session).
- **That every commit builds on its own.** Two commits were made by trimming a finished file and never built alone
  (`5b90262` in Task 2, `b2e5e72` in Task 4); the commits after each were built and run. A third, `d342b92` (Task 9's
  fix round), does not build at all (a clash of names); `cee45d6` mends it and was built and run. History only.
- **Whether the build log would show compiler warnings at all.** It has no `warning CS` line; as on earlier branches,
  nobody has confirmed it would print one.
- **Whether the barrels are still where the checks expect** after a hull reset without Sail Again (a check found that a
  reset does not move props back; Sail Again does).

## 6. Every decision made on your behalf, with what it costs if wrong

### The controller's rulings

In the order they were made (from the controller's record).

1. **Stage 2 is on its own new branch**, `feature/hurt-and-barrels`, not on stage 1's: you chose "Keep as-is" for
   that branch an hour before. Cost: one more branch to merge in order; nothing is lost.
2. **The plan was not held for your review before the build**: your "start stage 2" was taken as the go-ahead, as the
   same words were on stage 1. Cost: you read the plan after the build; every choice in it is here, nothing is merged.
3. **The earlier rule "stage 2 waits until he has seen stage 1" was taken as ended by your "start stage 2".** Whether
   you played stage 1 is not known. Cost: stage 2 is built on stage 1's numbers you may want changed (the arm's 9
   points, punching the tip from the far rail); those are named values.
4. **Under the checks, nothing hurts and no Nibbler bites unless a check turns it on** (plan's ruling). The 50 older
   checks were written for players who cannot be hurt; with health on, the arm and Nibbler checks would lose their
   scripted player part way. With both off the game behaves as stage 1 did. A real launch has both on. Cost: an old
   check never meets health or bites; only the seven new checks and `arm-voyage` do.
5. **The hiccup lifts the view, not the body** (plan's ruling; section 3, E).
6. **An angry Nibbler with nobody to lunge at takes the short rest** (plan's ruling; section 3, D).
7. **Off the voyage everyone is full, awake and at wobble 0** (plan's ruling; section 3, C).
8. **A barrel in someone's hands cannot be drunk from** (plan's ruling; section 3, F).
9. **An out-cold player can look around** but not move or act ("watch the deck from where you lie"). Cost: none to play.
10. **No wider sweep or protected tip** (section 3, I).
11. **A unit test's point was moved** (Task 1): the plan named a point 2.19 m from the feet for a 2 m reach, the
    controller's arithmetic slip. Cost: none; a test point.
12. **The full-run key `fullAgainOnVoyageTwo` stays, though its named break cannot fail it**: the off-voyage reset
    (ruling 7) already fills everyone at the dock. Cost: one more key never shown failing (section 11).
13. **Breaks run several to a run were accepted** when each key failed under its own break and every side effect was
    explained. Cost: a key's failure could be owed to a neighbour's break; a reviewer checked each and found none.
14. **A second one-point hurt in `full-run`**, only for the three-pip picture. Cost: none.
15. **The out-cold check's grab key was made stricter than the plan's words** (as worded it could not fail). Cost: none.
16. **A builder's fix outside its brief was accepted** (Task 3): the out-cold drawing remembers which player went out
    cold, because the session forgets the window's own id before it says it has ended; without it a second window
    stayed out cold after the host stopped. Cost: none.
17. **Lying on its back, face up, with no fall animation, and looking allowed** stand as the stand-in. Cost: a sign
    and a small follow-up.
18. **The out-cold check gained a step where the boat arrives with a player lying** (key `awakeWhenTheBoatArrives`),
    because nothing else checked the road to arrival without Sail Again. Cost: one more step.
19. **A small list of the players this window has as out cold** was added (Task 4), so the aim, which runs every frame,
    does not allocate memory. Cost: one more public member.
20. **A hole is one of E's choices only when E has something to do there** (section 3, H).
21. **`awakeSailorNotATarget`'s break was recorded as a wider one** (candidates from every player, no out-cold test):
    the list of ruling 19 already leaves awake players out, so the plan's break could not fail it. Cost: none.
22. **`letGoEarlyDoesNotWake`'s first hold became 1.5 s** (the plan said 1 s): with 1 s the host's one-second silence
    rule ended the hold anyway, so the key tested nothing. Cost: none; a longer step.
23. **`neverAboveFive` and `hostRefusesASwimmersSwig` stay, with wider breaks recorded**: two older guards cover the
    same ground, so neither could fail under its named break. Cost: a single-guard regression would not show.
24. **"On deck" for a swig is the deck's outline under the swigger's last known position**, as for bringing round.
    Cost: a player hanging outside the wall cannot drink.
25. **The host's swig gap counts from the last allowed swig, an empty one included.** Cost: a knock on an empty barrel
    delays that player's next swig 0.6 s.
26. **`wobbleFallsS` is timed from the level leaving 0** (section 3, G). Cost: as there.
27. **Ending the session refills every window's barrels and forgets every wobble.** Cost: none seen.
28. **The barrels check puts the barrels back by hand after its reset** (a reset does not move props; Sail Again does).
    Cost: none in the game.
29. **The controls hint was fixed to be as tall as its words need** (its own commit in Task 6): at 1280 pixels wide the
    bucket line was being lost. Cost: the box grows over the top of the view while the mouse is free.
30. **`standingStillDoesNotDrift`'s break was recorded as a wider one** (drift at walking speed with no input): under
    the plan's break the drift is zero times zero. What the controller's record gives as the reason: "my plan named a
    break that could not fail". Cost: none to play; the key was never shown failing under the break the plan named.
31. **`crosshairStaysTrue` runs with horizon lock 0 for its 3 s**: with lock on, the look follows the sea's 1.5 degree
    roll every frame, nothing to do with the wobble. Cost: the key does not show the crosshair true with the horizon
    lock most players use (100%).
32. **The drift walk uses half input and the jumps span 4.8 s** (the plan said full walk and 6 s): the deck is 6 m, and
    two jumps are timed into a hiccup so a real hop would be caught. Cost: none seen.
33. **With the wobble setting off, the drinker hears no hiccup either.** Cost: a player with it off gets no sound cue
    that they are wobbly; others still see them sway and hop.
34. **One event added** (a wobble change), as the brief allowed. Cost: none.
35. **The other players' sailor model is skewed slightly at peak sway** (about 9.5 degrees on the head and hat brim,
    judged from one front-on picture), not fixed: the fix means moving the model under a new pivot and touching the
    lying code and tavern checks. Cost: a slightly skewed crewmate at level 5. Grey box has no skew.
36. **The sailor's tilt is now measured on the drawn up axis** (so a swaying model reads its true lean); the out-cold
    check was re-run and passed. Cost: a changed measuring stick under Task 3's keys.
37. **`lungeRunsAtThreeMps` is measured while the Nibbler runs** (from 0.3 s after the start to the growl), not over
    "the second second": on this deck the lunge is over by 1.27 s, so the plan's window could never read 3 m/s. Cost:
    the key no longer covers the first 0.3 s of the run, so a sluggish start would not show.
38. **The second window's half of `targetOverboardEndsTheLunge` has a wider break recorded** (a parting bite when the
    target is lost): the swimmer is behind the wall, so the plan's break could not hurt it. Cost: none beyond the record.
39. **Outrun's "never within 2 m" was not met** (nearest 1.64 to 1.73 m with hops 0.4 s apart); it stands, since it
    never came within the 1 m stop, never growled and gave up at 4 s. Cost: outrunning is shown only for a player who
    keeps about 1.7 m clear.
40. **`grabEndsAnOrdinaryLunge` has no break** (the plan named none; it rides the existing grab). Cost: never shown able
    to fail.
41. **Accepted beyond the brief (Task 7)**: a lunge needs the boat under way; the anger lives only in the run and the
    growl; the health keeper is built before the Nibbler crew. Cost: one line each.
42. **The throw loop's measurement stands with no rule change** (section 2, A).
43. **"Thrown over" and "hooked back" in the `bites` check use the host's quick roads**, not a player's throw and hook.
    Cost: as in section 5.
44. **The angry return does not hop out of the hole** (the old hop stays with biting off or at the dock). Cost: looks.
45. **The bite counters count even when the hurt takes nothing** (in the safe seconds after waking). Cost: what the
    counters mean in a check.
46. **Five keys of `bites` with no break in the plan were each seen failing only as a side effect of another key's
    break.** Cost: none beyond the record (section 11).
47. **(Task 9) The full voyage's pay is compared with 200**, the pay of every stage 1 run of that check and of a run of
    it on this branch before it changed, with art. Cost: if a later change moves the pay for another reason, the key
    `healthNeverEndsTheVoyage` fails and has to be read.
48. **(Task 9) The full voyage's check puts the player out cold itself, twice** (at 266 s and 295 s), because standing
    in its corner the player is never hurt, so no health key could otherwise fail. Its measurement of the voyage as a
    person would meet it is taken before that, at 265 s. Cost: the full voyage does not show health lost to the arm or to
    a bite inside the game's own run flow; that rests on the `health`, `lunge` and `bites` checks.
49. **(Task 9) The pictures keep the names the earlier tasks gave them** (`<name>-art.png`, `<name>-greybox.png`), not
    the plan's `art-<name>` form. Cost: none; a naming difference from stage 1's folder.
50. **(Task 9, after a diagnosis) The crosshair check allows the standing eye to move up to 0.00001 m.** The `wobble`
    check's `crosshairStaysTrue` failed with art; logging showed the standing body's resting height changing by a few
    float steps (section 10). The controller ruled that the failure be diagnosed before anything changed, and that the key
    take a tolerance "only if nothing in the game moves a standing player". That condition was not met to the letter:
    the diagnosis found that the player's own controller does move the standing body, by about 0.00000006 m, in each
    frame's press into the deck. The controller then ruled again that the tolerance stands, in its words: "the only
    thing found moving the standing body is its own controller's resting contact, by 6e-8 m, which the wobble does not
    cause and the key was never about". The look must still be exactly still and the aim on the bung every frame; the
    key that said "exactly still" was renamed `crosshairLookStillAndEyeWithinRounding`, and its eye half was shown
    failing under a break that lifts the body 0.0001 m (section 11). Cost, as the controller's record gives it: "a real
    drift of the eye under 0.00001 m in 3 s would pass, and whatever makes the start-up order change the resting height
    (first seen at 1546dcf) is unexplained".

Added in Task 9's fix round, so that every ruling in the controller's record is here:

51. **Where the "may this be grabbed" rule lives (Tasks 3 and 7).** Task 3 moved the rule the host uses before it gives
    anyone a prop (`PropSync.GrabAllowed`) out of the Nibbler set-up into `Game/Boot.cs`, in one place, once the Nibbler
    crew and the health keeper both exist; Task 7 extended it there (not while angry). Cost if wrong: none to play; one
    place to read instead of two.
52. **(Replaced by 18)** First, `awakeWhenTheVoyageEnds` was to stay as built although its named break could not fail it,
    because a hull reset already resets everyone (through the reset's own event), and Task 9 was to add a key for a
    player put out cold a few seconds before arrival. Cost, as the record gives it: "a few lines more in the arm-voyage
    row". Ruling 18 replaced it: the out-cold check itself gained that step (and `arm-voyage` kept
    `awakeAtThePayScreen`).
53. **(Task 9) Health and bites are on for the whole full-voyage check, voyage one included** ("on for the row"). Cost if
    wrong: none seen; nothing was hurt on voyage one.
54. **(Task 9) `awakeAtThePayScreen` allows the pay screen's first game second** for the player to be up, the view level
    and no pips (the view eases upright at four times a second; measured 0.25 s in both looks). Cost if wrong: a pay
    screen drawn for a quarter of a second over a view still rising passes.
55. **(Task 9) In `full-run` the second window reads the barrels 0.6 s after `fullAgainOnVoyageTwo`** rather than
    waiting until they read 4, because that window refilled its own copy when it left in voyage one, so a wait would
    pass on its memory. Cost if wrong: a message slower than 0.6 s would read the window's memory (under the break it
    read 3, so the message had arrived in that run).
56. **(Task 9) The design you approved gained marked sentences and a status line**, as crate salvage's design did: six
    marked "[Stage 2 ruling]" in sections 5.3 and 5.4 in the first pass, and a seventh in 5.7 (E on a hole only when E has
    something to do there) added in the fix round, so every section this build changed now says so (an eighth, on the
    drawn crosshair, came in the fix wave after the whole-branch review: ruling 65). Cost if wrong: the
    design you approved now carries agent decisions, each marked.
57. **(Task 9) Five small corrections the reviewer found were made in the fix round, not left for later**: a misquoted
    0.000005 degrees (it was 0.000007), the measurements table not saying `crosshairStaysTrue` failed in the final art
    run, the claim in the introduction that every changed section of the design is marked (it was not, until ruling
    56's seventh sentence), the stage 1 line in `CLAUDE.md` still saying stage 2 was not started, and "the sweeps did not
    reach that corner" stated as measured (it is a reading). They are statements without evidence in documents you read.
    Cost if wrong: a slightly larger fix round.

Added after the whole-branch review (the controller's record from Task 9's fix rounds on, and the final review):

58. **(Task 9) The crosshair key's eye tolerance (0.00001 m, the look still exact; commit `8dd499a`) stands** (the same
    decision as ruling 50, as the record gives it a second time): the only thing found moving the standing body is its
    own controller's resting contact, by 0.00000006 m, which the wobble does not cause; under Task 6's break the key still
    fails (look moved 4.82 degrees). Cost: a real drift of the eye under 0.00001 m in 3 s would pass, and whatever makes
    the start-up order change the resting height (first seen at `1546dcf`) is unexplained.
59. **(Task 9) `d342b92`, which does not compile, stays in the history and `cee45d6` mends it** as a new commit: never
    amend, and no history is rewritten on your branch without your word. Cost: a bisect that lands on `d342b92` cannot
    build, and one concern is spread over two commits.
60. **(Task 9) The design's 5.7 gained a seventh "[Stage 2 ruling]" sentence** (E on a hole), so the claim that every
    changed section is marked is true. Cost: as for the other six, the approved design carries a marked agent decision.
61. **(Task 9) The eye half of the crosshair key's tolerance had to be shown failing** (a break that moves the standing
    body more than 0.00001 m in the 3 s), in fix round 2: under Task 6's break only the look had failed. Done (section
    11). Cost: one more build and run.
62. **(Task 9) The second re-review's document faults were corrected in fix round 2, not left for later** (seven
    statements in `CLAUDE.md` and these notes without evidence behind them). Cost: a slightly larger round.
63. **(Final) The reviewer's first Important finding (the throw-it-back loop) is answered with a measurement and
    corrected notes, not a change to the rules**: the plan forbids changing grab or the Nibbler's rests in stage 2, the
    code matches the design's words, and whether a free punch is price enough is your call. The `bites` check gained the
    real loop (section 2, A). Cost, as the record gives it: stage 2 goes to your play with a way to keep a Nibbler off
    the hull for good at one punch every 35 s or so, so the design's goal that throwing costs something is not met until
    you decide. Measured since: one punch every 33.6 s, no hull punch, no health lost (section 2, A).
64. **(Final) Ruling 42's cost is restated**: it covered only the hooked-straight-back loop. Its true cost, as the record
    gives it: "the un-hooked throw loop still buys unlimited quiet for a free punch each cycle (to be measured in the fix
    wave)". Measured in the fix wave: 0 hull punches and 0 health lost over two rounds of 33.6 s, both looks.
65. **(Final) The drawn crosshair is not exactly where the game aims**: the camera is lifted by the bob and the hiccup
    while the eye that aims does not move. The notes stop saying "exactly" (section 1) and the `wobble` check reports
    the largest camera-to-eye distance as a measurement; the bob stands, as the design has the view bob and the eye
    untouched. The design's sentence "The crosshair goes on pointing at exactly what a punch, a throw or a grab will
    take" gained an eighth "[Stage 2 ruling]" sentence saying the same. Cost, as the record gives it: "at wobble 5 the
    crosshair sits up to about 6 cm off the line the game uses (about 2 degrees at 1.8 m), which could miss a small
    target at the edge of a cone". Measured, as a distance with no direction, in 3 s at level 5: 0.030 m in both looks
    in the full runs on `799f08b`, 0.051 m in one earlier grey-box run. The bob puts the view below the aim as often as
    above; only the hiccup always lifts it (by reading the code).
66. **(Final) A free barrel within 2 m and 30 degrees takes E before the hook**, so hooking a floater over a barrel
    swigs instead; it stands as the plan has it ("Try these first", 14). Cost: a wasted swig (one of twelve) and a point
    of wobble when a player meant to hook.
67. **(Final) A sleeper within 2 m and 30 degrees takes E from a bucket**, so scooping and tipping are blocked while
    looking that way (the plan's rule); it stands ("Try these first", 15). Cost: on a sinking boat the bailer beside a
    sleeper must look away or spend 2 s bringing them round.
68. **(Final) Two words in these notes that characterised the drink were reworded**: the drink has no name and the age
    rating is open. Cost: none.
69. **(Final) `lungeRunsAtThreeMps`'s break was re-run once on its current measure, with art** (smaller fault 39).
    Result: under Task 7's recorded break (the lunge speed `NibblerBrain.LungeSpeed` 1.6 instead of 3) the key read
    1.477 m/s and failed (range 2.5 to 3.3); no other key of `lunge` failed. Restored and rebuilt (`OK: build`). Cost:
    one build and run.
70. **(Final) The hazard that a check run after a failed build tests the previous game (smaller fault 54) is not fixed in
    `tools/unity.ps1` on this branch**: before each full run the build line is read on the exact commit and recorded,
    and a change to the tool is put to you. Cost: the hazard stays for later work.
71. **(Final) Two wordings in `CLAUDE.md` and these notes (smaller faults 57 and 58) were corrected in the fix wave.**
    Cost: none.
72. **(Final) Not judged: whether a free punch is an acceptable price for an angry return.** Your design call, put to
    you with the measurement. Cost: as ruling 63.
73. **(Final) Not judged: whether the wobble's count should restart on a swig**; it stands as ruling 26. Cost: the
    wobble falls a little sooner after a second swig than a restart would give.
74. **(Final) Not judged: the age rating of a drink that heals**: already an open decision for you before the store
    page; nothing built depends on it. Cost: none on this branch.
75. **(Final) Not judged: how it looks and sounds.** The controller saw each picture as it landed; nobody has heard a
    sound. Cost: a sound or a look you dislike is found only when you play.
76. **(Final) Not judged: why the resting height changes from `1546dcf` on**: unexplained, as ruling 58 says. Cost: as
    there.
77. **(Final) Not judged by the reviewer: claims about the history**, checked by the controller with git (42 commits at
    the review, `d342b92` does not compile and `cee45d6` mends it, `AGENTS.md` untracked); "one concern per commit" was
    each task reviewer's check. Cost: a commit that mixes concerns stays in the history.
78. **(Final) Not judged: more than two players, a real network, Steam, frame times, stage 1's open decisions**: outside
    this branch's checks; listed as not verified. Cost: faults that only show with three or four players or over the
    internet are found in the playtest.
79. **(Final) Not judged: whether a barrel or a sleeper between a Nibbler and its target blocks the straight-line
    lunge**: not checked by anyone; in "Try these first" (16) and section 5. Cost: standing behind a barrel may be a way
    never to be bitten.
80. **(Final) Not judged by the final reviewer: the scenario bodies it did not read whole**; each was read by its task's
    reviewer. Cost: a weak key in those files that only a second reader would catch stays.
81. **(Final) The fix wave's five decisions stand**: the loop's number keys carry wide ranges and `reThrowGrabsGiven`
    reads 0 without failing under its break (the round keys fail instead); the first grab waits for the Nibbler to walk;
    the second player is placed so the thrower is the one it lunges at; the design gained an eighth marked sentence
    because its "exactly" was untrue as built; the `bites` time limit is 420 s (was 300). Each is the smallest honest way
    to do what the fix wave asked. Cost: the loop is shown only with the thrower nearest; the approved design carries one
    more marked agent sentence; a hung `bites` check takes 2 minutes longer to stop.
82. **(Final) Three wordings stronger than their evidence were corrected in the one documents commit that records the
    full run**, with no code touched after the full run began: "above the line" for the drawn crosshair (the bob goes
    below as often as above; only the hiccup always lifts), "keeps a Nibbler off the hull for good" (two rounds were
    measured), and `CLAUDE.md` naming only the time limit for commit `31b3507`. Cost: that commit is checked by the
    controller against the logs and the record, not by an independent reviewer.
83. **(Final) The `fixes` check is not changed on this branch, and the full run is recorded as it ran, 56 of 57 with
    art** (section 10): an old check that fails is a finding to report, not to patch; there is no second fix wave; and a
    change to the check would want the whole suite again. The diagnosis's fix (the second player takes the other tape
    roll, or turns before it walks) goes to you as its own piece of work. Cost: the branch is handed over without every
    check passing with art, and a full run with art will fail on this check about one time in fourteen until it is mended.
84. **(Final) The `fixes` failure rate at the branch's base (`fbabc60`) was not measured**: at about 7% a fair comparison
    wants some sixty runs (about an hour) and would still be weaker evidence than the logged mechanism, which no code on
    this branch touches (by reading). Cost: if the branch does make the check fail more often by some road the reading
    missed, nobody finds out here.

### The plan's choices (what the design left to the builder)

1. The lying view: eye 0.35 m above the deck, rolled 80 degrees, easing over a quarter second.
2. Bringing round: a hold with no word for 1 s has been let go.
3. The cone for a barrel and a sleeper is the holes' 30 degrees; the host accepts a swig or a bring-round from 3 m.
4. The swig gap: 0.8 s in your window, 0.6 s on the host (slack for lag, as the punch has).
5. Every wobble strength in the table of section 1, and the hiccup period of 24/level seconds.
6. The wobble's count starts when the level leaves 0 (section 3, G).
7. Others see a hiccup as a 0.04 m hop.

### The builders' own decisions

Each was recorded in a builder's report; none was ruled on by the controller unless it says so.

- **The rules (Task 1).** Waking is when the count reaches 0 or below; "hurtable" means awake and past the safe
  seconds; the nearest player is found by squared distance (same order).
- **Health (Task 2).** The flash is a dark red at 0.6 strength, 6% of the shorter screen side. Leaving the voyage also
  ends a running safe time, so nobody carries it into the next voyage. A player who leaves is forgotten in every
  window. The pips row is laid out as 18-pixel squares with 6-pixel gaps under an 84-pixel label. The pips reading
  (`PipsShown`) lags the drawing by one frame. At every cast-off the host sends one health message per player even with
  health off (traffic stage 1 did not have).
- **Out cold (Task 3).** Each commit builds on its own (the order was changed). The lie is instant (no fall); the
  view eases. The countdown can read "Waking in 0" for one network moment. No crosshair while out cold; the controls
  hint still shows with the mouse free. The grey hat is hidden while lying. When the host itself goes out cold its own
  window lets go of what it held at once. In the check, the knock that carries a sleeper over the rail was found by
  trying, not computed; at another frame rate it might not clear the rail.
- **E and bringing round (Task 4).** A let-go ends a hold only for the same sleeper (a late let-go cannot cancel a new
  hold). The host does not check where the sleeper lies (a sleeper in the sea wakes anyway). The sleeper's aim point
  (0.3 m above the feet) and the body's centre height (0.85 m) are numbers in `Game/Carry.cs`, not `Sim/`. The check
  retries placing the second player after a reset, because once its teleport was pushed 0.48 m by something nobody
  identified.
- **The barrels (Task 5).** The host measures from the barrel's centre (0.3 m up) to the swigger's feet: about 2 cm of
  reach. The check slows the wobble's fall to 600 s for its early steps. Two swig requests at one moment go through the
  same request call, not two aimed presses.
- **The wobble (Task 6).** In grey box the leaning sailor is a stand-in capsule under a pivot at the feet (the real body
  cannot be turned). The comfort setting is saved as `shipfaced.wobble` (0 full, 1 reduced, 2 off). The hiccup sound
  is not played when the setting is off, and the hiccup count restarts unseen.
- **The lunge (Task 7).** A dazed Nibbler can be started on a lunge (only a check can reach that today). The growl's
  look: the wind-up's shake and squash, pupils held low, the model's arms raised and trembling. While angry the two
  "!" are turned square to the camera. The growl plays through the Nibbler's own voice at 0.6 (the giggle is 0.35),
  the chomp at 0.8. The chomp plays in each window when a growl ends in a bite and that window has seen the target's
  health fall, which relies on the health message arriving before the Nibbler's state message (both on the ordered
  channel; read by the controller in the code).
- **What brings a bite on (Task 8).** The pull-out bite does not test that the Nibbler lies free (it always does just
  after the pull). The struggle bite is gated on biting being on and the boat under way. In the check the barrel pull
  runs while the Nibbler is in the sea, to keep the row short.

## 7. Ways a player can still make a threat harmless

From reading, arithmetic and the checks; nobody has tried any of these by hand, and none has been run as a loop except
where it says so (the two throw loops). The first-play notes (`2026-11-28-first-play-tuning-rulings.md`) recorded six ways to keep a Nibbler
quiet; stage 1's notes added two. Re-read now that bites exist:

| Way | After stage 1 | Now | How we know |
|---|---|---|---|
| Throw it back the moment it returns | a grab and a throw about every 31 s | **It comes back angry** and lunges; a punch ends the lunge, then a dazed second, then the short rest, **in which it can be grabbed** (neither dazed nor angry) and thrown again. Measured twice round, each look: 0 hull punches, 0 health lost, both grabs asked for in the short rest given, a round (throw to throw) of 33.6 s (the same again in both full runs on `799f08b`). So over the two rounds measured this loop kept it off the hull for one punch a round, and nothing in the rules stops a player repeating it (by reading). (The earlier loop, `throwLoopNowCostsS`, was a different one: thrown, hooked straight back, punched, then left alone; there the hull punches came about 10 s apart, section 2, A) | `bites`, the `reThrow` measurements (fix wave, commit `31b3507`): art and grey box, one run each |
| The jam loop | a grab and a Use every 20 s, the hole plugged about 95% of the time | **It pops out angry** and lunges; pulling it out by hand to re-jam it bites at once (1 point). Each loop now costs a punch or a bite | single events measured (`poppedOutComesBackAngry` 20.02 s, `pulledOutBitesTheHandAtOnce`); the loop by reading |
| The shove off its spot during the wind-up | the short rest (stage 1) | unchanged; no bite | by reading |
| Grab at every wind-up and let go | about every 7 s | unchanged; no bite if let go within 4 s | by reading |
| Grab and drop on a rhythm of 5 s or less | no reaction needed | unchanged; under 4 s in the hands there is no bite | by reading |
| Hold it and re-grab after each dazed second | both hands, for good | **Bitten every 4 s held** (1 point each time it struggles free). With 12 swigs a voyage for the boat (+2 each, 24 points by arithmetic), a crew could hold one for some time, but not for free | single bite measured (`struggleBitesTheHolder` 4.02 s); the loop by arithmetic |
| A punch at least every 5 s (stage 1) | keeps it from ever walking | **unchanged and still free.** A punch on a lunging or growling Nibbler ends the lunge with no bite, and a punch on a walking or winding-up one starts the dazed second and the short rest | by reading; stage 1's arithmetic |
| Re-punching a dazed Nibbler every 0.7 s (stage 1) | holds it | unchanged | by reading |

So the design's goal that throwing a Nibbler costs something (its section 2, goal 4) **is not met**: the throw-it-back
loop, measured as a player would run it, kept a Nibbler off the hull for one punch a round of about 34 s, with no
health lost (measured over two rounds in each look, and again in both full runs, with a punch that never missed; a
missed punch would cost a bite), and nothing in the rules stops a player repeating it (by reading).
The jam loop costs a punch or a bite each time (by reading). The punch every 5 s, the shove and the short grab are
still free. The punch is the easiest. The smallest levers on the throw loop are yours to choose; the final reviewer
named two, and neither is decided or built: (1) an angry return ends in the full rest instead of the short rest, or
(2) no grab during the rest that follows an angry return. Nothing about grab, the rests or the lunge was changed.

**Getting rid of the arm.** Unchanged from stage 1 in points and times. What changed: standing in the sweep now costs
1 point each sweep and the slam 2, so stage 1's lone puncher, thrown by the first sweep at 9 s, now also loses a point
(by reading). The crescent against the far rail, where the tip can be punched outside the sweep, is still free
(section 3, I).

**Running from a lunge** keeps the Nibbler off the hull about 9.6 s from the lunge's start (measured once each look);
the design said "a few seconds at most".

## 8. What a second window may see differently

- **A joiner's grab at an angry Nibbler shows in its own hands for a moment** until the host refuses it (as the dazed
  second already does). By reading.
- **The chomp in a second window depends on message order** (the health message arriving before the Nibbler's). Both
  are on the ordered channel; read in the code, and heard once in the check (`joinerChompsHeard` 1).
- **The host judges a bring-round and a swig by where it last heard each player was.** By reading.
- **The countdown can read "Waking in 0" for one network moment** before the host's wake arrives.
- **Others see the sway whatever their own wobble setting**; it is the drinker's setting that matters, and only for the
  drinker's own view.
- **The drinker's hiccup and the hop others see run on separate clocks**, and others hear no sound with the hop.
- **The drinker's own view keeps rolling, bobbing and hiccuping (with the sound) while out cold**; others see a still
  sleeper.
- **A joiner's view of the swum-back, popped, hit and squeeze returns** was not checked; only the hooked-back lunge.
- Stage 1's list (its section 7) still holds.

## 9. Smaller faults left

Every finding the reviews judged minor and left, by task, in the controller's words made plainer. None changes what a
player can do in a way a reviewer judged serious.

**The rules (Task 1)**
1. The function that picks what is nearest the middle of the view has no guard for a point at the eye or a zero look;
   every caller filters first.
2. One unit test puts the well-aimed point first, so "always the first" would pass it (another test catches that).
3. The plan's own tuning numbers (the swig gaps, the hiccup jolt, the bring-round silence, voyage four for lunges) are
   checked by no unit test.
4. No test pins whether a wobble fall keeps the overshoot (at most one physics step per fall).
5. The new health and wobble tests are several lines each, not one test per line as the house style asks.

**Health (Task 2)**
6. At every cast-off and reset the host sends one health message per player even with health off (traffic stage 1 did
   not have; no check moved).
7. The host's half of `aHurtTakesOne` cannot fail under its break (the second window's half carries it).
8. Two small additions sit outside the brief's lists (a pip-drawing call and one field). Small, justified.
9. If there is no network keeper of the sea state, the health keeper silently skips listening for resets, and never
   stops listening.
10. The pips reading lags the drawing by one frame; no check shows the panel at 0 pips.

**Out cold (Task 3)**
11. The host's refusal of a hook from an out-cold player, and the window's own refusal to hook or stow the harpoon,
    have no key.
12. `intoTheSeaWakesWithOne` depends on a knock that clears the rail by trial; it may not at another frame rate.
13. The countdown can read "Waking in 0" for one network moment.
14. The countdown's text is rebuilt once a second (acceptable).

**E and bringing round (Task 4)**
15. A let-go held back by packet loss can let a fresh press inherit the old hold's start (the same pattern as the fixes
    already have).
16. A reviver who goes out cold or overboard more than a second into a hold and then stops sending still completes it.
17. The `revive` check retries placing a player after a reset because a teleport was once pushed 0.48 m by something
    nobody identified; other checks that teleport straight after a reset could flake the same way.
18. 0.85 m (the body's centre above the feet) is copied into `Carry.cs`, and the check copies 0.85 and 0.3 again.
19. Task 4's report described the revive picture's sailor the wrong way round (its head is toward the camera).
20. The aim runs up to three times a frame (no memory allocated).

**The barrels (Task 5)**
21. `neverAboveFive` cannot catch an uncapped heal (two other clamps hide it; a unit test covers the cap).
22. `hostRefusesASwimmersSwig` has never failed under a break of the swimming test alone.
23. `swigGapS` cannot catch a broken gap in the swigger's own window alone (the host's gap refuses it anyway).
24. The host's half of `lastSwigGoesToOne` does not need the other request to get the empty answer; only one order of
    arrival is run.
25. The swig prompt shows at the dock and after arriving or sinking, where the host refuses the press.
26. Level 2 drops to 1 about 30 s after the first swig, not 30 s after reaching 2 (section 3, G).
27. In one check step a hole and a barrel are 27 degrees apart against a 30 degree cone; one grey-box run flaked on a
    set-up check before it was loosened.

**The wobble (Task 6)**
28. `othersStillSeeTheSway` and `aSleeperDoesNotSway` read the computed sway, not what is drawn; only the two pictures
    show the lean is drawn.
29. No key covers the view's bob or the hiccup's lift.
30. The art sailor is skewed about 9.5 degrees at peak sway (ruling 35).
31. The drinker's own view keeps rolling and hiccuping while out cold.
32. The drinker's hiccup and the hop others see run on separate clocks; others hear no sound.
33. The out-cold, looks and controller-gap checks were not run in grey box after the sway changed (the full runs in
    section 10 cover it).
34. The taller controls hint may overlap other text at the top of the screen; never seen.
35. The 0.04 m hop is in `Game/Sailors.cs`, not `Sim/`.

**The lunge (Task 7)**
36. A chomp can sound with no bite if the voyage stops mid-growl after the target lost health to something else during
    that growl.
37. A joiner's grab at an angry Nibbler shows its predicted hold until the host refuses (section 8).
38. A lunge can be started on a Nibbler still in its dazed second (only a check can reach it today).
39. `lungeRunsAtThreeMps`'s break was not re-run after its measure was changed (the same measure read 1.48 under it).
    Re-run in the fix wave (ruling 69).
40. `stopsAboutAMetreShort` fails under its break only as "never growled", not as a distance out of range.
41. The camera is looked up each frame while a Nibbler is angry (cheap; Unity caches it).

**What brings a bite on (Task 8)**
42. `withBitingOffAsBefore` runs only the hook-back and the hold; the jam's and the pull-out's biting tests are guarded
    by reading and by the older checks.
43. `aCratePulledOutBitesNobody` guards a mistake the code cannot make today; its break was an invented one.
44. The "does not lunge at the sleeper" half of `aBiteCanPutYouOutCold` cannot fail on voyage one (the `lunge` check's
    `noLungeAtASwimmerOrASleeper` is the real check).
45. The host halves of two pull-out keys depend on the check's own listener.
46. For one physics step after a hit knocks a jam loose or a hook lands, the Nibbler is neither dazed nor angry, so the
    host's own player could grab it and skip the angry return.
47. The bite counters count when the hurt takes nothing (ruling 45).
48. Task 8's breaks were run with art only; "pushed out by a new jam" is by reading; the second window's view of four
    of the angry returns is not checked.

**Added in Task 9's fix round** (one missed from Task 3, and Task 9's own):
49. (Task 3) Its 15 regression checks were run with art only, not in grey box, though the sailors, the camera and the
    panel draw differently there (the full runs in section 10 covered both looks on `346a6c2`).
50. (Task 9) `arm-voyage` does not put health and bites back off on its two early exits, or when a check is stopped on a
    time limit. Harmless today: each check runs in its own game process.
51. (Task 9) The second window's half of `barrelsFullOnVoyageTwo` cannot tell a lost cast-off barrels message from one
    that arrived, because it already remembers 4 (ruling 55).
52. (Task 9) The barrels check mixes the named number for swigs a barrel with a written 4.
53. (Task 9) The swig on voyage one of `full-run` leaves the host at wobble 1 for the rest of that voyage (a 1 degree
    roll, drift while walking); nothing failed, and no picture was rechecked.

**Added after the whole-branch review** (Task 9's later ones and the final review's):
54. (Task 9) A check run after a failed build runs the previous game with nothing to say so (two of Task 9's runs did,
    caught by a break that passed). Each build's verdict line was read before every run in Task 9 and in the fix wave
    only (ruling 70).
55. (Task 9) The full-run values quoted in section 10 come from console logs in a session's scratch folder, which will
    not last; Task 9's report quotes the lines.
56. (Task 9) The full voyage check's knock-out reports true if the player goes out cold inside its 2 s for any reason
    (a bite, say), not only from the check's own hurt; unlikely there (the Nibbler is idle and never angry).
57. (Task 9) **Corrected in the fix wave:** `CLAUDE.md` said `wobble` ran "art and grey box, with breaks" as if the
    breaks ran in both looks; they ran with art only.
58. (Task 9) **Corrected in the fix wave:** "at the head it failed in 2 of 9 runs" (`CLAUDE.md` and section 10) left out
    that both art attempts at `wobble` on `346a6c2` also failed.
59. (Task 9) The break for the eye half of the crosshair tolerance was run once, with art only.
60. (Final) The health keeper sends nothing to a player who joins; right today only because joins are refused away from
    the dock, where everything is reset; no comment says so.
61. (Final) The health keeper's handlers for the session ending and the hull reset are never removed
    (`CrewVitals.cs:94-96`).
62. (Final) The body's centre height (0.85 m) in `Carry.cs` repeats the one in `PlayerSync`; the 0.04 m hop sits outside
    `Sim/`.
63. (Final) The comment at `RunScenarios.ArmVoyage.cs:20` still calls the check "the first voyage a person will play".
64. (Final) `crosshairCameraOffEyeM` is a distance with no direction, and whether a hiccup fell inside either 3 s window
    was not recorded, so its values do not say which way the view was off the aim.
65. (Final) **Answered by the full run:** whether 420 s is enough for `bites` with art had not been timed by the fix
    wave. In the full runs on `799f08b` it took 252 s with art and 251 s in grey box.
66. (Final) A carried thing whipped round fast throws loose things across the deck or into the sea (the held prop is
    moved at up to 14 m/s and is not slowed by what it hits); older than this branch; whether a player should be able to
    do that is a design call nobody has made ("Try these first", 17).
67. (Final) The `fixes` check's Nibbler has an unpinned seed (it does nothing at the dock, so no result depends on it
    today).

## 10. The final run

**Which commit it covers.** There were two full runs of all 57 rows in both looks: on `346a6c2` (Task 9) and, last, on
`799f08b`, the final code (no code or tool changed after it; only documents). Between them came C# under
`game/Assets/Shipfaced/Game/`, all scenario code or one comment, not game rules: `8dd499a` (the crosshair key's eye
tolerance, `wobble`), `d342b92` and `cee45d6` (the knock-out flags in `arm-voyage`; `d342b92` does not build), and in
the fix wave after the whole-branch review `65365f3` (the `wobble` row reports how far the camera sits off the eye),
`31b3507` (the `bites` row gains the throw-it-back loop, and its time limit in `tools/unity.ps1` goes from 300 s to
420 s) and `eaee45d` (a `TODO(joel)` comment above `Copy.BarrelEmpty`).

**On `799f08b`, the final code**, run by the controller on this PC (logs `full-799f08b-*.txt` in
`.superpowers/sdd/2026-11-30-hurt-and-the-barrels/`; the build line was read before the runs started):
- EditMode tests: `passed=176 failed=0 total=176`. Build: `OK: build`.
- `all -Greybox`: `ALL DONE: passed=57 failed=0 total=57`; the rows' own times add up to 3309 s (55.2 min).
- `all` with art: `ALL DONE: passed=56 failed=1 total=57`; rows' own times 3338 s (55.6 min). **Not every check passed
  with art.** The one failure is `pair fixes`: `hostGrabbedPaste = false`, and with it `pasteSeconds` (null),
  `pasteSpentOneUse` and `allSitesFixed` false; every other key in that row passed. It is an old check that this branch
  does not change (by reading; below). In grey box the same row passed (`hostGrabbedPaste = true`).
- `wobble` passed with art this time (`crosshairEyeMovedM = 0`); `crosshairCameraOffEyeM` read 0.030 m in both looks.
- The throw-it-back loop in `bites`, both looks: 0 hull punches, 0 health lost, 2 of 2 grabs given, rounds 33.62 and
  33.60 s (art) and 33.58 and 33.60 s (grey box). `bites` took 252 s with art and 251 s in grey box, inside its 420 s.

**The `fixes` failure, diagnosed** (after the full run; the controller's record and the diagnosis report
`fixes-diagnosis-report.md` in the same folder; nothing was fixed or committed). With art, 41 runs and 3 failures in
all (the full run and 13 runs alone by the controller, 2 failures; 27 runs with temporary logging, 1 failure). Measured
in every logged run: about 5.6 s in, the tape roll the second player carries is whipped toward hole site 0 when the
check turns that player's look in one frame, and it hits the paste tub at 2 to 15 m/s (the tub spawns 0.65 m along its
path); where the tub comes to rest is chance (usually the bow corner; in the one logged failure it went over the bow
into the sea, where the host's grab cannot take it). Also measured in every logged run: the crate the host carries
knocks a bucket into the stern corner. In the controller's failing run 13 the tub lay in that stern corner behind the
bucket, and every grab ray hit the bucket first; **how the tub got there is not known** (no logged run put it there).
The Nibbler stays hidden and still all through the check (the boat never leaves the dock). By reading only, no part of
this is code this branch changes (the check's file gained only four lines that register new checks; the hold point, the
grab ray and the held-prop movement are unchanged). Not measured: the failure rate at the branch's base `fbabc60`
(ruling 84), and grey box beyond the two full runs. The check is not changed on this branch (ruling 83); the proposed
fix (the second player takes the other tape roll, or turns before it walks) is yours to approve as its own piece of
work. Under it lies an older behaviour a player could meet ("Try these first", 17; smaller fault 66).

**On `346a6c2`**, on this PC, one after the other, by the agent of Task 9 (2026-12-01):
- EditMode tests: `passed=176 failed=0 total=176`.
- Build: `OK: build`; the build log has no line with `warning CS` or `error CS` (nobody has confirmed it would print one).
- `all` with art: `ALL DONE: passed=56 failed=1 total=57`, 54 min 34 s from start to end (the rows' own times add up to
  54.6 min). The one failure is `wobble` (below). `arm-voyage` 352 s, `full-run` 186 s, `bites` 173 s, `arm` 163 s,
  `arm-plan` 156 s, `lunge` 136 s.
- `all -Greybox`: `ALL DONE: passed=57 failed=0 total=57`, 54 min 4 s (rows' own times 54.1 min).

**The one failure: `wobble` with art, key `crosshairStaysTrue`.** As it then stood, that key needed the player's eye
and look not to move at all, to the last digit, for 3 s while the view rolls. The look did not move (0 degrees), the
crosshair stayed on the bung every frame and the camera matched the look to 0.000007 degrees; but the eye moved
**0.00000012 m** (a ten-millionth of a metre: the smallest step a number of that size can take in the game's
arithmetic). Rerun alone on the same build with art, it failed the same way; in grey box it passed.

**What was then found** (the controller ordered a diagnosis before any change; detail in the task 9 report):
- At Task 6's last commit (`d5bcad2`) it passed twice with art. Of the ten commits between that and `346a6c2`, three
  were built and run once each with art: `dbc4562` failed, `1546dcf` (Task 7, the lunge) failed, and `29812e0`, the
  commit directly before `1546dcf`, passed. So it was first seen at `1546dcf`; the commit before it passed once; one run
  a commit; and at the head it failed in 2 of 9 logged runs (and, before those, in both art attempts at `wobble` on
`346a6c2`: the full run with art and the rerun alone), so a single pass is weak evidence. `1546dcf` writes no player's
  position; it changes the order the game builds its parts at start (the health keeper before the Nibblers) and builds
  two more sounds. Whether that is why the step shows is not known.
- Logged frame by frame on the current code, the standing player's body (no input, slosh off) rests about 0.08 m above
  the deck and, now and then, settles by a few float steps: in one run from a height of 0.07999984 m to 0.07999978 m,
  with no sideways move; different runs of the same build started at 0.0799999 or 0.07999984. What moves it is the
  player's own controller, which presses the standing body a little into the deck every frame and lets the physics
  engine put it back on top (`game/Assets/Shipfaced/Game/PlayerController.cs:278`); nothing else in that check writes its
  position, by reading. When the settle crosses a rounding step of the eye's height (1.68 against 1.67999983), the eye
  reads 0.00000012 m away. At the current code it failed in 2 of 9 logged runs, besides the two art attempts on
`346a6c2` that failed before the logging.
- So by the controller's rule it is rounding in where the standing body rests, not the wobble moving the aim (the
  wobble never writes the eye or the look, by reading). The key was changed (ruling 50): the look must still be exactly
  still and the aim on the bung every frame; the eye may move at most 0.00001 m over the 3 s.

**`arm-voyage` in the full runs on `346a6c2`** (a 40 s fast voyage one with the player idle, then the full 300 s voyage two; values read from the two full runs' console output,
quoted line by line in the task 9 report's fix round): with art, the arm appeared at 68.44 s, the voyage
arrived at 300.03 s and paid 200; standing in its corner the player was never hurt (0 out cold, health 5 at 265 s); the
check's two knock-outs gave a longest lie of 10.00 s, and on the pay screen the player was up 0.23 s after it came up.
The Nibbler punched 14 times; all three squeezes moved the arm's spot a step. In grey box: 300.03 s, 200, never hurt,
longest lie 9.98 s, up at 0.23 s; 15 Nibbler punches; one squeeze moved the spot, two landed on a hole already large.

**Rows rerun:** `wobble`, as above, on `346a6c2`. After the diagnosis its key was changed in commit `8dd499a`, and on
that commit only `wobble` was run: its key failed under Task 6's recorded break (the wobble's roll added to where the
player looks: the look moved 4.8 degrees, false), then the check passed twice with art (the eye moved 0.00000012 m in
one, 0 in the other) and once in grey box. The suite was then run in full again on the final code, `799f08b` (above).

**In the fix wave after the whole-branch review** (each run after a build whose verdict line read `OK: build`):
`wobble` on `65365f3`, art and grey box, `OK: pair wobble` both (new measurement `crosshairCameraOffEyeM` 0.030 m and
0.051 m; every other key passed); `bites` on `31b3507`, art and grey box, `OK: pair bites` both (every existing key
passed, as before; the new `reThrow` values in section 2, A; the grey-box row took 255 s from launch to verdict, which
is why its time limit went from 300 s to 420 s); one break of `bites` and one of `lunge` with art (section 11). The
comment-only commit to `Copy.cs` (`eaee45d`) was built (`OK: build`) and no row was run on it. The full run on
`799f08b` (above) covers all of these commits.

Earlier runs on this branch: each builder ran its own check in both looks and the older checks its brief named, with
art only (their reports list which). The full runs on `346a6c2` and `799f08b` are the only runs of all 57 rows on this
branch.

## 11. Existing checks that changed, and keys never shown failing

**Two checks that existed before this branch changed, and no existing key's pass condition changed.** (Of the new
checks, `wobble` and `bites` gained measurements in the fix wave and `bites`'s time limit went from 300 s to 420 s; no
key's pass condition changed.) Seven checks were
added (`health`, `out-cold`, `revive`, `barrels`, `wobble`, `lunge`, `bites`: 50 rows before, 57 now). EditMode tests
went from 143 to 176.

| Check | Change | Old | New |
|---|---|---|---|
| `arm-voyage` | health and bites on for the whole check (the only older check that turns them on): a 40 s fast voyage one with the player idle, then the full 300 s voyage two | off (stage 1 had none) | on |
| `arm-voyage` | new keys `healthNeverEndsTheVoyage`, `longestOutColdS`, `awakeAtThePayScreen`; the measurement `outColdsOnTheIdleVoyage` with the health after it; the check itself puts the player out cold at 266 s and 295 s | | true; 9.99 s; true; 0 out cold, health 5 (art, the run before the full runs) |
| `arm-voyage` | fix round 1 (`d342b92` and `cee45d6`): all three keys need both knock-outs to have put an awake player out cold (`checkKnockedOutAtFirst` and `checkKnockedOutBeforeArrival` now mean exactly that, and read 0 if the player was already out cold); `longestOutColdS` must be 9.5 to 10.6 s (was 0 to 10.6); `awakeAtThePayScreen` also needs the player lying when the boat arrived | 0 to 10.6 s; knock-outs not required | 10.00 s art, 9.98 s grey box; all true |
| `arm-voyage` | existing values that moved in Task 9's own runs of the check (before the full runs; no key's result changed): how the arm's spot took its squeezes, and the Nibbler's punches. In the full runs on `346a6c2` (section 10) they read 3 and 0, 14 (art) and 1 and 2, 15 (grey box): they vary run to run | 3 moved the spot, 0 on a large hole; 14 punches | 1 and 2 (art), 2 and 1 (grey box); 15 (art), 14 (grey box) |
| `full-run` | new keys `pipsShownFive`, `pipsFollowAHurt`, `noPipsAtTheDock`, `fullAgainOnVoyageTwo` (Task 2); a swig from barrel 0 on voyage one and the key `barrelsFullOnVoyageTwo` (Task 9) | | true |
| `wobble` (new this branch) | after a diagnosis (ruling 50): the eye may move at most 0.00001 m over the crosshair's 3 s; the look exact as before; `crosshairLookAndEyeExactlyStill` renamed `crosshairLookStillAndEyeWithinRounding` | eye exactly still | eye within 0.00001 m (shown failing again under Task 6's break) |

Why the `arm-voyage` values moved: not health. The idle player was never hurt, the Nibbler never came back angry, and
on voyage two no new random number is drawn. The Nibbler's moves are not pinned by the check's seed, and stage 1's own
runs of this check already differed in the same two values (its notes, section 9).

**Every key added in Task 9, shown failing under its break** (art, one run each, each restored afterwards):
`healthNeverEndsTheVoyage` (out cold holds the voyage clock: arrived at 320.0 s, false; a first try at this break did
not stop the clock, because the game refuses a clock speed of 0 and resets it every frame, and was replaced);
`longestOutColdS` (out cold lasts 30 s: 30.0 s, false); `awakeAtThePayScreen` (the off-voyage reset skipped: on the pay
screen the player was still out cold and lying, false); `barrelsFullOnVoyageTwo` (the cast-off leaves the barrels as
they are: barrel 0 read 3 in both windows, false). `outColdsOnTheIdleVoyage` is a measurement with no pass mark. Those
four breaks were run on `346a6c2`, before fix round 1. On `cee45d6`, two more breaks (art): the check's own hurt made
to do nothing, so neither knock-out happens: all three keys false (`longestOutColdS` null); out cold lasting 0.1 s: `longestOutColdS` 0.10 s, false (and `awakeAtThePayScreen` false, as the player had already woken before arrival). And for `wobble`'s changed key (ruling 50): under Task 6's break it failed on the look (4.8 degrees); its eye half was shown failing in fix round 2 under a break that lifted the standing body 0.0001 m on every other frame without turning the look: eye moved 0.0001 m, look 0 degrees, `crosshairLookStillAndEyeWithinRounding` and `crosshairStaysTrue` false (art, one run).

**Keys never shown failing under a break of their own** (each builder's report has the detail):
- `fullAgainOnVoyageTwo` (`full-run`): the off-voyage reset already fills everyone at the dock, so skipping the cast-off
  fill changes nothing (ruling 12).
- `awakeWhenTheVoyageEnds` (`out-cold`): fails only when both resets are skipped; the arrival road has its own key now
  (`awakeWhenTheBoatArrives`, shown failing).
- `outOfReachTakesNothing`, `swimmerTakesNothing` (`health`), `nothingHurtsASleeper`, `wholeCrewOutColdWakes`
  (`out-cold`), `emptyHandsStillHelpAFix` (`revive`), `settingStepsThroughThree` (`wobble`): marked "none needed" in the
  plan; never broken on purpose.
- `awakeSailorNotATarget` (`revive`), `neverAboveFive` and `hostRefusesASwimmersSwig` (`barrels`),
  `standingStillDoesNotDrift` (`wobble`), the second window's half of `targetOverboardEndsTheLunge` (`lunge`): each fails
  only under a wider break than the plan named (rulings 21, 23, 30, 38).
- `grabEndsAnOrdinaryLunge` (`lunge`): no break (ruling 40).
- `theAngryBiteLands`, `swumBackComesBackAngry`, `knockedOutByAHitComesBackAngry`, `theSqueezeKnocksItOutAngry`,
  `aBiteCanPutYouOutCold` (`bites`): seen failing only as a side effect of another key's break (ruling 46).
- The host's half of `aHurtTakesOne` (`health`): only the second window's half fails under its break.
- `throwLoopNowCostsS` (`bites`) and `outColdsOnTheIdleVoyage` (`arm-voyage`): measurements, with no pass mark.
- The fix wave's measurements, each with a range wide enough only to catch nonsense and never broken on purpose:
  `reThrowHullPunches` (0 to 20), `reThrowHealthLost` (0 to 5), `reThrowRound1S` and `reThrowRound2S` (20 to 60 s),
  and the plain counts `reThrowFirstThrowMade`, `reThrowAngryLungesAtHost`, `reThrowLungesPunched`, `reThrowGrabsAsked`
  (`bites`); `crosshairCameraOffEyeM` (0 to 0.08 m, `wobble`). `reThrowGrabsGiven` (0 to 2) is a measurement too, but it
  was shown reading 0 under a break (with art, one run): the host's grab rule made to refuse a Nibbler in Hiding. It
  read 0 of 1 asked; it does not fail at 0 (0 is a result, not nonsense), but the loop then stopped and both round
  keys read -1 and failed, as did the older `atTheDockNoAnger` (by reading, its first step grabs a Nibbler at rest at the dock, which is in
  Hiding there); nothing else
  failed. Restored and rebuilt (`OK: build`).

## 12. The pictures

In `docs/art/review/hurt-and-the-barrels/`, 17 in all: eight, each with art and in grey box, plus the settings panel
with art. Each was taken by a check on this PC in a 1600 x 900 window, and each was opened and looked at for this
document. They keep the names the earlier tasks gave them (`<name>-art.png`, `<name>-greybox.png`), not stage 1's
`art-<name>` form. None shows this PC's network address (it is drawn only on the dock panel; every picture is at sea or
of the settings panel out of a session). The only words in any are "Development Build" in the corner and the words the
picture is about. None was retaken for this document: nothing they show has changed since.

| Picture | What is in it | Does it read? |
|---|---|---|
| `health-pips-art` | The second window, voyage one: the voyage panel top left with "Health" and five squares, three filled pale blue and two dark, under "Crates aboard: 0". The host's red-striped sailor fills the left foreground; three barrels at the bow, the Nibbler half hidden behind a pale blue post, two buckets | Yes. The pips are small beside the panel's text |
| `health-pips-greybox` | The same panel and pips over the grey-box scene: a red capsule with its hat, three tan cubes, green cylinders | Yes |
| `health-flash-art` | A wide red band round all four edges of the screen, about 54 pixels deep, over the sea and the rail; the middle clear | Yes, as a red frame. A still cannot show it fading over half a second |
| `health-flash-greybox` | The same band over the grid sea. A dark red diagonal shape on the right is the host's capsule standing close, because both players start that check on the same spot | Yes; the capsule is untidy, not wrong |
| `out-cold-view-art` | The sleeper's own view, 1 s after going down: rolled about 80 degrees onto its side. The deck fills the left half, a barrel jammed in a hole (with its yellow patch) about a metre away fills a third of the screen, the wall and its red stripe run down the middle, sky on the right. "Out cold. Waking in 9" in the middle | **Only partly.** It reads as lying on the deck once you know; at first glance it is a confusing tilted picture dominated by one barrel. The words carry it |
| `out-cold-view-greybox` | The same view with a tan cube for the barrel and the same words | Same as above; harder still, as the cube is a flat tan block |
| `out-cold-seen-art` | From the host: the blue bobblehead sailor lies on its back on the deck, big eyes up, head toward the camera; dropped tape and bungs by it, barrels and buckets beyond | Yes: a sailor knocked flat |
| `out-cold-seen-greybox` | The blue capsule lying flat along the deck in the same place | Yes |
| `revive-prompt-art` | Looking down the deck at the sleeper lying feet toward the bow, the crosshair on its face, "Hold E: bring them round" in white over its body | Yes. White on the sailor's light blue is the weakest contrast of any prompt here |
| `revive-prompt-greybox` | The same with the blue capsule | Yes |
| `swig-prompt-art` | From 1.5 m, the crosshair on the left of the three bow barrels, "E: take a swig" under it; the right-hand barrel stands tilted against the wall | Yes. Nothing names the drink |
| `swig-prompt-greybox` | The same with three tan cubes; the prompt sits on the near cube's lower edge | Yes, though the words touch the cube's edge |
| `wobble-seen-art` | From the second window, 2 m off: the host's red sailor faces the camera, feet planted, leaning about 10 degrees to the viewer's right, its shadow leaning with it | **Weakly.** The lean is there, but in a still it could pass for a pose; it reads as a sway from side to side only in motion, which nobody has watched |
| `wobble-seen-greybox` | The red stand-in capsule leaning from its foot, its hat leaning with it; one side of the rounded foot lifts | Yes: plainly tilted |
| `wobble-setting-art` | The settings panel: horizon lock, slosh, field of view, "Camera shake: on (click to change)", then "Wobble: full (click to change)", then space and "Close (Tab)". Nothing clipped | Yes. Taken out of a session, so the "Leave the session" button is not in it |
| `lunge-growl-art` | The second window looking steeply down at a Nibbler about a metre away in its angry growl: two tall red bars side by side over its head (the dots of the "!" hidden behind it at this angle), angry brows and low pupils | **Partly.** The bars read as an alarm; from this steep angle they do not read as exclamation marks, and the raised arms cannot be seen. An ordinary growl would show one bar (section 2, B) |
| `lunge-growl-greybox` | The purple capsule with white eyes, pupils pulled to the bottom (a glare), the same two red bars | Same as above |

## 13. The placeholder words

Every string stage 2 added to `game/Assets/Shipfaced/Game/Copy.cs`, each with a `TODO(joel)` line above it. All are the
agents' placeholders, yours to rewrite. None names the drink.

| Where | Words |
|---|---|
| The voyage panel, beside the pips | "Health" |
| The middle of the screen while out cold | "Out cold. Waking in " and the seconds left |
| The prompt on an out-cold crewmate | "Hold E: bring them round" |
| The prompt on a barrel | "E: take a swig" |
| The prompt on an empty barrel | "Empty" |
| The settings panel | "Wobble: full  (click to change)", with "reduced" and "off" |
| The controls hint's E line, two phrases added | "take a swig from a barrel", "hold on a knocked-out crewmate to bring them round" |
