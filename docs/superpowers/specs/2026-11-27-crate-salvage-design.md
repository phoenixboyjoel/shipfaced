# Crate salvage, first build: design

Status: approved by Joel on 2026-11-27 as written ("Approve"), which confirms the fifteen calls in section 11. He has
not set the bonus per crate; 40 stays a marked stand-in. Nothing here is built. Branch `feature/crate-salvage`, cut
from `art/direction-b` at `5bf152c`.

Words marked **[Joel]** are his. Words marked **[Call]** are decisions Claude made for him to confirm or reverse; they
are collected in section 11.

## 1. What this is for

**[Joel]** "The score ultimately should be how intact the boat is, with a bonus paid out to crates that you either
harpoon in or net in or grab in from the sea as you are going through. That should be a core mechanic fundamentally."

**[Joel]** "Crate drifts by, crew grabs it. [...] When a crate drifts by, the crew has to weigh the cost benefit
analysis of catching the crate and taking a brief break away from repairs or letting the crate go away instead. The
crates are a bonus more than anything."

**[Joel]** on carrying: "Scrap the hotbar. [...] You can carry ONE upgrade thingy, like a hammer, or bottomless
bucket that is really expensive", and such things come "only from the upgrade shop".

**[Joel]** picked, in this order: a flat bonus per crate on top of the hull pay; the rail, net and harpoon as the three
ways to reach a crate; crates before anything else; and, for this first build, "rail plus harpoon".

So the game stays a repair game. A crate is a temptation that costs seconds away from a leak.

## 2. Goals, and what this build must not do

**This build exists to answer three questions in a playtest:**
1. Does anyone leave a repair to go for a crate, and does the crew argue about it?
2. Do the crates out of arm's reach matter, or are they ignored?
3. Is the one harpoon passed around and fought over, or does one player keep it all voyage?

**Not in this build:** the shop, the net, a harpoon that flies, can miss and has to be hauled, any other gadget
(hammer, bottomless bucket), crates weighing the boat down, a creature that steals crates, new models, sound.

**It would be a failure, even if it works, if:**
- catching crates becomes the main job, or a chore the crew feels it must do;
- a catch needs no decision (today's free hook on everything is exactly that);
- repairs behave differently from today in any way this document does not name;
- a sunk boat pays anything.

## 3. What the game already does (read from the code, not run for this document)

- **The boat stands still and the sea moves.** While the voyage is under way, anything floating drifts aft at
  2.5 m/s (`Dinghy.CruiseSpeed`, `Net/FloaterSync.cs:85-92`). The deck is 3 m by 6 m.
- **Anything that goes into the sea becomes a floater**, owned by the host: no collider, bobbing on the surface, kept
  at least 0.5 m outside the hull's outline (`FloaterSync.cs:99-131`). Nothing ever removes one.
- **Hands** (left mouse) take a prop by a ray from the eye, up to 3.2 m (`Game/Carry.cs:54-64`). A floater has no
  collider, so hands cannot take one. One held thing per player.
- **The free hook.** With empty hands and not swimming, E at a floater within 16 m and 9 degrees of the crosshair
  flies it aboard in 0.9 s and sets it down 1.2 m in front of the player (`Carry.cs:77-84, 203-217`;
  `FloaterSync.cs:133-161`). The host allows 20 m. No tool, no wait, no way to miss. E at a hole in reach comes first.
- **A prop that is not a tool can be jammed into a leaking hole** as a plug, and pulled out again
  (`Carry.cs:123-134`). The three cargo crates on deck are such props (0.6 m cubes, 12 kg, `DinghyBuilder.cs:68-70`).
- **Every loose prop slides with the sea** and can go over the rail (`FloaterSync.cs:86, 102`).
- **The host can add props during a voyage and tell every window**, which is how the Nibblers arrive
  (`PropSync.Register(rb, id)`, `Game/NibblerCrew.cs`), and can take them away again (`PropSync.Unregister`).
- **Pay** is the fee, 500, times the hull's condition percent; nothing if sunk (`Sim/Payout.cs:39`,
  `Game/RunFlow.cs:42, 352-360`). The host works it out once and sends it; every window shows the host's numbers
  (`Game/PayoutScreen.cs`). The purse is one number for the crew and lasts until the session ends.
- **A voyage is 300 seconds.** There is no shop anywhere in the game. The original design puts it with the port, in M2.
- **Nobody can join during a voyage.** The host closes joins at cast-off and keeps them closed while sailing
  (`RunFlow.cs:236, 309`).
