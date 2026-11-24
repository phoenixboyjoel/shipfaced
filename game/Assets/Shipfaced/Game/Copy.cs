using Shipfaced.Sim;

namespace Shipfaced.Game
{
    // TODO(joel): placeholder copy, not final. Every string here was written by an agent.
    //
    // Every player-facing string in the game, as named constants or small format functions. Nothing a player reads on
    // screen is written anywhere else; log lines and object names are not player-facing and stay where they are.
    public static class Copy
    {
        // ---- on deck (PlayerController) ----------------------------------------------------------

        public const string Crosshair = "+";
        public const string ControlsHint = "Click to play.  WASD move, mouse look, Space jump, Left Shift run\n"
                                         + "Left mouse grab or drop, right mouse throw, Esc frees the mouse\n"
                                         + "E use: hold on a hole to fix it with a tool (or to help), press to jam a crate in or pull it out, hook a floater, climb the ladder\n"
                                         + "With a bucket: dip it in the water and press E to scoop, press E held out over the side to tip it out";
        public const string ClimbLadder = "E: climb the ladder";

        // ---- Use prompts (Carry) -----------------------------------------------------------------

        public const string TipOut = "E: tip it out";
        public const string PourBack = "E: pour it back in";
        public const string TooLateToBail = "Too late to bail";
        public const string NoWaterToScoop = "No water to scoop";
        public const string Scoop = "E: scoop";
        public const string DipFirst = "Dip it in the water, then E";
        public const string PullOut = "E: pull it out";
        public const string Help = "Hold E: help";
        public const string BringATool = "Bring a tool to fix this hole";
        public const string JamIn = "E: jam it in";
        public const string TooBigForBung = "Too big for a bung";
        public const string HookAboard = "E: hook it aboard";
        public static string FixIt(ToolKind tool) => "Hold E: fix it (" + tool + ")";
    }
}
