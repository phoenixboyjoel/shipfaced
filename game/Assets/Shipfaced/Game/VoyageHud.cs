using System;
using System.Collections.Generic;
using System.Text;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // In a session, small and out of the way (the Use prompts stay centred, PlayerController draws them):
    //   dock     a panel at the top: moored, what to press to get ready (and, for the host, to cast off), and a line with
    //            every player and whether they are ready (DockLine); the host also sees the address friends join at.
    //   voyage   a corner panel: a voyage progress bar from Clock.Progress01, the flood percent (a large red warning once
    //            past the line, and when the boat has gone under), the purse, the crew and the Scuttlers aboard.
    // DisplayedProgress, ProgressShown and DockLine are what this window shows, for scenarios.
    public sealed class VoyageHud : MonoBehaviour
    {
        internal NetSession Session;
        internal RunFlow Run;
        internal ScuttlerCrew Crew;

        public float DisplayedProgress { get; private set; } = -1f;
        public long LastDrawnAt { get; private set; }      // DateTime.UtcNow.Ticks when DisplayedProgress was taken
        public bool ProgressShown { get; private set; }
        public string DockLine { get; private set; }

        string lanAddress;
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
            var v = Run.Active ? Run.Current : RunFlow.View.Menu;
            ProgressShown = v == RunFlow.View.Sailing || v == RunFlow.View.Sinking;
            if (ProgressShown)
            {
                DisplayedProgress = Sim.Clock.Progress01;
                LastDrawnAt = DateTime.UtcNow.Ticks;
            }
            DockLine = v == RunFlow.View.Dock ? BuildDockLine() : null;
        }

        string BuildDockLine()
        {
            ids.Clear();
            ids.AddRange(Session.PlayerIds);
            ids.Sort();
            sb.Clear();
            foreach (int id in ids)
            {
                if (sb.Length > 0) sb.Append("     ");
                sb.Append(Copy.ReadyEntry(Copy.PlayerName(id, Session.LocalId), Run.IsReady(id)));
            }
            return sb.ToString();
        }

        void OnGUI()
        {
            if (!Run.Active || !Session.InSession || Run.SettingsOpen) return;
            Ui.Begin();
            var v = Run.Current;
            if (v == RunFlow.View.Dock) DrawDock();
            else if (v == RunFlow.View.Sailing || v == RunFlow.View.Sinking) DrawVoyage(v == RunFlow.View.Sinking);
        }

        void DrawDock()
        {
            float w = Ui.S(760f), h = Ui.S(210f);
            GUILayout.BeginArea(new Rect((Screen.width - w) * 0.5f, Ui.S(100f), w, h), Ui.Panel);
            GUILayout.Label(Copy.DockTitle, Ui.Heading);
            bool meReady = Run.IsReady(Session.LocalId);
            GUILayout.Label(Copy.ReadyHint(Copy.Key(RunFlow.ReadyKey), meReady), Ui.Body);
            GUILayout.Label(Session.IsHost ? Copy.CastOffHint(Copy.Key(RunFlow.CastOffKey), Run.IsReady(NetSession.HostId)) : Copy.WaitingForCastOff, Ui.Body);
            GUILayout.Label(DockLine ?? "", Ui.Small);
            GUILayout.BeginHorizontal();
            if (Session.IsHost && lanAddress != null) GUILayout.Label(Copy.HostAddress(lanAddress), Ui.Small);
            GUILayout.Label(Copy.SettingsKeyHint(Copy.Key(RunFlow.SettingsKey)), Ui.Small);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void DrawVoyage(bool sunk)
        {
            var sim = Sim;
            float w = Ui.S(330f), h = Ui.S(170f), x = Ui.S(16f), y = Ui.S(16f);
            GUI.Box(new Rect(x, y, w, h), GUIContent.none, Ui.Panel);
            float ix = x + Ui.S(16f), iw = w - Ui.S(32f);
            GUI.Label(new Rect(ix, y + Ui.S(10f), iw, Ui.S(28f)), Copy.VoyageLabel, Ui.Body);
            Ui.Bar(new Rect(ix, y + Ui.S(42f), iw, Ui.S(16f)), DisplayedProgress, false);
            bool past = sim.Hull.PastTheLine;
            GUI.Label(new Rect(ix, y + Ui.S(64f), iw, Ui.S(28f)), Copy.Flood(Mathf.RoundToInt(sim.Hull.Flood01 * 100f)), past ? Ui.Warning : Ui.Body);
            GUI.Label(new Rect(ix, y + Ui.S(94f), iw, Ui.S(26f)), Copy.PurseLine(Run.Purse), Ui.Small);
            GUI.Label(new Rect(ix, y + Ui.S(120f), iw, Ui.S(26f)), Copy.CrewLine(Session.PlayerIds.Count, Crew != null ? Crew.All.Count : 0), Ui.Small);
            if (past || sunk)
                GUI.Label(new Rect(0f, Ui.S(110f), Screen.width, Ui.S(48f)), sunk ? Copy.Sinking : Copy.PastTheLine, Ui.BigWarning);
        }
    }
}
