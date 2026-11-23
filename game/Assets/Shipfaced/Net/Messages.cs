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
    public struct PlayerStateMsg : IBroadcast { public int Id; public Vector3 Pos; public float Yaw; public Vector3 Hand; public int HeldProp; }

    // ---- props (PropSync) ----

    // Host to all at 30 Hz, one per prop. Seq drops out-of-order arrivals. Holder is -1 when free.
    public struct PropStateMsg : IBroadcast { public int Id; public uint Seq; public Vector3 Pos; public Quaternion Rot; public int Holder; }

    // Client to host. The first request the host receives for a free prop wins.
    public struct GrabRequestMsg : IBroadcast { public int Prop; }

    // Client to host: the grabber's simulated pose of the prop it holds, at 30 Hz.
    public struct HoldPoseMsg : IBroadcast { public int Prop; public Vector3 Pos; public Quaternion Rot; public Vector3 Velocity; }

    // Client to host: let go at this pose with this velocity.
    public struct ReleaseRequestMsg : IBroadcast { public int Prop; public Vector3 Pos; public Quaternion Rot; public Vector3 Velocity; }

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
}
