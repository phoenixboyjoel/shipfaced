using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shipfaced.Game
{
    // What a punch looks and sounds like (design 5.1), in every window, hung off Fists.Swung. Nothing here is sent or decides
    // anything; the puncher's own window plays it all at once from its own pick (Swung is raised there before the host has
    // judged it), so a punch the host then refuses still showed and thumped.
    //   the fist   this window's own punch: one object under the camera, hidden at rest. With art it draws the mesh of the
    //              local sailor's own right forearm and mitt (the part named ForearmL; the model's names are the viewer's
    //              side) in the material it draws now (Sailors.TryGetHand, read at each jab so a change of colour follows),
    //              the mitt placed where the punch goes and the forearm trailing back to the low right; in grey box a FistM
    //              sphere in Mats/Avatar. It travels from JabFrom (low right of the view) to JabTo (0.45 m ahead of the
    //              camera, a little below centre) in the first JabOutSeconds and back in the rest of JabSeconds, then hides.
    //              No collider, no shadow.
    //   the swing  every other player's punch: Sailors.Swing (their sailor's own right arm jabs ahead, or the grey-box sphere).
    //   a hit      (a prop or an arm): CodeSounds.Thump at the contact, and a flash on the punched thing's own collider where
    //              a ray from the puncher's eye to its centre meets it (FlashPoint; the reported contact if it cannot be
    //              found): an unlit
    //              pale-yellow sphere growing from FlashFromM to FlashToM across over FlashSeconds, then hidden (a ring of
    //              FlashRing made once).
    //   a miss     CodeSounds.Whoosh where the punch ended, and no flash.
    [DefaultExecutionOrder(110)]   // after CameraRig
    public sealed class FistView : MonoBehaviour
    {
        public const float JabSeconds = 0.3f, FlashSeconds = 0.12f;
        const float JabOutSeconds = 0.08f, FistM = 0.14f;
        static readonly Vector3 JabFrom = new(0.2f, -0.18f, 0.3f), JabTo = new(0.04f, -0.1f, 0.45f);   // camera space, metres
        const float ThumpVolume = 0.6f, WhooshVolume = 0.4f;
        const float FlashFromM = 0.1f, FlashToM = 0.3f, CapsuleCentreAboveFeetM = 0.85f;
        const int FlashRing = 3;
        static readonly Color FlashColour = new(1f, 0.95f, 0.62f);

        public static FistView Local { get; private set; }

        internal Fists Fists;
        internal NetSession Session;

        public Transform Fist { get; private set; }          // the first-person fist, a child of the camera
        public bool FistShown => Fist != null && Fist.gameObject.activeSelf;
        public Transform Flash => flashes[latest];            // the latest flash
        public bool FlashShown => flashes[latest] != null && flashes[latest].gameObject.activeSelf;

        Transform hand;              // under Fist: the mesh that is drawn
        MeshFilter handFilter;
        MeshRenderer handRenderer;
        Mesh sphere;
        Material avatarMat;
        float jabAt = float.NegativeInfinity;
        readonly Transform[] flashes = new Transform[FlashRing];
        readonly float[] flashAt = new float[FlashRing];
        int latest;
        bool subscribed;

        void Awake()
        {
            Local = this;
            avatarMat = Resources.Load<Material>("Mats/Avatar");

            Fist = new GameObject("Fist").transform;
            Fist.SetParent(transform, false);
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            g.name = "Hand";
            DestroyImmediate(g.GetComponent<Collider>());
            hand = g.transform;
            hand.SetParent(Fist, false);
            handFilter = g.GetComponent<MeshFilter>();
            handRenderer = g.GetComponent<MeshRenderer>();
            handRenderer.shadowCastingMode = ShadowCastingMode.Off;
            handRenderer.receiveShadows = false;
            sphere = handFilter.sharedMesh;
            ShowSphere();
            Fist.gameObject.SetActive(false);

            var flashMat = new Material(Resources.Load<Material>("Mats/Progress")) { name = "PunchFlash", color = FlashColour };
            for (int i = 0; i < FlashRing; i++)
            {
                Transform f = Nibbler.Part(PrimitiveType.Sphere, "PunchFlash" + i, flashMat, null, Vector3.zero, Vector3.one * FlashFromM);
                var r = f.GetComponent<Renderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                f.gameObject.SetActive(false);
                flashes[i] = f;
                flashAt[i] = float.NegativeInfinity;
            }
        }

        void Start()
        {
            if (Fists != null)
            {
                Fists.Swung += OnSwung;
                subscribed = true;
            }
        }

        void OnDestroy()
        {
            if (subscribed && Fists != null) Fists.Swung -= OnSwung;
            for (int i = 0; i < FlashRing; i++) if (flashes[i] != null) Destroy(flashes[i].gameObject);
            if (Local == this) Local = null;
        }

        void OnSwung(int player, PunchTarget kind, int id, Vector3 at)
        {
            bool own = Session != null && player == Session.LocalId;
            if (own) StartJab();
            else if (Sailors.Instance != null) Sailors.Instance.Swing(player);

            if (kind == PunchTarget.Prop || kind == PunchTarget.Arm)
            {
                CodeSounds.PlayAt(CodeSounds.Thump, at, ThumpVolume);
                ShowFlash(FlashPoint(kind, id, at, PuncherEye(player, own)));
            }
            else CodeSounds.PlayAt(CodeSounds.Whoosh, at, WhooshVolume);
        }

        // Where the puncher's eyes are as this window draws them: its own camera, or the drawn capsule (its centre is
        // CapsuleCentreAboveFeetM above the feet) raised to CameraRig.EyeHeight, the sailor's head. Null when not drawn here.
        Vector3? PuncherEye(int player, bool own)
        {
            if (own) return transform.position;
            Fists f = Fists;
            Transform av = f != null && f.Players != null ? f.Players.AvatarOf(player) : null;
            return av != null ? av.position + Vector3.up * (CameraRig.EyeHeight - CapsuleCentreAboveFeetM) : (Vector3?)null;
        }

        // Where a ray from the puncher's eye toward the punched thing's centre meets that thing's own collider, as drawn in
        // this window (the face the punch struck); the collider's point nearest the eye if the ray misses (the eye inside
        // its bounds, say); the reported contact when the thing is not a prop found here by its id, has no collider, or the
        // puncher is not drawn here.
        Vector3 FlashPoint(PunchTarget kind, int id, Vector3 at, Vector3? eye)
        {
            if (kind != PunchTarget.Prop || !eye.HasValue || Fists == null || Fists.Props == null) return at;
            NetProp p = Fists.Props.ById(id);
            Collider c = p != null ? p.Collider : null;
            if (c == null || !c.enabled) return at;
            Vector3 from = eye.Value, toCentre = c.bounds.center - from;
            float far = toCentre.magnitude;
            if (far > 1e-4f && c.Raycast(new Ray(from, toCentre), out RaycastHit hit, far)) return hit.point;
            return c.ClosestPoint(from);
        }

        void StartJab()
        {
            if (Sailors.Instance != null && Session != null
                && Sailors.Instance.TryGetHand(Session.LocalId, out Mesh mesh, out Material material, out Vector3 handInMesh))
                ShowHand(mesh, material, handInMesh);
            else ShowSphere();
            jabAt = Time.time;
            PlaceFist(0f);
            Fist.gameObject.SetActive(true);
        }

        void ShowSphere()
        {
            handFilter.sharedMesh = sphere;
            handRenderer.sharedMaterial = avatarMat;
            hand.localPosition = Vector3.zero;
            hand.localRotation = Quaternion.identity;
            hand.localScale = Vector3.one * FistM;
        }

        // The mitt's mesh at its real size, turned so it points from the elbow (the mesh's origin) along the jab, and moved so
        // HandR (the middle of the mitt) sits at the fist's origin.
        void ShowHand(Mesh mesh, Material material, Vector3 handInMesh)
        {
            handFilter.sharedMesh = mesh;
            handRenderer.sharedMaterial = material;
            hand.localScale = Vector3.one;
            Vector3 along = handInMesh.sqrMagnitude > 1e-8f ? handInMesh.normalized : Vector3.forward;
            hand.localRotation = Quaternion.FromToRotation(along, Vector3.forward);
            hand.localPosition = -(hand.localRotation * handInMesh);
        }

        void PlaceFist(float since)
        {
            Vector3 dir = JabTo - JabFrom;
            Fist.localRotation = Quaternion.LookRotation(dir, Vector3.up);
            float k;
            if (since < JabOutSeconds)
            {
                float u = since / JabOutSeconds;
                k = 1f - (1f - u) * (1f - u);   // fast out, easing at full reach
            }
            else
            {
                float u = Mathf.Clamp01((since - JabOutSeconds) / (JabSeconds - JabOutSeconds));
                k = 1f - u * u * (3f - 2f * u);   // back, smoothly
            }
            Fist.localPosition = Vector3.LerpUnclamped(JabFrom, JabTo, k);
        }

        void ShowFlash(Vector3 at)
        {
            latest = (latest + 1) % FlashRing;
            Transform f = flashes[latest];
            f.position = at;
            f.localScale = Vector3.one * FlashFromM;
            flashAt[latest] = Time.time;
            f.gameObject.SetActive(true);
        }

        void LateUpdate()
        {
            float now = Time.time;
            if (Fist.gameObject.activeSelf)
            {
                float since = now - jabAt;
                if (since >= JabSeconds) Fist.gameObject.SetActive(false);
                else PlaceFist(since);
            }
            for (int i = 0; i < FlashRing; i++)
            {
                Transform f = flashes[i];
                if (f == null || !f.gameObject.activeSelf) continue;
                float u = (now - flashAt[i]) / FlashSeconds;
                if (u >= 1f) f.gameObject.SetActive(false);
                else f.localScale = Vector3.one * Mathf.Lerp(FlashFromM, FlashToM, u);
            }
        }
    }
}
