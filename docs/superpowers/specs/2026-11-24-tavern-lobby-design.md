# Shipfaced: the tavern lobby

Design, 2026-11-24, revised 2026-11-25 after a fresh reader checked it against the code.
Status: **stage 1 is built on branch `feature/tavern-lobby`. No person has played it.**
Parent design: `2026-11-22-shipfaced-design.md` (called "the main design" below).
Branch: `feature/tavern-lobby`, cut from `art/style-slice`.

Marks: **[Joel]** is something Joel said or chose. **[Call]** is the agent's proposal; reverse any of them.

## 1. What this is and why

**[Joel]** "We need a lobby, sort of like what Phasmophobia or Lethal Company have. Somewhere where the
players can see each other's skins, whack each other around, and then really lean into the Shipfaced idea.
There should be bottles and stuff, like a bar for the lobby. Make the lobby a bar and then a notice board
for the starting thing. Like pirates to a degree."

Today the lobby is the moored dinghy: players are blue capsules, press R to ready, and the host presses
Enter. That gives a crew nothing to do while friends join, nothing to show off, and no first impression.
The tavern is where a session starts and where every voyage ends. It is the main design's "port",
pulled forward: the job board, the shop and the purse all belong here later.

The joke the tavern sets up: the crew gets drunk, signs a contract on the notice board, and comes to on
a leaking boat already at sea. That is the name of the game.

## 2. Goals, non-goals, anti-goals

**Goals**
1. A crew waiting for friends has things to do with each other: whack, throw, drink, dress up.
2. Players can see who is who: every player has a body, a colour and a hat.
3. Starting a voyage is something the crew does together in the room, not a key the host presses.
4. It reads as a pirate bar at a glance, in the art style of `docs/art/style-sheet.md`.

**Non-goals (this version)**
- The shop, the purse being spent, three contracts and a real vote, saves. They slot in later (section 9).
- Unlocking cosmetics. The main design's rule stands: real cosmetics come from crates carried home.
- Whacking at sea. **[Joel]** bar only for now.
- A barkeep or any other character in the room.
- Seeing your own body in first person during play.
- Voice chat.

