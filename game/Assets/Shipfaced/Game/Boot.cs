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
    //   dinghy: the static greybox dinghy at the origin, the moving sea and sky, the camera rig (scenarios in DinghyScenarios)
    //   netlab: a flat walled deck with 8 crates and a scripted local body (scenarios in NetScenarios)
    //   boot:   the Task 1 cube (scenario "boot")
    // In dinghy and netlab, -host starts a LAN session and -join <ip> joins one.
    public sealed class Boot : MonoBehaviour
    {
        const float EyeHeight = 1.6f;
        const float HoldDistance = 1.9f;

        Material crate;
        NetSession session;
        NetScenarios netScenarios;
        DinghyScenarios dinghyScenarios;

        // netlab only
        PlayerSync players;
        PropSync props;
        Transform body, eye;
        readonly List<NetProp> crates = new List<NetProp>();

        void Awake()
        {
            NetScenarios.Register(() => netScenarios);
            DinghyScenarios.Register(() => dinghyScenarios);
            AutoTest.Register("boot", "boot", BootScenario);

            string scene = AutoTest.SceneToBuild(DinghyScenarios.Scene);
            switch (scene)
            {
                case "boot":
                    BuildScene();
                    break;
                case NetScenarios.Scene:
                    BuildNetLab();
                    netScenarios = new NetScenarios(this, session, players, props, body, crates);
                    break;
                default:
                    if (scene != DinghyScenarios.Scene) Debug.LogWarning("Boot: no scene named " + scene + ", building the dinghy");
                    BuildDinghy();
                    break;
            }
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

        // ---- dinghy ------------------------------------------------------------------------

        void BuildDinghy()
        {
            GameSettings.Load();
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.50f, 0.58f);
            DinghyBuilder.Build();

            var net = new GameObject("Net");
            session = net.AddComponent<NetSession>();
            net.AddComponent<SimSync>();
            var ocean = new GameObject("Ocean").AddComponent<OceanRig>();

            // Scripted stand-in for the Task 7 player: a body transform the camera rig follows. No input.
            var localBody = new GameObject("LocalBody").transform;
            localBody.position = Dinghy.Spawn;
            var rig = new GameObject("Camera").AddComponent<CameraRig>();
            rig.Body = localBody;
            rig.Pitch = 10f;

            dinghyScenarios = new DinghyScenarios(ocean, rig, session);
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

        internal Vector3 HoldPoint() => eye.position + eye.forward * HoldDistance;

        internal void SetView(float yaw, float pitch)
        {
            body.rotation = Quaternion.Euler(0f, yaw, 0f);
            eye.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        internal void LookAt(Vector3 world)
        {
            Vector3 d = world - (body.position + Vector3.up * EyeHeight);
            SetView(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg);
        }

        IEnumerator BootScenario(AutoTest t)
        {
            yield return new WaitForSeconds(1f);
            yield return t.Shot("boot");
            t.Report("materialLoaded", crate != null);
            t.Report("rendered", true);
        }
    }
}
