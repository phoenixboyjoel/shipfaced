using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // menu-film (single window, dinghy, run flow): the menus gone through as a person would with the keyboard, filmed with the
    // game's own sound for a person to judge: the signs, the settings card, the join board with a code typed (one letter wrong
    // and put right), then hosting, a look at the floor board beside the door and a few steps to it (the corner slate goes up),
    // a look across at the bar (it comes back) and on through the room to the notice board. tools/film-menus.ps1 starts it
    // and makes the film; it is not one of the rows of `all`. The keys go through the same Picker a player's do. The code is a made-up one, the join board is drawn as with Steam running, and
    // Steam is not touched. Every setting is put back.
    // Frames go to <player folder>/menu-film/NNNNN.jpg at up to 30 a second of real time, with frames.txt (an ffmpeg concat list
    // that keeps each frame's real length) and sound.wav, which starts with the first frame. (The recorder is the voyage film's,
    // RunScenarios.RampFilm.cs on feel/ramp: make them one when both are in main.)
    sealed class MenuFilm
    {
        const string Code = "K7MQX";
        const float Fps = 30f;
        const int FramesWaiting = 45;
        const float Pace = 1.55f;        // every pause this much longer than written below: unhurried, about a minute in all

        readonly NetSession session;
        readonly RunFlow run;
        readonly MenuScreen menu;
        readonly System.Random dice = new System.Random(4);      // the same uneven hand every time

        public MenuFilm(NetSession session, RunFlow run, MenuScreen menu)
        {
            this.session = session;
            this.run = run;
            this.menu = menu;
        }

        public static void Register(Func<MenuFilm> get) =>
            AutoTest.Register("menu-film", DinghyScenarios.Scene, t => get().Film(t), runFlow: true);

        IEnumerator Film(AutoTest t)
        {
            PlayerController player = run.Player;
            string settingsBefore = Settings();
            VoicePanel.ForPicture = true;
            VoyageHud.CodeForPicture = Code;
            bool shown = GameSettings.ShowCode;
            float slosh = GameSettings.SloshExaggeration, voices = GameSettings.VoiceVolume;
            WobbleComfort wobble = GameSettings.Wobble;
            // Room on either side of what the film moves, whatever this PC has saved.
            GameSettings.ShowCode = true;
            GameSettings.SloshExaggeration = 2f;
            GameSettings.VoiceVolume = 1f;
            GameSettings.Wobble = WobbleComfort.Full;
            string mic = GameSettings.MicDevice;
            GameSettings.MicDevice = "";              // its name is nobody's business
            GameSettings.Saving = false;               // a click on Close, or the window shut half way, leaves this PC's alone
            menu.TypeForPicture("");                   // nor is the last code really joined
            menu.DrawAsWithSteam(true);
            yield return new WaitForSecondsRealtime(1f);

            var ears = player.Rig.gameObject.AddComponent<Ears>();
            string dir = Path.Combine(Path.GetDirectoryName(Application.dataPath), "menu-film");
            t.StartCoroutine(Record(dir, ears));

            // The front: down the signs, and into the settings.
            yield return Wait(1.6f);
            yield return Steps(2, 0.45f);
            yield return Wait(0.5f);
            yield return Press();
            yield return Wait(1.2f);
            t.Report("settingsOpened", run.SettingsOpen);

            // The card: more slosh and back, a circle moved and back, down through the voice page, and closed.
            yield return Steps(1, 0.4f);
            yield return Sides(4, 1);
            yield return Wait(0.5f);
            yield return Sides(4, -1);
            yield return Wait(0.3f);
            yield return Steps(3, 0.4f);
            yield return Sides(1, 1);
            yield return Wait(0.6f);
            yield return Sides(1, -1);
            yield return Wait(0.3f);
            yield return Steps(5, 0.3f);
            yield return Sides(2, 1);
            yield return Wait(0.3f);
            yield return Sides(2, -1);
            yield return Wait(0.3f);
            yield return Steps(1, 0.4f);
            t.Report("settingsMovedAndBack", Mathf.Approximately(GameSettings.SloshExaggeration, 2f) && Mathf.Approximately(GameSettings.VoiceVolume, 1f) && GameSettings.Wobble == WobbleComfort.Full);
            GameSettings.ShowCode = shown;
            GameSettings.SloshExaggeration = slosh;
            GameSettings.VoiceVolume = voices;
            GameSettings.Wobble = wobble;
            GameSettings.MicDevice = mic;
            t.Report("settingsPutBack", Settings() == settingsBefore);
            yield return Press();
            GameSettings.ShowCode = true;
            yield return Wait(0.9f);
            t.Report("settingsClosed", !run.SettingsOpen);

            // Up one sign to Join: the code, with a slip put right.
            yield return Steps(-1, 0.4f);
            yield return Wait(0.3f);
            yield return Press();
            yield return Wait(1.1f);
            string typed = "";
            foreach (char ch in "K7N")
            {
                menu.TypeForPicture(typed += ch);
                yield return Wait(0.32f);
            }
            yield return Wait(0.5f);
            menu.TypeForPicture(typed = "K7");
            yield return Wait(0.35f);
            foreach (char ch in "MQX")
            {
                menu.TypeForPicture(typed += ch);
                yield return Wait(0.3f);
            }
            yield return Wait(1.8f);
            t.Report("codeTyped", menu.TypedCode == Code);
            yield return Steps(1, 0.5f);
            yield return Press();
            yield return Wait(1f);

            // Host: the tavern. The floor board stands to the left, in view on coming in, so the slate is already up: a look at it
            // first, a few steps to it, and time to read it.
            menu.DrawAsWithSteam(false);
            yield return Press();
            yield return AutoTest.Until(() => session.InSession, 5f);
            t.Report("hosting", session.InSession);
            if (!session.InSession) { filming = false; yield break; }
            var hud = run.GetComponent<VoyageHud>();
            Vector3 room = TavernBuilder.Origin, board = room + TavernBuilder.FloorBoardAt;
            yield return Wait(0.6f);
            t.Report("slateUpOnArriving", hud.SlateHidden);          // the floor board shows the code already
            yield return Look(player, board + Vector3.up * 0.63f, 0.9f);
            yield return Wait(0.7f);
            // Straight at it, so it stays in the middle of the view, and a stop a couple of steps short.
            Vector3 back = player.transform.position - board;
            back.y = 0f;
            yield return Walk(player, board + back.normalized * 1.75f);
            yield return Look(player, board + Vector3.up * 0.63f, 0.5f);
            yield return Wait(2.3f);
            t.Report("slateUpAtTheFloorBoard", hud.SlateHidden);

            // The bar, across the room: the slate is back.
            yield return Look(player, room + new Vector3(-5.5f, 1.3f, -0.6f), 1.5f);
            yield return Wait(1.7f);
            t.Report("slateDownAtTheBar", !hud.SlateHidden);

            // On into the room (far enough that the floor board is behind on turning), then to the notice board: the slate stays.
            yield return Walk(player, room + new Vector3(-1.3f, 0f, 1.4f));
            Vector3 notice = new Vector3(TavernBuilder.BoardCentre.x, room.y, TavernBuilder.BoardCentre.z + 2f);
            yield return Look(player, notice + Vector3.up * 1.5f, 1.2f);
            yield return Walk(player, notice);
            yield return Look(player, TavernBuilder.BoardCentre, 0.6f);
            yield return Wait(1.9f);
            t.Report("slateBack", !hud.SlateHidden);

            filming = false;
            GameSettings.ShowCode = shown;
            VoicePanel.ForPicture = false;
            VoyageHud.CodeForPicture = null;
            yield return AutoTest.Until(() => written, 60f);
            t.Report("framesWritten", written);
            t.Report("filmFps", times.Count > 1 ? (float)(times.Count / times[times.Count - 1]) : 0f, 18f);
            t.Report("soundHeard", ears.Peak, 0.001f);
            t.Report("steamNeverInitialised", !SteamLobby.InitialisedThisProcess);
        }

        // ---- the hand ---------------------------------------------------------------------------------------

        static string Settings() => string.Join(" ", GameSettings.HorizonLock01, GameSettings.SloshExaggeration, GameSettings.Fov, GameSettings.CameraShake,
            GameSettings.Wobble, GameSettings.ShowCode, GameSettings.PushToTalk, GameSettings.VoiceVolume, CrewVoice.Instance.TryMyself);

        // About this long, never twice the same.
        WaitForSecondsRealtime Wait(float seconds) => new WaitForSecondsRealtime(seconds * Pace * (0.85f + 0.4f * (float)dice.NextDouble()));

        IEnumerator Steps(int many, float each)
        {
            for (int i = 0; i < Mathf.Abs(many); i++)
            {
                menu.Hand.Step(many > 0 ? 1 : -1);
                yield return Wait(each);
            }
        }

        IEnumerator Sides(int many, int way)
        {
            for (int i = 0; i < many; i++)
            {
                menu.Hand.Side(way);
                yield return Wait(0.16f);
            }
        }

        IEnumerator Press()
        {
            menu.Hand.Press();
            yield return Wait(0.2f);
        }

        // The head turns to a point: slow, fast, slow.
        static IEnumerator Look(PlayerController player, Vector3 at, float seconds)
        {
            float yaw = player.Yaw, pitch = player.Pitch;
            player.LookAt(at);
            float yawTo = yaw + Mathf.DeltaAngle(yaw, player.Yaw), pitchTo = player.Pitch;
            for (float s = 0f; s < seconds; s += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, s / seconds);
                player.Yaw = Mathf.Lerp(yaw, yawTo, k);
                player.Pitch = Mathf.Lerp(pitch, pitchTo, k);
                yield return null;
            }
            player.Yaw = yawTo;
            player.Pitch = pitchTo;
        }

        // Forward to a point on the floor, the way it is on being kept in the middle of the view.
        static IEnumerator Walk(PlayerController player, Vector3 to)
        {
            float pace = 0f;
            for (float s = 0f; s < 7f; s += Time.deltaTime)
            {
                Vector3 way = to - player.transform.position;
                way.y = 0f;
                if (way.magnitude < 0.25f) break;
                pace = Mathf.MoveTowards(pace, Mathf.Clamp(way.magnitude, 0.35f, 0.85f), 2.5f * Time.deltaTime);
                player.Yaw = Mathf.MoveTowardsAngle(player.Yaw, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, 120f * Time.deltaTime);
                player.MoveInput = new Vector3(0f, 0f, pace);
                yield return null;
            }
            player.MoveInput = Vector3.zero;
        }

        // ---- the film ---------------------------------------------------------------------------------------

        readonly List<double> times = new List<double>();      // each frame's time in the film, seconds
        bool filming, written;

        // What this window shows, until filming is false: read here, encoded and written off the main thread through a few reused
        // buffers (at most FramesWaiting of them; past that a frame is skipped, and the one before it lasts longer).
        IEnumerator Record(string dir, Ears ears)
        {
            Directory.CreateDirectory(dir);
            times.Clear();
            written = false;
            filming = true;
            var free = new ConcurrentBag<byte[]>();
            int buffers = 0, failed = 0;
            var writes = new List<Task>();
            var endOfFrame = new WaitForEndOfFrame();
            yield return endOfFrame;
            double began = Time.realtimeSinceStartupAsDouble, next = 0.0;
            ears.Begin();
            while (filming)
            {
                double at = Time.realtimeSinceStartupAsDouble - began;
                if (at >= next && (free.TryTake(out byte[] pixels) || buffers < FramesWaiting))
                {
                    next = Math.Max(next + 1.0 / Fps, at - 0.5 / Fps);
                    Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
                    var data = shot.GetPixelData<byte>(0);
                    if (pixels == null) buffers++;
                    if (pixels == null || pixels.Length != data.Length) pixels = new byte[data.Length];
                    data.CopyTo(pixels);
                    var format = shot.graphicsFormat;
                    uint width = (uint)shot.width, height = (uint)shot.height;
                    UnityEngine.Object.Destroy(shot);
                    string path = Path.Combine(dir, times.Count.ToString("00000", CultureInfo.InvariantCulture) + ".jpg");
                    times.Add(at);
                    writes.Add(Task.Run(() =>
                    {
                        try { File.WriteAllBytes(path, ImageConversion.EncodeArrayToJPG(pixels, format, width, height, 0, 90)); }
                        catch (Exception) { Interlocked.Increment(ref failed); }
                        free.Add(pixels);
                    }));
                }
                yield return endOfFrame;
            }
            ears.End(Path.Combine(dir, "sound.wav"));
            yield return AutoTest.Until(() => writes.TrueForAll(w => w.IsCompleted), 50f);
            var list = new StringBuilder("ffconcat version 1.0\n");
            for (int i = 0; i < times.Count; i++)
            {
                double length = i + 1 < times.Count ? times[i + 1] - times[i] : 1.0 / Fps;
                list.Append("file '").Append(i.ToString("00000", CultureInfo.InvariantCulture)).Append(".jpg'\nduration ")
                    .Append(length.ToString("0.00000", CultureInfo.InvariantCulture)).Append('\n');
            }
            File.WriteAllText(Path.Combine(dir, "frames.txt"), list.ToString());
            written = times.Count > 0 && failed == 0 && writes.TrueForAll(w => w.IsCompleted);
        }

        // Everything this window plays, kept as it is mixed (it sits on the camera, beside the listener, and changes nothing),
        // and written as a 16-bit WAV. Begin and End are the main thread's; the mix arrives on the sound thread.
        sealed class Ears : MonoBehaviour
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
}
