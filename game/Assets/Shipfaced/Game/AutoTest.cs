using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace Shipfaced.Game
{
    // Scripted scenarios for the built player, driven by tools/unity.ps1.
    //   single window: Shipfaced.exe -autotest <scenario>
    //   paired:        Shipfaced.exe -host -autotest <scenario>  and  Shipfaced.exe -join <ip> -autotest <scenario>
    // Each scenario declares the scene it needs when it registers, so the command line never has to name one.
    // Results go to <build folder>/selftest/<scenario>-<role>.json (role solo, host or joiner).
    // Screenshots go beside them as <name>.png (solo) or <role>-<name>.png (paired).
    // The run passes when every value is true or a number and loggedErrors is 0.
    public sealed class AutoTest : MonoBehaviour
    {
        public const float TimeoutSeconds = 80f; // unity.ps1 pair kills both players at 90 s
        // -timeout n on the command line (unity.ps1 -TimeoutSec n) gives a scenario that legitimately needs longer its own
        // limit; unity.ps1 then kills the players n + 10 s after they start.
        public static float Timeout
        {
            get
            {
                string v = Arg("-timeout");
                return v != null && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float s) && s > 0f ? s : TimeoutSeconds;
            }
        }

        static readonly Dictionary<string, Func<AutoTest, IEnumerator>> scenarios = new Dictionary<string, Func<AutoTest, IEnumerator>>();
        static readonly Dictionary<string, string> scenes = new Dictionary<string, string>();
        static int loggedErrors;
        // Errors, exceptions and asserts logged so far in this process (what the report's loggedErrors will count).
        internal static int LoggedErrors => loggedErrors;

        readonly List<KeyValuePair<string, string>> results = new List<KeyValuePair<string, string>>();
        string outDir;
        float deadline;
        bool finished;

        // Frame times, a measurement for reading a failure afterwards, never a pass or fail key. A frame's length is the
        // real time from this object's Update in one frame to its Update in the next. Time.unscaledDeltaTime is not used:
        // in this player it did not show a 1.2 s Thread.Sleep inside a scenario (it read 0.044 s for that frame) and read
        // 0.145 s for a frame that took 0.016 s by the clock. The first frame measured is the one after the first Update
        // that follows the body's first step, so the frame that built the scene (Boot's Awake) and drew the first picture is
        // left out. It stops at Finish.
        const float SlowFrameSeconds = 0.1f;
        const int SlowFrameLogLines = 40;
        int bodyStartFrame = -1;
        double lastUpdateAt = -1.0;
        float maxFrameSeconds;
        int slowFrames;

        public string Scenario { get; private set; }
        public string Role { get; private set; }
        public bool IsHost => Role == "host";
        public bool IsJoiner => Role == "joiner";

        public string OutputDir => outDir;

        // Register before Start of the frame the scene loads (Awake is fine); a later Register replaces an earlier one.
        // scene names the scene the scenario runs in; Boot builds it when the scenario is launched (see SceneToBuild).
        // runFlow: the scenario plays through the game's own flow (menu, dock, voyage, payout; RunFlow) and starts at the
        // menu. Without it the window skips straight into a session at the dock (-host / -join) and the flow stays passive,
        // so the scenario drives the hull, the sea and the Nibblers itself.
        public static void Register(string scenario, string scene, Func<AutoTest, IEnumerator> body, bool runFlow = false)
        {
            scenarios[scenario] = body;
            scenes[scenario] = scene;
            if (runFlow) runFlowScenarios.Add(scenario); else runFlowScenarios.Remove(scenario);
        }

        static readonly HashSet<string> runFlowScenarios = new HashSet<string>();

        // Whether the game runs its own flow: always without -autotest, and for scenarios registered with runFlow.
        public static bool RunFlowActive
        {
            get
            {
                string scenario = Arg("-autotest");
                return scenario == null || runFlowScenarios.Contains(scenario);
            }
        }

        // The scene to build: the declared scene of the -autotest scenario, else the value of -scene, else fallback.
        public static string SceneToBuild(string fallback)
        {
            string scenario = Arg("-autotest");
            if (scenario != null && scenes.TryGetValue(scenario, out string scene)) return scene;
            return Arg("-scene") ?? fallback;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void CountErrors()
        {
            loggedErrors = 0;
            Application.logMessageReceived -= OnLog;
            Application.logMessageReceived += OnLog;
        }

        static void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) loggedErrors++;
        }

        // Does nothing unless the command line has -autotest <scenario>.
        public static void StartFromCommandLine()
        {
            string scenario = null, role = "solo";
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-autotest" && i + 1 < args.Length) scenario = args[i + 1];
                else if (args[i] == "-host") role = "host";
                else if (args[i] == "-join") role = "joiner";
            }
            if (scenario == null) return;
            new GameObject("AutoTest").AddComponent<AutoTest>().Begin(scenario, role);
        }

        // The value after a command-line switch, or null when the switch is absent.
        public static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

        // Yields frames until the condition holds or the timeout (real time) runs out; read the condition again afterwards.
        public static IEnumerator Until(Func<bool> condition, float timeoutSeconds)
        {
            float end = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        }

        // As Until, but the timeout counts game time (Time.time), for waits on something the game counts in its own clock (a
        // swim back, a jam, a rest, a struggle): on a slow run, where frames pass the maximum delta time and game time falls
        // behind real time, the wait does not run out while the thing waited for is still on schedule. If game time stalled
        // altogether, only the scenario's own overall timeout (real time, AutoTest.Timeout) would end it.
        public static IEnumerator UntilGameTime(Func<bool> condition, float timeoutSeconds)
        {
            float end = Time.time + timeoutSeconds;
            while (!condition() && Time.time < end) yield return null;
        }

        public void Report(string key, bool ok) => Set(key, ok ? "true" : "false");

        // With min or max given, also writes <key>_ok, true when the value lies inside [min, max].
        public void Report(string key, float value, float min = float.NegativeInfinity, float max = float.PositiveInfinity)
        {
            bool finite = !float.IsNaN(value) && !float.IsInfinity(value);
            Set(key, finite ? value.ToString("R", CultureInfo.InvariantCulture) : "null");
            if (!float.IsNegativeInfinity(min) || !float.IsPositiveInfinity(max))
                Report(key + "_ok", finite && value >= min && value <= max);
        }

        public IEnumerator Shot(string name)
        {
            string file = Role == "solo" ? name : Role + "-" + name;
            yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, file + ".png"));
            yield return null;
            yield return null;
        }

        void Begin(string scenario, string role)
        {
            Scenario = scenario;
            Role = role;
            outDir = Path.Combine(Path.GetDirectoryName(Application.dataPath), "selftest");
            Directory.CreateDirectory(outDir);
            deadline = Time.realtimeSinceStartup + Timeout;
            if (!scenarios.TryGetValue(scenario, out var body))
            {
                Debug.Log("AutoTest: no scenario named " + scenario);
                Report("scenarioRegistered", false);
                Finish(false);
                return;
            }
            StartCoroutine(Run(body));
        }

        // Steps the body by hand so an exception ends the run with completed=false instead of hanging.
        IEnumerator Run(Func<AutoTest, IEnumerator> body)
        {
            IEnumerator steps = body(this);
            bodyStartFrame = Time.frameCount;
            while (true)
            {
                object current;
                try
                {
                    if (!steps.MoveNext()) break;
                    current = steps.Current;
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    Finish(false);
                    yield break;
                }
                yield return current;
            }
            Finish(true);
        }

        void Update()
        {
            if (!finished) CountFrame();
            if (finished || Time.realtimeSinceStartup < deadline) return;
            Debug.Log("AutoTest: " + Scenario + " timed out after " + Timeout + " s");
            StopAllCoroutines();
            Finish(false);
        }

        // Keeps the longest frame and the count of frames over 0.1 s, and logs each slow frame (at most 40 lines a run) with
        // its length and the UTC time to the millisecond. A plain log line, so it never counts in loggedErrors.
        void CountFrame()
        {
            if (bodyStartFrame < 0 || Time.frameCount <= bodyStartFrame) return;
            double now = Time.realtimeSinceStartupAsDouble;
            double last = lastUpdateAt;
            lastUpdateAt = now;
            if (last < 0.0) return;
            float dt = (float)(now - last);
            if (dt > maxFrameSeconds) maxFrameSeconds = dt;
            if (dt <= SlowFrameSeconds) return;
            slowFrames++;
            if (slowFrames <= SlowFrameLogLines)
                Debug.Log("AutoTest: a frame took " + dt.ToString("0.000", CultureInfo.InvariantCulture) + " s, ending at "
                    + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) + " UTC");
        }

        void Set(string key, string json)
        {
            int i = results.FindIndex(r => r.Key == key);
            var entry = new KeyValuePair<string, string>(key, json);
            if (i >= 0) results[i] = entry; else results.Add(entry);
        }

        void Finish(bool completed)
        {
            if (finished) return;
            finished = true;
            // Measurements with no range: plain numbers, which never fail a row.
            Report("maxFrameS", maxFrameSeconds);
            Report("framesOver100ms", slowFrames);
            Report("completed", completed);
            Set("loggedErrors", loggedErrors.ToString(CultureInfo.InvariantCulture));

            var sb = new StringBuilder("{\n");
            for (int i = 0; i < results.Count; i++)
            {
                string key = results[i].Key.Replace("\\", "\\\\").Replace("\"", "\\\"");
                sb.Append("  \"").Append(key).Append("\": ").Append(results[i].Value).Append(i < results.Count - 1 ? ",\n" : "\n");
            }
            sb.Append("}\n");
            File.WriteAllText(Path.Combine(outDir, Scenario + "-" + Role + ".json"), sb.ToString());

            bool pass = loggedErrors == 0 && !results.Exists(r => r.Value == "false" || r.Value == "null");
            Debug.Log("AUTOTEST_DONE " + Scenario + " " + Role + " pass=" + pass);
            Application.Quit(pass ? 0 : 2);
        }
    }
}
