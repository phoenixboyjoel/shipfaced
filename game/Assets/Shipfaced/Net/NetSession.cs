using System;
using System.Collections.Generic;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Transporting;
using FishNet.Transporting.Tugboat;
using Steamworks;
using UnityEngine;

namespace Shipfaced.Net
{
    // Who is in the session and how messages travel. Hand-rolled over FishNet broadcasts; no NetworkObjects.
    // Player ids: the host is HostId (0) and does not run a FishNet client; a joiner is its FishNet ClientId + 1.
    // The host delivers its own messages to itself directly: ToHost on the host calls the host handlers with
    // sender HostId, and ToAll/To reaching HostId call the client handlers.
    // A joiner is "in the session" once the host's roster lists it; a refused joiner never is.
    // Command line: -maxplayers n (host, default and cap 6), -latency n (added delay in ms, development builds).
    public sealed class NetSession : MonoBehaviour
    {
        public const int HostId = 0;                       // joiners are FishNet ClientId + 1
        public const int DefaultMaxPlayers = 6;
        const uint SteamAppId = 480;                       // Spacewar, FishyFacepunch's default, until Task 12
        const float TimeoutSeconds = 10f;                  // Tugboat's own default is 1800 s
        const float PingInterval = 0.25f;
        const float RefusedLingerSeconds = 1.5f;           // time for a refused client to hear why before the kick
        const string ManagerName = "NetworkManager";

        public static NetSession Instance { get; private set; }

        public bool IsHost { get; private set; }
        public bool IsClient { get; private set; }
        public bool InSession { get; private set; }
        public int LocalId { get; private set; } = -1;
        public IReadOnlyCollection<int> PlayerIds => players;
        public int MaxPlayers { get; private set; } = DefaultMaxPlayers;

        public event Action<int> PlayerJoined, PlayerLeft;
        public event Action<string> SessionEnded;          // reason text

        public int SimulatedLagMs { get => lagMs; set { lagMs = Mathf.Max(0, value); ApplyLag(); } }
        public float RoundTripSeconds { get; private set; }

        readonly HashSet<int> players = new HashSet<int>();
        readonly Dictionary<int, NetworkConnection> joiners = new Dictionary<int, NetworkConnection>();
        readonly HashSet<NetworkConnection> joinerConns = new HashSet<NetworkConnection>();
        readonly Dictionary<NetworkConnection, float> refusing = new Dictionary<NetworkConnection, float>();
        readonly List<NetworkConnection> expired = new List<NetworkConnection>();
        readonly Dictionary<Type, Delegate> hostHandlers = new Dictionary<Type, Delegate>();
        readonly Dictionary<Type, Delegate> clientHandlers = new Dictionary<Type, Delegate>();
        readonly List<Action<NetworkManager>> registrations = new List<Action<NetworkManager>>();

        NetworkManager nm;
        DefaultPrefabObjects prefabs;
        int lagMs;
        float nextPing;
        string refusedReason;
        bool endPending;
        string endReason;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("NetSession: a second session object was created and removed");
                Destroy(this);
                return;
            }
            Instance = this;
            MaxPlayers = Mathf.Clamp(IntArg("-maxplayers", DefaultMaxPlayers), 1, DefaultMaxPlayers);
            lagMs = Mathf.Max(0, IntArg("-latency", 0));

