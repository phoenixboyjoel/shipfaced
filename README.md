# Shipfaced (working title)

A co-op boat-delivery game for a crew of friends, in the wobbly, voice-driven vein of R.E.P.O., Lethal Company and Content Warning. Built in Unity 6 with FishNet, for Steam.

Every job is someone else's boat that has to get from one port to the next. The boat is infested with Nibblers, small stowaways whose only joy is punching holes in hulls. You patch, plug, bail and haul salvage while the sea makes it worse. At port the buyer inspects the hull and docks your pay for every hole and every strip of tape.

The ten-second clip: a friend grabs a screaming Nibbler and jams it into the hole it just made.

## Status

Early prototype, in active development. There is no public build; `game/Builds/` is not in the repository.

- It has not been through a playtest with real players. Almost every run so far is an automated scenario driving the game from inside.
- Joining by five-character code, Steam invites and voice chat are written, but not yet run by people on two machines.
- Every model is at "review" and every sound is synthesized in code. On-screen text is placeholder.
- Prices, hull sizes and fees are stand-in numbers.

The first milestone only passes when four people play for 30 minutes, laugh without prompting, and ask for another run. The protocol is in [docs/playtests/m1-protocol.md](docs/playtests/m1-protocol.md).

## What is in the game today

- **Tavern lobby.** Sailors in 8 colours and 6 hats, a chest to change your look, and a poster you stab with your knife to sign on for the voyage.
- **The voyage.** Fix holes with tape, paste, bungs and planks, and bail with a bucket. Leave it too long and the boat sinks.
- **Nibblers.** They punch the holes. They can be grabbed, thrown overboard, or jammed into a hole as a short-lived plug.
- **Salvage.** Crates drifting in the sea, taken by hand or with an aimed harpoon.
- **Threats and health.** A kraken arm from the second voyage on, punching, five health pips, and getting knocked out cold until a crewmate brings you round.
- **The barrels.** Take a swig and deal with the wobble.
- **Two ships.** A dinghy and a larger sloop with more hole sites, a bigger hull, a higher fee and extra tools.
- **Two ports.** A tavern and a bare dock; each voyage ends at the other one.
- **A shop.** The crew's shared purse buys supplies for the next voyage only.

## Controls

| Input | Does |
|---|---|
| WASD, mouse | Move and look |
| Space, Left Shift | Jump, run |
| Left mouse, right mouse | Grab or drop, throw |
| E | Use: hold on a hole to fix it, jam a crate in or pull it out, hook a floater, scoop or tip the bucket, swig from a barrel, bring a crewmate round |
| F | Punch (empty hands) |
| G | Stow or take out the harpoon |
| V, M | Hold to talk (with push to talk on), mic off and on |
| C | Copy the boat's code, at the dock |
| Tab | Settings and voice |
| Esc | Free the mouse |

## How it is built

**The ship never moves.** Players and physics props on a rocking, moving vessel is the classic hard problem for this kind of game. Shipfaced sidesteps it by splitting the world in two:

- *Ship space* is the boat and everything aboard. The hull sits at the world origin and never translates or rotates, so the deck is ordinary static geometry with full physics.
- *Ocean space* is a single root holding the sea, sky, islands and anything in the water. It scrolls and tilts past the boat. Things in it are kinematic and store a position relative to that root, which is cheap to sync.
- Going over the rail is a handoff from one space to the other.

Rocking is faked aboard rather than simulated: gravity stays straight down, and loose props and players get a sideways "slosh" push derived from the sea state. Waves are computed on every client from synced time, using the same function in the shader and in C#. A per-player horizon-lock setting decides whether you see the deck rock or the horizon swing.

The full reasoning, including what was rejected, is in the [design document](docs/superpowers/specs/2026-11-22-shipfaced-design.md) (section 9). Two throwaway spikes that tested the idea before the game was started are in [prototypes/](prototypes/README.md).

**Stack**

| Layer | Choice |
|---|---|
| Engine | Unity 6.3 LTS (6000.3.21f1), URP |
| Netcode | FishNet 4.7.2; one player hosts |
| Transport | Steam relay through Facepunch.Steamworks, with a LAN fallback |
| Art | Models are Python scripts run in headless Blender; `-greybox` swaps in primitives |
| Joining | A public Steam lobby carries a five-character code (`Net/SteamLobby.cs`); no server of our own |
| Voice | MetaVoiceChat (microphone, Opus coding) carried by our own messages through the host (`Net/VoiceSync.cs`, `Game/Voice/`) |
| Audio | Synthesized in code |

Steam builds borrow Valve's test app id (480, "Spacewar") until the game has its own.

## Repository layout

```
game/                      Unity project
  Assets/Shipfaced/Game/   gameplay, UI, scene builders
  Assets/Shipfaced/Sim/    rules and numbers with no MonoBehaviours (hull, boats, sea, Nibbler brain)
  Assets/Shipfaced/Net/    FishNet sync components and the Steam lobby
  Assets/Shipfaced/Tests/  EditMode tests
  Packages/                FishNet, vendored
prototypes/                the two M0 spikes (separate Unity projects)
tools/                     unity.ps1, art.ps1, the Blender model scripts, playtest packaging
docs/                      design specs and plans, art style sheet, playtest protocol
```

## Building and testing

You need Windows, Unity 6000.3.21f1, PowerShell 7 and Git LFS (models and textures are stored in LFS). Blender is only needed to rebuild art.

```powershell
git lfs install
git clone https://github.com/phoenixboyjoel/shipfaced.git
```

Everything else goes through one wrapper:

```powershell
pwsh tools/unity.ps1 setup                 # project settings, URP, scene, materials
pwsh tools/unity.ps1 test                  # EditMode tests
pwsh tools/unity.ps1 build                 # development player in game/Builds/Shipfaced/
pwsh tools/unity.ps1 selftest <scenario>   # one window running a scripted scenario
pwsh tools/unity.ps1 pair <scenario>       # a host window and a joining window on 127.0.0.1
pwsh tools/unity.ps1 all                   # every registered scenario
```

There are around 180 EditMode tests and about 60 scripted scenarios. A scenario launches the real player with `-autotest`, plays a short script, and writes a JSON result that the wrapper checks. `pair` scenarios can add artificial lag with `-LagMs`. The header of [tools/unity.ps1](tools/unity.ps1) documents every switch.

Known flakiness: a few two-window scenarios (`net-carry`, `overboard`, `salvage-drift`) fail roughly one run in twelve for reasons not yet found.

## Licence

The game's own code is MIT; see [LICENSE](LICENSE). The lettering is Trade Winds and Shantell Sans, both under the SIL Open Font License, kept beside the fonts in `game/Assets/Shipfaced/Resources/Fonts/`. FishNet is vendored under its own licence, which is in its package folder. The voice packs in `game/Assets/ThirdParty/` are MIT and BSD, see its [NOTICES.txt](game/Assets/ThirdParty/NOTICES.txt). Facepunch.Steamworks and the Steamworks runtime in `game/Assets/Plugins/` are third-party binaries and keep their own terms.

Phoenix Feather Studios
