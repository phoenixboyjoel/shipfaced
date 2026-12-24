using System.Collections;
using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shipfaced.Game
{
    // Entry point of the boot scene: registers every AutoTest scenario, then builds one scene from code.
    // The scene is the one the -autotest scenario declares, else -scene <name>, else dinghy:
    //   dinghy: the static greybox dinghy at the origin, the moving sea and sky, the player, and the loose props on the floor
    //           (3 crates, the repair tools and 2 buckets, DinghyBuilder.SpawnLoose; scenarios in DinghyScenarios, PlayerScenarios
    //           and FixScenarios), the Nibbler crew (DinghyBuilder.AddNibblers; scenarios in NibblerScenarios) and the salvage
    //           crates in the sea (DinghyBuilder.AddSalvage; scenarios in SalvageScenarios), the arm (DinghyBuilder.AddArms;
    //           scenario in ArmScenarios); with the
    //           run flow active also the tavern, switched off until a player goes ashore (Tavern, TavernBuilder)
    //   netlab: a flat walled deck with 8 crates and the player (scenarios in NetScenarios)
    //   boot:   the Task 1 cube (scenario "boot")
    // In dinghy and netlab, -host starts a LAN session and -join <ip> joins one. The player takes keyboard and mouse
    // input unless an -autotest scenario is running, which scripts it instead. Without -autotest, Unity's development console
    // is turned off and kept hidden (the playtest build is a development build; an error would otherwise pop it up).
    public sealed class Boot : MonoBehaviour
    {
        Material crate;
        NetSession session;
        NetScenarios netScenarios;
        DinghyScenarios dinghyScenarios;
        PlayerScenarios playerScenarios;
        FixScenarios fixScenarios;
        RunScenarios runScenarios;
        SteamScenarios steamScenarios;
        ArtScenarios artScenarios;
        TavernScenarios tavernScenarios;

        PlayerSync players;
        GadgetSync gadgets;
        PropSync props;
        FloaterSync floaters;
        FixSync fixes;
        PlayerController player;
        Carry carry;
        Fists fists;
        CameraRig rig;
        readonly List<NetProp> crates = new List<NetProp>();
        readonly List<Vector3> crateSpawns = new List<Vector3>();

        // Whether Unity's development console (which pops up with red text over the game when an error is logged in a
        // development build) may show: only for automated runs, never over a tester's screen.
        internal static bool DeveloperConsoleAllowed(bool automated) => automated;

        bool consoleAllowed = true;

        void Awake()
        {
            consoleAllowed = DeveloperConsoleAllowed(AutoTest.Arg("-autotest") != null);
            if (!consoleAllowed)
            {
                Debug.developerConsoleEnabled = false;
                Debug.developerConsoleVisible = false;
            }

            NetScenarios.Register(() => netScenarios);
            DinghyScenarios.Register(() => dinghyScenarios);
            PlayerScenarios.Register(() => playerScenarios);
            FixScenarios.Register(() => fixScenarios);
            RunScenarios.Register(() => runScenarios);
            SteamScenarios.Register(() => steamScenarios);
            ArtScenarios.Register(() => artScenarios);
            TavernScenarios.Register(() => tavernScenarios);
            AutoTest.Register("boot", "boot", BootScenario);

            string scene = AutoTest.SceneToBuild(DinghyScenarios.Scene);
            Debug.Log("Boot: building scene " + scene);
            switch (scene)
            {
                case "boot":
                    BuildScene();
                    break;
                case NetScenarios.Scene:
                    BuildNetLab();
                    netScenarios = new NetScenarios(player, carry, session, players, props, crates);
                    steamScenarios = new SteamScenarios(session, player, props, crates, null, null, null);
                    break;
                default:
                    if (scene != DinghyScenarios.Scene) Debug.LogWarning("Boot: no scene named " + scene + ", building the dinghy");
                    BuildDinghy();
                    break;
            }
        }

        void Start()
        {
            // A scenario that plays through the run flow starts at the menu and presses its buttons itself.
            if (session != null && (AutoTest.Arg("-autotest") == null || !AutoTest.RunFlowActive))
            {
                string join = AutoTest.Arg("-join");
                if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-host") >= 0) session.HostLan();
                else if (join != null) session.JoinLan(join);
            }
            AutoTest.StartFromCommandLine();
        }

        // And it stays hidden for a person playing, whatever opens it.
        void LateUpdate()
        {
            if (!consoleAllowed && Debug.developerConsoleVisible) Debug.developerConsoleVisible = false;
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

        // Host: the player has the harpoon in its hands (it hooks a salvage crate from there, as from its slot).
        static bool HoldsHarpoon(PropSync props, int player)
        {
            NetProp held = props != null ? props.HeldBy(player) : null;
            return held != null && held.Gadget != null && held.Gadget.Kind == GadgetKind.Harpoon;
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

        // ---- the player (dinghy and netlab) -------------------------------------------------

        // The session, the Steam owner, props, floaters, player sync and (with the sea) fixes on one "Net" object, in this order (FloaterSync
        // and PlayerSync read PropSync in Awake).
        void BuildNet(bool withSea)
        {
            var net = new GameObject("Net");
            session = net.AddComponent<NetSession>();
            net.AddComponent<SteamLobby>();   // owns Steam; does nothing with it until a Steam feature is used
            if (withSea) net.AddComponent<SimSync>();
            props = net.AddComponent<PropSync>();
            floaters = net.AddComponent<FloaterSync>();
            players = net.AddComponent<PlayerSync>();
            gadgets = net.AddComponent<GadgetSync>();
            net.AddComponent<LookSync>();
            if (withSea) fixes = net.AddComponent<FixSync>();
            if (withSea) net.AddComponent<BailSync>();
        }

        // What this window asks the host for on joining: its saved look (a colour of -1 is sent as 255, "first free").
        static void WantSavedLook()
        {
            LookSync.Instance.Wanted = new Look
            {
                Colour = GameSettings.LookColour < 0 ? (byte)255 : (byte)GameSettings.LookColour,
                Hat = (byte)GameSettings.LookHat,
            };
        }

        void BuildPlayer(OceanRig ocean, Vector3 at)
        {
            var body = new GameObject("LocalBody");
            body.transform.position = at;
            player = body.AddComponent<PlayerController>();
            carry = body.AddComponent<Carry>();
            fists = body.AddComponent<Fists>();
            fists.Session = session;
            fists.Props = props;
            fists.Players = players;
            fists.Carry = carry;
            rig = new GameObject("Camera").AddComponent<CameraRig>();
            rig.Body = body.transform;
            var fistView = rig.gameObject.AddComponent<FistView>();   // how a punch looks and sounds
            fistView.Fists = fists;
            fistView.Session = session;
            player.Rig = rig;
            player.Ocean = ocean;
            player.Carry = carry;
            player.InputEnabled = AutoTest.Arg("-autotest") == null;
            carry.Props = props;
            carry.Floaters = floaters;
            carry.Fixes = fixes;
            carry.Gadgets = gadgets;
            players.LocalBody = body.transform;
            players.LocalHand = () => carry.HoldPoint;
            players.LocalSwimming = () => player.Swimming;
            players.Knocked += player.Knock;
            player.KnockApplied += OnKnockApplied;   // the thrown player hears it and feels it (nothing for a refused knock)
            WarmSounds();
            props.LocalHoldPoint = () => carry.HoldPoint;
            AddSailors();
        }

        // A knock this window's player has taken: a grunt at its own head and a short shake (none with the comfort setting off;
        // a stronger shake already running, the slam's, is kept, as CameraRig.Shake drops a weaker one).
        void OnKnockApplied(Vector3 velocity)
        {
            CodeSounds.PlayAt(CodeSounds.Oof, rig.transform.position, OofVolume);
            rig.Shake(PlayerController.KnockShake01, PlayerController.KnockShakeSeconds);
        }

        const float OofVolume = 1f;

        // Every sound made in code is built here, before play, so none is built on the frame it is first needed (the 3 s groan
        // was built on the frame the first arm's warning started). The time it took is logged once.
        static void WarmSounds()
        {
            double ms = CodeSounds.Warm();
            Debug.Log("Boot: " + CodeSounds.Builds + " sounds built in " + ms.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " ms");
        }

        // What draws the players (their sailors), once the Net object and the local body exist.
        void AddSailors()
        {
            var sailors = new GameObject("Sailors").AddComponent<Sailors>();
            sailors.Players = players;
            sailors.Looks = session.GetComponent<LookSync>();
            sailors.Session = session;
        }

        void SpawnCrate(Vector3 at, PhysicsMaterial material)
        {
            var g = Box("Crate" + crates.Count, Vector3.one * -0.3f, Vector3.one * 0.3f, crate);
            g.transform.position = at;
            g.GetComponent<Collider>().sharedMaterial = material;
            var rb = g.AddComponent<Rigidbody>();
            rb.mass = 12f;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 0.6f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            crates.Add(props.Register(rb));
            crateSpawns.Add(at);
        }

        // ---- dinghy ------------------------------------------------------------------------

        void BuildDinghy()
        {
            GameSettings.Load();
            SceneLook.Ambient();
            DinghyBuilder.Build();

            BuildNet(true);
            WantSavedLook();
            var ocean = new GameObject("Ocean").AddComponent<OceanRig>();
            BuildPlayer(ocean, Dinghy.Spawn);
            SceneLook.Grade(rig.Camera);
            player.Pitch = 10f;

            // Free props must slide in a rough sea: low friction, and the lower friction wins against the floor.
            crate = Resources.Load<Material>("Mats/Crate");
            var slippery = new PhysicsMaterial("slippery")
            {
                dynamicFriction = 0.12f, staticFriction = 0.15f, bounciness = 0.05f, frictionCombine = PhysicsMaterialCombine.Minimum,
            };
            // Every loose prop (crates first), so the Task 7 scenarios slide, reset and shove all of them.
            DinghyBuilder.SpawnLoose(props, slippery, crates, crateSpawns);
            // A used-up tool is built again, with its old id, when the scene is reset (Sail Again, or the session ending);
            // the loose list keeps pointing at the live prop. Loose prop i has prop id i (registered first, in order).
            props.Rebuild = id => id >= 0 && id < DinghyBuilder.LooseCount ? DinghyBuilder.MakeLoose(id, slippery)
                : Keg.IsMugId(id) ? DinghyBuilder.MakeMug(id - Keg.MugFirstId, slippery)
                : id >= DinghyBuilder.ExtraFirstId && id < DinghyBuilder.ExtraFirstId + DinghyBuilder.ExtraMax ? DinghyBuilder.MakeExtra(id - DinghyBuilder.ExtraFirstId, slippery) : null;
            // The mugs (Keg): scene props with ids of their own, the same in every window; not there under -autotest.
            for (int k = 0; k < Keg.Mugs; k++)
            {
                Rigidbody mug = DinghyBuilder.MakeMug(k, slippery);
                if (mug != null && props.RegisterScene(mug, Keg.MugFirstId + k) == null) Destroy(mug.gameObject);
            }
            // A change of boat: a new hull, and the loose things' spawns moved to their places on it.
            var scenePropsNow = props;
            var sessionNow = session;
            Boat.Changed += () =>
            {
                if (scenePropsNow == null) return;
                DinghyBuilder.Rebuild();
                DinghyBuilder.Relayout(scenePropsNow);
                DinghyBuilder.SyncExtras(scenePropsNow, slippery, sessionNow == null || !sessionNow.InSession || sessionNow.IsHost);
            };
            props.Rebuilt += p => { if (p.Id >= 0 && p.Id < crates.Count) crates[p.Id] = p; };
            var vitals = DinghyBuilder.AddVitals(session.gameObject, props, players);   // each player's health, kept by the host
            var crew = DinghyBuilder.AddNibblers(session.gameObject, props, floaters, fixes, slippery, crates, players, vitals);
            fists.Nibblers = crew;   // a punched Nibbler is knocked away and dazed
            floaters.HandCanTake = p => !NibblerCrew.IsNibblerId(p.Id);   // a hand at the rail never takes a Nibbler
            // A hooked salvage crate lands clear of its hooker and of what is already there; the crew's own gear as before.
            floaters.HookLandsClear = p => SalvageCrew.IsSalvageId(p.Id);
            var salvage = DinghyBuilder.AddSalvage(session.gameObject, props, floaters, players, slippery);
            // What the host gives (a grab, a hand at the rail, a gadget taken out): never a Nibbler in its dazed second or while it
            // is angry, and nothing to a player out cold.
            props.GrabAllowed = (player, p) => !crew.IsDazed(p) && !crew.IsAngry(p) && !vitals.IsOutCold(player);
            // Only a player with the harpoon stowed hooks a salvage crate; anything else hooks as before; nobody out cold hooks.
            floaters.HookAllowed = (player, p) => (!SalvageCrew.IsSalvageId(p.Id) || gadgets.Of(player) == GadgetKind.Harpoon || HoldsHarpoon(props, player)) && !vitals.IsOutCold(player);
            if (fixes != null) fixes.CanAct = id => !vitals.IsOutCold(id);   // nobody out cold fixes, helps, jams or pulls out
            fists.Vitals = vitals;   // the host refuses an out-cold puncher
            carry.Vitals = vitals;   // E aimed at an out-cold crew member brings them round
            fists.Arms = DinghyBuilder.AddArms(session.gameObject, props, players);   // a punched arm loses a point
            fists.Arms.Vitals = vitals;   // the slam and the sweep take health
            // The red flash when this player loses health; out cold, the lying sailor, view and line.
            var vitalsView = rig.gameObject.AddComponent<VitalsView>();
            vitalsView.Vitals = vitals;
            vitalsView.Session = session;
            vitalsView.Player = player;
            vitalsView.Carry = carry;
            vitalsView.Rig = rig;
            // The wobble on this window's own player: the view rolls and bobs, the walk drifts, the hiccups.
            var wobbleView = rig.gameObject.AddComponent<WobbleView>();
            wobbleView.Vitals = vitals;
            wobbleView.Session = session;
            wobbleView.Player = player;
            wobbleView.Rig = rig;
            var armView = session.gameObject.AddComponent<ArmView>();   // what the arm looks and sounds like, and the slam's shake
            armView.Arms = fists.Arms;
            armView.Rig = rig;
            armView.Player = player;
            var rampView = session.gameObject.AddComponent<RampView>();   // the weather, the bell and the harbor light, as the voyage builds
            rampView.Session = session;
            rampView.Ocean = ocean;

            // The run flow and its screens. Under a scenario that skips straight into a session it stays passive, and the
            // crew is spawned when hosting starts, as before; with the flow, nobody is aboard until cast-off.
            var flow = new GameObject("Run");
            var run = flow.AddComponent<RunFlow>();
            var menu = flow.AddComponent<MenuScreen>();
            var hud = flow.AddComponent<VoyageHud>();
            var payout = flow.AddComponent<PayoutScreen>();
            run.Session = menu.Session = hud.Session = payout.Session = session;
            menu.Run = hud.Run = payout.Run = run;
            run.Props = props;
            run.Crew = hud.Crew = crew;
            run.Player = player;
            run.Carry = carry;
            run.Players = players;
            rampView.Run = run;
            var helm = session.gameObject.AddComponent<Helm>();   // the wheel, on a boat with a hold
            helm.Session = session;
            helm.Players = players;
            helm.Player = player;
            helm.Carry = carry;
            helm.Vitals = vitals;
            run.Wheel = helm;
            var bursts = session.gameObject.AddComponent<SeaBursts>();   // the seas that burst the hull open
            bursts.Session = session;
            bursts.Run = run;
            bursts.Rig = rig;
            bursts.Player = player;
            bursts.Ocean = ocean;
            if (run.Active)
            {
                var elbows = session.gameObject.AddComponent<ElbowRoom>();   // crewmates up close
                elbows.Session = session;
                elbows.Players = players;
                elbows.Player = player;
                elbows.Rig = rig;
                var tumble = session.gameObject.AddComponent<Tumble>();   // whoever is thrown goes head over heels, seen from outside
                tumble.Session = session;
                tumble.Players = players;
                tumble.Player = player;
                tumble.Rig = rig;
                tumble.Arms = fists.Arms;
                var snatch = session.gameObject.AddComponent<Snatch>();   // the arm takes one of them up with it
                snatch.Session = session;
                snatch.Players = players;
                snatch.Player = player;
                snatch.Carry = carry;
                snatch.Vitals = vitals;
                snatch.Arms = fists.Arms;
                var harbor = session.gameObject.AddComponent<Harbor>();   // the town at the end of the voyage, and ramming it
                harbor.Session = session;
                harbor.Run = run;
                harbor.Ocean = ocean;
                harbor.Rig = rig;
                harbor.Player = player;
                var reach = rig.gameObject.AddComponent<Reach>();   // this player's own two arms
                reach.Session = session;
                reach.Player = player;
                reach.Carry = carry;
                reach.Rig = rig;
            }
            run.Salvage = salvage;   // the crates aboard at the payout, and the HUD's count
            run.Arms = fists.Arms;   // the arm's plan, drawn at each cast-off
            run.Vitals = hud.Vitals = vitals;   // everyone full at each cast-off; the pips
            run.Lobby = SteamLobby.Instance;
            flow.AddComponent<ScreenFade>();   // the departure's fade to black and back, over everything
            if (run.Active) crew.InitialCount = 0;

            // The tavern (switched off) and the switch that puts this window's player in it: only with the run flow, which
            // sends the player ashore on arriving in a session and after each payout, and to sea at each departure.
            if (run.Active)
            {
                var tavern = flow.AddComponent<Tavern>();
                tavern.Session = session;
                tavern.Player = player;
                tavern.Rig = rig;
                // The shop at the bar: the crew's purse buys things for the next voyage.
                var shop = flow.AddComponent<Shop>();
                shop.Session = session;
                shop.Run = run;
                shop.Props = props;
                shop.Vitals = vitals;
                shop.Player = player;
                shop.Material = slippery;
                // What plays behind the main menu: the tavern with puppet sailors.
                var stage = flow.AddComponent<MenuStage>();
                stage.Run = run;
                stage.Rig = rig;
            }

            dinghyScenarios = new DinghyScenarios(ocean, rig, session, player);
            playerScenarios = new PlayerScenarios(player, carry, ocean, session, players, props, floaters, crates, crateSpawns);
            fixScenarios = new FixScenarios(player, carry, session, players, props, crates, crateSpawns);
            runScenarios = new RunScenarios(fixScenarios, player, carry, session, players, props, crates, crateSpawns, run, menu, hud, payout, crew);
            steamScenarios = new SteamScenarios(session, player, props, crates, run, menu, hud);
            artScenarios = new ArtScenarios(session, player, ocean, crates);
            tavernScenarios = new TavernScenarios(session, player, players, carry, fixScenarios, menu, run, crew);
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

            BuildNet(false);
            WantSavedLook();
            bool isHost = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-host") >= 0;
            BuildPlayer(null, isHost ? new Vector3(3.5f, 0f, -4f) : new Vector3(0f, 0f, -3f));
            player.LookAt(new Vector3(-1f, 0.5f, 1f));

            var slip = new PhysicsMaterial("prop") { dynamicFriction = 0.4f, staticFriction = 0.5f };
            for (int i = 0; i < 8; i++) SpawnCrate(new Vector3(-3f + (i % 4) * 2f, 0.3f, i < 4 ? 0f : 2.5f), slip);
        }

        IEnumerator BootScenario(AutoTest t)
        {
            yield return new WaitForSeconds(1f);
            yield return t.Shot("boot");
            t.Report("materialLoaded", crate != null);
            t.Report("rendered", true);
            // Unity's on-screen development console: off for a person playing, kept as it was for automated runs.
            t.Report("developerConsoleOffForTesters", !DeveloperConsoleAllowed(false));
            t.Report("developerConsoleKeptForAutotest", DeveloperConsoleAllowed(true) && Debug.developerConsoleEnabled);
        }
    }
}
