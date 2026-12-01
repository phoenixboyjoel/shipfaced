using Shipfaced.Sim;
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
        public static bool CameraShake = true;       // CameraRig.Shake (the arm's slam) does nothing while false
        public static int LookColour = -1, LookHat = 0;   // the look this window asks for; -1: no saved colour, take the first free one
        // How much of the wobble this window's own view and walk get (WobbleView); others' sailors sway whatever it is.
        public static WobbleComfort Wobble = WobbleComfort.Full;      // PlayerPrefs "shipfaced.wobble": 0 full, 1 reduced, 2 off

        const string Prefix = "shipfaced.";

        public static void Load()
        {
            HorizonLock01 = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "horizonLock", 1f));
            SloshExaggeration = Mathf.Max(0f, PlayerPrefs.GetFloat(Prefix + "slosh", 2f));
            Fov = Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "fov", 75f), 50f, 110f);
            CameraShake = PlayerPrefs.GetInt(Prefix + "cameraShake", 1) != 0;
            LookColour = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "lookColour", -1), -1, Shipfaced.Sim.Looks.Colours - 1);
            LookHat = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "lookHat", 0), 0, Shipfaced.Sim.Looks.Hats - 1);
            int wobble = PlayerPrefs.GetInt(Prefix + "wobble", 0);
            Wobble = wobble == 1 ? WobbleComfort.Reduced : wobble == 2 ? WobbleComfort.Off : WobbleComfort.Full;   // anything else counts as full
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat(Prefix + "horizonLock", HorizonLock01);
            PlayerPrefs.SetFloat(Prefix + "slosh", SloshExaggeration);
            PlayerPrefs.SetFloat(Prefix + "fov", Fov);
            PlayerPrefs.SetInt(Prefix + "cameraShake", CameraShake ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "lookColour", LookColour);
            PlayerPrefs.SetInt(Prefix + "lookHat", LookHat);
            PlayerPrefs.SetInt(Prefix + "wobble", Wobble == WobbleComfort.Reduced ? 1 : Wobble == WobbleComfort.Off ? 2 : 0);
            PlayerPrefs.Save();
        }

        // The wobble setting's button (MenuScreen): full, reduced, off, full. Not saved here; the panel saves when it closes.
        public static void StepWobble() => Wobble = Wobble == WobbleComfort.Full ? WobbleComfort.Reduced : Wobble == WobbleComfort.Reduced ? WobbleComfort.Off : WobbleComfort.Full;
    }
}
