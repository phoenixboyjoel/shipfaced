using System;
using System.Collections.Generic;
using System.Text;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // In a session, small and out of the way (the Use prompts stay centred, PlayerController draws them):
    //   dock     hung along the top (PubUi): on a paper at the left one line per player with whether they have signed
    //            (DockLine), the hint line (Copy.CloseChestHint while the looks chest is open; Copy.SignHint, or UnsignHint
    //            once signed, when this player is in the board's reach (NoticeBoard.InReach); Copy.ChestHint in the chest's
    //            reach (LooksChest.InReach); else GoToBoardHint), the last-call or countdown line with the board's clock
    //            (NoticeBoard.ClockText; empty while waiting), and the settings key. A LAN host also sees the address
    //            friends join at (AddressShown).
    //            On Steam everyone aboard sees the boat's code (CodeShown), copied with CopyCodeKey (hidden as question
    //            marks with GameSettings.ShowCode off, and still copied); the host also gets Invite Friends (the Steam overlay).
    //            Without a lobby the host sees that Steam gave no code, and its Steam ID with a Copy button instead.
    //            At sea the host sees how many friends wait for the next port.
    //   voyage   a corner panel: a voyage progress bar from Clock.Progress01, the flood percent (a large red warning once
    //            past the line, and when the boat has gone under), the purse, the crew and the Nibblers aboard, and on its own row
    //            the salvage crates aboard (Copy.CrewLine, SalvageCrew.AboardCount), and at the bottom the health row
    //            (Copy.HealthLabel and five pips, the first CrewVitals.HealthOf(this player) filled; PipsShown).
    // The slate goes up out of sight while the floor board (CodeBoard) shows the same code and can be read from where the player
    // stands (SlateHidden).
    // In any view in a session, RunFlow.NoticeText (an invite answered while already in a session) shows under the panel.
    // DisplayedProgress, ProgressShown, CrewLineShown, DockLine, HintShown, ClockLineShown, AddressShown and the Steam fields are what this
    // window shows, for scenarios.
    public sealed class VoyageHud : MonoBehaviour
    {
        internal NetSession Session;
        internal RunFlow Run;
        internal NibblerCrew Crew;

        public float DisplayedProgress { get; private set; } = -1f;
        public long LastDrawnAt { get; private set; }      // DateTime.UtcNow.Ticks when DisplayedProgress was taken
        public bool ProgressShown { get; private set; }
        public string DockLine { get; private set; }          // one line per player, "\n" between them
        public string HintShown { get; private set; } = "";
        public string ClockLineShown { get; private set; } = "";
        // The join address line the last drawn tavern panel showed ("" when it was not drawn).
        public string AddressShown { get; private set; } = "";
        // What the last drawn dock showed of the Steam part ("" and false when it was not drawn).
        public string SteamIdShown { get; private set; } = "";
        public string CodeShown { get; private set; } = "";
        internal static string CodeForPicture;     // the join-look scenario: a code to draw without a lobby
        public bool CopyButtonShown { get; private set; }
        public bool InviteButtonShown { get; private set; }
        public bool InvitesUnavailableShown { get; private set; }
        // The crew line the voyage panel shows (Copy.CrewLine); "" outside the voyage.
        public string CrewLineShown { get; private set; } = "";
        // The filled pips the voyage panel drew this frame; -1 when it drew none (none drawn last frame).
        public int PipsShown { get; private set; } = -1;
        internal CrewVitals Vitals;

        // The voyage panel's width and the inset of its text on each side, before Ui.S scaling (art-salvage measures the top
        // line against these).
        internal const float PanelWidth = 330f, PanelInset = 16f;
        const float PipsLabelWidth = 84f, PipSize = 18f, PipGap = 6f;
        int pipsDrawnFrame = -1;

        public const KeyCode CopyCodeKey = KeyCode.C;
        // Frames this window has been ashore, up to one more than DockFrames. The tavern's HUD waits that many: in the first ones
        // after Host the camera is still the menu's.
        const int DockFrames = 3;
        int dockFrames;
        float copiedUntil = -1f;
        string lanAddress;
        const string CrewRowSeparator = "   ";   // between the parts of Copy.CrewLine
        string crewRow = "", cratesRow = "";
        int shownPlayers, shownNibblers, shownCrates;
        readonly StringBuilder sb = new StringBuilder();
        readonly List<int> ids = new List<int>();

        static SimSync Sim => SimSync.Instance;

        void Start()
        {
            // A private LAN address (192.168, 10, 172.16 to 31) when there is one, else any IPv4 that is not loopback.
            try
            {
                foreach (var a in System.Net.Dns.GetHostAddresses(System.Net.Dns.GetHostName()))
                {
                    if (a.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork || System.Net.IPAddress.IsLoopback(a)) continue;
                    byte[] b = a.GetAddressBytes();
                    bool lan = b[0] == 192 && b[1] == 168 || b[0] == 10 || b[0] == 172 && b[1] >= 16 && b[1] <= 31;
                    if (lan) { lanAddress = a.ToString(); break; }
                    if (lanAddress == null) lanAddress = a.ToString();
                }
            }
            catch (Exception e) { Debug.Log("VoyageHud: no LAN address (" + e.Message + ")"); }
        }

        // Taken in Update, so the shown values are this frame's; OnGUI draws them.
        void Update()
        {
            if (pipsDrawnFrame < Time.frameCount - 1) PipsShown = -1;   // the row was not drawn last frame
            var v = Run.Active ? Run.Current : RunFlow.View.Menu;
            ProgressShown = v == RunFlow.View.Sailing || v == RunFlow.View.Sinking;
            if (ProgressShown)
            {
                DisplayedProgress = Sim.Clock.Progress01;
                LastDrawnAt = DateTime.UtcNow.Ticks;
            }
            if (ProgressShown) TakeCrewLine();
            else CrewLineShown = "";
            bool dock = v == RunFlow.View.Dock;
            DockLine = dock ? BuildDockLine() : null;
            HintShown = dock ? BuildHint() : "";
            ClockLineShown = dock ? BuildClockLine() : "";
            if (!dock || !Session.IsHost || Session.OnSteam || CodeForPicture != null) AddressShown = "";
            var lobby = SteamLobby.Instance;
            CodeShown = !dock ? "" : CodeForPicture ?? (Session.OnSteam && lobby != null ? lobby.Code : "");
            if (CodeBoard.Instance != null) CodeBoard.Instance.Show(CodeShown == "" ? "" : GameSettings.ShowCode ? CodeShown : Copy.CodeHidden);
            var tavern = Tavern.Instance;
            dockFrames = dock && tavern != null && tavern.Ashore ? Mathf.Min(dockFrames + 1, DockFrames + 1) : 0;
            MoveSlate(dock);
            if (CodeShown != "" && Run.HumanInput && !Run.SettingsOpen && Input.GetKeyDown(CopyCodeKey))
            {
                GUIUtility.systemCopyBuffer = CodeShown;
                copiedUntil = Time.unscaledTime + 3f;
            }
            if (!dock || !Session.IsHost || !Session.OnSteam)
            {
                SteamIdShown = "";
                CopyButtonShown = InviteButtonShown = InvitesUnavailableShown = false;
            }
        }

        // Rebuilt only when a number changes. The whole line does not fit the panel's width, so it is drawn as two rows, cut
        // at the last separator: the crew and the Nibblers, then the crates aboard.
        void TakeCrewLine()
        {
            int players = Session.PlayerIds.Count, nibblers = Crew != null ? Crew.All.Count : 0;
            int crates = Run.Salvage != null ? Run.Salvage.AboardCount() : 0;
            if (CrewLineShown != "" && players == shownPlayers && nibblers == shownNibblers && crates == shownCrates) return;
            shownPlayers = players;
            shownNibblers = nibblers;
            shownCrates = crates;
            CrewLineShown = Copy.CrewLine(players, nibblers, crates);
            CrewRows(CrewLineShown, out crewRow, out cratesRow);
        }

        // The two rows the voyage panel draws a crew line as: cut at the last separator; the second row is "" when there is none.
        internal static void CrewRows(string line, out string crew, out string crates)
        {
            int cut = line.LastIndexOf(CrewRowSeparator, StringComparison.Ordinal);
            crew = cut > 0 ? line.Substring(0, cut) : line;
            crates = cut > 0 ? line.Substring(cut + CrewRowSeparator.Length) : "";
        }

        string BuildDockLine()
        {
            ids.Clear();
            ids.AddRange(Session.PlayerIds);
            ids.Sort();
            sb.Clear();
            foreach (int id in ids)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(Copy.SignedEntry(Copy.PlayerName(id, Session.LocalId), Run.HasSigned(id)));
            }
            return sb.ToString();
        }

        // In the order the use key tries them (Tavern): an open chest, the board, the chest.
        string BuildHint()
        {
            var board = NoticeBoard.Instance;
            var chest = LooksChest.Instance;
            if (chest != null && chest.Open) return Copy.CloseChestHint;
            if (board != null && board.InReach(Run.Player)) return Run.HasSigned(Session.LocalId) ? Copy.UnsignHint : Copy.SignHint;
            if (chest != null && chest.InReach(Run.Player)) return Copy.ChestHint;
            return Copy.GoToBoardHint;
        }

        string BuildClockLine()
        {
            var board = NoticeBoard.Instance;
            string clock = board != null ? board.ClockText : "";
            if (clock == "") return "";
            return Run.Sign == SignOnState.Countdown ? Copy.CountdownLine(clock) : Copy.LastCallLine(clock);
        }

        void OnGUI()
        {
            if (!Run.Active || !Session.InSession || Run.SettingsOpen) return;
            Ui.Begin();
            var v = Run.Current;
            if (v == RunFlow.View.Dock) { if (dockFrames > DockFrames) DrawDock(); }
            else if (v == RunFlow.View.Sailing || v == RunFlow.View.Sinking) DrawVoyage(v == RunFlow.View.Sinking);
            string notice = Run.NoticeText;
            if (notice != "") Ui.Text(new Rect(0f, Screen.height - Ui.S(90f), Screen.width, Ui.S(40f)), notice, Ui.Warning);
        }

        // The tavern's HUD, hung along the top of the screen: a paper with the crew, who has signed and the ship at the left; in
        // the middle planks with what to do and the countdown; at the right the slate with the boat's code, and under it the
        // settings key, the purse and, for a Steam host, the invites.
        void DrawDock()
        {
            bool steamHost = Session.IsHost && Session.OnSteam, code = CodeShown != "";
            DrawCrewPaper();
            DrawHints();

            // What is on the slate: the code; or why there is none yet; or the address for friends on this network. A boat with a
            // code is on Steam and shows no address, so the join-look picture leaves it out too.
            bool noCode = !code && steamHost, address = !code && Session.IsHost && !Session.OnSteam && lanAddress != null && CodeForPicture == null;
            if (address) AddressShown = Copy.HostAddress(lanAddress);
            float down = code ? 1f - slateUp : 1f, u = PubUi.Unit;
            const float X = 2.55f, SlateW = 4.02f, SlateH = 2.13f;      // the slate's middle from the right edge, and its size
            float foot = 0f;
            if (code || noCode || address)
            {
                float y = Mathf.Lerp(-1.6f, 1.5f, down);
                var slate = PubUi.FromRight(X, y, SlateW, SlateH);
                foreach (float side in new[] { -1.63f, 1.63f }) PubUi.Rope(slate.center.x + side * u, 0f, slate.y, 0.8f);
                foot = Mathf.Max(0f, slate.yMax);
                DrawSlate(slate, code, noCode);
            }

            // The settings key and the purse, on two planks hung from the slate, or from the top of the screen without it.
            float mid = foot + 0.56f * u;
            var settings = new Rect(Screen.width - 4.74f * u, mid - 0.33f * u, 2.56f * u, 0.66f * u);
            var purse = new Rect(Screen.width - 2.08f * u, settings.y, 1.70f * u, settings.height);
            foreach (var r in new[] { settings, purse })
            {
                PubUi.Rope(r.x + 0.3f * u, Mathf.Max(0f, foot - 0.1f * u), r.y + 0.12f * u, 0.6f);
                PubUi.Rope(r.xMax - 0.3f * u, Mathf.Max(0f, foot - 0.1f * u), r.y + 0.12f * u, 0.6f);
                PubUi.Plank(r);
            }
            PubUi.Keyed(PubUi.Around(settings, -0.12f * u, 0f), Copy.SettingsKeyHint(Copy.Key(RunFlow.SettingsKey)), 0.33f, PubUi.Cream, true, true);
            float coin = 0.5f * u;
            if (MenuFont.Coin != null) GUI.DrawTexture(new Rect(purse.x + 0.16f * u, mid - coin * 0.5f, coin, coin), MenuFont.Coin);
            PubUi.Text(new Rect(purse.x + 0.72f * u, purse.y, purse.width - 0.9f * u, purse.height), Run.Purse.ToString(), 0.42f, PubUi.Cream, TextAnchor.MiddleCenter, true, true);
            foot = purse.yMax;

            // The slate is up out of sight: a plank says how to copy the code in its place, and when it has been.
            if (code && slateUp > 0.5f)
            {
                var r = new Rect(Screen.width - 4.74f * u, foot + 0.2f * u, 4.36f * u, 0.66f * u);
                PubUi.Plank(r);
                bool copied = Time.unscaledTime < copiedUntil;
                PubUi.Keyed(PubUi.Around(r, -0.12f * u, 0f), Copy.CopyCodeHint(Copy.Key(CopyCodeKey), copied), 0.33f, copied ? PubUi.ChalkGreen : PubUi.Cream, true, true);
                foot = r.yMax;
            }
            if (!steamHost) return;
            var button = new Rect(Screen.width - 4.74f * u, foot + 0.2f * u, 4.36f * u, 0.7f * u);
            if (code)
            {
                InviteButtonShown = true;
                InvitesUnavailableShown = CopyButtonShown = false;
                SteamIdShown = "";
                if (PlankButton(button, Copy.InviteFriendsButton)) SteamLobby.Instance.OpenInviteOverlay();
            }
            else
            {
                CopyButtonShown = true;
                if (PlankButton(button, Copy.CopyButton)) GUIUtility.systemCopyBuffer = SteamIdShown;
            }
        }

        // One line a player on a pinned paper, and the ship under them.
        void DrawCrewPaper()
        {
            if (Event.current.type != EventType.Repaint) return;
            float u = PubUi.Unit, line = 0.445f;
            string[] crew = (DockLine ?? "").Split((char)10);   // one player a line
            float tall = 0.34f + line * (crew.Length + 1);
            float names = PubUi.Width(Copy.ShipLabel, 0.345f), states = PubUi.Width(Boat.Current.Name, 0.36f, true);
            foreach (string c in crew)
            {
                string who = Before(c);
                names = Mathf.Max(names, PubUi.Width(who, 0.345f));
                states = Mathf.Max(states, PubUi.Width(After(c, who), 0.36f, true));
            }
            names = Mathf.Min(names, 1.6f * u);
            var paper = new Rect(0.64f * u, 0.40f * u, Mathf.Clamp(names + states + 0.9f * u, 4.27f * u, 4.7f * u), tall * u);
            PubUi.Paper(paper);
            float x = paper.x + 0.45f * u, value = x + names + 0.24f * u, room = paper.xMax - value - 0.16f * u, y = paper.y + 0.20f * u;
            float size = 0.36f * Mathf.Min(1f, room / Mathf.Max(1f, states));       // one size for every row
            foreach (string c in crew)
            {
                string who = Before(c);
                bool signed = c == Copy.SignedEntry(who, true);
                PubUi.Text(new Rect(x, y, names + 2f, line * u), who, 0.345f, PubUi.Ink, TextAnchor.MiddleLeft);
                PubUi.Text(new Rect(value, y, room, line * u), After(c, who), size, signed ? PubUi.InkGreen : PubUi.InkRed, TextAnchor.MiddleLeft, true);
                y += line * u;
            }
            PubUi.Text(new Rect(x, y, names + 2f, line * u), Copy.ShipLabel, 0.345f, PubUi.Ink, TextAnchor.MiddleLeft);
            PubUi.Text(new Rect(value, y, room, line * u), Boat.Current.Name, size, PubUi.Ink, TextAnchor.MiddleLeft, true);
        }

        static string After(string entry, string who) => entry.Length > who.Length + 2 ? entry.Substring(who.Length + 2) : "";

        static string Before(string entry)
        {
            int cut = entry.IndexOf(": ", StringComparison.Ordinal);
            return cut < 0 ? entry : entry.Substring(0, cut);
        }

        // What to do, on a plank on ropes; at the board the ship key under it; during a call the clock, larger.
        void DrawHints()
        {
            float u = PubUi.Unit, mid = Screen.width * 0.5f, y = 0.74f * u, tall = 0.75f * u;
            var board = NoticeBoard.Instance;
            bool atBoard = Run.ShopOpenForBusiness && board != null && board.InReach(Run.Player);
            float from = 0f;
            void Hang(string text, float size, float high, Color colour, bool heavy)
            {
                if (text == "") return;
                // Never wider than the room between the paper and the slate.
                float w = Mathf.Min(PubUi.KeyedWidth(text, size) + 0.9f, PubUi.ScreenW - 11.2f) * u;
                var r = new Rect(mid - w * 0.5f, y - high * 0.5f, w, high);
                foreach (float side in new[] { -1f, 1f }) PubUi.Rope(mid + side * (w * 0.5f - 0.7f * u), from, r.y + 0.12f * u, 0.8f);
                PubUi.Plank(r);
                PubUi.Keyed(PubUi.Around(r, -0.3f * u, 0f), text, size, colour, true, heavy);
                from = r.yMax - 0.1f * u;
                y = r.yMax + 0.22f * u + tall * 0.5f;
            }
            Hang(HintShown, 0.33f, tall, PubUi.Cream, false);
            if (ClockLineShown != "") { y += 0.08f * u; Hang(ClockLineShown, 0.44f, 0.94f * u, PubUi.ChalkYellow, true); }
            if (atBoard) Hang(Copy.ShipHint(Boat.Current.Name, Copy.Key(RunFlow.ShipKey)), 0.30f, tall * 0.92f, PubUi.Cream, false);
        }

        void DrawSlate(Rect slate, bool code, bool noCode)
        {
            float u = PubUi.Unit;
            PubUi.Draw("slate", PubUi.Around(slate, 0.615f * u, 0.655f * u));
            Rect Line(float down, float tall) => new Rect(slate.x + 0.12f * u, slate.y + (down - tall * 0.5f) * u, slate.width - 0.24f * u, tall * u);
            if (code)
            {
                PubUi.Text(Line(0.34f, 0.5f), Copy.BoatCode, 0.33f, PubUi.ChalkSoft);
                PubUi.ChalkText(Line(1.02f, 1f).center, GameSettings.ShowCode ? CodeShown : Copy.CodeHidden, 0.80f, PubUi.ChalkYellow, 0.09f, slate.width - 0.4f * u);
                bool copied = Time.unscaledTime < copiedUntil;
                PubUi.Keyed(Line(1.78f, 0.5f), Copy.CopyCodeHint(Copy.Key(CopyCodeKey), copied), 0.295f, copied ? PubUi.ChalkGreen : PubUi.ChalkSoft, false, copied);
                return;
            }
            if (!noCode)
            {
                int cut = AddressShown.IndexOf(": ", StringComparison.Ordinal);
                PubUi.Text(Line(0.52f, 0.5f), AddressShown.Substring(0, cut), 0.33f, PubUi.ChalkSoft);
                PubUi.Text(Line(1.24f, 0.9f), AddressShown.Substring(cut + 2), 0.56f, PubUi.ChalkYellow, TextAnchor.MiddleCenter, true);
                return;
            }
            // Hosting on Steam with no code (yet): why, and the Steam ID a friend can type in the same field.
            var lobby = SteamLobby.Instance;
            SteamIdShown = lobby != null ? lobby.LocalSteamId : "";
            InviteButtonShown = false;
            InvitesUnavailableShown = lobby == null || !lobby.Creating;
            PubUi.Text(Line(0.62f, 1.1f), InvitesUnavailableShown ? Copy.InvitesUnavailable : Copy.SettingUpInvites, 0.28f, PubUi.ChalkSoft, TextAnchor.MiddleCenter, false, false, true);
            string id = Copy.SteamIdLine(SteamIdShown);
            int number = id.LastIndexOf(": ", StringComparison.Ordinal);
            PubUi.Text(Line(1.38f, 0.4f), number < 0 ? "" : id.Substring(0, number), 0.26f, PubUi.ChalkSoft);
            PubUi.Text(Line(1.78f, 0.5f), id.Substring(number < 0 ? 0 : number + 2), 0.38f, PubUi.ChalkYellow, TextAnchor.MiddleCenter, true);
        }

        // A plank that is pressed: lighter under the pointer.
        static bool PlankButton(Rect r, string text)
        {
            Event e = Event.current;
            bool over = GUI.enabled && r.Contains(e.mousePosition);
            PubUi.Plank(r);
            PubUi.Text(r, text, 0.36f, over ? PubUi.ChalkYellow : PubUi.Cream, TextAnchor.MiddleCenter, true, true);
            if (!over || e.type != EventType.MouseDown || e.button != 0) return false;
            e.Use();
            return true;
        }

        // The slate goes up out of the way while the floor board shows the same code and can be read from here. It waits a
        // moment before it moves, so a glance across the room does not make it bob.
        const float SlateWaits = 0.35f, SlateTakes = 0.25f;
        float slateUp, slateTurnedAt;
        bool hadCode;
        bool slateWanted;
        // Whether the slate is on its way out of sight, or out of it (scenarios).
        public bool SlateHidden => slateWanted && slateUp > 0f;

        void MoveSlate(bool dock)
        {
            var board = CodeBoard.Instance;
            bool up = dock && CodeShown != "" && board != null && board.Reads(Camera.main, Session, Crew != null ? Crew.Players : null);
            // On coming in, and when the code first comes, the slate is where it belongs at once: the board may already show it.
            if (dockFrames <= DockFrames || CodeShown != "" && !hadCode)
            {
                slateWanted = up;
                slateUp = up ? 1f : 0f;
                slateTurnedAt = Time.unscaledTime;
            }
            hadCode = CodeShown != "";
            if (up != slateWanted && Time.unscaledTime - slateTurnedAt > SlateWaits) { slateWanted = up; slateTurnedAt = Time.unscaledTime; }
            else if (up == slateWanted) slateTurnedAt = Time.unscaledTime;
            slateUp = !dock ? 0f : Mathf.MoveTowards(slateUp, slateWanted ? 1f : 0f, Time.unscaledDeltaTime / SlateTakes);
        }

        // The voyage HUD, across the top of the screen: health at the left; in the middle the voyage's track with a marker
        // for the boat, and under it how flooded the hull is; at the right the purse, the crates aboard and the crew.
        void DrawVoyage(bool sunk)
        {
            var sim = Sim;
            float W = Screen.width, m = Ui.S(28f), top = Ui.S(14f);
            Ui.TopShade(Ui.S(150f));

            // Left: health.
            Ui.Text(new Rect(m, top, Ui.S(300f), Ui.S(40f)), Copy.HealthLabel, Ui.HudMid);
            DrawPips(m, top + Ui.S(46f));

            // Middle: the voyage and the flood.
            float cw = Mathf.Min(W * 0.42f, Ui.S(760f)), cx = (W - cw) * 0.5f;
            Ui.Text(new Rect(cx, top - Ui.S(4f), cw, Ui.S(40f)), Copy.VoyageLabel, Ui.HudMidCentre);
            var track = new Rect(cx, top + Ui.S(42f), cw, Ui.S(18f));
            Ui.Bar(track, DisplayedProgress, false);
            float at = track.x + track.width * Mathf.Clamp01(DisplayedProgress);
            // The boat rides the track, bobbing and rocking; a plain upright stands in when its picture is missing.
            if (MenuFont.Ship != null)
            {
                float size = Ui.S(56f), bob = Ui.S(3.5f) * Mathf.Sin(Time.time * 2.3f);
                var boat = new Rect(at - size * 0.5f, track.y + track.height * 0.5f - size * 0.72f + bob, size, size);
                Matrix4x4 was = GUI.matrix;
                GUIUtility.RotateAroundPivot(7f * Mathf.Sin(Time.time * 1.7f + 0.6f), new Vector2(boat.center.x, boat.yMax));
                GUI.DrawTexture(boat, MenuFont.Ship);
                GUI.matrix = was;
            }
            else Ui.Marker(new Rect(at - Ui.S(7f), track.y - Ui.S(7f), Ui.S(14f), track.height + Ui.S(14f)));
            bool past = sim.Hull.PastTheLine;
            float fw = cw * 0.6f, fx = (W - fw) * 0.5f;
            Ui.Bar(new Rect(fx, top + Ui.S(76f), fw, Ui.S(12f)), sim.Hull.Flood01, true);
            Ui.Text(new Rect(cx, top + Ui.S(92f), cw, Ui.S(34f)), Copy.Flood(Mathf.RoundToInt(sim.Hull.Flood01 * 100f)), past ? Ui.HudWarnCentre : Ui.HudSmallCentre);

            // Right: the purse, then the crates and the crew.
            float rw = Ui.S(520f), rx = W - m - rw;
            // The purse, with a coin at its right end when there is a picture of one.
            float coin = MenuFont.Coin != null ? Ui.S(40f) : 0f;
            if (coin > 0f) GUI.DrawTexture(new Rect(W - m - coin, top - Ui.S(2f), coin, coin), MenuFont.Coin);
            Ui.Text(new Rect(rx, top, rw - coin - (coin > 0f ? Ui.S(6f) : 0f), Ui.S(40f)), Copy.PurseLine(Run.Purse), Ui.HudMidRight);
            Ui.Text(new Rect(rx, top + Ui.S(44f), rw, Ui.S(30f)), cratesRow, Ui.HudSmallRight);
            Ui.Text(new Rect(rx, top + Ui.S(76f), rw, Ui.S(30f)), crewRow, Ui.HudSmallRight);

            int friends = Session.IsHost && SteamLobby.Instance != null ? SteamLobby.Instance.WaitingFriends : 0;
            if (friends > 0) Ui.Text(new Rect(rx, top + Ui.S(108f), rw, Ui.S(30f)), Copy.FriendsWaiting(friends), Ui.HudSmallRight);

            if (past || sunk)
                Ui.Text(new Rect(0f, Ui.S(170f), Screen.width, Ui.S(48f)), sunk ? Copy.Sinking : Copy.PastTheLine, Ui.BigWarning);
        }

        // The health pips: VitalsRules.MaxHealth squares from x, the first HealthOf(this player) filled.
        void DrawPips(float x, float rowY)
        {
            if (Vitals == null) return;
            int filled = Mathf.Clamp(Vitals.HealthOf(Session.LocalId), 0, VitalsRules.MaxHealth);
            float size = Ui.S(PipSize * 1.6f), gap = Ui.S(PipGap * 1.4f);
            // A tankard a point: full ones bright, spent ones dark and faint. Squares when the picture is missing.
            Texture2D mug = MenuFont.Tankard;
            if (mug != null)
            {
                float big = Ui.S(44f), step = Ui.S(40f);
                Color was = GUI.color;
                for (int i = 0; i < VitalsRules.MaxHealth; i++)
                {
                    GUI.color = i < filled ? was : new Color(0.22f, 0.17f, 0.14f, 0.6f);
                    GUI.DrawTexture(new Rect(x - Ui.S(4f) + i * step, rowY - Ui.S(8f), big, big), mug);
                }
                GUI.color = was;
            }
            else for (int i = 0; i < VitalsRules.MaxHealth; i++) Ui.Pip(new Rect(x + i * (size + gap), rowY, size, size), i < filled);
            PipsShown = filled;
            pipsDrawnFrame = Time.frameCount;
        }
    }
}
