using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // What the wobble does to this window's own player (threats design 5.7), on the camera rig's object; nothing here is sent or
    // decides anything. Each frame, from the level this window was last told (CrewVitals.WobbleOf), GameSettings.Wobble and
    // Time.time: CameraRig.WobbleRollDeg = WobbleRules.RollDeg, CameraRig.WobbleLiftM = WobbleRules.BobM plus the hiccup's jolt while
    // one runs, PlayerController.DriftFraction = WobbleRules.Drift. A hiccup comes every WobbleRules.HiccupEvery(level) seconds
    // counted from the last one (or from the level leaving 0): Hiccups counts one, CodeSounds.Hiccup plays at the camera, and for
    // HiccupJoltSeconds the view lifts by up to HiccupJoltM * Scale(comfort), up and back. (plan's ruling) The hiccup lifts the view,
    // not the body: a real hop would take the feet off the deck, and a jump pressed in it would be lost. With comfort off there is no
    // jolt, no count and no sound, and all three values are 0; a hiccup that falls due then passes unseen (the count starts again).
    // Level 0, out of a session, or ashore: all 0. It runs before CameraRig (order 100) and after PlayerController (order 10), so the
    // drift set here moves the player on the next frame and the roll set here is drawn this frame.
    [DefaultExecutionOrder(90)]
    public sealed class WobbleView : MonoBehaviour
    {
        const float HiccupVolume = 1f;

        internal CrewVitals Vitals;
        internal NetSession Session;
        internal PlayerController Player;
        internal CameraRig Rig;

        public int Hiccups { get; private set; }   // hiccups this window's own player has had

        int shownLevel;                                  // the level last frame (0 when none)
        float hiccupCountFrom;                           // Time.time of the last hiccup, or of the level leaving 0
        float joltAt = float.NegativeInfinity;           // Time.time the running jolt began

        void Update()
        {
            int level = 0;
            if (Vitals != null && Session != null && Session.InSession && Player != null && !Player.Ashore)
                level = Mathf.Clamp(Vitals.WobbleOf(Session.LocalId), 0, WobbleRules.MaxLevel);
            float now = Time.time;
            if (level == 0)
            {
                shownLevel = 0;
                joltAt = float.NegativeInfinity;
                Set(0f, 0f, 0f);
                return;
            }
            if (shownLevel == 0) hiccupCountFrom = now;
            shownLevel = level;
            WobbleComfort comfort = GameSettings.Wobble;
            float scale = WobbleRules.Scale(comfort);
            if (now - hiccupCountFrom >= WobbleRules.HiccupEvery(level))
            {
                hiccupCountFrom = now;
                if (scale > 0f)
                {
                    Hiccups++;
                    joltAt = now;
                    CodeSounds.PlayAt(CodeSounds.Hiccup, Rig != null ? Rig.transform.position : transform.position, HiccupVolume);
                }
            }
            float jolt = 0f;
            float u = (now - joltAt) / WobbleRules.HiccupJoltSeconds;
            if (scale > 0f && u >= 0f && u < 1f) jolt = WobbleRules.HiccupJoltM * scale * Mathf.Sin(Mathf.PI * u);
            Set(WobbleRules.RollDeg(level, comfort, now), WobbleRules.BobM(level, comfort, now) + jolt, WobbleRules.Drift(level, comfort, now));
        }

        void Set(float rollDeg, float liftM, float drift)
        {
            if (Rig != null)
            {
                Rig.WobbleRollDeg = rollDeg;
                Rig.WobbleLiftM = liftM;
            }
            if (Player != null) Player.DriftFraction = drift;
        }
    }
}
