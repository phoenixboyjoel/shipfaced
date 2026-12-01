# Fists, the arm, health and the barrels: design

Date: 2026-11-29. Status: **approved by Joel on 2026-11-29 ("Approve and build"). Stage 1 (section 6) is built on
branch `feature/threats-health-drinking`, not merged and not played by a person (Joel has not said whether he played
it). Stage 2 is built on branch `feature/hurt-and-barrels` (cut from `feature/threats-health-drinking` at `fbabc60`),
not merged and not played by a person.** The calls made during stage 1's build and after its whole-branch review are
marked "[Call]" in section 5.5. Where stage 2's plan changed what a section says, a sentence marked "[Stage 2 ruling]"
says so. Stage 1 is planned in `docs/superpowers/plans/2026-11-29-fists-and-the-arm.md`; what was built, decided and
measured is in `docs/superpowers/plans/2026-11-29-fists-and-the-arm-rulings.md`. Stage 2 is planned in
`docs/superpowers/plans/2026-11-30-hurt-and-the-barrels.md`; what was built, decided and measured is in
`docs/superpowers/plans/2026-11-30-hurt-and-the-barrels-rulings.md`.
Stage 1's branch was cut from `feature/first-play-tuning` at `9bb0131`.

Joel asked for this design on 2026-11-28 and went to bed before it was written, so there was no conversation: every
choice below that is not in his own words is Claude's, made alone. Words marked **[Joel]** are his. Words marked
**[Call]** are Claude's, for him to confirm or reverse. Section 12 lists the calls that matter most, in order.
Every number is a starting value to tune after he plays, not a result.

## 1. Why

Joel played alone on 2026-11-28, the first time a person played the game. His words:

- **[Joel]** "the Nibblers are incredibly non threatening right now"
- **[Joel]** "holes arent just randomly springing in the boat, we should add a few more things that can spring holes
  in the boat like a kraken tentacle that you need to punch several times to get off the boat ... A little more sea of
  thieves esque"
- **[Joel]** "we need to live up to the name Shipfaced more, so there should be drinking alcohol to recover health.
  Well what depletes health? We need to have the Nibblers have a chance to attack players too, or add a new mob or two
  that attacks players."
- **[Joel]** "We dont have to throw everything at players on voyage #1"

The tuning pass built the same day (branch `feature/first-play-tuning`, not yet played) quickened the start and made a
held Nibbler struggle free. Its reviews also found six ways a player can still keep a Nibbler from ever punching, three
of them cheap: throw it back the moment it returns, jam it straight back into a hole, or shove it off its spot. This
design is where those get a cost.

## 2. Goals, what is left out, and what would make it a failure

**Goals**
1. A second thing makes holes, and the crew gets rid of it with their fists.
2. A player can be hurt, and what happens then is short and funny, not a punishment.
3. Drinking from the barrels is how health comes back, and everyone can see who has been drinking. That is the name.
4. Keeping a Nibbler quiet by throwing, jamming or shoving it costs something.
5. Voyage one stays simple: no arm, and no bite the player did not bring on. Each later voyage adds a little (5.6).

**Not in this design:** the seagull (main design section 8); sharks, pirates, storms, reefs; new kinds of Nibbler; an
arm that grabs a player or steals a prop; feeding the kraken loot; the shop; the tavern's second stage (bottles,
whacking and drinking in the bar); voice; finished models or bought sounds; any change to the pay.

