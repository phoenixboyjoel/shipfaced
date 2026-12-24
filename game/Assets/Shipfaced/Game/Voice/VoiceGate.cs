using Adrenak.UniVoice;
using MetaVoiceChat.Input;
using UnityEngine;

namespace Shipfaced.Game
{
    // Between the microphone and the encoder: lets speech through and stops the rest. Open mic listens for a voice above the
    // room's own noise (UniVoice's SimpleVad); push to talk goes by the key, with a short tail so the last word is not cut.
    public sealed class VoiceGate : VcInputFilter
    {
        const float TailSeconds = 0.25f;

        // Slower to learn "noise" while someone talks than the pack's own, or ten seconds of shouting starts to count as noise.
        readonly SimpleVad ear = new SimpleVad(new SimpleVad.Config { SpeechNoiseUpdateRate = 0.0002f, MinNoiseRms = 0.0015f, ReleaseMs = 500 });

        public bool KeyHeld;
        public bool Open { get; private set; }
        public float Level { get; private set; }       // loudness of the last frames, 0 to 1
        public int Frames { get; private set; }        // from the microphone since it was opened
        public float Loudest { get; private set; }     // exactly 0 after many frames: Windows is keeping the mic from us
        float keyAt = -1f;

        public void Restart()
        {
            Frames = 0;
            Loudest = Level = 0f;
            Open = false;
        }

        protected override void Filter(int index, ref float[] samples)
        {
            float sum = 0f;
            foreach (float v in samples) { sum += v * v; Loudest = Mathf.Max(Loudest, Mathf.Abs(v)); }
            Level = Mathf.Max(Mathf.Sqrt(sum / samples.Length), Level * 0.9f);
            Frames++;
            ear.Process(MetaVoiceChat.VcConfig.SamplesPerSecond, 1, samples);
            if (KeyHeld) keyAt = Time.unscaledTime;
            Open = GameSettings.PushToTalk ? keyAt >= 0f && Time.unscaledTime - keyAt < TailSeconds : ear.IsSpeaking;
            if (!Open) samples = null;
        }
    }
}