**Anti-goals (it has failed if)**
- A player can be hurt, lose anything, or be stopped from playing by another player in the bar.
- One absent or stubborn player can stop the crew from ever leaving.
- The drunk effect makes anyone feel sick and they cannot turn it down.
- The rules of the voyage change: anything a player can do at sea, anything the hull, the props or the
  Scuttlers do, or what any existing scenario check means. (Two things at sea do change and are meant to:
  other players are drawn as sailors instead of capsules, and the voyage starts by coming to, not by
  the host's key.)

## 3. Two stages

**[Joel]** Built in two stages, each playable, each planned, built, checked and shown on its own.
A fresh reader sized the whole thing at 25 to 35 tasks, about as large as the M1 build.

| Stage | What is in it | Sections |
|---|---|---|
| 1. A place to gather | The room and its furniture. The notice board that starts the voyage. Coming to on the dinghy. Returning to the tavern after the payout. Sailors with colours and hats, and the looks chest. | 6.1, 6.2, 6.3, 6.6, 6.9, 6.11 |
| 2. Things to do | Whacking. Bottles, mugs and stools to throw; smashing; drinking and the wobble. Sound. | 6.4, 6.5, 6.10 |

Stage 1 ships a tavern with fixed furniture and no loose props. Stage 2 adds the loose props and
everything that acts on players.

## 4. What exists, and what constrains this

- **One scene, built in code** (`Game/Boot.cs`). The boat is fixed at the world origin; the sea, sky and
  sun move around it. There are no prefabs and no second scene.
- **The sea is a plane that tilts about the boat.** Its height at a spot grows with distance from the
  origin: about 3 m at 100 m out in a calm port, about 17 m in the roughest sea, more when the boat lists
  (`Sim/SeaMath.cs`). A player or prop below it, away from the boat, is "in the sea" and starts to swim
  or float.
- **The run flow** (`Game/RunFlow.cs`): menu, dock, sailing, end, payout, "Sail Again". Phase is the voyage
  clock's (`Sim/VoyageClock.cs`: Dock, Sailing, Arrived, Sunk), the same in every window.
- **Dock today means "standing on the moored dinghy".** The player is built and reset at `Dinghy.Spawn`;
  `HostSailAgain` puts everyone aboard; cast-off needs the host ready and moves nobody; the host reopens
  joins every frame at Dock; the dock panel shows the ready list, the LAN address and the Steam id. The
  clock also reads Dock when no session exists, and a joining player gets no event for its own arrival.
- **Authority**: the host owns props, hull, phase and purse. Each player owns their own movement and
  reports position and facing 30 times a second; the host relays it. Nothing today lets the host move a
  player except the reset that puts them at the spawn. A request's sender comes from the session, never
  from the message.
- **Props** are rigid bodies registered with `PropSync` by integer id (the dinghy's loose props are 0 to
  13 in a fixed order; Scuttlers are 10000 and up). The host simulates every free prop, sends every one
  30 times a second, and pushes every one with the sea's slosh. A prop in the sea floats and can be
  hooked. Only used-up tools are removed, rebuilt on reset, and caught up for a joiner. Other players
  have no colliders on any machine.
- **The player** is pushed by the sea's slosh wherever they stand, swims on falling below y = -20 or into
  the sea, and is put back on the dinghy by the ladder and by the wash-back rule. The camera turns with
  the sea (horizon lock) and the aim follows the camera. Held things float 1.9 m in front of the eye.
- **Scenarios**: 28 scenarios, 31 runs. Four play through the run flow: `full-run`, `session-end-clean`,
  `menu-look` and `steam-init`. The others start in a session with the run flow off; six of those use the
  flat test deck, not the dinghy. Several read the other player's drawn body through `PlayerSync.AvatarOf`,
  which returns a point 0.85 m above the feet.
- **Art**: models are Python scripts run in Blender (`docs/art/blender-processes.md`). A model hangs under
  a code-built body that keeps its collider; `-greybox` draws the primitives instead. Colour is one
  palette texture and two materials, nothing else. Each model can ship only after Joel has approved it.
- **Rules that still bind**: no purchases; on-screen words are placeholders in `Game/Copy.cs` until Joel
  writes them; automated runs never touch Steam lobbies or invites; one concern per commit; never push.
- **Not yet passed**: M1's four-person playtest. This work starts before it, by Joel's choice. The playtest
  zip is not changed by this branch.

## 5. Approaches considered

**A. A closed room apart from the boat, present only in port. (Chosen) [Call]**
The tavern is a sealed interior built in the same scene, far above the boat. It is switched on while the
crew is in port and off while they are at sea. Signing on fades to black and the crew comes to on the
dinghy.
- For: no sea, no swimming, no rocking to deal with indoors. The voyage's rules do not change. The fade is
  the joke. Smallest thing that meets all four goals.
- Against: no view of the sea or the boat from the bar; leaving is a cut, not a walk.

**B. An open-air bar on a pier beside the moored dinghy.**
One continuous place: drink at the bar, walk down the pier, climb aboard, cast off.
- For: a real sense of place; the crew physically boards.
- Against: the sea tilts around the fixed boat, so a fixed pier and bar would visibly rock or the sea
  would have to be frozen in port; players fall in and need rescue rules beside a pier; boarding becomes
  a herding problem that can strand a crew. Much more to build and to test. Worth revisiting when the port
  is built for real.

**C. A separate lobby before the session, like a 3D menu.**
- For: simplest networking.
- Against: joining happens in port (main design section 8), so friends would not be in the room together
  when it matters. It defeats goal 1.

## 6. The design

### 6.1 The flow

| Moment | What happens |
|---|---|
| At the menu | As today: the dinghy on the sea behind the menu. No tavern. |
| Host or join | The player appears in the tavern. Joins are open. |
| In the tavern | Walk, change your look, sign on at the board. In stage 2: whack, throw, drink. |
| The board says go | A fade to black, and the crew comes to on the dinghy, already cast off. |
| Voyage and payout | As today. |
| After the payout | The crew is back in the tavern. This replaces "Sail Again". |
| Session ends | Back at the menu, on the dinghy, as today. |

- "In port" is the clock's existing Dock phase. No new phase. **[Call]**
- **The tavern is on when all three hold**: the run flow is active, this window is in a session, and the
  clock is at Dock. Otherwise it is off: not drawn, no physics, none of its props sent.
- **Coming to**: at the board's zero the host closes joins, releases anything anyone is holding, puts the
  tavern's props away, tells every window to fade and move its player to a spot on the dinghy, and only
  then casts off (the existing `HostCastOff`, with its host-must-be-ready check replaced by the board).
  The clock and the Scuttlers start when the black lifts, not during it. Each player gets their own spot
  aboard, spread round `Dinghy.Spawn`.
- **Back in the tavern**: the payout stays up until the host presses its key, or 15 seconds after it
  appears, whichever is first. **[Call]** Then the existing reset runs (fresh hull, props, crew) and
  every window moves its player to their tavern spot instead of onto the dinghy.
- **A joiner** goes to a tavern spot as soon as its window finds itself in a session.
- **With the run flow off** (most scenarios) nothing changes: the window starts on the dinghy or the test
  deck, and no tavern is built.
- The join address and the Steam id that the dock panel shows today stay on screen in the tavern.

### 6.2 The room

- A sealed interior of about 9 m by 7 m, 3.2 m high: plank floor, timber walls and beams, no way out.
  **[Call]** A door that does not open, and two small windows that glow but show nothing.
- **Where it stands [Call]**: 60 m straight up from the boat and 20 m to one side. The sea cannot reach
  it there in any state the game allows. The rule the builder must keep: the floor is at least 40 m above
  the highest the sea can stand at that spot, and the room is outside the boat's footprint.
- **Nothing in the tavern is moved by the sea, and nobody in it can swim.** No slosh on players or props.
  The camera's horizon lock is off, so the room is still however the sea is set. The ladder and the
  wash-back rule do nothing there. A player who ends up outside the room by any means is put back at
  their tavern spot, never on the dinghy.
- Fixed furniture: a bar counter with a bottle shelf behind it, three tables, barrels, hanging lanterns,
  the notice board on one wall, the looks chest in a corner.
- **Light [Call]**: warm and bright, like a lantern-lit room in the late afternoon. Not dim, not spooky.
  The roof blocks the sun; lanterns and a warm fill light the room. Each window swaps the scene's fill
  light for the tavern's while its own player is inside. This is the style sheet's first indoor rule
  and goes into it.
- Up to 6 players, built so 8 fit (main design section 8). Each player has their own arrival spot near
  the door.

### 6.3 The notice board

**[Joel]** One contract poster; everyone stabs it. Half the crew is enough to start last call, including
one of two.

- The board holds one poster for the dinghy run, with room beside it for two more.
- A player within reach of the board, looking at the poster, presses the use key: their knife appears
  stuck in the poster, in their colour. Pressing again takes it out.
- **When every player in the session has a knife in**, a 5 second countdown shows on the board and on
  screen. At zero the crew comes to at sea (6.1).
- **Last call**: once at least half the crew, rounded up, has signed, a 30 second last call runs. When it
  ends the voyage starts with everyone, signed or not. It stops if signatures fall below half.
  With two players, one signature starts it. **[Joel]**
- Pulling a knife out cancels the 5 second countdown. A player joining cancels the 5 second countdown,
  does not stop last call, and is taken along.
- A crew of one: signing starts the 5 second countdown.
- The host decides all of it from its own state; every window shows the same knives and the same clock.
- The old ready key and the host's cast-off key do nothing in the tavern.
- Knives are placed, not thrown, in this version. Throwing them is for the real vote later.

### 6.4 Whacking (stage 2)

**[Joel]** Bar only. No damage.

- With empty hands, the whack key swings your arm. If another player is within 1.8 m and inside a
  40 degree cone of where you look, on your screen, they are whacked.
- A whacked player is shoved away from the hitter (about 5.5 m/s along the floor and 2.5 m/s up), drops
  what they hold, and staggers for half a second. Nothing else happens to them.
- One whack per 0.7 seconds per player. A whacked player cannot be whacked again for 1.2 seconds, so two
  players cannot juggle a third.
- **Who decides [Call]**: the hitter's machine picks who it hit, because it is the one that sees what the
  hitter sees. The host refuses only what cannot be true by its own records: the two more than 3.5 m apart
  (the slack is for lag), the cooldown or the immunity not over, or the clock not at Dock. The host then
  tells the victim's machine, which applies the shove, because each player owns their own movement.
  This is a new kind of message: the host telling one player to move.
- A whack that finds no player shoves the prop in front of you.
- At sea the whack key does nothing.
- A crew cannot be stuck by whacking: last call takes everyone, signed or not.

### 6.5 Bottles (stage 2)

**[Joel]** Drink, throw and smash; the wobble is a joke, not a handicap.

- Loose things: 12 bottles, 6 mugs, 4 stools. They are back in place, whole, every time the crew
  returns. They have their own block of prop ids, apart from the dinghy's and the Scuttlers', so adding a
  dinghy prop later never renumbers them. They cannot float or be hooked.
- **Smash**: only a bottle that was thrown (right click) can smash, for 3 seconds after the throw, and
  only on hitting something at 4 m/s or more. A bottle that is dropped, set down, carried into something
  or hit by something else never smashes. Mugs and stools do not break.
- A smash is the host's decision: the bottle is removed in every window, shards scatter, there is a
  sound. A player who joins afterwards does not see the smashed bottle.
- **A thrown bottle that hits a player** smashes and whacks them. Other players have no colliders, so the
  host tests the flying bottle against where it last heard each player was. It is a tenth of a second
  stale; a near miss can count as a hit and the reverse.
- **Drink**: holding a bottle and pressing the use key takes a swig. A bottle holds 4 swigs; an empty
  bottle can still be thrown.
- **Wobble**: each swig raises the drinker's level by 1, up to 5. It falls by 1 every 30 seconds.
  - What the drinker gets: the view sways, walking drifts a little off line, and an occasional hiccup
    that hops them. All of it scales with the level.
  - What the others see: the drinker's sailor sways and hiccups.
  - It never blocks or delays input, and it never changes what a whack or a throw does.
- **At sea the level is 0. [Call]** Coming to clears it. The voyage plays exactly as it does sober.
- **Comfort [Call]**: a setting with three positions, full, reduced and off, beside the existing comfort
  settings. On "off" the drinker's own view and walking are untouched; others still see them sway.
  Default: full.
- The drink has no name on screen until Joel gives it one.

### 6.6 Sailors and looks

**[Joel]** A sailor body now, a colour per player, and a starter hat swapped at a chest.

- **The sailor** replaces the blue capsule that other players see, in the tavern, at sea and on the test
  deck. Bean-shaped body, big googly eyes, a jaw, floppy two-part arms, hands, feet (main design 9.5).
  Rigid parts moved by code, like the Scuttler: it bobs as it walks, and the arms swing loosely.
  - Floppiness is worked out on each machine separately (main design line 312).
  - It fits the player's existing collision capsule (1.7 m tall, 0.3 m radius). The capsule is the body
    the rules use; the model is only drawn. `PlayerSync.AvatarOf` keeps returning the same point.
  - **Holding**: held things still float 1.9 m in front of the eye, because moving that would change
    carrying everywhere. The sailor's arm points at what it holds; the hand does not touch it. The yellow
    marker sphere stays in grey box only.
- **Colour**: 8 colours. A joining player gets the first one nobody in the session has; they can change it
  at the chest to any colour not taken. The 8 are palette swatches, and a player's colour is a swap of
  which swatch their sailor and knife use. No new materials, so the style sheet's one-palette rule holds.
- **Hats**: 6 starters: none, bandana, tricorn, knitted cap, cook's pot, bucket. **[Call]** Free, for
  everyone, no rarity. They are not the cosmetics of the main design, which still come from crates.
- **The looks chest**: using it opens a small picker and pulls the camera back, up to 2.5 m or as far as
  the walls allow, so you see your own sailor from the front while you choose. Closing it returns to first
  person. Your choice is saved on your PC with your other settings.
- **Your own sailor** exists on your machine so the chest can show it. It is hidden in first person.
  **[Call]** The main design wants your own body visible in play; that is separate work.
- A player's look is sent to the host when their window joins and when they change it. The host checks it
  is a real colour and hat and not a colour someone else has, fixes it if not, and tells everyone,
  including each later joiner.

### 6.7 Controls

| Key | Today | In the tavern |
|---|---|---|
| Left click | grab or drop | unchanged (stage 2 gives it things to grab) |
| Right click | throw | unchanged |
| E | use what is held, or the hole in front of you | first match wins: swig from a held bottle; sign or unsign at the poster; open the chest |
| F | nothing | whack **[Call]** (stage 2) |
| R | ready | nothing |
| Enter | host casts off | nothing |

At sea every key does what it does today. On-screen prompts follow the existing prompt line. All words
are placeholders in `Game/Copy.cs`.

### 6.8 Where the rules live

As in M1, rules are plain code with unit tests, separate from drawing and networking (`Shipfaced.Sim`):

- **Sign-on**: who has signed, the countdown, last call, what cancels each, when it fires.
- **Looks**: the colour and hat lists, which colour a joiner gets, what the host does with a bad look.
- **Whack** (stage 2): reach, cone, cooldown, immunity, the shove, what the host refuses.
- **Wobble** (stage 2): level from swigs, decay, cleared on coming to, the comfort positions.
- **Bottle** (stage 2): swigs left, when a throw can smash.

### 6.9 Grey box

`-greybox` still works everywhere. Every tavern body is a code-built primitive with its collider; models
hang under them. In grey box the room is boxes, bottles are cylinders, and sailors are capsules in their
player's colour.

### 6.10 Sound (stage 2)

There are no sound files in the project and nothing may be bought. Whack, smash, swig, hiccup, knife and
countdown sounds are generated in code, as the Scuttler's giggle is. They are placeholders.

### 6.11 Things two builders must do the same way

- Tavern props are dormant while the tavern is off: not sent, not pushed by the sea, not grabbable, never
  turned into floating things.
- Before the tavern switches off or on, every hold is released and the tavern's props are reset. A player
  must never arrive at sea still holding a bottle.
- Smashed bottles are removed and rebuilt the way used-up tools are, and a joiner is told which are gone.
- The wobble level travels with the player's regular position report. A whack and a smash are one-off
  messages.
- Joins close when the fade starts, not before.
- Each window sets its own fill light by where its own player is.
- Every number in 6.3 to 6.5 is a starting value. Tune it and say what changed.

## 7. Art to make (Blender scripts)

| Model | Stage | Notes |
|---|---|---|
| Sailor | 1 | Parts by exact name for the code to move; sockets for the hat and the pointing hand. Process B4. A three-variant sheet for Joel to pick from. |
| Hats, 5 | 1 | Bandana, tricorn, knitted cap, cook's pot, bucket. The start of process B9. |
| Room shell | 1 | Floor, walls, beams, door, glowing windows. |
| Bar counter and shelf, table, barrel, lantern | 1 | Fixed furniture. Bottles on the shelf are part of the shelf in stage 1. |
| Notice board, poster, knife | 1 | The knife takes a player's colour. |
| Looks chest | 1 | |
| Bottle, mug, stool, bottle shards | 2 | At their collider sizes. |

Eight crew colours are added to the palette. Every model goes through the same steps as the slice:
build, validate, review sheet, register, and Joel's approval before it can ship.

## 8. How it will be checked

- Unit tests for each rule set in 6.8.
- New scenarios, each with every check shown able to fail.
  - Stage 1, **the room**: it is on in port and off at sea and at the menu; a player and a test prop in it
    do not move with the sea set to its roughest; nobody in it can start swimming; pictures of the room,
    the board, the bar and a sailor.
  - Stage 1, **signing on**, two windows: both sign, the countdown runs, both come to on the dinghy with
    the voyage under way and empty hands; pulling a knife cancels; a joiner cancels the countdown; last
    call takes an unsigned player; the old keys do nothing; after the payout both are back in the tavern.
  - Stage 1, **looks**, two windows: a chosen colour and hat show in the other window; two players never
    share a colour; a bad look from a client is corrected; the choice is remembered; a late joiner sees
    everyone's look.
  - Stage 2, **whacking**, two windows: a whack moves the other player and empties their hands; too far
    apart is refused; the cooldown and the immunity hold; at sea it does nothing.
  - Stage 2, **bottles**, two windows: a thrown bottle smashes in both; a dropped one does not; a joiner
    does not see a smashed one; a swig raises the level and it decays; the other window sees the sway;
    "off" leaves the drinker's view still; coming to clears the level; the bottles are back on return.
- The four run-flow scenarios are changed to start through the board and end back in the tavern.
- Every existing scenario still passes, with art and with `-Greybox`, and so do the unit tests. The ones
  that read another player's body keep their meaning because `AvatarOf` does not move.
- A person has to play it. No automated check tells whether the bar is fun.

## 9. Later, not now

- Three contracts and the knife-throw vote (main design section 7). The board has room for them.
- The shop at the bar counter, spending the purse, the harbour fee.
- Cosmetics from crates, shown and equipped at the looks chest.
- Your own body in first person.
- Whacking at sea, if the bar shows it is fun and not griefing. A host switch to turn whacking off.
- A view of the harbour, or walking out to the boat (approach B).
- Proximity voice, with the jaw flapping as you talk.

## 10. Risks

- **It starts before the laugh test.** If M1's playtest fails, some of this is wasted. The sailor, the
  hats and the art rails are not; the tavern flow might be.
- **The move between port and sea is the hard part.** Everything that assumes "Dock means on the dinghy"
  (section 4) has to be found and changed, and two of the four run-flow scenarios are rewritten.
- **Alcohol on screen.** Drinking as a mechanic is something Steam's content survey and age ratings ask
  about. Joel should decide how it is presented before the store page.
- **Whacking can annoy.** It has no damage, a cooldown and an immunity, but a crew member can still be a
  pest. The first lever is a host switch (section 9).
- **Lag.** A whack is judged on the hitter's screen and a bottle hit on stale positions, so over a poor
  connection both will sometimes look wrong to the victim.
- **Motion sickness.** The wobble sways the view. It has an off position and is gone at sea.
- **Script-built characters** may look stiff. The sailor gets a three-variant sheet.

## 11. Left to the builder

- How the tavern is switched on and off, as long as 6.1, 6.2 and 6.11 hold.
- Message shapes and the prop id block.
- The room's exact layout and furniture positions, and the sailor's proportions within its capsule.
- How the floppy arms are simulated.
- Task breakdown and order within a stage. Suggested for stage 1: the sign-on and looks rules; the sailor
  and hats; the look message and colours; the room; switching between port and sea; the board; the chest;
  the run-flow scenarios; pictures and registration.

## 12. Decisions

Chosen by Joel, 2026-11-24 and 2026-11-25: sailor plus starter looks; one poster that everyone stabs;
bottles to drink, throw and smash with a wobble that is a joke; whacking in the bar only; with two
players one signature can start last call; two playable stages.

Proposed by the agent, to confirm or change:
1. A sealed room high above the boat, with a fade to the dinghy (approach A), not a pier you walk down.
2. After the payout the crew returns to the tavern on the host's key or after 15 seconds.
3. Six free starter hats, separate from crate cosmetics.
4. F to whack.
5. The wobble is gone at sea, and has full, reduced and off positions in the bar.
6. Your own body is not drawn in first person yet; the chest shows it.
7. Knives are placed, not thrown, for now.
8. The tavern is warm and bright, not dim.
9. The hitter's machine decides who a whack hit; the host refuses only the impossible.
10. A joining player does not stop last call and is taken along.