            OnHost<PingMsg>((id, m) => To(id, new PongMsg { SentAt = m.SentAt }, false));
            OnHost<PongMsg>((id, m) => { if (id != HostId) SampleRoundTrip(m.SentAt); });
            OnClient<PingMsg>(m => { if (!IsHost) ToHost(new PongMsg { SentAt = m.SentAt }, false); });
            OnClient<PongMsg>(m => { if (!IsHost) SampleRoundTrip(m.SentAt); });
            OnClient<RosterMsg>(OnRoster);
            OnClient<RefusedMsg>(OnRefused);
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            DestroyManager();
        }

        // A quitting host tells its clients now rather than leaving them to time out.
        void OnApplicationQuit()
        {
            if (nm == null) return;
            if (nm.ServerManager.Started) nm.ServerManager.StopConnection(true);
            if (nm.ClientManager.Started) nm.ClientManager.StopConnection();
        }

        void Update()
        {
            if (endPending) { FlushEnd(); return; }
            if (nm == null) return;

            if (IsHost && refusing.Count > 0)
            {
                expired.Clear();
                foreach (var kv in refusing) if (Time.unscaledTime >= kv.Value) expired.Add(kv.Key);
                foreach (var c in expired) { refusing.Remove(c); if (c.IsActive) c.Disconnect(false); }
            }

            if (InSession && Time.unscaledTime >= nextPing)
            {
                nextPing = Time.unscaledTime + PingInterval;
                var ping = new PingMsg { SentAt = Time.realtimeSinceStartup };
                if (IsHost) { if (joinerConns.Count > 0) ToAll(ping, false); }
                else ToHost(ping, false);
            }
        }

        // ---- starting and leaving ----------------------------------------------------------

        public bool HostLan() => StartHost(false);

        public bool JoinLan(string ip) => StartClient(false, ip);

        // Lobbies and invites are Task 12. These pick the Steam transport and fail softly without Steam.
        public bool HostSteam() => TryInitSteam() && StartHost(true);

        public bool JoinSteam(string hostSteamId)
        {
            if (!ulong.TryParse(hostSteamId, out _))
            {
                Debug.LogWarning("NetSession: '" + hostSteamId + "' is not a Steam id");
                return false;
            }
            return TryInitSteam() && StartClient(true, hostSteamId);
        }

        public void Leave() => EndSession("left the session");

        bool StartHost(bool steam)
        {
            if (!ReadyToStart()) return false;
            CreateManager(steam);
            // One slot beyond the player cap, so a refused joiner can still connect long enough to hear why.
            nm.TransportManager.Transport.SetMaximumClients(MaxPlayers);
            if (!nm.ServerManager.StartConnection())
            {
                Debug.LogWarning("NetSession: could not start hosting");
                DestroyManager();
                return false;
            }
            IsHost = true;
            InSession = true;
            LocalId = HostId;
            players.Add(HostId);
            return true;
        }

        bool StartClient(bool steam, string address)
        {
            if (!ReadyToStart()) return false;
            CreateManager(steam);
            if (!nm.ClientManager.StartConnection(address))
            {
                Debug.LogWarning("NetSession: could not start joining " + address);
                DestroyManager();
                return false;
            }
            IsClient = true;
            return true;
        }

        bool ReadyToStart()
        {
            if (endPending) FlushEnd();
            if (IsHost || IsClient)
            {
                Debug.LogWarning("NetSession: already in a session; Leave() first");
                return false;
            }
            return true;
        }

        static bool TryInitSteam()
        {
            try
            {
                if (!SteamClient.IsValid) SteamClient.Init(SteamAppId, true);
                if (SteamClient.IsValid) return true;
                Debug.LogWarning("NetSession: Steam did not initialise");
            }
            catch (Exception e)
            {
                Debug.LogWarning("NetSession: Steam is not available (" + e.Message + ")");
            }
            return false;
        }

        // Ends the session at once for every reader, but tears FishNet down from Update: this can be called
        // from inside FishNet's own callbacks, where destroying the manager is not safe.
        void EndSession(string reason)
        {
            if (!IsHost && !IsClient) return;
            IsHost = IsClient = InSession = false;
            LocalId = -1;
            players.Clear();
            joiners.Clear();
            joinerConns.Clear();
            refusing.Clear();
            refusedReason = null;
            RoundTripSeconds = 0f;
            endReason = reason;
            endPending = true;
        }

        void FlushEnd()
        {
            endPending = false;
            DestroyManager();
            Debug.Log("NetSession: session ended (" + endReason + ")");
            SessionEnded?.Invoke(endReason);
        }

        void CreateManager(bool steam)
        {
            DestroyManager();
            var go = new GameObject(ManagerName);
            go.SetActive(false); // so the manager's Awake runs after the fields below are set
            nm = go.AddComponent<NetworkManager>();
            prefabs = ScriptableObject.CreateInstance<DefaultPrefabObjects>();
            nm.SpawnablePrefabs = prefabs;
            Transport transport = steam ? go.AddComponent<FishyFacepunch.FishyFacepunch>() : (Transport)go.AddComponent<Tugboat>();
            go.SetActive(true);
            transport.SetTimeout(TimeoutSeconds, true);
            transport.SetTimeout(TimeoutSeconds, false);

            nm.ServerManager.OnServerConnectionState += OnServerState;
            nm.ServerManager.OnAuthenticationResult += OnAuthenticated;
            nm.ServerManager.OnRemoteConnectionState += OnRemoteState;
            nm.ClientManager.OnClientConnectionState += OnClientState;
            nm.ClientManager.OnAuthenticated += OnClientAuthenticated;
            foreach (var register in registrations) register(nm);
            ApplyLag();
        }

        void DestroyManager()
        {
            if (nm != null)
            {
                if (nm.ServerManager.Started) nm.ServerManager.StopConnection(true);
                if (nm.ClientManager.Started) nm.ClientManager.StopConnection();
                // Immediate, so a new manager created this frame is not destroyed as a duplicate by FishNet.
                DestroyImmediate(nm.gameObject);
                nm = null;
            }
            if (prefabs != null) { Destroy(prefabs); prefabs = null; }
        }

        void ApplyLag()
        {
            if (nm == null) return;
            var sim = nm.TransportManager.LatencySimulator;
            sim.SetLatency(lagMs);
            sim.SetEnabled(lagMs > 0);
        }

        // ---- host side -----------------------------------------------------------------------

        void OnServerState(ServerConnectionStateArgs a)
        {
            if (a.ConnectionState == LocalConnectionState.Stopped && IsHost) EndSession("the host stopped");
        }

        void OnAuthenticated(NetworkConnection conn, bool ok)
        {
            if (!ok || !IsHost) return;
            if (players.Count >= MaxPlayers)
            {
                string why = "the session is full (" + MaxPlayers + " players)";
                Debug.Log("NetSession: refused connection " + conn.ClientId + ": " + why);
                nm.ServerManager.Broadcast(conn, new RefusedMsg { Reason = why }, true, Channel.Reliable);
                refusing[conn] = Time.unscaledTime + RefusedLingerSeconds;
                return;
            }
            int id = conn.ClientId + 1;
            joiners[id] = conn;
            joinerConns.Add(conn);
            players.Add(id);
            Debug.Log("NetSession: player " + id + " joined");
            PlayerJoined?.Invoke(id);
            SendRoster();
        }

        void OnRemoteState(NetworkConnection conn, RemoteConnectionStateArgs a)
        {
            if (a.ConnectionState != RemoteConnectionState.Stopped) return;
            refusing.Remove(conn);
            if (!joinerConns.Remove(conn)) return;
            int id = conn.ClientId + 1;
            joiners.Remove(id);
            players.Remove(id);
            Debug.Log("NetSession: player " + id + " left");
            PlayerLeft?.Invoke(id);
            SendRoster();
        }

        void SendRoster()
        {
            var ids = new int[players.Count];
            players.CopyTo(ids);
            ToAll(new RosterMsg { Ids = ids }, true);
        }

        // ---- client side ---------------------------------------------------------------------

        void OnClientState(ClientConnectionStateArgs a)
        {
            if (a.ConnectionState != LocalConnectionState.Stopped || !IsClient) return;
            if (refusedReason != null) EndSession("refused by the host: " + refusedReason);
            else if (InSession) EndSession("disconnected from the host");
            else EndSession("could not join the host");
        }

        void OnClientAuthenticated()
        {
            if (IsClient) LocalId = nm.ClientManager.Connection.ClientId + 1;
        }

        void OnRoster(RosterMsg m)
        {
            if (!IsClient || m.Ids == null) return;
            var now = new HashSet<int>(m.Ids);
            if (!InSession)
            {
                if (LocalId < 0 || !now.Contains(LocalId)) return;
                InSession = true;
                players.Add(LocalId);
            }
            var gone = new List<int>();
            foreach (int id in players) if (!now.Contains(id)) gone.Add(id);
            foreach (int id in gone) { players.Remove(id); PlayerLeft?.Invoke(id); }
            foreach (int id in now) if (players.Add(id)) PlayerJoined?.Invoke(id);
        }

        void OnRefused(RefusedMsg m)
        {
            if (!IsClient || IsHost) return;
            refusedReason = m.Reason;
            EndSession("refused by the host: " + m.Reason);
        }

        void SampleRoundTrip(float sentAt)
        {
            float sample = Time.realtimeSinceStartup - sentAt;
            RoundTripSeconds = RoundTripSeconds <= 0f ? sample : Mathf.Lerp(RoundTripSeconds, sample, 0.2f);
        }

        // ---- messages --------------------------------------------------------------------------

        // Host handlers; the sender id comes from the connection, never from the message.
        public void OnHost<T>(Action<int, T> handler) where T : struct, IBroadcast
        {
            if (hostHandlers.TryGetValue(typeof(T), out var existing)) { hostHandlers[typeof(T)] = Delegate.Combine(existing, handler); return; }
            hostHandlers[typeof(T)] = handler;
            Action<NetworkManager> register = m => m.ServerManager.RegisterBroadcast<T>(ReceiveOnHost);
            registrations.Add(register);
            if (nm != null) register(nm);
        }

        public void OnClient<T>(Action<T> handler) where T : struct, IBroadcast
        {
            if (clientHandlers.TryGetValue(typeof(T), out var existing)) { clientHandlers[typeof(T)] = Delegate.Combine(existing, handler); return; }
            clientHandlers[typeof(T)] = handler;
            Action<NetworkManager> register = m => m.ClientManager.RegisterBroadcast<T>(ReceiveOnClient);
            registrations.Add(register);
            if (nm != null) register(nm);
        }

        // On the host this calls the host handlers directly. A joiner sends only once it is in the session.
        public void ToHost<T>(T m, bool reliable) where T : struct, IBroadcast
        {
            if (IsHost) { DeliverToHost(HostId, m); return; }
            if (IsClient && InSession && nm != null) nm.ClientManager.Broadcast(m, ChannelFor(reliable));
        }

        // Host only: every player in the session, the host's own client handlers included.
        public void ToAll<T>(T m, bool reliable) where T : struct, IBroadcast
        {
            if (!IsHost) return;
            if (joinerConns.Count > 0) nm.ServerManager.Broadcast(joinerConns, m, true, ChannelFor(reliable));
            DeliverToClient(m);
        }

        // Host only: one player.
        public void To<T>(int id, T m, bool reliable) where T : struct, IBroadcast
        {
            if (!IsHost) return;
            if (id == HostId) DeliverToClient(m);
            else if (joiners.TryGetValue(id, out var conn)) nm.ServerManager.Broadcast(conn, m, true, ChannelFor(reliable));
        }

        void ReceiveOnHost<T>(NetworkConnection conn, T m, Channel channel) where T : struct, IBroadcast
        {
            if (IsHost && joinerConns.Contains(conn)) DeliverToHost(conn.ClientId + 1, m);
        }

        void ReceiveOnClient<T>(T m, Channel channel) where T : struct, IBroadcast
        {
            if (IsClient) DeliverToClient(m);
        }

        void DeliverToHost<T>(int sender, T m)
        {
            if (hostHandlers.TryGetValue(typeof(T), out var d)) ((Action<int, T>)d)(sender, m);
        }

        void DeliverToClient<T>(T m)
        {
            if (clientHandlers.TryGetValue(typeof(T), out var d)) ((Action<T>)d)(m);
        }

        static Channel ChannelFor(bool reliable) => reliable ? Channel.Reliable : Channel.Unreliable;

        static int IntArg(string name, int fallback)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name && int.TryParse(args[i + 1], out int v)) return v;
            return fallback;
        }
    }
}
