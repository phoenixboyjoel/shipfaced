using System;
using System.Collections.Generic;
using System.Text;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // In a session, small and out of the way (the Use prompts stay centred, PlayerController draws them):
    //   dock     the tavern panel, on the left below the controls hint: one line per player with whether they have signed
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
            if (v == RunFlow.View.Dock) DrawDock();
            else if (v == RunFlow.View.Sailing || v == RunFlow.View.Sinking) DrawVoyage(v == RunFlow.View.Sinking);
            string notice = Run.NoticeText;
            if (notice != "") Ui.Text(new Rect(0f, Screen.height - Ui.S(90f), Screen.width, Ui.S(40f)), notice, Ui.Warning);
        }

        // The tavern's HUD, across the top like the voyage's: the crew and who has signed at the left; in the middle what
        // to do and the countdown; at the right how friends join, the settings key and, for a Steam host, the invites.
        void DrawDock()
        {
            bool steamHost = Session.IsHost && Session.OnSteam, code = CodeShown != "";
            float W = Screen.width, m = Ui.S(28f), top = Ui.S(14f);
            Ui.TopShade(Ui.S(steamHost || code ? 210f : 150f));

            // Left: one line a player.
            string[] crew = (DockLine ?? "").Split((char)10);   // one player a line
            for (int i = 0; i < crew.Length; i++)
                Ui.Text(new Rect(m, top + Ui.S(30f) * i, Ui.S(460f), Ui.S(30f)), crew[i], Ui.HudSmall);

            Ui.Text(new Rect(m, top + Ui.S(30f) * crew.Length + Ui.S(6f), Ui.S(560f), Ui.S(30f)), Copy.ShipLine(Boat.Current.Name, Copy.Key(RunFlow.ShipKey)), Ui.HudSmall);

            // Middle: the hint, and under it the clock line, larger.
            float cw = Mathf.Min(W * 0.30f, Ui.S(540f)), cx = (W - cw) * 0.5f;
            Ui.Text(new Rect(cx, top, cw, Ui.S(40f)), HintShown, Ui.HudMidCentre);
            Ui.Text(new Rect(cx, top + Ui.S(48f), cw, Ui.S(44f)), ClockLineShown, Ui.HudBigCentre);

            // Right: the address for friends on this network, and the settings key.
            float rw = Ui.S(520f), rx = W - m - rw, ry = top;
            float coin = MenuFont.Coin != null ? Ui.S(40f) : 0f;
            if (coin > 0f) GUI.DrawTexture(new Rect(W - m - coin, top - Ui.S(2f), coin, coin), MenuFont.Coin);
            Ui.Text(new Rect(rx, top, rw - coin - (coin > 0f ? Ui.S(6f) : 0f), Ui.S(40f)), Copy.PurseLine(Run.Purse), Ui.HudMidRight);
            ry += Ui.S(44f);
            // A boat with a code is on Steam and shows no address, so the join-look picture leaves it out too.
            if (Session.IsHost && !Session.OnSteam && lanAddress != null && CodeForPicture == null)
            {
                AddressShown = Copy.HostAddress(lanAddress);
                Ui.Text(new Rect(rx, ry, rw, Ui.S(30f)), AddressShown, Ui.HudSmallRight);
                ry += Ui.S(32f);
            }
            Ui.Text(new Rect(rx, ry, rw, Ui.S(30f)), Copy.SettingsKeyHint(Copy.Key(RunFlow.SettingsKey)), Ui.HudSmallRight);
            if (code)
            {
                Ui.Text(new Rect(rx, ry + Ui.S(32f), rw, Ui.S(44f)), Copy.CodeLine(GameSettings.ShowCode ? CodeShown : Copy.CodeHidden), Ui.HudBigRight);
                Ui.Text(new Rect(rx, ry + Ui.S(80f), rw, Ui.S(30f)), Copy.CopyCodeHint(Copy.Key(CopyCodeKey), Time.unscaledTime < copiedUntil), Ui.HudSmallRight);
                if (steamHost)
                {
                    InviteButtonShown = true;
                    InvitesUnavailableShown = CopyButtonShown = false;
                    SteamIdShown = "";
                    if (GUI.Button(new Rect(W - m - Ui.S(260f), ry + Ui.S(114f), Ui.S(260f), Ui.S(44f)), Copy.InviteFriendsButton, Ui.Button)) SteamLobby.Instance.OpenInviteOverlay();
                }
            }
            else if (steamHost)
            {
                GUILayout.BeginArea(new Rect(W - m - Ui.S(700f), ry + Ui.S(36f), Ui.S(700f), Ui.S(120f)));
                DrawNoCode();
                GUILayout.EndArea();
            }
        }

        // Hosting on Steam with no code (yet): why, and the Steam ID a friend can type in the same field.
        void DrawNoCode()
        {
            var lobby = SteamLobby.Instance;
            string id = lobby != null ? lobby.LocalSteamId : "";
            GUILayout.Space(Ui.S(6f));
            InviteButtonShown = false;
            InvitesUnavailableShown = lobby == null || !lobby.Creating;
            Ui.Line(InvitesUnavailableShown ? Copy.InvitesUnavailable : Copy.SettingUpInvites, Ui.Small);
            GUILayout.BeginHorizontal();
            Ui.Line(Copy.SteamIdLine(id), Ui.Body);
            SteamIdShown = id;
            CopyButtonShown = true;
            if (GUILayout.Button(Copy.CopyButton, Ui.Button, GUILayout.Width(Ui.S(120f)))) GUIUtility.systemCopyBuffer = id;
            GUILayout.EndHorizontal();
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
