using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // The arm takes somebody, for a person playing (Pressure.On): once a visit, as a sweep lands, the host picks one of the sailors
    // on deck near it; it wraps the tip round them, waves them about over the deck (ArmView draws the arm by Lift01) and flings them
    // over the side or down the deck. Beaten off, it lets go at once. The host says who and when (ArmSnatchMsg, on its sea clock);
    // each window lifts its own player only, and the others see that player go up by its own pose, as ever.
    [DefaultExecutionOrder(-10)]   // before the player moves
    public sealed class Snatch : MonoBehaviour
    {
        public const float HoldSeconds = 2.4f, EaseSeconds = 0.35f;
        const float NearM = 3.4f, FeetUnderTipM = 1.15f, FlingOut = 6.5f, FlingUp = 3.5f, FlingAlong = 5f;

        public static Snatch Instance { get; private set; }

        internal NetSession Session;
        internal PlayerSync Players;
        internal PlayerController Player;
        internal Carry Carry;
        internal CrewVitals Vitals;
        internal ArmCrew Arms;

        struct Grip { public int Arm, Player; public float At; public bool Over; }
        readonly Dictionary<int, Grip> grips = new Dictionary<int, Grip>();   // by arm, the last it took
        readonly List<int> picked = new List<int>();
        readonly HashSet<int> flung = new HashSet<int>();   // arms whose last sailor has been seen flying

        // This window's own player is up there.
        public bool Mine { get; private set; }
        public int Taken { get; private set; }   // host: how many this session
        int mineArm;

        void Awake() => Instance = this;

        void Start()
        {
            Session.OnClient<ArmSnatchMsg>(m => { if (!Session.IsHost) Hear(m); });
            Session.SessionEnded += _ => { grips.Clear(); flung.Clear(); Taken = 0; };
            Arms.Landed += OnLanded;
            Arms.Left += OnLeft;
        }

        void OnDestroy()
        {
            if (Arms != null) { Arms.Landed -= OnLanded; Arms.Left -= OnLeft; }
            if (Instance == this) Instance = null;
        }

        static float SeaTime => SimSync.Instance != null ? SimSync.Instance.SeaTime : 0f;

        void OnLeft(ArmCrew.Arm a) => grips.Remove(a.Id);

        void OnLanded(ArmCrew.Arm a, ArmEventKind kind)
        {
            if (!Pressure.On || !Session.IsHost || kind != ArmEventKind.Sweep || a.End != ArmEnd.None || (grips.ContainsKey(a.Id) && !Take.On)) return;
            picked.Clear();
            Vector3 rail = ArmRules.RailPoint(a.Place);
            foreach (int id in Session.PlayerIds)
                if (Players.TryGetLastState(id, out Vector3 at, out _, out bool swimming) && !swimming && Dinghy.InFootprint(at) && !Dinghy.Below(at)
                    && !Vitals.IsOutCold(id) && !Held(id) && PunchRules.FlatDistance(rail, at) <= NearM) picked.Add(id);
            // In a take the host is the one filmed: rather one of the others, for it to see.
            if (Take.On && picked.Count > 1) picked.Remove(Session.LocalId);
            if (picked.Count == 0) return;
            var m = new ArmSnatchMsg { Arm = a.Id, Player = picked[Random.Range(0, picked.Count)], At = SeaTime, Over = Random.value < 0.5f };
            Taken++;
            Session.ToAll(m, true);
            Hear(m);
        }

        bool Held(int player)
        {
            foreach (Grip g in grips.Values) if (g.Player == player && SeaTime - g.At < HoldSeconds) return true;
            return false;
        }

        void Hear(ArmSnatchMsg m)
        {
            if (Arms.ById(m.Arm) == null || float.IsNaN(m.At) || float.IsInfinity(m.At)) return;
            flung.Remove(m.Arm);
            grips[m.Arm] = new Grip { Arm = m.Arm, Player = m.Player, At = m.At, Over = m.Over };
            CodeSounds.PlayAt(CodeSounds.ArmSqueal, ArmRules.RailPoint(Arms.ById(m.Arm).Place), 0.7f);
            if (m.Player != Session.LocalId || Player.Swimming || Player.Ashore || Dinghy.Below(Player.transform.position)) return;
            Mine = true;
            mineArm = m.Arm;
            if (Carry != null && Carry.Held != null) Carry.Drop();
            CodeSounds.PlayAt(CodeSounds.Oof, Player.transform.position, 1f);
        }

        // Somebody else is up there now, by this window's clock.
        public bool Up(out int player)
        {
            foreach (Grip g in grips.Values)
            {
                ArmCrew.Arm a = Arms.ById(g.Arm);
                player = g.Player;
                if (a != null && a.End == ArmEnd.None && g.Player != Session.LocalId && SeaTime - g.At < HoldSeconds) return true;
            }
            player = -1;
            return false;
        }

        // How far up it has its sailor, 0 to 1, and for how long it has had them.
        public float Lift01(int arm, out float since)
        {
            since = 0f;
            if (!grips.TryGetValue(arm, out Grip g)) return 0f;
            since = SeaTime - g.At;
            if (since < 0f || since > HoldSeconds + EaseSeconds) return 0f;
            return Mathf.SmoothStep(0f, 1f, Mathf.Min(since / EaseSeconds, (HoldSeconds + EaseSeconds - since) / EaseSeconds));
        }

        // The way it lets go of somebody up there.
        static Vector3 Way(ArmCrew.Arm a, bool over, Vector3 at)
        {
            float side = ArmRules.Starboard(a.Place) ? 1f : -1f, along = at.z > 0f ? -1f : 1f;
            return over ? new Vector3(side * FlingOut, FlingUp, 0f) : new Vector3(-side * 2f, FlingUp, along * FlingAlong);
        }

        void Update()
        {
            // The others, as they are flung: head over heels, in this window.
            foreach (Grip had in grips.Values)
            {
                ArmCrew.Arm by = Arms.ById(had.Arm);
                if (by == null || flung.Contains(had.Arm) || (by.End == ArmEnd.None && SeaTime - had.At < HoldSeconds)) continue;
                flung.Add(had.Arm);
                Transform who = Players.AvatarOf(had.Player);
                if (had.Player != Session.LocalId && who != null && Tumble.Instance != null) Tumble.Instance.ThrowOne(had.Player, Way(by, had.Over, who.position));
            }
            if (!Mine) return;
            ArmCrew.Arm a = Arms.ById(mineArm);
            var sim = SimSync.Instance;
            bool aboard = Session.InSession && !Player.Ashore && sim != null && sim.Sailing;
            if (aboard && a != null && a.End == ArmEnd.None && grips.TryGetValue(mineArm, out Grip g) && SeaTime - g.At < HoldSeconds
                && ArmView.Instance != null && ArmView.Instance.TipOf(mineArm, out Vector3 tip))
            {
                Vector3 want = tip + Vector3.down * FeetUnderTipM, from = Player.transform.position;
                Player.Lifted = Vector3.Lerp(from, want, 1f - Mathf.Exp(-14f * Time.deltaTime));
                return;
            }
            Mine = false;
            Player.Lifted = null;
            if (!aboard) return;
            if (a != null) Player.Knock(Way(a, grips.TryGetValue(mineArm, out Grip last) && last.Over, Player.transform.position));
        }
    }
}
