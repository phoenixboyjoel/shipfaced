using System;
using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // The arm (design 5.5), its logic and its net; nothing here draws or sounds. The host starts a visit (HostStartVisit) and
    // tells every window (ArmStateMsg) with the start on its sea clock (SimSync.SeaTime), which every window keeps in step with
    // the host's, so each works the phase out for itself (ArmTimeline) and never restarts the clock. Each physics step the host
    // applies the landings an arm still aboard (End None) has reached, in order: the slam knocks every player on deck in its
    // strip (and takes VitalsRules.SlamDamage health, CrewVitals.HostHurt, after the knock) and scatters the loose things
    // there, a sweep knocks every player on deck in its reach (and takes SweepDamage) and throws the loose things
    // there (a Nibbler as a punch throws it: Nibbler.HostKnocked), a squeeze hits the arm's hull spot through SimSync.HostHit
    // (a fix soaks it, a jam is knocked out, as for a Nibbler's punch); after the third it is Done. A punch (Fists) takes one
    // point while it can be punched (HostPunch); at none it lets go at once (BeatenOff), so nothing after that lands. Off the boat's Sailing phase, on a hull reset and at session
    // end every arm goes.
    // The plan of visits (host): RunFlow's cast-off draws it (HostDraw: ArmPlan from the pinned seed or a fresh one, logged as
    // "Arm seed n (k visits, voyage v, p players)"). Each physics step under way the host counts real seconds (SailedSeconds)
    // and uses up, in order, every visit whose time has passed, whether or not it starts; it starts one (both places for a Two
    // visit, in the same step) only with Auto on and no arm aboard that has not ended. (plan's ruling) A visit that comes due
    // while an arm is aboard is dropped: on a shortened voyage the gaps shrink but a visit still takes its 31 s. When the boat
    // stops sailing the arms go and the plan stays as it is; the plan is emptied only on a hull reset and at session end.
    // Events, in every window and for each arm in this order: Started; any Flinched and Landed; Ended (once, if it ended);
    // Left (once, whenever it leaves this window's list by any road). The host raises Landed as it applies each landing and
    // Ended when it sets the end. A joiner raises Landed as its own clock passes each landing up to the arm's end, and Ended
    // once the host has said it ended and its own clock has reached that end. An arm leaves the list when its phase is Gone,
    // when it is Removed, when the session ends (Left only), or to make room: a window at its limit (ArmRules.MaxAtOnce arms
    // known) that hears of a new arm drops ONE, first the arm that ended earliest by the host's word, else the one that
    // started earliest among those Leaving or Gone by its own clock, else none and the new arm is ignored. Before any arm
    // leaves (but at session end), the landings this window had not yet raised for it, up to its end, and its Ended are raised;
    // an arm keeps its first end, and once the host has removed it no window raises another landing for it.
    public sealed class ArmCrew : MonoBehaviour
    {
        public sealed class Arm
        {
            public int Id, Place, Points, MaxPoints;
            public float StartedAt, EndedAt;           // sea time; EndedAt only when End != None
            public ArmEnd End;
            public int Landed;                         // how many of ArmTimeline.Events this window has passed for it
            public int Squeezes;                       // host: squeezes landed
            public bool EndRaised;                     // this window has raised Ended for it
            public bool LeftRaised;                    // this window has raised Left for it
        }

        public static ArmCrew Instance { get; private set; }

        internal NetSession Session;
        internal PropSync Props;
        internal PlayerSync Players;
        internal CrewVitals Vitals;   // the slam and the sweep take health (skipped when null)

        // Visits from the plan; false in an -autotest run until a scenario sets it.
        public bool Auto;
        // A pinned seed every voyage uses (-seed n, or a scenario); null draws a fresh one.
        public int? Seed;
        // The seed the last plan used (as logged); null before the first.
        public int? SeedInUse { get; private set; }
        // Host: this voyage's plan (empty before HostDraw).
        public IReadOnlyList<ArmVisit> Plan => plan;
        // Host: the voyage and crew size the plan was drawn for; 0 before the first HostDraw of a session and after a reset.
        public int PlanVoyage { get; private set; }
        public int PlanPlayers { get; private set; }
        // Host: real seconds under way this voyage.
        public float SailedSeconds { get; private set; }
        // Host: arms the plan has started this voyage (two for a Two visit).
        public int VisitsStarted { get; private set; }

        // Every arm this window knows, until it leaves (Left).
        public IReadOnlyList<Arm> All => arms;

        public event Action<Arm> Started, Flinched, Ended;        // every window
        public event Action<Arm> Left;                            // every window, once, when an arm leaves this window's list
        public event Action<Arm, ArmEventKind> Landed;            // every window, as its own clock passes each landing of an arm still aboard

        readonly List<Arm> arms = new List<Arm>();
        readonly List<ArmVisit> plan = new List<ArmVisit>();
        int nextId = 1, nextVisit;

        bool Hosting => Session != null && Session.IsHost && Session.InSession;

        void Awake()
        {
            Instance = this;
            Auto = AutoTest.Arg("-autotest") == null;
            string seed = AutoTest.Arg("-seed");
            if (seed != null && int.TryParse(seed, out int s)) Seed = s;
        }

        void Start()
        {
            Session.OnClient<ArmStateMsg>(OnState);
            Session.SessionEnded += _ => { ClearAll(); ClearPlan(); };
            var sim = SimSync.Instance;
            if (sim != null) sim.HostWasReset += () => { if (Hosting) { HostRemoveAll(); ClearPlan(); } };
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public Arm ById(int id)
        {
            for (int i = 0; i < arms.Count; i++) if (arms[i].Id == id) return arms[i];
            return null;
        }

        static float SeaTime => SimSync.Instance != null ? SimSync.Instance.SeaTime : 0f;

        public float TimeOf(Arm a) => SeaTime - a.StartedAt;

        public ArmPhase PhaseOf(Arm a)
        {
            if (a.End == ArmEnd.Removed) return ArmPhase.Gone;
            return ArmTimeline.PhaseAt(TimeOf(a), a.End != ArmEnd.None ? EndTimeOf(a) : -1f);   // the length the landings use
        }

        public bool Punchable(Arm a) => a != null && a.End == ArmEnd.None && ArmTimeline.Punchable(TimeOf(a));

        // ---- host --------------------------------------------------------------------------------

        // Host: replaces the plan with this voyage's (RunFlow calls it at cast-off; it may be called at the dock or just after),
        // drawn for the voyage clock's scale at this moment, and starts the count of seconds under way again.
        public void HostDraw(int voyage, int players)
        {
            var sim = SimSync.Instance;
            if (!Hosting || sim == null) return;
            int seed = Seed ?? (Guid.NewGuid().GetHashCode() & int.MaxValue);   // unpinned: a fresh one every voyage
            SeedInUse = seed;
            plan.Clear();
            // A person playing meets it on every voyage, where the ramp wants it.
            plan.AddRange(Pressure.On && !RunFlow.FastVoyage ? Ramp.ArmVisits(seed, voyage, players)
                : ArmPlan.Draw(seed, voyage, players, VoyageClock.Seconds / sim.ClockScale));
            PlanVoyage = voyage;
            PlanPlayers = players;
            SailedSeconds = 0f;
            VisitsStarted = 0;
            nextVisit = 0;
            Debug.Log("Arm seed " + seed + " (" + plan.Count + " visits, voyage " + voyage + ", " + players + " players)");
        }

        void ClearPlan()
        {
            plan.Clear();
            PlanVoyage = 0;
            PlanPlayers = 0;
            SailedSeconds = 0f;
            VisitsStarted = 0;
            nextVisit = 0;
        }

        // One physics step under way: the seconds counted, and every visit now due used up in order.
        void HostStepPlan()
        {
            SailedSeconds += Time.fixedDeltaTime;
            while (nextVisit < plan.Count && plan[nextVisit].AtSeconds <= SailedSeconds)
            {
                ArmVisit v = plan[nextVisit++];
                if (!Auto || AnyAboard()) continue;   // (plan's ruling) due while an arm is aboard: dropped
                int points = ArmRules.PointsFor(PlanPlayers);
                if (HostStartVisit(v.Place, points) != null) VisitsStarted++;
                if (v.Two && HostStartVisit(ArmRules.Opposite(v.Place), points) != null) VisitsStarted++;
            }
        }

        // An arm in this window's list that has not ended.
        bool AnyAboard()
        {
            for (int i = 0; i < arms.Count; i++) if (arms[i].End == ArmEnd.None) return true;
            return false;
        }

        // Null unless hosting, sailing, place in 0..3 and free, and fewer than ArmRules.MaxAtOnce arms known (one leaving
        // counts), so the host itself never has to make room. A joiner whose own clock still holds an arm the host has
        // dropped makes room for the new one (Apply). Points below 1 start at 1; above what the message carries, at 255.
        public Arm HostStartVisit(int place, int points)
        {
            var sim = SimSync.Instance;
            if (!Hosting || sim == null || !sim.Sailing) return null;
            if (place < 0 || place >= ArmRules.PlaceCount) return null;   // ArmRules clamps a bad place; this refuses it
            if (arms.Count >= ArmRules.MaxAtOnce) return null;
            for (int i = 0; i < arms.Count; i++) if (arms[i].Place == place) return null;
            int p = Mathf.Clamp(points, 1, byte.MaxValue);
            var m = new ArmStateMsg
            {
                Id = nextId++, Place = (byte)place, StartedAt = sim.SeaTime, Points = (byte)p, MaxPoints = (byte)p,
                End = (byte)ArmEnd.None, EndedAt = 0f,
            };
            HostSend(m);
            return ById(m.Id);
        }

        // One point off; at none it lets go at once (BeatenOff). False if it cannot be punched now, and always once the boat
        // has stopped sailing: the next physics step removes every arm, and a punch let through first could beat it off with a
        // due landing not applied, which a joiner would then raise from the end it is told.
        public bool HostPunch(int armId)
        {
            var sim = SimSync.Instance;
            if (!Hosting || sim == null || !sim.Sailing) return false;
            Arm a = ById(armId);
            if (a == null || a.End != ArmEnd.None || !ArmTimeline.Punchable(TimeOf(a))) return false;
            // What is already due lands first (the sea clock moves in Update, landings in FixedUpdate, so a punch can arrive in
            // the frame a landing came due): then an arm beaten off at t has landed exactly LandingsDue(t), the count a joiner
            // works out from the end it is told.
            int due = ArmTimeline.LandingsDue(TimeOf(a));
            while (sim != null && sim.Sailing && a.End == ArmEnd.None && a.Landed < due) HostLand(a, ArmTimeline.Events[a.Landed++].Kind, sim);
            if (a.End != ArmEnd.None) return false;   // that landing was the third squeeze: it has let go
            int points = a.Points - 1;
            ArmStateMsg m = StateOf(a);
            m.Points = (byte)Mathf.Max(0, points);
            if (points <= 0)
            {
                m.End = (byte)ArmEnd.BeatenOff;
                m.EndedAt = SeaTime;
            }
            HostSend(m);
            return true;
        }

        // Every arm Removed, every window told.
        public void HostRemoveAll()
        {
            if (!Hosting) return;
            for (int i = arms.Count - 1; i >= 0; i--)
            {
                if (i >= arms.Count) continue;
                ArmStateMsg m = StateOf(arms[i]);
                m.End = (byte)ArmEnd.Removed;
                m.EndedAt = SeaTime;
                HostSend(m);
            }
        }

        void FixedUpdate()
        {
            if (!Hosting) return;
            var sim = SimSync.Instance;
            if (sim == null) return;
            if (!sim.Sailing)   // arrived, sunk or at the dock: no squeeze under the pay screen
            {
                if (arms.Count > 0) HostRemoveAll();
                return;
            }
            for (int i = 0; i < arms.Count; i++)
            {
                Arm a = arms[i];
                if (a.End != ArmEnd.None) continue;   // LandingsDue ignores the end: nothing lands after it
                int due = ArmTimeline.LandingsDue(TimeOf(a));
                while (a.End == ArmEnd.None && a.Landed < due) HostLand(a, ArmTimeline.Events[a.Landed++].Kind, sim);
            }
            HostStepPlan();   // after the landings: an arm whose third squeeze landed this step has ended
        }

        void HostLand(Arm a, ArmEventKind kind, SimSync sim)
        {
            switch (kind)
            {
                case ArmEventKind.Slam:
                    HostThrow(a.Place, true);
                    break;
                case ArmEventKind.Sweep:
                    HostThrow(a.Place, false);
                    break;
                case ArmEventKind.Squeeze:
                    sim.HostHit(ArmRules.SiteOf(a.Place));
                    a.Squeezes++;
                    break;
            }
            Landed?.Invoke(a, kind);
            if (kind == ArmEventKind.Squeeze && a.Squeezes >= ArmTimeline.Squeezes && a.End == ArmEnd.None)
            {
                ArmStateMsg m = StateOf(a);
                m.End = (byte)ArmEnd.Done;
                m.EndedAt = a.StartedAt + ArmTimeline.LetGoAt;
                HostSend(m);
            }
        }

        // The slam (its strip and scatter) or a sweep (its reach): one knock for each player the host has on deck there, and a
        // new velocity for each loose thing lying free there.
        void HostThrow(int place, bool slam)
        {
            if (Players != null)
            {
                foreach (int id in Session.PlayerIds)
                {
                    if (!Players.TryGetLastState(id, out Vector3 body, out _, out bool swimming)) continue;
                    if (swimming || !Dinghy.InFootprint(body)) continue;
                    if (slam)
                    {
                        if (!ArmRules.InSlamStrip(place, body)) continue;
                        Players.HostKnock(id, ArmRules.SlamThrow(place, body));
                        if (Vitals != null) Vitals.HostHurt(id, VitalsRules.SlamDamage);   // after the knock: one put out cold is still thrown
                    }
                    else
                    {
                        if (!ArmRules.InSweep(place, body)) continue;
                        Players.HostKnock(id, ArmRules.SweepThrow(place, body));
                        if (Vitals != null) Vitals.HostHurt(id, VitalsRules.SweepDamage);
                    }
                }
            }
            if (Props == null) return;
            var all = Props.All;
            for (int i = 0; i < all.Count; i++)
            {
                NetProp p = all[i];
                if (p == null || p.Mode != PropMode.Free || p.Holder != -1 || p.Body == null) continue;
                Nibbler n = NibblerCrew.IsNibblerId(p.Id) && NibblerCrew.Instance != null ? NibblerCrew.Instance.ById(p.Id) : null;
                if (n == null && p.Body.isKinematic) continue;
                Vector3 at = p.Body.position;
                bool caught = slam ? ArmRules.InSlamScatter(place, at) : ArmRules.InSweep(place, at);
                if (!caught) continue;
                Vector3 v = slam ? ArmRules.SlamScatter(place, at) : ArmRules.SweepThrow(place, at);
                // A Nibbler is thrown the way a punch throws it (dazed, a wind-up lost); its legs would cancel a bare velocity.
                if (n != null) n.HostKnocked(v); else p.Body.linearVelocity = v;
            }
        }

        static ArmStateMsg StateOf(Arm a) => new ArmStateMsg
        {
            Id = a.Id, Place = (byte)a.Place, StartedAt = a.StartedAt, Points = (byte)Mathf.Clamp(a.Points, 0, byte.MaxValue),
            MaxPoints = (byte)Mathf.Clamp(a.MaxPoints, 0, byte.MaxValue), End = (byte)a.End, EndedAt = a.EndedAt,
        };

        // The host applies its own change at once (the events fire here) and tells the joiners; its own copy of the broadcast is
        // ignored.
        void HostSend(ArmStateMsg m)
        {
            Apply(m);
            Session.ToAll(m, true);
        }

        // ---- every window ------------------------------------------------------------------------

        void OnState(ArmStateMsg m)
        {
            if (Session.IsHost) return;
            if (m.Place >= ArmRules.PlaceCount || m.End > (byte)ArmEnd.Removed || !Finite(m.StartedAt) || !Finite(m.EndedAt)) return;
            Apply(m);
        }

        void Apply(ArmStateMsg m)
        {
            Arm a = ById(m.Id);
            var end = (ArmEnd)m.End;
            if (a == null)
            {
                if (end != ArmEnd.None) return;
                if (arms.Count >= ArmRules.MaxAtOnce)
                {
                    int drop = RoomFor();
                    if (drop < 0) return;   // nothing has ended: the new arm is ignored
                    Leave(arms[drop]);
                }
                a = new Arm { Id = m.Id, Place = m.Place, StartedAt = m.StartedAt, Points = m.Points, MaxPoints = m.MaxPoints, End = ArmEnd.None };
                arms.Add(a);
                Started?.Invoke(a);
                return;
            }
            bool flinched = m.Points < a.Points;
            bool ended = a.End == ArmEnd.None && end != ArmEnd.None;
            a.StartedAt = m.StartedAt;
            a.Points = m.Points;
            a.MaxPoints = m.MaxPoints;
            if (ended)   // an arm keeps its first end: a later end message can only make it leave
            {
                a.End = end;
                a.EndedAt = m.EndedAt;
            }
            if (flinched) Flinched?.Invoke(a);
            if (ended) TryRaiseEnd(a, Session.IsHost);   // a joiner waits for its own clock to reach the end (Update)
            if (end == ArmEnd.Removed) Leave(a);
        }

        // The arm to drop to make room, or -1: the one that ended earliest by the host's word, else the one that started
        // earliest among those Leaving or Gone by this window's own clock.
        int RoomFor()
        {
            int pick = -1;
            for (int i = 0; i < arms.Count; i++)
                if (arms[i].End != ArmEnd.None && (pick < 0 || arms[i].EndedAt < arms[pick].EndedAt)) pick = i;
            if (pick >= 0) return pick;
            for (int i = 0; i < arms.Count; i++)
            {
                ArmPhase p = PhaseOf(arms[i]);
                if ((p == ArmPhase.Leaving || p == ArmPhase.Gone) && (pick < 0 || arms[i].StartedAt < arms[pick].StartedAt)) pick = i;
            }
            return pick;
        }

        // When it ends, in seconds since its warning. Run its course (Done) or not yet ended: exactly LetGoAt, never worked out
        // by subtraction ((s + 29.2) - s can fall a float step short of the third squeeze's 29.2). Beaten off or removed: the
        // host's word.
        static float EndTimeOf(Arm a) => a.End == ArmEnd.BeatenOff || a.End == ArmEnd.Removed ? a.EndedAt - a.StartedAt : ArmTimeline.LetGoAt;

        // Whether a window may still raise landings for it: none once the host has removed it (the host lands nothing more
        // for it, and did not catch up before removing it).
        static bool LandsMore(Arm a) => a.End != ArmEnd.Removed;

        // A joiner: Landed for each landing its clock has passed up to `upTo` (seconds since the warning) not yet raised.
        void RaiseLandings(Arm a, float upTo)
        {
            int due = ArmTimeline.LandingsDue(upTo);
            while (a.Landed < due)
            {
                ArmEventKind kind = ArmTimeline.Events[a.Landed++].Kind;   // not inside ?.Invoke: with no listener it is never evaluated
                Landed?.Invoke(a, kind);
            }
        }

        // Ended, once: when the host has said it ended and (in a joiner) its own clock has reached that end; with `force`, now
        // (before it leaves). A joiner first raises the landings it had not raised, up to the end (Done and BeatenOff only).
        void TryRaiseEnd(Arm a, bool force)
        {
            if (a.EndRaised) return;
            float endT = EndTimeOf(a);
            if (!force && (a.End == ArmEnd.None || TimeOf(a) < endT)) return;
            if (!Session.IsHost && LandsMore(a)) RaiseLandings(a, endT);
            a.EndRaised = true;
            Ended?.Invoke(a);
        }

        // The arm leaves this window's list: every arm that leaves has ended (by the host's word or its own clock), so its
        // outstanding landings and Ended come first, then Left. It is looked up after those listeners have run; one no longer in
        // the list is not removed again, and Left is raised once per arm.
        void Leave(Arm a)
        {
            TryRaiseEnd(a, true);
            int i = arms.IndexOf(a);
            if (i >= 0) arms.RemoveAt(i);
            if (a.LeftRaised) return;
            a.LeftRaised = true;
            Left?.Invoke(a);
        }

        // The session ended: every arm leaves (Left only).
        void ClearAll()
        {
            for (int i = arms.Count - 1; i >= 0; i--)
            {
                if (i >= arms.Count) continue;
                Arm a = arms[i];
                arms.RemoveAt(i);
                if (a.LeftRaised) continue;
                a.LeftRaised = true;
                Left?.Invoke(a);
            }
        }

        void Update()
        {
            bool host = Session != null && Session.IsHost;
            for (int i = arms.Count - 1; i >= 0; i--)
            {
                if (i >= arms.Count) continue;
                Arm a = arms[i];
                // A joiner raises the landings its own clock passes, up to the arm's end, then Ended once its clock is there.
                // The host raised each as it applied it.
                if (!host)
                {
                    if (LandsMore(a)) RaiseLandings(a, Mathf.Min(TimeOf(a), EndTimeOf(a)));
                    TryRaiseEnd(a, false);
                }
                if (i < arms.Count && arms[i] == a && PhaseOf(a) == ArmPhase.Gone) Leave(a);
            }
        }

        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    }
}
