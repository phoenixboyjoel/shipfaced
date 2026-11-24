using UnityEngine;

namespace Shipfaced.Net
{
    // On a prop that is a bucket. Litres is host state, synced to every window (BucketStateMsg) by BailSync whenever it
    // changes. A bucket that is dropped, thrown, jammed into a hole or washed overboard keeps what it holds.
    public sealed class Bucket : MonoBehaviour
    {
        public const float Capacity = 8f;   // litres

        public float Litres { get; internal set; }
    }
}
