using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // Task 8 scenarios, run in the dinghy scene (3 crates and the repair tools on the floor), all paired. The host keeps the
    // bilge bailed dry throughout (so the hull never reaches the line while four holes leak) and the sea calm.
    //   fixes:          the joiner tapes site 0, jams a crate into site 1, starts a plank on site 2 alone and the host helps
    //                   finish it; both press Use on site 3 with tape at one wall-clock moment; the host knocks the jam out,
    //                   jams and pulls out a crate itself, and bungs site 1.
    //   fix-abandon:    the joiner starts a plank and leaves the session at 50%.
    //   fix-bad-input:  the joiner sends fix requests straight through NetSession.ToHost that must all be refused, then
    //                   one that must be accepted (the control).
    //   carry-fling:    the joiner's held crate jumps 5.15 m in one pose update, through a bung on the floor (what a lag
    //                   burst looks like to the host); the host's copy must not outrun PropSync.MaxHeldSpeed or fling it.
    // The two windows hand over through small files in the selftest folder (unity.ps1 empties it before each run).
    sealed class FixScenarios
    {
        public const string Scene = DinghyScenarios.Scene;

        readonly PlayerController player;
        readonly Carry carry;
        readonly NetSession session;
        readonly PlayerSync players;
        readonly PropSync props;
        readonly List<NetProp> loose;
        readonly List<Vector3> spawns;

        public FixScenarios(PlayerController player, Carry carry, NetSession session, PlayerSync players, PropSync props,
            List<NetProp> loose, List<Vector3> spawns)
        {
            this.spawns = spawns;
            this.player = player;
            this.carry = carry;
            this.session = session;
            this.players = players;
            this.props = props;
            this.loose = loose;
        }

        // get returns the instance Boot creates once it has built the dinghy scene.
        public static void Register(Func<FixScenarios> get)
        {
            AutoTest.Register("fixes", Scene, t => get().Fixes(t));
            AutoTest.Register("fix-abandon", Scene, t => get().FixAbandon(t));
            AutoTest.Register("fix-bad-input", Scene, t => get().FixBadInput(t));
            AutoTest.Register("carry-fling", Scene, t => get().CarryFling(t));
        }

        static SimSync Sim => SimSync.Instance;
        static HoleSite SiteOf(int i) => Sim.Hull.Sites[i];
        static Vector3 SitePos(int i) => Dinghy.HoleSites[i];

        // Where a player stands to work on each site: in reach (FixSync.ClientReachM) and clear of the loose props.
        static readonly Vector3[] WorkSpot = { new(-0.3f, 0.1f, 0.1f), new(0.3f, 0.1f, -0.1f), new(-0.5f, 0.1f, -0.5f), new(0.5f, 0.1f, 0.8f) };

        int OtherPlayer()
        {
            foreach (int id in session.PlayerIds) if (id != session.LocalId) return id;
            return -1;
        }

        NetProp Tool(ToolKind kind, int index)
        {
            int k = 0;
            foreach (var p in loose)
            {
                if (p == null) continue;
                if (p.Tool != null && p.Tool.Kind == kind && k++ == index) return p;
            }
            return null;
        }

        NetProp Crate(int index)
        {
            int k = 0;
            foreach (var p in loose) if (p != null && p.Tool == null && k++ == index) return p;
            return null;
        }

        static int UsesOf(NetProp p) => p != null && p.Tool != null ? p.Tool.UsesLeft : -1;

        static float Horizontal(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        // Stands near the prop (toward the middle of the boat), looks at it and grabs it; true once host state grants it.
        IEnumerator Grab(NetProp p, Action<bool> done)
        {
            bool ok = false;
            // From the middle of the boat, then from the centre line, then the same from closer (a steeper look, over
            // anything standing in front of it).
            for (int attempt = 0; attempt < 4 && !ok && p != null; attempt++)
            {
                if (carry.Held != null && carry.Held != p)
                {
                    carry.Drop(); // the ray hit something in front of it
                    yield return new WaitForSeconds(0.4f);
                }
                Vector3 at = p.Body.position;
                Vector3 dir = attempt % 2 == 1 ? new Vector3(-Mathf.Sign(at.x), 0f, 0f) : new Vector3(0f, 0f, at.z > 0f ? -1f : 1f);
                Vector3 stand = at + dir * (attempt < 2 ? 1.1f : 0.5f);
                stand = new Vector3(Mathf.Clamp(stand.x, -1.05f, 1.05f), 0.1f, Mathf.Clamp(stand.z, -2.5f, 2.5f));
                player.TeleportToDeck(stand);
                yield return new WaitForSeconds(0.25f);
                player.LookAt(p.Body.position);
                yield return null;
                carry.TryGrab();
                yield return AutoTest.Until(() => p == null || (p.Holder == session.LocalId && carry.Held == p), 2f);
                ok = p != null && p.Holder == session.LocalId && carry.Held == p;
                if (!ok && p != null)
                    Debug.Log("FixScenarios: grab of " + p.name + " at " + p.Body.position + " from " + stand + " failed (mode " + p.Mode
                        + ", holder " + p.Holder + ", held " + (carry.Held != null ? carry.Held.name : "nothing") + ")");
            }
            if (!ok && carry.Held != null && carry.Held != p) carry.Drop();
            done(ok);
        }

        // Walks (at a walking pace, not a teleport) to the spot, looking at the site. A carried prop follows at that pace, so
        // it does not sweep the other props off the floor on its way.
        IEnumerator StandAt(int site, Vector3 spot)
        {
            Vector3 from = player.transform.position;
            float seconds = Mathf.Max(0.2f, Horizontal(spot - from) / PlayerController.WalkSpeed);
            for (float k = 0f; k < seconds; k += Time.deltaTime)
            {
                player.TeleportToDeck(Vector3.Lerp(from, spot, k / seconds));
                player.LookAt(SitePos(site));
                yield return null;
            }
            player.TeleportToDeck(spot);
            player.LookAt(SitePos(site));
        }

        // ---- hand-over files -------------------------------------------------------------------

        static string SignalPath(AutoTest t, string name) => Path.Combine(t.OutputDir, t.Scenario + "-" + name + ".signal");

        static void Signal(AutoTest t, string name, string content = "")
        {
            string path = SignalPath(t, name);
            File.WriteAllText(path + ".tmp", content);
            File.Move(path + ".tmp", path);
        }

        static IEnumerator WaitSignal(AutoTest t, string name, float timeout) => AutoTest.Until(() => File.Exists(SignalPath(t, name)), timeout);

        static bool HasSignal(AutoTest t, string name) => File.Exists(SignalPath(t, name));

        // Host: keeps the bilge empty while the scenario runs, so four open holes never sink the boat mid-test.
        IEnumerator KeepDry()
        {
            while (session.InSession)
            {
                Sim.Hull.Bail(1000f);
                yield return null;
            }
        }

        // Host: waits for the joiner, resets the hull, calms the sea, keeps it bailed and opens the given sites (Small).
        IEnumerator HostSetup(AutoTest t, int[] open, Action<int> joined)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            joined(joiner);
            if (joiner <= 0) yield break;
            var sim = Sim;
            sim.HostSetSeaIntensity(0f);
            sim.HostReset();
            t.StartCoroutine(KeepDry());
            foreach (int i in open) { sim.HostHit(i); sim.HostHit(i); }
            player.TeleportToDeck(Dinghy.Spawn);
        }

        IEnumerator JoinerSetup(AutoTest t, int[] open, Action<bool> ready)
        {
            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) { ready(false); yield break; }
            yield return AutoTest.Until(() => Array.TrueForAll(open, i => SiteOf(i).Leaking), 10f);
            bool leaking = Array.TrueForAll(open, i => SiteOf(i).Leaking);
            t.Report("sitesOpenOnJoiner", leaking);
            ready(leaking);
        }

        IEnumerator LeaveSession()
        {
            carry.UseHeld = false;
            session.Leave();
            yield return AutoTest.Until(() => GameObject.Find("NetworkManager") == null, 3f);
        }

        IEnumerator WaitForPlayerToLeave(int id, float seconds)
        {
            bool left = true;
            foreach (int p in session.PlayerIds) if (p == id) left = false;
            Action<int> onLeft = i => { if (i == id) left = true; };
            session.PlayerLeft += onLeft;
            yield return AutoTest.Until(() => left, seconds);
            session.PlayerLeft -= onLeft;
        }

        // ---- fixes -----------------------------------------------------------------------------

        static readonly int[] AllSites = { 0, 1, 2, 3 };
        static readonly Vector3 HostRaceSpot = new(0.4f, 0.1f, 0.5f), JoinerRaceSpot = new(0.4f, 0.1f, 0.95f);
        static readonly Vector3 HostHelpSpot = new(-0.6f, 0.1f, 0.0f);

        IEnumerator Fixes(AutoTest t)
        {
            if (t.IsHost) { yield return FixesHost(t); yield break; }

            bool ready = false;
            yield return JoinerSetup(t, AllSites, r => ready = r);
            if (!ready) { yield return LeaveSession(); yield break; }
            var sim = Sim;
            int me = session.LocalId;

            // Tape site 0 (the host times it).
            NetProp tape = Tool(ToolKind.TapeRoll, 0);
            bool grabbed = false;
            yield return Grab(tape, g => grabbed = g);
            t.Report("grabbedTape", grabbed);
            yield return StandAt(0, WorkSpot[0]);
            carry.UseHeld = true;
            float started = Time.realtimeSinceStartup;
            yield return AutoTest.Until(() => SiteOf(0).Fix == FixKind.Tape, 6f);
            carry.UseHeld = false;
            t.Report("joinerSawTapeSeconds", Time.realtimeSinceStartup - started);
            t.Report("site0Taped", SiteOf(0).Fix == FixKind.Tape);
            yield return AutoTest.Until(() => UsesOf(tape) == ToolRules.StartingUses(ToolKind.TapeRoll) - 1, 1f);
            t.Report("tapeUsesSyncedToJoiner", UsesOf(tape) == ToolRules.StartingUses(ToolKind.TapeRoll) - 1);
            carry.Drop();
            yield return new WaitForSeconds(0.3f);

            // Jam a crate into site 1: one press, no hold.
            NetProp crate = Crate(0);
            yield return Grab(crate, g => grabbed = g);
            t.Report("grabbedCrate", grabbed);
            yield return StandAt(1, WorkSpot[1]);
            yield return null;
            float pressedAt = Time.realtimeSinceStartup;
            bool pressed = carry.PressUse();
            yield return AutoTest.Until(() => SiteOf(1).Fix == FixKind.Jam, 2f);
            float jamSeconds = Time.realtimeSinceStartup - pressedAt;
            t.Report("jamSecondsSeenByJoiner", jamSeconds);
            // Nothing to hold: the fix lands as soon as the press has been to the host and the snapshot back.
            t.Report("jamInstant", pressed && SiteOf(1).Fix == FixKind.Jam && jamSeconds <= session.RoundTripSeconds + 0.3f);
            yield return AutoTest.Until(() => crate.Mode == PropMode.Jammed && carry.Held == null, 1f);
            yield return new WaitForSeconds(0.4f);
            t.Report("crateParkedOnJoiner", crate.Mode == PropMode.Jammed && crate.Holder == -1 && carry.Held == null
                && Vector3.Distance(crate.transform.position, SitePos(1)) < 0.5f);
            t.Report("jammedPropSyncedToJoiner", carry.Fixes.JammedPropAt(1) == crate.Id);

            // A plank on site 2 alone for 3 s, then the host helps.
            NetProp plank = Tool(ToolKind.Plank, 0);
            yield return Grab(plank, g => grabbed = g);
            t.Report("grabbedPlank", grabbed);
            yield return StandAt(2, WorkSpot[2]);
            carry.UseHeld = true;
            yield return AutoTest.Until(() => sim.FixerOf(2) == me, 3f);
            t.Report("plankFixerIsJoiner", sim.FixerOf(2) == me);
            yield return new WaitForSeconds(3f);
            t.Report("soloPlankProgressAt3s", sim.FixProgress01(2), 0.25f, 0.35f);
            Signal(t, "plank3s");
            yield return AutoTest.Until(() => SiteOf(2).Fix == FixKind.Plank, 9f);
            carry.UseHeld = false;
            t.Report("site2Planked", SiteOf(2).Fix == FixKind.Plank);
            yield return AutoTest.Until(() => plank == null, 1f);
            t.Report("plankUsedUpOnJoiner", plank == null && carry.Held == null);

            // Site 3: both press Use with tape at the same wall-clock moment.
            yield return Grab(tape, g => grabbed = g);
            t.Report("grabbedTapeAgain", grabbed);
            yield return StandAt(3, JoinerRaceSpot);
            Signal(t, "race-ready");
            yield return WaitSignal(t, "race-go", 25f);
            long go = HasSignal(t, "race-go") ? long.Parse(File.ReadAllText(SignalPath(t, "race-go")), CultureInfo.InvariantCulture) : 0L;
            while (DateTime.UtcNow.Ticks < go) yield return null;
            carry.UseHeld = true;
            yield return AutoTest.Until(() => sim.FixerOf(3) != -1, 2f);
            if (sim.FixerOf(3) != me)
            {
                // The loser keeps holding Use and walks back: it is a helper, not stuck.
                Vector3 from = player.transform.position;
                player.MoveInput = Vector3.back;
                yield return new WaitForSeconds(0.4f);
                player.MoveInput = Vector3.zero;
                t.Report("joinerLoserMovedM", Horizontal(player.transform.position - from));
            }
            yield return AutoTest.Until(() => SiteOf(3).Fix == FixKind.Tape, 4f);
            carry.UseHeld = false;
            t.Report("site3TapedSeenByJoiner", SiteOf(3).Fix == FixKind.Tape);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            yield return WaitSignal(t, "host-done", 30f);
            yield return LeaveSession();
        }

        IEnumerator FixesHost(AutoTest t)
        {
            int joiner = -1;
            yield return HostSetup(t, AllSites, j => joiner = j);
            if (joiner <= 0) yield break;
            var sim = Sim;
            int me = session.LocalId;
            // For the tape timing the host runs at 30 frames a second, half its 60 Hz physics step, so progress counted per
            // frame instead of per second of host time would take twice as long and fail tapeSeconds. Only for that
            // stretch: nothing else here needs a slow host.
            int vsync = QualitySettings.vSyncCount, targetFps = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 30;

            // Leaking holes with their jets, from the bow looking aft.
            player.TeleportToDeck(new Vector3(0f, 0.1f, 1.6f));
            player.LookAt(SitePos(1));
            yield return new WaitForSeconds(0.5f);
            yield return t.Shot("leaking");

            // Tape on site 0, timed on the host from the fixer's first frame to the fix.
            yield return AutoTest.Until(() => sim.FixerOf(0) != -1, 25f);
            bool joinerFixing = sim.FixerOf(0) == joiner;
            float tapeStart = Time.time;
            int tapeFrames = 0;
            for (float end = Time.realtimeSinceStartup + 5f; Time.realtimeSinceStartup < end && SiteOf(0).Fix != FixKind.Tape && sim.FixerOf(0) != -1; tapeFrames++)
                yield return null;
            t.Report("hostFpsDuringTape", tapeFrames / Mathf.Max(1e-3f, Time.time - tapeStart), 20f, 40f);
            QualitySettings.vSyncCount = vsync;
            Application.targetFrameRate = targetFps;
            t.Report("tapeFixerWasJoiner", joinerFixing);
            t.Report("tapeSeconds", SiteOf(0).Fix == FixKind.Tape ? Time.time - tapeStart : float.NaN, 1.8f, 2.4f);

            // The jam.
            NetProp crate = Crate(0);
            yield return AutoTest.Until(() => SiteOf(1).Fix == FixKind.Jam, 15f);
            yield return null;
            t.Report("crateJammedOnHost", SiteOf(1).Fix == FixKind.Jam && carry.Fixes.JammedPropAt(1) == crate.Id
                && crate.Mode == PropMode.Jammed && crate.Body.isKinematic && crate.Holder == -1);

            // Help with the plank once the joiner has read its 3 s progress.
            yield return WaitSignal(t, "plank3s", 25f);
            t.Report("plankStillInProgress", sim.FixerOf(2) == joiner && SiteOf(2).Leaking);
            yield return StandAt(2, HostHelpSpot);
            carry.UseHeld = true;
            float helpStart = Time.time;
            yield return AutoTest.Until(() => SiteOf(2).Fix == FixKind.Plank, 6f);
            float helped = Time.time - helpStart;
            carry.UseHeld = false;
            t.Report("helpedPlankSeconds", helped);
            t.Report("helpedPlankDone", SiteOf(2).Fix == FixKind.Plank && helped <= 3f);

            // Site 3: both press Use with tape at once.
            NetProp tape = Tool(ToolKind.TapeRoll, 1);
            bool grabbed = false;
            yield return Grab(tape, g => grabbed = g);
            t.Report("hostGrabbedTape", grabbed);
            yield return StandAt(3, HostRaceSpot);
            yield return WaitSignal(t, "race-ready", 25f);
            long go = DateTime.UtcNow.AddSeconds(1.0).Ticks;
            Signal(t, "race-go", go.ToString(CultureInfo.InvariantCulture));
            while (DateTime.UtcNow.Ticks < go) yield return null;
            carry.UseHeld = true;
            Transform joinerBody = players.AvatarOf(joiner);
            Vector3 joinerFrom = joinerBody != null ? joinerBody.position : Vector3.zero;
            Vector3 hostFrom = player.transform.position;
            int firstFixer = -1, changes = 0;
            float loserMoved = 0f;
            bool hostWalked = false;
            for (float end = Time.realtimeSinceStartup + 4f; Time.realtimeSinceStartup < end;)
            {
                int f = sim.FixerOf(3);
                if (f != -1 && firstFixer == -1) firstFixer = f;
                else if (f != -1 && f != firstFixer) changes++;
                if (firstFixer == joiner && !hostWalked)
                {
                    hostWalked = true;
                    player.MoveInput = Vector3.back;   // the host lost: walk back while still holding Use
                    yield return new WaitForSeconds(0.4f);
                    player.MoveInput = Vector3.zero;
                    loserMoved = Horizontal(player.transform.position - hostFrom);
                    continue;
                }
                if (firstFixer == me && joinerBody != null) loserMoved = Mathf.Max(loserMoved, Horizontal(joinerBody.position - joinerFrom));
                if (SiteOf(3).Fix == FixKind.Tape && Time.realtimeSinceStartup > end - 1.5f) break;
                yield return null;
            }
            carry.UseHeld = false;
            t.Report("site3FirstFixer", firstFixer);
            t.Report("exactlyOneFixerOnSite3", (firstFixer == me || firstFixer == joiner) && changes == 0 && SiteOf(3).Fix == FixKind.Tape);
            t.Report("loserMovedM", loserMoved);
            t.Report("loserStillMoves", loserMoved >= 0.5f);
            t.Report("tapeUsesAfterRace", UsesOf(firstFixer == me ? tape : Tool(ToolKind.TapeRoll, 0)));

            // Knock the jam loose: the crate comes back as a free prop above site 1.
            sim.HostHit(1);
            yield return AutoTest.Until(() => crate.Mode == PropMode.Free, 1f);
            yield return new WaitForSeconds(0.6f);
            Vector3 c = crate.transform.position;
            t.Report("crateReturnedWhenJamKnockedOut", crate.Mode == PropMode.Free && !crate.Body.isKinematic && crate.Holder == -1
                && carry.Fixes.JammedPropAt(1) == -1 && SiteOf(1).Leaking
                && Horizontal(c - SitePos(1)) < 1f && c.y > -0.1f && c.y < 1f);

            // The host jams a crate itself, then pulls it out with empty hands.
            carry.Drop();
            yield return new WaitForSeconds(0.3f);
            NetProp crate2 = Crate(2);
            yield return Grab(crate2, g => grabbed = g);
            yield return StandAt(1, WorkSpot[1]);
            yield return null;
            carry.PressUse();
            yield return AutoTest.Until(() => SiteOf(1).Fix == FixKind.Jam, 1f);
            bool hostJammed = SiteOf(1).Fix == FixKind.Jam && crate2.Mode == PropMode.Jammed && carry.Held == null;
            t.Report("hostJammedCrate", grabbed && hostJammed);
            player.TeleportToDeck(new Vector3(0f, 0.1f, -2.6f));
            player.LookAt(new Vector3(0f, 0f, 0.4f));
            yield return new WaitForSeconds(0.3f);
            yield return t.Shot("jammed");
            yield return StandAt(1, WorkSpot[1]);
            yield return null;
            bool pulled = carry.PressUse();
            yield return AutoTest.Until(() => crate2.Mode == PropMode.Free, 1f);
            t.Report("unjamWithEmptyHands", hostJammed && pulled && crate2.Mode == PropMode.Free && SiteOf(1).Leaking
                && !crate2.Body.isKinematic && carry.Fixes.JammedPropAt(1) == -1);

            // A bung in site 1 (5 s), which uses the bung up.
            NetProp bung = Tool(ToolKind.Bung, 0);
            yield return Grab(bung, g => grabbed = g);
            t.Report("hostGrabbedBung", grabbed);
            yield return StandAt(1, WorkSpot[1]);
            carry.UseHeld = true;
            float bungStart = Time.time;
            yield return AutoTest.Until(() => SiteOf(1).Fix == FixKind.Bung, 7f);
            carry.UseHeld = false;
            t.Report("bungSeconds", SiteOf(1).Fix == FixKind.Bung ? Time.time - bungStart : float.NaN, 4.8f, 5.6f);
            yield return null;
            t.Report("bungUsedUp", bung == null && carry.Held == null);

            // Paste on a Small hole: two hits knock the bung out of site 1 (still Small), then the paste tub (4 s, one use).
            sim.HostHit(1);
            sim.HostHit(1);
            t.Report("site1SmallAndLeakingAgain", SiteOf(1).Leaking && SiteOf(1).State == HoleState.Small);
            NetProp paste = Tool(ToolKind.PasteTub, 0);
            yield return Grab(paste, g => grabbed = g);
            t.Report("hostGrabbedPaste", grabbed);
            yield return StandAt(1, WorkSpot[1]);
            carry.UseHeld = true;
            yield return AutoTest.Until(() => sim.FixerOf(1) == me, 2f);
            float pasteStart = Time.time;
            yield return AutoTest.Until(() => SiteOf(1).Fix == FixKind.Paste || sim.FixerOf(1) == -1, 6f);
            carry.UseHeld = false;
            t.Report("pasteSeconds", SiteOf(1).Fix == FixKind.Paste ? Time.time - pasteStart : float.NaN, 3.6f, 4.6f);
            yield return AutoTest.Until(() => UsesOf(paste) == ToolRules.StartingUses(ToolKind.PasteTub) - 1, 1f);
            t.Report("pasteSpentOneUse", UsesOf(paste) == ToolRules.StartingUses(ToolKind.PasteTub) - 1);
            carry.Drop();
            yield return new WaitForSeconds(0.3f);

            // A Large hole: one hit takes the tape off site 3, one more makes it Large. A bung is refused there; tape works.
            sim.HostHit(3);
            sim.HostHit(3);
            bool large = SiteOf(3).Leaking && SiteOf(3).State == HoleState.Large;
            t.Report("site3LargeAndLeaking", large);
            NetProp bung2 = Tool(ToolKind.Bung, 0);   // the first bung was used up
            yield return Grab(bung2, g => grabbed = g);
            t.Report("hostGrabbedSecondBung", grabbed && bung2 != bung);
            yield return StandAt(3, WorkSpot[3]);
            carry.UseHeld = true;
            bool bungEverFixer = false;
            for (float end = Time.realtimeSinceStartup + 1.5f; Time.realtimeSinceStartup < end;)
            {
                bungEverFixer |= sim.FixerOf(3) != -1 || sim.FixProgress01(3) > 0f;
                yield return null;
            }
            carry.UseHeld = false;
            t.Report("bungRefusedOnLarge", large && grabbed && !bungEverFixer && SiteOf(3).Leaking
                && UsesOf(bung2) == 1);
            carry.Drop();
            yield return new WaitForSeconds(0.3f);
            NetProp tapeLarge = Tool(ToolKind.TapeRoll, 1);
            yield return Grab(tapeLarge, g => grabbed = g);
            yield return StandAt(3, WorkSpot[3]);
            carry.UseHeld = true;
            yield return AutoTest.Until(() => SiteOf(3).Fix == FixKind.Tape, 4f);
            carry.UseHeld = false;
            t.Report("tapeAcceptedOnLarge", large && grabbed && SiteOf(3).Fix == FixKind.Tape && SiteOf(3).State == HoleState.Large);
            carry.Drop();
            yield return new WaitForSeconds(0.3f);

            int stillLeaking = 0;
            foreach (var s in sim.Hull.Sites) if (s.Leaking) stillLeaking++;
            t.Report("allSitesFixed", stillLeaking == 0);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            Signal(t, "host-done");
            yield return WaitForPlayerToLeave(joiner, 10f);

            // The hull after the fixes: tape (0), paste (1), plank (2), tape on a Large hole (3). The two crates that came out of site 1 go
            // back to where they started so they do not hide the bung, and the joiner has gone.
            foreach (var p in new[] { crate, crate2 }) PutBack(p);
            player.TeleportToDeck(new Vector3(0f, 0.1f, -2.6f));
            player.LookAt(new Vector3(0f, 0f, 0.4f));
            yield return new WaitForSeconds(0.6f);
            yield return t.Shot("fixed");
        }

        // Host: a free prop back at its spawn point, at rest.
        void PutBack(NetProp p)
        {
            int i = loose.IndexOf(p);
            if (i < 0 || p.Mode != PropMode.Free || p.Holder != -1) return;
            p.Body.linearVelocity = Vector3.zero;
            p.Body.angularVelocity = Vector3.zero;
            p.Body.position = spawns[i];
            p.Body.rotation = Quaternion.identity;
        }

        // ---- fix-abandon -----------------------------------------------------------------------

        static readonly int[] Site0 = { 0 };

        IEnumerator FixAbandon(AutoTest t)
        {
            if (t.IsHost) { yield return FixAbandonHost(t); yield break; }

            bool ready = false;
            yield return JoinerSetup(t, Site0, r => ready = r);
            if (!ready) { yield return LeaveSession(); yield break; }
            var sim = Sim;
            NetProp plank = Tool(ToolKind.Plank, 0);
            bool grabbed = false;
            yield return Grab(plank, g => grabbed = g);
            t.Report("grabbedPlank", grabbed);
            yield return StandAt(0, WorkSpot[0]);
            carry.UseHeld = true;
            yield return AutoTest.Until(() => sim.FixProgress01(0) >= 0.5f, 10f);
            t.Report("progressSeenAtQuit", sim.FixProgress01(0), 0.5f, 0.7f);
            // Quit mid-fix, still holding Use and the plank.
            yield return LeaveSession();
        }

        IEnumerator FixAbandonHost(AutoTest t)
        {
            int joiner = -1;
            yield return HostSetup(t, Site0, j => joiner = j);
            if (joiner <= 0) yield break;
            var sim = Sim;
            NetProp plank = Tool(ToolKind.Plank, 0);
            yield return AutoTest.Until(() => sim.FixerOf(0) == joiner, 25f);
            t.Report("joinerWasFixing", sim.FixerOf(0) == joiner && plank.Holder == joiner);
            // The last progress seen before the leave (FixSync's own PlayerLeft handler runs before this scenario's).
            float progressAtLeave = 0f;
            bool left = false;
            Action<int> onLeft = i => { if (i == joiner) left = true; };
            session.PlayerLeft += onLeft;
            for (float end = Time.realtimeSinceStartup + 20f; !left && Time.realtimeSinceStartup < end;)
            {
                progressAtLeave = sim.FixProgress01(0);
                yield return null;
            }
            session.PlayerLeft -= onLeft;
            t.Report("joinerLeft", left);
            t.Report("progressAtLeave", progressAtLeave, 0.45f, 0.75f);

            // Nothing stays locked: progress back to 0 within half a second and staying there, nobody fixing.
            yield return AutoTest.Until(() => sim.FixProgress01(0) == 0f && sim.FixerOf(0) == -1, 0.5f);
            bool reset = sim.FixProgress01(0) == 0f && sim.FixerOf(0) == -1;
            for (float end = Time.realtimeSinceStartup + 1.5f; Time.realtimeSinceStartup < end;)
            {
                reset &= sim.FixProgress01(0) == 0f && sim.FixerOf(0) == -1;
                yield return null;
            }
            t.Report("progressResetToZero", left && reset);
            t.Report("siteStillLeaking", SiteOf(0).Leaking && SiteOf(0).Fix == FixKind.None);
            Vector3 at = plank != null ? plank.transform.position : Vector3.zero;
            t.Report("plankDroppedAsProp", plank != null && props.HasHostState(plank) && plank.Holder == -1 && plank.Mode == PropMode.Free
                && !plank.Body.isKinematic && UsesOf(plank) == 1 && Dinghy.InFootprint(at) && at.y > -0.2f && at.y < 0.6f);
        }

        // ---- fix-bad-input ---------------------------------------------------------------------
        // FixHoldMsg carries only a site id and a flag: the tool is whatever the host's own state says the sender holds. So
        // the "claimed tool" case is a hold request from a player the host knows holds nothing.

        static readonly int[] Sites01 = { 0, 1 };
        static readonly string[] BadPhases = { "far", "dry", "badid", "claim" };

        IEnumerator SendHolds(int site, float seconds, bool alsoUse = false)
        {
            for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end;)
            {
                session.ToHost(new FixHoldMsg { Site = site, Holding = true }, false);
                if (alsoUse) session.ToHost(new SiteUseMsg { Site = site }, true);
                yield return new WaitForSeconds(0.1f);
            }
            session.ToHost(new FixHoldMsg { Site = site, Holding = false }, true);
        }

        IEnumerator FixBadInput(AutoTest t)
        {
            if (t.IsHost) { yield return FixBadInputHost(t); yield break; }

            bool ready = false;
            yield return JoinerSetup(t, Sites01, r => ready = r);
            if (!ready) { yield return LeaveSession(); yield break; }
            NetProp tape = Tool(ToolKind.TapeRoll, 0);
            bool grabbed = false;
            yield return Grab(tape, g => grabbed = g);
            t.Report("grabbedTape", grabbed);

            // Far: holding tape, at the far end of the boat from site 1 (on deck the boat is too small for 10 m).
            Signal(t, "far");
            yield return StandAt(1, new Vector3(-1.1f, 0.1f, 1.75f));
            yield return new WaitForSeconds(0.5f);
            t.Report("farDistanceM", Vector3.Distance(player.transform.position, SitePos(1)), FixSync.HostReachM + 0.3f, 100f);
            yield return SendHolds(1, 1.2f);

            // Dry: holding tape, in reach of site 2, which is intact.
            Signal(t, "dry");
            yield return StandAt(2, WorkSpot[2]);
            yield return new WaitForSeconds(0.5f);
            yield return SendHolds(2, 1.2f, true);

            // Site ids out of range, for both messages.
            Signal(t, "badid");
            yield return StandAt(0, WorkSpot[0]);
            yield return new WaitForSeconds(0.5f);
            foreach (int bad in new[] { -1, 4, 999, int.MinValue, int.MaxValue })
            {
                session.ToHost(new FixHoldMsg { Site = bad, Holding = true }, false);
                session.ToHost(new FixHoldMsg { Site = bad, Holding = false }, true);
                session.ToHost(new SiteUseMsg { Site = bad }, true);
            }
            yield return new WaitForSeconds(1f);

            // Claimed tool: empty hands by host state, asking to fix leaking site 0 in reach (and pressing Use on it).
            carry.Drop();
            yield return AutoTest.Until(() => tape.Holder == -1, 2f);
            yield return new WaitForSeconds(0.6f);
            Signal(t, "claim");
            yield return StandAt(0, WorkSpot[0]);
            yield return new WaitForSeconds(0.3f);
            yield return SendHolds(0, 1.2f, true);
            yield return new WaitForSeconds(0.3f);

            // Control: the same request with the tape in hand is accepted. Partway through, the joiner walks out of reach and
            // keeps sending (so only the distance check can stop the fix), then comes back and finishes.
            Signal(t, "control");
            yield return Grab(tape, g => grabbed = g);
            yield return StandAt(0, WorkSpot[0]);
            yield return new WaitForSeconds(0.3f);
            for (float end = Time.realtimeSinceStartup + 4f; Time.realtimeSinceStartup < end && Sim.FixProgress01(0) < 0.3f;)
            {
                session.ToHost(new FixHoldMsg { Site = 0, Holding = true }, false);
                yield return new WaitForSeconds(0.1f);
            }
            t.Report("controlProgressBeforeWalkAway", Sim.FixProgress01(0), 0.3f, 0.9f);
            // Walk away while still sending, so the hold never times out: only the distance check can stop the fix.
            Vector3 from = player.transform.position, away = new Vector3(-0.3f, 0.1f, -2.2f);
            // Half a second (out of reach about 0.4 s in), so the 2 s tape cannot finish on the way.
            for (float k = 0f, next = 0f; k < 0.5f; k += Time.deltaTime)
            {
                player.TeleportToDeck(Vector3.Lerp(from, away, k / 0.5f));
                if (k >= next) { next = k + 0.1f; session.ToHost(new FixHoldMsg { Site = 0, Holding = true }, false); }
                yield return null;
            }
            player.TeleportToDeck(away);
            Signal(t, "walkaway");
            t.Report("walkAwayDistanceM", Vector3.Distance(player.transform.position, SitePos(0)), FixSync.HostReachM + 0.3f, 100f);
            for (float end = Time.realtimeSinceStartup + 1.2f; Time.realtimeSinceStartup < end;)
            {
                session.ToHost(new FixHoldMsg { Site = 0, Holding = true }, false);
                yield return new WaitForSeconds(0.1f);
            }
            Signal(t, "return");
            yield return StandAt(0, WorkSpot[0]);
            for (float end = Time.realtimeSinceStartup + 5f; Time.realtimeSinceStartup < end && SiteOf(0).Fix != FixKind.Tape;)
            {
                session.ToHost(new FixHoldMsg { Site = 0, Holding = true }, false);
                yield return new WaitForSeconds(0.1f);
            }
            t.Report("controlFixSeen", grabbed && SiteOf(0).Fix == FixKind.Tape);
            Signal(t, "done");
            yield return LeaveSession();
        }

        IEnumerator FixBadInputHost(AutoTest t)
        {
            int joiner = -1;
            yield return HostSetup(t, Sites01, j => joiner = j);
            if (joiner <= 0) yield break;
            var sim = Sim;
            int n = sim.Hull.Sites.Count;
            var state0 = new HoleState[n];
            var fix0 = new FixKind[n];
            for (int i = 0; i < n; i++) { state0[i] = SiteOf(i).State; fix0[i] = SiteOf(i).Fix; }

            var violated = new Dictionary<string, bool>();
            var seen = new Dictionary<string, int>();
            foreach (string p in BadPhases) { violated[p] = false; seen[p] = 0; }
            // An error or exception the host logs while a phase runs counts against that phase (a bad site id that reaches
            // an array would throw inside the message handler).
            string current = null;
            Application.LogCallback onLog = (message, stack, type) =>
            {
                if (current != null && (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)) violated[current] = true;
            };
            Application.logMessageReceived += onLog;
            bool hullUnchanged = true;
            for (float end = Time.realtimeSinceStartup + 60f; Time.realtimeSinceStartup < end && !HasSignal(t, "control");)
            {
                string phase = null;
                foreach (string p in BadPhases) if (HasSignal(t, p)) phase = p;
                current = phase;
                if (phase != null)
                {
                    seen[phase]++;
                    for (int i = 0; i < n; i++)
                        if (sim.FixerOf(i) != -1 || sim.FixProgress01(i) != 0f || carry.Fixes.JammedPropAt(i) != -1) violated[phase] = true;
                }
                for (int i = 0; i < n; i++) hullUnchanged &= SiteOf(i).State == state0[i] && SiteOf(i).Fix == fix0[i];
                yield return null;
            }
            Application.logMessageReceived -= onLog;
            // Each phase must have been watched for a while, or its key would pass by never looking.
            t.Report("farFixRefused", seen["far"] > 30 && !violated["far"]);
            t.Report("dryFixRefused", seen["dry"] > 30 && !violated["dry"]);
            t.Report("badSiteIdIgnored", seen["badid"] > 30 && !violated["badid"]);
            t.Report("claimedToolIgnored", seen["claim"] > 30 && !violated["claim"]);
            t.Report("hullUnchanged", HasSignal(t, "control") && hullUnchanged);

            // The control request is accepted, so the refusals above were the checks, not a dead pipe.
            float before = 0f;
            bool fixing = false;
            for (float end = Time.realtimeSinceStartup + 15f; Time.realtimeSinceStartup < end && !HasSignal(t, "walkaway"); )
            {
                fixing |= sim.FixerOf(0) == joiner;
                before = Mathf.Max(before, sim.FixProgress01(0));
                yield return null;
            }
            // Out of reach while still sending: the fix stops and progress goes back to 0.
            yield return WaitSignal(t, "return", 5f);
            t.Report("walkAwayResets", fixing && before >= 0.25f && HasSignal(t, "return") && sim.FixerOf(0) == -1 && sim.FixProgress01(0) == 0f
                && SiteOf(0).Leaking);
            yield return AutoTest.Until(() => SiteOf(0).Fix == FixKind.Tape, 6f);
            t.Report("controlFixAccepted", fixing && SiteOf(0).Fix == FixKind.Tape);
            yield return WaitForPlayerToLeave(joiner, 10f);
        }

        // ---- carry-fling -----------------------------------------------------------------------
        // The joiner holds crate 0 at the stern, then its hold pose jumps 5.15 m diagonally to the bow in one update, through
        // a bung resting mid-floor. Teleporting the joiner's body is not enough: the grabber's own hold spring is clamped to
        // 12 m/s and the crate would follow at that speed. So the joiner moves the held crate's own body (and its hold point)
        // in one step, which is exactly a pose burst as the host receives it.

        static readonly Vector3 FlingFrom = new(-0.8f, 0.32f, -2.45f), FlingTo = new(0.8f, 0.32f, 2.45f);
        static readonly Vector3 BystanderAt = new(0f, 0.08f, 0f);

        IEnumerator CarryFling(AutoTest t)
        {
            if (t.IsHost) { yield return CarryFlingHost(t); yield break; }

            bool ready = false;
            yield return JoinerSetup(t, new int[0], r => ready = r);
            if (!ready) { yield return LeaveSession(); yield break; }
            yield return WaitSignal(t, "ready", 20f);
            NetProp crate = Crate(0);
            bool grabbed = false;
            yield return Grab(crate, g => grabbed = g);
            t.Report("grabbedCrate", grabbed);
            var ownHold = props.LocalHoldPoint;
            // Bring the crate to the start at a walking pace (a hold point that jumped there would drag it at the 12 m/s
            // hold-spring speed past the bungs on the port side).
            Vector3 hold = crate.Body.position, from = hold;
            props.LocalHoldPoint = () => hold;
            player.TeleportToDeck(new Vector3(1.0f, 0.1f, -1.0f));
            player.LookAt(FlingFrom);
            for (float k = 0f; k < 2f; k += Time.deltaTime)
            {
                hold = Vector3.Lerp(from, FlingFrom, k / 2f);
                yield return null;
            }
            hold = FlingFrom;
            yield return new WaitForSeconds(0.8f);
            t.Report("crateAtStartM", Vector3.Distance(crate.Body.position, FlingFrom), 0f, 0.3f);
            Signal(t, "armed");
            yield return WaitSignal(t, "bystander-placed", 10f);
            yield return new WaitForSeconds(0.3f);
            yield return new WaitForFixedUpdate();
            hold = FlingTo;
            crate.Body.position = FlingTo;
            crate.transform.position = FlingTo;
            yield return new WaitForSeconds(1.5f);
            t.Report("crateAtEndM", Vector3.Distance(crate.Body.position, FlingTo), 0f, 0.3f);
            carry.Drop();
            props.LocalHoldPoint = ownHold;
            yield return new WaitForSeconds(0.5f);
            Signal(t, "done");
            yield return WaitSignal(t, "host-done", 10f);
            yield return LeaveSession();
        }

        IEnumerator CarryFlingHost(AutoTest t)
        {
            int joiner = -1;
            yield return HostSetup(t, new int[0], j => joiner = j);
            if (joiner <= 0) yield break;
            player.TeleportToDeck(new Vector3(1.0f, 0.1f, 0.5f));
            // Clear the diagonal: the other two crates to the port bow, a bung alone in the middle of the floor.
            Place(Crate(1), new Vector3(-1.0f, 0.3f, 1.95f));
            Place(Crate(2), new Vector3(-1.0f, 0.3f, 1.2f));
            yield return new WaitForSeconds(0.5f);
            Signal(t, "ready");

            // The bung goes down only once the crate is held at the start, so carrying it there cannot knock the bung away.
            NetProp crate = Crate(0);
            NetProp bung = Tool(ToolKind.Bung, 0);
            yield return WaitSignal(t, "armed", 25f);
            bool armed = HasSignal(t, "armed");
            Place(bung, BystanderAt);
            yield return new WaitForSeconds(0.4f);
            float offset = bung != null ? Vector3.Distance(bung.Body.position, BystanderAt) : float.NaN;
            t.Report("bystanderOffsetBeforeJumpM", offset);
            t.Report("bystanderInPathBeforeJump", bung != null && bung.Mode == PropMode.Free && offset < 0.1f);
            Signal(t, "bystander-placed");
            Vector3 prev = crate.Body.position;
            float heldPeak = 0f, bystanderPeak = 0f, crateTravel = 0f;
            for (float end = Time.realtimeSinceStartup + 6f; armed && Time.realtimeSinceStartup < end && !HasSignal(t, "done");)
            {
                yield return new WaitForFixedUpdate();
                Vector3 now = crate.Body.position;
                if (crate.Holder == joiner)
                {
                    heldPeak = Mathf.Max(heldPeak, (now - prev).magnitude / Time.fixedDeltaTime);
                    crateTravel = Mathf.Max(crateTravel, Vector3.Distance(now, FlingFrom));
                }
                prev = now;
                if (bung != null && !bung.Body.isKinematic) bystanderPeak = Mathf.Max(bystanderPeak, bung.Body.linearVelocity.magnitude);
            }
            // The jump must really have reached the host, or the speed keys would pass by never seeing it.
            t.Report("crateTravelledOnHostM", crateTravel, 4.5f, 6f);
            t.Report("heldPropSpeedCapped", heldPeak, 0f, 15f);
            // Up to 25: the capped crate itself hands a light prop about 14 m/s; uncapped it was 146 m/s or more.
            t.Report("bystanderPeakSpeedMps", bystanderPeak, 0f, 25f);
            t.Report("bystanderMovedM", bung != null ? Vector3.Distance(bung.Body.position, BystanderAt) : float.NaN);
            yield return new WaitForSeconds(1.5f);
            Vector3 b = bung != null ? bung.Body.position : Vector3.zero;
            t.Report("bystanderStayedAboard", bung != null && bung.Mode == PropMode.Free && Dinghy.InFootprint(b) && b.y > -0.2f && b.y < 1f);
            Signal(t, "host-done");
            yield return WaitForPlayerToLeave(joiner, 10f);
        }

        // Host: a free prop placed at rest.
        static void Place(NetProp p, Vector3 at)
        {
            if (p == null || p.Mode != PropMode.Free || p.Holder != -1) return;
            p.Body.linearVelocity = Vector3.zero;
            p.Body.angularVelocity = Vector3.zero;
            p.Body.position = at;
            p.Body.rotation = Quaternion.identity;
        }
    }
}
