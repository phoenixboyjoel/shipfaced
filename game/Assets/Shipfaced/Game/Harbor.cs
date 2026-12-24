using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // Where the voyage ends, in every window, for a person playing (Pressure.On): over the sprint a harbor town grows off the bow,
    // the sea runs by faster, and the boat comes in without stopping. It rams the pier: planks fly, everybody aboard is thrown at
    // the shore, and the camera watches it from outside until the payout. Worked out here from the synced clock, so nothing is sent.
    // The town is harbor_town (tools/harbor_town.py, from KayKit's CC0 pack); the quay and the pier are built here.
    [DefaultExecutionOrder(98)]   // after Tumble, whose view it replaces; before the camera
    public sealed class Harbor : MonoBehaviour
    {
        const float PierM = 14f, PierHalfM = 1.7f, PierUpM = 1.1f, QuayUpM = 1.5f, BiteM = 0.4f;   // BiteM: how far the bow ends up inside it
        const float FarM = 240f, LastMetresShare = 0.38f;                            // of FarM, covered at an even speed
        const float RiseM = 52f, RiseShare = 0.3f, RushTimes = 3.2f;
        const float ThrowAhead = 7.5f, ThrowUp = 6.6f, CrashShake = 1f, CrashShakeSeconds = 1f;
        const int Splinters = 60;
        const float SplinterSeconds = 2.6f, Gravity = 9.8f;
        // Close in on the bow for the crash and whoever is flying off it; then back and up until the town is in the picture.
        static readonly Vector3 CloseFrom = new Vector3(-6.6f, 3.4f, 3.4f), CloseAt = new Vector3(0.6f, 2.9f, 8.2f);
        static readonly Vector3 WatchFrom = new Vector3(-10.5f, 7.4f, -5.5f), WatchAt = new Vector3(0.8f, 2.6f, 8.0f);
        const float CloseSeconds = 1.7f, BackSeconds = 1.6f;

        public static Harbor Instance { get; private set; }
        // How many times faster than cruising the sea runs by: 1 but in the sprint.
        public static float Rush { get; private set; } = 1f;

        internal NetSession Session;
        internal RunFlow Run;
        internal OceanRig Ocean;
        internal CameraRig Rig;
        internal PlayerController Player;

        public bool InSight { get; private set; }
        // Where the quay's edge is off the bow, in ocean space.
        public float QuayZ { get; private set; }
        // How far under the horizon it still is.
        public float DownM { get; private set; }
        public bool Watching { get; private set; }      // the camera is on the crash
        public int Crashes { get; private set; }

        Transform root;
        Collider planks;
        float watchSince;
        bool subscribed;

        sealed class Splinter { public Transform T; public Vector3 V, Spin; public float Born; }
        readonly List<Splinter> splinters = new List<Splinter>();

        void Awake() => Instance = this;

        void Start()
        {
            SimSync.Instance.PhaseChanged += OnPhase;
            subscribed = true;
        }

        void OnDestroy()
        {
            if (subscribed && SimSync.Instance != null) SimSync.Instance.PhaseChanged -= OnPhase;
            if (Instance == this) Instance = null;
            Rush = 1f;
        }

        // How far off it still is, metres, with this share of the sprint to go: fast from the horizon, then steadily in.
        internal static float AheadM(float toGo01) => FarM * (LastMetresShare * toGo01 + (1f - LastMetresShare) * toGo01 * toGo01);

        void LateUpdate()
        {
            Fly();
            var sim = SimSync.Instance;
            bool aboard = Pressure.On && Run.Active && Session.InSession && sim != null && !Player.Ashore;
            int voyage = Run.VoyagesDone + 1;
            float p = sim != null ? sim.Clock.Progress01 : 0f, sprint = Ramp.StartOf(Beat.Sprint, voyage);
            bool running = aboard && sim.Sailing && p >= sprint, there = aboard && sim.Clock.Phase == VoyagePhase.Arrived;
            InSight = running || there;
            float near = there ? 1f : running ? Mathf.InverseLerp(sprint, 1f, p) : 0f;
            Rush = running ? Mathf.Lerp(1f, RushTimes, near * 4f) : 1f;
            if (root != null && root.gameObject.activeSelf != InSight) root.gameObject.SetActive(InSight);
            if (Watching && !there) StopWatching();
            if (!InSight) return;
            if (root == null) Build();
            QuayZ = Dinghy.HalfLength - BiteM + PierM + AheadM(1f - near);
            DownM = RiseM * (1f - Mathf.SmoothStep(0f, 1f, near / RiseShare));
            root.localPosition = new Vector3(0f, -DownM, QuayZ);
            planks.enabled = there;
            if (!Watching) return;
            float since = Time.time - watchSince, u = Mathf.SmoothStep(0f, 1f, (since - CloseSeconds) / BackSeconds);
            Vector3 creep = (WatchFrom - WatchAt).normalized * Mathf.Min(3f, 0.45f * since);
            Rig.Outside = (Vector3.Lerp(CloseFrom, WatchFrom + creep, u), Vector3.Lerp(CloseAt, WatchAt, u));
        }

        void OnPhase(VoyagePhase phase)
        {
            if (phase != VoyagePhase.Arrived || !Pressure.On || !Run.Active || !Session.InSession || Player == null || Player.Ashore) return;
            Crash();
        }

        void Crash()
        {
            Crashes++;
            Watching = true;
            watchSince = Time.time;
            Vector3 bow = new Vector3(0f, Dinghy.Gunwale, Dinghy.HalfLength);
            // The loudest thing there is: right by where it is watched from, everything at once, and with the room to be louder.
            SoundLift.LetGo(1.2f);
            CodeSounds.PlayLongAt(CodeSounds.SeaSlam, CloseFrom, 1f);
            CodeSounds.PlayLongAt(CodeSounds.ArmSlam, CloseFrom, 1f);
            CodeSounds.PlayAt(CodeSounds.Thump, CloseFrom, 1f);
            CodeSounds.PlayLongAt(CodeSounds.Thunder, CloseFrom, 0.8f);
            Splash(bow);
            Rig.Shake(CrashShake, CrashShakeSeconds);
            Vector3 way = new Vector3(0f, ThrowUp, ThrowAhead);
            if (Tumble.Instance != null) Tumble.Instance.ThrowEverybody(way, far: true);
            if (!Player.Swimming) Player.Knock(way);
            if (Sailors.Instance != null) Sailors.Instance.ShowLocal(true);
        }

        void StopWatching()
        {
            Watching = false;
            Rig.Outside = null;
            if (Sailors.Instance != null) Sailors.Instance.ShowLocal(false);
        }

        // ---- what flies ---------------------------------------------------------------------------

        void Splash(Vector3 at)
        {
            Material plank = Resources.Load<Material>("Mats/Rail"), pale = Resources.Load<Material>("Mats/Deck"), foam = Resources.Load<Material>("Mats/Cloud");
            for (int i = 0; i < Splinters; i++)
            {
                bool wet = i % 3 == 0;
                Transform t = Nibbler.Part(wet ? PrimitiveType.Sphere : PrimitiveType.Cube, "Splinter", wet ? foam : i % 2 == 0 ? plank : pale, transform, Vector3.zero,
                    wet ? Vector3.one * Random.Range(0.2f, 0.45f) : new Vector3(Random.Range(0.12f, 0.3f), 0.07f, Random.Range(0.5f, 1.4f)));
                t.SetPositionAndRotation(at + new Vector3(Random.Range(-1.6f, 1.6f), Random.Range(-1.2f, 0f), Random.Range(-0.4f, 0.8f)), Random.rotation);
                splinters.Add(new Splinter
                {
                    T = t, Born = Time.time, Spin = Random.insideUnitSphere * 540f,
                    V = new Vector3(Random.Range(-4.5f, 4.5f), Random.Range(4f, 9.5f), Random.Range(-3f, 4f)),
                });
            }
        }

        void Fly()
        {
            float dt = Time.deltaTime;
            for (int i = splinters.Count - 1; i >= 0; i--)
            {
                Splinter s = splinters[i];
                if (s.T == null || Time.time - s.Born > SplinterSeconds)
                {
                    if (s.T != null) Destroy(s.T.gameObject);
                    splinters.RemoveAt(i);
                    continue;
                }
                s.V += Vector3.down * (Gravity * dt);
                s.T.position += s.V * dt;
                s.T.Rotate(s.Spin * dt, Space.World);
            }
        }

        // ---- building it ----------------------------------------------------------------------------

        // Hung on the sea; z = 0 is the quay's edge, y = 0 the water, the pier comes out of it toward the boat.
        void Build()
        {
            root = new GameObject("Harbor").transform;
            root.SetParent(Ocean.Root, false);
            Material stone = Resources.Load<Material>("Mats/Tool"), wood = Resources.Load<Material>("Mats/Rail"), plank = Resources.Load<Material>("Mats/Deck");
            Block("Quay", new Vector3(-56f, -4f, 0f), new Vector3(56f, QuayUpM, 14f), stone);
            Block("Terrace", new Vector3(-60f, -4f, 14f), new Vector3(60f, 4f, 34f), stone);
            var town = new GameObject("Town").transform;
            town.SetParent(root, false);
            if (ArtLibrary.Attach("harbor_town", town, ownMaterials: true) == null) GreyTown(town);
            for (float z = -PierM; z < 0f; z += 0.7f)
            {
                float skew = 4f * Mathf.Sin(z * 12.9f);
                Transform t = Nibbler.Part(PrimitiveType.Cube, "Plank", plank, root, new Vector3(0.12f * Mathf.Sin(z * 7f), PierUpM - 0.06f, z + 0.33f), new Vector3(2f * PierHalfM, 0.12f, 0.6f));
                t.localRotation = Quaternion.Euler(0f, skew * 0.4f, 0f);
            }
            for (float z = -PierM + 2.2f; z < 0f; z += 3.8f)
                foreach (float x in new[] { -PierHalfM, PierHalfM })
                    Nibbler.Part(PrimitiveType.Cylinder, "Post", wood, root, new Vector3(x, 0.2f, z), new Vector3(0.36f, 2.2f, 0.36f));
            // What a sailor lands on, clear of the hull: only once the boat is in.
            var floor = new GameObject("Landing").AddComponent<BoxCollider>();
            floor.transform.SetParent(root, false);
            float from = -PierM + BiteM + 0.4f;
            floor.center = new Vector3(0f, PierUpM - 0.25f, 0.5f * from);
            floor.size = new Vector3(2f * PierHalfM, 0.5f, -from);
            floor.enabled = false;
            planks = floor;
        }

        void Block(string name, Vector3 min, Vector3 max, Material mat) => Nibbler.Part(PrimitiveType.Cube, name, mat, root, (min + max) * 0.5f, max - min);

        // -greybox, or the model missing: plain houses.
        static void GreyTown(Transform at)
        {
            Material wall = Resources.Load<Material>("Mats/Plank");
            Material[] roofs = { Resources.Load<Material>("Mats/Bung"), Resources.Load<Material>("Mats/Marker"), Resources.Load<Material>("Mats/Avatar") };
            for (int i = 0; i < 9; i++)
            {
                float x = -40f + 10f * i, h = 5f + 2f * (i * 7 % 3);
                Nibbler.Part(PrimitiveType.Cube, "House", wall, at, new Vector3(x, QuayUpM + h * 0.5f, 7f), new Vector3(6f, h, 6f));
                Transform roof = Nibbler.Part(PrimitiveType.Cube, "Roof", roofs[i % 3], at, new Vector3(x, QuayUpM + h, 7f), new Vector3(4.9f, 4.9f, 6.4f));
                roof.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }
        }
    }
}
