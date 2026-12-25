using System.Collections.Generic;
using Shipfaced.Net;
using UnityEngine;

namespace Shipfaced.Game
{
    // The pub board on the tavern floor (and the dock): "Crew wanted", and the boat's code in chalk for everyone in the room to
    // read. It stands only while there is a code to show (VoyageHud says which, or the question marks when the player hides it),
    // so a game with no code keeps the floor as it was. The board body and its model are TavernBuilder's; this draws the chalk
    // on the slate: Resources/Ui/pub_floorboard.png and the letters of pub_chalk.png, unlit like the notice board's papers.
    public sealed class CodeBoard : MonoBehaviour
    {
        // The front leaf (tavern.py LEAF_LEAN_DEG, LEAF_FOOT, SLATE_W, SLATE_H, SLATE_UP; proud of its SLATE_PROUD by 4 mm).
        const float LeanDegrees = 11f, Foot = 0.3f, SlateW = 0.89f, SlateH = 1.155f, SlateUp = 0.79f, Proud = 0.016f;
        // The code on the slate: how far above its middle, a letter's size, the space between letters, and how wide it may be.
        const float LetterM = 0.188f, Track = 0.05f, WidestM = 0.78f;
        // Read: turned to the camera within this many degrees, with letters at least this share of the screen's height.
        const float ReadDegrees = 62f, ReadHeight01 = 0.018f, CapOfEm = 0.72f, EdgeRoom01 = 0.02f;

        public static CodeBoard Instance { get; private set; }

        // The code as it is drawn now; "" while the board is away.
        public string Shown { get; private set; } = "";

        Transform body;
        MeshFilter letters;
        Collider block;

        internal void Stand(Transform board, Transform root)
        {
            Instance = this;
            body = board;
            block = board.GetComponent<Collider>();
            // The slate's face, turned as the leaf leans: +z out of it, +y up it.
            float lean = LeanDegrees * Mathf.Deg2Rad;
            Quaternion turned = board.rotation;
            Vector3 floor = board.position + Vector3.down * (TavernBuilder.FloorBoardSize.y * 0.5f);
            transform.SetParent(root, false);
            transform.position = floor + turned * new Vector3(0f, SlateUp * Mathf.Cos(lean) + Proud * Mathf.Sin(lean), Foot - SlateUp * Mathf.Sin(lean) + Proud * Mathf.Cos(lean));
            transform.rotation = turned * Quaternion.Euler(-LeanDegrees, 0f, 0f);
            board.gameObject.SetActive(false);
            var shader = Shader.Find("Sprites/Default");
            Texture2D slate = PubUi.Picture("floorboard"), chalk = PubUi.Picture("chalk");
            if (ArtLibrary.Greybox || shader == null || slate == null || chalk == null) return;
            Sheet("Slate", slate, shader, 2450, new Color(0.86f, 0.80f, 0.70f, 1f)).sharedMesh = Quad(SlateW, SlateH);
            letters = Sheet("Code", chalk, shader, 2451, new Color(1f, 0.80f, 0.38f, 1f));
            letters.transform.localPosition = new Vector3(0f, 0f, 0.002f);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        MeshFilter Sheet(string named, Texture2D picture, Shader shader, int queue, Color tint)
        {
            var g = new GameObject(named);
            g.transform.SetParent(transform, false);
            g.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);        // a sheet faces its own -z
            var r = g.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sharedMaterial = new Material(shader) { name = named, mainTexture = picture, color = tint, renderQueue = queue };
            g.SetActive(false);                                                // until there is a code
            return g.AddComponent<MeshFilter>();
        }

        static Mesh Quad(float w, float h)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            Add(verts, uvs, 0f, w, h, new Rect(0f, 0f, 1f, 1f));
            return Made(verts, uvs);
        }

