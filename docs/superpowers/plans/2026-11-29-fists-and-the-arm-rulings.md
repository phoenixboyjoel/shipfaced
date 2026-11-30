# Fists and the arm (stage 1): what you can do, the decisions made for you, and what is not known

Written by the agents that built stage 1 of the threats design on branch `feature/threats-health-drinking`
(2026-11-29, cut from `feature/first-play-tuning` at `9bb0131`). The design you approved ("Approve and build",
2026-11-29) is `docs/superpowers/specs/2026-11-29-threats-health-drinking-design.md`; stage 1 is its section 6, and
sections 5.5, 10 and 12 were amended during the build and say so (5.5 once more after the whole-branch review). The plan the agents worked from is
`2026-11-29-fists-and-the-arm.md` in this folder. The branch is not merged and not pushed.

**Nobody has played this branch. No person has seen it running, and nobody has heard any of its sounds.** Every
number below is one of three kinds, and each says which: measured by an automated check on this PC (one run unless it
says otherwise), worked out by arithmetic from the code's numbers, or read from the code ("by reading"). The agent
running the plan is called the controller here; the agents that built each part are the builders; the agents that
checked their work are the reviewers. The build was split into eight tasks, named by number below: Task 1 the rules,
Task 2 the knock-back, Task 3 the punch, Task 4 the punch's look and sound, Task 5 the arm's rules and network, Task 6
the arm's look and sound, Task 7 the schedule of visits, Task 8 these notes. A "check" is one of the automated scenarios
in `tools/unity.ps1`; a "key" is one true-or-false or measured value a check reports.

A few words used throughout:
- A **window** is one player's running copy of the game. The **host** window decides everything; a **second window**
  (a joiner's) asks and shows what the host tells it. Every check here runs one or two windows on this PC.
- A **landing** is one of the arm's seven hits in a visit: the slam, the three sweeps and the three squeezes.
- The **shared clock** (in the code, the sea clock) is the clock every window already keeps in step for the sea; each
  window works out the arm's phase and its landings from it.
- A window **knows at most two arms at once**.
- A **fix round** is one round of corrections a builder made after a reviewer's findings on its task; "Task 5's first
  fix round" is the first such round on Task 5, and so on. After the whole build, a reviewer read the whole branch (the
  **whole-branch review**) and one last fix wave followed; what it changed is marked "after the whole-branch review".

## 1. What you can now do, and how to try it

Three things are new at sea. Health, bites, angry Nibblers, the barrels and the wobble are stage 2 and are not built.

**The punch.** F with empty hands throws a punch, one every 0.7 s. It reaches 1.8 m and takes the nearest thing within
20 degrees of where you look. You see a red mitt jab in from the bottom right; others see your sailor jab forward with
its own right arm. A hit thumps and shows a small pale flash where it lands; a miss whooshes. With something in your
hands F does nothing.

| A punch lands on | What happens |
|---|---|
| The arm (below) | One point off it. It flinches (its deck part jumps, pulls back and goes pale for a quarter of a second). |
| A Nibbler loose on deck | Knocked about 2 m away, loses its wind-up if it was in one, dazed 1 s, then the short rest (4 to 8 s). |
| A loose thing lying free | Shoved, about as hard as a gentle throw (3 m/s along the deck, 1 m/s up). |
| Anything in someone's hands, jammed in a hole, stowed, or in the water | Nothing. The punch passes to the next thing in reach, or misses. |
| A crew member | Nothing. |
| Nothing | The swing and its whoosh. |

