using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // The whole mix, louder, for a person playing (Pressure.On): the sounds made in code came out about a quarter as loud as other
    // games on film. On the listener, so it is the last thing the sound goes through; peaks are rounded off, not cut.
    public sealed class SoundLift : MonoBehaviour
    {
        const float Gain = 3.2f, SoftFrom = 0.6f;

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (!Pressure.On) return;
            for (int i = 0; i < data.Length; i++) data[i] = Lift(data[i]);
        }

        internal static float Lift(float v)
        {
            float a = Mathf.Abs(v) * Gain;
            if (a > SoftFrom) a = SoftFrom + (1f - SoftFrom) * (float)System.Math.Tanh((a - SoftFrom) / (1f - SoftFrom));
            return v < 0f ? -a : a;
        }
    }
}