- **Many automated checks sail a 40-second voyage** (`RunFlow.FastVoyage`, `RunFlow.cs:44, 270`). That speeds the
  voyage clock only; the sea still drifts at 2.5 m/s in real seconds.
- **A Nibbler that goes overboard is a floater too**, and swims back by its own rules. Nibblers hide beside loose
  props that are not tools or buckets (`Game/NibblerCrew.cs:157`).
- **When a player leaves, the host frees only what was in their hands** (`Net/PropSync.cs:333-343`).

## 4. Ways this could have been built

| | What it is | Why it was or was not chosen |
|---|---|---|
| A. Rail only | Crates drift past; near ones are taken by hand, far ones pass out of reach. | Smallest. Rejected by Joel in favour of B: it cannot say whether far crates matter. |
| **B. Rail plus a loaner harpoon** | A, plus one free harpoon per crew that uses today's instant hook. | **Chosen by Joel.** It tests the far crates and the fight over the tool. Its known cost: the hook cannot miss, so a far crate is easy for whoever has the harpoon. |
| C. Crates with the shop | The port shop, the gadget slot, the net and a real harpoon together. | The real thing, and M2-sized. Nothing would be playable for a long time. |

Also considered and dropped by Joel: a short hotbar of items as in Lethal Company. It would have rewritten carrying,
which most of the game's checks rest on, and it removes the drop-one-thing-to-take-another scramble from repairs.

## 5. How it plays

### 5.1 Crates in the sea

- While the boat is sailing, the host puts salvage crates into the sea **30 m ahead of the bow**, one at a time, on
  either side. At 2.5 m/s that is about 12 seconds from appearing to coming alongside, and about 2.4 seconds alongside.
- Each crate is in one of two lanes:
  - **near:** its centre passes 0.5 to 1.5 m outside the hull's side, where a player at the rail can take it by hand;
  - **far:** 4 to 12 m outside the hull's side, where only the harpoon reaches.
- Starting numbers, to be tuned by play **[Call]**: a crate every 20 to 30 seconds; the first no sooner than 15 seconds
  into the voyage; none in the last 15 seconds; about half in each lane; side chosen at random. That is roughly ten
  crates a voyage. These numbers live in one place in the code.
- The schedule is drawn from a seed, the way the Nibblers' is: a pinned seed gives the same crates every time (for the
  checks), and an unpinned voyage draws a fresh one and logs it.
- **The schedule counts real seconds of sailing** **[Call]**, because the sea drifts in real seconds. On a 40-second
  automated voyage the schedule above has room for one crate at most, so:
- **In an automated run, crates appear only when the scenario asks for them**, at the times and places it sets
  **[Call]**. A person playing always gets them. This keeps the 35 existing rows free of crates they never expected.
- A crate that drifts **40 m astern** is removed for good. So is every crate when the voyage is reset.
- A salvage crate is the size and weight of the cargo crates on deck (0.6 m, 12 kg) and behaves like any loose prop
  once aboard: it can be carried, thrown, slid about by the sea, jammed into a hole, and lost over the rail again. One
  that goes back into the sea floats, drifts, and can be caught again until it is 40 m astern.
- It must be told apart from the three cargo crates at a glance, and seen from the deck at 30 m. This build does that
  with colour alone **[Call]** (section 8). Only salvage crates pay.
- Nothing announces a crate: no marker, no sound, no words on screen **[Call]**. Spotting it and shouting is the crew's
  job.

### 5.2 Taking one by hand at the rail

- Left mouse, with empty hands and not swimming, aimed at a floater within arm's reach, takes it **straight into the
  player's hands** as a held prop. From there it is carried, dropped or thrown as today.
- Arm's reach for a floater is set so that a player standing at the rail can take a crate whose centre is up to 1.5 m
  outside the hull's side and cannot take one 2.5 m out. The builder measures the number that gives this.
- This works on **any floating prop**, not only salvage crates **[Call]**: a tape roll bobbing beside the hull can be
  picked out of the water by hand too. It does not work on a Nibbler in the water **[Call]**, which keeps swimming back
  by its own rules.
- The asking window holds the exact line (1.5 m yes, 2.5 m no). The host checks again from where it last knew the
  player to be, with some slack, as it does for the hook (16 m asked, 20 m allowed) **[Call]**. The builder sets the
  slack; a crate moves 2.5 m in a second.
- A prompt shows when it would work. The words are a placeholder (section 9).

### 5.3 The harpoon and the gadget slot

- **Every player has one gadget slot, apart from their hands.** It is empty when a voyage starts. In the finished game
  a slot is filled only at the shop **[Joel]**; this build has no shop, so it lends the crew one harpoon.
