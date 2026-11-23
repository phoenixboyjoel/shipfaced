using System;

namespace Shipfaced.Sim
{
    public enum VoyagePhase : byte { Dock, Sailing, Arrived, Sunk }

    public sealed class VoyageClock
    {
        public const float Seconds = 300f;
        float _elapsed;

        public VoyagePhase Phase { get; private set; }
        public float Progress01 => Math.Min(1f, Math.Max(0f, _elapsed / Seconds));

        public void CastOff() { if (Phase == VoyagePhase.Dock) Phase = VoyagePhase.Sailing; }

        public void Tick(float dt, bool sunk)
        {
            if (Phase != VoyagePhase.Sailing) return;
            if (sunk) { Phase = VoyagePhase.Sunk; return; }
            _elapsed += dt;
            if (_elapsed >= Seconds) Phase = VoyagePhase.Arrived;
        }

        public void Reset() { Phase = VoyagePhase.Dock; _elapsed = 0f; }
    }
}
