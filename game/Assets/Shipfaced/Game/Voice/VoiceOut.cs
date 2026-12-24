using MetaVoiceChat.Output;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // Plays one speaker's voice through an AudioSource on this object. The source loops a clip of ones, so Unity works out
    // near, far, left and right on it, and the voice (VoiceBuffer) is multiplied in as the sound card asks for it.
    // Room for later: a Unity audio filter added to this object after this component (low pass for below deck) or a
    // VcOutputFilter (a seagull's squawk) changes this one speaker, live, and nobody else.
    // It stands in for MetaVoiceChat's own players: one needs a program file whose source has no licence, the other has a
    // pitch fault its author lists.
    [RequireComponent(typeof(AudioSource))]
    public sealed class VoiceOut : VcAudioOutput
    {
        public readonly VoiceBuffer Buffer = new VoiceBuffer();
        public AudioSource Source { get; private set; }
        public volatile float Volume = 1f;     // 1 as spoken, up to 2
        public float HeardAt { get; private set; } = -100f;   // when a frame of speech last came

        AudioClip ones;
        float[] mono = new float[2048];
        volatile int outputRate = 48000;
        volatile bool rebuild;

        void Awake()
        {
            Source = GetComponent<AudioSource>();   // CrewVoice puts it on first, so this component filters what it plays
            Source.playOnAwake = false;
            Source.loop = true;
            Source.dopplerLevel = 0f;
            Source.priority = 0;
            Source.bypassReverbZones = true;
            Source.rolloffMode = AudioRolloffMode.Linear;
            Source.minDistance = CrewVoice.NearM;
            Source.maxDistance = CrewVoice.FarM;
            Source.spatialBlend = 0f;
            AudioSettings.OnAudioConfigurationChanged += OnAudioChanged;
            Build();
        }

        void OnDestroy()
        {
            AudioSettings.OnAudioConfigurationChanged -= OnAudioChanged;
            if (ones != null) Destroy(ones);
        }

        // Plugging in a headset restarts Unity's sound, which stops every source and empties clips made in code.
        void OnAudioChanged(bool deviceWasChanged) => rebuild = true;

        void Build()
        {
            outputRate = AudioSettings.outputSampleRate;
            if (ones != null) Destroy(ones);
            var data = new float[VoiceBuffer.SampleRate];
            for (int i = 0; i < data.Length; i++) data[i] = 1f;
            ones = AudioClip.Create("voice", data.Length, 1, VoiceBuffer.SampleRate, false);
            ones.SetData(data, 0);
            Source.clip = ones;
            Source.Play();
        }

        void Update()
        {
            if (rebuild) { rebuild = false; Build(); }
            else if (!Source.isPlaying) Source.Play();
        }

        protected override void ReceiveFrame(int index, float[] samples, float targetLatency) 
        {
            if (samples == null) return;
            HeardAt = Time.unscaledTime;
            Buffer.Write(index, samples);
        }

        // On the sound thread.
        void OnAudioFilterRead(float[] data, int channels)
        {
            int n = data.Length / channels;
            if (mono.Length < n) mono = new float[n];
            Buffer.Read(mono, n, outputRate);
            float volume = Volume;
            for (int i = 0; i < n; i++)
            {
                float v = Mathf.Clamp(mono[i] * volume, -1f, 1f);
                for (int c = 0; c < channels; c++) data[i * channels + c] *= v;
            }
        }
    }
}
