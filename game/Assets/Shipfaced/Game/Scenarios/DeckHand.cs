using System;
using System.Collections;
using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // A crew member the computer plays the way a person does, for a film (ramp-film): one per window, driving that window's own
    // player through the same calls the keys make. It knows only what its window shows. It notices late, looks before it acts,
    // never holds the mouse quite still, picks up the wrong tool now and then, gets thrown about, falls in and climbs back.
    // In order: a sleeping crewmate, a Nibbler in its hands, the arm, a Nibbler up to something close by, a leak nobody nearer has,
    // the water; and with nothing to do it looks about, fishes things out of the sea, bothers a crewmate, bails what little water
    // there is, or has a mug: one when it is hurt, one now and then while the going is easy, never trip after trip to the keg.
    sealed class DeckHand
    {
        readonly PlayerController player;
        readonly Carry carry;
        readonly NetSession session;
        readonly PlayerSync players;
        readonly PropSync props;
        readonly System.Random rng;
        readonly float slow;          // 1 quick, 1.5 slow

        Func<Vector3> look, goal;     // what the eyes follow and where the feet go; null: where it walks, and nowhere
        bool hurry, steady, jumpy;    // jumpy: down the hatch in one
        float within = 0.3f, nextDrink;
        Beat beat;

        public bool Done;
        public int Patched { get; private set; }
        public int Bailed { get; private set; }
        public int Thrown { get; private set; }
        public int Punches { get; private set; }
        public int Dunkings { get; private set; }

        public DeckHand(PlayerController player, Carry carry, NetSession session, PlayerSync players, PropSync props, int seed)
        {
            this.player = player;
            this.carry = carry;
            this.session = session;
            this.players = players;
            this.props = props;
            rng = new System.Random(seed);
            slow = 1f + 0.4f * (float)rng.NextDouble();
            nextDrink = Time.time + R(5f, 45f);   // not the whole crew at the keg as she casts off
        }

        static SimSync Sim => SimSync.Instance;
        static CrewVitals Vitals => CrewVitals.Instance;
        Vector3 Me => player.transform.position;
        bool Helpless => player.Swimming || player.OutCold || Done || !Sim.Sailing;
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        bool Chance(float p) => rng.NextDouble() < p;
        static float Flat(Vector3 a, Vector3 b) => PunchRules.FlatDistance(a, b);
        bool Hurt => Vitals.HealthOf(session.LocalId) < VitalsRules.MaxHealth;
        bool FanciesADrink => Keg.On && Time.time >= nextDrink && beat <= Beat.Busy && !AnyLeak;
        static bool AnyLeak { get { foreach (var s in Sim.Hull.Sites) if (s.Leaking) return true; return false; } }
        // Water enough to dip a bucket in: its middle is 0.125 m up with the bucket on the floor.
        static bool WaterToScoop => !Sim.Hull.PastTheLine && Dinghy.BilgeHeight(Sim.Hull.Flood01) + BailSync.BilgeToleranceM > 0.14f;

        // Feet there, on the level it is on.
        static Vector3 OnDeck(Vector3 p) => new Vector3(Mathf.Clamp(p.x, 0.55f - Dinghy.HalfBeam, Dinghy.HalfBeam - 0.55f),
            0.1f + (Dinghy.Below(new Vector3(0f, p.y, 0f)) ? 0f : Dinghy.DeckY), Mathf.Clamp(p.z, 0.55f - Dinghy.HalfLength, Dinghy.HalfLength - 0.55f));

        // Metres on foot, more or less: by the stair to the other level of a boat with a hold.
        const float StairM = 3.8f;
        static float Walk(Vector3 a, Vector3 b)
        {
            if (Dinghy.SameLevel(Inside(a), Inside(b))) return Flat(a, b);
            bool down = Dinghy.Below(Inside(b));
            return Flat(a, down ? HoldRoute.StairTop : HoldRoute.StairFoot) + StairM + Flat(b, down ? HoldRoute.StairFoot : HoldRoute.StairTop);
        }
        static Vector3 Inside(Vector3 p) => new Vector3(0f, p.y, 0f);   // which level is a matter of height alone

        // ---- the body: every frame, a hand on a mouse and feet on a deck ---------------------------------------

        public IEnumerator Move()
        {
            float yawSpeed = 0f, pitchSpeed = 0f, stuckFor = 0f, sideUntil = 0f, side = 0f;
            Vector3 was = Me;
            while (!Done)
            {
                Vector3 end = goal != null ? goal() : Me, way = player.Swimming ? end : HoldRoute.Next(Me, end, jumpy), to = way - Me;
                to.y = 0f;
                bool elsewhere = !player.Swimming && !Dinghy.SameLevel(Inside(end), Inside(Me)), round = elsewhere || Flat(way, end) > 0.1f;
                bool walking = goal != null && (round || to.magnitude > within) && !player.OutCold;

                float yaw = player.Yaw, pitch = player.Pitch, wantYaw = yaw, wantPitch = Mathf.Lerp(pitch, 8f, 0.02f);
                if (look != null && !(walking && round))
                {
                    player.LookAt(look());
                    wantYaw = player.Yaw;
                    wantPitch = Mathf.Clamp(player.Pitch, -80f, 80f);
                }
                else if (walking)
                {
                    wantYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    wantPitch = !elsewhere ? 16f : Dinghy.Below(Inside(end)) ? 28f : -12f;
                }
                float drift = steady ? 0.8f : 4f, u = Time.time * 0.6f;
                wantYaw += drift * (Mathf.PerlinNoise(u, 3.7f) - 0.5f);
                wantPitch += 0.7f * drift * (Mathf.PerlinNoise(9.1f, u) - 0.5f);
                float lag = hurry ? 0.10f : 0.17f;
                player.Yaw = Mathf.SmoothDampAngle(yaw, wantYaw, ref yawSpeed, lag, 540f);
                player.Pitch = Mathf.SmoothDamp(pitch, wantPitch, ref pitchSpeed, lag, 400f);

                Vector3 room = Elbow();
                if (!walking)
                {
                    player.MoveInput = Quaternion.Euler(0f, -player.Yaw, 0f) * room * 0.7f;
                    player.RunInput = false;
                    stuckFor = 0f;
                }
                else
                {
                    Vector3 dir = (to.normalized + room * 0.8f).normalized;
                    if (Time.time < sideUntil) dir = Quaternion.Euler(0f, side, 0f) * dir;
                    player.MoveInput = Quaternion.Euler(0f, -player.Yaw, 0f) * dir * Mathf.Clamp(0.3f + to.magnitude, 0.4f, 1f);
                    player.RunInput = hurry && (round || to.magnitude > 1.8f);
                    stuckFor = Flat(Me, was) < 0.6f * Time.deltaTime ? stuckFor + Time.deltaTime : 0f;
                    if (stuckFor > 0.45f)
                    {
                        // Something in the way: round it, or over it.
                        stuckFor = 0f;
                        side = Chance(0.5f) ? 70f : -70f;
                        if (!HoldRoute.OnStair(Me)) sideUntil = Time.time + 0.5f;
                        if (Chance(0.6f)) player.Jump();
                    }
                }
                was = Me;
                yield return null;
            }
            player.MoveInput = Vector3.zero;
            player.RunInput = false;
            carry.UseHeld = false;
        }

        // A mate's back filling the view: the shuffle aside and back that anyone does to see past it.
        Vector3 Elbow()
        {
            if (carry.UseHeld || player.OutCold || player.Swimming) return Vector3.zero;
            Vector3 ahead = player.LookDirection;
            ahead.y = 0f;
            if (ahead.sqrMagnitude < 0.01f) return Vector3.zero;
            ahead.Normalize();
            Vector3 push = Vector3.zero;
            foreach (int id in session.PlayerIds)
            {
                Transform a = id == session.LocalId ? null : players.AvatarOf(id);
                if (a == null || Vitals.IsOutCold(id) || !Dinghy.SameLevel(Inside(a.position), Inside(Me))) continue;
                Vector3 d = a.position - Me;
                d.y = 0f;
                float m = d.magnitude;
                if (m > 1f || m < 0.01f || Vector3.Angle(ahead, d) > 55f) continue;
                float onTheRight = Vector3.Cross(ahead, d).y >= 0f ? 1f : -1f;
                push += (Vector3.Cross(Vector3.up, ahead) * -onTheRight - ahead * 0.6f) * (1.3f - m);
            }
            return Vector3.ClampMagnitude(push, 1f);
        }

        IEnumerator For(float seconds)
        {
            for (float end = Time.time + seconds; Time.time < end && !Done;) yield return null;
        }

        IEnumerator While(Func<bool> keep, float seconds)
        {
            for (float end = Time.time + seconds; Time.time < end && !Done && keep();) yield return null;
        }

        IEnumerator Go(Func<Vector3> to, float near, float seconds)
        {
            within = near;
            goal = () => OnDeck(to());
            jumpy = hurry && Chance(0.4f);
            if (!Dinghy.SameLevel(Inside(goal()), Inside(Me))) seconds += 6f;
            yield return While(() => !Helpless && (Flat(goal(), Me) > near || !Dinghy.SameLevel(Inside(goal()), Inside(Me))), seconds);
            goal = null;
        }

        float Off(Vector3 at) => Vector3.Angle(player.LookDirection, at - player.Eye);

        // Eyes on it until the crosshair is there (or close enough after a while: people click early too).
        IEnumerator Aim(Func<Vector3> at, float degrees, float seconds)
        {
            look = at;
            steady = true;
            yield return While(() => !Helpless && Off(at()) > degrees, seconds);
        }

        void Relax()
        {
            look = null;
            goal = null;
            steady = hurry = false;
            carry.UseHeld = false;
        }

        // ---- the head -------------------------------------------------------------------------------------------

        public IEnumerator Live()
        {
            int slams = 0;
            while (!Done)
            {
                Relax();
                if (!Sim.Sailing) { yield return null; continue; }
                var sea = SeaBursts.Instance;
                if (sea != null && sea.Slams != slams)
                {
                    // That was loud: a look at where it came in, if it was only just now.
                    slams = sea.Slams;
                    if (Time.time - sea.LastSlamAt < 2.5f && !player.OutCold && !player.Swimming)
                    {
                        // From the deck of a boat with a hold it came from down there.
                        Vector3 at = Dinghy.HasHold && !Dinghy.Below(Me) ? new Vector3(0f, Dinghy.DeckY, Boat.Current.HatchForwardZ - 1f) : sea.LastAt;
                        look = () => at;
                        yield return For(R(0.35f, 0.8f) * slow);
                        continue;
                    }
                }
                if (player.OutCold)
                {
                    look = () => Me + Vector3.up * 2.5f + Vector3.forward * 1.5f;   // flat on its back, watching the sky
                    yield return While(() => player.OutCold, 12f);
                    continue;
                }
                if (player.Swimming) { yield return SwimBack(); continue; }
                Beat now = Ramp.At(RunFlow.Instance.VoyagesDone + 1, Sim.Clock.Progress01);
                if (now != beat) { beat = now; yield return Notice(now); continue; }
                hurry = beat >= Beat.Bad || Sim.Hull.Flood01 > 0.35f;
                yield return NextThing();
                if (!Done && Chance(beat == Beat.Calm ? 0.7f : 0.25f)) yield return Glance();
                yield return null;
            }
        }

        IEnumerator Notice(Beat now)
        {
            yield return For(R(0.3f, 0.9f) * slow);
            if (AnyLeak && now != Beat.Sprint) yield break;   // hands full: it only hears it
            if (now == Beat.Sprint) look = Harbor();   // the bell: where is it
            else if (now == Beat.Bad) { float s = Chance(0.5f) ? 1f : -1f; look = () => new Vector3(s * 9f, 0.4f, Me.z + 2f); }   // what was that
            else look = Mate();
            yield return For(R(0.5f, 1.1f));
        }

        IEnumerator NextThing()
        {
            NetProp held = carry.Held;
            if (held != null && NibblerCrew.IsNibblerId(held.Id)) { yield return ThrowOver(); yield break; }
            if (NearestSleeper(out int sleeper)) { yield return BringRound(sleeper); yield break; }
            var arm = ArmAboard();
            if (arm != null && MyTurnAt(ArmRules.RailPoint(arm.Place), 0.6f)) { yield return Fight(arm); yield break; }
            int leak = MyLeak();
            if (leak >= 0 && Chance(0.7f)) { yield return Patch(leak); yield break; }   // water first, mostly
            Nibbler rogue = Rogue();
            if (rogue != null && Chance(0.75f)) { yield return Chase(rogue); yield break; }
            if (WheelWantsMe()) { yield return Steer(); yield break; }
            if (leak >= 0) { yield return Patch(leak); yield break; }
            if (Sim.Hull.Flood01 > 0.08f && !Sim.Hull.PastTheLine && Bucket() != null) { yield return Bail(beat == Beat.Calm ? 2 : 3); yield break; }
            yield return PassTheTime();
        }

        // ---- what it can see --------------------------------------------------------------------------------------

        // How many of the others on deck are nearer to it than this one, as a share of the crew: below the share, it is ours.
        bool MyTurnAt(Vector3 at, float share)
        {
            int nearer = 0, crew = 0;
            foreach (int id in session.PlayerIds)
            {
                Transform a = players.AvatarOf(id);
                if (a == null || Vitals.IsOutCold(id) || (id != session.LocalId && players.IsSwimming(id))) continue;
                crew++;
                if (id != session.LocalId && !(Helm.Instance != null && Helm.Instance.Steering == id) && Walk(a.position, at) < Walk(Me, at)) nearer++;
            }
            return nearer < Mathf.Max(1, Mathf.CeilToInt(crew * share));
        }

        bool NearestSleeper(out int id)
        {
            id = -1;
            foreach (int s in Vitals.Sleepers)
            {
                Transform a = players.AvatarOf(s);
                if (s == session.LocalId || a == null || !Dinghy.InFootprint(a.position) || !MyTurnAt(a.position, 0.4f)) continue;
                id = s;
                return true;
            }
            return false;
        }

        static ArmCrew.Arm ArmAboard()
        {
            var arms = ArmCrew.Instance;
            if (arms == null) return null;
            foreach (var a in arms.All)
            {
                ArmPhase p = arms.PhaseOf(a);
                if (p != ArmPhase.Gone && p != ArmPhase.Leaving) return a;
            }
            return null;
        }

        // The nearest Nibbler on its way to the hull or at it, or at us; close enough to notice.
        Nibbler Rogue()
        {
            Nibbler best = null;
            float bestM = beat == Beat.Calm ? 6f : 4f;
            foreach (var n in NibblerCrew.Instance.All)
            {
                if (n == null || n.Prop == null || n.Prop.Mode != PropMode.Free || n.Prop.Holder != -1) continue;
                if (n.Phase != NibblerPhase.Walking && n.Phase != NibblerPhase.WindUp && n.Phase != NibblerPhase.Lunging) continue;
                float d = Walk(n.transform.position, Me);
                if (d >= bestM || !MyTurnAt(n.transform.position, 0.5f)) continue;
                bestM = d;
                best = n;
            }
            return best;
        }

        // The nearest leak with nobody on it that nobody else is nearer to; failing that, now and then, any leak at all.
        int MyLeak()
        {
            int mine = -1, any = -1;
            float bestM = float.MaxValue;
            foreach (var s in Sim.Hull.Sites)
            {
                if (!s.Leaking) continue;
                int fixer = Sim.FixerOf(s.Id);
                if (fixer != -1 && fixer != session.LocalId) continue;
                any = s.Id;
                float d = Walk(s.LocalPos, Me);
                if (d >= bestM || !MyTurnAt(s.LocalPos, 0.3f)) continue;
                bestM = d;
                mine = s.Id;
            }
            return mine >= 0 ? mine : Chance(0.35f) ? any : -1;
        }

        NetProp Nearest(Func<NetProp, bool> which)
        {
            NetProp best = null;
            foreach (var p in props.All)
                if (p != null && p.Mode == PropMode.Free && p.Holder == -1 && Dinghy.InFootprint(p.transform.position) && which(p)
                    && (best == null || Walk(p.transform.position, Me) < Walk(best.transform.position, Me))) best = p;
            return best;
        }

        NetProp Bucket() => carry.Held != null && carry.Held.Bucket != null ? carry.Held : Nearest(p => p.Bucket != null);

        static bool Fits(NetProp p, int site) => p != null && p.Tool != null && Sim.Hull.CanApplyFix(site, ToolRules.FixFor(p.Tool.Kind));

        Func<Vector3> Mate()
        {
            Transform best = null;
            bool bestClose = false;
            foreach (int id in session.PlayerIds)
            {
                Transform a = id == session.LocalId ? null : players.AvatarOf(id);
                if (a == null) continue;
                bool close = Flat(a.position, Me) < 1.3f;   // too near to see more than a shirt
                if (best == null || (!close && (bestClose || Chance(0.4f)))) { best = a; bestClose = close; }
            }
            return best == null ? () => new Vector3(0f, 1.2f, 20f) : () => (best != null ? best.position : Me + Vector3.forward) + Vector3.up * 0.5f;
        }

        // The harbor light once it is up (RampView's, over the sprint), its lamp; before that, the horizon off the bow.
        static Func<Vector3> Harbor()
        {
            GameObject light = GameObject.Find("HarborLight");
            Transform at = light != null ? light.transform : null;
            return () => at != null && at.gameObject.activeInHierarchy ? at.position + Vector3.up * 16f : new Vector3(16f, 4f, 300f);
        }

        // ---- the hands -------------------------------------------------------------------------------------------

        // Walks up, looks, clicks; misses sometimes and clicks again.
        IEnumerator Grab(NetProp p)
        {
            if (p == null || carry.Held == p) yield break;
            if (carry.Held != null) { carry.Drop(); yield return For(0.15f); }
            Func<Vector3> at = () => p != null ? p.transform.position : Me + player.LookDirection;
            look = at;
            yield return Go(at, 1.5f, 4f);
            for (int i = 0; i < 3 && p != null && p.Holder == -1 && !Helpless; i++)
            {
                yield return Aim(at, i == 0 ? 4f : 2f, 0.9f);
                yield return For(R(0.03f, 0.15f) * slow);
                carry.TryGrab();
                yield return While(() => carry.Held == null, 0.45f);
                if (carry.Held != null) yield break;
            }
        }

        // asIs: with whatever is in hand.
        IEnumerator Patch(int site, bool asIs = false)
        {
            Vector3 hole = Sim.Hull.Sites[site].LocalPos;
            look = () => hole;                       // sees it
            yield return For(R(0.2f, 0.7f) * slow);
            if (!asIs && !Fits(carry.Held, site))
            {
                bool muddled = Chance(0.12f);        // grabs whatever tool is nearest
                NetProp tool = Nearest(p => muddled ? p.Tool != null : Fits(p, site)) ?? Nearest(p => p.Bucket == null && !NibblerCrew.IsNibblerId(p.Id) && p.Gadget == null);
                look = null;
                yield return Grab(tool);
                if (carry.Held == null || Helpless) yield break;
            }
            // Stand off it a little, toward the middle of the boat.
            Vector3 stand = hole - new Vector3(hole.x, 0f, hole.z).normalized * 0.9f;
            look = () => hole;
            yield return Go(() => stand, 0.35f, 4f);
            yield return Aim(() => hole, 8f, 0.8f);
            if (Helpless || !Sim.Hull.Sites[site].Leaking) yield break;
            carry.PressUse();
            carry.UseHeld = true;
            yield return While(() => !Helpless && Sim.Hull.Sites[site].Leaking && carry.Held != null, 11f);
            carry.UseHeld = false;
            yield return For(R(0.2f, 0.4f));
            if (Helpless) yield break;
            if (!Sim.Hull.Sites[site].Leaking) Patched++;
            else if (carry.Held != null) carry.Throw();   // the wrong thing for it
            if (carry.Held != null && Chance(0.4f)) carry.Drop();
        }

        IEnumerator Bail(int buckets)
        {
            if (carry.Held == null || carry.Held.Bucket == null) yield return Grab(Bucket());
            NetProp bucket = carry.Held;
            if (bucket == null || bucket.Bucket == null) yield break;
            for (int i = 0; i < buckets && !Helpless && carry.Held == bucket; i++)
            {
                if (bucket.Bucket.Litres <= 0f)
                {
                    if (Dinghy.HasHold && !Dinghy.Below(Me))
                    {
                        float across = Chance(0.5f) ? R(-1.5f, -0.9f) : R(0.9f, 1.5f), along = R(2.2f, 3f);
                        look = null;
                        yield return Go(() => new Vector3(across, 0f, along), 0.5f, 4f);
                    }
                    // Down at the water by its own feet, inboard, until the bucket is on the floor in it (a good 60 degrees down);
                    // the first go is sometimes short of that. No water in it after a few goes: leaves it.
                    for (int k = 0; k < 3 && bucket != null && bucket.Bucket.Litres <= 0f && !Helpless && carry.Held == bucket; k++)
                    {
                        if (!WaterToScoop) break;
                        float reach = k == 0 && Chance(0.25f) ? R(0.95f, 1.15f) : R(0.45f, 0.7f);
                        Vector3 inboard = new Vector3(-Me.x * 0.5f + R(-0.3f, 0.3f), 0f, (Me.z > 0f ? -1f : 1f) + R(-0.5f, 0.5f)).normalized;
                        Vector3 dip = new Vector3(Me.x, 0f, Me.z) + inboard * reach;
                        yield return Aim(() => dip, 6f, 0.9f);
                        yield return While(() => !Helpless && carry.Prompt != Copy.Scoop, 0.8f);
                        if (carry.Prompt != Copy.Scoop) continue;
                        yield return For(R(0.05f, 0.2f) * slow);
                        carry.PressUse();
                        yield return While(() => bucket != null && bucket.Bucket.Litres <= 0f, 0.4f);
                    }
                    if (bucket == null || bucket.Bucket.Litres <= 0f)
                    {
                        if (carry.Held == bucket && !Helpless) carry.Drop();
                        yield break;
                    }
                }
                if (Helpless || carry.Held != bucket) yield break;
                float s = Me.x >= 0f ? 1f : -1f, z = (Dinghy.HasHold ? HoldRoute.StairTop.z : Me.z) + R(-0.4f, 0.4f);
                look = () => new Vector3(s * (Dinghy.HalfBeam + 2.5f), Dinghy.DeckY + 1.5f, z);
                yield return Go(() => new Vector3(s * Dinghy.HalfBeam, Dinghy.DeckY, z), 0.7f, 2f);
                yield return While(() => !Helpless && bucket != null && !BailSync.DumpLosesWater(bucket.transform.position), 1f);
                if (Helpless || carry.Held != bucket) yield break;
                if (bucket.Bucket.Litres > 0f) { carry.PressUse(); Bailed++; }
                yield return While(() => bucket != null && bucket.Bucket.Litres > 0f, 0.35f);
                if (Rogue() != null || (MyLeak() >= 0 && Chance(0.6f))) { carry.Drop(); yield break; }
            }
        }

        // At it: picks it up to throw over the side, or punches it.
        IEnumerator Chase(Nibbler n)
        {
            if (carry.Held != null) carry.Drop();
            bool punch = Chance(0.35f);
            Func<Vector3> at = () => n != null ? n.transform.position : Me;
            look = at;
            hurry = true;
            yield return For(R(0.1f, 0.35f) * slow);
            for (float end = Time.time + 4f; Time.time < end && n != null && !Helpless && n.Phase != NibblerPhase.Overboard;)
            {
                yield return Go(at, punch ? 1.2f : 1.4f, 1.2f);
                yield return Aim(at, punch ? 12f : 5f, 0.35f);
                if (punch) { if (Fists.Local.TryPunch()) Punches++; yield return For(0.75f); if (Chance(0.4f)) yield break; }
                else
                {
                    carry.TryGrab();
                    yield return While(() => carry.Held == null, 0.4f);
                    if (carry.Held != null) { yield return ThrowOver(); yield break; }
                }
            }
        }

        IEnumerator ThrowOver()
        {
            hurry = true;
            if (Dinghy.Below(Me) && Chance(0.5f))
            {
                // Into a hole with it, if there is one going.
                int leak = MyLeak();
                if (leak >= 0) { yield return Patch(leak, asIs: true); yield break; }
            }
            float s = Me.x >= 0f ? 1f : -1f, z = (Dinghy.Below(Me) ? HoldRoute.StairTop.z : Me.z) + R(-1f, 1f);
            look = () => new Vector3(s * 8f, Dinghy.DeckY + 2.6f, z);
            yield return Go(() => new Vector3(s * Dinghy.HalfBeam, Dinghy.DeckY, z), 0.8f, 1.6f);
            yield return Aim(look, 14f, 0.7f);
            if (carry.Held == null || Helpless) yield break;
            carry.Throw();
            Thrown++;
            yield return For(R(0.5f, 1f));   // and watches it go
        }

        IEnumerator Fight(ArmCrew.Arm arm)
        {
            var arms = ArmCrew.Instance;
            float side = Me.z > ArmRules.RailPoint(arm.Place).z ? 1f : -1f;
            hurry = true;
            if (arms.PhaseOf(arm) == ArmPhase.Warning)
            {
                // The groan: looks for it, and backs off (some a little late).
                look = () => ArmRules.RailPoint(arm.Place);
                yield return For(R(0.5f, 1.3f) * slow);
                yield return Go(() => new Vector3(Me.x * 0.5f, Dinghy.DeckY, ArmRules.RailPoint(arm.Place).z + side * 2f), 0.5f, 1.5f);
                yield return While(() => !Helpless && !arms.Punchable(arm) && ArmAboard() == arm, 4f);
                yield return For(R(0.1f, 0.6f) * slow);
            }
            if (carry.Held != null) { if (Chance(0.5f)) carry.Throw(); else carry.Drop(); }
            int point = rng.Next(1, ArmRules.PunchPointCount);
            Vector3 off = new Vector3(R(-0.35f, 0.35f), 0f, side * R(0.7f, 1.25f));   // its own spot, inside a punch's reach
            look = () => ArmRules.PunchPoint(arm.Place, point);
            for (float end = Time.time + R(5f, 9f); Time.time < end && !Helpless && arms.Punchable(arm);)
            {
                yield return Go(() => ArmRules.PunchPoint(arm.Place, point) + off, 0.4f, 1.2f);
                yield return Aim(look, 12f, 0.4f);
                if (Fists.Local.TryPunch()) Punches++;
                yield return For(R(0.72f, 0.95f));
            }
        }

        // ---- the wheel -------------------------------------------------------------------------------------------

        public int Steered { get; private set; }

        bool WheelWantsMe()
        {
            var helm = Helm.Instance;
            if (!Dinghy.HasHold || helm == null || helm.Mine || Sim.Hull.Flood01 > 0.55f) return false;
            if (helm.Steering != -1) return beat >= Beat.Bad && !Dinghy.Below(Me) && Chance(0.04f);   // off them, now and then
            return MyTurnAt(Helm.Stand, 0.25f) && Chance(0.85f);
        }

        // At it for a while: eyes ahead, a look about now and then, and the sail let out when it feels like it.
        IEnumerator Steer()
        {
            var helm = Helm.Instance;
            if (carry.Held != null) { carry.Drop(); yield return For(0.2f); }
            Func<Vector3> hub = () => Boat.Current.Wheel + Vector3.up;
            hurry = beat != Beat.Calm;
            yield return Go(() => Helm.Stand, 0.35f, 5f);
            yield return Aim(hub, 12f, 0.9f);
            if (Helpless || !helm.Press()) yield break;
            Steered++;
            yield return While(() => !helm.Mine, 0.6f);
            for (float end = Time.time + R(14f, 34f); Time.time < end && !Helpless && helm.Mine;)
            {
                helm.WantFast = beat == Beat.Sprint || Chance(beat == Beat.Calm ? 0.25f : 0.4f);
                float x = R(-14f, 14f), y = R(3f, 6f);
                look = () => new Vector3(x, y, 40f);
                steady = false;
                yield return While(() => !Helpless && helm.Mine, R(1.2f, 3f));
                if (Chance(0.3f)) { look = Chance(0.5f) ? Mate() : () => new Vector3(0f, Dinghy.DeckY, 0f); yield return While(() => !Helpless && helm.Mine, R(0.5f, 1.1f)); }
                if (beat != Beat.Sprint && Sim.Hull.Flood01 > 0.6f) break;   // that is a lot of water
            }
            helm.WantFast = false;
            if (helm.Mine && !Helpless) helm.Press();
        }

        IEnumerator BringRound(int id)
        {
            Transform a = players.AvatarOf(id);
            if (a == null) yield break;
            Func<Vector3> at = () => a != null ? a.position + Vector3.up * (Carry.SailorAimAboveFeetM - 0.85f) : Me;   // an avatar's own middle is 0.85 m up
            hurry = true;
            look = at;
            yield return Go(at, 1.1f, 3.5f);
            yield return Aim(at, 10f, 0.8f);
            carry.PressUse();
            carry.UseHeld = true;
            yield return While(() => !Helpless && Vitals.IsOutCold(id), 3.5f);
            carry.UseHeld = false;
        }

        IEnumerator SwimBack()
        {
            Dunkings++;
            hurry = true;
            look = () => Dinghy.LadderOutside + Vector3.up * (0.8f + Dinghy.SeaResponse.Rides);
            goal = () => Dinghy.LadderOutside + Vector3.left * 0.2f;
            within = 0.4f;
            for (float end = Time.time + 25f; Time.time < end && player.Swimming && !Done;)
            {
                if (player.CanClimb && player.TryClimb()) break;
                yield return null;
            }
        }

        // ---- nothing on fire -------------------------------------------------------------------------------------

        IEnumerator Glance()
        {
            goal = null;
            steady = false;
            // At something: the harbor, whatever is leaking, whatever is giggling, a mate; the open sea only when all is calm.
            Nibbler near = null;
            foreach (var n in NibblerCrew.Instance.All) if (n != null && Flat(n.transform.position, Me) < 6f && Chance(0.5f)) near = n;
            if (beat == Beat.Sprint && Chance(0.25f)) look = Harbor();
            else if (near != null && Chance(0.4f)) look = () => near != null ? near.transform.position : Me + Vector3.forward;
            else if (beat == Beat.Calm && Chance(0.25f)) { Vector3 far = new Vector3(R(-12f, 12f), 1.2f, 30f); look = () => far; }
            else look = Mate();
            yield return For(R(0.3f, 0.7f));
        }

        IEnumerator PassTheTime()
        {
            NetProp crate = PassingCrate();
            int what = rng.Next(10);
            if (Hurt && FanciesADrink) yield return Drink();
            else if (crate != null && !Dinghy.Below(Me) && Chance(beat <= Beat.Busy ? 0.7f : 0.3f)) yield return Fish(crate);
            else if (beat == Beat.Sprint && !AnyLeak && Chance(0.2f)) yield return WatchForHarbor();
            else if (WaterToScoop && Bucket() != null && Chance(beat >= Beat.Bad ? 0.6f : 0.3f)) yield return Bail(beat >= Beat.Bad ? 2 : 1);
            else if (what < 2 && FanciesADrink) yield return Drink();
            else if (what >= 2 && what < 4) yield return Bother();
            else if (what >= 4 && what < 7)
            {
                // Has a look at a crack, or at wherever the giggling comes from.
                Nibbler hiding = null;
                foreach (var n in NibblerCrew.Instance.All) if (n != null && n.Phase == NibblerPhase.Hiding && Chance(0.5f)) hiding = n;
                if (hiding != null && beat == Beat.Calm && Chance(0.2f)) { yield return Chase(hiding); yield break; }
                HoleSite s = Sim.Hull.Sites[rng.Next(Sim.Hull.Sites.Count)];
                look = () => s.LocalPos;
                yield return Go(() => s.LocalPos * 0.5f, 0.6f, 2.5f);
                yield return For(R(0.3f, 0.9f));
            }
            else
            {
                // A stroll to the side and a look at the sea: ahead, back along the wake, or up at the weather once it turns.
                float x = Chance(0.5f) ? 1.4f : -1.4f, z = R(-3f, 3.4f);
                yield return Go(() => new Vector3(x, Dinghy.DeckY, z), 0.4f, 3f);
                // Down the deck at everybody, more often than out at the sea.
                Vector3 away = beat == Beat.Calm && Chance(0.4f) ? new Vector3(x * 12f, Dinghy.DeckY + 0.5f, z + 8f) : new Vector3(-x, Dinghy.DeckY + 0.4f, -z * 0.6f);
                look = () => away;
                yield return For(R(0.4f, 1.0f));
                if (Chance(0.3f)) player.Jump();
            }
        }

        // Up to the bow for a look at the harbor light coming up; a hop when it is close.
        IEnumerator WatchForHarbor()
        {
            float x = R(-0.8f, 1.4f), z = Dinghy.HalfLength - R(0.7f, 1.6f);
            look = Harbor();
            yield return Go(() => new Vector3(x, Dinghy.DeckY, z), 0.5f, 3f);
            if (Helpless) yield break;
            steady = true;
            yield return For(R(0.6f, 1.1f));
            if (Sim.Clock.Progress01 > 0.93f && Chance(0.5f)) player.Jump();
        }

        NetProp PassingCrate()
        {
            foreach (var p in SalvageCrew.Instance.All)
                if (p != null && p.Floating && Mathf.Abs(p.transform.position.x) < Dinghy.HalfBeam + 1.6f && p.transform.position.z > 0f && p.transform.position.z < 14f) return p;
            return null;
        }

        // Waits at the rail for it and snatches it out of the sea; dumps it on deck.
        IEnumerator Fish(NetProp crate)
        {
            if (carry.Held != null) carry.Drop();
            float x = Mathf.Sign(crate.transform.position.x) * Dinghy.HalfBeam;
            Func<Vector3> at = () => crate != null ? crate.transform.position : Me;
            look = at;
            for (float end = Time.time + 7f; Time.time < end && crate != null && crate.Floating && !Helpless && carry.Held == null;)
            {
                goal = () => OnDeck(new Vector3(x, Dinghy.DeckY, Mathf.Clamp(at().z, -3.5f, 3f)));
                within = 0.15f;
                if (Vector3.Distance(at(), player.Eye) < Carry.HandFloaterReachM) { carry.TryGrab(); yield return While(() => carry.Held == null, 0.35f); }
                yield return null;
            }
            goal = null;
            if (carry.Held == null) yield break;
            look = () => new Vector3(0f, Dinghy.DeckY + 0.6f, 0f);
            yield return For(R(0.5f, 0.9f));
            carry.Drop();
        }

        IEnumerator Drink()
        {
            NetProp mug = carry.Held != null && Keg.IsMugId(carry.Held.Id) ? carry.Held : Nearest(p => Keg.IsMugId(p.Id)), keg = props.ById(Keg.KegProp);
            if (!Keg.On || mug == null || keg == null || keg.Mode != PropMode.Free || keg.Holder != -1) { yield return Bother(); yield break; }
            nextDrink = Time.time + (Hurt ? R(6f, 12f) : R(50f, 90f));
            yield return Grab(mug);
            if (carry.Held != mug || Helpless) yield break;
            Func<Vector3> at = () => keg != null ? keg.transform.position : Me;
            Mug m = Vitals.MugOf(mug.Id);
            if (m != null && !m.Full)
            {
                look = at;
                yield return Go(at, 1.2f, 3f);
                yield return Aim(at, 8f, 0.8f);
                carry.PressUse();
                // Watches the tap a moment, then looks about while it runs (it only has to stay by the keg).
                float until = Time.time + Keg.FillSeconds + 0.6f;
                yield return While(() => !Helpless && m != null && !m.Full, R(0.4f, 0.9f));
                steady = false;
                if (Chance(0.6f)) look = Mate();
                else { Vector3 far = Quaternion.Euler(0f, R(-150f, 150f), 0f) * Vector3.forward * 30f + Vector3.up * R(0f, 5f); look = () => far; }
                yield return While(() => !Helpless && m != null && !m.Full, Mathf.Max(0f, until - Time.time));
            }
            look = Mate();   // cheers
            yield return For(R(0.5f, 0.9f));
            if (!Helpless) carry.PressUse();
            yield return For(0.5f);
            if (carry.Held == mug) { if (Chance(0.5f)) carry.Throw(); else carry.Drop(); }
        }

        // Up to a crewmate: a hop, or a swing that lands on nothing.
        IEnumerator Bother()
        {
            Func<Vector3> mate = Mate();
            look = mate;
            yield return Go(mate, 1.6f, 2.5f);
            if (Helpless) yield break;
            if (carry.Held == null && Chance(0.5f)) { if (Fists.Local.TryPunch()) Punches++; }
            else player.Jump();
            yield return For(R(0.4f, 0.9f));
        }
    }
}
