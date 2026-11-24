using FishNet.Broadcast;
using UnityEngine;

namespace Shipfaced.Net
{
    // Every message that crosses the wire. FishNet's code generator writes their serializers.
    // Sender ids never travel inside a client-to-host message; the session supplies them.

    // ---- session plumbing (NetSession) ----

    // Who is in the session, sent by the host to every accepted player after any join or leave.
    public struct RosterMsg : IBroadcast { public int[] Ids; }

    // The host turned this connection away (session full). The client leaves on receipt.
    public struct RefusedMsg : IBroadcast { public string Reason; }

    // Round-trip probe. Either side sends a ping; the other side echoes SentAt back as a pong.
    public struct PingMsg : IBroadcast { public float SentAt; }
    public struct PongMsg : IBroadcast { public float SentAt; }

    // ---- players (PlayerSync) ----

    // Client to host: own pose. Host to all: every player's pose, Id filled in by the host.
    // While Swimming, Pos and Hand are in ocean space (SeaPose.ToOcean), so the swimmer rides the sea in every window.
    public struct PlayerStateMsg : IBroadcast { public int Id; public Vector3 Pos; public float Yaw; public Vector3 Hand; public int HeldProp; public bool Swimming; }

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

    // ---- hull, sea and voyage (SimSync) ----

    // Host to all, reliable, at 10 Hz and on every change. Per-site arrays are indexed by site id.
    // Phase is a VoyagePhase, SiteState a HoleState, SiteFix a FixKind.
    public struct SimSnapshot : IBroadcast
    {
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

    // ---- Scuttlers (Game/Scuttler.cs) ----

    // Host to all, reliable, whenever Scuttlers are spawned or removed (and to a joiner on join): the prop id and position of
    // every live Scuttler. A window creates the ones it lacks and removes the ones not listed.
    public struct ScuttlerRosterMsg : IBroadcast { public int[] Props; public Vector3[] At; }

    // Host to all, reliable, when a Scuttler's phase or target site changes (and to a joiner on join), so every window shows
    // the tell. Phase is a ScuttlerPhase; Site is -1 unless it is walking to or winding up on a site.
    public struct ScuttlerStateMsg : IBroadcast { public int Prop; public byte Phase; public int Site; }

    // ---- bailing (BailSync) ----

    // Client to host: scoop water into the bucket prop the sender holds / tip it out. Only the bucket's prop id travels:
    // that the sender holds it, that it is a bucket, and where it is, are all the host's own state.
    public struct ScoopRequestMsg : IBroadcast { public int Prop; }
    public struct DumpRequestMsg : IBroadcast { public int Prop; }

    // Host to all, reliable, whenever a bucket's litres change (and to a joiner for every bucket holding water).
    public struct BucketStateMsg : IBroadcast { public int Prop; public float Litres; }
}
