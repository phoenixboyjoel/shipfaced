using System;
using System.Collections.Generic;

namespace Shipfaced.Sim
{
    // The four parts of a voyage, in order.
    public enum Beat : byte { Calm, Busy, Bad, Sprint }

    // How a voyage builds, for a person playing (Pressure.On): calm sailing, busy, bad, and a sprint for the harbor. Voyage one
    // is three minutes; each later one is longer, its calm shorter and its sprint earlier, until from the sixth there is no calm.
    // Every leak is slower than the flat rate it replaces, and there are more troubles at once. Pure: the host asks with the
    // voyage (1 is the first of a session) and how far along it is; the look and the sounds ask the same questions in every window.
    // TODO(joel): every number is a first guess from the 2026-12-24 clips (takes 3 and 4), to retune by play.
    public static class Ramp
    {
        public const float FirstSeconds = 180f, LongerEachSeconds = 20f, MostSeconds = VoyageClock.Seconds;
        public const float BlendSeconds = 10f;                    // the sea and the sky take this long to reach a new beat
        public const float BigSeaFrom = 0.5f;                     // the storm at which thunder starts

        // Where busy, bad and the sprint start, as a share of the voyage, on voyages one to six (six and later the same).
        static readonly float[] BusyFrom = { 0.28f, 0.20f, 0.13f, 0.07f, 0.03f, 0f };
        static readonly float[] BadFrom = { 0.58f, 0.50f, 0.43f, 0.35f, 0.27f, 0.20f };
        static readonly float[] SprintFrom = { 0.82f, 0.80f, 0.78f, 0.76f, 0.73f, 0.70f };

        // By beat: the leaks' rate, the rest between a Nibbler's punches, the sea and the storm in the sky.
        static readonly float[] Leak = { 1.1f, 1.2f, 1.25f, 1.4f };
        static readonly float[] RestMin = { 12f, 7f, 7f, 5f }, RestMax = { 17f, 11f, 11f, 8f };
        static readonly float[] SeaAt = { 0.5f, 1.2f, 2.2f, 2.6f };
        static readonly float[] StormAt = { 0f, 0.3f, 0.8f, 1f };
        // By players aboard, one to six: a small crew's leaks are slower still.
        static readonly float[] CrewLeak = { 0.6f, 0.75f, 0.8f, 0.85f, 0.95f, 1f };

        static int Row(int voyage) => Math.Min(Math.Max(1, voyage), BusyFrom.Length) - 1;
        static float Clamp01(float v) => v > 0f ? Math.Min(1f, v) : 0f;   // NaN reads as 0

        public static float SecondsFor(int voyage) => Math.Min(MostSeconds, FirstSeconds + LongerEachSeconds * (Math.Max(1, voyage) - 1));

        public static float StartOf(Beat beat, int voyage)
        {
            int r = Row(voyage);
            return beat == Beat.Calm ? 0f : beat == Beat.Busy ? BusyFrom[r] : beat == Beat.Bad ? BadFrom[r] : SprintFrom[r];
        }

        public static Beat At(int voyage, float progress01)
        {
            float p = Clamp01(progress01);
            int r = Row(voyage);
            return p >= SprintFrom[r] ? Beat.Sprint : p >= BadFrom[r] ? Beat.Bad : p >= BusyFrom[r] ? Beat.Busy : Beat.Calm;
        }

        // Times the hull's own leak rates.
        public static float LeakTimes(int voyage, float progress01, int players) =>
            Leak[(int)At(voyage, progress01)] * CrewLeak[Math.Min(Math.Max(1, players), CrewLeak.Length) - 1];

        public static float Sea(int voyage, float progress01) => Blend(SeaAt, voyage, progress01);
        // 0 for the clear sky of the calm, 1 for the storm the sprint runs through.
        public static float Storm(int voyage, float progress01) => Blend(StormAt, voyage, progress01);

        // From the last beat's value to this one's over BlendSeconds from its start. The first beat of a voyage starts at its own.
        static float Blend(float[] by, int voyage, float progress01)
        {
            Beat beat = At(voyage, progress01);
            float start = StartOf(beat, voyage), to = by[(int)beat];
            if (start <= 0f) return to;
            float u = Clamp01((Clamp01(progress01) - start) * SecondsFor(voyage) / BlendSeconds);
            float from = by[(int)beat - 1];
            return from + (to - from) * u * u * (3f - 2f * u);
        }

        // How many of the Nibblers aboard are up to something; the rest stay hidden until a later beat.
        public static int Awake(Beat beat, int aboard) =>
            Math.Min(aboard, beat == Beat.Calm ? 1 : beat == Beat.Busy ? (2 * aboard + 2) / 3 : aboard);

        // The rest between punches in this beat (one draw); after being thrown or punched, half of it.
        public static float NextRest(Random rng, Beat beat, bool shortRest)
        {
            float rest = RestMin[(int)beat] + (float)rng.NextDouble() * (RestMax[(int)beat] - RestMin[(int)beat]);
            return shortRest ? rest * 0.5f : rest;
        }

        // At a new beat no Nibbler goes on resting longer than this, one after another, so troubles land on top of each other.
        // The bad beat gives the arm its few seconds alone first.
        public static float WakeWithin(Beat beat, int nth) => (beat == Beat.Bad ? 6f : 1f) + 1.5f * Math.Max(0, nth);

        // Flooded this far, the Nibblers leave the hull be for now and go for the crew instead. It rises with each voyage until
        // nothing holds them back.
        public static float MercyAt(int voyage, Beat beat)
        {
            int later = Math.Max(1, voyage) - 1;
            return later >= 6 ? float.PositiveInfinity : (beat == Beat.Sprint ? 0.55f : 0.40f) + 0.03f * later;
        }
        public const float MercyRestSeconds = 4f;

        // The arm's visits: one as the bad beat starts from the first voyage, another with the sprint from the second, one as
        // it gets busy from the fourth. Two arms come with the sprint where ArmPlan has two. Places and a few seconds either way are the seed's.
        public static List<ArmVisit> ArmVisits(int seed, int voyage, int players)
        {
            const float early = 12f, eitherWay = 3f;
            float s = SecondsFor(voyage), bad = StartOf(Beat.Bad, voyage) * s, sprint = StartOf(Beat.Sprint, voyage) * s;
            var at = new List<float>();
            if (voyage >= 4) at.Add(Math.Max(early, StartOf(Beat.Busy, voyage) * s));
            at.Add(bad);
            if (voyage >= 2) at.Add(sprint);
            var rng = new Random(seed);
            var plan = new List<ArmVisit>();
            for (int i = 0; i < at.Count; i++)
                plan.Add(new ArmVisit
                {
                    AtSeconds = at[i] + (float)(rng.NextDouble() * 2.0 - 1.0) * eitherWay, Place = rng.Next(ArmRules.PlaceCount),
                    Two = i == at.Count - 1 && voyage >= ArmPlan.TwoArmsFromVoyage && players >= ArmPlan.TwoArmsFromPlayers,
                });
            return plan;
        }
    }
}
