using Shipfaced.Net;
using UnityEngine;

namespace Shipfaced.Game
{
    // The red flash when this window's own player loses health (threats design 5.6), on the camera rig's object beside
    // FistView. Nothing here is sent or decides anything. When CrewVitals.HealthChanged reports this window's player lower than
    // before, Flashes counts one and four red bands along the screen's edges (each BandOfShorterSide of the screen's shorter
    // side) are drawn at an alpha falling linearly from FlashStartAlpha to 0 over FlashSeconds. A rise, or another player's
    // fall, draws nothing; nothing is drawn while a full screen covers the view (PlayerController.ShowHud false).
    public sealed class VitalsView : MonoBehaviour
    {
        public const float FlashSeconds = 0.5f;
        const float FlashStartAlpha = 0.6f, BandOfShorterSide = 0.06f;
        static readonly Color FlashColour = new(0.85f, 0.05f, 0.05f, 1f);

        internal CrewVitals Vitals;
        internal NetSession Session;
        internal PlayerController Player;

        public int Flashes { get; private set; }        // red flashes this window has started
        public float FlashAlpha { get; private set; }   // what is drawn this frame, 0 at rest

        float flashAt = float.NegativeInfinity;
        Texture2D red;
        bool subscribed;

        void Awake()
        {
            red = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            red.SetPixel(0, 0, FlashColour);
            red.Apply();
        }

        void Start()
        {
            if (Vitals != null)
            {
                Vitals.HealthChanged += OnHealthChanged;
                subscribed = true;
            }
        }

        void OnDestroy()
        {
            if (subscribed && Vitals != null) Vitals.HealthChanged -= OnHealthChanged;
            if (red != null) Destroy(red);
        }

        void OnHealthChanged(int player, int before, int after)
        {
            if (Session == null || player != Session.LocalId || after >= before) return;
            Flashes++;
            flashAt = Time.time;
            FlashAlpha = FlashStartAlpha;   // drawn from the next frame on, as Update works it out
        }

        void Update()
        {
            float u = (Time.time - flashAt) / FlashSeconds;
            bool covered = Player != null && !Player.ShowHud;
            FlashAlpha = u >= 1f || u < 0f || covered ? 0f : FlashStartAlpha * (1f - u);
        }

        void OnGUI()
        {
            if (FlashAlpha <= 0f || Event.current.type != EventType.Repaint) return;
            float w = Screen.width, h = Screen.height, band = Mathf.Min(w, h) * BandOfShorterSide;
            Color was = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, FlashAlpha);
            GUI.DrawTexture(new Rect(0f, 0f, w, band), red);
            GUI.DrawTexture(new Rect(0f, h - band, w, band), red);
            GUI.DrawTexture(new Rect(0f, band, band, h - 2f * band), red);
            GUI.DrawTexture(new Rect(w - band, band, band, h - 2f * band), red);
            GUI.color = was;
        }
    }
}
