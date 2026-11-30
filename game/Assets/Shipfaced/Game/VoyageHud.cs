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
    //            Hosting on Steam adds: Invite Friends (the Steam invite overlay for the lobby) and the lobby member count
    //            when there is a lobby, else "invites unavailable"; and always the host's Steam ID with a Copy button.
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
            if (!dock || !Session.IsHost || Session.OnSteam) AddressShown = "";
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
            if (notice != "") GUI.Label(new Rect(0f, Screen.height - Ui.S(90f), Screen.width, Ui.S(40f)), notice, Ui.Warning);
        }

        void DrawDock()
        {
            bool steamHost = Session.IsHost && Session.OnSteam;
            int players = Mathf.Max(1, ids.Count);
            float w = Ui.S(steamHost ? 760f : 560f), h = Ui.S(32f + 24f * players + 34f + 30f + 30f + (steamHost ? 84f : 0f));
            GUILayout.BeginArea(new Rect(Ui.S(16f), Ui.S(100f), w, h), Ui.Panel);
            GUILayout.Label(DockLine ?? "", Ui.Small);
            GUILayout.Label(HintShown, Ui.Body);
            GUILayout.Label(ClockLineShown, Ui.Body);
            GUILayout.BeginHorizontal();
            if (Session.IsHost && !Session.OnSteam && lanAddress != null)
            {
                AddressShown = Copy.HostAddress(lanAddress);
                GUILayout.Label(AddressShown, Ui.Small);
            }
            GUILayout.Label(Copy.SettingsKeyHint(Copy.Key(RunFlow.SettingsKey)), Ui.Small);
            GUILayout.EndHorizontal();
            if (steamHost) DrawSteamInvites();
            GUILayout.EndArea();
        }

        void DrawSteamInvites()
        {
            var lobby = SteamLobby.Instance;
            string id = lobby != null ? lobby.LocalSteamId : "";
            GUILayout.Space(Ui.S(6f));
            GUILayout.BeginHorizontal();
            bool hasLobby = lobby != null && lobby.HasLobby;
            InviteButtonShown = hasLobby;
            InvitesUnavailableShown = !hasLobby && (lobby == null || !lobby.Creating);
            if (hasLobby)
            {
                if (GUILayout.Button(Copy.InviteFriendsButton, Ui.Button, GUILayout.Width(Ui.S(260f)))) lobby.OpenInviteOverlay();
                GUILayout.Label(Copy.LobbyMembers(lobby.MemberCount, Session.MaxPlayers), Ui.Body);
            }
            else GUILayout.Label(InvitesUnavailableShown ? Copy.InvitesUnavailable : Copy.SettingUpInvites, Ui.Small);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label(Copy.SteamIdLine(id), Ui.Body);
            SteamIdShown = id;
            CopyButtonShown = true;
            if (GUILayout.Button(Copy.CopyButton, Ui.Button, GUILayout.Width(Ui.S(120f)))) GUIUtility.systemCopyBuffer = id;
            GUILayout.EndHorizontal();
        }

        void DrawVoyage(bool sunk)
        {
            var sim = Sim;
            float w = Ui.S(PanelWidth), h = Ui.S(226f), x = Ui.S(16f), y = Ui.S(16f);
            GUI.Box(new Rect(x, y, w, h), GUIContent.none, Ui.Panel);
            float ix = x + Ui.S(PanelInset), iw = w - Ui.S(2f * PanelInset);
            GUI.Label(new Rect(ix, y + Ui.S(10f), iw, Ui.S(28f)), Copy.VoyageLabel, Ui.Body);
            Ui.Bar(new Rect(ix, y + Ui.S(42f), iw, Ui.S(16f)), DisplayedProgress, false);
            bool past = sim.Hull.PastTheLine;
            GUI.Label(new Rect(ix, y + Ui.S(64f), iw, Ui.S(28f)), Copy.Flood(Mathf.RoundToInt(sim.Hull.Flood01 * 100f)), past ? Ui.Warning : Ui.Body);
            GUI.Label(new Rect(ix, y + Ui.S(94f), iw, Ui.S(26f)), Copy.PurseLine(Run.Purse), Ui.Small);
            GUI.Label(new Rect(ix, y + Ui.S(120f), iw, Ui.S(26f)), crewRow, Ui.Small);
            GUI.Label(new Rect(ix, y + Ui.S(146f), iw, Ui.S(26f)), cratesRow, Ui.Small);
            DrawPips(ix, y + Ui.S(176f), iw);
            if (past || sunk)
                GUI.Label(new Rect(0f, Ui.S(110f), Screen.width, Ui.S(48f)), sunk ? Copy.Sinking : Copy.PastTheLine, Ui.BigWarning);
        }

        // The health row: the label and VitalsRules.MaxHealth small squares, the first HealthOf(this player) filled.
        void DrawPips(float ix, float rowY, float iw)
        {
            if (Vitals == null) return;
            int filled = Mathf.Clamp(Vitals.HealthOf(Session.LocalId), 0, VitalsRules.MaxHealth);
            GUI.Label(new Rect(ix, rowY - Ui.S(4f), Ui.S(PipsLabelWidth), Ui.S(26f)), Copy.HealthLabel, Ui.Small);
            float size = Ui.S(PipSize), gap = Ui.S(PipGap), px = ix + Ui.S(PipsLabelWidth);
            for (int i = 0; i < VitalsRules.MaxHealth; i++) Ui.Pip(new Rect(px + i * (size + gap), rowY, size, size), i < filled);
            PipsShown = filled;
            pipsDrawnFrame = Time.frameCount;
        }
    }
}
