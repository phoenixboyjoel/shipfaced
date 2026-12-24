using System;
using System.Collections;
using Shipfaced.Net;
using UnityEngine;

namespace Shipfaced.Game
{
    // voice-pair (pair, netlab): both windows talk with a tone in place of a microphone (none is opened). Each must hear the
    //   other: frames arrive, few are missing, the sound that comes out is as loud as it should be, nobody hears themselves,
    //   and a player turned down to 0 is silent. The joiner then leaves and the host's voice object for it is gone.
    // join-look (single window, dinghy, run flow): pictures of the join page, the voice panel and the dock with a code. The
    //   code is a made-up one put on screen for the picture; Steam is not touched.
    sealed class VoiceScenarios
    {
        readonly NetSession session;
        readonly RunFlow run;          // dinghy only
        readonly MenuScreen menu;      // dinghy only

        public VoiceScenarios(NetSession session, RunFlow run, MenuScreen menu)
        {
            this.session = session;
            this.run = run;
            this.menu = menu;
        }

        public static void Register(Func<VoiceScenarios> get)
        {
            AutoTest.Register("voice-pair", NetScenarios.Scene, t => get().VoicePair(t));
            AutoTest.Register("join-look", DinghyScenarios.Scene, t => get().JoinLook(t), runFlow: true);
        }

        IEnumerator VoicePair(AutoTest t)
        {
            CrewVoice.Tone = true;
            yield return AutoTest.Until(() => session.InSession && session.PlayerIds.Count >= 2, 25f);
            bool connected = session.InSession && session.PlayerIds.Count >= 2;
            t.Report("connected", connected);
            if (!connected) yield break;
            int other = -1;
            foreach (int id in session.PlayerIds) if (id != session.LocalId) other = id;
            var voice = CrewVoice.Instance;
            yield return AutoTest.Until(() => voice.OutOf(other) != null && voice.OutOf(other).Buffer.Playing, 10f);
            VoiceOut hear = voice.OutOf(other);
            t.Report("voiceObjectMade", hear != null);
            if (hear == null) yield break;

            int sentBefore = VoiceSync.Instance.Sent, heardBefore = VoiceSync.Instance.Received;
            int playedBefore = hear.Buffer.Played, missingBefore = hear.Buffer.Missing + hear.Buffer.Late;
            float quietest = 1f, at = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - at < 6f)
            {
                if (Time.realtimeSinceStartup - at > 1f) quietest = Mathf.Min(quietest, hear.Buffer.Level);
                yield return null;
            }
            float seconds = Time.realtimeSinceStartup - at;
            t.Report("framesSentASecond", (VoiceSync.Instance.Sent - sentBefore) / seconds, 40f, 60f);
            t.Report("framesHeardASecond", (VoiceSync.Instance.Received - heardBefore) / seconds, 35f, 65f);
            // Played needs a sound device: the sound card asks for the voice.
            t.Report("framesPlayedASecond", (hear.Buffer.Played - playedBefore) / seconds, 35f, 60f);
            t.Report("framesMissedASecond", (hear.Buffer.Missing + hear.Buffer.Late - missingBefore) / seconds, 0f, 5f);
            t.Report("quietestLevelHeard", quietest, 0.1f, 0.6f);   // the tone is 0.28 rms
            t.Report("doesNotHearItself", voice.OutOf(session.LocalId) == null);

            // Each hears the other well before either turns the other down.
            voice.SetVolume(other, 0f);
            yield return new WaitForSecondsRealtime(1.5f);
            t.Report("turnedDownIsSilent", !hear.Buffer.Playing);
            yield return new WaitForSecondsRealtime(2f);

            if (!t.IsHost) { session.Leave(); yield return null; yield break; }
            yield return AutoTest.Until(() => session.PlayerIds.Count <= 1, 15f);
            yield return null;
            yield return null;
            t.Report("voiceObjectGoneAfterLeaving", voice.OutOf(other) == null);
        }

        IEnumerator JoinLook(AutoTest t)
        {
            yield return new WaitForSeconds(1f);
            menu.ShowJoinPageForPicture("K7MQX");
            yield return null;
            yield return t.Shot("menu-join-code");
            VoicePanel.ForPicture = true;
            run.SettingsOpen = true;
            yield return new WaitForSeconds(0.3f);
            yield return t.Shot("settings-voice");
            run.SettingsOpen = false;
            menu.Host();
            yield return AutoTest.Until(() => session.InSession, 5f);
            VoyageHud.CodeForPicture = "K7MQX";
            yield return new WaitForSeconds(1f);
            yield return t.Shot("dock-code");
            bool drawn = session.InSession;
            VoyageHud.CodeForPicture = null;
            VoicePanel.ForPicture = false;
            run.Leave();
            yield return null;
            t.Report("drawn", drawn);
            t.Report("noMicrophoneOpened", CrewVoice.Instance.Mic == CrewVoice.MicState.Off);
            t.Report("steamNeverInitialised", !SteamLobby.InitialisedThisProcess);
        }
    }
}
