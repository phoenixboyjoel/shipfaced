using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // The looks chest in the tavern's -x, -z corner (the bar's end), as the local player uses it. It sits on the chest body (TavernBuilder) and
    // runs only while the room is on; Awake runs inside TavernBuilder.Build, so Instance exists from the start of the scene.
    //   use     the local player within ReachM of ChestCentre (3D, from the feet) presses the use key (PlayerController.AshoreUse,
    //           tried after the notice board): the chest opens. The use key again, Escape (a person playing), the board's go
    //           (RunFlow.Departing, so it is shut before the fade's black), the settings panel (RunFlow.SettingsOpen) or
    //           Tavern.GoToSea close it.
    //   open    the player turns to face away from the chest, or as near that as leaves the camera its full PullBackM inside
    //           the room with nothing solid between it and the sailor, knee to head (FacingWithRoom), and is frozen (PlayerController.Frozen: no walking, looking or jumping, scripted or
    //           not); a person playing gets the cursor free; the local sailor is shown (Sailors.ShowLocal) and the camera
    //           stands PullBackM in front of the player looking back at them (CameraRig.OrbitTarget, OrbitHeightM above the
    //           feet). 2.5 m frames the whole sailor (1.7 m, hat to about 2 m) at the narrowest field of view the settings
    //           allow (50 degrees: 2.5 tan 25 = 1.17 m either side of 1.1 m, so -0.07 to 2.27 m). The picker (IMGUI, on the right, clear of
    //           the sailor in the middle): eight colour squares, a colour another player has greyed and not clickable
    //           (ColourTaken), and the six hat names.
    //   choose  Choose asks the host (LookSync.Request) and saves the look on this PC (GameSettings, and LookSync.Wanted so the
    //           next session asks for it). A colour another player has is never asked for: the colour stays as it is, shown
    //           and saved. For ConfirmSeconds after, the saved look is set to what the host settled, so two players picking
    //           the same colour at once both end up saving what they are shown (the host keeps the later one's colour).
    //   close   yaw and pitch back as they were, unfrozen, the sailor hidden, the camera back in first person; a person
    //           playing gets the cursor back as it was, except after Escape, which leaves it free.
    public sealed class LooksChest : MonoBehaviour
    {
        public const float ReachM = 2.2f, PullBackM = 2.5f;
        const float OrbitHeightM = 1.1f;    // the point the camera looks at: the sailor's middle, so its feet and hat are in frame
        const float SightRadiusM = 0.25f;   // SightClear: how much clear space the line from the sailor to the camera needs
        // SightClear sweeps the sailor from knee to head: a capsule between these heights above the feet (with SightRadiusM,
        // 0.2 to 2.0 m, the hat included), so a stool or crate in front of the legs counts as well as a counter.
        public const float KneeM = 0.45f, HeadM = 1.75f;
        const float ConfirmSeconds = 2f;
        const int FacingStepDeg = 10;

        public static LooksChest Instance { get; private set; }

        public bool Open { get; private set; }

        // Scenarios: draw the picker without opening the chest (a picture of the greyed colours where there is no chest).
        internal bool DrawPicker;

        PlayerController user;
        float yawBefore, pitchBefore;
        bool cursorWasLocked;
        float confirmUntil = -1f;
        GUIStyle mark;

        static NetSession Session => RunFlow.Instance != null ? RunFlow.Instance.Session : null;

        void Awake() => Instance = this;

        void OnDisable() => Close();

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public bool InReach(PlayerController p)
        {
            if (p == null || !isActiveAndEnabled || !p.Ashore) return false;
            return Vector3.Distance(p.transform.position, TavernBuilder.ChestCentre) <= ReachM;
        }

        // Opens when in reach; closes when open. True when it used the press.
        public bool PressUse(PlayerController p)
        {
            if (Open)
            {
                Close();
                return true;
            }
            var run = RunFlow.Instance;
            if ((run != null && (run.Departing || run.SettingsOpen)) || !InReach(p)) return false;
            OpenFor(p);
            return true;
        }

        // What a click in the picker does: asks the host and saves on this PC.
        public void Choose(int colour, int hat)
        {
            colour = Mathf.Clamp(colour, 0, Looks.Colours - 1);
            hat = Mathf.Clamp(hat, 0, Looks.Hats - 1);
            if (ColourTaken(colour)) colour = CurrentColour();
            var look = new Look { Colour = (byte)colour, Hat = (byte)hat };
            GameSettings.LookColour = colour;
            GameSettings.LookHat = hat;
            GameSettings.Save();
            var sync = LookSync.Instance;
            if (sync != null)
            {
                sync.Wanted = look;
                sync.Request(look);
            }
            confirmUntil = Time.unscaledTime + ConfirmSeconds;
        }

        // By another player in the session (as the host's table says); the picker greys it.
        public bool ColourTaken(int colour)
        {
            var sync = LookSync.Instance;
            var s = Session;
            if (sync == null || s == null || !s.InSession) return false;
            foreach (int id in s.PlayerIds)
                if (id != s.LocalId && sync.Has(id) && sync.LookOf(id).Colour == colour) return true;
            return false;
        }

        // ---- open and close ----------------------------------------------------------------------------

        void OpenFor(PlayerController p)
        {
            user = p;
            Open = true;
            yawBefore = p.Yaw;
            pitchBefore = p.Pitch;
            p.Yaw = FacingWithRoom(p);
            p.Pitch = 0f;
            p.Frozen = true;
            if (p.Rig != null) p.Rig.OrbitTarget = OrbitPoint(p);
            if (Sailors.Instance != null) Sailors.Instance.ShowLocal(true);
            if (p.InputEnabled)
            {
                cursorWasLocked = Cursor.lockState == CursorLockMode.Locked;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        internal void Close() => Shut(true);

        void Shut(bool restoreCursor)
        {
            if (!Open) return;
            Open = false;
            PlayerController p = user;
            user = null;
            if (p != null)
            {
                p.Frozen = false;
                p.Yaw = yawBefore;
                p.Pitch = pitchBefore;
                if (p.Rig != null) p.Rig.OrbitTarget = null;
                if (p.InputEnabled && restoreCursor && cursorWasLocked)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
            if (Sailors.Instance != null) Sailors.Instance.ShowLocal(false);
        }

        static Vector3 OrbitPoint(PlayerController p) => p.transform.position + Vector3.up * OrbitHeightM;

        // The facing nearest to straight away from the chest (tried FacingStepDeg at a time, either way, round to facing the
        // chest) that leaves the camera its full PullBackM inside the room with nothing solid between it and the sailor
        // (SightClear); failing that (outside the room) the one with the most room. From anywhere inside the room the full distance exists: the far corner is at least half the shrunk
        // room's diagonal (about 8.3 m) away, and a 10 degree step gives up at most 1.5% of a ray's length.
        static float FacingWithRoom(PlayerController p)
        {
            Vector3 away = p.transform.position - TavernBuilder.ChestCentre;
            away.y = 0f;
            float start = away.sqrMagnitude > 1e-4f ? Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg : p.Yaw;
            Vector3 eye = OrbitPoint(p);
            float best = start, bestRoom = -1f;
            for (int k = 0; k <= 180 / FacingStepDeg; k++)
                for (int side = 1; side >= -1; side -= 2)
                {
                    if (k == 0 && side < 0) continue;
                    float yaw = start + side * k * FacingStepDeg;
                    Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                    float room = CameraRig.RoomAhead(eye, dir);
                    if (room >= PullBackM && SightClear(p, eye, dir)) return yaw;
                    if (room > bestRoom) { bestRoom = room; best = yaw; }
                }
            return best;
        }

        // Nothing solid between the sailor and where the camera would stand: a capsule of SightRadiusM from KneeM to HeadM
        // above the feet (from is the orbit point, OrbitHeightM up), swept along dir for PullBackM, hits no collider but the
        // player's own and a floor (triggers ignored). A counter, post, stool or barrel beside the player would otherwise
        // stand in front of the camera and hide some of the sailor.
        static bool SightClear(PlayerController p, Vector3 from, Vector3 dir)
        {
            Vector3 feet = from + Vector3.down * OrbitHeightM;
            Vector3 low = feet + Vector3.up * KneeM, high = feet + Vector3.up * HeadM;
            foreach (var hit in Physics.CapsuleCastAll(low, high, SightRadiusM, dir, PullBackM, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform == p.transform || hit.collider.transform.IsChildOf(p.transform)) continue;
                if (hit.distance > 0f && hit.normal.y > 0.9f) continue;   // a floor, met from above
                return false;
            }
            return true;
        }

        void Update()
        {
            if (Open)
            {
                var run = RunFlow.Instance;
                // The board's go, or the settings panel opened over it (both panels would draw and the picker would stay live
                // under the settings' shade): shut. The settings keep the cursor free.
                if (run != null && (run.Departing || run.SettingsOpen)) Close();
                else if (user != null && user.InputEnabled && Input.GetKeyDown(KeyCode.Escape)) Shut(false);
                else if (user != null && user.Rig != null) user.Rig.OrbitTarget = OrbitPoint(user);
            }
            if (confirmUntil >= 0f && Time.unscaledTime >= confirmUntil)
            {
                confirmUntil = -1f;
                SaveSettled();
            }
        }

        // ---- the look -----------------------------------------------------------------------------------

        bool Settled(out Look look)
        {
            look = default;
            var sync = LookSync.Instance;
            var s = Session;
            if (sync == null || s == null || !s.InSession || !sync.Has(s.LocalId)) return false;
            look = sync.LookOf(s.LocalId);
            return look.Colour < Looks.Colours && look.Hat < Looks.Hats;
        }

        int CurrentColour()
        {
            if (Settled(out Look look)) return look.Colour;
            return GameSettings.LookColour >= 0 ? GameSettings.LookColour : 0;
        }

        // The saved look becomes what the host settled for this player.
        void SaveSettled()
        {
            if (!Settled(out Look look)) return;
            if (GameSettings.LookColour == look.Colour && GameSettings.LookHat == look.Hat) return;
            GameSettings.LookColour = look.Colour;
            GameSettings.LookHat = look.Hat;
            if (LookSync.Instance != null) LookSync.Instance.Wanted = look;
            GameSettings.Save();
        }

        // ---- the picker ---------------------------------------------------------------------------------

        void OnGUI()
        {
            if (!Open && !DrawPicker) return;
            Ui.Begin();
            if (mark == null || mark.fontSize != Mathf.RoundToInt(Ui.S(30f)))
            {
                mark = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(Ui.S(30f)), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                mark.normal.textColor = new Color(0.15f, 0.15f, 0.15f);
            }
            Look now = Settled(out Look l) ? l : new Look { Colour = (byte)Mathf.Max(0, GameSettings.LookColour), Hat = (byte)GameSettings.LookHat };
            float pad = Ui.S(22f), square = Ui.S(62f), gap = Ui.S(12f), line = Ui.S(34f), button = Ui.S(44f);
            float w = pad * 2f + square * 4f + gap * 3f;
            float h = pad * 2f + line * 2f + (square + gap) * 2f + line + (button + Ui.S(8f)) * 3f + line;
            float x = Screen.width - w - Ui.S(24f), y = Ui.S(100f);
            GUI.Box(new Rect(x, y, w, h), GUIContent.none, Ui.Panel);
            float ix = x + pad, iy = y + pad, iw = w - pad * 2f;
            GUI.Label(new Rect(ix, iy, iw, line), Copy.ChestTitle, Ui.Heading);
            iy += line * 1.3f;
            GUI.Label(new Rect(ix, iy, iw, line), Copy.ColourHeading, Ui.Small);
            iy += line * 0.7f;

            Color was = GUI.color;
            for (int i = 0; i < Looks.Colours; i++)
            {
                var r = new Rect(ix + (i % 4) * (square + gap), iy + (i / 4) * (square + gap), square, square);
                bool taken = ColourTaken(i);
                Color c = PaletteSwap.Swatch(PaletteSwap.Crew0 + i);
                if (i == now.Colour)
                {
                    GUI.color = Color.white;
                    float f = Ui.S(4f);
                    GUI.DrawTexture(new Rect(r.x - f, r.y - f, r.width + 2f * f, r.height + 2f * f), Texture2D.whiteTexture);
                }
                // Greyed: mostly grey, a trace of the colour left, half see-through.
                GUI.color = taken ? new Color(Mathf.Lerp(c.r, 0.4f, 0.75f), Mathf.Lerp(c.g, 0.4f, 0.75f), Mathf.Lerp(c.b, 0.4f, 0.75f), 0.5f) : c;
                GUI.DrawTexture(r, Texture2D.whiteTexture);
                GUI.color = was;
                if (taken) GUI.Label(r, Copy.ColourTakenMark, mark);
                else if (GUI.Button(r, GUIContent.none, GUIStyle.none)) Choose(i, now.Hat);
            }
            iy += (square + gap) * 2f;

            GUI.Label(new Rect(ix, iy, iw, line), Copy.HatHeading, Ui.Small);
            iy += line * 0.8f;
            float bw = (iw - gap) * 0.5f;
            for (int i = 0; i < Looks.Hats; i++)
            {
                var r = new Rect(ix + (i % 2) * (bw + gap), iy + (i / 2) * (button + Ui.S(8f)), bw, button);
                GUI.color = i == now.Hat ? new Color(1f, 0.85f, 0.35f) : was;
                if (GUI.Button(r, Copy.HatNames[i], Ui.Button)) Choose(now.Colour, i);
                GUI.color = was;
            }
            iy += (button + Ui.S(8f)) * 3f + Ui.S(6f);
            GUI.Label(new Rect(ix, iy, iw, line), Copy.CloseChestHint, Ui.Small);
        }
    }
}
