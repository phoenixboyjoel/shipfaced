using System;
using System.Collections.Generic;
using UnityEngine;

namespace Shipfaced.Net
{
    // Carries voices: frames of encoded speech from each player to the host, and from the host to everyone else. It knows
    // nothing of microphones or codecs (Game/CrewVoice). The speaker's id is the connection's, never the message's; a frame
    // that is too big, or more frames than speech makes, is dropped.
    public sealed class VoiceSync : MonoBehaviour
    {
        public const int MaxFrameBytes = 400;
        const float FramesPerSecond = 60f, BurstFrames = 60f;   // speech is 50 a second; a hitch sends up to a second at once

        public static VoiceSync Instance { get; private set; }

        // speaker, frame index, encoded speech. The bytes are only good during the call.
        public event Action<int, int, ArraySegment<byte>> Heard;

        public int Sent { get; private set; }
        public int Received { get; private set; }
        public int Dropped { get; private set; }

        sealed class Allowance { public float Frames = BurstFrames, At; }

        readonly Dictionary<int, Allowance> allowances = new Dictionary<int, Allowance>();
        NetSession session;

        void Awake()
        {
            Instance = this;
            session = GetComponent<NetSession>();
            session.OnHost<VoiceMsg>(HostOnVoice);
            session.OnClient<VoiceMsg>(OnVoice);
            session.PlayerLeft += id => allowances.Remove(id);
            session.SessionEnded += _ => { allowances.Clear(); Sent = Received = Dropped = 0; };
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Send(int index, ArraySegment<byte> data)
        {
            if (!session.InSession || data.Count == 0 || data.Count > MaxFrameBytes) return;
            Sent++;
            session.ToHost(new VoiceMsg { Player = session.LocalId, Index = index, Data = data }, false);
        }

        void HostOnVoice(int sender, VoiceMsg m)
        {
            if (m.Data.Array == null || m.Data.Count == 0 || m.Data.Count > MaxFrameBytes || !Allowed(sender)) { Dropped++; return; }
            m.Player = sender;
            foreach (int id in session.PlayerIds) if (id != sender) session.To(id, m, false);
        }

        bool Allowed(int sender)
        {
            if (sender == NetSession.HostId) return true;
            if (!allowances.TryGetValue(sender, out Allowance a)) allowances[sender] = a = new Allowance { At = Time.unscaledTime };
            a.Frames = Mathf.Min(BurstFrames, a.Frames + (Time.unscaledTime - a.At) * FramesPerSecond);
            a.At = Time.unscaledTime;
            if (a.Frames < 1f) return false;
            a.Frames -= 1f;
            return true;
        }

        void OnVoice(VoiceMsg m)
        {
            if (!session.InSession || m.Player == session.LocalId || m.Data.Array == null) return;
            Received++;
            Heard?.Invoke(m.Player, m.Index, m.Data);
        }
    }
}
