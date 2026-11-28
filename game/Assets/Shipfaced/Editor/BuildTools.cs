using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Shipfaced.EditorTools
{
    // Batch entry points, run through tools/unity.ps1. Setup is idempotent: it updates existing assets
    // in place so their GUIDs, and every reference to them, survive a re-run.
    public static class BuildTools
    {
        const string Root = "Assets/Shipfaced";
        const string ScenePath = Root + "/Scenes/Boot.unity";
        const string MatDir = Root + "/Resources/Mats";
        const string PalettePath = Root + "/Art/sf_palette.png";   // written by tools/art.ps1 build
        const string PipelinePath = Root + "/Settings/ShipfacedURP.asset";
        const string RendererPath = Root + "/Settings/ShipfacedURP_Renderer.asset";
        const string PlayerPath = "Builds/Shipfaced/Shipfaced.exe";
        const string LitShader = "Universal Render Pipeline/Lit";
        const string UnlitShader = "Universal Render Pipeline/Unlit";
        const string OceanShader = "Shipfaced/Ocean";
        const string BilgeShader = "Shipfaced/Bilge";
        const string OceanArtShader = "Shipfaced/OceanArt";
        const string SkyArtShader = "Shipfaced/SkyArt";
        const string BoardTextShader = "Shipfaced/BoardText";
        const string PostDataPath = "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset";

        public static void Setup()
        {
            ConfigurePlayer();
            AssignPipeline(TunePipeline(CreatePipeline()));
            CreateMaterials();
            CreatePalette();
            ConfigureCrewTextures();
            CreateBootScene();
            AssetDatabase.SaveAssets();
            Debug.Log("SHIPFACED_SETUP_DONE");
        }

        public static void Build()
        {
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = PlayerPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development, // FishNet only simulates lag in development builds
            };
            BuildReport report = BuildPipeline.BuildPlayer(opts);
            Debug.Log("SHIPFACED_BUILD_RESULT " + report.summary.result + " errors=" + report.summary.totalErrors);
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        static void ConfigurePlayer()
        {
            // Legacy input manager (0), so gameplay code can use UnityEngine.Input without the Input System package.
            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            var so = new SerializedObject(settings[0]);
            var handler = so.FindProperty("activeInputHandler") ?? throw new Exception("activeInputHandler not found");
            handler.intValue = 0;
            so.ApplyModifiedPropertiesWithoutUndo();

            PlayerSettings.companyName = "Phoenix Feather Studios";
            PlayerSettings.productName = "Shipfaced";
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.colorSpace = ColorSpace.Linear; // URP convention
            // Without it PhysX patch friction can exceed the material's coefficient, so a 0.15 prop would not slide on a
            // rocking deck that should move it.
            var dynamics = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset")[0]);
            var patch = dynamics.FindProperty("m_ImprovedPatchFriction") ?? throw new Exception("m_ImprovedPatchFriction not found");
            patch.boolValue = true;
            dynamics.ApplyModifiedPropertiesWithoutUndo();
        }

        static UniversalRenderPipelineAsset CreatePipeline()
        {
            EnsureFolder(Path.GetDirectoryName(PipelinePath));
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline != null) return pipeline;

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, RendererPath);
            }
            pipeline = UniversalRenderPipelineAsset.Create(renderer);
            AssetDatabase.CreateAsset(pipeline, PipelinePath);
            return pipeline;
        }

        // Shadow and edge quality, and the data post-processing needs. Applied on every setup, to a new asset or an old one.
        // Soft shadows over a short distance in four cascades, the first ending 3 m from the eye so what is at a player's
        // feet gets the finest map (the deck is 6 m long; nothing past 30 m casts a shadow that matters), filtered at the
        // high setting; 4x MSAA for the hard edges of flat-shaded models. Post-processing itself is switched on per camera by
        // Game/SceneLook.cs, and only for the art look.
        static UniversalRenderPipelineAsset TunePipeline(UniversalRenderPipelineAsset pipeline)
        {
            var so = new SerializedObject(pipeline);
            Set(so, "m_SoftShadowsSupported", 1);
            Set(so, "m_MainLightShadowmapResolution", 4096);
            Set(so, "m_ShadowCascadeCount", 4);
            Set(so, "m_SoftShadowQuality", 3);
            var split = so.FindProperty("m_Cascade4Split") ?? throw new Exception("m_Cascade4Split not found");
            split.vector3Value = new Vector3(0.1f, 0.25f, 0.5f);
            Set(so, "m_MSAA", 4);
            var distance = so.FindProperty("m_ShadowDistance") ?? throw new Exception("m_ShadowDistance not found");
            distance.floatValue = 30f;
            // The tavern's lanterns cast shadows (point lights, six faces each, in one atlas).
            Set(so, "m_AdditionalLightShadowsSupported", 1);
            Set(so, "m_AdditionalLightsShadowmapResolution", 2048);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);

            // Forward+: no limit on the lights an object takes (Forward's per-object limit would leave the tavern's big
            // floor and walls lit by only some of its eight lanterns). URP's RenderingMode.ForwardPlus is 2.
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath) ?? throw new Exception("renderer asset not found");
            var post = AssetDatabase.LoadAssetAtPath<PostProcessData>(PostDataPath) ?? throw new Exception(PostDataPath + " not found");
            if (renderer.postProcessData != post || renderer.renderingMode != UnityEngine.Rendering.Universal.RenderingMode.ForwardPlus)
            {
                renderer.postProcessData = post;
                renderer.renderingMode = UnityEngine.Rendering.Universal.RenderingMode.ForwardPlus;
                EditorUtility.SetDirty(renderer);
            }
            return pipeline;
        }

        static void Set(SerializedObject so, string name, int value)
        {
            var p = so.FindProperty(name) ?? throw new Exception(name + " not found");
            p.intValue = value;
        }

        // Without this on Graphics and on every Quality level, URP materials render magenta.
        static void AssignPipeline(UniversalRenderPipelineAsset pipeline)
        {
            GraphicsSettings.defaultRenderPipeline = pipeline;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.count; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipeline;
            }
            QualitySettings.SetQualityLevel(current, false);

            if (GraphicsSettings.defaultRenderPipeline != pipeline) throw new Exception("Graphics pipeline not assigned");
            for (int i = 0; i < QualitySettings.count; i++)
                if (QualitySettings.GetRenderPipelineAssetAt(i) != pipeline)
                    throw new Exception("Quality level " + QualitySettings.names[i] + " has no URP asset");
            EditorUtility.SetDirty(pipeline);
        }

        static void CreateMaterials()
        {
            EnsureFolder(MatDir);
            Mat("Deck", LitShader, new Color(0.62f, 0.45f, 0.27f));
            Mat("Hull", LitShader, new Color(0.33f, 0.21f, 0.13f));
            Mat("Rail", LitShader, new Color(0.45f, 0.30f, 0.18f));
            Mat("Crate", LitShader, new Color(0.85f, 0.70f, 0.40f));
            // A salvage crate in the sea (SalvageCrate, grey box): red, plainly not the cargo crates' tan, and against the blue sea.
            Mat("Salvage", LitShader, new Color(0.85f, 0.10f, 0.10f));
            Mat("Tool", LitShader, new Color(0.55f, 0.57f, 0.60f));
            Mat("Nibbler", LitShader, new Color(0.60f, 0.25f, 0.70f));
            Mat("Marker", LitShader, new Color(0.95f, 0.85f, 0.10f));
            Mat("Stripe", LitShader, new Color(0.85f, 0.10f, 0.10f));
            Mat("Held", LitShader, new Color(0.95f, 0.55f, 0.15f));
            Mat("Avatar", LitShader, new Color(0.25f, 0.45f, 0.85f));
            Mat("Sky", UnlitShader, new Color(0.50f, 0.74f, 0.95f));
            Mat("Cloud", UnlitShader, Color.white);
            // The tavern's window panes at night, behind the shell model's glazing bars (TavernBuilder, art look only).
            Mat("WindowNight", UnlitShader, new Color(0.10f, 0.14f, 0.24f));
            Mat("Ocean", OceanShader, new Color(0.05f, 0.27f, 0.45f));
            Mat("Bilge", BilgeShader, new Color(0.10f, 0.45f, 0.55f, 0.62f));
            // The art look's sea and sky (Game/OceanRig.cs picks them unless the game is started with -greybox).
            ShaderDefaults("OceanArt", OceanArtShader);
            ShaderDefaults("SkyArt", SkyArtShader);
            // Holes and the five fixes (HoleView), and the tool props.
            Mat("Hole", LitShader, new Color(0.04f, 0.03f, 0.03f));
            Mat("Jet", UnlitShader, new Color(0.60f, 0.85f, 1.00f, 0.55f), transparent: true);
            Mat("Tape", LitShader, new Color(0.78f, 0.80f, 0.85f));
            Mat("Paste", LitShader, new Color(0.96f, 0.95f, 0.88f));
            Mat("Bung", LitShader, new Color(0.55f, 0.10f, 0.10f));
            Mat("Plank", LitShader, new Color(0.96f, 0.90f, 0.72f));
            // The loaner harpoon's pole (its point is Tool grey): teal, unlike any other prop and the deck.
            Mat("Harpoon", LitShader, new Color(0.12f, 0.52f, 0.56f));
            Mat("Progress", UnlitShader, new Color(0.25f, 0.90f, 0.35f));
            // Bucket (BucketView): the body and the fill disc.
            Mat("Bucket", LitShader, new Color(0.18f, 0.50f, 0.28f));
            Mat("BucketWater", UnlitShader, new Color(0.10f, 0.35f, 1.00f));
            // The notice board's clock text (NoticeBoard): depth tested, so whoever stands in front of it hides it. The
            // game sets the font atlas on its own copy at run time.
            Mat("BoardText", BoardTextShader, Color.white);
        }

        // The one material every Blender model wears: lit, flat colour from the palette texture. The texture is read
        // exactly as drawn (no smoothing between swatches, no mipmaps, no compression), since models' UVs sit on swatch centres.
        static void CreatePalette()
        {
            AssetDatabase.ImportAsset(PalettePath);
            var importer = AssetImporter.GetAtPath(PalettePath) as TextureImporter
                ?? throw new Exception(PalettePath + " not found: run pwsh tools/art.ps1 build first");
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.isReadable = true;   // Game/PaletteSwap.cs reads swatch colours from it
            importer.SaveAndReimport();
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(PalettePath) ?? throw new Exception("palette texture did not import");
            Mat("Palette", LitShader, Color.white);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Palette.mat");
            mat.SetTexture("_BaseMap", texture);
            mat.SetFloat("_Smoothness", 0.05f);
            EditorUtility.SetDirty(mat);
            // The same swatches with no lighting, for the clouds.
            Mat("PaletteUnlit", UnlitShader, Color.white);
            var unlit = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/PaletteUnlit.mat");
            unlit.SetTexture("_BaseMap", texture);
            EditorUtility.SetDirty(unlit);
        }

        // A painted model's image in the eight crew colours, written by tools/art.ps1 intake beside its GLB
        // (<name>_crew_<n>.jpg, tools/blender/intake/README.md "Crew colours"). Read as painted pictures on a model:
        // sRGB, mipmapped, smoothed, at most the 1024 px the intake writes, compressed at high quality.
        static void ConfigureCrewTextures()
        {
            const string dir = Root + "/Resources/Models";
            foreach (string file in Directory.GetFiles(dir, "*_crew_*.jpg"))
            {
                string path = file.Replace('\\', '/');
                AssetDatabase.ImportAsset(path);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter
                    ?? throw new Exception(path + " did not import as a texture");
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Bilinear;
                importer.maxTextureSize = 1024;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.isReadable = false;
                importer.SaveAndReimport();
                Debug.Log("SHIPFACED_CREW_TEXTURE " + path);
            }
        }

        // A material that is exactly its shader's defaults. The art shaders hold their own colours and sizes, so tuning
        // one is an edit to the shader file alone; a saved material would otherwise keep the values it was first made with.
        static void ShaderDefaults(string name, string shaderName)
        {
            Mat(name, shaderName, Color.white);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/" + name + ".mat");
            Shader shader = mat.shader;
            for (int i = 0; i < shader.GetPropertyCount(); i++)
            {
                int id = shader.GetPropertyNameId(i);
                switch (shader.GetPropertyType(i))
                {
                    case ShaderPropertyType.Color: mat.SetColor(id, shader.GetPropertyDefaultVectorValue(i)); break;
                    case ShaderPropertyType.Vector: mat.SetVector(id, shader.GetPropertyDefaultVectorValue(i)); break;
                    case ShaderPropertyType.Float:
                    case ShaderPropertyType.Range: mat.SetFloat(id, shader.GetPropertyDefaultFloatValue(i)); break;
                }
            }
            EditorUtility.SetDirty(mat);
        }

        // Saved as assets under Resources so the build includes them, and with them their shaders.
        static void Mat(string name, string shaderName, Color color, bool transparent = false)
        {
            var shader = Shader.Find(shaderName) ?? throw new Exception(shaderName + " shader not found");
            string path = MatDir + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.shader = shader;
            mat.SetColor("_BaseColor", color);
            if (shaderName == LitShader) mat.SetFloat("_Smoothness", 0.2f);
            if (transparent)
            {
                // URP's own transparent surface setup (what its material inspector writes), alpha blended, no depth write.
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(mat);
        }

        // The scene holds only the Boot object; everything else is built from code at runtime.
        // An existing scene is kept, because re-saving a new one rewrites every fileID.
        static void CreateBootScene()
        {
            if (!File.Exists(ScenePath))
            {
                EnsureFolder(Path.GetDirectoryName(ScenePath));
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                new GameObject("Boot").AddComponent<Shipfaced.Game.Boot>();
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        static void EnsureFolder(string assetFolder)
        {
            assetFolder = assetFolder.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(assetFolder)) return;
            Directory.CreateDirectory(assetFolder);
            AssetDatabase.Refresh();
        }
    }
}
