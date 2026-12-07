using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // The shop at the tavern's bar. The crew's one purse (RunFlow.Purse) buys things for the next voyage only; each item
    // can be bought once a voyage.
    //   use     E within ReachM of the bar's front opens the shop (after the board and the chest have had the press); E or
    //           Esc closes it, as do the departure and the settings panel. While open the player is frozen and the mouse is free.
    //   buy     a click on a row asks the host (BuyMsg). The host sells only at the dock before the board says go, to a
    //           player it has standing at the bar, an item not yet bought, with a purse that covers it; it takes the price
    //           (RunFlow.HostSpend) and tells every window what is bought (ShopMsg).
    //   aboard  at cast-off the host tells every window what came aboard (KitMsg) and each builds the spare things on deck
    //           (DinghyBuilder.MakeSpare, ids from SpareFirstId); the hearty meal gives every player aboard one point of
    //           harm they do not take (CrewVitals.Soften; MealUsedMsg when it is spent). Back at the dock, and when the
    //           session ends, the spares are taken off again and nothing is carried over.
    // Prices are stand-ins.
    public sealed class Shop : MonoBehaviour
    {
        public enum Item : byte { Tape, Paste, Bucket, Bungs, Harpoon, Meal }
        public const int ItemCount = 6;
        // TODO(joel): stand-in prices, to be set after playing (a voyage pays 500 plus 40 a salvage crate today).
        static readonly int[] Prices = { 100, 100, 150, 100, 250, 300 };
        // Which spares (DinghyBuilder.Spares indexes) each item puts on deck.
        static readonly int[][] SparesOf = { new[] { 0 }, new[] { 1 }, new[] { 2 }, new[] { 3, 4 }, new[] { 5 }, new int[0] };

        public const float ReachM = 2.4f;
        // The middle of the bar's front, on the floor (the counter runs along the -x wall).
        public static Vector3 BarFront => TavernBuilder.Origin + new Vector3(-5.2f, 0f, 0f);

        public static Shop Instance { get; private set; }

        internal NetSession Session;
        internal RunFlow Run;
        internal PropSync Props;
        internal CrewVitals Vitals;
        internal PlayerController Player;
        internal PhysicsMaterial Material;

        public bool Open { get; private set; }
        public int Bought { get; private set; }      // bits: bought for the next voyage (host truth, synced)
        public int Aboard { get; private set; }      // bits: aboard this voyage
        public static int PriceOf(Item item) => Prices[(int)item];
        public bool HasBought(Item item) => (Bought & (1 << (int)item)) != 0;
        // Whether this player still has the meal's spare point this voyage.
        public bool MealLeft(int player) => meal.Contains(player);

        readonly HashSet<int> meal = new HashSet<int>();
        readonly List<NetProp> spares = new List<NetProp>();
        bool cursorWasLocked;
        int hover = -1;

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            Session.OnHost<BuyMsg>(HostOnBuy);
            Session.OnClient<ShopMsg>(m => { if (m.Bought != Bought) { Bought = m.Bought; Tick(CodeSounds.Gulp, 0.5f); } });
            Session.OnClient<KitMsg>(m => ApplyKit(m.Aboard));
            Session.OnClient<MealUsedMsg>(m => meal.Remove(m.Player));
            Session.PlayerJoined += id => { if (Session.IsHost) Session.To(id, new ShopMsg { Bought = Bought }, true); };
            Session.SessionEnded += _ => { Close(); ClearKit(); Bought = 0; };
            if (Vitals != null) Vitals.Soften = HostSoften;
        }

        // ---- host ----------------------------------------------------------------------------------------

        void HostOnBuy(int sender, BuyMsg m)
        {
            if (m.Item >= ItemCount || !Run.ShopOpenForBusiness) return;
            int bit = 1 << m.Item;
            if ((Bought & bit) != 0 || !Run.HostNear(sender, BarFront, ReachM)) return;
            if (!Run.HostSpend(Prices[m.Item])) return;
            Bought |= bit;
            Session.ToAll(new ShopMsg { Bought = Bought }, true);
        }

        // At cast-off: what was bought comes aboard and the shelf is clear for the next stop.
        internal void HostCastOff()
        {
            if (!Session.IsHost) return;
            int aboard = Bought;
            Bought = 0;
            Session.ToAll(new KitMsg { Aboard = aboard }, true);
            Session.ToAll(new ShopMsg { Bought = 0 }, true);
        }

        // The meal: the first hurt that would land on a player loses one point, once a voyage.
        int HostSoften(int player, int points)
        {
            if (points <= 0 || !meal.Contains(player)) return points;
            Session.ToAll(new MealUsedMsg { Player = player }, true);
            return points - 1;
        }

        // ---- every window ----------------------------------------------------------------------------------

        void ApplyKit(int aboard)
        {
            ClearKit();
            Aboard = aboard;
            for (int item = 0; item < ItemCount; item++)
            {
                if ((aboard & (1 << item)) == 0) continue;
                foreach (int k in SparesOf[item])
                {
                    Rigidbody rb = DinghyBuilder.MakeSpare(k, Material);
                    rb.isKinematic = !Session.IsHost;   // the host simulates it; other windows follow the host's state
                    NetProp p = Props.Register(rb, DinghyBuilder.SpareFirstId + k);
                    if (p == null) { Destroy(rb.gameObject); continue; }
                    spares.Add(p);
                }
            }
            if ((aboard & (1 << (int)Item.Meal)) != 0) foreach (int id in Session.PlayerIds) meal.Add(id);
        }

        // Takes every spare off the deck and forgets the meal.
        internal void ClearKit()
        {
            foreach (var p in spares)
            {
                if (p == null) continue;
                if (Session.IsHost && Session.InSession) Props.HostTakeFromHolder(p);
                GameObject g = p.gameObject;
                Props.Unregister(p);
                Destroy(g);
            }
            spares.Clear();
            meal.Clear();
            Aboard = 0;
        }

        // ---- the screen ------------------------------------------------------------------------------------

        public bool InReach(PlayerController p)
        {
            Vector3 d = p.transform.position - BarFront;
            d.y = 0f;
            return p.Ashore && d.magnitude <= ReachM;
        }

        // E: closes the shop when it is open, else opens it for a player at the bar. True when it used the press.
        public bool PressUse(PlayerController p)
        {
            if (Open) { Close(); return true; }
            if (Run == null || !Run.ShopOpenForBusiness || Run.SettingsOpen || !InReach(p)) return false;
            Open = true;
            p.Frozen = true;
            if (p.InputEnabled)
            {
                cursorWasLocked = Cursor.lockState == CursorLockMode.Locked;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            Tick(CodeSounds.Hollow, 0.4f);
            return true;
        }

        internal void Close()
        {
            if (!Open) return;
            Open = false;
            if (Player == null) return;
            Player.Frozen = false;
            if (Player.InputEnabled && cursorWasLocked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        void Update()
        {
            if (!Open) return;
            if (Input.GetKeyDown(KeyCode.Escape) || Run == null || !Run.ShopOpenForBusiness || Run.SettingsOpen || Player == null || !Player.Ashore) Close();
        }

        static void Tick(AudioClip clip, float volume)
        {
            if (clip != null && Camera.main != null) CodeSounds.PlayAt(clip, Camera.main.transform.position, volume);
        }

        void OnGUI()
        {
            if (Run == null || !Run.Active || Player == null || Run.SettingsOpen) return;
            Ui.Begin();
            if (!Open)
            {
                // The prompt, for a player standing at the bar with the shop shut and neither the chest nor a fade in the way.
                bool chestOpen = LooksChest.Instance != null && LooksChest.Instance.Open;
                if (Run.ShopOpenForBusiness && !chestOpen && !Player.Frozen && InReach(Player))
                    Ui.Text(new Rect(0f, Screen.height * 0.66f, Screen.width, Ui.S(40f)), Copy.ShopPrompt, Ui.HudMidCentre);
                return;
            }
            GUI.depth = -5;
            float w = Ui.S(620f), row = Ui.S(62f), pad = Ui.S(22f);
            float h = pad * 2f + Ui.S(64f) + Ui.S(40f) + row * ItemCount + Ui.S(46f);
            var panel = new Rect(Screen.width - Ui.S(28f) - w, Ui.S(150f), w, h);
            GUI.Box(panel, GUIContent.none, Ui.Panel);
            float x = panel.x + pad, iw = w - pad * 2f, y = panel.y + pad;

            // The title, and the purse at its right.
            Ui.Text(new Rect(x, y, iw, Ui.S(56f)), Copy.ShopTitle, Ui.HudBigCentre);
            float coin = MenuFont.Coin != null ? Ui.S(36f) : 0f;
            if (coin > 0f) GUI.DrawTexture(new Rect(x + iw - coin, y + Ui.S(4f), coin, coin), MenuFont.Coin);
            Ui.Text(new Rect(x, y + Ui.S(6f), iw - coin - Ui.S(6f), Ui.S(40f)), Run.Purse.ToString(System.Globalization.CultureInfo.InvariantCulture), Ui.HudMidRight);
            y += Ui.S(64f);
            Ui.Text(new Rect(x, y, iw, Ui.S(30f)), Copy.ShopNote, Ui.HudSmallCentre);
            y += Ui.S(40f);

            Event e = Event.current;
            if (e.type == EventType.Repaint) hover = -1;
            for (int i = 0; i < ItemCount; i++)
            {
                var r = new Rect(x, y + row * i, iw, row - Ui.S(6f));
                bool bought = (Bought & (1 << i)) != 0, afford = Run.Purse >= Prices[i];
                bool can = !bought && afford;
                bool over = can && r.Contains(e.mousePosition);
                if (over && e.type == EventType.Repaint) hover = i;
                Ui.Row(r, over);
                Color was = GUI.color;
                GUI.color = bought ? new Color(0.6f, 1f, 0.6f, 1f) : afford ? was : new Color(1f, 1f, 1f, 0.4f);
                Ui.Text(new Rect(r.x + Ui.S(12f), r.y + Ui.S(8f), iw * 0.68f, Ui.S(36f)), Copy.ShopItems[i], Ui.HudMid);
                string right = bought ? Copy.ShopBought : Prices[i].ToString(System.Globalization.CultureInfo.InvariantCulture);
                Ui.Text(new Rect(r.x + iw * 0.68f, r.y + Ui.S(8f), iw * 0.32f - Ui.S(12f), Ui.S(36f)), right, Ui.HudMidRight);
                GUI.color = was;
                if (over && e.type == EventType.MouseDown && e.button == 0)
                {
                    e.Use();
                    Tick(CodeSounds.Thump, 0.3f);
                    Session.ToHost(new BuyMsg { Item = (byte)i }, true);
                }
            }
            Ui.Text(new Rect(x, y + row * ItemCount + Ui.S(6f), iw, Ui.S(30f)), Copy.ShopClose, Ui.HudSmallCentre);
        }
    }
}
