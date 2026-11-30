using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // arm-plan (pair, registered from RegisterArm): the arm's plan of visits (ArmCrew.HostDraw) and the host starting each visit
    // as its time comes. Sea calm, bilge kept dry (but for the sinking), no Nibblers. The pinned seeds were found by replaying
    // ArmPlan.Draw over seeds 1 upward; the row reports each plan it reads, so a seed that stopped drawing its plan shows.
    //   seed A = 9  (voyage 2, 2 players, 40 s): one visit at 19.99 s, place 1. Its second squeeze (21.2 s in) would land at
    //                41.2 s, inside the 6 s after the 40 s arrival, if the arm were not removed.
    //   seed B = 3  (voyage 5, 4 players, 40 s): 12.30 s place 0 two arms, 24.90 s place 2, 34.02 s place 0.
    //   seed C = 1  (voyage 5, 2 players, 40 s): 9.62 s place 3, 18.31 s place 2, 28.18 s place 1.
    // Steps, the host's voyages each from a fresh hull and clock (sim.HostReset):
    //   1. The plan's counts at clock scale 1 (the full 300 s voyage), seed A: voyages 1 to 5, and 5 with three and four players.
    //   2. Clock scale 7.5 (the 40 s voyage, as -fast): seed A, Auto off: nothing starts by 2 s after its visit's time.
    //   3. Seed A again, Auto on: the arm appears at its time and place; the voyage arrives with it aboard; both windows lose it
    //      within 1 s and its hull spot is untouched for 6 s.
    //   4. Seed B, four players' worth (HostDraw(5, 4), two windows), Auto on: two arms at once at its first visit's time.
    //   5. Seed C, Auto on, a whole 40 s voyage that nobody punches: only the first visit starts.
    //   6. A plan drawn and an arm started, then sim.HostReset(): plan and arms gone.
    //   7. An arm started 12 s after the hull is put past the line: it goes when the boat sinks (25 s after the line).
    sealed partial class FixScenarios
    {
        const int PlanSeedA = 9, PlanSeedB = 3, PlanSeedC = 1;
        static readonly Vector3 PlanHostSpot = new(0.8f, 0.1f, 2.4f), PlanJoinerSpot = new(0.9f, 0.1f, 1.6f);
        static float FastScale => VoyageClock.Seconds / RunFlow.FastVoyageSeconds;   // 7.5
        bool planDry, planAboard;

        IEnumerator ArmPlanRun(AutoTest t)
        {
            var arms = ArmCrew.Instance;
            t.Report("hasArms", arms != null);
            if (arms == null) yield break;
            if (t.IsHost) yield return ArmPlanHost(t, arms); else yield return ArmPlanJoiner(t, arms);
            planAboard = false;
            planDry = false;
        }

        // Keeps this window's player on deck at its spot while the row runs (an arm may throw it over the side).
        IEnumerator PlanKeepAboard(Vector3 spot)
        {
            planAboard = true;
            while (planAboard && session.InSession)
            {
                Vector3 p = player.transform.position;
                if (player.Swimming || new Vector2(p.x - spot.x, p.z - spot.z).magnitude > 1.5f)
                {
                    player.MoveInput = Vector3.zero;
                    player.TeleportToDeck(spot);
                }
                yield return new WaitForSeconds(0.5f);
            }
        }

        // The host's bilge kept empty while planDry is set (the sinking step clears it).
        IEnumerator PlanKeepDry()
        {
            while (session.InSession)
            {
                if (planDry) Sim.Hull.Bail(1000f);
                yield return null;
            }
        }

        static string PlanText(IReadOnlyList<ArmVisit> plan)
        {
            var parts = new List<string>();
            foreach (var v in plan)
                parts.Add(v.AtSeconds.ToString("R", CultureInfo.InvariantCulture) + "@" + v.Place + (v.Two ? "T" : ""));
            return string.Join(", ", parts);
        }

        static bool GapsAtLeast(IReadOnlyList<ArmVisit> plan, float gap)
        {
            for (int i = 1; i < plan.Count; i++) if (plan[i].AtSeconds - plan[i - 1].AtSeconds < gap) return false;
            return true;
        }

        static int TwoCount(IReadOnlyList<ArmVisit> plan)
        {
            int n = 0;
            foreach (var v in plan) if (v.Two) n++;
            return n;
        }

        // Host: a fresh hull and clock at the dock (arms and plan cleared), the seed pinned, the plan drawn, and under way. Auto
        // is set only when given: step 2 relies on its -autotest default (off), which is what noArmsUnasked tests.
        void PlanVoyage(ArmCrew arms, int seed, int voyage, int players, bool? auto)
        {
            var sim = Sim;
            if (auto.HasValue) arms.Auto = false;
            sim.HostReset();
            sim.ClockScale = FastScale;
            arms.Seed = seed;
            arms.HostDraw(voyage, players);
            if (auto.HasValue) arms.Auto = auto.Value;
            sim.HostCastOff();
        }

        // ---- host ------------------------------------------------------------------------------

        IEnumerator ArmPlanHost(AutoTest t, ArmCrew arms)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;
            var sim = Sim;
            var crew = NibblerCrew.Instance;
            float rowStart = Time.realtimeSinceStartup;
            sim.HostSetSeaIntensity(0f);
            sim.HostReset();
            crew.HostSpawn(0);
            planDry = true;
            t.StartCoroutine(PlanKeepDry());
            t.StartCoroutine(PlanKeepAboard(PlanHostSpot));

            // Every arm the host starts, with the game time it appeared, and the most in its list at once.
            var started = new List<(ArmCrew.Arm arm, float at)>();
            int mostAboard = 0;
            Action<ArmCrew.Arm> onStarted = a => { started.Add((a, Time.time)); mostAboard = Mathf.Max(mostAboard, arms.All.Count); };
            arms.Started += onStarted;

            // 1. The plan's counts on the full voyage.
            sim.ClockScale = 1f;
            arms.Seed = PlanSeedA;
            arms.HostDraw(1, 2);
            t.Report("planVoyage1Count", arms.Plan.Count);
            t.Report("planVoyage1None", arms.Plan.Count == 0 && arms.PlanVoyage == 1 && arms.PlanPlayers == 2);
            arms.HostDraw(2, 2);
            Debug.Log("arm-plan: seed A voyage 2 at 300 s: " + PlanText(arms.Plan));
            t.Report("planVoyage2AtS", arms.Plan.Count > 0 ? arms.Plan[0].AtSeconds : float.NaN);
            t.Report("planVoyage2One", arms.Plan.Count == 1 && arms.Plan[0].AtSeconds >= 60f && arms.Plan[0].AtSeconds <= 270f);
            arms.HostDraw(3, 2);
            t.Report("planVoyage3Count", arms.Plan.Count);
            t.Report("planVoyage3One", arms.Plan.Count == 1);
            arms.HostDraw(4, 2);
            Debug.Log("arm-plan: seed A voyage 4 at 300 s: " + PlanText(arms.Plan));
            t.Report("planVoyage4Count", arms.Plan.Count);
            t.Report("planVoyage4Two", arms.Plan.Count == 2 && GapsAtLeast(arms.Plan, 50f));
            arms.HostDraw(5, 2);
            Debug.Log("arm-plan: seed A voyage 5, 2 players at 300 s: " + PlanText(arms.Plan));
            t.Report("planVoyage5Count", arms.Plan.Count);
            t.Report("planVoyage5Three", arms.Plan.Count == 3 && GapsAtLeast(arms.Plan, 50f) && TwoCount(arms.Plan) == 0);
            arms.HostDraw(5, 4);
            Debug.Log("arm-plan: seed A voyage 5, 4 players at 300 s: " + PlanText(arms.Plan));
            int count4 = arms.Plan.Count, twos4 = TwoCount(arms.Plan);
            arms.HostDraw(5, 3);
            int count3 = arms.Plan.Count, twos3 = TwoCount(arms.Plan);
            t.Report("planVoyage5FourPlayersTwoArmVisits", twos4);
            t.Report("planVoyage5ThreePlayersTwoArmVisits", twos3);
            t.Report("planVoyage5FourPlayersOneTwoArmVisit", count4 == 3 && twos4 == 1 && count3 == 3 && twos3 == 0);

            // 2. The 40 s voyage, seed A, Auto off: nothing starts.
            started.Clear();
            PlanVoyage(arms, PlanSeedA, 2, 2, null);   // Auto as -autotest leaves it
            t.Report("autoOffUnderAutotest", !arms.Auto);
            Signal(t, "u-start");
            float due = arms.Plan.Count > 0 ? arms.Plan[0].AtSeconds : float.NaN;
            Debug.Log("arm-plan: seed A voyage 2 at 40 s: " + PlanText(arms.Plan));
            t.Report("planAAtS", due);
            t.Report("planAPlace", arms.Plan.Count > 0 ? arms.Plan[0].Place : -1);
            t.Report("shortVoyageShrinksTheMargins", arms.Plan.Count == 1 && due >= 8f && due <= 36f);
            if (float.IsNaN(due)) due = 20f;
            yield return AutoTest.UntilGameTime(() => arms.SailedSeconds >= due + 2f, due + 5f);
            t.Report("unaskedSailedS", arms.SailedSeconds);
            t.Report("unaskedVisitsStarted", arms.VisitsStarted);
            t.Report("noArmsUnasked", arms.SailedSeconds >= due + 2f && arms.All.Count == 0 && started.Count == 0 && arms.VisitsStarted == 0);
            Signal(t, "u-end");

            // 3. Seed A, Auto on: the arm at its time; the voyage arrives with it aboard.
            yield return WaitSignal(t, "u-done", 10f);
            started.Clear();
            PlanVoyage(arms, PlanSeedA, 2, 2, true);
            float castOffAt = Time.time;
            int planned = arms.Plan.Count > 0 ? arms.Plan[0].Place : -1;
            float plannedAt = arms.Plan.Count > 0 ? arms.Plan[0].AtSeconds : float.NaN;
            int spot = ArmRules.SiteOf(Mathf.Max(0, planned));
            bool aboardAtArrival = false;
            float arrivedAt = float.NaN;
            int spotChanges = 0;
            HoleState spotState = HoleState.Intact;
            FixKind spotFix = FixKind.None;
            Action<VoyagePhase> onPhase = ph =>
            {
                if (ph != VoyagePhase.Arrived || !float.IsNaN(arrivedAt)) return;
                arrivedAt = Time.time;
                aboardAtArrival = arms.All.Count > 0 && arms.All[0].End == ArmEnd.None;
                spotState = SiteOf(spot).State;
                spotFix = SiteOf(spot).Fix;
            };
            Action<int> onSite = i => { if (i == spot && !float.IsNaN(arrivedAt) && Time.time <= arrivedAt + 6f) spotChanges++; };
            sim.PhaseChanged += onPhase;
            sim.SiteChanged += onSite;
            yield return AutoTest.UntilGameTime(() => started.Count > 0, (float.IsNaN(plannedAt) ? 36f : plannedAt) + 5f);
            float appeared = started.Count > 0 ? started[0].at - castOffAt : float.NaN;
            var arm = started.Count > 0 ? started[0].arm : null;
            t.Report("scheduledVisitAppearedAtS", appeared);
            t.Report("scheduledVisitPlannedAtS", plannedAt);
            t.Report("scheduledVisitMaxPoints", arm != null ? arm.MaxPoints : -1);
            t.Report("scheduledVisitStartsAtS", arm != null && Mathf.Abs(appeared - plannedAt) <= 0.25f && arm.Place == planned
                && arm.MaxPoints == 13 && arms.VisitsStarted == 1);
            if (arm != null) Signal(t, "a-go");
            yield return AutoTest.UntilGameTime(() => sim.Clock.Phase == VoyagePhase.Arrived, 45f);
            yield return AutoTest.UntilGameTime(() => arms.All.Count == 0, 1.5f);
            float goneAfter = arms.All.Count == 0 && !float.IsNaN(arrivedAt) ? Time.time - arrivedAt : float.NaN;
            t.Report("armGoneAfterArrivalS", goneAfter);
            t.Report("armGoneWhenArrived", aboardAtArrival && goneAfter <= 1f);
            yield return AutoTest.UntilGameTime(() => !float.IsNaN(arrivedAt) && Time.time >= arrivedAt + 6f, 8f);
            sim.PhaseChanged -= onPhase;
            sim.SiteChanged -= onSite;
            t.Report("spotChangesAfterArrival", spotChanges);
            t.Report("noSqueezeAfterArrival", aboardAtArrival && spotChanges == 0 && SiteOf(spot).State == spotState && SiteOf(spot).Fix == spotFix);
            yield return WaitSignal(t, "a-done", 10f);

            // 4. Seed B, four players' worth: two arms at once at the first visit, one each side.
            started.Clear();
            PlanVoyage(arms, PlanSeedB, 5, 4, true);
            Debug.Log("arm-plan: seed B voyage 5, 4 players at 40 s: " + PlanText(arms.Plan));
            float firstAt = arms.Plan.Count > 0 ? arms.Plan[0].AtSeconds : 20f;
            int bPlace = arms.Plan.Count > 0 ? arms.Plan[0].Place : -1;
            t.Report("planBFirstIsTwo", arms.Plan.Count > 0 && arms.Plan[0].Two);
            Signal(t, "two-ready", bPlace.ToString(CultureInfo.InvariantCulture));
            yield return AutoTest.UntilGameTime(() => arms.SailedSeconds >= firstAt + 0.5f, firstAt + 5f);
            t.Report("twoArmsAboard", arms.All.Count);
            Signal(t, "two-check");
            t.Report("twoArmsOneEachSide", TwoArmsOk(arms, bPlace, 21) && arms.VisitsStarted == 2);
            yield return WaitSignal(t, "two-done", 10f);

            // 5. Seed C, a whole 40 s voyage nobody punches: its later visits come due while the first arm is aboard and are dropped.
            started.Clear();
            PlanVoyage(arms, PlanSeedC, 5, 2, true);
            Debug.Log("arm-plan: seed C voyage 5, 2 players at 40 s: " + PlanText(arms.Plan));
            var places = new HashSet<int>();
            foreach (var v in arms.Plan) places.Add(v.Place);
            t.Report("planCThreePlaces", arms.Plan.Count == 3 && places.Count == 3);
            float lastDue = arms.Plan.Count > 0 ? arms.Plan[arms.Plan.Count - 1].AtSeconds : 36f;
            mostAboard = 0;
            int mostUnended = 0;
            yield return AutoTest.UntilGameTime(() =>
            {
                int n = 0;
                for (int i = 0; i < arms.All.Count; i++) if (arms.All[i].End == ArmEnd.None) n++;
                mostUnended = Mathf.Max(mostUnended, n);
                return sim.Clock.Phase != VoyagePhase.Sailing;
            }, 45f);
            t.Report("droppedLastVisitDueS", lastDue);
            t.Report("droppedSailedS", arms.SailedSeconds);
            t.Report("droppedMostAboard", mostAboard);
            t.Report("droppedMostUnended", mostUnended);
            t.Report("droppedVisitsStarted", arms.VisitsStarted);
            t.Report("visitDroppedWhileAnArmIsAboard", arms.SailedSeconds >= lastDue && mostAboard == 1 && mostUnended == 1
                && arms.VisitsStarted == 1);

            // 6. A plan drawn and an arm aboard, then a reset.
            PlanVoyage(arms, PlanSeedA, 2, 2, false);
            var r = arms.HostStartVisit(1, ArmRules.PointsFor(2));
            Signal(t, "r-go");
            yield return WaitSignal(t, "r-seen", 10f);
            bool hadPlan = arms.Plan.Count == 1 && arms.PlanVoyage == 2 && r != null;
            sim.HostReset();
            Signal(t, "r-reset");
            t.Report("resetPlanCount", arms.Plan.Count);
            t.Report("resetPlanVoyage", arms.PlanVoyage);
            t.Report("resetClearsThePlanAndTheArms", hadPlan && HasSignal(t, "r-seen") && arms.All.Count == 0 && arms.Plan.Count == 0
                && arms.PlanVoyage == 0);
            yield return WaitSignal(t, "r-done", 10f);

            // 7. Past the line; an arm 12 s later; it goes when the boat sinks.
            arms.Auto = false;
            sim.HostReset();
            sim.ClockScale = FastScale;
            sim.HostCastOff();
            planDry = false;
            yield return null;
            sim.HostAddWater(HullModel.LineAt * HullModel.CapacityLitres + 10f);
            float lineAt = Time.time;
            bool past = sim.Hull.PastTheLine;
            yield return AutoTest.UntilGameTime(() => Time.time >= lineAt + 12f, 13f);
            var s = arms.HostStartVisit(1, ArmRules.PointsFor(2));
            Signal(t, "s-go");
            bool aboardAtSink = false;
            float sunkAt = float.NaN;
            Action<VoyagePhase> onSunk = ph =>
            {
                if (ph != VoyagePhase.Sunk || !float.IsNaN(sunkAt)) return;
                sunkAt = Time.time;
                aboardAtSink = arms.All.Count > 0 && arms.All[0].End == ArmEnd.None;
            };
            sim.PhaseChanged += onSunk;
            yield return AutoTest.UntilGameTime(() => sim.Clock.Phase == VoyagePhase.Sunk, 20f);
            yield return AutoTest.UntilGameTime(() => arms.All.Count == 0, 1.5f);
            sim.PhaseChanged -= onSunk;
            float sunkGone = arms.All.Count == 0 && !float.IsNaN(sunkAt) ? Time.time - sunkAt : float.NaN;
            t.Report("sinkAfterLineS", sunkAt - lineAt);
            t.Report("armGoneAfterSinkS", sunkGone);
            t.Report("armsLeaveWhenSunk", past && s != null && aboardAtSink && sunkGone <= 1f);
            yield return WaitSignal(t, "s-done", 10f);

            arms.Started -= onStarted;
            arms.Auto = false;
            arms.Seed = null;
            sim.HostReset();
            sim.ClockScale = 1f;
            planDry = true;
            t.Report("armPlanRowSeconds", Time.realtimeSinceStartup - rowStart);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            Signal(t, "host-done");
            yield return WaitForPlayerToLeave(joiner, 10f);
        }

        // Exactly two arms, at `place` and its Opposite, one port and one starboard, each with `points`.
        static bool TwoArmsOk(ArmCrew arms, int place, int points)
        {
            if (arms.All.Count != 2 || place < 0) return false;
            var a = arms.All[0];
            var b = arms.All[1];
            bool places = (a.Place == place && b.Place == ArmRules.Opposite(place)) || (b.Place == place && a.Place == ArmRules.Opposite(place));
            return places && ArmRules.Starboard(a.Place) != ArmRules.Starboard(b.Place) && a.MaxPoints == points && b.MaxPoints == points;
        }

        // ---- joiner ----------------------------------------------------------------------------

        IEnumerator ArmPlanJoiner(AutoTest t, ArmCrew arms)
        {
            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) { yield return LeaveSession(); yield break; }
            t.StartCoroutine(PlanKeepAboard(PlanJoinerSpot));

            // 2. No arm at all while the host's plan is off.
            yield return WaitSignal(t, "u-start", 60f);
            bool sawArm = false;
            yield return AutoTest.Until(() => { sawArm |= arms.All.Count > 0; return HasSignal(t, "u-end"); }, 60f);
            t.Report("noArmsUnasked", HasSignal(t, "u-start") && HasSignal(t, "u-end") && !sawArm && arms.All.Count == 0);
            Signal(t, "u-done");

            // 3. The scheduled arm, gone within 1 s of this window's clock reading Arrived.
            yield return WaitSignal(t, "a-go", 60f);
            yield return AutoTest.Until(() => arms.All.Count > 0, 5f);
            bool seen = arms.All.Count > 0;
            bool aboard = false;
            // Aboard in the last frame before this window's clock read Arrived (the host's removal can land in that same frame).
            yield return AutoTest.Until(() =>
            {
                if (Sim.Clock.Phase == VoyagePhase.Arrived) return true;
                aboard = arms.All.Count > 0;
                return false;
            }, 45f);
            float arrived = Time.realtimeSinceStartup;
            bool reached = Sim.Clock.Phase == VoyagePhase.Arrived;
            yield return AutoTest.Until(() => arms.All.Count == 0, 1.5f);
            float gone = reached && arms.All.Count == 0 ? Time.realtimeSinceStartup - arrived : float.NaN;
            t.Report("armGoneAfterArrivalS", gone);
            t.Report("armGoneWhenArrived", seen && aboard && gone <= 1f);
            Signal(t, "a-done");

            // 4. Two arms in this window too.
            yield return WaitSignal(t, "two-ready", 60f);
            int.TryParse(SignalText(t, "two-ready"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int bPlace);
            yield return WaitSignal(t, "two-check", 40f);
            yield return AutoTest.Until(() => arms.All.Count == 2, 1.5f);
            t.Report("twoArmsAboard", arms.All.Count);
            t.Report("twoArmsOneEachSide", TwoArmsOk(arms, bPlace, 21));
            Signal(t, "two-done");

            // 6. The reset takes this window's arm.
            yield return WaitSignal(t, "r-go", 90f);
            yield return AutoTest.Until(() => arms.All.Count > 0, 3f);
            bool had = arms.All.Count > 0;
            Signal(t, "r-seen");
            yield return WaitSignal(t, "r-reset", 10f);
            yield return AutoTest.Until(() => arms.All.Count == 0, 1.5f);
            t.Report("resetClearsThePlanAndTheArms", had && HasSignal(t, "r-reset") && arms.All.Count == 0);
            Signal(t, "r-done");

            // 7. The sinking takes it too.
            yield return WaitSignal(t, "s-go", 40f);
            yield return AutoTest.Until(() => arms.All.Count > 0, 3f);
            bool sAboard = false;
            yield return AutoTest.Until(() =>
            {
                if (Sim.Clock.Phase == VoyagePhase.Sunk) return true;
                sAboard = arms.All.Count > 0;
                return false;
            }, 25f);
            float sunk = Time.realtimeSinceStartup;
            bool sank = Sim.Clock.Phase == VoyagePhase.Sunk;
            yield return AutoTest.Until(() => arms.All.Count == 0, 1.5f);
            float sGone = sank && arms.All.Count == 0 ? Time.realtimeSinceStartup - sunk : float.NaN;
            t.Report("armGoneAfterSinkS", sGone);
            t.Report("armsLeaveWhenSunk", sAboard && sGone <= 1f);
            Signal(t, "s-done");

            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            yield return WaitSignal(t, "host-done", 60f);
            yield return LeaveSession();
        }
    }
}
