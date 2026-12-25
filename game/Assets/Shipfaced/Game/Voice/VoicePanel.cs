using System.Collections.Generic;
using System.Text;
using Shipfaced.Net;
using UnityEngine;

namespace Shipfaced.Game
{
    // Voice on screen: the right page of the settings card (microphone, how to talk, hear yourself, how loud everyone is) and,
    // in play, a small line at the bottom left: who is talking, and what is wrong with the microphone when something is.
    public sealed class VoicePanel : MonoBehaviour
    {
        internal static bool ForPicture;       // the join-look scenario: draw it although nobody is playing
        internal NetSession Session;
        internal RunFlow Run;
        internal CrewVoice Voice;

        readonly List<int> ids = new List<int>();
        readonly StringBuilder sb = new StringBuilder();

        void OnGUI()
        {
            if (!Run.Active || !Drawn) return;
            Ui.Begin();
            if (!Run.SettingsOpen && Session.InSession) DrawLine();
        }

        bool Drawn => (Run.HumanInput || ForPicture) && Voice != null;

        // The card's right page (MenuScreen draws the card and the left one). With a crew aboard the rows close up to make room
        // for how loud each of them is.
        internal void DrawPage(MenuCard card)
        {
            if (!Drawn) return;
            TakeIds();
            ids.Remove(Session.LocalId);
            bool crew = Session.InSession && ids.Count > 0;
            string About(string help) => ids.Count < 4 ? help : "";       // a big crew's rows take the foot of the page

            if (card.NextRow(1.66f, Copy.MicLabel, Copy.MicName(Voice.MicInUse), About(Copy.MicHelp))) Voice.NextMic();
            card.Blocks(2.16f, Mathf.Sqrt(Mathf.Clamp01(Voice.MyLevel * 3f)));
            bool trouble = Voice.Mic == CrewVoice.MicState.NoMic || Voice.Mic == CrewVoice.MicState.Blocked || Voice.Muted;
            card.Line(trouble && crew ? 2.56f : 2.66f, MicLine(), trouble && crew ? 0.31f : 0.35f, trouble ? PubUi.InkRed : Voice.Talking ? PubUi.InkGreen : PubUi.Ink, trouble, trouble ? 0.9f : 0.6f);

            Voice.TryMyself = card.ChoiceRow(crew ? 3.52f : 3.62f, Copy.TryMyself, MenuScreen.OnOff, Voice.TryMyself ? 0 : 1, About(Copy.TryMyselfHelp)) == 0;
            talkWords[0] = Copy.JustSpeak;
            talkWords[1] = Copy.HoldToTalk(Copy.Key(CrewVoice.TalkKey));
            GameSettings.PushToTalk = card.ChoiceRow(crew ? 4.24f : 4.50f, Copy.Talk, talkWords, GameSettings.PushToTalk ? 1 : 0, About(Copy.TalkHelp)) == 1;
            GameSettings.VoiceVolume = Mathf.Round(card.SliderRow(crew ? 4.92f : 5.46f, Copy.Voices, Copy.Percent(Mathf.RoundToInt(GameSettings.VoiceVolume * 100f)),
                GameSettings.VoiceVolume * 100f, 0f, 200f, 5f, About(Copy.HeadphonesHint)) / 5f) * 0.05f;
            if (ids.Count < 4) card.Foot(Copy.HeadphonesHint);
            if (!crew) return;
            for (int i = 0; i < ids.Count; i++)
            {
                int id = ids[i], pct = Mathf.RoundToInt(Voice.VolumeOf(id) * 100f);
                Voice.SetVolume(id, Mathf.Round(card.SmallSliderRow(5.92f + 0.39f * i, Copy.PlayerName(id, Session.LocalId), Copy.Percent(pct), pct, 0f, 200f, 5f, "") / 5f) * 0.05f);
            }
        }

        readonly string[] talkWords = new string[2];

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