**It would be a failure if:**
- A knocked-out player is out long enough to be bored. More than about 15 seconds is too long.
- Health can end a voyage, or put a lone player in a hole they cannot climb out of. Only sinking loses a voyage.
- A crew member can hurt, stun or stop another crew member at sea.
- The wobble makes anyone feel ill and they cannot turn it down.
- Repairs become impossible while the arm is aboard.
- Voyage one alone becomes frantic (the tuning design's own test).

## 3. What the earlier designs said, and what this changes

| Earlier design | It said | This design |
|---|---|---|
| Main, section 6 | The kraken comes at boat tier 4 and up: "tentacles grab players and props, crush fixtures, open large holes" | One arm visits the dinghy from voyage two. It grips, squeezes one spot and sweeps the deck. It does not grab players or props. **[Joel]** asked for it now; the full kraken stays where the main design put it. |
| Main, section 8 | A dead player comes back as a seagull until the next port | Nothing kills. At no health a player is out cold for a few seconds and wakes. The seagull is not built and stays the plan for real death. **[Call]** |
| Main, section 3 | "Holes grow only when re-hit, never on a timer" | Kept. The arm's squeezes are hits, each with a warning, and it leaves after three. |
| Main, section 6 | "Every threat has an audio tell before it acts" | Kept, with sounds made in code like the Nibbler's giggle. No sound files exist and nothing may be bought. |
| Tavern, 6.4 | Whacking: **[Joel]** "Bar only. No damage." "At sea the whack key does nothing." | At sea the same key punches creatures and loose things. A punch does nothing to a crew member. **[Call]** This keeps his "bar only" for players hitting players, and gives the arm something to be punched with. |
| Tavern, 6.5 | **[Joel]** "the wobble is a joke, not a handicap". "At sea the level is 0. **[Call]**" | The wobble exists at sea, from drinking at the barrels. It is still a joke: it never blocks or delays a key. The "level is 0 at sea" line was Claude's call, and this reverses it. **[Call]** |
| Tavern, section 2 | It has failed if "a player can be hurt ... in the bar" | Kept. There is no health in the tavern. |
| Tuning, section 3 | After any release a Nibbler rests 4 to 8 s; thrown overboard it is gone 30 s, jammed 20 s, "as today" | A Nibbler that comes back from the sea or out of a hole comes back angry (5.2). A shove off its spot now buys the short rest, not the full one. |

## 4. How these parts work today

Read from the code on 2026-11-29 by a read-only survey; nothing was run. Paths are under `game/Assets/Shipfaced/`.

- **Nothing can move or hurt a player.** Each window owns its own player (`Game/PlayerController.cs`). Other players
  are drawn without a collider (`Net/PlayerSync.cs:199`) and the 30-a-second position report
  (`PlayerStateMsg`, `Net/Messages.cs:26`) has no spare field. A knock-back has to be a message that the victim's own
  window applies. The tavern design foresaw this ("a new kind of message: the host telling one player to move").
- **Keys.** F, Q and R are free. E climbs the ladder from the water, uses a hole or a held bucket, or hooks a
  floater; left click grabs or drops, right click throws, G is the harpoon, Tab the settings.
- **Use** works on a hole spot or a held bucket only (`Game/Carry.cs:152-175`). There is no "use the thing in front
  of you" for a loose object, and E cannot be aimed at another player at all: they have no collider. With empty
  hands, a press of E near a leaking hole is used up by the hole even when nothing comes of it
  (`Game/Carry.cs:171-174`). A player holds one thing at a time.
- **Damage to the boat** is one host call, `SimSync.HostHit(siteId)` (`Net/SimSync.cs:100`), against four fixed spots
  (`Sim/Dinghy.cs:11`). Only the Nibbler calls it. A fix on the spot soaks up hits first (tape 1, paste 2, bung 2,
  plank 3).
- **A timed event at sea** already exists in one shape: the salvage crates. Pure rules draw a seeded schedule
  (`Sim/SalvagePlan.cs`), the host counts real seconds under way and spawns each entry as its time passes (`Game/SalvageCrew.cs:79-119`),
  and joiners are told by a roster message. Under the automated checks the schedule is off and a check places things
  itself. Nobody can join mid-voyage.
- **The Nibbler** has six phases (hiding, walking, winding up, held, overboard, jammed), no hit points, and is an
  ordinary loose thing to the carrying code. Its giggle is five chirps built in code (`Game/Nibbler.cs:220-249`).
- **The three barrels** are loose props 0 to 2: a 0.6 m body of 12 kg, drawn as the tavern barrel. Nibblers hide
  beside them. They do nothing else.
- **The sailor** is thirteen rigid parts posed by code (`Game/Sailors.cs`). Nothing swings an arm, and a player does
  not see their own body in first person.
- **The screen** is plain drawn text. The "Camera shake" setting exists and nothing reads it.

## 5. What the player gets

### 5.1 The punch

- **F** with empty hands throws a punch. One punch every 0.7 seconds. It reaches 1.8 m and takes the nearest thing
  within 20 degrees of where you look. (The tavern's whack numbers, so the bar can reuse the rule later.)
- What a punch does, by what it lands on:

| It lands on | What happens |
|---|---|
| The arm (5.5) | One point off the arm. It flinches. |
| A Nibbler loose on deck | It is knocked about 2 m away, loses a wind-up or a lunge if it was in one (an angry one stops being angry), is dazed for 1 second, then takes the short rest (4 to 8 s). |
| A loose thing lying free | It is shoved, about as hard as a gentle throw. |
| Anything in someone's hands, jammed in a hole, or in the water | Nothing. One player cannot knock a Nibbler out of another's hands. |
| A crew member | Nothing. |
| Nothing | The swing and its sound, nothing else. |

- With something in your hands F does nothing **[Call]**: to fight you have to put the tape down.
- **What you see and hear.** You see a fist jab into view (your own body is still not drawn, so this is one hand
  borrowed from the sailor). Others see your sailor swing its right arm. A hit has a thump and a small flash at the
  point of contact; a miss has a whoosh.
- **Who decides** **[Call]**, as the tavern design ruled for the whack: the puncher's own window picks what it hit,
  because it sees what the puncher sees. The host refuses only what cannot be true by its own records (more than 3.5 m
  away, the 0.7 seconds not up, hands not empty, the puncher out cold or in the water) and then applies the result.

### 5.2 Nibblers bite

A Nibbler can now go for a player. A bite always has a warning, and takes one point of health.

- **The lunge.** The Nibbler runs at a player at 3 m/s (it walks at 1.6; a player walks at 4), stops within about a
  metre, growls and shakes for 1 second, then snaps. If the player is more than 1.5 m away when it snaps, it misses
  and falls over dazed for 1 second. A punch at any point in the lunge knocks it away and ends it. If it has not
  caught up after 4 seconds it gives up. Hit, miss or given up, it then takes the short rest and goes back to the
  hull. So a lunge can be outrun, and running from one keeps the Nibbler off the hull for a few seconds at most.
- **When it lunges:**
  1. **It comes back angry.** A Nibbler that returns to the deck from the sea or from a hole, by any road, lunges at
     the nearest player on deck before anything else: swum back, hooked back early, popped out after its 20 seconds,
     or knocked out of the hole by a hit. While angry it cannot be grabbed. (The main design already says a jammed
     Nibbler "pops out angry".) A player who pulls a jammed Nibbler out by hand is bitten on that hand at once: one
     point, and it drops, dazed, its anger spent.
  2. **It bites the hand that holds it.** When a held Nibbler struggles free after its 4 seconds, the holder loses one
     point. Throw it or jam it inside the 4 seconds and there is no bite.
  3. **Of its own accord**, from voyage four **[Call]**: each time a Nibbler finishes a rest there is a chance it
     picks a player instead of a spot on the hull. One in five on voyage four, one in three from voyage five. Never
     on voyages one to three.
- **A shove off its spot** during the wind-up (older behaviour: it took a full rest) now buys the short rest, the same
  as a grab or a punch. So every way of stopping a punch buys 4 to 8 seconds, and only the sea (30 s) and a hole
  (20 s) buy longer, and those send it back angry.

### 5.3 Health, and being out cold

- Every player has **5 points** of health, full at the start of every voyage. Health does not come back by itself.
- It is shown as five pips in the top-left panel, and the screen edge flashes red when you lose one.
- **What takes it:** a bite (1), a struggle bite (1), the arm's sweep (1), being under the arm when it slams down (2).
  Nothing a crew member does takes it.
- **At no health you are out cold** for **10 seconds**. You fall flat, drop what you hold, and watch the deck from
  where you lie. You cannot move or act. Then you wake with 2 points.
- **A crew member can bring you round sooner**: E held for 2 seconds while looking at an out-cold sailor within 2 m,
  whatever is in their hands. You wake with 2 points. Other players cannot be aimed at today, so this is judged from
  where each window last heard the sailor was, and the host checks the distance.
- While you are out cold, and for 3 seconds after waking, nothing can hurt you. A sweep can still knock an
  out-cold sailor across the deck or over the side.
- A Nibbler does not lunge at an out-cold player or a swimmer. With nobody to lunge at, it goes to the hull instead.
  **[Stage 2 ruling]** As built, an angry Nibbler with nobody to lunge at first takes the short rest (4 to 8 s), as every
  other spent anger does, and then goes to the hull.
- **If you go into the sea while out cold** you wake at once, swimming, with 1 point **[Call]**. Cold water.
- Waking does not clear the wobble (5.4).
- Nothing about health ends a voyage, changes the pay, or follows you to the next voyage. If the whole crew is out
  cold, the boat is simply unattended for a few seconds.
- In the tavern there is no health: nothing is shown and nothing can change it.
  **[Stage 2 ruling]** As built, whenever the boat is not sailing (at the dock, on arrival, on sinking, after a reset)
  every player is made full and awake at once, so nobody reaches the pay screen lying down.

What the top-left panel gains (placeholder look; the words on screen are Joel's to write):

```
 voyage  [=========>          ]
 flooded 12%
 health  o o o . .              <- three of five left
```

### 5.4 The barrels

- **E** while looking at a barrel within 2 m, with empty hands, takes a **swig**. It takes under a second. This must
  work beside a leaking hole: two of the barrels start within about a metre of one (5.7).
- A swig gives back **2 points** of health, up to the full 5, and raises your **wobble** by 1.
- Each barrel holds **4 swigs** a voyage: 12 for the boat, whatever the size of the crew **[Call]**. An empty barrel
  sounds hollow and gives nothing. All three are full again at the next cast-off.
- You can drink at full health. You just get the wobble.
- A barrel jammed into a hole cannot be drunk from. A barrel that goes over the side takes its drink with it until
  someone hooks it back. So using a barrel as a plug, the worst repair, now also costs the crew its drink.
  **[Stage 2 ruling]** As built, a barrel in someone's hands cannot be drunk from either; it must lie free on the deck.
- Nibblers still hide beside the barrels, so going for a drink means walking up to one.
- **The wobble** is the tavern design's, unchanged in its rules: a level from 0 to 5, falling by 1 every 30 seconds.
  **[Stage 2 ruling]** As built, the 30 s count starts when the level leaves 0 and a swig does not restart it, so a
  second swig late in the count buys little extra time at the higher level.
  - The drinker's view tilts from side to side and bobs, walking drifts a little off line, and now and then a hiccup
    hops them. All of it grows with the level. The view rolls; it does not turn. The crosshair goes on pointing at
    exactly what a punch, a throw or a grab will take. **[Stage 2 ruling]** As built, the hiccup lifts the drinker's
    view, not their body (a real hop would lose a jump pressed in that moment); others see the drawn sailor hop.
    **[Stage 2 ruling]** As built, the crosshair points in exactly the direction the game aims, but the bob and the
    hiccup move the drawn view and not the eye the game aims from, so at level 5 the drawn crosshair sits up to about
    0.03 m above or below that line, and up to about 0.03 m more above during a hiccup (by arithmetic); measured as a
    distance over 3 s, 0.030 m in both looks in the full runs and 0.051 m in one earlier grey-box run.
  - Others see the sailor sway and hiccup.
  - **[Joel]** "a joke, not a handicap": it never blocks or delays a key, and it never changes what a punch, a throw
    or a repair does.
  - The level is 0 at every cast-off. **[Stage 2 ruling]** As built, it is also 0 the moment the boat stops sailing.
  - A comfort setting with three positions, full, reduced and off, beside the other comfort settings; default full.
    On "off" the drinker's own view and walking are untouched and others still see them sway.
- The drink has no name on screen until Joel gives it one (the tavern design's rule). See section 10 on age ratings
  before naming it.

### 5.5 The arm

One tentacle comes over the rail, grips the boat and squeezes a hole into it until it is punched off.

**When.** Never on voyage one. The host draws a seeded plan at cast-off, as it does for the salvage crates:

| Voyage | Visits | |
|---|---|---|
| 1 | none | |
| 2 | 1 | |
| 3 | 1 | |
| 4 | 2 | |
| 5 and after | 3 | with four or more players, one visit is two arms at once, one each side **[Call]** |

No visit in the first 60 seconds or the last 30, and at least 50 seconds between visits, counted in seconds under
way on the full 300-second voyage. On a shortened voyage the three gaps shrink in proportion. Under the automated
checks the plan is off and a check starts a visit itself, as with the crates.

**Where.** One of four places on the rail, two each side. Each belongs to the nearest of the four hull spots.

**Its size on deck.** The deck is 3 m wide and 6 m long. The arm lies 1.5 m in from the rail, half the width, and is
about 0.8 m across where it lands. The sweep reaches everything on deck within 2.2 m of the place it crosses the
rail, so the far side of the deck and anywhere further along it are out of reach. The knock-back is the tavern
whack's: about 5.5 m/s along the deck and 2.5 m/s up, away from that place. By arithmetic that lifts a player about
0.3 m, less than the 0.8 m side, so a sweep will usually pin someone against the far rail and only now and then put
them over it.

**It is not solid [Call].** Players, Nibblers and loose things pass through it. It has shapes to punch, in the same
place in every window (they follow from the phase and the time, which every window knows), and nothing else. A
solid arm across half a 3 m deck would trap players against the rail, stall Nibblers, which walk in straight lines,
and cover the spot it is squeezing. Walking through it will look wrong; that is a fault of the stand-in, listed in
section 10.

**A visit, in order.** Each time is when that step's warning starts; the sweep lands 1 second later and the squeeze
1.2 seconds later.

```
 0 s   WARNING   the water beside that rail goes dark and bubbles; a low groan rises
 3 s   UP        the arm rears over the rail
 4 s   SLAM      it lands on the deck. The boat lurches (the camera shakes, loose things near it scatter).
                 A player under it loses 2 and is thrown aside.
       GRIP      it holds on. From here it can be punched.
 8 s   sweep     the tip lifts and curls back for 1 s, then sweeps. A player in the arc loses 1 and is knocked
                 back hard, perhaps over the side.
12 s   SQUEEZE   it tightens and the hull creaks for 1.2 s, then that spot takes one hit
16 s   sweep
20 s   SQUEEZE
24 s   sweep
28 s   SQUEEZE   the third and last. Then it lets go and slides back into the sea.
```

If its spot has a Nibbler jammed in it, the squeeze knocks the Nibbler out, angry (5.2).

A Nibbler caught by the slam or a sweep is thrown like any other loose thing. **Added during the build [Call]:** it
is thrown the way a punch throws it: knocked away, a wind-up lost, dazed for a second, then the short rest. The
first build only set its speed, which a Nibbler's own legs cancelled in a tenth of a second, so a swept Nibbler
twitched half a metre and went on winding up. Cost if wrong: an arm near a Nibbler does the crew a small favour.
**Added after the whole-branch review:** that favour is only half the truth (by reading, not run): a Nibbler in its
wind-up loses its punch, but one that is resting when it is swept (or punched) has the rest it had left (as much as 22 seconds on
voyage two) replaced by the dazed second and the short rest (4 to 8 seconds), so it usually comes back sooner.

- **Punching it off.** The arm has **5 points plus 4 for each player** aboard at cast-off, 24 at most: 9 alone, 13
  for two, 21 for four. Each punch takes one and makes it flinch. At none it lets go at once with a squeal. Beaten
  off before a squeeze lands (the first lands at 13.2 seconds), it never squeezes.

  **Changed during the build [Call]:** as approved this read "3 points plus 2 for each player, 12 at most: 5 alone,
  7 for two, 11 for four", and section 10 said a lone player would need "about ten seconds at the arm". That
  arithmetic was Claude's and it was wrong. The arm can be punched from 4 seconds and a punch takes 0.7, so five
  points are gone by 6.8 seconds: before the first sweep lands at 9 and long before the first squeeze. A crew with
  one person near the arm would never have met a sweep or a squeeze, and "the sweep is the reason not to stand
  still" would have been false. The lone player's 6.8 seconds is arithmetic (five punches from 4.0 seconds, 0.7 apart);
  what a check measured was two players beating a 7-point arm off at 6.8 seconds, also before the first sweep. (An
  earlier version of this paragraph said a check had measured the lone-player figure. It had not.) With 9 points a
  lone player punching
  from the first moment is still at it when the first sweep comes (the ninth punch would land at 9.6 seconds), has
  to step back for it, and can still finish before the first squeeze, by arithmetic at about 10.6 seconds. A bigger
  crew that all piles on still beats it off sooner than that; whether that is right is for play to say. Cost if
  wrong: the arm is too much for one player with a leak to mind; it is two numbers to put back.
- **Left alone** it squeezes three times and goes. A sound spot ends as a large hole. A fix on the spot soaks up the
  squeezes first, exactly as it soaks up a Nibbler's punches.
- **The sweep is the reason not to stand still.** Punch, step back when the tip lifts, step in again.
  **Changed after the whole-branch review [Call]:** an arm in reach can be punched from anywhere, so from against the
  far rail (measured 1.17 m from the tip, 2.52 m from where the arm crosses the rail) the tip can be punched without
  being swept; as first built, a punch from under a metre in front of the tip could miss. Cost if wrong: the sweep is no
  reason to move for a player standing there; stage 2 can widen the sweep or protect the tip.
- **Repairs go on.** The spot under the arm can be fixed while it grips.
- **What it looks like for now.** A stand-in, like the harpoon and the red crate: about eight tapering rigid segments
  moved by code, which is how the style sheet says creatures are built. In grey box, capsules. A finished model means
  a picture-to-3D job that costs credits, so it waits for Joel's yes.
- It does not grab players, steal props, or come in more than two at once. Those are the main design's kraken.

### 5.6 What each voyage holds

| Voyage | Nibblers, alone | Bites | The arm |
|---|---|---|---|
| 1 | 1 | only if you hold one too long, throw one over, or jam one | none |
| 2 | 1 | the same | one visit |
| 3 | 2 | the same | one visit |
| 4 | 2 | those, and 1 rest in 5 ends in a lunge | two visits |
| 5 and after | 2 | those, and 1 rest in 3 | three visits |

The Nibbler numbers are the tuning pass's and do not change. Larger crews get more Nibblers as that pass set out, and
a tougher arm (5.5). So each voyage after the first adds one step: the arm, then the second Nibbler, then lunges and
a second visit, then a third visit and more lunges.

### 5.7 Keys

| Key | Today | With this design |
|---|---|---|
| F | nothing | punch, with empty hands |
| E | climb the ladder from the water; use the hole in front of you or the bucket you hold; hook a floater | the same, and two more things it can be aimed at: an out-cold crew member (hold, to bring them round) and a barrel (press, to swig) |
| everything else | | unchanged |

**When E could mean two things [Call]:** the thing nearest the middle of the view wins, among a hole, a barrel and an
out-cold sailor. Today a hole within reach always wins and, with empty hands, uses up the press even when nothing
comes of it; that has to change, or a player could not drink beside a leak. Nothing else about using a hole changes.
**[Stage 2 ruling]** As built, a hole is one of the things E can be aimed at only when E has something to do there (it
leaks, or it holds a jam and the hands are empty), so an intact hole nearer the middle of the view does not hide a
sleeper or a barrel.

On-screen prompts follow the existing prompt line. Every word is a placeholder in `Game/Copy.cs` for Joel to write.

## 6. Two stages

Each stage is playable, and is planned, built, checked and shown on its own, as the tavern's stages were.

| Stage | What is in it | Why this order |
|---|---|---|
| 1. Fists and the arm | The punch (5.1). A punched Nibbler; the shove's short rest (5.2, last point). The arm (5.5): its plan, its phases, its sounds, the camera shake. The knock-back. No health yet: the slam and the sweep throw players about, and can throw them over the side, but take nothing. | It is the thing Joel named most plainly, it adds a second source of holes, and it needs no other part. |
| 2. Hurt and the barrels | Health and out cold (5.3). Bites: the lunge, coming back angry, the struggle bite, the bite for pulling one out of a hole, lunges of its own accord (5.2). The slam and the sweep take health. The barrels and the wobble (5.4). The comfort setting. | Health is only worth having once something takes it and something gives it back, so those go in together. |

Claude's guess at the size: eight to ten tasks for stage 1 and nine to eleven for stage 2, each about the size of the
crate salvage tasks. A plan will say for certain.

## 7. Approaches considered

**How to build it.**

| Approach | Trade-off | Verdict |
|---|---|---|
| **A. Two stages, the arm first** (section 6) | Each stage is something to play. The first stage has no health, so for a while the arm only throws people about. | **Chosen [Call]** |
| B. Health and the barrels first, the arm later | The name's promise arrives soonest. But the only thing that takes health is a Nibbler's bite, there is still one source of holes, and Joel's clearest request waits. | Not chosen |
| C. A general "threat budget" first, then plug threats into it | The main design's section 6 wants a budget in the end, and storms, sharks and pirates would slot in. But it builds a framework before anyone knows the arm is fun: the mistake the main design's anti-goals name. | Not chosen. The plan for visits (5.5) is written so a budget can replace it later. |

**What happens at no health.**

| Choice | Trade-off | Verdict |
|---|---|---|
| **Out cold for 10 seconds, then you wake** | Short, visible, works alone, and fits the tavern's joke of "coming to" on a leaking boat. Low stakes: nobody is ever out for long. | **Chosen [Call]** |
| The seagull, as the main design says | The funniest and the most work: flying, squawking, dropping things, and a way back. It deserves its own design, and it is a harsh price for a Nibbler bite on a dinghy. | Later |
| Down until a crew member revives you | Good with four; with one it ends the voyage. Deep Rock Galactic and R.E.P.O. do this, both built for crews. | Not chosen |

**Who can be punched.**

| Choice | Trade-off | Verdict |
|---|---|---|
| **Creatures and loose things only** | No griefing at sea. Loses the fun of shoving a friend over the side. | **Chosen [Call]**, from Joel's "bar only" |
| Crew members too, as a shove with no damage | The tavern design's own "later, if the bar shows it is fun and not griefing". The bar has not shown it yet: its second stage is not built. | After the tavern's second stage |

## 8. Where the rules live

As everywhere else in the project: plain rules with unit tests in `Shipfaced.Sim`, apart from drawing and networking.

- **Punch:** reach, angle, the gap between punches, what the host refuses.
- **Vitals:** health, what takes it, out cold and waking, the safe seconds after; the wobble's level and how it falls.
- **The arm:** the plan of visits for a voyage and a crew size; the order and length of its phases; its points; the
  size of the slam and the reach of the sweep.
- **The Nibbler:** when it lunges, the angry state, the lunge's speed, timing, miss distance and give-up time. These join the existing
  Nibbler rules file.
- Every number above is a named value in one of those files and nowhere else.

The host decides everything except what a punch landed on (5.1). A joiner's window asks and shows. Health, the wobble
level and the arm's state travel as their own messages, sent when they change. A knock-back is the host telling one
player's window to move; that window applies it.

## 9. Checks

- Unit tests for every rule in section 8, written from the numbers in this document, not from the code's own values.
- Scenario checks in two windows for: a punch on each kind of thing and each thing the host refuses; an arm visit from
  warning to leaving, beaten off and left alone, with the hull spot's state after each; the knock-back on a joiner; a
  bite and each way of avoiding one, and each road back to the deck that makes a Nibbler angry; out cold, waking, and
  being brought round; a swig, a swig beside a leaking hole, an empty barrel, a jammed barrel; the wobble level seen in the other window; the comfort setting on "off".
- One check per voyage row of the table in 5.6.
- A check that a Nibbler whose target keeps running from a lunge is back at the hull within the time 5.2 gives.
- Each new key shown failing under a deliberate break, as on every branch so far.
- All rows with art and in grey box on the last commit with game code, and pictures for Joel: the arm in each phase,
  a sailor out cold, the pips.
- No check can say whether any of it is fun. The stage passes when Joel has played it.

## 10. Risks

- **Age ratings: a drink that heals.** Not verified; most of this comes from search summaries, not the boards' own
  pages. Under PEGI, any use of alcohol carries the "Drugs" label, and games with it are rated 16 or 18. PEGI is also
  reported to count a character "gaining an advantage" from alcohol as encouraging it. Sea of Thieves, whose grog only
  blurs the screen, is ESRB Teen with "Use of Alcohol". Australia refuses games where an illicit drug gives a reward;
  its wording does not name alcohol, and no decision either way was found. On Steam a game with no German rating has
  been hidden from German customers since November 2024, and the rating comes from the content survey. None of this
  needs deciding before stage 2 is built, because the drink has no name on screen until Joel gives it one. It does need
  deciding before the store page (the main design's M2).
- **Motion sickness.** The wobble sways the view on a deck that already rocks. It has an off position. Two reports
  found of players made ill by this kind of effect, one from a drunk filter and one from camera drift at low health.
- **The punch may feel like nothing.** There is no body, no weight and, today, no sound but a giggle. Stage 1 carries
  the fist, the thump and the flinch; if those are not enough, hit-stop (a few frozen frames on contact) is the next
  lever.
- **Voyage two alone.** One Nibbler and one arm visit with one pair of hands. By arithmetic a lone player needs nine
  punches and one step back from a sweep, about seven seconds at the arm if they start the moment it lands. Nobody
  knows if that is too much on top of a leak. (As approved this said five punches and about ten seconds; see 5.5.)
- **Being knocked over the side.** The sweep can do it. That is the joke until it happens three times in a row.
- **Lag.** A punch is judged on the puncher's screen, and a knock-back arrives late on a poor connection.
- **The stand-in arm may look poor.** It is rigid segments, and players and things pass through it. The style allows
  rigid parts; whether it charms is unknown, and walking through it will look wrong.
- **Voyage one is not untouched.** It gains the punch, health, the barrels and the bites a player brings on. That is
  four new things to learn before the arm, with nothing on screen to teach them but the prompt line.
- **Checks that take a long time.** An arm visit is 28 seconds and a wobble level lasts 30. The checks will need the
  short timings the Nibbler checks already use.

## 11. Left to the builder

- Message shapes, id ranges and file names.
- How the fist is drawn in first person, how the sailor's arm swings, and how a sailor lies flat.
- How the arm's segments are posed in each phase, as long as each phase reads at a glance and the warning is plain.
- Which of the four rail places goes with which hull spot.
- How every sound is made in code.
- How strong the camera shake is, as long as the existing setting turns it off.
- The order of tasks inside a stage.

## 12. For Joel to confirm or reverse

The ones that change the most, first.

1. **At no health you are out cold for 10 seconds and wake with 2 points.** Not a seagull, and never out for the
   voyage.
2. **A punch does nothing to a crew member at sea.**
3. **The drink heals.** That is what you asked for. It is also the one thing here that can raise the age rating
   (section 10). The other road is Sea of Thieves': food heals and the drink is only the joke.
4. **The wobble exists at sea**, mild, with an off switch. This reverses my earlier call that it is gone at sea.
5. **The arm comes from voyage two on the dinghy.** The main design held the kraken back to the fourth boat.
6. **The arm only grips, squeezes and sweeps.** No grabbing players.
7. **Left alone it leaves after three squeezes**, which can turn a sound spot into a large hole.
8. **Biting.** A thrown or jammed Nibbler comes back angry; a held one bites when it gets free; from voyage four
   they sometimes lunge unprovoked. No new creature in this design.
9. **Bites you bring on yourself exist on voyage one.** Nothing else new does, except the punch and the barrels.
10. **Twelve swigs a voyage however big the crew.**
11. **F punches only with empty hands.**
12. **Two stages, the arm first**, with no health until the second.
13. **A stand-in arm that things pass through**, and no spending on a model until you say so.
14. **E takes whatever is nearest the middle of your view** when a hole, a barrel and an out-cold sailor are all in
    reach. Today a hole always wins.
15. **The arm's points were raised during the build**, from 5 alone to 9 alone (5.5), because at 5 it could be
    beaten off before it did anything. And a Nibbler caught by the arm is thrown and dazed like a punched one.
16. **Every number.**

## 13. A builder's reading, and how it was settled

Before this reached Joel, a fresh reader was asked to plan from it as a builder and say where they would have to
guess. They read the code as well. What they raised, and Claude's answer to each, all of it now in the text above:

| They asked | Settled as |
|---|---|
| Is the arm solid, and how much deck do the slam and the sweep cover? | Not solid; the sizes are in 5.5. **[Call]**, item 13 above |
| Which roads back to the deck make a Nibbler angry? | All of them, including being hooked back early; pulling one out by hand costs a bite (5.2) |
| What can a punch act on? | Only what is loose on deck. Never something in a crew member's hands (5.1) |
| How long does a lunge chase? | 4 seconds, then it gives up and takes the short rest (5.2) |
| Does waking from out cold clear the wobble? | No. Only cast-off does (5.3, 5.4). "Wake" is used here so it is not confused with the tavern's "coming to" |
| The view sways, yet a punch must be unchanged | The view rolls and bobs but does not turn, so the crosshair stays true (5.4) |
| "One new thing a voyage" was not what the tables said | The goal is reworded and the tables spread out: unprovoked lunges and the second visit move to voyage four (5.6) |
| A press of E beside a leak is used up by the hole | E takes what is nearest the middle of the view (5.7). **[Call]**, item 14 above |
| Bringing a sailor round needs something to aim at | Judged from last known positions, checked by the host (5.3) |
| The arm needs shapes to punch in every window | It has them, placed from the phase and the time (5.5) |
| The crates' schedule counts real seconds, and the checks' voyage is 40 seconds | The arm's plan counts the same way and shrinks with the voyage; checks start visits themselves (5.5) |

## 14. Not known

- Whether any of it is fun. Nobody has played the tuning pass this is built on, either.
- The rating facts in section 10. They need the boards' own pages, or the Steam survey itself, before the store page.
- Whether these rules close the six ways of keeping a Nibbler quiet, or only move them. By reading: throwing and
  jamming now cost a lunge each time, the shove and the punch buy 4 to 8 seconds, and holding costs a bite. Whether a
  player finds a seventh way is for play to say.
- Whether a lone player can deal with an arm and a leak together.
- How the punch feels over a real connection. Every check so far runs two windows on one PC.
