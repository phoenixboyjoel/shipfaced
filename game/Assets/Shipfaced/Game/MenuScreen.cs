using Shipfaced.Net;
using UnityEngine;

namespace Shipfaced.Game
{
    // The menu (whenever this window is not in a session) and the settings panel (from the menu, or RunFlow.SettingsKey in
    // play). OnGUI, primitives and text only; every word comes from Copy.
    //   menu      Host (LAN, also how one person plays alone), Join (address field), Host on Steam, Join Steam ID (field),
    //             Settings, Quit. A reason line says why the last session ended when it was not the player's choice, and a
    //             failure line says why a button just did nothing. While a join is on its way: "Joining" and Cancel.
    //             Without Steam (not running, failed to start, or -nosteam) the two Steam buttons are disabled and
    //             "Steam is not running" stands in for the Steam ID hint; while an accepted Steam invite is being answered
    //             every start button is disabled.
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
            if (ok) Run.SteamHostStarted();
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
        void Update()
        {
            if (Visible) SteamLobby.MenuInit(SteamLobby.Automated);
        }

        void OnGUI()
        {
            if (!Run.Active) return;
            GUI.depth = -10;   // over the HUD and prompts
            Ui.Begin();
            if (Run.SettingsOpen) { DrawSettings(); return; }
            if (Visible) DrawMenu();
        }

        void DrawMenu()
        {
            Ui.Shade();
            float w = Ui.S(620f), h = Ui.S(580f);
            GUILayout.BeginArea(new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h), Ui.Panel);
            GUILayout.Label(Copy.GameTitle, Ui.Title);
            GUILayout.Label(Copy.Tagline, Ui.Small);
            string problem = Run.EndReasonText != "" ? Run.EndReasonText : FailureText != "" ? FailureText : Run.NoticeText;
            GUILayout.Label(problem, Ui.Warning);
            GUILayout.Space(Ui.S(6f));

            if (Run.Current == RunFlow.View.Joining)
            {
                GUILayout.Label(Session.OnSteam ? Copy.JoiningFriend : Copy.Joining(Address), Ui.Body);
                if (GUILayout.Button(Copy.CancelButton, Ui.Button)) Session.Leave();
                GUILayout.EndArea();
                return;
            }

            bool answering = SteamLobby.Instance != null && SteamLobby.Instance.JoiningFromInvite;
            if (answering) GUILayout.Label(Copy.AnsweringInvite, Ui.Body);
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && !answering;
            if (GUILayout.Button(Copy.HostButton, Ui.Button)) Host();
            GUILayout.Label(Copy.HostHint, Ui.Small);
            GUILayout.Space(Ui.S(8f));

            GUILayout.Label(Copy.JoinHint, Ui.Small);
            GUILayout.BeginHorizontal();
            Address = GUILayout.TextField(Address, 64, Ui.Field, GUILayout.Width(Ui.S(380f)));
            if (GUILayout.Button(Copy.JoinButton, Ui.Button)) Join(Address.Trim());
            GUILayout.EndHorizontal();
            GUILayout.Space(Ui.S(14f));

            bool steam = SteamButtonsEnabled;
            GUI.enabled = wasEnabled && !answering && steam;
            SteamButtonsDrawnEnabled = GUI.enabled;
            if (GUILayout.Button(Copy.HostSteamButton, Ui.Button)) HostSteam();
            SteamNoticeShown = steam ? "" : Copy.SteamNotRunning;
            if (steam) GUILayout.Label(Copy.JoinSteamHint, Ui.Small);
            else
            {
                GUI.enabled = wasEnabled;   // the message itself at full strength
                GUILayout.Label(Copy.SteamNotRunning, Ui.Warning);
                GUI.enabled = false;
            }
            GUILayout.BeginHorizontal();
            SteamId = GUILayout.TextField(SteamId, 24, Ui.Field, GUILayout.Width(Ui.S(380f)));
            if (GUILayout.Button(Copy.JoinSteamButton, Ui.Button)) JoinSteam(SteamId.Trim());
            GUILayout.EndHorizontal();
            GUI.enabled = wasEnabled;
            GUILayout.Space(Ui.S(14f));

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Copy.SettingsButton, Ui.Button)) Run.SettingsOpen = true;
            if (GUILayout.Button(Copy.QuitButton, Ui.Button)) Application.Quit();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void DrawSettings()
        {
            Ui.Shade();
            float w = Ui.S(640f), h = Ui.S(570f);   // 520, and 50 for the wobble button and the space above it
            GUILayout.BeginArea(new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h), Ui.Panel);
            GUILayout.Label(Copy.SettingsTitle, Ui.Heading);
            GUILayout.Space(Ui.S(8f));

            int lockPct = Mathf.RoundToInt(GameSettings.HorizonLock01 * 100f);
            GUILayout.Label(Copy.HorizonLock(lockPct), Ui.Body);
            GameSettings.HorizonLock01 = Mathf.Round(GUILayout.HorizontalSlider(lockPct, 0f, 100f)) / 100f;
            GUILayout.Space(Ui.S(10f));

            GUILayout.Label(Copy.SloshOnMe(GameSettings.SloshExaggeration), Ui.Body);
            GameSettings.SloshExaggeration = Mathf.Round(GUILayout.HorizontalSlider(GameSettings.SloshExaggeration, 0f, 3f) * 10f) / 10f;
            GUILayout.Space(Ui.S(10f));

            GUILayout.Label(Copy.FieldOfView(Mathf.RoundToInt(GameSettings.Fov)), Ui.Body);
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
    internal static class Ui
    {
        static Texture2D panelTex, shadeTex, barBack, barFill, barWarn;
        static int builtForHeight;
        public static GUIStyle Panel, Title, Heading, Body, Small, Warning, Button, Field, BigWarning;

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
                panelTex = Tex(new Color(0.06f, 0.09f, 0.13f, 0.88f));
                shadeTex = Tex(new Color(0f, 0f, 0f, 0.35f));
                barBack = Tex(new Color(0f, 0f, 0f, 0.6f));
                barFill = Tex(new Color(0.35f, 0.8f, 1f, 1f));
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
            BigWarning = Text(30, new Color(1f, 0.3f, 0.25f), TextAnchor.MiddleCenter, FontStyle.Bold);
            Button = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(S(22f)), fixedHeight = S(44f) };
            Field = new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(S(21f)), fixedHeight = S(40f), alignment = TextAnchor.MiddleLeft };
        }

        // Dims the game behind a full screen.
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
