namespace Shipfaced.Sim
{
    // A repair tool a player can carry. None is any other prop, which can only be jammed into a hole.
    public enum ToolKind : byte { None, TapeRoll, PasteTub, Bung, Plank }

    public static class ToolRules
    {
        // Uses a fresh tool has: one use is spent per completed fix.
        public static int StartingUses(ToolKind k)
        {
            switch (k)
            {
                case ToolKind.TapeRoll: return 5;
                case ToolKind.PasteTub: return 4;
                case ToolKind.Bung: return 1;
                case ToolKind.Plank: return 1;
                default: return 0;
            }
        }

        // The fix a held prop makes: a tool makes its own, anything else is jammed in.
        public static FixKind FixFor(ToolKind k)
        {
            switch (k)
            {
                case ToolKind.TapeRoll: return FixKind.Tape;
                case ToolKind.PasteTub: return FixKind.Paste;
                case ToolKind.Bung: return FixKind.Bung;
                case ToolKind.Plank: return FixKind.Plank;
                default: return FixKind.Jam;
            }
        }
    }
}
