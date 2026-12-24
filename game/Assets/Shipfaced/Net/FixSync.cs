using System;
using System.Collections.Generic;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Net
{
    // Fixing holes, beside SimSync on the Net object (SimSync's RequestFixProgress, FixProgress01 and FixerOf forward here).
    // The host owns all of it and trusts nothing a client sends but a site id and whether Use is held:
    //   holding     A FixHoldMsg from a player on deck within HostReachM of a leaking site records that player as holding Use
    //               there (until it lets go, moves to another site, or sends nothing for HoldTimeoutSeconds). The first
    //               holder whose host-held prop is a tool with uses left, making a fix ApplyFix allows, becomes the fixer.
    //               Anyone else holding there counts as a helper and needs no tool; a site with a fixer cannot be taken.
    //   progress    1 / FixRules.Seconds(kind, helped) per second of host time (FixedUpdate steps), helped while at least
    //               one other player holds Use there within HostReachM. It resets to 0, and the fixer is cleared, when the
    //               fixer stops holding, goes out of reach, drops or swaps the tool, leaves, or the site stops leaking.
    //   completion  ApplyFix through SimSync, one use spent (ToolUsesMsg to everyone), and a tool at zero uses is taken
    //               from its holder and destroyed in every window.
    //   jam         A SiteUseMsg while holding a prop that is not a tool, on a leaking site in reach: the prop is taken from
    //               its holder and parked in the hole (PropMode.Jammed: kinematic, no collider, no slosh, not grabbable)
    //               and the site gets FixKind.Jam at once. When the jam goes the prop comes back as a free prop just above
    //               the site: at once when it is pulled out (a SiteUseMsg with empty hands) or replaced by a new jam, and at
    //               the next physics step when a hit knocks it loose or the hull is reset. A pull by hand raises JamPulled
    //               once the prop is back.
    // Every window sees the same progress, fixers and jammed props (FixStateMsg at 10 Hz and on change) and tool uses.
    public sealed class FixSync : MonoBehaviour
    {
        public const float HostReachM = 3f;              // host check from the sender's last known body position
        public const float ClientReachM = 2f, ClientConeDeg = 30f;   // what a player's own window offers (Carry)
        // A hold with no request for this long has been let go. Holds go unreliably at 10 Hz, so this rides out a few lost
        // packets and one long host frame (capped at a third of a second); letting go on purpose is sent reliably and
        // cancels at once, so the timeout only clears a holder that stalled or vanished.
        public const float HoldTimeoutSeconds = 1f;
        const float SendInterval = 0.1f;
        const float ParkDepthM = 0.12f;                  // a jammed prop's centre this far out of the hole surface
        const float ReturnAboveFloorM = 0.5f;

        sealed class Hold { public int Site; public float At; }

        NetSession session;
        PropSync props;
        FloaterSync floaters;
        PlayerSync players; // looked up lazily: Boot adds it after this component's neighbours
        float[] progress;
        int[] fixer, fixerTool, jammed;
        FixKind[] fixKind;
        readonly Dictionary<int, Hold> holds = new Dictionary<int, Hold>();
        readonly Dictionary<int, int> toolUses = new Dictionary<int, int>();   // host: tools whose uses changed, by prop id (0: gone)
        readonly List<int> scratch = new List<int>();
        float nextSend;
        bool dirty;

        // Where a hole site's surface faces, into the hull: inward for the wall sites, up for the floor ones.
        public static Vector3 SiteNormal(Vector3 site) =>
            Mathf.Abs(site.x) >= Dinghy.HalfBeam - 0.01f ? new Vector3(-Mathf.Sign(site.x), 0f, 0f) : Vector3.up;

        // The holes of a boat with a hold are below: nobody mends one through the deck.
        public static bool ReachesHoles(Vector3 body) => !Dinghy.HasHold || Dinghy.Below(body);

        // One slot a hole site of the boat in use.
        void SizeToBoat()
        {
            int n = Dinghy.HoleSites.Length;
            progress = new float[n];
            fixer = new int[n];
            fixerTool = new int[n];
            jammed = new int[n];
            fixKind = new FixKind[n];
            ClearAll();
        }

        void OnBoatChanged()
        {
            if (this == null) { Boat.Changed -= OnBoatChanged; return; }
            SizeToBoat();
            dirty = true;
        }

        void Awake()
        {
            session = GetComponent<NetSession>();
            props = GetComponent<PropSync>();
            floaters = GetComponent<FloaterSync>();
            SizeToBoat();
            Boat.Changed += OnBoatChanged;
            session.OnHost<FixHoldMsg>(HostOnHold);
            session.OnHost<SiteUseMsg>(HostOnUse);
            session.OnClient<FixStateMsg>(ClientOnState);
            session.OnClient<ToolUsesMsg>(ClientOnToolUses);
            session.PlayerJoined += OnPlayerJoined;
            session.PlayerLeft += OnPlayerLeft;
            session.SessionEnded += _ => ClearAll();
            // Every prop is back at its spawn (none parked in a hole) and every tool has its uses again.
            props.ScenePropsReset += () => { ClearAll(); dirty = true; };
        }

        PlayerSync Players => players != null ? players : players = GetComponent<PlayerSync>();

        void ClearAll()
        {
            for (int i = 0; i < progress.Length; i++) { progress[i] = 0f; fixer[i] = -1; fixerTool[i] = -1; jammed[i] = -1; fixKind[i] = FixKind.None; }
            holds.Clear();
            toolUses.Clear();
        }

        bool ValidSite(int site) => site >= 0 && site < progress.Length;

        // ---- everyone ----------------------------------------------------------------------------

        public void RequestFixProgress(int siteId, bool holdingUse)
        {
            if (!session.InSession || !ValidSite(siteId)) return;
            session.ToHost(new FixHoldMsg { Site = siteId, Holding = holdingUse }, !holdingUse);
        }

        // Use pressed on a site: jam the held prop in, or pull a jammed prop out with empty hands (the host decides).
        public void RequestUse(int siteId)
        {
            if (!session.InSession || !ValidSite(siteId)) return;
            session.ToHost(new SiteUseMsg { Site = siteId }, true);
        }

        public float Progress01(int siteId) => ValidSite(siteId) ? progress[siteId] : 0f;
        public int FixerOf(int siteId) => ValidSite(siteId) ? fixer[siteId] : -1;
        public int JammedPropAt(int siteId) => ValidSite(siteId) ? jammed[siteId] : -1;

        // ---- host --------------------------------------------------------------------------------

        static SimSync Sim => SimSync.Instance;

        bool IsPlayer(int id)
        {
            foreach (int p in session.PlayerIds) if (p == id) return true;
            return false;
        }

        public event Action<int, int, int> JamPulled;   // host: (site, the prop's id, the player) just after a player pulls a jammed prop out by hand

        // Host: may this player fix, help, jam or pull out? The scene sets it (an out-cold player: no). Null means yes.
        public Func<int, bool> CanAct;

        // A player who may act (CanAct), on deck and within HostReachM of the site, by the sender's last known position. Every
        // fix hold, help, jam and pull-out passes through here.
        bool InReach(int id, int site)
        {
            if (CanAct != null && !CanAct(id)) return false;
            if (Players == null || !Players.TryGetLastState(id, out Vector3 body, out _, out bool swimming) || swimming) return false;
            return ReachesHoles(body) && PeerInput.Within(body, Dinghy.HoleSites[site], HostReachM);
        }

        bool HoldingFresh(int id, int site) =>
            holds.TryGetValue(id, out var h) && h.Site == site && Time.time - h.At <= HoldTimeoutSeconds;

        static ToolItem ToolOf(NetProp p)
        {
            var item = p != null ? p.Tool : null;
            return item != null && item.Kind != ToolKind.None ? item : null;
        }

        void HostOnHold(int sender, FixHoldMsg m)
        {
            var sim = Sim;
            if (!session.IsHost || sim == null || !ValidSite(m.Site)) return;
            int s = m.Site;
            if (!m.Holding)
            {
                if (holds.TryGetValue(sender, out var h) && h.Site == s) holds.Remove(sender);
                if (fixer[s] == sender) ResetSite(s);
                return;
            }
            if (!InReach(sender, s) || !sim.Hull.Sites[s].Leaking) return;
            if (holds.TryGetValue(sender, out var old) && old.Site != s && fixer[old.Site] == sender) ResetSite(old.Site);
            holds[sender] = new Hold { Site = s, At = Time.time };
            if (fixer[s] != -1) return; // the fixer itself, or a helper

            NetProp held = props.HeldBy(sender);
            ToolItem tool = ToolOf(held);
            if (tool == null || tool.UsesLeft <= 0) return;
            FixKind kind = ToolRules.FixFor(tool.Kind);
            if (!Enum.IsDefined(typeof(FixKind), kind) || !sim.Hull.CanApplyFix(s, kind)) return;
            fixer[s] = sender;
            fixerTool[s] = held.Id;
            fixKind[s] = kind;
            progress[s] = 0f;
            dirty = true;
        }

        void HostOnUse(int sender, SiteUseMsg m)
        {
            var sim = Sim;
            if (!session.IsHost || sim == null || !ValidSite(m.Site)) return;
            int s = m.Site;
            if (!InReach(sender, s)) return;
            HoleSite site = sim.Hull.Sites[s];
            NetProp held = props.HeldBy(sender);
            if (held == null)
            {
                // Pulled out: the prop comes back now, not at the next physics step, so a jam that lands before that step
                // cannot leave it parked.
                if (site.Fix == FixKind.Jam && sim.HostRemoveFix(s) && jammed[s] != -1)
                {
                    int prop = jammed[s];
                    ReturnJammed(s);
                    JamPulled?.Invoke(s, prop, sender);
                }
                return;
            }
            if (ToolOf(held) != null || held.Mode != PropMode.Free || !sim.Hull.CanApplyFix(s, FixKind.Jam)) return;
            Jam(s, held);
        }

        // Host: the jam in site s ends (a Nibbler pops itself out): the fix is removed through SimSync and the parked prop
        // comes back above the site at once, as when a player pulls it out. False when the site holds no jam.
        public bool HostPopJam(int s)
        {
            var sim = Sim;
            if (!session.IsHost || sim == null || !ValidSite(s) || sim.Hull.Sites[s].Fix != FixKind.Jam || !sim.HostRemoveFix(s)) return false;
            if (jammed[s] != -1) ReturnJammed(s);
            return true;
        }

        void Jam(int s, NetProp p)
        {
            // A jam knocked loose (a hit, a reset) since the last physics step has not been swept yet: return its prop first.
            if (jammed[s] != -1) ReturnJammed(s);
            props.HostTakeFromHolder(p);
            if (!p.Body.isKinematic) { p.Body.linearVelocity = Vector3.zero; p.Body.angularVelocity = Vector3.zero; }
            PropSync.SetKinematic(p, true);
            floaters.SetMode(p, PropMode.Jammed);
            Vector3 site = Dinghy.HoleSites[s];
            Vector3 park = site + SiteNormal(site) * ParkDepthM;
            p.Body.position = park;
            p.transform.position = park;
            jammed[s] = p.Id;
            dirty = true;
            Sim.HostApplyFix(s, FixKind.Jam);
        }

        // A jam that is gone: the prop back as a free prop just above the site, inside the walls.
        void ReturnJammed(int s)
        {
            NetProp p = props.ById(jammed[s]);
            jammed[s] = -1;
            dirty = true;
            if (p == null) return;
            Vector3 site = Dinghy.HoleSites[s];
            float mx = Dinghy.HalfBeam - 0.45f, mz = Dinghy.HalfLength - 0.45f;
            Vector3 at = new Vector3(Mathf.Clamp(site.x, -mx, mx), ReturnAboveFloorM, Mathf.Clamp(site.z, -mz, mz));
            floaters.SetMode(p, PropMode.Free);
            p.Body.position = at;
            p.transform.position = at;
            PropSync.SetKinematic(p, false);
            p.Body.linearVelocity = Vector3.zero;
            p.Body.angularVelocity = Vector3.zero;
        }

        void ResetSite(int s)
        {
            if (fixer[s] == -1 && progress[s] == 0f) return;
            fixer[s] = -1;
            fixerTool[s] = -1;
            fixKind[s] = FixKind.None;
            progress[s] = 0f;
            dirty = true;
        }

        // Whether the fixer of site s carries on this step, and whether anyone helps.
        bool StillFixing(int s, HullModel hull, out bool helped)
        {
            helped = false;
            int f = fixer[s];
            if (!IsPlayer(f) || !hull.Sites[s].Leaking || !HoldingFresh(f, s) || !InReach(f, s)) return false;
            NetProp held = props.HeldBy(f);
            if (held == null || held.Id != fixerTool[s] || ToolOf(held) == null) return false;
            foreach (var kv in holds)
                if (kv.Key != f && kv.Value.Site == s && HoldingFresh(kv.Key, s) && IsPlayer(kv.Key) && InReach(kv.Key, s)) { helped = true; break; }
            return true;
        }

        void Complete(int s)
        {
            FixKind kind = fixKind[s];
            int toolId = fixerTool[s];
            ResetSite(s);
            if (!Sim.HostApplyFix(s, kind)) return;
            NetProp p = props.ById(toolId);
            ToolItem tool = ToolOf(p);
            if (tool == null) return;
            tool.UsesLeft = Mathf.Max(0, tool.UsesLeft - 1);
            toolUses[toolId] = tool.UsesLeft;
            session.ToAll(new ToolUsesMsg { Prop = toolId, Uses = tool.UsesLeft }, true);
            if (tool.UsesLeft == 0) RemoveTool(p);
        }

        void RemoveTool(NetProp p)
        {
            props.HostTakeFromHolder(p);
            GameObject g = p.gameObject;
            props.Unregister(p);
            Destroy(g);
        }

        void FixedUpdate()
        {
            var sim = Sim;
            if (sim == null || !session.InSession || !session.IsHost) return;
            HullModel hull = sim.Hull;
            float dt = Time.fixedDeltaTime;
            for (int s = 0; s < progress.Length; s++)
            {
                if (jammed[s] != -1 && hull.Sites[s].Fix != FixKind.Jam) ReturnJammed(s);
                if (fixer[s] == -1) continue;
                if (!StillFixing(s, hull, out bool helped)) { ResetSite(s); continue; }
                progress[s] = Mathf.Min(1f, progress[s] + dt / FixRules.Seconds(fixKind[s], helped));
                if (progress[s] >= 1f) Complete(s);
            }
            // Holds nobody has refreshed are gone.
            scratch.Clear();
            foreach (var kv in holds) if (Time.time - kv.Value.At > HoldTimeoutSeconds) scratch.Add(kv.Key);
            foreach (int id in scratch) holds.Remove(id);

            if (dirty || Time.unscaledTime >= nextSend) Send();
        }

        void Send()
        {
            dirty = false;
            nextSend = Time.unscaledTime + SendInterval;
            session.ToAll(new FixStateMsg { Progress = (float[])progress.Clone(), Fixer = (int[])fixer.Clone(), Jammed = (int[])jammed.Clone() }, true);
        }

        void OnPlayerJoined(int id)
        {
            if (!session.IsHost) return;
            foreach (var kv in toolUses) session.To(id, new ToolUsesMsg { Prop = kv.Key, Uses = kv.Value }, true);
            dirty = true;
        }

        void OnPlayerLeft(int id)
        {
            if (!session.IsHost) return;
            holds.Remove(id);
            for (int s = 0; s < fixer.Length; s++) if (fixer[s] == id) ResetSite(s);
        }

        // ---- client ------------------------------------------------------------------------------

        void ClientOnState(FixStateMsg m)
        {
            if (session.IsHost) return; // the host hears its own broadcast too
            int n = progress.Length;
            if (m.Progress == null || m.Fixer == null || m.Jammed == null || m.Progress.Length != n || m.Fixer.Length != n || m.Jammed.Length != n) return;
            for (int i = 0; i < n; i++)
            {
                progress[i] = PeerInput.IsFinite(m.Progress[i]) ? Mathf.Clamp01(m.Progress[i]) : 0f;
                fixer[i] = m.Fixer[i];
                jammed[i] = m.Jammed[i];
            }
        }

        void ClientOnToolUses(ToolUsesMsg m)
        {
            if (session.IsHost) return;
            NetProp p = props.ById(m.Prop);
            ToolItem tool = ToolOf(p);
            if (tool == null) return;
            tool.UsesLeft = Mathf.Clamp(m.Uses, 0, ToolRules.StartingUses(tool.Kind));
            if (tool.UsesLeft > 0) return;
            GameObject g = p.gameObject;
            props.Unregister(p);
            Destroy(g);
        }
    }
}