- **One harpoon lies on the deck at the start of every voyage.** On the deck it is a loose prop like any other: it can
  be carried, thrown, slid about by the sea and lost overboard.
- **It is a plain prop, not a repair tool** **[Call]**. So, like anything that is not a tool, it can be jammed into a
  leaking hole as a plug and pulled out again; while it is in the hole nobody has a harpoon. The repair rules gain
  nothing new. It is not a place a Nibbler hides beside.
- **Stowing it** **[Call]**: while holding the harpoon, one key puts it into the player's slot. With empty hands and a
  harpoon in the slot, the same key takes it back out into the hands, to hand over or throw to someone else. The
  builder picks a key that is free today (Q, F, G and R are).
- A stowed harpoon is not a prop: it cannot be knocked away or lost, it stays with a player who falls in, and every
  window shows it on that sailor's back.
- **Using it:** with the harpoon in the slot, E at a floater does exactly what today's hook does (empty hands, 16 m,
  9 degrees, 0.9 seconds, lands 1.2 m in front of the player). E at a hole in reach still comes first.
- **Without the harpoon** **[Call]**: E still hooks the crew's own lost gear, as today, and refuses a salvage crate with
  a prompt that says the harpoon is needed. This keeps repairs exactly as they are. The host enforces it.
- **Aiming without the harpoon** **[Call]**: the crew's own gear wins. If a lost tool and a salvage crate are both
  near the crosshair, E takes the tool; the "harpoon needed" prompt shows only when a crate is the only thing aimed at.
  With the harpoon, the nearest to the crosshair wins, as today.
- **If the player with the harpoon stowed leaves the game** **[Call]**, the harpoon drops as a loose prop where they
  last stood, the same as something in their hands would.
- When the voyage is reset, every slot is emptied and the harpoon is back on the deck where it started.
- Players ashore in the tavern have no gadgets.
- The slot is built to hold one kind of thing chosen from a list, with the harpoon as the only entry. Nothing else
  about later gadgets is built now.

### 5.4 Keeping them, and the pay

- **A crate pays only if it is aboard when the host works out the pay.** Aboard means: a salvage crate that is loose
  or held (not floating, not in mid-flight on the hook, not jammed in a hole) and inside the hull's outline. A crate
  held by a player who is swimming is not aboard.
- A crate jammed in a hole pays nothing while it is there, and the jam costs condition as any jam does. Pulled out
  before arrival, it pays again.
- **Pay = hull pay as today + the bonus per crate x crates aboard.** A sunk boat pays nothing at all **[Call]**: the
  original design let survivors keep what they were holding; that waits for ports.
- **The bonus per crate is `TODO(joel)`.** It is a dollar amount and his to set.
- The host counts once, at the same moment it assesses the hull, and sends the count, the bonus per crate and the new
  total. Every window shows the host's numbers. The purse grows by the whole pay.

The pay screen gains one line, between the fee and the pay. Today's words, with the new line marked (40 stands in for
the amount Joel has not set):

```
Delivered!
Damage deposit - condition report
  Small holes left open: 1   (-8)
  Taped: 2   (-6)
  ...
Condition: 86%
Delivery fee: 500
Crates salvaged: 3 x 40 = 120        <- new, placeholder words
Your pay: 550
Purse: 550
```

The voyage's top line also gains a count of crates aboard **[Call]**, so the crew can see that a catch counted:

```
Crew: 4   Nibblers aboard: 2   Crates aboard: 3      <- "Crates aboard" is new, placeholder words
```

## 6. What a player meets, case by case

| Situation | What happens |
|---|---|
| Hands full, a near crate passes | Nothing. Drop what you hold first. That is the cost. |
| Hands full, harpoon stowed, a far crate passes | Nothing. The hook needs empty hands, as today. |
| You fall in holding a crate | You let go, as with anything held today. It floats and drifts. |
| A crate slides off the deck in a swell | It floats and drifts; it can be caught again until 40 m astern. |
| The harpoon goes overboard as a loose prop | It floats like any tool. It is the crew's own gear, so the free hook or a hand at the rail brings it back. It is never removed astern. |
| Two players go for one crate | The host grants the first request, as with any grab today. |
| A crate is in the air on the hook when the boat arrives | It does not pay. |
| Someone tries to join mid-voyage | They cannot, as today. Nothing is built to catch a late joiner up. |
| The player with the harpoon stowed disconnects | The harpoon drops on the deck where they stood. |
| Someone presses E at a leak while holding the harpoon | It is jammed into the hole, like any prop that is not a tool. Pull it out to use it again. |
| No harpoon; a lost tape roll and a crate float side by side | E brings in the tape roll. |
| The boat sinks with five crates aboard | Pay is nothing. |

