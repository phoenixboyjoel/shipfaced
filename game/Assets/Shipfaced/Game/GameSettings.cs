using UnityEngine;

namespace Shipfaced.Game
{
    // Local comfort settings. They never cross the wire: every client sees the same sea pose and only its own camera
    // differs. Load reads PlayerPrefs (defaults when absent); Save writes them.
    public static class GameSettings
    {
        public static float HorizonLock01 = 1f;      // 1: the view stays level with the horizon; 0: locked to the deck
        public static float SloshExaggeration = 2f;
        public static float Fov = 75f;
        public static bool CameraShake = true;       // no shake source exists yet (jolts come with later tasks)

        const string Prefix = "shipfaced.";

        public static void Load()
        {
            HorizonLock01 = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "horizonLock", 1f));
            SloshExaggeration = Mathf.Max(0f, PlayerPrefs.GetFloat(Prefix + "slosh", 2f));
            Fov = Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "fov", 75f), 50f, 110f);
            CameraShake = PlayerPrefs.GetInt(Prefix + "cameraShake", 1) != 0;
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat(Prefix + "horizonLock", HorizonLock01);
            PlayerPrefs.SetFloat(Prefix + "slosh", SloshExaggeration);
            PlayerPrefs.SetFloat(Prefix + "fov", Fov);
            PlayerPrefs.SetInt(Prefix + "cameraShake", CameraShake ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
