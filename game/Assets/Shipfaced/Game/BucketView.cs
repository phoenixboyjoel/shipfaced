using Shipfaced.Net;
using UnityEngine;

namespace Shipfaced.Game
{
    // The fill of a bucket as a blue disc on its top face: hidden when empty, wider the fuller it is. Reads Bucket.Litres,
    // which the host syncs, so every window shows the same. The bucket body is a cylinder primitive scaled flat
    // (DinghyBuilder.SpawnLoose), so the disc is sized against the parent's scale.
    [RequireComponent(typeof(Bucket))]
    public sealed class BucketView : MonoBehaviour
    {
        const float EmptyDiameter = 0.5f, FullDiameter = 0.95f;   // fractions of the bucket's diameter
        const float DiscThicknessM = 0.012f;

        Bucket bucket;
        Transform disc;

        public bool DiscVisible => disc != null && disc.gameObject.activeSelf;

        void Awake()
        {
            bucket = GetComponent<Bucket>();
            Vector3 ps = transform.localScale;
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            g.name = "FillDisc";
            Destroy(g.GetComponent<Collider>());
            g.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("Mats/BucketWater");
            g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            disc = g.transform;
            disc.SetParent(transform, false);
            // A cylinder primitive is 2 tall and 1 across; the parent's own y scale squashes it, so undo that for the thickness.
            float local = DiscThicknessM / (2f * ps.y);
            disc.localScale = new Vector3(EmptyDiameter, local, EmptyDiameter);
            disc.localPosition = new Vector3(0f, 1f + local * 1.1f, 0f);
            g.SetActive(false);
        }

        void Update()
        {
            float fill = Mathf.Clamp01(bucket.Litres / Bucket.Capacity);
            bool show = fill > 0.001f;
            if (disc.gameObject.activeSelf != show) disc.gameObject.SetActive(show);
            if (!show) return;
            float d = Mathf.Lerp(EmptyDiameter, FullDiameter, fill);
            Vector3 s = disc.localScale;
            disc.localScale = new Vector3(d, s.y, d);
        }
    }
}
