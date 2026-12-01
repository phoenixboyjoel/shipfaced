using System;
using System.Collections;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // Hurt and the barrels, final fix wave, item A: the throw-it-back loop as a player would run it, the last step of the bites
    // row (after LOOP), Biting and Hurting still on, real rests. A MEASUREMENT: no key here says the loop is free or that it costs.
    //   RT  the joiner stands far up the deck, so the host is the nearest to the ladder top. The host grabs the Nibbler while it
    //       walks (so a break that refuses a grab in its rest leaves this first grab alone) and throws it over the port rail
    //       (Carry.Throw, as the nibbler row throws). Twice round: it swims back in its own time and lunges, angry, at the host;
    //       the host punches the lunge; after the dazed second, in the short rest, the host asks for it through the ordinary grab
    //       request (TryGrab: the host's own GrabRequestMsg, HostOnGrab, HostGive, so GrabAllowed decides) and, if given, throws
    //       it over again. Reported: the hull punches from the first throw to the last, the host's health lost, the grabs asked
    //       for in the short rest and those given, the lunges punched, and each round's game seconds (throw to throw).
    sealed partial class FixScenarios
    {
        static readonly Vector3 BrRtHost = BiteDeck(-0.3f, -0.9f);   // 1.6 m from the ladder top; the joiner 4.1 m
        static readonly Vector3 BrRtThrowFrom = BiteDeck(-0.9f, 0f), BrRtThrowAt = new(-5f, 2.2f, 0f);
        const int BrRtRounds = 2;

        // Host: holding it, from the port rail, throws it toward the sea; done(it went Overboard, the Time.time it did, or -1).
        IEnumerator BrRtThrow(Nibbler s, Action<bool, float> done)
        {
            player.MoveInput = Vector3.zero;
            player.TeleportToDeck(BrRtThrowFrom);
            player.LookAt(BrRtThrowAt);
            yield return AutoTest.UntilGameTime(() => false, 0.6f);
            bool held = carry.Held == s.Prop;
            carry.Throw();
            yield return AutoTest.UntilGameTime(() => s.Phase == NibblerPhase.Overboard, 4f);
            bool over = held && s.Phase == NibblerPhase.Overboard;
            done(over, over ? s.PhaseSince : -1f);
        }

        // Host: while it is in Hiding and not dazed, stands beside it, looks at it and, when the ray finds it, asks for it with
        // the ordinary request; at most three asks. done(asked at least once, given).
        IEnumerator BrRtGrabInRest(Nibbler s, Action<bool, bool> done)
        {
            bool asked = false, given = false;
            for (int attempt = 0; attempt < 3 && !given; attempt++)
            {
                if (s.Phase != NibblerPhase.Hiding || s.Dazed) break;
                if (carry.Held != null) { carry.Drop(); yield return AutoTest.UntilGameTime(() => false, 0.3f); }
                Vector3 at = s.Prop.Body.position;
                Vector3 dir = attempt % 2 == 1 ? new Vector3(-Mathf.Sign(at.x), 0f, 0f) : new Vector3(0f, 0f, at.z > 0f ? -1f : 1f);
                Vector3 stand = at + dir * 1.1f;
                player.MoveInput = Vector3.zero;
                player.TeleportToDeck(new Vector3(Mathf.Clamp(stand.x, -1.05f, 1.05f), 0.1f, Mathf.Clamp(stand.z, -2.5f, 2.5f)));
                yield return AutoTest.UntilGameTime(() => false, 0.25f);
                if (s.Phase != NibblerPhase.Hiding || s.Dazed) break;
                player.LookAt(s.Prop.Body.position);
                yield return null;
                if (!BiteRayHits(s)) continue;
                asked = true;
                carry.TryGrab();
                yield return AutoTest.Until(() => s.Prop.Holder == session.LocalId && carry.Held == s.Prop, 1f);
                given = s.Prop.Holder == session.LocalId && carry.Held == s.Prop;
            }
            done(asked, given);
        }

        IEnumerator BrReThrow(AutoTest t, CrewVitals vitals, Nibbler s, Fists fists)
        {
            const int host = NetSession.HostId;
            yield return BiteJoinerTo(t, "rt-stand", BrJoinerFar);
            vitals.HostBeginVoyage();
            NibblerCrew.FastRest = false;

            // The first throw: grabbed while it walks to the hull.
            yield return BiteHostTo(BrRtHost);
            yield return AutoTest.UntilGameTime(() => s.Phase == NibblerPhase.Walking && s.Prop.Holder == -1 && s.Prop.Mode == PropMode.Free, 30f);
            bool firstGrab = false;
            if (s.Phase == NibblerPhase.Walking) yield return Grab(s.Prop, g => firstGrab = g);
            int punches0 = s.Punches;
            int lost = 0;
            Action<int, int, int> onHealth = (p, before, after) => { if (p == host && after < before) lost += before - after; };
            vitals.HealthChanged += onHealth;
            bool thrown = false;
            float lastThrow = -1f;
            if (firstGrab) yield return BrRtThrow(s, (ok, at) => { thrown = ok; lastThrow = at; });
            t.Report("reThrowFirstThrowMade", thrown ? 1f : 0f);

            int asked = 0, given = 0, lungesPunched = 0, angryLunges = 0;
            var roundS = new float[BrRtRounds];
            for (int i = 0; i < BrRtRounds; i++) roundS[i] = -1f;
            for (int i = 0; i < BrRtRounds && thrown; i++)
            {
                yield return BiteHostTo(BrRtHost);
                yield return AutoTest.UntilGameTime(() => s.Phase != NibblerPhase.Overboard, NibblerBrain.SwimBackSeconds + 6f);
                if (s.Angry && s.TargetPlayer == host && (s.Phase == NibblerPhase.Lunging || s.Phase == NibblerPhase.Growling)) angryLunges++;
                bool punched = false;
                yield return BitePunchWhen(fists, s, 1.6f, () => s.Phase == NibblerPhase.Lunging || s.Phase == NibblerPhase.Growling, 4f, (th, a) => punched = th);
                if (punched) lungesPunched++;
                yield return AutoTest.UntilGameTime(() => !s.Dazed && s.Phase == NibblerPhase.Hiding, 3f);
                bool a0 = false, g0 = false;
                yield return BrRtGrabInRest(s, (a, g) => { a0 = a; g0 = g; });
                if (a0) asked++;
                if (g0) given++;
                if (!g0) break;
                bool again = false;
                float at2 = -1f;
                yield return BrRtThrow(s, (ok, at) => { again = ok; at2 = at; });
                if (!again) break;
                roundS[i] = at2 - lastThrow;
                lastThrow = at2;
            }
            vitals.HealthChanged -= onHealth;
            t.Report("reThrowAngryLungesAtHost", angryLunges);
            t.Report("reThrowLungesPunched", lungesPunched);
            t.Report("reThrowGrabsAsked", asked);
            t.Report("reThrowGrabsGiven", given, 0f, BrRtRounds);
            t.Report("reThrowHullPunches", s.Punches - punches0, 0f, 20f);
            t.Report("reThrowHealthLost", lost, 0f, VitalsRules.MaxHealth);
            for (int i = 0; i < BrRtRounds; i++) t.Report("reThrowRound" + (i + 1) + "S", roundS[i], 20f, 60f);
        }
    }
}
