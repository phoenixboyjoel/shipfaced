// THROWAWAY SPIKE (M0b). One question: does carrying a prop feel fine for a remote player at real ping,
// and how much better is it when the grabber simulates the prop it holds?
// Two modes for the remote client's grab:
//   HOST    - the host simulates the held prop; the client only sends where it wants it.
//   GRABBER - the client simulates the prop it holds and tells the host the pose.
// Sync is hand-rolled over FishNet broadcasts. No NetworkObjects. Do not promote this file into the game.
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Transporting;
using FishNet.Transporting.Tugboat;
using UnityEngine;

public struct PlayerMsg : IBroadcast { public int Id; public Vector3 Pos; public float Yaw; public Vector3 Hand; public bool Holding; }
public struct PropMsg : IBroadcast { public int Id; public Vector3 Pos; public Quaternion Rot; public int Owner; }
public struct GrabMsg : IBroadcast { public int Prop; public bool Grab; public bool GrabberAuth; public Vector3 Vel; }
public struct HoldMsg : IBroadcast { public int Prop; public Vector3 Target; public Quaternion Rot; public bool IsPose; }
public struct EchoMsg : IBroadcast { public float SentAt; }

public class SpikeB : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() { new GameObject("SpikeB").AddComponent<SpikeB>(); }

    const int HostPlayerId = 100000;

    class Prop
    {
        public GameObject go; public Rigidbody rb; public Collider col; public Renderer rend; public Vector3 spawn;
        public int holder = -1; public bool grabberAuth; public Vector3 target, pose; public Quaternion poseRot = Quaternion.identity; // host side
        public Vector3 netPos; public Quaternion netRot = Quaternion.identity; public int netOwner = -1; public bool hasNet;           // client side
    }
    class Avatar { public Transform body, hand; public float seen; }

    readonly List<Prop> props = new List<Prop>();
    readonly Dictionary<Rigidbody, int> propIndex = new Dictionary<Rigidbody, int>();
    readonly Dictionary<int, PlayerMsg> players = new Dictionary<int, PlayerMsg>();
    readonly Dictionary<int, Avatar> avatars = new Dictionary<int, Avatar>();
    readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

    NetworkManager nm;
    bool isHost, isClient, usingSteam, connected, remoteJoined, remoteLeft;
    string status = "not connected", joinAddress = "127.0.0.1", steamJoinId = "";
    int simLatency; int tick; float echoRtt;

    Transform player; CharacterController cc; Camera cam;
    float yawLook, pitchLook = 10f, vy;
    int heldIdx = -1; bool heldGrabberAuth; float grabTime;
    bool grabberAuthMode;

    bool autoTest, argHost; string argJoin; int errorCount; float fpsSmooth = 60f;
    bool measuring; float errSum; int errN;

    void Awake()
    {
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "-autotest") autoTest = true;
            if (args[i] == "-host") argHost = true;
            if (args[i] == "-join" && i + 1 < args.Length) argJoin = args[i + 1];
            if (args[i] == "-latency" && i + 1 < args.Length) int.TryParse(args[i + 1], out simLatency);
        }
        Application.runInBackground = true;
        Application.targetFrameRate = 120;
        Application.logMessageReceived += (c, s, t) => { if (t == LogType.Exception || t == LogType.Error || t == LogType.Assert) errorCount++; };
        Time.fixedDeltaTime = 1f / 60f;
        foreach (var m in Resources.LoadAll<Material>("Mats")) mats[m.name] = m;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.6f, 0.62f, 0.68f);

        BuildScene();
        if (argHost) StartHost(false);
        else if (argJoin != null) StartClient(false, argJoin);
        if (autoTest) StartCoroutine(isHost ? HostAutoTest() : ClientAutoTest());
    }

    // ---- scene -------------------------------------------------------------------------
    GameObject Box(string n, Vector3 min, Vector3 max, string mat)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = n; g.transform.position = (min + max) * 0.5f; g.transform.localScale = max - min;
        g.GetComponent<Renderer>().sharedMaterial = mats[mat];
        return g;
    }

    void BuildScene()
    {
        Box("Deck", new Vector3(-7, -0.5f, -7), new Vector3(7, 0, 7), "Deck");
        Box("WallN", new Vector3(-7, 0, 6.8f), new Vector3(7, 1.2f, 7), "Rail");
        Box("WallS", new Vector3(-7, 0, -7), new Vector3(7, 1.2f, -6.8f), "Rail");
        Box("WallE", new Vector3(6.8f, 0, -7), new Vector3(7, 1.2f, 7), "Rail");
        Box("WallW", new Vector3(-7, 0, -7), new Vector3(-6.8f, 1.2f, 7), "Rail");
        var lg = new GameObject("Sun"); lg.transform.rotation = Quaternion.Euler(50, -30, 0);
        var l = lg.AddComponent<Light>(); l.type = LightType.Directional; l.shadows = LightShadows.Soft; l.intensity = 1.1f;

        var slip = new PhysicsMaterial("prop") { dynamicFriction = 0.4f, staticFriction = 0.5f };
        for (int i = 0; i < 8; i++)
        {
            Vector3 p = new Vector3(-3f + (i % 4) * 2f, 0.35f, i < 4 ? 0f : 2.5f);
            var g = Box("Crate" + i, Vector3.one * -0.3f, Vector3.one * 0.3f, "Crate");
            g.transform.position = p;
            var rb = g.AddComponent<Rigidbody>();
            rb.mass = 12f; rb.angularDamping = 0.6f; rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var col = g.GetComponent<Collider>(); col.sharedMaterial = slip;
            props.Add(new Prop { go = g, rb = rb, col = col, rend = g.GetComponent<Renderer>(), spawn = p, target = p, pose = p, netPos = p });
            propIndex[rb] = i;
        }

        var pg = new GameObject("Player");
        pg.transform.position = new Vector3(0, 0.05f, -3f);
        cc = pg.AddComponent<CharacterController>();
        cc.height = 1.7f; cc.radius = 0.3f; cc.center = new Vector3(0, 0.85f, 0);
        player = pg.transform;
        var cg = new GameObject("Camera");
        cam = cg.AddComponent<Camera>();
        cam.fieldOfView = 75f; cam.nearClipPlane = 0.08f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.5f, 0.74f, 0.95f);
        cg.AddComponent<AudioListener>();
    }

    // ---- networking ----------------------------------------------------------------------
    void CreateNet(bool steam)
    {
        usingSteam = steam;
        var go = new GameObject("NetworkManager");
        go.SetActive(false);                       // so Awake waits until the fields below are set
        nm = go.AddComponent<NetworkManager>();
        nm.SpawnablePrefabs = ScriptableObject.CreateInstance<DefaultPrefabObjects>();
        if (steam) go.AddComponent<FishyFacepunch.FishyFacepunch>(); else go.AddComponent<Tugboat>();
        go.SetActive(true);

        nm.ServerManager.RegisterBroadcast<PlayerMsg>(SrvOnPlayer);
        nm.ServerManager.RegisterBroadcast<GrabMsg>(SrvOnGrab);
        nm.ServerManager.RegisterBroadcast<HoldMsg>(SrvOnHold);
        nm.ClientManager.RegisterBroadcast<PropMsg>(CliOnProp);
        nm.ClientManager.RegisterBroadcast<PlayerMsg>(CliOnPlayer);
        // our own round-trip probe, so the lag figure on screen is measured, not assumed
        nm.ServerManager.RegisterBroadcast<EchoMsg>((c, m, ch) => nm.ServerManager.Broadcast(c, m, true, Channel.Unreliable));
        nm.ClientManager.RegisterBroadcast<EchoMsg>((m, ch) => echoRtt = Mathf.Lerp(echoRtt <= 0f ? (Time.realtimeSinceStartup - m.SentAt) : echoRtt, Time.realtimeSinceStartup - m.SentAt, 0.2f));
        nm.ServerManager.OnRemoteConnectionState += (c, a) =>
        {
            if (a.ConnectionState == RemoteConnectionState.Started) { remoteJoined = true; status = "hosting - a player joined"; }
            else
            {
                remoteLeft = true; status = "hosting - player left";
                players.Remove(c.ClientId);
                foreach (var p in props) if (p.holder == c.ClientId) { p.holder = -1; p.grabberAuth = false; p.rb.isKinematic = false; }
            }
        };
        nm.ClientManager.OnClientConnectionState += a =>
        {
            connected = a.ConnectionState == LocalConnectionState.Started;
            status = "client " + a.ConnectionState;
            if (a.ConnectionState == LocalConnectionState.Stopped && isClient) heldIdx = -1;
        };
        ApplyLatency();
    }

    void ApplyLatency()
    {
        if (nm == null) return;
        var sim = nm.TransportManager.LatencySimulator;
        sim.SetLatency(simLatency);
        sim.SetEnabled(simLatency > 0);
    }

    void StartHost(bool steam)
    {
        CreateNet(steam);
        isHost = nm.ServerManager.StartConnection();
        status = isHost ? "hosting - waiting for a player" : "host failed to start";
    }

    void StartClient(bool steam, string address)
    {
        CreateNet(steam);
        isClient = nm.ClientManager.StartConnection(address);
        status = isClient ? "connecting to " + address : "client failed to start";
        if (isClient) foreach (var p in props) p.rb.isKinematic = true; // the host owns physics
    }

    // host side handlers
    void SrvOnPlayer(NetworkConnection c, PlayerMsg m, Channel ch) { m.Id = c.ClientId; players[m.Id] = m; }

    void SrvOnGrab(NetworkConnection c, GrabMsg m, Channel ch)
    {
        if (m.Prop < 0 || m.Prop >= props.Count) return;
        var p = props[m.Prop];
        if (m.Grab)
        {
            if (p.holder != -1) return;
            p.holder = c.ClientId; p.grabberAuth = m.GrabberAuth;
            p.target = p.pose = p.rb.position; p.poseRot = p.rb.rotation;
            if (m.GrabberAuth) p.rb.isKinematic = true;
        }
        else if (p.holder == c.ClientId)
        {
            bool wasGrabber = p.grabberAuth;
            p.holder = -1; p.grabberAuth = false; p.rb.isKinematic = false;
            if (wasGrabber || m.Vel.sqrMagnitude > 0.01f) p.rb.linearVelocity = Vector3.ClampMagnitude(m.Vel, 14f);
        }
    }

    void SrvOnHold(NetworkConnection c, HoldMsg m, Channel ch)
    {
        if (m.Prop < 0 || m.Prop >= props.Count) return;
        var p = props[m.Prop];
        if (p.holder != c.ClientId) return;
        if (m.IsPose) { p.pose = m.Target; p.poseRot = m.Rot; } else p.target = m.Target;
    }

    // client side handlers
    void CliOnProp(PropMsg m, Channel ch)
    {
        if (isHost || m.Id < 0 || m.Id >= props.Count) return;
        var p = props[m.Id];
        p.netPos = m.Pos; p.netRot = m.Rot; p.netOwner = m.Owner; p.hasNet = true;
    }

    void CliOnPlayer(PlayerMsg m, Channel ch)
    {
        if (isHost || m.Id == MyId) return;
        players[m.Id] = m;
    }

    int MyId { get { return isHost ? HostPlayerId : (nm != null && nm.ClientManager.Connection != null ? nm.ClientManager.Connection.ClientId : -1); } }
    Vector3 HoldPoint { get { return cam.transform.position + cam.transform.forward * 1.9f; } }

    // ---- simulation --------------------------------------------------------------------
    void FixedUpdate()
    {
        tick++;
        bool send = (tick & 1) == 0; // 30 Hz
        if (isHost)
        {
            if (heldIdx >= 0) props[heldIdx].target = HoldPoint;
            foreach (var p in props)
            {
                if (p.holder == -1) continue;
                if (p.grabberAuth) { p.rb.MovePosition(p.pose); p.rb.MoveRotation(p.poseRot); }
                else
                {
                    p.rb.linearVelocity = Vector3.ClampMagnitude((p.target - p.rb.position) * 14f, 12f);
                    p.rb.angularVelocity *= 0.8f;
                }
            }
            if (send)
            {
                for (int i = 0; i < props.Count; i++)
                    nm.ServerManager.Broadcast(new PropMsg { Id = i, Pos = props[i].rb.position, Rot = props[i].rb.rotation, Owner = props[i].holder }, true, Channel.Unreliable);
                players[HostPlayerId] = new PlayerMsg { Id = HostPlayerId, Pos = player.position, Yaw = yawLook, Hand = HoldPoint, Holding = heldIdx >= 0 };
                foreach (var kv in players) nm.ServerManager.Broadcast(kv.Value, true, Channel.Unreliable);
            }
        }
        else if (isClient && connected)
        {
            if (heldIdx >= 0)
            {
                var p = props[heldIdx];
                if (heldGrabberAuth)
                {
                    p.rb.linearVelocity = Vector3.ClampMagnitude((HoldPoint - p.rb.position) * 14f, 12f);
                    p.rb.angularVelocity *= 0.8f;
                    if (send) nm.ClientManager.Broadcast(new HoldMsg { Prop = heldIdx, Target = p.rb.position, Rot = p.rb.rotation, IsPose = true }, Channel.Unreliable);
                }
                else if (send) nm.ClientManager.Broadcast(new HoldMsg { Prop = heldIdx, Target = HoldPoint, Rot = Quaternion.identity, IsPose = false }, Channel.Unreliable);
                // the host said someone else has it
                if (Time.time - grabTime > 1.0f && p.hasNet && p.netOwner != MyId) LocalDrop();
            }
            if (tick % 20 == 0) nm.ClientManager.Broadcast(new EchoMsg { SentAt = Time.realtimeSinceStartup }, Channel.Unreliable);
            if (send) nm.ClientManager.Broadcast(new PlayerMsg { Pos = player.position, Yaw = yawLook, Hand = HoldPoint, Holding = heldIdx >= 0 }, Channel.Unreliable);
        }
    }

    void TryGrab()
    {
        if (!Physics.Raycast(cam.transform.position, cam.transform.forward, out RaycastHit hit, 3.4f)) return;
        if (hit.rigidbody == null || !propIndex.TryGetValue(hit.rigidbody, out int idx)) return;
        Grab(idx);
    }

    void Grab(int idx)
    {
        var p = props[idx];
        if (isHost)
        {
            if (p.holder != -1) return;
            p.holder = HostPlayerId; p.grabberAuth = false; heldIdx = idx;
        }
        else if (isClient && connected)
        {
            if (p.hasNet && p.netOwner != -1) return;
            heldIdx = idx; heldGrabberAuth = grabberAuthMode; grabTime = Time.time;
            nm.ClientManager.Broadcast(new GrabMsg { Prop = idx, Grab = true, GrabberAuth = heldGrabberAuth });
            if (heldGrabberAuth) p.rb.isKinematic = false;
        }
        else return;
        Physics.IgnoreCollision(p.col, cc, true);
    }

    void LocalDrop()
    {
        if (heldIdx < 0) return;
        var p = props[heldIdx];
        Physics.IgnoreCollision(p.col, cc, false);
        if (isClient) p.rb.isKinematic = true;
        heldIdx = -1;
    }

    void Release(Vector3 throwVel)
    {
        if (heldIdx < 0) return;
        var p = props[heldIdx];
        if (isHost)
        {
            p.holder = -1;
            if (throwVel.sqrMagnitude > 0.01f) p.rb.linearVelocity = throwVel;
        }
        else
        {
            Vector3 v = throwVel.sqrMagnitude > 0.01f ? throwVel : (heldGrabberAuth ? p.rb.linearVelocity : Vector3.zero);
            nm.ClientManager.Broadcast(new GrabMsg { Prop = heldIdx, Grab = false, GrabberAuth = heldGrabberAuth, Vel = v });
        }
        LocalDrop();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        fpsSmooth = Mathf.Lerp(fpsSmooth, 1f / Mathf.Max(dt, 0.0001f), 0.05f);
        if (!autoTest) HandleInput(dt);

        // client: props follow the host unless this client is simulating the one it holds
        if (isClient)
        {
            float k = 1f - Mathf.Exp(-18f * dt);
            for (int i = 0; i < props.Count; i++)
            {
                var p = props[i];
                if (i == heldIdx && heldGrabberAuth) continue;
                if (!p.hasNet) continue;
                p.go.transform.SetPositionAndRotation(Vector3.Lerp(p.go.transform.position, p.netPos, k), Quaternion.Slerp(p.go.transform.rotation, p.netRot, k));
            }
        }
        for (int i = 0; i < props.Count; i++)
        {
            bool heldBySomeone = isHost ? props[i].holder != -1 : (i == heldIdx || props[i].netOwner != -1);
            props[i].rend.sharedMaterial = mats[heldBySomeone ? "Held" : "Crate"];
        }
        if (measuring && heldIdx >= 0) { errSum += Vector3.Distance(HoldPoint, props[heldIdx].go.transform.position); errN++; }
        UpdateAvatars(dt);
    }

    void HandleInput(float dt)
    {
        if (Input.GetKeyDown(KeyCode.Escape)) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        bool inGame = isHost || isClient;
        if (inGame && Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; return; }
        if (Input.GetKeyDown(KeyCode.LeftBracket)) { simLatency = Mathf.Max(0, simLatency - 25); ApplyLatency(); }
        if (Input.GetKeyDown(KeyCode.RightBracket)) { simLatency = Mathf.Min(400, simLatency + 25); ApplyLatency(); }
        if (Input.GetKeyDown(KeyCode.M) && heldIdx < 0) grabberAuthMode = !grabberAuthMode;
        if (Cursor.lockState != CursorLockMode.Locked) return;

        yawLook += Input.GetAxisRaw("Mouse X") * 2.2f;
        pitchLook = Mathf.Clamp(pitchLook - Input.GetAxisRaw("Mouse Y") * 2.2f, -85f, 85f);
        Vector3 input = Vector3.ClampMagnitude(new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical")), 1f);
        if (cc.isGrounded) { vy = -1f; if (Input.GetKeyDown(KeyCode.Space)) vy = 5.2f; }
        vy -= 14f * dt;
        cc.Move((Quaternion.Euler(0, yawLook, 0) * input * (Input.GetKey(KeyCode.LeftShift) ? 6.5f : 4f) + Vector3.up * vy) * dt);

        if (Input.GetMouseButtonDown(0)) { if (heldIdx >= 0) Release(Vector3.zero); else TryGrab(); }
        if (Input.GetMouseButtonDown(1) && heldIdx >= 0) Release(cam.transform.forward * 10f + Vector3.up * 2f);
    }

    void LateUpdate()
    {
        cam.transform.rotation = Quaternion.Euler(pitchLook, yawLook, 0f);
        cam.transform.position = player.position + Vector3.up * 1.6f;
    }

    void UpdateAvatars(float dt)
    {
        foreach (var kv in players)
        {
            if (kv.Key == MyId) continue;
            if (!avatars.TryGetValue(kv.Key, out Avatar a))
            {
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Destroy(body.GetComponent<Collider>());
                body.transform.localScale = new Vector3(0.6f, 0.85f, 0.6f);
                body.GetComponent<Renderer>().sharedMaterial = mats["Avatar"];
                var hand = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(hand.GetComponent<Collider>());
                hand.transform.localScale = Vector3.one * 0.18f;
                hand.GetComponent<Renderer>().sharedMaterial = mats["Hand"];
                a = new Avatar { body = body.transform, hand = hand.transform };
                body.transform.position = kv.Value.Pos + Vector3.up * 0.85f;
                avatars[kv.Key] = a;
            }
            float k = 1f - Mathf.Exp(-18f * dt);
            a.body.position = Vector3.Lerp(a.body.position, kv.Value.Pos + Vector3.up * 0.85f, k);
            a.body.rotation = Quaternion.Euler(0, kv.Value.Yaw, 0);
            a.hand.position = Vector3.Lerp(a.hand.position, kv.Value.Hand, k);
            a.hand.gameObject.SetActive(kv.Value.Holding);
        }
    }

    // ---- HUD ---------------------------------------------------------------------------
    GUIStyle style, big;
    void OnGUI()
    {
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = 15, richText = true };
            style.normal.textColor = Color.white;
            big = new GUIStyle(style) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
        }
        bool inGame = isHost || isClient;
        var sb = new StringBuilder();
        sb.AppendLine("<b>SHIPFACED spike B: carrying under lag</b>");
        sb.AppendLine("status: <b>" + status + "</b>" + (usingSteam ? "  (Steam relay)" : inGame ? "  (direct)" : ""));
        if (inGame)
        {
            int rtt = Mathf.RoundToInt(echoRtt * 1000f);
            sb.AppendLine("added delay each way <b>" + simLatency + " ms</b> [ [ ] ]  set it on both windows" + (isClient ? "   measured round trip " + rtt + " ms" : ""));
            if (isClient) sb.AppendLine("my grabs are simulated by: <b>" + (grabberAuthMode ? "ME (grabber)" : "THE HOST") + "</b> [M, while empty-handed]");
            else sb.AppendLine("you are the host: your own grabs never lag. Judge the feel on the joining window.");
            sb.AppendLine("WASD, mouse, Space. LMB grab or drop, RMB throw. Esc frees the mouse. " + Mathf.RoundToInt(fpsSmooth) + " fps");
        }
        var content = new GUIContent(sb.ToString());
        Vector2 size = style.CalcSize(content);
        GUI.color = new Color(0, 0, 0, 0.45f);
        GUI.DrawTexture(new Rect(8, 8, size.x + 16, size.y + 12), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(16, 14, size.x + 8, size.y + 4), content, style);
        if (inGame) { GUI.Label(new Rect(Screen.width / 2f - 10, Screen.height / 2f - 12, 20, 24), "+", big); }

        if (usingSteam && Steamworks.SteamClient.IsValid)
        {
            string id = Steamworks.SteamClient.SteamId.Value.ToString();
            GUI.Label(new Rect(16, Screen.height - 64, 600, 24), "your Steam ID: " + id, style);
            if (GUI.Button(new Rect(16, Screen.height - 38, 160, 28), "Copy my Steam ID")) GUIUtility.systemCopyBuffer = id;
        }
        if (inGame || autoTest) return;

        float x = Screen.width / 2f - 190, y = Screen.height / 2f - 110;
        GUI.Box(new Rect(x - 16, y - 16, 412, 260), "");
        if (GUI.Button(new Rect(x, y, 380, 34), "Host (same PC or LAN)")) StartHost(false);
        joinAddress = GUI.TextField(new Rect(x, y + 44, 200, 30), joinAddress);
        if (GUI.Button(new Rect(x + 210, y + 44, 170, 30), "Join that address")) StartClient(false, joinAddress.Trim());
        GUI.Label(new Rect(x, y + 92, 380, 24), "Over Steam (two PCs, two Steam accounts, Steam running):", style);
        if (GUI.Button(new Rect(x, y + 120, 380, 34), "Host on Steam")) StartHost(true);
        steamJoinId = GUI.TextField(new Rect(x, y + 164, 200, 30), steamJoinId);
        if (GUI.Button(new Rect(x + 210, y + 164, 170, 30), "Join host's Steam ID")) StartClient(true, steamJoinId.Trim());
        GUI.Label(new Rect(x, y + 204, 380, 24), "Paste the host's Steam ID in the box above.", style);
    }

    // ---- automated two-window test (-host -autotest / -join 127.0.0.1 -autotest) ----------
    string OutDir()
    {
        string d = Path.Combine(Path.GetDirectoryName(Application.dataPath), "selftest");
        Directory.CreateDirectory(d);
        return d;
    }

    void LookAt(Vector3 world)
    {
        Vector3 d = world - (player.position + Vector3.up * 1.6f);
        yawLook = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        pitchLook = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
    }

    IEnumerator Sweep(float seconds)
    {
        float baseYaw = yawLook, t = 0f;
        errSum = 0f; errN = 0; measuring = false;
        while (t < seconds)
        {
            t += Time.deltaTime;
            if (t > 0.8f) measuring = true; // skip the pickup
            yawLook = baseYaw + 40f * Mathf.Sin(2.5f * t);
            pitchLook = -5f + 10f * Mathf.Sin(1.7f * t);
            yield return null;
        }
        measuring = false;
    }

    IEnumerator ClientAutoTest()
    {
        var r = new List<string>();
        float t0 = Time.realtimeSinceStartup;
        while (!connected && Time.realtimeSinceStartup - t0 < 20f) yield return null;
        r.Add("\"connected\": " + (connected ? "true" : "false"));
        if (connected)
        {
            yield return new WaitForSeconds(2f);
            r.Add("\"addedDelayEachWayMs\": " + simLatency);
            r.Add("\"measuredRoundTripMs\": " + Mathf.RoundToInt(echoRtt * 1000f));
            int got = 0; foreach (var p in props) if (p.hasNet) got++;
            r.Add("\"propsReceivingHostState\": " + got);

            for (int pass = 0; pass < 2; pass++)
            {
                grabberAuthMode = pass == 1;
                Vector3 pp = props[0].go.transform.position;
                cc.enabled = false; player.position = new Vector3(Mathf.Clamp(pp.x, -6f, 6f), 0.05f, Mathf.Clamp(pp.z - 1.7f, -6f, 6f)); cc.enabled = true;
                LookAt(pp);
                yield return null; yield return null;
                TryGrab();
                bool grabbed = heldIdx == 0;
                yield return Sweep(5f);
                float err = errN > 0 ? errSum / errN : -1f;
                bool stillMine = heldIdx == 0;
                Release(Vector3.zero);
                string name = pass == 0 ? "hostSimulated" : "grabberSimulated";
                r.Add("\"" + name + "GrabHeld\": " + (grabbed && stillMine ? "true" : "false"));
                r.Add("\"" + name + "MeanGapToHandM\": " + err.ToString("0.000"));
                yield return new WaitForSeconds(1.5f);
            }
            yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(OutDir(), "client_view.png"));
            yield return null; yield return null;
        }
        r.Add("\"loggedErrors\": " + errorCount);
        File.WriteAllText(Path.Combine(OutDir(), "client_result.json"), "{\n  " + string.Join(",\n  ", r) + "\n}\n");
        if (nm != null) nm.ClientManager.StopConnection();
        yield return new WaitForSeconds(0.5f);
        Application.Quit(errorCount > 0 ? 2 : 0);
    }

    IEnumerator HostAutoTest()
    {
        var r = new List<string>();
        float t0 = Time.realtimeSinceStartup;
        player.position = new Vector3(4f, 0.05f, -4f); yawLook = -40f;
        float maxDisp = 0f; bool sawGrabber = false, sawHostHeld = false;
        while (!remoteLeft && Time.realtimeSinceStartup - t0 < 60f)
        {
            maxDisp = Mathf.Max(maxDisp, Vector3.Distance(props[0].rb.position, props[0].spawn));
            if (props[0].holder != -1) { if (props[0].grabberAuth) sawGrabber = true; else sawHostHeld = true; }
            yield return null;
        }
        r.Add("\"clientJoined\": " + (remoteJoined ? "true" : "false"));
        r.Add("\"clientLeftCleanly\": " + (remoteLeft ? "true" : "false"));
        r.Add("\"sawHostSimulatedGrab\": " + (sawHostHeld ? "true" : "false"));
        r.Add("\"sawGrabberSimulatedGrab\": " + (sawGrabber ? "true" : "false"));
        r.Add("\"crateMovedOnHostM\": " + maxDisp.ToString("0.00"));
        r.Add("\"loggedErrors\": " + errorCount);
        File.WriteAllText(Path.Combine(OutDir(), "host_result.json"), "{\n  " + string.Join(",\n  ", r) + "\n}\n");
        Application.Quit(errorCount > 0 ? 2 : 0);
    }
}
