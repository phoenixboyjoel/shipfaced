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
    // requires none to be, and the same body checks to hold. Screenshots: art-wide, art-props, art-bucket, art-scuttler,
    // art-creature-far (the creature on open deck from a standing player 3 m away), art-creature-scale (the creature beside
    // this window's own sailor).
    sealed class ArtScenarios
    {
        public const string Scene = DinghyScenarios.Scene;
        static readonly string[] SliceModels =
        {
            "crate", "bucket", "nibbler", "cloud_1", "cloud_2", "cloud_3",
            "sailor_b", "hat_bandana", "hat_tricorn", "hat_cap", "hat_pot", "hat_bucket",
        };
        const float InsideSlackM = 0.02f;
        const float PurpleOverGreen = 0.04f, PurpleFromMagenta = 0.3f;   // creatureReadsPurple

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

            // No part of a prop model arrives turned: the game places models and never has to undo a rotation.
            bool unturned = true;
            foreach (NetProp p in loose)
            {
                Transform model = p.transform.Find("Model");
                if (model == null) continue;
                foreach (Transform part in model.GetComponentsInChildren<Transform>(true))
                    unturned &= Quaternion.Angle(part.localRotation, Quaternion.identity) < 0.01f;
            }
            t.Report("propModelPartsUnturned", unturned);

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
                // Art only (true with -greybox): the model draws its own paint, and the looks hold both arms it flails.
                t.Report("creatureDrawsItsPaint", !art || DrawsOwnPaint(looks != null ? looks.Find("Model") : null));
                Transform armL = s.Arm(0), armR = s.Arm(1);
                t.Report("creatureHasItsArms", !art || (armL != null && armL.name == "ArmL" && armR != null && armR.name == "ArmR"));
                t.Report("creatureHasJaw", s.Jaw != null ? 1f : 0f);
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

            // A full bucket: the water is inside the bucket that is drawn. On the model that means narrower than its
            // opening (0.248 m) and below its rim; on the grey-box drum, the disc on its top as before.
            var bailing = session.GetComponent<BailSync>();
            bailing.ScenarioFill(bucket, Bucket.Capacity);
            yield return null;
            yield return null;
            var fill = bucket.GetComponent<BucketView>();
            Vector3 drum = DinghyBuilder.LooseSize(loose.IndexOf(bucket));
            float rimY = bucket.transform.position.y + drum.y * 0.5f;
            t.Report("fullBucketWaterShown", fill.DiscVisible);
            t.Report("fullBucketWaterAcrossM", fill.Disc.lossyScale.x, art ? 0.15f : 0.28f, art ? 0.245f : 0.29f);
            t.Report("fullBucketWaterBelowRimM", rimY - fill.Disc.position.y, art ? 0.015f : -0.02f, art ? 0.06f : 0f);
            yield return t.Shot("art-bucket-full");
            bailing.ScenarioFill(bucket, 0f);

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
                // From the same pose, the rendered pixel at the creature's middle is purple (both looks): red and blue each
                // clear of green, and well away from pure magenta (the colour of a missing texture or shader).
                var middle = new PixelProbe(Camera.main, s.transform.position);
                yield return middle.Read();
                Color c = middle.Colours[0];
                float magenta = PixelProbe.Distance(c, Color.magenta);
                Debug.Log("art-slice: the creature's middle reads (" + c.r.ToString("F4") + ", " + c.g.ToString("F4") + ", " + c.b.ToString("F4")
                    + "), red-green " + (c.r - c.g).ToString("F4") + ", blue-green " + (c.b - c.g).ToString("F4") + ", from magenta "
                    + magenta.ToString("F4") + ", on screen " + middle.AllOnScreen);
                t.Report("creatureReadsPurple", middle.AllOnScreen && c.r - c.g > PurpleOverGreen && c.b - c.g > PurpleOverGreen && magenta > PurpleFromMagenta);

                // The same creature on open deck as a standing player sees it from 3 m.
                s.Prop.Body.position = new Vector3(0f, Scuttler.Height * 0.5f + 0.02f, 1.2f);
                s.Prop.Body.linearVelocity = Vector3.zero;
                s.FaceForTheCamera(180f);
                player.TeleportToDeck(new Vector3(0f, 0f, -1.8f));
                yield return new WaitForSeconds(0.4f);
                player.LookAt(s.transform.position);
                yield return new WaitForSeconds(0.2f);
                yield return t.Shot("art-creature-far");

                // For scale: the creature beside this window's own sailor on open deck, from the front, the rig stopped.
                var sailors = Sailors.Instance;
                var rig = player.Rig;
                if (sailors != null && rig != null)
                {
                    s.Prop.Body.position = new Vector3(-0.25f, Scuttler.Height * 0.5f + 0.02f, -0.4f);
                    s.Prop.Body.linearVelocity = Vector3.zero;
                    s.FaceForTheCamera(180f);
                    player.TeleportToDeck(new Vector3(0.3f, 0f, -0.4f));
                    player.Yaw = 180f;
                    player.Pitch = 0f;
                    sailors.ShowLocal(true);
                    yield return new WaitForSeconds(0.4f);
                    bool was = rig.enabled;
                    rig.enabled = false;
                    Vector3 look = new Vector3(0.02f, 0.55f, -0.4f), from = new Vector3(0.1f, 1.0f, -2.3f);
                    rig.transform.SetPositionAndRotation(from, Quaternion.LookRotation(look - from, Vector3.up));
                    yield return null;
                    yield return t.Shot("art-creature-scale");
                    rig.enabled = was;
                    sailors.ShowLocal(false);
                }
            }

            // ---- the look: graded, and under way the sea slides aft and leaves a wake ----
            var cam = Camera.main;
            var camData = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam);
            var volume = UnityEngine.Object.FindFirstObjectByType<UnityEngine.Rendering.Volume>();
            bool toned = volume != null && volume.sharedProfile != null
                && volume.sharedProfile.TryGet(out UnityEngine.Rendering.Universal.Tonemapping tone) && tone.active
                && tone.mode.value != UnityEngine.Rendering.Universal.TonemappingMode.None;
            t.Report("gradedUnlessGreybox", camData.renderPostProcessing == art && (volume != null) == art && toned == art);
            // The grade reaches the picture: the same deck pixel with post-processing on and off. With -greybox it is
            // off both times, so nothing changes.
            player.TeleportToDeck(Dinghy.Spawn);
            player.Yaw = 0f;
            player.Pitch = 34f;
            yield return new WaitForSeconds(0.2f);
            var graded = new PixelProbe(cam, Vector3.zero);
            yield return graded.Read();
            bool postWas = camData.renderPostProcessing;
            camData.renderPostProcessing = false;
            var ungraded = new PixelProbe(cam, Vector3.zero);
            yield return ungraded.Read();
            camData.renderPostProcessing = postWas;
            t.Report("gradeChangesDeckPixel", graded.AllOnScreen && ungraded.AllOnScreen ? PixelProbe.Distance(graded.Colours[0], ungraded.Colours[0]) : float.NaN,
                art ? 0.02f : 0f, art ? 1f : 0.005f);

            t.Report("seaStillAtTheDockM", ocean.Scroll, 0f, 0f);
            // The wake is drawn, not just counted: the sea astern, read from the frame at rest and again under way.
            player.TeleportToDeck(new Vector3(0f, 0f, -1.2f));
            player.Yaw = 180f;
            player.Pitch = 16f;
            yield return new WaitForSeconds(0.3f);
            var astern = new List<Vector3>();
            // A band 6 m wide from 2 to 9 m behind the stern: wide enough to take in both edges of the wake.
            for (float z = -5f; z >= -12f; z -= 1f)
                for (float x = -3f; x <= 3f; x += 0.5f)
                    astern.Add(new Vector3(x, sim.Pose.WaterHeightAt(x, z), z));
            var atRest = new PixelProbe(cam, astern.ToArray());
            yield return atRest.Read();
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
            var underWay = new PixelProbe(cam, astern.ToArray());
            yield return underWay.Read();
            // Foam is near white on blue water; with -greybox the sea astern looks the same as at rest.
            t.Report("wakeBrightensTheSeaAstern", atRest.AllOnScreen && underWay.AllOnScreen ? underWay.MeanBrightness - atRest.MeanBrightness : float.NaN,
                art ? 0.05f : -0.04f, art ? 1f : 0.04f);
            yield return t.Shot("art-wake");
            player.TeleportToDeck(new Vector3(0f, 0f, 1.6f));
            player.Yaw = 35f;
            player.Pitch = 4f;
            yield return new WaitForSeconds(0.3f);
            yield return t.Shot("art-sea");
        }

        static bool Approx(Vector3 a, Vector3 b, float eps) => (a - b).sqrMagnitude <= eps * eps;

        // Every renderer of the creature's model wears its own material: not Palette or PaletteUnlit, nor a copy of either (a
        // copy keeps the Palette's shader), a supported shader that is not the error shader, and a texture set in it.
        static bool DrawsOwnPaint(Transform model)
        {
            if (model == null) { Debug.Log("art-slice: the creature has no Model under its Looks"); return false; }
            Material palette = ArtLibrary.Palette, unlit = ArtLibrary.PaletteUnlit;
            bool ok = true;
            int drawn = 0;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                {
                    drawn++;
                    bool textured = false;
                    if (m != null) foreach (string property in m.GetTexturePropertyNames()) textured |= m.GetTexture(property) != null;
                    bool good = m != null && m != palette && m != unlit && m.shader != null && m.shader.isSupported
                        && (palette == null || m.shader != palette.shader) && (unlit == null || m.shader != unlit.shader)
                        && m.shader.name != "Hidden/InternalErrorShader" && textured;
                    Debug.Log("art-slice: creature part " + r.name + " wears " + (m == null ? "nothing" : m.name + " (" + (m.shader != null ? m.shader.name : "no shader")
                        + "), textured " + textured) + (good ? "" : ": not its own paint"));
                    ok &= good;
                }
            return ok && drawn > 0;
        }
    }
}
