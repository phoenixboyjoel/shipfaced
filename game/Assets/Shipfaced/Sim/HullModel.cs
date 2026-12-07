using System;
using System.Collections.Generic;
using UnityEngine;

namespace Shipfaced.Sim
{
    public enum HoleState : byte { Intact, Cracked, Small, Large }
    public enum FixKind : byte { None, Jam, Tape, Paste, Bung, Plank }

    public sealed class HoleSite
    {
        public int Id; public Vector3 LocalPos; public HoleState State; public FixKind Fix; public float FixAge; public int FixHitsLeft;
        public bool IsHole => State >= HoleState.Small;
        public bool Leaking => IsHole && Fix == FixKind.None;
    }

    public static class FixRules
    {
        // How long applying the fix takes. "Helped" (a second pair of hands) only matters for the plank.
        public static float Seconds(FixKind k, bool helped)
        {
            switch (k)
            {
                case FixKind.Tape: return 2f;
                case FixKind.Paste: return 4f;
                case FixKind.Bung: return 5f;
                case FixKind.Plank: return helped ? 3f : 10f;
                default: return 0f;
            }
        }

        public static int Hits(FixKind k)
        {
            switch (k)
            {
                case FixKind.Jam: return 1;
                case FixKind.Tape: return 1;
                case FixKind.Paste: return 2;
                case FixKind.Bung: return 2;
                case FixKind.Plank: return 3;
                default: return 0;
            }
        }
    }

    public sealed class HullModel
    {
        // The water the boat in use holds when full (BoatSpec.CapacityLitres; one hull at a time).
        public static float CapacityLitres => Boat.Current.CapacityLitres;
        public const float LineAt = 0.70f, SinkSeconds = 25f, TapeLifeSeconds = 90f, JamNibblerSeconds = 20f;
        const double Eps = 1e-9;

        readonly HoleSite[] _sites;
        double _litres;
        double _sinkElapsed;
        double _latchLitres;

        public HullModel(IReadOnlyList<Vector3> siteLocalPositions)
        {
            _sites = new HoleSite[siteLocalPositions.Count];
            for (int i = 0; i < _sites.Length; i++) _sites[i] = new HoleSite { Id = i, LocalPos = siteLocalPositions[i] };
        }

        public IReadOnlyList<HoleSite> Sites => _sites;
        public float Flood01 => (float)Math.Min(1.0, Math.Max(0.0, _litres / CapacityLitres));
        public bool PastTheLine { get; private set; }
        public bool Sunk { get; private set; }

        HoleSite Site(int id) => id >= 0 && id < _sites.Length ? _sites[id] : null;

        public void Hit(int siteId)
        {
            var s = Site(siteId); if (s == null) return;
            if (s.Fix != FixKind.None)
            {
                if (--s.FixHitsLeft <= 0) ClearFix(s);
                return;
            }
            if (s.State < HoleState.Large) s.State++;
        }

        // Whether ApplyFix(siteId, kind) would succeed now: a leaking hole, a real fix, and no bung in a large hole.
        public bool CanApplyFix(int siteId, FixKind kind)
        {
            var s = Site(siteId);
            if (s == null || kind <= FixKind.None || kind > FixKind.Plank || !s.Leaking) return false;
            return !(kind == FixKind.Bung && s.State == HoleState.Large);
        }

        public bool ApplyFix(int siteId, FixKind kind)
        {
            if (!CanApplyFix(siteId, kind)) return false;
            var s = _sites[siteId];
            s.Fix = kind; s.FixAge = 0f; s.FixHitsLeft = FixRules.Hits(kind);
            return true;
        }

        public bool RemoveFix(int siteId)
        {
            var s = Site(siteId);
            if (s == null || s.Fix == FixKind.None) return false;
            ClearFix(s);
            return true;
        }

        // For a read-only copy of another machine's hull (a client mirroring the host's snapshots): overwrites the
        // water state. Site state lives in the public HoleSite fields and is copied there directly.
        public void MirrorState(float flood01, bool pastTheLine, bool sunk)
        {
            _litres = Math.Min(1.0, Math.Max(0.0, flood01)) * CapacityLitres;
            _latchLitres = _litres;
            _sinkElapsed = 0;
            PastTheLine = pastTheLine;
            Sunk = sunk;
        }

