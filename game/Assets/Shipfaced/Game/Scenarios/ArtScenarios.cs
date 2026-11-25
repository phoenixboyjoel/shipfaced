using System;
using System.Collections;
using System.Collections.Generic;
using Shipfaced.Net;
using Shipfaced.Sim;
using UnityEngine;

namespace Shipfaced.Game
{
    // art-slice (single window, dinghy scene): the Blender models are drawn, and drawing them changed nothing a rule or
    // the network depends on. Run normally it requires every model of the slice to be loaded; run with -greybox it
    // requires none to be, and the same body checks to hold. Screenshots: art-wide, art-props, art-bucket, art-scuttler.
    sealed class ArtScenarios
    {
        public const string Scene = DinghyScenarios.Scene;
        static readonly string[] SliceModels = { "crate", "bucket", "scuttler", "cloud_1", "cloud_2", "cloud_3" };
        const float InsideSlackM = 0.02f;

        readonly NetSession session;
        readonly PlayerController player;
        readonly OceanRig ocean;
        readonly List<NetProp> loose;

        public ArtScenarios(NetSession session, PlayerController player, OceanRig ocean, List<NetProp> loose)
        {
            this.session = session;
            this.player = player;
            this.ocean = ocean;
            this.loose = loose;
        }

        public static void Register(Func<ArtScenarios> get) => AutoTest.Register("art-slice", Scene, t => get().ArtSlice(t));

