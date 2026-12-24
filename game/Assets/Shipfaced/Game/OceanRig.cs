using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shipfaced.Game
{
    // Ocean space: one root holding the sea, sky dome, sun and clouds, placed every frame from SimSync.Pose so it
    // heaves and tilts around the static boat. Sky and sun are children of Root, so horizon and sky tilt together.
    // Also places the bilge, the water inside the hull: one plane at y = Dinghy.BilgeHeight(Flood01), tilted by the same
    // pose (so it stays parallel to the sea) and clipped to the hull interior by its shader.
    [DefaultExecutionOrder(50)]
    public sealed class OceanRig : MonoBehaviour
    {
        const float OceanHalfSize = 3000f;
        const float SkyRadius = 2500f;
        const float CloudDistance = 2000f;
        const float ScrollWrapM = 4096f;   // keeps the shader numbers small; the jump, once in 27 minutes, lasts one frame

        public Transform Root { get; private set; }
        internal Transform Bilge { get; private set; }
        // Art look only: how far the sea pattern has slid aft (metres sailed) and how strong the wake is (0 at rest).
        internal float Scroll { get; private set; }
        internal float Wake { get; private set; }
        Material seaArt, seaMat, bilgeMat;
        // What the weather changes (RampView): the art look's sea and sky, null in grey box, and the sunlight.
        internal Material SeaArt => seaArt;
        internal Material SkyArt { get; private set; }
        internal Light Sun { get; private set; }
        static readonly int ScrollId = Shader.PropertyToID("_Scroll"), WakeId = Shader.PropertyToID("_Wake");

        void Awake()
        {
            Root = new GameObject("OceanRoot").transform;
            Root.SetParent(transform, false);
            BuildSea();
            BuildSky();
            BuildBilge();
            Place();
        }

        void LateUpdate() => Place();

        static SeaPose CurrentPose
        {
            get
            {
                var sim = SimSync.Instance;
                return sim != null ? sim.Pose : SeaMath.Evaluate(default, Dinghy.SeaResponse);
            }
        }

        void Place()
        {
            SeaPose pose = CurrentPose;
            Root.SetPositionAndRotation(new Vector3(0f, pose.WaterY, 0f), pose.TiltInv);

            var sim = SimSync.Instance;
            float flood = sim != null ? sim.Hull.Flood01 : 0f;
            bool show = flood > 0.002f;
            if (Bilge.gameObject.activeSelf != show) Bilge.gameObject.SetActive(show);
            Bilge.SetPositionAndRotation(new Vector3(0f, Dinghy.BilgeHeight(flood), 0f), pose.TiltInv);

            if (seaArt != null)
            {
                // Under way the sea slides aft at the boat's speed and a wake grows; at rest both ease off.
                bool sailing = sim != null && sim.Sailing;
                Wake = Mathf.MoveTowards(Wake, sailing ? 1f : 0f, Time.deltaTime / 2.5f);
                float pace = Helm.Instance != null ? Helm.Instance.ShownPace : 1f;
                pace *= Harbor.Rush;   // the run in
                Scroll = Mathf.Repeat(Scroll + Dinghy.CruiseSpeed * Wake * pace * Time.deltaTime, ScrollWrapM);
                seaArt.SetFloat(ScrollId, Scroll);
                seaArt.SetFloat(WakeId, Wake);
            }
        }

        // True when worldPos is at least depth below the sea surface, outside the hull, or inside it where the sea
        // stands over the gunwale (awash). The rule itself is Dinghy.InSea, shared with the host's prop code.
        public bool InSea(Vector3 worldPos, float depth) => Dinghy.InSea(CurrentPose, worldPos, depth);

        // From the current pose rather than Root, so they agree with the sea even before this frame's LateUpdate.
        public Vector3 ToOcean(Vector3 world) => CurrentPose.ToOcean(world);
        public Vector3 ToWorld(Vector3 oceanLocal) => CurrentPose.ToWorld(oceanLocal);

        // ---- construction -----------------------------------------------------------------------

        static Material Instance(string name) => new Material(Resources.Load<Material>("Mats/" + name));

        static GameObject MeshObject(string name, Mesh mesh, Material mat, Transform parent)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return g;
        }

        // The boat changed: the sea's cut-out and the bilge take the new hull's size.
        void Refit()
        {
            float wall = DinghyBuilder.WallThickness;
            if (seaMat != null) seaMat.SetVector("_Clip", new Vector4(Dinghy.HalfBeam, Dinghy.HalfLength, Dinghy.Gunwale, 0f));
            if (bilgeMat != null) bilgeMat.SetVector("_Interior", new Vector4(Dinghy.HalfBeam - wall, Dinghy.HalfLength - wall, Dinghy.WaterCeiling, 0f));
            if (Bilge != null) Bilge.GetComponent<MeshFilter>().sharedMesh = Grid(Dinghy.HalfBeam + 0.5f, Dinghy.HalfLength + 0.5f, 20, 35);
        }

        void OnEnable() => Boat.Changed += Refit;
        void OnDisable() => Boat.Changed -= Refit;

        void BuildSea()
        {
            var mat = Instance(SceneLook.Art ? "OceanArt" : "Ocean");
            // The shader hides the sea inside the hull footprint below the gunwale, in world space.
            mat.SetVector("_Clip", new Vector4(Dinghy.HalfBeam, Dinghy.HalfLength, Dinghy.Gunwale, 0f));
            seaMat = mat;
            if (SceneLook.Art)
            {
                mat.SetVector("_SunDir", TowardSun);
                seaArt = mat;
            }
            MeshObject("Sea", Quad(OceanHalfSize, OceanHalfSize), mat, Root);
        }

        void BuildBilge()
        {
            var mat = Instance("Bilge");
            float wall = DinghyBuilder.WallThickness;
            mat.SetVector("_Interior", new Vector4(Dinghy.HalfBeam - wall, Dinghy.HalfLength - wall, Dinghy.WaterCeiling, 0f));
            bilgeMat = mat;
            // Larger than the interior so it still covers it when tilted; the shader clips the rest. A grid rather than
            // two triangles, so the shader's cap at the gunwale folds the surface cleanly.
            var g = MeshObject("Bilge", Grid(Dinghy.HalfBeam + 0.5f, Dinghy.HalfLength + 0.5f, 20, 35), mat, transform);
            Bilge = g.transform;
        }

        void BuildSky()
        {
            Material sky = SceneLook.Art ? Instance("SkyArt") : Resources.Load<Material>("Mats/Sky");
            if (SceneLook.Art)
            {
                sky.SetVector("_SunDir", TowardSun);
                SkyArt = sky;
            }
            MeshObject("Sky", SkyDome(32, 16), sky, Root).transform.localScale = Vector3.one * SkyRadius;

            var sun = new GameObject("Sun");
            sun.transform.SetParent(Root, false);
            sun.transform.localRotation = SceneLook.SunRotation;
            var light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = SceneLook.Art ? SceneLook.SunIntensity : 1.2f;
            light.color = SceneLook.Art ? SceneLook.SunColour : new Color(1f, 0.97f, 0.92f);
            light.shadows = LightShadows.Soft;
            Sun = light;

            var cloud = Resources.Load<Material>("Mats/Cloud");
            var rng = new System.Random(7);
            for (int i = 0; i < 16; i++)
            {
                float az = (float)rng.NextDouble() * 360f, el = 6f + (float)rng.NextDouble() * 30f;
                float width = 200f + (float)rng.NextDouble() * 260f, height = 50f + (float)rng.NextDouble() * 30f;
                string model = "cloud_" + (1 + i % 3);
                bool modelled = ArtLibrary.Has(model);
                // A Blender cloud is about 0.85 m long, flat underneath, its long side across the view.
                var c = modelled ? new GameObject() : GameObject.CreatePrimitive(PrimitiveType.Sphere);
                c.name = "Cloud";
                c.transform.SetParent(Root, false);
                c.transform.localPosition = Quaternion.Euler(-el, az, 0f) * Vector3.forward * CloudDistance;
                c.transform.localRotation = Quaternion.Euler(0f, az, 0f);
                if (modelled)
                {
                    float k = width / 0.85f;
                    c.transform.localScale = new Vector3(k, k, k);
                    ArtLibrary.Attach(model, c.transform, realSize: false, distant: true);
                    continue;
                }
                Destroy(c.GetComponent<Collider>());
                c.transform.localScale = new Vector3(width, height, 140f);
                var r = c.GetComponent<Renderer>();
                r.sharedMaterial = cloud;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // The direction from the boat toward the sun, in ocean space (the sea and sky shaders light by it).
        static Vector4 TowardSun => -(SceneLook.SunRotation * Vector3.forward);

        // A flat quad in the local xz plane, facing up.
        static Mesh Quad(float halfX, float halfZ)
        {
            var m = new Mesh { name = "Quad" };
            m.SetVertices(new List<Vector3> { new(-halfX, 0, -halfZ), new(-halfX, 0, halfZ), new(halfX, 0, halfZ), new(halfX, 0, -halfZ) });
            m.SetNormals(new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            m.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            m.RecalculateBounds();
            return m;
        }

        // A flat nx by nz grid in the local xz plane, facing up.
        static Mesh Grid(float halfX, float halfZ, int nx, int nz)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var tris = new List<int>();
            for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++)
                {
                    v.Add(new Vector3(Mathf.Lerp(-halfX, halfX, (float)i / nx), 0f, Mathf.Lerp(-halfZ, halfZ, (float)j / nz)));
                    n.Add(Vector3.up);
                }
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = j * (nx + 1) + i, b = a + 1, c = a + nx + 1, d = c + 1;
                    tris.AddRange(new[] { a, c, d, a, d, b });
                }
            var m = new Mesh { name = "Grid" };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        // A unit-radius sphere with its triangles facing inward, built here rather than read from a built-in mesh.
        static Mesh SkyDome(int lon, int lat)
        {
            var v = new List<Vector3>();
            var tris = new List<int>();
            for (int y = 0; y <= lat; y++)
            {
                float th = Mathf.PI * y / lat;
                for (int x = 0; x <= lon; x++)
                {
                    float ph = 2f * Mathf.PI * x / lon;
                    v.Add(new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph)));
                }
            }
            for (int y = 0; y < lat; y++)
                for (int x = 0; x < lon; x++)
                {
                    int a = y * (lon + 1) + x, b = a + 1, c = a + lon + 1, d = c + 1;
                    tris.AddRange(new[] { a, c, b, b, c, d }); // wound so the front faces point at the centre
                }
            var m = new Mesh { name = "SkyDome" };
            m.SetVertices(v);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
