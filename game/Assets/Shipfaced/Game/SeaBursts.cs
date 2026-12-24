using System;
using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // The seas that slam the hull and burst it open (Ramp.Bursts), on the Net object: the trouble no crew can throw overboard.
    // The host keeps the plan by how far along the voyage is, picks the spots (Ramp.BurstSite) and tells every window
    // Ramp.BurstTellSeconds ahead (BurstMsg); then it hits them (SimSync.HostHit, as a punch does, until each leaks). Every
    // window hears the sea draw up, sees the wave rise over that side (and the spots below drip) and BRACE!, then the slam: a boom, a shake, water over the side at each spot, and
    // whoever is on deck stumbles. Only for a person playing (Pressure.On), never with -fast. A crew that is losing is let off
    // (Ramp.BurstMercyAt). Now and then it is a rock instead (Burst.Rock): it comes up ahead, scrapes down that side and throws
    // everybody on deck off their feet. How both look is in SeaBursts.View.cs.
    public sealed partial class SeaBursts : MonoBehaviour
    {
        const float SlamVolume = 1f, SwellVolume = 0.8f, SlamShake = 0.7f, SlamShakeSeconds = 0.55f, StumbleSpeed = 1.7f, RockThrow = 5f, RockThrowUp = 2f;
        const int Drops = 22;
        const float DropSeconds = 1.1f, Gravity = 9f, DropM = 0.16f;

        public static SeaBursts Instance { get; private set; }

        internal NetSession Session;
        internal RunFlow Run;
        internal CameraRig Rig;
        internal PlayerController Player;
        internal OceanRig Ocean;
        // A pinned seed (-seed n); null draws a fresh one every voyage.
        public int? Seed;

        public int Slams { get; private set; }          // every window: slams this session
        public bool Bracing => Time.time < slamAt;      // every window: the sea is drawing up
        public Vector3 LastAt { get; private set; }     // every window: where the last slam opened the hull
        public float LastSlamAt { get; private set; } = float.NegativeInfinity;

        readonly List<Burst> plan = new List<Burst>();
        readonly List<int> picked = new List<int>();
        System.Random rng;
        int next;
        bool underWay;
        int[] sites = Array.Empty<int>();
        float slamAt = float.NegativeInfinity;
        bool pending, rock;

        sealed class Drop { public Transform T; public Vector3 V; public float Born, Size = DropM; }
        readonly List<Drop> drops = new List<Drop>();

        void Awake()
        {
            Instance = this;
            if (int.TryParse(AutoTest.Arg("-seed"), out int s)) Seed = s;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            Session.OnClient<BurstMsg>(m => { if (!Session.IsHost) Hear(m.Sites, m.Rock); });
            Session.SessionEnded += _ => { pending = false; Slams = 0; };
        }

        // ---- host -----------------------------------------------------------------------------------

        void FixedUpdate()
        {
            var sim = SimSync.Instance;
            if (sim == null) return;
            bool sailing = Session.InSession && sim.Sailing;
            if (!sailing) { underWay = false; return; }
            if (!Session.IsHost || !Pressure.On || RunFlow.FastVoyage) return;
            int voyage = Run.VoyagesDone + 1;
            if (!underWay)
            {
                underWay = true;
                next = 0;
                int seed = Seed ?? (Guid.NewGuid().GetHashCode() & int.MaxValue);
                rng = new System.Random(seed);
                plan.Clear();
                plan.AddRange(Ramp.Bursts(seed, voyage, Session.PlayerIds.Count));
                Debug.Log("Sea seed " + seed + " (" + plan.Count + " slams, voyage " + voyage + ")");
            }
            float p = sim.Clock.Progress01, at = p * Ramp.SecondsFor(voyage);
            if (next >= plan.Count || pending || at < plan[next].AtSeconds) return;
            Burst b = plan[next++];
            if (sim.Hull.PastTheLine || sim.Hull.Flood01 >= Ramp.BurstMercyAt(voyage, Ramp.At(voyage, p))) return;
            picked.Clear();
            for (int i = 0; i < b.Holes; i++)
            {
                int site = Ramp.BurstSite(sim.Hull.Sites, rng, picked);
                if (site >= 0) picked.Add(site);
            }
            if (picked.Count == 0) return;
            HostBurst(picked.ToArray(), b.Rock);
        }

        // Host: at these spots, once it has drawn up. False while another is on its way.
        internal bool HostBurst(int[] at, bool asRock)
        {
            if (!Session.IsHost || pending || at.Length == 0) return false;
            Session.ToAll(new BurstMsg { Sites = at, Rock = asRock }, true);
            Hear(at, asRock);
            return true;
        }

        // ---- every window ------------------------------------------------------------------------------

        void Hear(int[] at, bool asRock)
        {
            if (at == null || at.Length > Dinghy.HoleSites.Length) return;
            foreach (int s in at) if (s < 0 || s >= Dinghy.HoleSites.Length) return;
            sites = at;
            pending = true;
            rock = asRock;
            slamAt = Time.time + (rock ? Ramp.RockTellSeconds : Ramp.BurstTellSeconds);
            if (at.Length > 0) Draw(Outside(at[0]));
            CodeSounds.PlayLongAt(CodeSounds.Swell, Outside(at.Length > 0 ? at[0] : 0), SwellVolume);
        }

        // Over the side nearest the spot, at the rail.
        static Vector3 Outside(int site)
        {
            Vector3 p = Dinghy.HoleSites[site];
            float side = p.x >= 0f ? 1f : -1f;
            return new Vector3(side * (Dinghy.HalfBeam + 0.3f), Dinghy.Gunwale, p.z);
        }

        void Update()
        {
            Fly();
            Rise();
            if (!pending || Time.time < slamAt) return;
            pending = false;
            var sim = SimSync.Instance;
            if (sim == null || !Session.InSession || !sim.Sailing) return;
            Slam(sim);
        }

        void Slam(SimSync sim)
        {
            Slams++;
            LastSlamAt = Time.time;
            foreach (int s in sites)
            {
                if (s >= sim.Hull.Sites.Count) continue;   // another boat since
                if (Session.IsHost)
                    for (int k = 0; k < 6 && !sim.Hull.Sites[s].Leaking; k++) sim.HostHit(s);   // through a mend if there is one
                LastAt = Dinghy.HoleSites[s];
                Splash(Outside(s));
                if (Dinghy.HasHold) Splash(LastAt * 0.85f + Vector3.up * 0.4f);   // and in through the planks below
            }
            if (sites.Length == 0) return;
            Vector3 from = Outside(sites[0]);
            CodeSounds.PlayLongAt(CodeSounds.SeaSlam, from, SlamVolume);
            bool ashore = Player == null || Player.Ashore;
            if (ashore) return;
            float inboard = -Mathf.Sign(from.x);
            if (rock) CodeSounds.PlayLongAt(CodeSounds.ArmSlam, from, SlamVolume);
            Vector3 hard = new Vector3(inboard * RockThrow, RockThrowUp, 0f), stumble = new Vector3(inboard * StumbleSpeed, 0f, 0f);
            if (rock && Tumble.Instance != null) Tumble.Instance.ThrowEverybody(hard);
            if (!Player.Swimming && !Player.OutCold) Player.Knock(rock && !Dinghy.Below(Player.transform.position) ? hard : stumble);
            if (Rig != null) Rig.Shake(rock ? 1f : SlamShake, SlamShakeSeconds);   // after the stumble's own, which is weaker
        }

        void Splash(Vector3 at)
        {
            Material foam = Resources.Load<Material>("Mats/Cloud");
            for (int i = 0; i < Drops; i++)
            {
                Transform t = Nibbler.Part(PrimitiveType.Sphere, "SeaDrop", foam, transform, Vector3.zero, Vector3.one * DropM);
                t.position = at + new Vector3(UnityEngine.Random.Range(-0.2f, 0.2f), UnityEngine.Random.Range(-0.3f, 0.2f), UnityEngine.Random.Range(-0.8f, 0.8f));
                float inboard = -Mathf.Sign(at.x) * UnityEngine.Random.Range(0.3f, 3.2f);
                drops.Add(new Drop { T = t, V = new Vector3(inboard, UnityEngine.Random.Range(2.5f, 5.5f), UnityEngine.Random.Range(-1.4f, 1.4f)), Born = Time.time });
            }
        }

        void Fly()
        {
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                Drop d = drops[i];
                float age = Time.time - d.Born;
                if (d.T == null || age > DropSeconds)
                {
                    if (d.T != null) Destroy(d.T.gameObject);
                    drops.RemoveAt(i);
                    continue;
                }
                d.V += Vector3.down * (Gravity * Time.deltaTime);
                d.T.position += d.V * Time.deltaTime;
                d.T.localScale = Vector3.one * (d.Size * (1f - 0.6f * age / DropSeconds));
            }
        }

        void OnGUI()
        {
            if (!pending || Player == null || Player.Ashore || Run.SettingsOpen || Run.Current != RunFlow.View.Sailing) return;
            Ui.Begin();
            Ui.Text(new Rect(0f, Ui.S(286f), Screen.width, Ui.S(48f)), rock ? Copy.RockLine : Copy.BraceLine, Ui.HudBigCentre);
        }
    }
}