## 7. Rules the builder must keep

- The repo's rules in `CLAUDE.md` and `C:\PFS\CLAUDE.md` hold: search `C:\PFS\library\INDEX.md` before writing new
  code and say what was found; one concern per commit; no secrets; nothing in OneDrive.
- **Repairs do not change.** Grab, drop, throw, jam, fix, bail and the free hook on the crew's own gear behave as
  today. All 35 scenario rows still pass with art and in grey box, and the 96 unit tests still pass.
- The order of the existing loose props in `DinghyBuilder.LooseProps` is not changed; prop ids depend on it. The
  harpoon may be added as a new last entry. Salvage crates get ids in a range of their own, as the Nibblers do.
- The host decides everything: spawning, removing, every grab and hook, who has the harpoon, the count, the pay. A
  joiner's window only asks and shows.
- Every automated launch goes through `tools/unity.ps1` with `-autotest`. No automated run creates a Steam lobby,
  opens the overlay, or sends or accepts an invite.
- The scene is built in code. The grey box (`-Greybox`) draws primitives only and must still work.
- Player-facing words are placeholders in `Game/Copy.cs`, each with a `TODO(joel):` marker. No dollar amount is
  invented: the bonus per crate is a marked stand-in until Joel sets it.
- No model is generated, bought or registered, and `tools/art.ps1 approve` is not run.

## 8. How it looks in this build

- **Salvage crate:** the existing crate, in a colour that is clearly not the cargo crates' and shows against the sea.
  In grey box, a cube in that colour. No new model.
- **Harpoon:** made of primitives in both looks (a pole with a point), on the deck and on a sailor's back. It is a
  stand-in and is said to be one wherever it is pictured.
- The builder takes pictures from the deck of a crate at 30 m, at 15 m and alongside, in both lanes, with art and in
  grey box, and one of a sailor with the harpoon stowed. They go in `docs/art/review/crate-salvage/` for Joel. If a
  crate cannot be picked out at 30 m, that is reported to Joel with the picture; the builder does not invent a marker.

## 9. Words that need Joel (all placeholders until he writes them)

- The prompt for taking a floater by hand.
- The prompt when E is aimed at a salvage crate without the harpoon.
- The prompts for stowing the harpoon and taking it out.
- The pay screen line for crates and the count on the voyage's top line.
- What the thing is called on screen: "crate", "salvage", "flotsam".

## 10. Checks

Unit tests, with no Unity scene:
- the pay sum: hull pay plus bonus times crates; zero when sunk whatever the crates; zero crates leaves today's pay
  unchanged for every case the existing tests cover;
- the schedule: the same seed gives the same times, sides and lanes; no crate before the first 15 seconds or in the
  last 15; gaps stay inside 20 to 30 seconds; both lanes and both sides occur.

