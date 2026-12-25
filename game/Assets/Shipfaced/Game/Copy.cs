using Shipfaced.Net;
using Shipfaced.Sim;

namespace Shipfaced.Game
{
    // TODO(joel): placeholder copy, not final. Every string here was written by an agent.
    //
    // Every player-facing string in the game, as named constants or small format functions. Nothing a player reads on
    // screen is written anywhere else; log lines and object names are not player-facing and stay where they are.
    public static class Copy
    {
        // ---- on deck (PlayerController) ----------------------------------------------------------

        public const string Crosshair = "+";
        // TODO(joel): placeholder. The gadget key (Carry.GadgetKey) is named in the second line.
        public const string ControlsHint = "Click to play.  WASD move, mouse look, Space jump, Left Shift run\n"
                                         // TODO(joel): placeholder words for the punch key (Fists.PunchKey), the agent's.
                                         + "Left mouse grab or drop, right mouse throw, F punch with empty hands, G stow or take out the harpoon, Esc frees the mouse\n"
                                         // TODO(joel): placeholder words for the swig and the bring-round, the agent's.
                                         + "E use: hold on a hole to fix it with a tool (or to help), press to jam a crate in or pull it out, hook a floater, take a swig from a barrel, hold on a knocked-out crewmate to bring them round, climb the ladder\n"
                                         + "With a bucket: dip it in the water and press E to scoop, press E held out over the side to tip it out";
        public const string ClimbLadder = "E: climb the ladder";

        // ---- Use prompts (Carry) -----------------------------------------------------------------

        public const string TipOut = "E: tip it out";
        public const string PourBack = "E: pour it back in";
        public const string TooLateToBail = "Too late to bail";
        public const string NoWaterToScoop = "No water to scoop";
        public const string Scoop = "E: scoop";
        public const string DipFirst = "Dip it in the water, then E";
        public const string PullOut = "E: pull it out";
        public const string Help = "Hold E: help";
        public const string BringATool = "Bring a tool to fix this hole";
        public const string JamIn = "E: jam it in";
        public const string TooBigForBung = "Too big for a bung";
        public const string HookAboard = "E: hook it aboard";
        // TODO(joel): placeholder
        public const string TakeFromSea = "Click: take it out of the water";
        // TODO(joel): placeholder
        public const string NeedsHarpoon = "Needs the harpoon";
        // TODO(joel): stand-in words for the harpoon fired from the hands.
        public const string HarpoonFire = "Click: harpoon it";
        public static string HarpoonAim(string key) => "Aim at a crate in the sea and click.  " + key + ": stow";
        // TODO(joel): placeholder words, the agent's.
        public const string BringRound = "Hold E: bring them round";
        // TODO(joel): placeholder words, the agent's. The drink has no name.
        public const string Swig = "E: take a swig";
        // TODO(joel): placeholder word, the agent's: the prompt on an empty barrel.
        public const string BarrelEmpty = "Empty";
        // TODO(joel): stand-in words for the keg and the mugs.
        public const string MugFill = "E: fill the mug";
        public const string MugFilling = "Filling ... stay by the keg";
        public const string MugDrink = "E: drink";
        public const string MugEmpty = "Empty mug: fill it at the keg";
        public const string MugNeeded = "Bring a mug to the keg";
        public static string FixIt(ToolKind tool) => "Hold E: fix it (" + tool + ")";
        // TODO(joel): placeholder
        public static string StowIt(string key) => key + ": stow the harpoon";
        // TODO(joel): placeholder
        public static string GadgetStowed(string key) => "Harpoon stowed. " + key + ": take it out";

        // ---- menu (MenuScreen) ---------------------------------------------------------------------

        // A key as the screens name it.
        public static string Key(UnityEngine.KeyCode k) => k == UnityEngine.KeyCode.Return ? "Enter" : k.ToString();

