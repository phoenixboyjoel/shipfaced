using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Shipfaced.Net;
using UnityEngine;

namespace Shipfaced.Game
{
    // The Task 5 net-* scenarios. They run in the netlab scene, which Boot builds: a flat walled deck,
    // 8 crates and the player controller with input off (scripted).
    sealed class NetScenarios
    {
        readonly PlayerController player;
        readonly Carry carry;
        readonly NetSession session;
        readonly PlayerSync players;
        readonly PropSync props;
        readonly Transform body;
        readonly List<NetProp> crates;

        public NetScenarios(PlayerController player, Carry carry, NetSession session, PlayerSync players, PropSync props, List<NetProp> crates)
        {
            this.player = player;
            this.carry = carry;
            this.session = session;
            this.players = players;
            this.props = props;
            body = player.transform;
            this.crates = crates;
        }

        public const string Scene = "netlab";

        // get returns the instance Boot creates once it has built the netlab scene.
        public static void Register(Func<NetScenarios> get)
        {
            AutoTest.Register("net-carry", Scene, t => get().NetCarry(t));
            AutoTest.Register("net-contend", Scene, t => get().NetContend(t));
            AutoTest.Register("net-host-quits", Scene, t => get().NetHostQuits(t));
            AutoTest.Register("net-full", Scene, t => get().NetFull(t));
            AutoTest.Register("net-bad-input", Scene, t => get().NetBadInput(t));
        }

        Vector3 HoldPoint() => carry.HoldPoint;
        void SetView(float yaw, float pitch) { player.Yaw = yaw; player.Pitch = pitch; }
        void LookAt(Vector3 world) => player.LookAt(world);

        // Moves the body over a second to stand 1.7 m in front of the prop, looking at it.
        IEnumerator WalkToProp(NetProp p)
        {
            Vector3 from = body.position, at = p.Body.position;
            Vector3 to = new Vector3(Mathf.Clamp(at.x, -6f, 6f), 0f, Mathf.Clamp(at.z - 1.7f, -6f, 6f));
            for (float t = 0f; t < 1f; t += Time.deltaTime)
            {
                player.TeleportToDeck(Vector3.Lerp(from, to, t));
                LookAt(p.Body.position);
                yield return null;
            }
            player.TeleportToDeck(to);
            LookAt(p.Body.position);
        }

        void ReportRoundTrip(AutoTest t)
        {
            t.Report("lagMs", session.SimulatedLagMs);
            // At least the added one-way delay, so a reader can see the lag was real.
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f, Mathf.Max(0.1f, session.SimulatedLagMs), 5000f);
        }

        int OtherPlayer()
        {
            foreach (int id in session.PlayerIds) if (id != session.LocalId) return id;
            return -1;
        }

