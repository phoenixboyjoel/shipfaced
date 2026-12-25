using System.Collections.Generic;
using UnityEngine;

namespace Shipfaced.Game
{
    // The menus drawn as things in a tavern: hanging signs, a chalkboard, a slate, planks, paper. Used by MenuScreen, VoicePanel
    // and VoyageHud. The pictures are Resources/Ui/pub_*.png, made by tools/blender/pub_menu; every word is drawn live, so
    // Copy can change without new pictures. Signs wear the game's own lettering (MenuFont), codes are chalk letters, and
    // everything else is Shantell Sans (Resources/Fonts).
    // Sizes are in units: 100 pixels of a 1920 x 1080 screen, smaller on a window too narrow for the settings card.
    internal static class PubUi
    {
        public static readonly Color Cream = new Color(1f, 0.91f, 0.72f), Chalk = new Color(0.97f, 0.94f, 0.855f), ChalkSoft = new Color(0.84f, 0.855f, 0.8f),
            ChalkDim = new Color(0.66f, 0.7f, 0.65f), ChalkYellow = new Color(1f, 0.8f, 0.376f), ChalkRed = new Color(1f, 0.54f, 0.44f),
            ChalkGreen = new Color(0.67f, 0.886f, 0.55f), Ink = new Color(0.227f, 0.106f, 0.047f), InkFaint = new Color(0.227f, 0.106f, 0.047f, 0.82f),
            InkRed = new Color(0.588f, 0.11f, 0.063f), InkGreen = new Color(0.125f, 0.267f, 0.078f), BlockOn = new Color(0.33f, 0.55f, 0.17f),
            BlockOff = new Color(0.77f, 0.63f, 0.415f);
        static readonly Color TextShade = new Color(0.15f, 0.055f, 0.024f, 0.85f);

        const float CardW = 17.2f;                       // the widest thing any screen draws
        public static float Unit => Mathf.Max(1f, Mathf.Min(Screen.height / 10.8f, Screen.width / CardW));   // never 0: a window can be dragged shut
        public static float ScreenW => Screen.width / Unit;
        public static float ScreenH => Screen.height / Unit;

        // A box from its middle: units from the middle of the screen, y up. FromLeft, FromRight: x from that edge, y down from
        // the top.
        public static Rect Mid(float x, float y, float w, float h) => Box(Screen.width * 0.5f + x * Unit, Screen.height * 0.5f - y * Unit, w, h);
        public static Rect FromLeft(float x, float y, float w, float h) => Box(x * Unit, y * Unit, w, h);
        public static Rect FromRight(float x, float y, float w, float h) => Box(Screen.width - x * Unit, y * Unit, w, h);
        static Rect Box(float px, float py, float w, float h) => new Rect(px - w * Unit * 0.5f, py - h * Unit * 0.5f, w * Unit, h * Unit);

        // ---- pictures ------------------------------------------------------------------------------------

        static readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>();

        public static Texture2D Picture(string name)
        {
            if (!pictures.TryGetValue(name, out Texture2D t)) pictures[name] = t = Resources.Load<Texture2D>("Ui/pub_" + name);
            return t;
        }

        public static void Draw(string name, Rect r) => Draw(name, r, Color.white);

        public static void Draw(string name, Rect r, Color tint)
        {
            Texture2D t = Picture(name);
            if (t == null) return;
            Color was = GUI.color;
            GUI.color = was * tint;
            GUI.DrawTexture(r, t);
            GUI.color = was;
        }

