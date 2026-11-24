using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // One hole site, drawn from SimSync (read only), primitives only. On the inner face of the floor or wall:
    //   the hole     a dark disc, nothing while Intact, a thin crack mark while Cracked, wider for Large than Small
    //   the jet      a translucent pulsing column of water out of the hole while it leaks
    //   the fix      a flat marker per FixKind: tape a grey cross, paste a cream smear, bung a red stub, plank a pale board,
    //                jam a yellow ring round the parked prop
    //   progress     a bar above the site, facing the camera, that fills with SimSync.FixProgress01
    //   warning      while a Scuttler winds up to punch this site (ScuttlerCrew.Targeting): a pulsing red and white bullseye
    //                on the surface round the hole (the "!" is on the Scuttler itself, which stands right by the site)
    public sealed class HoleView : MonoBehaviour
    {
        public int Site;

        const float SmallDiameter = 0.24f, LargeDiameter = 0.44f;
        const float LargeMarkerScale = 1.6f;   // a fix marker on a Large hole grows across the surface so it covers the disc
        const float BarWidth = 0.5f, BarHeight = 0.06f, BarAboveM = 0.55f;

        Transform hole, crack, jet, bar, barFill, warn;
        readonly GameObject[] markers = new GameObject[(int)FixKind.Plank + 1];
        readonly Vector3[] markerScale = new Vector3[(int)FixKind.Plank + 1];
        float jetPhase;
        bool built;

        void Start() => Build();

        void Build()
        {
            if (built) return;
            built = true;
            Vector3 p = Dinghy.HoleSites[Site];
            Vector3 n = FixSync.SiteNormal(p);
            // The inner surface: the floor top, or the inside face of the wall.
            Vector3 surface = n == Vector3.up ? new Vector3(p.x, 0f, p.z)
                : new Vector3(-n.x * (Dinghy.HalfBeam - DinghyBuilder.WallThickness), p.y, p.z);
            transform.SetPositionAndRotation(surface + n * 0.004f, Quaternion.FromToRotation(Vector3.up, n));
            jetPhase = Site * 1.9f;

            Material dark = Load("Hole");
            hole = Part(PrimitiveType.Cylinder, "Hole", dark, transform, Vector3.zero, new Vector3(SmallDiameter, 0.002f, SmallDiameter));
            crack = Part(PrimitiveType.Cube, "Crack", dark, transform, Vector3.zero, new Vector3(0.32f, 0.003f, 0.025f));
            crack.localRotation = Quaternion.Euler(0f, 25f, 0f);
            jet = Part(PrimitiveType.Cylinder, "Jet", Load("Jet"), transform, Vector3.zero, Vector3.one * 0.1f);

            // Fix markers, flat on the surface over the hole.
            var tape = new GameObject("FixTape");
            tape.transform.SetParent(transform, false);
            Material tapeMat = Load("Tape");
            Part(PrimitiveType.Cube, "Strip1", tapeMat, tape.transform, new Vector3(0f, 0.006f, 0f), new Vector3(0.5f, 0.008f, 0.11f)).localRotation = Quaternion.Euler(0f, 45f, 0f);
            Part(PrimitiveType.Cube, "Strip2", tapeMat, tape.transform, new Vector3(0f, 0.008f, 0f), new Vector3(0.5f, 0.008f, 0.11f)).localRotation = Quaternion.Euler(0f, -45f, 0f);
            markers[(int)FixKind.Tape] = tape;
            markers[(int)FixKind.Paste] = Part(PrimitiveType.Cylinder, "FixPaste", Load("Paste"), transform, new Vector3(0f, 0.006f, 0f), new Vector3(0.42f, 0.006f, 0.34f)).gameObject;
            markers[(int)FixKind.Bung] = Part(PrimitiveType.Cylinder, "FixBung", Load("Bung"), transform, new Vector3(0f, 0.04f, 0f), new Vector3(0.2f, 0.04f, 0.2f)).gameObject;
            markers[(int)FixKind.Plank] = Part(PrimitiveType.Cube, "FixPlank", Load("Plank"), transform, new Vector3(0f, 0.02f, 0f), new Vector3(0.75f, 0.04f, 0.3f)).gameObject;
            markers[(int)FixKind.Jam] = Part(PrimitiveType.Cylinder, "FixJam", Load("Marker"), transform, new Vector3(0f, 0.003f, 0f), new Vector3(0.7f, 0.003f, 0.7f)).gameObject;
            for (int k = 0; k < markers.Length; k++) if (markers[k] != null) markerScale[k] = markers[k].transform.localScale;

            // The Scuttler's target: a red and white bullseye round the site, hidden until a wind-up aims here. Under the hole
            // disc's height so the hole (or crack) still shows in the middle.
            warn = new GameObject("Warn").transform;
            warn.SetParent(transform, false);
            Part(PrimitiveType.Cylinder, "Outer", Scuttler.AlarmMaterial, warn, new Vector3(0f, -0.0012f, 0f), new Vector3(1f, 0.001f, 1f));
            Part(PrimitiveType.Cylinder, "Gap", Load("Cloud"), warn, new Vector3(0f, -0.0006f, 0f), new Vector3(0.72f, 0.001f, 0.72f));
            Part(PrimitiveType.Cylinder, "Inner", Scuttler.AlarmMaterial, warn, new Vector3(0f, 0f, 0f), new Vector3(0.46f, 0.001f, 0.46f));

            // Progress bar: its own unrotated object above the site, turned toward the camera each frame.
            bar = new GameObject("Progress" + Site).transform;
            bar.SetParent(transform.parent, false);
            bar.position = surface + n * 0.3f + Vector3.up * BarAboveM;
            Part(PrimitiveType.Cube, "Back", dark, bar, Vector3.zero, new Vector3(BarWidth + 0.04f, BarHeight + 0.04f, 0.01f));
            barFill = Part(PrimitiveType.Cube, "Fill", Load("Progress"), bar, new Vector3(0f, 0f, -0.01f), new Vector3(BarWidth, BarHeight, 0.01f));
            Show();
        }

        void LateUpdate()
        {
            if (!built) return;
            Show();
        }

        void Show()
        {
            var sim = SimSync.Instance;
            HoleSite s = sim != null && Site >= 0 && Site < sim.Hull.Sites.Count ? sim.Hull.Sites[Site] : null;
            bool isHole = s != null && s.IsHole, leaking = s != null && s.Leaking;
            SetActive(hole, isHole);
            SetActive(crack, s != null && s.State == HoleState.Cracked);
            if (isHole)
            {
                float d = s.State == HoleState.Large ? LargeDiameter : SmallDiameter;
                hole.localScale = new Vector3(d, 0.002f, d);
            }

            SetActive(jet, leaking);
            if (leaking)
            {
                bool large = s.State == HoleState.Large;
                float pulse = 1f + 0.12f * Mathf.Sin(Time.time * 9f + jetPhase);
                float len = (large ? 0.75f : 0.45f) * pulse, w = (large ? 0.2f : 0.11f) * (2f - pulse);
                jet.localScale = new Vector3(w, len * 0.5f, w);   // the cylinder primitive is 2 units tall
                jet.localPosition = new Vector3(0f, len * 0.5f, 0f);
            }

            float grow = s != null && s.State == HoleState.Large ? LargeMarkerScale : 1f;
            for (int k = 0; k < markers.Length; k++)
            {
                if (markers[k] == null) continue;
                bool on = s != null && (int)s.Fix == k;
                if (markers[k].activeSelf != on) markers[k].SetActive(on);
                if (on) markers[k].transform.localScale = Vector3.Scale(markerScale[k], new Vector3(grow, 1f, grow));
            }

            bool targeted = ScuttlerCrew.Targeting(Site);
            SetActive(warn, targeted);
            if (targeted)
            {
                float d = 0.75f + 0.3f * Mathf.Abs(Mathf.Sin(Time.time * 9f));
                warn.localScale = new Vector3(d, 1f, d);
            }

            float progress = sim != null ? Mathf.Clamp01(sim.FixProgress01(Site)) : 0f;
            SetActive(bar, progress > 0f);
            if (progress > 0f)
            {
                barFill.localScale = new Vector3(BarWidth * progress, BarHeight, 0.01f);
                barFill.localPosition = new Vector3(-BarWidth * 0.5f * (1f - progress), 0f, -0.01f);
                var cam = Camera.main;
                if (cam != null)
                {
                    Vector3 away = bar.position - cam.transform.position;
                    away.y = 0f;
                    if (away.sqrMagnitude > 1e-4f) bar.rotation = Quaternion.LookRotation(away);
                }
            }
        }

        static void SetActive(Transform t, bool on)
        {
            if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
        }

        static Material Load(string name) => Resources.Load<Material>("Mats/" + name);

        // A primitive with no collider (the markers must not block players, props or the grab ray).
        static Transform Part(PrimitiveType type, string name, Material mat, Transform parent, Vector3 localPos, Vector3 localScale)
        {
            var g = GameObject.CreatePrimitive(type);
            g.name = name;
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localScale = localScale;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            return g.transform;
        }
    }
}