Scenario rows, each run with art and in grey box, each key shown failing under a deliberate break (the repo's rule):
- a crate appears 30 m ahead, drifts past, and is gone 40 m astern; the number alive stays small;
- at the rail, a hand takes a near crate into the hands; the same hand is refused a crate 2.5 m out;
- a hand at the rail takes a floating tape roll;
- the harpoon is stowed, shows on the sailor on both machines, and comes back out into the hands;
- with the harpoon stowed, E brings a far crate aboard; without it, E is refused on a crate and still works on a lost
  tape roll; with full hands it is refused, as today;
- at arrival: a crate on deck pays; one in the sea, one jammed in a hole and one held by a swimmer do not; a sunk boat
  pays nothing;
- without the harpoon, with a tape roll and a crate both near the crosshair, E takes the tape roll;
- the harpoon jams into a leaking hole and comes out again; the player with it stowed leaves and it drops on the deck;
- a hand is refused a Nibbler in the water;
- host and joiner show the same count, bonus, pay and purse (a `pair` scenario);
- Sail Again: no crates left, slots empty, the harpoon back on deck;
- an existing row that sails a voyage without asking for crates meets none.

## 11. Decisions Claude made, for Joel to confirm or reverse

1. Hands at the rail can take anything floating, not only salvage crates.
2. Without the harpoon, the free hook still works on the crew's own gear and refuses salvage crates. The other way
   would be one rule (no harpoon, no hook at all), which changes repairs: a tool lost overboard would need the harpoon
   or a hand at the rail.
3. The harpoon is stowed with a key while held and taken out with the same key; it can be handed on. In the finished
   game a gadget comes only from the shop, so being able to drop it may not survive.
4. The hook still needs empty hands, as today. So the harpoon costs you what you are carrying as well as the seconds.
5. A sunk boat pays nothing, crates included.
6. Nothing announces a crate.
7. The salvage crate is told apart by colour alone, and the harpoon is primitives.
8. The count of crates aboard shows on the voyage's top line.
9. The starting numbers: 30 m ahead, every 20 to 30 seconds, half near and half far, removed 40 m astern.
10. The three cargo crates already on deck still pay nothing.
11. The schedule counts real seconds, and automated runs get crates only when a scenario asks.
12. The harpoon is a plain prop: it can plug a hole, and Nibblers do not hide beside it.
13. Without the harpoon, the crew's own gear wins the aim over a crate.
14. A stowed harpoon drops on the deck when its holder leaves the game.
15. Hands cannot take a Nibbler out of the water. The asking window holds the exact reach; the host allows slack.

Items 11 to 15 answer questions a fresh reader raised when checking this document against the code. The same reader
found one wrong statement (that someone could join mid-voyage); it is corrected.

## 12. Left to the builder

The key for stowing; the reach number for hands on a floater; how a floater passes into the hands; how salvage crates
and the harpoon get their ids and reach a joiner; where the harpoon starts on the deck; the colour; the file layout;
how the schedule is stored. Each choice is recorded with what it costs if wrong, as on the earlier branches.

## 13. What the playtest should answer

- Does anyone leave a leak for a crate, and is there shouting?
- Does anyone fall in reaching for one?
- Is the harpoon passed around, hoarded, or left on the deck?
- Are too many crates caught (a chore) or too few (ignored)? Is a far crate too easy with a hook that cannot miss?
- Does a deck full of crates get in the way of repairs, and is that funny or annoying?

Keep, change or kill is Joel's call after people have played it.

## 14. After this build, in order

1. The shop and real gadgets: the net for the middle distance, a harpoon that flies, can miss and is hauled in, and
   the hammer and the bottomless bucket.
2. Making crates harder to keep: a Nibbler that steals them, crates that weigh the boat down.
3. The look and the sound: a model for the salvage crate and the harpoon, a splash, a thud on the deck.

## 15. What nobody has checked

- Nothing in this document has been built or run. The M1 playtest of the repair game itself has not happened.
- Whether a 0.6 m crate can be seen from the deck at 30 m, with art or in grey box.
- The distances for the lanes are worked out from the code's numbers, not measured in the game.
- Whether roughly ten crates a voyage is too many or too few.
- Raft and Sea of Thieves, the two games this resembles, are described from memory and were not looked at.

## 16. Amendments after the whole-branch review (for Joel to confirm or reverse)

The first build followed sections 5.3 and 5.4 as written. A review of the whole branch found that two of those rules,
followed exactly, go wrong in the first minute of play. Both changes below are rulings that Claude (the agent running
the build) made on your behalf during that review, for you to confirm or reverse; they were built in the fix wave that
followed. The rest of this document is unchanged. Each needs your yes or no.

1. **A hooked salvage crate lands clear of the player who hooked it, and of whatever is already where it lands.**
   Section 5.3 says the harpoon's hook "does exactly what today's hook does" and lands the thing 1.2 m in front of the
   player. For a 0.6 m crate hooked by someone standing at the rail facing the sea (the natural way to reach a far
   crate), that spot is just inside the hull's edge and inside the player. During the build one crate that landed inside
   the player and on a cargo crate was thrown back out of the boat; in three later trials of the old rule from the rail
   the crate stayed aboard and the player ended up standing on it. A second crate hooked from the same spot landed inside
   the first. Now, for salvage crates
   only: if the landing spot is less than 0.8 m from the player, the crate lands 1.2 m from the player toward the middle
   of the deck instead; and if something already stands there, it is let go higher (its own height plus 5 cm, up to three
   times) and falls onto it. The crew's own gear (a lost tool, the harpoon itself) lands exactly as before. Cost if
   wrong: you wanted the hook untouched; this is one rule to take out.
2. **A crate in the hands of someone standing on deck counts as aboard, wherever the crate itself is.** Section 5.4 says
   a held crate counts if it is inside the hull's outline, and also that a crate held by a swimmer does not. A held crate
   rides 1.9 m in front of the eyes and the hull is 1.5 m from its middle to its side, so a player on deck who turns to
   face a side holds the crate out over the water: the count dropped as they turned, and facing the wrong way at arrival
   would have cost the bonus. Read together, the two sentences make the holder what matters. Now a held crate counts
   when the person holding it is not swimming and is standing inside the hull's outline; a loose crate counts as before.
   Cost if wrong: a player on deck holding a crate out over the sea at arrival is paid for it; a few lines put it back.