        // A picture stretched along one way with its ends kept as they are: `end` is each end's share of the picture, `keep` how
        // long an end is drawn, in pixels.
        public static void Stretch(string name, Rect r, float end, float keep, bool down = false)
        {
            Texture2D t = Picture(name);
            if (t == null) return;
            // Whole pixels, or a hairline of the screen behind shows at each join.
            r = new Rect(Mathf.Round(r.x), Mathf.Round(r.y), Mathf.Round(r.width), Mathf.Round(r.height));
            float length = down ? r.height : r.width;
            // A thing about as long as its picture is drawn in one piece: a sign that swings would show its joins.
            if (Mathf.Abs(length * end / keep - 1f) <= 0.2f) { GUI.DrawTexture(r, t); return; }
            // A short thing takes only as much of the middle as it is long, so its grain is not squeezed.
            float middle = Mathf.Min(1f - 2f * end, Mathf.Max(0f, length - 2f * keep) * end / keep);
            keep = Mathf.Floor(Mathf.Min(keep, length * 0.5f));
            for (int i = 0; i < 3; i++)
            {
                float a = i == 0 ? 0f : i == 1 ? keep : length - keep, b = i == 0 ? keep : i == 1 ? length - keep : length;
                float u = i == 0 ? 0f : i == 1 ? end : 1f - end, v = i == 0 ? end : i == 1 ? end + middle : 1f;
                if (b - a <= 0f) continue;
                if (down) GUI.DrawTextureWithTexCoords(new Rect(r.x, r.y + a, r.width, b - a), t, new Rect(0f, 1f - v, 1f, v - u));
                else GUI.DrawTextureWithTexCoords(new Rect(r.x + a, r.y, b - a, r.height), t, new Rect(u, 0f, v - u, 1f));
            }
        }

        // Rope hanging straight down at x, from one height to another (pixels).
        public static void Rope(float x, float from, float to, float thick = 1f)
        {
            Texture2D t = Picture("rope");
            if (t == null || to <= from) return;
            float w = 0.4f * thick * Unit, whole = 4f * thick * Unit;
            for (float y = from; y < to; y += whole)
            {
                float part = Mathf.Min(whole, to - y) / whole;
                GUI.DrawTextureWithTexCoords(new Rect(x - w * 0.5f, y, w, whole * part), t, new Rect(0f, 1f - part, 1f, part));
            }
        }

        // A wooden board as wide as asked, 0.92 units tall at size 1.
        public static void Plank(Rect r)
        {
            float k = r.height / 0.92f;
            Stretch("plank", Around(r, 0.45f * k, 0.44f * k), 0.13f, 8.8f * 0.13f * k);
        }

        // A sheet of paper with a nail at its top, as tall as asked.
        public static void Paper(Rect r)
        {
            float k = r.width / 5.2f;
            Stretch("docket", Around(r, 0.4f * k, 0.4f * k), 0.24f, 3.8f * 0.24f * k, true);
        }

        public static Rect Around(Rect r, float x, float y) => new Rect(r.x - x, r.y - y, r.width + 2f * x, r.height + 2f * y);

        // ---- words ---------------------------------------------------------------------------------------

        static Font bold, extraBold;
        static readonly Dictionary<int, GUIStyle> styles = new Dictionary<int, GUIStyle>();

        static GUIStyle Style(float units, bool heavy, TextAnchor anchor, bool wrap, float shrink = 1f)
        {
            int size = Mathf.Max(6, Mathf.RoundToInt(units * Unit * shrink));
            int key = size * 64 + (int)anchor * 4 + (heavy ? 2 : 0) + (wrap ? 1 : 0);
            if (styles.TryGetValue(key, out GUIStyle s)) return s;
            if (styles.Count > 200) styles.Clear();       // a window dragged through every size
            if (bold == null) bold = Resources.Load<Font>("Fonts/ShantellSans-Bold");
            if (extraBold == null) extraBold = Resources.Load<Font>("Fonts/ShantellSans-ExtraBold");
            s = new GUIStyle { fontSize = size, alignment = anchor, wordWrap = wrap, clipping = TextClipping.Overflow, richText = false };
            Font f = heavy ? extraBold : bold;
            if (f != null) s.font = f;
            s.normal.textColor = Color.white;
            return styles[key] = s;
        }

        static readonly GUIContent content = new GUIContent();

        static GUIContent Content(string text)
        {
            content.text = text;
            return content;
        }

        public static float Width(string text, float size, bool heavy = false) =>
            string.IsNullOrEmpty(text) ? 0f : Style(size, heavy, TextAnchor.MiddleLeft, false).CalcSize(Content(text)).x;

