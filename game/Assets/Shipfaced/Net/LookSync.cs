using System;
using System.Collections.Generic;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Net
{
    // Every player's look (a colour and a hat), beside PlayerSync on the Net object. The host owns the table.
    //   request  a player asks for a look (LookRequestMsg); the sender comes from the session. The host settles it with
    //            Looks.Settle against the colours of the other players, stores it, and sends the whole table to all. A
    //            player who already has a look and asks for a colour another player has (or no real colour) keeps their
    //            own colour; only a newcomer is given the first free one.
    //            The host applies its own request directly, not through a message.
    //   table    LooksMsg, reliable, to all whenever it changes and to everyone when a player joins. A window shows what the
    //            host's table says, nothing else, including for its own id. A table whose arrays differ in length, or that
    //            holds more than MaxEntries, is ignored.
    // A window asks for Wanted once, the first FixedUpdate it finds itself in a session. A leaver is dropped by the host.
    // The end of a session clears the table.
    public sealed class LookSync : MonoBehaviour
    {
        public const int MaxEntries = 16;

        public static LookSync Instance { get; private set; }

        // What this window asks for on joining; Game sets it from GameSettings. Colour 255: no preference.
        public Look Wanted = new Look { Colour = 255, Hat = 0 };

        // Any player's look changed, or the table was cleared.
        public event Action Changed;

        // How many players have a look in the table.
        public int Count => looks.Count;

        readonly Dictionary<int, Look> looks = new Dictionary<int, Look>();
        readonly List<byte> taken = new List<byte>();
        NetSession session;
        bool asked;

        void Awake()
        {
            Instance = this;
            session = GetComponent<NetSession>();
            session.OnHost<LookRequestMsg>(HostOnRequest);
            session.OnClient<LooksMsg>(ClientOnTable);
            session.PlayerJoined += OnPlayerJoined;
            session.PlayerLeft += OnPlayerLeft;
            session.SessionEnded += _ => { asked = false; Clear(); };
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // A default look (colour 0, no hat) for an id with none.
        public Look LookOf(int id) => looks.TryGetValue(id, out var l) ? l : default;

        // The table holds a look for this id.
        public bool Has(int id) => looks.ContainsKey(id);

        // This window asks for a look; the host settles it.
        public void Request(Look wanted)
        {
            if (!session.InSession) return;
            if (session.IsHost) HostApply(session.LocalId, wanted);
            else session.ToHost(new LookRequestMsg { Colour = wanted.Colour, Hat = wanted.Hat }, true);
        }

        void FixedUpdate()
        {
            if (!session.InSession) { asked = false; return; }
            if (asked) return;
            asked = true;
            Request(Wanted);
        }

        // ---- host --------------------------------------------------------------------------------

        void HostOnRequest(int sender, LookRequestMsg m)
        {
            if (!session.IsHost) return;
            HostApply(sender, new Look { Colour = m.Colour, Hat = m.Hat });
        }

        void HostApply(int id, Look wanted)
        {
            if (!session.IsHost) return;
            taken.Clear();
            foreach (var kv in looks) if (kv.Key != id) taken.Add(kv.Value.Colour);
            bool had = looks.TryGetValue(id, out var old);
            // A player who has a look and asks for a colour they cannot have keeps the one they have.
            if (had && (wanted.Colour >= Looks.Colours || taken.Contains(wanted.Colour)) && !taken.Contains(old.Colour)) wanted.Colour = old.Colour;
            Look settled = Looks.Settle(wanted, taken);
            if (had && old == settled) return;
            looks[id] = settled;
            SendTable();
            Changed?.Invoke();
        }

        void OnPlayerJoined(int id)
        {
            if (session.IsHost) SendTable();
        }

        void OnPlayerLeft(int id)
        {
            if (!session.IsHost) return;
            if (!looks.Remove(id)) return;
            SendTable();
            Changed?.Invoke();
        }

        void SendTable()
        {
            int n = looks.Count;
            var m = new LooksMsg { Ids = new int[n], Colours = new byte[n], Hats = new byte[n] };
            int i = 0;
            foreach (var kv in looks)
            {
                m.Ids[i] = kv.Key;
                m.Colours[i] = kv.Value.Colour;
                m.Hats[i] = kv.Value.Hat;
                i++;
            }
            session.ToAll(m, true);
        }

        // ---- client ------------------------------------------------------------------------------

        void ClientOnTable(LooksMsg m)
        {
            if (session.IsHost) return;   // the host hears its own broadcast too
            if (m.Ids == null || m.Colours == null || m.Hats == null) return;
            int n = m.Ids.Length;
            if (n > MaxEntries || m.Colours.Length != n || m.Hats.Length != n) return;
            var next = new Dictionary<int, Look>(n);
            for (int i = 0; i < n; i++) next[m.Ids[i]] = new Look { Colour = m.Colours[i], Hat = m.Hats[i] };
            bool same = next.Count == looks.Count;
            if (same) foreach (var kv in next) if (!looks.TryGetValue(kv.Key, out var l) || l != kv.Value) { same = false; break; }
            if (same) return;
            looks.Clear();
            foreach (var kv in next) looks[kv.Key] = kv.Value;
            Changed?.Invoke();
        }

        void Clear()
        {
            looks.Clear();
            Changed?.Invoke();
        }
    }
}
