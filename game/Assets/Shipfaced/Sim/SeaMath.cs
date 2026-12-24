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

        // Ocean space: the frame of the sea surface, origin at (0, WaterY, 0), rotated by TiltInv. OceanRig places its
        // root there; anything living in the sea (swimmers, floaters) keeps its position in this frame.
        public Vector3 ToWorld(Vector3 oceanLocal) => new Vector3(0f, WaterY, 0f) + TiltInv * oceanLocal;
        public Vector3 ToOcean(Vector3 world) => Quaternion.Inverse(TiltInv) * (world - new Vector3(0f, WaterY, 0f));
    }

    // How much of the wave motion a boat feels, per axis. A floating boat rides the swell, so the water's motion
    // relative to its hull is a fraction of the wave; the tables are written for a large ship (Full).
    // Flood list and trim are the boat's own lean and are never scaled.
    public struct SeaResponse
    {
        public float Roll, Pitch, Heave;
        public float Rides, Settles;   // metres more of the hull under water than Water0 when dry, and than DraftPerFlood when full
        public static readonly SeaResponse Full = new SeaResponse { Roll = 1f, Pitch = 1f, Heave = 1f };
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

        public static SeaPose Evaluate(in SeaInputs i) => Evaluate(i, SeaResponse.Full);

        public static SeaPose Evaluate(in SeaInputs i, in SeaResponse r)
        {
            float t = i.Time;
            float ar = Table(RollAmp, i.Intensity) * r.Roll;
            float ap = Table(PitchAmp, i.Intensity) * r.Pitch;
            float ah = Table(HeaveAmp, i.Intensity) * r.Heave;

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
                WaterY = Water0 + r.Rides + i.Flood01 * (DraftPerFlood + r.Settles) + i.SinkExtra - heave,
            };
        }
    }
}
