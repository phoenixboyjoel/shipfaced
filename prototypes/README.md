# M0 spikes

Throwaway code. Each spike answers one question and then gets deleted. A "keep" verdict authorizes a
rewrite in the real project, not a copy of these files.

Both are separate Unity 6000.3.21f1 projects (built-in render pipeline, primitives only) so they
cannot leak into the game. Builds land in each project's `Builds/` folder, which git ignores.

## Spike A: `spike-a-static-ship`

**Question:** does a boat that never moves feel like a boat?

The hull sits at the world origin and never translates or rotates. The sea, sky, islands and skiff
live under one root that tilts, heaves, yaws and scrolls. Loose props and the player get a sideways
"slosh" push instead of real tilt. See design section 9.2.

Run `Builds/SpikeA/ShipfacedSpikeA.exe`. Controls are on screen. The ones that matter:

| Key | Does |
|---|---|
| 1 to 4 | sea state: calm, swell, rough, storm |
| [ and ] | horizon lock, 100% (level horizon, deck rocks) to 0% (deck fixed, horizon swings) |
| - and = | how hard the slosh pushes props and you |
| F / V, L | flood the hold up or down, flip the side it lists to. Past 70% it sinks. |
| B | a boarder jumps over from the skiff |
| J | reef hit |
| E | hook floating loot aboard, or climb the stern ladder when swimming |
| T / G, Z / C | speed, steering |

Walk off the port side through the gap in the rail to test going overboard.

**Keep if:** in rough seas at horizon lock 100 it reads as "I am on a rocking boat" within a few
seconds, without thinking about how it is done, and going overboard and climbing back does not look broken.

**Kill if:** the deck feels like a floor with a moving backdrop at every slosh and camera setting, or
you feel queasy at horizon lock 100 in rough seas.

**Automated check** (`-selftest`, writes `Builds/SpikeA/selftest/`): 10 of 11 props slid in rough
seas, boarder landed, a crate thrown overboard became a floater and was hooked back, the player
became a swimmer, fell 5 m behind in 2 s at cruising speed, and got back on deck, sinking triggered
past the line, 59 fps, 0 errors. This proves the mechanics run. It says nothing about feel.

## Spike B: `spike-b-relay-grab`

**Question:** does carrying a prop feel fine for a joining player at real ping, and does it need the
grabber to simulate what they hold?

FishNet 4.7.2 (local copy from Fur-Ever Yours), Tugboat for same-PC play, FishyFacepunch for Steam.
Sync is hand-rolled over FishNet broadcasts, with no NetworkObjects, so this does not exercise
FishNet's own object sync or prediction.

Run `Builds/SpikeB/ShipfacedSpikeB.exe` twice on one PC. Click Host in one window and Join in the
other. In both, press `]` to add lag (25 ms per press, each way). In the joining window, `M` switches
who simulates the crate you hold: the host, or you.

**Measured, same PC, crate swung side to side for 5 s:**

| Added lag each way | Measured round trip | Gap, host simulates | Gap, grabber simulates |
|---|---|---|---|
| 0 ms | 67 ms | 0.60 m | 0.15 m |
| 100 ms | 339 ms | 0.95 m | 0.15 m |

"Gap" is the mean distance between where the hand wants the crate and where the joining player sees
it. The 0.15 m floor is the hold spring itself. The 67 ms baseline comes from 30 Hz ticks and the
hand-rolled smoothing, so the host-simulated numbers are pessimistic, but the direction is clear.

**Keep if:** grabber-simulated carrying feels the same as hosting, and a thrown crate lands where
the other window sees it land, closely enough to laugh about.

**Not tested:** the Steam relay path. It needs two Steam accounts on two PCs. The buttons are there
(Host on Steam, then paste the host's Steam ID on the other PC). Nobody has run it.

Note: the build is a development build on purpose. FishNet only simulates lag in development builds.

## Rebuilding

```powershell
& 'C:\Program Files\Unity\Hub\Editor\6000.3.21f1\Editor\Unity.exe' -batchmode -quit -nographics -projectPath 'C:\PFS\projects\shipfaced\prototypes\spike-a-static-ship' -executeMethod SpikeBuild.Build -logFile -
```

Run `SpikeBuild.Setup` once first on a fresh clone. Same for spike B with its own path.
