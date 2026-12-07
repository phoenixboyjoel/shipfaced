using UnityEngine;

namespace Shipfaced.Game
{
    // A black overlay over the whole window: the fade between the tavern and the dinghy when the crew departs (RunFlow).
    // Out fades to black, In back to clear, each over the given seconds of real time; Clear drops it at once (the session
    // ended). It draws in OnGUI on top of every other OnGUI panel (GUI.depth), and only while Alpha is above 0, so it never
    // covers the menu once cleared; while it shows it carries the game's name, a bobbing ship and a word (the loading card);
    // it draws textures and takes no input, so nothing under it stops working.
    public sealed class ScreenFade : MonoBehaviour
    {
        const int OnTop = -1000;   // GUI.depth: lower draws later, over the rest

        public static ScreenFade Instance { get; private set; }

        public float Alpha { get; private set; }

        float from, to, startedAt, seconds;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Out(float seconds) => FadeTo(1f, seconds);

        public void In(float seconds) => FadeTo(0f, seconds);

        public void Clear()
        {
            Alpha = from = to = 0f;
            seconds = 0f;
        }

        void FadeTo(float target, float over)
        {
            from = Alpha;
            to = target;
            startedAt = Time.unscaledTime;
            seconds = Mathf.Max(0f, over);
            if (seconds <= 0f) Alpha = target;
        }

        void Update()
        {
            if (Alpha == to) return;
            float k = seconds > 0f ? Mathf.Clamp01((Time.unscaledTime - startedAt) / seconds) : 1f;
            Alpha = k >= 1f ? to : Mathf.Lerp(from, to, k);   // exactly the target at the end: RunFlow waits on Alpha >= 1
        }

        void OnGUI()
        {
            GUI.depth = OnTop;
            if (Alpha <= 0f || Event.current.type != EventType.Repaint) return;
            Color was = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, Alpha);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            // On the black: the game's name, a little ship riding a swell, and a word on what is happening.
            GUI.color = new Color(1f, 1f, 1f, Alpha);
            Ui.Begin();
            float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
            if (MenuFont.Logo != null)
            {
                float lw = Ui.S(640f), lh = lw * MenuFont.Logo.height / MenuFont.Logo.width;
                GUI.DrawTexture(new Rect(cx - lw * 0.5f, cy - lh - Ui.S(20f), lw, lh), MenuFont.Logo);
            }
            if (MenuFont.Ship != null)
            {
                float sw = Ui.S(96f), t = Time.unscaledTime;
                var at = new Rect(cx - sw * 0.5f, cy + Ui.S(30f) + Mathf.Sin(t * 3f) * Ui.S(8f), sw, sw * MenuFont.Ship.height / MenuFont.Ship.width);
                Matrix4x4 m = GUI.matrix;
                GUIUtility.RotateAroundPivot(Mathf.Sin(t * 3f + 1.2f) * 9f, at.center);
                GUI.DrawTexture(at, MenuFont.Ship);
                GUI.matrix = m;
            }
            Ui.Text(new Rect(cx - Ui.S(400f), cy + Ui.S(150f), Ui.S(800f), Ui.S(40f)), Copy.CastingOff, Ui.HudMidCentre);
            GUI.color = was;
        }
    }
}
