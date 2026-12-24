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

        public static bool ShowCode = true;          // the boat's code on screen; hidden for people streaming
        public static string MicDevice = "";         // "" is Windows' default microphone
        public static bool PushToTalk;               // off: the mic opens when you speak
        public static float VoiceVolume = 1f;        // everyone else's voices, 0 to 2
        // The last code this window joined with, kept at once (a crash is when it is wanted).
        public static string LastCode
        {
            get => PlayerPrefs.GetString(Prefix + "lastCode", "");
            set { PlayerPrefs.SetString(Prefix + "lastCode", value); PlayerPrefs.Save(); }
        }

        const string Prefix = "shipfaced.";

        public static void Load()
        {
            HorizonLock01 = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "horizonLock", 1f));
            SloshExaggeration = Mathf.Max(0f, PlayerPrefs.GetFloat(Prefix + "slosh", 2f));
            Fov = Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "fov", 75f), 50f, 110f);
            CameraShake = PlayerPrefs.GetInt(Prefix + "cameraShake", 1) != 0;
            MicDevice = PlayerPrefs.GetString(Prefix + "mic", "");
            PushToTalk = PlayerPrefs.GetInt(Prefix + "pushToTalk", 0) != 0;
            VoiceVolume = Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "voices", 1f), 0f, 2f);
            ShowCode = PlayerPrefs.GetInt(Prefix + "showCode", 1) != 0;
            LookColour = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "lookColour", -1), -1, Shipfaced.Sim.Looks.Colours - 1);
            LookHat = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "lookHat", 0), 0, Shipfaced.Sim.Looks.Hats - 1);
            int wobble = PlayerPrefs.GetInt(Prefix + "wobble", 0);
            Wobble = wobble == 1 ? WobbleComfort.Reduced : wobble == 2 ? WobbleComfort.Off : WobbleComfort.Full;   // anything else counts as full
        }

        internal static bool Saving = true;          // false while a film moves them about (MenuFilm)

        public static void Save()
        {
            if (!Saving) return;
            PlayerPrefs.SetFloat(Prefix + "horizonLock", HorizonLock01);
            PlayerPrefs.SetFloat(Prefix + "slosh", SloshExaggeration);
            PlayerPrefs.SetFloat(Prefix + "fov", Fov);
            PlayerPrefs.SetInt(Prefix + "cameraShake", CameraShake ? 1 : 0);
            PlayerPrefs.SetString(Prefix + "mic", MicDevice);
            PlayerPrefs.SetInt(Prefix + "pushToTalk", PushToTalk ? 1 : 0);
            PlayerPrefs.SetFloat(Prefix + "voices", VoiceVolume);
            PlayerPrefs.SetInt(Prefix + "showCode", ShowCode ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "lookColour", LookColour);
            PlayerPrefs.SetInt(Prefix + "lookHat", LookHat);
            PlayerPrefs.SetInt(Prefix + "wobble", Wobble == WobbleComfort.Reduced ? 1 : Wobble == WobbleComfort.Off ? 2 : 0);
            PlayerPrefs.Save();
        }

        // The wobble setting's button (MenuScreen): full, reduced, off, full. Not saved here; the panel saves when it closes.
        public static void StepWobble() => Wobble = Wobble == WobbleComfort.Full ? WobbleComfort.Reduced : Wobble == WobbleComfort.Reduced ? WobbleComfort.Off : WobbleComfort.Full;
    }
}
