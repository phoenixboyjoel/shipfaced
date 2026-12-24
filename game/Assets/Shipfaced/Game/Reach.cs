using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shipfaced.Game
{
    // This window's own two arms at sea, for a person playing (Pressure.On): long striped sleeves that stretch from the bottom of
    // the view to whatever is in hand, to the hole being mended or to the wheel, pump when it runs and flail when it is thrown. The
    // body below, which filled a third of the view on film, is not drawn while they are (its shadow still is). The mitt is the
    // sailor's own (Sailors.TryGetHand); a punch is FistView's, and the right arm is away meanwhile. Nothing here is sent.
    [DefaultExecutionOrder(112)]   // after the camera and the fist
    public sealed class Reach : MonoBehaviour
    {
        const int Rings = 9;
        const float SleeveM = 0.052f, MittGrey = 0.13f, FollowRate = 16f, SlackRate = 9f, ApartM = 0.13f, WheelM = 0.36f;
        static readonly Vector3 Shoulder = new Vector3(0.34f, -0.46f, 0.10f), Rest = new Vector3(0.38f, -0.41f, 0.62f);   // camera space, the right one: low, or two mitts are all there is to see

        internal NetSession Session;
        internal PlayerController Player;
        internal Carry Carry;
        internal CameraRig Rig;

        sealed class Arm
        {
            public float Side;
            public Transform Root, Mitt, Mesh;
            public MeshFilter Filter;
            public MeshRenderer Drawn;
            public readonly Transform[] Sleeve = new Transform[Rings];
            public Vector3 At;
        }

        readonly Arm[] arms = new Arm[2];
        Renderer body;
        Material colour, white;
        Mesh mitt;
        float stride;
        Vector3 was;
        bool shown;

        void Start()
        {
            white = new Material(Resources.Load<Material>("Mats/Avatar")) { name = "SleeveWhite" };
            white.SetColor("_BaseColor", new Color(0.95f, 0.93f, 0.88f));
            colour = new Material(white) { name = "SleeveColour" };
            for (int i = 0; i < 2; i++) arms[i] = Build(i == 0 ? -1f : 1f);
            Show(false);
        }

        Arm Build(float side)
        {
            var a = new Arm { Side = side, Root = new GameObject(side < 0f ? "ReachL" : "ReachR").transform, At = Mirror(Rest, side) };
            a.Root.SetParent(transform, false);
            for (int i = 0; i < Rings; i++) a.Sleeve[i] = Bare(Nibbler.Part(PrimitiveType.Capsule, "Sleeve", i % 2 == 0 ? colour : white, a.Root, Vector3.zero, Vector3.one));
            a.Mitt = new GameObject("Mitt").transform;
            a.Mitt.SetParent(a.Root, false);
            a.Mesh = Bare(Nibbler.Part(PrimitiveType.Sphere, "Mesh", white, a.Mitt, Vector3.zero, Vector3.one * MittGrey));
            a.Filter = a.Mesh.GetComponent<MeshFilter>();
            a.Drawn = a.Mesh.GetComponent<MeshRenderer>();
            return a;
        }

        static Transform Bare(Transform t)
        {
            var r = t.GetComponent<Renderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            return t;
        }

        static Vector3 Mirror(Vector3 p, float side) => new Vector3(p.x * side, p.y, p.z);

        void Show(bool on)
        {
            shown = on;
            foreach (Arm a in arms) a.Root.gameObject.SetActive(on);
            if (body == null) FindBody();
            if (body != null) body.forceRenderingOff = on;
        }

        // The first-person body of the rigged sailor (SailorRig.BodyFP); none on the parts sailor.
        void FindBody()
        {
            Transform local = Sailors.Instance != null ? Sailors.Instance.LocalSailor : null;
            if (local == null) return;
            foreach (var r in local.GetComponentsInChildren<Renderer>(true)) if (r.name == "BodyFP") body = r;
        }

        void LateUpdate()
        {
            if (arms[0] == null || Player == null) return;
            bool on = Pressure.On && Session.InSession && !Player.Ashore && Player.ShowHud && !Player.OutCold && !Rig.Outside.HasValue && !Rig.OrbitTarget.HasValue && Rig.Lying01 <= 0f;
            if (on != shown) Show(on);
            if (!on) { was = Player.transform.position; return; }
            Dress();

            float dt = Time.deltaTime;
            Vector3 me = Player.transform.position, moved = me - was;
            was = me;
            moved.y = 0f;
            float speed = dt > 0f ? Mathf.Min(8f, moved.magnitude / dt) : 0f;
            stride += dt * (3f + speed * 1.9f);

            NetProp held = Carry != null ? Carry.Held : null;
            var helm = Helm.Instance;
            var sim = SimSync.Instance;
            int site = Carry != null ? Carry.HoldingSite : -1;
            bool wheel = helm != null && helm.Mine, thrown = Player.StaggerSpeed > 3.5f || Player.Swimming;
            Vector3 right = transform.right;
            for (int i = 0; i < 2; i++)
            {
                Arm a = arms[i];
                Vector3 want;
                float rate = FollowRate;
                bool fist = i == 1 && FistView.Local != null && FistView.Local.FistShown;
                if (a.Root.gameObject.activeSelf == fist) a.Root.gameObject.SetActive(!fist);
                if (wheel)
                {
                    float turn = 25f * Mathf.Sin(Time.time * (helm.Fast ? 5.3f : 1.1f)) + (a.Side > 0f ? 0f : 180f);
                    want = transform.InverseTransformPoint(Boat.Current.Wheel + Vector3.up + Quaternion.Euler(0f, 0f, turn) * Vector3.right * WheelM);
                }
                else if (site >= 0 && sim != null && site < sim.Hull.Sites.Count)
                {
                    // Pushing at it with all they have.
                    Vector3 at = sim.Hull.Sites[site].LocalPos + Vector3.up * 0.12f + right * (a.Side * ApartM) + Random.insideUnitSphere * 0.035f;
                    want = transform.InverseTransformPoint(at) + Vector3.back * (0.12f + 0.05f * Mathf.Sin(Time.time * 17f + a.Side));
                }
                else if (held != null)
                    want = transform.InverseTransformPoint(held.transform.position) + new Vector3(a.Side * ApartM, 0f, -0.08f);
                else
                {
                    float swing = Mathf.Sin(stride + (a.Side > 0f ? 0f : Mathf.PI)), much = Mathf.Clamp01(speed / 5f);
                    want = Mirror(Rest, a.Side) + new Vector3(0f, 0.012f * Mathf.Sin(Time.time * 1.7f) + 0.10f * much * Mathf.Abs(swing), 0.20f * much * swing);
                    var sea = SeaBursts.Instance;
                    if (sea != null && sea.Bracing && !Dinghy.Below(me))   // hands up: something big is coming down
                        want = Mirror(new Vector3(0.40f, 0.08f, 0.72f), a.Side) + Random.insideUnitSphere * 0.03f;
                    if (thrown) want = Mirror(new Vector3(0.42f, 0.10f, 0.7f), a.Side) + new Vector3(0.12f * Mathf.Sin(Time.time * 23f + a.Side), 0.22f * Mathf.Sin(Time.time * 19f + 2f * a.Side), 0f);
                    rate = SlackRate;
                }
                want.z = Mathf.Max(0.25f, want.z);
                a.At = Vector3.Lerp(a.At, want, 1f - Mathf.Exp(-rate * dt));
                Pose(a);
            }
        }

        // From the shoulder, sagging outward, to the wrist; stripe by stripe, and the mitt on the end of it.
        static void Pose(Arm a)
        {
            Vector3 from = Mirror(Shoulder, a.Side), to = a.At;
            Vector3 bend = Vector3.Lerp(from, to, 0.45f) + new Vector3(a.Side * 0.10f, -0.10f, 0f), last = from, aim = Vector3.forward;
            for (int i = 0; i < Rings; i++)
            {
                float u = (i + 1f) / Rings, v = 1f - u;
                Vector3 p = v * v * from + 2f * u * v * bend + u * u * to, d = p - last;
                float m = d.magnitude;
                if (m > 1e-4f) aim = d / m;
                Transform s = a.Sleeve[i];
                s.localPosition = (p + last) * 0.5f;
                s.localRotation = Quaternion.FromToRotation(Vector3.up, aim);
                s.localScale = new Vector3(2f * SleeveM, 0.5f * m + 0.35f * SleeveM, 2f * SleeveM);   // a capsule is 2 units tall
                last = p;
            }
            a.Mitt.localPosition = to;
            a.Mitt.localRotation = Quaternion.LookRotation(aim, Vector3.up);
        }

        // The mitt and the colour this player has now.
        void Dress()
        {
            var sailors = Sailors.Instance;
            if (sailors == null || !sailors.TryGetHand(Session.LocalId, out Mesh mesh, out Material material, out Vector3 handInMesh)) return;
            Color c = sailors.ColourOf(Session.LocalId);
            if (c.a > 0f) colour.SetColor("_BaseColor", c);
            if (mesh == mitt && arms[0].Drawn.sharedMaterial == material) return;
            mitt = mesh;
            foreach (Arm a in arms)
            {
                a.Filter.sharedMesh = mesh;
                a.Drawn.sharedMaterial = material;
                Vector3 along = handInMesh.sqrMagnitude > 1e-8f ? handInMesh.normalized : Vector3.forward;
                a.Mesh.localScale = Vector3.one;
                a.Mesh.localRotation = Quaternion.FromToRotation(along, Vector3.forward);
                a.Mesh.localPosition = -(a.Mesh.localRotation * handInMesh);
            }
        }
    }
}
