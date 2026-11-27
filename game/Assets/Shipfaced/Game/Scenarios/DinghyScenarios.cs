using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // Task 6 scenarios, run in the dinghy scene: the static greybox dinghy, the moving sea, the camera rig.
    //   dinghy-look (single window): horizon lock 100 and 0, half flooded, awash. Pixel and direction checks.
    //   sea-agrees (pair): host and joiner compute the same sea pose.
    sealed class DinghyScenarios
    {
        public const string Scene = "dinghy";

        readonly OceanRig ocean;
        readonly CameraRig rig;
        readonly NetSession session;
        readonly PlayerController player;

        public DinghyScenarios(OceanRig ocean, CameraRig rig, NetSession session, PlayerController player)
        {
            this.ocean = ocean;
            this.rig = rig;
            this.session = session;
            this.player = player;
        }

        // get returns the instance Boot creates once it has built the dinghy scene.
        public static void Register(Func<DinghyScenarios> get)
        {
            AutoTest.Register("dinghy-look", Scene, t => get().DinghyLook(t));
            AutoTest.Register("sea-agrees", Scene, t => get().SeaAgrees(t));
        }

        static SimSync Sim => SimSync.Instance;

        void View(Vector3 bodyPos, float yaw, float pitch)
        {
            player.TeleportToDeck(bodyPos);
            player.Yaw = rig.Yaw = yaw;
            player.Pitch = rig.Pitch = pitch;
        }

        // ---- dinghy-look ---------------------------------------------------------------------

        IEnumerator DinghyLook(AutoTest t)
        {
            yield return AutoTest.Until(() => Sim != null, 5f);
            var sim = Sim;
            sim.HostSetSeaIntensity(2f);
            GameSettings.HorizonLock01 = 1f;
            View(Dinghy.Spawn, 0f, 18f);
            yield return new WaitForSeconds(1f);

            // A moment with a clear roll, so the two lock shots differ (the dinghy's wave roll peaks near 6 degrees at
            // intensity 2). The dry sea always stays below the gunwale and above the floor (DinghyTests); the two keys
            // below confirm it in game, the second because without it the clip check would prove nothing.
            yield return AutoTest.Until(() => Mathf.Abs(sim.Pose.Roll) > 4f, 20f);
            t.Report("absRollAtLockShotsDeg", Mathf.Abs(sim.Pose.Roll), 4f, 30f);
            t.Report("seaOverGunwaleAtLockShotsM", SeaOverGunwaleM(sim), -5f, -0.1f);
            t.Report("seaOverFloorAtLockShotsM", sim.Pose.WaterHeightAt(0f, 0f), 0.02f, 5f);

            // The hull floor centre against a patch of open sea 14 m ahead of the bow, read from the rendered frame.
            bool clipped = true;
            foreach (float lockValue in new[] { 1f, 0f })
            {
                GameSettings.HorizonLock01 = lockValue;
                string tag = lockValue > 0.5f ? "lock100" : "lock0";

                // The horizon lock really turns the camera. At the end of the frame the camera holds the rotation the
                // rig gave it from this frame's pose; take the look rotation off and compare its up with the sea's up.
                yield return null;
                yield return new WaitForEndOfFrame();
                Vector3 camUp = rig.transform.rotation * Quaternion.Inverse(Quaternion.Euler(rig.Pitch, rig.Yaw, 0f)) * Vector3.up;
                SeaPose shotPose = sim.Pose;
                float tilt = Vector3.Angle(Vector3.up, shotPose.OceanUp);
                if (lockValue > 0.5f)
                    t.Report("lock100_camUpToOceanUpDeg", Vector3.Angle(camUp, shotPose.OceanUp), 0f, 0.5f);
                else
                {
                    t.Report("lock0_camUpToWorldUpDeg", Vector3.Angle(camUp, Vector3.up), 0f, 0.5f);
                    t.Report("lock0_camUpToOceanUpMinusTiltDeg", Mathf.Abs(Vector3.Angle(camUp, shotPose.OceanUp) - tilt), 0f, 0.5f);
                }
                t.Report(tag + "_poseTiltDeg", tilt);

                var seaPoint = new Vector3(0f, sim.Pose.WaterHeightAt(0f, 14f), 14f);
                var px = new PixelProbe(rig.Camera, Vector3.zero, seaPoint);
                yield return px.Read();
                float distance = PixelProbe.Distance(px.Colours[0], px.Colours[1]);
                ReportColour(t, tag + "_floor", px.Colours[0]);
                ReportColour(t, tag + "_sea", px.Colours[1]);
                t.Report(tag + "_floorSeaDistance", distance);
                // Not sea blue: clearly unlike the open sea, and warm (the floor is tan, the sea is blue).
                clipped &= px.OnScreen[0] && px.OnScreen[1] && distance > 0.25f && px.Colours[0].r > px.Colours[0].b;
                yield return t.Shot(tag);
            }
            t.Report("oceanClippedInsideHull", clipped);

            // Frame time at sea, standing on the dinghy looking over the bow at the open sea (both looks), measured as the
            // tavern's is (TavernScenarios.MedianFrameMs).
            GameSettings.HorizonLock01 = 1f;
            View(Dinghy.Spawn, 0f, 18f);
            float seaMs = float.NaN;
            yield return MedianFrameMs(ms => seaMs = ms);
            t.Report("seaFrameMs", seaMs, 0f, FrameMsFloor);

            yield return Flooded50(t, sim);
            yield return Awash(t, sim);
        }

        // seaFrameMs: the median of FrameSamples frame times (after FrameSettle frames), with vertical sync off and no frame
        // cap for the sample, both restored after. The design's floor is 60 frames a second.
        const int FrameSamples = 240, FrameSettle = 30;
        const float FrameMsFloor = 16.6f;

        static IEnumerator MedianFrameMs(Action<float> done)
        {
            yield return new WaitForSeconds(0.3f);
            int vsync = QualitySettings.vSyncCount, target = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            for (int i = 0; i < FrameSettle; i++) yield return null;
            var ms = new float[FrameSamples];
            for (int i = 0; i < FrameSamples; i++)
            {
                yield return null;
                ms[i] = Time.unscaledDeltaTime * 1000f;
            }
            QualitySettings.vSyncCount = vsync;
            Application.targetFrameRate = target;
            Array.Sort(ms);
            float median = ms[FrameSamples / 2];
            Debug.Log("dinghy-look: sea frame ms over " + FrameSamples + " frames on the dinghy: median " + median.ToString("F2", CultureInfo.InvariantCulture)
                + ", fastest " + ms[0].ToString("F2", CultureInfo.InvariantCulture) + ", 90th " + ms[FrameSamples * 9 / 10].ToString("F2", CultureInfo.InvariantCulture)
                + ", slowest " + ms[FrameSamples - 1].ToString("F2", CultureInfo.InvariantCulture) + ", " + Screen.width + " x " + Screen.height
                + ", vsync was " + vsync + ", greybox " + ArtLibrary.Greybox);
            done(median);
        }

        IEnumerator Flooded50(AutoTest t, SimSync sim)
        {
            GameSettings.HorizonLock01 = 1f;
            View(Dinghy.Spawn, 0f, 34f); // looking down the length of the hull
            yield return new WaitForSeconds(0.3f);
            var dry = new PixelProbe(rig.Camera, Vector3.zero);
            yield return dry.Read();

            // Wave phase matters here: wait for a moment when the waves alone would hold the boat level, so the list from
            // flooding is what shows. Also require the half-flooded boat (predicted) to keep the sea below its gunwale:
            // at 50% flood, with the list and trim on top of the waves, a bow corner can just reach it.
            float leakSide = Dinghy.HoleSites[0].x >= 0f ? 1f : -1f;
            yield return AutoTest.Until(() => Mathf.Abs(WaveOnlyRoll(sim)) < 1f
                && SeaOverGunwaleM(SeaMath.Evaluate(new SeaInputs { Time = sim.SeaTime, Intensity = sim.SeaIntensity, Flood01 = 0.5f, ListSide = leakSide },
                    Dinghy.SeaResponse)) < -0.02f, 20f);
            t.Report("waveOnlyRollDeg", WaveOnlyRoll(sim), -1f, 1f); // the wait's own bound: a timed-out wait fails here
            for (int i = 0; i < 3; i++) sim.HostHit(0);
            TickHullTo(sim, 0.5f);
            yield return null; // OceanRig places the bilge in LateUpdate

            SeaPose pose = sim.Pose;
            Transform bilge = ocean.Bilge;
            float seaDiff = pose.WaterHeightAt(1f, 0f) - pose.WaterHeightAt(-1f, 0f);
            float bilgeDiff = PlaneHeightAt(bilge, 1f) - PlaneHeightAt(bilge, -1f);
            float leakX = 0f;
            foreach (var s in sim.Hull.Sites) if (s.Leaking) leakX += s.LocalPos.x;
            t.Report("flood01", sim.Hull.Flood01, 0.49f, 0.52f);
            t.Report("seaHighMinusLowAtX1", seaDiff);
            t.Report("bilgeHighMinusLowAtX1", bilgeDiff);
            t.Report("leakSumX", leakX);
            t.Report("listSide", sim.ListSide);
            // The part of the sea's tilt caused by the flood list: the same sea height difference from a pose with
            // identical inputs but no flood (waves only), subtracted. Signed so that positive means higher on the leak side.
            // Half flooded lists 4 degrees, about 0.14 m over the 2 m between x = -1 and x = +1.
            SeaInputs wavesOnlyIn = sim.Inputs;
            wavesOnlyIn.Flood01 = 0f;
            SeaPose wavesOnly = SeaMath.Evaluate(wavesOnlyIn, Dinghy.SeaResponse);
            float waveDiff = wavesOnly.WaterHeightAt(1f, 0f) - wavesOnly.WaterHeightAt(-1f, 0f);
            float listTowardLeak = (seaDiff - waveDiff) * Mathf.Sign(leakX);
            t.Report("floodListTowardLeakM", listTowardLeak, 0.10f, 1f);
            // The flood list raises the sea on the leak side (the boat lists toward it), and the bilge leans the same way.
            t.Report("seaAndBilgeTiltTheSameWay", listTowardLeak >= 0.10f && Mathf.Sign(seaDiff) == Mathf.Sign(bilgeDiff));

            var wet = new PixelProbe(rig.Camera, Vector3.zero);
            yield return wet.Read();
            float change = PixelProbe.Distance(dry.Colours[0], wet.Colours[0]);
            ReportColour(t, "flooded50_dryFloor", dry.Colours[0]);
            ReportColour(t, "flooded50_wetFloor", wet.Colours[0]);
            t.Report("flooded50_floorChange", change);
            var bilgeRenderer = bilge.GetComponent<Renderer>();
            t.Report("bilgeHeightM", bilge.position.y, 0.5f * Dinghy.BilgeFullHeight - 0.02f, 0.5f * Dinghy.BilgeFullHeight + 0.02f);
            t.Report("bilgeVisibleAt50", bilge.gameObject.activeInHierarchy && bilgeRenderer.enabled && wet.OnScreen[0] && change > 0.1f);
            yield return t.Shot("flooded50");
        }

        IEnumerator Awash(AutoTest t, SimSync sim)
        {
            // Past the line plus 20 s, in one exact step (HullModel steps event to event, so the line is crossed exactly).
            float rate = sim.Hull.InflowLitresPerSecond(sim.SiteUnderWater);
            float toLine = (HullModel.LineAt - sim.Hull.Flood01) * HullModel.CapacityLitres / rate;
            sim.Hull.Tick(toLine + 20f, sim.SiteUnderWater);
            t.Report("pastTheLine", sim.Hull.PastTheLine);
            View(Dinghy.Spawn, 0f, 16f);
            // Wave phase matters here: wait for the sea to stand clearly over a bow corner, which is in view. Before it
            // sinks (25 s after the line) that happens about a fifth of the time; if it sinks first, the rising sink
            // extra makes it certain within seconds, which is still the boat going down.
            float start = Time.time;
            yield return AutoTest.Until(() => SeaOverGunwaleM(sim.Pose, bowOnly: true) > 0.1f, 10f);
            t.Report("seaOverBowGunwaleM", SeaOverGunwaleM(sim.Pose, bowOnly: true), 0.1f, 5f);
            t.Report("secondsPastTheLine", 20f + Time.time - start);
            t.Report("sunkAtShot", sim.Hull.Sunk ? 1f : 0f);
            yield return t.Shot("awash");
        }

        // How far the sea stands above the gunwale at the highest of the hull corners (only the two at the bow if asked).
        static float SeaOverGunwaleM(SimSync sim) => SeaOverGunwaleM(sim.Pose);

        static float SeaOverGunwaleM(SeaPose p, bool bowOnly = false)
        {
            float best = float.NegativeInfinity;
            foreach (float x in new[] { -Dinghy.HalfBeam, Dinghy.HalfBeam })
                foreach (float z in new[] { -Dinghy.HalfLength, Dinghy.HalfLength })
                    if (!bowOnly || z > 0f) best = Mathf.Max(best, p.WaterHeightAt(x, z) - Dinghy.Gunwale);
            return best;
        }

        static float WaveOnlyRoll(SimSync sim) =>
            SeaMath.Evaluate(new SeaInputs { Time = sim.SeaTime, Intensity = sim.SeaIntensity }, Dinghy.SeaResponse).Roll;

        static void TickHullTo(SimSync sim, float flood01)
        {
            float rate = sim.Hull.InflowLitresPerSecond(sim.SiteUnderWater);
            float seconds = (flood01 - sim.Hull.Flood01) * HullModel.CapacityLitres / rate;
            if (seconds > 0f) sim.Hull.Tick(seconds, sim.SiteUnderWater);
        }

        // Height of a plane through t's position with normal t.up, at (x, 0).
        static float PlaneHeightAt(Transform t, float x) => t.position.y - t.up.x * x / t.up.y;

        static void ReportColour(AutoTest t, string key, Color c)
        {
            t.Report(key + "R", c.r);
            t.Report(key + "G", c.g);
            t.Report(key + "B", c.b);
        }

        // ---- sea-agrees ----------------------------------------------------------------------
        // The host records (wall clock, sea time, roll) every frame and writes them beside the results; the joiner
        // records its own after 8 s and compares. Both windows run on one machine, so they share the wall clock.

        const string SamplesFile = "sea-agrees-host-samples.txt";

        struct SeaSample { public long Wall; public float SeaTime, Roll; }

        IEnumerator SeaAgrees(AutoTest t)
        {
            if (t.IsHost) { yield return SeaAgreesHost(t); yield break; }

            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) yield break;
            yield return new WaitForSeconds(8f);

            var sim = Sim;
            var mine = new List<SeaSample>();
            for (float s = 0f; s < 4f; s += Time.deltaTime)
            {
                mine.Add(new SeaSample { Wall = DateTime.UtcNow.Ticks, SeaTime = sim.SeaTime, Roll = sim.Pose.Roll });
                yield return null;
            }
            t.Report("intensity", sim.SeaIntensity, 2f, 2f);
            t.Report("flood01", sim.Hull.Flood01, 0.001f, 1f);
            t.Report("listSide", sim.ListSide, 1f, 1f); // the host opened site 3, at x = +1.5
            t.Report("site3Large", sim.Hull.Sites[3].State == HoleState.Large);

            string path = Path.Combine(t.OutputDir, SamplesFile);
            yield return AutoTest.Until(() => File.Exists(path), 20f);
            List<SeaSample> host = File.Exists(path) ? ReadSamples(path) : new List<SeaSample>();

            float rollAtSeaTime = 0f, rollAtMoment = 0f, offset = 0f;
            int matched = 0;
            foreach (var j in mine)
            {
                if (!Interpolate(host, h => h.SeaTime, j.SeaTime, out SeaSample sameSeaTime)) continue;
                if (!Interpolate(host, h => h.Wall, j.Wall, out SeaSample sameMoment)) continue;
                matched++;
                rollAtSeaTime = Mathf.Max(rollAtSeaTime, Mathf.Abs(j.Roll - sameSeaTime.Roll));
                rollAtMoment = Mathf.Max(rollAtMoment, Mathf.Abs(j.Roll - sameMoment.Roll));
                offset = Mathf.Max(offset, Mathf.Abs(j.SeaTime - sameMoment.SeaTime));
            }
            t.Report("hostSamples", host.Count, 100f, float.PositiveInfinity);
            t.Report("matchedSamples", matched, 100f, float.PositiveInfinity);
            t.Report("rollDifferenceDeg", matched > 0 ? rollAtSeaTime : float.NaN, 0f, 0.3f);
            // At the same wall-clock moment: how well the joiner's eased sea time tracks the host's.
            t.Report("seaTimeOffsetMaxS", matched > 0 ? offset : float.NaN, 0f, 0.05f);
            t.Report("rollDifferenceSameMomentDeg", matched > 0 ? rollAtMoment : float.NaN);
            ReportRoundTripMs(t);

            session.Leave();
            yield return AutoTest.Until(() => GameObject.Find("NetworkManager") == null, 3f);
        }

        IEnumerator SeaAgreesHost(AutoTest t)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            t.Report("clientJoined", session.PlayerIds.Count >= 2);
            if (session.PlayerIds.Count < 2) yield break;
            var sim = Sim;
            sim.HostSetSeaIntensity(2f);
            for (int i = 0; i < 3; i++) sim.HostHit(3);

            var sb = new StringBuilder();
            int n = 0;
            for (float s = 0f; s < 16f; s += Time.deltaTime)
            {
                sb.Append(DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture)).Append(' ')
                  .Append(sim.SeaTime.ToString("R", CultureInfo.InvariantCulture)).Append(' ')
                  .Append(sim.Pose.Roll.ToString("R", CultureInfo.InvariantCulture)).Append('\n');
                n++;
                yield return null;
            }
            string path = Path.Combine(t.OutputDir, SamplesFile);
            File.WriteAllText(path + ".tmp", sb.ToString());
            File.Move(path + ".tmp", path);
            t.Report("hostSamples", n, 100f, float.PositiveInfinity);
            t.Report("seaTime", sim.SeaTime);
            ReportRoundTripMs(t);
            yield return AutoTest.Until(() => session.PlayerIds.Count <= 1, 25f);
        }

        void ReportRoundTripMs(AutoTest t) => t.Report("roundTripMs", session.RoundTripSeconds * 1000f);

        static List<SeaSample> ReadSamples(string path)
        {
            var list = new List<SeaSample>();
            foreach (string line in File.ReadAllLines(path))
            {
                string[] f = line.Split(' ');
                if (f.Length != 3) continue;
                list.Add(new SeaSample
                {
                    Wall = long.Parse(f[0], CultureInfo.InvariantCulture),
                    SeaTime = float.Parse(f[1], CultureInfo.InvariantCulture),
                    Roll = float.Parse(f[2], CultureInfo.InvariantCulture),
                });
            }
            return list;
        }

        // Linear interpolation of the samples (sorted by key) at key value k; false outside their range.
        static bool Interpolate(List<SeaSample> s, Func<SeaSample, double> key, double k, out SeaSample result)
        {
            result = default;
            if (s.Count < 2 || k < key(s[0]) || k > key(s[s.Count - 1])) return false;
            int lo = 0, hi = s.Count - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (key(s[mid]) <= k) lo = mid; else hi = mid;
            }
            double span = key(s[hi]) - key(s[lo]);
            float u = span > 0 ? (float)((k - key(s[lo])) / span) : 0f;
            result = new SeaSample
            {
                Wall = (long)(s[lo].Wall + (s[hi].Wall - s[lo].Wall) * (double)u),
                SeaTime = Mathf.Lerp(s[lo].SeaTime, s[hi].SeaTime, u),
                Roll = Mathf.Lerp(s[lo].Roll, s[hi].Roll, u),
            };
            return true;
        }
    }
}
