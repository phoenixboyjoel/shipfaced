using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // Task 7 scenarios, run in the dinghy scene with the player controller, carrying and the loose props on the floor
    // (3 crates and the repair tools since Task 8; crates come first in the list).
    //   overboard (pair): with the boat under way throughout, the joiner steps off, falls behind, swims back to the ladder
    //                     and climbs it, throws crate 0 over the side and hooks it back, then is placed 45 m astern and
    //                     washed back aboard. The host watches and compares floater positions.
    //   slosh (one window, hosting): free crates slide and the idle player staggers in a rough sea; a calm sea moves nothing.
    //   input-idle (one window): real input enabled, nobody touching anything, for 4 s.
    //   shove (one window): the player walks into a crate for 1 s at 30 fps and at 120 fps; the crate goes as far.
    sealed class PlayerScenarios
    {
        public const string Scene = DinghyScenarios.Scene;

        readonly PlayerController player;
        readonly Carry carry;
        readonly OceanRig ocean;
        readonly NetSession session;
        readonly PlayerSync players;
        readonly PropSync props;
        readonly FloaterSync floaters;
        readonly List<NetProp> crates;
        readonly List<Vector3> crateSpawns;

        public PlayerScenarios(PlayerController player, Carry carry, OceanRig ocean, NetSession session, PlayerSync players,
            PropSync props, FloaterSync floaters, List<NetProp> crates, List<Vector3> crateSpawns)
        {
            this.player = player;
            this.carry = carry;
            this.ocean = ocean;
            this.session = session;
            this.players = players;
            this.props = props;
            this.floaters = floaters;
            this.crates = crates;
            this.crateSpawns = crateSpawns;
        }

        // get returns the instance Boot creates once it has built the dinghy scene.
        public static void Register(Func<PlayerScenarios> get)
        {
            AutoTest.Register("overboard", Scene, t => get().Overboard(t));
            AutoTest.Register("slosh", Scene, t => get().Slosh(t));
            AutoTest.Register("input-idle", Scene, t => get().InputIdle(t));
            AutoTest.Register("shove", Scene, t => get().Shove(t));
            AutoTest.Register("own-body", Scene, t => get().OwnBody(t));
        }

        static SimSync Sim => SimSync.Instance;

        int OtherPlayer()
        {
            foreach (int id in session.PlayerIds) if (id != session.LocalId) return id;
            return -1;
        }

        // ---- overboard -----------------------------------------------------------------------

        const string FloaterSamplesFile = "overboard-joiner-floater.txt";

        IEnumerator Overboard(AutoTest t)
        {
            if (t.IsHost) { yield return OverboardHost(t); yield break; }

            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) yield break;
            var sim = Sim;
            yield return AutoTest.Until(() => sim.Sailing, 5f); // the host casts off once the joiner is in
            yield return new WaitForSeconds(1f);

            // Step off the port gunwale near the bow.
            player.TeleportToDeck(new Vector3(-Dinghy.HalfBeam + 0.05f, Dinghy.Gunwale + 0.05f, 2.4f));
            player.Yaw = -90f;
            player.Pitch = 0f;
            player.MoveInput = Vector3.forward;
            yield return AutoTest.Until(() => player.Swimming, 3f);
            player.MoveInput = Vector3.zero;
            t.Report("becameSwimmer", player.Swimming);
            if (!player.Swimming) { session.Leave(); yield break; }

            // Idle: the wake drags the swimmer along, but slower than the boat. Aft distance in ocean space over 2 s.
            float z0 = ocean.ToOcean(player.Eye).z;
            yield return new WaitForSeconds(2f);
            float behind = z0 - ocean.ToOcean(player.Eye).z;
            t.Report("sailingWhileSwimming", sim.Sailing);
            t.Report("leftBehindM", behind, 2.4f, 3.6f);
            // Drift on until well clear of the ladder (looking back at the boat from astern for the screenshot), then swim
            // straight at it while the boat stays under way.
            yield return AutoTest.Until(() => LadderDistance() > 6f, 10f);
            player.LookAt(Vector3.up * 0.4f);
            yield return t.Shot("swimming");
            float swimStart = Time.time, d0 = LadderDistance(), closing = float.NaN;
            bool climbed = false;
            while (!climbed && Time.time - swimStart < 25f)
            {
                Vector3 d = LadderPoint - player.Eye;
                player.Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                player.MoveInput = Vector3.forward;
                if (float.IsNaN(closing) && Time.time - swimStart >= 3f) closing = (d0 - LadderDistance()) / (Time.time - swimStart);
                climbed = player.TryClimb();
                yield return null;
            }
            player.MoveInput = Vector3.zero;
            t.Report("swimStartDistanceM", d0);
            t.Report("closingSpeedMps", closing, 0.4f, 1.0f);
            t.Report("swimBackSeconds", Time.time - swimStart);
            t.Report("sailingWhileSwimmingBack", sim.Sailing);
            yield return new WaitForSeconds(1f);
            Vector3 at = player.transform.position;
            t.Report("climbedBack", climbed && !player.Swimming && Dinghy.InFootprint(at) && at.y > -0.1f && at.y < 0.3f);

            // Throw crate 0 over the port side.
            NetProp c0 = crates[0];
            player.TeleportToDeck(c0.transform.position + new Vector3(0f, -0.2f, -1.3f));
            yield return new WaitForSeconds(0.3f);
            player.LookAt(c0.transform.position);
            bool asked = carry.TryGrab();
            yield return AutoTest.Until(() => c0.Holder == session.LocalId, 3f);
            t.Report("grabbedCrate0", asked && c0.Holder == session.LocalId && carry.Held == c0);
            player.Yaw = -90f;
            player.Pitch = -12f;
            yield return new WaitForSeconds(0.8f);
            carry.Throw();
            yield return AutoTest.Until(() => c0.Floating, 5f);
            t.Report("crateBecameFloater", c0.Floating);
            if (!c0.Floating) { session.Leave(); yield break; }

            // Floater positions as this window shows them, for the host to compare with its own (wall clock matched).
            yield return new WaitForSeconds(0.5f);
            var sb = new StringBuilder();
            for (float s = 0f; s < 2.5f && c0.Floating; s += Time.deltaTime)
            {
                yield return null;
                AppendSample(sb, c0.transform.position);
            }
            string path = Path.Combine(t.OutputDir, FloaterSamplesFile);
            File.WriteAllText(path + ".tmp", sb.ToString());
            File.Move(path + ".tmp", path);

            // Hook it back: aim at it and press Use.
            player.LookAt(c0.transform.position);
            t.Report("floaterDistanceM", Vector3.Distance(player.Eye, c0.transform.position), 0f, Carry.HookRangeM);
            bool hookSent = carry.TryHook();
            yield return AutoTest.Until(() => !c0.Floating, 3f);
            yield return new WaitForSeconds(2f);
            Vector3 c = c0.transform.position;
            t.Report("crateHookedBack", hookSent && !c0.Floating && c0.Mode == PropMode.Free && Dinghy.InFootprint(c) && c.y > -0.1f && c.y < 1f);

            // Second pass: 45 m astern, idle. Beyond the rescue distance for 3 s, the swimmer is washed back aboard.
            player.TeleportToDeck(new Vector3(Dinghy.LadderOutside.x, 0.1f, -45f));
            float placedAt = Time.time;
            yield return AutoTest.Until(() => player.Swimming, 2f);
            bool wasAstern = player.Swimming;
            yield return AutoTest.Until(() => !player.Swimming, 5f - (Time.time - placedAt));
            yield return new WaitForSeconds(0.3f);
            Vector3 back = player.transform.position;
            t.Report("rescueSeconds", Time.time - placedAt);
            t.Report("rescuedWhenTooFar", wasAstern && !player.Swimming && Time.time - placedAt <= 5.3f
                && Dinghy.InFootprint(back) && back.y > -0.1f && back.y < 0.3f);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);

            session.Leave();
            yield return AutoTest.Until(() => GameObject.Find("NetworkManager") == null, 3f);
        }

        static Vector3 LadderPoint => new Vector3(Dinghy.LadderOutside.x, 0f, Dinghy.LadderOutside.z);

        // Horizontal distance from the swimmer's eye to the ladder foot.
        float LadderDistance() => Horizontal(LadderPoint - player.Eye);

        IEnumerator OverboardHost(AutoTest t)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;
            var sim = Sim;
            sim.HostSetSeaIntensity(1f);
            sim.HostCastOff();
            player.TeleportToDeck(Dinghy.Spawn);

            NetProp c0 = crates[0];
            bool left = false, sawSwimming = false, shot = false, wasFloating = false, alwaysSailing = true;
            bool nothingBelow = true;
            int checks = 0;
            float swimSeenAt = -1f;
            session.PlayerLeft += id => { if (id == joiner) left = true; };
            var host = new List<Sample>();
            for (float end = Time.realtimeSinceStartup + 70f; !left && Time.realtimeSinceStartup < end;)
            {
                yield return null;
                Transform av = players.AvatarOf(joiner);
                foreach (var p in props.All) nothingBelow &= p.transform.position.y >= -20f;
                if (av != null) nothingBelow &= av.position.y >= -20f;
                nothingBelow &= player.transform.position.y >= -20f;
                checks++;

                bool swimming = players.IsSwimming(joiner);
                if (swimming && !sawSwimming) { sawSwimming = true; swimSeenAt = Time.time; }
                if (swimming && !shot && av != null && Time.time - swimSeenAt > 2.5f)
                {
                    shot = true;
                    player.LookAt(av.position + Vector3.up * 0.6f);
                    yield return t.Shot("joinerInWater");
                }
                alwaysSailing &= sim.Sailing;

                if (c0.Floating)
                {
                    wasFloating = true;
                    host.Add(new Sample { Wall = DateTime.UtcNow.Ticks, Pos = c0.transform.position });
                }
            }
            t.Report("sawJoinerSwimming", sawSwimming);
            t.Report("sailedThroughout", alwaysSailing);
            t.Report("sawCrateFloating", wasFloating);
            t.Report("nothingBelowMinus20", nothingBelow && checks > 100);

            // The host's own track, kept beside the joiner's in the same format, for reading a failure afterwards. A file that
            // cannot be written is only logged, so keeping it can never end the row.
            try { WriteSamples(Path.Combine(t.OutputDir, HostFloaterSamplesFile), host); }
            catch (Exception e) { Debug.Log("PlayerScenarios: overboard could not write the host's floater samples: " + e.Message); }

            string path = Path.Combine(t.OutputDir, FloaterSamplesFile);
            yield return AutoTest.Until(() => File.Exists(path), 5f);
            List<Sample> mine = File.Exists(path) ? ReadSamples(path) : new List<Sample>();
            float gap = 0f;
            int matched = 0;
            Sample worst = default;
            foreach (var j in mine)
            {
                if (!Interpolate(host, j.Wall, out Vector3 h)) continue;
                matched++;
                float d = Vector3.Distance(h, j.Pos);
                if (d > gap || matched == 1) { gap = Mathf.Max(gap, d); worst = j; }
            }
            t.Report("floaterSamplesMatched", matched, 60f, float.PositiveInfinity);
            // 0.25 m sits between the gap with the client's drift prediction (0.01 to 0.08 m at -LagMs 100) and without it
            // (0.42 m), so a lost prediction fails here (the brief's limit was 0.5).
            t.Report("floaterPositionGapM", matched > 0 ? gap : float.NaN, 0f, 0.25f);
            if (matched > 0) ReportWorstGap(t, mine[0].Wall, worst, host, gap);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
        }

        const string HostFloaterSamplesFile = "overboard-host-floater.txt";

        // Measurements for reading a failure afterwards, with ranges far wider than any run can reach, so they cannot turn the
        // row red. floaterWorstGapAtS: seconds from the joiner's first sample (the start of its 2.5 s window) to the sample
        // with the largest gap. floaterWorstGapAgeS: that sample's age against the host track, the joiner's wall time minus
        // the host time at which the host's track passed nearest the joiner's position there; above 0 the joiner showed where
        // the host's floater had been, below 0 where it was going to be. One log line gives both and how far the joiner's
        // position lay from the host's track at its nearest.
        static void ReportWorstGap(AutoTest t, long windowStart, Sample worst, List<Sample> host, float gap)
        {
            float atS = (float)((worst.Wall - windowStart) / (double)TimeSpan.TicksPerSecond);
            t.Report("floaterWorstGapAtS", atS, 0f, 100f);
            if (!NearestOnTrack(host, worst.Pos, out long trackWall, out float offTrackM))
            {
                Debug.Log("PlayerScenarios: overboard, the host's track is too short to place the joiner's worst sample on it");
                return;
            }
            float ageS = (float)((worst.Wall - trackWall) / (double)TimeSpan.TicksPerSecond);
            t.Report("floaterWorstGapAgeS", ageS, -100f, 100f);
            var c = CultureInfo.InvariantCulture;
            Debug.Log("PlayerScenarios: overboard, the largest floater gap was " + gap.ToString("0.000", c) + " m at "
                + atS.ToString("0.000", c) + " s into the joiner's window (" + new DateTime(worst.Wall, DateTimeKind.Utc)
                .ToString("HH:mm:ss.fff", c) + " UTC); the joiner's position there matches the host's track at an age of "
                + ageS.ToString("0.000", c) + " s, " + offTrackM.ToString("0.000", c) + " m off the track");
        }

        // The wall time at which the track (samples in time order, joined by straight lines) passes nearest p, and how near.
        static bool NearestOnTrack(List<Sample> s, Vector3 p, out long wall, out float distance)
        {
            wall = 0;
            distance = float.PositiveInfinity;
            for (int i = 0; i + 1 < s.Count; i++)
            {
                Vector3 a = s[i].Pos, ab = s[i + 1].Pos - a;
                float len2 = ab.sqrMagnitude;
                float k = len2 > 0f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / len2) : 0f;
                float d = Vector3.Distance(p, a + ab * k);
                if (d < distance)
                {
                    distance = d;
                    wall = s[i].Wall + (long)((s[i + 1].Wall - s[i].Wall) * (double)k);
                }
            }
            return s.Count >= 2;
        }

        static void WriteSamples(string path, List<Sample> samples)
        {
            var c = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            foreach (var s in samples)
                sb.Append(s.Wall.ToString(c)).Append(' ').Append(s.Pos.x.ToString("R", c)).Append(' ')
                  .Append(s.Pos.y.ToString("R", c)).Append(' ').Append(s.Pos.z.ToString("R", c)).Append('\n');
            File.WriteAllText(path + ".tmp", sb.ToString());
            File.Move(path + ".tmp", path);
        }

        struct Sample { public long Wall; public Vector3 Pos; }

        static void AppendSample(StringBuilder sb, Vector3 p)
        {
            var c = CultureInfo.InvariantCulture;
            sb.Append(DateTime.UtcNow.Ticks.ToString(c)).Append(' ').Append(p.x.ToString("R", c)).Append(' ')
              .Append(p.y.ToString("R", c)).Append(' ').Append(p.z.ToString("R", c)).Append('\n');
        }

        static List<Sample> ReadSamples(string path)
        {
            var c = CultureInfo.InvariantCulture;
            var list = new List<Sample>();
            foreach (string line in File.ReadAllLines(path))
            {
                string[] f = line.Split(' ');
                if (f.Length != 4) continue;
                list.Add(new Sample
                {
                    Wall = long.Parse(f[0], c),
                    Pos = new Vector3(float.Parse(f[1], c), float.Parse(f[2], c), float.Parse(f[3], c)),
                });
            }
            return list;
        }

        // The samples' position at wall time k (samples in time order); false outside their range.
        static bool Interpolate(List<Sample> s, long k, out Vector3 pos)
        {
            pos = default;
            if (s.Count < 2 || k < s[0].Wall || k > s[s.Count - 1].Wall) return false;
            int lo = 0, hi = s.Count - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (s[mid].Wall <= k) lo = mid; else hi = mid;
            }
            long span = s[hi].Wall - s[lo].Wall;
            pos = Vector3.Lerp(s[lo].Pos, s[hi].Pos, span > 0 ? (float)(k - s[lo].Wall) / span : 0f);
            return true;
        }

        // ---- slosh ---------------------------------------------------------------------------

        IEnumerator Slosh(AutoTest t)
        {
            // Props are host-simulated, so this window hosts a session of one.
            bool hosted = session.HostLan();
            yield return AutoTest.Until(() => session.InSession, 5f);
            t.Report("hosting", hosted && session.InSession && session.IsHost);
            if (!session.InSession) yield break;
            var sim = Sim;
            int converted = 0;
            floaters.FloatingChanged += (p, floating) => { if (floating) converted++; };

            sim.HostSetSeaIntensity(2f);
            sim.HostCastOff();
            player.TeleportToDeck(Dinghy.Spawn);
            player.Yaw = 0f;
            player.Pitch = 20f;
            yield return new WaitForSeconds(0.5f);
            var start = new List<Vector3>();
            foreach (var c in crates) start.Add(c.transform.position);
            Vector3 playerStart = player.transform.position;
            // Each crate's furthest distance from its start: a crate slides to the low side and back as the boat rolls.
            var furthest = new float[crates.Count];
            float playerMax = 0f, peakSlosh = 0f, peakSpeed = 0f;
            for (float s = 0f; s < 12f; s += Time.deltaTime)
            {
                yield return null;
                playerMax = Mathf.Max(playerMax, Horizontal(player.transform.position - playerStart));
                peakSlosh = Mathf.Max(peakSlosh, sim.Pose.Slosh(Dinghy.PropSlosh).magnitude);
                for (int i = 0; i < crates.Count; i++)
                {
                    furthest[i] = Mathf.Max(furthest[i], Vector3.Distance(crates[i].transform.position, start[i]));
                    peakSpeed = Mathf.Max(peakSpeed, crates[i].Body.linearVelocity.magnitude);
                }
            }
            t.Report("peakPropSlosh", peakSlosh);
            t.Report("peakPropSpeed", peakSpeed);
            int moved = 0;
            float maxMove = 0f;
            foreach (float d in furthest)
            {
                maxMove = Mathf.Max(maxMove, d);
                if (d > 0.3f) moved++;
            }
            yield return t.Shot("slosh");
            t.Report("sailing", sim.Sailing);
            t.Report("propsMovedCount", moved);
            t.Report("maxPropMoveM", maxMove);
            t.Report("propsMovedBySlosh", moved >= 2);
            t.Report("noPropLeftTheBoatWhileDry", converted == 0 && sim.Hull.Flood01 == 0f);
            t.Report("playerStaggerDriftM", playerMax, 0.05f, 2f);

            // A calm sea, fresh hull and clock, crates back where they started: nothing moves.
            sim.HostSetSeaIntensity(0f);
            sim.HostReset();
            for (int i = 0; i < crates.Count; i++)
            {
                var rb = crates[i].Body;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.position = crateSpawns[i];
                rb.rotation = Quaternion.identity;
            }
            player.TeleportToDeck(Dinghy.Spawn);
            yield return new WaitForSeconds(0.5f);
            start.Clear();
            foreach (var c in crates) start.Add(c.transform.position);
            float calmMax = 0f;
            for (float s = 0f; s < 8f; s += Time.deltaTime)
            {
                yield return null;
                for (int i = 0; i < crates.Count; i++) calmMax = Mathf.Max(calmMax, Vector3.Distance(crates[i].transform.position, start[i]));
            }
            t.Report("calmMaxPropMoveM", calmMax);
            t.Report("calmSeaMovesNothing", calmMax <= 0.05f && crates.TrueForAll(c => c.Mode == PropMode.Free && c.Holder == -1));
            session.Leave();
            yield return null;
        }

        static float Horizontal(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        // ---- shove ---------------------------------------------------------------------------
        // Calm sea, no session. Crate 0 alone in the open aft part of the floor, the others moved to the bow. For the
        // measurement crate 0 gets a grippy material, so its travel is set by the push (25 m/s^2 against about
        // 22.6 m/s^2 of friction) rather than by the walking speed, which would make any push look the same. Its rotation
        // is frozen meanwhile: with that much friction a 0.6 m crate would tip over instead of sliding.

        IEnumerator Shove(AutoTest t)
        {
            var sim = Sim;
            sim.HostSetSeaIntensity(0f);
            int vsync = QualitySettings.vSyncCount, target = Application.targetFrameRate;
            NetProp c = crates[0];
            PhysicsMaterial own = c.Collider.sharedMaterial;
            RigidbodyConstraints ownConstraints = c.Body.constraints;
            c.Body.constraints = RigidbodyConstraints.FreezeRotation;
            c.Collider.sharedMaterial = new PhysicsMaterial("grippy")
            {
                dynamicFriction = 2.3f, staticFriction = 2.3f, frictionCombine = PhysicsMaterialCombine.Maximum,
            };
            QualitySettings.vSyncCount = 0;
            var distance = new Dictionary<int, float>();
            foreach (int fps in new[] { 30, 120 })
            {
                Application.targetFrameRate = fps;
                Place(1, new Vector3(-1f, 0.3f, 2.5f));
                Place(2, new Vector3(0f, 0.3f, 2.5f));
                Place(3, new Vector3(1f, 0.3f, 2.5f));
                Place(0, new Vector3(0f, 0.3f, 0.3f));
                player.TeleportToDeck(new Vector3(0f, 0.1f, 1.25f));
                player.Yaw = 180f;
                player.Pitch = 20f;
                yield return new WaitForSeconds(0.6f);
                Vector3 from = c.transform.position;
                int frames = 0;
                float walked = 0f;
                player.MoveInput = Vector3.forward;
                for (; walked < 1f; walked += Time.deltaTime, frames++) yield return null;
                player.MoveInput = Vector3.zero;
                yield return new WaitForSeconds(0.6f);
                distance[fps] = Horizontal(c.transform.position - from);
                t.Report("shoveDistanceAt" + fps + "M", distance[fps]);
                t.Report("measuredFpsAt" + fps, frames / walked);
            }
            QualitySettings.vSyncCount = vsync;
            Application.targetFrameRate = target;
            c.Collider.sharedMaterial = own;
            c.Body.constraints = ownConstraints;
            t.Report("crateMovedAt30", distance[30] > 0.1f);
            t.Report("shoveDistanceRatio", distance[30] > 1e-4f ? distance[120] / distance[30] : float.NaN, 0.8f, 1.25f);
        }

        void Place(int i, Vector3 at)
        {
            var rb = crates[i].Body;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position = at;
            rb.rotation = Quaternion.identity;
        }

        // ---- input-idle ----------------------------------------------------------------------
        // The real input path (legacy Input polling, cursor handling, OnGUI) runs for 4 s with nobody touching anything.
        // Keyboard and mouse are not pressed: this proves the path executes cleanly, not that the controls feel right.

        // Pictures only, for a person to judge (run with -rig: `selftest own-body -ExtraArgs '-rig'`; not one of the rows of
        // `all`): this window's own rigged sailor seen from its own eyes, looking down standing, walking and running, then
        // level. rigDrawn says whether the rigged sailor is what is drawn (false without -rig: the parts sailor stays hidden).
        IEnumerator OwnBody(AutoTest t)
        {
            Sim.HostSetSeaIntensity(0f);
            player.TeleportToDeck(new Vector3(0f, 0.1f, -1.5f));
            player.Yaw = 0f;
            player.Pitch = 70f;
            yield return new WaitForSeconds(1f);
            yield return t.Shot("own-body-standing");
            player.MoveInput = Vector3.forward;
            yield return new WaitForSeconds(0.45f);
            yield return t.Shot("own-body-walking");
            player.Pitch = 45f;
            yield return new WaitForSeconds(0.2f);
            yield return t.Shot("own-body-walking-45");
            player.MoveInput = Vector3.zero;
            player.Pitch = 0f;
            yield return new WaitForSeconds(0.6f);
            yield return t.Shot("own-body-level");
            var sailors = Sailors.Instance;
            t.Report("rigDrawn", sailors != null && sailors.RigOf(session.LocalId) != null);
        }

        IEnumerator InputIdle(AutoTest t)
        {
            int errors = 0;
            Application.LogCallback count = (message, stack, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++;
            };
            Application.logMessageReceived += count;
            player.TeleportToDeck(Dinghy.Spawn);
            player.Yaw = 0f;
            player.Pitch = 10f;
            Cursor.lockState = CursorLockMode.None;
            player.InputEnabled = true;
            yield return new WaitForSeconds(4f);
            yield return t.Shot("input-idle");
            Application.logMessageReceived -= count;
            Vector3 at = player.transform.position;
            t.Report("inputEnabled", player.InputEnabled);
            t.Report("noErrorsWithInputEnabled", errors == 0);
            t.Report("stillOnDeck", !player.Swimming && Dinghy.InFootprint(at) && at.y > -0.1f && at.y < 0.3f);
        }
    }
}
