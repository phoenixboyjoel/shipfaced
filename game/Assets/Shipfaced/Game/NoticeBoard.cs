using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // The notice board in the tavern, as a person uses it and as every window draws it. It sits on the board body
    // (TavernBuilder) and runs only while the room is on.
    //   use     the local player within RunFlow.BoardReachM of BoardCentre (3D, from the feet, as the host measures) and
    //           looking within LookDegrees of the poster presses the use key (PlayerController.AshoreUse): a sign, or an
    //           unsign if this window shows them signed. The host still decides (RunFlow).
    //   knives  one per player the host shows as signed, stuck in the poster at a fixed slot for their spot index (two rows
    //           of four, so no two overlap), handle out into the room. The tavern_knife model recoloured from crew_0 to the
    //           player's crew swatch (PaletteSwap); in grey box a thin box tinted that swatch. Recoloured when a look changes.
    //   clock   a TextMesh on the pale space right of the poster: the last call's or the countdown's time left (ClockText,
    //           Copy.BoardClock), nothing while waiting. The HUD repeats it. Drawn with a copy of Mats/BoardText
    //           (Shipfaced/BoardText: depth tested), so a player standing in front of the board hides it.
    // The poster's face is derived from the board body: tavern.py puts the backing's front face on the board's middle
    // plane and the poster PosterProudM in front of it, toward the room (the body's +z). In grey box it is the box's front.
    // Awake runs inside TavernBuilder.Build (the room is still on then), so Instance exists from the start of the scene.
    public sealed class NoticeBoard : MonoBehaviour
    {
        public const float LookDegrees = 35f;
        const float PosterProudM = 0.006f;                 // tavern.py: poster box 0.006 deep on the backing's face
        const float KnifeLengthM = 0.31f;                  // tavern.py KNIFE_L
        static readonly float[] SlotX = { -0.135f, -0.045f, 0.045f, 0.135f };   // across the 0.42 m poster
        static readonly float[] SlotY = { 0.07f, -0.04f };                         // between its title and its boat
        static readonly Vector3 ClockAt = new Vector3(0.52f, -0.08f, 0.02f);      // on the clock's note, under its heading
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public static NoticeBoard Instance { get; private set; }

        sealed class Knife
        {
            public Transform Root;
            public readonly List<MeshFilter> Filters = new List<MeshFilter>();
            public readonly List<Mesh> Sources = new List<Mesh>();
            public Renderer Box;                           // grey box
            public MaterialPropertyBlock Tint;
            public int Slot = -1, ColourShown = -1;
        }

        readonly Dictionary<int, Knife> knives = new Dictionary<int, Knife>();
        readonly List<int> gone = new List<int>();
        readonly List<Vector2> uvs = new List<Vector2>();
        Transform holder;
        TextMesh clock;
        MeshRenderer clockRenderer;
        Material avatarMat, clockMat;

        void Awake()
        {
            Instance = this;
            avatarMat = Resources.Load<Material>("Mats/Avatar");
            // Knives and the clock hang under an unscaled holder on the poster's face, turned as the board is.
            holder = new GameObject("BoardFace").transform;
            holder.SetParent(transform.parent, false);
            holder.SetPositionAndRotation(PosterCentre, transform.rotation);

            // The papers: the crew-wanted poster over the model's own, the clock's note and the bar's note either side.
            Pin("board_poster", new Vector3(0f, 0f, 0.016f), 0.47f, 0.65f);   // proud of the model's own poster shapes
            Pin("board_clock", new Vector3(0.52f, 0f, 0.004f), 0.39f, 0.57f);
            Pin("board_bar", new Vector3(-0.52f, 0f, 0.004f), 0.39f, 0.57f);

            var text = new GameObject("Clock");
            text.transform.SetParent(holder, false);
            text.transform.localPosition = ClockAt;
            text.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // read from the room, looking along -z
            clock = text.AddComponent<TextMesh>();
            // The game's own lettering (Trade Winds, Resources/Fonts) when it is there, else the built-in font.
            Font font = Resources.Load<Font>("Fonts/TradeWinds-Regular");
            bool own = font != null;
            if (!own) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            clock.font = font;
            clock.fontSize = 96;
            clock.characterSize = own ? 0.016f : 0.012f;
            clock.anchor = TextAnchor.MiddleCenter;
            clock.alignment = TextAlignment.Center;
            clock.color = new Color(0.12f, 0.08f, 0.05f);
            clock.text = "";
            clockRenderer = text.GetComponent<MeshRenderer>();
            clockRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // A copy of Mats/BoardText (depth tested) carrying the font's atlas, kept in step when the atlas is rebuilt.
            var source = Resources.Load<Material>("Mats/BoardText");
            if (source != null && font != null)
            {
                clockMat = new Material(source) { name = "BoardText (clock)" };
                clockMat.mainTexture = font.material.mainTexture;
                clockRenderer.sharedMaterial = clockMat;
                Font.textureRebuilt += OnFontRebuilt;
            }
            else
            {
                Debug.LogWarning("NoticeBoard: Mats/BoardText missing, the clock draws with the font's own material");
                if (font != null) clockRenderer.sharedMaterial = font.material;
            }
        }

        // A sheet of paper pinned to the board: a picture (Resources/Ui) on a quad just proud of the board's face, facing the
        // room. Art look only; nothing is added in grey box or when the picture is missing.
        void Pin(string picture, Vector3 at, float wide, float tall)
        {
            if (ArtLibrary.Greybox) return;
            var tex = Resources.Load<Texture2D>("Ui/" + picture);
            var shader = Shader.Find("Sprites/Default");
            if (tex == null || shader == null) return;
            var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
            g.name = picture;
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(holder, false);
            g.transform.localPosition = at;
            g.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            g.transform.localScale = new Vector3(wide, tall, 1f);
            var r = g.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            // Unlit, so it is toned down to sit in the lantern light.
            r.sharedMaterial = new Material(shader) { name = picture, mainTexture = tex, color = new Color(0.72f, 0.62f, 0.5f, 1f) };
            r.sharedMaterial.renderQueue = 2450;   // before the clock's text, which is drawn over its note
        }

        void OnFontRebuilt(Font f)
        {
            if (clock != null && f == clock.font && clockMat != null) clockMat.mainTexture = f.material.mainTexture;
        }

        void OnDestroy()
        {
            Font.textureRebuilt -= OnFontRebuilt;
            if (clockMat != null) Destroy(clockMat);
            if (Instance == this) Instance = null;
        }

        // The clock's renderer, for scenarios that read what it draws.
        internal Renderer ClockRenderer => clockRenderer;

        // The middle of the poster's face, world space: on the model, PosterProudM out from the board's middle plane; in grey
        // box (no model under the body) the front face of the body's box.
        Vector3 PosterCentre =>
            transform.position + transform.forward * (transform.Find("Model") != null ? PosterProudM : transform.lossyScale.z * 0.5f);

        // ---- use ------------------------------------------------------------------------------------

        public bool InReach(PlayerController p)
        {
            if (p == null || !isActiveAndEnabled || !p.Ashore) return false;
            if (Vector3.Distance(p.transform.position, TavernBuilder.BoardCentre) > RunFlow.BoardReachM) return false;
            return Vector3.Angle(p.LookDirection, PosterCentre - p.Eye) <= LookDegrees;
        }

        public bool PressUse(PlayerController p)
        {
            var run = RunFlow.Instance;
            if (run == null || !run.Active || run.Departing || !InReach(p)) return false;
            var session = run.Session;
            if (session == null || !session.InSession || SimSync.Instance == null || SimSync.Instance.Clock.Phase != VoyagePhase.Dock) return false;
            run.RequestSign(!run.HasSigned(session.LocalId));
            return true;
        }

        // ---- what is drawn --------------------------------------------------------------------------

        public int KnivesShown
        {
            get
            {
                int n = 0;
                foreach (var k in knives.Values) if (k.Root != null && k.Root.gameObject.activeInHierarchy) n++;
                return n;
            }
        }

        // Read from what is drawn: the crew swatch the knife's UVs sit on, or in grey box the box's tint.
        public Color KnifeColourOf(int playerId)
        {
            if (!knives.TryGetValue(playerId, out Knife k) || k.Root == null || !k.Root.gameObject.activeInHierarchy) return Color.clear;
            if (k.Box != null)
            {
                k.Box.GetPropertyBlock(k.Tint);
                return k.Tint.GetColor(BaseColor);
            }
            foreach (var f in k.Filters)
            {
                Mesh mesh = f != null ? f.sharedMesh : null;
                if (mesh == null || !mesh.isReadable) continue;
                mesh.GetUVs(0, uvs);
                foreach (Vector2 uv in uvs)
                {
                    int swatch = PaletteSwap.SwatchAt(uv);
                    if (swatch >= PaletteSwap.Crew0 && swatch < PaletteSwap.Crew0 + Looks.Colours) return PaletteSwap.Swatch(swatch);
                }
            }
            return Color.clear;
        }

        public string ClockText => clock != null ? clock.text : "";

        void Update()
        {
            var run = RunFlow.Instance;
            NetSession session = run != null ? run.Session : null;
            bool live = session != null && session.InSession;

            // Knives: one per signed player, at their spot's slot, in their colour.
            gone.Clear();
            foreach (var kv in knives) if (!live || !run.HasSigned(kv.Key) || !InSession(session, kv.Key)) gone.Add(kv.Key);
            foreach (int id in gone)
            {
                if (knives[id].Root != null) Destroy(knives[id].Root.gameObject);
                knives.Remove(id);
            }
            if (live)
            {
                var tavern = Tavern.Instance;
                foreach (int id in session.PlayerIds)
                {
                    if (!run.HasSigned(id)) continue;
                    if (!knives.TryGetValue(id, out Knife k)) knives[id] = k = MakeKnife(id);
                    int slot = (tavern != null ? tavern.SpotIndexOf(id) : 0) % (SlotX.Length * SlotY.Length);
                    if (slot != k.Slot) Place(k, slot);
                    var look = LookSync.Instance != null ? LookSync.Instance.LookOf(id) : default;
                    int colour = look.Colour < Looks.Colours ? look.Colour : 0;
                    if (colour != k.ColourShown) Colour(k, colour);
                }
            }

            // The clock: the time left during the last call and the countdown, nothing otherwise.
            string text = "";
            if (live && (run.Sign == SignOnState.LastCall || run.Sign == SignOnState.Countdown))
                text = Copy.BoardClock(Mathf.CeilToInt(run.SignSecondsLeft));
            if (clock.text != text) clock.text = text;
        }

        static bool InSession(NetSession session, int id)
        {
            foreach (int p in session.PlayerIds) if (p == id) return true;
            return false;
        }

        Knife MakeKnife(int id)
        {
            var k = new Knife { Tint = new MaterialPropertyBlock() };
            k.Root = new GameObject("Knife" + id).transform;
            k.Root.SetParent(holder, false);
            Transform model = ArtLibrary.Attach("tavern_knife", k.Root);
            if (model != null)
            {
                foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    k.Filters.Add(f);
                    k.Sources.Add(f.sharedMesh);
                }
                return k;
            }
            // Grey box: a thin box from the tip out into the room.
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = "Box";
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(k.Root, false);
            g.transform.localPosition = Vector3.forward * (KnifeLengthM * 0.5f);
            g.transform.localScale = new Vector3(0.022f, 0.03f, KnifeLengthM);
            k.Box = g.GetComponent<Renderer>();
            if (avatarMat != null) k.Box.sharedMaterial = avatarMat;
            return k;
        }

        // The slot: the tip in the poster's face, handle out along the board's +z, tipped a little per slot so the
        // knives do not stand in rank.
        void Place(Knife k, int slot)
        {
            k.Slot = slot;
            k.Root.localPosition = new Vector3(SlotX[slot % SlotX.Length], SlotY[slot / SlotX.Length], 0f);
            float yaw = (slot % 2 == 0 ? -1f : 1f) * (4f + 3f * (slot % 3)), pitch = -6f + 4f * (slot % 4);
            k.Root.localRotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        void Colour(Knife k, int colour)
        {
            k.ColourShown = colour;
            if (k.Box != null)
            {
                k.Tint.SetColor(BaseColor, PaletteSwap.Swatch(PaletteSwap.Crew0 + colour));
                k.Box.SetPropertyBlock(k.Tint);
                return;
            }
            for (int i = 0; i < k.Filters.Count; i++)
                if (k.Filters[i] != null) k.Filters[i].sharedMesh = PaletteSwap.Recoloured(k.Sources[i], PaletteSwap.Crew0, PaletteSwap.Crew0 + colour);
        }
    }
}
