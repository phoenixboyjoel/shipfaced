using FishNet.Broadcast;
using UnityEngine;

namespace Shipfaced.Net
{
    // Every message that crosses the wire. FishNet's code generator writes their serializers.
    // Sender ids never travel inside a client-to-host message; the session supplies them.

    // ---- session plumbing (NetSession) ----

    // Who is in the session, sent by the host to every accepted player after any join or leave.
    public struct RosterMsg : IBroadcast { public int[] Ids; }

    // The host turned this connection away. Kind is a RefuseKind; Reason is log text. The client leaves on receipt.
    public enum RefuseKind : byte { Full, VoyageUnderWay }
    public struct RefusedMsg : IBroadcast { public string Reason; public byte Kind; }

    // Round-trip probe. Either side sends a ping; the other side echoes SentAt back as a pong.
    public struct PingMsg : IBroadcast { public float SentAt; }
    public struct PongMsg : IBroadcast { public float SentAt; }

    // ---- players (PlayerSync) ----

    // Client to host: own pose. Host to all: every player's pose, Id filled in by the host.
    // While Swimming, Pos and Hand are in ocean space (SeaPose.ToOcean), so the swimmer rides the sea in every window.
    public struct PlayerStateMsg : IBroadcast { public int Id; public Vector3 Pos; public float Yaw; public Vector3 Hand; public int HeldProp; public bool Swimming; }

    // Host to one player, reliable: move. That player's own window applies it to its own movement; nobody else hears it.
    public struct KnockMsg : IBroadcast { public Vector3 Velocity; }

    // ---- the sea (Game/SeaBursts.cs) ----

    // Host to all, reliable: a sea is drawing up; Ramp.BurstTellSeconds from now it bursts the hull open at these hole sites.
    // Rock: a rock is coming up instead, on the first site's side, and hits in Ramp.RockTellSeconds.
    public struct BurstMsg : IBroadcast { public int[] Sites; public bool Rock; }

    // ---- fists (Game/Fists.cs) ----

    // Client to host, reliable: I threw a punch and my window says it landed on this. Kind is a PunchTarget; Target is a prop id
    // or an arm id (unused for Nothing). The host checks what it can from its own records and applies the result.
    public struct PunchMsg : IBroadcast { public byte Kind; public int Target; }
    // Host to all, reliable, once for every punch it accepted: who swung, what it landed on by the host's judgement (Nothing: a
    // miss), and where.
    public struct PunchedMsg : IBroadcast { public int Player; public byte Kind; public int Target; public Vector3 At; }

    // ---- the arm (Game/ArmCrew.cs) ----

    // Host to all, reliable, whenever an arm starts, loses a point or lets go. StartedAt and EndedAt are the host's sea time
    // (SimSync.SeaTime); every window works the phase out from its own copy of that clock. End is an ArmEnd.
    public struct ArmStateMsg : IBroadcast { public int Id; public byte Place; public float StartedAt; public byte Points, MaxPoints; public byte End; public float EndedAt; }
    // Host to all, reliable (Game/Snatch.cs): this arm has this player round the middle from At, in the host's sea time; Over: it
    // will throw them over the side.
    public struct ArmSnatchMsg : IBroadcast { public int Arm, Player; public float At; public bool Over; }

    // ---- health (Game/CrewVitals.cs) ----

    // Host to all, reliable, whenever a player's health, out-cold state or wobble level changes, and for every player at cast-off.
    // WakeIn: seconds until an out-cold player wakes by itself (0 when awake). Wobble: the player's wobble level, 0 to 5.
    public struct VitalsMsg : IBroadcast { public int Player; public byte Health; public bool OutCold; public float WakeIn; public byte Wobble; }

    // Client to host at 10 Hz while the sender holds Use on an out-cold player; Holding false, reliable, when it lets go.
    public struct ReviveHoldMsg : IBroadcast { public int Target; public bool Holding; }

    // Client to host, reliable: a swig from this barrel (its prop id).
    public struct SwigRequestMsg : IBroadcast { public int Prop; }
    // Host to all, reliable, for every swig it allowed: who, which barrel, what the barrel holds now, and whether it gave anything
    // (false: it was empty).
    public struct SwiggedMsg : IBroadcast { public int Player, Prop; public byte Left; public bool Gave; }
    // Host to all, reliable, at cast-off and on a reset: the swigs in each barrel, by prop id 0, 1, 2.
    public struct BarrelsMsg : IBroadcast { public byte[] Left; }
    // Client to host, reliable: with this mug in hand, fill it at the keg (Fill) or drink it.
    public struct MugRequestMsg : IBroadcast { public int Prop; public bool Fill; }
    // Host to all, reliable: whether this mug is full now; Drinker is who just drank it (-1: nobody, it was filled or reset).
    public struct MugStateMsg : IBroadcast { public int Prop; public bool Full; public int Drinker; }

