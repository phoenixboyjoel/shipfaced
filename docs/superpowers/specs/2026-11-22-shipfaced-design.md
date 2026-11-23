# SHIPFACED (working title) - game design and build plan

Date: 2026-11-22. Status: draft for Joel's approval. Nothing is built yet.

Labels used below: **[Joel]** = from your pitch. **[Call]** = my decision, yours to overturn.
**[Evidence]** = from research this session, with source. Every number is a starting value to tune, not a result.

---

## 1. The game in one breath

You and up to five friends are a boat delivery crew. Every job is someone else's boat that has to get
from port A to port B. The boat is infested with Scuttlers, small stowaways whose only joy is punching
holes in hulls. You patch, plug, bail, steer, fish and haul loot while the sea throws pirates, storms
and eventually a kraken at you. At port the buyer inspects the hull and docks your pay for every hole
and every strip of duct tape. You spend what is left, vote on the next boat, and go again until the
crew dies or goes broke.

The clip, in ten seconds: a friend grabs a screaming Scuttler and jams it into the hole it just made.

## 2. Intent

- **[Joel]** Friendslop: dumb, wobbly, voice-driven fun in the vein of R.E.P.O., Lethal Company,
  Content Warning and How to Fish. Steam release with built-in online multiplayer.
- **[Joel]** Loop: sail A to B, get paid, buy upgrades, pick a harder boat, repeat until death.
- **[Joel]** Pay scales with how well the boat was protected and repaired.
- **[Joel]** Boats range from a dinghy or raft to large multi-deck ships. Port has a crew vote on the
  next boat. Harder boat, more money.
- **[Joel]** Threats: saboteurs aboard, pirates, a kraken at higher difficulty.
- **[Joel]** Loot: treasure, fish, birds. Cosmetic crates found at sea unlock only if carried to port.

### Goals
1. A stranger understands the game from a ten-second clip.
2. Four friends laugh out loud within their first voyage.
3. Playable solo, best at 3 to 5.
4. Early Access on Steam in roughly eight months, built by one person plus agents.

### Non-goals (for launch)
Public matchmaking, PvP, crafting or base building, open world, story campaign, console ports,
paid cosmetics, dedicated servers.