        public const string GameTitle = "SHIPFACED";
        public const string Tagline = "Deliver someone else's boat. Try to keep it in one piece.";
        public const string HostButton = "Host";
        public const string HostHint = "Start a crew on this network. Also how you play alone.";
        public const string JoinButton = "Join";
        public const string JoinHint = "Host's address:";
        public const string HostSteamButton = "Host on Steam";
        // TODO(joel): stand-in words for joining by code.
        public const string JoinCodeHint = "Type your host's code";
        public const string JoinCodeNote = "Or accept their Steam invite";
        public static string LookingFor(string code) => "Looking for boat " + code + " ...";
        public static string WaitingForPort(string code) => code == "" ? "Found them, and they're at sea!" : "Found boat " + code + ", and it's at sea!";
        public const string WaitingForPortNote = "You climb aboard at their next port. Leave this open.";
        public const string SettingsButton = "Settings";
        // TODO(joel): stand-in words for the menu's signs and boards, the agent's.
        public const string SteamOffNote = "Steam isn't on";
        public const string MenuMove = "move", MenuPick = "pick";
        public const string LanTitle = "Join on this network";
        public const string QuitButton = "Quit";
        // ---- the shop (Shop) -----------------------------------------------------------------------
        public const string ShopTitle = "Shop";
        public const string ShopPrompt = "E: shop";
        public const string ShopNote = "Aboard for the next voyage only";
        public const string ShopClose = "E or Esc: close";
        public const string ShopBought = "Bought";
        public static readonly string[] ShopItems = { "Spare tape roll", "Spare paste tub", "Spare bucket", "Bag of bungs", "Second harpoon", "Hearty meal" };
        // TODO(joel): stand-in words for the ship line on the tavern's HUD.
        public const string ShipLabel = "Ship";
        public static string ShipHint(string ship, string key) => key + ": change ship, now the " + ship;
        public const string BackButton = "Back";   // TODO(joel): a stand-in word for the menu's step back
        public const string CancelButton = "Cancel";
        public static string Joining(string address) => "Joining " + address + " ...";
        public const string JoiningFriend = "Found them. Climbing aboard ...";
        public const string AnsweringInvite = "Answering the Steam invite ...";
        public const string SteamNotRunning = "Steam is not running";
        // TODO(joel): stand-in words for the menu with Steam as the main way in.
        public const string LanButton = "LAN";
        public const string CastingOff = "Casting off ...";   // TODO(joel): a stand-in word for the loading card
        public const string HostWithoutSteam = "Steam is not running: Host starts a crew on this network";

        // ---- Steam invites (MenuScreen, VoyageHud) --------------------------------------------------

        public const string InviteFriendsButton = "Invite Friends";
        public const string CopyButton = "Copy";
        // TODO(joel): stand-in words for the code.
        public const string BoatCode = "Boat code";
        public const string CodeHidden = "?????";
        public static string CopyCodeHint(string key, bool copied) => copied ? "Copied! Now paste it" : key + ": copy for friends";
        public static string FriendsWaiting(int n) => n == 1 ? "1 friend is waiting for the next port" : n + " friends are waiting for the next port";
        public static string SteamIdLine(string id) => "Your Steam ID: " + id;
        public const string InvitesUnavailable = "No boat code from Steam yet. Trying again; your Steam ID works too.";
        public const string SettingUpInvites = "Getting a boat code from Steam ...";
        public const string LeaveSessionFirst = "Leave this session first to answer that Steam invite.";

        public static string InviteProblem(SteamLobby.InviteProblem why, SteamLobby lobby)
        {
            switch (why)
            {
                case SteamLobby.InviteProblem.AlreadyInSession: return LeaveSessionFirst;
                case SteamLobby.InviteProblem.NoHostId: return "That boat has no host to join.";
                case SteamLobby.InviteProblem.BadCode: return "A code is five letters and numbers, like K7MQX.";
                case SteamLobby.InviteProblem.CodeNotFound: return "No boat with that code. Check it with your host.";
                case SteamLobby.InviteProblem.SteamOffline: return "Steam is not running, or it is offline.";
                case SteamLobby.InviteProblem.OtherBuild: return "Different versions: you " + SteamLobby.Build + ", them " + lobby.TheirBuild + ". Get the same one.";
                case SteamLobby.InviteProblem.CrewFull: return "That crew is full.";
                case SteamLobby.InviteProblem.HostGone: return "That boat has gone. Ask for a new code.";
                default: return "Steam would not let you in. Try the code again.";
            }
        }

