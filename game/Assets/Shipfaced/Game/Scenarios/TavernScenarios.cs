using System;
using System.Collections;
using Shipfaced.Net;
using UnityEngine;
using SimLook = Shipfaced.Sim.Look;

namespace Shipfaced.Game
{
    // Tavern scenarios (the tavern lobby, stage 1). Later tasks add tavern-room and tavern-signon here.
    //
    // looks (pair, run flow off, dinghy scene): each player has a look the host settles. Both windows join asking for what
    // their settings hold, then ask for colour 4 hat 2 (the host at once, the joiner a second later), then the joiner changes
    // look, sends a made-up request, and leaves. A paired scenario's session starts before its body runs, so the scenario
    // changes looks with Request, not Wanted.
    sealed class TavernScenarios
    {
        public const string Scene = DinghyScenarios.Scene;

        readonly NetSession session;
        readonly PlayerController player;

        public TavernScenarios(NetSession session, PlayerController player)
        {
            this.session = session;
            this.player = player;
        }

        public static void Register(Func<TavernScenarios> get) => AutoTest.Register("looks", Scene, t => get().Looks(t));

        IEnumerator LeaveSession()
        {
            session.Leave();
            yield return AutoTest.Until(() => GameObject.Find("NetworkManager") == null, 3f);
        }

        static SimLook L(byte colour, byte hat) => new SimLook { Colour = colour, Hat = hat };

        IEnumerator Looks(AutoTest t)
        {
            bool host = t.IsHost;
            yield return AutoTest.Until(() => session.InSession, 25f);
            t.Report("connected", session.InSession);
            if (!session.InSession) { yield return LeaveSession(); yield break; }
            var sync = LookSync.Instance;
            int hostId = NetSession.HostId;
            int joinerId = -1;

            // The joiner's id: the host finds it in the roster; the joiner knows its own.
            if (host)
            {
                yield return AutoTest.Until(() => session.PlayerIds.Count == 2, 25f);
                foreach (int id in session.PlayerIds) if (id != hostId) joinerId = id;
            }
            else joinerId = session.LocalId;
            if (joinerId < 0) { yield return LeaveSession(); yield break; }

            // Both asked for whatever their settings held, on joining.
            yield return AutoTest.Until(() => sync.Count == 2 && sync.LookOf(hostId).Colour != sync.LookOf(joinerId).Colour, 3f);
            t.Report("initialColoursDiffer", sync.Count == 2 && sync.LookOf(hostId).Colour != sync.LookOf(joinerId).Colour);

            // The host asks for colour 4, hat 2 at once; the joiner, one second later. The joiner then gets colour 0, the
            // lowest that is not 4.
            if (host)
            {
                sync.Request(L(4, 2));
                FixScenarios.Signal(t, "host-asked");
                yield return FixScenarios.WaitSignal(t, "joiner-asked", 20f);
            }
            else
            {
                yield return FixScenarios.WaitSignal(t, "host-asked", 30f);
                yield return new WaitForSeconds(1f);
                sync.Request(L(4, 2));
                FixScenarios.Signal(t, "joiner-asked");
            }
            yield return AutoTest.Until(() => sync.LookOf(hostId).Hat == 2 && sync.LookOf(joinerId).Hat == 2, 3f);
            t.Report("coloursDiffer", sync.LookOf(hostId).Colour != sync.LookOf(joinerId).Colour);
            t.Report("hostKeptColour4", sync.LookOf(hostId).Colour == 4);
            t.Report("joinerDidNotGetColour4", sync.LookOf(joinerId).Colour == 0);
            t.Report("hatsAre2", sync.LookOf(hostId).Hat == 2 && sync.LookOf(joinerId).Hat == 2);

            // The joiner changes look.
            if (host)
            {
                yield return AutoTest.Until(() => sync.LookOf(joinerId) == L(6, 5), 8f);
                t.Report("changeSeenByHost", sync.LookOf(joinerId) == L(6, 5));
            }
            else
            {
                sync.Request(L(6, 5));
                yield return AutoTest.Until(() => sync.LookOf(joinerId) == L(6, 5), 3f);
                t.Report("changeShownHere", sync.LookOf(joinerId) == L(6, 5));

                // A raw request for the host's colour and a made-up hat: the colour is refused, the hat becomes none.
                session.ToHost(new LookRequestMsg { Colour = 4, Hat = 99 }, true);
                yield return AutoTest.Until(() => sync.LookOf(joinerId).Hat == 0, 3f);
                t.Report("takenColourRefused", sync.LookOf(joinerId).Colour != 4);
                t.Report("madeUpHatBecameNone", sync.LookOf(joinerId).Hat == 0);
            }

            // Then the joiner leaves and the host sees the table shrink.
            if (host)
            {
                yield return FixScenarios.WaitSignal(t, "joiner-ready", 20f);
                t.Report("tableSizeIs2", sync.Count == 2);
                FixScenarios.Signal(t, "host-checked");
                yield return AutoTest.Until(() => session.PlayerIds.Count == 1 && sync.Count == 1, 10f);
                t.Report("leaverDropped", sync.LookOf(joinerId) == default(SimLook) && sync.Count == 1);
            }
            else
            {
                t.Report("tableSizeIs2", sync.Count == 2);
                FixScenarios.Signal(t, "joiner-ready");
                yield return FixScenarios.WaitSignal(t, "host-checked", 20f);
            }
            yield return LeaveSession();
        }
    }
}
