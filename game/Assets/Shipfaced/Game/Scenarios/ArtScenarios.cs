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
    // requires none to be, and the same body checks to hold. The three cargo props are drawn as barrels with art (fitted
    // inside their 0.6 m bodies, in their own paint) and stay the grey-box cubes with -greybox; their bodies do not change.
    // Screenshots: art-wide, art-props, art-cargo-close, art-nibbler-hiding (the Nibbler where it hides beside the cargo),
    // art-bucket, art-nibbler, art-creature-far (the creature on open deck from a standing player 3 m away),
    // art-creature-scale (the creature beside this window's own sailor).
    sealed class ArtScenarios
    {
        public const string Scene = DinghyScenarios.Scene;
        static readonly string[] SliceModels =
        {
            "crate", "bucket", "nibbler", "cloud_1", "cloud_2", "cloud_3",
            "sailor_b", "hat_bandana", "hat_tricorn", "hat_cap", "hat_pot", "hat_bucket",
        };
        const float InsideSlackM = 0.02f;
        // The first three loose props are the cargo: with art drawn as the tavern's barrel A (its one part's name), and the
        // bodies stay what they were, a 0.6 m cube of 12 kg called Crate0 to Crate2.
        const int CargoProps = 3;
        const string BarrelPart = "tavern_barrel_a_body";
        const float CargoSizeM = 0.6f, CargoMassKg = 12f;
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

        public static void Register(Func<ArtScenarios> get)
        {
            AutoTest.Register("art-slice", Scene, t => get().ArtSlice(t));
            AutoTest.Register("art-salvage", Scene, t => get().ArtSalvage(t));
        }

        IEnumerator ArtSlice(AutoTest t)
        {
            // Props and the Nibbler are host-simulated, so this window hosts a session of one.
            bool hosted = session.HostLan();
            yield return AutoTest.Until(() => session.InSession, 5f);
            t.Report("hosting", hosted && session.InSession && session.IsHost);
            if (!session.InSession) yield break;
            var sim = SimSync.Instance;
            sim.HostSetSeaIntensity(0f);
            var crew = NibblerCrew.Instance;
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
                // The cargo barrels are fitted to their bodies at one even scale and keep their own paint; the rest are at
                // real size in the palette.
                bool fitted = DinghyBuilder.LooseFits(i);
                realSize &= Approx(model.lossyScale, Vector3.one * (fitted ? DinghyBuilder.FitScale : 1f), 1e-3f);
                Bounds body = box.bounds;
                body.Expand(InsideSlackM * 2f);
                if (fitted) palette &= DrawsOwnPaint(model, "cargo " + i);
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                {
                    if (!fitted) palette &= r.sharedMaterial == ArtLibrary.Palette;
                    inside &= body.Contains(r.bounds.min) && body.Contains(r.bounds.max);
                }
            }
            t.Report("looseBodiesAreTheGreyBoxBodies", bodies);
            t.Report("eachLoosePropDrawnOnce", drawnOnce);
            t.Report("modelledLooseProps", modelled, art ? 5f : 0f, art ? 5f : 0f);   // 3 crates and 2 buckets
            t.Report("modelsAtRealSize", realSize);
            t.Report("modelsInsideTheirBodies", inside);
            t.Report("modelsWearThePalette", palette);

            // ---- the three cargo props: drawn as barrels with art, the same 0.6 m, 12 kg bodies either way ----
            bool barrels = true, fits = true, cargoBodies = true;
            for (int i = 0; i < CargoProps && i < loose.Count; i++)
            {
                Transform root = loose[i].transform;
                Transform model = root.Find("Model");
                var own = root.GetComponent<Renderer>();
                var box = root.GetComponent<BoxCollider>();
                bool isBarrel = model != null && ArtLibrary.Part(model, BarrelPart) != null;
                barrels &= art ? isBarrel && !own.enabled : model == null && own.enabled;
                if (art)
                {
                    Bounds body = box.bounds;
                    body.Expand(InsideSlackM * 2f);
                    int drawn = 0;
                    if (model != null)
                        foreach (var r in model.GetComponentsInChildren<Renderer>())
                        {
                            drawn++;
                            fits &= body.Contains(r.bounds.min) && body.Contains(r.bounds.max);
                            Debug.Log("art-slice: cargo " + i + " part " + r.name + " draws " + r.bounds.min.ToString("F3") + " to "
                                + r.bounds.max.ToString("F3") + " (size " + r.bounds.size.ToString("F3") + "), its body " + box.bounds.min.ToString("F3")
                                + " to " + box.bounds.max.ToString("F3"));
                        }
                    fits &= isBarrel && drawn > 0;
                }
                Vector3 extent = box != null ? Vector3.Scale(box.size, root.lossyScale) : Vector3.zero;
                Rigidbody rb = root.GetComponent<Rigidbody>();
                cargoBodies &= root.name == "Crate" + i && box != null && Approx(extent, Vector3.one * CargoSizeM, 1e-4f)
                    && rb != null && Mathf.Approximately(rb.mass, CargoMassKg);
            }
            t.Report("cargoIsBarrelsUnlessGreybox", barrels);
            t.Report("barrelFitsItsBody", fits);
            t.Report("cargoBodiesUnchanged", cargoBodies);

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

            // ---- the Nibbler: same root and capsule; the model faces the way the looks face ----
            Nibbler s = crew.All.Count > 0 ? crew.All[0] : null;
            t.Report("nibblerSpawned", s != null);
            if (s != null)
            {
                var capsule = s.GetComponent<CapsuleCollider>();
                t.Report("nibblerBodyUnchanged", s.name == "Nibbler" + NibblerCrew.FirstId && capsule != null
                    && Mathf.Approximately(capsule.radius, Nibbler.Radius) && Mathf.Approximately(capsule.height, Nibbler.Height)
                    && s.Prop != null && s.Prop.Collider == capsule && s.GetComponentsInChildren<Collider>().Length == 1);
                t.Report("nibblerModelledUnlessGreybox", s.Modelled == art);
                Transform looks = s.transform.Find("Looks");
                Transform pupil = ArtLibrary.Part(looks, art ? "PupilL" : "Pupil");
                // The eyes are on the front: ahead of the body's middle along the looks' forward.
                t.Report("nibblerEyesForwardM", pupil != null ? looks.InverseTransformPoint(pupil.position).z : float.NaN, 0.05f, 0.25f);
                float top = float.NegativeInfinity, bottom = float.PositiveInfinity;
                foreach (var r in looks.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                    top = Mathf.Max(top, r.bounds.max.y);
                    bottom = Mathf.Min(bottom, r.bounds.min.y);
                }
                // It stands in its capsule: feet near the bottom of it, head near the top.
                t.Report("nibblerFeetBelowCentreM", s.transform.position.y - bottom, Nibbler.Height * 0.5f - 0.04f, Nibbler.Height * 0.5f + 0.02f);
                t.Report("nibblerHeadAboveCentreM", top - s.transform.position.y, Nibbler.Height * 0.5f - 0.08f, Nibbler.Height * 0.5f + 0.04f);
                // Art only (true with -greybox): the model draws its own paint, and the looks hold both arms it flails.
                t.Report("creatureDrawsItsPaint", !art || DrawsOwnPaint(looks != null ? looks.Find("Model") : null, "creature"));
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
                var spot = new Vector3(0f, Nibbler.Height * 0.5f + 0.02f, -0.6f);
                s.Prop.Body.position = spot;
                s.Prop.Body.linearVelocity = Vector3.zero;
                s.FaceForTheCamera(180f);
                player.TeleportToDeck(new Vector3(0.15f, 0f, -1.75f));
                yield return new WaitForSeconds(0.4f);
                player.LookAt(s.transform.position + Vector3.up * 0.05f);
                yield return new WaitForSeconds(0.2f);
                yield return t.Shot("art-nibbler");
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
                s.Prop.Body.position = new Vector3(0f, Nibbler.Height * 0.5f + 0.02f, 1.2f);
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
                    s.Prop.Body.position = new Vector3(-0.25f, Nibbler.Height * 0.5f + 0.02f, -0.4f);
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

            // ---- last, back at the dock: one cargo prop from close by (with art, a barrel), and the Nibbler where it hides
            // beside the cargo. Taken after the wake checks so they are measured at the moment they always were (taken
            // earlier, these two pictures moved wakeBrightensTheSeaAstern from about 0.065 to about 0.050, on its 0.05 mark).
            sim.HostReset();
            yield return new WaitForSeconds(1f);   // props back at their spawns; the Nibbler respawned
            Vector3 first = loose[0].transform.position;
            player.TeleportToDeck(new Vector3(first.x + 0.25f, 0.1f, first.z - 0.75f));
            player.LookAt(first);
            yield return new WaitForSeconds(0.3f);
            yield return t.Shot("art-cargo-close");
            Nibbler h = crew.All.Count > 0 ? crew.All[0] : null;
            if (h != null)
            {
                yield return AutoTest.Until(() => h.Phase == NibblerPhase.Hiding && h.HideClaim.HasValue
                    && Vector3.Distance(Flat(h.transform.position), Flat(h.HideClaim.Value)) < 0.3f, 6f);
                Vector3 hid = h.transform.position;
                Debug.Log("art-slice: the Nibbler is " + h.Phase + " at " + hid.ToString("F2") + ", the nearest cargo prop "
                    + NearestCargoM(hid).ToString("F2") + " m from it");
                player.TeleportToDeck(new Vector3(Mathf.Clamp(hid.x * 0.3f, -0.6f, 0.6f), 0.1f, hid.z - 1.5f));
                player.LookAt(hid);
                yield return new WaitForSeconds(0.3f);
                yield return t.Shot("art-nibbler-hiding");
            }
        }

        // ---- art-salvage -----------------------------------------------------------------------
        // art-salvage (single window, dinghy scene, with art and with -greybox): pictures of the salvage crates and the harpoon
        // from the eye of a player on deck, the sea at its cast-off intensity, for Joel to judge the look; and three checks.
        // topLineFitsPanel: Copy.CrewLine(4, 3, 12) measured in the HUD's own style (Ui.Small) fits the voyage panel's inner
        // width (VoyageHud.PanelWidth less two insets), or the crates part is on its own row and each row fits. The widths are
        // reported. salvageUnlikeCargoColour: a salvage crate and a cargo prop (a barrel with art) side by side on deck, read
        // off the rendered frame (the mean of five points on the side of each that faces the camera); their RGB distance (no
        // number if the salvage crate draws nothing).
        // crateShowsAt30MPixels: under way, a crate
        // 30 m ahead of the bow; the main camera renders the same moment twice, the crate drawn and the crate hidden, and the
        // pixels that differ are counted (near lane and far lane, the key is the smaller). The same count at 15 m and alongside
        // is reported as a plain number. Nibblers are taken off so none wanders into a picture.
        // Pictures: salvage-deck-colours, salvage-deck-from-stern, salvage-harpoon-deck, salvage-near-30m, salvage-far-30m, salvage-near-15m,
        // salvage-far-15m, salvage-near-alongside, salvage-far-alongside.
        const float SalvageNearOutM = 1.0f, SalvageFarOutM = 8f;   // inside the near (0.5 to 1.5) and far (4 to 12) lanes
        const float SalvageSettleS = 0.4f, SalvageLookAtAlongside = 0.4f;
        // At 30 m and 15 m the player faces the bow and looks a little down, so the crate is wherever it falls in the frame and
        // not under the crosshair; alongside, the player looks at the crate over the rail.
        const float SalvageFaceBow = float.NaN, BowPitch = 3f;
        const int PixelDiffMin = 6;   // a pixel counts as changed when a channel moves by more than this (of 255)
        const float ColourGapMin = 0.25f;
        static readonly Vector3 SalvageBowStand = new(0f, 0.1f, 1.0f);
        static readonly Vector3 SalvageStarboardRail = new(1.08f, 0.1f, -0.9f), SalvagePortRail = new(-1.08f, 0.1f, -0.5f);
        static readonly Vector3 SalvageDeckSpot = new(-0.4f, 0.3f, 0.4f), CargoDeckSpot = new(0.4f, 0.3f, 0.4f);
        static readonly Vector3 ColourStand = new(0f, 0.1f, -1.4f);
        static readonly Vector3 SternStand = new(-0.2f, 0.1f, -2.5f);
        const float SternPitch = 24f;

        // Builds Ui's styles, which need an OnGUI call, so the scenario can measure text in the HUD's style.
        sealed class UiStyleBuilder : MonoBehaviour
        {
            void OnGUI() => Ui.Begin();
        }

        IEnumerator ArtSalvage(AutoTest t)
        {
            bool hosted = session.HostLan();
            yield return AutoTest.Until(() => session.InSession, 5f);
            t.Report("hosting", hosted && session.InSession && session.IsHost);
            if (!session.InSession) yield break;
            var sim = SimSync.Instance;
            var salvage = SalvageCrew.Instance;
            var nibblers = NibblerCrew.Instance;
            var floaters = session.GetComponent<FloaterSync>();
            var cam = Camera.main;
            sim.HostSetSeaIntensity(RunFlow.CastOffIntensity);
            yield return new WaitForSeconds(1f);   // props settle; the Nibbler has spawned
            if (nibblers != null) nibblers.HostSpawn(0);
            bool art = !ArtLibrary.Greybox;
            t.Report("artOn", art ? 1f : 0f);
            t.Report("seaAtCastOffIntensity", Mathf.Approximately(sim.SeaIntensity, RunFlow.CastOffIntensity));

            // ---- the top line, in the HUD's style ----
            var styles = new GameObject("UiStyleBuilder").AddComponent<UiStyleBuilder>();
            yield return AutoTest.Until(() => Ui.Small != null, 3f);
            yield return null;
            UnityEngine.Object.Destroy(styles.gameObject);
            string line = Copy.CrewLine(4, 3, 12);
            VoyageHud.CrewRows(line, out string crewRow, out string cratesRow);
            Func<string, float> width = s => Ui.Small != null ? Ui.Small.CalcSize(new GUIContent(s)).x : float.NaN;
            float inner = Ui.S(VoyageHud.PanelWidth - 2f * VoyageHud.PanelInset);
            float whole = width(line), crewW = width(crewRow), cratesW = cratesRow.Length > 0 ? width(cratesRow) : 0f;
            bool ownRow = cratesRow.Length > 0 && crewW <= inner && cratesW <= inner;
            Debug.Log("art-salvage: top line '" + line + "' is " + whole.ToString("F1") + " px in Ui.Small; rows '" + crewRow + "' "
                + crewW.ToString("F1") + " px and '" + cratesRow + "' " + cratesW.ToString("F1") + " px; the panel's inner width is "
                + inner.ToString("F1") + " px (Ui.Scale " + Ui.Scale.ToString("F3") + ", window " + Screen.width + " x " + Screen.height + ")");
            t.Report("topLineWidthPx", whole);
            t.Report("topLineWidestRowPx", Mathf.Max(crewW, cratesW));
            t.Report("panelInnerWidthPx", inner);
            t.Report("topLineFitsPanel", !float.IsNaN(whole) && (whole <= inner || ownRow));

            // ---- a salvage crate beside a cargo crate on deck, at the dock ----
            NetProp cargo = loose[2];
            NetProp onDeck = salvage != null ? salvage.HostSpawnAt(true, SalvageNearOutM, -Dinghy.HalfLength) : null;
            if (onDeck != null && floaters != null)
            {
                floaters.HostReturnAboard(onDeck, SalvageDeckSpot + Vector3.up * 0.1f);
                yield return AutoTest.Until(() => onDeck.Mode == PropMode.Free, 3f);
                yield return new WaitForSeconds(0.3f);
            }
            bool landed = onDeck != null && onDeck.Mode == PropMode.Free;
            if (landed)
            {
                Place(onDeck, SalvageDeckSpot);
                Place(cargo, CargoDeckSpot);
                player.TeleportToDeck(ColourStand);
                player.LookAt((SalvageDeckSpot + CargoDeckSpot) * 0.5f);
                yield return new WaitForSeconds(0.3f);
                var points = new List<Vector3>(FrontFace(onDeck, cam));
                points.AddRange(FrontFace(cargo, cam));
                var probe = new PixelProbe(cam, points.ToArray());
                yield return probe.Read();
                Color salvageColour = Mean(probe.Colours, 0, 5), cargoColour = Mean(probe.Colours, 5, 5);
                // A crate that draws nothing has no colour of its own: the deck behind it would be read instead.
                bool drawn = false;
                foreach (var r in onDeck.GetComponentsInChildren<Renderer>()) drawn |= r.enabled;
                float gap = probe.AllOnScreen && drawn ? PixelProbe.Distance(salvageColour, cargoColour) : float.NaN;
                Debug.Log("art-salvage: on deck the salvage crate reads " + Rgb(salvageColour) + " and the cargo crate " + Rgb(cargoColour)
                    + ", distance " + gap.ToString("F4") + ", on screen " + probe.AllOnScreen + ", salvage crate drawn " + drawn);
                t.Report("salvageUnlikeCargoColour", gap, ColourGapMin, float.PositiveInfinity);
                yield return t.Shot("salvage-deck-colours");
                // The deck from the stern: the cargo, the tools and the red salvage crate beside a cargo prop.
                player.TeleportToDeck(SternStand);
                player.Yaw = 0f;
                player.Pitch = SternPitch;
                yield return new WaitForSeconds(0.3f);
                yield return t.Shot("salvage-deck-from-stern");
            }
            else t.Report("salvageUnlikeCargoColour", float.NaN, ColourGapMin, float.PositiveInfinity);

            // ---- the harpoon where it lies at the start ----
            NetProp harpoon = loose.Count > DinghyBuilder.HarpoonIndex ? loose[DinghyBuilder.HarpoonIndex] : null;
            if (harpoon != null)
            {
                player.TeleportToDeck(Dinghy.Spawn);
                player.LookAt(harpoon.transform.position);
                yield return new WaitForSeconds(0.3f);
                yield return t.Shot("salvage-harpoon-deck");
            }
            if (salvage != null) salvage.HostRemoveAll();
            yield return null;

            // ---- under way: crates at 30 m, 15 m and alongside, in each lane ----
            sim.ClockScale = 1f;
            sim.HostCastOff();
            sim.HostSetSeaIntensity(RunFlow.CastOffIntensity);
            yield return new WaitForSeconds(3f);   // the wake builds
            // Two renders of one moment with nothing changed between them: the method's own noise (expected 0).
            yield return null;
            CountDrawn(cam, null, out int noise, out _);
            Debug.Log("art-salvage: two renders of one moment differ in " + noise + " pixels");

            int near30 = -1, far30 = -1, near15 = -1, far15 = -1, nearSide = -1, farSide = -1;
            yield return SeaShot(t, salvage, false, SalvageRules.SpawnAheadM, SalvageBowStand, SalvageFaceBow, "salvage-near-30m", n => near30 = n);
            yield return SeaShot(t, salvage, true, SalvageRules.SpawnAheadM, SalvageBowStand, SalvageFaceBow, "salvage-far-30m", n => far30 = n);
            yield return SeaShot(t, salvage, false, 15f, SalvageBowStand, SalvageFaceBow, "salvage-near-15m", n => near15 = n);
            yield return SeaShot(t, salvage, true, 15f, SalvageBowStand, SalvageFaceBow, "salvage-far-15m", n => far15 = n);
            yield return SeaShot(t, salvage, false, SalvageStarboardRail.z - Dinghy.HalfLength, SalvageStarboardRail, SalvageLookAtAlongside,
                "salvage-near-alongside", n => nearSide = n);
            yield return SeaShot(t, salvage, true, SalvagePortRail.z - Dinghy.HalfLength, SalvagePortRail, SalvageLookAtAlongside,
                "salvage-far-alongside", n => farSide = n);
            t.Report("crateShowsAt30MPixelsNear", near30);
            t.Report("crateShowsAt30MPixelsFar", far30);
            t.Report("crateShowsAt30MPixels", near30 >= 0 && far30 >= 0 ? Mathf.Min(near30, far30) : float.NaN, 1f, float.PositiveInfinity);
            t.Report("cratePixelsNear15M", near15);
            t.Report("cratePixelsFar15M", far15);
            t.Report("cratePixelsNearAlongside", nearSide);
            t.Report("cratePixelsFarAlongside", farSide);
            if (salvage != null) salvage.HostRemoveAll();
            sim.HostReset();
        }

        // Host: one crate in the sea (near lane to starboard, far lane to port) so that it is aheadOfBowM ahead of the bow when
        // the picture is taken; the player stands at `stand` looking lookUp metres above it (NaN: facing the bow); the drawn pixels are counted in
        // the same moment, then the picture is taken and the crate removed.
        IEnumerator SeaShot(AutoTest t, SalvageCrew salvage, bool far, float aheadOfBowM, Vector3 stand, float lookUp, string shot, Action<int> counted)
        {
            if (salvage == null) { counted(-1); yield break; }
            salvage.HostRemoveAll();
            NetProp c = salvage.HostSpawnAt(!far, far ? SalvageFarOutM : SalvageNearOutM, aheadOfBowM + Dinghy.CruiseSpeed * SalvageSettleS);
            if (c == null) { counted(-1); yield break; }
            player.TeleportToDeck(stand);
            Action aim = () =>
            {
                if (float.IsNaN(lookUp)) { player.Yaw = 0f; player.Pitch = BowPitch; }
                else player.LookAt(c.transform.position + Vector3.up * lookUp);
            };
            aim();
            yield return new WaitForSeconds(SalvageSettleS);
            aim();
            yield return null;   // the camera has turned
            CountDrawn(Camera.main, c.gameObject, out int n, out RectInt box);
            Vector3 at = c.transform.position;
            Debug.Log("art-salvage: " + shot + ": the crate is " + (at.z - Dinghy.HalfLength).ToString("F2") + " m ahead of the bow, "
                + (Mathf.Abs(at.x) - Dinghy.HalfBeam).ToString("F2") + " m out, " + Vector3.Distance(player.Eye, at).ToString("F2")
                + " m from the eye; it draws " + n + " pixels" + (n > 0 ? " in a box " + box.width + " x " + box.height + " at (" + box.x + ", " + box.y + ")" : "")
                + " of a " + Screen.width + " x " + Screen.height + " frame");
            yield return t.Shot(shot);
            salvage.HostRemoveAll();
            counted(n);
        }

        // The main camera renders this moment twice into a texture, with the target's renderers on and then off (with no target,
        // twice unchanged), and counts the pixels where a channel differs by more than PixelDiffMin; box holds them (pixels,
        // origin bottom left). The HUD is not in these renders.
        static void CountDrawn(Camera cam, GameObject target, out int count, out RectInt box)
        {
            int w = Screen.width, h = Screen.height;
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            RenderTexture oldTarget = cam.targetTexture, oldActive = RenderTexture.active;
            Renderer[] rs = target != null ? target.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            var was = new bool[rs.Length];
            for (int i = 0; i < rs.Length; i++) was[i] = rs[i].enabled;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            Color32[] a = tex.GetPixels32();
            foreach (var r in rs) r.enabled = false;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            Color32[] b = tex.GetPixels32();
            for (int i = 0; i < rs.Length; i++) rs[i].enabled = was[i];
            cam.targetTexture = oldTarget;
            RenderTexture.active = oldActive;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.Destroy(tex);
            count = 0;
            int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
            for (int i = 0; i < a.Length; i++)
            {
                if (Mathf.Abs(a[i].r - b[i].r) <= PixelDiffMin && Mathf.Abs(a[i].g - b[i].g) <= PixelDiffMin && Mathf.Abs(a[i].b - b[i].b) <= PixelDiffMin) continue;
                count++;
                int x = i % w, y = i / w;
                minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
            }
            box = count > 0 ? new RectInt(minX, minY, maxX - minX + 1, maxY - minY + 1) : new RectInt();
        }

        static void Place(NetProp p, Vector3 at)
        {
            p.Body.position = at;
            p.Body.rotation = Quaternion.identity;
            p.transform.SetPositionAndRotation(at, Quaternion.identity);
            if (!p.Body.isKinematic)
            {
                p.Body.linearVelocity = Vector3.zero;
                p.Body.angularVelocity = Vector3.zero;
            }
        }

        // Five points on the side of prop p that looks toward the camera (axis-aligned), just in front of what it draws: the
        // middle of that side and four points round it, 0.15 m up and down and up to 0.15 m to either side (less on a narrow
        // prop, so all five stay on it: the cargo barrel with art is about 0.41 m across). The drawn size comes from the
        // renderers that draw.
        static Vector3[] FrontFace(NetProp p, Camera cam)
        {
            Vector3 centre = p.transform.position;
            Bounds drawn = new Bounds(centre, Vector3.zero);
            foreach (var r in p.GetComponentsInChildren<Renderer>())
                if (r.enabled) drawn.Encapsulate(r.bounds);
            Vector3 d = cam.transform.position - centre;
            d.y = 0f;
            bool alongX = Mathf.Abs(d.x) > Mathf.Abs(d.z);
            Vector3 n = alongX ? new Vector3(Mathf.Sign(d.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(d.z));
            Vector3 side = Vector3.Cross(Vector3.up, n);
            float depth = alongX ? drawn.extents.x : drawn.extents.z, across = Mathf.Min(0.15f, 0.4f * (alongX ? drawn.extents.z : drawn.extents.x));
            Vector3 mid = centre + n * (depth + 0.005f);
            return new[] { mid, mid + side * across, mid - side * across, mid + Vector3.up * 0.15f, mid - Vector3.up * 0.15f };
        }

        static Color Mean(Color[] cs, int from, int n)
        {
            Color sum = Color.clear;
            for (int i = from; i < from + n; i++) sum += cs[i];
            return sum / n;
        }

        static string Rgb(Color c) => "(" + c.r.ToString("F3") + ", " + c.g.ToString("F3") + ", " + c.b.ToString("F3") + ")";

        static bool Approx(Vector3 a, Vector3 b, float eps) => (a - b).sqrMagnitude <= eps * eps;

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // Flat distance from p to the centre of the nearest cargo prop.
        float NearestCargoM(Vector3 p)
        {
            float best = float.PositiveInfinity;
            for (int i = 0; i < CargoProps && i < loose.Count; i++) best = Mathf.Min(best, Vector3.Distance(Flat(p), Flat(loose[i].transform.position)));
            return best;
        }

        // Every renderer of the model (what names it in the log) wears its own material: not Palette or PaletteUnlit, nor a
        // copy of either (a copy keeps the Palette's shader), a supported shader that is not the error shader, and a texture
        // set in it.
        static bool DrawsOwnPaint(Transform model, string what)
        {
            if (model == null) { Debug.Log("art-slice: the " + what + " has no Model"); return false; }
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
                    Debug.Log("art-slice: " + what + " part " + r.name + " wears " + (m == null ? "nothing" : m.name + " (" + (m.shader != null ? m.shader.name : "no shader")
                        + "), textured " + textured) + (good ? "" : ": not its own paint"));
                    ok &= good;
                }
            return ok && drawn > 0;
        }
    }
}