        static void Add(List<Vector3> verts, List<Vector2> uvs, float x, float w, float h, Rect uv)
        {
            verts.Add(new Vector3(x - w * 0.5f, -h * 0.5f, 0f));
            verts.Add(new Vector3(x - w * 0.5f, h * 0.5f, 0f));
            verts.Add(new Vector3(x + w * 0.5f, h * 0.5f, 0f));
            verts.Add(new Vector3(x + w * 0.5f, -h * 0.5f, 0f));
            uvs.Add(new Vector2(uv.xMin, uv.yMin));
            uvs.Add(new Vector2(uv.xMin, uv.yMax));
            uvs.Add(new Vector2(uv.xMax, uv.yMax));
            uvs.Add(new Vector2(uv.xMax, uv.yMin));
        }

        static Mesh Made(List<Vector3> verts, List<Vector2> uvs)
        {
            var tris = new List<int>();
            for (int i = 0; i < verts.Count; i += 4) tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            var colours = new Color32[verts.Count];                            // Sprites/Default multiplies by these
            for (int i = 0; i < colours.Length; i++) colours[i] = new Color32(255, 255, 255, 255);
            var m = new Mesh { name = "Chalk" };
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.colors32 = colours;
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        // The code to show, "" for none.
        public void Show(string code)
        {
            if (code == Shown && body != null && body.gameObject.activeSelf == (code != "")) return;
            Shown = code;
            if (body != null) body.gameObject.SetActive(code != "");
            foreach (Transform sheet in transform) sheet.gameObject.SetActive(code != "");
            if (letters == null || code == "") return;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            float wide = PubUi.ChalkWidth(code, Track), em = Mathf.Min(LetterM, WidestM / wide), x = -wide * em * 0.5f, cell = em * PubUi.ChalkCell;
            foreach (char ch in code)
            {
                if (PubUi.ChalkLetter(ch, out Rect uv, out float step)) Add(verts, uvs, x + step * em * 0.5f, cell, cell, uv);
                x += (step + Track) * em;
            }
            if (letters.sharedMesh != null) Destroy(letters.sharedMesh);
            letters.sharedMesh = Made(verts, uvs);
        }

        // Whether someone looking through this camera can read the code off the board: all of it on the screen, turned to them,
        // large enough, and nothing and nobody of the session in front of it.
        public bool Reads(Camera cam, NetSession session, PlayerSync players)
        {
            if (cam == null || Shown == "" || letters == null || !isActiveAndEnabled) return false;
            Transform t = letters.transform;
            Vector3 middle = t.position, eye = cam.transform.position;
            if (Vector3.Angle(transform.forward, eye - middle) > ReadDegrees) return false;
            float cap = LetterM * CapOfEm * 0.5f, low = 1f, high = 0f;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    Vector3 v = cam.WorldToViewportPoint(t.TransformPoint(new Vector3(sx * WidestM * 0.5f, sy * cap, 0f)));
                    if (v.z <= 0f || v.x < EdgeRoom01 || v.x > 1f - EdgeRoom01 || v.y < EdgeRoom01 || v.y > 1f - EdgeRoom01) return false;
                    low = Mathf.Min(low, v.y);
                    high = Mathf.Max(high, v.y);
                }
            if (high - low < ReadHeight01) return false;
            if (Physics.Linecast(eye, middle, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore) && hit.collider != block) return false;
            // The other sailors are drawn without colliders, so each is looked for where it stands.
            if (session == null || players == null) return true;
            foreach (int id in session.PlayerIds)
            {
                Transform sailor = id != session.LocalId ? players.AvatarOf(id) : null;
                if (sailor == null) continue;
                for (int side = -1; side <= 1; side++)
                    if (Between(sailor.position, eye, t.TransformPoint(new Vector3(side * WidestM * 0.5f, 0f, 0f)))) return false;
            }
            return true;
        }

        // Whether someone standing at `who` hides `to` from `from`, all seen from above: both ends are lower than a sailor is tall.
        const float SailorHalfWide = 0.32f;
        internal static bool Between(Vector3 who, Vector3 from, Vector3 to)
        {
            var way = new Vector2(to.x - from.x, to.z - from.z);
            var there = new Vector2(who.x - from.x, who.z - from.z);
            float along = way.sqrMagnitude > 1e-6f ? Vector2.Dot(there, way) / way.sqrMagnitude : 0f;
            return along > 0f && along < 1f && (there - way * along).magnitude < SailorHalfWide;
        }
    }
}
