// THROWAWAY SPIKE (M0a). One question: does a boat that never moves feel like a boat?
// Ship space = the hull at the world origin, static, level, full physics.
// Ocean space = everything under `root`, which tilts, heaves, yaws and scrolls past.
// Hard-coded on purpose. Do not promote this file into the game.
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

public class SpikeA : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() { new GameObject("SpikeA").AddComponent<SpikeA>(); }

    // ---- hull geometry (ship space, metres). +Z is the bow, +X is starboard, deck top is y = 0.
    const float HB = 2.5f, HL = 7f, WALL = 0.2f, FLOOR_Y = -2.0f, DECK_UNDER = -0.2f, WATER0 = -1.0f;
    const float OX0 = -1.2f, OX1 = 1.2f, OZ0 = -2.5f, OZ1 = 1.5f; // hold opening
    static readonly Vector3 Spawn = new Vector3(1.8f, 0.05f, -5.5f);
    static readonly Vector3 LadderTop = new Vector3(-1.8f, 0.1f, -5.5f);

    // ---- sea pose
    static readonly float[] AR = { 1.5f, 5f, 10f, 16f }, AP = { 0.8f, 2.5f, 5f, 8f }, AH = { 0.05f, 0.2f, 0.45f, 0.8f };
    static readonly string[] SeaNames = { "calm", "swell", "rough", "storm" };
    int seaState = 1;
    float ampRoll, ampPitch, ampHeave;
    float heading, speed = 2.5f;
    Vector3 shipPos;
    float flood, listSide = 1f, sinkExtra;
    bool sinking;
    float joltT = 99f, joltAmp;
    float roll, pitch, heave, waterY = WATER0;
    Quaternion tiltInv = Quaternion.identity, yawQ = Quaternion.identity;
    Vector3 oceanUp = Vector3.up, slosh;
    float sloshK = 2f, horizonLock = 1f;

    // ---- scene
    Transform root, bilge, skiff, sky;
    Material oceanMat, bilgeMat;
    PhysicsMaterial slippery;
    readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

    // ---- actors
    class Floater
    {
        public Transform tr; public Rigidbody rb; public Collider col; public Vector3 local; public float phase;
        public bool flotsam, hooking; public float hookT; public Vector3 hookFrom, hookTo;
    }
    readonly List<Rigidbody> shipBodies = new List<Rigidbody>();
    readonly List<Floater> floaters = new List<Floater>();
    readonly List<GameObject> spawned = new List<GameObject>();
    readonly List<Transform> islands = new List<Transform>();
    readonly Dictionary<Rigidbody, Vector3> spawnPos = new Dictionary<Rigidbody, Vector3>();
    Transform boarderOnSkiff; float boarderRespawn;
    class Leap { public Transform tr; public Vector3 from, to; public float t; }
    readonly List<Leap> leaps = new List<Leap>();
    int overboardCount, hookedCount, boardersAboard;

    // ---- player
    Transform player; CharacterController cc; Camera cam;
    float yawLook, pitchLook = 8f, vy; Vector3 stagger, shake;
    bool swimming; Vector3 swimLocal, eyeWorld;
    Rigidbody held; Collider heldCol;
    bool showHelp = true, selfTest; int errorCount; float fpsSmooth = 60f;
    string prompt = "";

    // =====================================================================================
    void Awake()
    {
        foreach (string a in System.Environment.GetCommandLineArgs()) if (a == "-selftest") selfTest = true;
        Application.runInBackground = true;
        Application.targetFrameRate = 120;
        Application.logMessageReceived += (c, s, t) => { if (t == LogType.Exception || t == LogType.Error || t == LogType.Assert) errorCount++; };
        Time.fixedDeltaTime = 1f / 60f;

        foreach (var m in Resources.LoadAll<Material>("Mats")) mats[m.name] = m;
        oceanMat = new Material(mats["Ocean"]);
        bilgeMat = new Material(mats["Bilge"]);
        slippery = new PhysicsMaterial("slippery") { dynamicFriction = 0.12f, staticFriction = 0.15f, bounciness = 0.05f, frictionCombine = PhysicsMaterialCombine.Minimum };

        RenderSettings.skybox = null;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.68f);
        RenderSettings.fog = false;

        BuildShip();
        BuildOcean();
        BuildPlayer();
        SpawnProps();
        ampRoll = AR[seaState]; ampPitch = AP[seaState]; ampHeave = AH[seaState];
        UpdatePose(0f);

        if (selfTest) StartCoroutine(SelfTest());
        else { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
    }

    // ---- builders ----------------------------------------------------------------------
    GameObject Box(string n, Vector3 min, Vector3 max, string mat, Transform parent = null, bool collider = true)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = n;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = (min + max) * 0.5f;
        g.transform.localScale = max - min;
        g.GetComponent<Renderer>().sharedMaterial = mats[mat];
        if (!collider) Destroy(g.GetComponent<Collider>());
        return g;
    }

    void BuildShip()
    {
        var ship = new GameObject("Ship").transform;
        // deck: four slabs around the hold opening
        Box("DeckFore", new Vector3(-HB, DECK_UNDER, OZ1), new Vector3(HB, 0, HL), "Deck", ship);
        Box("DeckAft", new Vector3(-HB, DECK_UNDER, -HL), new Vector3(HB, 0, OZ0), "Deck", ship);
        Box("DeckPort", new Vector3(-HB, DECK_UNDER, OZ0), new Vector3(OX0, 0, OZ1), "Deck", ship);
        Box("DeckStbd", new Vector3(OX1, DECK_UNDER, OZ0), new Vector3(HB, 0, OZ1), "Deck", ship);
        // hull shell
        Box("HullBottom", new Vector3(-HB, FLOOR_Y - WALL, -HL), new Vector3(HB, FLOOR_Y, HL), "Hull", ship);
        Box("HullPort", new Vector3(-HB, FLOOR_Y, -HL), new Vector3(-HB + WALL, DECK_UNDER, HL), "Hull", ship);
        Box("HullStbd", new Vector3(HB - WALL, FLOOR_Y, -HL), new Vector3(HB, DECK_UNDER, HL), "Hull", ship);
        Box("HullBow", new Vector3(-HB, FLOOR_Y, HL - WALL), new Vector3(HB, DECK_UNDER, HL), "Hull", ship);
        Box("HullStern", new Vector3(-HB, FLOOR_Y, -HL), new Vector3(HB, DECK_UNDER, -HL + WALL), "Hull", ship);
        // rails, with a gap on the port side amidships
        Box("RailStbd", new Vector3(HB - 0.1f, 0, -HL), new Vector3(HB, 0.9f, HL), "Rail", ship);
        Box("RailPortAft", new Vector3(-HB, 0, -HL), new Vector3(-HB + 0.1f, 0.9f, -1f), "Rail", ship);
        Box("RailPortFore", new Vector3(-HB, 0, 1f), new Vector3(-HB + 0.1f, 0.9f, HL), "Rail", ship);
        Box("RailBow", new Vector3(-HB, 0, HL - 0.1f), new Vector3(HB, 0.9f, HL), "Rail", ship);
        Box("RailStern", new Vector3(-HB, 0, -HL), new Vector3(HB, 0.9f, -HL + 0.1f), "Rail", ship);
        // the point-of-no-return stripe (waterline at 70% flooded)
        float sy = WATER0 + 0.7f * 1.3f;
        Box("StripeP", new Vector3(-HB - 0.02f, sy - 0.05f, -HL), new Vector3(-HB, sy + 0.05f, HL), "Stripe", ship, false);
        Box("StripeS", new Vector3(HB, sy - 0.05f, -HL), new Vector3(HB + 0.02f, sy + 0.05f, HL), "Stripe", ship, false);
        Box("StripeB", new Vector3(-HB, sy - 0.05f, HL), new Vector3(HB, sy + 0.05f, HL + 0.02f), "Stripe", ship, false);
        Box("StripeA", new Vector3(-HB, sy - 0.05f, -HL - 0.02f), new Vector3(HB, sy + 0.05f, -HL), "Stripe", ship, false);
        // ramp out of the hold
        Vector3 a = new Vector3(0.6f, FLOOR_Y, -2.4f), b = new Vector3(0.6f, 0f, 1.6f);
        var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ramp.name = "Ramp";
        ramp.transform.SetParent(ship, false);
        ramp.transform.rotation = Quaternion.LookRotation(b - a);
        ramp.transform.localScale = new Vector3(1f, 0.15f, (b - a).magnitude);
        ramp.transform.position = (a + b) * 0.5f - ramp.transform.up * 0.075f;
        ramp.GetComponent<Renderer>().sharedMaterial = mats["Rail"];
        // mast, sail, wheel, ladder marker
        var mast = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        mast.name = "Mast"; mast.transform.SetParent(ship, false);
        mast.transform.position = new Vector3(0, 3f, 4.4f); mast.transform.localScale = new Vector3(0.3f, 3f, 0.3f);
        mast.GetComponent<Renderer>().sharedMaterial = mats["Hull"];
        Box("Sail", new Vector3(-1.6f, 2.6f, 4.55f), new Vector3(1.6f, 5.6f, 4.6f), "Sail", ship, false);
        Box("Wheel", new Vector3(-0.3f, 0, -6.2f), new Vector3(0.3f, 1.1f, -5.9f), "Hull", ship);
        Box("Ladder", new Vector3(-HB - 0.12f, -1.6f, -5.8f), new Vector3(-HB, 0.3f, -5.2f), "Marker", ship, false);

        // bilge water plane
        var bg = GameObject.CreatePrimitive(PrimitiveType.Plane);
        bg.name = "Bilge"; Destroy(bg.GetComponent<Collider>());
        bg.GetComponent<Renderer>().sharedMaterial = bilgeMat;
        bg.transform.localScale = new Vector3(0.62f, 1f, 1.6f);
        bilge = bg.transform;
        bilgeMat.SetVector("_In", new Vector4(HB - WALL, HL - WALL, DECK_UNDER, 0));
        bilgeMat.SetVector("_Open", new Vector4(OX0, OX1, OZ0, OZ1));
    }

    void BuildOcean()
    {
        root = new GameObject("OceanRoot").transform;

        var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
        plane.name = "Ocean"; Destroy(plane.GetComponent<Collider>());
        plane.transform.SetParent(root, false);
        plane.transform.localScale = new Vector3(600, 1, 600);
        var pr = plane.GetComponent<Renderer>();
        pr.sharedMaterial = oceanMat;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        oceanMat.SetFloat("_OceanScale", 600f);
        oceanMat.SetVector("_Clip", new Vector4(HB - 0.01f, HL - 0.01f, 0.02f, 0));

        // sky dome: an inside-out sphere that turns with the ocean, so the horizon and sky tilt together
        var dome = new GameObject("Sky");
        dome.AddComponent<MeshFilter>().sharedMesh = DoubleSidedSphere(32, 16);
        dome.transform.SetParent(root, false);
        dome.transform.localScale = Vector3.one * 5000f;
        var dr = dome.AddComponent<MeshRenderer>();
        dr.sharedMaterial = mats["Sky"];
        dr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        sky = dome.transform;

        var rng = new System.Random(7);
        for (int i = 0; i < 18; i++)
        {
            float az = (float)rng.NextDouble() * 360f, el = 8f + (float)rng.NextDouble() * 35f;
            var c = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            c.name = "Cloud"; Destroy(c.GetComponent<Collider>());
            c.transform.SetParent(root, false);
            c.transform.localPosition = Quaternion.Euler(-el, az, 0) * Vector3.forward * 2000f;
            c.transform.localScale = new Vector3(220f + (float)rng.NextDouble() * 260f, 60f, 160f + (float)rng.NextDouble() * 160f);
            var cr = c.GetComponent<Renderer>();
            cr.sharedMaterial = mats["Cloud"]; cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        var lightGo = new GameObject("Sun");
        lightGo.transform.SetParent(root, false);
        lightGo.transform.localRotation = Quaternion.Euler(48f, -35f, 0f);
        var l = lightGo.AddComponent<Light>();
        l.type = LightType.Directional; l.intensity = 1.15f; l.shadows = LightShadows.Soft; l.color = new Color(1f, 0.97f, 0.9f);
        var sun = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sun.name = "SunDisc"; Destroy(sun.GetComponent<Collider>());
        sun.transform.SetParent(root, false);
        sun.transform.localPosition = lightGo.transform.localRotation * Vector3.back * 2100f;
        sun.transform.localScale = Vector3.one * 160f;
        sun.GetComponent<Renderer>().sharedMaterial = mats["Sun"];

        // islands drift past
        for (int i = 0; i < 7; i++)
        {
            var isl = new GameObject("Island").transform;
            isl.SetParent(root, false);
            float r = 14f + (float)rng.NextDouble() * 22f;
            var sand = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(sand.GetComponent<Collider>());
            sand.transform.SetParent(isl, false); sand.transform.localScale = new Vector3(r * 2.2f, 3f, r * 2.2f);
            sand.GetComponent<Renderer>().sharedMaterial = mats["Sand"];
            var hill = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(hill.GetComponent<Collider>());
            hill.transform.SetParent(isl, false); hill.transform.localScale = new Vector3(r * 1.5f, r * 0.9f, r * 1.5f);
            hill.GetComponent<Renderer>().sharedMaterial = mats["Island"];
            isl.localPosition = new Vector3(((float)rng.NextDouble() - 0.5f) * 500f, 0, 60f + (float)rng.NextDouble() * 380f);
            if (Mathf.Abs(isl.localPosition.x) < 45f) isl.localPosition += Vector3.right * 90f;
            islands.Add(isl);
        }

        // flotsam ahead: floating loot you can hook aboard
        for (int i = 0; i < 6; i++)
        {
            var g = Box("Flotsam", Vector3.one * -0.3f, Vector3.one * 0.3f, "Loot");
            var f = MakeFloater(AddBody(g, 10f, false), true);
            f.local = new Vector3(Random.Range(-14f, 14f), 0, 20f + i * 18f);
        }

        // a skiff holding station to port, with a boarder on it
        skiff = new GameObject("Skiff").transform;
        skiff.SetParent(root, false);
        Box("SkiffHull", new Vector3(-0.8f, -0.3f, -1.8f), new Vector3(0.8f, 0.25f, 1.8f), "Skiff", skiff, false);
        Box("SkiffBow", new Vector3(-0.5f, -0.3f, 1.8f), new Vector3(0.5f, 0.25f, 2.4f), "Skiff", skiff, false);
        NewBoarderOnSkiff();
    }

    // Built by hand so it does not depend on reading a built-in mesh in a player build.
    static Mesh DoubleSidedSphere(int lon, int lat)
    {
        var v = new List<Vector3>(); var tr = new List<int>();
        for (int y = 0; y <= lat; y++)
        {
            float th = Mathf.PI * y / lat;
            for (int x = 0; x <= lon; x++)
            {
                float ph = 2f * Mathf.PI * x / lon;
                v.Add(new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph)) * 0.5f);
            }
        }
        for (int y = 0; y < lat; y++)
            for (int x = 0; x < lon; x++)
            {
                int a = y * (lon + 1) + x, b = a + 1, c = a + lon + 1, d = c + 1;
                tr.AddRange(new[] { a, b, c, b, d, c, a, c, b, b, c, d });
            }
        var m = new Mesh();
        m.SetVertices(v); m.SetTriangles(tr, 0);
        m.bounds = new Bounds(Vector3.zero, Vector3.one);
        return m;
    }

    void BuildPlayer()
    {
        var p = new GameObject("Player");
        p.transform.position = Spawn;
        cc = p.AddComponent<CharacterController>();
        cc.height = 1.7f; cc.radius = 0.3f; cc.center = new Vector3(0, 0.85f, 0); cc.stepOffset = 0.3f; cc.slopeLimit = 50f;
        p.AddComponent<Pusher>();
        player = p.transform;
        var cg = new GameObject("Camera");
        cam = cg.AddComponent<Camera>();
        cam.fieldOfView = 75f; cam.nearClipPlane = 0.08f; cam.farClipPlane = 6000f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.5f, 0.74f, 0.95f);
        cg.AddComponent<AudioListener>();
    }

    Rigidbody AddBody(GameObject g, float mass, bool aboard)
    {
        var rb = g.AddComponent<Rigidbody>();
        rb.mass = mass; rb.linearDamping = 0.05f; rb.angularDamping = 0.6f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        foreach (var c in g.GetComponents<Collider>()) c.sharedMaterial = slippery;
        spawned.Add(g);
        if (aboard) { shipBodies.Add(rb); spawnPos[rb] = g.transform.position; }
        return rb;
    }

    void SpawnProps()
    {
        Vector3[] crates = { new Vector3(-1.4f, 0.35f, 3f), new Vector3(0.2f, 0.35f, 2.6f), new Vector3(1.5f, 0.35f, 3.4f),
                             new Vector3(-0.8f, 0.35f, 5.6f), new Vector3(1.2f, 0.35f, 5.8f), new Vector3(-1.7f, 0.35f, -4f) };
        foreach (var p in crates)
        {
            var g = Box("Crate", Vector3.one * -0.3f, Vector3.one * 0.3f, "Crate");
            g.transform.position = p;
            AddBody(g, 12f, true);
        }
        Vector3[] barrels = { new Vector3(-1.9f, 0.45f, 0.4f), new Vector3(1.9f, 0.45f, -0.6f), new Vector3(0f, 0.45f, -4.2f),
                              new Vector3(-0.6f, FLOOR_Y + 0.45f, -0.5f), new Vector3(-1.6f, FLOOR_Y + 0.45f, 4f) };
        foreach (var p in barrels)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            g.name = "Barrel";
            DestroyImmediate(g.GetComponent<Collider>());
            g.AddComponent<BoxCollider>().size = new Vector3(0.9f, 2f, 0.9f); // stands and slides instead of rolling
            g.transform.localScale = new Vector3(0.55f, 0.42f, 0.55f);
            g.transform.position = p;
            g.GetComponent<Renderer>().sharedMaterial = mats["Barrel"];
            AddBody(g, 18f, true);
        }
    }

    void NewBoarderOnSkiff()
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        g.name = "Boarder";
        g.transform.SetParent(skiff, false);
        g.transform.localScale = new Vector3(0.6f, 0.55f, 0.6f);
        g.transform.localPosition = new Vector3(0, 0.8f, 0);
        g.GetComponent<Renderer>().sharedMaterial = mats["Boarder"];
        g.GetComponent<Collider>().enabled = false;
        boarderOnSkiff = g.transform;
        spawned.Add(g);
    }

    // ---- sea pose ----------------------------------------------------------------------
    void UpdatePose(float dt)
    {
        float t = Time.time;
        ampRoll = Mathf.MoveTowards(ampRoll, AR[seaState], dt * 4f);
        ampPitch = Mathf.MoveTowards(ampPitch, AP[seaState], dt * 2f);
        ampHeave = Mathf.MoveTowards(ampHeave, AH[seaState], dt * 0.25f);

        if (flood >= 0.7f) sinking = true;
        if (sinking)
        {
            flood = Mathf.MoveTowards(flood, 1f, dt * 0.04f);
            if (flood >= 1f) sinkExtra = Mathf.Min(sinkExtra + dt * 0.12f, 6f);
        }

        float jr = 0f;
        if (joltT < 3f) { joltT += dt; jr = joltAmp * Mathf.Exp(-3f * joltT) * Mathf.Sin(12f * joltT); }
        shake = joltT < 0.5f ? Random.insideUnitSphere * 0.06f * (1f - joltT * 2f) : Vector3.zero;

        roll = ampRoll * (0.6f * Mathf.Sin(0.9f * t) + 0.4f * Mathf.Sin(1.7f * t + 1.3f)) + flood * listSide * 8f + jr;
        pitch = ampPitch * (0.6f * Mathf.Sin(0.7f * t + 0.5f) + 0.4f * Mathf.Sin(1.3f * t + 2.1f)) + flood * 2f;
        heave = ampHeave * Mathf.Sin(0.8f * t + 0.9f);
        waterY = WATER0 + flood * 1.3f + sinkExtra - heave;

        tiltInv = Quaternion.Inverse(Quaternion.Euler(pitch, 0f, roll));
        yawQ = Quaternion.Euler(0f, heading, 0f);
        shipPos += yawQ * Vector3.forward * speed * dt;
        oceanUp = tiltInv * Vector3.up;
        Vector3 od = tiltInv * Vector3.down;
        slosh = new Vector3(od.x, 0f, od.z) * 9.81f * sloshK;

        root.SetPositionAndRotation(new Vector3(0f, waterY, 0f), tiltInv * Quaternion.Inverse(yawQ));
        oceanMat.SetVector("_ShipPos", new Vector4(shipPos.x, 0, shipPos.z, 0));

        float by = FLOOR_Y + flood * 2.0f;
        bilge.gameObject.SetActive(flood > 0.01f);
        bilge.SetPositionAndRotation(new Vector3(0f, by, 0f), tiltInv);
    }

    float WaterAt(float x, float z) { return waterY - (oceanUp.x * x + oceanUp.z * z) / oceanUp.y; }
    float BilgeAt(float x, float z) { return FLOOR_Y + flood * 2.0f - (oceanUp.x * x + oceanUp.z * z) / oceanUp.y; }
    static bool InFootprint(Vector3 p, float pad) { return Mathf.Abs(p.x) < HB + pad && Mathf.Abs(p.z) < HL + pad; }
    static bool InOpening(Vector3 p) { return p.x > OX0 && p.x < OX1 && p.z > OZ0 && p.z < OZ1; }

    // A body is "in the sea" when it is under the surface and either outside the hull or on a deck that is awash.
    bool InSea(Vector3 p, float depth)
    {
        float w = WaterAt(p.x, p.z);
        if (p.y > w - depth) return false;
        if (!InFootprint(p, 0.05f)) return true;
        return w > 0.05f && p.y > DECK_UNDER;
    }

    // ---- physics -----------------------------------------------------------------------
    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        for (int i = shipBodies.Count - 1; i >= 0; i--)
        {
            var rb = shipBodies[i];
            if (!rb) { shipBodies.RemoveAt(i); continue; }
            Vector3 p = rb.position;
            if (InSea(p, 0.05f)) { ToFloater(rb); continue; }
            if (rb.IsSleeping()) rb.WakeUp();
            rb.AddForce(slosh, ForceMode.Acceleration);
            // bilge: things below the inside water plane float
            if (flood > 0.02f && InFootprint(p, -WALL) && (p.y < DECK_UNDER || InOpening(p)))
            {
                float depth = BilgeAt(p.x, p.z) - p.y;
                if (depth > -0.25f)
                {
                    float sub = Mathf.Clamp01((depth + 0.25f) / 0.5f);
                    rb.AddForce(Vector3.up * 9.81f * 1.5f * sub, ForceMode.Acceleration);
                    rb.linearVelocity *= 1f - 1.5f * sub * dt;
                }
            }
        }
        if (held)
        {
            Vector3 target = cam.transform.position + cam.transform.forward * 1.9f;
            held.linearVelocity = Vector3.ClampMagnitude((target - held.position) * 14f, 12f);
            held.angularVelocity *= 0.8f;
        }
    }

    Floater MakeFloater(Rigidbody rb, bool flotsam)
    {
        var f = new Floater { tr = rb.transform, rb = rb, col = rb.GetComponent<Collider>(), flotsam = flotsam, phase = Random.value * 6f };
        if (!rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        rb.isKinematic = true;
        if (f.col) f.col.enabled = false;
        f.tr.SetParent(root, true);
        f.local = f.tr.localPosition; f.local.y = 0f;
        floaters.Add(f);
        return f;
    }

    void ToFloater(Rigidbody rb)
    {
        shipBodies.Remove(rb);
        if (held == rb) Release();
        if (rb.GetComponent<Wander>()) boardersAboard = Mathf.Max(0, boardersAboard - 1);
        MakeFloater(rb, false);
        overboardCount++;
    }

    void StartHook(Floater f)
    {
        f.hooking = true; f.hookT = 0f;
        f.tr.SetParent(null, true);
        f.hookFrom = f.tr.position;
        Vector3 to = player.position + Quaternion.Euler(0, yawLook, 0) * Vector3.forward * 1.2f;
        f.hookTo = new Vector3(Mathf.Clamp(to.x, -1.9f, 1.9f), 1.0f, Mathf.Clamp(to.z, -6.2f, 6.2f));
    }

    void UpdateFloaters(float dt)
    {
        float t = Time.time;
        Vector3 drift = yawQ * Vector3.forward * speed * dt;
        for (int i = floaters.Count - 1; i >= 0; i--)
        {
            var f = floaters[i];
            if (!f.tr) { floaters.RemoveAt(i); continue; }
            if (f.hooking)
            {
                f.hookT += dt / 0.9f;
                float u = Mathf.Clamp01(f.hookT);
                f.tr.position = Vector3.Lerp(f.hookFrom, f.hookTo, u) + Vector3.up * 2.2f * 4f * u * (1f - u);
                if (u >= 1f)
                {
                    floaters.RemoveAt(i);
                    if (f.col) f.col.enabled = true;
                    f.rb.isKinematic = false;
                    shipBodies.Add(f.rb);
                    if (f.rb.GetComponent<Wander>()) boardersAboard++;
                    hookedCount++;
                }
                continue;
            }
            f.local -= drift;
            // keep floating things from passing through the hull
            if (waterY < 0.3f)
            {
                Vector3 w = root.TransformPoint(f.local);
                if (InFootprint(w, 0.5f))
                {
                    w.x = (w.x >= 0f ? 1f : -1f) * (HB + 0.5f);
                    f.local = root.InverseTransformPoint(w);
                }
            }
            if (f.flotsam && Vector3.Dot(f.local, yawQ * Vector3.forward) < -70f)
                f.local = yawQ * new Vector3(Random.Range(-14f, 14f), 0f, Random.Range(70f, 130f));
            f.local.y = -0.12f + 0.1f * Mathf.Sin(t * 1.7f + f.phase);
            f.tr.localPosition = f.local;
            f.tr.localRotation = Quaternion.Slerp(f.tr.localRotation,
                Quaternion.Euler(8f * Mathf.Sin(t * 1.3f + f.phase), f.phase * 40f, 8f * Mathf.Sin(t * 1.1f + f.phase * 2f)), dt * 2f);
        }
    }

    void UpdateOceanActors(float dt)
    {
        float t = Time.time;
        Vector3 drift = yawQ * Vector3.forward * speed * dt;
        foreach (var isl in islands)
        {
            Vector3 l = isl.localPosition - drift; l.y = 0f;
            if (Vector3.Dot(l, yawQ * Vector3.forward) < -420f || l.magnitude > 560f)
                l = yawQ * new Vector3((Random.value < 0.5f ? -1f : 1f) * Random.Range(60f, 260f), 0f, Random.Range(380f, 480f));
            isl.localPosition = l;
        }
        skiff.localPosition = yawQ * new Vector3(-7.5f, 0f, -1f) + Vector3.up * (0.1f + 0.1f * Mathf.Sin(t * 1.5f));
        skiff.localRotation = yawQ * Quaternion.Euler(3f * Mathf.Sin(t * 1.3f), 0f, 5f * Mathf.Sin(t * 1.1f + 1f));

        if (!boarderOnSkiff && boarderRespawn > 0f) { boarderRespawn -= dt; if (boarderRespawn <= 0f) NewBoarderOnSkiff(); }
        for (int i = leaps.Count - 1; i >= 0; i--)
        {
            var lp = leaps[i];
            if (!lp.tr) { leaps.RemoveAt(i); continue; }
            lp.t += dt / 1.1f;
            float u = Mathf.Clamp01(lp.t);
            lp.tr.position = Vector3.Lerp(lp.from, lp.to, u) + Vector3.up * 2.4f * 4f * u * (1f - u);
            lp.tr.rotation = Quaternion.Slerp(lp.tr.rotation, Quaternion.identity, dt * 6f);
            if (u >= 1f)
            {
                leaps.RemoveAt(i);
                lp.tr.GetComponent<Collider>().enabled = true;
                var rb = AddBody(lp.tr.gameObject, 30f, true);
                rb.freezeRotation = true;
                lp.tr.gameObject.AddComponent<Wander>();
                boardersAboard++;
            }
        }
    }

    void LaunchBoarder()
    {
        if (!boarderOnSkiff) return;
        var tr = boarderOnSkiff; boarderOnSkiff = null; boarderRespawn = 3f;
        tr.SetParent(null, true);
        leaps.Add(new Leap { tr = tr, from = tr.position, to = new Vector3(-1.6f, 0.6f, Random.Range(-0.6f, 0.6f)) });
    }

    // ---- player ------------------------------------------------------------------------
    void Update()
    {
        float dt = Time.deltaTime;
        fpsSmooth = Mathf.Lerp(fpsSmooth, 1f / Mathf.Max(dt, 0.0001f), 0.05f);
        if (!selfTest) HandleKeys(dt);
        UpdatePose(dt);
        UpdateFloaters(dt);
        UpdateOceanActors(dt);
        prompt = "";
        if (swimming) UpdateSwim(dt); else UpdateWalk(dt);
    }

    void HandleKeys(float dt)
    {
        if (Input.GetKeyDown(KeyCode.Escape)) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; return; }
        if (Input.GetKeyDown(KeyCode.F1)) showHelp = !showHelp;
        if (Input.GetKeyDown(KeyCode.Alpha1)) seaState = 0;
        if (Input.GetKeyDown(KeyCode.Alpha2)) seaState = 1;
        if (Input.GetKeyDown(KeyCode.Alpha3)) seaState = 2;
        if (Input.GetKeyDown(KeyCode.Alpha4)) seaState = 3;
        if (Input.GetKeyDown(KeyCode.LeftBracket)) horizonLock = Mathf.Clamp01(horizonLock - 0.25f);
        if (Input.GetKeyDown(KeyCode.RightBracket)) horizonLock = Mathf.Clamp01(horizonLock + 0.25f);
        if (Input.GetKeyDown(KeyCode.Minus)) sloshK = Mathf.Max(0f, sloshK - 0.5f);
        if (Input.GetKeyDown(KeyCode.Equals)) sloshK = Mathf.Min(6f, sloshK + 0.5f);
        if (Input.GetKey(KeyCode.T)) speed = Mathf.Min(8f, speed + 2f * dt);
        if (Input.GetKey(KeyCode.G)) speed = Mathf.Max(0f, speed - 2f * dt);
        if (Input.GetKey(KeyCode.Z)) heading -= 14f * dt;
        if (Input.GetKey(KeyCode.C)) heading += 14f * dt;
        if (Input.GetKey(KeyCode.F)) flood = Mathf.Min(1f, flood + 0.15f * dt);
        if (Input.GetKey(KeyCode.V) && !sinking) flood = Mathf.Max(0f, flood - 0.15f * dt);
        if (Input.GetKeyDown(KeyCode.L)) listSide = -listSide;
        if (Input.GetKeyDown(KeyCode.J)) Jolt();
        if (Input.GetKeyDown(KeyCode.B)) LaunchBoarder();
        if (Input.GetKeyDown(KeyCode.R)) ResetPlayer();
        if (Input.GetKeyDown(KeyCode.P)) ResetAll();

        if (Cursor.lockState == CursorLockMode.Locked)
        {
            yawLook += Input.GetAxisRaw("Mouse X") * 2.2f;
            pitchLook = Mathf.Clamp(pitchLook - Input.GetAxisRaw("Mouse Y") * 2.2f, -85f, 85f);
        }
        if (!swimming)
        {
            if (Input.GetMouseButtonDown(0)) { if (held) Release(); else TryGrab(); }
            if (Input.GetMouseButtonDown(1) && held)
            {
                var rb = held; Release();
                rb.linearVelocity = cam.transform.forward * 10f + Vector3.up * 2f;
            }
        }
    }

    void Jolt()
    {
        joltT = 0f; joltAmp = 9f * (Random.value < 0.5f ? -1f : 1f);
        Vector3 d = new Vector3(Mathf.Sign(joltAmp), 0f, Random.Range(-0.4f, 0.4f)).normalized;
        foreach (var rb in shipBodies) if (rb) rb.AddForce(d * 3.5f + Vector3.up * 1.2f, ForceMode.VelocityChange);
        stagger += d * 3f;
    }

    Vector3 MoveInput()
    {
        if (selfTest) return Vector3.zero;
        return Vector3.ClampMagnitude(new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical")), 1f);
    }

    void UpdateWalk(float dt)
    {
        Vector3 input = MoveInput();
        bool run = !selfTest && Input.GetKey(KeyCode.LeftShift);
        Vector3 move = Quaternion.Euler(0f, yawLook, 0f) * input * (run ? 6.5f : 4f);
        bool grounded = cc.isGrounded;
        if (grounded) { vy = -1f; if (!selfTest && Input.GetKeyDown(KeyCode.Space)) vy = 5.2f; }
        vy -= 14f * dt;
        // the deck never tilts, so the stagger is pushed in by hand
        stagger += slosh * (grounded ? 0.6f : 0.9f) * dt;
        stagger *= Mathf.Exp(-(grounded ? 4f : 0.5f) * dt);
        if (cc.enabled) cc.Move((move + stagger + Vector3.up * vy) * dt);

        Vector3 p = player.position;
        if (InSea(p + Vector3.up * 0.9f, 0f)) { EnterSwim(); return; }
        if (p.y < FLOOR_Y - 6f) ResetPlayer();

        if (!held)
        {
            var f = AimedFloater();
            if (f != null)
            {
                prompt = "E: hook it aboard";
                if (!selfTest && Input.GetKeyDown(KeyCode.E)) StartHook(f);
            }
        }
    }

    Floater AimedFloater()
    {
        Floater best = null; float bestAng = 9f;
        foreach (var f in floaters)
        {
            if (f.hooking || !f.tr) continue;
            Vector3 v = f.tr.position - cam.transform.position;
            if (v.magnitude > 16f) continue;
            float ang = Vector3.Angle(cam.transform.forward, v);
            if (ang < bestAng) { bestAng = ang; best = f; }
        }
        return best;
    }

    void EnterSwim()
    {
        Release();
        swimming = true; cc.enabled = false; stagger = Vector3.zero; vy = 0f;
        swimLocal = root.InverseTransformPoint(player.position); swimLocal.y = 0f;
    }

    void ExitSwim(Vector3 deckPos)
    {
        swimming = false;
        cc.enabled = false; player.position = deckPos; cc.enabled = true;
        vy = 0f; stagger = Vector3.zero;
    }

    void UpdateSwim(float dt)
    {
        Vector3 input = MoveInput();
        Vector3 dirU = Quaternion.Euler(0f, yawLook, 0f) * input;
        Vector3 dirL = Quaternion.Inverse(root.rotation) * dirU; dirL.y = 0f;
        if (dirL.sqrMagnitude > 0.001f) swimLocal += dirL.normalized * input.magnitude * 2.2f * dt;
        swimLocal -= yawQ * Vector3.forward * speed * dt; // the boat keeps sailing, the swimmer does not
        bool afloat = waterY < 0.3f;
        if (afloat)
        {
            Vector3 w = root.TransformPoint(swimLocal);
            if (InFootprint(w, 0.35f))
            {
                float px = HB + 0.35f - Mathf.Abs(w.x), pz = HL + 0.35f - Mathf.Abs(w.z);
                if (px < pz) w.x = (w.x >= 0f ? 1f : -1f) * (HB + 0.35f); else w.z = (w.z >= 0f ? 1f : -1f) * (HL + 0.35f);
                swimLocal = root.InverseTransformPoint(w);
            }
        }
        swimLocal.y = 0f;
        eyeWorld = root.TransformPoint(swimLocal + Vector3.up * (0.28f + 0.06f * Mathf.Sin(Time.time * 2.1f)));
        player.position = eyeWorld - oceanUp * 1.6f;

        if (afloat)
        {
            Vector3 ladder = new Vector3(-HB - 0.4f, WaterAt(-HB - 0.4f, -5.5f), -5.5f);
            if (Vector3.Distance(eyeWorld, ladder) < 2.6f)
            {
                prompt = "E: climb the ladder";
                if (!selfTest && Input.GetKeyDown(KeyCode.E)) ExitSwim(LadderTop);
            }
            else if (swimLocal.magnitude > 60f) prompt = "the boat is leaving without you (R to reset)";
        }
        else prompt = "she's gone (P to reset everything)";
    }

    void TryGrab()
    {
        if (Physics.Raycast(cam.transform.position, cam.transform.forward, out RaycastHit hit, 3.2f))
        {
            var rb = hit.rigidbody;
            if (rb && !rb.isKinematic && shipBodies.Contains(rb))
            {
                held = rb; heldCol = hit.collider;
                Physics.IgnoreCollision(heldCol, cc, true);
            }
        }
    }

    void Release()
    {
        if (held && heldCol) Physics.IgnoreCollision(heldCol, cc, false);
        held = null; heldCol = null;
    }

    void ResetPlayer() { Release(); ExitSwim(Spawn); }

    void ResetAll()
    {
        Release();
        foreach (var g in spawned) if (g) Destroy(g);
        spawned.Clear(); shipBodies.Clear(); spawnPos.Clear(); leaps.Clear();
        floaters.RemoveAll(f => !f.flotsam);
        flood = 0f; sinking = false; sinkExtra = 0f; overboardCount = 0; hookedCount = 0; boardersAboard = 0;
        boarderOnSkiff = null; boarderRespawn = 0.2f;
        SpawnProps();
        ExitSwim(Spawn);
        // flotsam was in `spawned`; rebuild it
        floaters.Clear();
        for (int i = 0; i < 6; i++)
        {
            var g = Box("Flotsam", Vector3.one * -0.3f, Vector3.one * 0.3f, "Loot");
            var f = MakeFloater(AddBody(g, 10f, false), true);
            f.local = yawQ * new Vector3(Random.Range(-14f, 14f), 0, 20f + i * 18f);
        }
    }

    void LateUpdate()
    {
        float h = swimming ? 1f : horizonLock;
        Quaternion rig = Quaternion.Slerp(Quaternion.identity, tiltInv, h);
        cam.transform.rotation = rig * Quaternion.Euler(pitchLook, yawLook, 0f);
        cam.transform.position = swimming ? eyeWorld : player.position + Vector3.up * 1.6f + shake;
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
        var sb = new StringBuilder();
        sb.AppendLine("<b>SHIPFACED spike A: the boat never moves</b>");
        sb.AppendLine("sea <b>" + SeaNames[seaState] + "</b> [1-4]   roll " + roll.ToString("+0.0;-0.0") + "  pitch " + pitch.ToString("+0.0;-0.0") + "  heave " + heave.ToString("+0.00;-0.00") + " m");
        sb.AppendLine("horizon lock <b>" + Mathf.RoundToInt(horizonLock * 100f) + "%</b> [ [ ] ]   slosh x<b>" + sloshK.ToString("0.0") + "</b> [- =]");
        sb.AppendLine("speed " + speed.ToString("0.0") + " m/s [T/G]   heading " + Mathf.Repeat(heading, 360f).ToString("0") + " [Z/C]");
        sb.AppendLine("flood <b>" + Mathf.RoundToInt(flood * 100f) + "%</b> [F/V]  list side [L]" + (sinking ? "   <color=red><b>PAST THE LINE - SINKING</b></color>" : ""));
        sb.AppendLine("aboard " + shipBodies.Count + "   overboard " + overboardCount + "   hooked back " + hookedCount + "   boarders " + boardersAboard);
        sb.AppendLine("you are <b>" + (swimming ? "IN THE WATER" : "ON DECK") + "</b>   " + Mathf.RoundToInt(fpsSmooth) + " fps");
        if (showHelp)
        {
            sb.AppendLine();
            sb.AppendLine("WASD move, mouse look, Space jump, Shift run");
            sb.AppendLine("LMB grab or drop, RMB throw, E hook floating loot / climb ladder");
            sb.AppendLine("B boarder jumps from the skiff, J reef hit");
            sb.AppendLine("R reset me, P reset everything, Esc free the mouse, F1 hide this");
        }
        var content = new GUIContent(sb.ToString());
        Vector2 size = style.CalcSize(content);
        GUI.color = new Color(0, 0, 0, 0.45f);
        GUI.DrawTexture(new Rect(8, 8, size.x + 16, size.y + 12), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(16, 14, size.x + 8, size.y + 4), content, style);
        GUI.Label(new Rect(Screen.width / 2f - 10, Screen.height / 2f - 12, 20, 24), "+", big);
        if (prompt.Length > 0) GUI.Label(new Rect(0, Screen.height * 0.62f, Screen.width, 32), prompt, big);
    }

    // ---- automated smoke test (run the build with -selftest) ----------------------------
    string shotDir;
    void SetView(Vector3 pos, float yaw, float pitchDeg)
    {
        if (swimming) ExitSwim(pos); else { cc.enabled = false; player.position = pos; cc.enabled = true; }
        vy = 0f; stagger = Vector3.zero; yawLook = yaw; pitchLook = pitchDeg;
    }

    IEnumerator Shot(string n)
    {
        yield return null;
        ScreenCapture.CaptureScreenshot(Path.Combine(shotDir, n + ".png"));
        yield return null; yield return null;
    }

    IEnumerator SelfTest()
    {
        shotDir = Path.Combine(Path.GetDirectoryName(Application.dataPath), "selftest");
        Directory.CreateDirectory(shotDir);
        var r = new List<string>();
        float t0 = Time.realtimeSinceStartup; int f0 = Time.frameCount;

        seaState = 2;
        yield return new WaitForSeconds(7f);
        int moved = 0; float maxDisp = 0f;
        foreach (var kv in spawnPos)
        {
            if (!kv.Key) continue;
            float d = Vector3.Distance(kv.Key.position, kv.Value);
            maxDisp = Mathf.Max(maxDisp, d); if (d > 0.3f) moved++;
        }
        r.Add("\"propsAboardAtStart\": " + spawnPos.Count);
        r.Add("\"propsMovedBySlosh\": " + moved);
        r.Add("\"maxPropDisplacementM\": " + maxDisp.ToString("0.00"));
        r.Add("\"playerStaggerDriftM\": " + Vector3.Distance(player.position, Spawn).ToString("0.00"));

        SetView(Spawn, -8f, 10f); horizonLock = 1f;
        yield return Shot("01_deck_horizon_lock_100");
        horizonLock = 0f;
        yield return Shot("02_deck_horizon_lock_0");
        horizonLock = 1f;

        flood = 0.5f;
        SetView(new Vector3(-1.9f, 0.05f, 3.2f), 165f, 38f);
        yield return new WaitForSeconds(2.5f);
        yield return Shot("03_hold_half_flooded");
        flood = 0f;

        SetView(new Vector3(1.9f, 0.05f, -0.5f), -90f, 6f);
        yield return new WaitForSeconds(0.5f);
        yield return Shot("04_skiff_alongside");
        LaunchBoarder();
        yield return new WaitForSeconds(2.6f);
        r.Add("\"boarderLandedAboard\": " + (boardersAboard > 0 ? "true" : "false"));
        yield return Shot("05_boarder_aboard");

        Rigidbody test = null;
        foreach (var rb in shipBodies) if (rb && rb.name == "Crate") { test = rb; break; }
        bool floated = false, hooked = false;
        if (test)
        {
            test.position = new Vector3(-4.5f, 1f, 0.5f); test.linearVelocity = Vector3.zero;
            yield return new WaitForSeconds(2.5f);
            Floater tf = floaters.Find(f => f.rb == test);
            floated = tf != null;
            if (tf != null)
            {
                Vector3 l0 = tf.local;
                yield return new WaitForSeconds(1f);
                r.Add("\"floaterDriftAftMPerS\": " + Vector3.Dot(l0 - tf.local, yawQ * Vector3.forward).ToString("0.00"));
                StartHook(tf);
                yield return new WaitForSeconds(2f);
                // it may land on deck or drop through the hold opening; either way it is back inside the hull
                hooked = shipBodies.Contains(test) && InFootprint(test.position, 0f) && test.position.y > FLOOR_Y - 0.5f;
            }
        }
        r.Add("\"propOverboardBecameFloater\": " + (floated ? "true" : "false"));
        r.Add("\"floaterHookedBackAboard\": " + (hooked ? "true" : "false"));

        cc.enabled = false; player.position = new Vector3(-5f, 0.6f, 0f); cc.enabled = true; vy = 0f;
        yield return new WaitForSeconds(2.5f);
        bool swam = swimming; Vector3 s0 = swimLocal;
        yield return new WaitForSeconds(2f);
        r.Add("\"playerOverboardBecameSwimmer\": " + (swam ? "true" : "false"));
        r.Add("\"swimmerLeftBehindM\": " + Vector3.Dot(s0 - swimLocal, yawQ * Vector3.forward).ToString("0.00"));
        yawLook = 60f; pitchLook = -8f;
        yield return Shot("06_swimmer_looking_at_boat");
        ExitSwim(LadderTop);
        yield return new WaitForSeconds(0.6f);
        r.Add("\"swimmerBackOnDeck\": " + (!swimming && cc.isGrounded ? "true" : "false"));

        SetView(Spawn, -8f, 10f);
        flood = 0.72f;
        yield return new WaitForSeconds(5f);
        r.Add("\"sinkingTriggeredPastLine\": " + (sinking ? "true" : "false"));
        yield return Shot("07_listing_past_the_line");

        float secs = Time.realtimeSinceStartup - t0;
        r.Add("\"avgFps\": " + ((Time.frameCount - f0) / secs).ToString("0"));
        r.Add("\"loggedErrors\": " + errorCount);
        File.WriteAllText(Path.Combine(shotDir, "result.json"), "{\n  " + string.Join(",\n  ", r) + "\n}\n");
        Application.Quit(errorCount > 0 ? 2 : 0);
    }
}

// Lets the walking player shove loose props.
public class Pusher : MonoBehaviour
{
    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        var rb = hit.collider.attachedRigidbody;
        if (rb == null || rb.isKinematic || hit.moveDirection.y < -0.3f) return;
        rb.AddForce(new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z) * 25f, ForceMode.Acceleration);
    }
}

// A boarder that has landed: wanders the deck as an ordinary ship-space body.
public class Wander : MonoBehaviour
{
    Rigidbody rb; Vector3 dir; float t;
    void Start() { rb = GetComponent<Rigidbody>(); }
    void FixedUpdate()
    {
        if (rb == null || rb.isKinematic) return;
        t -= Time.fixedDeltaTime;
        Vector3 p = rb.position;
        if (t <= 0f) { t = Random.Range(1.5f, 3f); dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward; }
        if (Mathf.Abs(p.x) > 1.7f || Mathf.Abs(p.z) > 6f) dir = new Vector3(-p.x, 0f, -p.z).normalized;
        Vector3 v = rb.linearVelocity, want = dir * 1.6f;
        rb.AddForce(new Vector3(want.x - v.x, 0f, want.z - v.z) * 5f, ForceMode.Acceleration);
    }
}
