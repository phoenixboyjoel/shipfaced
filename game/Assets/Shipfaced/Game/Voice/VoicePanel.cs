using System.Collections.Generic;
using System.Text;
using Shipfaced.Net;
using UnityEngine;

namespace Shipfaced.Game
{
    // Voice on screen: a panel beside the settings (microphone, how to talk, hear yourself, how loud everyone is) and, in
    // play, a small line at the bottom left: who is talking, and what is wrong with the microphone when something is.
    public sealed class VoicePanel : MonoBehaviour
    {
        public const float Width = 520f;
        internal static bool ForPicture;       // the join-look scenario: draw it although nobody is playing
        internal NetSession Session;
        internal RunFlow Run;
        internal CrewVoice Voice;

        readonly List<int> ids = new List<int>();
        readonly StringBuilder sb = new StringBuilder();

        void OnGUI()
        {
            if (!Run.Active || (!Run.HumanInput && !ForPicture) || Voice == null) return;
            Ui.Begin();
            if (Run.SettingsOpen) DrawPanel();
            else if (Session.InSession) DrawLine();
        }

        void DrawPanel()
        {
            GUI.depth = -11;
            float w = Ui.S(Width), h = Ui.S(570f);
            GUILayout.BeginArea(new Rect(MenuScreen.SettingsLeft + Ui.S(MenuScreen.SettingsWidth + 20f), (Screen.height - h) * 0.5f, w, h), Ui.Panel);
            Ui.Line(Copy.VoiceTitle, Ui.Heading);
            GUILayout.Space(Ui.S(8f));

            if (GUILayout.Button(Copy.MicName(Voice.MicInUse), Ui.Button)) Voice.NextMic();
            GUILayout.Space(Ui.S(6f));
            Rect bar = GUILayoutUtility.GetRect(w, Ui.S(18f));
            Ui.Bar(bar, Mathf.Sqrt(Mathf.Clamp01(Voice.MyLevel * 3f)), false);
            Ui.Line(MicLine(), Voice.Mic == CrewVoice.MicState.NoMic || Voice.Mic == CrewVoice.MicState.Blocked || Voice.Muted ? Ui.WarningLeft : Ui.Small);
            GUILayout.Space(Ui.S(6f));
            if (GUILayout.Button(Copy.TryMyself(Voice.TryMyself), Ui.Button)) Voice.TryMyself = !Voice.TryMyself;
            GUILayout.Space(Ui.S(6f));
            if (GUILayout.Button(Copy.TalkMode(GameSettings.PushToTalk, Copy.Key(CrewVoice.TalkKey)), Ui.Button)) GameSettings.PushToTalk = !GameSettings.PushToTalk;
            Ui.Line(Copy.HeadphonesHint, Ui.Small);
            GUILayout.Space(Ui.S(4f));

            Ui.Line(Copy.VoiceVolume(Mathf.RoundToInt(GameSettings.VoiceVolume * 100f)), Ui.Body);
            GameSettings.VoiceVolume = Mathf.Round(GUILayout.HorizontalSlider(GameSettings.VoiceVolume * 100f, 0f, 200f) / 5f) * 0.05f;

            if (Session.InSession)
            {
                TakeIds();
                foreach (int id in ids)
                {
                    if (id == Session.LocalId) continue;
                    GUILayout.BeginHorizontal();
                    Ui.Line(Copy.PlayerVolume(Copy.PlayerName(id, Session.LocalId), Mathf.RoundToInt(Voice.VolumeOf(id) * 100f)), Ui.Small, GUILayout.Width(Ui.S(230f)));
                    Voice.SetVolume(id, Mathf.Round(GUILayout.HorizontalSlider(Voice.VolumeOf(id) * 100f, 0f, 200f) / 5f) * 0.05f);
                    GUILayout.EndHorizontal();
                }
            }
            GUILayout.FlexibleSpace();
            if (Session.OnSteam && GUILayout.Button(Copy.ShowCode(GameSettings.ShowCode), Ui.Button)) GameSettings.ShowCode = !GameSettings.ShowCode;
            GUILayout.EndArea();
        }

        string MicLine()
        {
            switch (Voice.Mic)
            {
                case CrewVoice.MicState.NoMic: return Copy.NoMic;
                case CrewVoice.MicState.Blocked: return Copy.MicBlocked;
                default: return Voice.Muted ? Copy.MicOff(Copy.Key(CrewVoice.MuteKey)) : Copy.MicFine(Voice.Talking);
            }
        }

        void DrawLine()
        {
            float y = Screen.height - Ui.S(44f);
            string mine = Voice.Mic == CrewVoice.MicState.NoMic ? Copy.NoMic : Voice.Mic == CrewVoice.MicState.Blocked ? Copy.MicBlocked
                : Voice.Muted ? Copy.MicOff(Copy.Key(CrewVoice.MuteKey)) : "";
            if (mine != "") { Ui.Text(new Rect(Ui.S(28f), y, Ui.S(700f), Ui.S(30f)), mine, Ui.WarningLeft); y -= Ui.S(32f); }
            TakeIds();
            sb.Clear();
            foreach (int id in ids)
            {
                if (!Voice.IsTalking(id)) continue;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(Copy.PlayerName(id, Session.LocalId));
            }
            if (sb.Length > 0) Ui.Text(new Rect(Ui.S(28f), y, Ui.S(700f), Ui.S(30f)), Copy.TalkingLine(sb.ToString()), Ui.HudSmall);
        }

        void TakeIds()
        {
            ids.Clear();
            ids.AddRange(Session.PlayerIds);
            ids.Sort();
        }
    }
}