### Anti-goals (these make it a failure even if it works)
- Repair feels like a chore list. R.E.P.O. started as a cleaning game and its developers cut cleaning
  because doing it together was not fun
  ([PC Gamer](https://pcgamer.com/games/horror/repo-dev-says-it-wasnt-actually-inspired-by-lethal-company-and-started-as-a-singleplayer-cleaning-game-it-was-nice-but-far-from-what-repo-is-now), search snippet only).
- One skilled player can do everything while the others watch.
- A sinking boat is a slow, hopeless grind instead of a short, funny disaster.
- The project repeats Last Boat Out: 579 automated tests, about a hundred documents, one crab, and
  no human has played it (per its own README; I did not run the build).

## 3. What the research changes

**The niche is not empty.** No game has this exact pitch, but six boat-crew friendslop games shipped or
were announced in 2026, and none has passed about 450 reviews:
[Bilge Rats](https://store.steampowered.com/app/5075310) (debt, job board, bilge water),
[Barely Afloat](https://store.steampowered.com/app/5440350) (plank patching, bailing, hats),
[Ship Happens: Pirates Wanted](https://store.steampowered.com/app/4992950) (2027),
[Poop Deck](https://store.steampowered.com/app/4393200) (2027, one player is secretly unreliable),
[Water You Doing?](https://store.steampowered.com/app/4429930) (released, 59% positive),
[Holey Ship](https://store.steampowered.com/app/4475470). The theme will not sell this. The feel will.

**The genre is winner-take-most.** One vendor report counts 288 tagged friendslop releases from
Jan 2025 to Sep 2026: 57% got under 50 reviews, 8.7% reached 1,000
([Solarsuit](https://analytics.solarsuit.games/data/posts/friendslop/friendslop-report-2026-10.pdf), single source).
Plan for a cheap, fast build with hard go/no-go gates, not a masterpiece budget.

**Three things separate this from the six competitors** [Call]:
1. Scuttlers are physical toys, not a hazard timer. You grab them, throw them overboard, trap them in
   barrels, or use them as plugs.
2. Anything is a plug. Any grabbable object of roughly the right size can be jammed into a hole.
3. The damage deposit. You are delivering someone else's boat, so every repair choice is a money choice.

**Design lessons adopted**
- No player traitor. Rare tried betrayal inside a Sea of Thieves crew and found it horrible
  ([Game Developer](https://www.gamedeveloper.com/design/how-emotional-psychology-and-the-goonies-inspired-i-sea-of-thieves-i-)).
  Scuttlers are NPCs. Poop Deck already owns the player-liability angle.
- Dead players stay in the fun. The top R.E.P.O. mods let dead players keep participating
  ([Thunderstore](https://thunderstore.io/c/repo/?ordering=most-downloaded)).
- No leader. PlateUp avoids any one player driving the menus
  ([Nintendo Life](https://www.nintendolife.com/features/avoiding-co-op-frictions-and-frustrations-in-roguelite-restaurateur-plateup)).
  Voting is physical and simultaneous.
- Holes grow only when re-hit, never on a timer, as in Sea of Thieves
  ([wiki](https://seaofthieves.wiki.gg/wiki/Hulls)). Otherwise flooding is a death spiral.
- Motion comfort ships on day one. A rocking deck in first person is a bigger risk than anything the
  reference games do, and two of them needed mods to fix camera motion.
- Repetition is the top complaint for both Lethal Company and R.E.P.O.
  ([VaporLens](https://vaporlens.app/app/3241660/r_e_p_o)). Voting on boats is not content.
  Variety has to come from boats, threats and route modifiers that combine.

## 4. The loop

```
PORT (3 to 5 min)                        VOYAGE (8 to 12 min)
  buyer inspects hull -> payout            board, cast off
  sell loot, bank cosmetic crates          steer, patch, plug, bail
  pay harbor fee                           fish, net birds, hook flotsam
  shop                                     survive events (storm, pirates, kraken)
  job board: vote on next boat   ------>   arrive (or sink and wash ashore)
```

A run is a chain of voyages. A typical session is 5 to 8 voyages, 60 to 90 minutes.

### Payout
- **Delivery fee** set by the contract (boat tier x route length x hazard modifiers).
- **Hull condition** starts at 100% and is assessed on arrival [Call, starting values]:

| At arrival | Condition lost |
|---|---|
| Open hole, small / large | 8 / 15 |
| Hole jammed with an object | 5 |
| Hole taped | 3 |
| Hole plugged with a bung | 2 |
| Hole planked and nailed | 1 |
| Standing water, per 5% flooded | 1 |
| Broken fixture (mast, wheel, lantern, cannon) | 5 |

- **Pay = delivery fee x condition.** Fast ugly fixes keep you afloat and cost you at the dock. Proper
  repairs take two hands, time, and usually two people. Before arrival there is always a scramble to
  redo the tape jobs properly.
- **Loot** sells on top. **Cosmetic crates** are banked for the whole crew the moment they touch the dock.
- **If the boat sinks:** no delivery fee. Survivors cling to wreckage and wash ashore with whatever
  loot they are physically holding. The run continues if they can cover the fee.

### Pressure [Call - this is an addition to your pitch]
Your pitch ends a run only on death. Without something else, the safest play is to vote for the easy
boat forever. Proposal: a **harbor fee** due at every port, rising about 25% each time. Miss it and
the run ends ("license revoked"). This is Lethal Company's quota in different clothes and it is what
forces the crew onto harder boats. Bilge Rats uses a debt framing, so the fee should stay a small
piece of fiction, not the headline.

### What persists
- Lost on run end: money, gear, crew upgrades.
- Kept forever: cosmetics, captain's log (stats, best run), boat classes you have ever delivered.
- **[Call]** A wipe never takes cosmetics that were already banked.

## 5. The boat

### Holes
- Each boat has authored hole sites along the hull. A site goes intact -> cracked (audible, visible
  warning) -> small hole -> large hole. It grows only when hit again.
- Water flows in by hole size and by whether the site is below the waterline. As the boat floods it
  rides lower and more sites go under.
- Each compartment has its own water level. A painted line on the hull shows the point of no return
  at about 70% flooded. Past it the boat goes down in 20 to 30 seconds, with enough time to grab one
  thing and jump.

### Fixes [Joel: tape, paste, plugs]

| Fix | Speed | Holds | Notes |
|---|---|---|---|
| Jam anything in it | instant | until knocked loose | fish, boots, loot, a Scuttler (20 s, then it pops out angry), a crewmate |
| Duct tape | 2 s | peels after ~90 s or one hit | cheap, one hand |
| Sealant paste | 4 s | until hit twice | messy, sticks props and players to the hull |
| Bung and mallet | 5 s | until hit twice | small holes only |
| Plank and nails | 10 s solo, 3 s with a holder and a hammerer | permanent | two hands, planks are long and awkward below deck |

### Getting water out
Bucket (scoop it, carry it up, throw it over, or at a friend). Two-person seesaw pump, faster and
loud. Deeper water fills buckets fuller, which gives a natural recovery curve. Water slows walking
only above the knee.

### Running the boat
Someone has to steer or you hit rocks, and the helm cannot see below deck. Bigger boats add sails or
an engine to tend, an anchor, a lookout spot and cannons. No role is assigned. Roles emerge from
where things are on the boat.

### Boat ladder [Joel: dinghy to multi-deck]

| Tier | Boat | Decks | Crew sweet spot | New thing |
|---|---|---|---|---|
| 1 | Leaky dinghy / raft | 1 | 1 to 3 | oars, 4 hole sites |
| 2 | Fishing trawler | 1 + hold | 2 to 4 | engine, hold, fishing gear |
| 3 | Tugboat | 2 | 3 to 5 | separate compartments, pump |
| 4 | Merchant brig | 3 | 4 to 6 | sails, cannons, cargo that shifts |
| 5 | Party galleon | 3 + cabins | 5 to 6 | everything, plus many places for Scuttlers to hide |

Early Access launches with these five. Setting is deliberately timeless cartoon nautical: duct tape
and peg legs coexist.

## 6. Threats

Threats come from a per-voyage budget scaled by boat tier, route modifiers and player count.
Every threat has an audio tell before it acts.

| Threat | Does | Counter |
|---|---|---|
| **Scuttler** (every voyage) | hides in crates, punches holes, giggles | grab, throw overboard (swims back in ~30 s), barrel it, jam it in a hole |
| Driller Scuttler | makes large holes | needs two players to lift |
| Thief Scuttler | grabs loot and runs for the rail | tackle it |
| Storm | big tilt, loose things slide, lightning breaks fixtures | tie things down, hold on |
| Reef and rocks | hull hits from outside | steer, lookout |
| Sharks | punish going overboard | life ring, rope ladder |
| Pirate skiff | boarders steal loot, cannonball holes | fight, cut grapples, return fire |
| **Kraken** (tier 4+ or cursed routes) | tentacles grab players and props, crush fixtures, open large holes | beat tentacles back, feed it loot to buy time |

Later, as updates: ghost ship, whirlpool, fog banks, mines, an NPC rival delivery crew.

## 7. Loot, shop, cosmetics

- **Loot** is physical and has to be carried. Flotsam (grappling hook), fish (rod off the side), birds
  (net; they fly off if dropped), treasure (rare wreck sites that tempt a detour). It slides overboard
  in storms and Thief Scuttlers want it.
- **Money is one shared crew purse.** [Call, matches Lethal Company and R.E.P.O.]
- **Shop** sells consumables (tape, planks, paste, bungs), tools (mallet, bucket, hand pump, rod, net,
  hook, harpoon, life ring, flare, lantern), crew upgrades (grip, stamina, swim, lungs) and boat kit
  for the next voyage only (bilge pump, hull bracing, Scuttler traps). Gear lives in a sea chest that
  moves from boat to boat. About 25 items at launch.
- **Cosmetics [Joel]** come only from crates found at sea and carried to the dock. Hats, eyepatches,
  peg legs, hooks, uniforms, beards, shoulder birds. Four rarities. 60+ at launch. Never sold.
  R.E.P.O. added exactly this model in May 2026 with 500+ items and no microtransactions
  ([Patchbot](https://patchbot.io/games/repo/articles/136-repo-v040-the-cosmetic-update), search snippet only).

### Job board vote [Joel]
Three contracts are pinned to a board: boat, route, hazard modifiers, fee. Each player throws their
knife into the poster they want. Most knives wins, ties break at random, 45 second timer. There is no
host-only button.

## 8. Players, death, comfort

- **1 to 6 players** at launch [Call]. Lethal Company's most downloaded gameplay mod is a bigger-lobby
  mod (27M) and How to Fish raised its cap from 4 to 8 after launch. Build so 8 is possible.
- **First person**, with your own wobbly body visible [Call]. All the tone references are first person.
- **Proximity voice**, with range and muffling treated as core tuning. Voices carry across a small
  boat and get muffled through decks.
- **Death:** you come back as a seagull. You can fly, squawk (your voice, pitch-shifted, heard only at
  close range), and drop things on people. You get your body back at the next port. A shop item
  revives mid-voyage.
- **Solo** works on tiers 1 to 3 with a smaller threat budget.
- **Joining** happens at port only. The run saves at every port on the host, so a host crash loses at
  most one voyage.
- **Comfort options at launch:** horizon lock 0 to 100% (default 100), head bob off, camera shake
  off, FOV slider, center dot. Horizon lock is a camera setting only, see 9.2.

## 9. Technical design

### 9.1 Stack

| Layer | Choice | Why |
|---|---|---|
| Engine | Unity 6.3 LTS (6000.3.21f1 is installed), URP | Every reference hit is Unity. I found no commercially successful physics-heavy 3D online co-op game on Godot, and Godot has no stock physics prediction or turnkey voice. |
| Netcode | FishNet (free at any player count) | Used by How to Fish, Schedule I and Mage Arena per its [showcase](https://fish-networking.gitbook.io/docs/overview/showcase). Has rigidbody prediction if host-only physics feels laggy. Fur-Ever Yours already has FishNet scaffolding. |
| Transport | Steam relay through FishyFacepunch or FishySteamworks | No server bill. Steam lobbies and invites. |
| Voice | Dissonance (about $110, one time) | Works over Steam P2P, has a FishNet integration. Fallback: hand-rolled Steam Voice. |
| Water | Own wave function, same math in shader and C#, driven by synced time | Deterministic on every client, free. |
| Save | Versioned JSON (existing library card) | Host run save plus per-player cosmetics. |
| Scripting backend | Mono | Leaves the game moddable. Both reference mod scenes are large. |

**Rejected:** Photon (what R.E.P.O. and PEAK use) costs per concurrent player and PUN 2 is in
maintenance. Netcode for GameObjects (what Last Boat Out uses) has no prediction and its 3.x line
requires Unity 6.7, so 2.x is a dead end. Godot, for the reasons in the table.

### 9.2 The ship never moves [Call - the key technical decision]
Players and physics props on a moving, rocking vessel is the classic hard problem here. Lethal
Company's vehicle needed mods to stop riders desyncing. Last Boat Out spent a large share of its
effort on exactly this (support frames, hull mass ledger, real buoyancy).

This game sidesteps it for the place where nearly all play happens, the deck:

**Two spaces.**
- **Ship space** is the boat and everything aboard. The boat sits at the world origin and never
  translates or rotates. Its decks are ordinary static level geometry with full physics.
- **Ocean space** is one world root holding the sea, sky, islands, other vessels and anything in the
  water. It scrolls past and tilts. Things in ocean space are kinematic and simple: swimmers,
  floating loot, sharks, a pirate skiff. They store a position relative to the ocean root, which is
  easy to sync. Nothing in ocean space is a physics rigidbody.
- **Crossing the rail is a handoff.** A prop or player that goes overboard leaves physics and becomes
  an ocean-space floater or swimmer. Boarders arrive on a scripted jump and become ship-space actors
  when they land.

**The sea pose** is what positions ocean space against the boat. It has two parts:
- Waves: computed on every client from synced time plus a few sea-state numbers the host sets.
- A small host-replicated struct, sent at low rate and smoothed: heading, speed, draft (how low the
  boat rides), list and trim (lean from uneven flooding), plus one-off jolts.
The host uses the same pose to decide which hole sites are under water.

**Rocking is faked aboard, not simulated.** Gravity stays straight down. Loose props and players get
a sideways "slosh" push derived from the sea pose, exaggerated for comedy. This avoids changing
global gravity every frame (which would also tilt particles, birds and ragdolls, would not wake
sleeping props, and would need unrealistic angles before anything slid). Reef hits, kraken slams and
hard turns are slosh impulses plus camera shake. Bilge water is drawn as a plane tilted by the pose,
so it pools on the low side.

**Camera.** The world pose is identical for every client. Comfort is a local camera setting only:
"horizon lock" from 0 to 100%. At 100% your view stays level with the horizon and you see the deck
rock under you, which is how a real boat looks and is the default. At 0% the view is locked to the
deck and the horizon swings. Swimmers and seagulls always see a level sea and a rocking boat.

**Falling overboard [Call].** The boat keeps sailing. Cruising speed is slow enough that a swimmer
falls behind gradually, and the crew has to throw a life ring on a rope, drop anchor, or leave them
to the sharks. Loot that goes over floats away in ocean space and can be hooked back.

**Water [Call].** Cheap and readable. Interior water is a visual plane per compartment driven by the
gameplay water level, with a simple float force on props below it. The sea is masked out of the hull
interior. Sinking past the line is a scripted 20 to 30 second sequence: the mask drops, water rises
through the decks, and everyone still aboard floats out into ocean space. Below the surface is a
tint and fog only. There is no underwater play.

**What this rules out:** a second player-crewed boat in the same session. Rival crews, if they ever
exist, are NPC vessels.

**Reviewer dissent, recorded.** The independent builder review argued that if overboard play and
boarding are central, a conventional rotating hull with ship-local sync may be no more work than
this. My position is that the deck is where the physics comedy lives and ocean space can stay
kinematic. Spike M0(a) decides it. The fallback is a rotating hull with everything aboard synced in
ship-local space.

### 9.3 Authority
- Host owns holes, water levels, Scuttlers, threats, money and results.
- Each client owns its own movement, sanity-checked by the host.
- Props are host-simulated. Ownership passes to whoever grabs one so carrying feels immediate.
  R.E.P.O. keeps everything on the host and players feel the lag.
- Characters sync root, input and state only. Wobble and ragdoll are simulated locally on each client.
- No host migration. On host loss the crew returns to the last port save.
- Friends-only lobbies. No anti-cheat.

### 9.4 Reuse (none of this was run or verified by me)
- **Fur-Ever Yours:** FishNet bootstrap, FishyFacepunch transport, Steam lobby create, invite and
  join. Its README says the lobby flow is wired and gameplay objects are not yet networked.
- **Last Boat Out:** ideas and pure math only (water field sampler, carry rules, bilge logic). Its
  boat physics is deliberately realistic and bound to a different netcode, so it is not a base.
- **Studio library:** versioned JSON save, generic object pool, typed event bus, model postprocessor.
- **Art pipeline:** Blender to GLB to glTFast, per the studio standard. Check the asset index before
  making anything.

### 9.5 Art and audio
Chunky low-poly, flat colors, googly eyes, bean-shaped sailors with floppy arms. Scuttlers are the
mascot and need the most love. Audio carries the comedy: every threat has a tell, Scuttlers giggle
and scream, and the hull groans as it fills.

## 10. Approaches considered

| Approach | Trade-off | Verdict |
|---|---|---|
| **A. Unity 6 + FishNet + Steam relay, static ship** | Free at scale, proven by 2025-26 hits, removes the hardest netcode problem. Depends on a small-team library. | **Chosen** |
| B. Unity 6 + Photon | Fastest to a working prototype, most hit precedent. Monthly cost that grows with success, and the entry-level product is in maintenance. | Rejected |
| C. Evolve Last Boat Out | Real boat physics already exists. Realism-first design, dead-end netcode branch, and the process that stalled it. | Rejected; borrow ideas |
| D. Godot 4.5 | No license or seat cost, engine you know. No genre precedent, physics sync and voice are do-it-yourself. | Rejected |

## 11. Build plan

Rule for every milestone: it passes only when real people have played it in a recorded session.
Test counts do not pass a gate.

| # | Milestone | Target | Passes when |
|---|---|---|---|
| M0 | Two spikes. (a) Static ship: deck rocking with slosh force, horizon lock at 0 and 100, a prop and a player going overboard and coming back, a skiff alongside, draft and list from flooding. (b) Two Steam clients grabbing one prop over relay. | Dec 13, 2026 | The deck feels like a boat to you at both camera settings, the overboard handoff does not look broken, and carrying feels fine at real-world ping. |
| M1 | Dinghy greybox: holes, all five fixes, bucket, flooding, sinking, one Scuttler, payout screen | Jan 17, 2027 | Four people play 30 minutes, laugh without prompting, and ask for another run. |
| M2 | The loop: port, shop, harbor fee, job board vote, three boats, loot, seagull, saves | Feb 28, 2027 | A crew plays a full 60 minute run and argues about the vote. Steam page goes live. |
| M3 | Threats and cosmetics: storm, reef, sharks, pirates, kraken, crates, 30 cosmetics, comfort options | Apr 18, 2027 | Fresh testers, nobody quits from motion sickness. Register for Next Fest by Apr 25. |
| M4 | Demo: tiers 1 to 2, polish, clip-friendly moments | May 31, 2027 | Demo submitted. Next Fest runs June 14 to 21, 2027. |
| M5 | Early Access: five boats, 60+ cosmetics | July 2027 | Launch at $7.99 with a launch discount. |

**Kill criteria.** If M1 testers do not laugh, stop and rethink before building the loop. If M0
shows that neither the static ship nor the fallback feels right, stop.

**Why not February Next Fest:** registration closes Jan 10, 2027 and a game gets one Next Fest ever.

**Money needed** (each needs your OK before spending): Steam app fee $100. Dissonance about $110.
Unity Personal is free under $200K revenue.

**Go to market, short version.** Price $7.99 in a genre that sits at $5 to $10. No paid cosmetics.
Steam page about five months before launch; in this genre a long wishlist campaign does not predict
outcomes, a demo that produces clips does. Friends-only lobbies at launch.

## 12. Left to the builder
Exact tuning values, hole site counts per boat, Scuttler AI details, UI layout, wave parameters,
which Steam transport wrapper, folder structure inside the Unity project, shop prices.

## 12a. M0 spike results (2026-11-23)

- **Spike A, static ship: KEEP.** Joel played it and said it feels like a boat. One player, one
  sitting, greybox. Mechanics passed the automated run (props slide, overboard and back, boarder
  handoff, flooding list, sinking, 59 fps, 0 errors). Section 9.2 stands. The rotating-hull fallback
  is dropped.
- **Finding from A:** because the hull is static and axis-aligned, hiding the sea inside it is a
  footprint clip in the ocean shader. Showing water above gunwale height inside the footprint gives
  "deck awash" with no extra system.
- **Spike B, carry authority: grabber simulates.** Mean gap between hand and crate for the joining
  player: 0.60 m (67 ms round trip) and 0.95 m (339 ms) when the host simulates, 0.15 m at both when
  the grabber simulates. Section 9.3 stands. Joel has not yet judged the feel himself.
- **Still open from M0:** the Steam relay path has never been run (needs two accounts on two PCs),
  FishNet's NetworkObject sync and prediction were not exercised, and throw agreement between
  windows was not measured.
- **Tooling notes:** FishNet 4.7.2 compiles on Unity 6000.3.21f1. Its lag simulator only runs in
  development builds. `Start-Process -Wait` hangs on Unity batch mode; wait on the process handle.
  The studio `pfs new-project` command and `unity-game` template are stubs.

## 13. Not verified
- Trademarks for "Shipfaced". Checked: Steam search (zero results) and one web search (no game by that
  name). Not checked: USPTO, itch, console and mobile stores.
- Whether Last Boat Out or Fur-Ever Yours builds run today. I read their READMEs and file lists only.
- Whether the static ship with a faked slosh force feels right in first person, and whether the
  overboard handoff reads well. That is spike M0(a). An independent builder review of this document
  doubted it; its objections are folded into 9.2 but none of it has been prototyped.
- Sales and failure-rate figures are tracker and vendor estimates.
- The How to Fish stack comes from a mod page and the FishNet showcase, not from its developer.
- Dissonance and FishNet current pricing and license terms come from store listings found by search.
- The Next Fest dates come from Valve's Steamworks page via search summary; I did not open the page.
- The schedule assumes this is your main project. I do not know your current commitments.