    // ---- looks (LookSync) ----

    // Client to host, reliable: the look this player asks for. Colour 255 (or any value past Looks.Colours) means "give me the
    // first free one". The host settles it; the sender is the session's sender id, never a field here.
    public struct LookRequestMsg : IBroadcast { public byte Colour, Hat; }

    // Host to all, reliable: the whole look table, three arrays of one length (player id, colour, hat). A window that
    // receives one with arrays of different lengths, or longer than LookSync.MaxEntries, ignores it.
    public struct LooksMsg : IBroadcast { public int[] Ids; public byte[] Colours, Hats; }

    // ---- props (PropSync) ----

    // Host to all at 30 Hz, one per prop. Seq drops out-of-order arrivals. Holder is -1 when free.
    // Mode is a PropMode. For a Floating prop Pos is its ocean-space position (only x and z matter: every machine bobs
    // it from its own sea time) and Rot is unused. Grant counts the host's grants of this prop, so a client can tell
    // a grant answering its request from a state about an earlier hold.
    public struct PropStateMsg : IBroadcast { public int Id; public uint Seq; public Vector3 Pos; public Quaternion Rot; public int Holder; public byte Mode; public int Grant; }

    // Client to host. The first request the host receives for a free prop wins.
    public struct GrabRequestMsg : IBroadcast { public int Prop; }

    // Client to host: the grabber's simulated pose of the prop it holds, at 30 Hz.
    public struct HoldPoseMsg : IBroadcast { public int Prop; public Vector3 Pos; public Quaternion Rot; public Vector3 Velocity; }

    // Client to host: let go at this pose with this velocity.
    public struct ReleaseRequestMsg : IBroadcast { public int Prop; public Vector3 Pos; public Quaternion Rot; public Vector3 Velocity; }

    // Client to host: hook this floating prop back aboard, landing near the sender.
    public struct HookRequestMsg : IBroadcast { public int Prop; }

    // Client to host: take this floating prop into my hands (a hand at the rail).
    public struct FloaterGrabMsg : IBroadcast { public int Prop; }

    // Host to all, reliable: every scene prop back at its spawn as it was (Sail Again). Each window resets its own copy.
    public struct PropsResetMsg : IBroadcast { }

    // ---- gadget slots (GadgetSync) ----

    // Client to host, reliable: stow what I hold into my gadget slot (Stow), or take my gadget out into my hands. Which prop,
    // and whether the sender may, is the host's own state: only the choice travels.
    public struct GadgetRequestMsg : IBroadcast { public bool Stow; }

    // Host to all, reliable, on every change and to everyone when a player joins: every filled slot, as two arrays of one
    // length (player id, the prop id stowed in that player's slot). A player not listed has an empty slot.
    public struct GadgetStateMsg : IBroadcast { public int[] Players; public int[] Props; }

    // ---- hull, sea and voyage (SimSync) ----

    // Host to all, reliable, at 10 Hz and on every change. Per-site arrays are indexed by site id.
    // Phase is a VoyagePhase, SiteState a HoleState, SiteFix a FixKind. Epoch counts the host's hull resets (SimSync.Epoch):
    // a client drops a snapshot from before a reset it already knows of.
    public struct SimSnapshot : IBroadcast
    {
        public int Epoch;
        public float SeaTime, Intensity, Flood, SinkExtra, ListSide, Progress;
        public byte Phase;
        public bool PastTheLine, Sunk;
        public byte[] SiteState, SiteFix, SiteHits;
    }

    // ---- fixing holes (FixSync) ----

    // Client to host at 10 Hz while the sender holds Use on a hole site; Holding false when it lets go. Which tool the
    // sender holds, and whether it is close enough, is the host's own state: nothing else travels.
    public struct FixHoldMsg : IBroadcast { public int Site; public bool Holding; }

    // Client to host: Use pressed on a hole site. Holding a prop that is not a tool jams it into a leaking hole; with empty
    // hands it pulls a jammed prop out. The host decides which from its own state.
    public struct SiteUseMsg : IBroadcast { public int Site; }

    // Host to all, reliable, at 10 Hz and on every change. Per-site arrays indexed by site id: fix progress 0 to 1, the
    // fixer's player id (-1 for nobody), the id of the prop jammed in the hole (-1 for none).
    public struct FixStateMsg : IBroadcast { public float[] Progress; public int[] Fixer; public int[] Jammed; }

    // Host to all, reliable, whenever a tool's uses change (and to a joiner for every changed tool). Uses 0: the tool is
    // used up and its prop is gone.
    public struct ToolUsesMsg : IBroadcast { public int Prop; public int Uses; }

    // ---- Nibblers (Game/Nibbler.cs) ----

