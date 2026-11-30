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
    // strip and scatters the loose things there, a sweep knocks every player on deck in its reach and throws the loose things
    // there (a Nibbler as a punch throws it: Nibbler.HostKnocked), a squeeze hits the arm's hull spot through SimSync.HostHit
    // (a fix soaks it, a jam is knocked out, as for a Nibbler's punch); after the third it is Done. A punch (Fists) takes one point while it can be punched (HostPunch); at none
    // it lets go at once (BeatenOff), so nothing after that lands. Off the boat's Sailing phase, on a hull reset and at session
    // end every arm goes. Every window raises Landed as its own clock passes each landing of an arm still aboard (the host's when
    // it applies it), and drops an arm whose phase is Gone. Auto (the plan of visits) is Task 7's; nothing reads it yet.
    public sealed class ArmCrew : MonoBehaviour
    {
        public sealed class Arm
        {
            public int Id, Place, Points, MaxPoints;
            public float StartedAt, EndedAt;           // sea time; EndedAt only when End != None
            public ArmEnd End;
            public int Landed;                         // how many of ArmTimeline.Events this window has passed for it
            public int Squeezes;                       // host: squeezes landed
        }

        public static ArmCrew Instance { get; private set; }

        internal NetSession Session;
        internal PropSync Props;
        internal PlayerSync Players;

        // Visits from the plan (Task 7); false in an -autotest run until a scenario sets it.
        public bool Auto;

        // Every arm this window knows, until its phase is Gone.
        public IReadOnlyList<Arm> All => arms;

        public event Action<Arm> Started, Flinched, Ended;        // every window
        public event Action<Arm, ArmEventKind> Landed;            // every window, as its own clock passes each landing of an arm still aboard

        readonly List<Arm> arms = new List<Arm>();
        int nextId = 1;

        bool Hosting => Session != null && Session.IsHost && Session.InSession;

        void Awake()
        {
            Instance = this;
            Auto = AutoTest.Arg("-autotest") == null;
        }

        void Start()
        {
            Session.OnClient<ArmStateMsg>(OnState);
            Session.SessionEnded += _ => arms.Clear();
            var sim = SimSync.Instance;
            if (sim != null) sim.HostWasReset += () => { if (Hosting) HostRemoveAll(); };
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
            return ArmTimeline.PhaseAt(TimeOf(a), a.End != ArmEnd.None ? a.EndedAt - a.StartedAt : -1f);
        }

        public bool Punchable(Arm a) => a != null && a.End == ArmEnd.None && ArmTimeline.Punchable(TimeOf(a));

        // ---- host --------------------------------------------------------------------------------

        // Null unless hosting, sailing, place in 0..3 and free, and fewer than ArmRules.MaxAtOnce arms known (one leaving
        // counts, as it does in every window). Points below 1 start at 1; above what the message carries, at 255.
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

        // One point off; at none it lets go at once (BeatenOff). False if it cannot be punched now.
        public bool HostPunch(int armId)
        {
            Arm a = ById(armId);
            if (!Hosting || a == null || a.End != ArmEnd.None || !ArmTimeline.Punchable(TimeOf(a))) return false;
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
            if (!Hosting || arms.Count == 0) return;
            var sim = SimSync.Instance;
            if (sim == null) return;
            if (!sim.Sailing) { HostRemoveAll(); return; }   // arrived, sunk or at the dock: no squeeze under the pay screen
            for (int i = 0; i < arms.Count; i++)
            {
                Arm a = arms[i];
                if (a.End != ArmEnd.None) continue;   // LandingsDue ignores the end: nothing lands after it
                int due = ArmTimeline.LandingsDue(TimeOf(a));
                while (a.End == ArmEnd.None && a.Landed < due) HostLand(a, ArmTimeline.Events[a.Landed++].Kind, sim);
            }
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
                        // stage 2: the slam takes 2 health here.
                    }
                    else
                    {
                        if (!ArmRules.InSweep(place, body)) continue;
                        Players.HostKnock(id, ArmRules.SweepThrow(place, body));
                        // stage 2: the sweep takes 1 health here.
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
                // Room for it first: an arm that has ended (or is leaving by this window's own clock, which may lag the
                // host's) is dropped, so a window never refuses an arm the host started after its own copy of one had gone.
                for (int i = arms.Count - 1; i >= 0; i--)
                    if (arms[i].End != ArmEnd.None || PhaseOf(arms[i]) == ArmPhase.Leaving || PhaseOf(arms[i]) == ArmPhase.Gone) arms.RemoveAt(i);
                if (arms.Count >= ArmRules.MaxAtOnce) return;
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
            if (end != ArmEnd.None)   // an arm that has let go never comes back
            {
                a.End = end;
                a.EndedAt = m.EndedAt;
            }
            if (flinched) Flinched?.Invoke(a);
            if (ended) Ended?.Invoke(a);
            if (a.End == ArmEnd.Removed) arms.Remove(a);
        }

        void Update()
        {
            bool host = Session != null && Session.IsHost;
            for (int i = arms.Count - 1; i >= 0; i--)
            {
                if (i >= arms.Count) continue;
                Arm a = arms[i];
                // A joiner raises the landings its own clock passes; one Done still raises the rest up to its last squeeze. The
                // host raised each as it applied it.
                if (!host && (a.End == ArmEnd.None || a.End == ArmEnd.Done))
                {
                    int due = ArmTimeline.LandingsDue(TimeOf(a));
                    while (a.Landed < due)
                    {
                        ArmEventKind kind = ArmTimeline.Events[a.Landed++].Kind;   // not inside ?.Invoke: with no listener it is never evaluated
                        Landed?.Invoke(a, kind);
                    }
                }
                if (i < arms.Count && arms[i] == a && PhaseOf(a) == ArmPhase.Gone) arms.RemoveAt(i);
            }
        }

        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    }
}
