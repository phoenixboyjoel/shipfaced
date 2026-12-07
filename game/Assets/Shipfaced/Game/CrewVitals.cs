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
    // Bringing round (threats design 5.6): a window holding E on an out-cold player sends RequestRevive (ReviveHoldMsg, Carry's
    // hold). The host counts a hold from a sender it knows, on deck, not swimming, not out cold, on a target out cold, the two
    // within UseRules.HostReachM by its last word of each; a let-go, another target, a refused request or no request for
    // VitalsRules.ReviveHoldTimeoutSeconds ends it, and one unbroken for VitalsRules.ReviveHoldSeconds brings the target round
    // (Vitals.Revive, sent, HostRevives). Every window keeps Sleepers, the players it has as out cold, for Carry's aim.
    // The barrels (threats design 5.7): a window pressing E on a cargo barrel sends RequestSwig (SwigRequestMsg). The host allows
    // it only under way, from a sender it knows, on deck, not swimming, not out cold, with empty hands, for a cargo prop lying free
    // and held by nobody within UseRules.HostReachM of the sender, WobbleRules.HostSwigGapSeconds after that sender's last allowed
    // swig; anything else is refused (HostSwigsRefused) and nothing is sent. An allowed swig at a barrel with swigs left takes one,
    // heals WobbleRules.SwigHeal, raises the sender's wobble one level (HostSwigs, VitalsMsg); at an empty barrel it gives nothing.
    // Either way every window hears SwiggedMsg (SwigsLeft, Swigged). (plan's ruling) A barrel in someone's hands cannot be drunk from.
    // The host keeps each player's wobble level beside its Vitals: ticked each physics step under way with WobbleDecaySeconds, sent
    // in VitalsMsg when it changes, cleared by HostBeginVoyage and by the not-sailing reset (plan's ruling: the design says only
    // that it is 0 at every cast-off), untouched by going out cold, waking or being brought round. HostBeginVoyage (and so a hull
    // reset) fills all three barrels and sends BarrelsMsg. Every window keeps what it was last told (WobbleOf, SwigsLeft) and raises
    // WobbleChanged when a player's level changes (and, to 0, when a player is forgotten), for VitalsView to sway that sailor.
    public sealed class CrewVitals : MonoBehaviour
    {
        public static CrewVitals Instance { get; private set; }
        public static bool Hurting;                                        // false in an -autotest run until a scenario sets it: HostHurt does nothing
        public static float OutColdSeconds = VitalsRules.OutColdSeconds;   // a scenario may shorten it for a step, as NibblerCrew.StruggleSeconds
        public static float WobbleDecaySeconds = WobbleRules.DecaySeconds;   // a scenario may shorten it for a step

        internal NetSession Session;
        internal PlayerSync Players;
        internal PropSync Props;

        public event Action<int, int, int> HealthChanged;   // every window: (player, before, after)
        public event Action<int, bool> OutColdChanged;      // every window: (player, out cold now)
        public event Action<int, int, bool> Swigged;        // every window: (player, barrel, gave)
        public event Action<int, int, int> WobbleChanged;   // every window: (player, before, after); to 0 when a player is forgotten

        public int HostHurts { get; private set; }          // host: hurts that took health
        // Host: called with a hurt about to land on a player who is awake; returns the points that still land.
        internal System.Func<int, int, int> Soften;
        public int HostOutColds { get; private set; }       // host: times a player went out cold
        public int HostRevives { get; private set; }        // host: players brought round
        public int HostSwigs { get; private set; }          // host: swigs that gave something
        public int HostSwigsRefused { get; private set; }   // host: swig requests refused

        // Every window: the players it has as out cold (the local one too), kept wherever OutColdChanged is raised. A list so that
        // Carry.AimedUse, which runs every frame, can walk it by index without allocating.
        public IReadOnlyList<int> Sleepers => sleepers;

        struct Known { public int Health; public bool OutCold; public float WakeAt; public byte Wobble; }
        struct ReviveHold { public int Target; public float Since, Last; }

        readonly Dictionary<int, Vitals> vitals = new Dictionary<int, Vitals>();   // host
        readonly Dictionary<int, Known> known = new Dictionary<int, Known>();      // every window: what it was last told
        readonly Dictionary<int, ReviveHold> revives = new Dictionary<int, ReviveHold>();   // host: by sender
        readonly Dictionary<int, Wobble> wobbles = new Dictionary<int, Wobble>();           // host: each player's wobble level
        readonly Dictionary<int, float> lastSwig = new Dictionary<int, float>();            // host: each sender's last allowed swig
        readonly byte[] barrels = NewBarrels();   // every window: the swigs in each barrel, by prop id (the host's own is the truth)
        readonly List<int> sleepers = new List<int>();
        readonly List<int> pending = new List<int>();
        readonly List<int> scratch = new List<int>();
        readonly List<KeyValuePair<int, int>> wobbling = new List<KeyValuePair<int, int>>();   // ForgetAll: (player, level) to clear

        bool Hosting => Session != null && Session.IsHost && Session.InSession;

        void Awake()
        {
            Instance = this;
            Hurting = AutoTest.Arg("-autotest") == null;
        }

        void Start()
        {
            Session.OnClient<VitalsMsg>(OnVitals);
            Session.OnHost<ReviveHoldMsg>(HostOnRevive);
            Session.OnHost<SwigRequestMsg>(HostOnSwig);
            Session.OnClient<SwiggedMsg>(OnSwigged);
            Session.OnClient<BarrelsMsg>(OnBarrels);
            Session.OnHost<MugRequestMsg>(HostOnMug);
            Session.OnClient<MugStateMsg>(OnMugState);
            Session.SessionEnded += _ => { fills.Clear(); for (int k = 0; k < Keg.Mugs; k++) { Mug m = MugOf(Keg.MugFirstId + k); if (m != null) m.Full = false; } };
            Session.PlayerLeft += Forget;
            Session.SessionEnded += _ => ForgetAll();
            var sim = SimSync.Instance;
            if (sim != null) sim.HostWasReset += () => { revives.Clear(); if (Hosting) HostBeginVoyage(); };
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

        // What this window was last told; 0 for a player it has not heard of.
        public int WobbleOf(int player) => known.TryGetValue(player, out Known k) ? k.Wobble : 0;

        // What this window was last told; SwigsPerBarrel before any word (0 for a prop that is not a barrel).
        public int SwigsLeft(int barrelProp) => DinghyBuilder.IsCargo(barrelProp) ? barrels[barrelProp] : 0;

        // E pressed on a cargo barrel (Carry): reliably, once; the host decides.
        public void RequestSwig(int barrelProp)
        {
            if (Session == null || !Session.InSession) return;
            Session.ToHost(new SwigRequestMsg { Prop = barrelProp }, true);
        }

        static byte[] NewBarrels()
        {
            var b = new byte[WobbleRules.Barrels];
            for (int i = 0; i < b.Length; i++) b[i] = WobbleRules.SwigsPerBarrel;
            return b;
        }

        void OnSwigged(SwiggedMsg m)
        {
            if (Session.IsHost) return;   // the host applied it when it sent it
            ApplySwigged(m);
        }

        void ApplySwigged(SwiggedMsg m)
        {
            if (!DinghyBuilder.IsCargo(m.Prop)) return;
            barrels[m.Prop] = (byte)Mathf.Min(m.Left, WobbleRules.SwigsPerBarrel);
            Swigged?.Invoke(m.Player, m.Prop, m.Gave);
        }

        // A window ignores one whose array is not WobbleRules.Barrels long and clamps each entry to 0..SwigsPerBarrel.
        void OnBarrels(BarrelsMsg m)
        {
            if (Session.IsHost) return;   // the host filled its own when it sent it
            if (m.Left == null || m.Left.Length != WobbleRules.Barrels) return;
            for (int i = 0; i < barrels.Length; i++) barrels[i] = (byte)Mathf.Min(m.Left[i], WobbleRules.SwigsPerBarrel);
        }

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
            int before = k.Health, wobbleBefore = k.Wobble;
            bool wasCold = k.OutCold;
            k.Health = health;
            k.OutCold = m.OutCold;
            k.WakeAt = m.OutCold ? Time.time + wakeIn : 0f;
            k.Wobble = (byte)Mathf.Min(m.Wobble, WobbleRules.MaxLevel);
            known[m.Player] = k;
            if (before != health) HealthChanged?.Invoke(m.Player, before, health);
            if (wasCold != m.OutCold) RaiseOutCold(m.Player, m.OutCold);
            if (wobbleBefore != k.Wobble) WobbleChanged?.Invoke(m.Player, wobbleBefore, k.Wobble);
        }

        // Sleepers first, then the event, so a handler reads a list that agrees with it.
        void RaiseOutCold(int player, bool cold)
        {
            if (cold) { if (!sleepers.Contains(player)) sleepers.Add(player); }
            else sleepers.Remove(player);
            OutColdChanged?.Invoke(player, cold);
        }

        // Use held on an out-cold player (Carry's hold): at 10 Hz unreliably while held, once reliably when let go.
        public void RequestRevive(int target, bool holding)
        {
            if (Session == null || !Session.InSession) return;
            Session.ToHost(new ReviveHoldMsg { Target = target, Holding = holding }, !holding);
        }

        bool InSession(int player)
        {
            foreach (int id in Session.PlayerIds) if (id == player) return true;
            return false;
        }

        // A player who left: its Vitals, its wobble and last swig, its holds and holds on it, and what this window knew of it.
        void Forget(int player)
        {
            vitals.Remove(player);
            wobbles.Remove(player);
            lastSwig.Remove(player);
            revives.Remove(player);
            scratch.Clear();
            foreach (var kv in revives) if (kv.Value.Target == player) scratch.Add(kv.Key);
            for (int i = 0; i < scratch.Count; i++) revives.Remove(scratch[i]);
            bool had = known.TryGetValue(player, out Known k);
            known.Remove(player);
            if (had && k.OutCold) RaiseOutCold(player, false);
            if (had && k.Wobble > 0) WobbleChanged?.Invoke(player, k.Wobble, 0);
        }

        void ForgetAll()
        {
            vitals.Clear();
            wobbles.Clear();
            lastSwig.Clear();
            for (int i = 0; i < barrels.Length; i++) barrels[i] = WobbleRules.SwigsPerBarrel;
            revives.Clear();
            scratch.Clear();
            foreach (var kv in known) if (kv.Value.OutCold) scratch.Add(kv.Key);
            wobbling.Clear();
            foreach (var kv in known) if (kv.Value.Wobble > 0) wobbling.Add(new KeyValuePair<int, int>(kv.Key, kv.Value.Wobble));
            known.Clear();
            for (int i = 0; i < scratch.Count; i++) RaiseOutCold(scratch[i], false);
            sleepers.Clear();
            for (int i = 0; i < wobbling.Count; i++) WobbleChanged?.Invoke(wobbling[i].Key, wobbling[i].Value, 0);
            wobbling.Clear();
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
            // The shop's hearty meal takes one point of a hurt that would land (Shop sets Soften).
            if (Soften != null && !v.OutCold) points = Soften(player, points);
            if (points <= 0) return false;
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

        Wobble GetWobble(int player)
        {
            if (!wobbles.TryGetValue(player, out Wobble w))
            {
                w = new Wobble();
                wobbles[player] = w;
            }
            return w;
        }

        // ---- the keg and the mugs (Keg) ------------------------------------------------------------

        readonly Dictionary<int, Mug> mugs = new Dictionary<int, Mug>();
        struct Fill { public int Player; public float DoneAt; }
        readonly Dictionary<int, Fill> fills = new Dictionary<int, Fill>();   // host: mug prop id -> who is filling it, until when
        readonly List<int> fillsDone = new List<int>();

        // Every window: the mug with this prop id, or null.
        public Mug MugOf(int prop)
        {
            if (!Keg.IsMugId(prop)) return null;
            if (mugs.TryGetValue(prop, out Mug m) && m != null) return m;
            NetProp p = Props != null ? Props.ById(prop) : null;
            m = p != null ? p.GetComponent<Mug>() : null;
            mugs[prop] = m;
            return m;
        }

        // With this mug in hand: fill it at the keg, or drink it. The host decides.
        public void RequestMug(int prop, bool fill)
        {
            if (Session == null || !Session.InSession || !Keg.On) return;
            Session.ToHost(new MugRequestMsg { Prop = prop, Fill = fill }, true);
        }

        // The sender awake, on deck, not swimming, with this mug in its hands.
        bool HoldsMug(int sender, int prop, out Mug mug, out Vector3 from)
        {
            mug = null;
            from = default;
            if (!Keg.On || Players == null || Props == null || !InSession(sender)) return false;
            if (vitals.TryGetValue(sender, out Vitals v) && v.OutCold) return false;
            if (!Players.TryGetLastState(sender, out from, out _, out bool swimming) || swimming || !Dinghy.InFootprint(from)) return false;
            NetProp held = Props.HeldBy(sender);
            if (held == null || held.Id != prop) return false;
            mug = MugOf(prop);
            return mug != null;
        }

        // The keg lying free, held by nobody, within the host's reach of this point.
        bool KegInReach(Vector3 from)
        {
            NetProp keg = Props.ById(Keg.KegProp);
            return keg != null && keg.Mode == PropMode.Free && keg.Holder == -1 && Vector3.Distance(from, keg.Body.position) <= UseRules.HostReachM;
        }

        void HostOnMug(int sender, MugRequestMsg m)
        {
            if (!Hosting || !HoldsMug(sender, m.Prop, out Mug mug, out Vector3 from)) return;
            if (m.Fill)
            {
                // A fill takes Keg.FillSeconds by the keg (Update finishes it, or drops it if the holder left).
                if (mug.Full || fills.ContainsKey(m.Prop) || !KegInReach(from)) return;
                fills[m.Prop] = new Fill { Player = sender, DoneAt = Time.time + Keg.FillSeconds };
                return;
            }
            if (!mug.Full) return;
            Get(sender).Heal(Keg.MugHeal);
            GetWobble(sender).Swig();
            HostSwigs++;
            HostSend(sender);
            HostSendMug(m.Prop, false, sender);
        }

        void Update()
        {
            if (!Hosting || fills.Count == 0) return;
            fillsDone.Clear();
            foreach (var kv in fills) if (Time.time >= kv.Value.DoneAt) fillsDone.Add(kv.Key);
            for (int i = 0; i < fillsDone.Count; i++)
            {
                int prop = fillsDone[i];
                Fill f = fills[prop];
                fills.Remove(prop);
                if (HoldsMug(f.Player, prop, out Mug mug, out Vector3 from) && !mug.Full && KegInReach(from)) HostSendMug(prop, true, -1);
            }
        }

        // The host applies its own at once and tells the joiners; its own copy is ignored.
        void HostSendMug(int prop, bool full, int drinker)
        {
            var m = new MugStateMsg { Prop = prop, Full = full, Drinker = drinker };
            ApplyMug(m);
            Session.ToAll(m, true);
        }

        void OnMugState(MugStateMsg m)
        {
            if (Hosting) return;
            ApplyMug(m);
        }

        void ApplyMug(MugStateMsg m)
        {
            Mug mug = MugOf(m.Prop);
            if (mug == null) return;
            mug.Full = m.Full;
            mug.FillingUntil = 0f;
            if (m.Drinker >= 0) Swigged?.Invoke(m.Drinker, m.Prop, true);
        }

        // At cast-off: everyone full, awake and without a wobble, every barrel full, every window told.
        public void HostBeginVoyage()
        {
            if (!Hosting) return;
            fills.Clear();
            if (Keg.On) for (int k = 0; k < Keg.Mugs; k++) HostSendMug(Keg.MugFirstId + k, false, -1);
            foreach (var kv in wobbles) kv.Value.Clear();
            for (int i = 0; i < barrels.Length; i++) barrels[i] = WobbleRules.SwigsPerBarrel;
            Session.ToAll(new BarrelsMsg { Left = (byte[])barrels.Clone() }, true);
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
            foreach (var kv in wobbles)
            {
                Wobble w = kv.Value;
                bool changed;
                if (!sailing)
                {
                    // Off the voyage there is no wobble.
                    changed = w.Level > 0;
                    w.Clear();
                }
                else changed = w.Tick(dt, WobbleDecaySeconds);
                if (changed && !pending.Contains(kv.Key)) pending.Add(kv.Key);
            }
            for (int i = 0; i < pending.Count; i++) HostSend(pending[i]);
            StepRevives();
        }

        // A hold on an out-cold player, by its sender (the session's sender id, never a field of the message).
        void HostOnRevive(int sender, ReviveHoldMsg m)
        {
            if (!Hosting) return;
            bool held = revives.TryGetValue(sender, out ReviveHold h);
            if (!m.Holding)
            {
                if (held && h.Target == m.Target) revives.Remove(sender);
                return;
            }
            if (!CanRevive(sender, m.Target))
            {
                revives.Remove(sender);
                return;
            }
            if (held && h.Target == m.Target) h.Last = Time.time;
            else h = new ReviveHold { Target = m.Target, Since = Time.time, Last = Time.time };
            revives[sender] = h;
        }

        // The sender known, on deck, not swimming, not out cold; the target another player, out cold; the two within HostReachM by
        // the host's last word of each.
        bool CanRevive(int sender, int target)
        {
            if (sender == target || Players == null || !InSession(sender) || !InSession(target)) return false;
            if (vitals.TryGetValue(sender, out Vitals sv) && sv.OutCold) return false;
            if (!vitals.TryGetValue(target, out Vitals tv) || !tv.OutCold) return false;
            if (!Players.TryGetLastState(sender, out Vector3 from, out _, out bool swimming) || swimming || !Dinghy.InFootprint(from)) return false;
            if (!Players.TryGetLastState(target, out Vector3 to, out _, out _)) return false;
            return Vector3.Distance(from, to) <= UseRules.HostReachM;   // false for a NaN as well
        }

        // Holds let go by silence, on a target already awake, or done: a hold unbroken for ReviveHoldSeconds brings its target round.
        void StepRevives()
        {
            if (revives.Count == 0) return;
            float now = Time.time;
            scratch.Clear();
            pending.Clear();
            foreach (var kv in revives)
            {
                ReviveHold h = kv.Value;
                if (now - h.Last > VitalsRules.ReviveHoldTimeoutSeconds || !vitals.TryGetValue(h.Target, out Vitals v) || !v.OutCold)
                {
                    scratch.Add(kv.Key);
                    continue;
                }
                if (now - h.Since < VitalsRules.ReviveHoldSeconds) continue;
                scratch.Add(kv.Key);
                if (v.Revive()) pending.Add(h.Target);
            }
            for (int i = 0; i < scratch.Count; i++) revives.Remove(scratch[i]);
            for (int i = 0; i < pending.Count; i++)
            {
                HostRevives++;
                HostSend(pending[i]);
            }
        }

        // A swig, by its sender (the session's sender id, never a field of the message).
        void HostOnSwig(int sender, SwigRequestMsg m)
        {
            if (!Hosting) return;
            if (Keg.On) return;   // the keg gives only into a mug
            if (!CanSwig(sender, m.Prop))
            {
                HostSwigsRefused++;
                return;
            }
            lastSwig[sender] = Time.time;
            int b = m.Prop;   // a cargo prop id: CanSwig checked it
            if (barrels[b] == 0)
            {
                HostSendSwigged(sender, b, false);
                return;
            }
            barrels[b]--;
            Get(sender).Heal(WobbleRules.SwigHeal);
            GetWobble(sender).Swig();
            HostSwigs++;
            HostSend(sender);
            HostSendSwigged(sender, b, true);
        }

        // Under way; the sender known, on deck, not swimming, not out cold, holding nothing; the prop cargo, lying free, held by
        // nobody, within HostReachM of the sender by the host's last word of it; HostSwigGapSeconds since its last allowed swig.
        bool CanSwig(int sender, int prop)
        {
            var sim = SimSync.Instance;
            if (sim == null || !sim.Sailing) return false;
            if (Players == null || Props == null || !InSession(sender)) return false;
            if (vitals.TryGetValue(sender, out Vitals v) && v.OutCold) return false;
            if (!Players.TryGetLastState(sender, out Vector3 from, out _, out bool swimming) || swimming || !Dinghy.InFootprint(from)) return false;
            if (Props.HeldBy(sender) != null) return false;
            if (!DinghyBuilder.IsCargo(prop)) return false;
            NetProp barrel = Props.ById(prop);
            if (barrel == null || barrel.Mode != PropMode.Free || barrel.Holder != -1) return false;
            if (!(Vector3.Distance(from, barrel.Body.position) <= UseRules.HostReachM)) return false;   // false for a NaN as well
            return !lastSwig.TryGetValue(sender, out float at) || Time.time - at >= WobbleRules.HostSwigGapSeconds;
        }

        // The host applies its own at once (Swigged fires here) and tells the joiners; its own copy is ignored.
        void HostSendSwigged(int player, int barrel, bool gave)
        {
            var m = new SwiggedMsg { Player = player, Prop = barrel, Left = barrels[barrel], Gave = gave };
            ApplySwigged(m);
            Session.ToAll(m, true);
        }

        bool Swimming(int player) => Players != null && Players.TryGetLastState(player, out _, out _, out bool swimming) && swimming;

        // The host applies its own change at once (the events fire here) and tells the joiners; its own copy is ignored.
        void HostSend(int player)
        {
            Vitals v = Get(player);
            var m = new VitalsMsg
            {
                Player = player, Health = (byte)Mathf.Clamp(v.Health, 0, VitalsRules.MaxHealth), OutCold = v.OutCold,
                WakeIn = v.OutCold ? v.OutColdLeft : 0f, Wobble = (byte)(wobbles.TryGetValue(player, out Wobble w) ? w.Level : 0),
            };
            Apply(m);
            Session.ToAll(m, true);
        }
    }
}
