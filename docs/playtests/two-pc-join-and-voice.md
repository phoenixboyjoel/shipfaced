# Two PCs: the code and the voice

Fifteen minutes, two people, two PCs, two Steam accounts, headphones on both. The same build on both. Best with the two
in different homes; one abroad is better still. Be on the phone or Discord until step 3 passes. Write yes or no.

0. **First, alone, on the PC with the project.** Open Steam and sign in, then run `pwsh tools/unity.ps1 selftest steam-init`
   (or ask Claude to). It must say PASS. It failed on Dec 24 only because Steam was closed. If it still fails, stop here.
1. **Host.** PC 1: Steam running, start the game, Host. A five-character code shows at the top right within ten seconds.
2. **Join.** PC 1 presses C and sends the code. PC 2: Join, type it, Enter. PC 2 stands in the tavern in under 20 seconds.
3. **Talk.** Hang up. Each hears the other clearly, with no echo of themselves. "Talking:" names the right person.
4. **Near and far.** Walk to opposite ends of the tavern: quieter. Side by side: full.
5. **Sail.** Sign on, cast off, one voyage, talking the whole time. No stutter, no robot voice, no growing delay.
6. **Come back mid-voyage.** PC 2 closes the game at sea, starts it, Join (the code is still in the box), Enter. It says the
   boat is at sea and waits. PC 1 sees "1 friend is waiting". PC 2 comes aboard by itself at the next port.
7. **Second crew.** Both leave. Now PC 2 hosts and PC 1 joins. A new code, and voices work both ways again.
8. **Host quits.** PC 2 quits. PC 1 is back at the menu within 15 seconds, told why. The old code now says no such boat.
9. **Wrong code.** Type KKKKK. It says there is no boat with that code within 30 seconds.
10. **Headset.** Pull out and plug in a headset while talking. Both can still hear each other within a few seconds.

If 2 fails, note the exact words on screen and send both logs:
`%USERPROFILE%\AppData\LocalLow\Phoenix Feather Studios\Shipfaced\Player.log`

Known: Steam shows "Spacewar", and a Steam invite only works while the friend's game is already open. Both end when the
game has its own Steam app id.
