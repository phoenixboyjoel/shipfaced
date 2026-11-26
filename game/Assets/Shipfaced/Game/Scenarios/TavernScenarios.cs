using System;
using System.Collections;
using System.Globalization;
using System.IO;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shipfaced.Game
{
    // Tavern scenarios (the tavern lobby, stage 1). A later task adds tavern-signon here.
    //
    // looks (pair, run flow off, dinghy scene): each player has a look the host settles. Both windows join asking for what
    // their settings hold, then ask for colour 4 hat 2 (the host at once, the joiner a second later), then the joiner changes
    // look, sends a made-up request, and leaves. A paired scenario's session starts before its body runs, so the scenario
    // changes looks with Request, not Wanted.
    // After the change both windows stand two metres apart facing each other and check how they draw the other player
    // (a sailor in the other's colour and hat, the capsule unmoved; picture looks-other); then the host grabs a crate and
    // the joiner checks that the host's sailor points its arm at it (picture looks-holding).
    //
    // tavern-room (single window, run flow on, dinghy scene): the room and the switch that puts a player ashore. The tavern
    // is off at the menu and after hosting until the scenario calls GoAshore itself (in this task nothing in the game does).
    // Ashore: at spot 0 inside the room, high above any sea, held still with a level camera in the roughest sea (the run
    // flow, which holds the dock sea at 0.4 every frame, is paused for those 6 s), brought back from 30 m below, the sun
    // kept off the floor by the room, the tavern's fill light on (the M1 one in grey box), and every model loaded unless
    // grey box. Leaving the session puts everything back. Pictures tavern-door, tavern-bar, tavern-board, tavern-chest.
    sealed class TavernScenarios
    {
        public const string Scene = DinghyScenarios.Scene;
        static readonly string[] TavernModels =
        {
            "tavern_shell", "tavern_counter", "tavern_table", "tavern_barrel", "tavern_lantern", "tavern_board", "tavern_knife", "tavern_chest",
        };
        const float RoughSeaSeconds = 6f, SeaSampleSeconds = 60f, SeaSampleStep = 0.02f;
        // SimSync.SinkExtraMax (private there): how much higher a sunk boat's sea stands. Counted so the margin holds sunk too.
        const float SinkExtraMaxM = 3f;
        static readonly Vector3 HostSpot = new Vector3(-0.3f, 0.1f, 0.4f), JoinerSpot = new Vector3(0.3f, 0.1f, -1.6f);
        // Where the host looks while holding the crate: ahead, a little down and to the side, so the crate hangs clear of
        // the joiner and of the tools along the port wall.
        static readonly Vector3 HoldLook = new Vector3(-0.25f, -0.35f, -0.9f);

        readonly NetSession session;
        readonly PlayerController player;
        readonly PlayerSync players;
        readonly Carry carry;
        readonly FixScenarios fix;
        readonly MenuScreen menu;

        public TavernScenarios(NetSession session, PlayerController player, PlayerSync players, Carry carry, FixScenarios fix, MenuScreen menu)
        {
            this.session = session;
            this.player = player;
            this.players = players;
            this.carry = carry;
            this.fix = fix;
            this.menu = menu;
        }

        public static void Register(Func<TavernScenarios> get)
        {
            AutoTest.Register("looks", Scene, t => get().Looks(t));
            AutoTest.Register("tavern-room", Scene, t => get().TavernRoom(t), runFlow: true);
        }

        IEnumerator LeaveSession()
        {
            session.Leave();
            yield return AutoTest.Until(() => GameObject.Find("NetworkManager") == null, 3f);
        }

        static Look L(byte colour, byte hat) => new Look { Colour = colour, Hat = hat };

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
            }

            // Sailors: each window checks how it draws the other player.
            bool hatOk = false;
            yield return CheckSailors(t, host, host ? joinerId : hostId, ok => hatOk = ok);
            if (!host)
            {
                t.Report("otherHatMatchesLook", hatOk);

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
                // The joiner now has no hat, and none is drawn on it.
                yield return AutoTest.Until(() => sync.LookOf(joinerId).Hat == 0, 3f);
                t.Report("otherHatMatchesLook", hatOk && HatMatches(joinerId));
                FixScenarios.Signal(t, "host-checked");
                yield return AutoTest.Until(() => session.PlayerIds.Count == 1 && sync.Count == 1, 10f);
                t.Report("leaverDropped", sync.LookOf(joinerId) == default(Look) && sync.Count == 1);
            }
            else
            {
                t.Report("tableSizeIs2", sync.Count == 2);
                FixScenarios.Signal(t, "joiner-ready");
                yield return FixScenarios.WaitSignal(t, "host-checked", 20f);
            }
            yield return LeaveSession();
        }

        // The hat drawn on a player is the one its look names: none for hat 0, else (with art) that hat's model.
        bool HatMatches(int id)
        {
            var sailors = Sailors.Instance;
            int hat = LookSync.Instance.LookOf(id).Hat;
            Transform drawn = sailors.HatOf(id);
            if (hat == 0) return drawn == null;
            if (drawn == null) return false;
            return ArtLibrary.Greybox || drawn.name == Sailors.HatModels[hat];
        }

        // Both windows: stand two metres apart facing each other and check how the other player is drawn; then the host
        // holds a crate and the joiner checks the host's pointing arm. done gets whether the other's hat matched its look.
        IEnumerator CheckSailors(AutoTest t, bool host, int other, Action<bool> done)
        {
            var sailors = Sailors.Instance;
            var sync = LookSync.Instance;
            Vector3 mine = host ? HostSpot : JoinerSpot, theirs = host ? JoinerSpot : HostSpot;
            player.TeleportToDeck(mine);
            yield return new WaitForSeconds(0.5f);   // land on the floor
            player.LookAt(theirs + Vector3.up * 1.2f);
            string me = host ? "host" : "joiner", them = host ? "joiner" : "host";
            FixScenarios.Signal(t, me + "-placed", player.transform.position.y.ToString("R", CultureInfo.InvariantCulture));
            yield return FixScenarios.WaitSignal(t, them + "-placed", 15f);
            float theirFeet = float.NaN;
            if (FixScenarios.HasSignal(t, them + "-placed"))
                float.TryParse(File.ReadAllText(FixScenarios.SignalPath(t, them + "-placed")), NumberStyles.Float, CultureInfo.InvariantCulture, out theirFeet);
            yield return new WaitForSeconds(1f);   // their pose relayed, and the drawn body caught up with it

            Look look = sync.LookOf(other);
            t.Report("otherIsModelledUnlessGreybox", sailors.Modelled(other) == !ArtLibrary.Greybox);
            Color want = PaletteSwap.Swatch(PaletteSwap.Crew0 + look.Colour);
            t.Report("otherColourMatchesLook", PixelProbe.Distance(sailors.ColourOf(other), want) <= 0.02f);
            done(HatMatches(other));
            Transform avatar = players.AvatarOf(other);
            t.Report("avatarStillAtChestHeight", avatar != null && Mathf.Abs(avatar.position.y - theirFeet - 0.85f) <= 0.05f);
            bool differ = true;
            for (int a = 0; a < Shipfaced.Sim.Looks.Colours; a++)
            {
                Color ca = PaletteSwap.Swatch(PaletteSwap.Crew0 + a);
                differ &= PixelProbe.Distance(ca, Color.magenta) > 0.15f;
                for (int b = a + 1; b < Shipfaced.Sim.Looks.Colours; b++)
                    differ &= PixelProbe.Distance(ca, PaletteSwap.Swatch(PaletteSwap.Crew0 + b)) > 0.15f;
            }
            t.Report("eightCrewSwatchesDiffer", differ);
            yield return t.Shot("looks-other");
            FixScenarios.Signal(t, me + "-shot-other");
            yield return FixScenarios.WaitSignal(t, them + "-shot-other", 15f);

            // The host grabs a crate and holds it out ahead and to the side; the joiner watches its arm.
            if (host)
            {
                bool grabbed = false;
                yield return fix.Grab(fix.Crate(0), g => grabbed = g);
                Vector3 from = player.transform.position;
                for (float k = 0f; k < 1f; k += Time.deltaTime / 0.6f)
                {
                    player.TeleportToDeck(Vector3.Lerp(from, HostSpot, k));
                    player.LookAt(player.Eye + HoldLook);
                    yield return null;
                }
                player.TeleportToDeck(HostSpot);
                player.LookAt(player.Eye + HoldLook);
                yield return new WaitForSeconds(0.5f);
                FixScenarios.Signal(t, grabbed ? "host-holding" : "host-not-holding");
                yield return t.Shot("looks-holding");
                yield return FixScenarios.WaitSignal(t, "joiner-saw-holding", 20f);
                carry.Drop();
                yield return new WaitForSeconds(0.3f);
            }
            else
            {
                yield return AutoTest.Until(() => FixScenarios.HasSignal(t, "host-holding") || FixScenarios.HasSignal(t, "host-not-holding"), 25f);
                Transform avatarNow = players.AvatarOf(other);
                if (avatarNow != null) player.LookAt(avatarNow.position);
                yield return AutoTest.Until(() => players.TryGetShown(other, out _, out bool h) && h, 3f);
                yield return new WaitForSeconds(1f);   // the arm has swung up to it
                if (!ArtLibrary.Greybox)
                {
                    Transform arm = ArtLibrary.Part(avatarNow, "ArmR"), hand = ArtLibrary.Part(avatarNow, "HandR");
                    bool shown = players.TryGetShown(other, out Vector3 target, out bool holding);
                    t.Report("armPointsAtHeldThing", arm != null && hand != null && shown && holding
                        && Vector3.Angle(hand.position - arm.position, target - arm.position) < 25f);
                }
                yield return t.Shot("looks-holding");
                FixScenarios.Signal(t, "joiner-saw-holding");
            }
        }

        // ---- tavern-room -------------------------------------------------------------------------------

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        static bool Near(Color a, Color b) => PixelProbe.Distance(a, b) < 1e-3f;

        IEnumerator TavernRoom(AutoTest t)
        {
            yield return null;
            var tavern = Tavern.Instance;
            bool art = !ArtLibrary.Greybox;
            Transform root = tavern != null ? tavern.Root : null;
            t.Report("offAtTheMenu", tavern != null && root != null && !tavern.Ashore && !root.gameObject.activeSelf
                && Vector3.Distance(player.transform.position, Dinghy.Spawn) <= 0.5f);
            if (tavern == null || root == null) yield break;

            menu.Host();
            yield return AutoTest.Until(() => session.InSession, 5f);
            yield return new WaitForSeconds(0.5f);
            t.Report("stillOnTheDinghyUntilTold", session.InSession && !tavern.Ashore && !root.gameObject.activeSelf);
            if (!session.InSession) yield break;

            tavern.GoAshore();
            yield return new WaitForSeconds(0.4f);   // land on the floor
            t.Report("ashore", tavern.Ashore);
            t.Report("roomOn", root.gameObject.activeSelf);
            t.Report("playerAtSpot0", Vector3.Distance(player.transform.position, TavernBuilder.Spot(0)) <= 0.3f);
            t.Report("insideTheRoom", TavernBuilder.Inside.Contains(player.transform.position + Vector3.up * 0.85f));

            // The highest the sea stands under the room's four corners: roughest sea, fully flooded, listing either way
            // (and sunk), over a minute of sea time.
            Bounds inside = TavernBuilder.Inside;
            var floor = root.Find("Floor");
            float floorY = floor != null ? floor.GetComponent<Collider>().bounds.max.y : float.NaN;
            var corners = new[]
            {
                new Vector3(inside.min.x, 0f, inside.min.z), new Vector3(inside.min.x, 0f, inside.max.z),
                new Vector3(inside.max.x, 0f, inside.min.z), new Vector3(inside.max.x, 0f, inside.max.z),
            };
            float highest = float.NegativeInfinity;
            foreach (float side in new[] { -1f, 1f })
                foreach (float sink in new[] { 0f, SinkExtraMaxM })
                    for (float s = 0f; s <= SeaSampleSeconds; s += SeaSampleStep)
                    {
                        var pose = SeaMath.Evaluate(new SeaInputs { Time = s, Intensity = 3f, Flood01 = 1f, ListSide = side, SinkExtra = sink }, Dinghy.SeaResponse);
                        foreach (var c in corners) highest = Mathf.Max(highest, pose.WaterHeightAt(c.x, c.z));
                    }
            t.Report("floorAboveAnySeaM", floorY - highest, 40f, 200f);
            // No corner of the room over the boat, and (so a room wider than the boat cannot cover it whole) no corner of
            // the boat under the room.
            bool outside = true;
            foreach (var c in corners) outside &= !Dinghy.InFootprint(c);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    var boat = new Vector3(sx * Dinghy.HalfBeam, 0f, sz * Dinghy.HalfLength);
                    outside &= !(boat.x > inside.min.x && boat.x < inside.max.x && boat.z > inside.min.z && boat.z < inside.max.z);
                }
            t.Report("outsideTheBoatFootprint", outside);

            // The roughest sea for 6 s: no drift, no swimming, a level camera. The run flow holds the dock sea at 0.4 in
            // its Update, ahead of the player's, so it is paused meanwhile.
            var sim = SimSync.Instance;
            var run = RunFlow.Instance;
            var rig = player.Rig;
            if (run != null) run.enabled = false;
            sim.HostSetSeaIntensity(3f);
            player.MoveInput = Vector3.zero;
            Vector3 still = player.transform.position;
            float drift = 0f, tilt = 0f;
            bool swam = false;
            for (float s0 = Time.time; Time.time - s0 < RoughSeaSeconds;)
            {
                yield return null;
                drift = Mathf.Max(drift, Flat(player.transform.position, still));
                swam |= player.Swimming;
                Quaternion horizon = rig.transform.rotation * Quaternion.Inverse(Quaternion.Euler(rig.Pitch, rig.Yaw, 0f));
                tilt = Mathf.Max(tilt, Vector3.Angle(horizon * Vector3.up, Vector3.up));
            }
            if (run != null) run.enabled = true;
            t.Report("playerHeldStillM", drift, 0f, 0.02f);
            t.Report("notSwimming", !swam);
            t.Report("cameraLevel", tilt, 0f, 0.1f);

            // Lost 30 m below the room: back at the spot at once, dry.
            player.TeleportToDeck(TavernBuilder.Origin + Vector3.down * 30f);
            yield return AutoTest.Until(() => Vector3.Distance(player.transform.position, TavernBuilder.Spot(0)) <= 0.3f, 0.5f);
            t.Report("strayPlayerReturned", Vector3.Distance(player.transform.position, TavernBuilder.Spot(0)) <= 0.3f);
            t.Report("notSwimmingAfterStray", !player.Swimming);
            yield return new WaitForSeconds(0.3f);

            // The sun does not light the floor: with the lanterns' lights off, the floor centre is no brighter with the sun
            // on than with it off too.
            var cam = rig.Camera;
            player.LookAt(TavernBuilder.Origin);
            var lamps = root.GetComponentsInChildren<Light>(true);
            Light sun = null;
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) sun = l;
            foreach (var l in lamps) l.enabled = false;
            yield return new WaitForSeconds(0.1f);
            var sunOn = new PixelProbe(cam, TavernBuilder.Origin);
            yield return sunOn.Read();
            if (sun != null) sun.enabled = false;
            var sunOff = new PixelProbe(cam, TavernBuilder.Origin);
            yield return sunOff.Read();
            if (sun != null) sun.enabled = true;
            foreach (var l in lamps) l.enabled = true;
            float sunAdds = sunOn.AllOnScreen && sunOff.AllOnScreen ? sunOn.MeanBrightness - sunOff.MeanBrightness : float.NaN;
            Debug.Log("tavern-room: floor centre with the sun " + sunOn.MeanBrightness.ToString("F4", CultureInfo.InvariantCulture)
                + ", without " + sunOff.MeanBrightness.ToString("F4", CultureInfo.InvariantCulture) + ", lanterns off, " + lamps.Length + " lamps, sun found " + (sun != null));
            t.Report("sunDoesNotReachTheFloor", sun != null && lamps.Length > 0 && !float.IsNaN(sunAdds) && sunAdds <= 0.03f);

            bool fill = art
                ? RenderSettings.ambientMode == AmbientMode.Trilight && Near(RenderSettings.ambientSkyColor, SceneLook.TavernSky)
                  && Near(RenderSettings.ambientEquatorColor, SceneLook.TavernEquator) && Near(RenderSettings.ambientGroundColor, SceneLook.TavernGround)
                : RenderSettings.ambientMode == AmbientMode.Flat && Near(RenderSettings.ambientLight, SceneLook.M1Ambient);
            t.Report("warmFillAshoreUnlessGreybox", fill);
            bool loaded = true;
            foreach (string m in TavernModels) loaded &= ArtLibrary.Has(m) == art;
            t.Report("modelsLoadedUnlessGreybox", loaded);

            // Pictures.
            Vector3 o = TavernBuilder.Origin;
            yield return Picture(t, "tavern-door", o + new Vector3(0f, 0.05f, 3.0f), o + new Vector3(0f, 1.1f, -3.5f));
            yield return Picture(t, "tavern-bar", o + new Vector3(-0.6f, 0.05f, 1.2f), o + new Vector3(-3.4f, 1.2f, -0.4f));
            yield return Picture(t, "tavern-board", o + new Vector3(-0.6f, 0.05f, -1.3f), TavernBuilder.BoardCentre);
            yield return Picture(t, "tavern-chest", o + new Vector3(2.5f, 0.05f, -1.0f), TavernBuilder.ChestCentre);

            // Leave: everything back as it was at the menu.
            if (run != null) run.Leave(); else session.Leave();
            yield return AutoTest.Until(() => !session.InSession && GameObject.Find("NetworkManager") == null, 3f);
            yield return new WaitForSeconds(0.3f);
            t.Report("offAfterLeaving", !tavern.Ashore && !root.gameObject.activeSelf);
            t.Report("backOnTheDinghy", !player.Swimming && Vector3.Distance(player.transform.position, Dinghy.Spawn) <= 0.5f);
            bool restored = art
                ? RenderSettings.ambientMode == AmbientMode.Trilight && Near(RenderSettings.ambientSkyColor, SceneLook.SeaSky)
                : RenderSettings.ambientMode == AmbientMode.Flat && Near(RenderSettings.ambientLight, SceneLook.M1Ambient);
            t.Report("ambientRestored", restored);
        }

        IEnumerator Picture(AutoTest t, string name, Vector3 stand, Vector3 look)
        {
            player.TeleportToDeck(stand);
            yield return new WaitForSeconds(0.3f);
            player.LookAt(look);
            yield return new WaitForSeconds(0.2f);
            yield return t.Shot(name);
        }
    }
}
