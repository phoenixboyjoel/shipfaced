using MetaVoiceChat.Input;
using UnityEngine;

namespace Shipfaced.Game
{
    // For the voice-pair scenario: a steady tone in place of a microphone, so the whole road can be checked with nobody talking.
    public sealed class ToneMic : VcAudioInput
    {
        public const float Hz = 300f, Amplitude = 0.4f;
        int index;
        double startedAt = -1.0;

        public override void StartLocalPlayer() => startedAt = Time.realtimeSinceStartupAsDouble;

        void Update()
        {
            if (startedAt < 0.0) return;
            int per = metaVc.config.samplesPerFrame, due = (int)((Time.realtimeSinceStartupAsDouble - startedAt) * metaVc.config.framesPerSecond);
            for (; index < due; index++)
            {
                var f = new float[per];
                for (int i = 0; i < per; i++) f[i] = Amplitude * Mathf.Sin((float)(2.0 * System.Math.PI * Hz * (((long)index * per + i) % MetaVoiceChat.VcConfig.SamplesPerSecond) / MetaVoiceChat.VcConfig.SamplesPerSecond));
                SendAndFilterFrame(index, f);
            }
        }
    }
}
