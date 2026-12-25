using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // The menu (whenever this window is not in a session) and the settings (from the menu, or RunFlow.SettingsKey in play),
    // drawn as things in the tavern (PubUi). OnGUI; every word comes from Copy.
    //   menu      four signs hanging one from another: Host (on Steam, friends come by the boat's code or an invite; on this
    //             network when Steam is not there), Join (a chalkboard with five squares for the host's code; a Steam ID is taken
    //             too), Settings and Quit. LAN (host or join by address) shows only without Steam or with -lan, so nobody with
    //             Steam ever meets an address. A paper note, or a red line on the chalkboard, says why the last session ended when
    //             it was not the player's choice, or why a button just did nothing. While a join is on its way (looking for the
    //             code, answering an invite, connecting) or waiting for a crew at sea to reach port, the chalkboard says which, and
    //             the sign under it is Cancel. Without Steam (not running, failed to start, or -nosteam) Join hangs crooked with a
    //             note saying so.
    //   settings  a two-page menu card open on the bar (MenuCard). Left: horizon lock 0 to 100, slosh on me (the local stagger
    //             scale), field of view, camera shake, the wobble's comfort (full, reduced, off) and whether the boat's code shows.
    //             Right: the voice settings (VoicePanel). Applied live (GameSettings is read every frame) and saved when the card
    //             closes; in a session also Leave.
    //   picking   the player's knife is stuck in the picked thing. The mouse picks by moving and chooses by a click; W and S or the
    //             arrows pick, E or Enter chooses, A and D or the arrows change a setting (Picker).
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
            ReadPickKeys();
            // A code that led to a crew is kept for next time.
            var lobby = SteamLobby.Instance;
            string code = lobby != null && (lobby.Waiting || Session.InSession && !Session.IsHost && Session.OnSteam) ? lobby.Code : "";
            if (code != "" && code != GameSettings.LastCode) GameSettings.LastCode = TypedCode = code;
        }

        void OnGUI()
        {
            if (!Run.Active) return;
            GUI.depth = -10;   // over the HUD and prompts
            NoteScreen();
            Ui.Begin();
            if (Run.SettingsOpen) { DrawSettings(); return; }
            if (Visible) DrawMenu();
        }

        // The menu's pages: the front (Host, Join, Settings, Quit, and a small LAN), and one step further for Join and LAN.
        // Busy stands in for all three while a join is on its way.
        enum Page { Front, Join, Lan, Busy }
        Page page;
        const string CodeField = "code", AddressField = "address";
        bool focusCode;
        int caretAt = -1;                  // the letter that was clicked in the code; -1: select it all
        static bool? lanArg;
        static bool LanArg => lanArg ??= System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-lan") >= 0;
        readonly Picker menuPick = new Picker(), settingsPick = new Picker();
        Page picking;                      // the page menuPick is on
        string triedCode = "";             // the last code Join was pressed with, shown in red while it is the trouble
        bool settingsWereOpen, menuWasUp;
        KeyCode heldKey;                   // the key that opened a page or was just pressed on it: its repeats are not typing
        float heldUntil;

        // The keys, for the screens that are not typed in (the join and LAN pages read theirs in OnGUI, before their field does).
        // A key is used in the next OnGUI, after every Update: E or Enter that closes a screen is never the game's too.
        void ReadPickKeys()
        {
            NoteScreen();
            if (!Run.Active || !Run.HumanInput) return;
            if (Run.SettingsOpen)
            {
                settingsPick.ReadKeys();
                // In a session RunFlow opens and closes the settings with this key; on the menu nothing else does.
                if (!Session.InSession && Input.GetKeyDown(RunFlow.SettingsKey)) Run.SettingsOpen = false;
            }
            else if (Visible && (picking == Page.Front || picking == Page.Busy))
            {
                menuPick.ReadKeys();
                foreach (KeyCode k in ChooseKeys) if (Input.GetKeyDown(k)) Hold(k);
            }
        }

        // From Update and before anything is drawn: the second of two clicks can come in the same frame as the first.
        void NoteScreen()
        {
            bool open = Run.Active && Run.SettingsOpen;
            if (open != settingsWereOpen) { settingsPick.Reset(); menuPick.Wait(); }
            settingsWereOpen = open;
            if (Visible != menuWasUp) menuPick.Reset();
            menuWasUp = Visible;
        }

        static readonly KeyCode[] ChooseKeys = { KeyCode.E, KeyCode.Return, KeyCode.KeypadEnter };

        // Windows repeats a key held down, after up to a second; until it is let go its repeats are nobody's typing.
        void Hold(KeyCode key)
        {
            if (!Input.GetKey(key)) return;      // down and up again within one slow frame
            heldKey = key;
            heldUntil = Time.unscaledTime + 1.1f;
        }

        // Whether this event is the held key coming round again.
        bool Repeats(Event e)
        {
            if (heldKey == KeyCode.None) return false;
            bool same = e.keyCode == heldKey || e.keyCode == KeyCode.None && (heldKey == KeyCode.E ? e.character == 'e' || e.character == 'E' : e.character == '\n');
            if (e.type == EventType.KeyUp && same || Time.unscaledTime > heldUntil) { heldKey = KeyCode.None; return false; }
            if (e.type != EventType.KeyDown || !same) return false;
            heldUntil = Mathf.Max(heldUntil, Time.unscaledTime + 0.6f);
            return true;
        }

        void Sounds(Picker pick)
        {
            if (pick.Moved && Event.current.type == EventType.Repaint) Sound(CodeSounds.Hollow, 0.12f);
        }

        static void Sound(AudioClip clip, float volume)
        {
            if (Camera.main != null) CodeSounds.PlayAt(clip, Camera.main.transform.position, volume);
        }

        void DrawMenu()
        {
            bool steam = SteamButtonsEnabled;
            var lobby = SteamLobby.Instance;
            bool answering = lobby != null && lobby.JoiningFromInvite, waiting = lobby != null && lobby.Waiting;
            bool can = GUI.enabled && !answering;
            SteamButtonsDrawnEnabled = can && steam;
            SteamNoticeShown = steam ? "" : Copy.SteamNotRunning;
            string problem = Run.EndReasonText != "" ? Run.EndReasonText : FailureText != "" ? FailureText : Run.NoticeText;

            bool joining = Run.Current == RunFlow.View.Joining;
            Page now = joining || answering || waiting ? Page.Busy : page;
            if (now != picking)
            {
                menuPick.Reset(now == Page.Lan ? 1 : 0);
                picking = now;
            }
            menuPick.Begin();
            switch (now)
            {
                case Page.Busy: DrawBusy(joining, waiting, lobby, problem); break;
                case Page.Join: DrawJoin(can, steam, problem); break;
                case Page.Lan: DrawLan(can, problem); break;
                default: DrawFront(can, steam, problem); break;
            }
            menuPick.End();
            Sounds(menuPick);
        }

        // One hanging sign, the next thing to pick; true when it was chosen. ready false: it can be chosen, but is not drawn as
        // the picked one (Join before there is a whole code).
        bool Sign(Picker pick, Rect r, string word, bool enabled, string note = "", float letters = 1.22f, string key = "", bool ready = true)
        {
            bool chosen = pick.Item(r, enabled, out bool picked);
            PubUi.Sign(r, word, !enabled ? PubUi.SignLook.Off : picked && ready ? PubUi.SignLook.Picked : PubUi.SignLook.Hanging, note, letters, key);
            if (chosen) Sound(CodeSounds.Thump, 0.3f);
            return chosen;
        }

        // The front: the logo, and four signs hanging one from another.
        void DrawFront(bool can, bool steam, string problem)
        {
            bool drawSteam = steam || steamForPicture;
            const float X = 4.25f;
            float[] at = { 3.90f, 5.72f, 7.52f, 9.32f };           // the signs' middles, down from the top
            foreach (float side in new[] { -2.12f, 2.12f })
            {
                float x = (X + side) * PubUi.Unit;
                PubUi.Rope(x, 0f, at[3] * PubUi.Unit, 1.05f);
                foreach (float y in at) PubUi.Draw("hoop", PubUi.FromLeft(X + side, y - 0.72f, 0.42f, 0.42f));
            }
            // The title: the drawn logo when there is one, else tilted text with a hard shadow.
            if (MenuFont.Logo != null)
            {
                float lw = 8.5f, lh = lw * MenuFont.Logo.height / MenuFont.Logo.width;
                GUI.DrawTexture(PubUi.FromLeft(4.72f, 1.62f, lw, lh), MenuFont.Logo);
            }
            else Ui.Shadowed(PubUi.FromLeft(4.72f, 1.5f, 8f, 1.6f), Copy.GameTitle, Ui.BigTitle, Ui.S(5f));

            // Host is Steam's: friends come by the boat's code. Without Steam it hosts on this network, and says so.
            if (Sign(menuPick, PubUi.FromLeft(X, at[0], 5f, 1.32f), Copy.HostButton, can)) { if (steam) HostSteam(); else Host(); }
            if (Sign(menuPick, PubUi.FromLeft(X + 0.05f, at[1], 5f, 1.32f), Copy.JoinButton, can && drawSteam, drawSteam ? "" : Copy.SteamOffNote)) OpenJoinPage();
            if (Sign(menuPick, PubUi.FromLeft(X - 0.04f, at[2], 5f, 1.32f), Copy.SettingsButton, true, "", 1.06f)) Run.SettingsOpen = true;
            if (Sign(menuPick, PubUi.FromLeft(X + 0.03f, at[3], 5f, 1.32f), Copy.QuitButton, true)) Application.Quit();
            if ((!drawSteam || LanArg) && Sign(menuPick, PubUi.FromLeft(X + 4.35f, at[3] + 0.1f, 2.9f, 0.86f), Copy.LanButton, can)) page = Page.Lan;

            if (problem == "" && !drawSteam) problem = Copy.HostWithoutSteam;
            if (problem != "")
            {
                PubUi.Paper(PubUi.FromRight(3.5f, 1.55f, 6f, 1.9f));
                PubUi.Text(PubUi.FromRight(3.5f, 1.62f, 5.2f, 1.36f), problem, 0.40f, PubUi.InkRed, TextAnchor.MiddleCenter, true, false, true);
            }
            var plank = PubUi.FromRight(2.8f, 10.1f, 5f, 0.86f);
            PubUi.Plank(plank);
            float x0 = plank.x + 0.42f * PubUi.Unit, u = PubUi.Unit, mid = plank.center.y;
            x0 += PubUi.Key(x0, mid, Copy.Key(KeyCode.W), 0.5f, PubUi.Cream, true) + 0.07f * u;
            x0 += PubUi.Key(x0, mid, Copy.Key(KeyCode.S), 0.5f, PubUi.Cream, true) + 0.14f * u;
            PubUi.Text(new Rect(x0, plank.y, 1.4f * u, plank.height), Copy.MenuMove, 0.38f, PubUi.Cream, TextAnchor.MiddleLeft, false, true);
            x0 = plank.x + 3.02f * u;
            x0 += PubUi.Key(x0, mid, Copy.Key(KeyCode.E), 0.5f, PubUi.Cream, true) + 0.14f * u;
            PubUi.Text(new Rect(x0, plank.y, 1.4f * u, plank.height), Copy.MenuPick, 0.38f, PubUi.Cream, TextAnchor.MiddleLeft, false, true);
        }

        void OpenJoinPage()
        {
            page = Page.Join;
            focusCode = true;
            caretAt = -1;
        }

        // ---- the chalkboard: joining, by code or by address --------------------------------------------------

        const float BoardY = 1.12f, BoardW = 12f, BoardH = 6.5f, SignY = -4.02f;

        // The board on its ropes, and the ropes its signs hang from. Its middle, and everything written on it, in units from the
        // middle of the screen.
        static void Board(params (float x, float w)[] signs)
        {
            Ui.Shade();
            Ui.Shade();
            float half = Screen.width * 0.5f, mid = Screen.height * 0.5f, u = PubUi.Unit;
            foreach (float side in new[] { -5.4f, 5.4f }) PubUi.Rope(half + side * u, 0f, mid - (BoardY + BoardH * 0.5f) * u, 1.2f);
            foreach (var (x, w) in signs)
                foreach (float side in new[] { -1f, 1f })
                    PubUi.Rope(half + (x + side * (w * 0.5f - 0.55f)) * u, mid - (BoardY - BoardH * 0.5f - 0.3f) * u, mid - (SignY + 0.5f) * u, 0.9f);
            PubUi.Draw("join", PubUi.Mid(0f, BoardY, 14.2f, 8.4f));
        }

        static void Chalked(float y, float h, string text, float size, Color colour, bool heavy = false, bool wrap = false) =>
            PubUi.Text(PubUi.Mid(0f, y, 11.2f, h), text, size, colour, TextAnchor.MiddleCenter, heavy, false, wrap);

        const float SquareW = 1.86f, SquareGap = 0.24f, SquareY = 1.22f, SquareH = 2.4f;

        static Rect Square(int i) => PubUi.Mid((i - 2) * (SquareW + SquareGap), SquareY, SquareW, SquareH);

        // The code in its five squares. caret: the square being typed in, -1 for none; all of them when the whole code is selected
        // and typing would replace it. Anything longer than a code (a Steam ID) is one line across the squares' place.
        static void Squares(string typed, int caret, bool all, Color letters, Color lines)
        {
            if (Event.current.type != EventType.Repaint) return;
            string code = Tidy(typed);
            if (code.Length > JoinCode.Length)
            {
                Color was = GUI.color;
                GUI.color = was * (all || caret >= 0 ? PubUi.ChalkYellow : lines);
                PubUi.Stretch("box", PubUi.Mid(0f, SquareY, 11f, 1.9f), 0.2f, 0.42f * PubUi.Unit);
                GUI.color = was;
                PubUi.ChalkText(PubUi.Mid(0f, SquareY, 0f, 0f).position, code, 1.1f, letters, 0.04f, 9.9f * PubUi.Unit);
                return;
            }
            for (int i = 0; i < JoinCode.Length; i++)
            {
                Rect r = Square(i);
                bool on = all || i == caret;
                PubUi.Draw(on ? "box_on" : "box", PubUi.Around(r, 0.12f * PubUi.Unit, 0.12f * PubUi.Unit), on ? PubUi.ChalkYellow : lines);
                if (i < code.Length) PubUi.ChalkText(r.center, code[i].ToString(), 1.56f, letters, 0f, r.width);
                // A dash to type on, blinking as a cursor does.
                else if (on && Time.unscaledTime % 1f < 0.6f)
                    PubUi.Stretch("drink", new Rect(r.x + 0.45f * PubUi.Unit, r.yMax - 0.44f * PubUi.Unit, r.width - 0.9f * PubUi.Unit, 0.14f * PubUi.Unit), 0.12f, 0.08f * PubUi.Unit);
            }
        }

        // What was typed, as the squares show it: spaces and dashes mean nothing in a code.
        static string Tidy(string typed) => typed.Replace(" ", "").Replace("-", "");

        void DrawJoin(bool can, bool steam, string problem)
        {
            Board((-2.75f, 4.7f), (2.75f, 4.2f));
            // join-look draws the page as it looks with Steam running; joining still needs Steam itself.
            bool drawSteam = steam || steamForPicture, whole = JoinCode.TryRead(TypedCode, out _) || JoinCode.IsSteamId(TypedCode);
            bool wrong = problem != "" && (triedCode == "" || TypedCode == triedCode);
            Chalked(3.38f, 1.1f, Copy.JoinCodeHint, 0.86f, PubUi.Chalk, true);

            // Enter and the arrows up and down are read before the field, which would take them.
            Event e = Event.current;
            TakeKeys();
            var squares = PubUi.Mid(0f, SquareY, 5f * SquareW + 4f * SquareGap, SquareH);
            if (can && drawSteam && e.type == EventType.MouseDown && e.button == 0 && squares.Contains(e.mousePosition))
            {
                caretAt = Mathf.Clamp(Mathf.FloorToInt((e.mousePosition.x - squares.x) / squares.width * JoinCode.Length), 0, TypedCode.Length);
                focusCode = true;
                e.Use();
            }
            bool was = GUI.enabled;
            GUI.enabled = can && drawSteam;
            GUI.SetNextControlName(CodeField);
            string before = TypedCode;
            Color cursor = GUI.skin.settings.cursorColor, selection = GUI.skin.settings.selectionColor;
            GUI.skin.settings.cursorColor = GUI.skin.settings.selectionColor = Color.clear;       // the squares draw both
            TypedCode = GUI.TextField(squares, TypedCode, 24, Ui.UnseenField).ToUpperInvariant();
            GUI.skin.settings.cursorColor = cursor;
            GUI.skin.settings.selectionColor = selection;
            bool typing = GUI.GetNameOfFocusedControl() == CodeField;
            var editor = typing ? (TextEditor)GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl) : null;
            // Ready to type, with the old code selected so typing replaces it, or at the letter that was clicked.
            if (focusCode && e.type == EventType.Repaint)
            {
                if (editor == null) GUI.FocusControl(CodeField);
                else
                {
                    if (caretAt < 0) editor.SelectAll();
                    else editor.cursorIndex = editor.selectIndex = caretAt;
                    focusCode = false;
                }
            }
            GUI.enabled = was;
            if (TypedCode != before) menuPick.First();       // typing is about joining again

            // The square to type in, counted as the squares count: without the spaces and dashes.
            bool all = editor != null && TypedCode != "" && Mathf.Min(editor.cursorIndex, editor.selectIndex) == 0 && Mathf.Max(editor.cursorIndex, editor.selectIndex) >= TypedCode.Length;
            int caret = editor == null || all ? -1 : Tidy(TypedCode.Substring(0, Mathf.Clamp(editor.cursorIndex, 0, TypedCode.Length))).Length;
            Squares(TypedCode, caret, all, !drawSteam ? PubUi.ChalkDim : wrong ? PubUi.ChalkRed : PubUi.Chalk, wrong ? PubUi.ChalkRed : PubUi.ChalkDim);

            string line = !drawSteam ? Copy.SteamNotRunning : problem != "" ? problem : Copy.JoinCodeNote;
            bool bad = !drawSteam || problem != "";
            Chalked(-1.05f, 1.1f, line, bad ? 0.44f : 0.50f, bad ? PubUi.ChalkRed : PubUi.ChalkSoft, bad, true);

            bool join = Sign(menuPick, PubUi.Mid(-2.75f, SignY, 4.7f, 1.38f), Copy.JoinButton, can && drawSteam, drawSteam ? "" : Copy.SteamOffNote, 1.22f, "", whole);
            // Enter is the picked sign's; with the code typed that is Join.
            if (join && steam)
            {
                triedCode = TypedCode;
                JoinTyped(TypedCode);
            }
            if (Sign(menuPick, PubUi.Mid(2.75f, SignY, 4.2f, 1.32f), Copy.BackButton, true)) page = Page.Front;
        }

        // On a page with a field to type in: up, down and Tab move the pick, Enter chooses the picked
        // sign. Called before the field is drawn, which would take these keys.
        void TakeKeys()
        {
            Event e = Event.current;
            if (Repeats(e)) { e.Use(); return; }
            if (e.type != EventType.KeyDown) return;
            switch (e.keyCode)
            {
                case KeyCode.Return:
                case KeyCode.KeypadEnter: menuPick.Press(); Hold(e.keyCode); break;
                case KeyCode.DownArrow: menuPick.Step(1); break;
                case KeyCode.UpArrow: menuPick.Step(-1); break;
                case KeyCode.Tab: menuPick.Step(e.shift ? -1 : 1); break;
                default:
                    // The letter a key makes comes as an event of its own; Tab's and Enter's are not the field's.
                    if (e.character == '\t' || e.character == '\n') e.Use();
                    return;
            }
            e.Use();
            menuPick.Begin();                                 // the key is this event's: use it now
        }

        // The same network, by address: no Steam needed.
        void DrawLan(bool can, string problem)
        {
            Board((-4.35f, 4f), (0f, 4f), (4.35f, 4f));
            TakeKeys();
            Chalked(3.38f, 1.1f, Copy.LanTitle, 0.80f, PubUi.Chalk, true);
            Chalked(2.35f, 0.6f, Copy.JoinHint, 0.50f, PubUi.ChalkSoft);
            var field = PubUi.Mid(0f, 1.25f, 8.4f, 1.3f);
            Color was = GUI.color;
            GUI.color = was * (GUI.GetNameOfFocusedControl() == AddressField ? PubUi.ChalkYellow : PubUi.ChalkDim);
            PubUi.Stretch("box", PubUi.Around(field, 0.1f * PubUi.Unit, 0.1f * PubUi.Unit), 0.2f, 0.42f * PubUi.Unit);
            GUI.color = was;
            GUI.SetNextControlName(AddressField);
            Address = GUI.TextField(field, Address, 64, Ui.ChalkField);
            Chalked(-0.15f, 0.6f, Copy.HostHint, 0.42f, PubUi.ChalkSoft);
            Chalked(-1.25f, 1.0f, problem, 0.42f, PubUi.ChalkRed, true, true);
            if (Sign(menuPick, PubUi.Mid(-4.35f, SignY, 4f, 1.28f), Copy.HostButton, can)) { page = Page.Front; Host(); }
            if (Sign(menuPick, PubUi.Mid(0f, SignY, 4f, 1.28f), Copy.JoinButton, can)) { page = Page.Front; Join(Address.Trim()); }
            if (Sign(menuPick, PubUi.Mid(4.35f, SignY, 4f, 1.28f), Copy.BackButton, true)) page = Page.Front;
        }

        // A join on its way: which, and Cancel.
        void DrawBusy(bool joining, bool waiting, SteamLobby lobby, string problem)
        {
            Board((0f, 5f));
            string code = joining ? "" : waiting ? lobby.Code : lobby.SearchingCode;
            string line = joining ? (Session.OnSteam ? Copy.JoiningFriend : Copy.Joining(Address))
                : waiting ? Copy.WaitingForPort(lobby.Code) : lobby.SearchingCode != "" ? Copy.LookingFor(lobby.SearchingCode) : Copy.AnsweringInvite;
            if (code != "")
            {
                Chalked(3.38f, 1.1f, waiting ? line : Copy.JoinCodeHint, waiting ? 0.62f : 0.86f, PubUi.Chalk, true);
                Squares(code, -1, false, PubUi.Chalk, PubUi.ChalkDim);
                Chalked(-1.05f, 1.1f, waiting ? Copy.WaitingForPortNote : line, waiting ? 0.44f : 0.50f, PubUi.ChalkYellow, true, true);
            }
            else
            {
                Chalked(waiting ? 1.9f : 1.2f, 2f, line, 0.72f, PubUi.ChalkYellow, true, true);
                if (waiting) Chalked(0f, 1.1f, Copy.WaitingForPortNote, 0.50f, PubUi.ChalkSoft, false, true);
            }
            Chalked(-1.8f, 0.5f, problem, 0.36f, PubUi.ChalkRed, true);
            if (!Sign(menuPick, PubUi.Mid(0f, SignY, 5f, 1.32f), Copy.CancelButton, true)) return;
            if (joining) Session.Leave(); else lobby.CancelJoin();
        }

        // The join page with a code in its field, as drawn with Steam running (the join-look scenario).
        internal void ShowJoinPageForPicture(string code) { page = Page.Join; TypedCode = code; steamForPicture = true; }
        // Back to the front page, for the next picture.
        internal void ShowFrontForPicture() { page = Page.Front; steamForPicture = false; }
        // For the film (MenuFilm): the pages as with Steam running, the code as typed so far, and the pick of the page that is up.
        internal void DrawAsWithSteam(bool on) => steamForPicture = on;
        internal void TypeForPicture(string typed)
        {
            TypedCode = typed;
            caretAt = typed.Length;
            focusCode = true;
        }
        internal Picker Hand => Run.SettingsOpen ? settingsPick : menuPick;
        bool steamForPicture;

        // ---- the settings: a menu card open on the bar -------------------------------------------------------

        // The bar's top. The picture covers 25.6 x 10.8 units about the card; on a window wider or taller than that, its bare
        // wood goes on past its edges, turned over at each join so that the planks meet.
        static void DrawBarTop()
        {
            const float w = 25.6f, h = 10.8f, bareX = 4f, bareY = 0.55f;
            PubUi.Draw("settings", PubUi.Mid(0f, 0f, w, h));
            if (Event.current.type != EventType.Repaint) return;
            Texture2D t = PubUi.Picture("settings");
            float u = bareX / w, v = bareY / h;
            bool over = true;
            for (float x = w * 0.5f; x < PubUi.ScreenW * 0.5f; x += bareX, over = !over)
            {
                GUI.DrawTextureWithTexCoords(PubUi.Mid(-x - bareX * 0.5f, 0f, bareX, h), t, new Rect(over ? u : 0f, 0f, over ? -u : u, 1f));
                GUI.DrawTextureWithTexCoords(PubUi.Mid(x + bareX * 0.5f, 0f, bareX, h), t, new Rect(over ? 1f : 1f - u, 0f, over ? -u : u, 1f));
            }
            over = true;
            for (float y = h * 0.5f; y < PubUi.ScreenH * 0.5f; y += bareY, over = !over)
            {
                var strip = new Rect(0f, over ? 1f : 1f - v, 1f, over ? -v : v);
                GUI.DrawTextureWithTexCoords(PubUi.Mid(0f, y + bareY * 0.5f, w, bareY), t, strip);
                GUI.DrawTextureWithTexCoords(PubUi.Mid(0f, -y - bareY * 0.5f, w, bareY), t, strip);
            }
        }

        void DrawSettings()
        {
            if (PubUi.Picture("settings") != null)
                DrawBarTop();
            else Ui.Shade();
            var card = new MenuCard(settingsPick);
            settingsPick.Begin();

            card.Page(0.95f, Copy.SettingsTitle);
            int lockPct = Mathf.RoundToInt(GameSettings.HorizonLock01 * 100f);
            GameSettings.HorizonLock01 = Mathf.Round(card.SliderRow(1.66f, Copy.HorizonLock, Copy.Percent(lockPct), lockPct, 0f, 100f, 5f, Copy.HorizonLockHelp)) / 100f;
            GameSettings.SloshExaggeration = Mathf.Round(card.SliderRow(2.76f, Copy.SloshOnMe, Copy.Times(GameSettings.SloshExaggeration), GameSettings.SloshExaggeration, 0f, 3f,
                0.1f, Copy.SloshOnMeHelp) * 10f) / 10f;
            GameSettings.Fov = Mathf.Round(card.SliderRow(3.86f, Copy.FieldOfView, Mathf.RoundToInt(GameSettings.Fov).ToString(), GameSettings.Fov, 50f, 110f, 1f, Copy.FieldOfViewHelp));
            GameSettings.CameraShake = card.ChoiceRow(4.94f, Copy.CameraShake, OnOff, GameSettings.CameraShake ? 0 : 1, Copy.CameraShakeHelp) == 0;
            int wobble = card.ChoiceRow(5.72f, Copy.Wobble, Copy.WobbleWords, WobbleAt(GameSettings.Wobble), Copy.WobbleHelp, 0.36f);
            for (int i = 0; i < 3 && WobbleAt(GameSettings.Wobble) != wobble; i++) GameSettings.StepWobble();
            GameSettings.ShowCode = card.ChoiceRow(6.50f, Copy.BoatCode, Copy.ShownHidden, GameSettings.ShowCode ? 0 : 1, Copy.BoatCodeHelp) == 0;

            card.Page(9.05f, Copy.VoiceTitle);
            if (Voice != null) Voice.DrawPage(card);
            card.Help();

            if (Session.InSession && Sign(settingsPick, PubUi.Mid(-5.4f, -4.46f, 4.6f, 1.3f), Copy.LeaveButton, true)) Run.Leave();
            if (Sign(settingsPick, PubUi.Mid(0f, -4.42f, 5.6f, 1.22f), Copy.CloseSettings, true, "", 1.05f, Copy.Key(RunFlow.SettingsKey))) Run.SettingsOpen = false;
            settingsPick.End();
            Sounds(settingsPick);
        }

        internal VoicePanel Voice;
        internal static readonly string[] OnOff = { Copy.On, Copy.Off };
        static int WobbleAt(WobbleComfort w) => w == WobbleComfort.Full ? 0 : w == WobbleComfort.Reduced ? 1 : 2;
    }

    // The two-page menu card the settings are written on (MenuScreen's page and VoicePanel's). Rows are placed in card units:
    // x and y from its top left corner. Each row is one thing for the Picker: the picked one lies in spilled drink, with the
    // player's knife beside it and its help at the foot of the page.
    internal sealed class MenuCard
    {
        const float CardW = 16.6f, Top = 4.75f, PageW = 6.6f;
        readonly Picker pick;
        float left;                        // the page's text column
        string help = "";
        string foot = "";
        float helpLeft, footLeft;

        public MenuCard(Picker pick) => this.pick = pick;

        static float X(float x) => Screen.width * 0.5f + (x - CardW * 0.5f) * PubUi.Unit;
        static float Y(float y) => Screen.height * 0.5f + (y - Top) * PubUi.Unit;
        public static Rect At(float x, float y, float w, float h) => new Rect(X(x), Y(y - h * 0.5f), w * PubUi.Unit, h * PubUi.Unit);

        public void Page(float x, string title)
        {
            left = x;
            Rect r = At(x, 0.86f, PageW, 1f);
            if (Heading != null && Event.current.type == EventType.Repaint)
            {
                Heading.fontSize = Mathf.RoundToInt(0.86f * PubUi.Unit);
                GUI.contentColor = PubUi.OfWords(PubUi.InkRed);
                GUI.Label(r, title.ToUpperInvariant(), Heading);
                GUI.contentColor = Color.white;
            }
            else PubUi.Text(r, title.ToUpperInvariant(), 0.8f, PubUi.InkRed, TextAnchor.MiddleCenter, true);
        }

        static GUIStyle heading;
        static bool headingTried;

        static GUIStyle Heading
        {
            get
            {
                if (headingTried) return heading;
                headingTried = true;
                var font = Resources.Load<Font>("Fonts/TradeWinds-Regular");
                if (font == null) return null;
                heading = new GUIStyle { font = font, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
                heading.normal.textColor = Color.white;
                return heading;
            }
        }

        // The row as one thing to pick, and its marks when it is the picked one.
        bool Row(float y, float above, float below, string about, out bool picked, bool click)
        {
            Rect r = At(left - 0.28f, y + (below - above) * 0.5f, PageW + 0.54f, above + below);
            bool chosen = pick.Item(r, true, out picked, click);
            if (!picked) return chosen;
            help = about;
            helpLeft = left;
            if (Event.current.type == EventType.Repaint)
            {
                PubUi.Draw("row", PubUi.Around(r, 0.05f * PubUi.Unit, 0.05f * PubUi.Unit));
                PubUi.Knife(new Vector2(r.x + 0.02f * PubUi.Unit, r.y + 0.42f * PubUi.Unit), PubUi.Unit, true);
            }
            return chosen;
        }

        void Leader(float y, string label, string value, float size)
        {
            float u = PubUi.Unit, a = PubUi.Width(label, size), room = PageW * u;
            float v = Mathf.Min(PubUi.Width(value, size, true), room - a - 0.3f * u);
            PubUi.Text(At(left, y, PageW, 0.7f), label, size, PubUi.Ink, TextAnchor.MiddleLeft);
            PubUi.Text(new Rect(X(left) + room - v, Y(y - 0.35f), v + 1f, 0.7f * u), value, size, PubUi.Ink, TextAnchor.MiddleRight, true);
            PubUi.Dots(X(left) + a + 0.18f * u, X(left) + room - v - 0.15f * u, Y(y + 0.13f));
        }

        // A name, its value and a slider under them. nudge is one press of left or right.
        public float SliderRow(float y, string label, string value, float now, float from, float to, float nudge, string about)
        {
            Row(y, 0.34f, 0.78f, about, out bool picked, false);
            int by = pick.Nudge(picked);
            if (by != 0) now = Mathf.Clamp(now + by * nudge, from, to);
            Leader(y, label, value, 0.46f);
            return PubUi.Slider(At(left, y + 0.54f, PageW, 0.46f), now, from, to);
        }

        // A name and its choices, the chosen one ringed. A click on a choice takes it; a click elsewhere on the row, E or Enter
        // takes the next one; left and right move along them.
        public int ChoiceRow(float y, string label, string[] options, int now, string about, float gap = 0.52f, float size = 0.46f)
        {
            float u = PubUi.Unit, x = X(left) + PageW * u;
            Event e = Event.current;
            int clicked = -1;
            for (int i = options.Length - 1; i >= 0; i--)
            {
                float w = PubUi.Width(options[i], size, true);
                var word = new Rect(x - w, Y(y) - 0.32f * u, w, 0.64f * u);
                if (e.type == EventType.MouseDown && e.button == 0 && PubUi.Around(word, gap * 0.45f * u, 0.05f * u).Contains(e.mousePosition)) clicked = i;
                x -= w + gap * u;
            }
            if (Row(y, 0.39f, 0.39f, about, out bool picked, true)) now = clicked >= 0 ? clicked : (now + 1) % options.Length;
            now = Mathf.Clamp(now + pick.Nudge(picked), 0, options.Length - 1);
            if (e.type != EventType.Repaint) return now;
            PubUi.Text(At(left, y, PageW, 0.7f), label, size, PubUi.Ink, TextAnchor.MiddleLeft);
            x = X(left) + PageW * u;
            for (int i = options.Length - 1; i >= 0; i--)
            {
                float w = PubUi.Width(options[i], size, true);
                var word = new Rect(x - w, Y(y) - 0.32f * u, w, 0.64f * u);
                PubUi.Text(PubUi.Around(word, 2f, 0f), options[i], size, i == now ? PubUi.Ink : PubUi.InkFaint, TextAnchor.MiddleCenter, i == now);
                if (i == now) PubUi.Ring(word);
                x -= w + gap * u;
            }
            return now;
        }

        // A name and a value that E, Enter, a click, left or right change to the next one. True when it is time to.
        public bool NextRow(float y, string label, string value, string about)
        {
            bool chosen = Row(y, 0.36f, 0.36f, about, out bool picked, true);
            chosen |= pick.Nudge(picked) != 0;
            Leader(y, label, value, 0.46f);
            return chosen;
        }

        // One line for a name, a small slider and how much: the crew's voices.
        public float SmallSliderRow(float y, string label, string value, float now, float from, float to, float nudge, string about)
        {
            Row(y, 0.19f, 0.19f, about, out bool picked, false);
            int by = pick.Nudge(picked);
            if (by != 0) now = Mathf.Clamp(now + by * nudge, from, to);
            PubUi.Text(At(left, y, 2.3f, 0.5f), label, 0.34f, PubUi.Ink, TextAnchor.MiddleLeft);
            PubUi.Text(At(left + PageW - 1.05f, y, 1.05f, 0.5f), value, 0.34f, PubUi.Ink, TextAnchor.MiddleRight, true);
            return PubUi.Slider(At(left + 2.4f, y, 3.05f, 0.36f), now, from, to, 0.62f);
        }

        // The microphone's level: a row of blocks, green as far as it goes.
        public void Blocks(float y, float level01)
        {
            if (Event.current.type != EventType.Repaint) return;
            const int n = 22;
            float w = PageW / n;
            for (int i = 0; i < n; i++)
                PubUi.Draw("block", At(left + (i + 0.5f) * w - 0.2f, y, 0.36f, 0.36f), (i + 0.5f) / n < level01 ? PubUi.BlockOn : PubUi.BlockOff);
        }

        public void Line(float y, string text, float size, Color colour, bool heavy = false, float tall = 0.6f) =>
            PubUi.Text(new Rect(X(left), Y(y - 0.3f), PageW * PubUi.Unit, tall * PubUi.Unit), text, size, colour, tall > 0.6f ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft, heavy, false, tall > 0.6f);

        // What stands at the foot of this page while no row of it is picked.
        public void Foot(string text)
        {
            foot = text;
            footLeft = left;
        }

        // What the picked row does, at the foot of its page.
        public void Help()
        {
            if (foot != "" && (help == "" || helpLeft != footLeft)) { left = footLeft; Line(7.24f, foot, 0.34f, PubUi.Ink); }
            if (help == "") return;
            left = helpLeft;
            Line(7.24f, help, 0.34f, PubUi.Ink);
        }
    }

    // The look every screen shares: a dark translucent panel, white text, sizes scaled to the window (1600 x 900 is 1:1).
    // The menu's own lettering: an atlas of puffy letters made in Blender (tools/blender/menu_font.py), drawn glyph by
    // glyph, each a little off true. Capitals, digits and a few marks only; anything else is skipped. Not ready (and the
    // menu falls back to plain text) when the atlas or its table is missing.
    internal static class MenuFont
    {
        [System.Serializable] sealed class Glyph { public string c; public int x, y, w, h; public float adv; }
        [System.Serializable] sealed class Table { public int tile, pad; public float baseline, space; public int atlasW, atlasH; public Glyph[] glyphs; }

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

        static Face big, small, lit;
        static Texture2D logo, ship, tankard, coin;
        static bool tried;

        static void Load()
        {
            if (tried) return;
            tried = true;
            big = Face.Load("menu_font");
            small = Face.Load("menu_font_small");
            lit = Face.Load("pub_letters");              // the foam letters, brighter (tools/blender/pub_menu)
            logo = PubUi.Picture("logo");
            if (logo == null) logo = Resources.Load<Texture2D>("Ui/menu_logo");
            ship = Resources.Load<Texture2D>("Ui/hud_ship");
            tankard = Resources.Load<Texture2D>("Ui/hud_tankard");
            coin = Resources.Load<Texture2D>("Ui/hud_coin");
        }

        // foam true or false asks for one set of letters, lit up or plain; null goes by size.
        static Face For(float tall, bool? foam = null) => foam == true && lit != null ? lit : !(foam ?? tall >= SmallBelow) && small != null ? small : big;
        // A tile covers 1.6 of a letter's size (tools/blender/menu_font.py SPAN).
        public const float TileOfEm = 1.6f;

        public static bool Ready { get { Load(); return big != null; } }
        public static Texture2D Logo { get { Load(); return logo; } }
        public static Texture2D Ship { get { Load(); return ship; } }
        public static Texture2D Tankard { get { Load(); return tankard; } }
        public static Texture2D Coin { get { Load(); return coin; } }

        // How wide the text draws when a tile is `tall` pixels high. tight under 1 sets the letters closer.
        public static float Width(string text, float tall, bool? foam = null, float tight = 1f)
        {
            Load();
            Face f = For(tall, foam);
            if (f == null) return 0f;
            float k = tall / f.Table.tile, wide = 0f;
            foreach (char ch in text) wide += (f.Glyphs.TryGetValue(ch, out Glyph g) ? g.adv * tight : f.Table.space) * k;
            return wide + 0.12f * tall;
        }

        // The text from x, its tiles' top at top. Big letters each lean their own way.
        public static void Draw(float x, float top, float tall, string text, bool? foam = null, float tight = 1f)
        {
            Load();
            Face f = For(tall, foam);
            if (f == null) return;
            float k = tall / f.Table.tile, pad = f.Table.pad * k;
            bool plain = f == small;
            Matrix4x4 m = GUI.matrix;
            for (int i = 0; i < text.Length; i++)
            {
                if (!f.Glyphs.TryGetValue(text[i], out Glyph g)) { x += f.Table.space * k; continue; }
                float lean = plain ? 0f : Mathf.Sin(i * 12.9898f + text[i] * 0.37f) * 5f * Mathf.Clamp01(tall / 120f);
                float lift = plain ? 0f : Mathf.Sin(i * 78.233f + text[i] * 0.11f) * 0.018f * tall;
                var r = new Rect(x - pad, top + lift - pad, g.w * k, g.h * k);
                if (lean != 0f) GUIUtility.RotateAroundPivot(lean, r.center);
                GUI.DrawTextureWithTexCoords(r, f.Atlas, new Rect(g.x / (float)f.Table.atlasW, g.y / (float)f.Table.atlasH, g.w / (float)f.Table.atlasW, g.h / (float)f.Table.atlasH));
                GUI.matrix = m;
                x += g.adv * tight * k;
            }
        }
    }

    internal static class Ui
    {
        static Texture2D panelTex, shadeTex, barBack, barFill, barWarn, panelWhite;
        static int builtForHeight, builtForWidth;
        public static GUIStyle Panel, Title, Heading, Body, Small, Warning, Button, UnseenField, ChalkField, BigWarning, BigTitle, WarningLeft;
        public static GUIStyle HudSmall, HudBigCentre, HudMid, HudMidCentre, HudMidRight, HudSmallCentre, HudSmallRight, HudWarnCentre;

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
            if (Panel != null && builtForHeight == Screen.height && builtForWidth == Screen.width) return;
            builtForHeight = Screen.height;
            builtForWidth = Screen.width;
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
            HudMid = Text(26, Color.white);
            HudMidCentre = Text(26, Color.white, TextAnchor.UpperCenter);
            HudMidRight = Text(26, Color.white, TextAnchor.UpperRight);
            HudSmallCentre = Text(20, Color.white, TextAnchor.UpperCenter);
            HudSmallRight = Text(20, Color.white, TextAnchor.UpperRight);
            HudWarnCentre = Text(22, new Color(1f, 0.5f, 0.4f), TextAnchor.UpperCenter);
            BigTitle = Text(96, new Color(1f, 0.85f, 0.35f), TextAnchor.MiddleLeft, FontStyle.Bold);
            WarningLeft = Text(19, new Color(1f, 0.5f, 0.4f), TextAnchor.UpperLeft, FontStyle.Bold);
            BigWarning = Text(30, new Color(1f, 0.3f, 0.25f), TextAnchor.MiddleCenter, FontStyle.Bold);
            Button = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(S(22f)), fixedHeight = S(44f) };
            // The join page's code is typed in a field nobody sees: its squares show what is in it.
            UnseenField = new GUIStyle { fontSize = Mathf.RoundToInt(S(48f)), alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Clip };
            UnseenField.normal.textColor = UnseenField.hover.textColor = UnseenField.focused.textColor = UnseenField.active.textColor = Color.clear;
            ChalkField = new GUIStyle { fontSize = Mathf.RoundToInt(PubUi.Unit * 0.62f), alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Clip,
                font = Resources.Load<Font>("Fonts/ShantellSans-ExtraBold") };
            ChalkField.normal.textColor = ChalkField.hover.textColor = ChalkField.focused.textColor = ChalkField.active.textColor = PubUi.OfWords(PubUi.Chalk);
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
            MenuFont.Draw(x, top, tall, word);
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
