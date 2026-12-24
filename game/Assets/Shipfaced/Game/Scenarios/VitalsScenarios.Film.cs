using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // knockout-film: a crew member put out cold by the kraken's arm and brought round, filmed from a crewmate's eyes, for a person
    // to judge (tools/film-knockout.ps1 runs it twice and makes the films; not one of the rows of `all`). Paired, in the dinghy:
    // the host's window films with -rig, and with -oldknockout as well it draws the knockout as it was before SailorRig's "down".
    // With -lookaway the joiner has turned their back on the arm, so the slam throws them the way they face (their spin shows).
    // The same play every time, by the game's own rules: the joiner, with two health left, wanders across the deck and stops to
    // look at the arm; the slam takes both and throws them toward the bow, across the view of the host, who stands amidships by
    // the other side; the host steps over, holds E for two seconds, and watches them get up. The host's eyes follow late and drift a little, as a person's do.
    // Frames go to <player folder>/knockout/<before|after|after-turned>/NNNN.jpg, about 30 a second of real time, with frames.txt
    // (an ffmpeg concat list with one entry for each thirtieth of a second, to be read with -r 30) and cold.txt (when, in seconds of the film, the joiner went out cold).
    sealed partial class FixScenarios
    {
        static readonly Vector3 FilmHost = new(1.05f, 0.1f, 0.45f);
        static readonly Vector3 FilmStart = new(0.2f, 0.1f, 1.5f);
        static readonly Vector3[] FilmWalkBy = { new(-0.6f, 0.1f, 0.5f), new(0f, 0.1f, -0.4f), new(-0.5f, 0.1f, -1.0f) };   // the last in the slam strip, bowward of its middle
        static readonly Vector3 FilmJoinerLooksAt = new(-0.9f, 0.9f, -2.6f), FilmJoinerLooksAway = new(-0.7f, 1.3f, 2.6f);
        // The three cargo barrels out of the way of the throw; everything else at its spawn.
        static readonly Vector3?[] FilmLayout = { new Vector3(-0.35f, 0.3f, -2.5f), new Vector3(1.0f, 0.3f, 2.5f), new Vector3(0.35f, 0.3f, 2.5f) };
        const int FilmPlace = 1;
        const float FilmFps = 30f;

        Func<Vector3> filmLook;      // what the filming eyes follow; null stops them
        bool filming;
        double filmStartedAt;

        IEnumerator KnockoutFilm(AutoTest t)
        {
            var vitals = CrewVitals.Instance;
            t.Report("hasVitals", vitals != null && ArmCrew.Instance != null && Sailors.Instance != null);
            if (vitals == null || ArmCrew.Instance == null || Sailors.Instance == null) yield break;
            float slosh = GameSettings.SloshExaggeration;   // put back afterwards, never saved
            bool hurting = CrewVitals.Hurting;
            float coldSeconds = CrewVitals.OutColdSeconds;
            GameSettings.SloshExaggeration = 0f;
            CrewVitals.Hurting = true;
            CrewVitals.OutColdSeconds = 60f;   // only the host's two seconds of E wake the joiner
            if (t.IsHost) yield return KnockoutHost(t, vitals); else yield return KnockoutJoiner(t, vitals);
            filmLook = null;
            carry.UseHeld = false;
            player.MoveInput = Vector3.zero;
            CrewVitals.OutColdSeconds = coldSeconds;
            CrewVitals.Hurting = hurting;
            GameSettings.SloshExaggeration = slosh;
        }

        IEnumerator KnockoutHost(AutoTest t, CrewVitals vitals)
        {
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 30f);
            int joiner = OtherPlayer();
            t.Report("clientJoined", joiner > 0);
            if (joiner <= 0) yield break;
            var sim = Sim;
            var crew = NibblerCrew.Instance;
            var sailors = Sailors.Instance;
            sim.HostSetSeaIntensity(0.3f);
            sim.HostReset();
            if (crew != null) crew.HostSpawn(0);
            t.StartCoroutine(KeepDry());
            sim.HostCastOff();
            Lay(FilmLayout);
            player.TeleportToDeck(FilmHost);
            yield return WaitSignal(t, "ready", 30f);
            yield return UntilLooseStill(2f);
            bool two = vitals.HostHurt(joiner, 3) && vitals.HealthOf(joiner) == 2;
            t.Report("joinerHasTwoLeft", two);
            SailorRig rig = sailors.RigOf(joiner);
            t.Report("rigDrawn", rig != null);
            t.Report("newKnockout", rig != null && rig.CanFall ? 1f : 0f);   // a number: 0 with -oldknockout
            Transform av = players.AvatarOf(joiner);
            if (!two || rig == null || av == null) yield break;

            // The eyes: on the joiner's face, on their middle while they are down.
            float coldAt = -1f, wokeAt = -1f;
            Action<int, bool> onCold = (p, cold) =>
            {
                if (p != joiner) return;
                if (cold) coldAt = Time.time; else wokeAt = Time.time;
            };
            vitals.OutColdChanged += onCold;
            player.LookAt(av.position + Vector3.up * 0.45f);
            filmLook = () => av == null ? player.Eye + player.LookDirection
                : av.position + Vector3.up * (vitals.IsOutCold(joiner) && Time.time - coldAt > 0.25f ? RevAimAboveFeetM - RevCentreAboveFeetM : 0.45f);
            t.StartCoroutine(FilmEyes());
            yield return new WaitForSeconds(1f);   // the hurt's own flinch is over

            float standingBox = sailors.LowestDrawnM(joiner);
            bool turned = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-lookaway") >= 0;
            string dir = Path.Combine(Path.GetDirectoryName(Application.dataPath), "knockout", !rig.CanFall ? "before" : turned ? "after-turned" : "after");
            t.StartCoroutine(Record(dir));
            Signal(t, "walk", turned ? "turned" : "");
            var arm = ArmCrew.Instance.HostStartVisit(FilmPlace, ArmRules.PointsFor(2));
            t.Report("armStarted", arm != null);
            yield return AutoTest.UntilGameTime(() => coldAt > 0f, 7f);
            double coldInFilm = Time.realtimeSinceStartupAsDouble - filmStartedAt;
            t.Report("slamPutsThemOut", coldAt > 0f);

            float lowest = float.PositiveInfinity, lean = float.NaN;
            if (coldAt > 0f)
            {
                // A moment to take it in, then over to them, then E.
                Action watch = () => lowest = Mathf.Min(lowest, sailors.LowestDrawnM(joiner));
                yield return AutoTest.UntilGameTime(() => { watch(); return Time.time >= coldAt + 1.4f; }, 3f);
                player.MoveInput = new Vector3(0.1f, 0f, 0.5f);
                yield return AutoTest.UntilGameTime(() => { watch(); return av == null || Horizontal(av.position - player.transform.position) < 1.35f; }, 1.2f);
                player.MoveInput = Vector3.zero;
                yield return AutoTest.UntilGameTime(() => { watch(); return Time.time >= coldAt + 3f; }, 3f);
                lean = sailors.TiltFromUprightDeg(joiner);
                carry.PressUse();
                carry.UseHeld = true;
                yield return AutoTest.UntilGameTime(() => { watch(); return wokeAt > 0f; }, 5f);
                carry.UseHeld = false;
                yield return AutoTest.UntilGameTime(() => { watch(); return Time.time >= wokeAt + 0.3f; }, 1f);
                player.MoveInput = new Vector3(0f, 0f, -0.4f);
                yield return AutoTest.UntilGameTime(() => { watch(); return Time.time >= wokeAt + 0.7f; }, 1f);
                player.MoveInput = Vector3.zero;
                yield return AutoTest.UntilGameTime(() => { watch(); return Time.time >= wokeAt + 4f; }, 5f);
            }
            t.Report("holdingEWakesThem", wokeAt > 0f);
            t.Report("lowestBoxM", lowest);          // well below standingBoxM is a body sunk into the planks; the film decides
            t.Report("standingBoxM", standingBox);
            t.Report("leanLyingDeg", lean);
            t.Report("leanAfterDeg", sailors.TiltFromUprightDeg(joiner));
            filming = false;
            vitals.OutColdChanged -= onCold;
            Signal(t, "done");
            yield return AutoTest.Until(() => filmWritten, 40f);
            t.Report("framesWritten", filmWritten);
            t.Report("filmFrames", filmTimes.Count);
            t.Report("filmSeconds", filmTimes.Count > 0 ? (float)filmTimes[filmTimes.Count - 1] : 0f);
            File.WriteAllText(Path.Combine(dir, "cold.txt"), coldInFilm.ToString("0.000", CultureInfo.InvariantCulture));
            filmLook = null;
            yield return WaitForPlayerToLeave(joiner, 10f);
        }

        IEnumerator KnockoutJoiner(AutoTest t, CrewVitals vitals)
        {
            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) yield break;
            int me = session.LocalId;
            yield return Settle(FilmStart);
            player.LookAt(FilmHost + Vector3.up * 1.4f);
            Signal(t, "ready");
            yield return WaitSignal(t, "walk", 40f);
            yield return new WaitForSeconds(0.5f);
            foreach (Vector3 to in FilmWalkBy) yield return FilmStroll(to);
            bool turned = SignalText(t, "walk") == "turned";
            filmLook = () => turned ? FilmJoinerLooksAway : FilmJoinerLooksAt;
            t.StartCoroutine(FilmEyes());
            yield return AutoTest.UntilGameTime(() => vitals.IsOutCold(me), 8f);
            filmLook = null;
            t.Report("wentOutCold", vitals.IsOutCold(me));
            yield return AutoTest.UntilGameTime(() => !vitals.IsOutCold(me), 15f);
            t.Report("cameRound", !vitals.IsOutCold(me));
            yield return AutoTest.UntilGameTime(() => false, 2.1f);   // up on their feet before walking off
            player.LookAt(FilmHost + Vector3.up * 1.2f);
            player.Jump();
            yield return WaitSignal(t, "done", 20f);
            yield return LeaveSession();
        }

        // Turns the way it is going and walks there, not quite straight (at most 2.5 s).
        IEnumerator FilmStroll(Vector3 to)
        {
            float turn = 0f, began = Time.time;
            while (Time.time - began < 2.5f)
            {
                Vector3 d = to - player.transform.position;
                d.y = 0f;
                if (d.magnitude < 0.12f) break;
                player.Yaw = Mathf.SmoothDampAngle(player.Yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, ref turn, 0.12f);
                player.Pitch = 5f + 3f * Mathf.Sin(Time.time * 2f);
                player.MoveInput = Quaternion.Euler(0f, -player.Yaw, 0f) * d.normalized * Mathf.Min(0.65f, 0.25f + 2f * d.magnitude);
                yield return null;
            }
            player.MoveInput = Vector3.zero;
        }

        // Follows filmLook as a hand on a mouse does: a little late, never quite still.
        IEnumerator FilmEyes()
        {
            float yawSpeed = 0f, pitchSpeed = 0f, began = Time.time;
            while (filmLook != null)
            {
                float yaw = player.Yaw, pitch = player.Pitch, u = (Time.time - began) * 0.6f;
                player.LookAt(filmLook());
                player.Yaw = Mathf.SmoothDampAngle(yaw, player.Yaw + 3f * (Mathf.PerlinNoise(u, 3.7f) - 0.5f), ref yawSpeed, 0.17f);
                player.Pitch = Mathf.SmoothDampAngle(pitch, player.Pitch + 2f * (Mathf.PerlinNoise(9.1f, u) - 0.5f), ref pitchSpeed, 0.17f);
                yield return null;
            }
        }

        // ---- the film --------------------------------------------------------------------------

        readonly List<double> filmTimes = new List<double>();   // each frame's time in the film, seconds
        bool filmWritten;

        // What this window shows, until filming is false. Each frame is read here and encoded and written off the main thread.
        IEnumerator Record(string dir)
        {
            Directory.CreateDirectory(dir);
            filmTimes.Clear();
            filmWritten = false;
            filming = true;
            var writes = new List<Task>();
            filmStartedAt = Time.realtimeSinceStartupAsDouble;
            double next = 0.0;
            var endOfFrame = new WaitForEndOfFrame();
            while (filming)
            {
                yield return endOfFrame;
                double at = Time.realtimeSinceStartupAsDouble - filmStartedAt;
                if (at < next) continue;
                next = Math.Max(next + 1.0 / FilmFps, at);
                Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
                byte[] pixels = shot.GetPixelData<byte>(0).ToArray();
                var format = shot.graphicsFormat;
                uint width = (uint)shot.width, height = (uint)shot.height;
                UnityEngine.Object.Destroy(shot);
                string path = Path.Combine(dir, filmTimes.Count.ToString("0000", CultureInfo.InvariantCulture) + ".jpg");
                filmTimes.Add(at);
                writes.Add(Task.Run(() => File.WriteAllBytes(path, ImageConversion.EncodeArrayToJPG(pixels, format, width, height, 0, 92))));
            }
            yield return AutoTest.Until(() => writes.TrueForAll(w => w.IsCompleted), 30f);
            var list = new System.Text.StringBuilder("ffconcat version 1.0\n");
            // The frame showing at each thirtieth of a second. ffmpeg counts single pictures in twenty-fifths, so real lengths
            // written here would be rounded to those and every sixth picture shown twice.
            int last = filmTimes.Count - 1;
            for (int n = 0, i = 0; last >= 0 && n <= filmTimes[last] * FilmFps; n++)
            {
                while (i < last && Math.Abs(filmTimes[i + 1] - n / FilmFps) <= Math.Abs(filmTimes[i] - n / FilmFps)) i++;
                list.Append("file '").Append(i.ToString("0000", CultureInfo.InvariantCulture)).Append(".jpg'\nduration 0.04\n");
            }
            File.WriteAllText(Path.Combine(dir, "frames.txt"), list.ToString());
            filmWritten = filmTimes.Count > 0 && writes.TrueForAll(w => w.Status == TaskStatus.RanToCompletion);
        }
    }
}
