using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // The payout, on every window, from the host's PayoutMsg only (never this window's own hull), so every window shows
    // identical numbers: one line per ConditionReport field with its count and the points it cost, the condition percent,
    // the fee, "Sunk: no delivery fee" when sunk, else the salvage crates and their bonus, the pay and the running purse. The host gets a Sail Again button
    // (RunFlow.SailAgainKey does the same); everyone can leave. Lines and Numbers are what it shows, for scenarios.
    public sealed class PayoutScreen : MonoBehaviour
    {
        internal NetSession Session;
        internal RunFlow Run;

        public bool Visible => Run.Active && Run.Current == RunFlow.View.Payout;
        public string[] Lines { get { Refresh(); return shownLines; } }
        public int[] Numbers { get { Refresh(); return shownNumbers; } }

        int builtFor = -1;
        bool builtSunk;
        string title;
        readonly List<string> lines = new List<string>();
        readonly List<int> numbers = new List<int>();

        string[] shownLines;
        int[] shownNumbers;

        // Rebuilt whenever the host's result changes (read on demand, so it is never a frame behind the message).
        void Refresh()
        {
            if (!Run.Payout.HasValue) { shownLines = null; shownNumbers = null; builtFor = -1; return; }
            var m = Run.Payout.Value;
            if (m.Voyage == builtFor && m.Sunk == builtSunk && shownLines != null) return;
            Build(m);
        }

        void Build(PayoutMsg m)
        {
            builtFor = m.Voyage;
            builtSunk = m.Sunk;
            lines.Clear();
            numbers.Clear();
            title = m.Sunk ? Copy.SunkTitle : Copy.Delivered;
            Item(Copy.OpenSmall, m.OpenSmall, m.OpenSmall * Payout.SmallCost);
            Item(Copy.OpenLarge, m.OpenLarge, m.OpenLarge * Payout.LargeCost);
            Item(Copy.Jammed, m.Jammed, m.Jammed * Payout.JamCost);
            Item(Copy.Taped, m.Taped, m.Taped * Payout.TapeCost);
            Item(Copy.Pasted, m.Pasted, m.Pasted * Payout.PasteCost);
            Item(Copy.Bunged, m.Bunged, m.Bunged * Payout.BungCost);
            Item(Copy.Planked, m.Planked, m.Planked * Payout.PlankCost);
            Item(Copy.FloodPoints, m.FloodPoints, m.FloodPoints);
            lines.Add(Copy.ConditionLine(m.ConditionPct));
            lines.Add(Copy.FeeLine(m.Fee));
            if (m.Sunk) lines.Add(Copy.SunkNoFee);
            else lines.Add(Copy.CratesLine(m.Crates, m.CrateBonus));
            lines.Add(Copy.PayLine(m.Pay));
            lines.Add(Copy.PurseTotal(m.Purse));
            numbers.Add(m.ConditionPct);
            numbers.Add(m.Fee);
            if (!m.Sunk)
            {
                numbers.Add(m.Crates);
                numbers.Add(m.Crates * m.CrateBonus);
            }
            numbers.Add(m.Pay);
            numbers.Add(m.Purse);
            numbers.Add(m.Sunk ? 1 : 0);
            numbers.Add(m.Voyage);
            shownLines = lines.ToArray();
            shownNumbers = numbers.ToArray();
        }

        void Item(string what, int count, int points)
        {
            lines.Add(Copy.PayoutLine(what, count, points));
            numbers.Add(count);
            numbers.Add(points);
        }

        void OnGUI()
        {
            if (!Visible || Lines == null || Run.SettingsOpen) return;
            GUI.depth = -5;
            Ui.Begin();
            Ui.Shade();
            float w = Ui.S(620f), h = Ui.S(744f);   // one total line more than before the crates line, so Leave is not cut off
            GUILayout.BeginArea(new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h), Ui.Panel);
            GUILayout.Label(title, Ui.Title);
            GUILayout.Label(Copy.ConditionReportTitle, Ui.Small);
            GUILayout.Space(Ui.S(6f));
            int items = 8;
            for (int i = 0; i < Lines.Length; i++)
            {
                if (i == items) GUILayout.Space(Ui.S(10f));
                bool total = i >= items;
                GUILayout.Label(Lines[i], total ? Ui.Heading : Ui.Body);
            }
            GUILayout.FlexibleSpace();
            if (Session.IsHost)
            {
                if (GUILayout.Button(Copy.SailAgainButton(Copy.Key(RunFlow.SailAgainKey)), Ui.Button)) Run.HostSailAgain();
            }
            else GUILayout.Label(Copy.WaitingForSailAgain, Ui.Body);
            if (GUILayout.Button(Copy.LeaveButton, Ui.Button)) Run.Leave();
            GUILayout.EndArea();
        }
    }
}
