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
    // For a take (Sim/Take.cs) each has a part: the captain keeps to the wheel, the diver goes in after something shiny, the star is
    // the one filmed: up at the arm, and at the bow when the harbor comes.
    sealed class DeckHand
    {
        public enum Part { Any, Captain, Diver, Bailer, Star }
        readonly Part part;
        bool dived, answering;
        // Its part is up: whatever it is at is let go of (but for the part itself). For the one filmed, whenever what there is to
        // see changes.
        bool Called => part == Part.Star ? Sight() != seeing
            : !answering && (part == Part.Diver && !dived && TakeSeconds > Take.ShinyAt - 4f && TakeSeconds < Take.ShinyAt + 6f
                || part != Part.Captain && NearestSleeper(out _) || UpForTheEnd);
        // The last seconds before the harbor: nobody stays in the hold for that.
        bool UpForTheEnd => Take.On && part != Part.Star && TakeSeconds > Take.Seconds - 5f && Dinghy.Below(Me);

        // What anyone on that deck would turn to, and the one filmed has to be up for: a wave standing over the rail, the rock going
        // by, the arm, somebody going over the side after a crate, the harbor.
        enum Sights { None, Taken, Wave, Rock, Harbor, Arm, Shiny, Soon, Stuff, Bail }
        Sights seeing, sightNow;
        int sightFrame = -1, stuffed, stuffTries, bailTries;
        bool stuffing, bailing, aiming;
        float nextStuff, nextBail, guardSide, armSeenAt;
        int armSeen = -1;
        Sights Sight()
        {
            if (sightFrame == Time.frameCount) return sightNow;
            sightFrame = Time.frameCount;
            return sightNow = SightNow();
        }

        Sights SightNow()
        {
            float t = TakeSeconds;
            var sea = SeaBursts.Instance;
            if (!Dinghy.Below(Me) && Snatch.Instance != null && Snatch.Instance.Up(out _)) return Sights.Taken;
            if (sea != null && sea.Bracing && !Dinghy.Below(Me) && Wave() != null) return Sights.Wave;
            bool soon = t > Take.ShinyAt - SoonS && t < Take.ShinyAt;
            foreach (var h in Take.Holes)
            {
                if (h.Cause != TakeCause.Rock) continue;
                float seen = h.AtSeconds - Ramp.RockTellSeconds;   // the shout
                if (t > seen && t < h.AtSeconds + 2.2f) return Sights.Rock;
                soon |= t > seen - SoonS && t <= seen;
            }
            // The town: a look as it comes up, and up at the bow for the end; in between there is a boat to keep afloat.
            float left = Take.Seconds - t;
            if (left < HarborLastS || left < HarborS && left > HarborS - HarborLookS && !Dinghy.Below(Me)) return Sights.Harbor;
            if (t >= Take.ShinyAt && t < Take.ShinyAt + 4.5f) return Sights.Shiny;
            // With nothing else due for a while: one of them into a hole, below. The arm can wait that long.
            if (stuffing) return Sights.Stuff;
            // An arm only just come down is what anybody would go for; once it has had a few seconds of that, there is other work.
            var arm = ArmAboard();
            bool punchable = arm != null && ArmCrew.Instance.Punchable(arm);   // up and at the rail, not the groan before it
            if (punchable && arm.Id != armSeen) { armSeen = arm.Id; armSeenAt = Time.time; }
            bool fresh = punchable && Time.time - armSeenAt < 7f && !Dinghy.Below(Me);
            // Water over the side: it is what everybody else is at, and the sea can come down on the others meanwhile.
            if (bailing) return Sights.Bail;
            if (!soon && !fresh && !player.Swimming && !player.OutCold)
            {
                if (carry.Held != null && carry.Held.Bucket != null && carry.Held.Bucket.Litres > 0f) return Sights.Bail;   // broken off with it full
                if (Bailed < 5 && bailTries < 6 && Time.time > nextBail && (stuffTries > 0 || bailTries == 0) && WaterToScoop && Sim.Hull.Flood01 > 0.05f && QuietFor(6f, seas: false) && Bucket() != null)
                    return Sights.Bail;
            }
            if (!fresh && stuffed < 2 && stuffTries < 4 && Time.time > nextStuff && !soon && QuietFor(7f) && !player.Swimming && !player.OutCold
                && StuffLeak() >= 0 && LooseNibbler() != null) return Sights.Stuff;
            if (punchable) return Sights.Arm;
            return soon ? Sights.Soon : Sights.None;   // soon: on deck already, at nothing much
        }

        const float SoonS = 3.2f, HarborS = 13f, HarborLookS = 1.8f, HarborLastS = 4.6f;

        // Nothing to be up on deck for within that many seconds.
        static bool QuietFor(float seconds, bool seas = true)
        {
            float t = TakeSeconds, next = Take.Seconds - (t < Take.Seconds - HarborS ? HarborS : HarborLastS);
            if (Take.ShinyAt - SoonS > t) next = Mathf.Min(next, Take.ShinyAt - SoonS);
            foreach (var h in Take.Holes)
            {
                if (!seas && h.Cause == TakeCause.Sea) continue;
                float from = h.Cause == TakeCause.Rock ? h.AtSeconds - Ramp.RockTellSeconds - SoonS
                    : h.Cause == TakeCause.Sea ? h.AtSeconds - Ramp.BurstTellSeconds : float.NegativeInfinity;
                if (from > t) next = Mathf.Min(next, from);
                else if (h.Cause != TakeCause.Nibbler && h.Cause != TakeCause.Arm && h.AtSeconds + 1f > t) return false;   // still on
            }
            return next - t >= seconds;
        }

        // One of them loose in the hold, and a hole nobody has their hands on.
        Nibbler LooseNibbler()
        {
            Nibbler best = null;
            float bestM = float.MaxValue;
            foreach (var n in NibblerCrew.Instance.All)
            {
                if (n == null || n.Prop == null || n.Prop.Mode != PropMode.Free || n.Prop.Holder != -1 || !Dinghy.Below(n.transform.position)) continue;
                if (n.Phase != NibblerPhase.Hiding && n.Phase != NibblerPhase.Walking && n.Phase != NibblerPhase.WindUp && n.Phase != NibblerPhase.Lunging && n.Phase != NibblerPhase.Growling) continue;
                float d = Walk(n.transform.position, Me);
                if (d < bestM) { bestM = d; best = n; }
            }
            return best;
        }

        int StuffLeak()
        {
            int best = -1;
            float bestM = float.MaxValue;
            foreach (var s in Sim.Hull.Sites)
            {
                if (!s.Leaking || Sim.FixerOf(s.Id) != -1) continue;
                float d = Walk(s.LocalPos, Me) + (SomebodyAt(s.LocalPos) ? 6f : 0f);
                if (d < bestM) { bestM = d; best = s.Id; }
            }
            return best;
        }

        bool HoldsNibbler => carry.Held != null && NibblerCrew.IsNibblerId(carry.Held.Id);

        // Down to the nearest of them, it in both hands, and into the nearest hole with it.
        IEnumerator StuffOne()
        {
            stuffing = true;
            stuffTries++;
            hurry = true;
            if (carry.Held != null && !HoldsNibbler) { yield return PutDown(); yield return For(0.15f); }
            for (float end = Time.time + 10f; Time.time < end && !Helpless && !HoldsNibbler;)
            {
                Nibbler n = LooseNibbler();
                if (n == null) break;
                Func<Vector3> at = () => n != null ? n.transform.position : Me + player.LookDirection;
                look = at;
                yield return Go(at, 1.4f, 1.5f);
                if (Helpless || n == null || n.Prop.Holder != -1) continue;
                yield return Aim(at, 5f, 0.4f);
                carry.TryGrab();
                yield return While(() => carry.Held == null, 0.4f);
                steady = false;
            }
            for (int k = 0; k < 2 && HoldsNibbler && !Helpless; k++)
            {
                int leak = StuffLeak();
                if (leak < 0) break;
                int before = Patched;
                yield return Patch(leak, asIs: true);
                if (Patched > before) stuffed++;
            }
            stuffing = false;
            nextStuff = Time.time + 5f;
        }

        IEnumerator BailSome()
        {
            bailing = true;
            bailTries++;
            hurry = true;
            if (HoldsNibbler) { yield return ThrowOver(); hurry = true; }
            yield return Bail(2);
            bailing = false;
            nextBail = Time.time + 5f;
        }

        // In reach of an arm that is aboard: its sweep, or where it comes down.
        static bool InArmsWay(Vector3 p)
        {
            var arms = ArmCrew.Instance;
            if (arms == null) return false;
            foreach (var a in arms.All)
            {
                ArmPhase ph = arms.PhaseOf(a);
                if (ph == ArmPhase.Gone || ph == ArmPhase.Leaving) continue;
                if (ArmRules.InSweep(a.Place, p) || ArmRules.InSlamScatter(a.Place, p)) return true;
            }
            return false;
        }

        // The things themselves, as they stand in the sea.
        static Transform Wave() { var g = GameObject.Find("Wave"); return g != null ? g.transform : null; }
        static Transform Rock() { var g = GameObject.Find("SeaRock"); return g != null ? g.transform : null; }
        static float TakeSeconds => Sim.Clock.Progress01 * Take.Seconds;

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

        public DeckHand(PlayerController player, Carry carry, NetSession session, PlayerSync players, PropSync props, int seed, Part part = Part.Any)
        {
            this.part = Take.On ? part : Part.Any;
            this.player = player;
            this.carry = carry;
            this.session = session;
            this.players = players;
            this.props = props;
            rng = new System.Random(seed);
            slow = 1f + 0.4f * (float)rng.NextDouble();
            nextDrink = Time.time + (this.part == Part.Star ? 0f : R(5f, 45f));   // not the whole crew at the keg as she casts off
        }

        static SimSync Sim => SimSync.Instance;
        static CrewVitals Vitals => CrewVitals.Instance;
        Vector3 Me => player.transform.position;
        bool Helpless => player.Swimming || player.OutCold || Tumbling || Called || Done || !Sim.Sailing;
        static bool Tumbling => Tumble.Instance != null && Tumble.Instance.Mine;   // over and over: it sees no more than that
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
                // The one filmed, with a mate so close ahead that a shirt is all there is to see: eyes past them, to the nearer side.
                if (part == Part.Star && !steady && !aiming && !player.Swimming && !player.OutCold)
                {
                    float turn = 0f;
                    foreach (int id in session.PlayerIds)
                    {
                        Transform a = id == session.LocalId ? null : players.AvatarOf(id);
                        if (a == null || !Dinghy.SameLevel(Inside(a.position), Inside(Me))) continue;
                        Vector3 d = a.position - Me;
                        d.y = 0f;
                        float m = d.magnitude;
                        if (m > 1.8f || m < 0.01f) continue;
                        float off = Mathf.DeltaAngle(wantYaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);   // to the right of where it looks, if over 0
                        float fills = 34f + Mathf.Atan2(0.45f, m) * Mathf.Rad2Deg;
                        if (Mathf.Abs(off) >= fills) continue;
                        if (guardSide == 0f || Mathf.Abs(off) > 14f) guardSide = off >= 0f ? -1f : 1f;   // and not back and forth past them
                        float by = (fills - Mathf.Abs(off)) * Mathf.Clamp01((1.8f - m) / 0.4f);
                        if (by > Mathf.Abs(turn)) turn = guardSide * by;
                    }
                    if (turn == 0f) guardSide = 0f;
                    wantYaw += turn;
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
                if (m > 1.5f || m < 0.01f || Vector3.Angle(ahead, d) > 50f) continue;
                float onTheRight = Vector3.Cross(ahead, d).y >= 0f ? 1f : -1f;
                push += (Vector3.Cross(Vector3.up, ahead) * -onTheRight - ahead * 0.6f) * (1.8f - m);
            }
            return Vector3.ClampMagnitude(push, 1f);
        }

        // From there, is a mate close in front of it: all there would be to see that way is a shirt.
        bool Blocked(Vector3 from, Vector3 at, float within, float degrees, float beside = 0.5f)
        {
            Vector3 ahead = at - from;
            ahead.y = 0f;
            foreach (int id in session.PlayerIds)
            {
                Transform a = id == session.LocalId ? null : players.AvatarOf(id);
                if (a == null || !Dinghy.SameLevel(Inside(a.position), Inside(from))) continue;
                Vector3 d = a.position - from;
                d.y = 0f;
                float m = d.magnitude;
                if (m < beside || (m < within && ahead.sqrMagnitude > 0.01f && Vector3.Angle(ahead, d) < degrees)) return true;
            }
            return false;
        }

        // Where to stand that far from it and see it: the usual side if nobody is in the way there, else round it either way.
        static readonly float[] Round = { 0f, 55f, -55f, 110f, -110f, 180f };
        Vector3 ClearOf(Vector3 at, Vector3 usual, float reach)
        {
            Vector3 flat = at, dir = usual - flat;   // on the level it is on
            dir.y = 0f;
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.back;
            foreach (float turn in Round)
            {
                Vector3 spot = flat + Quaternion.Euler(0f, turn, 0f) * dir * reach, on = OnDeck(spot);
                if (Flat(on, spot) < 0.3f && !Blocked(on, flat, 1.5f, 45f, 0.8f)) return on;
            }
            return OnDeck(flat + dir * reach);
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
            aiming = true;
            yield return While(() => !Helpless && Off(at()) > degrees, seconds);
            aiming = false;
        }

        void Relax()
        {
            look = null;
            goal = null;
            steady = hurry = aiming = false;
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
                if (Tumbling) { yield return While(() => Tumbling, 3f); continue; }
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
            if (now == Beat.Sprint) look = Town();   // the bell: where is it
            else if (now == Beat.Bad) { float s = Chance(0.5f) ? 1f : -1f; look = () => new Vector3(s * 9f, 0.4f, Me.z + 2f); }   // what was that
            else look = Mate();
            yield return For(AnyLeak ? R(0.35f, 0.6f) : R(0.5f, 1.1f));
        }

        IEnumerator NextThing()
        {
            if (Called) { yield return AnswerTheCall(); yield break; }
            NetProp held = carry.Held;
            if (held != null && NibblerCrew.IsNibblerId(held.Id)) { yield return ThrowOver(); yield break; }
            if (part == Part.Captain && Dinghy.HasHold && Helm.Instance != null && !Helm.Instance.Mine) { yield return Steer(); yield break; }
            if (NearestSleeper(out int sleeper)) { yield return BringRound(sleeper); yield break; }
            if ((part == Part.Bailer || part == Part.Diver && Chance(0.4f)) && Sim.Hull.Flood01 > 0.05f && WaterToScoop && Bucket() != null) { yield return Bail(3); yield break; }
            var arm = ArmAboard();
            if (arm != null && part == Part.Star && ArmCrew.Instance.Punchable(arm)) { yield return Fight(arm); yield break; }
            if (arm != null && MyTurnAt(ArmRules.RailPoint(arm.Place), 0.5f)) { yield return Fight(arm); yield break; }
            int leak = MyLeak();
            Nibbler rogue = Rogue();
            // The one filmed, below, with a hole going and one of them in reach: that one goes in the hole.
            if (part == Part.Star && leak >= 0 && rogue != null && Dinghy.Below(Me) && Dinghy.Below(rogue.transform.position)) { yield return Chase(rogue); yield break; }
            if (leak >= 0 && Chance(0.7f)) { yield return Patch(leak); yield break; }   // water first, mostly
            if (rogue != null && Chance(0.75f)) { yield return Chase(rogue); yield break; }
            if (part != Part.Star && WheelWantsMe()) { yield return Steer(); yield break; }   // the one filmed: two backs at the wheel
            if (leak >= 0) { yield return Patch(leak); yield break; }
            if (Sim.Hull.Flood01 > 0.08f && !Sim.Hull.PastTheLine && Bucket() != null) { yield return Bail(beat == Beat.Calm ? 2 : 3); yield break; }
            yield return PassTheTime();
        }

        // ---- what it can see --------------------------------------------------------------------------------------

        // How many of the others on deck are nearer to it than this one, as a share of the crew: below the share, it is ours.
        // (free: a mate with its hands on a hole does not count, it is not coming.)
        bool MyTurnAt(Vector3 at, float share, bool free = false)
        {
            int nearer = 0, crew = 0;
            foreach (int id in session.PlayerIds)
            {
                Transform a = players.AvatarOf(id);
                if (a == null || Vitals.IsOutCold(id) || (id != session.LocalId && players.IsSwimming(id))) continue;
                crew++;
                if (id != session.LocalId && !(Helm.Instance != null && Helm.Instance.Steering == id) && !(free && Mending(id)) && Walk(a.position, at) < Walk(Me, at)) nearer++;
            }
            return nearer < Mathf.Max(1, Mathf.CeilToInt(crew * share));
        }

        static bool Mending(int id)
        {
            foreach (var s in Sim.Hull.Sites) if (s.Leaking && Sim.FixerOf(s.Id) == id) return true;
            return false;
        }

        // A mate already standing over it.
        bool SomebodyAt(Vector3 at)
        {
            foreach (int id in session.PlayerIds)
            {
                Transform a = id == session.LocalId ? null : players.AvatarOf(id);
                if (a != null && !Vitals.IsOutCold(id) && Dinghy.SameLevel(Inside(a.position), Inside(at)) && Flat(a.position, at) < 1.7f) return true;
            }
            return false;
        }

        bool NearestSleeper(out int id)
        {
            id = -1;
            foreach (int s in Vitals.Sleepers)
            {
                Transform a = players.AvatarOf(s);
                if (s == session.LocalId || a == null || !Dinghy.InFootprint(a.position) || !MyTurnAt(a.position, 0.5f, true)) continue;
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

        // The nearest leak with nobody on it that no free hand is nearer to: one hand to a leak, the rest have the water to bail.
        // Failing that, now and then, a leak nobody is standing over.
        int MyLeak()
        {
            int mine = -1, any = -1;
            float bestM = float.MaxValue;
            foreach (var s in Sim.Hull.Sites)
            {
                if (!s.Leaking) continue;
                int fixer = Sim.FixerOf(s.Id);
                if (fixer != -1 && fixer != session.LocalId) continue;
                if (!SomebodyAt(s.LocalPos)) any = s.Id;
                float d = Walk(s.LocalPos, Me);
                if (d >= bestM || !MyTurnAt(s.LocalPos, 0.25f, true)) continue;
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
                bool close = Flat(a.position, Me) < 2.2f;   // too near to see more than a shirt
                if (best == null || (!close && (bestClose || Chance(0.4f)))) { best = a; bestClose = close; }
            }
            // Everybody on top of it: down the deck instead, the long way.
            if (best == null || bestClose) { Vector3 along = new Vector3(-Me.x * 0.5f, 0.5f, Me.z > 0f ? 1f - Dinghy.HalfLength : Dinghy.HalfLength - 1f); return () => along; }
            return () => (best != null ? best.position : Me + Vector3.forward) + Vector3.up * 0.5f;
        }

        // Whatever is loudest: the arm, where a sea has just come in, a Nibbler close by, or a mate.
        Func<Vector3> Commotion()
        {
            var arm = ArmAboard();
            if (arm != null && !Dinghy.Below(Me) && Chance(0.6f)) { var place = arm.Place; return () => ArmRules.PunchPoint(place, 1) + Vector3.up * 0.6f; }
            var sea = SeaBursts.Instance;
            if (sea != null && Time.time - sea.LastSlamAt < 1.5f) { Vector3 at = sea.LastAt + Vector3.up * 0.4f; return () => at; }
            foreach (var n in NibblerCrew.Instance.All) if (n != null && Flat(n.transform.position, Me) < 5f && Chance(0.4f)) { Vector3 at = n.transform.position; return () => n != null ? n.transform.position : at; }
            return Mate();
        }

        // For the one filmed: whatever there is to see on this level, the worst of it first, and not the same thing twice running.
        // Never the open sea: every look is at somebody or something in trouble.
        object lastTrouble;
        Func<Vector3> Trouble()
        {
            object what = null;
            Func<Vector3> best = null;
            float most = float.NegativeInfinity;
            void Try(object key, float worth, Func<Vector3> at)
            {
                Vector3 p = at();
                float m = Flat(p, Me);
                if (m < 1.4f || !Dinghy.SameLevel(Inside(p), Inside(Me)) || Blocked(Me, p, Mathf.Min(1.8f, m - 0.3f), 25f, 0f)) return;
                worth += R(0f, 1f) - (Equals(key, lastTrouble) ? 2f : 0f);
                if (worth <= most) return;
                most = worth;
                what = key;
                best = at;
            }
            var arm = ArmAboard();
            if (arm != null) { int place = arm.Place; Try(arm, 3f, () => ArmRules.RailPoint(place) + Vector3.up * 0.7f); }
            foreach (int id in session.PlayerIds)
            {
                Transform a = id == session.LocalId ? null : players.AvatarOf(id);
                if (a == null || players.IsSwimming(id)) continue;
                float worth = Vitals.IsOutCold(id) ? 3f : Helm.Instance != null && Helm.Instance.Steering == id ? 0.5f : players.HeldPropOf(id) >= 0 ? 2f : 1.2f;
                Try(id, worth, () => a != null ? a.position + Vector3.up * 0.3f : Me + Vector3.forward);
            }
            foreach (var n in NibblerCrew.Instance.All)
                if (n != null && n.Phase != NibblerPhase.Overboard) Try(n, n.Phase == NibblerPhase.Hiding ? 0.6f : 2.2f, () => n != null ? n.transform.position : Me + Vector3.forward);
            if (Dinghy.Below(Me)) foreach (var s in Sim.Hull.Sites) if (s.Leaking) { Vector3 at = s.LocalPos + Vector3.up * 0.3f; Try(s.Id + 100, 1.5f, () => at); }
            lastTrouble = what;
            return best ?? Mate();
        }

        static bool HarborUp => Harbor.Instance != null && Harbor.Instance.InSight;

        // The harbor town once it is up, over the sprint; before that, the horizon off the bow.
        static Func<Vector3> Town() => () => new Vector3(0f, 6f, HarborUp ? Harbor.Instance.QuayZ + 8f : 300f);

        // ---- the hands -------------------------------------------------------------------------------------------

        // Puts it down on the deck: at the rail it is out over the sea, and let go there it is gone (that is how a crew ran out of
        // buckets on film).
        IEnumerator PutDown()
        {
            NetProp held = carry.Held;
            if (held == null) yield break;
            Vector3 p = held.transform.position;
            if (Mathf.Abs(p.x) > Dinghy.HalfBeam - 0.35f || Mathf.Abs(p.z) > Dinghy.HalfLength - 0.35f)
            {
                Vector3 inboard = new Vector3(Me.x * 0.2f, Me.y, Me.z * 0.8f);
                look = () => inboard;
                yield return While(() => !Helpless && carry.Held == held
                    && (Mathf.Abs(held.transform.position.x) > Dinghy.HalfBeam - 0.35f || Mathf.Abs(held.transform.position.z) > Dinghy.HalfLength - 0.35f), 0.8f);
            }
            if (carry.Held == held) carry.Drop();
        }

        // Walks up, looks, clicks; misses sometimes and clicks again.
        IEnumerator Grab(NetProp p)
        {
            if (p == null || carry.Held == p) yield break;
            if (carry.Held != null) { yield return PutDown(); yield return For(0.15f); }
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

        // asIs: with whatever is in hand. again: the first thing did not fit.
        IEnumerator Patch(int site, bool asIs = false, bool again = false)
        {
            Vector3 hole = Sim.Hull.Sites[site].LocalPos;
            look = () => hole;                       // sees it
            yield return For(R(0.2f, 0.7f) * slow);
            if (!asIs && !Fits(carry.Held, site))
            {
                bool muddled = !again && Chance(0.12f);        // grabs whatever tool is nearest
                NetProp tool = Nearest(p => muddled ? p.Tool != null : Fits(p, site)) ?? Nearest(p => p.Bucket == null && !NibblerCrew.IsNibblerId(p.Id) && p.Gadget == null);
                look = null;
                yield return Grab(tool);
                if (carry.Held == null || Helpless) yield break;
            }
            // Somebody got to it first: lend a hand half the time, from across it where they are not in the way, else leave them to it.
            int first = Sim.FixerOf(site);
            bool theirs = first != -1 && first != session.LocalId;
            if (theirs && (part == Part.Star || Chance(0.5f))) yield break;   // the one filmed: a back would be all there is to see
            Transform them = theirs ? players.AvatarOf(first) : null;
            // Stand off it a little, toward the middle of the boat, where nobody is in the way.
            Vector3 stand = them != null ? ClearOf(hole, 2f * hole - them.position, 1.45f) : ClearOf(hole, hole - new Vector3(hole.x, 0f, hole.z).normalized, 1.0f);
            if (theirs && (Blocked(stand, hole, 1.5f, 45f) || (them != null && Flat(stand, them.position) < 1.5f))) yield break;
            look = () => hole;
            // To the spot; or, held up on the way, wherever it can already be reached and seen from.
            within = 0.3f;
            goal = () => stand;
            float setOff = Time.time;
            yield return While(() => !Helpless && Flat(stand, Me) > 0.3f
                && !(!theirs && Time.time - setOff > 1.2f && Flat(hole, Me) < 1.4f && !Blocked(Me, hole, 1.2f, 40f)), 4f);
            goal = null;
            if (theirs && Flat(stand, Me) > 0.7f) yield break;
            yield return Aim(() => hole, 8f, 0.8f);
            if (Helpless || !Sim.Hull.Sites[site].Leaking) yield break;
            carry.PressUse();
            carry.UseHeld = true;
            float crowded = 0f, pressed = Time.time, lookUp = Time.time + R(0.7f, 1.4f), lookBack = float.PositiveInfinity;
            int shuffles = 0;
            bool gaveWay = false, outgrown = false, junk = carry.Held != null && carry.Held.Tool == null;
            for (float end = Time.time + 11f; Time.time < end && !Helpless && Sim.Hull.Sites[site].Leaking && carry.Held != null && !Done;)
            {
                if (junk && Time.time - pressed > 0.7f) break;   // jammed in at once, or it will not go
                // The hole does not take what is in its hands, or grew too big for it under them: a moment to see that, then something else.
                int at = Sim.FixerOf(site);
                if (!junk && (at == -1 || at == session.LocalId) && !Fits(carry.Held, site))
                {
                    yield return For(R(0.3f, 0.7f) * slow);
                    outgrown = !Helpless && Sim.Hull.Sites[site].Leaking && !Fits(carry.Held, site);
                    break;
                }
                // Hands on it, eyes up now and then, as anyone does who hears all that: the hold only needs it in reach.
                if (Time.time > lookUp && !junk)
                {
                    lookUp = Time.time + R(1.6f, 2.8f);
                    look = Commotion();
                    lookBack = Time.time + R(0.45f, 0.9f);
                }
                else if (Time.time > lookBack) { lookBack = float.PositiveInfinity; look = () => hole; }
                // A back in front of it: a step round, still at it (it only has to stay in reach); a helper twice crowded goes.
                crowded = Blocked(Me, hole, 1.2f, 40f) ? crowded + Time.deltaTime : 0f;
                if (crowded > 0.5f)
                {
                    int fixer = Sim.FixerOf(site);
                    if (shuffles >= 2 || (shuffles >= 1 && fixer != -1 && fixer != session.LocalId)) { gaveWay = true; break; }
                    shuffles++;
                    crowded = 0f;
                    Vector3 to = ClearOf(hole, Me, 1.1f);
                    within = 0.25f;
                    goal = () => to;
                }
                yield return null;
            }
            goal = null;
            carry.UseHeld = false;
            yield return For(R(0.2f, 0.4f));
            if (Helpless) yield break;
            if (outgrown)
            {
                if (carry.Held != null) carry.Throw();   // useless, away with it
                yield return For(0.2f);
                if (!again) yield return Patch(site, again: true);
                yield break;
            }
            if (!Sim.Hull.Sites[site].Leaking) Patched++;
            else if (carry.Held != null && !gaveWay) carry.Throw();   // the wrong thing for it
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
                        // Not at somebody's feet: the other way along the deck, or straight across.
                        for (int turn = 0; turn < 2 && Blocked(Me, dip, 1.7f, 45f); turn++)
                            dip = new Vector3(Me.x, 0f, Me.z) + (turn == 0 ? new Vector3(inboard.x, 0f, -inboard.z) : new Vector3(-Mathf.Sign(Me.x + 0.01f), 0f, 0f)) * reach;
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
                if (part != Part.Star && part != Part.Bailer && (Rogue() != null || (MyLeak() >= 0 && Chance(0.6f)))) { yield return PutDown(); yield break; }
            }
        }

        // At it: picks it up to throw over the side, or punches it.
        IEnumerator Chase(Nibbler n)
        {
            if (carry.Held != null) yield return PutDown();
            bool punch = !(part == Part.Star && Dinghy.Below(Me)) && Chance(Take.On ? 0.15f : 0.35f);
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
            if (Dinghy.Below(Me) && Chance(Take.On ? 0.9f : 0.5f))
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

        // Round the arm, fore or aft of one of its punch points: wherever the others are furthest off, the nearer the better.
        Vector3 RoomAt(ArmCrew.Arm arm, out int point)
        {
            float best = float.NegativeInfinity;
            Vector3 bestOff = new Vector3(0f, 0f, 1f);
            point = 1;
            for (int i = 1; i < ArmRules.PunchPointCount; i++)
                for (int k = 0; k < 2; k++)
                {
                    Vector3 hit = ArmRules.PunchPoint(arm.Place, i), off = new Vector3(R(-0.3f, 0.3f), 0f, (k == 0 ? 1f : -1f) * R(0.85f, 1.2f));
                    Vector3 spot = OnDeck(hit + off);
                    if (Flat(spot, hit + off) > 0.3f) continue;
                    float room = 4f;
                    foreach (int id in session.PlayerIds)
                    {
                        Transform a = id == session.LocalId ? null : players.AvatarOf(id);
                        if (a != null && Dinghy.SameLevel(Inside(a.position), Inside(spot))) room = Mathf.Min(room, Flat(a.position, spot));
                    }
                    room -= 0.2f * Flat(spot, Me);
                    if (room <= best) continue;
                    best = room;
                    bestOff = off;
                    point = i;
                }
            return bestOff;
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
            if (carry.Held != null) yield return PutDown();
            // Its own spot, inside a punch's reach, where there is room; and round to another when somebody crowds in.
            Vector3 off = RoomAt(arm, out int point);
            look = () => ArmRules.PunchPoint(arm.Place, point);
            int swings = 0;
            for (float end = Time.time + R(5f, 9f); Time.time < end && !Helpless && arms.Punchable(arm);)
            {
                if (Blocked(Me, ArmRules.PunchPoint(arm.Place, point), 1.6f, 45f, 0.9f)) off = RoomAt(arm, out point);
                yield return Go(() => ArmRules.PunchPoint(arm.Place, point) + off, 0.4f, 1.2f);
                yield return Aim(look, 12f, 0.4f);
                if (Fists.Local.TryPunch()) Punches++;
                if (part == Part.Star && ++swings % 2 == 0)
                {
                    // Between two swings, up and round at the rest of it: not a minute of deck boards.
                    look = Trouble();
                    yield return While(() => !Helpless, R(0.8f, 1.1f));
                    look = () => ArmRules.PunchPoint(arm.Place, point);
                }
                else yield return For(R(0.72f, 0.95f));
            }
        }

        // ---- the wheel -------------------------------------------------------------------------------------------

        public int Steered { get; private set; }

        bool WheelWantsMe()
        {
            var helm = Helm.Instance;
            if (!Dinghy.HasHold || helm == null || helm.Mine || Sim.Hull.Flood01 > 0.55f) return false;
            if (Take.On) return helm.Steering == -1 && MyTurnAt(Helm.Stand, 0.25f) && Chance(0.1f);   // it is the captain's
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
            // At it the moment it is in reach and in view: whoever is standing in the way need not be got past.
            look = hub;
            within = 0.35f;
            goal = () => OnDeck(Helm.Stand);
            yield return While(() => !Helpless && !helm.CanTake, 5f);
            goal = null;
            if (!helm.CanTake) yield return Aim(hub, 12f, 0.9f);
            if (Helpless || !helm.Press()) yield break;
            Steered++;
            yield return While(() => !helm.Mine, 0.6f);
            for (float end = Time.time + (part == Part.Captain ? Take.Seconds : R(14f, 34f)); Time.time < end && !Helpless && helm.Mine;)
            {
                helm.WantFast = beat == Beat.Sprint || part == Part.Captain && TakeSeconds >= Take.FullSailAt || part != Part.Captain && Chance(beat == Beat.Calm ? 0.25f : 0.4f);
                float x = R(-14f, 14f), y = R(3f, 6f);
                look = () => new Vector3(x, y, 40f);
                steady = false;
                yield return While(() => !Helpless && helm.Mine, R(1.2f, 3f));
                if (Chance(0.3f)) { look = Chance(0.5f) ? Mate() : () => new Vector3(0f, Dinghy.DeckY, 0f); yield return While(() => !Helpless && helm.Mine, R(0.5f, 1.1f)); }
                beat = Ramp.At(RunFlow.Instance.VoyagesDone + 1, Sim.Clock.Progress01);
                if (part != Part.Captain && beat != Beat.Sprint && Sim.Hull.Flood01 > 0.6f) break;   // that is a lot of water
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
            Vector3 beside = ClearOf(a.position, Me, 1.1f);
            yield return Go(() => beside, 0.4f, 3.5f);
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
            // Round the hull to the ladder's side, by whichever end is the shorter swim: straight at it is a face full of planks.
            float side = Dinghy.LadderOutside.x < 0f ? -1f : 1f, off = Dinghy.HalfBeam + 1.4f, past = Dinghy.HalfLength + 1.4f;
            float byBow = (past - Me.z) + (past - Dinghy.LadderOutside.z), byStern = (Me.z + past) + (Dinghy.LadderOutside.z + past);
            float endZ = byBow < byStern ? past : -past;
            Func<Vector3> to = () =>
            {
                Vector3 me = Me;
                if (me.x * side > Dinghy.HalfBeam + 0.5f && Mathf.Abs(me.z) < past + 0.6f) return Dinghy.LadderOutside + Vector3.right * side * 0.2f;
                if (Mathf.Abs(me.z) < past - 0.4f) return new Vector3(Mathf.Abs(me.x) > Dinghy.HalfBeam + 0.5f ? Mathf.Sign(me.x) * off : -side * off, 0f, endZ);   // along it
                return new Vector3(side * off, 0f, endZ);   // across the end
            };
            look = () =>
            {
                Vector3 next = to();
                bool home = Flat(next, Dinghy.LadderOutside) < 0.5f;
                return home ? Dinghy.LadderOutside + Vector3.up * (2.4f + Dinghy.SeaResponse.Rides)   // up at the rail and the others, not at the planks
                    : new Vector3(next.x, 1.1f, next.z) + (next - Me).normalized * 3f;
            };
            goal = to;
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
            if (part == Part.Star) { look = Trouble(); yield return While(() => !Helpless, R(0.7f, 1.0f)); yield break; }
            // At something: the harbor, whatever is leaking, whatever is giggling, a mate; the open sea only when all is calm.
            Nibbler near = null;
            foreach (var n in NibblerCrew.Instance.All) if (n != null && Flat(n.transform.position, Me) < 6f && Chance(0.5f)) near = n;
            if (beat == Beat.Sprint && HarborUp && Chance(0.3f)) look = Town();
            else if (near != null && Chance(0.4f)) look = () => near != null ? near.transform.position : Me + Vector3.forward;
            else if (beat == Beat.Calm && Chance(0.25f)) { Vector3 far = new Vector3(R(-12f, 12f), 1.2f, 30f); look = () => far; }
            else look = Mate();
            yield return For(R(0.3f, 0.7f));
        }

        IEnumerator PassTheTime()
        {
            NetProp crate = PassingCrate();
            int what = rng.Next(10);
            if (part == Part.Star && FanciesADrink && TakeSeconds < 4f) yield return Drink();   // a cheery start, and the first leak comes over the mug
            else if (Hurt && FanciesADrink) yield return Drink();
            else if (crate != null && !Dinghy.Below(Me) && !AnyLeak && Chance(beat <= Beat.Busy ? 0.7f : 0.3f)) yield return Fish(crate);
            else if (beat == Beat.Sprint && !AnyLeak && HarborUp && Chance(0.2f)) yield return WatchForHarbor();
            else if (WaterToScoop && Bucket() != null && Chance(beat >= Beat.Bad ? 0.6f : 0.3f)) yield return Bail(beat >= Beat.Bad ? 2 : 1);
            else if (what < 2 && FanciesADrink) yield return Drink();
            else if (what >= 2 && what < 4 && part != Part.Star) yield return Bother();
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
            else yield return Stroll();
        }

        // A stroll to the side and a look at the sea: ahead, back along the wake, or up at the weather once it turns.
        IEnumerator Stroll()
        {
            float x = Chance(0.5f) ? 1.4f : -1.4f, z = R(-3f, 3.4f);
            look = null;
            yield return Go(() => new Vector3(x, Dinghy.DeckY, z), 0.4f, 3f);
            // Down the deck at everybody, more often than out at the sea.
            Vector3 away = beat == Beat.Calm && Chance(0.4f) ? new Vector3(x * 12f, Dinghy.DeckY + 0.5f, z + 8f) : new Vector3(-x, Dinghy.DeckY + 0.4f, -z * 0.6f);
            if (part == Part.Star) look = Trouble(); else look = () => away;
            yield return While(() => !Helpless, part == Part.Star ? R(0.8f, 1.3f) : R(0.4f, 1.0f));
            if (!Helpless && Chance(0.3f)) player.Jump();
        }

        // Up to the bow for a look at the harbor light coming up; a hop when it is close.
        IEnumerator WatchForHarbor()
        {
            float x = R(-0.8f, 1.4f), z = Dinghy.HalfLength - R(0.7f, 1.6f);
            // Where it stands already, if that is the bow; and not behind a mate's back.
            if (!Dinghy.Below(Me) && Me.z > Dinghy.HalfLength - 1.9f) { x = Me.x; z = Me.z; }
            for (int k = 0; k < 8 && (Blocked(new Vector3(x, Dinghy.DeckY, z), new Vector3(x, Dinghy.DeckY, z + 30f), 2.6f, 40f, 0.9f)
                || InArmsWay(new Vector3(x, Dinghy.DeckY, z))); k++)
            {
                x = k < 4 ? R(-1.6f, 1.6f) : R(-0.3f, 0.3f);   // the middle is out of either rail's reach
                z = Dinghy.HalfLength - (k < 6 ? R(0.7f, 1.6f) : R(1.6f, 2.6f));
            }
            look = Town();
            yield return Go(() => new Vector3(x, Dinghy.DeckY, z), 0.5f, 3f);
            if (Helpless) yield break;
            steady = part != Part.Star;
            yield return For(R(0.6f, 1.1f));
            if (Sim.Clock.Progress01 > 0.93f && Chance(0.5f)) player.Jump();
        }

        NetProp PassingCrate(float ahead = 6f)
        {
            foreach (var p in SalvageCrew.Instance.All)
                if (p != null && p.Floating && Mathf.Abs(p.transform.position.x) < Dinghy.HalfBeam + 1.6f && p.transform.position.z > -1f && p.transform.position.z < ahead) return p;
            return null;
        }

        IEnumerator AnswerTheCall()
        {
            answering = true;
            if (part == Part.Star)
            {
                seeing = Sight();
                hurry = true;
                if (seeing == Sights.Taken)
                {
                    // It has one of them: eyes up on them until they are flung, from a step or two back.
                    Snatch.Instance.Up(out int id);
                    Transform who = players.AvatarOf(id);
                    Vector3 last = Me + Vector3.forward;
                    look = () => (who != null ? last = who.position : last) + Vector3.up * 0.2f;
                    if (Flat(last = look(), Me) < 2.4f)
                    {
                        Vector3 back = Me - last;
                        back.y = 0f;
                        back = OnDeck(Me + (back.sqrMagnitude > 0.01f ? back.normalized : Vector3.back) * 1.6f);
                        goal = () => back;
                        within = 0.4f;
                    }
                    yield return While(() => !Helpless, Snatch.HoldSeconds + 1f);
                    goal = null;
                    yield return While(() => !player.OutCold && !player.Swimming && !Tumbling, 0.7f);   // and where they come down
                }
                else if (seeing == Sights.Wave)
                {
                    // It stands over the rail: eyes on it until it has come down.
                    Transform wave = Wave();
                    Vector3 last = wave != null ? wave.position : Me + Vector3.right * 3f;
                    look = () => (wave != null ? last = wave.position : last) + Vector3.up * 2.4f;
                    // A back between it and them: a step to the side that is clear.
                    if (Blocked(Me, last, 2.2f, 40f, 0.9f))
                    {
                        Vector3 across = Vector3.Cross(Vector3.up, last - Me);
                        across.y = 0f;
                        across = across.normalized * 1.5f;
                        Vector3 here = Me, spot = OnDeck(here + across);
                        if (Blocked(spot, last, 2.2f, 40f, 0.9f) || Flat(spot, here) < 1f) spot = OnDeck(here - across);
                        yield return Go(() => spot, 0.4f, 1.2f);
                    }
                    yield return While(() => !Helpless, Ramp.BurstTellSeconds + 0.8f);
                }
                else if (seeing == Sights.Rock)
                {
                    // Up, to the side it goes by on, and eyes on it all the way past.
                    Transform rock = null;
                    look = () =>
                    {
                        if (rock == null) rock = Rock();
                        return rock != null ? rock.position + Vector3.up * 1.5f : new Vector3(Dinghy.HalfBeam + 2.4f, Dinghy.DeckY, 24f);
                    };
                    float z = Dinghy.Below(Me) ? R(-3.2f, -2.4f) : Mathf.Clamp(Me.z, -3f, 3f);
                    if (Dinghy.Below(Me) || Me.x < 0.7f) yield return Go(() => new Vector3(Dinghy.HalfBeam - 1f, Dinghy.DeckY, z), 0.5f, 3f);
                    yield return While(() => !Helpless, 8f);
                }
                else if (seeing == Sights.Arm)
                {
                    var arm = ArmAboard();
                    if (arm != null) yield return Fight(arm);
                }
                else if (seeing == Sights.Stuff) yield return StuffOne();
                else if (seeing == Sights.Bail) yield return BailSome();
                else if (seeing == Sights.Shiny)
                {
                    // Somebody is going in after that: from a few steps back along the same rail, the crate and whoever it is.
                    // From across the hatch (the ladder comes up on their side): the crate, then whoever is in after it.
                    // Whoever is at that rail for it; in the water, the rail they went over (the hull hides the rest from here).
                    NetProp crate = null;
                    Vector3 was = new Vector3(-Dinghy.HalfBeam - 1.2f, 0f, 6f);   // where they turn up (RunScenarios.Takes)
                    look = () =>
                    {
                        if (crate == null) crate = PassingCrate(16f);
                        if (crate != null) was = crate.transform.position;
                        Vector3 at = was;
                        float nearest = 2.2f;
                        foreach (int id in session.PlayerIds)
                        {
                            Transform a = id == session.LocalId ? null : players.AvatarOf(id);
                            if (a == null) continue;
                            if (players.IsSwimming(id)) { at = a.position; break; }
                            float m = Flat(a.position, new Vector3(Mathf.Sign(was.x) * Dinghy.HalfBeam, 0f, 1f));
                            if (!Dinghy.Below(a.position) && m < nearest) { nearest = m; at = a.position + Vector3.up * 1.1f; }
                        }
                        if (Mathf.Abs(at.x) > Dinghy.HalfBeam - 0.2f && at.y < Dinghy.Gunwale) at = new Vector3(at.x, Dinghy.Gunwale + 0.35f, Mathf.Clamp(at.z, -Dinghy.HalfLength, Dinghy.HalfLength));
                        return at;
                    };
                    yield return Go(() => new Vector3(-Mathf.Sign(was.x) * 1.15f, Dinghy.DeckY, 0.2f), 0.5f, 3f);
                    yield return While(() => !Helpless, 9f);
                }
                else if (seeing == Sights.Soon)
                {
                    while (!Helpless) yield return Stroll();
                }
                else if (seeing == Sights.Harbor)
                {
                    yield return WatchForHarbor();
                    if (Chance(0.6f)) { look = Commotion(); yield return For(R(0.4f, 0.8f)); }
                }
                seeing = Sights.None;
            }
            else if (part != Part.Captain && NearestSleeper(out int sleeper)) yield return BringRound(sleeper);
            else if (UpForTheEnd)
            {
                look = null;
                hurry = true;
                float x = R(-1f, 1f);
                yield return Go(() => new Vector3(x, Dinghy.DeckY, 3.2f), 0.8f, 5f);
                look = Town();
                yield return For(0.6f);
            }
            else if (TakeSeconds >= Take.ShinyAt && PassingCrate(10f) != null) yield return GoInAfter(PassingCrate(10f));
            else
            {
                // Up at the port rail, looking ahead.
                Vector3 off = new Vector3(-Dinghy.HalfBeam - 2f, 1.5f, 14f);
                look = () => off;
                yield return Go(() => new Vector3(-Dinghy.HalfBeam, Dinghy.DeckY, 1f), 0.5f, 5f);
                yield return For(0.2f);
            }
            answering = false;
        }

        // Something shiny in the water. To the rail, eyes on it, a moment's thought, and over the side after it.
        IEnumerator GoInAfter(NetProp shiny)
        {
            dived = true;
            hurry = true;
            if (carry.Held != null) carry.Drop();
            Func<Vector3> at = () => shiny != null ? shiny.transform.position : Me + player.LookDirection;
            float x = Mathf.Sign(at().x) * Dinghy.HalfBeam;
            look = at;
            yield return Go(() => new Vector3(x, Dinghy.DeckY, Mathf.Clamp(at().z, -2f, 3f)), 0.3f, 3.5f);
            yield return For(R(0.3f, 0.6f));
            if (player.Swimming || player.OutCold) yield break;
            goal = () => new Vector3(Mathf.Sign(x) * (Dinghy.HalfBeam + 2.5f), Dinghy.DeckY, Me.z);
            within = 0.1f;
            float hop = 0f;
            for (float end = Time.time + 4f; Time.time < end && !Done && !player.Swimming && !player.OutCold;)
            {
                if (Time.time >= hop) { hop = Time.time + 0.5f; player.Jump(); }
                yield return null;
            }
            goal = null;
        }

        // Waits at the rail for it and snatches it out of the sea; dumps it on deck.
        IEnumerator Fish(NetProp crate)
        {
            if (carry.Held != null) carry.Drop();
            float x = Mathf.Sign(crate.transform.position.x) * Dinghy.HalfBeam;
            Func<Vector3> at = () => crate != null ? crate.transform.position : Me;
            look = at;
            for (float end = Time.time + 3f; Time.time < end && crate != null && crate.Floating && !Helpless && carry.Held == null && !AnyLeak;)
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
                yield return While(() => !Helpless && m != null && !m.Full, Mathf.Max(0f, until - Time.time) * R(0.35f, 0.6f));
                look = Chance(0.5f) ? at : Mate();   // back at the tap, or at somebody else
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
            yield return Go(mate, 2.3f, 2.5f);
            if (Helpless) yield break;
            if (carry.Held == null && Chance(0.5f)) { if (Fists.Local.TryPunch()) Punches++; }
            else player.Jump();
            yield return For(R(0.4f, 0.9f));
        }
    }
}
