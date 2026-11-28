using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Net
{
    // On a prop that can go into a player's gadget slot (GadgetSync). On deck it is a loose prop like any other: carried,
    // thrown, jammed into a hole (it is not a ToolItem), lost overboard.
    public sealed class GadgetItem : MonoBehaviour
    {
        public GadgetKind Kind;
    }
}