        // Host side: waits for the joiner to leave so the joiner can finish its own report first.
        IEnumerator WaitForJoinerToLeave(float seconds)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count <= 1, seconds);
        }

        // net-carry: the joiner carries crate 0 under lag (grabber-simulated), then leaves holding crate 1.
        IEnumerator NetCarry(AutoTest t)
        {
            if (t.IsHost) { yield return NetCarryHost(t); yield break; }

            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) yield break;
            yield return new WaitForSeconds(1.5f);
            int synced = 0;
            foreach (var c in crates) if (props.HasHostState(c)) synced++;
            t.Report("propsSyncedCount", synced, 8f, 8f);

            NetProp c0 = crates[0];
            WatchCarryTimeline(t, "joiner", true);
            yield return WalkToProp(c0);
            LogCarryStep("joiner", "asks for the first grab of crate 0");
            props.RequestGrab(c0);
            yield return AutoTest.Until(() => c0.Holder == session.LocalId, 3f);
            t.Report("grabGranted", c0.Holder == session.LocalId && props.HeldByLocal == c0);

            // Swing the view for 5 s, measuring the gap from hold point to crate after the pickup settles.
            float baseYaw = player.Yaw, sum = 0f;
            int n = 0;
            for (float s = 0f; s < 5f; s += Time.deltaTime)
            {
                SetView(baseYaw + 40f * Mathf.Sin(2.5f * s), -5f + 10f * Mathf.Sin(1.7f * s));
                yield return null;
                if (s > 0.8f && props.HeldByLocal == c0) { sum += Vector3.Distance(HoldPoint(), c0.transform.position); n++; }
            }
            t.Report("heldThroughSwing", props.HeldByLocal == c0);
            t.Report("meanGapM", n > 0 ? sum / n : float.NaN, 0f, 0.25f);
            yield return t.Shot("carry");
            ReportRoundTrip(t);

            // Drop crate 0 and grab it again 0.1 s later, well inside one round trip: the host must grant it again.
            carry.Drop();
            yield return new WaitForSeconds(0.1f);
            LookAt(c0.transform.position);
            LogCarryStep("joiner", "asks for the regrab of crate 0");
            bool regrabAsked = carry.TryGrab();
            yield return AutoTest.Until(() => c0.Holder == session.LocalId && props.HeldByLocal == c0, 3f);
            yield return new WaitForSeconds(1f); // still held once states from the first hold have all arrived
            t.Report("quickRegrabGranted", regrabAsked && c0.Holder == session.LocalId && props.HeldByLocal == c0);

            props.RequestRelease(c0, Vector3.zero);
            yield return AutoTest.Until(() => c0.Holder == -1, 3f);
            yield return new WaitForSeconds(1f); // the local holder clears at once; by now host state has confirmed it
            t.Report("released", c0.Holder == -1 && props.HeldByLocal == null);

            // Throw crate 1 along the deck; both windows report where it comes to rest.
            NetProp c1 = crates[1];
            yield return WalkToProp(c1);
            carry.TryGrab();
            yield return AutoTest.Until(() => c1.Holder == session.LocalId, 3f);
            SetView(90f, 0f);
            yield return new WaitForSeconds(0.8f);
            Vector3 thrownFrom = c1.transform.position;
            t.Report("heldForThrow", c1.Holder == session.LocalId && carry.Held == c1);
            LogCarryStep("joiner", "asks to throw crate 1");
            carry.Throw();
            yield return AutoTest.Until(() => c1.Holder == -1, 3f);
            yield return WaitForRest(c1, 8f);
            Vector3 rest = c1.transform.position;
            t.Report("throwDistanceM", Vector3.Distance(thrownFrom, rest), 1.5f, float.PositiveInfinity);
            WriteVector(Path.Combine(t.OutputDir, RestFile), rest);
            yield return new WaitForSeconds(0.5f);

            // Leave while holding crate 1 so the host can show it frees what a leaver held.
            yield return WalkToProp(c1);
            props.RequestGrab(c1);
            yield return AutoTest.Until(() => c1.Holder == session.LocalId, 3f);
            t.Report("holdingWhenLeaving", c1.Holder == session.LocalId && props.HeldByLocal == c1);
            yield return new WaitForSeconds(0.5f);
            session.Leave();
            yield return AutoTest.Until(() => GameObject.Find("NetworkManager") == null, 3f);
        }

        const string RestFile = "net-carry-joiner-rest.txt";

        // net-carry's timeline in the log, for reading a failure afterwards; no pass or fail key. Every line carries the UTC
        // time to the millisecond, which both windows share. Each window logs every change of crate 0's and crate 1's holder
        // (PropSync's HolderChanged, which sees every change); the joiner also logs each change of what it holds locally
        // (HeldByLocal, checked once a frame, as PropSync has no event for it).
        void WatchCarryTimeline(AutoTest t, string role, bool watchHeldByLocal)
        {
            NetProp c0 = crates[0], c1 = crates[1];
            props.HolderChanged += (p, h) =>
            {
                if (p == c0 || p == c1) LogCarryStep(role, "crate " + (p == c0 ? 0 : 1) + " holder is now " + h);
            };
            if (watchHeldByLocal) t.StartCoroutine(WatchHeldByLocal(role));
        }

        IEnumerator WatchHeldByLocal(string role)
        {
            NetProp held = props.HeldByLocal;
            LogCarryStep(role, "holds " + HeldName(held) + " locally");
            while (true)
            {
                yield return null;
                if (props.HeldByLocal == held) continue;
                held = props.HeldByLocal;
                LogCarryStep(role, "holds " + HeldName(held) + " locally");
            }
        }

        string HeldName(NetProp p)
        {
            if (p == null) return "nothing";
            int i = crates.IndexOf(p);
            return i >= 0 ? "crate " + i : "prop " + p.Id;
        }

        void LogCarryStep(string role, string what)
        {
            var c = CultureInfo.InvariantCulture;
            Debug.Log("NetScenarios: net-carry " + DateTime.UtcNow.ToString("HH:mm:ss.fff", c) + " UTC " + role + " " + what
                + " (round trip " + (session.RoundTripSeconds * 1000f).ToString("0", c) + " ms)");
        }

        // Waits until the prop has stayed within 2 mm for half a second.
        static IEnumerator WaitForRest(NetProp p, float timeout)
        {
            Vector3 last = p.transform.position;
            float still = 0f;
            for (float end = Time.realtimeSinceStartup + timeout; still < 0.5f && Time.realtimeSinceStartup < end;)
            {
                yield return null;
                Vector3 now = p.transform.position;
                still = (now - last).magnitude < 0.002f ? still + Time.deltaTime : 0f;
                last = now;
            }
        }

        static void WriteVector(string path, Vector3 v)
        {
            var c = CultureInfo.InvariantCulture;
            File.WriteAllText(path + ".tmp", v.x.ToString("R", c) + " " + v.y.ToString("R", c) + " " + v.z.ToString("R", c));
            File.Move(path + ".tmp", path);
        }

        static bool TryReadVector(string path, out Vector3 v)
        {
            v = default;
            if (!File.Exists(path)) return false;
            string[] f = File.ReadAllText(path).Split(' ');
            var c = CultureInfo.InvariantCulture;
            if (f.Length != 3) return false;
            v = new Vector3(float.Parse(f[0], c), float.Parse(f[1], c), float.Parse(f[2], c));
            return true;
        }

        IEnumerator NetCarryHost(AutoTest t)
        {
            NetProp c0 = crates[0], c1 = crates[1];
            Vector3 spawn = c0.Body.position, c1Last = c1.Body.position;
            int joiner = -1, holderChanges = 0;
            bool left = false, sawHold = false, sawC1Held = false, releasedOnLeave = false, shot = false;
            // The throw: crate 1 held by the joiner, then free; its rest is where it stays within 2 mm for 0.5 s.
            bool c1Thrown = false, haveRest = false;
            float c1Still = 0f;
            Vector3 c1Prev = c1.Body.position, hostRest = Vector3.zero;
            session.PlayerJoined += id => joiner = id;
            props.HolderChanged += (p, h) => { if (p == c0) holderChanges++; };
            WatchCarryTimeline(t, "host", false);
            // PropSync subscribed first, so by now the leaver's props should already be free.
            session.PlayerLeft += id =>
            {
                if (id != joiner) return;
                left = true;
                releasedOnLeave = sawC1Held && c1.Holder == -1 && !c1.Body.isKinematic && Vector3.Distance(c1.Body.position, c1Last) < 0.5f;
            };

            yield return AutoTest.Until(() => joiner > 0, 30f);
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;

            float maxMove = 0f, end = Time.realtimeSinceStartup + 50f;
            while (!left && Time.realtimeSinceStartup < end)
            {
                maxMove = Mathf.Max(maxMove, Vector3.Distance(c0.Body.position, spawn));
                if (c0.Holder == joiner && c0.Body.isKinematic) sawHold = true;
                if (c1.Holder == joiner) { sawC1Held = true; c1Last = c1.Body.position; }
                if (sawC1Held && c1.Holder == -1) c1Thrown = true;
                if (c1Thrown && !haveRest)
                {
                    c1Still = (c1.Body.position - c1Prev).magnitude < 0.002f ? c1Still + Time.deltaTime : 0f;
                    if (c1Still >= 0.5f) { haveRest = true; hostRest = c1.Body.position; }
                }
                c1Prev = c1.Body.position;
                if (sawHold && !shot && maxMove > 1f)
                {
                    shot = true;
                    ReportRoundTrip(t);
                    yield return t.Shot("carry");
                    continue;
                }
                yield return null;
            }
            t.Report("sawGrabberHold", sawHold);
            t.Report("crateMovedM", maxMove, 1.0f, float.PositiveInfinity);
            t.Report("crate0HolderChanges", holderChanges, 2f, float.PositiveInfinity);
            t.Report("releasedOnLeave", left && releasedOnLeave);
            bool joinerRest = TryReadVector(Path.Combine(t.OutputDir, RestFile), out Vector3 seen);
            t.Report("throwRestGapM", haveRest && joinerRest ? Vector3.Distance(hostRest, seen) : float.NaN, 0f, 0.5f);
        }

        // net-contend, two rounds; each loser then grabs a spare crate.
        //   "timer":    both players ask for crate 0 two seconds after pairing, so the requests cross in flight.
        //   "sameTick": the host asks for crate 2 inside the very tick the joiner's request for it is processed.
        // exactlyOneHolder and loserKeptControl are true only when they hold in both rounds.
        bool roundOneHolder, roundKept;
        int roundHolder;

        IEnumerator NetContend(AutoTest t)
        {
            if (t.IsHost) yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            else yield return AutoTest.Until(() => session.InSession, 25f);
            int other = OtherPlayer();
            t.Report("paired", session.InSession && other >= 0);
            if (other < 0) yield break;

            bool sameTickTried = false;
            if (t.IsHost)
                props.HolderChanged += (p, h) =>
                {
                    if (p != crates[2] || h != other || props.HeldByLocal != null) return;
                    sameTickTried = true;
                    props.RequestGrab(p); // re-enters the host's grab handler in the same tick; must be refused
                };

            // Host: arrival order of grab requests for crate 0 as the host's grab handler sees them (this handler runs
            // right after PropSync's, per request). Crate 2 is left out: there the host's request re-enters inside the
            // joiner's, so this recorder would see them in reverse; that round is checked by winner and grant count.
            int firstForCrate0 = -1, crate2Grants = 0;
            var crate0Requesters = new HashSet<int>();
            if (t.IsHost)
            {
                session.OnHost<GrabRequestMsg>((id, m) =>
                {
                    if (m.Prop != crates[0].Id) return;
                    crate0Requesters.Add(id);
                    if (firstForCrate0 < 0) firstForCrate0 = id;
                });
                props.HolderChanged += (p, h) => { if (p == crates[2] && h != -1) crate2Grants++; };
            }

            // Both walk up to crate 0 (grabs need reach) and ask for it two seconds after pairing.
            yield return WalkToProp(crates[0]);
            yield return new WaitForSeconds(1f);
            yield return Contest(t, "timer", crates[0], crates[1], other, true, true);
            bool oneHolder = roundOneHolder, kept = roundKept;
            if (t.IsHost)
            {
                t.Report("timer_requesters", crate0Requesters.Count, 2f, 2f); // both requests reached the host
                t.Report("timer_firstRequester", firstForCrate0);
                t.Report("timer_winnerIsFirstRequester", firstForCrate0 >= 0 && roundHolder == firstForCrate0);
            }
            ReportRoundTrip(t);
            yield return t.Shot("contend");
            yield return ReleaseAndSettle();

            yield return WalkToProp(crates[2]);
            if (!t.IsHost) yield return new WaitForSeconds(1f);
            yield return Contest(t, "sameTick", crates[2], crates[3], other, !t.IsHost);
            if (t.IsHost)
            {
                // The joiner's request reached the host first, so it must win, and crate 2 must be granted exactly once.
                t.Report("sameTickRequested", sameTickTried);
                t.Report("sameTick_winnerId", roundHolder, other, other);
                t.Report("sameTick_grantCount", crate2Grants, 1f, 1f);
            }
            oneHolder &= roundOneHolder;
            kept &= roundKept;
            t.Report("exactlyOneHolder", oneHolder);
            t.Report("loserKeptControl", kept);

            if (props.HeldByLocal != null) props.RequestRelease(props.HeldByLocal, Vector3.zero);
            yield return new WaitForSeconds(1f);
            if (t.IsHost) yield return WaitForJoinerToLeave(10f);
            else session.Leave();
        }

        // One contest for prop a. With request false this side does not ask on a timer (the host's same-tick
        // hook asks for it) and waits for someone to hold a. Sets roundOneHolder and roundKept.
        // With alwaysOnWire, a request PropSync refused locally (host state already says a is held) is sent anyway,
        // standing in for one that left a moment earlier and was already in flight; the host must refuse it.
        IEnumerator Contest(AutoTest t, string label, NetProp a, NetProp spare, int other, bool request, bool alwaysOnWire = false)
        {
            roundOneHolder = roundKept = false;
            roundHolder = -1;
            float dropS = -1f;
            if (request)
            {
                props.RequestGrab(a);
                if (alwaysOnWire && !session.IsHost && props.HeldByLocal != a) session.ToHost(new GrabRequestMsg { Prop = a.Id }, true);
            }
            else yield return AutoTest.Until(() => a.Holder != -1, 15f);
            for (float s = 0f; s < 2f; s += Time.deltaTime)
            {
                if (dropS < 0f && props.HeldByLocal != a) dropS = s;
                yield return null;
            }

            int holder = a.Holder;
            roundHolder = holder;
            bool mineLocally = props.HeldByLocal == a;
            bool otherClaims = players.HeldPropOf(other) == a.Id;
            roundOneHolder = (holder == session.LocalId && mineLocally && !otherClaims) || (holder == other && !mineLocally && otherClaims);
            t.Report(label + "_exactlyOneHolder", roundOneHolder);
            t.Report(label + "_winnerId", holder);
            if (holder != session.LocalId && holder != other) yield break;

            if (holder == other)
            {
                // Lost: local state back to "not holding" within 1 s, and this player can still move and grab.
                t.Report(label + "_loserDropS", dropS < 0f ? float.NaN : dropS, 0f, 1f);
                Vector3 before = body.position;
                yield return WalkToProp(spare);
                props.RequestGrab(spare);
                yield return AutoTest.Until(() => spare.Holder == session.LocalId && props.HeldByLocal == spare, 3f);
                roundKept = Vector3.Distance(before, body.position) > 1f && spare.Holder == session.LocalId && props.HeldByLocal == spare;
                yield return new WaitForSeconds(1.5f); // hold it long enough for the winner to see it in host state
            }
            else
            {
                // Won: watch the loser walk away and get the spare crate.
                Transform loser = players.AvatarOf(other);
                Vector3 before = loser != null ? loser.position : Vector3.zero;
                bool sawSpareHeld = false, sawMove = false;
                for (float end = Time.realtimeSinceStartup + 6f; !(sawSpareHeld && sawMove) && Time.realtimeSinceStartup < end;)
                {
                    sawSpareHeld |= spare.Holder == other;
                    sawMove |= loser != null && Vector3.Distance(loser.position, before) > 1f;
                    yield return null;
                }
                roundKept = sawSpareHeld && sawMove;
            }
            t.Report(label + "_loserKeptControl", roundKept);
        }

        IEnumerator ReleaseAndSettle()
        {
            if (props.HeldByLocal != null) props.RequestRelease(props.HeldByLocal, Vector3.zero);
            yield return AutoTest.Until(() => crates.TrueForAll(c => c.Holder == -1), 8f);
            yield return new WaitForSeconds(1.5f);
        }

        // net-host-quits: the host quits 6 s after the joiner arrives (AutoTest's Finish calls Application.Quit).
        IEnumerator NetHostQuits(AutoTest t)
        {
            NetProp c0 = crates[0];
            if (t.IsHost)
            {
                yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
                int joiner = OtherPlayer();
                t.Report("clientJoined", joiner > 0);
                yield return new WaitForSeconds(6f);
                t.Report("joinerHeldCrate", joiner > 0 && c0.Holder == joiner);
                ReportRoundTrip(t);
                yield break; // Finish writes the report, then quits the application with the session still up
            }

            string reason = null;
            session.SessionEnded += r => reason = r;
            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) yield break;
            yield return WalkToProp(c0);
            props.RequestGrab(c0);
            yield return AutoTest.Until(() => c0.Holder == session.LocalId, 3f);
            t.Report("grabGranted", c0.Holder == session.LocalId && props.HeldByLocal == c0);
            ReportRoundTrip(t);

            yield return AutoTest.Until(() => reason != null, 30f);
            t.Report("sessionEndedFired", reason != null);
            t.Report("reasonMentionsHost", reason == "disconnected from the host"); // NetSession's reason when the host goes away
            t.Report("heldPropDropped", props.HeldByLocal == null && c0.Holder == -1 && !c0.Body.isKinematic);
            t.Report("backAtMenu", AtMenu());
            bool hosted = session.HostLan();
            t.Report("canHostAgain", hosted && session.IsHost && session.InSession);
            yield return new WaitForSeconds(1f);
            session.Leave();
            yield return null;
        }

        // "Menu" until Task 11: not in a session, the FishNet manager torn down.
        bool AtMenu() => !session.InSession && !session.IsHost && !session.IsClient && session.PlayerIds.Count == 0
                         && GameObject.Find("NetworkManager") == null;

        // net-full: the host is started with -maxplayers 1, so the joiner must be refused.
        IEnumerator NetFull(AutoTest t)
        {
            if (t.IsHost)
            {
                bool someoneJoined = false;
                session.PlayerJoined += id => someoneJoined = true;
                bool alone = true;
                for (float end = Time.realtimeSinceStartup + 20f; Time.realtimeSinceStartup < end;)
                {
                    alone &= session.InSession && session.PlayerIds.Count == 1 && !someoneJoined;
                    yield return null;
                }
                t.Report("maxPlayers", session.MaxPlayers, 1f, 1f);
                t.Report("stayedAlone", alone);
                yield break;
            }

            string reason = null;
            bool everInSession = false;
            session.SessionEnded += r => reason = r;
            for (float end = Time.realtimeSinceStartup + 25f; reason == null && Time.realtimeSinceStartup < end;)
            {
                everInSession |= session.InSession;
                yield return null;
            }
            t.Report("sessionEndedFired", reason != null);
            t.Report("refused", reason != null && !everInSession && reason.ToLowerInvariant().Contains("refused"));
            // Back at the menu, and a new join starts without restarting the process (it is refused again).
            bool menu = AtMenu();
            bool joinedAgain = session.JoinLan("127.0.0.1");
            yield return new WaitForSeconds(0.5f);
            session.Leave();
            yield return AutoTest.Until(AtMenu, 3f);
            t.Report("backAtMenu", menu && joinedAgain && AtMenu());
        }

        // net-bad-input: the joiner sends malformed and out-of-reach messages straight through NetSession.ToHost;
        // the host must ignore or clamp them and keep simulating.
        IEnumerator NetBadInput(AutoTest t)
        {
            NetProp c0 = crates[0], far = crates[4], nudged = crates[6];
            if (t.IsHost) { yield return NetBadInputHost(t, c0, far, nudged); yield break; }

            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) yield break;
            yield return new WaitForSeconds(1f);
            yield return WalkToProp(c0);
            props.RequestGrab(c0);
            yield return AutoTest.Until(() => c0.Holder == session.LocalId, 3f);
            t.Report("grabGranted", c0.Holder == session.LocalId && props.HeldByLocal == c0);
            yield return new WaitForSeconds(0.5f);

            // Bad hold poses for a crate this player legitimately holds: NaN position, zero rotation, a 20 m jump.
            // Unreliable, like the valid 30 Hz poses, and sent every frame after PropSync's own send: on that shared channel
            // a bad pose is the last one in each host tick, so an unvalidated host would apply it.
            var nan = new Vector3(float.NaN, float.NaN, float.NaN);
            for (float s = 0f; s < 0.5f; s += Time.deltaTime)
            {
                Vector3 at = c0.Body.position;
                session.ToHost(new HoldPoseMsg { Prop = c0.Id, Pos = nan, Rot = Quaternion.identity, Velocity = Vector3.zero }, false);
                session.ToHost(new HoldPoseMsg { Prop = c0.Id, Pos = at, Rot = new Quaternion(0f, 0f, 0f, 0f), Velocity = Vector3.zero }, false);
                session.ToHost(new HoldPoseMsg { Prop = c0.Id, Pos = at + Vector3.up * 20f, Rot = Quaternion.identity, Velocity = Vector3.zero }, false);
                yield return null;
            }
            yield return new WaitForSeconds(1f);

            // A release with infinite velocity.
            session.ToHost(new ReleaseRequestMsg { Prop = c0.Id, Pos = c0.Body.position, Rot = c0.Body.rotation, Velocity = new Vector3(float.PositiveInfinity, 0f, 0f) }, true);
            yield return new WaitForSeconds(1f);
            // Then a proper release, so the far grab below is not refused merely for already holding something.
            props.RequestRelease(c0, Vector3.zero);
            yield return AutoTest.Until(() => c0.Holder == -1, 3f);

            // Walk 10 m away to the opposite corner, let the host's relay catch up, then ask for a far crate.
            Vector3 from = body.position, to = new Vector3(6f, 0f, -6f);
            for (float s = 0f; s < 1f; s += Time.deltaTime) { player.TeleportToDeck(Vector3.Lerp(from, to, s)); yield return null; }
            player.TeleportToDeck(to);
            t.Report("walkedM", Vector3.Distance(from, to), 9.5f, float.PositiveInfinity);
            yield return new WaitForSeconds(1f);
            session.ToHost(new GrabRequestMsg { Prop = far.Id }, true);
            yield return new WaitForSeconds(1.5f);

            t.Report("stillInSession", session.InSession);
            session.Leave();
            yield return AutoTest.Until(() => GameObject.Find("NetworkManager") == null, 3f);
        }

        IEnumerator NetBadInputHost(AutoTest t, NetProp c0, NetProp far, NetProp nudged)
        {
            int joiner = -1;
            bool left = false;
            session.PlayerJoined += id => joiner = id;
            session.PlayerLeft += id => { if (id == joiner) left = true; };
            yield return AutoTest.Until(() => joiner > 0, 30f);
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;

            bool sawHeld = false, poseOk = true, sawReleased = false, speedOk = true, farEverHeld = false, sawFar = false;
            float maxSpeed = 0f;
            for (float end = Time.realtimeSinceStartup + 50f; !left && Time.realtimeSinceStartup < end;)
            {
                yield return new WaitForFixedUpdate(); // sample right after each physics step
                Vector3 p = c0.Body.position;
                Quaternion r = c0.Body.rotation;
                bool finite = IsFinite(p) && IsFinite(new Vector3(r.x, r.y, r.z)) && IsFinite(r.w);
                poseOk &= finite && Mathf.Abs(p.x) <= 7f && Mathf.Abs(p.z) <= 7f && p.y >= -1f && p.y <= 10f;
                if (c0.Holder == joiner) sawHeld = true;
                if (sawHeld && c0.Holder == -1) sawReleased = true;
                if (!c0.Body.isKinematic)
                {
                    float speed = c0.Body.linearVelocity.magnitude;
                    speedOk &= IsFinite(speed) && speed <= 14.01f;
                    if (IsFinite(speed)) maxSpeed = Mathf.Max(maxSpeed, speed);
                }
                if (far.Holder == joiner) farEverHeld = true;
                Transform av = players.AvatarOf(joiner);
                if (av != null && Vector3.Distance(av.position, far.Body.position) > 6f) sawFar = true;
            }
            t.Report("nanPoseIgnored", sawHeld && poseOk);
            t.Report("crate0MaxSpeed", maxSpeed);
            t.Report("infiniteVelocityIgnoredOrClamped", sawReleased && speedOk);
            t.Report("farGrabRefused", sawFar && !farEverHeld && far.Holder == -1);

            Vector3 start = nudged.Body.position;
            nudged.Body.linearVelocity = new Vector3(2f, 3f, 0f);
            yield return new WaitForSeconds(0.6f);
            t.Report("hostStillSimulating", !nudged.Body.isKinematic && Vector3.Distance(start, nudged.Body.position) > 0.3f && IsFinite(c0.Body.position));
        }

        static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        static bool IsFinite(Vector3 v) => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);
    }
}
