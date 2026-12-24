using Shipfaced.Net;
using UnityEngine;

namespace Shipfaced.Game
{
    // What this window shows of health (threats design 5.6), on the camera rig's object beside FistView. Nothing here is sent or
    // decides anything.
    //   flash     When CrewVitals.HealthChanged reports this window's player lower than before, Flashes counts one and four red
    //             bands along the screen's edges (each BandOfShorterSide of the screen's shorter side) are drawn at an alpha
    //             falling linearly from FlashStartAlpha to 0 over FlashSeconds. A rise, or another player's fall, draws nothing.
    //   out cold  On CrewVitals.OutColdChanged for anyone, that player's sailor lies down or gets up in this window
    //             (Sailors.SetLying). For this window's own player, PlayerController.OutCold and CameraRig.Lying follow it, and on
    //             going out cold what it holds is dropped (Carry.Drop) and CodeSounds.Thud plays at the camera. While it is out
    //             cold Copy.OutColdLine(ceil(WakeInOf)) is drawn centred (OutColdLineShown).
    //   swig      On CrewVitals.Swigged, CodeSounds.Gulp (it gave) or CodeSounds.Hollow (it was empty) plays at the barrel.
    //   wobble    On CrewVitals.WobbleChanged for anyone, that player's sailor sways and hiccups in this window at the new level
    //             (Sailors.SetWobble). This window's comfort setting does not apply to other sailors.
    // Nothing is drawn while a full screen covers the view (PlayerController.ShowHud false).
    public sealed class VitalsView : MonoBehaviour
    {
        public const float FlashSeconds = 0.5f;
        const float FlashStartAlpha = 0.6f, BandOfShorterSide = 0.06f;
        const float ThudVolume = 1f, SwigVolume = 1f;
        static readonly Color FlashColour = new(0.85f, 0.05f, 0.05f, 1f);

        internal CrewVitals Vitals;
        internal NetSession Session;
        internal PlayerController Player;
        internal Carry Carry;
        internal CameraRig Rig;

        public int Flashes { get; private set; }        // red flashes this window has started
        public float FlashAlpha { get; private set; }   // what is drawn this frame, 0 at rest
        public string OutColdLineShown { get; private set; } = "";   // "" unless this window's player is out cold

        float flashAt = float.NegativeInfinity;
        Texture2D red;
        bool subscribed;
        int coldAs = -1;        // the id this window's player went out cold under, -1 while awake
        int lineSeconds = -1;   // the seconds OutColdLineShown was last made for (so it is made once a second, not every frame)
        GUIStyle lineStyle;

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
                Vitals.OutColdChanged += OnOutColdChanged;
                Vitals.Swigged += OnSwigged;
                Vitals.WobbleChanged += OnWobbleChanged;
                subscribed = true;
            }
        }

        void OnDestroy()
        {
            if (subscribed && Vitals != null)
            {
                Vitals.HealthChanged -= OnHealthChanged;
                Vitals.OutColdChanged -= OnOutColdChanged;
                Vitals.Swigged -= OnSwigged;
                Vitals.WobbleChanged -= OnWobbleChanged;
            }
            if (red != null) Destroy(red);
        }

        void OnSwigged(int player, int barrel, bool gave)
        {
            NetProp p = Vitals.Props != null ? Vitals.Props.ById(barrel) : null;
            Vector3 at = p != null ? p.Body.position : transform.position;
            CodeSounds.PlayAt(gave ? CodeSounds.Gulp : CodeSounds.Hollow, at, SwigVolume);
            if (gave && Sailors.Instance != null) Sailors.Instance.Shot(player, "Consume");
        }

        void OnWobbleChanged(int player, int before, int after)
        {
            var sailors = Sailors.Instance;
            if (sailors != null) sailors.SetWobble(player, after);
        }

        void OnHealthChanged(int player, int before, int after)
        {
            if (after < before && Sailors.Instance != null) Sailors.Instance.Shot(player, "Hit_Chest");
            if (Session == null || player != Session.LocalId || after >= before) return;
            Flashes++;
            flashAt = Time.time;
            FlashAlpha = FlashStartAlpha;   // drawn from the next frame on, as Update works it out
        }

        void OnOutColdChanged(int player, bool cold)
        {
            var sailors = Sailors.Instance;
            if (sailors != null) sailors.SetLying(player, cold);
            // This window's own player; a wake is matched against the id it went out cold under too, as at session end the
            // session has already given up its local id when CrewVitals forgets everyone.
            bool mine = Session != null && (player == Session.LocalId || (!cold && player == coldAs));
            if (!mine) return;
            coldAs = cold ? player : -1;
            if (Player != null) Player.OutCold = cold;
            if (Rig != null) Rig.Lying = cold;
            if (!cold) return;
            if (Carry != null) Carry.Drop();
            CodeSounds.PlayAt(CodeSounds.Thud, Rig != null ? Rig.transform.position : transform.position, ThudVolume);
        }

        void Update()
        {
            float u = (Time.time - flashAt) / FlashSeconds;
            bool covered = Player != null && !Player.ShowHud;
            FlashAlpha = u >= 1f || u < 0f || covered ? 0f : FlashStartAlpha * (1f - u);
            bool cold = Vitals != null && Session != null && Vitals.IsOutCold(Session.LocalId) && !covered;
            if (!cold)
            {
                OutColdLineShown = "";
                lineSeconds = -1;
                return;
            }
            int seconds = Mathf.CeilToInt(Vitals.WakeInOf(Session.LocalId));
            if (seconds != lineSeconds)
            {
                lineSeconds = seconds;
                OutColdLineShown = Copy.OutColdLine(seconds);
            }
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (Player != null && !Player.ShowHud) return;   // a full screen covers the view, even on the frame it came up
            float w = Screen.width, h = Screen.height;
            if (FlashAlpha > 0f)
            {
                float band = Mathf.Min(w, h) * BandOfShorterSide;
                Color was = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, FlashAlpha);
                GUI.DrawTexture(new Rect(0f, 0f, w, band), red);
                GUI.DrawTexture(new Rect(0f, h - band, w, band), red);
                GUI.DrawTexture(new Rect(0f, band, band, h - 2f * band), red);
                GUI.DrawTexture(new Rect(w - band, band, band, h - 2f * band), red);
                GUI.color = was;
            }
            if (OutColdLineShown.Length > 0)
            {
                if (lineStyle == null)
                {
                    lineStyle = new GUIStyle(GUI.skin.label) { fontSize = 30, alignment = TextAnchor.MiddleCenter };
                    lineStyle.normal.textColor = Color.white;
                }
                GUI.Label(new Rect(0f, h * (Rig != null && Rig.Outside.HasValue ? 0.8f : 0.5f) - 24f, w, 48f), OutColdLineShown, lineStyle);   // under the view of it from outside
            }
        }
    }
}
