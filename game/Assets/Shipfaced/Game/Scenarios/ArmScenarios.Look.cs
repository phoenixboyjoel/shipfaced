using System;
using System.Collections;
using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // arm-look (one window hosting a session of one, dinghy scene; run with art and with -greybox; registered from RegisterArm in
    // ArmScenarios.cs): what the arm looks and sounds like (ArmView, the six arm clips and the Oof in CodeSounds, all built
    // before the row starts, CameraRig.Shake). Sea intensity 0, under way, the bilge kept dry, no Nibblers. Arm times are
    // seconds since the visit's warning began (ArmCrew.TimeOf).
    //   Visit A, place 1, ArmRules.PointsFor(1) points, left alone, the shake setting on: readings at 1.5 s (the patch), 3.5 s
    //            (reared), 6 s (the grip), 8.7 s (the sweep's tell), 12.8 s (the squeeze's tell), 29.4 to 30.5 s (leaving) and
    //            31.5 s (gone); the slam's shake and the crosshair through it; every sound it plays (the sweep's whip and swish
    //            among them); the frame time over its grip.
    //   Visit B, place 2, the same points, the shake setting off through the slam (put back after, never saved), punched off
    //            every 0.7 s from 4 s (the third punch from the picture spot, sent straight to ArmCrew so no fist is drawn).
    //   Two arms, places 1 and ArmRules.Opposite(1), the second started 0.25 s after the first so its slam lands inside the
    //            first's shake: drawn apart; the first beaten off takes only its own objects; the second removed by the host
    //            (HostRemoveAll, as on arrival) leaves nothing within two frames and plays no squeal.
    // Pictures (both looks, from a standing player 2.5 m along the deck from the arm): arm-warning, arm-up, arm-grip,
    // arm-sweep-tell, arm-squeeze, arm-flinch, arm-leaving.
    sealed partial class FixScenarios
    {
        static readonly Vector3 LookStandA = new(-1.1f, 0.1f, 1.3f);     // 2.5 m along from place 1 (z -1.2), out of its reach
        static readonly Vector3 LookStandB = new(1.1f, 0.1f, -1.0f);     // 2.5 m along from place 2 (z 1.5), out of its reach
        static readonly Vector3 LookPunchB = new(0.4f, 0.1f, 0f);        // in place 2's sweep (1.86 m from its rail point), off its strip
        static readonly Vector3 LookSafeB = new(-0.4f, 0.1f, 0f);        // out of place 2's sweep (2.42 m)
        static readonly Vector3 LookStandTwo = new(0.6f, 0.1f, -2.4f);   // out of both strips and both sweeps
        // The tools off the port quarter (place 1's strip) and the third cargo crate off place 2's strip and the far-rail stand.
        static readonly Vector3?[] LookLayout =
        {
            null, null, new Vector3(-0.1f, 0.3f, -2.1f),   // clear of the far-rail stand (1.2, -1.2) and the two-arm stand
            new Vector3(-1.15f, 0.07f, 2.6f), new Vector3(-1.15f, 0.07f, 2.3f), new Vector3(-1.15f, 0.12f, 2.0f),
            new Vector3(-0.3f, 0.09f, 2.75f), new Vector3(0f, 0.09f, 2.75f), new Vector3(0.0f, 0.09f, -1.0f),
        };

        struct LookSound { public int Clip; public int Arm; public float ArmT; public float GameT; }

        readonly List<LookSound> lookSounds = new List<LookSound>();
        ArmCrew.Arm lookArm;
        bool lookMonitoring, lookTiming, lookShooting;
        double lookFrameSum;
        int lookFrames;

        static Vector3 LookIn(int place) => ArmRules.Starboard(place) ? Vector3.left : Vector3.right;
        static float LookInboard(int place, Vector3 p) => ArmRules.Starboard(place) ? Dinghy.HalfBeam - p.x : p.x + Dinghy.HalfBeam;
        static Vector3 LookPatchAt(int place) => ArmRules.RailPoint(place) - LookIn(place) * 0.9f;
        static Vector3 LookArmMiddle(int place) { Vector3 r = ArmRules.RailPoint(place) + LookIn(place) * 0.55f; r.y = 0.45f; return r; }

        static Vector3 TipEnd(Transform seg) => seg.position + seg.up * (seg.lossyScale.y - seg.lossyScale.x * 0.5f);

        static float DeckMeanY(ArmView v, int id)
        {
            float y = 0f;
            for (int i = 2; i < ArmView.Segments; i++) { Transform s = v.SegmentOf(id, i); if (s == null) return float.NaN; y += s.position.y; }
            return y / (ArmView.Segments - 2);
        }

        // The angle between two directions in degrees, from the cross product (exact for tiny angles, where acos is not).
        static float TinyAngle(Vector3 a, Vector3 b)
        {
            double ax = a.x, ay = a.y, az = a.z, bx = b.x, by = b.y, bz = b.z;
            double cx = ay * bz - az * by, cy = az * bx - ax * bz, cz = ax * by - ay * bx;
            return (float)(Math.Atan2(Math.Sqrt(cx * cx + cy * cy + cz * cz), ax * bx + ay * by + az * bz) * 180.0 / Math.PI);
        }

        // The share of a clip's energy that survives a fourth-order Butterworth high-pass (two second-order sections) at hz.
        static float HighShare(AudioClip clip, float hz)
        {
            if (clip == null) return float.NaN;
            var data = new float[clip.samples * clip.channels];
            clip.GetData(data, 0);
            double w = 2.0 * Math.PI * hz / clip.frequency, alpha = Math.Sin(w) / (2.0 * Math.Sqrt(0.5)), c = Math.Cos(w), a0 = 1.0 + alpha;
            double b0 = (1.0 + c) / 2.0 / a0, b1 = -(1.0 + c) / a0, b2 = b0, a1 = -2.0 * c / a0, a2 = (1.0 - alpha) / a0;
            double all = 0, high = 0, x1 = 0, x2 = 0, y1 = 0, y2 = 0, z1 = 0, z2 = 0, w1 = 0, w2 = 0;
            foreach (float v in data)
            {
                double y = b0 * v + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = v; y2 = y1; y1 = y;
                double z = b0 * y + b1 * z1 + b2 * z2 - a1 * w1 - a2 * w2;
                z2 = z1; z1 = y; w2 = w1; w1 = z;
                all += (double)v * v;
                high += z * z;
            }
            return all > 0 ? (float)(high / all) : float.NaN;
        }

        // Where a player stands at the far rail, opposite place p (at the place's z), and the eye there.
        static Vector3 LookFarStand(int place) => new Vector3(ArmRules.Starboard(place) ? -1.2f : 1.2f, 0.1f, ArmRules.RailPoint(place).z);

        // How many spray drops of arm `id` are more than 0.6 m above the water, over the patch, with the straight line from the
        // far-rail eye to them passing above the near gunwale's top (both its inner and its outer edge); the best margin (m).
        // Worked out from positions alone: no raycast, so the hull's colliders cannot decide it.
        int SprayInSight(ArmView view, int id, int place, out float bestMargin)
        {
            var sim = Sim;
            Vector3 eye = LookFarStand(place) + Vector3.up * CameraRig.EyeHeight;
            Vector3 centre = LookPatchAt(place);
            float outer = ArmRules.RailPoint(place).x, inner = outer + (ArmRules.Starboard(place) ? -Dinghy.WallThickness : Dinghy.WallThickness);
            int seen = 0;
            bestMargin = float.NegativeInfinity;
            for (int j = 0; j < ArmView.SprayDrops; j++)
            {
                Transform s = view.SprayOf(id, j);
                if (s == null || !s.gameObject.activeInHierarchy) continue;
                Vector3 p = s.position;
                if (p.y - sim.Pose.WaterHeightAt(p.x, p.z) <= 0.6f || PunchRules.FlatDistance(p, centre) > 0.9f) continue;
                float margin = float.PositiveInfinity;
                foreach (float edge in new[] { inner, outer })
                {
                    float k = (eye.x - edge) / (eye.x - p.x);   // how far along the line the rail is
                    margin = Mathf.Min(margin, eye.y + (p.y - eye.y) * k - Dinghy.Gunwale);
                }
                bestMargin = Mathf.Max(bestMargin, margin);
                if (margin > 0f) seen++;
            }
            return seen;
        }

        static bool AnySprayShown(ArmView view, int id)
        {
            for (int j = 0; j < ArmView.SprayDrops; j++) { Transform s = view.SprayOf(id, j); if (s != null && s.gameObject.activeInHierarchy) return true; }
            return false;
        }

        IEnumerator UntilArmT(ArmCrew arms, ArmCrew.Arm a, float at)
        {
            yield return AutoTest.UntilGameTime(() => arms.TimeOf(a) >= at, Mathf.Max(0.5f, at - arms.TimeOf(a) + 2f));
            yield return new WaitForEndOfFrame();
        }

        IEnumerator LookShot(AutoTest t, string name)
        {
            lookShooting = true;
            yield return t.Shot(name);
            yield return null;
            lookShooting = false;
        }

        // While timing, frames are not held to the display's rate (vsync off, no target rate), so the mean shows what a frame
        // costs rather than the refresh interval; both are put back after.
        int lookVSyncWas, lookRateWas;

        void StartTiming()
        {
            lookFrameSum = 0;
            lookFrames = 0;
            lookVSyncWas = QualitySettings.vSyncCount;
            lookRateWas = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            lookTiming = true;
        }

        float StopTiming()
        {
            lookTiming = false;
            QualitySettings.vSyncCount = lookVSyncWas;
            Application.targetFrameRate = lookRateWas;
            return lookFrames > 0 ? (float)(lookFrameSum / lookFrames) : float.NaN;
        }

        // Every play of the six arm clips (0 groan, 1 slam, 2 creak, 3 squeal, 4 whip, 5 swish), with the watched arm's time; and
        // the frame time while timing (not over pictures).
        IEnumerator LookMonitor(ArmCrew arms)
        {
            var eof = new WaitForEndOfFrame();
            AudioClip[] clips = { CodeSounds.ArmGroan, CodeSounds.ArmSlam, CodeSounds.ArmCreak, CodeSounds.ArmSqueal, CodeSounds.ArmWhip, CodeSounds.ArmSwish };
            var last = new int[clips.Length];
            for (int i = 0; i < clips.Length; i++) last[i] = CodeSounds.Played(clips[i]);
            while (lookMonitoring)
            {
                yield return eof;
                for (int i = 0; i < clips.Length; i++)
                {
                    int n = CodeSounds.Played(clips[i]);
                    for (int k = last[i]; k < n; k++)
                        lookSounds.Add(new LookSound { Clip = i, Arm = lookArm != null ? lookArm.Id : -1, ArmT = lookArm != null ? arms.TimeOf(lookArm) : float.NaN, GameT = Time.time });
                    last[i] = n;
                }
                if (lookTiming && !lookShooting) { lookFrameSum += Time.unscaledDeltaTime * 1000.0; lookFrames++; }
            }
        }

        int SoundsFor(int clip, int arm)
        {
            int n = 0;
            foreach (var s in lookSounds) if (s.Clip == clip && s.Arm == arm) n++;
            return n;
        }

        // Every segment of arm `id` shown (or, with shown false, hidden); false if it is not drawn.
        static bool SegmentsShown(ArmView v, int id, bool shown)
        {
            for (int i = 0; i < ArmView.Segments; i++)
            {
                Transform s = v.SegmentOf(id, i);
                if (s == null || s.gameObject.activeInHierarchy != shown) return false;
            }
            return true;
        }

        IEnumerator ArmLook(AutoTest t)
        {
            int buildsAtStart = CodeSounds.Builds;   // before this row touches any clip: Boot's Warm has built them all
            bool hosted = session.HostLan();
            yield return AutoTest.Until(() => session.InSession, 5f);
            t.Report("hosting", hosted && session.InSession && session.IsHost);
            if (!session.InSession) yield break;
            var arms = ArmCrew.Instance;
            var view = ArmView.Instance;
            var fists = Fists.Local;
            var rig = player.Rig;
            t.Report("hasArmView", arms != null && view != null && fists != null && rig != null);
            if (arms == null || view == null || fists == null || rig == null) yield break;
            var sim = Sim;
            sim.HostSetSeaIntensity(0f);
            sim.HostReset();
            yield return null;
            if (NibblerCrew.Instance != null) NibblerCrew.Instance.HostSpawn(0);
            t.StartCoroutine(KeepDry());
            sim.HostCastOff();
            bool art = !ArtLibrary.Greybox;
            t.Report("artOn", art ? 1f : 0f);
            bool shakeWas = GameSettings.CameraShake;
            GameSettings.CameraShake = true;
            lastOwnPunch = float.NegativeInfinity;
            yield return new WaitForSeconds(0.5f);
            Lay(LookLayout);
            yield return UntilLooseStill(2f);

            // ---- the clips ----
            float groanPeak = CodeSounds.Peak(CodeSounds.ArmGroan), slamPeak = CodeSounds.Peak(CodeSounds.ArmSlam);
            float creakPeak = CodeSounds.Peak(CodeSounds.ArmCreak), squealPeak = CodeSounds.Peak(CodeSounds.ArmSqueal);
            float groanS = CodeSounds.ArmGroan != null ? CodeSounds.ArmGroan.length : float.NaN;
            float creakS = CodeSounds.ArmCreak != null ? CodeSounds.ArmCreak.length : float.NaN;
            float slamS = CodeSounds.ArmSlam != null ? CodeSounds.ArmSlam.length : float.NaN;
            float squealS = CodeSounds.ArmSqueal != null ? CodeSounds.ArmSqueal.length : float.NaN;
            t.Report("groanPeak", groanPeak);
            t.Report("slamPeak", slamPeak);
            t.Report("creakPeak", creakPeak);
            t.Report("squealPeak", squealPeak);
            t.Report("groanSeconds", groanS);
            t.Report("creakSeconds", creakS);
            t.Report("slamSeconds", slamS);
            t.Report("squealSeconds", squealS);
            float groanHigh = HighShare(CodeSounds.ArmGroan, 150f);
            t.Report("groanAbove150HzShare", groanHigh);
            float whipPeak = CodeSounds.Peak(CodeSounds.ArmWhip), swishPeak = CodeSounds.Peak(CodeSounds.ArmSwish), oofPeak = CodeSounds.Peak(CodeSounds.Oof);
            float whipS = CodeSounds.ArmWhip != null ? CodeSounds.ArmWhip.length : float.NaN;
            float swishS = CodeSounds.ArmSwish != null ? CodeSounds.ArmSwish.length : float.NaN;
            float oofS = CodeSounds.Oof != null ? CodeSounds.Oof.length : float.NaN;
            float whipHigh = HighShare(CodeSounds.ArmWhip, 150f);
            t.Report("whipPeak", whipPeak);
            t.Report("swishPeak", swishPeak);
            t.Report("oofPeak", oofPeak);
            t.Report("whipSeconds", whipS);
            t.Report("swishSeconds", swishS);
            t.Report("oofSeconds", oofS);
            t.Report("whipAbove150HzShare", whipHigh);
            t.Report("armClipsAreAudible", In(groanPeak, 0.2f, 1f) && In(slamPeak, 0.2f, 1f) && In(creakPeak, 0.2f, 1f) && In(squealPeak, 0.2f, 1f)
                && In(groanS, 2.5f, 3.5f) && In(creakS, 1.0f, 1.4f) && groanHigh >= 0.1f
                && In(whipPeak, 0.2f, 1f) && In(swishPeak, 0.2f, 1f) && In(oofPeak, 0.2f, 1f)
                && In(whipS, 0.8f, 1.2f) && In(swishS, 0.2f, 0.4f) && In(oofS, 0.1f, 0.3f) && whipHigh >= 0.1f);

            var landings = new List<(int id, ArmEventKind kind, float gameT)>();
            Action<ArmCrew.Arm, ArmEventKind> onLanded = (a, k) => landings.Add((a.Id, k, Time.time));
            arms.Landed += onLanded;
            lookSounds.Clear();
            lookMonitoring = true;
            t.StartCoroutine(LookMonitor(arms));
            bool noCollider = true;

            // ---- the frame time before the arm ----
            player.MoveInput = Vector3.zero;
            player.TeleportToDeck(LookStandA);
            player.LookAt(LookArmMiddle(1));
            yield return null;
            StartTiming();
            yield return AutoTest.UntilGameTime(() => false, 5f);
            float msBefore = StopTiming();

            // ---- visit A ----
            int buildsBeforeA = CodeSounds.Builds;
            var a1 = arms.HostStartVisit(1, ArmRules.PointsFor(1));
            lookArm = a1;
            t.Report("visitAStarted", a1 != null);
            if (a1 == null) { lookMonitoring = false; arms.Landed -= onLanded; GameSettings.CameraShake = shakeWas; yield break; }
            int idA = a1.Id;
            yield return new WaitForEndOfFrame();
            noCollider &= !view.AnyCollider();

            // The spray, seen from the far rail over the near gunwale, at three moments of the warning.
            var sprayAt = new[] { 0.75f, 1.5f, 2.25f };
            var sprayCounts = new int[sprayAt.Length];
            var sprayMargins = new float[sprayAt.Length];
            yield return UntilArmT(arms, a1, sprayAt[0]);
            sprayCounts[0] = SprayInSight(view, idA, 1, out sprayMargins[0]);

            yield return UntilArmT(arms, a1, sprayAt[1]);
            sprayCounts[1] = SprayInSight(view, idA, 1, out sprayMargins[1]);
            Transform patch = view.PatchOf(idA);
            Vector3 pp = patch != null ? patch.position : Vector3.positiveInfinity;
            float patchFlat = patch != null ? PunchRules.FlatDistance(pp, LookPatchAt(1)) : float.NaN;
            float patchWater = patch != null ? Mathf.Abs(pp.y - sim.Pose.WaterHeightAt(pp.x, pp.z)) : float.NaN;
            bool segsHidden = SegmentsShown(view, idA, false);
            t.Report("patchFromItsSpotM", patchFlat);
            t.Report("patchFromTheWaterM", patchWater);
            t.Report("warningPatchOnTheWater", patch != null && patch.gameObject.activeInHierarchy && !Dinghy.InFootprint(pp)
                && patchFlat <= 0.3f && patchWater <= 0.1f && segsHidden);
            noCollider &= !view.AnyCollider();
            player.LookAt(LookPatchAt(1) + Vector3.up * 0.3f);
            yield return LookShot(t, "arm-warning");
            // From the far rail, opposite the place, at standing eye height, mid-warning.
            player.TeleportToDeck(LookFarStand(1));
            player.LookAt(LookPatchAt(1) + Vector3.up * 0.5f);
            yield return AutoTest.UntilGameTime(() => arms.TimeOf(a1) >= 1.9f, 1f);
            yield return LookShot(t, "arm-warning-far");
            player.TeleportToDeck(LookStandA);

            yield return UntilArmT(arms, a1, sprayAt[2]);
            sprayCounts[2] = SprayInSight(view, idA, 1, out sprayMargins[2]);
            bool sprayAll = true;
            for (int i = 0; i < sprayAt.Length; i++)
            {
                string at = sprayAt[i].ToString("0.##", System.Globalization.CultureInfo.InvariantCulture).Replace('.', 'p');
                t.Report("sprayInSightAt" + at, sprayCounts[i]);
                t.Report("sprayBestMarginOverRailAt" + at + "M", sprayMargins[i]);
                sprayAll &= sprayCounts[i] >= 1;
            }

            yield return UntilArmT(arms, a1, 3.5f);
            Transform tip = view.SegmentOf(idA, 7);
            float tipUp = tip != null ? TipEnd(tip).y - Dinghy.Gunwale : float.NaN;
            t.Report("tipAboveGunwaleAt3p5M", tipUp);
            t.Report("rearsOverTheRail", tipUp > 0.8f && SegmentsShown(view, idA, true));
            noCollider &= !view.AnyCollider();
            player.LookAt(LookPatchAt(1) + new Vector3(0.3f, 1.3f, 0f));
            yield return LookShot(t, "arm-up");

            // ---- the slam: its sound and its shake, the crosshair through it ----
            float slamGame = float.NaN, rollPeak = 0f, rollAt1 = float.NaN, crossMax = 0f, liftMax = 0f;
            bool timing = false;
            var eof = new WaitForEndOfFrame();
            float watchEnd = float.PositiveInfinity;
            while (Time.time < watchEnd && arms.TimeOf(a1) < 7f)
            {
                yield return eof;
                if (!timing && arms.TimeOf(a1) >= ArmTimeline.SlamAt) { StartTiming(); timing = true; }
                if (float.IsNaN(slamGame)) { int li = landings.FindIndex(l => l.id == idA && l.kind == ArmEventKind.Slam); if (li >= 0) { slamGame = landings[li].gameT; watchEnd = slamGame + 1.1f; } }
                if (float.IsNaN(slamGame)) continue;
                float since = Time.time - slamGame;
                float roll = Mathf.Abs(rig.ShakeRollDeg);
                if (since <= 0.3f) rollPeak = Mathf.Max(rollPeak, roll);
                if (since >= 1f && float.IsNaN(rollAt1)) rollAt1 = roll;
                if (since <= 1f)
                {
                    crossMax = Mathf.Max(crossMax, TinyAngle(rig.transform.forward, player.LookDirection));
                    liftMax = Mathf.Max(liftMax, Mathf.Abs(rig.transform.position.y - (player.transform.position.y + CameraRig.EyeHeight)));
                }
            }
            t.Report("slamShakeRollPeakDeg", rollPeak);
            t.Report("slamShakeRollAfter1sDeg", rollAt1);
            t.Report("slamShakeLiftPeakM", liftMax);
            t.Report("crosshairOffDuringShakeDeg", crossMax);
            t.Report("crosshairStaysTrue", !float.IsNaN(slamGame) && rollPeak > 0.5f && crossMax <= 0.01f);
            noCollider &= !view.AnyCollider();

            // ---- the grip at 6 s ----
            yield return UntilArmT(arms, a1, 6f);
            var wide = new float[ArmView.Segments];
            var gripC = new Vector3[ArmView.Segments];
            bool all8 = true;
            for (int i = 0; i < ArmView.Segments; i++)
            {
                Transform s = view.SegmentOf(idA, i);
                all8 &= s != null && s.gameObject.activeInHierarchy;
                wide[i] = s != null ? s.lossyScale.x : float.NaN;
                gripC[i] = s != null ? s.position : Vector3.positiveInfinity;
            }
            bool tapers = all8;
            for (int i = 1; i < ArmView.Segments; i++) tapers &= wide[i] <= wide[i - 1] + 1e-5f;
            t.Report("segmentFirstAcrossM", wide[0]);
            t.Report("segmentLastAcrossM", wide[ArmView.Segments - 1]);
            t.Report("eightTaperingSegments", tapers && In(wide[0], 0.55f, 0.65f) && In(wide[ArmView.Segments - 1], 0.15f, 0.25f)
                && view.SegmentOf(idA, ArmView.Segments) == null);

            bool coloured = all8;
            for (int i = 0; i < ArmView.Segments && all8; i++)
            {
                var r = view.SegmentOf(idA, i).GetComponent<Renderer>();
                Transform sucker = view.SuckerOf(idA, i);
                if (art) coloured &= r.sharedMaterial == (i % 2 == 0 ? view.ArmMaterialA : view.ArmMaterialB) && view.ArmMaterialA != null
                    && view.ArmMaterialB != null && view.ArmMaterialA != view.ArmMaterialB && sucker != null && sucker.gameObject.activeInHierarchy;
                else coloured &= r.sharedMaterial == Resources.Load<Material>("Mats/Avatar") && sucker == null;
            }
            t.Report("colouredUnlessGreybox", coloured);

            float tipIn = tip != null ? LookInboard(1, TipEnd(tip)) : float.NaN;
            bool deckOk = all8, outboardOk = all8;
            float railZ = ArmRules.RailPoint(1).z, mostHigh = float.NegativeInfinity;
            for (int i = 2; i < ArmView.Segments && all8; i++)
            {
                float d = LookInboard(1, gripC[i]);
                deckOk &= d >= -0.1f && d <= ArmRules.LieInM + 0.1f && Mathf.Abs(gripC[i].z - railZ) <= ArmRules.AcrossM * 0.5f + 0.1f && gripC[i].y < 0.9f;
                mostHigh = Mathf.Max(mostHigh, gripC[i].y);
            }
            for (int i = 0; i < 2 && all8; i++) outboardOk &= LookInboard(1, gripC[i]) <= Dinghy.WallThickness + 1e-4f;
            t.Report("tipInFromRailM", tipIn);
            t.Report("deckPartHighestM", mostHigh);
            t.Report("liesOnTheDeckInGrip", deckOk && outboardOk && In(tipIn, 1.2f, 1.6f));

            float worstPunch = 0f;
            for (int k = 0; k < ArmRules.PunchPointCount; k++)
            {
                float best = float.PositiveInfinity;
                for (int i = 0; i < ArmView.Segments; i++) best = Mathf.Min(best, Vector3.Distance(gripC[i], ArmRules.PunchPoint(1, k)));
                worstPunch = Mathf.Max(worstPunch, best);
            }
            t.Report("punchPointFarthestFromASegmentM", worstPunch);
            t.Report("punchShapesOnTheDrawnArm", all8 && worstPunch <= 0.5f);
            noCollider &= !view.AnyCollider();
            float tipY6 = tip != null ? TipEnd(tip).y : float.NaN;
            bool sprayInGrip = AnySprayShown(view, idA);
            t.Report("sprayShownInGrip", sprayInGrip ? 1f : 0f);   // 0 is right; judged in the key
            t.Report("spraySeenOverTheRail", sprayAll && !sprayInGrip && view.SprayOf(idA, 0) != null);
            player.LookAt(LookArmMiddle(1));
            yield return LookShot(t, "arm-grip");

            yield return UntilArmT(arms, a1, 8.7f);
            float tipLift = tip != null ? TipEnd(tip).y - tipY6 : float.NaN;
            t.Report("tipLiftAt8p7M", tipLift);
            t.Report("tipLiftsBeforeTheSweep", tipLift >= 0.6f);
            noCollider &= !view.AnyCollider();
            player.LookAt(LookArmMiddle(1) + Vector3.up * 0.2f);
            yield return LookShot(t, "arm-sweep-tell");

            yield return UntilArmT(arms, a1, 12.8f);
            float leastThicker = float.PositiveInfinity;
            for (int i = 0; i < ArmView.Segments; i++)
            {
                Transform s = view.SegmentOf(idA, i);
                leastThicker = Mathf.Min(leastThicker, s != null ? s.lossyScale.x / wide[i] - 1f : float.NaN);
            }
            t.Report("squeezeLeastThickerBy", leastThicker);
            t.Report("tightensInTheSqueeze", leastThicker >= 0.1f);
            noCollider &= !view.AnyCollider();
            player.LookAt(LookArmMiddle(1));
            yield return LookShot(t, "arm-squeeze");

            // ---- it lets go at 29.2 s and slides back ----
            yield return UntilArmT(arms, a1, ArmTimeline.LetGoAt - 0.05f);
            float msGrip = StopTiming();
            // Looking at the rail above the hole the squeezes made, so the game's own hint for a hole in reach stays off.
            player.LookAt(ArmRules.RailPoint(1) + new Vector3(-0.2f, 0.75f, 0f));
            yield return UntilArmT(arms, a1, 29.4f);
            float lastIn = float.PositiveInfinity, firstIn = float.NaN, backStep = 0f;
            bool shot = false;
            int samples = 0;
            while (arms.TimeOf(a1) <= 30.5f)
            {
                Transform s = view.SegmentOf(idA, 7);
                if (s == null) break;
                float d = LookInboard(1, TipEnd(s));
                if (float.IsNaN(firstIn)) firstIn = d;
                backStep = Mathf.Max(backStep, d - lastIn);
                lastIn = d;
                samples++;
                noCollider &= !view.AnyCollider();
                if (!shot && arms.TimeOf(a1) >= 29.9f) { shot = true; yield return LookShot(t, "arm-leaving"); }
                else yield return eof;
            }
            t.Report("leavingTipInFromRailFirstM", firstIn);
            t.Report("leavingTipInFromRailLastM", lastIn);
            t.Report("leavingTipMostBackM", backStep);
            t.Report("leavingSamples", samples);
            bool slid = samples >= 10 && backStep <= 0.001f && firstIn - lastIn >= 0.5f;
            yield return UntilArmT(arms, a1, 31.5f);
            yield return null;
            yield return eof;
            bool goneA = view.SegmentOf(idA, 0) == null && view.PatchOf(idA) == null && view.ObjectsLeft(idA) == 0;
            t.Report("objectsLeftAfterVisitA", view.ObjectsLeft(idA));
            t.Report("slidesBackAndGoes", slid && goneA);

            // ---- visit A's sounds ----
            var groanA = lookSounds.FindAll(s => s.Clip == 0 && s.Arm == idA);
            var slamA = lookSounds.FindAll(s => s.Clip == 1 && s.Arm == idA);
            var creakA = lookSounds.FindAll(s => s.Clip == 2 && s.Arm == idA);
            t.Report("groanAtS", groanA.Count > 0 ? groanA[0].ArmT : float.NaN);
            t.Report("groanInTheWarning", groanA.Count == 1 && In(groanA[0].ArmT, 0f, 0.2f));
            t.Report("slamSoundAtS", slamA.Count > 0 ? slamA[0].ArmT : float.NaN);
            t.Report("slamSound", slamA.Count == 1 && In(slamA[0].ArmT, 3.9f, 4.3f));
            for (int i = 0; i < creakA.Count && i < 3; i++) t.Report("creak" + (i + 1) + "AtS", creakA[i].ArmT);
            bool creaks = creakA.Count == 3;
            for (int i = 0; i < 3 && creaks; i++) creaks &= In(creakA[i].ArmT, ArmTimeline.FirstSqueezeTellAt + i * ArmTimeline.CycleSeconds, ArmTimeline.FirstSqueezeTellAt + i * ArmTimeline.CycleSeconds + 0.2f);
            t.Report("creaks", creakA.Count);
            t.Report("creakBeforeEachSqueeze", creaks);
            // The sweep's two sounds: the whip as each sweep's tell begins (8, 16, 24 s), the swish as each lands (9, 17, 25 s).
            var whipA = lookSounds.FindAll(s => s.Clip == 4 && s.Arm == idA);
            var swishA = lookSounds.FindAll(s => s.Clip == 5 && s.Arm == idA);
            bool whips = whipA.Count == ArmTimeline.Squeezes, swishes = swishA.Count == ArmTimeline.Squeezes;
            for (int i = 0; i < whipA.Count && i < 3; i++) t.Report("whip" + (i + 1) + "AtS", whipA[i].ArmT);
            for (int i = 0; i < swishA.Count && i < 3; i++) t.Report("swish" + (i + 1) + "AtS", swishA[i].ArmT);
            for (int i = 0; i < 3 && whips; i++)
            {
                float tell = ArmTimeline.FirstSweepTellAt + i * ArmTimeline.CycleSeconds;
                whips &= In(whipA[i].ArmT, tell - 0.2f, tell + 0.2f);
            }
            for (int i = 0; i < 3 && swishes; i++)
            {
                float land = ArmTimeline.FirstSweepTellAt + ArmTimeline.SweepTellSeconds + i * ArmTimeline.CycleSeconds;
                swishes &= In(swishA[i].ArmT, land - 0.1f, land + 0.3f);
            }
            t.Report("whips", whipA.Count);
            t.Report("swishes", swishA.Count);
            t.Report("sweepTellSound", whips);
            t.Report("sweepLandSound", swishes);
            int buildsAfterA = CodeSounds.Builds;
            t.Report("soundBuildsAtStart", buildsAtStart);
            t.Report("soundBuildsBeforeVisitA", buildsBeforeA);
            t.Report("soundBuildsAfterVisitA", buildsAfterA);
            t.Report("clipsBuiltBeforeTheFirstWarning", buildsAtStart == CodeSounds.ClipCount && buildsBeforeA == CodeSounds.ClipCount
                && buildsAfterA == CodeSounds.ClipCount);
            int squealA = SoundsFor(3, idA);
            t.Report("frameMsBeforeTheArm", msBefore);
            t.Report("frameMsWithTheArm", msGrip);

            // ---- visit B: punched off, the shake setting off through the slam ----
            GameSettings.CameraShake = false;
            player.TeleportToDeck(LookPunchB);
            player.LookAt(NearestPunchPoint(2, LookPunchB));
            yield return null;
            var b = arms.HostStartVisit(2, ArmRules.PointsFor(1));
            lookArm = b;
            t.Report("visitBStarted", b != null);
            if (b == null) { lookMonitoring = false; arms.Landed -= onLanded; GameSettings.CameraShake = shakeWas; yield break; }
            int idB = b.Id;
            yield return UntilArmT(arms, b, 3.8f);
            float offRoll = 0f, offLift = 0f, slamB = float.NaN;
            watchEnd = float.PositiveInfinity;
            while (Time.time < watchEnd && arms.TimeOf(b) < 6f)
            {
                yield return eof;
                offRoll = Mathf.Max(offRoll, Mathf.Abs(rig.ShakeRollDeg));
                offLift = Mathf.Max(offLift, Mathf.Abs(rig.transform.position.y - (player.transform.position.y + CameraRig.EyeHeight)));
                if (float.IsNaN(slamB)) { int li = landings.FindIndex(l => l.id == idB && l.kind == ArmEventKind.Slam); if (li >= 0) { slamB = landings[li].gameT; watchEnd = slamB + 1f; } }
            }
            GameSettings.CameraShake = true;
            t.Report("settingOffRollPeakDeg", offRoll);
            t.Report("settingOffCameraLiftM", offLift);
            t.Report("noShakeWithTheSettingOff", !float.IsNaN(slamB) && offRoll < 0.01f && offLift < 0.001f);

            // Punched from inside its sweep, stepping back out for the first sweep.
            int punchesB = 0, flinchesSeen = 0, flinchesMeasured = 0;
            float leastFlinchLift = float.PositiveInfinity, lastPunchGame = float.NaN;
            while (b.End == ArmEnd.None && arms.TimeOf(b) < 14f)
            {
                float tb = arms.TimeOf(b);
                if (tb >= ArmTimeline.FirstSweepTellAt + 0.6f && tb < ArmTimeline.FirstSweepTellAt + ArmTimeline.SweepTellSeconds + 0.15f)
                {
                    player.TeleportToDeck(LookSafeB);
                    yield return eof;
                    continue;
                }
                if (Time.time - lastOwnPunch < PunchRules.GapSeconds + 0.02f || !arms.Punchable(b)) { yield return eof; continue; }
                int before = b.Points;
                float baseY = DeckMeanY(view, idB);
                bool pictured = punchesB == 2;
                if (pictured)
                {
                    // From the picture spot, straight to ArmCrew: no first-person fist in the picture.
                    player.TeleportToDeck(LookStandB);
                    player.LookAt(LookArmMiddle(2));
                    arms.HostPunch(idB);
                    lastOwnPunch = Time.time;
                }
                else
                {
                    player.TeleportToDeck(LookPunchB);
                    player.LookAt(NearestPunchPoint(2, LookPunchB));
                    if (!PunchNow(fists)) { yield return eof; continue; }
                }
                // The host takes the point when it hears the punch (this window's own message): the flinch is timed from then.
                float sent = Time.time, dropAt = b.Points < before ? Time.time : float.NaN, dropArmT = arms.TimeOf(b);
                float lift = float.NegativeInfinity;
                bool flinching = false, pictureTaken = false;
                while (true)
                {
                    if (!float.IsNaN(dropAt)) { lift = Mathf.Max(lift, DeckMeanY(view, idB) - baseY); flinching |= view.Flinching(idB); }
                    if (pictured && !pictureTaken && !float.IsNaN(dropAt) && Time.time - dropAt >= 0.045f) { pictureTaken = true; yield return LookShot(t, "arm-flinch"); }
                    yield return eof;
                    if (float.IsNaN(dropAt) && b.Points < before) { dropAt = Time.time; dropArmT = arms.TimeOf(b); }
                    if (!float.IsNaN(dropAt) ? Time.time - dropAt > 0.1f : Time.time - sent > 0.5f) break;
                }
                if (float.IsNaN(dropAt)) continue;   // it did not land
                punchesB++;
                lastPunchGame = dropAt;
                if (dropArmT >= ArmTimeline.FirstSweepTellAt - 0.1f || b.End != ArmEnd.None) continue;
                flinchesMeasured++;
                if (flinching && lift >= 0.1f) flinchesSeen++;
                leastFlinchLift = Mathf.Min(leastFlinchLift, lift);
            }
            player.TeleportToDeck(LookSafeB);
            yield return AutoTest.UntilGameTime(() => false, 0.3f);
            var squealB = lookSounds.FindAll(s => s.Clip == 3 && s.Arm == idB);
            t.Report("visitBPunches", punchesB);
            t.Report("visitBEnd", (float)b.End);
            t.Report("flinchesMeasured", flinchesMeasured);
            t.Report("flinchLeastLiftM", leastFlinchLift);
            t.Report("flinchOnAPunch", flinchesMeasured >= 3 && flinchesSeen == flinchesMeasured);
            t.Report("squealsVisitA", squealA);
            t.Report("squealAfterLastPunchS", squealB.Count > 0 ? squealB[0].GameT - lastPunchGame : float.NaN);
            t.Report("squealOnlyWhenBeatenOff", squealA == 0 && b.End == ArmEnd.BeatenOff && squealB.Count == 1
                && In(squealB[0].GameT - lastPunchGame, 0f, 0.2f));
            yield return AutoTest.UntilGameTime(() => !Knows(arms, b), 3f);
            yield return null;
            yield return eof;
            noCollider &= !view.AnyCollider();

            // ---- two arms at once ----
            player.TeleportToDeck(LookStandTwo);
            player.LookAt(new Vector3(0f, 0.5f, 0f));
            yield return null;
            var c = arms.HostStartVisit(1, ArmRules.PointsFor(1));
            float cAt = Time.time;
            yield return AutoTest.UntilGameTime(() => Time.time >= cAt + 0.25f, 1f);
            var d2 = arms.HostStartVisit(ArmRules.Opposite(1), ArmRules.PointsFor(1));
            lookArm = c;
            t.Report("twoArmsStarted", c != null && d2 != null);
            if (c == null || d2 == null) { lookMonitoring = false; arms.Landed -= onLanded; GameSettings.CameraShake = shakeWas; arms.HostRemoveAll(); yield break; }
            int idC = c.Id, idD = d2.Id;
            float slamD = float.NaN, rollAfterSecond = float.NaN, rollBetween = 0f;
            bool timingTwo = false;
            float msTwo = float.NaN;
            while (arms.TimeOf(d2) < 5.6f)
            {
                yield return eof;
                if (float.IsNaN(slamD)) { int li = landings.FindIndex(l => l.id == idD && l.kind == ArmEventKind.Slam); if (li >= 0) slamD = landings[li].gameT; }
                if (!float.IsNaN(slamD))
                {
                    float since = Time.time - slamD;
                    if (since <= 0.3f) rollBetween = Mathf.Max(rollBetween, Mathf.Abs(rig.ShakeRollDeg));
                    if (since >= 1f && float.IsNaN(rollAfterSecond)) rollAfterSecond = Mathf.Abs(rig.ShakeRollDeg);
                }
                if (!timingTwo && arms.TimeOf(d2) >= 4.3f) { StartTiming(); timingTwo = true; }
            }
            if (timingTwo) msTwo = StopTiming();
            t.Report("frameMsWithTwoArms", msTwo);
            t.Report("secondSlamShakeRollPeakDeg", rollBetween);
            t.Report("secondSlamRollAfter1sDeg", rollAfterSecond);
            t.Report("shakeOnTheSlam", rollPeak > 0.5f && rollAt1 == 0f && !float.IsNaN(rollAfterSecond) && rollAfterSecond == 0f);

            var cSegs = new Transform[ArmView.Segments];
            var dSegs = new Transform[ArmView.Segments];
            bool own = true;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < ArmView.Segments; i++) { cSegs[i] = view.SegmentOf(idC, i); dSegs[i] = view.SegmentOf(idD, i); own &= cSegs[i] != null && dSegs[i] != null; }
            for (int i = 0; i < ArmView.Segments && own; i++)
                for (int j = 0; j < ArmView.Segments; j++)
                {
                    own &= cSegs[i] != dSegs[j];
                    nearest = Mathf.Min(nearest, Vector3.Distance(cSegs[i].position, dSegs[j].position));
                }
            t.Report("twoArmsNearestSegmentsM", nearest);
            noCollider &= !view.AnyCollider();
            // C beaten off (nine points at once, straight to ArmCrew); once it has left, only its objects are gone.
            for (int k = 0; k < ArmRules.PointsFor(1) && c.End == ArmEnd.None; k++) arms.HostPunch(idC);
            yield return AutoTest.UntilGameTime(() => !Knows(arms, c), 3f);
            yield return null;
            yield return eof;
            bool onlyC = view.SegmentOf(idC, 0) == null && view.ObjectsLeft(idC) == 0 && view.ObjectsLeft(idD) > 0;
            for (int i = 0; i < ArmView.Segments; i++) onlyC &= view.SegmentOf(idD, i) == dSegs[i] && dSegs[i] != null;
            t.Report("objectsLeftForTheFirstAfterItLeft", view.ObjectsLeft(idC));
            t.Report("twoArmsAreDrawnApart", own && nearest >= 1f && onlyC);

            // ---- the host removes the other (as on arrival): nothing left within two frames, and no squeal ----
            bool inGrip = arms.PhaseOf(d2) == ArmPhase.Grip;
            int squeal0 = CodeSounds.Played(CodeSounds.ArmSqueal);
            arms.HostRemoveAll();
            yield return null;
            yield return null;
            bool removedClean = view.SegmentOf(idD, 0) == null && view.PatchOf(idD) == null && view.ObjectsLeft(idD) == 0;
            t.Report("objectsLeftAfterRemoval", view.ObjectsLeft(idD));

            // An arm removed in its warning: its groan stops with it (within two frames), and its objects go.
            var e = arms.HostStartVisit(0, ArmRules.PointsFor(1));
            bool groaning = false, warnClean = false;
            if (e != null)
            {
                int idE = e.Id;
                yield return UntilArmT(arms, e, 1f);
                groaning = arms.PhaseOf(e) == ArmPhase.Warning && CodeSounds.LongPlaying(CodeSounds.ArmGroan) >= 1;
                arms.HostRemoveAll();
                yield return null;
                yield return null;
                int still = CodeSounds.LongPlaying(CodeSounds.ArmGroan);
                t.Report("groansPlayingBeforeRemoval", groaning ? 1f : 0f);
                t.Report("groansPlayingAfterRemoval", still);
                warnClean = still == 0 && view.ObjectsLeft(idE) == 0 && view.PatchOf(idE) == null;
            }
            t.Report("removedArmLeavesNothing", inGrip && removedClean && CodeSounds.Played(CodeSounds.ArmSqueal) == squeal0 && groaning && warnClean);
            t.Report("armHasNoCollider", noCollider);

            lookMonitoring = false;
            arms.Landed -= onLanded;
            GameSettings.CameraShake = shakeWas;
            lookArm = null;
            sim.HostReset();
        }
    }
}
