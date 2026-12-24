using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // The whole mix, louder, for a person playing (Pressure.On): the sounds made in code came out about a quarter as loud as other
    // games on film. On the listener, so it is the last thing the sound goes through; peaks are rounded off, not cut.
    public sealed class SoundLift : MonoBehaviour
    {
        const float Gain = 3.2f, SoftFrom = 0.55f, Most = 0.8f, MostOfAll = 0.98f;   // Most: room above it for the one crash that is to be louder, and for a film's sound codec
        static double loudUntil;           // by the sound clock

        // For that long the loudest may be louder than anything else ever is.
        internal static void LetGo(float seconds) => loudUntil = AudioSettings.dspTime + seconds;

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (!Pressure.On) return;
            float most = AudioSettings.dspTime < System.Threading.Volatile.Read(ref loudUntil) ? MostOfAll : Most;
            for (int i = 0; i < data.Length; i++) data[i] = Lift(data[i], most);
        }

        internal static float Lift(float v, float most)
        {
            float a = Mathf.Abs(v) * Gain;
            if (a > SoftFrom) a = SoftFrom + (most - SoftFrom) * (float)System.Math.Tanh((a - SoftFrom) / (most - SoftFrom));
            return v < 0f ? -a : a;
        }
    }
}