        // Takes water out. Does nothing once past the line, or for an amount that is not positive and finite.
        public void Bail(float litres)
        {
            if (PastTheLine || !(litres > 0f) || float.IsInfinity(litres)) return;
            _litres = Math.Max(0.0, _litres - litres);
        }

        // Water in from outside the leak model (a bucket tipped back in): ignored unless positive and finite, clamped at capacity.
        // Like any inflow it can carry the hull past the line.
        public void AddWater(float litres)
        {
            if (!(litres > 0f) || float.IsInfinity(litres)) return;   // not positive (NaN included), or not finite
            _litres = Math.Min((double)CapacityLitres, _litres + litres);
            if (!PastTheLine && _litres >= LineAt * CapacityLitres - Eps) Latch();
        }

        public float InflowLitresPerSecond(Func<HoleSite, bool> underWater)
        {
            float sum = 0f;
            for (int i = 0; i < _sites.Length; i++)
            {
                var s = _sites[i]; if (!s.Leaking) continue;
                bool wet = underWater(s);
                sum += s.State == HoleState.Large ? (wet ? 5f : 1.25f) : (wet ? 2f : 0.5f);
            }
            return sum * Pressure.LeakScale;
        }

        public void Tick(float dt, Func<HoleSite, bool> underWater)
        {
            double remaining = dt;
            // Before the line: step from event to event (tape peeling, reaching the line) so the result does not depend on dt.
            while (remaining > Eps && !PastTheLine)
            {
                double rate = InflowLitresPerSecond(underWater);
                double step = remaining;
                double toTape = double.MaxValue;
                for (int i = 0; i < _sites.Length; i++)
                {
                    var s = _sites[i];
                    if (s.Fix == FixKind.Tape) toTape = Math.Min(toTape, Math.Max(0.0, TapeLifeSeconds - s.FixAge));
                }
                double toLine = rate > 0 ? Math.Max(0.0, (LineAt * CapacityLitres - _litres) / rate) : double.MaxValue;
                bool tapeFirst = toTape <= step && toTape <= toLine;
                bool lineFirst = !tapeFirst && toLine <= step;
                if (tapeFirst) step = toTape; else if (lineFirst) step = toLine;

                _litres += rate * step;
                AgeFixes(step);
                remaining -= step;
                if (tapeFirst) PeelTape();
                if (lineFirst || _litres >= LineAt * CapacityLitres - Eps) Latch();
            }
            if (remaining > Eps && PastTheLine)
            {
                // Fixes keep ageing (and tape keeps peeling) even after the boat is gone, so the result never depends on step size.
                AgeFixes(remaining);
                PeelTape();
            }
            if (remaining > Eps && PastTheLine && !Sunk)
            {
                _sinkElapsed += remaining;
                double f = Math.Min(1.0, _sinkElapsed / SinkSeconds);
                _litres = _latchLitres + (CapacityLitres - _latchLitres) * f;
                if (_sinkElapsed >= SinkSeconds - Eps) { Sunk = true; _litres = CapacityLitres; }
            }
        }

        void Latch()
        {
            PastTheLine = true;
            _latchLitres = _litres;
            _sinkElapsed = 0;
        }

        void AgeFixes(double seconds)
        {
            for (int i = 0; i < _sites.Length; i++) if (_sites[i].Fix != FixKind.None) _sites[i].FixAge += (float)seconds;
        }

        void PeelTape()
        {
            for (int i = 0; i < _sites.Length; i++)
            {
                var s = _sites[i];
                if (s.Fix == FixKind.Tape && s.FixAge >= TapeLifeSeconds - 1e-4f) ClearFix(s);
            }
        }

        static void ClearFix(HoleSite s) { s.Fix = FixKind.None; s.FixAge = 0f; s.FixHitsLeft = 0; }
    }
}
