using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Shipfaced.Game
{
    // The art look's lighting and grade for the dinghy scene: daylight, a warm sun over a cool sky, soft tonemapping.
    // With -greybox none of it is applied: flat ambient and no post-processing, as in M1. (Soft shadows and MSAA are
    // project-wide, so a -greybox picture is close to the M1 build but not identical to it.)
    // The sea and sky of the look are in OceanRig; shadow quality is in the pipeline asset (Editor/BuildTools.cs).
    public static class SceneLook
    {
        public static readonly Color SunColour = new Color(1f, 0.95f, 0.84f);
        public const float SunIntensity = 1.35f;
        // Direction the sunlight travels, as a rotation in ocean space (the sun hangs under the ocean root).
        public static readonly Quaternion SunRotation = Quaternion.Euler(50f, -30f, 0f);

        public static bool Art => !ArtLibrary.Greybox;

        // The M1 flat ambient (-greybox, at sea and ashore alike).
        public static readonly Color M1Ambient = new Color(0.45f, 0.50f, 0.58f);
        // The art look at sea: cool sky light from above, a grey-green horizon, warm shade from below.
        public static readonly Color SeaSky = new Color(0.60f, 0.72f, 0.90f), SeaEquator = new Color(0.52f, 0.58f, 0.62f),
            SeaGround = new Color(0.34f, 0.31f, 0.28f);
        // The art look in the tavern at night (art direction B): the roof keeps the sun out and the lanterns
        // (TavernBuilder) do most of the lighting; this warm fill, three times the art-b test's night fill, keeps the
        // corners and the beams' far sides readable, as concept B has them. (Ambient ashore with -greybox stays M1Ambient.)
        public static readonly Color TavernSky = new Color(0.48f, 0.33f, 0.21f), TavernEquator = new Color(0.39f, 0.27f, 0.18f),
            TavernGround = new Color(0.21f, 0.15f, 0.105f);

        // Ambient light for the scene: once when the scene is built, then whenever this window's player goes ashore or back
        // to sea (Tavern). ashore gives the tavern's warm fill with the art look; with -greybox it is the M1 flat ambient
        // either way.
        public static void Ambient(bool ashore = false)
        {
            if (!Art)
            {
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = M1Ambient;
                return;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ashore ? TavernSky : SeaSky;
            RenderSettings.ambientEquatorColor = ashore ? TavernEquator : SeaEquator;
            RenderSettings.ambientGroundColor = ashore ? TavernGround : SeaGround;
            // Indoors at night nothing reflects the daylit sky: without this the dark timber shows it blue at a grazing angle.
            RenderSettings.reflectionIntensity = ashore ? 0f : 1f;
        }

        // The art look's fill light at sea, dimmed to this share of itself (RampView, as the weather turns).
        internal static void DimSea(float share)
        {
            RenderSettings.ambientSkyColor = SeaSky * share;
            RenderSettings.ambientEquatorColor = SeaEquator * share;
            RenderSettings.ambientGroundColor = SeaGround * share;
            RenderSettings.reflectionIntensity = Mathf.Clamp01(share);
        }

        // Post-processing on this camera, and the one global volume that grades the picture. Art look only.
        public static void Grade(Camera camera)
        {
            if (!Art) return;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            var volume = new GameObject("LookVolume").AddComponent<Volume>();
            volume.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "ShipfacedLook";
            profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.Neutral);
            var colour = profile.Add<ColorAdjustments>(true);
            colour.postExposure.Override(0.15f);
            colour.contrast.Override(8f);
            colour.saturation.Override(12f);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.2f);
            bloom.scatter.Override(0.6f);
            volume.sharedProfile = profile;
        }
    }
}
