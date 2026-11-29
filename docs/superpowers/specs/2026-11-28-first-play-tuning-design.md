# First-play tuning pass: design

Status: approved by Joel on 2026-11-28 ("Approve and build", which also waived a separate review of the plan). Built on
branch `feature/first-play-tuning` (cut from `feature/crate-salvage` at `42e0400`); not merged, and not played by a person:
only automated checks have run it. What was built, the decisions made on Joel's behalf and what to try:
`docs/superpowers/plans/2026-11-28-first-play-tuning-rulings.md`. It is a small pass:
numbers and one new rule, no new systems.

Words marked **[Joel]** are his. Words marked **[Call]** are Claude's, for him to confirm or reverse.

## 1. Why

Joel played the crate salvage build alone on 2026-11-28, the first time a person has played the game.

**[Joel]** "the voyages are a little long to start since so little happens"; "the first trip felt really really really
slow to start"; "the Nibblers are incredibly non threatening right now"; "we can get rid of the crates in the boat (they
serve no purpose)"; "We dont have to throw everything at players on voyage #1".

**[Joel]** chose a quick tuning pass before the larger design (health, a way to hit things, a kraken tentacle,
drinking), and chose to swap the cargo crates for barrels in this pass.

Seven read-only reviewers looked at the build the same day. Their arithmetic from the code's numbers (not measured):
alone, the first leak comes about 90 seconds into a 300 second voyage; a player who only repairs is busy about a tenth
of the time; a Nibbler can be held for the whole voyage and never gets free; nothing changes from one voyage to the
next; and the threat thins as the crew grows.

## 2. Goals, and what this pass must not do

- Something to respond to within about half a minute of sailing, alone.
- A Nibbler cannot be switched off by holding it.
- Voyage two is a little harder than voyage one, and so on, without voyage one being crowded.
- The three objects on deck stop looking like the red bonus crates.

**Not in this pass:** player health, anything that hurts a player, a way to hit things, new creatures or sea events,
drinking, sound, the shop, a shorter voyage, new models.

**It would be a failure if:** voyage one alone became frantic; the cracked warning step was lost; or a repair behaved
differently.

## 3. What changes

All numbers are starting values, kept in one place (`Sim/NibblerBrain.cs`), to be retuned after Joel plays again.

1. **The opening.** Each Nibbler's first rest after cast-off is **4 to 8 seconds** (today 20 to 30).
2. **It finishes what it started.** When it picks a spot, a cracked spot that nobody has fixed comes first; then, as
   today, any unfixed spot that is not yet a large hole; then fixed spots; then any. The first hit on a spot still only
   cracks it.
3. **Rests get shorter each voyage.** Voyage one: 16 to 24 seconds between punches (today 20 to 30 on every voyage).
   Each later voyage takes 2 seconds off both ends, and neither end goes below the floor of 8 to 12: voyage two is 14
   to 22, voyage five 8 to 16, voyage seven and after 8 to 12. (Corrected at planning: as first written this said the
   floor was reached at voyage five, which the 2-second step does not give.)
4. **How many come aboard.** One for every two players, rounded up (today one for 1 or 2 players, two for 3 to 6). One
   more from voyage three, and one more again from voyage five. Never more than the number of players plus one, and
   never more than eight.

   | Players | Voyages 1-2 | Voyages 3-4 | Voyage 5 on |
   |---|---|---|---|
   | 1 | 1 | 2 | 2 |
   | 2 | 1 | 2 | 3 |
   | 4 | 2 | 3 | 4 |
   | 6 | 3 | 4 | 5 |

5. **A held Nibbler struggles free after 4 seconds.** The host takes it out of the holder's hands. It is dazed for 1
   second as today, and cannot be grabbed while dazed **[Call]**. It then goes to rest for 4 to 8 seconds, not a full
   rest **[Call]**, so wriggling free does not buy the crew twenty quiet seconds. Throwing it overboard (gone 30
   seconds) and jamming it in a hole (20 seconds) work as today, and four seconds is enough to do either.

   **Changed during the build [Call]:** the same short rest and the same dazed second now follow *any* release, not
   only a struggle. The first build of this rule kept today's full rest for a Nibbler the player lets go, and its
   builder showed in a run that this left a cheap way to switch a Nibbler off: grab it and let go at once, and it stayed
   quiet for 16 seconds or more. So picking a Nibbler up only stops the punch it was winding up; to be rid of it for a
   while you have to throw it overboard or jam it in a hole. Cost if wrong: grabbing feels too weak, or a lone player on
   voyage one is too busy; it is one line to put back.
6. **The three cargo crates are drawn as barrels** (the tavern's barrel, already in the game). Their bodies do not
   change: the same place, size, weight, name and id, so Nibblers still hide beside them and they can still be jammed
   into a hole. They still do nothing else; the drinking design is where they get a purpose. In grey box they stay the
   same cubes **[Call]**.

"Voyage" here is the count the game already keeps for a session: the first voyage after hosting is one, and it goes
back to one when the session ends.

What this should give alone on voyage one, by arithmetic: a crack at about 6 to 12 seconds, the first leak at about 30
to 40, then a punch about every 22 seconds.

## 4. What does not change

The 1.5 second wind-up and its giggle; grabbing a Nibbler during the wind-up to stop the punch; the hull, its four
spots, leak rates, the 70% line; every repair and its time; bailing; crate salvage and the harpoon; the pay; the 300
second voyage; the 3 second rest the automated checks use (`-fast`); every word on screen.

## 5. Checks

- Unit tests for the rules: the first rest's range; the rest's range for voyages 1, 2, 5 and 9; the table in item 4,
  including the two caps; a cracked unfixed spot is picked before an intact one, alone and with other Nibblers' claims.
- A two-window check that a held Nibbler is free again 4 seconds after it was grabbed, cannot be grabbed for the next
  second, and winds up again within 15 seconds; and that one thrown overboard or jammed inside 4 seconds behaves as
  today. Each key shown failing under a deliberate break, as on the earlier branches.
- A check on a real-rest voyage that the first wind-up alone comes 5 to 12 seconds after cast-off.
- The existing Nibbler checks that hold a Nibbler longer than 4 seconds, or that recorded which spots a seeded
  Nibbler picks first, are updated for the new rules and each change is listed. No other existing check changes.
- The picture checks that look at the deck are updated for barrels, with new pictures for Joel.
- All 42 rows (the pass itself added two rows, making 44) with art and in grey box, and the unit tests, on the last commit with game code.

## 6. For Joel to confirm or reverse

1. Every number in section 3.
2. A dazed Nibbler cannot be grabbed for that one second.
3. After struggling free it rests 4 to 8 seconds, not a full rest.
4. The cap of players plus one, which keeps a lone player at two Nibblers at most.
5. Grey box keeps cubes where the art build shows barrels.
6. The barrel is the tavern's model, which is at "review", not approved.
7. No word on screen changes. The controls hint still says "jam a crate in", which stays true of the bonus crates.

## 7. Not known

- Whether any of this is fun, or enough. Nobody has played it; the timings above are arithmetic.
- Whether two Nibblers from voyage three is too much for one player.
- Whether a lone player re-grabbing the Nibbler every few seconds is still a way to switch the game off. It now costs
  their whole attention, which is the intent; play will say.
