using System;
using System.Collections;
using System.Globalization;
using System.IO;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Shipfaced.Game
{
    // Tavern scenarios (the tavern lobby, stage 1).
    //
    // looks (pair, run flow off, dinghy scene): each player has a look the host settles. Both windows join asking for what
    // their settings hold, then ask for colour 4 hat 2 (the host at once, the joiner a second later: refused, the joiner keeps
    // its colour), then the joiner changes look, sends a made-up request (its colour kept again), checks the looks chest's
    // picker and a refused choice there (ChestPicker; picture chest-picker-taken), and leaves. A paired scenario's session starts before its body runs, so the scenario
    // changes looks with Request, not Wanted.
    // After the change both windows stand two metres apart facing each other and check how they draw the other player
    // (a sailor in the other's colour and hat, the capsule unmoved, built and painted as ModelChecks says; picture looks-other);
    // then the host grabs a crate and the joiner checks that the host's sailor points its arm at it (pictures looks-holding,
    // sailor-shoulder-pointing).
    //
    // tavern-room (single window, run flow on, dinghy scene): the room and the switch that puts a player ashore. The tavern
    // is off at the menu; hosting puts the player ashore by itself (nothing in the scenario calls GoAshore).
    // Ashore: at spot 0 inside the room, high above any sea, held still with a level camera in the roughest sea (the run
    // flow, which holds the dock sea at 0.4 every frame, is paused for those 6 s), brought back from 30 m below, the sun
    // kept off the floor by the room, the tavern's fill light on (the M1 one in grey box), and every model loaded unless
    // grey box. Each of the eight spots has room for a standing player (no collider but the floor in a 0.3 by 1.7 m capsule).
    // With art the shell and counter keep their own materials and the shell draws its painted floor (eight floor samples
    // under one fixed light are dark warm timber and not all one colour); with -greybox nothing under the room wears a
    // material other than the grey-box ones. The bar end is dressed (TavernBuilder.Dressing): every prop's model found unless
    // grey box, the ways from the spots to the board and the chest clear of its colliders, no floor a standing player fits on
    // walled off from spot 0 (noFloorIsWalledIn; the controller still the one its gaps were measured with:
    // controllerRadiusM, controllerSkinM), every prop without a collider
    // resting on a body or a shelf top, and (art) every prop drawing its own texture. Pictures tavern-back (toward the door),
    // tavern-door, tavern-bar, tavern-board, tavern-chest, tavern-bar-end. The median frame time from the door with every lantern lit holds 60 frames a second (both looks), and
    // again with eight display sailors and four display creatures in view (art only: FullCrewFrame; picture tavern-full-crew); with
    // art each lantern lights the floor under it, the lanterns light the walls, and a box casts a lantern shadow. With art,
    // nothing but the room is drawn for a moment and six camera poses inside it see no backdrop through any gap
    // (shellShowsNoBackground). A display creature stands in the room for pictures (DisplayCreature). Then the looks chest
    // (LooksChestChecks, with the chest camera's sight of the sailor; picture chest-open; this window's sailor read and
    // pictured in every colour and hat, ChestLooks), ending with the board's go while it is open. Leaving the session puts everything back, this PC's saved
    // look included.
    //
    // tavern-signon (pair, run flow on, FastSignOn and FastVoyage): both windows arrive ashore by themselves at their own
    // spots; signing far from the board is refused; the joiner alone starts the last call and unsigning stops it; the host's
    // HostCastOff does nothing; both signing runs the countdown, which an unsign and sign again restarts; at Go every window
    // fades to black and comes to on the dinghy at its own deck point while the host closes joins and casts off after the
    // black; the fast voyage arrives and, with no key pressed, the crew is back at its spots, each window having watched the
    // other's sailor every frame jump ashore without being seen between the dinghy and the room. A second voyage sinks (the host
    // ticks the hull past the line and SinkSeconds, as dinghy-look does) and the crew comes back ashore dry. The host's return
    // timer runs at normal speed for that second payout only, so the swimmers are seen before the return.
    // The notice board (NoticeBoard): the joiner at its spot is out of reach and its use key does nothing; at the board it
    // is in reach and signs and unsigns with the use key (PlayerController.AshoreUse, what E calls ashore). One knife per
    // signer, in its colour; the board's clock shows the same time in both windows during the last call and nothing once
    // back ashore; the HUD lists both players and (host) still shows the join address. For that part the host runs its
    // board at full speed (FastSignOn off) until the countdown restarts. Pictures board-two-knives, tavern-hud. Then the
    // host's window reads the rendered clock with nothing in front and with the joiner standing between its camera and
    // the clock (ClockBehindASailor; picture clock-behind-sailor).
    sealed partial class TavernScenarios
    {
        public const string Scene = DinghyScenarios.Scene;
        static readonly string[] TavernModels =
        {
            "tavern_shell", "tavern_counter", "tavern_lantern", "tavern_board", "tavern_knife", "tavern_chest",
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
        readonly RunFlow run;
        readonly NibblerCrew crew;

        public TavernScenarios(NetSession session, PlayerController player, PlayerSync players, Carry carry, FixScenarios fix, MenuScreen menu,
            RunFlow run, NibblerCrew crew)
        {
            this.session = session;
            this.player = player;
            this.players = players;
            this.carry = carry;
            this.fix = fix;
            this.menu = menu;
            this.run = run;
            this.crew = crew;
        }

        public static void Register(Func<TavernScenarios> get)
        {
            AutoTest.Register("looks", Scene, t => get().Looks(t));
            AutoTest.Register("tavern-room", Scene, t => get().TavernRoom(t), runFlow: true);
            AutoTest.Register("tavern-signon", Scene, t => get().TavernSignOn(t), runFlow: true);
            AutoTest.Register("controller-gaps", Scene, t => get().ControllerGaps(t), runFlow: true);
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

            // The host asks for colour 4, hat 2 at once; the joiner, one second later. The joiner's colour is refused, so it
            // keeps the one it joined with (never 4: the host's first colour is its saved one or 0, the joiner's the lowest
            // other, so 0 or 1); its hat changes.
            byte joinerJoinedWith = sync.LookOf(joinerId).Colour;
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
            t.Report("joinerDidNotGetColour4", sync.LookOf(joinerId).Colour != 4 && sync.LookOf(joinerId).Colour == joinerJoinedWith);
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

                // A raw request for the host's colour and a made-up hat: the colour is refused (the joiner keeps the one it
                // had), the hat becomes none.
                int colourBefore = sync.LookOf(joinerId).Colour;
                session.ToHost(new LookRequestMsg { Colour = 4, Hat = 99 }, true);
                yield return AutoTest.Until(() => sync.LookOf(joinerId).Hat == 0, 3f);
                t.Report("takenColourRefused", sync.LookOf(joinerId).Colour != 4);
                t.Report("refusedColourKept", sync.LookOf(joinerId).Colour == colourBefore);
                t.Report("madeUpHatBecameNone", sync.LookOf(joinerId).Hat == 0);
                yield return ChestPicker(t, hostId, joinerId);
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

        // Joiner: the looks chest's picker (there is no tavern in this scene, so a chest of its own) greys the host's colour
        // and not its own (picture chest-picker-taken); choosing the host's colour leaves this player's colour as it was,
        // shown and saved, at once and once the host has had time to answer. This PC's saved look is put back afterwards.
        IEnumerator ChestPicker(AutoTest t, int hostId, int joinerId)
        {
            var sync = LookSync.Instance;
            var chest = LooksChest.Instance;
            GameObject own = null;
            if (chest == null)
            {
                own = new GameObject("LooksChest (looks)");
                chest = own.AddComponent<LooksChest>();
            }
            int hostColour = sync.LookOf(hostId).Colour, mine = sync.LookOf(joinerId).Colour;
            t.Report("takenColourGreyedInPicker", chest.ColourTaken(hostColour) && !chest.ColourTaken(mine));

            int savedColour = GameSettings.LookColour, savedHat = GameSettings.LookHat;
            chest.Choose(hostColour, sync.LookOf(joinerId).Hat);
            bool keptAtOnce = GameSettings.LookColour == mine && PlayerPrefs.GetInt(LookColourPref, -9) == mine;
            chest.DrawPicker = true;
            yield return t.Shot("chest-picker-taken");
            chest.DrawPicker = false;
            yield return new WaitForSeconds(2.5f);   // past the chest's confirm time, the host's answer long since in
            Debug.Log("looks: chose the host's colour " + hostColour + " with " + mine + ": shown " + sync.LookOf(joinerId).Colour
                + ", saved " + GameSettings.LookColour + " (at once " + keptAtOnce + ")");
            t.Report("refusedChoiceKeepsColour", keptAtOnce && sync.LookOf(joinerId).Colour == mine
                && GameSettings.LookColour == mine && PlayerPrefs.GetInt(LookColourPref, -9) == mine);
            RestoreSavedLook(savedColour, savedHat);
            if (own != null) UnityEngine.Object.Destroy(own);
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

        // ---- the sailor model (looks and tavern-room) ---------------------------------------------------

        static readonly string[] SailorParts =
        {
            "Body", "HatSocket", "ArmL", "ArmR", "ForearmL", "ForearmR", "HandR", "FootL", "FootR", "EyeL", "EyeR", "PupilL", "PupilR",
        };
        // headInsideTheHatRoom: the hats' room (tools/blender/assets/hats.py ROOM, radius across and height up) at hat scale 1.
        const float HatRoomRadiusM = 0.19f, HatRoomHeightM = 0.22f, HatRoomSlackM = 0.002f;

        // The sailor model hanging under a player's body (a remote capsule or this window's local anchor).
        static Transform SailorModel(Transform root) => root != null ? root.Find("Model") : null;

        // Both windows of looks: how the other player's sailor is built and drawn. "Art only" keys report true with -greybox.
        //   otherSailorHasAllParts      all thirteen part names are found under the other's avatar
        //   crewTexturesLoadUnlessGreybox  art: every crew texture loads; grey box: none has been loaded
        //   otherDrawsItsCrewPaint      every sailor renderer, the hat aside, wears its own (not Palette) supported material whose
        //                               only texture is the crew texture of the other's colour; every hat renderer wears Palette
        //   sailorMeshesNotRecoloured   no sailor mesh is a palette-swapped copy (its name holds no "_swatch")
        //   hatScaledAndOnTheSocket     the hat is drawn at HatScale and stands on HatSocket (no hat: none drawn)
        //   headInsideTheHatRoom        every Body vertex above HatSocket is inside the hats' room at the hat's own scale
        void ModelChecks(AutoTest t, Transform avatar, int other, Look look)
        {
            bool art = !ArtLibrary.Greybox;
            Transform model = SailorModel(avatar);
            bool parts = model != null;
            if (art)
                foreach (string name in SailorParts)
                    if (ArtLibrary.Part(model, name) == null) { parts = false; Debug.Log("looks: the other's sailor has no part " + name); }
            t.Report("otherSailorHasAllParts", !art || parts);

            bool textures = true;
            if (art) for (int c = 0; c < Shipfaced.Sim.Looks.Colours; c++) textures &= Sailors.CrewTexture(c) != null;
            else textures = Sailors.CrewTexturesLoaded == 0;
            t.Report("crewTexturesLoadUnlessGreybox", textures);

            Transform hat = Sailors.Instance.HatOf(other);
            t.Report("otherDrawsItsCrewPaint", !art || DrawsCrewPaint("looks: the other's sailor", model, hat, look.Colour));
            t.Report("sailorMeshesNotRecoloured", !art || NotRecoloured(model, hat));
            t.Report("hatScaledAndOnTheSocket", !art || HatOnTheSocket(model, hat, look.Hat));
            t.Report("headInsideTheHatRoom", !art || HeadInsideHatRoom(model, hat));
        }

        // Every renderer of the sailor model, the hat aside: its own material (not Palette or PaletteUnlit, nor a copy of either:
        // a copy made from the Palette keeps its shader, and Sailors.CrewMaterial would copy it if the model were attached
        // without its own materials), a supported shader that is not the error shader, and every texture it holds is CrewTexture(colour) (at least one). Every hat renderer
        // wears Palette.
        static bool DrawsCrewPaint(string who, Transform model, Transform hat, int colour)
        {
            Texture2D want = Sailors.CrewTexture(colour);
            if (model == null || want == null) { Debug.Log(who + ": model " + (model != null) + ", crew texture " + colour + " " + (want != null)); return false; }
            Material palette = ArtLibrary.Palette, unlit = ArtLibrary.PaletteUnlit;
            bool ok = true;
            int painted = 0;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                bool onHat = hat != null && r.transform.IsChildOf(hat);
                foreach (var m in r.sharedMaterials)
                {
                    bool good;
                    if (onHat) good = m == palette;
                    else
                    {
                        painted++;
                        good = m != null && m != palette && m != unlit && m.shader != null && m.shader.isSupported
                            && (palette == null || m.shader != palette.shader) && (unlit == null || m.shader != unlit.shader)
                            && m.shader.name != "Hidden/InternalErrorShader" && OnlyTexture(m, want);
                    }
                    if (!good) Debug.Log(who + ": " + (onHat ? "hat " : "") + r.name + " wears " + (m == null ? "nothing" : m.name + " (" + (m.shader != null ? m.shader.name : "no shader") + ")"));
                    ok &= good;
                }
            }
            return ok && painted > 0;
        }

        // Every texture the material holds is want, and it holds one.
        static bool OnlyTexture(Material m, Texture want)
        {
            bool any = false;
            foreach (string name in m.GetTexturePropertyNames())
            {
                Texture tex = m.GetTexture(name);
                if (tex == null) continue;
                if (tex != want) return false;
                any = true;
            }
            return any;
        }

        static bool NotRecoloured(Transform model, Transform hat)
        {
            if (model == null) return false;
            bool ok = true;
            foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (hat != null && f.transform.IsChildOf(hat)) continue;
                if (f.sharedMesh != null && f.sharedMesh.name.Contains("_swatch")) { ok = false; Debug.Log("looks: sailor mesh " + f.sharedMesh.name + " is palette-swapped"); }
            }
            return ok;
        }

        static bool HatOnTheSocket(Transform model, Transform hat, int wanted)
        {
            if (wanted == 0) return hat == null;
            Transform socket = ArtLibrary.Part(model, "HatSocket");
            if (hat == null || socket == null) { Debug.Log("looks: hat " + (hat != null) + ", socket " + (socket != null)); return false; }
            Vector3 s = hat.lossyScale;
            float gap = Vector3.Distance(hat.position, socket.position);
            Debug.Log("looks: hat " + hat.name + " lossyScale " + s.ToString("F4") + " (want " + Sailors.HatScale + "), " + F4(gap) + " m from HatSocket");
            float k = Sailors.HatScale;
            return Mathf.Abs(s.x - k) <= 0.001f && Mathf.Abs(s.y - k) <= 0.001f && Mathf.Abs(s.z - k) <= 0.001f && gap <= 0.001f;
        }

        // Every Body vertex above HatSocket (in the model's own upright frame) inside the half-ellipsoid HatRoomRadiusM across
        // by HatRoomHeightM up, times the hat's lossyScale.x (HatScale with no hat), within HatRoomSlackM.
        static bool HeadInsideHatRoom(Transform model, Transform hat)
        {
            Transform body = ArtLibrary.Part(model, "Body"), socket = ArtLibrary.Part(model, "HatSocket");
            Mesh mesh = body != null && body.GetComponent<MeshFilter>() != null ? body.GetComponent<MeshFilter>().sharedMesh : null;
            if (mesh == null || socket == null || !mesh.isReadable) { Debug.Log("looks: Body mesh " + (mesh != null) + ", socket " + (socket != null)); return false; }
            float k = hat != null ? hat.lossyScale.x : Sailors.HatScale;
            float r = HatRoomRadiusM * k + HatRoomSlackM, h = HatRoomHeightM * k + HatRoomSlackM;
            Quaternion unturn = Quaternion.Inverse(model.rotation);
            Vector3[] v = mesh.vertices;
            int above = 0, outside = 0;
            float worst = 0f;
            Vector3 worstAt = Vector3.zero;
            foreach (Vector3 p in v)
            {
                Vector3 d = unturn * (body.TransformPoint(p) - socket.position);
                if (d.y <= 0f) continue;
                above++;
                float e = (d.x * d.x + d.z * d.z) / (r * r) + d.y * d.y / (h * h);
                if (e > worst) { worst = e; worstAt = d; }
                if (e > 1f) outside++;
            }
            Debug.Log("looks: head above HatSocket: " + above + " vertices, " + outside + " outside the hat room (" + F4(r) + " by " + F4(h)
                + " m), worst " + F4(Mathf.Sqrt(worst)) + " of the room at " + worstAt.ToString("F3"));
            return above > 0 && outside == 0;
        }

        // A picture from about 1 m of a point on a sailor: in front of the body, or (fromSide) between its front and the side the
        // point is on, or (turnDeg) that many degrees round from the front. The camera rig is stopped for it and put back after.
        IEnumerator CloseShot(AutoTest t, string name, Transform body, Vector3 at, bool fromSide, float turnDeg = 0f)
        {
            var rig = player.Rig;
            Vector3 forward = Front(body);
            // From the side asked for, swung toward the front 15 degrees at a time until nothing solid (but the players) stands
            // between the camera and the point: a post or the bar would otherwise fill the picture.
            float sideDeg = turnDeg;
            if (fromSide)
            {
                Vector3 side = at - body.position;
                side.y = 0f;
                if (side.sqrMagnitude > 1e-4f) sideDeg = Vector3.SignedAngle(forward, side, Vector3.up) * 0.5f;
            }
            Vector3 dir = forward, cam = at + forward + Vector3.up * 0.1f;
            float deg = 0f;
            for (int step = 0; step <= 6; step++)
            {
                deg = sideDeg - Mathf.Sign(sideDeg) * Mathf.Min(Mathf.Abs(sideDeg), step * 15f);
                dir = Quaternion.Euler(0f, deg, 0f) * forward;
                cam = at + dir * 1f + Vector3.up * 0.1f;
                bool blocked = false;
                foreach (var hit in Physics.SphereCastAll(cam, 0.1f, at - cam, Vector3.Distance(cam, at), ~0, QueryTriggerInteraction.Ignore))
                    blocked |= !IsPlayer(hit.collider) && !hit.collider.transform.IsChildOf(body) && hit.collider.transform != body;
                if (!blocked || Mathf.Abs(deg) < 1e-3f) break;
            }
            Debug.Log("close picture " + name + " from " + F4(deg) + " degrees off the front (asked " + F4(sideDeg) + ")");
            bool was = rig.enabled;
            rig.enabled = false;
            rig.transform.SetPositionAndRotation(cam, Quaternion.LookRotation(at - cam, Vector3.up));
            yield return null;
            yield return t.Shot(name);
            rig.enabled = was;
            yield return null;
        }

        // Where a sailor's face looks, level: from its body's middle to between its eyes, as drawn (the body's own forward when
        // it has no eyes). The body's forward is only what was last sent or set, and a model need not face it.
        static Vector3 Front(Transform body)
        {
            Vector3 level = body.forward;
            level.y = 0f;
            level.Normalize();
            Transform eyeL = ArtLibrary.Part(body, "EyeL"), eyeR = ArtLibrary.Part(body, "EyeR");
            if (eyeL == null || eyeR == null) return level;
            Vector3 face = (eyeL.position + eyeR.position) * 0.5f - body.position;
            face.y = 0f;
            if (face.sqrMagnitude < 1e-4f) return level;
            face.Normalize();
            Debug.Log("close picture: " + body.name + " faces " + F4(Vector3.SignedAngle(level, face, Vector3.up)) + " degrees from its body's forward");
            return face;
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
            ModelChecks(t, avatar, other, look);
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
                // The pointing shoulder close up, from about 1 m, front and to the side of the right arm.
                Transform shoulder = ArtLibrary.Part(avatarNow, "ArmR");
                if (avatarNow != null)
                {
                    Vector3 joint = shoulder != null ? shoulder.position : avatarNow.position + Vector3.up * 0.6f;
                    yield return CloseShot(t, "sailor-shoulder-pointing", avatarNow, joint, true);
                    // Straight from the arm's side: the joint itself with the arm raised, in profile.
                    float side = Vector3.SignedAngle(Front(avatarNow), joint - avatarNow.position, Vector3.up) >= 0f ? 90f : -90f;
                    yield return CloseShot(t, "sailor-shoulder-raised", avatarNow, joint, false, side);
                }
                FixScenarios.Signal(t, "joiner-saw-holding");
            }
        }

        // ---- tavern-room -------------------------------------------------------------------------------

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        static bool Near(Color a, Color b) => PixelProbe.Distance(a, b) < 1e-3f;

        // A standing player at a spot: a capsule this wide and tall from the floor up.
        const float SpotCapsuleRadiusM = 0.3f, SpotCapsuleHeightM = 1.7f;
        // shellDrawsItsTexture: eight floor samples across the boards (tavern.py _floor: boards 0.29 to 0.38 m wide, running
        // the room's depth), none within 0.1 m of the x = 0 line; a reading this near magenta is Unity's missing-shader
        // colour. The dark timber reads well under FloorBrightest in every channel and warm (red above blue); the Palette
        // swatches the textured UVs land on read about 0.88.
        static readonly float[] FloorSampleX = { -1.1f, -0.5f, 0.5f, 1.1f }, FloorSampleZ = { -0.4f, 0.4f };
        const float NotMagenta = 0.3f, FloorBrightest = 0.6f, FloorWarmth = 0.05f;
        // shellShowsNoBackground: everything not the room draws this, and a pixel whose green exceeds both its red and its
        // blue by more than GreenDominant counts as seen through (so a hairline seam the MSAA blends with the timber still
        // counts). The room's own surfaces are warm (green never above red); the chest (green) and every dressing prop (some
        // greenish, and each hides what is behind it from a player anyway) are hidden for the read: it checks the shell and
        // the bar. Measured (final fix wave): the room's largest green excess at every pose is
        // 0.0000; the gappy 40cc8f6 models leave blended seam pixels up to 0.094 below a 0.1 margin, so the margin is 0.05.
        static readonly Color Backdrop = new Color(0f, 1f, 0f);
        const float GreenDominant = 0.05f;
        // tavern-bar-end: where the picture is taken from (on the floor) and the point looked at, room frame.
        static readonly Vector3 BarEndAt = new Vector3(-1.6f, 0.05f, 4.2f), BarEndLook = new Vector3(-6.2f, 0.9f, -2.6f);
        // Materials only the art look uses: what a grey-box room must not wear.
        static readonly string[] ArtOnlyMats = { "Palette", "PaletteUnlit", "WindowNight", "OceanArt", "SkyArt" };

        // Each of the eight spots has room for a standing player: the capsule overlaps no collider but the floor (this
        // window's own player, standing at spot 0, aside).
        bool SpotsClear(Transform root)
        {
            Transform floor = root.Find("Floor");
            bool clear = true;
            for (int i = 0; i < TavernBuilder.Spots; i++)
            {
                Vector3 feet = TavernBuilder.Spot(i);
                feet.y = TavernBuilder.Origin.y;
                Vector3 low = feet + Vector3.up * SpotCapsuleRadiusM, high = feet + Vector3.up * (SpotCapsuleHeightM - SpotCapsuleRadiusM);
                foreach (var c in Physics.OverlapCapsule(low, high, SpotCapsuleRadiusM, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (c.transform == floor || c.transform.IsChildOf(player.transform)) continue;
                    Debug.Log("tavern-room: spot " + i + " at " + feet.ToString("F2") + " overlaps " + c.name);
                    clear = false;
                }
            }
            return clear;
        }

        // Grey box: every renderer under the room wears one of the grey-box materials in Resources/Mats (a copy made at
        // run time keeps its source's name before " (").
        static bool OnlyGreyboxMaterials(Transform root)
        {
            var allowed = new System.Collections.Generic.HashSet<string>();
            foreach (var m in Resources.LoadAll<Material>("Mats")) if (Array.IndexOf(ArtOnlyMats, m.name) < 0) allowed.Add(m.name);
            bool ok = true;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                {
                    string name = m == null ? "(none)" : m.name;
                    int cut = name.IndexOf(" (", StringComparison.Ordinal);
                    if (cut > 0) name = name.Substring(0, cut);
                    if (m != null && allowed.Contains(name)) continue;
                    Debug.Log("tavern-room: grey box, " + r.name + " wears " + (m == null ? "no material" : m.name));
                    ok = false;
                }
            return ok;
        }

        // Art: every model attached with ownMaterials (TavernBuilder.TexturedBodies: the shell under the floor, the counter's
        // model, the chest and every dressing prop) is there and none of their renderers wears the one Palette material.
        static bool TexturedModelsKeepTheirMaterials(Transform root)
        {
            Material palette = ArtLibrary.Palette;
            bool ok = true;
            foreach (string body in TavernBuilder.TexturedBodies())
            {
                Transform holder = root.Find(body);
                Transform model = holder != null ? holder.Find("Model") : null;
                if (model == null) { Debug.Log("tavern-room: no model under " + body); ok = false; continue; }
                int count = 0;
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    count++;
                    foreach (var m in r.sharedMaterials)
                        if (m == palette) { ok = false; Debug.Log("tavern-room: " + body + " model part " + r.name + " wears Palette"); }
                }
                ok &= count > 0;
            }
            return ok;
        }

        // ---- the dressed bar end (tavern-room) ----------------------------------------------------------

        // smallPropsRestOnSomething: a prop without a collider rests when the bottom of its drawn model is within RestWithin
        // of the top of a body straight under its base's centre, or of a named shelf top (TavernBuilder.ShelfTops) inside
        // the shelf body's footprint (the shelf is one solid box, so a ray from a shelf board meets nothing).
        const float RestWithin = 0.02f;
        // dressingDrawsItsTexture: at least this many dressing props are on screen from the tavern-bar-end pose, and none of
        // the pixels at their middles is within NotMagenta of magenta.
        const int DressingSeenAtLeast = 10;

        static Transform DressingHolder(Transform root, int i)
        {
            Transform group = root.Find(TavernBuilder.DressingGroup);
            return group != null ? group.Find(TavernBuilder.DressingName(i)) : null;
        }

        static string DressingLabel(int i) => TavernBuilder.DressingName(i) + " (" + TavernBuilder.Dressing[i].Model + ")";

        // dressingLoadedUnlessGreybox: with art every Dressing row's model is found and hangs under its holder; with -greybox
        // none is, the rows with a collider are bodies and the rest are absent.
        static bool DressingLoaded(Transform root, bool art)
        {
            bool ok = root.Find(TavernBuilder.DressingGroup) != null;
            for (int i = 0; i < TavernBuilder.Dressing.Length; i++)
            {
                var p = TavernBuilder.Dressing[i];
                Transform holder = DressingHolder(root, i);
                Transform model = holder != null ? holder.Find("Model") : null;
                bool good = art ? ArtLibrary.Has(p.Model) && model != null
                    : !ArtLibrary.Has(p.Model) && model == null && (holder != null) == p.Collider;
                if (!good) Debug.Log("tavern-room: dressing " + DressingLabel(i) + " not as it should be: found " + ArtLibrary.Has(p.Model)
                    + ", holder " + (holder != null) + ", model " + (model != null));
                ok &= good;
            }
            return ok;
        }

        // dressingLeavesTheWaysClear: a standing player's capsule swept straight from each of the eight spots to the board's
        // stand point (AtBoard) and to the chest's (AtChest) hits no dressing collider.
        bool WaysClear(Transform root)
        {
            Transform group = root.Find(TavernBuilder.DressingGroup);
            if (group == null) { Debug.Log("tavern-room: no dressing group"); return false; }
            float floorY = TavernBuilder.Origin.y;
            Vector3 board = TavernBuilder.BoardCentre + AtBoard, chest = AtChest;
            board.y = floorY;
            chest.y = floorY;
            var targets = new[] { ("board", board), ("chest", chest) };
            bool clear = true;
            for (int i = 0; i < TavernBuilder.Spots; i++)
            {
                Vector3 feet = TavernBuilder.Spot(i);
                feet.y = floorY;
                foreach (var (name, to) in targets)
                {
                    Vector3 way = to - feet;
                    float length = way.magnitude;
                    Vector3 low = feet + Vector3.up * SpotCapsuleRadiusM, high = feet + Vector3.up * (SpotCapsuleHeightM - SpotCapsuleRadiusM);
                    foreach (var hit in Physics.CapsuleCastAll(low, high, SpotCapsuleRadiusM, way / length, length, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (!hit.collider.transform.IsChildOf(group)) continue;
                        Debug.Log("tavern-room: the way from spot " + i + " to the " + name + " hits " + hit.collider.name + " after " + F4(hit.distance) + " m");
                        clear = false;
                    }
                }
            }
            return clear;
        }

        // smallPropsRestOnSomething (see RestWithin). With -greybox the props without colliders are absent: true.
        bool PropsRest(Transform root)
        {
            Transform shelf = root.Find("Shelf");
            Bounds shelfBox = shelf != null ? shelf.GetComponent<Collider>().bounds : default;
            bool ok = true;
            for (int i = 0; i < TavernBuilder.Dressing.Length; i++)
            {
                if (TavernBuilder.Dressing[i].Collider) continue;
                Transform holder = DressingHolder(root, i);
                Transform model = holder != null ? holder.Find("Model") : null;
                if (model == null) continue;
                float bottom = RendererBounds(model).min.y;
                Vector3 c = holder.position;
                string on = null;
                foreach (var hit in Physics.RaycastAll(new Vector3(c.x, bottom + 0.1f, c.z), Vector3.down, 0.2f, ~0, QueryTriggerInteraction.Ignore))
                    if (!IsPlayer(hit.collider) && Mathf.Abs(hit.point.y - bottom) <= RestWithin) on = hit.collider.name;
                if (on == null && shelf != null && c.x >= shelfBox.min.x && c.x <= shelfBox.max.x && c.z >= shelfBox.min.z && c.z <= shelfBox.max.z)
                    foreach (float top in TavernBuilder.ShelfTops)
                        if (Mathf.Abs(bottom - (TavernBuilder.Origin.y + top)) <= RestWithin) on = "the shelf top at " + top.ToString("F2", CultureInfo.InvariantCulture);
                if (on == null) Debug.Log("tavern-room: " + DressingLabel(i) + " rests on nothing: its bottom is " + F4(bottom - TavernBuilder.Origin.y)
                    + " m up at " + (c - TavernBuilder.Origin).ToString("F2"));
                ok &= on != null;
            }
            return ok;
        }

        // noFloorIsWalledIn: points FloorGridM apart over the floor inside the walls, two tests at each, each a capsule of the
        // player's height standing on the floor there that must overlap no collider (the floor, triggers and any player or
        // sailor body aside). Walkable: radius WalkGapM / 2, so a point is walkable where the player was measured to walk
        // through. Might hold a body: DropGapM / 2 less half the grid's diagonal (0.3029), so wherever the player was measured
        // to drop in, at least one point passes, within the measurement's 0.02 m resolution. The walkable points are
        // flood-filled (four neighbours) from the walkable point nearest spot 0. Every point that might hold a body must lie
        // within NearReachedM (flat) of a reached walkable point. That covers the fringe the two radii leave: along a wall
        // (0.31 - 0.3029) + 0.01 = 0.017, in a square corner (0.31 - 0.3029) * 1.414 + 0.014 = 0.024, and in a wedge of angle
        // A, 0.0071 / sin(A / 2) + 0.014, which is 0.05 at about 23 degrees. It reaches 0.05 m and no further, so through an
        // opening narrower than WalkGapM it covers at most 0.05 m of the floor behind it, and it cannot reach across a
        // collider (the radii sum to 0.613 m before the collider's own thickness). Each group (four neighbours) of failing
        // points is logged with its size, centre and extent, room frame.
        // What it still cannot do: a real gap between 0.62 and about 0.634 m can read as closed, because no row or chain of
        // samples may fall in its band of walkable centres (0.01 m wide is needed square to the grid, 0.014 m on the
        // diagonal); that fails safe. A wedge sharper than about 23 degrees can read as a place a body fits and nobody
        // reaches; that also fails safe. And colliders that belong to any CharacterController are left out, so a future
        // creature that moves by one would be invisible to it.
        const float FloorGridM = 0.01f, NearReachedM = 0.05f;
        // The narrowest gap the player walks through and the narrowest slot it drops into, measured 2026-11-27 and again on
        // every run by the controller-gaps scenario (TavernScenarios.ControllerGaps.cs, whose header gives the method; its
        // keys controllerWalksGapM and controllerDropsGapM must come within 0.011 of these). In both, 0.60 m did not pass.
        const float WalkGapM = 0.62f, DropGapM = 0.62f;
        // The controller the two gaps were measured with: tavern-room reports its radius and skin (controllerRadiusM,
        // controllerSkinM); controller-gaps also its step, height and scale.
        const float MeasuredRadiusM = 0.30f, MeasuredSkinM = 0.08f;
        readonly Collider[] floorOverlaps = new Collider[64];

        bool NoFloorWalledIn(Transform root)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Transform floor = root.Find("Floor");
            var cc = player.GetComponent<CharacterController>();
            Transform sailors = Sailors.Instance != null ? Sailors.Instance.transform : null;
            float h = cc.height, walkR = WalkGapM * 0.5f, bodyR = DropGapM * 0.5f - FloorGridM * 0.7072f;
            int nx = Mathf.RoundToInt(2f * TavernBuilder.HalfWidth / FloorGridM) - 1, nz = Mathf.RoundToInt(2f * TavernBuilder.HalfDepth / FloorGridM) - 1;
            Vector3 At(int i, int j) => new Vector3(-TavernBuilder.HalfWidth + (i + 1) * FloorGridM, 0f, -TavernBuilder.HalfDepth + (j + 1) * FloorGridM);
            bool Free(Vector3 feet, float r)
            {
                int n = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * r, feet + Vector3.up * (h - r), r, floorOverlaps, ~0, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n; k++)
                {
                    Collider c = floorOverlaps[k];
                    if (c.transform == floor || IsPlayer(c) || c is CharacterController || (sailors != null && c.transform.IsChildOf(sailors))) continue;
                    return false;
                }
                return true;
            }
            var walkable = new bool[nx, nz];
            var body = new bool[nx, nz];
            int walked = 0, bodies = 0, start = -1;
            float nearest = float.PositiveInfinity;
            Vector3 spot0 = TavernBuilder.Spot(0) - TavernBuilder.Origin;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    Vector3 feet = TavernBuilder.Origin + At(i, j);
                    // The body capsule lies inside the walkable one, so a walkable point might hold a body without a second test.
                    walkable[i, j] = Free(feet, walkR);
                    body[i, j] = walkable[i, j] || Free(feet, bodyR);
                    if (body[i, j]) bodies++;
                    if (!walkable[i, j]) continue;
                    walked++;
                    float d = Flat(At(i, j), spot0);
                    if (d < nearest) { nearest = d; start = i * nz + j; }
                }
            var reached = new bool[nx, nz];
            int reach = 0;
            if (start >= 0) reach = Fill(walkable, reached, start / nz, start % nz, null);
            // Every cell within NearReachedM of a reached point, marked once per reached point (a dilation over the grid).
            int span = Mathf.CeilToInt(NearReachedM / FloorGridM);
            var disc = new System.Collections.Generic.List<Vector2Int>();
            for (int di = -span; di <= span; di++)
                for (int dj = -span; dj <= span; dj++)
                    if ((di * di + dj * dj) * FloorGridM * FloorGridM <= NearReachedM * NearReachedM + 1e-6f) disc.Add(new Vector2Int(di, dj));
            var near = new bool[nx, nz];
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    if (!reached[i, j]) continue;
                    foreach (var o in disc)
                    {
                        int a = i + o.x, b = j + o.y;
                        if (a >= 0 && b >= 0 && a < nx && b < nz) near[a, b] = true;
                    }
                }
            var failing = new bool[nx, nz];
            int failed = 0;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                    if (body[i, j] && !near[i, j]) { failing[i, j] = true; failed++; }
            Debug.Log("tavern-room: floor points tried " + (nx * nz) + ", walkable " + walked + ", might hold a body " + bodies
                + ", walkable reached from spot 0 " + reach + ", might hold a body but more than " + F4(NearReachedM) + " m from a reached point " + failed
                + " (capsules " + F4(walkR) + " m (walk) and " + F4(bodyR) + " m (body) in radius and " + F4(h) + " m tall, points "
                + F4(FloorGridM) + " m apart, " + clock.ElapsedMilliseconds + " ms)");
            var grouped = new bool[nx, nz];
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    if (!failing[i, j] || grouped[i, j]) continue;
                    Vector3 sum = Vector3.zero, lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
                    int n = Fill(failing, grouped, i, j, p => { Vector3 a = At(p.x, p.y); sum += a; lo = Vector3.Min(lo, a); hi = Vector3.Max(hi, a); });
                    Debug.Log("tavern-room: walled-in floor, " + n + " points about " + (sum / n).ToString("F2") + ", from " + lo.ToString("F2") + " to " + hi.ToString("F2"));
                }
            return start >= 0 && failed == 0;
        }

        // Marks every point set in `set` and joined to (i, j) through its four neighbours as reached, calling each on the
        // newly reached ones; returns how many.
        static int Fill(bool[,] set, bool[,] reached, int i, int j, Action<Vector2Int> each)
        {
            int nx = set.GetLength(0), nz = set.GetLength(1), n = 0;
            var open = new System.Collections.Generic.Stack<Vector2Int>();
            reached[i, j] = true;
            open.Push(new Vector2Int(i, j));
            void Visit(int a, int b)
            {
                if (a < 0 || b < 0 || a >= nx || b >= nz || !set[a, b] || reached[a, b]) return;
                reached[a, b] = true;
                open.Push(new Vector2Int(a, b));
            }
            while (open.Count > 0)
            {
                Vector2Int p = open.Pop();
                n++;
                each?.Invoke(p);
                Visit(p.x + 1, p.y);
                Visit(p.x - 1, p.y);
                Visit(p.x, p.y + 1);
                Visit(p.x, p.y - 1);
            }
            return n;
        }

        // dressingDrawsItsTexture, first half: every dressing model's renderers wear their own textured material (not the
        // Palette or PaletteUnlit, a shader that is supported and is not Unity's magenta error shader, a texture set).
        static bool DressingKeepsItsTextures(Transform root)
        {
            Material palette = ArtLibrary.Palette, unlit = ArtLibrary.PaletteUnlit;
            bool ok = true;
            for (int i = 0; i < TavernBuilder.Dressing.Length; i++)
            {
                Transform holder = DressingHolder(root, i);
                Transform model = holder != null ? holder.Find("Model") : null;
                if (model == null) { Debug.Log("tavern-room: no model for " + DressingLabel(i)); ok = false; continue; }
                int count = 0;
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    count++;
                    foreach (var m in r.sharedMaterials)
                    {
                        bool own = m != null && m != palette && m != unlit && m.shader != null && m.shader.isSupported
                            && m.shader.name != "Hidden/InternalErrorShader" && HasTexture(m);
                        if (!own) Debug.Log("tavern-room: " + DressingLabel(i) + " part " + r.name + " wears " + (m == null ? "nothing" : m.name + " (" + (m.shader != null ? m.shader.name : "no shader") + ")"));
                        ok &= own;
                    }
                }
                ok &= count > 0;
            }
            return ok;
        }

        static bool HasTexture(Material m)
        {
            foreach (string name in m.GetTexturePropertyNames()) if (m.GetTexture(name) != null) return true;
            return false;
        }

        // dressingDrawsItsTexture, second half: from where the camera stands now, the pixels at the middles of the dressing
        // props on screen (DressingSeenAtLeast or more) are none of them magenta.
        IEnumerator DressingNotMagenta(Transform root, Action<bool> done)
        {
            var at = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i < TavernBuilder.Dressing.Length; i++)
            {
                Transform holder = DressingHolder(root, i);
                Transform model = holder != null ? holder.Find("Model") : null;
                if (model != null) at.Add(RendererBounds(model).center);
            }
            var probe = new PixelProbe(player.Rig.Camera, at.ToArray());
            yield return probe.Read();
            int seen = 0, magenta = 0;
            for (int k = 0; k < at.Count; k++)
            {
                if (!probe.OnScreen[k]) continue;
                seen++;
                if (PixelProbe.Distance(probe.Colours[k], Color.magenta) <= NotMagenta) magenta++;
            }
            Debug.Log("tavern-room: dressing middles on screen from the bar end " + seen + " of " + at.Count + ", magenta " + magenta);
            done(seen >= DressingSeenAtLeast && magenta == 0);
        }

        // The triangles drawn under the room (every enabled renderer's mesh), the dressing's among them: for the report
        // against the style sheet's 150,000 for the tavern as placed.
        static void LogPlacedTriangles(Transform root)
        {
            Transform group = root.Find(TavernBuilder.DressingGroup);
            long total = 0, dressing = 0;
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = f.GetComponent<Renderer>();
                if (r == null || !r.enabled || f.sharedMesh == null) continue;
                long n = 0;
                for (int s = 0; s < f.sharedMesh.subMeshCount; s++) n += f.sharedMesh.GetIndexCount(s) / 3;
                total += n;
                if (group != null && f.transform.IsChildOf(group)) dressing += n;
            }
            Debug.Log("tavern-room: triangles drawn under the room " + total + ", of them the dressing " + dressing);
        }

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
            if (!session.InSession) { t.Report("ashoreByItselfAfterHosting", false); yield break; }
            // Nothing here calls GoAshore: hosting puts the player ashore at its spot by itself.
            yield return AutoTest.Until(() => tavern.Ashore && Vector3.Distance(player.transform.position, TavernBuilder.Spot(0)) <= 0.3f, 2f);
            t.Report("ashoreByItselfAfterHosting", tavern.Ashore && root.gameObject.activeSelf
                && Vector3.Distance(player.transform.position, TavernBuilder.Spot(0)) <= 0.3f);
            yield return new WaitForSeconds(0.4f);   // land on the floor
            t.Report("ashore", tavern.Ashore);
            t.Report("roomOn", root.gameObject.activeSelf);
            t.Report("playerAtSpot0", Vector3.Distance(player.transform.position, TavernBuilder.Spot(0)) <= 0.3f);
            t.Report("insideTheRoom", TavernBuilder.Inside.Contains(player.transform.position + Vector3.up * 0.85f));
            t.Report("spotsAreClearOfBodies", SpotsClear(root));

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
            // Looking 0.6 m to one side of the floor centre, so the point read is not under the crosshair.
            player.LookAt(TavernBuilder.Origin + Vector3.right * 0.6f);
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
            // The shell draws its own painted floor: under one fixed light (the sun and lanterns off, a shadowless light
            // straight down), floor samples away from the middle seam are all dark warm timber (not magenta, no channel at
            // or above FloorBrightest, red at least FloorWarmth above blue) and not all one colour. With -greybox there is
            // no shell model, so there is nothing to read.
            bool textured = true;
            if (art)
            {
                player.LookAt(TavernBuilder.Origin);
                var test = new GameObject("TestLight").AddComponent<Light>();
                test.type = LightType.Directional;
                test.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                test.intensity = 1f;
                test.color = Color.white;
                test.shadows = LightShadows.None;
                var at = new Vector3[FloorSampleX.Length * FloorSampleZ.Length];
                for (int i = 0; i < FloorSampleX.Length; i++)
                    for (int j = 0; j < FloorSampleZ.Length; j++)
                        at[i * FloorSampleZ.Length + j] = TavernBuilder.Origin + new Vector3(FloorSampleX[i], 0f, FloorSampleZ[j]);
                var boards = new PixelProbe(cam, at);
                yield return boards.Read();
                UnityEngine.Object.Destroy(test.gameObject);
                textured = boards.AllOnScreen;
                float most = 0f;
                var line = new System.Text.StringBuilder("tavern-room: floor samples under the test light:");
                for (int i = 0; i < at.Length; i++)
                {
                    Color c = boards.Colours[i];
                    line.Append(' ').Append(c.r.ToString("F3", CultureInfo.InvariantCulture)).Append('/').Append(c.g.ToString("F3", CultureInfo.InvariantCulture))
                        .Append('/').Append(c.b.ToString("F3", CultureInfo.InvariantCulture));
                    textured &= PixelProbe.Distance(c, Color.magenta) > NotMagenta && Mathf.Max(c.r, Mathf.Max(c.g, c.b)) < FloorBrightest
                        && c.r - c.b >= FloorWarmth;
                    for (int j = i + 1; j < at.Length; j++) most = Mathf.Max(most, PixelProbe.Distance(c, boards.Colours[j]));
                }
                textured &= most > 0.02f;
                Debug.Log(line + "; most apart " + most.ToString("F4", CultureInfo.InvariantCulture) + ", all on screen " + boards.AllOnScreen);
            }
            t.Report("shellDrawsItsTexture", textured);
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
            t.Report("noTexturedModelInGreybox", art ? TexturedModelsKeepTheirMaterials(root) : OnlyGreyboxMaterials(root));
            // The dressed bar end.
            t.Report("dressingLoadedUnlessGreybox", DressingLoaded(root, art));
            t.Report("dressingLeavesTheWaysClear", WaysClear(root));
            t.Report("smallPropsRestOnSomething", PropsRest(root));
            t.Report("noFloorIsWalledIn", NoFloorWalledIn(root));
            var controller = player.GetComponent<CharacterController>();
            t.Report("controllerRadiusM", controller.radius, MeasuredRadiusM - 0.001f, MeasuredRadiusM + 0.001f);
            t.Report("controllerSkinM", controller.skinWidth, MeasuredSkinM - 0.001f, MeasuredSkinM + 0.001f);
            if (art) LogPlacedTriangles(root);

            // Pictures. tavern-back first: from the notice board's wall toward the door, which must be on the +z wall.
            Vector3 o = TavernBuilder.Origin;
            yield return Picture(t, "tavern-back", o + new Vector3(0f, 0.05f, -4.0f), o + new Vector3(0f, 1.4f, TavernBuilder.HalfDepth));
            yield return Picture(t, "tavern-door", o + new Vector3(0f, 0.05f, 4.0f), o + new Vector3(0f, 1.1f, -TavernBuilder.HalfDepth));
            yield return Picture(t, "tavern-bar", o + new Vector3(-1.5f, 0.05f, 2.2f), o + new Vector3(-5.75f, 1.2f, -0.3f));
            yield return Picture(t, "tavern-board", o + new Vector3(-1.0f, 0.05f, -2.2f), TavernBuilder.BoardCentre);
            yield return Picture(t, "tavern-chest", o + new Vector3(-3.6f, 0.05f, -2.4f), TavernBuilder.ChestCentre);
            // The bar end close up, from beside the door's -x side: the corner barrels near on the right, the round table,
            // the counter and shelves along the right, the chest at the far end. The dressing's middles are read from here.
            yield return Picture(t, "tavern-bar-end", o + BarEndAt, o + BarEndLook);
            bool dressingDrawn = true;
            if (art)
            {
                bool notMagenta = false;
                yield return DressingNotMagenta(root, ok => notMagenta = ok);
                dressingDrawn = DressingKeepsItsTextures(root) && notMagenta;
            }
            t.Report("dressingDrawsItsTexture", dressingDrawn);
            yield return DisplayCreature(t);

            // Frame time with every lantern lit, looking into the room from the door (both looks).
            float frameMs = float.NaN;
            yield return MedianFrameMs(o + new Vector3(0f, 0.05f, 4.0f), o + new Vector3(0f, 1.1f, -TavernBuilder.HalfDepth), ms => frameMs = ms);
            t.Report("tavernFrameMs", frameMs, 0f, FrameMsFloor);
            yield return FullCrewFrame(t, frameMs);

            // Grey box keeps its old lantern light, so the room reads (true with art, which has its own light keys).
            bool readable = true;
            if (!art) yield return GreyboxReadable(root, ok => readable = ok);
            t.Report("greyboxRoomIsReadable", readable);

            // The lanterns light the room and cast shadows (art; with -greybox these report true).
            bool floorLit = true, wallsLit = true, propShadow = true;
            if (art) yield return LanternLight(root, (f, w, p) => { floorLit = f; wallsLit = w; propShadow = p; });
            t.Report("everyLanternLightsTheFloor", floorLit);
            t.Report("wallsAreLitByLanterns", wallsLit);
            t.Report("propsCastLanternShadows", propShadow);

            bool closed = true;
            if (art) yield return NoBackground(root, ok => closed = ok);
            t.Report("shellShowsNoBackground", closed);
            t.Report("modelsFitTheirBodies", !art || ModelsFitTheirBodies(root));

            // The looks chest; this PC's saved look is put back afterwards.
            int savedColour = GameSettings.LookColour, savedHat = GameSettings.LookHat;
            yield return LooksChestChecks(t, run);

            // Leave: everything back as it was at the menu.
            if (run != null) run.Leave(); else session.Leave();
            yield return AutoTest.Until(() => !session.InSession && GameObject.Find("NetworkManager") == null, 3f);
            RestoreSavedLook(savedColour, savedHat);
            yield return new WaitForSeconds(0.3f);
            t.Report("offAfterLeaving", !tavern.Ashore && !root.gameObject.activeSelf);
            t.Report("backOnTheDinghy", !player.Swimming && Vector3.Distance(player.transform.position, Dinghy.Spawn) <= 0.5f);
            bool restored = art
                ? RenderSettings.ambientMode == AmbientMode.Trilight && Near(RenderSettings.ambientSkyColor, SceneLook.SeaSky)
                : RenderSettings.ambientMode == AmbientMode.Flat && Near(RenderSettings.ambientLight, SceneLook.M1Ambient);
            t.Report("ambientRestored", restored);
        }

        // ---- the looks chest (tavern-room) --------------------------------------------------------------

        // GameSettings' PlayerPrefs keys for the look (its Prefix + name).
        const string LookColourPref = "shipfaced.lookColour", LookHatPref = "shipfaced.lookHat";
        // Where a player stands to use the chest: on the floor, about 1.6 m from the top of its lid, toward the room. Written
        // from the chest, so moving it moves these (0.05 m above the floor, ChestLidTop under the lid's top).
        const float ChestLidTop = 0.65f;
        static readonly Vector3 AtChest = TavernBuilder.ChestCentre + new Vector3(1.05f, -ChestLidTop, 1.05f);
        // Beside the chest: along the -x wall, and along the -z wall (where facing straight away from it leaves the camera
        // little room).
        static readonly Vector3[] BesideChest =
        {
            TavernBuilder.ChestCentre + new Vector3(-0.35f, -ChestLidTop, 0.85f), TavernBuilder.ChestCentre + new Vector3(1.05f, -ChestLidTop, -0.15f),
        };

        // Any renderer of this window's own sailor draws.
        static bool OwnSailorDrawn()
        {
            var sailors = Sailors.Instance;
            Transform own = sailors != null ? sailors.LocalSailor : null;
            if (own == null) return false;
            foreach (var r in own.GetComponentsInChildren<Renderer>(true)) if (r.enabled && r.gameObject.activeInHierarchy) return true;
            return false;
        }

        // With the chest open: the lines from the camera's actual position to the sailor's knee (LooksChest.KneeM), the point
        // it orbits (the sailor's middle) and its head (LooksChest.HeadM) hit no collider but the player's own, and the
        // camera itself is not inside one.
        bool CameraSeesSailor(string where)
        {
            var rig = player.Rig;
            if (!rig.OrbitTarget.HasValue) return false;
            Vector3 cam = rig.transform.position, feet = player.transform.position;
            bool clear = true;
            foreach (Vector3 target in new[] { feet + Vector3.up * LooksChest.KneeM, rig.OrbitTarget.Value, feet + Vector3.up * LooksChest.HeadM })
                foreach (var hit in Physics.RaycastAll(cam, target - cam, Vector3.Distance(cam, target), ~0, QueryTriggerInteraction.Ignore))
                    if (!IsPlayer(hit.collider))
                    {
                        clear = false;
                        Debug.Log("tavern-room: chest camera " + where + ", sight line to " + F4(target.y - feet.y) + " m up the sailor hits " + hit.collider.name);
                    }
            foreach (var c in Physics.OverlapSphere(cam, 0.05f, ~0, QueryTriggerInteraction.Ignore))
                if (!IsPlayer(c)) { clear = false; Debug.Log("tavern-room: chest camera " + where + " stands inside " + c.name); }
            Debug.Log("tavern-room: chest camera " + where + " at " + cam.ToString("F2") + ", sees the sailor " + clear);
            return clear;
        }

        bool IsPlayer(Collider c) => c.transform == player.transform || c.transform.IsChildOf(player.transform);

        static void RestoreSavedLook(int colour, int hat)
        {
            GameSettings.LookColour = colour;
            GameSettings.LookHat = hat;
            GameSettings.Save();
            if (LookSync.Instance != null)
                LookSync.Instance.Wanted = new Look { Colour = colour < 0 ? (byte)255 : (byte)colour, Hat = (byte)hat };
        }

        // From the spot the chest is out of reach; at it the use key opens it, shows this window's sailor from the front
        // (picture chest-open), freezes the player and takes a choice, which the host shows and this PC saves; the use key
        // closes it. Then the player signs on alone, opens the chest again, and the board's go closes it before the black.
        IEnumerator LooksChestChecks(AutoTest t, RunFlow run)
        {
            var chest = LooksChest.Instance;
            var sync = LookSync.Instance;
            var rig = player.Rig;
            if (chest == null || sync == null || Sailors.Instance == null) { t.Report("chestOpens", false); yield break; }
            int me = session.LocalId;

            player.TeleportToDeck(TavernBuilder.Spot(0));
            yield return new WaitForSeconds(0.3f);
            player.LookAt(TavernBuilder.ChestCentre);
            bool reach = chest.InReach(player), used = player.AshoreUse != null && player.AshoreUse(player);
            t.Report("chestOutOfReachFromSpot", !reach && !used && !chest.Open);
            if (chest.Open) chest.Close();

            // At the chest, facing it: the use key opens it.
            player.TeleportToDeck(AtChest);
            yield return new WaitForSeconds(0.3f);
            player.LookAt(TavernBuilder.ChestCentre);
            bool opened = player.AshoreUse != null && player.AshoreUse(player);
            yield return null;
            yield return null;   // the camera has been placed since
            t.Report("chestOpens", opened && chest.Open);
            t.Report("ownSailorShown", chest.Open && OwnSailorDrawn());
            Vector3 cam = rig.transform.position, toCam = cam - player.transform.position;
            toCam.y = 0f;
            Vector3 forward = player.transform.forward;
            forward.y = 0f;
            float camDist = toCam.magnitude, camAngle = Vector3.Angle(forward, toCam);
            bool camInside = TavernBuilder.Inside.Contains(cam);
            Debug.Log("tavern-room: chest open, camera " + camDist.ToString("F2", CultureInfo.InvariantCulture) + " m from the player, "
                + camAngle.ToString("F1", CultureInfo.InvariantCulture) + " degrees off its forward, inside " + camInside);
            t.Report("cameraInFrontOfMe", chest.Open && camDist >= 1f && camDist <= 2.6f && camInside && camAngle <= 30f);
            bool seesSailor = chest.Open && CameraSeesSailor("at the chest");

            // Pushing forward while it is open walks nowhere.
            Vector3 before = player.transform.position;
            player.MoveInput = Vector3.forward;
            yield return new WaitForSeconds(0.5f);
            player.MoveInput = Vector3.zero;
            float moved = Vector3.Distance(player.transform.position, before);
            t.Report("cannotWalkWhileOpen", chest.Open && moved < 0.05f);

            // Start from a look that is not the one chosen, shown and saved, so the choice has something to change.
            sync.Request(L(1, 0));
            GameSettings.LookColour = 1;
            GameSettings.LookHat = 0;
            GameSettings.Save();
            yield return AutoTest.Until(() => sync.LookOf(me) == L(1, 0), 2f);
            chest.Choose(3, 2);
            yield return AutoTest.Until(() => sync.LookOf(me) == L(3, 2), 2f);
            t.Report("choosingChangesMyLook", sync.LookOf(me) == L(3, 2));
            t.Report("choiceSaved", GameSettings.LookColour == 3 && GameSettings.LookHat == 2
                && PlayerPrefs.GetInt(LookColourPref, -9) == 3 && PlayerPrefs.GetInt(LookHatPref, -9) == 2);
            yield return new WaitForSeconds(0.5f);   // the new hat built and coloured
            yield return t.Shot("chest-open");
            yield return ChestLooks(t, me);
            sync.Request(L(3, 2));   // back to the look chosen above
            yield return AutoTest.Until(() => sync.LookOf(me) == L(3, 2), 2f);

            // The use key again: shut, the sailor hidden, the camera back at the eye looking where the player looks.
            bool closed = player.AshoreUse != null && player.AshoreUse(player);
            yield return null;
            yield return null;
            t.Report("chestCloses", closed && !chest.Open);
            t.Report("ownSailorHiddenAgain", !chest.Open && !OwnSailorDrawn());
            t.Report("cameraBackInFirstPerson", rig.OrbitTarget == null && Vector3.Distance(rig.transform.position, player.Eye) <= 0.01f
                && Quaternion.Angle(rig.transform.rotation, Quaternion.Euler(player.Pitch, player.Yaw, 0f)) <= 0.5f);

            // Opened from beside the chest, along either wall: the camera still stands its full distance from the sailor,
            // inside the room (picture chest-open-from-the-side, from along the -x wall).
            bool roomy = true;
            for (int i = 0; i < BesideChest.Length; i++)
            {
                player.TeleportToDeck(BesideChest[i]);
                yield return new WaitForSeconds(0.3f);
                player.LookAt(TavernBuilder.ChestCentre);
                bool sideOpened = player.AshoreUse != null && player.AshoreUse(player) && chest.Open;
                yield return null;
                yield return null;
                Vector3 c = rig.transform.position, toSailor = player.transform.position - c;
                toSailor.y = 0f;
                bool inRoom = TavernBuilder.Inside.Contains(c);
                Debug.Log("tavern-room: chest opened from beside it at " + BesideChest[i].ToString("F2") + " (feet "
                    + Vector3.Distance(player.transform.position, TavernBuilder.ChestCentre).ToString("F2", CultureInfo.InvariantCulture)
                    + " m from the lid), opened " + sideOpened + ", camera " + toSailor.magnitude.ToString("F2", CultureInfo.InvariantCulture)
                    + " m from the sailor, inside " + inRoom);
                roomy &= sideOpened && toSailor.magnitude >= LooksChest.PullBackM - 0.01f && inRoom;
                seesSailor &= sideOpened && CameraSeesSailor("beside it " + i);
                if (i == 0)
                {
                    yield return new WaitForSeconds(0.3f);
                    yield return t.Shot("chest-open-from-the-side");
                }
                if (chest.Open) chest.Close();
                yield return null;
            }
            t.Report("chestCameraHasRoomFromTheSide", roomy);
            t.Report("chestCameraSeesTheSailor", seesSailor);

            // The settings panel opened over the chest shuts the chest (no picker live under the settings).
            player.TeleportToDeck(AtChest);
            yield return new WaitForSeconds(0.3f);
            bool openedForSettings = run != null && player.AshoreUse != null && player.AshoreUse(player) && chest.Open;
            if (run != null) run.SettingsOpen = true;
            yield return null;
            yield return null;
            bool shutBySettings = openedForSettings && !chest.Open && !player.Frozen && !OwnSailorDrawn() && rig.OrbitTarget == null;
            if (run != null) run.SettingsOpen = false;
            yield return null;
            t.Report("chestClosesWhenSettingsOpen", shutBySettings);
            if (chest.Open) chest.Close();

            // Signed on alone, the countdown runs; the chest is opened in it, and the board's go shuts it while the screen
            // is still fading (the picker would otherwise sit under the black and the camera come to behind the player).
            if (run == null) { t.Report("chestClosesWhenTheBoardSaysGo", false); yield break; }
            yield return SignAtBoard(0f);
            yield return AutoTest.Until(() => run.Sign == SignOnState.Countdown, 3f);
            player.TeleportToDeck(AtChest);
            yield return new WaitForSeconds(0.3f);
            bool reopened = player.AshoreUse != null && player.AshoreUse(player) && chest.Open;
            yield return AutoTest.Until(() => run.Departing, SignOn.CountdownSeconds + 2f);
            bool departing = run.Departing;
            yield return null;
            float alpha = ScreenFade.Instance != null ? ScreenFade.Instance.Alpha : float.NaN;
            Debug.Log("tavern-room: board says go, reopened " + reopened + ", departing " + departing + ", chest open " + chest.Open
                + ", fade " + alpha.ToString("F2", CultureInfo.InvariantCulture));
            t.Report("chestClosesWhenTheBoardSaysGo", reopened && departing && !chest.Open && !OwnSailorDrawn() && rig.OrbitTarget == null
                && !player.Frozen && alpha < 1f);
        }

        // ---- this window's sailor at the chest (tavern-room) --------------------------------------------

        // crewColoursNearTheirSwatch: under the test light, after one brightness factor fitted to all eight readings, each
        // reading is nearer its own swatch than any other and within CrewNearSwatch of it, and no raw reading is within
        // CrewFarFromMagenta of magenta. crewColoursSmallestGap: the eight under the tavern's own light, nearest pair at least
        // SmallestCrewGap apart. keptPaintStaysPut: the kept probe moves less than KeptMoves across the eight (test light).
        // chestCameraFramesEveryHat: at ChestFov, every point at least FrameEdge of the screen's height inside its edges.
        const float CrewNearSwatch = 0.2f, CrewFarFromMagenta = 0.3f, SmallestCrewGap = 0.08f, KeptMoves = 0.03f;
        const float ChestFov = 50f, FrameEdge = 0.02f;
        // The creature stood in the room for its pictures: the deck creature's model, in its own paint.
        const string DisplayCreatureModel = Nibbler.Model;
        const float DisplayCreatureIntoRoomM = 1.5f, DisplayCreatureShotM = 1.2f;

        // With the chest open, this window's own sailor: modelled unless grey box; the eight colours read at ProbeCrew under a
        // white shadowless test light from the camera (lanterns, sun and post-processing off) and under the tavern's own light,
        // ProbeKept under the test light (pictures chest-colour-0 to -7); every hat and the whole sailor framed at the
        // narrowest field of view (pictures chest-hat-1 to -5, hat-front-1 to -5, hat-side-1 to -5); then pictures from the side, the back, a shoulder and the face.
        IEnumerator ChestLooks(AutoTest t, int me)
        {
            var sailors = Sailors.Instance;
            var sync = LookSync.Instance;
            var rig = player.Rig;
            var cam = rig.Camera;
            bool art = !ArtLibrary.Greybox;
            t.Report("ownSailorIsModelledUnlessGreybox", sailors.Modelled(me) == art);
            Transform anchor = sailors.LocalSailor, model = SailorModel(anchor);
            Transform probeCrew = ArtLibrary.Part(model, "ProbeCrew"), probeKept = ArtLibrary.Part(model, "ProbeKept");
            Transform eye = ArtLibrary.Part(model, "EyeL"), pupil = ArtLibrary.Part(model, "PupilL");
            bool probes = art && probeCrew != null && probeKept != null && eye != null && pupil != null;
            if (art && !probes)
                Debug.Log("tavern-room: the sailor lacks a probe: ProbeCrew " + (probeCrew != null) + ", ProbeKept " + (probeKept != null)
                    + ", EyeL " + (eye != null) + ", PupilL " + (pupil != null));

            int n = Shipfaced.Sim.Looks.Colours;
            var swatch = new Color[n];
            for (int c = 0; c < n; c++) swatch[c] = PaletteSwap.Swatch(PaletteSwap.Crew0 + c);
            var tavern = new PixelProbe[n];
            var test = new PixelProbe[n];
            var lamps = Tavern.Instance != null && Tavern.Instance.Root != null ? Tavern.Instance.Root.GetComponentsInChildren<Light>(true) : new Light[0];
            var camData = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam);
            bool seen = true;
            for (int c = 0; c < n; c++)
            {
                sync.Request(L((byte)c, 0));
                yield return AutoTest.Until(() => sync.LookOf(me) == L((byte)c, 0), 2f);
                yield return new WaitForSeconds(0.3f);
                yield return t.Shot("chest-colour-" + c);
                if (!probes) continue;
                yield return ReadSailor(cam, probeCrew, probeKept, eye, pupil, p => tavern[c] = p);
                // The test light: the lanterns and the sun off, one white shadowless light along the camera, no grade.
                var sun = new System.Collections.Generic.List<Light>();
                foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.enabled && l.type == LightType.Directional) sun.Add(l);
                var lit = new System.Collections.Generic.List<Light>();
                foreach (var l in lamps) if (l.enabled) { l.enabled = false; lit.Add(l); }
                foreach (var l in sun) l.enabled = false;
                bool postWas = camData.renderPostProcessing;
                camData.renderPostProcessing = false;
                var light = new GameObject("CrewTestLight").AddComponent<Light>();
                light.type = LightType.Directional;
                light.transform.rotation = cam.transform.rotation;
                light.intensity = 1f;
                light.color = Color.white;
                light.shadows = LightShadows.None;
                yield return ReadSailor(cam, probeCrew, probeKept, eye, pupil, p => test[c] = p);
                UnityEngine.Object.Destroy(light.gameObject);
                camData.renderPostProcessing = postWas;
                foreach (var l in lit) l.enabled = true;
                foreach (var l in sun) l.enabled = true;
                seen &= tavern[c].AllOnScreen && test[c].AllOnScreen;
            }
            probes &= seen;

            bool near = false, kept = false;
            float gap = float.NaN;
            if (probes)
            {
                // One brightness factor for all eight: the least-squares fit of the readings onto their swatches.
                float num = 0f, den = 0f;
                for (int c = 0; c < n; c++)
                {
                    Color r = test[c].Colours[0];
                    num += r.r * swatch[c].r + r.g * swatch[c].g + r.b * swatch[c].b;
                    den += r.r * r.r + r.g * r.g + r.b * r.b;
                }
                float k = den > 0f ? num / den : float.NaN;
                near = !float.IsNaN(k);
                var line = new System.Text.StringBuilder("tavern-room: crew colours at ProbeCrew under the test light (brightness factor " + F4(k) + "):");
                for (int c = 0; c < n; c++)
                {
                    Color raw = test[c].Colours[0], scaled = raw * k;
                    float own = PixelProbe.Distance(scaled, swatch[c]), nearestOther = float.PositiveInfinity;
                    for (int o = 0; o < n; o++) if (o != c) nearestOther = Mathf.Min(nearestOther, PixelProbe.Distance(scaled, swatch[o]));
                    float magenta = PixelProbe.Distance(raw, Color.magenta);
                    near &= own <= CrewNearSwatch && own < nearestOther && magenta > CrewFarFromMagenta;
                    line.Append(' ').Append(c).Append(": raw ").Append(Rgb(raw)).Append(" scaled ").Append(Rgb(scaled)).Append(" swatch ").Append(Rgb(swatch[c]))
                        .Append(" own ").Append(F4(own)).Append(" nearest other ").Append(F4(nearestOther)).Append(" magenta ").Append(F4(magenta)).Append(';');
                }
                Debug.Log(line.ToString());

                gap = float.PositiveInfinity;
                line = new System.Text.StringBuilder("tavern-room: crew colours at ProbeCrew under the tavern's light:");
                for (int c = 0; c < n; c++) line.Append(' ').Append(c).Append(' ').Append(Rgb(tavern[c].Colours[0])).Append(';');
                line.Append(" pairwise:");
                for (int a = 0; a < n; a++)
                    for (int b = a + 1; b < n; b++)
                    {
                        float d = PixelProbe.Distance(tavern[a].Colours[0], tavern[b].Colours[0]);
                        gap = Mathf.Min(gap, d);
                        line.Append(' ').Append(a).Append('-').Append(b).Append(' ').Append(F4(d));
                    }
                Debug.Log(line.Append("; smallest ").Append(F4(gap)).ToString());

                float spread = 0f;
                line = new System.Text.StringBuilder("tavern-room: ProbeKept under the test light:");
                for (int a = 0; a < n; a++)
                {
                    line.Append(' ').Append(a).Append(' ').Append(Rgb(test[a].Colours[1])).Append(';');
                    for (int b = a + 1; b < n; b++) spread = Mathf.Max(spread, PixelProbe.Distance(test[a].Colours[1], test[b].Colours[1]));
                }
                kept = spread < KeptMoves;
                Debug.Log(line.Append(" most apart ").Append(F4(spread)).ToString());

                line = new System.Text.StringBuilder("tavern-room: EyeL white and PupilL (tavern light | test light):");
                for (int c = 0; c < n; c++)
                    line.Append(' ').Append(c).Append(": white ").Append(Rgb(tavern[c].Colours[2])).Append(" | ").Append(Rgb(test[c].Colours[2]))
                        .Append(", pupil ").Append(Rgb(tavern[c].Colours[3])).Append(" | ").Append(Rgb(test[c].Colours[3])).Append(';');
                Debug.Log(line.ToString());
            }
            t.Report("crewColoursNearTheirSwatch", !art || near);
            if (art) t.Report("crewColoursSmallestGap", gap, SmallestCrewGap, 2f);
            else t.Report("crewColoursSmallestGap", true);
            t.Report("crewColoursDifferInTavernLight", !art || (!float.IsNaN(gap) && gap >= SmallestCrewGap && gap <= 2f));
            t.Report("keptPaintStaysPut", !art || kept);

            // Every hat, the top of the head and the feet inside the frame at the narrowest field of view.
            bool framed = true;
            for (int h = 0; h < Shipfaced.Sim.Looks.Hats; h++)
            {
                sync.Request(L(3, (byte)h));
                yield return AutoTest.Until(() => sync.LookOf(me) == L(3, (byte)h), 2f);
                yield return new WaitForSeconds(0.3f);
                if (h > 0)
                {
                    yield return t.Shot("chest-hat-" + h);
                    // The hat on the head, close: from the front and from the side.
                    Transform socket = ArtLibrary.Part(model, "HatSocket");
                    Vector3 hatAt = socket != null ? socket.position : anchor.position + Vector3.up * 0.8f;
                    yield return CloseShot(t, "hat-front-" + h, anchor, hatAt, false);
                    yield return CloseShot(t, "hat-side-" + h, anchor, hatAt, false, 90f);
                }
                float fovWas = GameSettings.Fov;
                GameSettings.Fov = ChestFov;
                yield return null;
                yield return null;   // the camera has taken the field of view
                framed &= (sailors.HatOf(me) != null) == (h > 0) && Framed(cam, anchor, sailors.HatOf(me), "hat " + h);
                GameSettings.Fov = fovWas;
            }
            yield return null;
            t.Report("chestCameraFramesEveryHat", framed);

            // From the side and the back: the camera where the rig would put it with the player turned 90 and 180 degrees.
            sync.Request(L(3, 2));
            yield return AutoTest.Until(() => sync.LookOf(me) == L(3, 2), 2f);
            yield return new WaitForSeconds(0.3f);
            foreach (var (deg, name) in new[] { (90f, "sailor-side"), (180f, "sailor-back") })
            {
                if (!rig.OrbitTarget.HasValue) break;
                rig.enabled = false;
                Vector3 target = rig.OrbitTarget.Value, dir = Quaternion.Euler(0f, player.Yaw + deg, 0f) * Vector3.forward;
                float d = Mathf.Clamp(CameraRig.RoomAhead(target, dir), 0f, LooksChest.PullBackM);
                rig.transform.SetPositionAndRotation(target + dir * d, Quaternion.LookRotation(-dir, Vector3.up));
                yield return null;
                yield return t.Shot(name);
                rig.enabled = true;
                yield return null;
            }

            // A shoulder and the face from about 1 m, without a hat.
            sync.Request(L(3, 0));
            yield return AutoTest.Until(() => sync.LookOf(me) == L(3, 0), 2f);
            yield return new WaitForSeconds(0.3f);
            if (anchor != null)
            {
                Transform armR = ArtLibrary.Part(model, "ArmR"), eyeR = ArtLibrary.Part(model, "EyeR");
                yield return CloseShot(t, "sailor-shoulder-rest", anchor, armR != null ? armR.position : anchor.position + Vector3.up * 0.6f, true);
                Vector3 face = eye != null && eyeR != null ? (eye.position + eyeR.position) * 0.5f : anchor.position + Vector3.up * 0.5f;
                yield return CloseShot(t, "sailor-face", anchor, face, false);
            }
        }

        // The rendered pixels at ProbeCrew, ProbeKept, a point on the left eye's white and the left pupil.
        static IEnumerator ReadSailor(Camera cam, Transform crew, Transform kept, Transform eye, Transform pupil, Action<PixelProbe> done)
        {
            var p = new PixelProbe(cam, crew.position, kept.position, EyeWhitePoint(cam, eye, pupil), pupil.position);
            yield return p.Read();
            done(p);
        }

        // A point on the eye's white as the camera sees it: off the eye's centre, away from the pupil across the screen, by
        // 0.55 of the eye's radius.
        static Vector3 EyeWhitePoint(Camera cam, Transform eye, Transform pupil)
        {
            var r = eye.GetComponent<Renderer>();
            float radius = r != null ? Mathf.Max(r.bounds.extents.x, Mathf.Max(r.bounds.extents.y, r.bounds.extents.z)) : 0.1f;
            Vector3 away = eye.position - pupil.position;
            away -= Vector3.Project(away, cam.transform.forward);
            if (away.sqrMagnitude < 1e-4f) away = cam.transform.up;
            return eye.position + away.normalized * (0.55f * radius);
        }

        // Every corner of the hat's renderer bounds (each renderer's own box), the top of the sailor (its highest renderer, the hat aside) and its feet
        // (the player's position) on screen, at least FrameEdge of the screen's height inside every edge.
        bool Framed(Camera cam, Transform sailor, Transform hat, string what)
        {
            if (sailor == null) return false;
            var points = new System.Collections.Generic.List<Vector3> { player.transform.position };
            float top = float.NegativeInfinity;
            foreach (var r in sailor.GetComponentsInChildren<Renderer>())
                if (r.enabled && (hat == null || !r.transform.IsChildOf(hat))) top = Mathf.Max(top, r.bounds.max.y);
            points.Add(new Vector3(player.transform.position.x, top, player.transform.position.z));
            if (hat != null)
            {
                // The corners of each hat renderer's own box (its local bounds, turned and scaled with it). The world box would
                // stand corners up to 0.7 m in front of the head when the player faces a diagonal.
                var rs = hat.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) return false;
                foreach (var r in rs)
                {
                    Bounds lb = r.localBounds;
                    for (int k = 0; k < 8; k++)
                        points.Add(r.transform.TransformPoint(lb.center + Vector3.Scale(lb.extents, new Vector3((k & 1) == 0 ? -1f : 1f, (k & 2) == 0 ? -1f : 1f, (k & 4) == 0 ? -1f : 1f))));
                }
            }
            float edge = FrameEdge * cam.pixelHeight, least = float.PositiveInfinity;
            bool ok = !float.IsInfinity(top);
            foreach (Vector3 p in points)
            {
                Vector3 s = cam.WorldToScreenPoint(p);
                float room = s.z > 0f ? Mathf.Min(Mathf.Min(s.x, cam.pixelWidth - s.x), Mathf.Min(s.y, cam.pixelHeight - s.y)) : float.NegativeInfinity;
                least = Mathf.Min(least, room);
                ok &= room >= edge;
            }
            Debug.Log("tavern-room: chest camera at " + F4(cam.fieldOfView) + " degrees, " + what + ": nearest point " + F4(least) + " px inside an edge (want "
                + F4(edge) + "), top of the sailor " + F4(top - player.transform.position.y) + " m above the feet, framed " + ok);
            return ok;
        }

        static string Rgb(Color c) => "(" + F4(c.r) + ", " + F4(c.g) + ", " + F4(c.b) + ")";

        // A creature model stood on the floor DisplayCreatureIntoRoomM into the room from spot 0, facing the door: pictures
        // creature-front, creature-side and creature-back from DisplayCreatureShotM away. Nothing with -greybox.
        IEnumerator DisplayCreature(AutoTest t)
        {
            if (ArtLibrary.Greybox) yield break;
            var rig = player.Rig;
            var holder = new GameObject("DisplayCreature").transform;
            Vector3 floor = TavernBuilder.Spot(0) + Vector3.back * DisplayCreatureIntoRoomM;
            floor.y = TavernBuilder.Origin.y;
            holder.SetPositionAndRotation(floor + Vector3.up * (Nibbler.Height * 0.5f), Quaternion.identity);
            ArtLibrary.Attach(DisplayCreatureModel, holder, ownMaterials: true);
            bool was = rig.enabled;
            rig.enabled = false;
            foreach (var (name, dir) in new[] { ("creature-front", holder.forward), ("creature-side", holder.right), ("creature-back", -holder.forward) })
            {
                Vector3 at = holder.position + dir * DisplayCreatureShotM + Vector3.up * 0.35f;
                rig.transform.SetPositionAndRotation(at, Quaternion.LookRotation(holder.position - at, Vector3.up));
                yield return null;
                yield return t.Shot(name);
            }
            rig.enabled = was;
            UnityEngine.Object.Destroy(holder.gameObject);
            yield return null;
        }

        // A full crew in view (art only): FullCrewSailors display sailors (the model with its own materials, one per crew
        // colour, each in a hat) in a row FullCrewSailorZ into the room and FullCrewCreatures display Nibblers in front of
        // them, all facing the door, then tavernFrameMs's camera, lights and method again: tavernFrameMsFullCrew. Without
        // the figures that reading equals tavernFrameMs within noise, so fullCrewFiguresInView counts the figures actually
        // standing there: a sailor counts if its model and hat are built and draw its crew's texture, a creature if its model
        // is built, and either only if every corner of its renderers' bounds is inside the camera's view (the frustum; whether
        // furniture hides part of one is not checked). Picture tavern-full-crew. Every figure is destroyed afterwards. With
        // -greybox nothing is built and both keys report true, as the other art-only numbers do.
        const int FullCrewSailors = 8, FullCrewCreatures = 4;
        const float FullCrewSailorZ = 0.4f, FullCrewSailorStep = 0.7f, FullCrewCreatureZ = 1.3f, FullCrewCreatureStep = 1.1f;

        IEnumerator FullCrewFrame(AutoTest t, float emptyMs)
        {
            if (ArtLibrary.Greybox)
            {
                t.Report("tavernFrameMsFullCrew", true);
                t.Report("fullCrewFiguresInView", true);
                yield break;
            }
            Vector3 o = TavernBuilder.Origin;
            var holder = new GameObject("DisplayCrew").transform;
            var sailors = new System.Collections.Generic.List<(Transform model, Transform hat, Renderer body, int colour)>();
            var creatures = new System.Collections.Generic.List<Transform>();
            for (int i = 0; i < FullCrewSailors; i++)
            {
                var s = new GameObject("DisplaySailor" + i).transform;
                s.SetParent(holder, false);
                s.position = o + new Vector3((i - (FullCrewSailors - 1) * 0.5f) * FullCrewSailorStep, 0.85f, FullCrewSailorZ);
                s.rotation = Quaternion.identity;   // facing +z, the door
                Transform m = ArtLibrary.Attach(Sailors.Model, s, ownMaterials: true);
                if (m == null) continue;
                int colour = i % Shipfaced.Sim.Looks.Colours;
                foreach (var r in m.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] imported = r.sharedMaterials, mats = new Material[imported.Length];
                    for (int k = 0; k < imported.Length; k++) mats[k] = Sailors.CrewMaterial(imported[k], colour);
                    r.sharedMaterials = mats;
                }
                Transform socket = ArtLibrary.Part(m, "HatSocket"), body = ArtLibrary.Part(m, "Body");
                Transform hat = null;
                if (socket != null)
                {
                    int hatIndex = 1 + i % (Sailors.HatModels.Length - 1);
                    hat = ArtLibrary.Attach(Sailors.HatModels[hatIndex], socket);
                    if (hat != null)
                    {
                        hat.localScale *= Sailors.HatScale;
                        foreach (var f in hat.GetComponentsInChildren<MeshFilter>(true))
                            f.sharedMesh = PaletteSwap.Recoloured(f.sharedMesh, PaletteSwap.Crew0, PaletteSwap.Crew0 + colour);
                    }
                }
                sailors.Add((m, hat, body != null ? body.GetComponent<Renderer>() : null, colour));
            }
            for (int i = 0; i < FullCrewCreatures; i++)
            {
                var c = new GameObject("DisplayNibbler" + i).transform;
                c.SetParent(holder, false);
                c.position = o + new Vector3((i - (FullCrewCreatures - 1) * 0.5f) * FullCrewCreatureStep, Nibbler.Height * 0.5f, FullCrewCreatureZ);
                c.rotation = Quaternion.identity;
                Transform m = ArtLibrary.Attach(DisplayCreatureModel, c, ownMaterials: true);
                if (m != null) creatures.Add(m);
            }
            long tris = 0;
            foreach (var f in holder.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = f.GetComponent<Renderer>();
                if (r == null || !r.enabled || f.sharedMesh == null) continue;
                for (int s = 0; s < f.sharedMesh.subMeshCount; s++) tris += f.sharedMesh.GetIndexCount(s) / 3;
            }

            float ms = float.NaN;
            yield return MedianFrameMs(o + new Vector3(0f, 0.05f, 4.0f), o + new Vector3(0f, 1.1f, -TavernBuilder.HalfDepth), v => ms = v);
            Camera cam = player.Rig.Camera;
            int inView = 0;
            foreach (var (model, hat, body, colour) in sailors)
            {
                bool drawn = hat != null && body != null && body.sharedMaterial != null
                    && Array.Exists(body.sharedMaterial.GetTexturePropertyNames(), p => body.sharedMaterial.GetTexture(p) == Sailors.CrewTexture(colour));
                if (drawn && InView(cam, model)) inView++;
            }
            foreach (var m in creatures) if (InView(cam, m)) inView++;
            Debug.Log("tavern-room: full crew in view: " + sailors.Count + " sailors and " + creatures.Count + " creatures built, " + inView + " of "
                + (FullCrewSailors + FullCrewCreatures) + " counted in view, their triangles " + tris + "; frame ms " + ms.ToString("F2", CultureInfo.InvariantCulture)
                + " against " + emptyMs.ToString("F2", CultureInfo.InvariantCulture) + " without them");
            t.Report("tavernFrameMsFullCrew", ms, 0f, FrameMsFloor);
            t.Report("fullCrewFiguresInView", inView, FullCrewSailors + FullCrewCreatures, FullCrewSailors + FullCrewCreatures);
            yield return new WaitForSeconds(0.2f);
            yield return t.Shot("tavern-full-crew");
            UnityEngine.Object.Destroy(holder.gameObject);
            yield return null;
        }

        // Every corner of the bounds of every renderer under `model` is in front of the camera and inside its view.
        static bool InView(Camera cam, Transform model)
        {
            var rs = model.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return false;
            foreach (var r in rs)
            {
                Bounds b = r.bounds;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((k & 1) == 0 ? -1f : 1f, (k & 2) == 0 ? -1f : 1f, (k & 4) == 0 ? -1f : 1f));
                    Vector3 v = cam.WorldToViewportPoint(corner);
                    if (v.z <= 0f || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f) return false;
                }
            }
            return true;
        }

        // ---- tavern-signon ------------------------------------------------------------------------------

        // Where a player stands to use the board (on the floor in front of it) and somewhere in the room well out of its reach.
        static readonly Vector3 AtBoard = new Vector3(0f, -1.4f, 0.8f), FarFromBoard = new Vector3(0f, -1.4f, 4.5f);
        const float HostSide = -0.5f, JoinerSide = 0.5f;

        Vector3 OwnSpot => TavernBuilder.Spot(Tavern.Instance.SpotIndexOf(session.LocalId));

        bool AtOwnSpot()
        {
            var tavern = Tavern.Instance;
            return tavern != null && tavern.Ashore && !player.Swimming && Vector3.Distance(player.transform.position, OwnSpot) <= 0.3f;
        }

        // The other player as this window draws them: inside the room.
        bool OtherAshore(int other)
        {
            Transform a = players.AvatarOf(other);
            return a != null && TavernBuilder.Inside.Contains(a.position);
        }

        bool OtherAtTheirSpot(int other)
        {
            Transform a = players.AvatarOf(other);
            return a != null && Flat(a.position, TavernBuilder.Spot(Tavern.Instance.SpotIndexOf(other))) <= 0.3f;
        }

        bool NobodySigned()
        {
            foreach (int id in session.PlayerIds) if (run.HasSigned(id)) return false;
            return run.Sign == SignOnState.Waiting;
        }

        static bool SignalSays(AutoTest t, string name, string content) =>
            FixScenarios.HasSignal(t, name) && File.ReadAllText(FixScenarios.SignalPath(t, name)) == content;

        // The seconds the board's clock text shows (Copy.BoardClock, "m:ss"); -1 when empty or not a clock.
        static int ClockSeconds(string text)
        {
            if (string.IsNullOrEmpty(text)) return -1;
            string[] p = text.Split(':');
            return p.Length == 2 && int.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int m)
                && int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int s) ? m * 60 + s : -1;
        }

        // The HUD's player lines: one per player in the session, each with its name and whether it has signed.
        bool HudLists(VoyageHud hud, int a, bool aSigned, int b, bool bSigned)
        {
            string shown = hud.DockLine;
            if (shown == null || shown.Split('\n').Length != session.PlayerIds.Count) return false;
            return shown.Contains(Copy.SignedEntry(Copy.PlayerName(a, session.LocalId), aSigned))
                && shown.Contains(Copy.SignedEntry(Copy.PlayerName(b, session.LocalId), bSigned));
        }

        IEnumerator StandAtBoard(float side, Vector3 offset)
        {
            player.TeleportToDeck(TavernBuilder.BoardCentre + offset + Vector3.right * side);
            player.LookAt(TavernBuilder.BoardCentre);
            yield return new WaitForSeconds(0.8f);   // the host has this window's pose by now
        }

        IEnumerator SignAtBoard(float side)
        {
            yield return StandAtBoard(side, AtBoard);
            run.RequestSign(true);
        }

        // Joins the host through the menu, retrying every few seconds (the host may not be listening yet).
        IEnumerator JoinUntilIn(float seconds, float retry)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!session.InSession && Time.realtimeSinceStartup < end)
            {
                if (!session.IsClient) menu.Join("127.0.0.1");
                yield return AutoTest.Until(() => session.InSession || !session.IsClient, retry);
                if (!session.InSession && session.IsClient) yield return AutoTest.Until(() => session.InSession, 2f);
                if (!session.InSession) yield return new WaitForSeconds(0.5f);
            }
        }

        // The most the camera tilts off the horizon over a short while.
        IEnumerator CameraTilt(float seconds, Action<float> done)
        {
            var rig = player.Rig;
            float tilt = 0f;
            for (float s0 = Time.time; Time.time - s0 < seconds;)
            {
                yield return null;
                Quaternion horizon = rig.transform.rotation * Quaternion.Inverse(Quaternion.Euler(rig.Pitch, rig.Yaw, 0f));
                tilt = Mathf.Max(tilt, Vector3.Angle(horizon * Vector3.up, Vector3.up));
            }
            done(tilt);
        }

        // What a window saw of one departure: whether the host was departing (and then accepting joins), how black the
        // screen went, and (host) how long the voyage had been under way when the fade back in began.
        sealed class Departure
        {
            public bool SawDeparting, AcceptedWhileDeparting, FadingIn;
            public float MaxAlpha, UnderWayAtFadeIn = float.NaN;
        }

        IEnumerator WatchDeparture(Departure d, Func<bool> keepGoing)
        {
            var fade = ScreenFade.Instance;
            var sim = SimSync.Instance;
            while (keepGoing())
            {
                if (run.Departing)
                {
                    d.SawDeparting = true;
                    if (session.IsHost) d.AcceptedWhileDeparting |= session.AcceptingJoins;
                }
                d.MaxAlpha = Mathf.Max(d.MaxAlpha, fade.Alpha);
                if (!d.FadingIn && d.MaxAlpha >= 1f && fade.Alpha < 1f)
                {
                    d.FadingIn = true;
                    d.UnderWayAtFadeIn = sim.Clock.Progress01 * VoyageClock.Seconds / sim.ClockScale;
                }
                yield return null;
            }
        }

        // What a window saw of the other player's sailor coming back ashore: sampled every frame from the payout until it
        // stands at its tavern spot. Seen at sea (body below SnapLowY) and at the spot, never in between.
        sealed class ReturnWatch
        {
            public bool Done, SawAtSea, ReachedSpot;
            public int Frames, Between;
            public float WorstY = float.NaN;
        }

        // Body heights (the drawn capsule centre, 0.85 m above the feet) between the dinghy and the room: the deck and the
        // sea are below 5 m, the room floor is at 60 m.
        const float SnapLowY = 5f, SnapHighY = 55f, ReturnWatchSeconds = 20f;

        IEnumerator WatchOtherGoAshore(int other, ReturnWatch w)
        {
            float end = Time.realtimeSinceStartup + ReturnWatchSeconds;
            while (Time.realtimeSinceStartup < end)
            {
                Transform a = players.AvatarOf(other);
                if (a != null)
                {
                    float y = a.position.y;
                    w.Frames++;
                    if (y < SnapLowY) w.SawAtSea = true;
                    if (y >= SnapLowY && y <= SnapHighY) { w.Between++; if (float.IsNaN(w.WorstY)) w.WorstY = y; }
                    if (w.SawAtSea && y > SnapHighY && OtherAtTheirSpot(other)) { w.ReachedSpot = true; break; }
                }
                yield return null;
            }
            w.Done = true;
        }

        // Host: a fast voyage arrives rather than sinks, whatever the Nibbler opens.
        static IEnumerator KeepAfloat(Func<bool> keepGoing)
        {
            var sim = SimSync.Instance;
            while (keepGoing())
            {
                if (sim.Hull.Flood01 > 0.4f && !sim.Hull.PastTheLine) sim.HostBail((sim.Hull.Flood01 - 0.3f) * HullModel.CapacityLitres);
                yield return null;
            }
        }

        IEnumerator TavernSignOn(AutoTest t)
        {
            RunFlow.FastSignOn = true;
            RunFlow.FastVoyage = true;
            GameSettings.SloshExaggeration = 0f;
            yield return null;
            bool host = t.IsHost;
            var tavern = Tavern.Instance;
            var fade = ScreenFade.Instance;
            var sim = SimSync.Instance;
            if (tavern == null || fade == null || run == null) { t.Report("tavernAndFadeBuilt", false); yield break; }

            // Arriving: ashore at this window's own spot within 2 s of being in the session; nothing here calls GoAshore.
            if (host) menu.Host(); else yield return JoinUntilIn(30f, 3f);
            bool joined = session.InSession;
            if (joined) yield return AutoTest.Until(AtOwnSpot, 2f);
            t.Report(host ? "ashoreByItselfAfterHosting" : "ashoreByItselfAfterJoining", joined && AtOwnSpot());
            if (!joined) yield break;
            yield return AutoTest.Until(() => session.PlayerIds.Count >= 2, 40f);
            float bothInAt = Time.realtimeSinceStartup;
            int other = fix.OtherPlayer();
            if (other < 0) { t.Report("bothInSession", false); yield break; }
            yield return AutoTest.Until(() => tavern.Ashore && OtherAshore(other) && OtherAtTheirSpot(other), 3f);
            t.Report("bothAshore", tavern.Ashore && OtherAshore(other));
            bool spots = tavern.SpotIndexOf(session.LocalId) != tavern.SpotIndexOf(other) && AtOwnSpot() && OtherAtTheirSpot(other);
            if (!spots)
            {
                Transform a = players.AvatarOf(other);
                bool relayed = players.TryGetLastState(other, out Vector3 last, out _, out bool swimming);
                Debug.Log("tavern-signon: spots, " + (Time.realtimeSinceStartup - bothInAt).ToString("F2", CultureInfo.InvariantCulture)
                    + " s after both in, ashore " + tavern.Ashore + ", ids " + string.Join(",", session.PlayerIds)
                    + ", mine " + tavern.SpotIndexOf(session.LocalId) + " at " + player.transform.position.ToString("F3")
                    + " (spot " + OwnSpot.ToString("F3") + "), theirs " + tavern.SpotIndexOf(other) + " drawn at "
                    + (a != null ? a.position.ToString("F3") : "nowhere") + ", last pose " + (relayed ? last.ToString("F3") + (swimming ? " swimming" : "") : "none")
                    + " (spot " + TavernBuilder.Spot(tavern.SpotIndexOf(other)).ToString("F3") + ")");
            }
            t.Report("spotsDiffer", spots);
            // Neither window moves on until both have checked, so the other is still standing at its spot while this one
            // looks. The 3 s bound above covers the joiner arriving (the roster over the 100 ms lag, GoAshore the next frame),
            // its pose relayed at 30 Hz over the lag, and the drawn avatar following at rate 18 (0.3 s from 60 m away): about
            // 1 s, so 3 s is three times that.
            FixScenarios.Signal(t, (host ? "host" : "joiner") + "-spots-checked");
            yield return FixScenarios.WaitSignal(t, (host ? "joiner" : "host") + "-spots-checked", 10f);

            var board = NoticeBoard.Instance;
            var hud = UnityEngine.Object.FindFirstObjectByType<VoyageHud>();
            if (board == null || hud == null) { t.Report("boardAndHudBuilt", false); yield break; }
            string meTag = host ? "host" : "joiner", themTag = host ? "joiner" : "host";
            int hostId = host ? session.LocalId : other, joinerId = host ? other : session.LocalId;

            // The joiner, still at its spot by the door: out of the board's reach, and the use key there does nothing.
            if (!host)
            {
                bool reach = board.InReach(player), used = board.PressUse(player);
                yield return new WaitForSeconds(1f);   // a sign it sent would have come back by now
                t.Report("notInReachFromTheDoor", !reach && !used && NobodySigned());
            }

            // The joiner signs far from the board: refused. (It unsigns afterwards, which changes nothing here; in a build
            // that wrongly accepted the sign it stops the last call before it runs out.)
            if (host)
            {
                yield return FixScenarios.WaitSignal(t, "far-signed", 20f);
                yield return new WaitForSeconds(2f);
                t.Report("signFarFromBoardRefused", FixScenarios.HasSignal(t, "far-signed") && !run.HasSigned(other) && run.Sign == SignOnState.Waiting);
                FixScenarios.Signal(t, "far-checked");
            }
            else
            {
                yield return StandAtBoard(JoinerSide, FarFromBoard);
                run.RequestSign(true);
                FixScenarios.Signal(t, "far-signed");
                yield return FixScenarios.WaitSignal(t, "far-checked", 20f);
                run.RequestSign(false);
            }
            yield return new WaitForSeconds(0.5f);

            // The joiner signs at the board, alone: the last call, on both windows. Then it unsigns: waiting again.
            if (!host) yield return SignAtBoard(JoinerSide);
            yield return AutoTest.Until(() => run.Sign == SignOnState.LastCall, 5f);
            float left = run.SignSecondsLeft;
            Debug.Log("tavern-signon: last call seen with " + left.ToString("F3", CultureInfo.InvariantCulture) + " s left");
            t.Report("clientAloneStartsLastCall", run.Sign == SignOnState.LastCall && left >= 1f && left <= 3.1f);
            if (!host) run.RequestSign(false);
            yield return AutoTest.Until(() => run.Sign == SignOnState.Waiting, 3f);
            t.Report("unsignStopsLastCall", run.Sign == SignOnState.Waiting && !run.HasSigned(other) && !run.HasSigned(session.LocalId));

            // The host's old cast-off call, nobody signed and no key pressed: nothing happens.
            if (host)
            {
                run.HostCastOff();
                FixScenarios.Signal(t, "cast-off-tried");
            }
            else yield return FixScenarios.WaitSignal(t, "cast-off-tried", 10f);
            yield return new WaitForSeconds(1f);
            t.Report("oldKeysDoNothing", sim.Clock.Phase == VoyagePhase.Dock && !run.Departing && NobodySigned());

            // Both sign, with the host's board at full speed (FastSignOn off) so its 5 s countdown and 30 s last call leave
            // time for the checks; FastSignOn goes back on once the countdown restarts, for the fast departure and return.
            // The joiner signs with the use key (AshoreUse, what E calls ashore), alone first: one knife. The host signs:
            // the countdown and two knives, each in its signer's colour. The joiner pulls its knife with the use key: the
            // last call and one knife, and the board's clock read by both windows at one moment. It signs again: the
            // countdown restarts, and runs out into the departure. Each window waits for the other to have looked before
            // anything changes.
            var d1 = new Departure();
            bool watch1 = true;
            t.StartCoroutine(WatchDeparture(d1, () => watch1));
            if (host)
            {
                RunFlow.FastSignOn = false;
                yield return StandAtBoard(HostSide, AtBoard);
                FixScenarios.Signal(t, "host-at-board");
                yield return FixScenarios.WaitSignal(t, "joiner-used", 15f);
                yield return AutoTest.Until(() => run.HasSigned(other), 3f);
                t.Report("useKeySigns", SignalSays(t, "joiner-used", "True") && run.HasSigned(other));
            }
            else
            {
                yield return FixScenarios.WaitSignal(t, "host-at-board", 15f);
                yield return StandAtBoard(JoinerSide, AtBoard);
                t.Report("inReachAtTheBoard", board.InReach(player));
                bool used = player.AshoreUse != null && player.AshoreUse(player);
                FixScenarios.Signal(t, "joiner-used", used ? "True" : "False");
                yield return AutoTest.Until(() => run.HasSigned(session.LocalId), 3f);
                t.Report("useKeySigns", used && run.HasSigned(session.LocalId));
            }
            yield return AutoTest.Until(() => board.KnivesShown == 1, 2f);
            t.Report("oneKnifeShown", board.KnivesShown == 1 && run.HasSigned(joinerId) && !run.HasSigned(hostId));
            FixScenarios.Signal(t, meTag + "-saw-one-knife");
            yield return FixScenarios.WaitSignal(t, themTag + "-saw-one-knife", 10f);

            if (host) run.RequestSign(true);
            yield return AutoTest.Until(() => run.Sign == SignOnState.Countdown, 5f);
            t.Report("countdownRuns", run.Sign == SignOnState.Countdown);
            yield return AutoTest.Until(() => board.KnivesShown == 2, 2f);
            t.Report("twoKnivesShown", board.KnivesShown == 2);
            Color jk = board.KnifeColourOf(joinerId), hk = board.KnifeColourOf(hostId), js = Sailors.Instance.ColourOf(joinerId);
            Debug.Log("tavern-signon: joiner's knife " + jk + ", sailor " + js + ", host's knife " + hk);
            t.Report("knifeIsTheSignersColour", jk.a > 0f && hk.a > 0f && PixelProbe.Distance(jk, js) <= 0.02f && PixelProbe.Distance(jk, hk) > 0.15f);
            yield return t.Shot("board-two-knives");
            FixScenarios.Signal(t, meTag + "-saw-two-knives");
            yield return FixScenarios.WaitSignal(t, themTag + "-saw-two-knives", 10f);

            // The joiner pulls its knife: the last call again, and only the host's knife.
            bool unsignUsed = false;
            if (!host)
            {
                unsignUsed = player.AshoreUse != null && player.AshoreUse(player);
                FixScenarios.Signal(t, "joiner-unsigned", unsignUsed ? "True" : "False");
            }
            else yield return FixScenarios.WaitSignal(t, "joiner-unsigned", 10f);
            yield return AutoTest.Until(() => run.Sign == SignOnState.LastCall, 3f);
            bool backToLastCall = run.Sign == SignOnState.LastCall;
            yield return AutoTest.Until(() => board.KnivesShown == 1 && !run.HasSigned(joinerId), 2f);
            if (host) unsignUsed = SignalSays(t, "joiner-unsigned", "True");
            t.Report("useKeyUnsigns", unsignUsed && !run.HasSigned(joinerId) && run.HasSigned(hostId));
            t.Report("knivesBackToOne", board.KnivesShown == 1 && board.KnifeColourOf(joinerId).a == 0f && board.KnifeColourOf(hostId).a > 0f);

            // The board's clock during the last call, read by both windows at one moment: a wall-clock time the host names a
            // second ahead (both processes share this machine's clock), so the readings are of the same instant.
            long clockAt = 0;
            if (host)
            {
                clockAt = DateTime.UtcNow.Ticks + TimeSpan.TicksPerSecond;
                FixScenarios.Signal(t, "clock-at", clockAt.ToString(CultureInfo.InvariantCulture));
            }
            else
            {
                yield return FixScenarios.WaitSignal(t, "clock-at", 10f);
                if (FixScenarios.HasSignal(t, "clock-at"))
                    long.TryParse(File.ReadAllText(FixScenarios.SignalPath(t, "clock-at")), NumberStyles.Integer, CultureInfo.InvariantCulture, out clockAt);
            }
            yield return AutoTest.Until(() => DateTime.UtcNow.Ticks >= clockAt, 3f);
            string clock = board.ClockText;
            bool lastCallAtReading = run.Sign == SignOnState.LastCall;
            int mySeconds = ClockSeconds(clock);
            FixScenarios.Signal(t, meTag + "-clock", mySeconds.ToString(CultureInfo.InvariantCulture));
            yield return FixScenarios.WaitSignal(t, themTag + "-clock", 10f);
            int theirSeconds = -1;
            if (FixScenarios.HasSignal(t, themTag + "-clock"))
                int.TryParse(File.ReadAllText(FixScenarios.SignalPath(t, themTag + "-clock")), NumberStyles.Integer, CultureInfo.InvariantCulture, out theirSeconds);
            Debug.Log("tavern-signon: the board's clock read \"" + clock + "\" (" + mySeconds + " s) here, " + theirSeconds + " s in the other window");
            t.Report("clockTextShowsDuringLastCall", lastCallAtReading && clock != "" && mySeconds >= 0 && theirSeconds >= 0
                && Mathf.Abs(mySeconds - theirSeconds) <= 1);
            t.Report("hudListsBothPlayers", HudLists(hud, hostId, true, joinerId, false));
            if (host) t.Report("joinAddressStillShown", tavern.Ashore && !string.IsNullOrEmpty(hud.AddressShown));
            yield return t.Shot("tavern-hud");
            yield return ClockBehindASailor(t, host, board);
            FixScenarios.Signal(t, meTag + "-clock-checked");
            yield return FixScenarios.WaitSignal(t, themTag + "-clock-checked", 10f);

            if (!host) run.RequestSign(true);
            yield return AutoTest.Until(() => run.Sign == SignOnState.Countdown, 2f);
            float restarted = run.SignSecondsLeft;
            if (host) RunFlow.FastSignOn = true;
            Debug.Log("tavern-signon: countdown restarted with " + restarted.ToString("F3", CultureInfo.InvariantCulture) + " s left");
            t.Report("countdownRestarted", backToLastCall && run.Sign == SignOnState.Countdown && restarted > 0.4f);

            // Go: the fade, coming to on the dinghy, and the voyage under way.
            bool afloat = host;
            if (host) t.StartCoroutine(KeepAfloat(() => afloat));
            yield return AutoTest.Until(() => sim.Clock.Phase == VoyagePhase.Sailing, 6f);
            bool sailing = sim.Clock.Phase == VoyagePhase.Sailing;
            float sailedAt = Time.realtimeSinceStartup;
            yield return new WaitForSeconds(1f);   // the other's pose at sea relayed and drawn
            Transform oa = players.AvatarOf(other);
            Vector3 me = player.transform.position;
            t.Report("fadeWentBlack", d1.MaxAlpha >= 1f);
            t.Report("atSeaOnTheDinghy", !tavern.Ashore && Dinghy.InFootprint(me) && !player.Swimming);
            t.Report("deckSpotsDiffer", oa != null && Flat(me, oa.position) > 0.4f);
            t.Report("voyageUnderWay", sailing && sim.Clock.Phase == VoyagePhase.Sailing);
            if (host)
            {
                int want = NibblerBrain.CountFor(2, 1);
                t.Report("nibblersAboard", crew.All.Count, want, want);
                // Read once the fade back in has begun (up to 3 s after sailing), so a cast-off at the wrong time reads as
                // a number. The right build casts off at the end of the black and fades in that frame: a frame or two.
                yield return AutoTest.Until(() => d1.FadingIn, Mathf.Max(0f, sailedAt + 3f - Time.realtimeSinceStartup));
                Debug.Log("tavern-signon: under way at fade-in " + d1.UnderWayAtFadeIn.ToString("F4", CultureInfo.InvariantCulture) + " s");
                t.Report("clockStartedAfterTheBlack", d1.UnderWayAtFadeIn, 0f, 0.2999f);
                t.Report("joinsClosed", !session.AcceptingJoins);
                // A number, so that "false" (0) is the passing value: 1 if the host took joins while departing.
                t.Report("acceptingJoinsDuringFade", d1.SawDeparting ? (d1.AcceptedWhileDeparting ? 1f : 0f) : float.NaN, 0f, 0f);
            }
            yield return AutoTest.Until(() => fade.Alpha <= 0f, Mathf.Max(0f, sailedAt + 2f - Time.realtimeSinceStartup));
            t.Report("fadeCleared", fade.Alpha <= 0f);
            watch1 = false;

            // The voyage arrives; with no key pressed, everyone is back ashore at their own spot.
            yield return AutoTest.Until(() => run.Current == RunFlow.View.Payout, 60f);
            afloat = false;
            // The other player's sailor, watched every frame from here (the payout, while it is still on the dinghy) until
            // it stands at its spot: it jumps ashore, never seen on the way up.
            var rw = new ReturnWatch();
            if (run.Current == RunFlow.View.Payout) t.StartCoroutine(WatchOtherGoAshore(other, rw));
            else rw.Done = true;
            t.Report("payoutShown", run.Current == RunFlow.View.Payout);
            yield return AutoTest.Until(() => AtOwnSpot() && OtherAshore(other), 5f);
            t.Report("returnedByItself", tavern.Ashore && OtherAshore(other));
            t.Report("backAtOwnSpot", AtOwnSpot());
            t.Report("nobodySignedAfterReturn", NobodySigned());
            yield return null;   // the board has drawn a frame since the room came back on
            t.Report("clockTextEmptyWhileWaiting", run.Sign == SignOnState.Waiting && board.ClockText == "");
            if (host) t.Report("joinsOpenAgain", session.AcceptingJoins);
            yield return AutoTest.Until(() => rw.Done, ReturnWatchSeconds);
            Debug.Log("tavern-signon: the other's sailor going ashore, " + rw.Frames + " frames, seen at sea " + rw.SawAtSea + ", at its spot "
                + rw.ReachedSpot + ", " + rw.Between + " frames between the dinghy and the room (first at y "
                + rw.WorstY.ToString("F2", CultureInfo.InvariantCulture) + ")");
            t.Report("otherSailorSnapsAshore", rw.Done && rw.SawAtSea && rw.ReachedSpot && rw.Between == 0);
            // Neither window moves on (the second sign-on walks to the board) until both have watched the other arrive.
            FixScenarios.Signal(t, meTag + "-watched-return");
            yield return FixScenarios.WaitSignal(t, themTag + "-watched-return", 20f);

            // A second voyage: both sign and come to, and the host sinks the hull.
            if (host)
            {
                FixScenarios.Signal(t, "host-returned");
                yield return AutoTest.Until(() => run.HasSigned(other), 15f);
                yield return SignAtBoard(HostSide);
            }
            else
            {
                yield return FixScenarios.WaitSignal(t, "host-returned", 15f);
                yield return SignAtBoard(JoinerSide);
            }
            yield return AutoTest.Until(() => sim.Clock.Phase == VoyagePhase.Sailing, 8f);
            if (host)
            {
                RunFlow.FastSignOn = false;   // this payout returns at normal speed, so the swimmers are seen first
                yield return new WaitForSeconds(1.5f);   // come to and faded in
                sim.HostAddWater(HullModel.LineAt * HullModel.CapacityLitres + 10f);
                sim.Hull.Tick(HullModel.SinkSeconds + 1f, sim.SiteUnderWater);
            }
            yield return AutoTest.Until(() => run.Current == RunFlow.View.Payout, 25f);
            yield return AutoTest.Until(() => player.Swimming && players.IsSwimming(other), 5f);
            t.Report("swimmingAtThePayout", run.Current == RunFlow.View.Payout && player.Swimming && players.IsSwimming(other));
            yield return AutoTest.Until(AtOwnSpot, 25f);
            yield return new WaitForSeconds(0.3f);
            float tilt = float.NaN;
            yield return CameraTilt(0.5f, v => tilt = v);
            t.Report("ashoreAndDryAfterSinking", AtOwnSpot() && !player.Swimming && tilt <= 0.1f);

            if (host)
            {
                yield return FixScenarios.WaitSignal(t, "joiner-done", 20f);
                run.Leave();
            }
            else
            {
                FixScenarios.Signal(t, "joiner-done");
                yield return new WaitForSeconds(0.5f);
                run.Leave();
            }
            yield return null;
        }

        // The board's clock is hidden by a player standing in front of it: the host's window looks, the joiner stands in
        // the way. Read from the rendered frame at a grid of points over the clock's bounds (each the mean of a 5x5 pixel
        // block), once with the clock drawn and once with its renderer off for one frame. With nothing in front, drawing the
        // clock changes some point clearly (clockDrawnWhenNothingInFront). With the joiner's sailor between the camera and
        // the clock, drawing it changes no point, and the points read something other than the bare board: the sailor
        // (clockHiddenBehindASailor). The grid and the drawn-minus-undrawn difference stand in for one digit-stroke pixel:
        // the strokes are thin and antialiased and where they fall depends on the font and the digits shown, but some grid
        // point lands on a stroke, and a clock drawn over the sailor changes it there.
        const float ClockShowsAbove = 0.1f, ClockHiddenBelow = 0.03f, SomethingInFront = 0.1f;

        IEnumerator ClockBehindASailor(AutoTest t, bool host, NoticeBoard board)
        {
            Renderer clockR = board.ClockRenderer;
            if (host)
            {
                Bounds b = clockR.bounds;
                player.LookAt(b.center);
                yield return new WaitForSeconds(0.3f);
                Vector3[] points = ClockGrid(b);
                Color[] onClear = null, offClear = null, onBlocked = null, offBlocked = null;
                yield return ReadOnOff(clockR, points, (on, off) => { onClear = on; offClear = off; });
                float clear = MaxDifference(onClear, offClear);
                bool showing = board.ClockText != "";
                Vector3 eye = player.Eye;
                FixScenarios.Signal(t, "host-clock-clear", string.Join(" ", Array.ConvertAll(new[] { eye.x, eye.y, eye.z, b.center.x, b.center.y, b.center.z },
                    v => v.ToString("R", CultureInfo.InvariantCulture))));
                yield return FixScenarios.WaitSignal(t, "joiner-blocking", 10f);
                yield return new WaitForSeconds(1.2f);   // the joiner's pose relayed and its sailor caught up with it
                yield return ReadOnOff(clockR, points, (on, off) => { onBlocked = on; offBlocked = off; });
                float blocked = MaxDifference(onBlocked, offBlocked);
                float inFront = MeanDifference(offBlocked, offClear);
                bool showingBlocked = board.ClockText != "";
                Debug.Log("tavern-signon: clock drawn minus undrawn, most at any point: " + clear.ToString("F3", CultureInfo.InvariantCulture)
                    + " with nothing in front, " + blocked.ToString("F3", CultureInfo.InvariantCulture) + " with the joiner in front; the view behind changed by "
                    + inFront.ToString("F3", CultureInfo.InvariantCulture) + " (" + points.Length + " points)");
                t.Report("clockDrawnWhenNothingInFront", showing && clear > ClockShowsAbove);
                t.Report("clockHiddenBehindASailor", showingBlocked && !float.IsNaN(blocked) && blocked < ClockHiddenBelow && inFront > SomethingInFront);
                yield return t.Shot("clock-behind-sailor");
                FixScenarios.Signal(t, "host-clock-blocked");
            }
            else
            {
                yield return FixScenarios.WaitSignal(t, "host-clock-clear", 15f);
                float[] v = new float[6];
                string[] parts = FixScenarios.HasSignal(t, "host-clock-clear") ? File.ReadAllText(FixScenarios.SignalPath(t, "host-clock-clear")).Split(' ') : new string[0];
                for (int i = 0; i < 6 && i < parts.Length; i++) float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]);
                Vector3 eye = new Vector3(v[0], v[1], v[2]), clockAt = new Vector3(v[3], v[4], v[5]);
                Vector3 stand = Vector3.Lerp(eye, clockAt, 0.4f);
                player.TeleportToDeck(new Vector3(stand.x, player.transform.position.y, stand.z));
                player.LookAt(eye);
                yield return new WaitForSeconds(0.3f);
                FixScenarios.Signal(t, "joiner-blocking");
                yield return FixScenarios.WaitSignal(t, "host-clock-blocked", 15f);
            }
        }

        // Seven across and three up over the middle 80% of the clock's bounds (the text lies in the board's x-y plane).
        static Vector3[] ClockGrid(Bounds b)
        {
            var points = new Vector3[21];
            for (int i = 0; i < 7; i++)
                for (int j = 0; j < 3; j++)
                    points[i * 3 + j] = new Vector3(Mathf.Lerp(b.min.x, b.max.x, 0.1f + 0.8f * i / 6f), Mathf.Lerp(b.min.y, b.max.y, 0.25f + 0.25f * j), b.center.z);
            return points;
        }

        // The frame at the points with the clock drawn, then with its renderer off for one frame; null when off screen.
        IEnumerator ReadOnOff(Renderer r, Vector3[] points, Action<Color[], Color[]> done)
        {
            var cam = player.Rig.Camera;
            var on = new PixelProbe(cam, points);
            yield return on.Read();
            r.enabled = false;
            var off = new PixelProbe(cam, points);
            yield return off.Read();
            r.enabled = true;
            done(on.AllOnScreen ? on.Colours : null, off.AllOnScreen ? off.Colours : null);
        }

        static float MaxDifference(Color[] a, Color[] b)
        {
            if (a == null || b == null) return float.NaN;
            float most = 0f;
            for (int i = 0; i < a.Length; i++) most = Mathf.Max(most, PixelProbe.Distance(a[i], b[i]));
            return most;
        }

        static float MeanDifference(Color[] a, Color[] b)
        {
            if (a == null || b == null) return float.NaN;
            float sum = 0f;
            for (int i = 0; i < a.Length; i++) sum += PixelProbe.Distance(a[i], b[i]);
            return sum / a.Length;
        }

        // shellShowsNoBackground: camera poses inside the room (position, then the point looked at; null looks straight up),
        // room frame. The tavern-back and tavern-door views at eye height, 0.3 m above the floor along the middle seam,
        // straight up at the ceiling's middle, grazing along the +x wall's dado, and close on the counter's front.
        static readonly (string name, Vector3 at, Vector3? look)[] SeeThroughPoses =
        {
            ("back", new Vector3(0f, 1.65f, -4.0f), new Vector3(0f, 1.4f, TavernBuilder.HalfDepth)),
            ("door", new Vector3(0f, 1.65f, 4.0f), new Vector3(0f, 1.1f, -TavernBuilder.HalfDepth)),
            ("low-middle", new Vector3(0f, 0.3f, 4.6f), new Vector3(0f, 0.3f, -TavernBuilder.HalfDepth)),
            ("ceiling", new Vector3(0f, 1.6f, 0f), null),
            ("east-dado", new Vector3(6.7f, 0.8f, -4.4f), new Vector3(6.95f, 0.6f, 4.6f)),
            ("counter-front", new Vector3(-4.75f, 0.6f, 0.9f), new Vector3(-5.4f, 0.6f, -0.5f)),
        };

        // For the read only, everything that is not the room (and the chest and the dressing) is hidden and the camera clears to Backdrop with no post
        // processing (which would shift the colour) and no HUD over the frame; from each pose, the whole frame is read and
        // pixels near Backdrop are counted. done gets true when every pose counts none. All of it is put back.
        IEnumerator NoBackground(Transform root, Action<bool> done)
        {
            var rig = player.Rig;
            Camera cam = rig.Camera;
            var camData = cam.GetUniversalAdditionalCameraData();
            var hidden = new System.Collections.Generic.List<Renderer>();
            Transform chest = root.Find("Chest"), dressing = root.Find(TavernBuilder.DressingGroup);
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (r.enabled && (!r.transform.IsChildOf(root) || (chest != null && r.transform.IsChildOf(chest))
                    || (dressing != null && r.transform.IsChildOf(dressing)))) { r.enabled = false; hidden.Add(r); }
            var hud = UnityEngine.Object.FindFirstObjectByType<VoyageHud>();
            bool hudWas = hud != null && hud.enabled, postWas = camData.renderPostProcessing;
            Color clearWas = cam.backgroundColor;
            CameraClearFlags flagsWas = cam.clearFlags;
            if (hud != null) hud.enabled = false;
            camData.renderPostProcessing = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Backdrop;
            rig.enabled = false;
            Vector3 posWas = rig.transform.position;
            Quaternion rotWas = rig.transform.rotation;

            bool none = true;
            Vector3 o = TavernBuilder.Origin;
            foreach (var pose in SeeThroughPoses)
            {
                Vector3 at = o + pose.at;
                Quaternion turn = pose.look.HasValue ? Quaternion.LookRotation(o + pose.look.Value - at, Vector3.up) : Quaternion.LookRotation(Vector3.up, Vector3.forward);
                rig.transform.SetPositionAndRotation(at, turn);
                int count = -1;
                RectInt where = default;
                float rest = float.NaN;
                yield return PixelProbe.CountGreenDominant(GreenDominant, (n, rect, most) => { count = n; where = rect; rest = most; });
                Debug.Log("tavern-room: see-through at pose " + pose.name + ": " + count + " green-dominant pixels"
                    + (count > 0 ? " within x " + where.xMin + "-" + (where.xMax - 1) + ", y " + where.yMin + "-" + (where.yMax - 1) + " (from bottom left, " + Screen.width + " x " + Screen.height + ")" : "")
                    + "; largest green excess among the rest " + F4(rest));
                none &= count == 0;
            }

            rig.transform.SetPositionAndRotation(posWas, rotWas);
            rig.enabled = true;
            cam.backgroundColor = clearWas;
            cam.clearFlags = flagsWas;
            camData.renderPostProcessing = postWas;
            if (hud != null) hud.enabled = hudWas;
            foreach (var r in hidden) if (r != null) r.enabled = true;
            yield return null;
            done(none);
        }

        // The lantern light keys, read from the rendered frame (post-processing as the player sees it) with the camera set
        // to a pose for each read (the rig off, the HUD off; the player stands at spot 0, out of every line read):
        //   everyLanternLightsTheFloor: for each lantern, the floor under it is brighter by more than LampAdds with that
        //   lantern on than with it off (the camera on the room's middle line, 1.7 m up, the floor point off the screen's centre).
        //   wallsAreLitByLanterns: the +x wall's plaster at 1.5 m between the posts at z = +-1.25, 3.1 m from the two
        //   lanterns at x = 4.5, is brighter than WallLit with the lanterns on, and the lanterns add more than WallLampAdds
        //   to it (the fill alone puts it above WallLit, so the second half is what catches walls gone dull between the pools).
        //   propsCastLanternShadows: a 0.4 x 1.0 x 0.4 m test box on the floor beside the shadow-casting lantern nearest the
        //   room's middle (its near face 0.4 m out from under it): a floor point 1.0 m out, in the box's shadow, is darker by
        //   more than LampAdds than with the box removed.
        const float LampAdds = 0.03f, WallLit = 0.08f, WallLampAdds = 0.1f;

        IEnumerator LanternLight(Transform root, Action<bool, bool, bool> done)
        {
            var rig = player.Rig;
            var hud = UnityEngine.Object.FindFirstObjectByType<VoyageHud>();
            bool hudWas = hud != null && hud.enabled;
            player.TeleportToDeck(TavernBuilder.Spot(0));
            yield return new WaitForSeconds(0.3f);
            if (hud != null) hud.enabled = false;
            rig.enabled = false;
            Vector3 posWas = rig.transform.position;
            Quaternion rotWas = rig.transform.rotation;
            Vector3 o = TavernBuilder.Origin;
            var lamps = new Light[LanternCount];
            for (int i = 0; i < LanternCount; i++)
            {
                Transform l = root.Find("Lantern" + i);
                lamps[i] = l != null ? l.GetComponentInChildren<Light>(true) : null;
            }
            PixelProbe probe = null;

            // Each lantern on, then off.
            bool floor = true;
            for (int i = 0; i < LanternCount; i++)
            {
                if (lamps[i] == null) { floor = false; Debug.Log("tavern-room: no light in Lantern" + i); continue; }
                Vector3 l = lamps[i].transform.position, under = new Vector3(l.x, o.y, l.z);
                Vector3 at = new Vector3(l.x, o.y + 1.7f, o.z), aim = under + Vector3.right * 0.4f;
                yield return ReadFrom(at, aim, new[] { under }, p => probe = p);
                float on = probe.MeanBrightness;
                bool seen = probe.AllOnScreen;
                lamps[i].enabled = false;
                yield return ReadFrom(at, aim, new[] { under }, p => probe = p);
                float off = probe.MeanBrightness;
                seen &= probe.AllOnScreen;
                lamps[i].enabled = true;
                Debug.Log("tavern-room: floor under lantern " + i + " " + (under - o).ToString("F2") + ": on " + F4(on) + ", off " + F4(off)
                    + ", shadows " + lamps[i].shadows + ", on screen " + seen);
                floor &= seen && on - off > LampAdds;
            }

            // The +x wall, every lantern on, then every lantern off.
            Vector3 wall = o + new Vector3(TavernBuilder.HalfWidth, 1.5f, 0f);
            Vector3 wallAt = o + new Vector3(3.5f, 1.6f, -1.5f), wallAim = wall + new Vector3(0f, 0.2f, 0.5f);
            yield return ReadFrom(wallAt, wallAim, new[] { wall }, p => probe = p);
            float wallOn = probe.MeanBrightness;
            bool wallSeen = probe.AllOnScreen;
            foreach (var l in lamps) if (l != null) l.enabled = false;
            yield return ReadFrom(wallAt, wallAim, new[] { wall }, p => probe = p);
            float wallOff = probe.MeanBrightness;
            wallSeen &= probe.AllOnScreen;
            foreach (var l in lamps) if (l != null) l.enabled = true;
            Debug.Log("tavern-room: +x wall at 1.5 m: lanterns on " + F4(wallOn) + ", off " + F4(wallOff) + ", on screen " + wallSeen);
            bool walls = wallSeen && wallOn > WallLit && wallOn - wallOff > WallLampAdds;

            // The test box beside the shadow lantern nearest the middle.
            Light shadowLamp = null;
            foreach (var l in lamps)
                if (l != null && l.shadows != LightShadows.None && (shadowLamp == null || Flat(l.transform.position, o) < Flat(shadowLamp.transform.position, o)))
                    shadowLamp = l;
            bool shadow = false;
            if (shadowLamp == null) Debug.Log("tavern-room: no lantern casts shadows");
            else
            {
                Vector3 l = shadowLamp.transform.position, under = new Vector3(l.x, o.y, l.z);
                Vector3 outward = new Vector3(Mathf.Sign(l.x - o.x), 0f, 0f), toMiddle = new Vector3(0f, 0f, -Mathf.Sign(l.z - o.z));
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = "TestBox";
                box.transform.SetParent(root, true);
                box.transform.position = under + outward * 0.6f + Vector3.up * 0.5f;
                box.transform.localScale = new Vector3(0.4f, 1.0f, 0.4f);
                box.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("Mats/Tool");
                Vector3 dark = under + outward * 1.0f;
                Vector3 boxAt = dark + toMiddle * 1.6f + Vector3.up * 1.6f, boxAim = dark + outward * 0.4f;
                yield return ReadFrom(boxAt, boxAim, new[] { dark }, p => probe = p);
                float with = probe.MeanBrightness;
                bool seen = probe.AllOnScreen;
                box.SetActive(false);
                yield return ReadFrom(boxAt, boxAim, new[] { dark }, p => probe = p);
                float without = probe.MeanBrightness;
                seen &= probe.AllOnScreen;
                UnityEngine.Object.Destroy(box);
                Debug.Log("tavern-room: floor in the test box's shadow at " + (dark - o).ToString("F2") + " (lantern " + shadowLamp.transform.parent.name
                    + "): with the box " + F4(with) + ", without " + F4(without) + ", on screen " + seen);
                shadow = seen && without - with > LampAdds;
            }

            rig.transform.SetPositionAndRotation(posWas, rotWas);
            rig.enabled = true;
            if (hud != null) hud.enabled = hudWas;
            yield return null;
            done(floor, walls, shadow);
        }

        // modelsFitTheirBodies (art): the Blender models and the bodies players collide with have not drifted apart.
        //   The shell model's renderer bounds against the room's interior grown by what the model may stand outside it, and
        //   the counter model's against the counter and shelf bodies together, each face within FitWithin.
        //   Each lantern's top is within LanternUnderBeam of the underside of the shell's Beams part straight above it.
        //   The chest's model and each dressing body's model against that body (FitsItsBody), each face within FitWithin.
        const float ShellBehindWalls = 0.06f;      // tavern.py BOARD_T: the wall boards and backings behind each wall plane
        const float ShellBelowFloor = 0.04f;       // tavern.py FLOOR_T: the floor boards under the floor's top
        const float ShellAboveCeiling = 0.04f;     // tavern.py _wall_model: the wall backings reach Z0 + H + 0.04
        // tavern.py counter(): the shelf uprights run back to COUNTER_BACK / 2 - 0.005, 0.095 behind the shelf body's back
        // (the body stands SHELF_GAP 0.1 off the wall, as the back board does); the counter faces +x, so that is -x.
        const float ShelfUprightsBehind = 0.095f;
        const float FitWithin = 0.02f, LanternUnderBeam = 0.05f;

        static bool ModelsFitTheirBodies(Transform root)
        {
            bool ok = true;
            Transform floor = root.Find("Floor"), counter = root.Find("Counter"), shelf = root.Find("Shelf");
            Transform shell = floor != null ? floor.Find("Model") : null, counterModel = counter != null ? counter.Find("Model") : null;
            if (shell == null || counterModel == null || shelf == null)
            {
                Debug.Log("tavern-room: modelsFitTheirBodies: shell model " + (shell != null) + ", counter model " + (counterModel != null) + ", shelf " + (shelf != null));
                return false;
            }
            Bounds inside = TavernBuilder.Inside;
            Vector3 roomMin = inside.min - new Vector3(ShellBehindWalls, ShellBelowFloor, ShellBehindWalls);
            Vector3 roomMax = inside.max + new Vector3(ShellBehindWalls, ShellAboveCeiling, ShellBehindWalls);
            ok &= FacesFit("shell", RendererBounds(shell), roomMin, roomMax);

            Bounds bodies = counter.GetComponent<Collider>().bounds;
            bodies.Encapsulate(shelf.GetComponent<Collider>().bounds);
            ok &= FacesFit("counter", RendererBounds(counterModel), bodies.min - new Vector3(ShelfUprightsBehind, 0f, 0f), bodies.max);

            // The lanterns hang from the beams: a ray straight up from 0.1 m under each lantern's top meets the Beams part
            // within LanternUnderBeam of that top.
            Transform beams = ArtLibrary.Part(shell, "Beams");
            var filters = beams != null ? beams.GetComponentsInChildren<MeshFilter>(true) : new MeshFilter[0];
            if (filters.Length == 0) { Debug.Log("tavern-room: modelsFitTheirBodies: no Beams part in the shell model"); return false; }
            for (int i = 0; i < TavernBuilder.LanternCount; i++)
            {
                Transform lantern = root.Find("Lantern" + i);
                if (lantern == null) { ok = false; continue; }
                Vector3 top = lantern.position + Vector3.up * (lantern.lossyScale.y * 0.5f);
                float hit = float.PositiveInfinity;
                bool readable = true;
                foreach (var f in filters)
                {
                    Mesh m = f.sharedMesh;
                    if (m == null) continue;
                    if (!m.isReadable) { readable = false; continue; }
                    hit = Mathf.Min(hit, UpwardHit(m, f.transform.localToWorldMatrix, top + Vector3.down * 0.1f));
                }
                float gap = float.IsInfinity(hit) ? float.NaN : hit - 0.1f;
                bool under = readable && !float.IsNaN(gap) && Mathf.Abs(gap) <= LanternUnderBeam;
                Debug.Log("tavern-room: Lantern" + i + " top " + (top - TavernBuilder.Origin).ToString("F3") + ": beam underside "
                    + (float.IsNaN(gap) ? "not above it" : F4(gap) + " m above its top") + (readable ? "" : " (a Beams mesh is not readable)") + ", under a beam " + under);
                ok &= under;
            }

            // The chest and every dressing body with a collider: the model against its own body (FitsItsBody).
            ok &= FitsItsBody("chest", root.Find("Chest"));
            for (int i = 0; i < TavernBuilder.Dressing.Length; i++)
                if (TavernBuilder.Dressing[i].Collider) ok &= FitsItsBody(DressingLabel(i), DressingHolder(root, i));
            return ok;
        }

        // A body's model, in the body's own frame (turned with it, unscaled, so a yaw does not grow the boxes), against the
        // body's box collider: each face within FitWithin. The taken-in models are fitted to their specs' sizes by the
        // intake, and the bodies are built at those sizes, so no allowance is needed.
        static bool FitsItsBody(string what, Transform body)
        {
            BoxCollider box = body != null ? body.GetComponent<BoxCollider>() : null;
            Transform model = body != null ? body.Find("Model") : null;
            if (box == null || model == null)
            {
                Debug.Log("tavern-room: modelsFitTheirBodies: " + what + ": body " + (body != null) + ", box collider " + (box != null) + ", model " + (model != null));
                return false;
            }
            Matrix4x4 toBody = Matrix4x4.TRS(body.position, body.rotation, Vector3.one).inverse;
            bool any = false;
            Bounds b = default;
            foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null) continue;
                Bounds mb = f.sharedMesh.bounds;
                Matrix4x4 m = toBody * f.transform.localToWorldMatrix;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1f : 1f, (k & 2) == 0 ? -1f : 1f, (k & 4) == 0 ? -1f : 1f));
                    Vector3 p = m.MultiplyPoint3x4(corner);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            Vector3 scale = body.lossyScale, centre = Vector3.Scale(box.center, scale), size = Vector3.Scale(box.size, scale);
            if (!any) { Debug.Log("tavern-room: modelsFitTheirBodies: " + what + " has no mesh"); return false; }
            return FacesFit(what, b, centre - size * 0.5f, centre + size * 0.5f);
        }

        static Bounds RendererBounds(Transform model)
        {
            var rs = model.GetComponentsInChildren<Renderer>(true);
            Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds(model.position, Vector3.zero);
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        // Logs every face's difference (model minus body, outward positive) and passes when each is within FitWithin.
        static bool FacesFit(string what, Bounds model, Vector3 min, Vector3 max)
        {
            float[] diff =
            {
                min.x - model.min.x, model.max.x - max.x, min.y - model.min.y, model.max.y - max.y, min.z - model.min.z, model.max.z - max.z,
            };
            string[] faces = { "-x", "+x", "-y", "+y", "-z", "+z" };
            bool ok = true;
            var line = new System.Text.StringBuilder("tavern-room: " + what + " model bounds against its bodies (outward positive):");
            for (int k = 0; k < 6; k++)
            {
                line.Append(' ').Append(faces[k]).Append(' ').Append(F4(diff[k]));
                ok &= Mathf.Abs(diff[k]) <= FitWithin;
            }
            Debug.Log(line.Append(", fits ").Append(ok).ToString());
            return ok;
        }

        // The distance up from `from` to the nearest triangle of the mesh (world space) straight above it; infinity if none.
        static float UpwardHit(Mesh mesh, Matrix4x4 toWorld, Vector3 from)
        {
            Vector3[] v = mesh.vertices;
            for (int k = 0; k < v.Length; k++) v[k] = toWorld.MultiplyPoint3x4(v[k]);
            float best = float.PositiveInfinity;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                int[] tri = mesh.GetTriangles(s);
                for (int k = 0; k + 2 < tri.Length; k += 3)
                {
                    Vector3 a = v[tri[k]], b = v[tri[k + 1]], c = v[tri[k + 2]];
                    // Where the vertical line through `from` crosses the triangle, by barycentric coordinates in x-z.
                    float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                    if (Mathf.Abs(d) < 1e-9f) continue;
                    float u = ((b.z - c.z) * (from.x - c.x) + (c.x - b.x) * (from.z - c.z)) / d;
                    float w = ((c.z - a.z) * (from.x - c.x) + (a.x - c.x) * (from.z - c.z)) / d;
                    if (u < 0f || w < 0f || u + w > 1f) continue;
                    float y = u * a.y + w * b.y + (1f - u - w) * c.y;
                    if (y >= from.y) best = Mathf.Min(best, y - from.y);
                }
            }
            return best;
        }

        // greyboxRoomIsReadable (grey box): the room is neither blown out nor black, every lantern lit, the HUD off.
        //   The floor directly under each lantern, read the way everyLanternLightsTheFloor reads it (the camera on the room's
        //   middle line 1.7 m up, aimed 0.4 m beside the point so it is off the crosshair): its brightest channel strictly
        //   between GreyFloorDarkest and GreyFloorBrightest.
        //   The far wall at 1.5 m, beside the notice board, from the door pose (the shellShowsNoBackground "door" pose): its
        //   brightest channel strictly between GreyWallDarkest and GreyWallBrightest.
        static readonly Vector3 GreyDoorAt = new Vector3(0f, 1.65f, 4.0f), GreyDoorLook = new Vector3(0f, 1.1f, -TavernBuilder.HalfDepth);
        static readonly Vector3 GreyWallPoint = new Vector3(0.6f, 1.5f, -TavernBuilder.HalfDepth);
        // Measured (final fix wave), brightest channel: grey box as committed, floor under the lanterns 0.4549 to 0.4863, wall
        // 0.2659; with the art lamp numbers in grey box (the blown-out room), floor 0.8275 to 0.9012, wall 0.4706. Each upper
        // bound sits at least 0.1 from both; the lower bounds are 0.3 and 0.1 under the committed readings.
        const float GreyFloorDarkest = 0.15f, GreyFloorBrightest = 0.65f, GreyWallDarkest = 0.15f, GreyWallBrightest = 0.37f;

        IEnumerator GreyboxReadable(Transform root, Action<bool> done)
        {
            var rig = player.Rig;
            var hud = UnityEngine.Object.FindFirstObjectByType<VoyageHud>();
            bool hudWas = hud != null && hud.enabled;
            player.TeleportToDeck(TavernBuilder.Spot(0));
            yield return new WaitForSeconds(0.3f);
            if (hud != null) hud.enabled = false;
            rig.enabled = false;
            Vector3 posWas = rig.transform.position;
            Quaternion rotWas = rig.transform.rotation;
            Vector3 o = TavernBuilder.Origin;
            PixelProbe probe = null;
            bool ok = true;
            var line = new System.Text.StringBuilder("tavern-room: grey box readable: floor under lantern (brightest channel)");
            for (int i = 0; i < LanternCount; i++)
            {
                Transform lantern = root.Find("Lantern" + i);
                Light lamp = lantern != null ? lantern.GetComponentInChildren<Light>(true) : null;
                if (lamp == null) { ok = false; line.Append(' ').Append(i).Append(": no light;"); continue; }
                Vector3 l = lamp.transform.position, under = new Vector3(l.x, o.y, l.z);
                yield return ReadFrom(new Vector3(l.x, o.y + 1.7f, o.z), under + Vector3.right * 0.4f, new[] { under }, p => probe = p);
                Color c = probe.Colours[0];
                float top = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                line.Append(' ').Append(i).Append(": ").Append(F4(top)).Append(probe.AllOnScreen ? "" : " (off screen)").Append(';');
                ok &= probe.AllOnScreen && top > GreyFloorDarkest && top < GreyFloorBrightest;
            }
            yield return ReadFrom(o + GreyDoorAt, o + GreyDoorLook, new[] { o + GreyWallPoint }, p => probe = p);
            Color w = probe.Colours[0];
            float wallTop = Mathf.Max(w.r, Mathf.Max(w.g, w.b));
            line.Append(" wall at 1.5 m from the door ").Append(F4(w.r)).Append('/').Append(F4(w.g)).Append('/').Append(F4(w.b))
                .Append(" (brightest ").Append(F4(wallTop)).Append(", on screen ").Append(probe.AllOnScreen).Append(')');
            ok &= probe.AllOnScreen && wallTop > GreyWallDarkest && wallTop < GreyWallBrightest;
            rig.transform.SetPositionAndRotation(posWas, rotWas);
            rig.enabled = true;
            if (hud != null) hud.enabled = hudWas;
            Debug.Log(line.ToString());
            yield return null;
            done(ok);
        }

        static int LanternCount => TavernBuilder.LanternCount;
        static string F4(float v) => v.ToString("F4", CultureInfo.InvariantCulture);

        IEnumerator ReadFrom(Vector3 at, Vector3 look, Vector3[] points, Action<PixelProbe> done)
        {
            player.Rig.transform.SetPositionAndRotation(at, Quaternion.LookRotation(look - at, Vector3.up));
            var p = new PixelProbe(player.Rig.Camera, points);
            yield return p.Read();
            done(p);
        }

        // tavernFrameMs: the median of FrameSamples frame times (after FrameSettle frames), with vertical sync off and no
        // frame cap for the sample, both restored after. The design's floor is 60 frames a second.
        const int FrameSamples = 240, FrameSettle = 30;
        const float FrameMsFloor = 16.6f;

        IEnumerator MedianFrameMs(Vector3 stand, Vector3 look, Action<float> done)
        {
            player.TeleportToDeck(stand);
            yield return new WaitForSeconds(0.3f);
            player.LookAt(look);
            int vsync = QualitySettings.vSyncCount, target = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            for (int i = 0; i < FrameSettle; i++) yield return null;
            var ms = new float[FrameSamples];
            for (int i = 0; i < FrameSamples; i++)
            {
                yield return null;
                ms[i] = Time.unscaledDeltaTime * 1000f;
            }
            QualitySettings.vSyncCount = vsync;
            Application.targetFrameRate = target;
            Array.Sort(ms);
            float median = ms[FrameSamples / 2];
            Debug.Log("tavern-room: frame ms over " + FrameSamples + " frames from the door: median " + median.ToString("F2", CultureInfo.InvariantCulture)
                + ", fastest " + ms[0].ToString("F2", CultureInfo.InvariantCulture) + ", 90th " + ms[FrameSamples * 9 / 10].ToString("F2", CultureInfo.InvariantCulture)
                + ", slowest " + ms[FrameSamples - 1].ToString("F2", CultureInfo.InvariantCulture) + ", " + Screen.width + " x " + Screen.height
                + ", vsync was " + vsync + ", lights " + UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length);
            done(median);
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
