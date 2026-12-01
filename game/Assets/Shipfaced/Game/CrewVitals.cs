using System;
using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // Each player's health (threats design 5.6), its logic and its net; nothing here draws. The host keeps one Vitals for each
    // player in the session (made when first needed, forgotten when the player leaves) and tells every window each change
    // (VitalsMsg). HostHurt takes health only while hosting, Hurting, Sailing, for a player in the session who can be hurt
    // (awake and past the safe time after waking). Each physics step the host counts an out-cold player toward waking (Tick)
    // while Sailing; off it (at the dock, on arrival, on sinking, after a reset) any player not full and awake is made so
    // (plan's ruling: the design says only that health is full at cast-off and that there is none in the tavern). At cast-off
    // (HostBeginVoyage, from RunFlow.HostCastOff) and on a hull reset everyone is made full and awake and every window told.
    // Every window keeps what it was last told (HealthOf, IsOutCold, WakeInOf) and raises HealthChanged and OutColdChanged
    // for what changed; the host applies its own change at once and ignores its own broadcast, as ArmCrew does. At session
    // end everyone is forgotten. When a hurt puts a player out cold the host empties its hands (PropSync.HostDropHeldBy) and
    // counts it (HostOutColds); under way, an out-cold player the host has as swimming wakes at once with one (Vitals.IntoSea).
    // What an out-cold player may not do is refused elsewhere (Boot wires PropSync.GrabAllowed, FloaterSync.HookAllowed,
    // FixSync.CanAct and Fists.Vitals to IsOutCold); what its own window does is VitalsView's.
    public sealed class CrewVitals : MonoBehaviour
    {
        public static CrewVitals Instance { get; private set; }
        public static bool Hurting;                                        // false in an -autotest run until a scenario sets it: HostHurt does nothing
        public static float OutColdSeconds = VitalsRules.OutColdSeconds;   // a scenario may shorten it for a step, as NibblerCrew.StruggleSeconds

        internal NetSession Session;
        internal PlayerSync Players;
        internal PropSync Props;

        public event Action<int, int, int> HealthChanged;   // every window: (player, before, after)
        public event Action<int, bool> OutColdChanged;      // every window: (player, out cold now)

        public int HostHurts { get; private set; }          // host: hurts that took health
        public int HostOutColds { get; private set; }       // host: times a player went out cold

        struct Known { public int Health; public bool OutCold; public float WakeAt; public byte Wobble; }

        readonly Dictionary<int, Vitals> vitals = new Dictionary<int, Vitals>();   // host
        readonly Dictionary<int, Known> known = new Dictionary<int, Known>();      // every window: what it was last told
        readonly List<int> pending = new List<int>();
        readonly List<int> scratch = new List<int>();

        bool Hosting => Session != null && Session.IsHost && Session.InSession;

        void Awake()
        {
            Instance = this;
            Hurting = AutoTest.Arg("-autotest") == null;
        }

        void Start()
        {
            Session.OnClient<VitalsMsg>(OnVitals);
            Session.PlayerLeft += Forget;
            Session.SessionEnded += _ => ForgetAll();
            var sim = SimSync.Instance;
            if (sim != null) sim.HostWasReset += () => { if (Hosting) HostBeginVoyage(); };
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ---- every window ------------------------------------------------------------------------

        // What this window was last told; MaxHealth for a player it has not heard of.
        public int HealthOf(int player) => known.TryGetValue(player, out Known k) ? k.Health : VitalsRules.MaxHealth;

        public bool IsOutCold(int player) => known.TryGetValue(player, out Known k) && k.OutCold;

        // Seconds left by this window's own count; 0 when awake.
        public float WakeInOf(int player) => known.TryGetValue(player, out Known k) && k.OutCold ? Mathf.Max(0f, k.WakeAt - Time.time) : 0f;

        void OnVitals(VitalsMsg m)
        {
            if (Session.IsHost) return;   // the host applied it when it sent it
            Apply(m);
        }

        void Apply(VitalsMsg m)
        {
            if (!InSession(m.Player)) return;
            int health = Mathf.Clamp(m.Health, 0, VitalsRules.MaxHealth);
            float wakeIn = float.IsNaN(m.WakeIn) || float.IsInfinity(m.WakeIn) || m.WakeIn < 0f ? 0f : m.WakeIn;
            Known k = known.TryGetValue(m.Player, out Known was) ? was : new Known { Health = VitalsRules.MaxHealth };
            int before = k.Health;
            bool wasCold = k.OutCold;
            k.Health = health;
            k.OutCold = m.OutCold;
            k.WakeAt = m.OutCold ? Time.time + wakeIn : 0f;
            k.Wobble = m.Wobble;
            known[m.Player] = k;
            if (before != health) HealthChanged?.Invoke(m.Player, before, health);
            if (wasCold != m.OutCold) OutColdChanged?.Invoke(m.Player, m.OutCold);
        }

        bool InSession(int player)
        {
            foreach (int id in Session.PlayerIds) if (id == player) return true;
            return false;
        }

        // A player who left: its Vitals and what this window knew of it.
        void Forget(int player)
        {
            vitals.Remove(player);
            bool cold = known.TryGetValue(player, out Known k) && k.OutCold;
            known.Remove(player);
            if (cold) OutColdChanged?.Invoke(player, false);
        }

        void ForgetAll()
        {
            vitals.Clear();
            scratch.Clear();
            foreach (var kv in known) if (kv.Value.OutCold) scratch.Add(kv.Key);
            known.Clear();
            for (int i = 0; i < scratch.Count; i++) OutColdChanged?.Invoke(scratch[i], false);
        }

        // ---- host --------------------------------------------------------------------------------

        Vitals Get(int player)
        {
            if (!vitals.TryGetValue(player, out Vitals v))
            {
                v = new Vitals();
                vitals[player] = v;
            }
            return v;
        }

        // True when it took health: hosting, Hurting, Sailing, points above 0, the player in the session and hurtable.
        public bool HostHurt(int player, int points)
        {
            if (!Hosting || !Hurting || points <= 0) return false;
            var sim = SimSync.Instance;
            if (sim == null || !sim.Sailing) return false;
            if (!InSession(player)) return false;
            Vitals v = Get(player);
            if (!v.Hurt(points, OutColdSeconds)) return false;
            HostHurts++;
            if (v.OutCold)
            {
                // Out cold: what it holds is let go where it is.
                if (Props != null) Props.HostDropHeldBy(player);
                HostOutColds++;
            }
            HostSend(player);
            return true;
        }

        // At cast-off: everyone full and awake, every window told.
        public void HostBeginVoyage()
        {
            if (!Hosting) return;
            scratch.Clear();
            foreach (int id in Session.PlayerIds) scratch.Add(id);
            for (int i = 0; i < scratch.Count; i++)
            {
                Get(scratch[i]).Reset();
                HostSend(scratch[i]);
            }
        }

        void FixedUpdate()
        {
            if (!Hosting) return;
            var sim = SimSync.Instance;
            if (sim == null) return;
            bool sailing = sim.Sailing;
            float dt = Time.fixedDeltaTime;
            pending.Clear();
            foreach (var kv in vitals)
            {
                Vitals v = kv.Value;
                if (!sailing)
                {
                    // At the dock, arrived, sunk or reset: no health to lose and nobody lying down.
                    if (v.Health == VitalsRules.MaxHealth && !v.OutCold && v.SafeLeft <= 0f) continue;
                    v.Reset();
                    pending.Add(kv.Key);
                }
                else if (v.Tick(dt)) pending.Add(kv.Key);   // woke by itself
                else if (v.OutCold && Swimming(kv.Key) && v.IntoSea()) pending.Add(kv.Key);   // into the sea: awake at once, with one
            }
            for (int i = 0; i < pending.Count; i++) HostSend(pending[i]);
        }

        bool Swimming(int player) => Players != null && Players.TryGetLastState(player, out _, out _, out bool swimming) && swimming;

        // The host applies its own change at once (the events fire here) and tells the joiners; its own copy is ignored.
        void HostSend(int player)
        {
            Vitals v = Get(player);
            var m = new VitalsMsg
            {
                Player = player, Health = (byte)Mathf.Clamp(v.Health, 0, VitalsRules.MaxHealth), OutCold = v.OutCold,
                WakeIn = v.OutCold ? v.OutColdLeft : 0f, Wobble = 0,
            };
            Apply(m);
            Session.ToAll(m, true);
        }
    }
}
