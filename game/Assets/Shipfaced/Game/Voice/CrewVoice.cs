using System;
using System.Collections.Generic;
using MetaVoiceChat;
using MetaVoiceChat.Input;
using MetaVoiceChat.Input.Mic;
using MetaVoiceChat.NetProviders;
using MetaVoiceChat.Utils;
using Shipfaced.Net;
using UnityEngine;

namespace Shipfaced.Game
{
    // The crew hears each other: MetaVoiceChat takes the microphone and does the coding, VoiceSync carries it, and each other
    // player's voice comes from where that player stands, full up to NearM and gone at FarM.
    //   mine      the microphone is open only in a session, or while the settings panel is up (to try it). It is made for
    //             each session and thrown away after it, so nothing of the last crew is left over in the next.
    //   theirs    one object a player, made when they join and thrown away when they leave.
    //   keys      hold TalkKey to talk with push to talk on; MuteKey turns the microphone off and on.
    // Automated runs never open a microphone; the voice-pair scenario sets Tone and talks with a tone instead.
    public sealed class CrewVoice : MonoBehaviour, INetProvider
    {
        public const float NearM = 4f, FarM = 45f;
        public const KeyCode TalkKey = KeyCode.V, MuteKey = KeyCode.M;
        const int SilentFrames = 150;          // three seconds of exact silence

        public enum MicState : byte { Off, Fine, NoMic, Blocked }

        public static CrewVoice Instance { get; private set; }
        public static bool Tone;               // scenarios: a tone for a microphone

        internal NetSession Session;
        internal PlayerSync Players;
        internal RunFlow Run;                  // none in the netlab

        sealed class Speaker { public GameObject Object; public MetaVc Vc; public VoiceOut Out; public float Volume = 1f; }

        readonly Dictionary<int, Speaker> speakers = new Dictionary<int, Speaker>();
        readonly List<int> gone = new List<int>();
        VoiceSync sync;
        GameObject mine;
        MetaVc myVc;
        VoiceOut myOut;
        VoiceGate gate;
        VcMicAudioInput mic;

        public bool Muted { get; private set; }
        public bool TryMyself { get; set; }     // hear yourself, from the settings panel
        public bool Talking => gate != null && gate.Open && !Muted;
        public float MyLevel => gate != null ? gate.Level : 0f;
        // Looked at once a second: asking for the list of microphones makes a new list each time.
        public MicState Mic => mic == null ? MicState.Off : micState;
        // The microphone in use, "" for Windows' default (also when the chosen one is unplugged).
        public string MicInUse => mic != null && mic.ActiveDevice != null ? mic.ActiveDevice : GameSettings.MicDevice;
        MicState micState = MicState.Fine;
        float micCheckAt;

        MicState LookAtMic() => mic == null ? MicState.Off : mic.Mic == null || Microphone.devices.Length == 0 ? MicState.NoMic
            : gate.Frames >= SilentFrames && gate.Loudest == 0f ? MicState.Blocked : MicState.Fine;

        public bool IsLocalPlayerDeafened => false;

        void Awake() => Instance = this;

        void Start()
        {
            sync = VoiceSync.Instance;
            sync.Heard += OnHeard;
        }

        void OnDestroy()
        {
            if (sync != null) sync.Heard -= OnHeard;
            if (Instance == this) Instance = null;
        }

        // A player's voice object, to change how that one player sounds; null when they are not here.
        public GameObject ObjectOf(int id) => speakers.TryGetValue(id, out Speaker s) ? s.Object : null;
        public VoiceOut OutOf(int id) => speakers.TryGetValue(id, out Speaker s) ? s.Out : null;
        public bool IsTalking(int id) => id == Session.LocalId ? Talking : speakers.TryGetValue(id, out Speaker s) && s.Volume > 0f && Time.unscaledTime - s.Out.HeardAt < 0.4f;
        public float VolumeOf(int id) => speakers.TryGetValue(id, out Speaker s) ? s.Volume : 1f;
        public void SetVolume(int id, float volume) { if (speakers.TryGetValue(id, out Speaker s)) s.Volume = Mathf.Clamp(volume, 0f, 2f); }

        void Update()
        {
            bool person = Run != null && Run.HumanInput, settings = Run != null && Run.SettingsOpen;
            bool want = Tone ? Session.InSession : person && (Session.InSession || settings);
            if (want && mine == null) MakeMine();
            if (!want && mine != null) DropMine();
            if (!settings) TryMyself = false;
            if (mine != null)
            {
                if (person && Session.InSession && !settings && Input.GetKeyDown(MuteKey)) Muted = !Muted;
                gate.KeyHeld = person && Input.GetKey(TalkKey);
                myVc.isEchoEnabled = TryMyself;
                myVc.isInputMuted.Value = Muted;
                myOut.Volume = GameSettings.VoiceVolume;
                if (Time.unscaledTime >= micCheckAt) { micCheckAt = Time.unscaledTime + 1f; micState = LookAtMic(); }
            }
            FollowRoster();
        }