**The knock-back.** The arm's slam and sweep throw players: 5.5 m/s along the deck and 2.5 m/s up, away from where
the arm crosses the rail. They take no health (there is none yet). A sweep usually pins you against the far rail.
**Added after the whole-branch review:** a player who is thrown hears a short grunt at their own head and their view
gives a small shake (half the slam's, for 0.3 s; the "Camera shake" setting turns the shake off, not the grunt). Nobody
has heard the grunt.

**The arm.** From voyage two, a stand-in tentacle comes over the rail, grips the boat and squeezes a hole into it
until it is punched off. One visit on voyages two and three, two on voyage four, three from voyage five; with four or
more players one of voyage five's visits is two arms at once, one each side. Never in the first 60 s or the last 30 s
of a voyage, and at least 50 s apart (these shrink in proportion on a shortened voyage). It has 5 points plus 4 for each
player aboard at cast-off, 24 at most: 9 alone, 13 for two, 21 for four (raised during the build; see section 2).

A visit, in seconds from its start (the design's times; the measured ones are in section 3):

| At | What | What you see and hear |
|---|---|---|
| 0 | Warning | A dark disc with bubbles on the water beside that rail, pale spray leaping over the rail, a low groan rising |
| 3 | Up | The arm rears out of the patch, about 2.2 m above the gunwale |
| 4 | Slam | It lands across the deck: a slam sound, the camera shakes, loose things within 0.6 m scatter, a player under it is thrown. From here it can be punched, from anywhere within reach |
| 8, 16, 24 | Sweep tell | The tip lifts and curls back for 1 s, with a rising whip sound at the tip (added after the whole-branch review) |
| 9, 17, 25 | Sweep | Everyone on deck within 2.2 m of where it crosses the rail is thrown; a swish at the rail (added after the whole-branch review) |
| 12, 20, 28 | Squeeze tell | It flushes red, bunches and tightens; the hull creaks for 1.2 s |
| 13.2, 21.2, 29.2 | Squeeze | Its hull spot takes one hit, as a Nibbler's punch does. A fix on the spot takes the hit first |
| after the third squeeze, or at once when beaten off | Leaving | It slides back into the sea over 1.5 s (beaten off: with a squeal) |

Players, Nibblers and loose things pass through the arm. Arms go the moment the boat stops sailing (arrival, sinking,
Sail Again, the end of the session): an arm still aboard then vanishes at once, without sliding off.

**Try these first**, on your next play. Each is something no person has done.
1. **Punch a barrel, a tape roll and a Nibbler in its wind-up.** The barrel and the tape should slide; the Nibbler should
   fly about 2 m, stop shaking and walk off 5 to 9 s later. Look at whether the mitt is too big (it fills much of the
   lower right of the view) and whether the flash reads as a hit or as a flat disc.
2. **Sail a second voyage alone and meet the arm.** Its first visit comes no sooner than 60 s in. Is the warning plain
   from wherever you are standing? Did you hear the groan before you saw it?
3. **Stand under the slam, and in a sweep**, with the "Camera shake" setting on and then off. Do you go over the side? (By
   arithmetic a sweep lifts you about 0.22 m and the rail is 0.8 m, so it should only pin you.)
4. **Let it squeeze three times.** A sound spot should end as a large hole.
5. **Fix the spot while it grips.** Repairs work under it; a fix soaks up a squeeze.
6. **A third and a fifth voyage.** Voyage five alone brings three visits and two Nibblers. No check has sailed voyages
   three, four or five in the game's own run flow; only their plans, drawn at the dock, were checked.
7. **Walk through the arm.** It is not solid. That will look wrong; it was chosen so the arm cannot trap you against the
   rail (design 5.5).
8. **Beat it off alone.** You need nine punches; the first sweep will come while you are at it (section 2, A).
9. **Punch the arm's tip from the far rail.** It now lands, and you are out of the sweep's reach there (section 2, G,
   reversed after the whole-branch review). Does that feel like a fair spot or a dodge?
10. **Punch a Nibbler while it is hiding, and time when it comes back.** By reading, it comes out sooner than if you had
    left it alone (ruling 28).
11. **Press F while holding a tool.** Nothing happens and nothing tells you why. That was your own call (number 11 in
    the design); it is listed so you can feel it.
12. **Stand at the arm's own hull spot fixing it, and listen for the sweep.** The spot is 0.7 to 1.06 m from where the
    arm crosses the rail, so you are inside the sweep there, looking at the hole. You should hear the whip rise and then
    the swish, and be thrown with a grunt and a small shake. Nobody has heard any of these.

**From a reviewer's walk through your first play (by reading).** The reviewer of the whole branch read the code as
your first play would meet it. None of this was run.
- The arm's schedule gives one visit on voyage two, at a random moment between 60 and 270 s, at a random one of the four
  places.
- Nothing on screen counts the arm's points. You learn it is nearly done only when it lets go.
- To punch you must drop what you hold.
- A loose thing that the sweep has just thrown can land in your punch line and take your next punch.
- The first-person mitt fills the lower-right quarter of the view.
- In stage 1 the sweep gives a lone player no reason to move. Staying and being thrown, you beat a 9-point arm at 11.25 s
  (measured); stepping back for the sweep, at about 10.6 s (arithmetic). Both are before the first squeeze (13.2 s).
  That changes once being hit costs health (stage 2).

**Words on screen.** One phrase was added, to the controls hint's second line: "F punch with empty hands". It is the
agent's placeholder, with a `TODO(joel)` line above it in `game/Assets/Shipfaced/Game/Copy.cs`; it is yours to rewrite.
Nobody has looked at how the longer line sits on screen. No other word was added. No dollar amount or date was added.

**What changed, with where each number lives.** Every number below is a named value in one file under
`game/Assets/Shipfaced/Sim/` (read from the code).

| What | Value | File and name |
|---|---|---|
| Gap between punches | 0.7 s | `PunchRules.GapSeconds` |
| Reach, measured flat along the deck | 1.8 m | `PunchRules.ReachM` |
| Cone from the eye | 20 degrees | `PunchRules.ConeDeg` |
| What the host still accepts (distance; gap slack) | 3.5 m flat; 0.15 s | `PunchRules.HostMaxRangeM`, `HostGapSlackSeconds` |
| A punched Nibbler | dazed 1 s; thrown 2.5 m/s along, 1.5 m/s up | `PunchRules.NibblerDazeSeconds`, `NibblerKnockSpeed`, `NibblerKnockUp` |
| A shoved loose thing | 3 m/s along, 1 m/s up | `PunchRules.ShoveSpeed`, `ShoveUp` |
| Knock-back from the arm | 5.5 m/s along, 2.5 m/s up | `KnockRules.FlatSpeed`, `UpSpeed` |
| Most one window will ever apply | 8 m/s along, 5 m/s up | `KnockRules.MaxFlatSpeed`, `MaxUpSpeed` |
| The arm's points | 5 + 4 a player, 24 at most | `ArmRules.BasePoints`, `PointsPerPlayer`, `MaxPoints` |
| The arm on deck | lies 1.5 m in, 0.8 m across; sweep reaches 2.2 m | `ArmRules.LieInM`, `AcrossM`, `SweepReachM` |
| The slam's scatter | within 0.6 m of its strip, 3 m/s along, 2 m/s up | `ArmRules.SlamScatterM`, `ScatterSpeed`, `ScatterUp` |
| Places on the rail; punch points; arms at once | 4; 4 per arm; 2 | `ArmRules.PlaceCount`, `PunchPointCount`, `MaxAtOnce` |
| A visit's times | up 3, slam 4, first sweep tell 8, first squeeze tell 12, every 8 s after; tells 1 s and 1.2 s; 3 squeezes; lets go at 29.2; leaves over 1.5 s | `ArmTimeline.UpAt`, `SlamAt`, `FirstSweepTellAt`, `FirstSqueezeTellAt`, `CycleSeconds`, `SweepTellSeconds`, `SqueezeTellSeconds`, `Squeezes`, `LetGoAt`, `LeaveSeconds` |
| The plan of visits | none in the first 60 s or last 30 s; 50 s apart; two arms at once from voyage 5 with 4 players | `ArmPlan.QuietAtStartS`, `QuietAtEndS`, `GapS`, `TwoArmsFromVoyage`, `TwoArmsFromPlayers` |
| Visits per voyage | 0, 1, 1, 2, then 3 | `ArmPlan.VisitsFor` |
| A shove off its spot during a wind-up | now the short rest (4 to 8 s) instead of the voyage's full rest | `Game/Nibbler.cs` calls `EnterHiding(shortRest: true)`; the short rest is `NibblerBrain.FirstRestMin`, `FirstRestMax` |

The camera shake (a roll of up to 3 degrees and a lift of up to 0.04 m, flipping 25 times a second and dying away)
is set in `Game/CameraRig.cs`, not in Sim, because it is a look, not a rule. The existing "Camera shake" setting turns it
off.

## 2. Decisions that changed something you approved, most important first

**A. The arm's points were raised from 5 alone to 9 alone.** You approved "3 points plus 2 for each player, 12 at most":
5 alone, 7 for two, 11 for four. They are now **5 plus 4 for each player, 24 at most: 9 alone, 13 for two, 21 for
four.** The design's section 10 said a lone player would need "about ten seconds at the arm". That arithmetic was the
controller's, and it was wrong. The arm can be punched from 4 s and a punch takes 0.7 s, so five points are gone by
about 6.8 s (arithmetic: 4.0 + 4 x 0.7). That is before the first sweep lands (9 s) and long before the first squeeze
(13.2 s). A crew with one person near the arm would never have met a sweep or a squeeze, and "the sweep is the reason
not to stand still" would have been false. The lone player's 6.8 s is arithmetic only. What a check measured at the old
numbers was two players against a 7-point arm, beaten off at 6.82 s (one run with art; 6.85 s in grey box), also before
the first sweep. The design, as first amended, said a check had measured the lone-player figure. That was the
controller's mistake. The controller also wrote this in a progress message during the build; you may not have seen it.
The design has since been corrected (its section 5.5 now says what was arithmetic and what was measured).

What was measured at the new numbers (the check `arm`, key `lonePuncherMeetsASweep`, one run with art and one in grey
box on the first build with the new points; later rounds measured 11.25 to 11.27 s again):

| | With art | Grey box |
|---|---|---|
| A lone puncher against 9 points, punching from the first moment, never stepping back: hits 1 to 8 | 4.00, 4.72, 5.43, 6.15, 6.85, 7.57, 8.28, 9.00 s | 4.02, 4.72, 5.42, 6.13, 6.83, 7.55, 8.25, 8.95 s |
| The first sweep throws the puncher | 9.03 s | 9.02 s |
| The ninth hit, and the arm lets go | 11.25 s | 11.25 s |
| Squeezes landed | none (the first is due at 13.2 s) | none |

In that check the puncher walks straight back at walking pace after the sweep throws it; a person may come back faster
or slower, and the 11.25 s depends on it. The design's arithmetic had said about 10.6 s, assuming a player steps back
for the sweep instead of being thrown by it.

Two players against 13 points, both punching from about 4.3 s and 4.9 s: beaten off at 9.17 s with art and 9.13 s in
grey box (one run each, Task 5's first fix round), just after the first sweep had thrown them both. Later rebuilds of
the same check gave 9.10 s with art (second fix round) and 9.12 s with art and 9.15 s in grey box (fourth fix round).
That check puts both players back at their spots before every punch, so it is quicker than real play would be. The
controller's arithmetic had said 8.2 s.

By arithmetic (not run). The table assumes every player reaches the arm and punches from the first moment it can be
punched (4.0 s), then every 0.7 s:

| Crew | Points | Rounds of punches | Last punch |
|---|---|---|---|
| 1 | 9 | 9 | 9.6 s (but the first sweep comes at 9 s; measured 11.25 s) |
| 2 | 13 | 7 | 8.2 s (measured 9.1 to 9.2 s) |
| 3 | 17 | 6 | 7.5 s |
| 4 | 21 | 6 | 7.5 s |
| 5 | 24 | 5 | 6.8 s |
| 6 | 24 | 4 | 6.1 s |

So by arithmetic three or more players who pile on finish before the first sweep. Whether that many players fit round
the arm, each within 1.8 m of a punch point at once, nobody has checked.

**What it costs if wrong:** the arm is too much for one player who also has a leak to mind. It is two numbers to put
back (`ArmRules.BasePoints`, `ArmRules.PointsPerPlayer`; the cap `MaxPoints` is a third).

**B. A Nibbler caught by the slam or a sweep is thrown the way a punch throws it.** Knocked away, a wind-up lost, dazed
1 s, then the short rest. The plan's sentence was "Nibblers are props and are thrown like the rest", but a Nibbler's legs
cancel a throw in about a tenth of a second: the first build moved a winding-up Nibbler 0.58 m and it went on to punch
the hull. With the change it was thrown 1.89 m (art) and 1.90 m (grey box) and did not punch (one run each, in a set-up
where it was sure to be winding up). Cost if wrong, the whole of it (corrected after the whole-branch review; by
reading, not run): a Nibbler in its wind-up loses its punch, which helps the crew; but a Nibbler that is resting when it
is swept or punched has the rest it had left (as much as 22 s on voyage two) replaced by the dazed second and the short
rest (4 to 8 s), so it usually comes back sooner. An arm near a hiding Nibbler makes things worse for the crew, not
better. The controller ruled that this stands (ruling 28); the design's section 5.5 says the same.

**C. "Beaten off before 12 seconds" became "beaten off before a squeeze lands".** The first squeeze lands at 13.2 s,
and a punch in its 1.2 s warning still saves the hull. Cost if wrong: the crew has 1.2 s more than the design's sentence
gave.

**D. Arms go the moment the boat stops sailing**, including arrival, which the design did not name (it named sinking,
Sail Again and the session's end). Without it a squeeze could land under the pay screen. Cost if wrong: an arm aboard at
arrival vanishes without sliding off. Nobody has said how that should look.

**E. A visit that falls due while an arm is aboard is dropped.** On a shortened voyage the plan's gaps shrink (6.7 s on
the 40 s one) but a visit still takes about 31 s, so as written three arms could be aboard. Cost if wrong: on shortened
voyages later visits are usually lost; on the full voyage nothing changes, since visits are at least 50 s apart.

**F. The warning throws spray, and the groan has an upper layer.** The design's warning is "the water goes dark and
bubbles; a low groan rises". The water is about 0.25 m down and the gunwale 0.8 m up, so from the eye (1.6 m) a player
in the middle of the boat sees only the outer half of the 1.8 m disc, and from the far rail none of it. The groan was a
45 to 90 Hz tone that small speakers may not play. So pale drops now leap from the patch to about 1.2 m above the water
through the warning (by arithmetic anything above about 0.56 m at the patch is in sight from the far rail), and the
groan gained a quieter tone two octaves up (180 to 360 Hz). Cost if wrong: the warning is busier than the design's one
line, and nobody has heard whether the added layer helps.

**G. REVERSED after the whole-branch review: an arm in reach is a target wherever you stand.** As first built, the
arm could be punched only by someone standing inside its sweep (within 2.2 m of where it crosses the rail): reach is
measured along the deck (ruling 1 in section 5), and the plan wanted the far rail, where the sweep does not reach, to be
no place to punch from. The whole-branch reviewer worked out (arithmetic) that the zone where the arm was in reach but
not offered was not "a strip about 0.4 m wide against the far rail", as this document said, but a crescent round the
tip, 0.4 to 0.75 m wide and wrapping about 1.8 m to each side, about 2 square metres of deck: a player 0.95 m in front
of the tip's punch point got a whoosh. That is where someone who steps back when the tip lifts ends up, and a punch that
does not register is the worse fault on a first play. The rule was also only in the puncher's own window; the host
never enforced it. So the controller reversed it (ruling 27): the punch now takes the arm whenever a punch point is in
reach and in the cone.

**What the reversal costs**, measured in the check `arm` (one run with art; the grey-box figure is in section 9's full
run): standing against the far rail opposite the arm, 1.17 m from the tip's punch point and 2.52 m from where the arm
crosses the rail. From there the tip's punch point is in reach, a punch took a point, and the first sweep (9.02 s) did
not throw the puncher, who then punched from there until the arm let go (they are outside its 2.2 m). So from that crescent
beyond the sweep the tip can be punched with no risk of being swept, and "the sweep is the reason not to stand still" is
false there. Stage 2 can widen the sweep or protect the tip. The key `armPunchedOnlyFromInsideItsSweep` was replaced by
`armInReachIsATargetBeyondItsSweep` (section 10).

**H. A visit lasts 29.2 s to its last squeeze plus 1.5 s leaving**, not the 28 s the design's risks mention. The
design's own times add to 29.2. A visit starting at the latest allowed second (270) lands its last squeeze at 299.2 s,
inside the voyage. Cost if wrong: none to play.

**I. The knock-back lifts a player about 0.22 m, not "about 0.3 m".** The design's arithmetic used the usual gravity of
9.81; the player's own gravity in this game is 14 (`PlayerController.Gravity`). The speeds stay the design's. Its
conclusion holds: a sweep usually pins, and puts over the side only someone already in the air. Measured lift: 0.199 m
with art, 0.203 m in grey box (one run each). Cost if wrong: going over the side by a sweep is rarer than you pictured.

**J. A squeeze on a spot with a Nibbler jammed in it knocks the Nibbler out the ordinary way, not angry.** Anger is
stage 2. Cost if wrong: until stage 2, jamming a Nibbler under the arm costs nothing extra.

## 3. What was measured

Each value is from an automated check on this PC, in a development build. "Art" and "grey box" are the two looks every
check runs in.

| What | The design's figure or arithmetic | Measured | Where, and how many runs |
|---|---|---|---|
| The knock-back, distance along the deck | 3.0 m by the plan's arithmetic | 2.55 to 2.74 m | `knock-back`, key `knockAlongTheDeckM`, nine runs by the knock-back's builder (Task 2); its passing runs read 2.693 with art and 2.694 in grey box. The full runs in section 9 passed this key; their values were not read |
| The knock-back, lift | "about 0.3 m"; 0.22 m with the player's gravity of 14 | 0.199 m art, 0.203 m grey box | `knock-back`, `knockLiftM`, one run each |
| Pinned at the far rail | at the wall, x = 1.1 | x = 1.020 (the builder's explanation, not checked: the game's character controller, the part that moves the player, keeps a small skin of about 0.08 m off a wall) | `joinerPinnedAtTheFarRail`, both looks |
| Gravity on loose things (rigidbodies) | | -9.81 m/s2, read from `game/ProjectSettings/DynamicsManager.asset`; no code changes it | by reading |
| How far a punched Nibbler goes | "about 2 m" | 2.004 m art, 2.000 m grey box, at `NibblerKnockSpeed` 2.5 (no change needed) | `punch`, `nibblerKnockedM`, one clean run each |
| The shove's speed | 3 m/s (the plan's "gentle throw") | 2.998 m/s; the shoved bung moved 0.548 m | `punch`, `shoveSpeedMps`, `looseThingShoved` |
| Rest after a punch | 1 s dazed, then 4 to 8 s | 8.03 s, the key's reading on a pinned seed (with the full rest put back as a deliberate break: 23.03 s) | `punch`, `restAfterPunchS`, both looks |
| Rest after a shove off its spot | 4 to 8 s (was the full rest) | 5.20 s (with the old full rest put back: 18.38 s) | `punch`, `shovedOffItsSpotRestsShortS`, both looks |
| The slam lands | 4 s | 4.03 s | `arm`, host's game clock, one run each look (Task 5's first build) |
| The sweeps land | 9, 17, 25 s | 9.03, 17.03, 25.03 s | same |
| The squeezes land | 13.2, 21.2, 29.2 s | 13.23, 21.23, 29.23 s | same. The 0.03 s is the physics step on which the clock passes the time |
| A player thrown by a sweep (in the second window) | | moved 2.09 m (art), 2.08 m (grey box) | `arm`, `joinerSwept` |
| A scheduled visit, planned against appeared | | planned 19.986 s, appeared 19.999 s (art), 19.997 s (grey box) | `arm-plan`, `scheduledVisitStartsAtS` |
| A visit on a voyage two in the game's own run flow, on the 40 s shortened voyage | | planned 29.79 s, appeared 29.80 s under way; the voyage arrived and paid. That voyage was the 40 s shortened one, sailed alone, with nothing near or punching the arm, and its planned time (29.79 s) is itself shorter than the full voyage's first 60 s of quiet. It was not the voyage you will play | `full-run`, `armMeetsARealVoyageTwo`, grey box only (the art run passed the same key but its times were not saved) |
| A full-length voyage two (300 s) in the run flow, added after the whole-branch review | one visit between 60 and 270 s; landings at 4, 9, 13.2, 17, 21.2, 25, 29.2 s after it appears; arrival at 300 s | with art, first run: planned 68.44 s at place 3 (starboard aft), appeared 68.44 s under way with 9 points; groan played and patch and spray shown in its warning; landings at 4.00, 9.00, 13.22, 17.02, 21.22, 25.00, 29.22 s after it appeared; three squeezes, each moving its hull spot one step; it let go after the third; arrived at 300.03 s, paid 200, no arm left and no error logged. The Nibbler punched 14 times and was never thrown by the arm. In the full run with art the same, except that the Nibbler (whose moves are not pinned) had already made that hull spot a large hole before the arm came, so the three squeezes landed on a hole that could get no bigger: that run shows they landed, not that they damage the hull. The key `leftAloneItSqueezesThreeTimes` asserts the three squeezes and the seven landings at their times, and counts how the spot took them (ruling 34). Grey box: section 9 | `arm-voyage`, one run with art before the full runs and once in each full run, on seed 14 (the seed's one visit was found by replaying the plan's draw outside the game) |
| An arm gone after arrival / after sinking | at once | 0.025 s / 0.020 s (host, art) | `arm-plan` |
| Frame time | | 1.82 ms before the arm, 1.74 ms with one arm, 2.40 ms with two (art; vsync off); grey box 1.59, 1.46, 1.49 | `arm-look`, `frameMsWithTheArm`, this PC only; the two-arm figure is from a different viewpoint, and across three art runs it read 2.02, 2.40 and 2.40 |
| The shake | up to 3 degrees of roll | peak 2.98 degrees within 0.3 s, none at 1 s; the crosshair stayed true to 0.000006 degrees | `arm-look`, `shakeOnTheSlam`, `crosshairStaysTrue` |
| A thrown player's cue (added after the whole-branch review) | a grunt; a shake of half the slam's for 0.3 s | one grunt and a roll peaking at 1.5 degrees with the setting on; one grunt and no roll with it off; the host, not thrown, neither; a swimmer, nothing | `knock-back`, `knockedPlayerHearsAndFeelsIt`, `swimmerHearsNothing`, one run with art |
| The slam's shake and a thrown player's together | the stronger and longer of the two | the host thrown by the slam: roll peaked at 2.92 degrees with art and 2.93 in grey box (the full runs' recorded values; a first run with art before them read 2.91), and nothing was left from 0.6 s on in either look (a weaker shake never replaces a stronger one that is running, so the thrown player gets only the slam's shake) | `arm`, `slamAndKnockRollPeakDeg`, `slamAndKnockRollAfter0p6sDeg`, the full run in each look |
| The spray, seen from the far rail | | 5, 5 and 4 drops in sight at 0.75, 1.5 and 2.25 s, clearing the near gunwale by 0.73 to 0.78 m (worked from positions, not by looking) | `arm-look`, `spraySeenOverTheRail`, one place only |
| The groan's energy above 150 Hz | | 23.3% with the new layer, 6.8% without (pass mark 10%) | `arm-look`, `armClipsAreAudible` |
| The flash's distance from what was hit | | bung 0.087 m from its centre, Nibbler 0.209 m, barrel 0.384 m (all toward the eye) | `punch`, one run each look |
| How long each full run took (the rows' own times added up) | 29.0 min with art and 28.8 in grey box, 44 rows, on the last branch | 38.7 min with art and 38.1 in grey box, 49 rows, every row passing (start to finish, including starting each window: 38 min 39 s and 38 min 6 s). After the whole-branch review, 50 rows: 44.0 min with art and 43.9 in grey box (43 min 59 s and 43 min 50 s start to finish), every row passing | section 9; one run each |

The sounds were measured for length and loudness only (and the groan and the whip for the one energy share). Nobody has
heard them. In the table below, the last three rows (the whip, the swish and the grunt) were added after the
whole-branch review.

| Sound | When | Length | Peak | What it is made of |
|---|---|---|---|---|
| Thump | a punch hits | 0.12 s | 0.6 | a sine gliding 140 to 60 Hz with a 20 ms noise click at the front |
| Whoosh | a punch misses | 0.18 s | 0.3 | filtered noise that brightens and fades |
| Groan | the warning | 3.0 s | 0.5 | a sine rising 45 to 90 Hz with its second harmonic, a quieter tone two octaves up (180 to 360 Hz), over a low rumble |
| Slam | the slam | 0.4 s | 0.8 | a 55 Hz thud under a 60 ms noise burst |
| Creak | each squeeze's warning | 1.2 s | 0.45 | quickening stick-slip ticks at 300 to 500 Hz over a faint 140 Hz hum |
| Squeal | the arm beaten off | 0.5 s | 0.5 | a reedy chirp falling 1400 to 500 Hz |
| Whip | each sweep's warning, at the tip | 1.0 s | 0.45 | noise that brightens (its cutoff climbing 300 to 2500 Hz) under a low tone rising 60 to 160 Hz, both swelling to the end; 76% of its energy above 150 Hz |
| Swish | each sweep landing, at the rail | 0.3 s | 0.6 | a fast burst of noise that dulls as it passes (5000 down to 700 Hz), its lowest part taken off |
| Grunt (`Oof`) | you are thrown, at your own head | 0.2 s | 0.5 | a voice-like tone of four harmonics dropping 180 to 110 Hz, with a breath of noise at the front |

All are made in code from fixed seeds (`game/Assets/Shipfaced/Game/CodeSounds.cs`); no sound file was added and nothing
was bought or downloaded. Most of the thump is below 150 Hz and may be quiet on laptop speakers. Since the whole-branch
review all nine are built when the scene is built, before play (before, each was built the first time it played, so
the 3 s groan was built on the frame the first warning began). Building all nine took 51.9, 54.2 and 53.1 ms in the
three windows of one set of runs on this PC (measured, logged by the game): a little over 50 ms, once, while the scene
loads.

## 4. What nobody has checked

- **A person playing any of it.** Nobody has.
- **Whether it is fun**, whether a lone player can deal with an arm and a leak together, and whether 9 points is right.
- **The F key itself.** Every check calls the punch directly; no check presses a key.
- **How the longer controls line looks on screen.** It may wrap or crowd in the hint box at small window sizes.
- **What any of the nine sounds is like to hear**: the thump, the whoosh, the groan and its new upper layer, the slam,
  the creak, the squeal, and the three added after the whole-branch review (the sweep's whip and swish, and the grunt of
  a thrown player). Only length, peak and, for the groan and the whip, one energy share were measured.
- **The arm in motion.** The pictures are stills. The rise, the sweep's whip, the tremble, the flinch and the slide off
  were measured or posed, never watched. The whip's movement has no key and no picture (its sound now has keys).
- **The arm drawn in a second window.** The check that looks at the arm (`arm-look`) is one window hosting alone.
- **Whether the stand-in arm reads to a person** in play.
- **More than two real players.** The four-player points and the two-arm visit were checked with two windows, by
  giving the host four players' worth of numbers.
- **A rough sea.** The checks of the punch, the knock-back and the arm all ran on a calm sea.
- **A real network.** Every paired check is two windows on one PC, with lag only where a check stages it (a simulated
  100 ms on most paired checks; some arm checks also pause a window or hold back the host's updates on purpose).
- **Steam.** Paired checks ran over the local network. **Any PC but this one.**
- **That the two races in `session-end-clean` are fixed.** Both were changed by reading (section 9); a few passes cannot
  show a rare failure gone.
- **The inside of the network library.** Several conclusions about the arm (that a joiner never sees an arm gone before
  the voyage ends, that its landings match the host's) assume messages on the reliable channel arrive once and in order.
  That is now **checked by reading** as far as the game's own code goes: the whole-branch reviewer read the send path
  (the game sends on FishNet's reliable channel) and how the two transports map that channel (the local network one to
  LiteNetLib's ReliableOrdered on both ends; the Steam one to Steam's reliable send). What was not read is the inside of
  those transports. If they failed to keep order, a start arriving after its own end, or a duplicate start, would leave
  a ghost arm in a second window for a visit: drawn, impossible to hit, and counted toward that window's two.
- **The first-person fist during a camera shake** (argued from how it is attached; never seen).
- **A knock into loose things.** The knock-back check clears the bungs and buckets out of the player's path first.
- **A loose thing or a Nibbler nearer than the arm taking a punch meant for the arm.** The arm checks lay props out of
  the way and remove their Nibbler early, so no check shows it.
- **Voyages three, four and five in the game's own run flow.** Only the plans drawn for them at the dock were checked;
  the real voyages with an arm were voyage twos (section 3).
- **What the full-length voyage check does not show** (`arm-voyage`, added after the whole-branch review): a player
  doing anything at all (the player stands still, clear of the arm, and the check keeps the bilge dry); any seed but
  the one it pins; voyages three to five; more than one player.
- **Two arms whose sweeps overlap** (section 8, item 70). Never run.
- **A player thrown by the slam gets the grunt but only the slam's shake**, not the knock's on top (by reading; item
  76).
- **In a second window the whip can sound for an arm already beaten off, or over the squeal for up to a second** (by
  reading; item 75).
- **The flash on a punch that lands on the arm.** No check looks at it.
- **A knock-back on the frame a player goes over the side, and a knock-back with the boat under way.** The knock-back
  check runs moored.
- **That the host's count of knocks sent goes back to zero when the session ends** (read in the code, not run).
- **The shove's short rest with the game's real rests** anywhere but the `punch` check.
- **A floating crate under way.** The part of the `punch` check that shows a floating crate is not a target reads it in
  the same frame it is put in the sea, so it covers one instant.
- **That a Nibbler put in the sea for `session-end-clean` leaves nothing floating** for the second window's later check
  of the cleaned-up boat. That check has passed in every run since, but nobody has traced it.
- **Exactly when, inside a physics step, the voyage stops being "sailing"** relative to the arm's own step. Several
  arguments about what happens at arrival rest on the two happening in the same step (by reading).
- **Whether the random numbers in the built game match those in the unit tests in general.** The seeds for the schedule
  checks were found by replaying the plan's draw outside the game and then used in the game; the plans the game drew
  matched the replay to every printed digit, and the checks that use them pass. Nothing more general was checked.

## 5. Every decision made on your behalf, with what it costs if wrong

### The controller's and plan's rulings

These are the decisions recorded as rulings while the build ran, in the order they were made, then the six the
controller made after the whole-branch review (26 to 31), and last the four it made after the re-review of the fix
wave (32 to 35): 35 in all. One was revised: where the flash sits (13), replaced by the
ruling that puts it where a line from the eye meets the thing (14). One was reversed: the arm as a target only from
inside its sweep (9), reversed by 27.

1. **Reach is measured flat along the deck** (the controller, before the build): 1.8 m from the puncher's body to the
   thing's centre, the cone still 20 degrees from the eye, the host's 3.5 m flat too. A Nibbler and the arm are at floor
   level; measured from the eye a player would have to stand within about 1 m and look steeply down, so "reaches 1.8 m"
   would be false in practice. Cost if wrong: a thing high above or far below the puncher (a prop on the gunwale, a
   Nibbler in mid-hop) is in reach at a flat 1.8 m however far it is from the eye.
2. **The host allows 0.15 s of slack on the punch gap.** A joiner's punches thrown 0.7 s apart can arrive closer
   together under lag, and the host would refuse honest punches. Cost if wrong: a cheating window could punch every
   0.55 s.
3. **A visit that falls due while an arm is aboard is dropped** (section 2, E).
4. **Arms go the moment the boat stops sailing** (section 2, D).
5. **"Beaten off before 12 seconds" is "beaten off before a squeeze lands"** (section 2, C).
6. **A visit lasts 29.2 s plus 1.5 s leaving** (section 2, H).
7. **The knock-back lifts 0.22 m, not 0.3 m** (section 2, I).
8. **A squeeze knocks a jammed Nibbler out the ordinary way, not angry** (section 2, J).
9. **The arm is a punch target only from inside its sweep** (section 2, G). *REVERSED by 27*, after the whole-branch
   review; its cost as reversed is in section 2, G.
10. **The two-knock check's lower bound is 6, not 7.** The key checks that two knocks arriving together stay under the
    8 m/s cap. It reads the speed one frame after both knocks arrive, so a slow frame lowers it. Correct code once read
    6.963, under the old bound of 7, and failed. The cause is unknown, and the readings show why: one run read 7.045 with
    a 29.7 ms frame, which fits a slow-frame cause (7.42 at the usual 16.7 ms), but another read 7.405 with a 33.5 ms
    frame, which does not. The bound was loosened so correct code does not fail on whatever that was. Without the cap
    the key reads 10.2, so it still catches the cap being removed. Cost if wrong: a cap that let through up to about 15%
    more than intended would pass (section 8, item 5).
11. **Others see the sailor punch with its own right arm, and the first-person fist is that arm's forearm and mitt.** The
    model's parts named "R" are on the sailor's own left (the style sheet says so; the picture showed it). The design
    says the right arm, and the first-person fist comes in from the right. Cost if wrong: one pair of part names to swap
    back.
12. **The swing must go forward**, toward where the sailor faces, with a key that fails when it does not
    (`swingGoesForward`: at mid-swing the hand at least 0.3 m ahead of the chest and no more than 0.25 m to the side).
    The first picture showed the arm out to the side. Cost if wrong: none; it is the brief's own requirement made
    checkable. Measured with art: 0.40 m ahead, 0.19 to 0.20 m to the side, close to its 0.25 limit.
13. **Where the flash sits: first, the point on the hit thing's collider nearest the puncher's eye.** *Revised by 14.*
    The builder's first version nudged it 0.18 m back along the line, which hid it inside anything bigger than a Nibbler.
    Cost if wrong: superseded by 14; no cost stands.
14. **Where the flash sits, as built: where a line from the puncher's eye to the thing's centre meets its collider**,
    falling back to the nearest point and then to the reported contact. A reviewer found that the nearest point of a box
    is a corner, so on a round barrel (which has a box collider) the flash floated about 0.2 m off the wood. Cost if
    wrong: for a thing whose centre is hidden behind another collider, the flash can sit on a face the puncher cannot see.
15. **The swimmer check's break was widened.** The key `swimmerInReachIsNotSwept` could not fail under the break the plan
    named ("the sweep skips the swimming test"), because a swimmer is outside the hull, which the sweep's other tests
    already exclude. Its break is now "skip the swimming test and the footprint tests"; the swimming test stays as a
    second guard. Cost if wrong: the swimming test alone is never shown to matter, because today it cannot.
16. **The arm's points: 5 plus 4 a player, 24 at most** (section 2, A).
17. **A Nibbler caught by the slam or a sweep is thrown like a punched one** (section 2, B).
18. **How a window makes room for a new arm.** A window drops an arm only when it already knows two, and only one:
    first one the host has said has ended (oldest first), else one leaving by its own clock, else it ignores the new arm.
    Before dropping it, it shows that arm's landings it has not yet shown, and its end. A new event, raised whenever an
    arm leaves a window's list by any road, lets the drawing clean up. This ruling replaced a builder's first fix (not
    an earlier ruling), which dropped every ended arm whenever a new one came and so cut sliding arms short by up to
    1.5 s. Cost if wrong: one more event to keep consistent; a window that already knows two arms and can drop neither
    still refuses a new one.
19. **An arm that ran its course has exactly the timeline's length in every window; an arm keeps its first end; an arm
    the host removed lands nothing more in a second window.** A joiner had been working out the length by subtraction,
    which in floating point could come out one step short of 29.2 and lose the third squeeze in that window (it happened
    in the check's own run). Cost if wrong: at arrival or a reset, a second window may not show a sweep or squeeze the
    host applied in its last frame.
20. **The `arm` check's time limit is 300 s** (was 240). The row grew to about 160 s. A limit is not a pass mark. Cost if
    wrong: a hung `arm` row takes a minute longer to be stopped.
21. **A window shows the arm's slams, sweeps and squeezes by its own clock, not on the host's word.** The cost: a second
    window can show and play a hit that the host cancelled by a punch arriving in the last tenth of a second or so, then
    the arm lets go. The alternative, the host announcing each landing, would make every landing late in the second
    window and out of step with the arm's drawn motion. Cost if wrong: now and then the second window sees and hears a hit
    that did nothing; it never changes the hull, the players or the pay.
22. **`session-end-clean` must stop racing the Nibbler**, with no change to what it checks. It failed once because, by
    reading, the voyage's Nibbler could punch the jam out of spot 0 before the check read it. The fix puts the Nibblers in
    the sea at cast-off (they need 30 s to swim back; the read comes about 7.5 s later). Cost if wrong: if the Nibbler was
    not the cause, the row will still fail now and then, and the true cause is unknown.
23. **The warning's spray and the groan's upper layer** (section 2, F).
24. **`session-end-clean`'s first step waits at most 0.3 s (was 1 s) for the joiner's signal.** The host ends the session
    when the joiner says the departure has begun, or after the wait; the joiner's check needs it still ashore mid-fade,
    and the fade lasts 0.6 s. A slow signal let the joiner reach the sea first, and the row failed once (Task 7). Cost if
    wrong: if the signal file is checked less often than every 0.3 s, the host always leaves on the timer, which by the
    reviewer's reading still lands inside the joiner's fade. It polls every frame (by reading `AutoTest.Until`).
25. **`full-run`'s time limit is 300 s** (was 240; the row now takes about 185 s). Cost if wrong: a hung `full-run`
    takes a minute longer to be stopped.

After the whole-branch review (the controller's rulings for the last fix wave):

26. **The sweep gets a sound when its warning starts and when it lands, and a player who is thrown hears and feels
    it** (a grunt at their own head and a short shake that the "Camera shake" setting turns off). The design says every threat
    has an audio tell and that this was "kept"; the arm's own hull spot is 0.7 to 1.06 m from where it crosses the rail,
    so a player fixing that spot is inside the sweep, looking at the hole, and was being thrown every 8 s with no sound,
    which would look broken on a first play. Cost if wrong: more sounds nobody has heard, and a shake some players will
    switch off.
27. **REVERSES ruling 9: an arm in reach and in the cone is a target wherever the puncher stands.** As built, a punch at
    an arm under a metre in front of the player could whoosh, which reads as a punch that does not register; the rule
    was only in the puncher's own window, and stage 1's sweep costs nothing anyway. Cost if wrong: from a crescent beyond
    the sweep's 2.2 m, against the far rail, the tip can be punched with no risk of being swept, so "the sweep is the
    reason not to stand still" is false there (measured: section 2, G); stage 2 can widen the sweep or protect the tip.
28. **A resting Nibbler coming out sooner after a punch or a sweep stands**, with its cost restated here (section 2, B)
    and in the design. The same effect was accepted on the last branch for a grab, and changing which rest a knocked
    Nibbler takes is a new rule for the retune, not a fix. Cost if wrong: punching or sweeping a hiding Nibbler usually
    brings its next punch forward (to 5 to 9 s from as much as 22), so an arm near a hiding Nibbler makes things worse for
    the crew, not better.
29. **One full-length voyage is added to the checks** (the row `arm-voyage`: voyage two alone on the real 300 s voyage
    with the plan on and the arm left alone, the check keeping the bilge dry), and this document says plainly what the
    earlier "real voyage" run was (section 3). Your first play is exactly this voyage and no check had sailed it. It
    adds about six minutes to each full run. Cost if wrong: a slower full run; the row sails one seed, so it shows that
    voyage, not all of them.
30. **After the fix wave the full run of every row is repeated with art and in grey box** on the wave's last commit
    with code (section 9). The wave touches the scene's start-up (the sounds are built up front), the punch's aim and
    the arm's view, and the hand-over should rest on a full run of the code you will play. Cost if wrong: about eighty
    minutes of unattended running.
31. **Left as they are and recorded for you (the controller declined to judge them):** F does nothing with full hands
    (your call 11 in the design); what a dishonest window can do through its own reported position (the game's existing
    trust model); the shared clock stepping backwards in a second window after a host hitch (older than this branch);
    whether the controls hint, which now mentions F, shows in the tavern where F does nothing (not traced); two commits
    of Task 6 that were split by hand and never built alone (history; the tree was built at the third). Cost if wrong:
    none of these is checked or changed.

Also folded into the last fix wave, as cheap and each likely to show on a first play or mislead you: the sounds are
built when the scene starts, not the first time each plays (the 3 s groan had been built on the frame the first warning
started: a possible hitch, inferred, not measured); the design's status line no longer says "Nothing here is built";
this document gained the two-arm spot where both sweeps cancel, that the creak can replay, that F with full hands gives
no feedback, and plainer words where the last re-review asked.

After the re-review of the fix wave. An independent reviewer read the fix wave's changes (reading only; it ran
nothing) and found nothing serious: no critical or important finding and nine minor ones. Five are items 74 to 78; the
others were corrections to this document, made in its last commit. The last commit on the branch, a document-only correction to this document and the
design, was read by nobody but the controller.

32. **No second code wave; one document-only correction follows the fix wave** (this document gains the re-review's
    deferred items and three small corrections; the design gains one marked sentence and a truthful status line). The
    fix-wave rule allows one wave, every finding was minor, and the same exception was made on the last two branches
    because these notes are the only thing you read. Cost if wrong: the last commit on the branch is documents no
    reviewer has read; the controller checks them by searching and by reading the change.
33. **The fix wave's builder's departures from the brief are accepted:** the full-voyage check lives in its own file
    (`RunScenarios.ArmVoyage.cs`); in the `arm` check's third visit the host punches from the far rail throughout; when
    the arm "appeared" is timed from the frame the window first reads that the boat is sailing; the far-rail position
    measured 1.17 m and 2.52 m, not the brief's about 1.25 and 2.6. Each keeps the check's purpose and is reported.
    Cost if wrong: a puncher thrown by a sweep while punching, who then carries on, is now covered only in the `arm`
    check's fourth visit, and there it is measured, not asserted: two values with no pass mark
    (`lonePuncherSweptByTheFirstSweep`, `lonePuncherMeetsASweep`). A throw by a sweep is still asserted, in the first
    visit (`joinerSwept`, `sweepReachIsTwoPointTwo`).
34. **The full-voyage key `leftAloneItSqueezesThreeTimes` stands**, described as what it is: it asserts three squeezes
    and the seven landings at their times, and it counts how the arm's hull spot took the squeezes, where a squeeze on a
    hole already large and unfixed counts (a hit there changes nothing that can be seen). In the full run with art all
    three squeezes landed on a hole the Nibbler had already made large, so that run does not show a squeeze damaging the
    hull; the first run with art (3 of 3 moved the spot a step) and the full grey-box run (2 of 3) do. Keeping the Nibbler
    off that spot would be "doing something" in a check meant to leave the voyage alone. Cost if wrong: in a run where
    the Nibbler opens the spot first the check does not show a squeeze damages the hull; the `arm` check's own squeeze
    keys do.
35. **About 53 ms of building sounds while the scene is built is accepted** (the brief said to report anything over
    about 50). It happens once, before play. Cost if wrong: a slightly longer black moment at the scene's start; not
    measured as a hitch.

The design's stage 1 sentences left for stage 2, with nothing built for them: "an angry one stops being angry" (5.1);
the host refusing a puncher who is out cold (the argument exists and is always false); the squeeze knocking a jammed
Nibbler out "angry" (5.5); the health the slam and the sweep take (5.5).

### The plan's choices (what the design left to the builder)

1. The four rail places sit 0.7 m along the rail from their hull spots; the "opposite" place for a two-arm visit is
   the diagonal one. Cost: looks and reach only.
2. The punch points' positions and heights along the arm; the slam throws along the rail; loose things near the slam
   scatter at 3 m/s within 0.6 m of its strip.
3. The speeds behind "about 2 m" (2.5 and 1.5 m/s) and "a gentle throw" (3 and 1 m/s); the cap on what one window
   applies (8 and 5 m/s). The cap of 5 m/s up can lift a player 0.9 m, over the 0.8 m rail, but only a wrong or dishonest
   host can send more than 2.5 (section 8).
4. The order in which the plan of visits draws its random numbers.
5. A thing in someone's hands, jammed, stowed or afloat is not a target at all; the punch passes to the next thing or
   misses.
6. The puncher's own window plays the swing, sound and flash at once, before the host answers (so a refused punch still
   thumps there: section 7).
7. The message shapes; the arm's timing is worked out from the shared clock; no arm state is sent to someone who
   joins mid-visit.
8. Every pose, sound recipe and the shake (a roll and a lift, never a turn, so the crosshair stays true).
9. In grey box, another player's swing is a blue fist sphere, since the capsule has no arm.
10. A thing's centre stands for the whole thing in the reach and cone tests; "nearest" is nearest along the deck.
11. The drawn arm's eight segments are split two outboard and six on the deck.

### The builders' own decisions

Each was recorded in a builder's report; none was ruled on by the controller unless it says so.

- **The rules (Task 1).** A rail place number out of range is clamped to 0 to 3 instead of raising an error (cost: a
  caller's mistake would be hidden). A shove between two points at the same spot goes toward the bow; the knock-back's
  equivalent goes toward the centre line (inconsistent; cosmetic). An arm's phase cannot outlast its third squeeze. The
  slam's strip is 0.4 m either side of the arm's line. The landing times are worked out from the named constants rather
  than typed in as a list (cost: none; a changed constant moves its landing with it). The plan's draw does its
  arithmetic in double precision and rounds to the game's usual precision at the end (cost: none known; a replay of the
  draw must do the same to match).
- **The knock-back (Task 2).** The upward part of a knock is applied on the next frame, grounded or not. A knock that
  arrives outside a session is ignored. In the check, the host moves two bungs and two buckets out of the knock's path,
  so it measures the wall, not loose props (so a knock into props is never exercised).
- **The punch (Task 3).** A punch on a Nibbler that is already dazed starts its daze again and knocks it again (so a crew
  can hold one dazed by punching it every 0.7 s; section 6). For a miss, the host reports a point straight ahead at eye
  height, since it does not know where the puncher looked up or down. The aim skips a prop the window has asked to grab
  but not yet been given. A punch also resets a Nibbler's count of how long it has been held (cost: none; that count is
  already zero whenever it is not held). In the `punch` check, the Nibbler is spawned only for the part that needs it, about 60 s
  after cast-off, so it cannot bump the bungs other keys measure.
- **The punch's look (Task 4).** The model's hand part is an empty marker with no mesh, so the first-person fist is the
  whole forearm and mitt; the mitt's point on the right forearm was placed by mirroring the left hand's marker (the two
  forearms' sizes match to about 2 cm). The jab's path starts below the screen edge at a field of view under about 62
  degrees (the default is 75). The barrel keeps its box collider (a cylinder would put the flash on the wood but would
  change physics). The flash is judged from the drawn thing, so it follows a sliding bung.
- **The arm's rules and network (Task 5).** The host applies its own changes directly and ignores its own copy of the
  message. "Fewer than two aboard" counts a leaving arm, so the host never starts an arm a joiner would refuse (cost: a
  restart at a place, or a two-arm visit, can come up to 1.5 s later). The arm's points are clamped to 1 to 255 when a
  visit starts, not to 24 (24 is the formula's cap). A second window ignores an arm message whose kind of end is not one
  it knows, and an arm that has ended never goes back to not having ended (cost: none expected; a message from a newer
  version of the game with a new kind of end would be dropped). For an arm hit the host reports the punch point nearest the
  puncher's body, so in other windows the flash may sit on the neighbouring point, 0.4 m away. An extra change the
  controller did not ask for: a punch arriving in the frame a landing falls due now meets that landing first, which is
  the order in time (a reviewer judged it right). In the `arm` check, the jammed Nibbler is removed straight after its
  key, and the lags the check needs are staged (a one-to-2.5-second pause in the second window plus held-back updates):
  on one PC a second window's clock never lags by itself.
- **The arm's look and sound (Task 6).** As the brief wrote them, the squeeze (15% thicker, pressed 2 cm) and the
  flinch (a 0.15 m jump, 10% thinner) looked exactly like the grip in the pictures. So the squeeze also bunches 25%
  toward the rail, humps 0.3 m in the middle and flushes hot red; the flinch also recoils 0.2 m toward the rail and goes
  60% toward a pale pink. Cost: looks you may not want; a few constants in `Game/ArmView.cs`. The groan and the creak
  play through their own four sound sources, because the eight shared ones are used in strict turn and a flurry of
  punches would cut a 3 s groan short. A long sound stops when its arm leaves. The spray's drops are 0.16 m (first 0.11)
  and their timing is staggered by the golden ratio, because the first version had every drop hit the water at once. A
  stronger shake restarts a running one; a weaker one is dropped. In the `arm-look` check the third cargo barrel was
  moved because the far-rail viewpoint stood on it.
- **The plan of visits (Task 7).** The plan steps after the landings in each physics step. A leaving arm does not block
  a visit but still counts toward the two-at-once limit, so a two-arm visit that comes due while an arm is still sliding
  away starts only one arm (never seen in a run). `-seed n` now also pins the arm's plan. The count of visits started
  counts arms, so a two-arm visit counts two (cost: one number in one key's reading). The seed in use is kept across a
  reset; only the plan is cleared (cost: none to play; a log reader may see the previous seed after Sail Again until the
  next cast-off). The schedule check tests the gap between visits as exactly 50 s or more; the seeds' gaps are 54.8,
  90.6 and 53.3 s (cost: none; far from rounding). In the schedule check the players are put back on a fixed spot when
  an arm throws them over or more than 1.5 m away, so no window is left swimming behind a sailing boat (cost: the check
  never shows a player swept overboard by an arm). For `session-end-clean` the
  Nibblers are put in the sea at cast-off (ruling 22). The measurement on a voyage two in the run flow lives at the end
  of `full-run`, as a new solo session, because the `arm-plan` check has no run flow and no pay screen; it added about
  90 s to `full-run`. It sails the 40 s shortened voyage, not the full one (section 3).

## 6. Ways a player can still make a threat harmless

From reading, arithmetic and the checks; nobody has tried any of these by hand, and none has been run as a loop. Each
says which.

**Keeping a Nibbler quiet.** The first-play notes (`2026-11-28-first-play-tuning-rulings.md`) recorded six ways. Stage 1
changed only one of them, the shove; the throw, the jam and the grabs are behaviour this build was told not to change.
The design says stage 2 will give throwing and jamming a price (a lunge each time, design 14).

| Way | Before this build | Now | How we know |
|---|---|---|---|
| Throw it back the moment it returns | a grab and a throw about every 31 s | unchanged | by reading |
| The jam loop | a grab and a Use every 20 s, the hole plugged about 95% of the time | unchanged | by reading |
| The shove off its spot during the wind-up | buys the voyage's full rest (about 22 s on voyage one) | **buys only the short rest**: 5.2 s measured, 4 to 8 s plus a walk by arithmetic | measured (`shovedOffItsSpotRestsShortS`, one run each look) |
| Grab at every wind-up | about every 7 s | unchanged | by reading |
| Grab and drop on a rhythm of 5 s or less | no reaction needed | unchanged | by reading |
| Hold it and re-grab after each dazed second | both hands, for good | unchanged | by reading |

New in stage 1:
- **A punch at least every 5 s** (1 s dazed plus the shortest 4 s rest) keeps a Nibbler from ever walking. It is the same
  rhythm as the grab-and-drop, but easier: from 1.8 m, in a 20 degree cone, with no struggle and both hands free
  afterwards. By arithmetic (a reviewer's). Two players halve it. Until bites give it a price, the punch as built is a
  new easy way to keep a Nibbler quiet.
- **Re-punching a dazed Nibbler** about every 0.7 s also holds it, since each punch starts the daze again; each punch
  also knocks it 2 m, so it costs more walking. By reading.

**Getting rid of the arm.**
- **Alone:** beaten off at 11.25 s, after one sweep and before any squeeze (measured; section 2, A).
- **Two players:** about 9.1 to 9.2 s, just after the first sweep (measured, with both put back at their spots before
  each punch, so optimistic).
- **Three or more**, if all can reach it from the first moment: about 7.5 s for three or four, 6.8 s for five, 6.1 s for
  six, all before the first sweep (arithmetic, not run; the table in section 2, A). So a crew of three or more that
  piles on never meets a sweep or a squeeze.
- **Anyone can punch the tip from the far rail, outside the sweep**, since the reversal after the whole-branch review
  (section 2, G). Measured in the `arm` check: a punch from there took a point and the first sweep did not throw the
  puncher. The host accepts an arm punch from up to 3.5 m from its nearest punch point (by reading).
- **A loose thing or a Nibbler nearer than the arm takes the punch meant for the arm** (the nearest thing in the cone
  wins, as the design says). That works against the crew, not for it. By reading; no check shows it.

## 7. What a second window may see differently

- **A joiner's own punch thumps and flashes in its own window even when the host refuses it.** The puncher's window
  plays the swing, sound and flash at once, before the host answers. A punch the host turns into a miss thumps for the
  joiner and whooshes for everyone else. By reading; the plan accepts it.
- **A punch the host refuses at the arm** (the arm is leaving, or the boat has stopped) still spends the puncher's gap
  and is shown to every window as a swing at nothing. By reading.
- **A slam, sweep or squeeze the host cancelled by a last-moment punch can still be shown and heard in the second
  window**, and then the arm lets go (ruling 21). The hull, the players and the pay are never affected. By reading; no
  check runs a joiner that is on time through it.
- **At arrival or a reset, a second window may miss a sweep or squeeze the host applied in its last frame** (ruling 19).
- **An arm removed at arrival, on sinking or on Sail Again vanishes at once** in every window, with no slide.
- **The flash can sit a little differently in each window.** Other windows estimate the puncher's eye from the drawn
  sailor, and for an arm hit the host names the punch point nearest the puncher's body, up to 0.4 m from the one looked
  at.
- **The host judges a joiner where it last heard it was.** A joiner who stepped out of a sweep at the last instant on
  its own screen can still be thrown. By reading; not measured.

## 8. Smaller faults left

Every finding the reviews judged minor and left (items 1 to 65), grouped by what it is about, then the fragile spots a
fresh builder found reading the whole of the arm's code (items 66 to 69), the minor findings of the whole-branch review
(items 70 to 73), and last those of the re-review of the fix wave (items 74 to 78): 78 in all. "Since dealt with"
means a later change covered it; it is listed so the record is whole.

**Checks that prove less than their names say, or may fail for no reason in the game**
1. A unit test of the sweep's 2.2 m reach cannot tell flat from three-dimensional distance (every test point is at
   rail height). The code is flat and correct.
2. The cone part of the unit test that the punch points lie along the arm proves nothing (it looks straight at the
   point), and its eye stands outside the hull.
3. The sweep's throw is tested against the knock-back's own function, a function against itself; that function is pinned
   with literal numbers elsewhere.
4. No unit test covers an arm's phase or punchability with an end time past its let-go; a punch at exactly 0.7 s is
   refused in floating point (the host's slack covers it).
5. Why the two-knock key once read 6.963 is unknown; the comment beside its bound gives an unconfirmed reason.
6. No key covers the clamp inside the host's knock (the bad-knock check sends a raw message; the receiver clamps again).
7. The knock-back check clears loose props from the knock's path, so a player knocked into the bungs and buckets is
   never exercised.
8. In the `punch` check, the loop that hits a spot until it leaks has no bound, and a crate is left floating for the
   rest of the run.
9. The `punch` check spawns its Nibbler when that part starts, not at setup as the brief said.
10. The grey-box half of `fistIsTheSailorsHandUnlessGreybox` was never shown failing (its break produces what it checks
    for).
11. The punch sounds' key checks only length and peak; a clicking or offset clip would pass.
12. In grey box `swingGoesForward` now means only "the fist sphere is showing at mid-swing"; the name over-claims there.
13. *Since dealt with:* the second arm visit in the `arm` check was beaten off only 0.65 s before the squeeze it had to precede; it was
    re-timed and the margin is 5.08 s.
14. The `arm` check's five progress log lines were removed (one remains, written only when a comparison fails); the
    host's throw loop allocates a small object seven times a visit.
15. `sweptNibblerIsDazed` skips its "no punch" half when the Nibbler was not winding up; whether "was winding up" is itself
    judged was not checked.
16. In the two-player arm visit both players are put back before every punch, so its 9.1 s is optimistic next to the
    lone puncher, who walks back.
17. The key `lonePuncherMeetsASweep` holds only the let-go time; the punch times and the sweep are in neighbouring keys.
18. The check that every arm that leaves was announced covers only part of the order of events, its host half cannot fail
    under its break, and the session-end road is run by no key.
19. The joiner's half of `leavingArmStaysWhenThereIsRoom` fails, though nothing is broken, if the new arm is already
    listed on the first look (it can fail falsely, never pass falsely).
20. The test-only switch that holds back the host's updates is not restored if the check stops on an error (it lasts
    only for that window).
21. A builder's explanation of why a received arm length was short while the second window's own sum was not is not
    plausible as written; the cause is unknown. In the `arm` check, the step that makes a second window drop an arm to
    make room uses an arm with 1 point, so a stray punch would end it early (a false fail, not a false pass). (Three
    other findings in the same review were fixed by the following fix round and are not listed.)
22. When a punch comes in on the frame a landing falls due, the host first applies that landing; inside that code is a
    test of "is the boat sailing" that can no longer be false, so a reader may take it for a live test. Two waits in the
    `arm` check count wall-clock time for messages the host sends at moments counted in game time
    (`ArmScenarios.More.cs:379`, `:539`). The check's step that ends the voyage under an arm judges nothing in the second
    window beyond the check that every arm leaving was announced.
23. The key `noPunchOnceTheBoatStopsSailing` proves the guard from a state only the check can make; in the real game the
    step that ends the voyage also removes every arm.
24. `colouredUnlessGreybox` checks which material the arm uses, not its colour.
25. `noShakeWithTheSettingOff` proves that at least one of the two guards on the setting works, never the first alone;
    switching the setting off part-way through a shake has no key.
26. `arm-look` has one row, so its grey-box run happens only in a full grey-box run; a creak could play twice if a
    joiner's clock stepped back across a squeeze's warning (not checked whether it can).
27. A builder's report said the highest spray drop is "well above the horizon" in the near picture; it is below the
    horizon line, over the sea. The drops in the far picture are about 15 to 30 pixels across. Both far pictures look
    straight at the drops, so they do not show whether a player looking elsewhere would notice.
28. The filter used to measure the groan's energy above 150 Hz is mislabelled in the check; the measure is still valid.
29. In `arm-look` the moved third cargo barrel now stands about 1.66 m from place 1's rail point, inside the sweep;
    whether any key reads it was not checked. The six earlier arm pictures were not retaken.
30. The spray's sight-line key uses drop centres and a nominal eye, ignores the boat's pitch and roll, and samples at
    "no earlier than" its three times.
31. The real-voyage key in `full-run` checks only that an arm appeared, not that it appeared on time (planned 29.79 s,
    appeared 29.80 s in the one run recorded), and on the 40 s voyage. The full-length `arm-voyage` row added after the
    whole-branch review does check the time (section 3).

**How the code is put together**
32. The arm timeline's event table is a public array anything could change.
33. The shove and the knock-back fall back to different directions when two points coincide (cosmetic).
34. `Game/Scenarios/FistScenarios.cs` reached 907 lines (the punch check later moved to its own file, which is about 860).
35. *Since dealt with:* the punch's aim allocated once per call; the arm work replaced it with index loops.
36. The punch's aim reads a prop's drawn position, the host its physics body; harmless at 1.8 m against 3.5 m.
37. The flash's material is made once per player view and never destroyed (one per scene).
38. A listener on an arm's landing that removed arms would change the list while the host walks it; none does.
39. A Nibbler that is kinematic, free and held by nobody would be dazed where it stands by a throw (no road to that state
    was found).
40. A punch at an arm the host no longer knows is accepted as a miss at distance 0 (older code).
41. When the session ends, the arms' "left" listeners see a half-cleared list; an arm id that left could come back as a
    new arm if a joiner's clock ran ahead (no road found); an ignored new arm appears later with all its due landings at
    once; a punch is judged by the host's clock when it arrives, not when it was thrown.
42. The arm's drawing copies a private end-time function from the arm's logic instead of sharing it.
43. Stopping a long sound checks which clip a source plays, not which arm owns it; with at most two arms it cannot stop
    the wrong groan, with three it could. The creak's stop has no key.
44. A visit that falls due in the very physics step the boat stops sailing can start and be removed one step later: a
    start and a removal, nothing lands, at most one frame of warning.

**Rules and balance, for you**
45. The cap of 5 m/s up lets a bad host message lift a player 0.9 m, over the side; 3.5 would stay under the 0.8 m rail.
    Only a wrong or dishonest host can send more than 2.5.
46. A knock every frame would keep lifting a player (about 2 m in a second); two sweeps a few frames apart give about
    0.44 m. Nothing sends repeated knocks.
47. A knock is refused while ashore, right for stage 1, but it would silently drop the tavern's whack when that is built.
48. A punch at least every 5 s keeps a Nibbler from ever walking (section 6).
49. The one unexplained missed punch (on a trial knock speed never committed) has a likely cause by reading: a crate or
    other loose thing nearer in the cone took the punch. The check's diagnostics report the kind picked but not which.
50. The host's punch rule has no "ashore" refusal; distance covers it (the tavern is 60 m above and 20 m aside).
51. A dishonest joiner can name any free prop within 3.5 m of where it says it is, and punch every 0.55 s (as designed
    and ruled).
52. For an arm hit the host reports the punch point nearest the puncher's body, so in other windows the flash can sit up
    to 0.4 m off.
53. A loose thing or a Nibbler nearer than a punch point takes the punch meant for the arm; no check shows it.
54. A punch at an arm that is leaving, or after the boat has stopped, is still counted as accepted, spends the gap and
    is shown as a swing at nothing.
55. A two-arm visit can arrive as one arm when an arm that has let go is still sliding off or still holds the visit's
    first place; rare on the full voyage, likelier on the shortened one. Never run.
56. With a pinned seed (`-seed n`), voyages that share a visit count draw the same plan (voyages two and three both at
    149.9 s, place 1). Only seeded runs.
57. *Since dealt with:* the session's end cleared the arms without saying they had ended; every window now raises an
    arm's "left" event on that road too (in the code; no key runs it).

**How it looks and sounds**
58. Windows can disagree on a joiner's punch (section 7).
59. The first-person fist is part of the world: with your face against a barrel or the rail the mitt cuts into it; below a
    field of view of about 62 degrees it starts below the screen edge.
60. The mitt overlaps the prompt line ("Bring a tool to fix this hole") during the jab, and the flash covers a Nibbler's
    whole face.
61. The grey-box fist sphere casts a shadow; the first-person fist and the flash do not.
62. A punch thrown with the eye inside a thing's collider draws the flash at the eye; on an off-centre collider the line
    to the centre can stop short and fall back to the nearest point.
63. Other windows estimate the puncher's eye from the drawn sailor, so the flash can sit a little differently in each.
64. By a reviewer's arithmetic the punch points sit about 0.13 to 0.15 m above the drawn arm in its grip, so flashes show
    slightly above it; in the squeeze and the flinch the points stay within about 0.24 to 0.35 m of the drawn arm.
65. From the pictures: in the grip the outboard part is a squared pipe-elbow standing about 0.5 m above the gunwale; with
    art the suckers are almost never visible from the deck; in the squeeze the arm arches off the deck, which reads more
    as rearing than pressing; the leaving still reads as an arm hanging on; the warning patch is an opaque hard-edged
    charcoal disc with white dots that reads as an object or a hole, not disturbed water.

**Fragile spots in the arm's code** (a fresh builder's reading of the whole file, Task 5's fourth fix round; by reading,
none seen in a run; left as they are)
66. The host raises its own events for an arm (which the drawing and sounds hear) before it sends the message to the
    others. Anything started from inside such an event, a new visit say, would reach second windows before the message
    that caused it, and a second window could briefly hold two arms at one place. Nothing does that today; the schedule
    starts visits from the clock.
67. A window that does not know an arm and hears about it mid-visit takes it as starting, however old it is. Its
    start is announced late, and every landing already past is shown at once on the next frame: a second window would see
    a slam and sweeps go off together. No road to this was found with ordered, reliable messages.
68. A new arm that a window ignores because it already knows two is not logged anywhere. That window's player could be
    thrown by an arm it never draws and cannot aim at. No road to this was found either.
69. A window can signal an arm's end while the arm's recorded kind of end is still "none" (when it drops the arm to make
    room, or its own clock reaches the end, before the host's word arrives). Anything listening that reads the kind of
    end would read "none"; the host's later message about that arm is then ignored. It needs the make-room road or more
    than 1.5 s of lag.

**From the whole-branch review** (by reading or arithmetic; left as they are)
70. With two arms at places 1 and 2 at once, the two sweeps overlap in a lens about 0.36 by 1.7 m round the middle of the
    deck, where the two knocks nearly cancel and both tips are in reach. Arithmetic; never run.
71. The creak can play a second time for one squeeze, which item 26 left open: a second window's shared clock steps back
    when it is more than about 0.5 s ahead of the host's, for example after a host hitch of about a second, and the
    squeeze's warning then begins again there. Its landings cannot happen twice. By reading.
72. Listeners attached in the arm's logic and the punch are never detached (harmless while those objects live as long
    as the game does); the arm's id counter is not reset between sessions (ids only grow); a shake can outlast its arm
    by half a second.
73. The reviewer's pick of earlier deferred items worth doing before a first session with more than one player: log an
    arm that a full window ignores (item 68); cap the upward knock at 3.5 m/s so no message can lift a player over the
    rail (item 45); watch in play for loose things the sweep throws into the punch line (item 53).

**From the re-review of the fix wave** (by reading or arithmetic; left as they are)
74. The full-voyage check counts a squeeze on an already-large hole with no fix as a hit on its spot (ruling 34).
75. In a second window the sweep's whip can play for an arm that was beaten off within one lag of 8, 16 or 24 s, and
    can play again if that window's clock steps back (the creak has both roads already); the whip is stopped when the
    arm leaves the window, not when it ends, so it can sound over the squeal for up to a second. By reading.
76. A player thrown by the slam gets the grunt but only the slam's shake: the weaker shake of the knock is dropped while
    the stronger one runs. By arithmetic, a knock 0.2 to 0.25 s after a slam loses a tail of shake strength under 0.07.
77. The count of sounds the scene builds (`CodeSounds.ClipCount`) is a number kept by hand; a tenth sound added
    without being built up front would be caught only if the `arm-look` check plays it.
78. Being thrown while punching and then carrying on is measured, not asserted (ruling 33).

## 9. The final run

**Which commit each result covers.**
- The earlier full run (below, 49 rows each way) ran on `f71d98d`.
- After the whole-branch review, the last fix wave made four commits with code: `4c94e9c` (the sweep's sounds and the
  thrown player's cue), `ac119ed` (the arm a target wherever you stand), `21b0066` (the sounds built when the scene
  starts) and `63846e7` (the checks for all of that and the new `arm-voyage` row).
- The new full run (50 rows each way) ran on `63846e7`. Only documents changed after it: this document, the design's
  status line and two marked sentences in its section 5.5, and `CLAUDE.md` (in two document-only commits, the second
  after the re-review of the fix wave).

**The new full run, on `63846e7`**, on this PC, one after the other, by the agent of the last fix wave:
- EditMode tests: `passed=143 failed=0 total=143`.
- Build: `OK: build`; the build log has no line with `warning CS` or `error CS` (the same caveat as below about whether
  the log would print them).
- `all` with art: `ALL DONE: passed=50 failed=0 total=50`, 43 min 59 s from start to end (the rows' own times add up to
  44.0 min). `arm-voyage` 352 s, `full-run` 185 s, `arm` 163 s, `arm-plan` 156 s, `arm-look` 64 s.
- `all -Greybox`: `ALL DONE: passed=50 failed=0 total=50`, 43 min 50 s (rows' own times 43.9 min).
- No row failed in either run, and nothing was rerun.
- `arm-voyage` in grey box: appeared 68.44 s under way (planned 68.44 s), landings at 4.00, 9.02, 13.22, 17.02, 21.20,
  25.02, 29.22 s after it appeared, arrived at 300.03 s, paid 200, no error; the Nibbler punched 15 times and was never
  thrown by the arm. Two of the three squeezes moved the hull spot a step; the third landed on a hole the Nibbler and
  the first two had already made large. With art in the same full run all three landed on an already-large hole (see
  section 3). The far-rail puncher in `arm` was not swept in either look (0 knocks; first sweep at 9.02 s both ways).
- Other Unity processes on this PC throughout both runs: the same three small `unity.exe` processes (about 112 MB each)
  and five `AuraForUnity.exe` processes, none of them this project's; nothing of them was touched.

**The earlier full run**, all on commit `f71d98d`, the last commit with game or check code before the whole-branch
review (it holds the two changes of rulings 24 and 25). On this PC, one after the other, by the agent that wrote this
document first:

- EditMode tests: `passed=143 failed=0 total=143`.
- Build: `OK: build`. The build log has no line with `warning CS` or `error CS` (as on the last branch, nobody has
  confirmed the log would print compiler warnings, so "none found" may not mean "none").
- `all` with art: `ALL DONE: passed=49 failed=0 total=49`, 38 min 39 s from start to end (the rows' own times add up to
  38.7 min). `session-end-clean` 104 s, `full-run` 185 s, `arm` 163 s, `arm-plan` 156 s.
- `all -Greybox`: `ALL DONE: passed=49 failed=0 total=49`, 38 min 6 s (rows' own times 38.1 min).
- No row failed in either run, and nothing was rerun.

Before those, the two changed rows alone, on the same build: with art `full-run` 188 s and `session-end-clean` 101 s,
both passing; in grey box 186 s and 82 s, both passing. In those two runs the second window was still ashore when the
host ended the session mid-fade (its fade was 69% and 70% of the way to black).

**The two `session-end-clean` races.** The row failed once in Task 5 (the jam knocked out before the check read it) and
once in Task 7 (the second window had already faded fully to sea before the host ended the session). Each cause was
found by reading, and each was changed (rulings 22 and 24) without changing what the row checks. After the first change
the builder of the schedule (Task 7) recorded four passes and one failure from the second race; after the second change it passed in the
four runs above. That cannot show a rare failure gone. `nibbler-struggle`, which failed once in four full runs on the last branch, passed in
both.

**Other Unity processes on this PC.** Throughout: three processes started as `unity.exe mcp` from the user's Unity
folder (none had this project open). Before the first build, a Unity editor was running another project's tests
(`C:\PFS\projects\catfishing`); the build waited until it had exited. Another run of that project's tests started 3 s
after the art run ended and ran for the first minute of the grey-box run (00:12:01 to 00:12:55); it may have slowed the
first rows of that run, which all passed. Nothing of either was touched.

Earlier full runs on this branch: none that the build's records mention. The builders ran the rows their tasks touched, each with art and in grey box,
and the regression rows their briefs named.

## 10. Existing checks that changed, and keys never shown failing

**No check that existed before this branch changed what it asserts.** One key this branch itself added was changed on
purpose after the whole-branch review (the last rows of the table). `session-end-clean` changed its setup (ruling 22)
and one wait (ruling 24); `full-run` changed its time limit (ruling 25); both gained keys:

| Check | Change | Old | New |
|---|---|---|---|
| `session-end-clean` | the voyage-two Nibblers go in the sea at cast-off (setup only) | they walked the deck | in the sea, 30 s from coming back |
| `session-end-clean` | first step: the host's wait for the joiner's signal | at most 1 s | at most 0.3 s |
| `session-end-clean` | new keys `noArmAfterSessionEnd`, `newSessionVoyageOneHasNoPlan`; new values `armsBeforeSessionEnd`, `newSessionPlanVoyage`, `newSessionPlanCount` | | true; 1, 1, 0 |
| `full-run` | new keys `armPlanVoyageOneEmpty`, `armPlanVoyageTwoHasOne`, `armPlanClearedBySailAgain`, and the measurement `armMeetsARealVoyageTwo` (a new solo session at the end) | | true |
| `full-run` | time limit | 240 s | 300 s |
| `arm` (new this build) | time limit | 240 s | 300 s |
| `arm` | after the whole-branch review, a deliberate change to a key this branch added: `armPunchedOnlyFromInsideItsSweep` replaced by `armInReachIsATargetBeyondItsSweep`; in that visit the host now punches from the far rail, and the row reports whether the first sweep throws it (`farRailPuncherKnocksTaken`); new measurements of the slam's and the knock's shakes together | the far rail gives no arm; inside the sweep gives it | both positions give the arm; a punch from the far rail takes a point; 0 knocks |
| `arm-look` | after the whole-branch review: new keys `sweepTellSound`, `sweepLandSound`, `clipsBuiltBeforeTheFirstWarning`; `armClipsAreAudible` also covers the whip, the swish and the grunt | | true |
| `knock-back` | after the whole-branch review: new keys `knockedPlayerHearsAndFeelsIt` (both windows), `swimmerHearsNothing` | | true |

Six rows were added: `knock-back`, `punch`, `arm`, `arm-look`, `arm-plan`, and after the whole-branch review
`arm-voyage` (44 rows before, 50 now). EditMode tests went from 110 to 143; the last fix wave added none.

**The keys added after the whole-branch review, each shown failing under its own deliberate break**, all in grey box
(one build held the breaks in separate code for `arm-look`, `knock-back` and `arm-voyage`; a second build held the
other two): `sweepTellSound` (the whip only before the first sweep: one whip, false); `sweepLandSound` (no swish: none,
false); `armClipsAreAudible` (the whip filled with zeros: peak 0, false); `clipsBuiltBeforeTheFirstWarning` (the build
up front not called: 0 clips built at the start, 7 by the first visit, false); `knockedPlayerHearsAndFeelsIt` (the cue
not attached: no grunt, no roll, false in the thrown window); `swimmerHearsNothing` (the cue raised before the swimming
test: one grunt for the swimmer, false); `armInReachIsATargetBeyondItsSweep` (the inside-the-sweep rule put back: the
far rail gives nothing, false); `armAppearsOnTime` (the plan's seconds counted twice as fast: appeared at 34.23 s against
68.44, false); `warningIsSeenAndHeard` (no groan: false); `leftAloneItSqueezesThreeTimes` (it lets go after two
squeezes: false). `fullVoyagePlanIsOneVisit`, `voyageArrivesAndPays` and `nibblerAndArmShareTheVoyage` needed no break
(the last is a measurement).

**Keys never shown failing under a break of their own:**
- `crewMemberNotATarget` (`punch`): nothing in the aim can name a player, so there is no break to make. It failed under
  two other breaks for other reasons, with no player aimed at.
- `heldThingStaysInHand` (`knock-back`): no break. `joinerPinnedAtTheFarRail` and `joinerKnockSeenOnHostM` were marked
  "none needed" but did fail under the half-knock break.
- `pointsForTwoPlayers` (`arm`): "none needed" (the unit tests pin the points); it failed incidentally under another break.
- `newSessionVoyageOneHasNoPlan` (`session-end-clean`): marked "none needed", but it does fail under "the run flow passes
  voyage + 1".
- `lonePuncherMeetsASweep` (`arm`) and `frameMsWithTheArm` (`arm-look`): measurements, with no pass mark to fail.
- Halves of keys that cannot fail in one window or one look: the host's half of the "every arm that left was announced"
  key (the host never needs to make room or flush); the joiner's half of `resetClearsThePlanAndTheArms` (a joiner holds
  no plan) and of `armGoneWhenArrived` under its named break; the grey-box half of `fistIsTheSailorsHandUnlessGreybox`;
  `swingGoesForward`'s sideways break in grey box (shown failing in grey box under a different break instead).
- `noShakeWithTheSettingOff`: its named break alone cannot fail it; the break shown failing ignores the setting in both
  places that read it.
- `swimmerInReachIsNotSwept`: fails only under the widened break (ruling 15).

## 11. The pictures

In `docs/art/review/fists-and-the-arm/`, each with art and in grey box (22 in all), taken by the checks on this PC in a
1600 x 900 window. Each was opened and looked at for this document. None shows this PC's network address (it is drawn
only on the dock panel, and every picture is at sea); the only words in any are "Development Build" in the corner and,
in the two `punch-fist` pictures, the existing prompt "Bring a tool to fix this hole".

| Picture | What is in it | Still how the game looks? |
|---|---|---|
| `art-punch-fist` | Down the deck from the stern: a big red mitt with a pale cuff comes in from the bottom right, filling much of that quarter; a pale yellow disc (the flash) covers the purple Nibbler's face at the crosshair; the prompt line crosses the mitt's top edge | Taken before the flash's last placement change (decision 14). The Nibbler's flash moved from 0.237 m to 0.209 m from its centre, so it may now sit a few centimetres from where it is drawn here. Otherwise current |
| `greybox-punch-fist` | The same view in primitives: a blue sphere (the grey-box fist) lower right, a pale yellow disc on the purple Nibbler capsule | Same caveat |
| `art-punch-seen` | From the other window: the red-striped sailor faces the camera with its own right arm thrust forward, mitt in front of its chest; a pale disc on the deck at a red bung | Same caveat (the bung's flash moved by about 1 cm) |
| `greybox-punch-seen` | The red capsule with its hat and a small blue fist sphere at its side; the disc on the deck at the bung | Same caveat |
| `art-punch-barrel` | Two cargo barrels in the starboard bow corner; the flash on the left barrel's near side under the lid's rim; the red mitt bottom centre; the joiner's blue-striped sailor at the right edge | Current |
| `greybox-punch-barrel` | Two tan cubes; the flash on the left cube's top face near its front edge; the host's blue fist sphere and the joiner's capsule | Current |
| `art-arm-warning` | Over the port rail: a dark disc with white bubbles on the water beside the hull, and a column of white spray drops above it, below the horizon line; a barrel and a bung on the deck at left | Current |
| `greybox-arm-warning` | The same on the grid sea; a tan cube at left | Current |
| `art-arm-warning-far` | From the far rail: the near wall fills the lower third; eight white drops hang above it against the sea; the top edge of the dark disc just shows over the gunwale | Current |
| `greybox-arm-warning-far` | The same in grey box; the drops brighter on the dark sea | Current |
| `art-arm-up` | A tall dark-purple tapering column of stacked rings with white sucker dots, rising out of the patch far above the rail | Taken before the spray (the spray shows only in the warning, so this is unaffected) and before the third barrel was moved in that check (not in view). Current |
| `greybox-arm-up` | The same, blue | Current |
| `art-arm-grip` | The arm comes over the port gunwale in a thick squared bend and lies across the deck, tapering to a rounded tip about halfway across; a barrel by the planks, two buckets | The barrel shown stands where the check put it before it was moved (a check layout, not the game). Current as a look |
| `greybox-arm-grip` | The same, blue, with a tan cube | As above |
| `art-arm-sweep-tell` | As the grip, but the last third raised and hooked back, the tip standing up | As above |
| `greybox-arm-sweep-tell` | The same, blue | As above |
| `art-arm-squeeze` | The whole arm flushed red, fatter, bunched toward the rail, arching off the deck | As above |
| `greybox-arm-squeeze` | The same, red | As above |
| `art-arm-flinch` | At the starboard rail: the deck part pale pink, pulled back toward the rail; the part over the gunwale keeps its colour; two barrels, bungs and tape at the bow | Current |
| `greybox-arm-flinch` | The same, the deck part pale lilac on a blue arm | Current |
| `art-arm-leaving` | Over the port quarter: the arm's last part going down the outside of the hull, its tip hooked over the gunwale; the squeezed hole's dark ring low on the wall; a barrel and the planks at left | Current; a still cannot show the slide, and it reads as an arm still hanging on |
| `greybox-arm-leaving` | The same, blue | Current |

No picture was retaken for this document: none is wrong about how the game looks now beyond the small flash shift noted.

## 12. Stage 2, left for later

- **Health and being out cold**: the slam and the sweep take health; at none you are out cold for 10 s.
- **Bites**: the lunge, coming back angry from a throw or a jam, the bite for holding one too long or pulling one out.
- **The barrels and the wobble**: the drink that heals, and the mild sway at sea with its off switch.

Until bites give it a price, the punch as built is a new easy way to keep a Nibbler quiet (section 6).
