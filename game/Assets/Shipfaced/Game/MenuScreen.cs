using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // The menu (whenever this window is not in a session) and the settings panel (from the menu, or RunFlow.SettingsKey in
    // play). OnGUI, primitives and text only; every word comes from Copy.
    //   menu      Host (on Steam, friends come by the boat's code or an invite; on this network when Steam is not there), Join
    //             (one field for the host's five-character code; a Steam ID is taken too), Settings and Quit. LAN (host or
    //             join by address) shows only without Steam or with -lan, so nobody with Steam ever meets an address. A
    //             reason line says why the last session ended when it was not the player's choice, and a
    //             failure line says why a button just did nothing. While a join is on its way (looking for the code, answering
    //             an invite, connecting) or waiting for a crew at sea to reach port: a line saying which, and Cancel.
    //             Without Steam (not running, failed to start, or -nosteam) the code field is disabled and says so.
    //   settings  horizon lock 0 to 100, slosh on me (the local stagger scale), field of view, camera shake and the wobble's
    //             comfort (full, reduced, off: GameSettings.StepWobble), applied
    //             live (GameSettings is read every frame) and saved when the panel closes; in a session also Leave.
    // Host, Join, HostSteam and JoinSteam are what the buttons call; scenarios call them too.
    public sealed class MenuScreen : MonoBehaviour
    {
        internal NetSession Session;
        internal RunFlow Run;

        public string Address = "127.0.0.1";
        public string SteamId = "";
        public string TypedCode = "";      // the code field; starts as the last code that worked, to get back in after a crash
        // Why the last button press did nothing; "" when it worked.
        public string FailureText { get; private set; } = "";
        // Whether the Steam buttons can work (SteamLobby.SteamAvailable), and what the last drawn menu actually showed.
        public bool SteamButtonsEnabled => SteamLobby.SteamAvailable;
        public bool SteamButtonsDrawnEnabled { get; private set; }
        public string SteamNoticeShown { get; private set; } = "";

        public bool Visible => Run.Active && (Run.Current == RunFlow.View.Menu || Run.Current == RunFlow.View.Joining);
        public bool SettingsVisible => Run.Active && Run.SettingsOpen;

        public void Host() => Started(Session.HostLan());
        public void Join(string address) { Address = address; Started(Session.JoinLan(address)); }
        public void HostSteam()
        {
            bool ok = Session.HostSteam();
            Started(ok);
        }
        // What was typed in the join field: a code, or (the fallback the host's screen offers) a Steam ID.
        public void JoinTyped(string typed)
        {
            if (JoinCode.IsSteamId(typed)) { JoinSteam(typed.Trim()); return; }
            Run.ClearEndReason();
            FailureText = "";
            SteamLobby.Instance.JoinByCode(typed);
        }
        public void JoinSteam(string steamId) { SteamId = steamId; Started(Session.JoinSteam(steamId)); }

        void Started(bool ok)
        {
            Run.ClearEndReason();
            FailureText = ok ? "" : Copy.StartFailure(Session.LastStartFailure);
        }

        // While the menu is up, a normal launch starts Steam so invites accepted from the overlay arrive: at once if the Steam
        // client is running, else as soon as it is started and has settled (SteamLobby.MenuInit decides, every frame: the
        // client check itself runs every few seconds, Steam already up or an init that failed answers at once, and
        // automated runs and -nosteam always say no). Launching straight into an invite (+connect_lobby on the command
        // line) is deferred until the game has its own Steam app id.
        void Start() => TypedCode = GameSettings.LastCode;

        void Update()
        {
            if (Visible) SteamLobby.MenuInit(SteamLobby.Automated);
            else page = Page.Front;
            // A code that led to a crew is kept for next time.
            var lobby = SteamLobby.Instance;
            string code = lobby != null && (lobby.Waiting || Session.InSession && !Session.IsHost && Session.OnSteam) ? lobby.Code : "";
            if (code != "" && code != GameSettings.LastCode) GameSettings.LastCode = TypedCode = code;
        }

        void OnGUI()
        {
            if (!Run.Active) return;
            GUI.depth = -10;   // over the HUD and prompts
            Ui.Begin();
            if (Run.SettingsOpen) { DrawSettings(); return; }
            if (Visible) DrawMenu();
        }

        // The menu's pages: the front (Host, Join, Settings, Quit, and a small LAN), and one step further for Join and LAN.
        enum Page { Front, Join, Lan }
        Page page;
        const string CodeField = "code";
        bool focusCode;
        static bool? lanArg;
        static bool LanArg => lanArg ??= System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-lan") >= 0;
        int hovered = -1, hoveredNow;

        void DrawMenu()
        {
            if (Event.current.type == EventType.Repaint) hoveredNow = -1;
            float left = Ui.S(90f), w = Ui.S(640f);
            Ui.Band(new Rect(0f, 0f, left + w + Ui.S(60f), Screen.height));
            // The title: the drawn logo when there is one, else tilted text with a hard shadow.
            if (MenuFont.Logo != null)
            {
                float lw = Ui.S(720f);
                GUI.DrawTexture(new Rect(left - Ui.S(40f), Ui.S(30f), lw, lw * MenuFont.Logo.height / MenuFont.Logo.width), MenuFont.Logo);
            }
            else
            {
                var titleAt = new Rect(left, Ui.S(70f), Ui.S(1000f), Ui.S(120f));
                Matrix4x4 m = GUI.matrix;
                GUIUtility.RotateAroundPivot(-3f, new Vector2(titleAt.x, titleAt.center.y));
                Ui.Shadowed(titleAt, Copy.GameTitle, Ui.BigTitle, Ui.S(5f));
                GUI.matrix = m;
            }
            string problem = Run.EndReasonText != "" ? Run.EndReasonText : FailureText != "" ? FailureText : Run.NoticeText;
            Ui.Text(new Rect(left, Ui.S(246f), w, Ui.S(50f)), problem, Ui.WarningLeft);

            float y = Ui.S(300f), row = Ui.S(84f);
            bool steam = SteamButtonsEnabled;
            var lobby = SteamLobby.Instance;
            bool answering = lobby != null && lobby.JoiningFromInvite, waiting = lobby != null && lobby.Waiting;
            bool can = GUI.enabled && !answering;
            SteamButtonsDrawnEnabled = can && steam;
            SteamNoticeShown = steam ? "" : Copy.SteamNotRunning;

            if (Run.Current == RunFlow.View.Joining)
            {
                Ui.Text(new Rect(left, y, w, Ui.S(40f)), Session.OnSteam ? Copy.JoiningFriend : Copy.Joining(Address), Ui.Body);
                if (Big(new Rect(left, y + Ui.S(50f), w, row), Copy.CancelButton, true, 0)) Session.Leave();
                EndHover();
                return;
            }
            if (answering || waiting)
            {
                string line = waiting ? Copy.WaitingForPort(lobby.Code) : lobby.SearchingCode != "" ? Copy.LookingFor(lobby.SearchingCode) : Copy.AnsweringInvite;
                Ui.Text(new Rect(left, y, w, Ui.S(40f)), line, Ui.Body);
                if (waiting) { Ui.Text(new Rect(left, y + Ui.S(40f), w, Ui.S(34f)), Copy.WaitingForPortNote, Ui.Small); y += Ui.S(36f); }
                if (Big(new Rect(left, y + Ui.S(50f), w, row), Copy.CancelButton, true, 0)) lobby.CancelJoin();
                EndHover();
                return;
            }

            switch (page)
            {
                case Page.Front:
                    // Host is Steam's: friends come by the boat's code. Without Steam it hosts on this network, and says so.
                    if (Big(new Rect(left, y, w, row), Copy.HostButton, can, 0)) { if (steam) HostSteam(); else Host(); }
                    if (!steam) { Ui.Text(new Rect(left, y + row - Ui.S(10f), w, Ui.S(28f)), Copy.HostWithoutSteam, Ui.WarningLeft); y += Ui.S(22f); }
                    if (Big(new Rect(left, y + row, w, row), Copy.JoinButton, can, 1)) { page = Page.Join; focusCode = true; }
                    if (Big(new Rect(left, y + 2f * row, w, row), Copy.SettingsButton, true, 2)) Run.SettingsOpen = true;
                    if (Big(new Rect(left, y + 3f * row, w, row), Copy.QuitButton, true, 3)) Application.Quit();
                    if ((!steam || LanArg) && Big(new Rect(left, y + 4f * row + Ui.S(10f), w, Ui.S(50f)), Copy.LanButton, can, 4, 66f)) page = Page.Lan;
                    break;
                case Page.Join:
                    // join-look draws the page as it looks with Steam running; joining still needs Steam itself.
                    bool drawSteam = steam || joinPageForPicture;
                    Ui.Text(new Rect(left, y, w, Ui.S(34f)), drawSteam ? Copy.JoinCodeHint : Copy.SteamNotRunning, drawSteam ? Ui.Body : Ui.WarningLeft);
                    bool was = GUI.enabled;
                    // Enter joins; read before the field, which would take the key.
                    bool enter = Event.current.type == EventType.KeyDown && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
                    if (enter) Event.current.Use();
                    GUI.enabled = can && drawSteam;
                    GUI.SetNextControlName(CodeField);
                    TypedCode = GUI.TextField(new Rect(left, y + Ui.S(44f), Ui.S(330f), Ui.S(76f)), TypedCode, 24, Ui.CodeField).ToUpperInvariant();
                    // Ready to type, with the old code selected so typing replaces it.
                    if (focusCode && Event.current.type == EventType.Repaint)
                    {
                        if (GUI.GetNameOfFocusedControl() != CodeField) GUI.FocusControl(CodeField);
                        else { ((TextEditor)GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl)).SelectAll(); focusCode = false; }
                    }
                    GUI.enabled = was;
                    Ui.Text(new Rect(left, y + Ui.S(128f), w, Ui.S(28f)), Copy.JoinCodeNote, Ui.Small);
                    y += Ui.S(166f);
                    if ((Big(new Rect(left, y, w, row), Copy.JoinButton, can && drawSteam, 0) || enter) && can && steam) JoinTyped(TypedCode);
                    y += row + Ui.S(10f);
                    if (Big(new Rect(left, y, w, row), Copy.BackButton, true, 1)) page = Page.Front;
                    break;
                default:
                    // The same network, by address: no Steam needed.
                    if (Big(new Rect(left, y, w, row), Copy.HostButton, can, 0)) { page = Page.Front; Host(); }
                    Ui.Text(new Rect(left, y + row - Ui.S(10f), w, Ui.S(28f)), Copy.HostHint, Ui.Small);
                    y += row + Ui.S(36f);
                    Ui.Text(new Rect(left, y, w, Ui.S(28f)), Copy.JoinHint, Ui.Small);
                    Address = GUI.TextField(new Rect(left, y + Ui.S(30f), Ui.S(380f), Ui.S(44f)), Address, 64, Ui.Field);
                    y += Ui.S(80f);
                    if (Big(new Rect(left, y, w, row), Copy.JoinButton, can, 1)) { page = Page.Front; Join(Address.Trim()); }
                    y += row + Ui.S(10f);
                    if (Big(new Rect(left, y, w, row), Copy.BackButton, true, 2)) page = Page.Front;
                    break;
            }
            EndHover();
        }

        // The join page with a code in its field, as drawn with Steam running (the join-look scenario).
        internal void ShowJoinPageForPicture(string code) { page = Page.Join; TypedCode = code; joinPageForPicture = true; }
        bool joinPageForPicture;

        // A tick when the pointer moves onto another word.
        void EndHover()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (hoveredNow != hovered && hoveredNow >= 0 && Camera.main != null)
                CodeSounds.PlayAt(CodeSounds.Hollow, Camera.main.transform.position, 0.12f);
            hovered = hoveredNow;
        }

        // One big word of the menu: it grows, tilts and brightens under the pointer, and a click on it returns true.
        bool Big(Rect r, string text, bool enabled, int id, float size = 128f)
        {
            Event e = Event.current;
            bool drawn = MenuFont.Ready;
            float tall = Ui.S(size);
            string word = drawn ? text.ToUpperInvariant() : text;
            float wide = drawn ? MenuFont.Width(word, tall) : Ui.BigButton.CalcSize(new GUIContent(text)).x + Ui.S(30f);
            var hit = new Rect(r.x, r.y, Mathf.Min(r.width, wide), r.height);
            bool over = enabled && hit.Contains(e.mousePosition);
            if (over && e.type == EventType.Repaint) hoveredNow = id;
            Matrix4x4 m = GUI.matrix;
            Color content = GUI.contentColor, colour = GUI.color;
            if (over)
            {
                var pivot = new Vector2(r.x, r.center.y);
                GUIUtility.ScaleAroundPivot(Vector2.one * 1.14f, pivot);
                GUIUtility.RotateAroundPivot(2.5f * Mathf.Sin(Time.unscaledTime * 9f) - 1.5f, pivot);
            }
            if (drawn)
            {
                GUI.color = !enabled ? new Color(1f, 1f, 1f, 0.35f) : over ? Color.white : new Color(0.86f, 0.86f, 0.86f, 1f);
                MenuFont.Draw(r.x, r.center.y - tall * 0.5f, tall, word, over ? Time.unscaledTime : 0f);
            }
            else
            {
                GUI.contentColor = !enabled ? new Color(1f, 1f, 1f, 0.35f) : over ? new Color(1f, 0.85f, 0.35f) : Color.white;
                Ui.Shadowed(r, over ? "> " + text : text, Ui.BigButton, Ui.S(3f));
            }
            GUI.contentColor = content;
            GUI.color = colour;
            GUI.matrix = m;
            if (over && e.type == EventType.MouseDown && e.button == 0)
            {
                e.Use();
                if (Camera.main != null) CodeSounds.PlayAt(CodeSounds.Thump, Camera.main.transform.position, 0.3f);
                return true;
            }
            return false;
        }

        // The settings panel, with room at its right for the voice panel (VoicePanel).
        internal const float SettingsWidth = 640f;
        internal static float SettingsLeft => (Screen.width - Ui.S(SettingsWidth + 20f + VoicePanel.Width)) * 0.5f;

        void DrawSettings()
        {
            Ui.Shade();
            float w = Ui.S(SettingsWidth), h = Ui.S(570f);   // 520, and 50 for the wobble button and the space above it
            GUILayout.BeginArea(new Rect(SettingsLeft, (Screen.height - h) * 0.5f, w, h), Ui.Panel);
            Ui.Line(Copy.SettingsTitle, Ui.Heading);
            GUILayout.Space(Ui.S(8f));

            int lockPct = Mathf.RoundToInt(GameSettings.HorizonLock01 * 100f);
            Ui.Line(Copy.HorizonLock(lockPct), Ui.Body);
            GameSettings.HorizonLock01 = Mathf.Round(GUILayout.HorizontalSlider(lockPct, 0f, 100f)) / 100f;
            GUILayout.Space(Ui.S(10f));

            Ui.Line(Copy.SloshOnMe(GameSettings.SloshExaggeration), Ui.Body);
            GameSettings.SloshExaggeration = Mathf.Round(GUILayout.HorizontalSlider(GameSettings.SloshExaggeration, 0f, 3f) * 10f) / 10f;
            GUILayout.Space(Ui.S(10f));

            Ui.Line(Copy.FieldOfView(Mathf.RoundToInt(GameSettings.Fov)), Ui.Body);
            GameSettings.Fov = Mathf.Round(GUILayout.HorizontalSlider(GameSettings.Fov, 50f, 110f));
            GUILayout.Space(Ui.S(10f));

            if (GUILayout.Button(Copy.CameraShake(GameSettings.CameraShake), Ui.Button)) GameSettings.CameraShake = !GameSettings.CameraShake;
            GUILayout.Space(Ui.S(6f));
            if (GUILayout.Button(Copy.WobbleSetting(GameSettings.Wobble), Ui.Button)) GameSettings.StepWobble();
            GUILayout.FlexibleSpace();

            if (Session.InSession && GUILayout.Button(Copy.LeaveButton, Ui.Button)) Run.Leave();
            if (GUILayout.Button(Copy.CloseSettings(Copy.Key(RunFlow.SettingsKey)), Ui.Button)) Run.SettingsOpen = false;
            GUILayout.EndArea();
        }
    }

    // The look every screen shares: a dark translucent panel, white text, sizes scaled to the window (1600 x 900 is 1:1).
    // The menu's own lettering: an atlas of puffy letters made in Blender (tools/blender/menu_font.py), drawn glyph by
    // glyph, each a little off true. Capitals, digits and a few marks only; anything else is skipped. Not ready (and the
    // menu falls back to plain text) when the atlas or its table is missing.
    internal static class MenuFont
    {
        [System.Serializable] sealed class Glyph { public string c; public int x, y, w, h; public float adv; }
        [System.Serializable] sealed class Table { public int tile; public float baseline, space; public int atlasW, atlasH; public Glyph[] glyphs; }

        // One rendered set of the letters: the showy one (foam, dents) and the plain one for small text.
        sealed class Face
        {
            public Texture2D Atlas;
            public Table Table;
            public readonly System.Collections.Generic.Dictionary<char, Glyph> Glyphs = new System.Collections.Generic.Dictionary<char, Glyph>();

            public static Face Load(string name)
            {
                var atlas = Resources.Load<Texture2D>("Ui/" + name);
                var text = Resources.Load<TextAsset>("Ui/" + name);
                if (atlas == null || text == null) return null;
                var table = JsonUtility.FromJson<Table>(text.text);
                if (table == null || table.glyphs == null || table.tile <= 0) return null;
                var face = new Face { Atlas = atlas, Table = table };
                foreach (var g in table.glyphs) if (!string.IsNullOrEmpty(g.c)) face.Glyphs[g.c[0]] = g;
                return face;
            }
        }

        // Tiles shorter than this many pixels are drawn with the plain letters.
        const float SmallBelow = 84f;

        static Face big, small;
        static Texture2D logo, ship, tankard, coin;
        static bool tried;

        static void Load()
        {
            if (tried) return;
            tried = true;
            big = Face.Load("menu_font");
            small = Face.Load("menu_font_small");
            logo = Resources.Load<Texture2D>("Ui/menu_logo");
            ship = Resources.Load<Texture2D>("Ui/hud_ship");
            tankard = Resources.Load<Texture2D>("Ui/hud_tankard");
            coin = Resources.Load<Texture2D>("Ui/hud_coin");
        }

        static Face For(float tall) => tall < SmallBelow && small != null ? small : big;

        public static bool Ready { get { Load(); return big != null; } }
        public static Texture2D Logo { get { Load(); return logo; } }
        public static Texture2D Ship { get { Load(); return ship; } }
        public static Texture2D Tankard { get { Load(); return tankard; } }
        public static Texture2D Coin { get { Load(); return coin; } }

        // How wide the text draws when a tile is `tall` pixels high.
        public static float Width(string text, float tall)
        {
            Load();
            Face f = For(tall);
            if (f == null) return 0f;
            float k = tall / f.Table.tile, wide = 0f;
            foreach (char ch in text) wide += (f.Glyphs.TryGetValue(ch, out Glyph g) ? g.adv : f.Table.space) * k;
            return wide + 0.12f * tall;
        }

        // The text from x, its tiles' top at top. Big letters each lean their own way; with a time given they also rock.
        public static void Draw(float x, float top, float tall, string text, float rockTime)
        {
            Load();
            Face f = For(tall);
            if (f == null) return;
            float k = tall / f.Table.tile;
            bool plain = f == small;
            Matrix4x4 m = GUI.matrix;
            for (int i = 0; i < text.Length; i++)
            {
                if (!f.Glyphs.TryGetValue(text[i], out Glyph g)) { x += f.Table.space * k; continue; }
                float lean = plain ? 0f : Mathf.Sin(i * 12.9898f + text[i] * 0.37f) * 5f * Mathf.Clamp01(tall / 120f);
                float lift = plain ? 0f : Mathf.Sin(i * 78.233f + text[i] * 0.11f) * 0.018f * tall;
                if (rockTime > 0f) lean += 4f * Mathf.Sin(rockTime * 8f + i * 0.9f);
                var r = new Rect(x, top + lift, g.w * k, g.h * k);
                if (lean != 0f) GUIUtility.RotateAroundPivot(lean, r.center);
                GUI.DrawTextureWithTexCoords(r, f.Atlas, new Rect(g.x / (float)f.Table.atlasW, g.y / (float)f.Table.atlasH, g.w / (float)f.Table.atlasW, g.h / (float)f.Table.atlasH));
                GUI.matrix = m;
                x += g.adv * k;
            }
        }
    }

    internal static class Ui
    {
        static Texture2D panelTex, shadeTex, barBack, barFill, barWarn, panelWhite;
        static int builtForHeight;
        public static GUIStyle Panel, Title, Heading, Body, Small, Warning, Button, Field, CodeField, BigWarning, BigTitle, BigButton, WarningLeft;
        public static GUIStyle HudSmall, HudBigCentre, HudBigRight, HudMid, HudMidCentre, HudMidRight, HudSmallCentre, HudSmallRight, HudWarnCentre;

        public static float Scale => Mathf.Max(0.5f, Screen.height / 900f);
        public static float S(float px) => px * Scale;

        static Texture2D Tex(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        static GUIStyle Text(int size, Color colour, TextAnchor anchor = TextAnchor.UpperLeft, FontStyle style = FontStyle.Normal)
        {
            var g = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(S(size)), alignment = anchor, fontStyle = style, wordWrap = true };
            g.normal.textColor = colour;
            return g;
        }

        // Call at the top of OnGUI: (re)builds the styles for the current window size.
        public static void Begin()
        {
            if (panelTex == null)
            {
                panelTex = Tex(new Color(0.17f, 0.085f, 0.04f, 0.9f));   // dark timber
                shadeTex = Tex(new Color(0f, 0f, 0f, 0.35f));
                panelWhite = Tex(Color.white);
                barBack = Tex(new Color(0f, 0f, 0f, 0.6f));
                barFill = Tex(new Color(1f, 0.66f, 0.12f, 1f));   // rum amber
                barWarn = Tex(new Color(1f, 0.25f, 0.2f, 1f));
            }
            if (Panel != null && builtForHeight == Screen.height) return;
            builtForHeight = Screen.height;
            int pad = Mathf.RoundToInt(S(22f));
            Panel = new GUIStyle(GUI.skin.box) { padding = new RectOffset(pad, pad, pad, pad) };
            Panel.normal.background = panelTex;
            Title = Text(52, new Color(1f, 0.85f, 0.35f), TextAnchor.UpperCenter, FontStyle.Bold);
            Heading = Text(30, Color.white, TextAnchor.UpperLeft, FontStyle.Bold);
            Body = Text(21, Color.white);
            Small = Text(17, new Color(0.8f, 0.86f, 0.92f));
            Warning = Text(19, new Color(1f, 0.5f, 0.4f), TextAnchor.UpperCenter, FontStyle.Bold);
            HudSmall = Text(20, Color.white);
            HudBigCentre = Text(34, new Color(1f, 0.9f, 0.6f), TextAnchor.UpperCenter);
            HudBigRight = Text(34, new Color(1f, 0.9f, 0.6f), TextAnchor.UpperRight);
            HudMid = Text(26, Color.white);
            HudMidCentre = Text(26, Color.white, TextAnchor.UpperCenter);
            HudMidRight = Text(26, Color.white, TextAnchor.UpperRight);
            HudSmallCentre = Text(20, Color.white, TextAnchor.UpperCenter);
            HudSmallRight = Text(20, Color.white, TextAnchor.UpperRight);
            HudWarnCentre = Text(22, new Color(1f, 0.5f, 0.4f), TextAnchor.UpperCenter);
            BigTitle = Text(96, new Color(1f, 0.85f, 0.35f), TextAnchor.MiddleLeft, FontStyle.Bold);
            BigButton = Text(58, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            WarningLeft = Text(19, new Color(1f, 0.5f, 0.4f), TextAnchor.UpperLeft, FontStyle.Bold);
            BigWarning = Text(30, new Color(1f, 0.3f, 0.25f), TextAnchor.MiddleCenter, FontStyle.Bold);
            Button = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(S(22f)), fixedHeight = S(44f) };
            CodeField = new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(S(48f)), fixedHeight = S(72f), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            // The menu's own cream, whatever the pointer or the cursor is doing: the skin's grey reads as a faded example.
            CodeField.normal.textColor = CodeField.hover.textColor = CodeField.focused.textColor = CodeField.active.textColor = new Color(1f, 0.93f, 0.75f);
            Field = new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(S(21f)), fixedHeight = S(40f), alignment = TextAnchor.MiddleLeft };
        }

        // Dims the game behind a full screen.
        // A line of text in the game's own lettering (MenuFont), where the style's label would be: the same rectangle, the
        // style's colour as a tint, capitals only, shrunk to fit the rectangle's width. Plain text when the atlas is missing.
        public static void Text(Rect r, string text, GUIStyle style)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (!MenuFont.Ready) { GUI.Label(r, text, style); return; }
            string word = text.ToUpperInvariant();
            float tall = style.fontSize * 2.2f, wide = MenuFont.Width(word, tall);
            if (wide > r.width && wide > 0f) { tall *= r.width / wide; wide = r.width; }
            TextAnchor a = style.alignment;
            bool centred = a == TextAnchor.UpperCenter || a == TextAnchor.MiddleCenter || a == TextAnchor.LowerCenter;
            bool middle = a == TextAnchor.MiddleLeft || a == TextAnchor.MiddleCenter || a == TextAnchor.MiddleRight;
            bool right = a == TextAnchor.UpperRight || a == TextAnchor.MiddleRight || a == TextAnchor.LowerRight;
            float x = centred ? r.x + (r.width - wide) * 0.5f : right ? r.xMax - wide : r.x;
            float top = middle ? r.center.y - tall * 0.5f : r.y + style.fontSize * 0.62f - tall * 0.5f;
            Color was = GUI.color;
            GUI.color = was * style.normal.textColor;
            MenuFont.Draw(x, top, tall, word, 0f);
            GUI.color = was;
        }

        // The same inside a GUILayout group: it takes the room the style's label would.
        public static void Line(string text, GUIStyle style, params GUILayoutOption[] options)
        {
            Rect r = GUILayoutUtility.GetRect(new GUIContent(text ?? ""), style, options);
            Text(r, text, style);
        }

        // The back of one row in a list (the shop): dark, lighter under the pointer.
        public static void Row(Rect r, bool over)
        {
            GUI.DrawTexture(r, barBack);
            if (!over) return;
            Color was = GUI.color;
            GUI.color = new Color(1f, 0.8f, 0.4f, 0.35f);
            GUI.DrawTexture(r, panelWhite);
            GUI.color = was;
        }

        // A dark shade along the top of the screen, fading out downward, behind the voyage HUD.
        public static void TopShade(float tall)
        {
            const int strips = 16;
            Color was = GUI.color;
            for (int i = 0; i < strips; i++)
            {
                GUI.color = new Color(1f, 1f, 1f, 1f - i / (float)strips);
                float y0 = Mathf.Round(tall * i / strips), y1 = Mathf.Round(tall * (i + 1) / strips);
                var strip = new Rect(0f, y0, Screen.width, y1 - y0);
                GUI.DrawTexture(strip, shadeTex);
                GUI.DrawTexture(strip, shadeTex);
            }
            GUI.color = was;
        }

        // The boat's place on the voyage's track: a pale upright with a dark edge.
        public static void Marker(Rect r)
        {
            GUI.DrawTexture(r, barBack);
            float inset = Mathf.Max(1f, r.width * 0.2f);
            Color was = GUI.color;
            GUI.color = new Color(1f, 0.95f, 0.8f, 1f);
            GUI.DrawTexture(new Rect(r.x + inset, r.y + inset, r.width - 2f * inset, r.height - 2f * inset), panelWhite);
            GUI.color = was;
        }

        // A dark band down the left of the screen, so the menu's words read over the room behind.
        public static void Band(Rect r)
        {
            // Darkest at the left edge, fading out to nothing at its right.
            const int strips = 24;
            Color was = GUI.color;
            for (int i = 0; i < strips; i++)
            {
                GUI.color = new Color(1f, 1f, 1f, 1f - i / (float)strips);
                float x0 = Mathf.Round(r.x + r.width * i / strips), x1 = Mathf.Round(r.x + r.width * (i + 1) / strips);
                var strip = new Rect(x0, r.y, x1 - x0, r.height);
                GUI.DrawTexture(strip, shadeTex);
                GUI.DrawTexture(strip, shadeTex);
            }
            GUI.color = was;
        }

        // Text with a hard dark copy under it, offset down and right. Its colour follows GUI.contentColor.
        public static void Shadowed(Rect r, string text, GUIStyle style, float offset)
        {
            Color was = GUI.contentColor;
            GUI.contentColor = new Color(0f, 0f, 0f, 0.85f * was.a);
            Color textWas = style.normal.textColor;
            style.normal.textColor = Color.white;
            GUI.Label(new Rect(r.x + offset, r.y + offset, r.width, r.height), text, style);
            GUI.contentColor = was;
            style.normal.textColor = textWas;
            GUI.Label(r, text, style);
        }

        public static void Shade() => GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), shadeTex);

        public static void Bar(Rect r, float fill01, bool warn)
        {
            GUI.DrawTexture(r, barBack);
            float f = Mathf.Clamp01(fill01);
            float inset = S(3f);
            GUI.DrawTexture(new Rect(r.x + inset, r.y + inset, (r.width - 2f * inset) * f, r.height - 2f * inset), warn ? barWarn : barFill);
        }

        // One small square: the bar's back, and when filled the bar's fill inset as Bar insets it.
        public static void Pip(Rect r, bool filled)
        {
            GUI.DrawTexture(r, barBack);
            if (!filled) return;
            float inset = S(3f);
            GUI.DrawTexture(new Rect(r.x + inset, r.y + inset, r.width - 2f * inset, r.height - 2f * inset), barFill);
        }
    }
}
