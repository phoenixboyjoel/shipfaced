using Shipfaced.Net;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shipfaced.Game
{
    // The fill of a bucket as a blue disc: hidden when empty, wider the fuller it is. Reads Bucket.Litres, which the host
    // syncs, so every window shows the same. The disc is not a child of the bucket: it stays level with the world, as water
    // does, riding just under the bucket's top, and it is hidden while the bucket is tipped more than 60 degrees from upright
    // (the water would be out of sight on its side). Visual only: nothing spills.
    [RequireComponent(typeof(Bucket))]
    public sealed class BucketView : MonoBehaviour
    {
        const float EmptyDiameter = 0.5f, FullDiameter = 0.95f;   // fractions of the bucket's diameter
        const float DiscThicknessM = 0.012f, AboveTopM = 0.004f;
        const float MaxTiltCos = 0.5f;                            // cos 60 degrees

        Bucket bucket;
        Transform disc;
        float halfHeight, diameter;

        public bool DiscVisible => disc != null && disc.gameObject.activeSelf;

        void Awake()
        {
            bucket = GetComponent<Bucket>();
            // The body is a cylinder primitive (2 tall, 1 across) scaled flat by DinghyBuilder.SpawnLoose.
            Vector3 ps = transform.localScale;
            halfHeight = ps.y;
            diameter = ps.x;
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            g.name = name + "FillDisc";
            Destroy(g.GetComponent<Collider>());
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = Resources.Load<Material>("Mats/BucketWater");
            r.shadowCastingMode = ShadowCastingMode.Off;
            disc = g.transform;
            g.SetActive(false);
        }

        void OnDestroy()
        {
            if (disc != null) Destroy(disc.gameObject);
        }

        void LateUpdate()
        {
            float fill = Mathf.Clamp01(bucket.Litres / Bucket.Capacity);
            float upright = Vector3.Dot(transform.up, Vector3.up);
            bool show = fill > 0.001f && upright > MaxTiltCos;
            if (disc.gameObject.activeSelf != show) disc.gameObject.SetActive(show);
            if (!show) return;
            float d = diameter * Mathf.Lerp(EmptyDiameter, FullDiameter, fill);
            disc.SetPositionAndRotation(transform.position + Vector3.up * (halfHeight * upright + AboveTopM + DiscThicknessM * 0.5f), Quaternion.identity);
            disc.localScale = new Vector3(d, DiscThicknessM * 0.5f, d);   // a cylinder primitive is 2 tall
        }
    }
}