        public static string EndReason(NetSession.EndKind kind, bool onSteam = false)
        {
            switch (kind)
            {
                case NetSession.EndKind.HostStopped: return "The session stopped.";
                case NetSession.EndKind.Disconnected: return "Lost the host. The session is over.";
                case NetSession.EndKind.CouldNotJoin when onSteam: return "Found the boat, but could not reach your host. Try again.";
                case NetSession.EndKind.CouldNotJoin: return "Could not reach the host. Check the address and that they are hosting.";
                case NetSession.EndKind.RefusedFull: return "That crew is full.";
                case NetSession.EndKind.RefusedVoyage: return "Voyage under way, try again at the dock.";
                default: return "";
            }
        }

        public static string StartFailure(NetSession.StartFailure why)
        {
            switch (why)
            {
                case NetSession.StartFailure.AlreadyInSession: return "Already in a session.";
                case NetSession.StartFailure.NotASteamId: return "That is not a Steam ID (it is a long number).";
                case NetSession.StartFailure.SteamUnavailable: return "Steam is not running or not available.";
                case NetSession.StartFailure.CouldNotStart: return "Could not start the connection.";
                default: return "";
            }
        }

        // ---- settings (MenuScreen) -----------------------------------------------------------------

        public const string SettingsTitle = "Settings";
        // Each setting's name, its choices, and what it does (written at the foot of the page while it is picked).
        // TODO(joel): placeholder words, the agent's.
        public const string HorizonLock = "Horizon lock", HorizonLockHelp = "At 100% the horizon stays level.";
        public const string SloshOnMe = "Slosh on me", SloshOnMeHelp = "How hard the sea throws you about.";
        public const string FieldOfView = "Field of view", FieldOfViewHelp = "How wide you see, in degrees.";
        public const string CameraShake = "Camera shake", CameraShakeHelp = "The jolt when something hits hard.";
        public const string Wobble = "Wobble", WobbleHelp = "How much your own view sways.";
        public const string BoatCodeHelp = "Hide it while you stream. C still copies it.";
        public static readonly string[] WobbleWords = { "Full", "Reduced", "Off" }, ShownHidden = { "Shown", "Hidden" };
        public static string WobbleSetting(WobbleComfort c) => Wobble + ": " + WobbleWords[c == WobbleComfort.Full ? 0 : c == WobbleComfort.Reduced ? 1 : 2].ToLowerInvariant();
        public const string On = "On", Off = "Off";
        public static string Percent(int pct) => pct + "%";
        public static string Times(float scale) => scale.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "x";
        public const string LeaveButton = "Leave crew";
        public const string CloseSettings = "Close";

        // ---- voice (VoicePanel) --------------------------------------------------------------------
        // TODO(joel): stand-in words, the agent's.

        public const string VoiceTitle = "Voice";
        public const string MicLabel = "Mic", MicHelp = "E: try the next microphone.";
        public static string MicName(string device) => device == "" ? "Windows default" : device.Length > 28 ? device.Substring(0, 28) : device;
        public static string MicFine(bool talking) => talking ? "The crew can hear you" : "Say something: the bar should move";
        public const string HeadphonesHint = "Headphones stop echoes.";
        public const string NoMic = "No microphone found";
        public const string MicBlocked = "Silent mic: check it is on, and allowed in Windows privacy settings";
        public static string MicOff(string key) => "Your mic is off. " + key + ": turn it on";
        public const string TryMyself = "Hear myself", TryMyselfHelp = "Your own voice, as the crew gets it.";
        public const string Talk = "Talk", JustSpeak = "Just speak", TalkHelp = "When your microphone opens.";
        public static string HoldToTalk(string key) => "Hold " + key;
        public const string Voices = "Voices";
        public static string TalkingLine(string names) => "Talking: " + names;

        // ---- ashore (VoyageHud, NoticeBoard) --------------------------------------------------------

