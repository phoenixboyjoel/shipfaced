using UnityEngine;

namespace Shipfaced.Game
{
    // A black overlay over the whole window: the fade between the tavern and the dinghy when the crew departs (RunFlow).
    // Out fades to black, In back to clear, each over the given seconds of real time; Clear drops it at once (the session
    // ended). It draws in OnGUI on top of every other OnGUI panel (GUI.depth), and only while Alpha is above 0, so it never
    // covers the menu once cleared; it draws a texture and takes no input, so nothing under it stops working.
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
            GUI.color = was;
        }
    }
}