        // The colour to give IMGUI for words that should be seen in this one. With the project in linear colour it takes a word's
        // colour as gamma, turns it to linear and draws that as it is, so every colour came out darker (seen in the build,
        // Dec 25). Pictures are not touched by this: GUI.color is drawn as given.
        public static Color OfWords(Color c) => QualitySettings.activeColorSpace != ColorSpace.Linear ? c
            : new Color(Mathf.LinearToGammaSpace(c.r), Mathf.LinearToGammaSpace(c.g), Mathf.LinearToGammaSpace(c.b), c.a);

        // Words in Shantell Sans, made smaller when they would not fit the box: one line by its width, wrapped by its height.
        public static void Text(Rect r, string text, float size, Color colour, TextAnchor anchor = TextAnchor.MiddleCenter, bool heavy = false,
            bool shaded = false, bool wrap = false)
        {
            if (string.IsNullOrEmpty(text) || Event.current.type != EventType.Repaint) return;
            GUIStyle s = Style(size, heavy, anchor, wrap);
            float shrink = 1f;
            if (!wrap)
            {
                float wide = s.CalcSize(Content(text)).x;
                if (wide > r.width) shrink = r.width / wide;
            }
            else for (int i = 0; i < 8 && s.CalcHeight(Content(text), r.width) > r.height; i++) s = Style(size, heavy, anchor, true, shrink *= 0.92f);
            if (shrink < 1f) s = Style(size, heavy, anchor, wrap, shrink);
            Color was = GUI.contentColor;
            if (shaded)
            {
                // A dark edge all round, a little heavier below: painted words on wood.
                float o = Mathf.Max(1f, 0.028f * Unit);
                GUI.contentColor = OfWords(TextShade);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI * 0.25f;
                    GUI.Label(new Rect(r.x + Mathf.Cos(a) * o, r.y + Mathf.Sin(a) * o + o * 0.5f, r.width, r.height), text, s);
                }
            }
            GUI.contentColor = OfWords(colour);
            GUI.Label(r, text, s);
            GUI.contentColor = was;
        }

        // A key as a cap with a letter in it, from its left edge; returns how wide it is.
        public static float Key(float x, float midY, string key, float size, Color colour, bool shaded)
        {
            float h = size * Unit, w = Mathf.Max(h, Width(key, size * 0.72f, true) + 0.24f * Unit);
            var r = new Rect(x, midY - h * 0.5f, w, h);
            float room = h * 0.0625f / 0.48f * 0.6f;
            if (shaded)
            {
                Color was = GUI.color;
                GUI.color = was * TextShade;
                Stretch("key", Around(new Rect(r.x, r.y + 0.03f * Unit, r.width, r.height), room + 0.025f * Unit, room + 0.025f * Unit), 0.3f, h * 0.36f);
                GUI.color = was;
            }
            Color before = GUI.color;
            GUI.color = before * colour;
            Stretch("key", Around(r, room, room), 0.3f, h * 0.36f);
            GUI.color = before;
            Text(r, key, size * 0.72f, colour, TextAnchor.MiddleCenter, true, shaded);
            return w;
        }

        // A line of Copy that may begin with the key that does it ("E: open the chest"): the key as a cap, then the words, in the
        // middle of the box. A line with no key is just words.
        public static void Keyed(Rect r, string line, float size, Color colour, bool shaded = true, bool heavy = false)
        {
            if (string.IsNullOrEmpty(line)) return;
            SplitKey(line, out string key, out string rest);
            if (key == "") { Text(r, rest, size, colour, TextAnchor.MiddleCenter, heavy, shaded); return; }
            float cap = size * 1.32f, gap = 0.16f * Unit, wide = Mathf.Max(cap * Unit, Width(key, cap * 0.72f, true) + 0.24f * Unit) + gap + Width(rest, size, heavy);
            float shrink = Mathf.Min(1f, r.width / wide), x = r.center.x - wide * shrink * 0.5f;
            x += Key(x, r.center.y, key, cap * shrink, colour, shaded) + gap * shrink;
            Text(new Rect(x, r.y, r.xMax - x + Unit, r.height), rest, size * shrink, colour, TextAnchor.MiddleLeft, heavy, shaded);
        }

