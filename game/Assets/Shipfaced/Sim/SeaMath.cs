using UnityEngine;

namespace Shipfaced.Sim
{
    public struct SeaInputs
    {
        public float Time, Intensity, Flood01, ListSide, SinkExtra, Heading; // Intensity 0..3; ListSide +1 lists toward +x
    }

    public struct SeaPose
    {
        public float Roll, Pitch, Heave, WaterY;
        public Quaternion TiltInv;
        public Vector3 OceanUp;

        public Vector3 Slosh(float exaggeration)
        {
            Vector3 down = TiltInv * Vector3.down;
            down.y = 0f;
            return down * (9.81f * exaggeration);
        }

        public float WaterHeightAt(float x, float z)
        {
            return WaterY - (OceanUp.x * x + OceanUp.z * z) / OceanUp.y;
        }
    }

    public static class SeaMath
    {
        public const float Water0 = 0.25f, DraftPerFlood = 0.30f;

        static readonly float[] RollAmp = { 1.5f, 5f, 10f, 16f };
        static readonly float[] PitchAmp = { 0.8f, 2.5f, 5f, 8f };
        static readonly float[] HeaveAmp = { 0.05f, 0.2f, 0.45f, 0.8f };

        static float Table(float[] t, float k)
        {
            k = Mathf.Clamp(k, 0f, t.Length - 1);
            int lo = Mathf.Min((int)k, t.Length - 2);
            return Mathf.Lerp(t[lo], t[lo + 1], k - lo);
        }

        public static SeaPose Evaluate(in SeaInputs i)
        {
            float t = i.Time;
            float ar = Table(RollAmp, i.Intensity);
            float ap = Table(PitchAmp, i.Intensity);
            float ah = Table(HeaveAmp, i.Intensity);

            // Roll is the boat's attitude about +z (Unity's convention: positive roll lifts the +x side). ListSide +1
            // must lower the +x side, so the list term is negative for ListSide +1.
            float roll = ar * (0.6f * Mathf.Sin(0.9f * t) + 0.4f * Mathf.Sin(1.7f * t + 1.3f)) - i.Flood01 * i.ListSide * 8f;
            float pitch = ap * (0.6f * Mathf.Sin(0.7f * t + 0.5f) + 0.4f * Mathf.Sin(1.3f * t + 2.1f)) + i.Flood01 * 2f;
            float heave = ah * Mathf.Sin(0.8f * t + 0.9f);

            var tiltInv = Quaternion.Inverse(Quaternion.Euler(pitch, 0f, roll));
            return new SeaPose
            {
                Roll = roll,
                Pitch = pitch,
                Heave = heave,
                TiltInv = tiltInv,
                OceanUp = tiltInv * Vector3.up,
                WaterY = Water0 + i.Flood01 * DraftPerFlood + i.SinkExtra - heave,
            };
        }
    }
}
