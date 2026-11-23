using System.Collections;
using System.Collections.Generic;
using Shipfaced.Net;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shipfaced.Game
{
    // Entry point of the boot scene: builds the scene from code and registers its AutoTest scenarios.
    //   no -scene argument: the Task 1 cube scene (scenario "boot")
    //   -scene netlab:      a flat walled deck with 8 crates and a scripted local body for the net-* scenarios.
    //                       -host starts a LAN session, -join <ip> joins one.
    public sealed class Boot : MonoBehaviour
    {
        const float EyeHeight = 1.6f;
        const float HoldDistance = 1.9f;

        Material crate;

        // netlab only
        NetSession session;
        PlayerSync players;
        PropSync props;
        Transform body, eye;
        readonly List<NetProp> crates = new List<NetProp>();

        void Awake()
        {
            if (AutoTest.Arg("-scene") == "netlab")
            {
                BuildNetLab();
                AutoTest.Register("net-carry", NetCarry);
                AutoTest.Register("net-contend", NetContend);
                AutoTest.Register("net-host-quits", NetHostQuits);
                AutoTest.Register("net-full", NetFull);
                AutoTest.Register("net-bad-input", NetBadInput);
            }
            else BuildScene();
            AutoTest.Register("boot", BootScenario);
        }

        void Start()
        {
            if (session != null)
            {
                string join = AutoTest.Arg("-join");
                if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-host") >= 0) session.HostLan();
                else if (join != null) session.JoinLan(join);
            }
            AutoTest.StartFromCommandLine();
        }

        void BuildScene()
        {
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.50f, 0.74f, 0.95f);
            cam.transform.SetPositionAndRotation(new Vector3(0f, 2f, -4f), Quaternion.Euler(20f, 0f, 0f));

            AddSun();

            crate = Resources.Load<Material>("Mats/Crate");
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "Cube";
            cube.transform.SetPositionAndRotation(new Vector3(0f, 0.5f, 0f), Quaternion.Euler(0f, 35f, 0f));
            cube.GetComponent<Renderer>().sharedMaterial = crate;
        }

        static void AddSun()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.50f, 0.58f);
        }

        // ---- netlab ------------------------------------------------------------------------

        static GameObject Box(string name, Vector3 min, Vector3 max, Material mat)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            g.transform.position = (min + max) * 0.5f;
            g.transform.localScale = max - min;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            return g;
        }

        void BuildNetLab()
        {
            AddSun();
            Material deck = Resources.Load<Material>("Mats/Deck"), rail = Resources.Load<Material>("Mats/Rail");
            crate = Resources.Load<Material>("Mats/Crate");
            Box("Deck", new Vector3(-7f, -0.5f, -7f), new Vector3(7f, 0f, 7f), deck);
            Box("WallN", new Vector3(-7f, 0f, 6.8f), new Vector3(7f, 1.2f, 7f), rail);
            Box("WallS", new Vector3(-7f, 0f, -7f), new Vector3(7f, 1.2f, -6.8f), rail);
            Box("WallE", new Vector3(6.8f, 0f, -7f), new Vector3(7f, 1.2f, 7f), rail);
            Box("WallW", new Vector3(-7f, 0f, -7f), new Vector3(-6.8f, 1.2f, 7f), rail);

            // Scripted stand-in for the Task 7 player: a transform with a camera at eye height. No input.
            body = new GameObject("LocalBody").transform;
            eye = new GameObject("Eye").transform;
            eye.SetParent(body, false);
            eye.localPosition = new Vector3(0f, EyeHeight, 0f);
            var cam = eye.gameObject.AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.fieldOfView = 75f;
            cam.nearClipPlane = 0.08f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.50f, 0.74f, 0.95f);
            bool isHost = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-host") >= 0;
            body.position = isHost ? new Vector3(3.5f, 0f, -4f) : new Vector3(0f, 0f, -3f);
            LookAt(new Vector3(-1f, 0.5f, 1f));

            var net = new GameObject("Net");
            session = net.AddComponent<NetSession>();
            props = net.AddComponent<PropSync>();
            players = net.AddComponent<PlayerSync>();
            players.LocalBody = body;
            players.LocalHand = HoldPoint;
            props.LocalHoldPoint = HoldPoint;

            var slip = new PhysicsMaterial("prop") { dynamicFriction = 0.4f, staticFriction = 0.5f };
            for (int i = 0; i < 8; i++)
            {
                var g = Box("Crate" + i, Vector3.one * -0.3f, Vector3.one * 0.3f, crate);
                g.transform.position = new Vector3(-3f + (i % 4) * 2f, 0.3f, i < 4 ? 0f : 2.5f);
                g.GetComponent<Collider>().sharedMaterial = slip;
                var rb = g.AddComponent<Rigidbody>();
                rb.mass = 12f;
                rb.angularDamping = 0.6f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                crates.Add(props.Register(rb));
            }
        }

        Vector3 HoldPoint() => eye.position + eye.forward * HoldDistance;

        void SetView(float yaw, float pitch)
        {
            body.rotation = Quaternion.Euler(0f, yaw, 0f);
            eye.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        void LookAt(Vector3 world)
        {
            Vector3 d = world - (body.position + Vector3.up * EyeHeight);
            SetView(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg);
        }

        // Moves the body over a second to stand 1.7 m in front of the prop, looking at it.
        IEnumerator WalkToProp(NetProp p)
        {
            Vector3 from = body.position, at = p.Body.position;
            Vector3 to = new Vector3(Mathf.Clamp(at.x, -6f, 6f), 0f, Mathf.Clamp(at.z - 1.7f, -6f, 6f));
            for (float t = 0f; t < 1f; t += Time.deltaTime)
            {
                body.position = Vector3.Lerp(from, to, t);
                LookAt(p.Body.position);
                yield return null;
            }
            body.position = to;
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
            yield return WalkToProp(c0);
            props.RequestGrab(c0);
            yield return AutoTest.Until(() => c0.Holder == session.LocalId, 3f);
            t.Report("grabGranted", c0.Holder == session.LocalId && props.HeldByLocal == c0);

            // Swing the view for 5 s, measuring the gap from hold point to crate after the pickup settles.
            float baseYaw = body.eulerAngles.y, sum = 0f;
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

            props.RequestRelease(c0, Vector3.zero);
            yield return AutoTest.Until(() => c0.Holder == -1, 3f);
            t.Report("released", c0.Holder == -1 && props.HeldByLocal == null);

            // Leave while holding crate 1 so the host can show it frees what a leaver held.
            NetProp c1 = crates[1];
            yield return WalkToProp(c1);
            props.RequestGrab(c1);
            yield return AutoTest.Until(() => c1.Holder == session.LocalId, 3f);
            t.Report("holdingWhenLeaving", c1.Holder == session.LocalId && props.HeldByLocal == c1);
            yield return new WaitForSeconds(0.5f);
            session.Leave();
            yield return AutoTest.Until(() => GameObject.Find("NetworkManager") == null, 3f);
        }

        IEnumerator NetCarryHost(AutoTest t)
        {
            NetProp c0 = crates[0], c1 = crates[1];
            Vector3 spawn = c0.Body.position, c1Last = c1.Body.position;
            int joiner = -1, holderChanges = 0;
            bool left = false, sawHold = false, sawC1Held = false, releasedOnLeave = false, shot = false;
            session.PlayerJoined += id => joiner = id;
            props.HolderChanged += (p, h) => { if (p == c0) holderChanges++; };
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
            for (float s = 0f; s < 1f; s += Time.deltaTime) { body.position = Vector3.Lerp(from, to, s); yield return null; }
            body.position = to;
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

        IEnumerator BootScenario(AutoTest t)
        {
            yield return new WaitForSeconds(1f);
            yield return t.Shot("boot");
            t.Report("materialLoaded", crate != null);
            t.Report("rendered", true);
        }
    }
}
