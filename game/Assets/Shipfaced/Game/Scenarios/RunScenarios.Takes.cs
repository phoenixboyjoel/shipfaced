using System.Collections;
using System.Collections.Generic;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // ramp-film with -take 3 or 4: the two rough clips Joel liked best, made again in the game itself (Sim/Take.cs has their
    // seconds). This is the one film where the troubles are staged: the host opens the holes, sends the arm, the rock and the crate
    // and lets the water in on the clips' clock. The crew is the same DeckHands as ever and has to cope with it as it can.
    sealed partial class RunScenarios
    {
        int takeByNibbler, takeBySea, takeByRock, takeByArm, takeArms;
        float takeWorstOff;   // how far the water strayed from the clip's before the last seconds

        IEnumerator RunTake()
        {
            takeByNibbler = takeBySea = takeByRock = takeByArm = takeArms = 0;
            takeWorstOff = 0f;
            CrewVitals.OutColdSeconds = Take.ColdSeconds;
            TakeHoles[] holes = Take.Holes;
            var done = new bool[holes.Length];   // the rock is seen coming before the arm has landed
            int nextArm = 0;
            bool shiny = false;
            while (Phase == VoyagePhase.Sailing)
            {
                float t = Sim.Clock.Progress01 * Take.Seconds;
                if (nextArm < Take.ArmAt.Length && t >= Take.ArmAt[nextArm])
                {
                    // Port first, then the other side, further aft.
                    if (run.Arms.HostStartVisit(nextArm == 0 ? 1 : 2, Take.ArmPoints) != null) takeArms++;
                    nextArm++;
                }
                if (!shiny && t >= Take.ShinyAt) { shiny = true; run.Salvage.HostSpawnAt(false, 1.2f, 7f); }
                for (int i = 0; i < holes.Length; i++)
                    if (!done[i] && t >= holes[i].AtSeconds - Tell(holes[i].Cause)) { done[i] = true; Open(holes[i]); }

                float flood = Sim.Hull.Flood01, atOne = Sim.Hull.InflowLitresPerSecond(Sim.SiteUnderWater) / Mathf.Max(1e-3f, Pressure.LeakScale);
                Take.Leak = Take.LeakFor(t, flood, atOne, HullModel.CapacityLitres);
                if (!Sim.Hull.PastTheLine) takeWorstOff = Mathf.Max(takeWorstOff, Mathf.Abs(flood - Take.FloodAt(t)));
                yield return null;
            }
            CrewVitals.OutColdSeconds = VitalsRules.OutColdSeconds;
        }

        static float Tell(TakeCause cause) => cause == TakeCause.Sea ? Ramp.BurstTellSeconds : cause == TakeCause.Rock ? Ramp.RockTellSeconds : 0f;

        // As many as are missing, by whatever is doing it; a sea or a rock opens one at least, if there is a sound spot left.
        void Open(TakeHoles want)
        {
            var sound = new List<int>();
            int open = 0;
            foreach (var s in Sim.Hull.Sites) if (s.Leaking) open++; else sound.Add(s.Id);
            bool bySea = want.Cause == TakeCause.Sea || want.Cause == TakeCause.Rock;
            int n = Mathf.Min(sound.Count, Mathf.Max(want.Open - open, bySea ? 1 : 0));
            // A rock goes by to starboard; a Nibbler's is the one it is at; else any.
            var rank = new Dictionary<int, float>();   // drawn once: a sort must not see it change
            foreach (int s in sound) rank[s] = Rank(s, want.Cause);
            sound.Sort((a, b) => rank[a].CompareTo(rank[b]));
            if (bySea)
            {
                // It comes at one that is open already when there is no other: the wave is worth seeing.
                int[] at = n > 0 ? sound.GetRange(0, n).ToArray() : new[] { want.Cause == TakeCause.Rock ? 3 : Random.Range(0, Sim.Hull.Sites.Count) };
                if (SeaBursts.Instance.HostBurst(at, want.Cause == TakeCause.Rock)) { if (want.Cause == TakeCause.Rock) takeByRock += n; else takeBySea += n; }
                return;
            }
            for (int i = 0; i < n; i++)
                for (int k = 0; k < 6 && !Sim.Hull.Sites[sound[i]].Leaking; k++) Sim.HostHit(sound[i]);
            if (want.Cause == TakeCause.Arm) takeByArm += n; else takeByNibbler += n;
        }

        float Rank(int site, TakeCause cause)
        {
            float any = Random.value;
            if (cause == TakeCause.Rock) return any + (Dinghy.HoleSites[site].x > 0f ? 0f : 2f);
            if (cause != TakeCause.Nibbler) return any;
            float nearest = 50f;
            foreach (var n in crew.All)
                if (n != null && (n.Phase == NibblerPhase.Walking || n.Phase == NibblerPhase.WindUp || n.Phase == NibblerPhase.Hiding))
                    nearest = Mathf.Min(nearest, Vector3.Distance(n.transform.position, Dinghy.HoleSites[site]) + (n.Phase == NibblerPhase.Hiding ? 10f : 0f));
            return nearest + 0.1f * any;
        }

        void ReportTake(AutoTest t, DeckHand hand)
        {
            t.Report("take", Take.Current);
            t.Report("holesByNibblers", takeByNibbler);
            t.Report("holesBySeas", takeBySea);
            t.Report("holesByTheRock", takeByRock);
            t.Report("holesByTheArm", takeByArm);
            t.Report("armVisits", takeArms, 1f);
            t.Report("waterOffTheClipBy01", takeWorstOff);
            t.Report("takenByTheArm", Snatch.Instance != null ? Snatch.Instance.Taken : -1);
            t.Report("timesTheHostWasThrown", Tumble.Instance != null ? Tumble.Instance.Throws : -1);
            t.Report("rammedTheHarbor", Harbor.Instance != null ? Harbor.Instance.Crashes : -1);
        }
    }
}
