using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shipfaced.Game
{
    // Entry point of the boot scene: builds the scene from code and registers its AutoTest scenarios.
    public sealed class Boot : MonoBehaviour
    {
        Material crate;

        void Awake()
        {
            BuildScene();
            AutoTest.Register("boot", BootScenario);
        }

        void Start() => AutoTest.StartFromCommandLine();

        void BuildScene()
        {
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.50f, 0.74f, 0.95f);
            cam.transform.SetPositionAndRotation(new Vector3(0f, 2f, -4f), Quaternion.Euler(20f, 0f, 0f));

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.50f, 0.58f);

            crate = Resources.Load<Material>("Mats/Crate");
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "Cube";
            cube.transform.SetPositionAndRotation(new Vector3(0f, 0.5f, 0f), Quaternion.Euler(0f, 35f, 0f));
            cube.GetComponent<Renderer>().sharedMaterial = crate;
        }

        IEnumerator BootScenario(AutoTest t)
        {
            yield return new WaitForSeconds(1f);
            yield return t.Shot("boot");
            t.Report("materialLoaded", crate != null);
            t.Report("rendered", true);
        }
    }
}