        // How wide Keyed draws it, in units.
        public static float KeyedWidth(string line, float size)
        {
            SplitKey(line, out string key, out string rest);
            float words = Width(rest, size) / Unit;
            return key == "" ? words : words + 0.16f + Mathf.Max(size * 1.32f, Width(key, size * 1.32f * 0.72f, true) / Unit + 0.24f);
        }

        // "E: open the chest" is the key E and its words. Only a short first word before the colon counts as a key.
        internal static void SplitKey(string line, out string key, out string rest)
        {
            int cut = line.IndexOf(": ", System.StringComparison.Ordinal);
            bool keyed = cut > 0 && cut <= 5 && line.IndexOf(' ') > cut;
            key = keyed ? line.Substring(0, cut) : "";
            rest = keyed ? line.Substring(cut + 2) : line;
        }

        // ---- chalk letters -------------------------------------------------------------------------------

        // pub_chalk.png (tools/blender/pub_menu/textures.py): eight letters across, each 0.875 of its cell, and how far to step
        // after each, in letter sizes.
        const string ChalkLetters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789?";
        const int ChalkCols = 8, ChalkRows = 5;
        internal const float ChalkCell = 256f / 224f;
        static readonly float[] ChalkStep =
        {
            0.78f, 0.633f, 0.615f, 0.721f, 0.677f, 0.594f, 0.818f, 0.715f, 0.565f, 0.648f, 0.694f, 0.536f, 1.05f, 0.801f, 0.746f, 0.642f, 0.784f, 0.756f, 0.578f,
            0.625f, 0.689f, 0.714f, 1.005f, 0.672f, 0.626f, 0.65f, 0.7f, 0.467f, 0.7f, 0.7f, 0.7f, 0.629f, 0.7f, 0.7f, 0.7f, 0.7f, 0.541f,
        };

        // Where a letter is in the picture; false when it has none (a space).
        internal static bool ChalkLetter(char ch, out Rect uv, out float step)
        {
            int i = ChalkLetters.IndexOf(ch);
            uv = i < 0 ? default : new Rect(i % ChalkCols / (float)ChalkCols, 1f - (i / ChalkCols + 1) / (float)ChalkRows, 1f / ChalkCols, 1f / ChalkRows);
            step = i < 0 ? 0.35f : ChalkStep[i];
            return i >= 0;
        }

        internal static float ChalkWidth(string text, float track)
        {
            float w = -track;
            foreach (char ch in text) { ChalkLetter(ch, out _, out float step); w += step + track; }
            return w;
        }

        // Chalk letters about a middle point, made smaller to fit maxWidth (pixels).
        public static void ChalkText(Vector2 middle, string text, float size, Color colour, float track, float maxWidth)
        {
            Texture2D t = Picture("chalk");
            if (string.IsNullOrEmpty(text)) return;
            float em = size * Unit, wide = ChalkWidth(text, track) * em;
            if (wide > maxWidth) { em *= maxWidth / wide; wide = maxWidth; }
            if (t == null) { Text(new Rect(middle.x - maxWidth * 0.5f, middle.y - em, maxWidth, em * 2f), text, size * 0.8f, colour, TextAnchor.MiddleCenter, true); return; }
            Color was = GUI.color;
            GUI.color = was * colour;
            float x = middle.x - wide * 0.5f, cell = em * ChalkCell;
            foreach (char ch in text)
            {
                bool has = ChalkLetter(ch, out Rect uv, out float step);
                if (has) GUI.DrawTextureWithTexCoords(new Rect(x + step * em * 0.5f - cell * 0.5f, middle.y - cell * 0.5f, cell, cell), t, uv);
                x += (step + track) * em;
            }
            GUI.color = was;
        }

        // ---- signs ---------------------------------------------------------------------------------------

