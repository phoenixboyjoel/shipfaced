using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // Grab, hold, drop and throw shared props, and hook floaters back aboard. Everything is a request: a grab goes through
    // PropSync.RequestGrab and the prop moves only once the host has granted it; drop and throw are release requests
    // carrying a velocity; a hook is FloaterSync.RequestHook, which the host checks and flies. A swimmer cannot grab or
    // hook, and going overboard drops what was held. The harpoon is aimed and fired from the hands (left mouse or E on a
    // floater under the crosshair), or from its slot as before. With input enabled: left mouse grabs or drops, right mouse throws (E, routed
    // through PlayerController, hooks). Left mouse with empty hands and no prop under the crosshair takes a floater within
    // hand reach out of the sea (AimedHandFloater, FloaterSync.RequestHandGrab), which the host checks again.
    // Use on a hole site (within FixSync.ClientReachM of the body and FixSync.ClientConeDeg of the view) comes before the hook.
    // Held (UseHeld, E held or scripted) on a leaking site it sends SimSync.RequestFixProgress at 10 Hz: with a tool that
    // fixes, with empty hands it helps. Pressed (PressUse) with a prop that is not a tool it jams the prop in; pressed with
    // empty hands on a jammed site it pulls the prop out. The host checks everything again.
    // The gadget key (G, ToggleGadget) stows a held gadget into the player's one slot, or takes it back out into empty hands.
    // With a bucket in hand and nothing to do at a hole, Use scoops (empty bucket) or tips it out (holding water), by
    // SimSync.RequestScoop / RequestDump; the host decides from where it has the bucket. A bucket on a leaking hole in
    // reach is still jammed in, like any prop that is not a tool.
    // Out cold (PlayerController.OutCold) nothing here acts: TryGrab, TryHook and PressUse are false, ToggleGadget does nothing,
    // no prompt, and no mouse button or gadget key is read; Drop still lets go (VitalsView drops what was held).
    // E acts on what is nearest the middle of the view (AimedUse): a hole site as above, or an out-cold crew member, whom E held
    // brings round (CrewVitals.RequestRevive; the host counts the seconds), or, with empty hands, a cargo barrel, where E takes a
    // swig (CrewVitals.RequestSwig, at most one every WobbleRules.SwigGapSeconds). With no barrel and no out-cold crew member in
    // reach and in view, E does exactly what it did before.
    [DefaultExecutionOrder(20)]
    [RequireComponent(typeof(PlayerController))]
    public sealed class Carry : MonoBehaviour
    {
        public const float ReachM = 3.2f, HoldDistanceM = 1.9f, ThrowSpeed = 10f;
        public const float HookRangeM = 16f, HookConeDeg = 9f;
        public const float HandFloaterConeDeg = HookConeDeg;
        // A little farther from the higher side of a boat with a hold.
        public static float HandFloaterReachM => Dinghy.HasHold ? ReachM + 0.6f : ReachM;
        const float FixSendInterval = 0.1f;

        internal PropSync Props;
        internal FloaterSync Floaters;
        internal FixSync Fixes;
        internal GadgetSync Gadgets;
        internal CrewVitals Vitals;

        // What E would act on (AimedUse): a hole site, a cargo barrel, an out-cold player.
        public enum UseKind : byte { None, Site, Barrel, Sailor }

        // A remote avatar's transform is its capsule's centre, this far above the feet (PlayerSync.BodyHalfHeight, internal to Net).
        const float AvatarCentreAboveFeetM = 0.85f;
        // The point on a sleeper E is aimed at, above its feet.
        public const float SailorAimAboveFeetM = 0.3f;

        // AimedUse's candidates, made once and reused (it runs every frame for the prompt).
        readonly List<Vector3> usePoints = new List<Vector3>(4);
        readonly List<int> useIds = new List<int>(4);
        readonly List<UseKind> useKinds = new List<UseKind>(4);

        // Stows the held gadget into this player's slot, or takes the stowed one out into empty hands (ToggleGadget).
        public const KeyCode GadgetKey = KeyCode.G;

        // True while Use is held: PlayerController sets it from E, or a scenario sets it directly.
        public bool UseHeld;
        // The site this player is holding Use on (-1 for none), as last sent to the host.
        public int HoldingSite { get; private set; } = -1;
        // The out-cold player this window is holding Use on, -1 for none.
        public int RevivingPlayer { get; private set; } = -1;
        float nextFixSend, nextReviveSend;
        float lastSwigAt = float.NegativeInfinity;   // Time.time of this window's last swig request

        public NetProp Held => Props != null ? Props.HeldByLocal : null;
        public Vector3 HoldPoint => player.Eye + player.LookDirection * HoldDistanceM;
        public string Prompt { get; private set; } = "";
        static readonly string HarpoonAimPrompt = Copy.HarpoonAim(Copy.Key(GadgetKey));
        static readonly string StowPrompt = Copy.StowIt(Copy.Key(GadgetKey)), StowedPrompt = Copy.GadgetStowed(Copy.Key(GadgetKey));

        PlayerController player;
        CharacterController cc;
        NetProp ignoring;   // the held prop, whose collisions with the player's own capsule are off
        bool ignoringOn;    // whether its collider was on when that was set

        void Awake()
        {
            player = GetComponent<PlayerController>();
            cc = GetComponent<CharacterController>();
            player.WentOverboard += Drop;
        }

        // Asks for the prop under the crosshair within reach. True when this machine now counts it as held
        // (a joiner's request is still waiting for the host's answer).
        // When the ray finds no prop, a floater in hand reach (AimedHandFloater) is asked for instead: true once the request
        // is sent (the prop comes into the hands when the host grants it).
        public bool TryGrab()
        {
            if (Props == null || player.Swimming || player.OutCold || Held != null) return false;
            // The player's own capsule is on the Ignore Raycast layer, which the default mask leaves out.
            if (Physics.Raycast(player.Eye, player.LookDirection, out RaycastHit hit, ReachM, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.rigidbody != null)
            {
                var p = hit.rigidbody.GetComponent<NetProp>();
                if (p != null && p.Mode == PropMode.Free)
                {
                    Props.RequestGrab(p);
                    return Props.HeldByLocal == p;
                }
            }
            NetProp f = AimedHandFloater();
            if (f == null || Floaters == null) return false;
            Floaters.RequestHandGrab(f);
            return true;
        }

        // The gadget key: holding a gadget with an empty slot, stow it (GadgetSync.RequestStow); with empty hands, on deck,
        // and a gadget stowed, take it out (GadgetSync.RequestTakeOut). Anything else does nothing. The host checks again.
        public void ToggleGadget()
        {
            if (Gadgets == null || Props == null || player.OutCold) return;
            NetProp held = Held;
            if (held != null)
            {
                if (held.Gadget == null || Gadgets.Local != GadgetKind.None) return;
                // Its collider goes off while stowed; collisions with this capsule are restored first (FixedUpdate sets the
                // ignore again if the host refuses).
                if (ignoring == held && ignoringOn && held.Collider != null && held.Collider.enabled && cc.enabled)
                    Physics.IgnoreCollision(held.Collider, cc, false);
                ignoring = null;
                ignoringOn = false;
                Gadgets.RequestStow();
                return;
            }
            if (!player.Swimming && Gadgets.Local != GadgetKind.None) Gadgets.RequestTakeOut();
        }

        public void Drop()
        {
            if (Held != null) Props.RequestRelease(Held, Vector3.zero);
        }

        public void Throw()
        {
            if (Held != null) Props.RequestRelease(Held, player.LookDirection * ThrowSpeed);
        }

        // Asks the host to hook the floater nearest the crosshair (within HookRangeM and HookConeDeg; a salvage crate only with
        // the harpoon stowed, AimedFloater). False when there is none.
        public bool TryHook()
        {
            if (Props == null || Floaters == null || player.Swimming || player.OutCold || (Held != null && !HarpoonInHand)) return false;
            NetProp f = AimedFloater();
            if (f == null) return false;
            Floaters.RequestHook(f);
            // The harpoon's line, in this window: from the hands to what it took, while it flies in.
            lineTo = f;
            lineUntil = Time.time + LineWaitSeconds;
            if (Camera.main != null) CodeSounds.PlayAt(CodeSounds.Whoosh, Camera.main.transform.position, 0.5f);
            return true;
        }

        // The hole site in reach and in front of the player: within ClientReachM of the body and ClientConeDeg of the view,
        // the one nearest the crosshair. -1 for none (or while swimming).
        public int AimedSite()
        {
            var sim = SimSync.Instance;
            if (sim == null || player.Swimming || !FixSync.ReachesHoles(transform.position)) return -1;
            int best = -1;
            float bestAngle = FixSync.ClientConeDeg;
            Vector3 eye = player.Eye, look = player.LookDirection, body = transform.position;
            foreach (var s in sim.Hull.Sites)
            {
                if (Vector3.Distance(body, s.LocalPos) > FixSync.ClientReachM) continue;
                float a = Vector3.Angle(look, s.LocalPos - eye);
                if (a <= bestAngle) { bestAngle = a; best = s.Id; }
            }
            return best;
        }

        static bool IsTool(NetProp p)
        {
            return p != null && p.Tool != null && p.Tool.Kind != ToolKind.None;
        }

        // What E would act on now, the candidate nearest the middle of the view (UseRules.NearestTheMiddle): the aimed hole site
        // (AimedSite, its own reach and cone) when E has something to do there (leaking, or jammed with empty hands: exactly
        // when PressUseOnSite acts), at the site; with empty hands, each cargo barrel lying free (full or empty) within
        // UseRules.BarrelReachM and UseRules.ConeDeg, at its position; every other player this window has as out cold whose drawn
        // body is on this boat (feet in the footprint, not swimming), at SailorAimAboveFeetM above its feet, when that point is
        // within UseRules.SailorReachM and UseRules.ConeDeg. id: the site id or player id; -1 with None. None while swimming
        // or out cold.
        public UseKind AimedUse(out int id)
        {
            id = -1;
            if (player.Swimming || player.OutCold) return UseKind.None;
            usePoints.Clear();
            useIds.Clear();
            useKinds.Clear();
            Vector3 eye = player.Eye, look = player.LookDirection, body = transform.position;

            var sim = SimSync.Instance;
            int site = AimedSite();
            if (site >= 0 && SiteHasUse(sim.Hull.Sites[site])) AddUse(UseKind.Site, site, sim.Hull.Sites[site].LocalPos);

            // With empty hands, each cargo barrel lying free, full or empty, in reach and in view, at its position.
            // With the keg (Keg.On) instead: only the keg, and only with a mug in hand that is not full.
            Mug heldMug = HeldMug;
            if (Keg.On)
            {
                NetProp keg = heldMug != null && !heldMug.Full && Props != null ? Props.ById(Keg.KegProp) : null;
                if (keg != null && keg.Mode == PropMode.Free && keg.Holder == -1
                    && UseRules.InView(body, eye, look, keg.Body.position, UseRules.BarrelReachM, UseRules.ConeDeg)) AddUse(UseKind.Barrel, Keg.KegProp, keg.Body.position);
            }
            else if (Held == null && Props != null)
                for (int b = 0; b < DinghyBuilder.CargoCount; b++)
                {
                    NetProp p = Props.ById(b);
                    if (p == null || p.Mode != PropMode.Free || p.Holder != -1) continue;
                    Vector3 at = p.Body.position;
                    if (UseRules.InView(body, eye, look, at, UseRules.BarrelReachM, UseRules.ConeDeg)) AddUse(UseKind.Barrel, b, at);
                }

            var vitals = Vitals;
            if (vitals != null && vitals.Players != null && vitals.Session != null)
            {
                int me = vitals.Session.LocalId;
                IReadOnlyList<int> sleepers = vitals.Sleepers;
                for (int i = 0; i < sleepers.Count; i++)
                {
                    int pid = sleepers[i];
                    if (pid == me || !vitals.IsOutCold(pid)) continue;
                    Transform av = vitals.Players.AvatarOf(pid);
                    if (av == null) continue;
                    Vector3 feet = av.position - Vector3.up * AvatarCentreAboveFeetM;
                    if (!Dinghy.InFootprint(feet) || !Dinghy.SameLevel(feet, body) || vitals.Players.IsSwimming(pid)) continue;
                    Vector3 point = feet + Vector3.up * SailorAimAboveFeetM;
                    if (UseRules.InView(body, eye, look, point, UseRules.SailorReachM, UseRules.ConeDeg)) AddUse(UseKind.Sailor, pid, point);
                }
            }

            int k = usePoints.Count > 0 ? UseRules.NearestTheMiddle(eye, look, usePoints) : -1;
            if (k < 0) return UseKind.None;
            id = useIds[k];
            return useKinds[k];
        }

        // The mug in this window's hands, or null.
        Mug HeldMug => Held != null && Vitals != null ? Vitals.MugOf(Held.Id) : null;

        // With empty hands (and the keg in play): the keg lying free, in reach and in view.
        bool KegAimedEmptyHanded()
        {
            if (!Keg.On || Held != null || Props == null || player.Swimming) return false;
            NetProp keg = Props.ById(Keg.KegProp);
            return keg != null && keg.Mode == PropMode.Free && keg.Holder == -1
                && UseRules.InView(transform.position, player.Eye, player.LookDirection, keg.Body.position, UseRules.BarrelReachM, UseRules.ConeDeg);
        }

        // Use with a mug in hand, away from the keg and from any hole: drink it if it is full.
        bool PressUseWithMug()
        {
            Mug mug = HeldMug;
            if (mug == null || !mug.Full) return false;
            Vitals.RequestMug(Held.Id, false);
            return true;
        }

        void AddUse(UseKind kind, int id, Vector3 at)
        {
            useKinds.Add(kind);
            useIds.Add(id);
            usePoints.Add(at);
        }

        // Whether PressUseOnSite would act on this site: it leaks, or holds a jam and the hands are empty.
        bool SiteHasUse(HoleSite s) => s.Leaking || (s.Fix == FixKind.Jam && Held == null);

        // Use pressed, by AimedUse: on a site, acts on it if there is anything to do there (jam, pull out, or start a fix or help,
        // which the hold carries on), else the bucket; on an out-cold sailor, true and nothing else (the hold brings it round; a
        // bucket is not tipped, a crate is not jammed); on a barrel, a swig (PressUseOnBarrel, true); on nothing, the bucket. False
        // when nothing was done, so the press can hook a floater instead.
        public bool PressUse()
        {
            if (player.OutCold) return false;
            switch (AimedUse(out int id))
            {
                case UseKind.Sailor: return true;
                case UseKind.Barrel: return PressUseOnBarrel(id);
                case UseKind.Site: return PressUseOnSite() || PressUseWithBucket() || PressUseWithMug();
                default: return PressUseWithBucket() || PressUseWithMug();
            }
        }

        // Use on a cargo barrel: a swig asked for (CrewVitals.RequestSwig) when WobbleRules.SwigGapSeconds have passed since this
        // window last asked; true either way (the press is spent on the barrel, so it hooks nothing).
        bool PressUseOnBarrel(int barrel)
        {
            if (Keg.On)
            {
                // The keg: the held mug starts filling (the host times it; this window only words the prompt).
                Mug mug = HeldMug;
                if (mug != null && !mug.Full && Time.time >= mug.FillingUntil)
                {
                    mug.FillingUntil = Time.time + Keg.FillSeconds + 0.3f;
                    Vitals.RequestMug(Held.Id, true);
                }
                return true;
            }
            if (Vitals != null && Time.time - lastSwigAt >= WobbleRules.SwigGapSeconds)
            {
                lastSwigAt = Time.time;
                Vitals.RequestSwig(barrel);
            }
            return true;
        }

        // Use with a bucket in hand, away from any hole it could be jammed into: scoop when empty, tip out when it holds water.
        bool PressUseWithBucket()
        {
            var sim = SimSync.Instance;
            NetProp held = Held;
            if (sim == null || held == null || held.Bucket == null) return false;
            if (held.Bucket.Litres > 0f) sim.RequestDump(held.Id); else sim.RequestScoop(held.Id);
            return true;
        }

        bool PressUseOnSite()
        {
            var sim = SimSync.Instance;
            int site = AimedSite();
            if (sim == null || Fixes == null || site < 0) return false;
            HoleSite s = sim.Hull.Sites[site];
            NetProp held = Held;
            if (s.Fix == FixKind.Jam && held == null) { Fixes.RequestUse(site); return true; }
            if (!s.Leaking) return false;
            if (held != null && !IsTool(held)) Fixes.RequestUse(site);
            return true;
        }

        // While Use is held: keeps the site being held (while it stays in reach and leaking), or takes what AimedUse gives: a
        // site (while leaking) is held as a fix or help and the host told at 10 Hz, once when the hold ends or moves to another
        // site; an out-cold sailor is held as a bring-round (RevivingPlayer, CrewVitals.RequestRevive at 10 Hz, once when the hold
        // ends, moves to another target or the target wakes). Never both at once.
        void UpdateHold()
        {
            var sim = SimSync.Instance;
            int site = -1, sailor = -1;
            if (sim != null && UseHeld && !player.Swimming)
            {
                if (HoldingSite >= 0 && StillHoldable(sim, HoldingSite)) site = HoldingSite;
                else
                {
                    UseKind kind = AimedUse(out int id);
                    if (kind == UseKind.Site) site = id;
                    else if (kind == UseKind.Sailor) sailor = id;
                }
                if (site >= 0 && !sim.Hull.Sites[site].Leaking) site = -1;
            }
            if (site != HoldingSite)
            {
                if (HoldingSite >= 0 && sim != null) sim.RequestFixProgress(HoldingSite, false);
                HoldingSite = site;
                nextFixSend = 0f;
            }
            if (site >= 0 && Time.time >= nextFixSend)
            {
                nextFixSend = Time.time + FixSendInterval;
                sim.RequestFixProgress(site, true);
            }
            if (sailor != RevivingPlayer)
            {
                if (RevivingPlayer >= 0 && Vitals != null) Vitals.RequestRevive(RevivingPlayer, false);
                RevivingPlayer = sailor;
                nextReviveSend = 0f;
            }
            if (sailor >= 0 && Vitals != null && Time.time >= nextReviveSend)
            {
                nextReviveSend = Time.time + FixSendInterval;
                Vitals.RequestRevive(sailor, true);
            }
        }

        bool StillHoldable(SimSync sim, int site) =>
            sim.Hull.Sites[site].Leaking && FixSync.ReachesHoles(transform.position) && Vector3.Distance(transform.position, sim.Hull.Sites[site].LocalPos) <= FixSync.ClientReachM;

        string UsePrompt()
        {
            UseKind kind = AimedUse(out int id);
            if (kind == UseKind.Sailor) return Copy.BringRound;
            if (kind == UseKind.Barrel && Keg.On) { Mug filling = HeldMug; return filling != null && Time.time < filling.FillingUntil ? Copy.MugFilling : Copy.MugFill; }
            if (kind == UseKind.Barrel) return Vitals != null && Vitals.SwigsLeft(id) == 0 ? Copy.BarrelEmpty : Copy.Swig;
            string site = SitePrompt();
            if (site != "") return site;
            Mug mug = HeldMug;
            if (mug != null) return mug.Full ? Copy.MugDrink : Copy.MugEmpty;
            if (KegAimedEmptyHanded()) return Copy.MugNeeded;
            return BucketPrompt();
        }

        // What Use does with the bucket in hand, by this window's own view of the bucket and the hull (the host decides).
        string BucketPrompt()
        {
            var sim = SimSync.Instance;
            NetProp held = Held;
            if (sim == null || held == null || held.Bucket == null) return "";
            Vector3 at = held.Body.position;
            if (held.Bucket.Litres > 0f) return BailSync.DumpLosesWater(at) ? Copy.TipOut : Copy.PourBack;
            if (sim.Hull.PastTheLine) return Copy.TooLateToBail;
            if (sim.Hull.Flood01 <= 0.001f) return Copy.NoWaterToScoop;
            return BailSync.InBilge(sim.Pose, sim.Hull.Flood01, at) ? Copy.Scoop : Copy.DipFirst;
        }

        string SitePrompt()
        {
            var sim = SimSync.Instance;
            int site = AimedSite();
            if (sim == null || site < 0) return "";
            HoleSite s = sim.Hull.Sites[site];
            NetProp held = Held;
            if (s.Fix == FixKind.Jam) return held == null ? Copy.PullOut : "";
            if (!s.Leaking) return "";
            // Say what the host will actually do: help someone else's fix, refuse a fix the hole does not take, or fix.
            var session = NetSession.Instance;
            int fixer = sim.FixerOf(site);
            bool someoneElse = fixer != -1 && (session == null || fixer != session.LocalId);
            if (held == null) return someoneElse ? Copy.Help : Copy.BringATool;
            if (!IsTool(held)) return Copy.JamIn;
            if (someoneElse) return Copy.Help;
            FixKind kind = ToolRules.FixFor(held.Tool.Kind);
            if (!sim.Hull.CanApplyFix(site, kind)) return kind == FixKind.Bung && s.State == HoleState.Large ? Copy.TooBigForBung : "";
            return Copy.FixIt(held.Tool.Kind);
        }

        bool HarpoonStowed => Gadgets != null && Gadgets.Local == GadgetKind.Harpoon;
        // The harpoon in this window's hands: aimed and fired from there (left mouse or E), no stowing needed.
        public bool HarpoonInHand => Held != null && Held.Gadget != null && Held.Gadget.Kind == GadgetKind.Harpoon;
        bool HarpoonReady => HarpoonStowed || HarpoonInHand;

        // The line from the hands to the thing just harpooned, drawn in this window only while it flies aboard.
        const float LineWaitSeconds = 0.6f;   // how long to wait for the host to start the flight
        NetProp lineTo;
        float lineUntil;
        LineRenderer line;

        void LateUpdate()
        {
            bool show = lineTo != null && (lineTo.Mode == PropMode.Hooking || (lineTo.Floating && Time.time < lineUntil));
            if (!show)
            {
                lineTo = null;
                if (line != null && line.enabled) line.enabled = false;
                return;
            }
            if (line == null)
            {
                var g = new GameObject("HarpoonLine");
                line = g.AddComponent<LineRenderer>();
                line.sharedMaterial = Resources.Load<Material>("Mats/Tool");
                line.positionCount = 2;
                line.startWidth = line.endWidth = 0.03f;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            line.enabled = true;
            line.SetPosition(0, Held != null ? Held.Body.position : player.Eye + Vector3.down * 0.4f);
            line.SetPosition(1, lineTo.Body.position);
        }

        // A salvage crate is the only floater aimed at, and no harpoon is stowed (so E would hook nothing).
        public bool AimedCrateNeedsHarpoon
        {
            get
            {
                if (Props == null || HarpoonReady || AimedFloater(false) != null) return false;
                NetProp any = AimedFloater(true);
                return any != null && SalvageCrew.IsSalvageId(any.Id);
            }
        }

        // The floater E hooks: with the harpoon stowed, any; without it, salvage crates are left out (the host would refuse
        // them), so the crew's own gear wins the aim.
        NetProp AimedFloater() => AimedFloater(HarpoonReady);

        // The floater nearest the crosshair within HookRangeM and HookConeDeg; salvage crates only when `crates`.
        NetProp AimedFloater(bool crates)
        {
            NetProp best = null;
            float bestAngle = HookConeDeg;
            Vector3 eye = player.Eye, look = player.LookDirection;
            foreach (var p in Props.All)
            {
                if (!p.Floating || (!crates && SalvageCrew.IsSalvageId(p.Id))) continue;
                Vector3 v = p.transform.position - eye;
                if (v.magnitude > HookRangeM) continue;
                float a = Vector3.Angle(look, v);
                if (a <= bestAngle) { bestAngle = a; best = p; }
            }
            return best;
        }

        // The floater a hand at the rail would take: within HandFloaterReachM of the eye and HandFloaterConeDeg of the view, one
        // FloaterSync.HandCanTake allows, the one nearest the crosshair; null for none.
        public NetProp AimedHandFloater()
        {
            if (Props == null || Floaters == null) return null;
            NetProp best = null;
            float bestAngle = HandFloaterConeDeg;
            Vector3 eye = player.Eye, look = player.LookDirection;
            foreach (var p in Props.All)
            {
                if (!p.Floating) continue;
                Vector3 v = p.transform.position - eye;
                if (v.sqrMagnitude > HandFloaterReachM * HandFloaterReachM) continue;
                if (Floaters.HandCanTake != null && !Floaters.HandCanTake(p)) continue;
                float a = Vector3.Angle(look, v);
                if (a <= bestAngle) { bestAngle = a; best = p; }
            }
            return best;
        }

        // Before the physics step (PropSync drives the held prop in its own FixedUpdate, also before the step).
        // A floater taken by hand is held before its collider comes back on (when it leaves the sea), so the ignore is set
        // again when the held prop's collider is switched on.
        void FixedUpdate()
        {
            NetProp h = Held;
            bool on = h != null && h.Collider != null && h.Collider.enabled;
            if ((h == ignoring && on == ignoringOn) || !cc.enabled) return;
            if (ignoring != null && ignoring.Collider != null && ignoring.Collider.enabled) Physics.IgnoreCollision(ignoring.Collider, cc, false);
            if (on) Physics.IgnoreCollision(h.Collider, cc, true);
            ignoring = h;
            ignoringOn = on;
        }

        void Update()
        {
            if (Props == null) return;
            UpdateHold();
            if (player.OutCold)
            {
                // Out cold: no prompt, and no mouse button or gadget key is read.
                Prompt = "";
                return;
            }
            string use = UsePrompt();
            bool emptyOnDeck = !player.Swimming && Held == null;
            bool slotEmpty = Gadgets == null || Gadgets.Local == GadgetKind.None;
            Prompt = use != "" ? use
                : HarpoonInHand && !player.Swimming ? (AimedFloater() != null ? Copy.HarpoonFire : HarpoonAimPrompt)
                : Held != null && Held.Gadget != null && slotEmpty && Gadgets != null ? StowPrompt
                : emptyOnDeck && AimedHandFloater() != null ? Copy.TakeFromSea
                : emptyOnDeck && AimedFloater() != null ? Copy.HookAboard
                : emptyOnDeck && AimedCrateNeedsHarpoon ? Copy.NeedsHarpoon
                : emptyOnDeck && !slotEmpty ? StowedPrompt : "";
            if (!player.InputEnabled || Cursor.lockState != CursorLockMode.Locked || player.CursorJustLocked) return;
            if (Input.GetMouseButtonDown(0))
            {
                // With the harpoon in hand and something in the sea under the crosshair, the click fires it; else it lets go.
                if (HarpoonInHand && !player.Swimming && AimedFloater() != null) TryHook();
                else if (Held != null) Drop();
                else TryGrab();
            }
            if (Input.GetMouseButtonDown(1)) Throw();
            if (Input.GetKeyDown(GadgetKey)) ToggleGadget();
        }
    }
}
