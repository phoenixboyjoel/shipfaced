using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // What draws up before a burst, in every window, in ocean space: a wave that rises off the side, higher than the rail, curls
    // and falls on the deck; or a rock that comes up ahead and goes by along the hull. Below, the spots it is about to open drip.
    public sealed partial class SeaBursts
    {
        const float WaveHighM = 3.6f, WaveHalfLongM = 5.2f, WaveFromM = 6f, WaveFallSeconds = 0.55f, WaveLeanM = 3.4f;
        const int WaveAlong = 20;
        const float RockSpeed = 9.5f, RockSlowSpeed = 6f, RockOffM = 2.4f, RockDownM = 5f, RockRiseSeconds = 0.9f, RockGoneM = 45f;
        const float DripEvery = 0.09f, DripM = 0.07f;

        // The wave's outline across, x toward the open sea and y up, both as shares of its height: the back, the crest, the lip, the
        // hollow front. The boat is at x < 0.
        static readonly Vector2[] Outline =
        {
            new Vector2(1.55f, -0.05f), new Vector2(1.05f, 0.16f), new Vector2(0.68f, 0.46f), new Vector2(0.40f, 0.78f), new Vector2(0.16f, 0.96f), new Vector2(-0.06f, 1f),
            new Vector2(-0.24f, 0.93f), new Vector2(-0.31f, 0.80f), new Vector2(-0.20f, 0.74f), new Vector2(-0.02f, 0.64f), new Vector2(0.08f, 0.42f), new Vector2(0.06f, 0.18f), new Vector2(-0.10f, -0.05f),
        };
        const int FoamFrom = 4, FoamTo = 8;   // the strips of it that are foam

        static readonly int BaseColour = Shader.PropertyToID("_BaseColor"), Cull = Shader.PropertyToID("_Cull");

        Transform wave, reef;
        float waveSide, reefZ, reefSince, nextDrip;
        Vector3 waveAt;
        Vector3[] wavePoints, leant;
        Mesh waveMesh;
        float waveLean;

        // It has been heard: the thing itself, off the rail there.
        void Draw(Vector3 rail)
        {
            if (Ocean == null || (Player != null && Player.Ashore)) return;
            float side = Mathf.Sign(rail.x);
            if (rock)
            {
                if (reef != null) Destroy(reef.gameObject);
                reef = new GameObject("SeaRock").transform;
                reef.SetParent(Ocean.Root, false);
                if (ArtLibrary.Attach("sea_rock", reef, ownMaterials: true) == null)
                    Nibbler.Part(PrimitiveType.Sphere, "Rock", Resources.Load<Material>("Mats/Tool"), reef, Vector3.zero, new Vector3(3f, 5f, 4f));
                reef.localRotation = Quaternion.Euler(0f, side > 0f ? 200f : 20f, 0f);   // its flat face to the hull
                reefZ = rail.z + RockSpeed * Ramp.RockTellSeconds;
                reefSince = Time.time;
                waveSide = side;
                Rise();
                return;
            }
            if (wave == null) wave = BuildWave(Ocean.Root);
            wave.gameObject.SetActive(true);
            waveSide = side;
            waveAt = new Vector3(side * Dinghy.HalfBeam, 0f, rail.z);
            Rise();
        }

        void Rise()
        {
            if (wave != null && wave.gameObject.activeSelf)
            {
                float since = Time.time - slamAt, u = Mathf.Clamp01(1f + since / Ramp.BurstTellSeconds), fall = Mathf.Clamp01(since / WaveFallSeconds);
                if (fall >= 1f || rock) wave.gameObject.SetActive(false);
                float up = Mathf.Lerp(0.05f, 1f, u * u * (3f - 2f * u)) * (1f - 0.75f * fall * fall), off = Mathf.Lerp(WaveFromM, 0.55f * WaveHighM, u);
                // Built for the starboard side; turned round for the other. It falls inboard, the crest first, its foot where it was.
                wave.localPosition = waveAt + new Vector3(waveSide * off * (1f - 0.5f * fall), -0.1f, 0f);
                wave.localRotation = Quaternion.Euler(0f, waveSide > 0f ? 0f : 180f, 0f);
                Lean(WaveLeanM * fall * fall);
                wave.localScale = new Vector3(1f, up, 1f);
                // Down over this window's own head it is a white wall and nothing else: gone there, its spray is what is seen.
                if (fall > 0.35f && Rig != null && !Rig.Outside.HasValue && Mathf.Abs(Rig.transform.position.x) < Dinghy.HalfBeam && Mathf.Abs(Rig.transform.position.z - waveAt.z) < WaveHalfLongM)
                    wave.gameObject.SetActive(false);
            }
            if (reef != null)
            {
                float since = Time.time - reefSince;
                reefZ -= (Time.time < slamAt ? RockSpeed : RockSlowSpeed) * Time.deltaTime;
                float down = RockDownM * (1f - Mathf.SmoothStep(0f, 1f, since / RockRiseSeconds));
                reef.localPosition = new Vector3(waveSide * (Dinghy.HalfBeam + RockOffM), -down, reefZ);
                if (reefZ < -RockGoneM) { Destroy(reef.gameObject); reef = null; }
            }
            // The spots it is about to open, seen from below.
            if (!pending || Time.time < nextDrip) return;
            nextDrip = Time.time + DripEvery;
            Material water = Resources.Load<Material>("Mats/BucketWater");
            foreach (int s in sites)
            {
                Vector3 at = Dinghy.HoleSites[s] * 0.93f + Vector3.up * (Dinghy.HasHold ? 0.75f : 0.4f);
                Transform t = Nibbler.Part(PrimitiveType.Sphere, "Drip", water, transform, Vector3.zero, Vector3.one * DripM);
                t.position = at + Random.insideUnitSphere * 0.18f;
                drops.Add(new Drop { T = t, V = new Vector3(-Mathf.Sign(at.x) * Random.Range(0.5f, 1.6f), Random.Range(0f, 1.2f), Random.Range(-0.4f, 0.4f)), Born = Time.time, Size = DripM });
            }
        }

        // Every point goes over by its share of the height.
        void Lean(float m)
        {
            if (Mathf.Approximately(m, waveLean)) return;
            waveLean = m;
            for (int i = 0; i < wavePoints.Length; i++)
            {
                Vector3 p = wavePoints[i];
                leant[i] = new Vector3(p.x - m * Mathf.Max(0f, p.y) / WaveHighM, p.y, p.z);
            }
            waveMesh.vertices = leant;
            waveMesh.RecalculateBounds();
        }

        // One mesh, its crest a second material; tapering to nothing at both ends.
        Transform BuildWave(Transform parent)
        {
            int across = Outline.Length;
            var points = new Vector3[(WaveAlong + 1) * across];
            for (int i = 0; i <= WaveAlong; i++)
            {
                float v = 2f * i / WaveAlong - 1f, share = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(v * Mathf.PI * 0.5f)), 0.7f);   // at the ends the cosine is a hair under 0, and its power no number
                float ragged = 1f + 0.05f * Mathf.Sin(i * 2.4f) + 0.04f * Mathf.Sin(i * 5.1f);
                for (int k = 0; k < across; k++)
                    points[i * across + k] = new Vector3(Outline[k].x * WaveHighM * (0.35f + 0.65f * share), Outline[k].y * WaveHighM * share * ragged, v * WaveHalfLongM);
            }
            var water = new System.Collections.Generic.List<int>();
            var foam = new System.Collections.Generic.List<int>();
            for (int i = 0; i < WaveAlong; i++)
                for (int k = 0; k + 1 < across; k++)
                {
                    int a = i * across + k, b = a + 1, c = a + across, d = c + 1;
                    (k >= FoamFrom && k < FoamTo ? foam : water).AddRange(new[] { a, b, c, b, d, c });
                }
            var mesh = new Mesh { name = "Wave", vertices = points, subMeshCount = 2 };
            mesh.SetTriangles(water, 0);
            mesh.SetTriangles(foam, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.MarkDynamic();
            wavePoints = points;
            leant = (Vector3[])points.Clone();
            waveMesh = mesh;
            waveLean = 0f;
            var g = new GameObject("Wave");
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            Material body = Both(new Material(Resources.Load<Material>("Mats/Avatar")), new Color(0.10f, 0.46f, 0.58f)), crest = Both(new Material(Resources.Load<Material>("Mats/Avatar")), new Color(0.93f, 0.97f, 1f));
            r.sharedMaterials = new[] { body, crest };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g.transform;
        }

        static Material Both(Material m, Color c)
        {
            m.SetColor(BaseColour, c);
            if (m.HasProperty(Cull)) m.SetFloat(Cull, 0f);
            m.doubleSidedGI = true;
            return m;
        }
    }
}
