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
    // Fists and the arm, stage 1: the punch row (registered in FistScenarios.cs), in the dinghy scene.
    //   punch:      F with empty hands (Fists.TryPunch, scripted). Calm sea, under way, bilge kept dry, real rests, a pinned
    //               seed. A: the host's own punches at loose props (a shove, full hands, the gap, a miss, reach, a jammed and a
    //               floating crate). B: the joiner's sailor is not a target; punches the joiner sends straight to the host
    //               that it must refuse (too far, too fast, full hands, swimming, a held crate); the joiner sees the host's
    //               hit and miss. C: one Nibbler on voyage one (spawned only now, so it cannot wander into A and B's props):
    //               knocked and dazed, a wind-up lost, the short rest after a punch and after a shove off its spot, the
    //               joiner's punch lands, and a Nibbler in the joiner's hands is not a target.
    sealed partial class FixScenarios
    {
        const int PunchSeed = 10;
        const float SkyPitch = -70f;   // looking up at the sky: nothing on deck is in the cone
        static readonly Vector3 PunchStand = new(0f, 0.1f, -1.5f);
        static readonly Vector3 FloatStand = new(-0.9f, 0.1f, 1.6f), FloatAt = new(-2.3f, 0.25f, 1.6f);
        static readonly Vector3 CrewJoinerSpot = new(0f, 0.1f, 0.5f), CrewHostSpot = new(0f, 0.1f, -0.5f);
        static readonly Vector3 FarBung = new(-1.1f, 0.09f, 2.0f), FarJoiner = new(-1.1f, 0.1f, -2.5f);   // 4.5 m apart along the deck
        static readonly Vector3 NearBung = new(0f, 0.09f, 0f), NearJoiner = new(0f, 0.1f, -1.0f);
        static readonly Vector3 HandsBung = new(0.6f, 0.09f, -1.0f), HandsLook = new(0f, 3f, 0f);
        static readonly Vector3 SwimBung = new(-1.15f, 0.09f, -0.5f), SwimFrom = new(-2.3f, 0.1f, -0.5f);   // clear of the bungs' spawns
        static readonly Vector3 TapeDropLook = new(-0.5f, 0f, -0.4f);   // the joiner lays the tape down clear of every spot used
        static readonly Vector3 HitStand = new(0f, 0.1f, -1.2f);
        // The host holds a crate low over the middle of the floor (about z = 0.5); the joiner stands a metre further on.
        static readonly Vector3 HeldHostSpot = new(0f, 0.1f, -1.3f), HeldHostLook = new(0f, 1.2f, 0.5f);
        static readonly Vector3 KnockFrom = new(0f, 0.1f, -2.0f), KnockNibblerAt = new(0f, Nibbler.Height * 0.5f + 0.01f, -1.0f);
        static readonly Vector3 HoldJoinerSpot = new(0f, 0.1f, 0f), HoldJoinerLook = new(0f, 1.7f, 2f);
        // The joiner watches B6 from the starboard side ahead of the bung, clear of its lane (x = 0), the crate at (0.9, 1.6) and
        // the buckets, looking between the host's chest and the bung.
        const float BarrelBackM = 1.1f;
        static readonly Vector3 BarrelFrom = new(-0.8f, 0f, -0.6f);   // from the barrel toward where the host stands
        static readonly Vector3 SeeStand = new(0.6f, 0.1f, 0.9f), SeeLook = new(0f, 0.85f, -0.7f);
        const float SettleArmsS = 2f;
        const float SwingAheadLeastM = 0.3f, SwingSideMostM = 0.25f;
        const float FlashNearM = 0.3f, FlashLeastS = 0.05f, FlashMostS = 0.3f, SwingLeastDeg = 40f;

        struct Swing { public int Player; public PunchTarget Kind; public int Id; public long Wall; public Vector3 At; }
        readonly List<Swing> swings = new List<Swing>();   // every Swung this window raised in the run
        float lastOwnPunch = float.NegativeInfinity;       // Time.time of this window's last punch thrown

        IEnumerator PunchRun(AutoTest t)
        {
            var fists = Fists.Local;
            t.Report("hasFists", fists != null);
            if (fists == null) yield break;
            swings.Clear();
            lastOwnPunch = float.NegativeInfinity;
            Action<int, PunchTarget, int, Vector3> heard = (p, k, id, at) => swings.Add(new Swing { Player = p, Kind = k, Id = id, Wall = DateTime.UtcNow.Ticks, At = at });
            fists.Swung += heard;
            if (t.IsHost) yield return PunchHost(t, fists); else yield return PunchJoiner(t, fists);
            fists.Swung -= heard;
            NibblerCrew.StruggleSeconds = NibblerBrain.StruggleSeconds;
        }

        bool PunchNow(Fists f)
        {
            bool ok = f.TryPunch();
            if (ok) lastOwnPunch = Time.time;
            return ok;
        }

        // Until this window's gap since its last punch has run out (game time), with a little to spare.
        IEnumerator AfterGap() => AutoTest.UntilGameTime(() => Time.time - lastOwnPunch >= PunchRules.GapSeconds + 0.05f, 2f);

        // Host: a loose prop put down at `at`, at rest (free props are the host's to move).
        static void PutDown(NetProp p, Vector3 at, Quaternion rot)
        {
            if (p == null) return;
            if (!p.Body.isKinematic) { p.Body.linearVelocity = Vector3.zero; p.Body.angularVelocity = Vector3.zero; }
            p.Body.position = at;
            p.Body.rotation = rot;
            p.transform.SetPositionAndRotation(at, rot);
        }

        static void PutDown(NetProp p, Vector3 at) => PutDown(p, at, Quaternion.identity);

        // Host: every loose prop lying free back at its spawn, at rest.
        void ResetLoose()
        {
            foreach (var p in loose) if (p != null && p.Mode == PropMode.Free && p.Holder == -1) PutDown(p, p.SpawnPos, p.SpawnRot);
        }

        // Host: until no loose prop lying free moves faster than 1 cm/s (at most `seconds` of game time).
        IEnumerator UntilLooseStill(float seconds)
        {
            yield return new WaitForFixedUpdate();
            yield return AutoTest.UntilGameTime(() =>
            {
                foreach (var p in loose)
                    if (p != null && p.Mode == PropMode.Free && p.Holder == -1 && !p.Body.isKinematic && p.Body.linearVelocity.sqrMagnitude > 1e-4f) return false;
                return true;
            }, seconds);
        }

        Vector3[] LoosePositions()
        {
            var a = new Vector3[loose.Count];
            for (int i = 0; i < a.Length; i++) a[i] = loose[i] != null ? loose[i].Body.position : Vector3.zero;
            return a;
        }

        // The farthest any loose prop lying free has moved since `before`.
        float MostMoved(Vector3[] before)
        {
            float most = 0f;
            for (int i = 0; i < before.Length && i < loose.Count; i++)
                if (loose[i] != null && loose[i].Mode == PropMode.Free) most = Mathf.Max(most, Vector3.Distance(loose[i].Body.position, before[i]));
            return most;
        }

        // The index of the first Swung from `player` at or after list index `from`, or -1.
        int SwingFrom(int player, int from)
        {
            for (int i = from; i < swings.Count; i++) if (swings[i].Player == player) return i;
            return -1;
        }

        // Seconds from wall time `from` to the first Swung from `player` naming `kind` at or after it; NaN for none.
        float SwingLag(int player, PunchTarget kind, long from)
        {
            if (from <= 0) return float.NaN;
            foreach (var s in swings)
                if (s.Player == player && s.Kind == kind && s.Wall >= from) return (s.Wall - from) / (float)TimeSpan.TicksPerSecond;
            return float.NaN;
        }

        static string SignalText(AutoTest t, string name) => HasSignal(t, name) ? File.ReadAllText(SignalPath(t, name)) : "";

        static long SignalTicks(AutoTest t, string name) =>
            long.TryParse(SignalText(t, name).Split(' ')[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) ? v : 0;

        static string Ticks() => DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture);

        IEnumerator PunchHost(AutoTest t, Fists fists)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;
            var sim = Sim;
            var crew = NibblerCrew.Instance;
            sim.HostSetSeaIntensity(0f);
            NibblerCrew.FastRest = false;
            crew.Seed = PunchSeed;
            sim.HostReset();
            crew.HostSpawn(0, 1);   // the Nibbler comes in C
            t.StartCoroutine(KeepDry());
            sim.HostCastOff();
            ResetLoose();
            player.TeleportToDeck(PunchStand);
            yield return UntilLooseStill(2f);
            Signal(t, "ready");

            yield return PunchHostOwn(t, fists, sim);
            yield return PunchHostStraight(t, fists, joiner);
            yield return PunchHostNibbler(t, fists, joiner, sim, crew);

            NibblerCrew.StruggleSeconds = NibblerBrain.StruggleSeconds;
            t.Report("hostAccepted", fists.HostAccepted);
            t.Report("hostRefused", fists.HostRefused);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            crew.Seed = null;
            Signal(t, "host-done");
            yield return WaitForPlayerToLeave(joiner, 10f);
        }

        // A: the host's own punches at loose props.
        IEnumerator PunchHostOwn(AutoTest t, Fists fists, SimSync sim)
        {
            NetProp bung = Tool(ToolKind.Bung, 0), bung2 = Tool(ToolKind.Bung, 1);

            // A1. A bung on open deck 1.5 m ahead (2.1 m from the eye: in reach only along the deck): shoved.
            player.TeleportToDeck(PunchStand);
            PutDown(bung, PunchStand + new Vector3(0f, -0.01f, 1.5f));
            yield return UntilLooseStill(1f);
            Vector3 lay = bung.Body.position;
            player.LookAt(lay);
            fists.Aim(out PunchTarget kind, out int id, out _);
            bool aimed = kind == PunchTarget.Prop && id == bung.Id;
            t.Report("shoveEyeToBungM", Vector3.Distance(player.Eye, lay));
            bool thrown = PunchNow(fists);
            yield return new WaitForFixedUpdate();
            float speed = Horizontal(bung.Body.linearVelocity);
            yield return AutoTest.UntilGameTime(() => Horizontal(bung.Body.position - lay) >= 0.5f, 1.5f);
            float moved = Horizontal(bung.Body.position - lay);
            t.Report("shoveSpeedMps", thrown ? speed : float.NaN, 2.5f, 3.5f);
            t.Report("looseThingMovedM", moved);
            t.Report("looseThingShoved", aimed && thrown && moved >= 0.5f && bung.Mode == PropMode.Free && bung.Holder == -1);

            // A2. Holding a tape roll, F does nothing.
            NetProp tape = Tool(ToolKind.TapeRoll, 0);
            bool grabbed = false;
            yield return Grab(tape, g => grabbed = g);
            yield return AfterGap();
            int thrown0 = fists.Thrown, accepted0 = fists.HostAccepted;
            bool fullRefused = !PunchNow(fists);
            t.Report("fullHandsDoNothing", grabbed && fullRefused && fists.Thrown == thrown0 && fists.HostAccepted == accepted0);
            carry.Drop();
            yield return new WaitForSeconds(0.5f);
            ResetLoose();

            // A3. The gap: refused 0.3 s after a punch, thrown 0.75 s after it (misses at the sky).
            player.TeleportToDeck(PunchStand);
            yield return UntilLooseStill(2f);
            player.Yaw = 0f;
            player.Pitch = SkyPitch;
            yield return AfterGap();
            bool first = PunchNow(fists);
            float firstAt = Time.time;
            yield return AutoTest.UntilGameTime(() => false, 0.3f);
            float earlyAfter = Time.time - firstAt;
            bool early = PunchNow(fists);
            while (Time.time < firstAt + 0.75f) yield return null;
            float laterAfter = Time.time - firstAt;
            bool later = PunchNow(fists);
            t.Report("gapEarlyTryAfterS", earlyAfter);
            t.Report("gapLaterTryAfterS", laterAfter);
            t.Report("gapIsSevenTenths", first && !early && later);

            // A4. A miss: looking at the sky, a bung 0.5 m from the feet (in reach, out of the cone). Nothing moves.
            PutDown(bung2, PunchStand + new Vector3(0f, -0.01f, 0.5f));
            yield return UntilLooseStill(2f);
            Vector3[] before = LoosePositions();
            player.Yaw = 0f;
            player.Pitch = SkyPitch;
            fists.Aim(out kind, out _, out _);
            bool aimedNothing = kind == PunchTarget.Nothing;
            yield return AfterGap();
            accepted0 = fists.HostAccepted;
            bool missThrown = PunchNow(fists);
            bool missAccepted = fists.HostAccepted == accepted0 + 1;
            yield return AutoTest.UntilGameTime(() => false, 1f);
            float missMoved = MostMoved(before);
            t.Report("missMostMovedM", missMoved);
            t.Report("missSwingsOnly", aimedNothing && missThrown && missAccepted && missMoved <= 0.02f);

            // A5. Reach: a bung 2.0 m ahead along the deck is a miss; from 1.7 m it is aimed at.
            PutDown(bung2, PunchStand + new Vector3(0f, -0.01f, 2.0f));
            yield return UntilLooseStill(2f);
            Vector3 far = bung2.Body.position;
            player.LookAt(far);
            fists.Aim(out kind, out _, out _);
            bool farNothing = kind == PunchTarget.Nothing;
            yield return AfterGap();
            bool farThrown = PunchNow(fists);
            yield return AutoTest.UntilGameTime(() => false, 1f);
            float farMoved = Vector3.Distance(bung2.Body.position, far);
            player.TeleportToDeck(PunchStand + new Vector3(0f, 0f, 0.3f));
            player.LookAt(bung2.Body.position);
            fists.Aim(out kind, out id, out _);
            bool nearGives = kind == PunchTarget.Prop && id == bung2.Id;
            t.Report("beyondReachMovedM", farMoved);
            t.Report("beyondReachIsAMiss", farNothing && farThrown && farMoved <= 0.02f && nearGives);

            // A6. A crate jammed in a leaking hole, and a crate afloat 1 m off the rail: neither is a target.
            const int jamSite = 1;
            while (!SiteOf(jamSite).Leaking && SiteOf(jamSite).Fix == FixKind.None) sim.HostHit(jamSite);
            NetProp jamCrate = Crate(2), floatCrate = Crate(0);
            yield return Grab(jamCrate, g => grabbed = g);
            yield return StandAt(jamSite, WorkSpot[jamSite]);
            yield return null;
            carry.PressUse();
            yield return AutoTest.Until(() => jamCrate.Mode == PropMode.Jammed, 2f);
            bool jammed = grabbed && jamCrate.Mode == PropMode.Jammed;
            player.LookAt(jamCrate.transform.position);
            float jamReach = Horizontal(jamCrate.transform.position - player.transform.position);
            fists.Aim(out kind, out id, out _);
            bool jamNotAimed = !(kind == PunchTarget.Prop && id == jamCrate.Id);
            carry.Fixes.HostPopJam(jamSite);
            player.TeleportToDeck(FloatStand);
            carry.Floaters.HostPutInSea(floatCrate, FloatAt);
            bool floating = floatCrate.Mode == PropMode.Floating;
            player.LookAt(floatCrate.transform.position);
            float floatReach = Horizontal(floatCrate.transform.position - player.transform.position);
            fists.Aim(out kind, out id, out _);
            bool floatNotAimed = !(kind == PunchTarget.Prop && id == floatCrate.Id);
            t.Report("jammedReachM", jamReach);
            t.Report("floatingReachM", floatReach);
            t.Report("jammedAndFloatingNotTargets", jammed && floating && jamReach <= PunchRules.ReachM && floatReach <= PunchRules.ReachM
                && jamNotAimed && floatNotAimed);
        }

        // Host: puts the bung at `at`, tells the joiner (signal `name`, the bung's id), waits for its straight punches (signal
        // name + "-sent") and for `count` of them to be judged, then a second more. done(accepted, refused, bung moved m,
        // the joiner's flat distance from the bung by the host's records when they were judged).
        IEnumerator HostJudges(AutoTest t, Fists fists, int joiner, string name, NetProp bung, Vector3 at, int count, Action<int, int, float, float> done)
        {
            ResetLoose();
            PutDown(bung, at);
            yield return UntilLooseStill(1f);
            Vector3 lay = bung.Body.position;
            int a0 = fists.HostAccepted, r0 = fists.HostRefused;
            Signal(t, name, bung.Id.ToString(CultureInfo.InvariantCulture));
            yield return WaitSignal(t, name + "-sent", 30f);
            yield return AutoTest.Until(() => fists.HostAccepted + fists.HostRefused >= a0 + r0 + count, 3f);
            float from = players.TryGetLastState(joiner, out Vector3 body, out _, out _) ? PunchRules.FlatDistance(body, lay) : float.NaN;
            yield return AutoTest.UntilGameTime(() => false, 1f);
            done(fists.HostAccepted - a0, fists.HostRefused - r0, Vector3.Distance(bung.Body.position, lay), from);
        }

        // B: the joiner's sailor, punches the joiner sends straight to the host, and the joiner watching the host's punches.
        IEnumerator PunchHostStraight(AutoTest t, Fists fists, int joiner)
        {
            ResetLoose();
            player.TeleportToDeck(Dinghy.Spawn);
            yield return UntilLooseStill(2f);
            NetProp bung = Tool(ToolKind.Bung, 0);

            // B1. The joiner's sailor, looked at from 1 m and punched: not a target (the joiner reports what it felt).
            Signal(t, "crew");
            yield return WaitSignal(t, "crew-standing", 30f);
            player.TeleportToDeck(CrewHostSpot);
            Transform av = players.AvatarOf(joiner);
            if (av != null) player.LookAt(av.position);
            fists.Aim(out PunchTarget kind, out int id, out _);
            yield return AfterGap();
            bool crewThrown = PunchNow(fists);
            Signal(t, "crew-punched", av != null && crewThrown && kind == PunchTarget.Nothing ? "1" : "0");
            player.TeleportToDeck(Dinghy.Spawn);

            int acc = 0, refused = 0;
            float moved = 0f, from = 0f;
            Action<int, int, float, float> got = (a, r, m, f) => { acc = a; refused = r; moved = m; from = f; };

            // B2. From 4.5 m along the deck: refused.
            yield return HostJudges(t, fists, joiner, "far", bung, FarBung, 1, got);
            t.Report("farPunchFromM", from);
            t.Report("farBungMovedM", moved);
            t.Report("hostRefusesFarPunch", acc == 0 && refused == 1 && moved < 0.02f);

            // B3. Two 0.1 s apart: the second is refused.
            yield return HostJudges(t, fists, joiner, "fast", bung, NearBung, 2, got);
            t.Report("hostRefusesFastPunch", acc == 1 && refused == 1);

            // B4. Holding a tape roll: refused.
            yield return HostJudges(t, fists, joiner, "hands", bung, HandsBung, 1, got);
            t.Report("handsBungMovedM", moved);
            t.Report("hostRefusesFullHands", acc == 0 && refused == 1 && moved < 0.02f);

            // B5. In the sea beside the rail: refused.
            yield return HostJudges(t, fists, joiner, "swim", bung, SwimBung, 1, got);
            t.Report("swimmerPunchFromM", from);
            t.Report("swimBungMovedM", moved);
            t.Report("hostRefusesASwimmer", acc == 0 && refused == 1 && moved < 0.02f);

            // B6. The host's hit and miss, for the joiner to see.
            ResetLoose();
            PutDown(bung, NearBung);
            player.TeleportToDeck(HitStand);
            yield return UntilLooseStill(2f);
            player.LookAt(bung.Body.position);
            yield return WaitSignal(t, "see-ready", 30f);   // the joiner is standing where it can see this, and watching
            // The teleport to HitStand swung this sailor's arms in the joiner's window (its drawn copy glides there); they
            // settle (damped pendulums) before the hit, so the joiner reads the punch's swing and not that.
            yield return AutoTest.UntilGameTime(() => false, SettleArmsS);
            yield return AfterGap();
            fists.Aim(out kind, out id, out _);
            string hitAt = Ticks();
            int thumps0 = CodeSounds.Played(CodeSounds.Thump), whooshes0 = CodeSounds.Played(CodeSounds.Whoosh);
            bool hit = PunchNow(fists) && kind == PunchTarget.Prop && id == bung.Id;
            float hitTime = Time.time;
            bool hitSounds = CodeSounds.Played(CodeSounds.Thump) == thumps0 + 1 && CodeSounds.Played(CodeSounds.Whoosh) == whooshes0;
            Signal(t, "host-hit", hitAt);
            Jab jab = default;
            yield return WatchOwnHit(bung, hitTime, j => jab = j);
            player.Yaw = 0f;
            player.Pitch = SkyPitch;
            yield return AfterGap();
            string missAt = Ticks();
            thumps0 = CodeSounds.Played(CodeSounds.Thump);
            whooshes0 = CodeSounds.Played(CodeSounds.Whoosh);
            bool miss = PunchNow(fists);
            bool missSounds = CodeSounds.Played(CodeSounds.Thump) == thumps0 && CodeSounds.Played(CodeSounds.Whoosh) == whooshes0 + 1;
            bool missFlash = false;
            yield return WatchNoFlash(f => missFlash = f);
            Signal(t, "host-miss", missAt);
            t.Report("hostHitAndMissThrown", hit && miss);

            // What the host saw and heard of its own hit and miss.
            t.Report("fistShownNextFrame", jab.ShownNextFrame);
            t.Report("fistViewportX", jab.Viewport.x);
            t.Report("fistViewportY", jab.Viewport.y);
            t.Report("fistViewportZ", jab.Viewport.z);
            t.Report("fistHiddenAfterS", jab.HiddenAfter, 0.25f, 0.45f);
            t.Report("fistJabsIntoView", hit && jab.ShownNextFrame && jab.InView && jab.HiddenAfter >= 0.25f && jab.HiddenAfter <= 0.45f);
            t.Report("fistIsTheSailorsHandUnlessGreybox", jab.IsHandUnlessGreybox);
            t.Report("hitThumpsMissWhooshes", hit && miss && hitSounds && missSounds);
            ReportFlash(t, hit, jab.FlashFromThing, jab.FlashFrom, jab.FlashFor, missFlash);
            ReportClips(t);

            // B6b. A punch on a cargo barrel (crate 1, a barrel with art; crate 0 is still afloat from A6), from 1.1 m off it
            // toward the port quarter (clear of the joiner at SeeStand): the picture punch-barrel and the
            // flash's distance from its centre (the flash sits on its box collider, on the face toward the eye).
            yield return PunchBarrel(t, fists);

            // B7. The joiner punches a crate the host holds, from 1 m: nothing happens, and it stays in the host's hands.
            NetProp crate = Crate(1);
            bool grabbed = false;
            yield return Grab(crate, g => grabbed = g);
            player.TeleportToDeck(HeldHostSpot);
            player.LookAt(HeldHostLook);
            yield return new WaitForSeconds(0.8f);
            Vector3 c = crate.Body.position;
            int before = swings.Count;
            Signal(t, "held", string.Format(CultureInfo.InvariantCulture, "{0} {1} {2}", crate.Id, c.x, c.z));
            yield return WaitSignal(t, "held-sent", 30f);
            yield return AutoTest.Until(() => SwingFrom(joiner, before) >= 0, 3f);
            int k = SwingFrom(joiner, before);
            yield return AutoTest.UntilGameTime(() => false, 1f);
            bool stillHeld = crate.Holder == session.LocalId && carry.Held == crate;
            t.Report("heldCrateSwungKind", k >= 0 ? (float)swings[k].Kind : float.NaN);
            t.Report("hostRefusesAPunchOnAHeldThing", grabbed && k >= 0 && swings[k].Kind == PunchTarget.Nothing && stillHeld);
            carry.Drop();
            yield return new WaitForSeconds(0.5f);
            PutDown(crate, crate.SpawnPos, crate.SpawnRot);
        }

        IEnumerator PunchBarrel(AutoTest t, Fists fists)
        {
            ResetLoose();
            yield return UntilLooseStill(2f);
            NetProp barrel = Crate(1);
            Vector3 c = barrel.Body.position;
            Vector3 stand = c + BarrelFrom.normalized * BarrelBackM;
            player.TeleportToDeck(new Vector3(stand.x, 0.1f, stand.z));
            player.LookAt(c);
            yield return AfterGap();
            fists.Aim(out PunchTarget kind, out int id, out _);
            bool thrown = PunchNow(fists);
            FistView fv = FistView.Local;
            bool shown = fv != null && fv.FlashShown;
            Vector3 flash = shown ? fv.Flash.position : Vector3.zero;
            yield return t.Shot("punch-barrel");
            Vector3 toEye = player.Eye - c;
            t.Report("barrelAimedAndThrown", kind == PunchTarget.Prop && id == barrel.Id && thrown);
            t.Report("barrelFlashFromCentreM", shown ? Vector3.Distance(flash, c) : float.NaN);
            t.Report("barrelFlashTowardEyeM", shown ? Vector3.Dot(flash - c, toEye.normalized) : float.NaN);
            yield return AutoTest.UntilGameTime(() => false, 1f);
            ResetLoose();
            yield return UntilLooseStill(2f);
        }

        // C: one Nibbler on voyage one, real rests.
        IEnumerator PunchHostNibbler(AutoTest t, Fists fists, int joiner, SimSync sim, NibblerCrew crew)
        {
            ResetLoose();
            crew.HostSpawn(1, 1);
            player.TeleportToDeck(Dinghy.Spawn);
            yield return new WaitForSeconds(0.5f);
            Nibbler s = TheNibbler();
            t.Report("nibblerSpawned", s != null && crew.All.Count == 1);
            if (s == null) yield break;
            Signal(t, "nibbler", s.Prop.Id.ToString(CultureInfo.InvariantCulture));
            var walks = new List<float>();
            Action<Nibbler> onPhase = x => { if (x.Phase == NibblerPhase.Walking) walks.Add(Time.time); };
            s.PhaseChanged += onPhase;
            var events = new List<(int site, float at)>();
            Action<int> onSite = i => events.Add((i, Time.time));
            sim.SiteChanged += onSite;

            // C1. Loose at mid-deck, punched along the boat's length: knocked about 2 m, dazed a second, then the short rest.
            yield return AfterGap();
            PutDown(s.Prop, KnockNibblerAt);
            player.TeleportToDeck(KnockFrom);
            yield return new WaitForFixedUpdate();
            Vector3 from = s.Prop.Body.position;
            player.LookAt(from);
            fists.Aim(out PunchTarget kind, out int id, out _);
            bool aimed = kind == PunchTarget.Prop && id == s.Prop.Id;
            int times0 = s.TimesPunched;
            bool thrown = PunchNow(fists);
            float punchAt = Time.time;
            yield return new WaitForFixedUpdate();
            float knockSpeed = Horizontal(s.Prop.Body.linearVelocity);
            FistView fv = FistView.Local;
            t.Report("nibblerFlashFromCentreM", fv != null && fv.FlashShown ? Vector3.Distance(fv.Flash.position, from) : float.NaN);
            yield return t.Shot("punch-fist");   // the fist on its way out, at the Nibbler (a picture only)
            while (Time.time < punchAt + 0.3f) yield return null;
            float at03 = Horizontal(s.Prop.Body.position - from);
            bool dazed = s.Dazed;
            // From a metre behind it along its knock (so the host never stands in its path), looking at it.
            Vector3 n03 = s.Prop.Body.position;
            player.TeleportToDeck(new Vector3(n03.x, 0.1f, Mathf.Max(n03.z - 1f, -2.5f)));
            player.LookAt(n03);
            bool rayHit = Physics.Raycast(player.Eye, player.LookDirection, out RaycastHit hit, Carry.ReachM, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) && hit.rigidbody == s.Prop.Body;
            carry.TryGrab();
            bool grabRefused = s.Prop.Holder == -1 && carry.Held == null;
            if (!grabRefused) carry.Drop();
            while (Time.time < punchAt + 1f) yield return null;
            Vector3 at1 = s.Prop.Body.position;
            bool onDeck = Dinghy.InFootprint(at1) && s.Prop.Mode == PropMode.Free && at1.y > 0f && at1.y < 0.6f;
            yield return AutoTest.UntilGameTime(() => s.Phase != NibblerPhase.Held, 1.5f);
            float hidingAfter = s.Phase == NibblerPhase.Hiding ? s.PhaseSince - punchAt : float.NaN;
            t.Report("nibblerKnockSpeedMps", knockSpeed);
            t.Report("nibblerKnockedAt03sM", at03);
            t.Report("nibblerKnockedM", thrown && onDeck ? Horizontal(at1 - from) : float.NaN, 1.5f, 2.5f);
            t.Report("punchedAimedAtNibbler", aimed);
            t.Report("punchedHidingAfterS", hidingAfter, 0.9f, 1.3f);
            t.Report("punchedNibblerIsDazed", thrown && aimed && dazed && rayHit && grabRefused && hidingAfter >= 0.9f && hidingAfter <= 1.3f
                && s.TimesPunched == times0 + 1);
            player.TeleportToDeck(Dinghy.Spawn);
            yield return AutoTest.UntilGameTime(() => WalkAfter(walks, punchAt) >= 0f, LetGoWatchSeconds);
            float walk1 = WalkAfter(walks, punchAt);
            t.Report("restAfterPunchS", walk1 >= 0f ? walk1 - punchAt : float.NaN, 4.9f, 9.6f);

            // C2. Punched in a wind-up, from a metre toward the middle of the boat: the wind-up is lost, no hit.
            yield return AutoTest.UntilGameTime(() => s.Phase == NibblerPhase.WindUp, 25f);
            bool wound = s.Phase == NibblerPhase.WindUp;
            float windStart = s.PhaseSince;
            int site = s.TargetSite, punches0 = s.Punches;
            AimAtNibbler(s);
            fists.Aim(out kind, out id, out _);
            bool aimed2 = kind == PunchTarget.Prop && id == s.Prop.Id;
            float from2 = Horizontal(s.Prop.Body.position - player.transform.position);
            bool thrown2 = wound && PunchNow(fists);
            float punch2 = Time.time;
            t.Report("windUpWound", wound);
            t.Report("windUpSite", site);
            t.Report("windUpAimKind", (float)kind);
            t.Report("windUpAimedAtNibbler", aimed2);
            t.Report("windUpFromM", from2);
            t.Report("windUpThrown", thrown2);
            t.Report("windUpPhaseAfterPunch", (float)s.Phase);
            t.Report("windUpTimesPunched", s.TimesPunched);
            yield return AutoTest.UntilGameTime(() => s.Phase != NibblerPhase.WindUp, 0.5f);
            float left = s.Phase != NibblerPhase.WindUp ? s.PhaseSince - punch2 : float.NaN;
            while (Time.time < windStart + 3f) yield return null;
            t.Report("windUpLeftAfterPunchS", left);
            t.Report("punchLosesTheWindUp", wound && aimed2 && thrown2 && left >= 0f && left <= 0.1f && s.Punches == punches0 && site >= 0
                && FirstChange(events, site, windStart - 1e-3f) < 0f);
            player.TeleportToDeck(Dinghy.Spawn);

            // C3. Shoved off its spot by velocity in a wind-up (as `nibbler` 1b does): the short rest.
            yield return AutoTest.UntilGameTime(() => s.Phase == NibblerPhase.WindUp, 25f);
            bool woundS = s.Phase == NibblerPhase.WindUp;
            int siteS = s.TargetSite;
            if (woundS)
            {
                Vector3 away = s.transform.position - SitePos(siteS);
                away.y = 0f;
                if (away.sqrMagnitude < 1e-4f) away = new Vector3(-SitePos(siteS).x, 0f, -SitePos(siteS).z);
                away = away.normalized * 3f;
                for (float end = Time.time + 0.6f; Time.time < end && s.Phase == NibblerPhase.WindUp;)
                {
                    yield return new WaitForFixedUpdate();
                    var rb = s.Prop.Body;
                    if (!rb.isKinematic) rb.linearVelocity = new Vector3(away.x, rb.linearVelocity.y, away.z);
                }
            }
            float cancelledAt = woundS && s.Phase == NibblerPhase.Hiding ? s.PhaseSince : -1f;
            yield return AutoTest.UntilGameTime(() => WalkAfter(walks, cancelledAt) >= 0f, LetGoWatchSeconds);
            float walk3 = WalkAfter(walks, cancelledAt);
            t.Report("shovedOffItsSpotRestsShortS", walk3 >= 0f ? walk3 - cancelledAt : float.NaN, 3.9f, 8.6f);

            // C4. The joiner aims at it and punches: dazed here within half a second (wall clock).
            int timesJ = s.TimesPunched;
            long dazedWall = 0;
            Signal(t, "joiner-punch");
            yield return AutoTest.Until(() =>
            {
                if (s.TimesPunched > timesJ && s.Dazed) { dazedWall = DateTime.UtcNow.Ticks; return true; }
                return false;
            }, 10f);
            yield return WaitSignal(t, "joiner-punched", 5f);
            string[] f = SignalText(t, "joiner-punched").Split(' ');
            long punchedWall = f.Length == 2 && long.TryParse(f[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out long w) ? w : 0;
            bool joinerAimed = f.Length == 2 && f[1] == "1";
            float lag = dazedWall > 0 && punchedWall > 0 ? (dazedWall - punchedWall) / (float)TimeSpan.TicksPerSecond : float.NaN;
            t.Report("joinerPunchDazedAfterS", lag, float.NegativeInfinity, 0.5f);
            t.Report("joinerPunchLands", joinerAimed && lag <= 0.5f);

            // C5. In the joiner's hands, a metre in front of the host: not a target, and it stays in the joiner's hands.
            NibblerCrew.StruggleSeconds = 60f;   // held longer than 4 s in this step
            yield return AutoTest.UntilGameTime(() => !s.Dazed, 3f);
            Signal(t, "joiner-hold");
            yield return WaitSignal(t, "holding", 40f);
            yield return new WaitForSeconds(0.3f);
            bool joinerHolds = s.Prop.Holder == joiner;
            Vector3 n = s.Prop.Body.position;
            player.TeleportToDeck(new Vector3(Mathf.Clamp(n.x, -1.05f, 1.05f), 0.1f, Mathf.Clamp(n.z - 1f, -2.5f, 2.5f)));
            player.LookAt(n);
            float heldFrom = Horizontal(n - player.transform.position);
            fists.Aim(out kind, out id, out _);
            bool notAimed = !(kind == PunchTarget.Prop && id == s.Prop.Id);
            yield return AfterGap();
            bool thrown5 = PunchNow(fists);
            yield return AutoTest.UntilGameTime(() => false, 1f);
            t.Report("heldNibblerFromM", heldFrom);
            t.Report("heldThingNotATarget", joinerHolds && notAimed && thrown5 && s.Prop.Holder == joiner);
            NibblerCrew.StruggleSeconds = NibblerBrain.StruggleSeconds;
            s.PhaseChanged -= onPhase;
            sim.SiteChanged -= onSite;
        }

        // Joiner: waits for the host's signal `name` (the bung's id), gets ready, sends `count` punches at the bung straight to
        // the host (0.1 s apart), and says so.
        IEnumerator SendStraight(AutoTest t, string name, int count, Func<IEnumerator> ready)
        {
            yield return WaitSignal(t, name, 60f);
            int id = int.TryParse(SignalText(t, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : -1;
            yield return ready();
            for (int i = 0; i < count; i++)
            {
                if (i > 0) yield return new WaitForSeconds(0.1f);
                session.ToHost(new PunchMsg { Kind = (byte)PunchTarget.Prop, Target = id }, true);
            }
            Signal(t, name + "-sent");
        }

        IEnumerator StandStill(Vector3 at, Vector3? look)
        {
            player.MoveInput = Vector3.zero;
            player.TeleportToDeck(at);
            if (look.HasValue) player.LookAt(look.Value);
            yield return new WaitForSeconds(0.6f);   // the host's record of where this player stands catches up
        }

        IEnumerator PunchJoiner(AutoTest t, Fists fists)
        {
            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) { yield return LeaveSession(); yield break; }
            yield return WaitSignal(t, "ready", 60f);

            // B1. This sailor punched at from 1 m: no knock, no move.
            yield return WaitSignal(t, "crew", 90f);
            yield return Settle(CrewJoinerSpot);
            int knocks = player.KnocksApplied;
            Vector3 stood = player.transform.position;
            Signal(t, "crew-standing");
            yield return WaitSignal(t, "crew-punched", 20f);
            yield return new WaitForSeconds(1f);
            float crewMoved = Horizontal(player.transform.position - stood);
            t.Report("crewMemberMovedM", crewMoved);
            t.Report("crewMemberNotATarget", SignalText(t, "crew-punched") == "1" && player.KnocksApplied == knocks && crewMoved < 0.02f);

            // B2 to B5. Punches straight to the host that it must refuse.
            yield return SendStraight(t, "far", 1, () => StandStill(FarJoiner, null));
            yield return SendStraight(t, "fast", 2, () => StandStill(NearJoiner, null));
            bool grabbed = false;
            yield return SendStraight(t, "hands", 1, () => HoldTapeAndStand(g => grabbed = g));
            t.Report("joinerHeldTape", grabbed);
            // Let go once the punch has been judged (it was sent first, on the same ordered channel), and well before the next
            // step puts its bung down, so the falling tape disturbs nothing that step measures.
            yield return new WaitForSeconds(0.5f);
            player.LookAt(TapeDropLook);
            yield return new WaitForSeconds(0.3f);
            carry.Drop();
            bool swam = false;
            yield return SendStraight(t, "swim", 1, () => GoSwimming(sw => swam = sw));
            t.Report("joinerSwam", swam);
            yield return new WaitForSeconds(0.3f);
            player.TeleportToDeck(Dinghy.Spawn);

            // B6. The host's hit and miss, seen here, from beside the bung's lane, looking at the host and the bung: the swing on
            // the host's sailor, the thump and the flash, then the whoosh and no flash.
            yield return StandStill(SeeStand, SeeLook);
            Seen seen = default;
            yield return WatchHostsHitAndMiss(t, s => seen = s);
            yield return WaitSignal(t, "host-hit", 60f);
            yield return WaitSignal(t, "host-miss", 10f);
            yield return new WaitForSeconds(0.8f);
            float hitLag = SwingLag(NetSession.HostId, PunchTarget.Prop, SignalTicks(t, "host-hit"));
            float missLag = SwingLag(NetSession.HostId, PunchTarget.Nothing, SignalTicks(t, "host-miss"));
            t.Report("joinerSawHostHitAfterS", hitLag);
            t.Report("joinerSawHostMissAfterS", missLag);
            t.Report("joinerSeesTheHostsPunch", hitLag >= 0f && hitLag <= 0.5f && missLag >= 0f && missLag <= 0.5f);
            long hitTicks = SignalTicks(t, "host-hit");
            float swingLag = seen.SwingWall > 0 && hitTicks > 0 ? (seen.SwingWall - hitTicks) / (float)TimeSpan.TicksPerSecond : float.NaN;
            t.Report("swingSeenAfterS", swingLag, float.NegativeInfinity, 0.5f);
            t.Report("swingsOfHostRose", seen.SwingsRose);
            t.Report("swingPartMostDeg", seen.MostDeg);
            t.Report("otherSeesTheSwing", seen.SwingsRose == 1f && swingLag <= 0.5f && (ArtLibrary.Greybox ? seen.GreyShown : seen.MostDeg > SwingLeastDeg));
            t.Report("hitThumpsMissWhooshes", seen.HitSounds && seen.MissSounds);
            ReportFlash(t, seen.HitArrived, seen.FlashFromThing, seen.FlashFrom, seen.FlashFor, seen.MissFlash);
            t.Report("swingHandAheadM", seen.HandAhead, SwingAheadLeastM, float.PositiveInfinity);
            t.Report("swingHandSideM", seen.HandSide, 0f, SwingSideMostM);
            t.Report("swingGreyFistShown", seen.GreyShown ? 1f : 0f);   // otherSeesTheSwing's grey-box half (0 with a model)
            t.Report("swingHandShown", seen.HandShown ? 1f : 0f);
            t.Report("swingGoesForward", seen.HandShown && seen.HandAhead >= SwingAheadLeastM && seen.HandSide <= SwingSideMostM);

            // B7. A punch straight at the crate the host holds, from 1 m.
            yield return WaitSignal(t, "held", 60f);
            string[] h = SignalText(t, "held").Split(' ');
            int crateId = h.Length == 3 ? int.Parse(h[0], CultureInfo.InvariantCulture) : -1;
            Vector3 c = h.Length == 3 ? new Vector3(float.Parse(h[1], CultureInfo.InvariantCulture), 0f, float.Parse(h[2], CultureInfo.InvariantCulture)) : Vector3.zero;
            yield return StandStill(new Vector3(c.x, 0.1f, c.z + 1f), null);
            session.ToHost(new PunchMsg { Kind = (byte)PunchTarget.Prop, Target = crateId }, true);
            Signal(t, "held-sent");

            // C4. Aims at the Nibbler and punches it.
            yield return WaitSignal(t, "nibbler", 90f);
            int nid = int.TryParse(SignalText(t, "nibbler"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : -1;
            var crew = NibblerCrew.Instance;
            yield return WaitSignal(t, "joiner-punch", 150f);
            Nibbler s = crew.ById(nid);
            bool aimed = false, thrown = false;
            string at = "0";
            if (s != null)
            {
                AimAtNibbler(s);
                fists.Aim(out PunchTarget kind, out int id, out _);
                aimed = kind == PunchTarget.Prop && id == nid;
                at = Ticks();
                thrown = PunchNow(fists);
            }
            Signal(t, "joiner-punched", at + " " + (aimed && thrown ? "1" : "0"));
            t.Report("joinerAimedAtNibbler", aimed);
            t.Report("joinerPunchThrown", thrown);

            // C5. Holds the Nibbler in front of itself until the host is done.
            yield return WaitSignal(t, "joiner-hold", 30f);
            bool held = false;
            if (s != null) yield return Grab(s.Prop, g => held = g);
            player.TeleportToDeck(HoldJoinerSpot);
            player.LookAt(HoldJoinerLook);
            t.Report("joinerHeldNibbler", held);
            Signal(t, "holding");
            yield return WaitSignal(t, "host-done", 60f);
            carry.Drop();
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            yield return LeaveSession();
        }

        // ---- what a punch looks and sounds like (FistView, CodeSounds, Sailors.Swing) -------------

        struct Jab
        {
            public bool ShownNextFrame, InView, IsHandUnlessGreybox;
            public Vector3 Viewport;
            public float HiddenAfter, FlashFrom, FlashFor, FlashFromThing;
        }

        // Host, straight after its own punch at `target` (thrown at game time punchedAt): the flash at once (it is shown inside
        // TryPunch), then on the next frame the fist (shown, where on the screen, which mesh), then each frame until the fist and
        // the flash are hidden again (at most 1 s of game time).
        IEnumerator WatchOwnHit(NetProp target, float punchedAt, Action<Jab> done)
        {
            var j = new Jab { HiddenAfter = float.NaN, FlashFrom = float.NaN, FlashFor = float.NaN, FlashFromThing = float.NaN, Viewport = new Vector3(float.NaN, float.NaN, float.NaN) };
            FistView view = FistView.Local;
            Sailors sailors = Sailors.Instance;
            if (view == null || sailors == null) { done(j); yield break; }
            bool flashSeen = view.FlashShown;
            // From where the punch landed, as this window's Swung gave it (the thing itself is already being shoved).
            int last = SwingFrom(session.LocalId, Math.Max(0, swings.Count - 1));
            if (flashSeen && last >= 0) j.FlashFrom = Vector3.Distance(view.Flash.position, swings[last].At);
            if (flashSeen && target != null) j.FlashFromThing = Vector3.Distance(view.Flash.position, target.Body.position);

            yield return null;
            Camera cam = view.GetComponent<Camera>();
            j.ShownNextFrame = view.FistShown;
            j.Viewport = cam.WorldToViewportPoint(view.Fist.position);
            j.InView = j.Viewport.x >= 0f && j.Viewport.x <= 1f && j.Viewport.y >= 0f && j.Viewport.y <= 1f && j.Viewport.z > cam.nearClipPlane;
            MeshFilter mf = view.Fist.GetComponentInChildren<MeshFilter>(true);
            Renderer mr = mf != null ? mf.GetComponent<Renderer>() : null;
            bool hasHand = sailors.TryGetHand(session.LocalId, out Mesh handMesh, out Material handMat);
            if (ArtLibrary.Greybox) j.IsHandUnlessGreybox = !hasHand && mf != null && mf.sharedMesh != null && mf.sharedMesh.name.StartsWith("Sphere");
            else j.IsHandUnlessGreybox = hasHand && mf != null && mr != null && mf.sharedMesh == handMesh && mr.sharedMaterial == handMat;

            yield return AutoTest.UntilGameTime(() =>
            {
                if (float.IsNaN(j.HiddenAfter) && !view.FistShown) j.HiddenAfter = Time.time - punchedAt;
                if (flashSeen && float.IsNaN(j.FlashFor) && !view.FlashShown) j.FlashFor = Time.time - punchedAt;
                return !float.IsNaN(j.HiddenAfter) && (!flashSeen || !float.IsNaN(j.FlashFor));
            }, 1f);
            done(j);
        }

        // Whether any flash shows now or in the next 0.2 s of game time.
        static IEnumerator WatchNoFlash(Action<bool> done)
        {
            FistView view = FistView.Local;
            bool any = view == null || view.FlashShown;
            yield return AutoTest.UntilGameTime(() => { any |= view == null || view.FlashShown; return false; }, 0.2f);
            done(any);
        }

        // Judged from the thing punched as this window draws it (the flash sits on its collider); the distance from the contact
        // point Swung reported is given for information.
        static void ReportFlash(AutoTest t, bool hit, float fromThing, float fromContact, float shownFor, bool missFlash)
        {
            float from = fromThing;
            t.Report("flashFromContactM", fromContact);
            t.Report("flashFromThingM", from, 0f, FlashNearM);
            t.Report("flashShownForS", shownFor, FlashLeastS, FlashMostS);
            t.Report("missShowedAFlash", missFlash ? 1f : 0f);
            t.Report("flashAtTheContact", hit && from <= FlashNearM && shownFor >= FlashLeastS && shownFor <= FlashMostS && !missFlash);
        }

        static void ReportClips(AutoTest t)
        {
            AudioClip thump = CodeSounds.Thump, whoosh = CodeSounds.Whoosh;
            float thumpS = thump != null ? thump.length : float.NaN, whooshS = whoosh != null ? whoosh.length : float.NaN;
            float thumpPeak = CodeSounds.Peak(thump), whooshPeak = CodeSounds.Peak(whoosh);
            t.Report("thumpSeconds", thumpS);
            t.Report("thumpPeak", thumpPeak);
            t.Report("whooshSeconds", whooshS);
            t.Report("whooshPeak", whooshPeak);
            t.Report("punchClipsAreAudible", thumpS >= 0.05f && thumpS <= 0.5f && thumpPeak >= 0.2f && thumpPeak <= 1f
                && whooshS >= 0.05f && whooshS <= 0.5f && whooshPeak >= 0.2f && whooshPeak <= 1f);
        }

        struct Seen
        {
            public bool HitArrived, HitSounds, MissSounds, MissFlash, GreyShown, HandShown;
            public long SwingWall;
            public float SwingsRose, MostDeg, FlashFrom, FlashFor, FlashFromThing, HandAhead, HandSide;
        }

        // Joiner: tells the host it is watching, then waits for the host's next punch (the hit) and follows it for
        // Sailors.SwingSeconds (how far the host's swing part turns from its pose just before, or whether the grey-box fist
        // shows; the flash; the sounds), taking the picture punch-seen 0.07 s in; then the host's next punch (the miss).
        IEnumerator WatchHostsHitAndMiss(AutoTest t, Action<Seen> done)
        {
            var s = new Seen { SwingsRose = float.NaN, MostDeg = float.NaN, FlashFrom = float.NaN, FlashFor = float.NaN, FlashFromThing = float.NaN,
                HandAhead = float.NaN, HandSide = float.NaN };
            FistView view = FistView.Local;
            Sailors sailors = Sailors.Instance;
            int host = NetSession.HostId;
            if (view == null || sailors == null) { Signal(t, "see-ready"); done(s); yield break; }
            int from = swings.Count, swings0 = sailors.SwingsOf(host);
            int thumps0 = CodeSounds.Played(CodeSounds.Thump), whooshes0 = CodeSounds.Played(CodeSounds.Whoosh);
            Transform part = sailors.SwingPartOf(host);
            Quaternion before = part != null ? part.localRotation : Quaternion.identity;
            int k = -1;
            Signal(t, "see-ready");
            yield return AutoTest.Until(() =>
            {
                k = SwingFrom(host, from);
                if (k >= 0) return true;
                if (part != null) before = part.localRotation;
                return false;
            }, 60f);
            if (k < 0) { done(s); yield break; }

            s.HitArrived = swings[k].Kind == PunchTarget.Prop;
            s.SwingWall = DateTime.UtcNow.Ticks;
            s.SwingsRose = sailors.SwingsOf(host) - swings0;
            s.HitSounds = CodeSounds.Played(CodeSounds.Thump) == thumps0 + 1 && CodeSounds.Played(CodeSounds.Whoosh) == whooshes0;
            // From where the punch landed, as the host's message gave it; the bung drawn here may already be sliding (its
            // state can arrive with or before the message), so that distance is reported but not judged.
            NetProp thing = props.ById(swings[k].Id);
            bool flashSeen = view.FlashShown;
            if (flashSeen) s.FlashFrom = Vector3.Distance(view.Flash.position, swings[k].At);
            if (flashSeen && thing != null) s.FlashFromThing = Vector3.Distance(view.Flash.position, thing.transform.position);
            Transform hostBody = players.AvatarOf(host);
            bool handRead = false;
            float arrived = Time.time;
            bool shot = false;
            s.MostDeg = 0f;
            yield return AutoTest.UntilGameTime(() =>
            {
                float since = Time.time - arrived;
                // Halfway through the swing: the punching hand against the host's drawn chest, along its facing and across it.
                if (!handRead && since >= Sailors.SwingSeconds * 0.5f && hostBody != null && sailors.TryGetSwingHand(host, out Vector3 hand))
                {
                    handRead = true;
                    // The model's arm is always drawn; the grey-box fist sphere only while a swing shows it (its place is
                    // fixed, so without this the reading would pass with no swing at all).
                    s.HandShown = !ArtLibrary.Greybox || (part != null && part.gameObject.activeInHierarchy);
                    Vector3 facing = Quaternion.Euler(0f, hostBody.eulerAngles.y, 0f) * Vector3.forward;
                    Vector3 rel = hand - hostBody.position;
                    rel.y = 0f;
                    s.HandAhead = Vector3.Dot(rel, facing);
                    s.HandSide = Mathf.Abs(Vector3.Dot(rel, Vector3.Cross(Vector3.up, facing)));
                }
                if (part != null)
                {
                    s.GreyShown |= part.gameObject.activeInHierarchy && ArtLibrary.Greybox;
                    s.MostDeg = Mathf.Max(s.MostDeg, Quaternion.Angle(before, part.localRotation));
                }
                if (flashSeen && float.IsNaN(s.FlashFor) && !view.FlashShown) s.FlashFor = since;
                if (!shot && since >= 0.07f)
                {
                    shot = true;
                    t.StartCoroutine(t.Shot("punch-seen"));
                }
                return since >= Sailors.SwingSeconds && (!flashSeen || !float.IsNaN(s.FlashFor));
            }, 1f);

            int thumps1 = CodeSounds.Played(CodeSounds.Thump), whooshes1 = CodeSounds.Played(CodeSounds.Whoosh);
            int k2 = -1;
            yield return AutoTest.Until(() => (k2 = SwingFrom(host, k + 1)) >= 0, 10f);
            s.MissSounds = k2 >= 0 && swings[k2].Kind == PunchTarget.Nothing && CodeSounds.Played(CodeSounds.Thump) == thumps1
                && CodeSounds.Played(CodeSounds.Whoosh) == whooshes1 + 1;
            bool missFlash = false;
            yield return WatchNoFlash(f => missFlash = f);
            s.MissFlash = missFlash;
            done(s);
        }

        IEnumerator HoldTapeAndStand(Action<bool> done)
        {
            bool grabbed = false;
            yield return Grab(Tool(ToolKind.TapeRoll, 0), g => grabbed = g);
            yield return StandStill(NearJoiner, HandsLook);
            done(grabbed && carry.Held != null);
        }

        IEnumerator GoSwimming(Action<bool> done)
        {
            player.TeleportToDeck(SwimFrom);
            yield return AutoTest.UntilGameTime(() => player.Swimming, 3f);
            yield return new WaitForSeconds(0.3f);   // the host has heard this player is swimming
            done(player.Swimming);
        }
    }
}