    // Host to all, reliable, whenever Nibblers are spawned or removed (and to a joiner on join): the prop id and position of
    // every live Nibbler. A window creates the ones it lacks and removes the ones not listed.
    public struct NibblerRosterMsg : IBroadcast { public int[] Props; public Vector3[] At; }

    // Host to all, reliable, when a Nibbler's phase or target site changes (and to a joiner on join), so every window shows
    // the tell. Phase is a NibblerPhase; Site is -1 unless it is walking to or winding up on a site. Player is the player a
    // Lunging or Growling Nibbler is after (-1 otherwise); Angry is true while it cannot be grabbed.
    public struct NibblerStateMsg : IBroadcast { public int Prop; public byte Phase; public int Site; public int Player; public bool Angry; }

    // ---- salvage crates (Game/SalvageCrew.cs) ----

    // Host to all, reliable, whenever crates are added or removed (and to a joiner on join): the prop id and world position
    // of every live salvage crate. A window creates the ones it lacks and removes the ones not listed.
    public struct SalvageRosterMsg : IBroadcast { public int[] Props; public Vector3[] At; }

    // ---- bailing (BailSync) ----

    // Client to host: scoop water into the bucket prop the sender holds / tip it out. Only the bucket's prop id travels:
    // that the sender holds it, that it is a bucket, and where it is, are all the host's own state.
    public struct ScoopRequestMsg : IBroadcast { public int Prop; }
    public struct DumpRequestMsg : IBroadcast { public int Prop; }

    // Host to all, reliable, whenever a bucket's litres change (and to a joiner for every bucket holding water).
    public struct BucketStateMsg : IBroadcast { public int Prop; public float Litres; }

    // ---- the run (Game/RunFlow.cs) ----

    // Client to host, reliable: this player signs on at the notice board (or takes it back). Only counts at the dock, before
    // the departure, from a player the host has standing at the board.
    public struct ReadyMsg : IBroadcast { public bool Ready; }

    // Host to all, reliable, on every change, on join, and once a second while a board clock runs: who has signed on, the
    // purse, the voyages done, the board's state (Sign is a SignOnState) and the seconds left on its clock (real seconds).
    public struct RunStateMsg : IBroadcast { public int[] Ready; public int Purse, Voyages; public byte Sign; public float SignLeft; public byte Place, Ship; }

    // Client to host, reliable: take this ship (Boats.All index) for the next voyage. Only at the dock, before the
    // departure, from a player the host has standing at the board; it clears who has signed.
    public struct ShipMsg : IBroadcast { public byte Ship; }

    // ---- the wheel (Game/Helm.cs) ----

    // Client to host, reliable: I take the wheel (Hold), with the sail let right out or not (Fast), or let go of it.
    public struct HelmMsg : IBroadcast { public bool Hold, Fast; }
    // Host to all, reliable, on every change: who has the wheel (-1 for nobody) and whether they are pushing it.
    public struct HelmStateMsg : IBroadcast { public int Player; public bool Fast; }

    // Host to all, reliable: the board said go. Every window fades to black and comes to on the dinghy at the deck point of
    // its own place in Ids (every player id, ascending). Epoch is the host's hull epoch.
    public struct DepartMsg : IBroadcast { public int Epoch; public int[] Ids; }

    // Host to all, reliable: Sail Again. Every window puts its fresh hull at the dock (Epoch is the host's hull epoch after
    // the reset, SimSync.ClientResetToDock), then its own player back ashore at their spot, and clears the payout.
    public struct DockResetMsg : IBroadcast { public int Epoch; public byte Place, Ship; public bool Refit; }

    // ---- the shop (Game/Shop.cs) ----

    // Client to host, reliable: buy this item (Shop.Item) from the crew's purse. Only at the dock, before the departure, from
    // a player the host has standing at the bar, for an item not yet bought and a purse that covers it.
    public struct BuyMsg : IBroadcast { public byte Item; }

    // Host to all, reliable, on every change and on join: the items bought for the next voyage, one bit an item.
    public struct ShopMsg : IBroadcast { public int Bought; }

    // Host to all, reliable, at cast-off: what was bought is aboard for this voyage (one bit an item). Every window builds
    // the spare things on deck from it.
    public struct KitMsg : IBroadcast { public int Aboard; }

    // Host to all, reliable: this player's hearty meal took a point of harm for them and is spent.
    public struct MealUsedMsg : IBroadcast { public int Player; }

    // Host to all, reliable, once when a voyage ends: the condition report, the fee, the salvage crates the host counted
    // aboard and the bonus per crate, the pay and the purse after it.
    public struct PayoutMsg : IBroadcast
    {
        public int Voyage, OpenSmall, OpenLarge, Jammed, Taped, Pasted, Bunged, Planked, FloodPoints, ConditionPct, Fee, Pay, Purse;
        public int Crates, CrateBonus;                // Pay includes Crates * CrateBonus
        public bool Sunk;
    }
}
