using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // arm-voyage (one window hosting a session of one, through the real run flow; registered from RunScenarios.Register): one
    // full-length voyage two with the arm's plan on. Voyage one is shortened to the 40 s voyage (RunFlow.FastVoyage, as
    // full-run's last step sails it) and only voyage one: it is signed on, sailed, paid and back at the dock. Then voyage two at
    // the game's real clock (a 300 s voyage), the arm's seed pinned to ArmVoyageSeed, ArmCrew.Auto on, the Nibbler aboard as the
    // run flow spawns it, the player standing still at the far corner of the deck from the planned place and doing nothing,
    // the check keeping the bilge dry (so the boat arrives). Auto and the seed are put back before the row ends.
    //   seed 14 (voyage 2, 1 player, 300 s): one visit at 68.44 s under way, place 3 (starboard aft, hull spot 1), worked out
    //   by replaying ArmPlan.Draw; the row reads and reports the plan it gets, so a seed that stopped drawing it shows.
    // Times are game seconds (the clock runs at scale 1 on voyage two): under way from the frame this window first reads
    // Sailing, and for the arm from the frame it appeared.
    // Hurt and the barrels, task 9: this is the first voyage a person will play, so CrewVitals.Hurting and NibblerCrew.Biting are
    // on for the whole row (put back at its end). The player still does nothing. What the idle voyage does to it is measured to
    // ArmVoyageIdleUntilS under way (outColdsOnTheIdleVoyage, healthAfterTheIdleVoyage). Then the check itself puts the player out
    // cold twice, so the voyage's health keys can fail: once at ArmVoyageFirstKnockS (a whole out-cold count inside the voyage,
    // for longestOutColdS and healthNeverEndsTheVoyage) and once at ArmVoyageLastKnockS (still lying when the boat arrives, for
    // awakeAtThePayScreen: only the not-sailing reset can wake it). All three keys need both knock-outs to have put an awake
    // player out cold (checkKnockedOutAtFirst, checkKnockedOutBeforeArrival); longestOutColdS needs 9.5 to 10.6 s and
    // awakeAtThePayScreen the player still lying when the boat arrived. healthNeverEndsTheVoyage compares the pay with
    // ArmVoyageStageOnePay, what this row paid with both off (stage 1's runs, and a run of the row as it stood at 2c5a5bb).
    sealed partial class RunScenarios
    {
        const int ArmVoyageSeed = 14;
        const int ArmVoyageStageOnePay = 200;
        const float ArmVoyageIdleUntilS = 265f, ArmVoyageFirstKnockS = 266f, ArmVoyageLastKnockS = 295f;
        static readonly float[] ArmVoyageLandings = { 4f, 9f, 13.2f, 17f, 21.2f, 25f, 29.2f };
        bool voyageDry;

        // Host: hurts the player by all its health until it is out cold (a hurt in its safe seconds takes nothing), for at most
        // two game seconds. Reports through done whether the check's own hurt put an awake player out cold: false if the player
        // was already out cold when it began (nothing was done) or if it never went out cold.
        IEnumerator ArmVoyageKnockOut(CrewVitals vitals, int me, Action<bool> done)
        {
            if (vitals.IsOutCold(me)) { done(false); yield break; }
            float until = Time.time + 2f;
            while (!vitals.IsOutCold(me) && Time.time < until)
            {
                vitals.HostHurt(me, Mathf.Max(1, vitals.HealthOf(me)));
                yield return new WaitForFixedUpdate();
            }
            done(vitals.IsOutCold(me));
        }

        static void RegisterArmVoyage(Func<RunScenarios> get)
        {
            AutoTest.Register("arm-voyage", Scene, t => get().ArmVoyage(t), runFlow: true);
        }

        IEnumerator KeepVoyageDry()
        {
            while (voyageDry && session.InSession)
            {
                Sim.Hull.Bail(1000f);
                yield return null;
            }
        }

        // The far corner of the deck from the place: across the beam, toward the other end of the boat.
        static Vector3 ClearOf(int place) => new Vector3(ArmRules.Starboard(place) ? -0.8f : 0.8f, 0.1f, ArmRules.RailPoint(place).z > 0f ? -2.2f : 2.2f);

        IEnumerator ArmVoyageKeepStill(Vector3 spot, Func<bool> keep)
        {
            while (keep() && session.InSession)
            {
                player.MoveInput = Vector3.zero;
                Vector3 p = player.transform.position;
                bool ashore = Tavern.Instance != null && Tavern.Instance.Ashore;
                if (!ashore && (player.Swimming || new Vector2(p.x - spot.x, p.z - spot.z).magnitude > 1.5f)) player.TeleportToDeck(spot);
                yield return new WaitForSeconds(0.5f);
            }
        }

        IEnumerator ArmVoyage(AutoTest t)
        {
            RunFlow.FastVoyage = true;   // voyage one only
            RunFlow.FastSignOn = true;
            bool hurting = CrewVitals.Hurting, biting = NibblerCrew.Biting;
            CrewVitals.Hurting = true;
            NibblerCrew.Biting = true;
            yield return null;
            float rowStart = Time.realtimeSinceStartup;
            var sim = Sim;
            var arms = run.Arms;
            var view = ArmView.Instance;
            var vitals = run.Vitals;
            var rig = player.Rig;
            menu.Host();
            yield return AutoTest.Until(() => session.InSession && session.IsHost, 5f);
            t.Report("hosting", session.InSession && session.IsHost && arms != null && view != null);
            if (!session.InSession || arms == null || view == null || vitals == null || rig == null) yield break;
            int me = session.LocalId;
            voyageDry = true;
            t.StartCoroutine(KeepVoyageDry());

            // Voyage one, on the 40 s voyage: signed on, sailed, paid and back at the dock.
            yield return AutoTest.Until(() => AtTavernSpot(player), 3f);
            yield return SignAtBoard();
            yield return AutoTest.Until(() => Phase == VoyagePhase.Sailing, 8f);
            bool one = Phase == VoyagePhase.Sailing && run.VoyagesDone == 0;
            yield return AutoTest.Until(() => Phase == VoyagePhase.Dock && run.VoyagesDone == 1, 80f);
            t.Report("voyageOneSailed", one && run.VoyagesDone == 1 && Phase == VoyagePhase.Dock);
            if (run.VoyagesDone != 1) { voyageDry = false; yield break; }

            // Voyage two at the real clock, the plan on.
            RunFlow.FastVoyage = false;
            arms.Seed = ArmVoyageSeed;
            arms.Auto = true;
            int errors = 0;
            Application.LogCallback onLog = (message, stack, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++;
            };
            Application.logMessageReceived += onLog;
            ArmCrew.Arm arm = null;
            float armAt = float.NaN, armSailed = float.NaN, castOffAt = float.NaN, arrivedAt = float.NaN;
            var landings = new List<(ArmEventKind kind, float at)>();
            int site = -1, hitsChanged = 0, hitsOnLarge = 0;
            float siteChangedAt = float.NaN;
            Action<ArmCrew.Arm> onStarted = a =>
            {
                if (arm != null) return;
                arm = a;
                armAt = Time.time;
                armSailed = Time.time - castOffAt;
                site = ArmRules.SiteOf(a.Place);
            };
            Action<int> onSite = i => { if (i == site) siteChangedAt = Time.time; };
            Action<ArmCrew.Arm, ArmEventKind> onLanded = (a, k) =>
            {
                if (a != arm) return;
                landings.Add((k, Time.time - armAt));
                if (k != ArmEventKind.Squeeze) return;
                // The squeeze hits its spot just before Landed is raised, in the same physics step: a change of that spot in
                // this step is its hit. A large hole with no fix (nobody fixes in this row) takes a hit with no change.
                if (siteChangedAt == Time.time) hitsChanged++;
                else if (sim.Hull.Sites[site].State == HoleState.Large && sim.Hull.Sites[site].Fix == FixKind.None) hitsOnLarge++;
            };
            bool coldAtArrival = false;
            int healthAtArrival = -1;
            Action<VoyagePhase> onPhase = ph =>
            {
                if (ph != VoyagePhase.Arrived || !float.IsNaN(arrivedAt)) return;
                arrivedAt = Time.time;
                coldAtArrival = vitals.IsOutCold(me);
                healthAtArrival = vitals.HealthOf(me);
            };
            // How long the player lies out cold each time on voyage two (a lie still running when the boat stops is ended there).
            float coldSince = float.NaN, longestCold = 0f;
            bool voyageTwo = false;
            Action<int, bool> onCold = (p, cold) =>
            {
                if (p != me || !voyageTwo) return;
                if (cold) coldSince = Time.time;
                else if (!float.IsNaN(coldSince)) { longestCold = Mathf.Max(longestCold, Time.time - coldSince); coldSince = float.NaN; }
            };
            arms.Started += onStarted;
            arms.Landed += onLanded;
            sim.SiteChanged += onSite;
            sim.PhaseChanged += onPhase;
            vitals.OutColdChanged += onCold;

            yield return AutoTest.Until(() => AtTavernSpot(player), 3f);
            yield return SignAtBoard();
            yield return AutoTest.Until(() => Phase == VoyagePhase.Sailing, 8f);
            castOffAt = Time.time;
            voyageTwo = true;
            int outColds0 = vitals.HostOutColds, hurts0 = vitals.HostHurts;
            RunFlow.FastSignOn = false;   // the payout stays up to be read
            int groan0 = CodeSounds.Played(CodeSounds.ArmGroan);
            float planned = arms.Plan.Count > 0 ? arms.Plan[0].AtSeconds : float.NaN;
            int plannedPlace = arms.Plan.Count > 0 ? arms.Plan[0].Place : -1;
            t.Report("seedInUse", arms.SeedInUse.HasValue ? arms.SeedInUse.Value : -1);
            t.Report("planVoyage", arms.PlanVoyage);
            t.Report("planPlayers", arms.PlanPlayers);
            t.Report("planVisits", arms.Plan.Count);
            t.Report("plannedAtS", planned);
            t.Report("plannedPlace", plannedPlace);
            Debug.Log("arm-voyage: plan " + PlanLine(arms) + ", seed " + (arms.SeedInUse.HasValue ? arms.SeedInUse.Value.ToString(CultureInfo.InvariantCulture) : "none"));
            t.Report("fullVoyagePlanIsOneVisit", arms.PlanVoyage == 2 && arms.PlanPlayers == 1 && arms.Plan.Count == 1
                && planned >= 60f && planned <= 270f);
            bool sailing = true;
            Vector3 stand = ClearOf(Mathf.Max(0, plannedPlace));
            yield return AutoTest.Until(() => Tavern.Instance != null && !Tavern.Instance.Ashore, 5f);
            player.TeleportToDeck(stand);
            t.StartCoroutine(ArmVoyageKeepStill(stand, () => sailing));
            int punches0 = 0, knocked0 = 0;
            foreach (var n in crew.All) if (n != null) { punches0 += n.Punches; knocked0 += n.TimesKnocked; }
            t.Report("nibblersAboard", crew.All.Count);

            // The arm appears at its time.
            if (float.IsNaN(planned)) planned = 120f;
            yield return AutoTest.UntilGameTime(() => arm != null, planned + 10f);
            t.Report("armAppearedAtS", armSailed);
            t.Report("armSailedSecondsAtStart", arm != null ? arms.SailedSeconds : float.NaN);
            t.Report("armMaxPoints", arm != null ? arm.MaxPoints : -1);
            t.Report("armPlace", arm != null ? arm.Place : -1);
            t.Report("armAppearsOnTime", arm != null && Mathf.Abs(armSailed - planned) <= 0.5f && arm.MaxPoints == 9 && arm.Place == plannedPlace);

            // Its warning: the patch and the spray shown, the groan played once.
            bool patch = false, spray = false;
            if (arm != null)
            {
                yield return AutoTest.UntilGameTime(() => arms.TimeOf(arm) >= 1.5f, 3f);
                yield return new WaitForEndOfFrame();
                Transform p = view.PatchOf(arm.Id);
                patch = p != null && p.gameObject.activeInHierarchy && arms.PhaseOf(arm) == ArmPhase.Warning;
                for (int j = 0; j < ArmView.SprayDrops; j++) { Transform s = view.SprayOf(arm.Id, j); spray |= s != null && s.gameObject.activeInHierarchy; }
            }
            int groans = CodeSounds.Played(CodeSounds.ArmGroan) - groan0;
            t.Report("warningGroans", groans);
            t.Report("warningIsSeenAndHeard", patch && spray && groans == 1);

            // Left alone: seven landings at their times, three squeezes on its spot, done.
            if (arm != null) yield return AutoTest.UntilGameTime(() => arms.ById(arm.Id) == null, ArmTimeline.LetGoAt + ArmTimeline.LeaveSeconds + 5f);
            bool timesOk = landings.Count == ArmVoyageLandings.Length;
            for (int i = 0; i < landings.Count && i < ArmVoyageLandings.Length; i++)
            {
                t.Report("landing" + (i + 1) + "AtS", landings[i].at);
                timesOk &= Mathf.Abs(landings[i].at - ArmVoyageLandings[i]) <= 0.3f && landings[i].kind == ArmTimeline.Events[i].Kind;
            }
            t.Report("armLandings", landings.Count);
            t.Report("armSqueezes", arm != null ? arm.Squeezes : -1);
            t.Report("armEnd", arm != null ? (float)arm.End : -1f);
            t.Report("spotHitsThatChangedIt", hitsChanged);
            t.Report("spotHitsOnALargeHole", hitsOnLarge);
            t.Report("leftAloneItSqueezesThreeTimes", arm != null && arm.Squeezes == 3 && timesOk && arm.End == ArmEnd.Done
                && hitsChanged + hitsOnLarge == 3);

            // What the idle voyage did to the player, measured before the check hurts it (a measurement, no pass mark).
            yield return AutoTest.UntilGameTime(() => Time.time - castOffAt >= ArmVoyageIdleUntilS || Phase != VoyagePhase.Sailing,
                ArmVoyageIdleUntilS + 5f - (Time.time - castOffAt));
            int idleOutColds = vitals.HostOutColds - outColds0, idleHurts = vitals.HostHurts - hurts0, idleHealth = vitals.HealthOf(me);
            float idleLongest = !float.IsNaN(coldSince) ? Mathf.Max(longestCold, Time.time - coldSince) : longestCold;
            t.Report("outColdsOnTheIdleVoyage", idleOutColds);
            t.Report("hurtsOnTheIdleVoyage", idleHurts);
            t.Report("healthAfterTheIdleVoyage", idleHealth);
            t.Report("longestOutColdOnTheIdleVoyageS", idleLongest);

            // The check puts the player out cold: a whole count inside the voyage, then once more to be lying when it arrives.
            bool knock1 = false, knock2 = false;
            yield return AutoTest.UntilGameTime(() => Time.time - castOffAt >= ArmVoyageFirstKnockS, 5f);
            if (Phase == VoyagePhase.Sailing) yield return ArmVoyageKnockOut(vitals, me, k => knock1 = k);
            yield return AutoTest.UntilGameTime(() => Time.time - castOffAt >= ArmVoyageLastKnockS || Phase != VoyagePhase.Sailing,
                ArmVoyageLastKnockS + 5f - (Time.time - castOffAt));
            if (Phase == VoyagePhase.Sailing) yield return ArmVoyageKnockOut(vitals, me, k => knock2 = k);
            t.Report("checkKnockedOutAtFirst", knock1 ? 1 : 0);
            t.Report("checkKnockedOutBeforeArrival", knock2 ? 1 : 0);

            // The rest of the voyage: it arrives and pays.
            yield return AutoTest.UntilGameTime(() => Phase != VoyagePhase.Sailing, VoyageClock.Seconds + 20f - (Time.time - castOffAt));
            sailing = false;
            VoyagePhase end = Phase;
            float sailedToArrival = !float.IsNaN(arrivedAt) ? arrivedAt - castOffAt : float.NaN;
            int punches = 0, knocked = 0;
            foreach (var n in crew.All) if (n != null) { punches += n.Punches; knocked += n.TimesKnocked; }
            yield return AutoTest.Until(() => payout.Visible && run.Payout.HasValue, 5f);
            bool paid = payout.Visible && run.Payout.HasValue && run.Payout.Value.Voyage == 2 && !run.Payout.Value.Sunk;
            // On the pay screen, within its first second: up, the view level, no pips.
            float payShownAt = Time.time;
            yield return AutoTest.UntilGameTime(() => !player.OutCold && rig.Lying01 <= 0f && hud.PipsShown == -1, 1f);
            bool awake = payout.Visible && !player.OutCold && rig.Lying01 <= 0f && hud.PipsShown == -1;
            bool bothKnockedOut = knock1 && knock2;   // the health keys mean something only if the check's two knock-outs happened
            t.Report("outColdWhenItArrived", coldAtArrival ? 1 : 0);
            t.Report("healthAtArrival", healthAtArrival);
            t.Report("payScreenOutCold", player.OutCold ? 1 : 0);
            t.Report("payScreenLying01", rig.Lying01);
            t.Report("payScreenPipsShown", hud.PipsShown);
            t.Report("payScreenUpAfterS", awake ? Time.time - payShownAt : float.NaN);
            t.Report("awakeAtThePayScreen", bothKnockedOut && coldAtArrival && awake);
            Application.logMessageReceived -= onLog;
            t.Report("arrivedAfterS", sailedToArrival);
            t.Report("voyagePay", run.Payout.HasValue ? run.Payout.Value.Pay : -1);
            t.Report("armsAtPayout", arms.All.Count);
            t.Report("errorsLogged", errors);
            t.Report("voyageArrivesAndPays", end == VoyagePhase.Arrived && sailedToArrival >= 295f && sailedToArrival <= 305f && paid
                && arms.All.Count == 0 && errors == 0);
            // Health never ends the voyage: it arrives on time and pays what it paid with nobody hurt (stage 1).
            t.Report("stageOnePay", ArmVoyageStageOnePay);
            t.Report("healthNeverEndsTheVoyage", bothKnockedOut && end == VoyagePhase.Arrived && sailedToArrival >= 299f && sailedToArrival <= 302f
                && paid && run.Payout.Value.Pay == ArmVoyageStageOnePay);
            t.Report("outColdsOverTheVoyage", vitals.HostOutColds - outColds0);
            // The first knock-out's whole count: 9.5 to 10.6 s (null, so failing, if the knock-outs did not happen).
            t.Report("longestOutColdS", bothKnockedOut ? longestCold : float.NaN, 9.5f, 10.6f);
            // A measurement, judged by nothing: how often the Nibbler punched, and how often it was thrown (nobody punches in
            // this row, so every throw it took was the arm's slam or a sweep).
            t.Report("nibblerPunchesInVoyageTwo", punches - punches0);
            t.Report("nibblerAndArmShareTheVoyage", knocked - knocked0);
            yield return t.Shot("arm-voyage-payout");

            arms.Started -= onStarted;
            arms.Landed -= onLanded;
            sim.SiteChanged -= onSite;
            sim.PhaseChanged -= onPhase;
            vitals.OutColdChanged -= onCold;
            arms.Auto = false;
            arms.Seed = null;
            voyageDry = false;
            CrewVitals.Hurting = hurting;
            NibblerCrew.Biting = biting;
            t.Report("autoOffAtTheEnd", !arms.Auto);
            t.Report("armVoyageRowSeconds", Time.realtimeSinceStartup - rowStart);
        }

        static string PlanLine(ArmCrew arms)
        {
            var parts = new List<string>();
            foreach (var v in arms.Plan) parts.Add(v.AtSeconds.ToString("R", CultureInfo.InvariantCulture) + " s @ place " + v.Place + (v.Two ? " (two)" : ""));
            return parts.Count > 0 ? string.Join(", ", parts) : "empty";
        }
    }
}
