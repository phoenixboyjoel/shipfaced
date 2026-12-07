using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // Whether this window's player is in the tavern, and the switch between there and the dinghy. Built (with the room,
    // TavernBuilder) only when the run flow is active. GoAshore and GoToSea are the only things that switch the room, the
    // player's and camera's Ashore and the scene's fill light; each window does it for its own player alone.
    //   GoAshore: the room on, the player at their spot (their rank among the session's players) facing into the room, no
    //             slosh, swimming, ladder, wash-back or horizon lock, a stray brought back to the spot, the tavern's fill.
    //   GoToSea:  the looks chest closed, the room off, the player at the deck point, the sea's effects and the sea's fill back.
    // When the session ends this window goes to sea at Dinghy.Spawn. The run flow (RunFlow) calls GoAshore when this window
    // arrives in a session at the dock and after each payout (DockResetMsg), and GoToSea with its deck point at each departure.
    public sealed class Tavern : MonoBehaviour
    {
        // How far outside the room's interior a player may be before being brought back to their spot.
        const float StraySlackM = 0.6f;

        public static Tavern Instance { get; private set; }

        internal NetSession Session;
        internal PlayerController Player;
        internal CameraRig Rig;

        public bool Ashore { get; private set; }   // this window's player is in the tavern
        internal Transform Root { get; private set; }

        NetSession subscribed;

        void Awake()
        {
            Instance = this;
            Root = TavernBuilder.Build();
        }

        void Start()
        {
            subscribed = Session;
            if (subscribed != null) subscribed.SessionEnded += OnSessionEnded;
            // E ashore: an open looks chest closes; else the notice board when the player is in its reach, else the chest.
            if (Player != null) Player.AshoreUse = UseAshore;
        }

        static bool UseAshore(PlayerController p)
        {
            var chest = LooksChest.Instance;
            var shop = Shop.Instance;
            if (chest != null && chest.Open) return chest.PressUse(p);
            if (shop != null && shop.Open) return shop.PressUse(p);
            if (NoticeBoard.Instance != null && NoticeBoard.Instance.PressUse(p)) return true;
            if (chest != null && chest.PressUse(p)) return true;
            return shop != null && shop.PressUse(p);
        }

        void OnDestroy()
        {
            if (subscribed != null) subscribed.SessionEnded -= OnSessionEnded;
            if (Instance == this) Instance = null;
        }

        void OnSessionEnded(string reason) { GoToSea(Dinghy.Spawn); SetPlace(TavernBuilder.TavernPlace); }

        // Moves the stop to a place (TavernBuilder.TavernPlace, DockPlace) and shows its look.
        internal void SetPlace(int place) => TavernBuilder.SetPlace(place, Root);

        // Room on, player to their spot, sea effects off. With a place given, the stop is moved there first.
        internal void GoAshore(int place = -1)
        {
            if (place >= 0 && place != TavernBuilder.Place) SetPlace(place);
            Root.gameObject.SetActive(true);
            Ashore = true;
            if (Rig != null) Rig.Ashore = true;
            if (Player != null)
            {
                Bounds bounds = TavernBuilder.Inside;
                bounds.Expand(StraySlackM * 2f);
                Player.AshoreBounds = bounds;
                Player.AshoreHome = Home;
                Player.Ashore = true;
                Player.TeleportToDeck(Home());
                Player.Yaw = 180f;   // into the room, away from the door
                Player.Pitch = 8f;
            }
            SceneLook.Ambient(TavernBuilder.Place == TavernBuilder.TavernPlace);   // the tavern's night fill; daylight on the dock
        }

        // Room off, player to the deck point, sea effects on.
        internal void GoToSea(Vector3 deckPoint)
        {
            if (LooksChest.Instance != null) LooksChest.Instance.Close();   // before the player is moved and the room goes off
            Root.gameObject.SetActive(false);
            Ashore = false;
            if (Rig != null) Rig.Ashore = false;
            if (Player != null)
            {
                Player.Ashore = false;
                Player.AshoreHome = null;
                Player.TeleportToDeck(deckPoint);
            }
            SceneLook.Ambient(false);
        }

        // The player's rank among the session's PlayerIds, ascending (also for an id not in the list: the number below it).
        internal int SpotIndexOf(int playerId)
        {
            int rank = 0;
            if (Session != null) foreach (int id in Session.PlayerIds) if (id < playerId) rank++;
            return rank;
        }

        Vector3 Home() => TavernBuilder.Spot(SpotIndexOf(Session != null ? Session.LocalId : NetSession.HostId));
    }
}
