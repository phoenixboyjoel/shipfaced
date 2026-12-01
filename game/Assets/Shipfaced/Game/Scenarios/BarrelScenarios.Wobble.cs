using System;
using System.Collections;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // Hurt and the barrels, stage 2, task 6: the wobble seen and felt (WobbleView, CameraRig, PlayerController.Walk, Sailors), in the
    // dinghy scene, paired. Sea calm, under way, no Nibblers, bilge kept dry, slosh off in both windows, camera shake off for the run,
    // GameSettings.Wobble set per step; all put back, nothing saved. A level is reached with real swigs (BrlSwig: look at the barrel,
    // press E), four at barrel 0 and one at barrel 1 for level 5, after vitals.HostBeginVoyage() (which refills the barrels and clears
    // the wobble); the decay is left at 30 s, so each block of steps below starts with its own cast-off and its own five swigs and fits
    // in the 26 s the level holds 5. Every measurement over a stretch of time samples at the end of each frame, after CameraRig and
    // Sailors have drawn it. In order:
    //   S   GameSettings.StepWobble three times from full: reduced, off, full, each named by Copy.WobbleSetting (settingStepsThroughThree).
    //   L0  level 0: a 2 s walk from the stern (walkDriftsOffLine's level-0 half); 6 s with no hiccup (hiccupsCome's level-0 half); the
    //       joiner reads the host's sway over 3 s (othersStillSeeTheSway's level-0 half).
    //   L1  one swig: the largest roll over 3 s (viewRollsWithTheLevel's level-1 half).
    //   A   level 5: the roll over 3 s with comfort full and the camera's own roll on the frame of the peak (viewRollsWithTheLevel); with
    //       comfort reduced (reducedIsHalf); with comfort off, everything 0 and no hiccup (offLeavesMyViewAlone) while the joiner reads
    //       the host's sway and takes wobble-seen at a peak (othersStillSeeTheSway); the crosshair over 3 s with horizon lock 0, so the
    //       sea's own roll does not move it (crosshairStaysTrue: the look exactly still, the aim on the bung every frame, the eye
    //       within WobEyeRoundingM; the standing body rests a skin's width above the deck and the controller's press into it
    //       each frame can settle it a few float steps up or down, which crosses the eye's rounding now and then); 3 s with no
    //       input (standingStillDoesNotDrift); the walk
    //       (walkDriftsOffLine).
    //   B   level 5 for 12 s: two or three hiccups (hiccupsCome).
    //   D   level 5: five jumps, the first and the last 0.45 s after a hiccup began, two punches 0.75 s apart, a grab of a bung in front
    //       (keysAreNotDelayed).
    //   C   level 5 and out cold: the joiner sees no sway and the sailor lying (aSleeperDoesNotSway).
    sealed partial class FixScenarios
    {
        static void RegisterWobble(Func<FixScenarios> get)
        {
            AutoTest.Register("wobble", Scene, t => get().WobbleRow(t));
        }

        static readonly Vector3 WobStern = new(0f, 0.1f, -2.4f);          // the walk starts here, on the centre line
        static readonly Vector3 WobStand = new(0f, 0.1f, -1.5f);          // where the view is measured, facing the bow
        static readonly Vector3 WobBungAhead = new(0f, 0.09f, 0f);        // 1.5 m ahead of WobStand
        static readonly Vector3 WobHostSeen = new(0f, 0.1f, -0.8f);       // where the joiner watches the host from the front
        static readonly Vector3 WobJoinerWatch = new(0f, 0.1f, 1.3f);     // 2.1 m in front of WobHostSeen, clear of the barrels
        const float WobWalkInput = 0.5f;   // half the walking speed: 4 m in the 2 s, so the walk ends short of the bow and the barrels
        static readonly WaitForEndOfFrame WobEof = new WaitForEndOfFrame();
        const float WobEyeRoundingM = 1e-5f;   // the most the standing eye may move over the crosshair's 3 s (float rounding)

        WobbleView wobView;

        IEnumerator WobbleRow(AutoTest t)
        {
            var vitals = CrewVitals.Instance;
            wobView = player.Rig != null ? player.Rig.GetComponent<WobbleView>() : null;
            t.Report("hasWobbleView", vitals != null && wobView != null);
            if (vitals == null || wobView == null) yield break;
            float slosh = GameSettings.SloshExaggeration, horizon = GameSettings.HorizonLock01;   // put back afterwards, never saved
            bool shake = GameSettings.CameraShake, hurting = CrewVitals.Hurting;
            WobbleComfort comfort = GameSettings.Wobble;
            float coldSeconds = CrewVitals.OutColdSeconds;
            GameSettings.SloshExaggeration = 0f;
            GameSettings.CameraShake = false;
            GameSettings.Wobble = WobbleComfort.Full;
            brlAimOk = true;
            if (t.IsHost) yield return WobbleHost(t, vitals); else yield return WobbleJoiner(t, vitals);
            player.MoveInput = Vector3.zero;
            carry.UseHeld = false;
            CrewVitals.OutColdSeconds = coldSeconds;
            CrewVitals.Hurting = hurting;
            GameSettings.Wobble = comfort;
            GameSettings.CameraShake = shake;
            GameSettings.HorizonLock01 = horizon;
            GameSettings.SloshExaggeration = slosh;
        }

        // The camera's own roll this frame: its rotation against the same rotation with no roll at all.
        static float CameraRollDeg(CameraRig rig)
        {
            Quaternion unrolled = rig.HorizonRotation * Quaternion.Euler(rig.Pitch, rig.Yaw, 0f);
            return Mathf.DeltaAngle(0f, (Quaternion.Inverse(unrolled) * rig.transform.rotation).eulerAngles.z);
        }

        // The angle between two directions, in degrees, worked in double so that two equal directions read 0 and not acos's noise.
        static double AngleBetweenDeg(Vector3 a, Vector3 b)
        {
            double ax = a.x, ay = a.y, az = a.z, bx = b.x, by = b.y, bz = b.z;
            double cx = ay * bz - az * by, cy = az * bx - ax * bz, cz = ax * by - ay * bx;
            return Math.Atan2(Math.Sqrt(cx * cx + cy * cy + cz * cz), ax * bx + ay * by + az * bz) * (180.0 / Math.PI);
        }

        static bool SameExactly(Vector3 a, Vector3 b) => a.x == b.x && a.y == b.y && a.z == b.z;

        // Host: from a new cast-off, five swigs (four at barrel 0, one at barrel 1) for level 5.
        IEnumerator WobDrink(CrewVitals vitals)
        {
            vitals.HostBeginVoyage();
            yield return BrlStand(BrlMid);
            for (int i = 0; i < 4; i++) yield return BrlSwig(0);
            yield return BrlSwig(1);
            yield return AutoTest.Until(() => vitals.WobbleOf(NetSession.HostId) == 5, 1f);
        }

        // Host: stands at WobStand facing the bow and samples the view for `seconds`: the largest abs(WobbleRollDeg), the gap between
        // it and the camera's own roll on that frame, and the lowest level seen.
        IEnumerator WobRoll(CrewVitals vitals, float seconds, Action<float, float, int> done)
        {
            yield return BrlStand(WobStand);
            player.Yaw = 0f;
            player.Pitch = 10f;
            CameraRig rig = player.Rig;
            float peak = 0f, gap = float.NaN;
            int lowest = int.MaxValue;
            float end = Time.time + seconds;
            while (Time.time < end)
            {
                yield return WobEof;
                float r = Mathf.Abs(rig.WobbleRollDeg);
                if (r > peak || float.IsNaN(gap))
                {
                    peak = Mathf.Max(peak, r);
                    gap = Mathf.Abs(Mathf.DeltaAngle(CameraRollDeg(rig), rig.WobbleRollDeg));
                }
                lowest = Mathf.Min(lowest, vitals.WobbleOf(NetSession.HostId));
            }
            done(peak, gap, lowest);
        }

        // Host: MoveInput forward along the deck for 2 s from WobStern, facing the bow; the greatest sideways distance from the line.
        IEnumerator WobWalk(Action<float> done)
        {
            yield return BrlStand(WobStern);
            player.Yaw = 0f;
            player.Pitch = 10f;
            yield return null;
            float most = 0f;
            float end = Time.time + 2f;
            player.MoveInput = new Vector3(0f, 0f, WobWalkInput);
            while (Time.time < end)
            {
                yield return null;
                most = Mathf.Max(most, Mathf.Abs(player.transform.position.x - WobStern.x));
            }
            player.MoveInput = Vector3.zero;
            Debug.Log("FixScenarios: wobble: the walk ended at " + player.transform.position.ToString("F3"));
            done(most);
        }

        // ---- host ------------------------------------------------------------------------------

        IEnumerator WobbleHost(AutoTest t, CrewVitals vitals)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;
            const int host = NetSession.HostId;
            var sim = Sim;
            var crew = NibblerCrew.Instance;
            CameraRig rig = player.Rig;
            sim.HostSetSeaIntensity(0f);
            NibblerCrew.FastRest = false;
            sim.HostReset();
            if (crew != null) crew.HostSpawn(0);
            t.StartCoroutine(KeepDry());
            sim.HostCastOff();
            vitals.HostBeginVoyage();
            yield return BrlStand(WobStand);
            Signal(t, "ready");
            yield return WaitSignal(t, "j-ready", 30f);

            // ---- S: the setting's own step -----------------------------------------------------------
            WobbleComfort kept = GameSettings.Wobble;
            GameSettings.Wobble = WobbleComfort.Full;
            GameSettings.StepWobble();
            WobbleComfort c1 = GameSettings.Wobble;
            string w1 = Copy.WobbleSetting(c1);
            GameSettings.StepWobble();
            WobbleComfort c2 = GameSettings.Wobble;
            string w2 = Copy.WobbleSetting(c2);
            GameSettings.StepWobble();
            WobbleComfort c3 = GameSettings.Wobble;
            string w3 = Copy.WobbleSetting(c3);
            GameSettings.Wobble = kept;
            Debug.Log("FixScenarios: wobble: the setting reads \"" + w1 + "\", \"" + w2 + "\", \"" + w3 + "\"");
            t.Report("settingStepsThroughThree", c1 == WobbleComfort.Reduced && c2 == WobbleComfort.Off && c3 == WobbleComfort.Full
                && w1.Contains("reduced") && w2.Contains("off") && w3.Contains("full"));

            // ---- L0: level 0 -------------------------------------------------------------------------
            float walk0 = float.NaN;
            yield return WobWalk(m => walk0 = m);
            yield return BrlStand(WobHostSeen);
            player.Yaw = 0f;
            Signal(t, "l0");
            int hic0 = wobView.Hiccups;
            bool level0 = vitals.WobbleOf(host) == 0;
            yield return AutoTest.UntilGameTime(() => false, 6f);
            int hiccups0 = wobView.Hiccups - hic0;
            level0 &= vitals.WobbleOf(host) == 0;
            yield return WaitSignal(t, "j-l0", 20f);

            // ---- L1: one swig ------------------------------------------------------------------------
            vitals.HostBeginVoyage();
            yield return BrlStand(BrlMid);
            yield return BrlSwig(0);
            float roll1 = float.NaN, gap1 = float.NaN;
            int low1 = 0;
            yield return WobRoll(vitals, 3f, (p, g, l) => { roll1 = p; gap1 = g; low1 = l; });
            t.Report("rollAtLevel1Deg", roll1);
            t.Report("levelForRoll1", low1);

            // ---- A: level 5 ------------------------------------------------------------------------
            yield return WobDrink(vitals);
            t.Report("levelAfterFiveSwigsA", vitals.WobbleOf(host));
            float roll5 = float.NaN, gap5 = float.NaN;
            int low5 = 0;
            yield return WobRoll(vitals, 3f, (p, g, l) => { roll5 = p; gap5 = g; low5 = l; });
            t.Report("rollAtLevel5Deg", roll5);
            t.Report("cameraRollGapAtPeakDeg", gap5);
            t.Report("viewRollsWithTheLevel", low5 == 5 && roll5 >= 4.5f && roll5 <= 5.5f && gap5 <= 0.2f && low1 == 1 && roll1 >= 0.8f && roll1 <= 1.2f);

            GameSettings.Wobble = WobbleComfort.Reduced;
            float rollR = float.NaN;
            int lowR = 0;
            yield return WobRoll(vitals, 3f, (p, g, l) => { rollR = p; lowR = l; });
            GameSettings.Wobble = WobbleComfort.Full;
            t.Report("rollReducedDeg", rollR);
            t.Report("reducedIsHalf", lowR == 5 && rollR >= 2.2f && rollR <= 2.8f);

            // Comfort off, where the joiner can see the host from the front.
            GameSettings.Wobble = WobbleComfort.Off;
            yield return BrlStand(WobHostSeen);
            player.Yaw = 0f;
            player.Pitch = 10f;
            Signal(t, "sway-off");
            float offMost = 0f;
            int hicOff = wobView.Hiccups, lowOff = int.MaxValue;
            float endOff = Time.time + 3f;
            while (Time.time < endOff)
            {
                yield return WobEof;
                offMost = Mathf.Max(offMost, Mathf.Max(Mathf.Abs(rig.WobbleRollDeg), Mathf.Max(Mathf.Abs(rig.WobbleLiftM), Mathf.Abs(player.DriftFraction))));
                lowOff = Mathf.Min(lowOff, vitals.WobbleOf(host));
            }
            int hiccupsOff = wobView.Hiccups - hicOff;
            t.Report("offLargestValue", offMost);
            t.Report("offHiccups", hiccupsOff);
            t.Report("offLeavesMyViewAlone", lowOff == 5 && offMost == 0f && hiccupsOff == 0);
            yield return WaitSignal(t, "j-sway", 20f);
            GameSettings.Wobble = WobbleComfort.Full;

            // The crosshair, with horizon lock 0 so the calm sea's own small roll does not turn LookDirection.
            float horizon0 = GameSettings.HorizonLock01;
            GameSettings.HorizonLock01 = 0f;
            NetProp bung = Tool(ToolKind.Bung, 0);
            PutDown(bung, WobBungAhead);
            yield return BrlStand(WobStand);
            player.LookAt(bung.Body.position);
            yield return null;
            yield return null;
            Vector3 look0 = player.LookDirection, eye0 = player.Eye;
            bool still = true, aimed = true;
            double worstDeg = 0.0, lookMovedDeg = 0.0;
            float crossRoll = 0f, eyeMoved = 0f, camOffEye = 0f;
            int lowX = int.MaxValue, framesX = 0, missed = 0;
            float endX = Time.time + 3f;
            while (Time.time < endX)
            {
                yield return WobEof;
                framesX++;
                still &= SameExactly(player.LookDirection, look0);
                lookMovedDeg = Math.Max(lookMovedDeg, AngleBetweenDeg(player.LookDirection, look0));
                eyeMoved = Mathf.Max(eyeMoved, Vector3.Distance(player.Eye, eye0));
                camOffEye = Mathf.Max(camOffEye, Vector3.Distance(rig.transform.position, player.Eye));   // the drawn view against the aim
                worstDeg = Math.Max(worstDeg, AngleBetweenDeg(rig.transform.forward, player.LookDirection));
                bool hit = Fists.Local.Aim(out PunchTarget kind, out int id, out _);
                bool onBung = hit && kind == PunchTarget.Prop && id == bung.Id;
                aimed &= onBung;
                if (!onBung) missed++;
                crossRoll = Mathf.Max(crossRoll, Mathf.Abs(rig.WobbleRollDeg));
                lowX = Mathf.Min(lowX, vitals.WobbleOf(host));
            }
            GameSettings.HorizonLock01 = horizon0;
            t.Report("crosshairWorstDeg", (float)worstDeg);
            t.Report("crosshairFrames", framesX);
            still &= eyeMoved <= WobEyeRoundingM;
            t.Report("crosshairLookStillAndEyeWithinRounding", still);
            t.Report("crosshairLookMovedDeg", (float)lookMovedDeg);
            t.Report("crosshairEyeMovedM", eyeMoved);
            t.Report("crosshairFramesNotOnBung", missed);
            t.Report("crosshairRollSeenDeg", crossRoll);
            t.Report("crosshairCameraOffEyeM", camOffEye, 0f, 0.08f);   // a measurement: the bob and the hiccup lift the camera, not the eye
            t.Report("crosshairStaysTrue", lowX == 5 && still && worstDeg < 0.05 && aimed && crossRoll > 4f);
            PutDown(bung, bung.SpawnPos, bung.SpawnRot);

            // Standing still.
            yield return BrlStand(WobStand);
            Vector3 p0 = player.transform.position;
            float drifted = 0f;
            int lowS = int.MaxValue;
            float endS = Time.time + 3f;
            while (Time.time < endS)
            {
                yield return null;
                drifted = Mathf.Max(drifted, Vector3.Distance(player.transform.position, p0));
                lowS = Mathf.Min(lowS, vitals.WobbleOf(host));
            }
            t.Report("standingMovedM", drifted);
            t.Report("standingStillDoesNotDrift", lowS == 5 && drifted < 0.03f);

            // The walk.
            float walk5 = float.NaN;
            yield return WobWalk(m => walk5 = m);
            int lowW = vitals.WobbleOf(host);
            t.Report("walkSidewaysAtLevel5M", walk5);
            t.Report("walkSidewaysAtLevel0M", walk0);
            t.Report("walkDriftsOffLine", lowW == 5 && walk5 >= 0.1f && walk5 <= 1.0f && walk0 < 0.05f);

            // ---- B: hiccups ----------------------------------------------------------------------
            yield return WobDrink(vitals);
            yield return BrlStand(WobStand);
            int hic5 = wobView.Hiccups;
            yield return AutoTest.UntilGameTime(() => false, 12f);
            int hiccups5 = wobView.Hiccups - hic5;
            bool held5 = vitals.WobbleOf(host) == 5;
            t.Report("hiccupsIn12sAtLevel5", hiccups5);
            t.Report("hiccupsIn6sAtLevel0", hiccups0);
            t.Report("hiccupsCome", held5 && level0 && hiccups5 >= 2 && hiccups5 <= 3 && hiccups0 == 0);

            // ---- D: keys -------------------------------------------------------------------------
            yield return WobDrink(vitals);
            yield return BrlStand(WobStand);
            player.Yaw = 0f;
            player.Pitch = -20f;
            bool jumps = true;
            float firstTry = float.NaN, lastTry = float.NaN, leastRise = float.PositiveInfinity;
            for (int i = 0; i < 5; i++)
            {
                if (i == 0 || i == 4)
                {
                    int h = wobView.Hiccups;
                    yield return AutoTest.UntilGameTime(() => wobView.Hiccups > h, 6f);
                    yield return AutoTest.UntilGameTime(() => false, 0.45f);
                }
                else yield return AutoTest.UntilGameTime(() => false, 0.7f);
                float y0 = player.transform.position.y, rise = 0f, start = Time.time;
                if (i == 0) firstTry = start;
                lastTry = start;
                player.Jump();
                while (Time.time - start <= 0.4f)
                {
                    yield return null;
                    rise = Mathf.Max(rise, player.transform.position.y - y0);
                }
                Debug.Log("FixScenarios: wobble: jump " + i + " rose " + rise.ToString("F3") + " m");
                leastRise = Mathf.Min(leastRise, rise);
                jumps &= rise > 0.2f;
            }
            yield return AutoTest.UntilGameTime(() => false, 1f);
            bool punch1 = Fists.Local.TryPunch();
            yield return AutoTest.UntilGameTime(() => false, 0.75f);
            bool punch2 = Fists.Local.TryPunch();
            NetProp bungD = Tool(ToolKind.Bung, 0);
            yield return BrlStand(WobStand);
            PutDown(bungD, new Vector3(WobStand.x, 0.09f, WobStand.z + 1.0f));
            yield return AutoTest.UntilGameTime(() => false, 0.2f);
            player.LookAt(bungD.Body.position);
            yield return null;
            carry.TryGrab();
            yield return AutoTest.Until(() => carry.Held == bungD && bungD.Holder == host, 2f);
            bool grabbed = carry.Held == bungD && bungD.Holder == host;
            int lowD = vitals.WobbleOf(host);
            if (carry.Held != null)
            {
                carry.Drop();
                yield return AutoTest.UntilGameTime(() => false, 0.4f);
            }
            PutDown(bungD, bungD.SpawnPos, bungD.SpawnRot);
            t.Report("jumpLeastRiseM", leastRise);
            t.Report("punchFirst", punch1);
            t.Report("punchAfterGap", punch2);
            t.Report("grabbedBungInFront", grabbed);
            t.Report("jumpTriesSpreadS", lastTry - firstTry);
            t.Report("keysAreNotDelayed", lowD == 5 && jumps && punch1 && punch2 && grabbed);

            // ---- C: out cold at level 5 ------------------------------------------------------------
            yield return WobDrink(vitals);
            yield return BrlStand(WobHostSeen);
            player.Yaw = 0f;
            CrewVitals.Hurting = true;
            CrewVitals.OutColdSeconds = 6f;
            bool cold = vitals.HostHurt(host, 5);
            t.Report("levelWhenOutCold", vitals.WobbleOf(host));
            t.Report("hostWentOutCold", cold);
            Signal(t, "sleep");
            yield return WaitSignal(t, "j-sleep", 20f);
            yield return AutoTest.UntilGameTime(() => !vitals.IsOutCold(host), 10f);
            CrewVitals.Hurting = false;

            t.Report("hostAimedEverySwig", brlAimOk);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            Signal(t, "host-done");
            yield return WaitSignal(t, "joiner-done", 20f);
            yield return WaitForPlayerToLeave(joiner, 10f);
        }

        // ---- joiner ----------------------------------------------------------------------------

        // Joiner: looks at the host's sailor and samples SwayDegOf(host) for `seconds`; the largest abs value.
        IEnumerator WobSway(int host, float seconds, Action<float> done)
        {
            Transform av = players.AvatarOf(host);
            if (av != null) player.LookAt(av.position);
            float most = 0f;
            float end = Time.time + seconds;
            while (Time.time < end)
            {
                yield return WobEof;
                most = Mathf.Max(most, Mathf.Abs(Sailors.Instance.SwayDegOf(host)));
            }
            done(most);
        }

        IEnumerator WobbleJoiner(AutoTest t, CrewVitals vitals)
        {
            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) yield break;
            const int host = NetSession.HostId;
            var sailors = Sailors.Instance;
            yield return WaitSignal(t, "ready", 60f);
            yield return RevSettle(WobJoinerWatch);
            Signal(t, "j-ready");

            // ---- L0: no sway at level 0 -------------------------------------------------------------
            yield return WaitSignal(t, "l0", 60f);
            yield return AutoTest.UntilGameTime(() => false, 0.4f);
            float sway0 = float.NaN;
            bool level0 = vitals.WobbleOf(host) == 0;
            yield return WobSway(host, 3f, m => sway0 = m);
            Signal(t, "j-l0");

            // ---- A: the host at 5 with its own comfort off ------------------------------------------
            yield return WaitSignal(t, "sway-off", 90f);
            yield return AutoTest.Until(() => vitals.WobbleOf(host) == 5, 1f);
            yield return AutoTest.UntilGameTime(() => false, 0.4f);
            bool level5 = vitals.WobbleOf(host) == 5;
            float sway5 = float.NaN;
            yield return WobSway(host, 3f, m => sway5 = m);
            yield return AutoTest.UntilGameTime(() => Mathf.Abs(sailors.SwayDegOf(host)) >= 9.5f, 3f);
            float atShot = sailors.SwayDegOf(host);
            yield return t.Shot("wobble-seen");
            Signal(t, "j-sway");
            t.Report("swayAtLevel0Deg", sway0);
            t.Report("swayAtLevel5Deg", sway5);
            t.Report("swayAtShotDeg", atShot);
            t.Report("othersStillSeeTheSway", level0 && level5 && sway5 >= 8f && sway5 <= 12f && sway0 == 0f);

            // ---- C: the host out cold at 5 -----------------------------------------------------------
            yield return WaitSignal(t, "sleep", 90f);
            yield return AutoTest.Until(() => vitals.IsOutCold(host) && sailors.LyingOf(host), 3f);
            yield return AutoTest.UntilGameTime(() => false, 0.5f);
            bool coldAt5 = vitals.IsOutCold(host) && vitals.WobbleOf(host) == 5;
            Transform av = players.AvatarOf(host);
            if (av != null) player.LookAt(av.position);
            float swayCold = 0f, tiltLow = float.PositiveInfinity, tiltHigh = float.NegativeInfinity;
            float endC = Time.time + 1f;
            while (Time.time < endC)
            {
                yield return WobEof;
                swayCold = Mathf.Max(swayCold, Mathf.Abs(sailors.SwayDegOf(host)));
                float tilt = sailors.TiltFromUprightDeg(host);
                tiltLow = Mathf.Min(tiltLow, tilt);
                tiltHigh = Mathf.Max(tiltHigh, tilt);
            }
            yield return t.Shot("wobble-sleeper");
            Signal(t, "j-sleep");
            t.Report("sleeperSwayDeg", swayCold);
            t.Report("sleeperTiltLowDeg", tiltLow);
            t.Report("sleeperTiltHighDeg", tiltHigh);
            t.Report("aSleeperDoesNotSway", coldAt5 && swayCold == 0f && tiltLow >= 60f && tiltHigh <= 120f);

            yield return WaitSignal(t, "host-done", 60f);
            t.Report("roundTripMs", session.RoundTripSeconds * 1000f);
            Signal(t, "joiner-done");
            yield return LeaveSession();
        }
    }
}
