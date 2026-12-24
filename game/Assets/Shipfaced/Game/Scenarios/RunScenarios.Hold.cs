using System;
using System.Collections;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // brig (selftest, run flow): the boat with a hold. The crew takes it at the dock; the deck carries a player, the stair leads
    // down and up on foot, a jump goes down the hatch; the holes are mended below and not through the deck; a bucket filled below
    // is lost over the deck's rail; the arm reaches the deck and not the hold; the wheel is taken, pushed and let go. Pictures of
    // each part, for a person to look at.
    sealed partial class RunScenarios
    {
        static void RegisterHold(Func<RunScenarios> get) => AutoTest.Register("brig", Scene, t => get().BrigCheck(t), runFlow: true);

        // On foot by HoldRoute, like anyone would.
        IEnumerator WalkTo(Vector3 to, float seconds, bool jump = false)
        {
            float end = Time.time + seconds;
            while (Time.time < end)
            {
                Vector3 me = player.transform.position, d = HoldRoute.Next(me, to, jump) - me;
                d.y = 0f;
                if (PunchRules.FlatDistance(me, to) < 0.3f && Mathf.Abs(me.y - to.y) < 0.4f) break;
                player.Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                player.MoveInput = Vector3.forward * Mathf.Clamp01(d.magnitude * 3f);
                yield return null;
            }
            player.MoveInput = Vector3.zero;
            yield return new WaitForSeconds(0.2f);
        }

        bool At(Vector3 to) => PunchRules.FlatDistance(player.transform.position, to) < 0.6f && Mathf.Abs(player.transform.position.y - to.y) < 0.4f;

        IEnumerator BrigCheck(AutoTest t)
        {
            menu.Host();
            yield return AutoTest.Until(() => session.InSession, 5f);
            t.Report("hosting", session.InSession);
            if (!session.InSession) yield break;
            yield return new WaitForSeconds(0.5f);
            run.HostSetShip(Boats.IndexOf(Boats.Brig));
            yield return new WaitForSeconds(1.5f);
            t.Report("brigTaken", Boat.Current == Boats.Brig && Dinghy.HasHold);
            t.Report("sixSites", Sim.Hull.Sites.Count == 6);
            int up = 0, down = 0;
            bool aboard = true;
            foreach (var p in props.All)
            {
                if (!p.Respawns) continue;
                Vector3 at = p.Body.position;
                aboard &= Dinghy.InFootprint(at) && at.y > -0.05f && at.y < Dinghy.DeckY + 1.2f;
                if (Dinghy.Below(at)) down++; else up++;
            }
            t.Report("looseThingsAboard", aboard);
            t.Report("thingsOnDeck", up, 6, 20);
            t.Report("thingsInTheHold", down, 8, 24);

            yield return SignAtTheBoardHere();
            yield return AutoTest.Until(() => Phase == VoyagePhase.Sailing, 40f);
            t.Report("castOff", Phase == VoyagePhase.Sailing);
            if (Phase != VoyagePhase.Sailing) yield break;
            yield return new WaitForSeconds(1.5f);
            float deck = Dinghy.DeckY;
            t.Report("feetOnDeckM", player.transform.position.y, deck - 0.05f, deck + 0.1f);

            // Pictures: from the stern past the wheel, down the hatch, and the hold from its foot.
            player.TeleportToDeck(new Vector3(0.7f, deck + 0.05f, -4.7f));
            player.LookAt(new Vector3(-0.3f, deck + 1f, 3f));
            yield return new WaitForSeconds(0.5f);
            yield return t.Shot("brig-deck");
            player.TeleportToDeck(HoldRoute.StairTop + Vector3.up * 0.05f);
            player.LookAt(new Vector3(0f, 0.2f, 1.8f));
            yield return new WaitForSeconds(0.5f);
            yield return t.Shot("brig-hatch");

            // Down the stair, round to a hole, back up, and down again in one.
            Vector3 hole = Dinghy.HoleSites[0] * 0.75f, top = new Vector3(0f, deck, -2.6f);
            yield return WalkTo(hole, 8f);
            t.Report("walksDownTheStair", At(hole));
            player.LookAt(new Vector3(0.6f, 0.6f, -3f));
            yield return new WaitForSeconds(0.5f);
            yield return t.Shot("brig-hold");
            yield return WalkTo(top, 9f);
            t.Report("walksUpTheStair", At(top));
            yield return WalkTo(hole, 8f, jump: true);
            t.Report("jumpsDownTheHatch", At(hole));

            // A hole is aimed at from below, and not from the deck above it.
            Sim.HostHit(2);
            Sim.HostHit(2);
            Vector3 side = Dinghy.HoleSites[2];
            player.TeleportToDeck(new Vector3(side.x + 1.1f, 0.05f, side.z));
            player.LookAt(side);
            yield return new WaitForSeconds(0.3f);
            t.Report("mendsFromBelow", carry.AimedSite() == 2);
            yield return t.Shot("brig-leak");
            player.TeleportToDeck(new Vector3(side.x + 0.6f, deck + 0.05f, side.z));
            player.LookAt(side);
            yield return new WaitForSeconds(0.3f);
            t.Report("notThroughTheDeck", carry.AimedSite() == -1);
            t.Report("theArmReachesTheDeckOnly", ArmRules.InSweep(1, player.transform.position) && !ArmRules.InSweep(1, new Vector3(side.x + 0.6f, 0.1f, side.z)));

            // The hold with water in it, waist deep: the bilge stays under the deck, and the legs drag.
            Sim.HostAddWater(HullModel.CapacityLitres * 0.5f);
            player.TeleportToDeck(new Vector3(1.4f, 0.05f, 2.6f));
            player.LookAt(new Vector3(-1f, 0.8f, -3f));
            yield return new WaitForSeconds(0.6f);
            t.Report("waterInTheHoldM", Dinghy.BilgeHeight(Sim.Hull.Flood01), 0.8f, 1.3f);
            yield return t.Shot("brig-flooding");
            Vector3 from = player.transform.position;
            player.Yaw = 180f;
            player.MoveInput = Vector3.forward;
            yield return new WaitForSeconds(0.5f);
            player.MoveInput = Vector3.zero;
            t.Report("wadesSlowlyMps", PunchRules.FlatDistance(from, player.transform.position) / 0.5f, 0.5f, 3.2f);

            // A bucket: scooped below, tipped over the rail up top.
            NetProp bucket = null;
            foreach (var p in props.All)
                if (p.Bucket != null && p.Mode == PropMode.Free && Dinghy.Below(p.Body.position)) bucket = p;
            t.Report("aBucket", bucket != null);
            if (bucket != null)
            {
                Vector3 lies = bucket.Body.position;
                var stand = new Vector3(lies.x * 0.4f, 0.05f, Mathf.Min(lies.z + 1f, 4.4f));
                // Not on the stair, which would be in the way: a bucket lying beside it is picked up from the hull's side.
                if (Mathf.Abs(stand.x) < Boat.Current.HatchHalfX + 0.4f && stand.z > Boat.Current.HatchAftZ - 0.4f && stand.z < Boat.Current.StairFootZ + 0.4f)
                    stand = new Vector3(lies.x < 0f ? -1.5f : 1.5f, 0.05f, lies.z + 0.5f);
                player.TeleportToDeck(stand);
                player.LookAt(lies);
                yield return new WaitForSeconds(0.2f);
                player.LookAt(bucket.Body.position);
                carry.TryGrab();
                yield return new WaitForSeconds(0.3f);
                t.Report("bucketInHand", carry.Held == bucket);
                player.TeleportToDeck(new Vector3(1.4f, 0.05f, 2.8f));
                player.LookAt(new Vector3(1.4f, 0.1f, 3.6f));
                yield return new WaitForSeconds(0.6f);
                float was = Sim.Hull.Flood01;
                carry.PressUse();
                yield return new WaitForSeconds(0.3f);
                t.Report("scoopsBelow", bucket.Bucket.Litres > 0f && Sim.Hull.Flood01 < was + 0.002f);
                player.TeleportToDeck(new Vector3(1.75f, deck + 0.05f, -2f));
                player.LookAt(new Vector3(6f, deck + 1.5f, -2f));
                // It comes up in the hands: on its own it would still be under the deck this body was just put through.
                bucket.Body.position = carry.HoldPoint;
                bucket.Body.linearVelocity = Vector3.zero;
                yield return new WaitForSeconds(0.6f);
                t.Report("overTheRail", BailSync.DumpLosesWater(bucket.Body.position));
                carry.PressUse();
                yield return new WaitForSeconds(0.3f);
                t.Report("tippedOut", bucket.Bucket.Litres <= 0f);
                carry.Drop();
                yield return new WaitForSeconds(0.3f);
            }

            // The wheel.
            var helm = Helm.Instance;
            player.TeleportToDeck(Helm.Stand + Vector3.up * 0.05f);
            player.LookAt(Boat.Current.Wheel + Vector3.up);
            yield return new WaitForSeconds(0.4f);
            t.Report("wheelInReach", helm.CanTake);
            t.Report("wheelTaken", helm.Press());
            yield return new WaitForSeconds(0.4f);
            t.Report("steering", helm.Mine);
            helm.WantFast = true;
            yield return new WaitForSeconds(1.5f);
            t.Report("sailLetOut", helm.Fast);
            player.LookAt(new Vector3(0f, deck + 3.5f, 12f));
            yield return new WaitForSeconds(0.3f);
            yield return t.Shot("brig-wheel");
            helm.WantFast = false;
            player.TeleportToDeck(new Vector3(-1.4f, deck + 0.05f, 0.4f));   // well out of its reach (Helm.ReachM)
            yield return new WaitForSeconds(0.5f);
            t.Report("walkingOffLetsGo", helm.Steering == -1);

            // A Nibbler lives below, and one left on deck finds its own way down.
            if (crew.All.Count > 0)
            {
                Nibbler n = crew.All[0];
                t.Report("nibblerLivesBelow", Dinghy.Below(n.transform.position));
                n.Prop.Body.position = new Vector3(1.4f, deck + 0.4f, 0.4f);
                n.Prop.Body.linearVelocity = Vector3.zero;
                // By its body: its transform is still below until the next physics step, and the wait would be over at once.
                yield return AutoTest.Until(() => Dinghy.Below(n.Prop.Body.position), 8f);
                t.Report("nibblerDropsBackDown", Dinghy.Below(n.Prop.Body.position));
            }
            else t.Report("nibblerLivesBelow", false);
        }
    }
}
