// THROWAWAY SPIKE. Batch entry points: SpikeBuild.Setup then SpikeBuild.Build.
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SpikeBuild
{
    const string ScenePath = "Assets/Scenes/Spike.unity";

    public static void Setup()
    {
        // Legacy input manager, so the spike can use Input.GetKey without the Input System package.
        var all = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
        if (all != null && all.Length > 0)
        {
            var so = new SerializedObject(all[0]);
            var prop = so.FindProperty("activeInputHandler");
            if (prop != null)
            {
                prop.intValue = 0;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        PlayerSettings.companyName = "Phoenix Feather Studios";
        PlayerSettings.productName = "Shipfaced Spike B";
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);

        Directory.CreateDirectory("Assets/Scenes");
        Directory.CreateDirectory("Assets/Resources/Mats");
        AssetDatabase.Refresh();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        Std("Deck", new Color(0.62f, 0.45f, 0.27f));
        Std("Rail", new Color(0.45f, 0.30f, 0.18f));
        Std("Crate", new Color(0.85f, 0.70f, 0.40f));
        Std("Held", new Color(0.95f, 0.80f, 0.15f));
        Std("Avatar", new Color(0.60f, 0.25f, 0.70f));
        Std("Hand", new Color(0.95f, 0.30f, 0.30f));

        AssetDatabase.SaveAssets();
        Debug.Log("SPIKE_SETUP_DONE");
    }

    static void Save(Material m, string name)
    {
        string path = "Assets/Resources/Mats/" + name + ".mat";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(m, path);
    }

    static void Std(string name, Color c)
    {
        var sh = Shader.Find("Standard");
        if (sh == null) throw new System.Exception("Standard shader not found");
        var m = new Material(sh);
        m.color = c;
        m.SetFloat("_Glossiness", 0.1f);
        Save(m, name);
    }

    public static void Build()
    {
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Builds/SpikeB/ShipfacedSpikeB.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development, // FishNet only simulates lag in development builds
        };
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("SPIKE_BUILD_RESULT " + report.summary.result + " errors=" + report.summary.totalErrors);
        if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