        public enum SignLook { Hanging, Picked, Off }
        const float Close = 0.86f, LettersMiddle = 0.55f;       // letters set close; the middle of a capital in its tile

        // A hanging sign with a word on it. Picked: honey wood, foaming letters, the player's knife stuck in its end, swinging a
        // little toward you. Off: dark and crooked, with a note saying why.
        public static void Sign(Rect r, string word, SignLook look, string note = "", float letters = 1.22f, string keyCap = "")
        {
            if (Event.current.type != EventType.Repaint) return;
            Matrix4x4 m = GUI.matrix;
            bool picked = look == SignLook.Picked, off = look == SignLook.Off;
            float k = r.height / 1.32f, tilt = picked ? -1.6f + 0.7f * Mathf.Sin(Time.unscaledTime * 2.6f) : off ? 2.2f : (word.Length * 37 % 5 - 2) * 0.4f;
            GUIUtility.RotateAroundPivot(tilt, new Vector2(r.center.x, r.y));
            if (picked) GUIUtility.ScaleAroundPivot(Vector2.one * 1.07f, r.center);
            string picture = picked ? "sign_hot" : off ? "sign_off" : "sign";
            // The straps and the ragged ends keep their shape on a sign of any length.
            Stretch(picture, picked ? Around(r, 0.55f * k, 0.52f * k) : Around(r, 0.5f * k, 0.54f * k), 0.22f, (picked ? 6.4f : 6f) * 0.22f * k);
            string big = word.ToUpperInvariant();
            bool noted = off && note != "";
            // The picked word is a little larger. A sign with a note has its word to the left and the note beside it.
            float cap = keyCap != "" ? 1.25f : noted ? 1.25f : 0f, room = r.width - (1.36f + cap) * k, em = letters * (picked ? 1.1f : 1f) * k;
            var words = new Rect(r.x + 0.68f * k, r.y, room, r.height);
            if (MenuFont.Ready)
            {
                float tall = em * MenuFont.TileOfEm, wide = MenuFont.Width(big, tall, picked, Close);
                if (wide > room) { tall *= room / wide; wide = room; }
                Color was = GUI.color;
                if (off) GUI.color = was * new Color(0.62f, 0.47f, 0.36f, 1f);
                MenuFont.Draw(words.center.x - wide * 0.5f, words.center.y - tall * LettersMiddle, tall, big, picked, Close);
                GUI.color = was;
            }
            else Text(words, big, letters * 0.7f, off ? ChalkDim : Cream, TextAnchor.MiddleCenter, true, true);
            if (keyCap != "") Key(r.xMax - (0.68f + 1.0f) * k, r.center.y, keyCap, 0.58f * k / Unit, Cream, true);
            if (picked) Knife(new Vector2(r.xMax - 0.30f * k, r.y + 0.36f * k), k);
            if (noted)
            {
                var paper = new Rect(r.xMax - 1.66f * k, r.y + 0.22f * k, 1.75f * k, 1.1f * k);
                GUIUtility.RotateAroundPivot(-6f, paper.center);
                Draw("note", Around(paper, 0.35f * k, 0.35f * k));
                Text(new Rect(paper.x + 0.12f * k, paper.y + 0.2f * k, paper.width - 0.24f * k, paper.height - 0.26f * k), note, 0.36f * k / Unit, Ink, TextAnchor.MiddleCenter, true, false, true);
            }
            GUI.matrix = m;
        }

        // The player's knife, its point at `tip`.
        public static void Knife(Vector2 tip, float k = 1f, bool row = false)
        {
            float s = 2.4f * k;
            Draw(row ? "knife_row" : "knife", new Rect(tip.x - s * 0.5f, tip.y - s * 0.5f, s, s));
        }

        // ---- ink on paper --------------------------------------------------------------------------------

        // A slider: an inked groove, the drink up to the value, a tankard for a knob. Dragging and clicking are GUI's own.
        static GUIStyle grooveStyle, knobStyle;

