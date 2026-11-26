using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Shipfaced.Net;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shipfaced.Game
{
    // SPIKE (throwaway, branch spike/art-b-test): art direction B test props in the tavern. Not in $AllScenarios.
    //
    // art-b-test (single window, run flow on): host, arrive ashore, then a row of props on the floor near the board wall,
    // left to right as the camera sees it: the game's tavern_chest and tavern_barrel (palette material, as drawn today),
    // the scripted chest, the AI chest, the scripted barrel, the AI barrel. The four test models keep their own glTFast
    // materials (instantiated directly, not through ArtLibrary.Attach). Pictures from a standing eye: the row, the chests,
    // the barrels; in today's tavern light (-day) and in a darker, warmer night light set here only (-night).
    sealed class SpikeArtScenarios
    {
        const float RowZ = -2.2f, Spacing = 1f;

        readonly NetSession session;
        readonly PlayerController player;
        readonly MenuScreen menu;

        public SpikeArtScenarios(NetSession session, PlayerController player, MenuScreen menu)
        {
            this.session = session;
            this.player = player;
            this.menu = menu;
        }

        public static void Register(Func<SpikeArtScenarios> get)
        {
            AutoTest.Register("art-b-test", TavernScenarios.Scene, t => get().ArtBTest(t), runFlow: true);
        }

        // Night light (scenario only): trilight ambient, lantern lights.
        static readonly Color NightSky = new Color(0.16f, 0.11f, 0.07f), NightEquator = new Color(0.13f, 0.09f, 0.06f),
            NightGround = new Color(0.07f, 0.05f, 0.035f), NightLamp = new Color(1f, 0.66f, 0.36f);
        const float NightLampIntensity = 2.6f, NightLampRange = 6f;

        IEnumerator ArtBTest(AutoTest t)
        {
            yield return null;
            var tavern = Tavern.Instance;
            if (tavern == null || tavern.Root == null) { t.Report("tavernBuilt", false); yield break; }
            menu.Host();
            yield return AutoTest.Until(() => session.InSession, 5f);
            yield return AutoTest.Until(() => tavern.Ashore, 3f);
            t.Report("ashore", tavern.Ashore);
            if (!tavern.Ashore) yield break;
            yield return new WaitForSeconds(0.4f);

            // HUD: the tavern panel (VoyageHud) off; the crosshair kept off every frame (RunFlow turns it back on in Update).
            var hud = UnityEngine.Object.FindFirstObjectByType<VoyageHud>();
            if (hud != null) hud.enabled = false;
            bool hideCrosshair = true;
            t.StartCoroutine(KeepCrosshairOff(() => hideCrosshair));

            Vector3 o = TavernBuilder.Origin;
            // The room's own looks chest sits in the corner behind the row's left end and reads as a seventh prop: hidden.
            Transform roomChest = tavern.Root.Find("Chest");
            if (roomChest != null) foreach (var r in roomChest.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            var row = new GameObject("ArtBRow").transform;
            // Left to right as seen from the camera at +z looking toward -z: left is +x.
            var placed = new List<Transform>
            {
                PlaceGame("tavern_chest", row, o + new Vector3(2.5f, 0f, RowZ)),
                PlaceGame("tavern_barrel", row, o + new Vector3(1.5f, 0f, RowZ)),
                PlaceTest("spike_chest_scripted", row, o + new Vector3(0.5f, 0f, RowZ), 0f, 0f),
                PlaceTest("spike_chest_tripo", row, o + new Vector3(-0.5f, 0f, RowZ), 90f, 0.60f),
                PlaceTest("spike_barrel_scripted", row, o + new Vector3(-1.5f, 0f, RowZ), 0f, 0f),
                PlaceTest("spike_barrel_tripo", row, o + new Vector3(-2.5f, 0f, RowZ), 0f, 0.90f),
            };
            string[] names = { "gameChest", "gameBarrel", "scriptedChest", "tripoChest", "scriptedBarrel", "tripoBarrel" };
            for (int i = 0; i < placed.Count; i++)
            {
                t.Report(names[i] + "Placed", placed[i] != null);
                if (placed[i] == null) continue;
                Bounds b = Bounds(placed[i]);
                t.Report(names[i] + "HeightM", b.size.y);
                Debug.Log("art-b-test: " + names[i] + " bounds centre " + (b.center - o).ToString("F3") + " size " + b.size.ToString("F3"));
                if (i >= 2) LogMaterials(names[i], placed[i]);
            }

            // Does the scripted models' material multiply vertex colour? Two small quads with its material, same UVs, one
            // white and one dark grey in COLOR: their drawn brightness ratio (near 1: ignored; near 0.2: multiplied).
            Transform scripted = placed[2];
            if (scripted != null)
            {
                float ratio = float.NaN;
                yield return VertexColourProbe(scripted, r => ratio = r);
                t.Report("scriptedVertexColourRatio", ratio);
            }

            // Day: the tavern's light as it is.
            yield return Shots(t, o, "day");

            // Night: lower and warmer ambient, stronger and warmer lanterns. (Additional-light shadows are off in the URP
            // asset and their shader variants are stripped from the build, so the lanterns cast none.)
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = NightSky;
            RenderSettings.ambientEquatorColor = NightEquator;
            RenderSettings.ambientGroundColor = NightGround;
            foreach (var l in tavern.Root.GetComponentsInChildren<Light>(true))
            {
                if (l.type != LightType.Point) continue;
                l.intensity = NightLampIntensity;
                l.range = NightLampRange;
                l.color = NightLamp;
            }
            yield return new WaitForSeconds(0.2f);
            yield return Shots(t, o, "night");

            hideCrosshair = false;
            UnityEngine.Object.Destroy(row.gameObject);
        }

        IEnumerator Shots(AutoTest t, Vector3 o, string tag)
        {
            yield return Picture(t, "artb-row-" + tag, o + new Vector3(0f, 0.05f, 1.6f), o + new Vector3(0f, 0.4f, RowZ));
            yield return Picture(t, "artb-chests-" + tag, o + new Vector3(0f, 0.05f, RowZ + 1.3f), o + new Vector3(0f, 0.3f, RowZ));
            yield return Picture(t, "artb-barrels-" + tag, o + new Vector3(-2f, 0.05f, RowZ + 1.5f), o + new Vector3(-2f, 0.45f, RowZ));
        }

        IEnumerator Picture(AutoTest t, string name, Vector3 stand, Vector3 look)
        {
            player.TeleportToDeck(stand);
            yield return new WaitForSeconds(0.3f);
            player.LookAt(look);
            yield return new WaitForSeconds(0.2f);
            yield return t.Shot(name);
        }

        IEnumerator KeepCrosshairOff(Func<bool> keep)
        {
            while (keep())
            {
                player.ShowHud = false;
                yield return null;
            }
        }

        // The game's model as the game draws it today: through ArtLibrary.Attach (palette material), stood on the floor.
        static Transform PlaceGame(string model, Transform parent, Vector3 floorPoint)
        {
            var holder = new GameObject(model).transform;
            holder.SetParent(parent, false);
            if (ArtLibrary.Attach(model, holder) == null) { UnityEngine.Object.Destroy(holder.gameObject); return null; }
            StandOn(holder, floorPoint);
            return holder;
        }

        // A test model with its own imported materials: turned, scaled to a height (0: as modelled), stood on the floor.
        static Transform PlaceTest(string model, Transform parent, Vector3 floorPoint, float yaw, float height)
        {
            var source = Resources.Load<GameObject>("Models/" + model);
            if (source == null) { Debug.Log("art-b-test: no model " + model); return null; }
            var holder = new GameObject(model).transform;
            holder.SetParent(parent, false);
            Transform m = UnityEngine.Object.Instantiate(source).transform;
            m.SetParent(holder, false);
            m.localRotation = Quaternion.Euler(0f, yaw, 0f) * m.localRotation;
            foreach (var r in m.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }
            if (height > 0f)
            {
                float h = Bounds(holder).size.y;
                if (h > 1e-4f) holder.localScale = Vector3.one * (height / h);
            }
            StandOn(holder, floorPoint);
            return holder;
        }

        static Bounds Bounds(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(t.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        // Moves t so its drawn bounds sit on the floor, centred over floorPoint.
        static void StandOn(Transform t, Vector3 floorPoint)
        {
            Bounds b = Bounds(t);
            t.position += new Vector3(floorPoint.x - b.center.x, floorPoint.y - b.min.y, floorPoint.z - b.center.z);
        }

        static void LogMaterials(string name, Transform model)
        {
            var sb = new StringBuilder("art-b-test: " + name + " materials:");
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh = r is MeshRenderer ? r.GetComponent<MeshFilter>()?.sharedMesh : (r as SkinnedMeshRenderer)?.sharedMesh;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) { sb.Append("\n  ").Append(r.name).Append(": null material"); continue; }
                    Texture tex = m.HasProperty("baseColorTexture") ? m.GetTexture("baseColorTexture")
                        : m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.mainTexture;
                    sb.Append("\n  ").Append(r.name).Append(": ").Append(m.name).Append(" shader '").Append(m.shader.name)
                        .Append("' supported ").Append(m.shader.isSupported)
                        .Append(", texture ").Append(tex != null ? tex.name + " " + tex.width + "x" + tex.height : "none")
                        .Append(", mesh colours ").Append(mesh != null && mesh.HasVertexAttribute(VertexAttribute.Color))
                        .Append(", keywords [").Append(string.Join(" ", m.shaderKeywords)).Append("]");
                }
            }
            Debug.Log(sb.ToString());
        }

        IEnumerator VertexColourProbe(Transform scripted, Action<float> done)
        {
            Material mat = null;
            foreach (var r in scripted.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterial != null) { mat = r.sharedMaterial; break; }
            if (mat == null) { done(float.NaN); yield break; }
            Vector3 o = TavernBuilder.Origin;
            player.TeleportToDeck(o + new Vector3(0f, 0.05f, 0.5f));
            yield return new WaitForSeconds(0.3f);
            player.LookAt(player.Eye + Vector3.forward);
            yield return new WaitForSeconds(0.2f);
            var cam = player.Rig.Camera;
            var white = Quad("ProbeWhite", mat, Color.white, cam, -0.15f);
            var grey = Quad("ProbeGrey", mat, new Color(0.2f, 0.2f, 0.2f, 1f), cam, 0.15f);
            var probe = new PixelProbe(cam, white.position, grey.position);
            yield return probe.Read();
            float bw = Brightness(probe.Colours[0]), bg = Brightness(probe.Colours[1]);
            float ratio = probe.AllOnScreen && bw > 1e-4f ? bg / bw : float.NaN;
            Debug.Log("art-b-test: vertex colour probe on '" + mat.name + "': white quad " + probe.Colours[0] + ", grey quad "
                + probe.Colours[1] + ", ratio " + ratio.ToString("F3", CultureInfo.InvariantCulture));
            UnityEngine.Object.Destroy(white.gameObject);
            UnityEngine.Object.Destroy(grey.gameObject);
            done(ratio);
        }

        static float Brightness(Color c) => (c.r + c.g + c.b) / 3f;

        // A 0.2 m quad 1 m in front of the camera, offset sideways, facing it; all UVs on one texel, COLOR = colour.
        static Transform Quad(string name, Material mat, Color colour, Camera cam, float side)
        {
            var g = new GameObject(name);
            g.transform.position = cam.transform.position + cam.transform.forward * 1f + cam.transform.right * side;
            g.transform.rotation = Quaternion.LookRotation(cam.transform.forward, Vector3.up);
            var mesh = new Mesh
            {
                vertices = new[] { new Vector3(-0.1f, -0.1f, 0f), new Vector3(0.1f, -0.1f, 0f), new Vector3(-0.1f, 0.1f, 0f), new Vector3(0.1f, 0.1f, 0f) },
                triangles = new[] { 0, 2, 1, 2, 3, 1 },
                normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
                uv = new[] { new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f) },
                colors = new[] { colour, colour, colour, colour },
                tangents = new[] { new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1) },
            };
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = g.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return g.transform;
        }
    }
}