        void FollowRoster()
        {
            gone.Clear();
            foreach (int id in speakers.Keys) if (!Session.InSession || !IsAboard(id)) gone.Add(id);
            foreach (int id in gone) { Drop(speakers[id].Object, speakers[id].Vc); speakers.Remove(id); }
            if (!Session.InSession || !(Tone || (Run != null && Run.HumanInput))) return;
            foreach (int id in Session.PlayerIds)
            {
                if (id == Session.LocalId) continue;
                if (!speakers.TryGetValue(id, out Speaker s)) speakers[id] = s = MakeSpeaker(id);
                s.Out.Volume = s.Volume * GameSettings.VoiceVolume;
                s.Vc.isOutputMuted.Value = s.Volume <= 0f;
                Transform at = Players != null ? Players.AvatarOf(id) : null;
                // Heard everywhere until we have seen where they stand.
                s.Out.Source.spatialBlend = at != null ? 1f : 0f;
                if (at != null) s.Object.transform.position = at.position + Vector3.up * 0.7f;
            }
        }

        bool IsAboard(int id)
        {
            foreach (int p in Session.PlayerIds) if (p == id) return id != Session.LocalId;
            return false;
        }

        // Built switched off, so the pack's Awake finds its settings in place.
        MetaVc MakeVc(string name, out GameObject o, out VoiceOut output)
        {
            o = new GameObject(name);
            o.SetActive(false);
            o.transform.SetParent(transform, false);
            var vc = o.AddComponent<MetaVc>();
            vc.config = new VcConfig();
            vc.isDeafened = new MetaSerializableReactiveProperty<bool>();
            vc.isInputMuted = new MetaSerializableReactiveProperty<bool>();
            vc.isOutputMuted = new MetaSerializableReactiveProperty<bool>();
            vc.isSpeaking = new MetaSerializableReactiveProperty<bool>();
            o.AddComponent<AudioSource>();
            output = o.AddComponent<VoiceOut>();
            output.metaVc = vc;
            vc.audioOutput = output;
            return vc;
        }

        Speaker MakeSpeaker(int id)
        {
            var s = new Speaker();
            s.Vc = MakeVc("Voice" + id, out s.Object, out s.Out);
            s.Object.SetActive(true);
            s.Vc.StartClient(this, false, VoiceSync.MaxFrameBytes);
            return s;
        }

        void MakeMine()
        {
            myVc = MakeVc("MyVoice", out mine, out myOut);
            gate = mine.AddComponent<VoiceGate>();
            micState = MicState.Fine;
            micCheckAt = Time.unscaledTime + 1f;
            VcAudioInput input = Tone ? (VcAudioInput)mine.AddComponent<ToneMic>() : mic = mine.AddComponent<VcMicAudioInput>();
            input.metaVc = myVc;
            input.optionalFirstInputFilter = gate;
            myVc.audioInput = input;
            mine.SetActive(true);
            myVc.StartClient(this, true, VoiceSync.MaxFrameBytes);
            if (mic != null) mic.SetSelectedDevice(GameSettings.MicDevice == "" ? null : GameSettings.MicDevice);
        }

        void DropMine()
        {
            Drop(mine, myVc);
            mine = null;
            myVc = null;
            myOut = null;
            gate = null;
            mic = null;
        }

        static void Drop(GameObject o, MetaVc vc)
        {
            vc.StopClient();
            Destroy(o);      // the pack lets go of the microphone when its object goes
        }

        // The next microphone in the list; after the last, Windows' default again.
        public void NextMic()
        {
            string[] all = Microphone.devices;
            int at = Array.IndexOf(all, GameSettings.MicDevice);
            GameSettings.MicDevice = at + 1 < all.Length ? all[at + 1] : "";
            if (mic == null) return;
            gate.Restart();
            mic.SetSelectedDevice(GameSettings.MicDevice == "" ? null : GameSettings.MicDevice);
        }

        // ---- the pack's side of the network --------------------------------------------------------------

        byte[] outgoing = new byte[VoiceSync.MaxFrameBytes];

        // One of my frames, coded; empty when I am not talking, which nobody needs to be told.
        public void RelayFrame(int index, double timestamp, ReadOnlySpan<byte> data)
        {
            if (data.Length == 0 || data.Length > outgoing.Length || !Session.InSession) return;
            data.CopyTo(outgoing);
            sync.Send(index, new ArraySegment<byte>(outgoing, 0, data.Length));
        }

        void OnHeard(int id, int index, ArraySegment<byte> data)
        {
            if (!speakers.TryGetValue(id, out Speaker s)) return;
            try { s.Vc.ReceiveFrame(index, index * 0.02, 0f, data.AsSpan()); }
            catch (Exception e) { Debug.LogWarning("CrewVoice: a frame from player " + id + " would not play (" + e.Message + ")"); }
        }
    }
}
