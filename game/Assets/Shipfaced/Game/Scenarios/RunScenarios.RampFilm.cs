using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // ramp-film: the whole first voyage as a person meets it (Pressure.On, the bigger boat, the arm, bites and salvage), played by
    // a crew of DeckHands and filmed from the host's eyes with the game's own sound, for a person to judge. tools/film-ramp.ps1
    // starts the windows and makes the film; it is not one of the rows of `all`. The host's window is ramp-film; each crewmate's
    // is ramp-crew-1 to ramp-crew-5 (a name each, so each writes its own result), small and silent.
    // Nothing is staged: the same rules, no fixed seed (-seed n pins one), and the boat may sink.
    // Frames go to <player folder>/ramp-film/NNNNN.jpg at up to 30 a second of real time, with frames.txt (an ffmpeg concat list
    // that keeps each frame's real length) and sound.wav, which starts with the first frame.
    sealed partial class RunScenarios
    {
        const float RampFilmFps = 30f;
        const int RampCrewNames = 5, RampFramesWaiting = 45;

        static void RegisterRampFilm(Func<RunScenarios> get)
        {
            AutoTest.Register("ramp-film", Scene, t => get().RampFilm(t), runFlow: true);
            for (int i = 1; i <= RampCrewNames; i++) { int n = i; AutoTest.Register("ramp-crew-" + n, Scene, t => get().RampCrew(t, n), runFlow: true); }
        }

        // Everything a person's own launch has on that automation leaves off. The keg and the rigged sailor are set as the window
        // starts, from the command line (-keg -rig), and every window must agree on the keg.
        void PlayAsAPerson()
        {
            Pressure.On = true;
            NibblerCrew.Biting = true;
            CrewVitals.Hurting = true;
            if (run.Arms != null) run.Arms.Auto = true;
            if (run.Salvage != null) run.Salvage.Auto = true;
            Take.Current = int.TryParse(AutoTest.Arg("-take"), out int take) ? take : 0;   // RunScenarios.Takes
        }

        IEnumerator RampFilm(AutoTest t)
        {
            PlayAsAPerson();
            RunFlow.FastSignOn = true;   // the board's clocks only; put back before the payout
            yield return null;
            t.Report("asAPersonHasIt", Keg.On && SailorRig.On);
            menu.Host();
            yield return AutoTest.Until(() => session.InSession && session.IsHost, 5f);
            t.Report("hosting", session.InSession && session.IsHost);
            if (!session.InSession) yield break;
            int want = 1 + (int.TryParse(AutoTest.Arg("-crew"), out int c) ? Mathf.Clamp(c, 0, RampCrewNames) : 3);
            yield return AutoTest.Until(() => session.PlayerIds.Count >= want, 60f);
            t.Report("crewAboard", session.PlayerIds.Count, 2, NetSession.DefaultMaxPlayers);
            yield return AutoTest.Until(() => AtTavernSpot(player), 3f);
            t.Report("onTheBoatWithAHold", Dinghy.HasHold || AutoTest.Arg("-ship") != null);
            yield return SignAtBoard();
            yield return AutoTest.Until(() => Phase == VoyagePhase.Sailing, 60f);
            bool sailed = Phase == VoyagePhase.Sailing;
            t.Report("castOff", sailed);
            if (!sailed) yield break;
            RunFlow.FastSignOn = false;

            var ears = player.Rig.gameObject.AddComponent<EarRecorder>();
            string dir = Path.Combine(Path.GetDirectoryName(Application.dataPath), "ramp-film");
            var hand = new DeckHand(player, carry, session, players, props, crew.SeedInUse ?? 1, DeckHand.Part.Star);
            t.StartCoroutine(hand.Move());
            t.StartCoroutine(hand.Live());
            t.StartCoroutine(RampRecord(dir, ears));
            if (Take.On) t.StartCoroutine(RunTake());

            // What happened, for the report: when each part began, the first leak, the worst water, the most going on at once.
            var arms = run.Arms;
            float started = Time.time, firstLeak = float.NaN, worst = 0f, armAt = float.NaN;
            float[] began = { 0f, float.NaN, float.NaN, float.NaN };
            int mostLeaks = 0, mostTroubles = 0, landed = 0;
            float twoOrMore = 0f;
            Action<ArmCrew.Arm> onArm = _ => { if (float.IsNaN(armAt)) armAt = Time.time - started; };
            Action<ArmCrew.Arm, ArmEventKind> onLanded = (_, k) => landed++;
            if (arms != null) { arms.Started += onArm; arms.Landed += onLanded; }
            while (Phase == VoyagePhase.Sailing)
            {
                float at = Time.time - started;
                int beat = (int)Ramp.At(1, Sim.Clock.Progress01);
                if (float.IsNaN(began[beat])) began[beat] = at;
                int leaks = 0;
                foreach (var s in Sim.Hull.Sites) if (s.Leaking) leaks++;
                int troubles = leaks + (Sim.Hull.Flood01 > 0.15f ? 1 : 0) + CrewVitals.Instance.Sleepers.Count;
                foreach (var a in arms.All) if (a.End == ArmEnd.None) troubles++;
                foreach (var n in crew.All) if (n != null && (n.Phase == NibblerPhase.Walking || n.Phase == NibblerPhase.WindUp || n.Phase == NibblerPhase.Lunging || n.Phase == NibblerPhase.Growling)) troubles++;
                if (leaks > 0 && float.IsNaN(firstLeak)) firstLeak = at;
                if (troubles >= 2) twoOrMore += Time.deltaTime;
                mostLeaks = Mathf.Max(mostLeaks, leaks);
                mostTroubles = Mathf.Max(mostTroubles, troubles);
                worst = Mathf.Max(worst, Sim.Hull.Flood01);
                yield return null;
            }
            float lasted = Time.time - started;
            if (arms != null) { arms.Started -= onArm; arms.Landed -= onLanded; }
            bool arrived = Phase == VoyagePhase.Arrived;
            yield return AutoTest.Until(() => payout.Visible, RunFlow.SunkPayoutDelaySeconds + 3f);
            if (Take.On) yield return AutoTest.Until(() => Time.time - started >= Take.FilmSeconds, Take.FilmSeconds);   // as long as its clip, to the frame
            else yield return new WaitForSeconds(4f);   // the payout, long enough to read
            hand.Done = true;
            rampFilming = false;
            if (Take.On) ReportTake(t, hand);
            t.Report("voyageLastedS", lasted, 20f, Ramp.FirstSeconds + 3f);
            t.Report("arrived", arrived ? 1f : 0f);   // a number: a crew may sink, and that is a film too
            t.Report("busyFromS", float.IsNaN(began[1]) ? -1f : began[1]);   // take 4 starts past it
            t.Report("badFromS", float.IsNaN(began[2]) ? -1f : began[2]);
            t.Report("sprintFromS", float.IsNaN(began[3]) ? -1f : began[3]);
            t.Report("firstLeakS", float.IsNaN(firstLeak) ? -1f : firstLeak);
            t.Report("armCameS", float.IsNaN(armAt) ? -1f : armAt);
            t.Report("armLandings", landed);
            t.Report("worstFlood01", worst);
            t.Report("seasThatHit", SeaBursts.Instance != null ? SeaBursts.Instance.Slams : -1);
            t.Report("mostLeaksAtOnce", mostLeaks);
            t.Report("mostTroublesAtOnce", mostTroubles);
            t.Report("shareOfTheTimeWithTwoTroubles", twoOrMore / Mathf.Max(1f, lasted));
            t.Report("holesPatchedByTheHost", hand.Patched);
            t.Report("bucketsByTheHost", hand.Bailed);
            t.Report("turnsAtTheWheelByTheHost", hand.Steered);
            t.Report("wheelChangedHands", Helm.Instance != null ? Helm.Instance.Grabs : 0);
            t.Report("nibblersThrownByTheHost", hand.Thrown);
            t.Report("punchesByTheHost", hand.Punches);
            t.Report("timesTheHostFellIn", hand.Dunkings);
            yield return AutoTest.Until(() => rampWritten, 60f);
            t.Report("framesWritten", rampWritten);
            t.Report("filmFps", rampTimes.Count > 1 ? (float)(rampTimes.Count / rampTimes[rampTimes.Count - 1]) : 0f, 18f);
            t.Report("soundHeard", ears.Peak, 0.01f);
        }

        IEnumerator RampCrew(AutoTest t, int n)
        {
            PlayAsAPerson();
            AudioListener.volume = 0f;   // one window's sound is enough
            Application.targetFrameRate = 40;
            yield return JoinUntilIn(60f, 3f);
            t.Report("connected", session.InSession);
            if (!session.InSession) yield break;
            yield return AutoTest.Until(() => AtTavernSpot(player), 5f);
            yield return new WaitForSeconds(0.5f * n);
            yield return SignAtBoard();
            yield return AutoTest.Until(() => Phase == VoyagePhase.Sailing, 90f);
            t.Report("castOff", Phase == VoyagePhase.Sailing);
            var hand = new DeckHand(player, carry, session, players, props, 100 + 17 * n + (Environment.TickCount & 0xffff),
                n == 1 ? DeckHand.Part.Captain : n == 2 ? DeckHand.Part.Diver : n == 3 ? DeckHand.Part.Bailer : DeckHand.Part.Any);
            t.StartCoroutine(hand.Move());
            t.StartCoroutine(hand.Live());
            yield return AutoTest.Until(() => !session.InSession, Ramp.FirstSeconds + 90f);   // the host's window closes at the end
            hand.Done = true;
            t.Report("holesPatched", hand.Patched);
            t.Report("bucketsTipped", hand.Bailed);
            t.Report("nibblersThrown", hand.Thrown);
            t.Report("punches", hand.Punches);
            t.Report("timesFellIn", hand.Dunkings);
        }

        // ---- the film --------------------------------------------------------------------------------------------

        readonly List<double> rampTimes = new List<double>();   // each frame's time in the film, seconds
        bool rampFilming, rampWritten;

        // What this window shows, until rampFilming is false: read here, encoded and written off the main thread through a few
        // reused buffers (at most RampFramesWaiting of them; past that a frame is skipped, and the one before it lasts longer).
        IEnumerator RampRecord(string dir, EarRecorder ears)
        {
            Directory.CreateDirectory(dir);
            rampTimes.Clear();
            rampWritten = false;
            rampFilming = true;
            var free = new ConcurrentBag<byte[]>();
            int buffers = 0, failed = 0;
            var writes = new List<Task>();
            var endOfFrame = new WaitForEndOfFrame();
            yield return endOfFrame;
            double began = Time.realtimeSinceStartupAsDouble, next = 0.0;
            ears.Begin();
            while (rampFilming)
            {
                double at = Time.realtimeSinceStartupAsDouble - began;
                if (at >= next)
                {
                    byte[] pixels = null;
                    bool room = free.TryTake(out pixels) || buffers < RampFramesWaiting;
                    if (room)
                    {
                        next = Math.Max(next + 1.0 / RampFilmFps, at - 0.5 / RampFilmFps);
                        Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
                        var data = shot.GetPixelData<byte>(0);
                        if (pixels == null || pixels.Length != data.Length) { if (pixels == null) buffers++; pixels = new byte[data.Length]; }
                        data.CopyTo(pixels);
                        var format = shot.graphicsFormat;
                        uint width = (uint)shot.width, height = (uint)shot.height;
                        UnityEngine.Object.Destroy(shot);
                        string path = Path.Combine(dir, rampTimes.Count.ToString("00000", CultureInfo.InvariantCulture) + ".jpg");
                        rampTimes.Add(at);
                        writes.Add(Task.Run(() =>
                        {
                            try { File.WriteAllBytes(path, ImageConversion.EncodeArrayToJPG(pixels, format, width, height, 0, 85)); }
                            catch (Exception) { System.Threading.Interlocked.Increment(ref failed); }
                            free.Add(pixels);
                        }));
                    }
                }
                yield return endOfFrame;
            }
            ears.End(Path.Combine(dir, "sound.wav"));
            yield return AutoTest.Until(() => writes.TrueForAll(w => w.IsCompleted), 50f);
            var list = new System.Text.StringBuilder("ffconcat version 1.0\n");
            for (int i = 0; i < rampTimes.Count; i++)
            {
                double length = i + 1 < rampTimes.Count ? rampTimes[i + 1] - rampTimes[i] : 1.0 / RampFilmFps;
                list.Append("file '").Append(i.ToString("00000", CultureInfo.InvariantCulture)).Append(".jpg'\nduration ")
                    .Append(length.ToString("0.00000", CultureInfo.InvariantCulture)).Append('\n');
            }
            File.WriteAllText(Path.Combine(dir, "frames.txt"), list.ToString());
            rampWritten = rampTimes.Count > 0 && failed == 0 && writes.TrueForAll(w => w.IsCompleted);
        }
    }

    // Everything this window plays, kept as it is mixed (it sits on the camera, beside the listener, and changes nothing), and
    // written as a 16-bit WAV. Begin and End are the main thread's; the mix arrives on the sound thread.
    sealed class EarRecorder : MonoBehaviour
    {
        readonly ConcurrentQueue<float[]> heard = new ConcurrentQueue<float[]>();
        volatile bool on;
        volatile int channels = 2;
        int rate;

        public float Peak { get; private set; }

        void Awake() => rate = AudioSettings.outputSampleRate;

        public void Begin() => on = true;

        void OnAudioFilterRead(float[] data, int mixChannels)
        {
            if (!on) return;
            channels = mixChannels;
            heard.Enqueue((float[])data.Clone());
        }

        public void End(string path)
        {
            on = false;
            long samples = 0;
            foreach (var block in heard) samples += block.Length;
            using (var w = new BinaryWriter(File.Create(path)))
            {
                int bytes = (int)(samples * 2);
                w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + bytes); w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                w.Write(16); w.Write((short)1); w.Write((short)channels); w.Write(rate); w.Write(rate * channels * 2);
                w.Write((short)(channels * 2)); w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(bytes);
                while (heard.TryDequeue(out float[] block))
                    foreach (float v in block)
                    {
                        Peak = Mathf.Max(Peak, Mathf.Abs(v));
                        w.Write((short)(Mathf.Clamp(v, -1f, 1f) * short.MaxValue));
                    }
            }
        }
    }
}