        public static float Slider(Rect r, float value, float from, float to, float k = 1f)
        {
            grooveStyle ??= new GUIStyle();
            knobStyle ??= new GUIStyle();
            float knob = 0.5f * k * Unit;
            knobStyle.fixedWidth = knob;
            knobStyle.fixedHeight = r.height;
            float now = GUI.HorizontalSlider(r, value, from, to, grooveStyle, knobStyle);
            if (Event.current.type != EventType.Repaint) return now;
            float h = 0.22f * k * Unit, u = Mathf.InverseLerp(from, to, now), at = r.x + knob * 0.5f + (r.width - knob) * u;
            var groove = new Rect(r.x, r.center.y - h * 0.5f, r.width, h);
            Stretch("groove", groove, 0.12f, h * 0.55f);
            if (u > 0.01f) Stretch("drink", new Rect(groove.x, groove.y, at - groove.x, h), 0.12f, h * 0.55f);
            float s = 0.62f * k * Unit;
            Draw("knob", new Rect(at - s * 0.46f, groove.center.y - s * 0.5f, s, s));
            return now;
        }

        // A line of dots from one x to another, as on a menu card.
        public static void Dots(float from, float to, float y)
        {
            Texture2D t = Picture("dot");
            if (t == null || Event.current.type != EventType.Repaint) return;
            float step = 0.17f * Unit, s = 0.06f * Unit;
            Color was = GUI.color;
            GUI.color = was * Ink;
            for (float x = from; x < to; x += step) GUI.DrawTexture(new Rect(x - s * 0.5f, y - s * 0.5f, s, s), t);
            GUI.color = was;
        }

