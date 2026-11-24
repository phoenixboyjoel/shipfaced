using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Net
{
    // On a prop that is a repair tool. The host's FixSync reads it when a fix completes and spends a use; UsesLeft is
    // synced from the host to every window (ToolUsesMsg). A prop without one is jammed into a hole instead.
    public sealed class ToolItem : MonoBehaviour
    {
        public ToolKind Kind;
        public int UsesLeft;   // TapeRoll 5, PasteTub 4, Bung 1, Plank 1 (ToolRules.StartingUses)

        // Back to a fresh tool's uses (a scene reset).
        public void Restore() => UsesLeft = ToolRules.StartingUses(Kind);
    }
}
