using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace MetaVoiceChat.Input.Mic
{
    public class VcMic : IDisposable
    {
        private readonly MonoBehaviour coroutineProvider;
        private readonly int samplesPerFrame;

        public bool IsRecording { get; private set; } = false;

        public AudioClip AudioClip { get; private set; }

        public string[] Devices => Microphone.devices;
        public string SelectedDevice { get; private set; } = null;
        // Shipfaced: with nothing selected (or the selected one gone) this is Windows' own default microphone, DefaultDevice.
        public const string DefaultDevice = "";
        public string ActiveDevice { get; private set; } = null;
        // What Unity's calls take for the active device: null is the default one.
        private string UnityName => string.IsNullOrEmpty(ActiveDevice) ? null : ActiveDevice;
        private string devicesAtStart = "";
        // The default can move when a device comes or goes, so then it is opened again.
        public bool DefaultMayHaveMoved => ActiveDevice == DefaultDevice && string.Join("\n", Devices) != devicesAtStart;

        private int nextFrameIndex = 0;
        private int NextFrameIndex => nextFrameIndex++;

        private Coroutine recordCoroutine;

        public event Action<int, float[]> OnFrameReady;
        public event Action<string> OnActiveDeviceChanged;

        public VcMic(MonoBehaviour coroutineProvider, int samplesPerFrame)
        {
            this.coroutineProvider = coroutineProvider;
            this.samplesPerFrame = samplesPerFrame;
        }

        public void SetSelectedDevice(string device)
        {
            if (device == SelectedDevice)
            {
                return;
            }

            SelectedDevice = device;

            if (IsRecording)
            {
                StartRecording();
            }
        }

        public bool StartRecording()
        {
            StopRecording();

            if (Devices.Length <= 0)
            {
                Debug.LogWarning("No microphone detected for voice chat!");
                return false;
            }

            if (!Devices.Contains(SelectedDevice))
            {
                ActiveDevice = DefaultDevice;
            }
            else
            {
                ActiveDevice = SelectedDevice;
            }

            devicesAtStart = string.Join("\n", Devices);
            OnActiveDeviceChanged?.Invoke(ActiveDevice);

            AudioClip = Microphone.Start(UnityName, true, VcConfig.ClipLoopSeconds, VcConfig.SamplesPerSecond);

            if (AudioClip == null)
            {
                Debug.LogWarning("Microphone failed to start recording for voice chat!");

                StopRecording();
                return false;
            }

            recordCoroutine = coroutineProvider.StartCoroutine(CoRecord());

            IsRecording = true;

            return true;
        }

        public void StopRecording()
        {
            if (recordCoroutine != null)
            {
                coroutineProvider.StopCoroutine(recordCoroutine);
                recordCoroutine = null;
            }

            IsRecording = false;

            if (ActiveDevice != null && Microphone.IsRecording(UnityName))
            {
                Microphone.End(UnityName);
            }

            UnityEngine.Object.Destroy(AudioClip);
            AudioClip = null;

            if (ActiveDevice != null)
            {
                ActiveDevice = null;
                OnActiveDeviceChanged?.Invoke(ActiveDevice);
            }
        }

        private IEnumerator CoRecord()
        {
            int i = 0;
            int readAbsPos = 0;
            int prevPos = 0;
            float[] samples = new float[samplesPerFrame];
            int channels = AudioClip.channels;                      // Shipfaced: any number, mixed to one
            float[] raw = channels == 1 ? samples : new float[samplesPerFrame * channels];
            float polledAt = Time.realtimeSinceStartup;

            while (AudioClip != null && Microphone.IsRecording(UnityName))
            {
                // Shipfaced: after a freeze the one second loop has written over itself, so drop it and go on from now.
                bool froze = Time.realtimeSinceStartup - polledAt > 0.8f * VcConfig.ClipLoopSeconds;
                polledAt = Time.realtimeSinceStartup;
                if (froze)
                {
                    int pos = Microphone.GetPosition(UnityName);
                    if (pos < prevPos)
                    {
                        i++;
                    }
                    prevPos = pos;
                    readAbsPos = (i * AudioClip.samples + pos) / samplesPerFrame * samplesPerFrame;
                }

                bool isNewDataAvailable = true;

                while (isNewDataAvailable)
                {
                    int currPos = Microphone.GetPosition(UnityName);
                    if (currPos < prevPos)
                    {
                        i++;
                    }

                    prevPos = currPos;

                    int currAbsPos = i * AudioClip.samples + currPos;
                    int nextReadAbsPos = readAbsPos + samples.Length;

                    if (nextReadAbsPos < currAbsPos)
                    {
                        // A possible optimization is to allocate a larger fixed sized pooled array
                        // Allocate the array size by the number of samples that are ready to read
                        // Read these all at once instead of using multiple AudioClip.GetData() calls

                        int offsetSamples = readAbsPos % AudioClip.samples;
                        AudioClip.GetData(raw, offsetSamples);
                        if (channels > 1)
                        {
                            for (int s = 0; s < samplesPerFrame; s++)
                            {
                                float sum = 0f;
                                for (int c = 0; c < channels; c++)
                                {
                                    sum += raw[s * channels + c];
                                }
                                samples[s] = sum / channels;
                            }
                        }

                        int index = NextFrameIndex;
                        OnFrameReady?.Invoke(index, samples);

                        readAbsPos = nextReadAbsPos;
                        isNewDataAvailable = true;
                    }
                    else
                    {
                        isNewDataAvailable = false;
                    }
                }

                yield return null;
            }

            StopRecording();
        }

        public void Dispose()
        {
            StopRecording();
        }
    }
}