        // A red pen's ring round a word.
        public static void Ring(Rect word)
        {
            var r = Around(word, 0.17f * Unit, 0f);
            float shape = r.width / r.height;
            string name = shape < 2.2f ? "ring_s" : shape < 3.8f ? "ring_m" : "ring_l";
            float px = name == "ring_s" ? 1.34f / 1.04f : name == "ring_m" ? 2.2f / 1.9f : 3.34f / 3.04f, py = 0.94f / 0.64f;
            Draw(name, new Rect(r.center.x - r.width * px * 0.5f, r.center.y - r.height * py * 0.5f, r.width * px, r.height * py));
        }
    }

    // Which thing on a screen is picked, by mouse, arrow keys, or W, A, S, D and E. The screen draws its things in order through
    // Item, which says when one is chosen. Keys are taken in Update and used in the next OnGUI, so the key that closes a
    // screen is never seen by the game under it. A resting mouse does not fight the keys: only moving it picks.
    internal sealed class Picker
    {
        public int At { get; private set; }
        public bool Moved { get; private set; }          // the pick changed since the last frame was drawn
        const int Most = 32;
        const float FirstRepeat = 0.38f, NextRepeat = 0.07f;
        // For this long after a screen changes nothing on it can be chosen: the second half of a double click or a double tap
        // must not land on whatever hangs in the same place now (Quit under Leave, Cancel under Join).
        public const float Settle = 0.45f;

        readonly bool[] can = new bool[Most];
        int count, drawn, shownAt = -1;
        int step, side;
        bool press, pressNow;
        int sideNow, pressFrame = -1;
        float stepAgain = float.PositiveInfinity, sideAgain = float.PositiveInfinity, settling;
        int keysAt;                        // where the keys last left the pick
        Vector2 mouse;
        bool mouseMoved, mouseKnown;

        public void Reset(int at = 0)
        {
            At = keysAt = at;
            count = drawn = 0;
            shownAt = -1;
            step = side = sideNow = 0;
            press = pressNow = false;
            mouseKnown = false;
            Wait();
        }

        // Nothing can be chosen for a moment, and a key that is already down does not repeat into the new screen.
        public void Wait()
        {
            stepAgain = sideAgain = float.PositiveInfinity;
            settling = Settle;
        }

        // The pick goes back to the first thing, with nothing to wait for: Enter may come right after the last letter.
        public void First() => At = keysAt = 0;

        // From Update, while the screen is up and nobody is typing in it.
        public void ReadKeys()
        {
            step += Held(KeyCode.S, KeyCode.DownArrow, KeyCode.W, KeyCode.UpArrow, ref stepAgain);
            side += Held(KeyCode.D, KeyCode.RightArrow, KeyCode.A, KeyCode.LeftArrow, ref sideAgain);
            press |= Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
        }

        static int Held(KeyCode up, KeyCode upToo, KeyCode down, KeyCode downToo, ref float again)
        {
            int down1 = (Input.GetKeyDown(up) || Input.GetKeyDown(upToo) ? 1 : 0) - (Input.GetKeyDown(down) || Input.GetKeyDown(downToo) ? 1 : 0);
            if (down1 != 0) { again = Time.unscaledTime + FirstRepeat; return down1; }
            int held = (Input.GetKey(up) || Input.GetKey(upToo) ? 1 : 0) - (Input.GetKey(down) || Input.GetKey(downToo) ? 1 : 0);
            if (held == 0 || Time.unscaledTime < again) return 0;
            again = Time.unscaledTime + NextRepeat;
            return held;
        }

        // The same, for a film (MenuFilm) and for a screen that is typed in and reads its own key events. There Enter chooses what the keys picked, not
        // what the mouse happens to have crossed: with a code typed it always joins.
        public void Step(int by) => step += by;
        public void Side(int by) => side += by;
        public void Press()
        {
            At = keysAt;
            press = true;
        }

        public void Begin()
        {
            Event e = Event.current;
            if (step != 0) { Move(step); step = 0; }
            press &= settling <= 0f;
            if (press || side != 0)
            {
                pressNow = press;
                sideNow = side;
                pressFrame = Time.frameCount;
                press = false;
                side = 0;
            }
            else if (pressFrame != Time.frameCount) { pressNow = false; sideNow = 0; }
            drawn = 0;
            if (e.type != EventType.Repaint) return;
            settling -= Mathf.Min(Time.unscaledDeltaTime, 0.05f);        // seconds of it seen: a frame that hangs is one frame
            mouseMoved = mouseKnown && GUIUtility.hotControl == 0 && (e.mousePosition - mouse).sqrMagnitude > 1f;
            mouse = e.mousePosition;
            mouseKnown = true;
        }

        void Move(int by)
        {
            if (count == 0) return;
            int way = by > 0 ? 1 : -1;
            for (int n = Mathf.Abs(by); n > 0; n--)
                for (int i = 1; i <= count; i++)
                {
                    int to = ((At + way * i) % count + count) % count;
                    if (!can[to]) continue;
                    At = keysAt = to;
                    break;
                }
        }

        // The next thing on the screen, where the mouse finds it. True when it was just chosen, by a click or a key. click is
        // false for a thing with its own clicks inside (a slider).
        public bool Item(Rect r, bool enabled, out bool picked, bool click = true)
        {
            int id = drawn++;
            if (id < Most) can[id] = enabled;
            Event e = Event.current;
            bool over = enabled && r.Contains(e.mousePosition);
            if (over && (e.type == EventType.Repaint && mouseMoved || e.type == EventType.MouseDown)) At = id;
            picked = At == id && enabled;
            if (picked && pressNow) { pressNow = false; return true; }
            if (!click || !over || e.type != EventType.MouseDown || e.button != 0 || settling > 0f) return false;
            e.Use();
            return true;
        }

        // How far the picked thing's value was nudged: -1, 0 or 1. Ask once, right after Item.
        public int Nudge(bool picked)
        {
            if (!picked || sideNow == 0) return 0;
            int by = sideNow > 0 ? 1 : -1;
            sideNow = 0;
            return by;
        }

        public void End()
        {
            count = Mathf.Min(drawn, Most);
            if (Event.current.type != EventType.Repaint) return;
            if (count > 0 && (At >= count || !can[At])) { if (At >= count) At = count - 1; if (!can[At]) Move(1); }
            Moved = shownAt >= 0 && At != shownAt;
            shownAt = At;
        }
    }
}
