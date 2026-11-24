# M1 playtest protocol (dinghy greybox)

M1 is not passed by any automated test. The design's rule: a milestone passes only when real people
have played it in a recorded session. This document is how that session runs and how it is scored.

## What M1 has to prove

From the design (`docs/superpowers/specs/2026-11-22-shipfaced-design.md`, section 11):

- **Passes when:** "Four people play 30 minutes, laugh without prompting, and ask for another run."
- **Kill criteria:** "If M1 testers do not laugh, stop and rethink before building the loop."

## The session at a glance

| | |
|---|---|
| Date and time | `TODO(joel): playtest date and time` |
| Testers | `TODO(joel): the four players` (four people, including the host) |
| Observer | `TODO(joel): who observes`. If nobody is free, the observer counts from the recording afterwards. |
| Length | 30 minutes of play |
| Voice | Discord voice, everyone in one channel |
| Recording | Screen recording on the host's PC, with Discord audio, for the whole 30 minutes |
| Build | `game/Builds/shipfaced-m1-<yyyyMMdd>.zip`, made by `pwsh tools/package-playtest.ps1` |
| How to connect | Steam (Host on Steam, Invite Friends). Fallback: LAN, only if everyone is on one network |

Send testers the zip with `HOW-TO-PLAY.txt` inside it. That file covers unzipping, the Windows
warning, Steam and the firewall, and hosting and joining. It says nothing about controls on purpose.

## Before the session (the owner, once, alone)

Four remote friends can only connect through Steam, and the Steam path has never been run by a
person. Run it yourself first, with two Steam accounts on two PCs, using the same zip the testers get.

- [ ] Steam running and signed in on both PCs, a different account on each.
- [ ] PC 1: start the game, click **Host on Steam**. You arrive at the dock.
- [ ] PC 2: start the game and leave it at the main menu.
- [ ] PC 1: press Esc to free the mouse, click **Invite Friends**, invite the PC 2 account.
- [ ] PC 2: accept the invite in Steam while the game sits at the menu. The menu should say it is
      answering the invite, then put you at the dock with PC 1.
- [ ] Both: walk around, pick up the same crate together, carry it somewhere. Fix one hole together.
- [ ] Both ready up, PC 1 casts off. Play a minute of the voyage.
- [ ] During the voyage, have a third account (or PC 2 after leaving) try a late invite. It must be
      refused with a message, not dropped into the boat mid-voyage.
- [ ] PC 1 quits the game. PC 2 must land back at the menu with a line saying why ("Lost the host.").
- [ ] Note whether Steam shows both accounts as playing "Spacewar". That is expected: the build
      borrows Valve's test app id 480 until Shipfaced has its own.
- [ ] Write what happened into `docs/playtests/<yyyy-mm-dd>-steam-relay.md` (the M1 plan asks for
      this note; it is the first record of the Steam relay path ever being run).

Also try, and write down what happens:

- [ ] Close Steam on one PC in the middle of a session. The game probably does not notice, and the
      Steam buttons may stay enabled. Find out what the player sees.
- [ ] Whether the dock's **Invite Friends** and **Copy** buttons are comfortable to use, given you
      must press Esc to free the cursor first. If it is fiddly for you, it will be fiddly for four
      friends on voice.

**If Steam fails:** the fallback is LAN. Everyone must be on the same network. The host clicks
**Host**, allows the Windows Firewall prompt (private networks), and the others type the address
the host's dock shows after "Friends join at:" into the field under "Host's address:" on their menu
and click **Join**. If the four testers are not in one
place, a Steam failure means the session cannot run: reschedule rather than improvise.
`TODO(joel): decide whether the session is remote (Steam only) or in one place (LAN possible).`

## Running the session

1. Everyone joins Discord voice. Start the host's screen recording.
2. Host starts a crew (Steam, or LAN if in one place) and gets all four players to the dock.
3. **Say nothing about controls beyond the on-screen help.** Do not explain keys, fixes, the bucket
   or the Scuttler. If someone asks how to do something, point them at the screen. This session
   tests whether the on-screen help is enough; coaching ruins that.
4. Play for 30 minutes. Sail again as often as the crew wants.
5. Stop at 30 minutes, even mid-voyage. Do not offer another run; see whether they ask.

### What the observer counts

| Count | Means | Does not count |
|---|---|---|
| Unprompted laughs | A distinct moment where a tester laughs because of something in the game | Laughing at a joke someone told, or at the build being broken in a way that stops play. Several people laughing at one moment is one laugh. |
| "One more" requests | A tester asks, without being asked, to play again or keep going | Saying yes when someone asks "want another?" |

Write the minute mark and one line about what happened for each laugh. It shows what was funny.

## Afterwards

Each tester answers **separately** (direct message, not in the voice channel, so nobody echoes
anyone else):

1. What was the funniest moment?
2. What was boring?
3. Would you play again tonight?

## Pass or fail

- **Pass:** at least **three distinct unprompted laughs**, and at least **three of the four** testers
  ask for another run.
- **Fail:** anything less. Fail means stop and rethink before M2. Do not build the loop on a dinghy
  that nobody laughed at.

Record the result in the table at the bottom, then decide.

## What this build has never had

- No human has played it with a real keyboard and mouse. Every run so far was an automated
  scenario driving the game from inside.
- The Steam lobby and invite path was checked by reading the code only. Automated runs started and
  stopped a Steam host, but never created a lobby, sent an invite or accepted one.
- Whether the Scuttler's giggle is audible has not been checked.
- Every on-screen string is agent-written placeholder (`game/Assets/Shipfaced/Game/Copy.cs`).
- The Scuttler rests 20 to 30 seconds before its first move, so the opening half minute of every
  voyage is quiet. That is by design for now, not a hang.

## Things to watch for that are known design gaps, not bugs

Do not count these as bugs. Do note if they hurt the fun.

- A joining player cannot shove crates by walking into them.
- A joining player's pickup starts one network round trip late.
- On the narrow dinghy you can bail from the centreline: tipping the bucket out can count as "over
  the side" without standing at the rail.
- A swimmer left more than 40 m behind is put back near the boat. This stands in for the life ring,
  which is a later milestone.

## Result

| | |
|---|---|
| Date played | `TODO(joel)` |
| Testers | `TODO(joel)` |
| Connected by | Steam / LAN |
| Unprompted laughs (distinct) | |
| Asked for another run | of 4 |
| Verdict | Pass / Fail |
| Recording saved at | `TODO(joel)` (raw video goes to `Q:\PFS-Media\`, never `C:`) |

Funniest moments (from the answers):

Boring parts (from the answers):

Would play again tonight:
