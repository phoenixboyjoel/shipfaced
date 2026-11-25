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

        // Ambient light for the scene. Call once when the scene is built.
        public static void Ambient()
        {
            if (!Art)
            {
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.45f, 0.50f, 0.58f);
                return;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.60f, 0.72f, 0.90f);
            RenderSettings.ambientEquatorColor = new Color(0.52f, 0.58f, 0.62f);
            RenderSettings.ambientGroundColor = new Color(0.34f, 0.31f, 0.28f);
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