        public static string PlayerName(int id, int localId) => id == localId ? "You" : id == NetSession.HostId ? "Host" : "Player " + (id + 1);
        public static string SignedEntry(string name, bool signed) => name + (signed ? ": signed on" : ": not signed on");
        public const string SignHint = "E: stick your knife in to sign on";
        public const string UnsignHint = "E: pull your knife out";
        public const string GoToBoardHint = "Sign on at the notice board to sail";
        public static string LastCallLine(string clock) => "Last call: " + clock + ". Then she sails with everyone.";
        public static string CountdownLine(string clock) => "Everyone's signed. Sailing in " + clock;
        // The clock on the board (and in the HUD): minutes and seconds. Scenarios read it back as m:ss.
        public static string BoardClock(int seconds) => (seconds / 60) + ":" + (seconds % 60).ToString("00");
        public static string HostAddress(string address) => "Friends join at: " + address;

        // ---- the looks chest (LooksChest, VoyageHud) -------------------------------------------------

        public const string ChestHint = "E: open the chest and change your look";
        public const string CloseChestHint = "E or Esc: close the chest";
        public const string ChestTitle = "Your look";
        public const string ColourHeading = "Colour";
        public const string HatHeading = "Hat";
        public const string ColourTakenMark = "x";   // on a colour another player has
        // One per hat number (Sim Looks: 0 none, 1 bandana, 2 tricorn, 3 cap, 4 pot, 5 bucket).
        public static readonly string[] HatNames = { "No hat", "Bandana", "Tricorn", "Knitted cap", "Cook's pot", "Bucket" };

        // ---- voyage (VoyageHud) ----------------------------------------------------------------------

        public static string SettingsKeyHint(string key) => key + ": Settings";
        public const string VoyageLabel = "Voyage";
        // TODO(joel): placeholder word, the agent's.
        public const string HealthLabel = "Health";
        // TODO(joel): placeholder words, the agent's.
        public static string OutColdLine(int seconds) => "Out cold. Waking in " + seconds;
        public static string Flood(int pct) => "Flooded: " + pct + "%";
        public const string PastTheLine = "PAST THE LINE - she's going down!";
        public const string Sinking = "She's gone under. Swim!";
        public static string PurseLine(int purse) => "Purse: " + purse;
        // TODO(joel): "Nibbler" is your word; the plural "Nibblers" is the agent's.
        // TODO(joel): placeholder words, the agent's ("Crates aboard").
        public static string CrewLine(int players, int nibblers, int crates) => "Crew: " + players + "   Nibblers aboard: " + nibblers + "   Crates aboard: " + crates;

        // ---- payout (PayoutScreen) -----------------------------------------------------------------

        public const string Delivered = "Delivered!";
        public const string SunkTitle = "Sunk.";
        public const string ConditionReportTitle = "Damage deposit - condition report";
        public const string OpenSmall = "Small holes left open";
        public const string OpenLarge = "Large holes left open";
        public const string Jammed = "Holes plugged with junk";
        public const string Taped = "Holes taped";
        public const string Pasted = "Holes pasted";
        public const string Bunged = "Holes bunged";
        public const string Planked = "Holes planked";
        public const string FloodPoints = "Water aboard (per 5%)";
        public static string PayoutLine(string what, int count, int points) => what + ": " + count + "   (-" + points + ")";
        public static string ConditionLine(int pct) => "Condition: " + pct + "%";
        public static string FeeLine(int fee) => "Delivery fee: " + fee;
        // TODO(joel): placeholder words, the agent's; the bonus per crate is SalvageRules.CrateBonus (a stand-in amount).
        public static string CratesLine(int crates, int bonus) => "Crates salvaged: " + crates + " x " + bonus + " = " + crates * bonus;
        public const string SunkNoFee = "Sunk: no delivery fee";
        public static string PayLine(int pay) => "Your pay: " + pay;
        public static string PurseTotal(int purse) => "Purse: " + purse;
        public static string SailAgainButton(string key) => "Sail again (" + key + ")";
        public const string WaitingForSailAgain = "Waiting for the host to sail again.";
    }
}