        IEnumerator ArtSlice(AutoTest t)
        {
            // Props and the Scuttler are host-simulated, so this window hosts a session of one.
            bool hosted = session.HostLan();
            yield return AutoTest.Until(() => session.InSession, 5f);
            t.Report("hosting", hosted && session.InSession && session.IsHost);
            if (!session.InSession) yield break;
            var sim = SimSync.Instance;
            sim.HostSetSeaIntensity(0f);
            var crew = ScuttlerCrew.Instance;
            yield return AutoTest.Until(() => crew.All.Count >= 1, 5f);
            yield return new WaitForSeconds(1f);   // props settle

            bool art = !ArtLibrary.Greybox;
            t.Report("artOn", art ? 1f : 0f);
            bool loaded = true;
            foreach (string m in SliceModels) loaded &= ArtLibrary.Has(m) == art;
            t.Report("sliceModelsLoadedUnlessGreybox", loaded);
            t.Report("paletteMaterialLoaded", ArtLibrary.Palette != null && ArtLibrary.Palette.mainTexture != null);

            // ---- loose props: the body is the grey-box body, with or without a model under it ----
            bool bodies = true, drawnOnce = true, realSize = true, inside = true, palette = true;
            int modelled = 0;
            for (int i = 0; i < loose.Count; i++)
            {
                NetProp p = loose[i];
                Transform root = p.transform;
                Vector3 size = DinghyBuilder.LooseSize(i);
                bool cyl = DinghyBuilder.LooseIsCylinder(i);
                Vector3 wantScale = cyl ? new Vector3(size.x, size.y * 0.5f, size.z) : size;
                var box = root.GetComponent<BoxCollider>();
                bodies &= p.Id == i && p.Body != null && p.Body.transform == root && p.Collider == box && box != null
                    && Approx(root.localScale, wantScale, 1e-4f) && Approx(box.size, cyl ? new Vector3(1f, 2f, 1f) : Vector3.one, 1e-4f)
                    && Approx(Vector3.Scale(box.size, root.localScale), size, 1e-4f);

                Transform model = root.Find("Model");
                bool wantModel = art && DinghyBuilder.LooseModel(i) != null;
                var own = root.GetComponent<Renderer>();
                // Exactly one of the two draws: the model, or the primitive.
                drawnOnce &= (model != null) == wantModel && own.enabled == !wantModel;
                if (model == null) continue;
                modelled++;
                realSize &= Approx(model.lossyScale, Vector3.one, 1e-3f);
                Bounds body = box.bounds;
                body.Expand(InsideSlackM * 2f);
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                {
                    palette &= r.sharedMaterial == ArtLibrary.Palette;
                    inside &= body.Contains(r.bounds.min) && body.Contains(r.bounds.max);
                }
            }
            t.Report("looseBodiesAreTheGreyBoxBodies", bodies);
            t.Report("eachLoosePropDrawnOnce", drawnOnce);
            t.Report("modelledLooseProps", modelled, art ? 5f : 0f, art ? 5f : 0f);   // 3 crates and 2 buckets
            t.Report("modelsAtRealSize", realSize);
            t.Report("modelsInsideTheirBodies", inside);
            t.Report("modelsWearThePalette", palette);

            // ---- the Scuttler: same root and capsule; the model faces the way the looks face ----
            Scuttler s = crew.All.Count > 0 ? crew.All[0] : null;
            t.Report("scuttlerSpawned", s != null);
            if (s != null)
            {
                var capsule = s.GetComponent<CapsuleCollider>();
                t.Report("scuttlerBodyUnchanged", s.name == "Scuttler" + ScuttlerCrew.FirstId && capsule != null
                    && Mathf.Approximately(capsule.radius, Scuttler.Radius) && Mathf.Approximately(capsule.height, Scuttler.Height)
                    && s.Prop != null && s.Prop.Collider == capsule && s.GetComponentsInChildren<Collider>().Length == 1);
                t.Report("scuttlerModelledUnlessGreybox", s.Modelled == art);
                Transform looks = s.transform.Find("Looks");
                Transform pupil = ArtLibrary.Part(looks, art ? "PupilL" : "Pupil");
                // The eyes are on the front: ahead of the body's middle along the looks' forward.
                t.Report("scuttlerEyesForwardM", pupil != null ? looks.InverseTransformPoint(pupil.position).z : float.NaN, 0.05f, 0.25f);
                float top = float.NegativeInfinity, bottom = float.PositiveInfinity;
                foreach (var r in looks.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                    top = Mathf.Max(top, r.bounds.max.y);
                    bottom = Mathf.Min(bottom, r.bounds.min.y);
                }
                // It stands in its capsule: feet near the bottom of it, head near the top.
                t.Report("scuttlerFeetBelowCentreM", s.transform.position.y - bottom, Scuttler.Height * 0.5f - 0.04f, Scuttler.Height * 0.5f + 0.02f);
                t.Report("scuttlerHeadAboveCentreM", top - s.transform.position.y, Scuttler.Height * 0.5f - 0.08f, Scuttler.Height * 0.5f + 0.04f);
            }

            // ---- clouds ----
            int clouds = 0, cloudModels = 0;
            foreach (Transform c in ocean.Root)
            {
                if (c.name != "Cloud") continue;
                clouds++;
                if (c.Find("Model") != null) cloudModels++;
            }
            t.Report("clouds", clouds, 16f, 16f);
            t.Report("cloudModels", cloudModels, art ? 16f : 0f, art ? 16f : 0f);

            // ---- pictures ----
            player.TeleportToDeck(Dinghy.Spawn);
            player.Yaw = 0f;
            player.Pitch = 14f;
            yield return new WaitForSeconds(0.3f);
            yield return t.Shot("art-wide");

            Vector3 crates = (loose[0].transform.position + loose[1].transform.position) * 0.5f;
            player.TeleportToDeck(crates + new Vector3(0f, -0.2f, -1.7f));
            player.LookAt(crates);
            yield return new WaitForSeconds(0.3f);
            yield return t.Shot("art-props");

            NetProp bucket = loose.Find(p => p.Bucket != null);
            player.TeleportToDeck(bucket.transform.position + new Vector3(-1.1f, -0.1f, -0.6f));
            player.LookAt(bucket.transform.position);
            yield return new WaitForSeconds(0.3f);
            yield return t.Shot("art-bucket");

            if (s != null)
            {
                // Out on open floor, facing the camera.
                var spot = new Vector3(0f, Scuttler.Height * 0.5f + 0.02f, -0.6f);
                s.Prop.Body.position = spot;
                s.Prop.Body.linearVelocity = Vector3.zero;
                s.FaceForTheCamera(180f);
                player.TeleportToDeck(new Vector3(0.15f, 0f, -1.75f));
                yield return new WaitForSeconds(0.4f);
                player.LookAt(s.transform.position + Vector3.up * 0.05f);
                yield return new WaitForSeconds(0.2f);
                yield return t.Shot("art-scuttler");
            }

            // ---- the look: graded, and under way the sea slides aft and leaves a wake ----
            var cam = Camera.main;
            var volume = UnityEngine.Object.FindFirstObjectByType<UnityEngine.Rendering.Volume>();
            t.Report("gradedUnlessGreybox", cam != null
                && UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing == art
                && (volume != null) == art);
            t.Report("seaStillAtTheDockM", ocean.Scroll, 0f, 0f);
            sim.HostCastOff();
            float sailed = 0f;
            for (float s0 = Time.time; Time.time - s0 < 5f;)
            {
                sailed += Time.deltaTime;
                yield return null;
            }
            // The wake takes 2.5 s to build, so the sea has slid a little less than speed x time.
            float full = Dinghy.CruiseSpeed * sailed;
            t.Report("seaSlidAftUnderWayM", ocean.Scroll, art ? full * 0.6f : 0f, art ? full : 0f);
            t.Report("wakeUnderWay", ocean.Wake, art ? 0.99f : 0f, art ? 1f : 0f);
            player.TeleportToDeck(new Vector3(0f, 0f, -1.2f));
            player.Yaw = 180f;
            player.Pitch = 16f;
            yield return new WaitForSeconds(0.3f);
            yield return t.Shot("art-wake");
            player.TeleportToDeck(new Vector3(0f, 0f, 1.6f));
            player.Yaw = 35f;
            player.Pitch = 4f;
            yield return new WaitForSeconds(0.3f);
            yield return t.Shot("art-sea");
        }

        static bool Approx(Vector3 a, Vector3 b, float eps) => (a - b).sqrMagnitude <= eps * eps;
    }
}
