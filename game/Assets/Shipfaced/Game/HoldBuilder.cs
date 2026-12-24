using System;
using Shipfaced.Sim;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Shipfaced.Game
{
    // The inside of a boat with a hold (BoatSpec.HasHold), added by DinghyBuilder to the ordinary hull: the deck with its hatch,
    // the stair, the mast with its sail, the wheel, two lanterns below, and where the loose things lie on it. Grey boxes in the
    // game's own materials, with the tavern's lantern, rope and barrel for dressing until the ship's own pieces are chosen.
    // HoldRig turns the wheel, lets the sail out and swings the lanterns.
    static class HoldBuilder
    {
        const float MastZ = 2.95f, MastRadius = 0.13f, MastTop = 7.2f;
        const float SailTop = 6.9f, SailHalfWidth = 1.9f, SailDrop = 2.5f, SailZ = MastZ + 0.22f;
        const float WheelUp = 1.02f, WheelRadius = 0.42f;

        // The keg and one bucket on deck, the rest of the cargo and most of the tools below, planks and the harpoon above: whatever
        // the trouble is, something for it is on the other level. In DinghyBuilder's order; heights from the floor.
        static readonly Vector3[] LooseSpots =
        {
            Up(-1.7f, 0.3f, 3.9f), new Vector3(-0.4f, 0.3f, 4.5f), new Vector3(1.8f, 0.3f, -0.1f),               // the keg, two crates
            new Vector3(-1.95f, 0.07f, -2.6f), new Vector3(1.95f, 0.07f, 0.75f), new Vector3(-1.9f, 0.12f, 0.5f),   // two tape rolls, a paste tub
            new Vector3(-0.3f, 0.09f, -4.7f), new Vector3(0f, 0.09f, -4.7f), Up(1.95f, 0.09f, 2.3f),                // three bungs
            Up(1.95f, 0.045f, -0.4f), Up(1.65f, 0.045f, -0.4f), new Vector3(1.75f, 0.045f, -1.6f),                // three planks
            new Vector3(0.95f, 0.14f, 2.3f), Up(-1.0f, 0.14f, -2.1f),                                             // two buckets
            Up(2.02f, 0.04f, -4.0f),                                                                              // the harpoon
        };

        static Vector3 Up(float x, float y, float z) => new Vector3(x, Boats.Brig.DeckY + y, z);

        public static Vector3 LooseAt(int i) => LooseSpots[Mathf.Clamp(i, 0, LooseSpots.Length - 1)];
        public static Vector3 MugAt(int k) => Up(-1.95f + 0.25f * k, 0.09f, 3.2f);

        // More tools for the bigger crew: name, tool or bucket, and where.
        public static readonly (ToolKind Tool, Vector3 At)[] Extras =
        {
            (ToolKind.TapeRoll, Up(1.95f, 0.07f, 2.7f)), (ToolKind.TapeRoll, new Vector3(1.0f, 0.07f, -4.7f)), (ToolKind.PasteTub, Up(-1.95f, 0.12f, 1.9f)),
            (ToolKind.Bung, new Vector3(0.3f, 0.09f, -4.7f)), (ToolKind.None, new Vector3(-0.95f, 0.14f, 2.3f)), (ToolKind.None, Up(1.0f, 0.14f, -2.1f)),
            (ToolKind.Plank, new Vector3(-1.6f, 0.045f, 1.6f)),
        };

        public static void Fit(Transform root)
        {
            BoatSpec s = Boat.Current;
            Material deck = Load("Deck"), rail = Load("Rail"), plank = Load("Plank"), hull = Load("Hull");
            float ib = s.HalfBeam - s.WallThickness, il = s.HalfLength - s.WallThickness, top = s.DeckY, under = top - BoatSpec.DeckThickness;
            float hx = s.HatchHalfX, aft = s.HatchAftZ, fore = s.HatchForwardZ;

            // The deck, in four pieces round the hatch, and the beams that carry it.
            Box("DeckPort", new Vector3(-ib, under, -il), new Vector3(-hx, top, il), deck, root, true);
            Box("DeckStarboard", new Vector3(hx, under, -il), new Vector3(ib, top, il), deck, root, true);
            Box("DeckAft", new Vector3(-hx, under, -il), new Vector3(hx, top, aft), deck, root, true);
            Box("DeckFore", new Vector3(-hx, under, fore), new Vector3(hx, top, il), deck, root, true);
            for (float z = -il + 0.7f; z < il; z += 1.4f)
            {
                if (z > aft - 0.1f && z < fore + 0.1f)
                {
                    Box("Beam", new Vector3(-ib, under - 0.09f, z - 0.06f), new Vector3(-hx, under, z + 0.06f), rail, root, false);
                    Box("Beam", new Vector3(hx, under - 0.09f, z - 0.06f), new Vector3(ib, under, z + 0.06f), rail, root, false);
                }
                else Box("Beam", new Vector3(-ib, under - 0.09f, z - 0.06f), new Vector3(ib, under, z + 0.06f), rail, root, false);
            }
            // A low trim round the hatch, so its edge reads from a way off; nothing to trip on.
            const float T = 0.07f, H = 0.035f;
            Box("HatchTrim", new Vector3(-hx - T, top, aft), new Vector3(-hx, top + H, fore + T), rail, root, false);
            Box("HatchTrim", new Vector3(hx, top, aft), new Vector3(hx + T, top + H, fore + T), rail, root, false);
            Box("HatchTrim", new Vector3(-hx, top, fore), new Vector3(hx, top + H, fore + T), rail, root, false);

            Stair(root, plank, rail, hx, aft, s.StairFootZ, top);
            var rig = root.gameObject.AddComponent<HoldRig>();
            Mast(root, rail, plank, rig, top);
            Wheel(root, rail, plank, rig, s.Wheel);
            Lantern(root, rig, new Vector3(-1.05f, under - 0.09f, -2.4f));
            Lantern(root, rig, new Vector3(1.05f, under - 0.09f, 2.9f));
            Dress(root, "tavern_rope", new Vector3(1.8f, top, 4.6f), 40f);
            Dress(root, "tavern_barrel_a", new Vector3(-1.75f, 0f, -4.6f), 15f);
        }

        // One flat slope that feet and loose things run on, drawn as steps between two rails.
        static void Stair(Transform root, Material step, Material side, float halfWidth, float topZ, float footZ, float height)
        {
            float run = footZ - topZ, length = Mathf.Sqrt(run * run + height * height), pitch = Mathf.Atan2(height, run) * Mathf.Rad2Deg;
            const float Thick = 0.1f;
            var slope = new GameObject("Stair").transform;
            slope.SetParent(root, false);
            // Its +z runs up the slope: aft and up.
            slope.localRotation = Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(-pitch, 0f, 0f);
            slope.localPosition = new Vector3(0f, height * 0.5f, (topZ + footZ) * 0.5f);
            var box = slope.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(halfWidth * 2f - 0.06f, Thick, length);
            box.center = new Vector3(0f, -Thick * 0.5f, 0f);
            const int Steps = 9;
            for (int i = 0; i < Steps; i++)
            {
                float y = height * (i + 0.5f) / Steps, z = footZ - run * (i + 0.5f) / Steps;
                Box("Step", new Vector3(-halfWidth + 0.07f, y - 0.05f, z - 0.16f), new Vector3(halfWidth - 0.07f, y, z + 0.16f), step, root, false);
            }
            for (int s = -1; s <= 1; s += 2)
                Nibbler.Part(PrimitiveType.Cube, "StairSide", side, slope, new Vector3(s * (halfWidth - 0.05f), -0.04f, 0f), new Vector3(0.06f, 0.2f, length));
        }

        static void Mast(Transform root, Material wood, Material cloth, HoldRig rig, float deckY)
        {
            var mast = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            mast.name = "Mast";
            mast.transform.SetParent(root, false);
            mast.transform.localPosition = new Vector3(0f, MastTop * 0.5f, MastZ);
            mast.transform.localScale = new Vector3(MastRadius * 2f, MastTop * 0.5f, MastRadius * 2f);
            mast.GetComponent<Renderer>().sharedMaterial = wood;
            var yard = Nibbler.Part(PrimitiveType.Cylinder, "Yard", wood, root, new Vector3(0f, SailTop, SailZ - 0.08f), new Vector3(0.12f, SailHalfWidth + 0.15f, 0.12f));
            yard.localRotation = Quaternion.Euler(0f, 0f, 90f);
            // The sail hangs from the yard, a grid that bellies forward; HoldRig lets it out by its height.
            var sail = new GameObject("Sail");
            sail.transform.SetParent(root, false);
            sail.transform.localPosition = new Vector3(0f, SailTop - 0.05f, SailZ);
            sail.AddComponent<MeshFilter>().sharedMesh = SailMesh();
            sail.AddComponent<MeshRenderer>().sharedMaterial = Load("Paste");
            rig.Sail = sail.transform;
        }

        // Both faces, so it reads from the deck as well as from ahead: 1 high under its own origin, SailDrop at full.
        static Mesh SailMesh()
        {
            const int N = 10;
            var v = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();
            for (int face = 0; face < 2; face++)
                for (int j = 0; j <= N; j++)
                    for (int i = 0; i <= N; i++)
                    {
                        float u = i / (float)N, w = j / (float)N;
                        float belly = 0.55f * Mathf.Sin(Mathf.PI * u) * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.05f, 0.85f, w));
                        v.Add(new Vector3(Mathf.Lerp(-SailHalfWidth, SailHalfWidth, u), -SailDrop * w, belly));
                    }
            int half = (N + 1) * (N + 1);
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    int a = j * (N + 1) + i, b = a + 1, c = a + N + 1, d = c + 1;
                    tris.AddRange(new[] { a, b, c, b, d, c });
                    tris.AddRange(new[] { half + a, half + c, half + b, half + b, half + c, half + d });
                }
            var m = new Mesh { name = "Sail" };
            m.SetVertices(v);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static void Wheel(Transform root, Material wood, Material pale, HoldRig rig, Vector3 at)
        {
            Box("WheelStand", at + new Vector3(-0.12f, 0f, 0.05f), at + new Vector3(0.12f, WheelUp + 0.08f, 0.3f), wood, root, true);
            var wheel = new GameObject("Wheel").transform;
            wheel.SetParent(root, false);
            wheel.localPosition = at + new Vector3(0f, WheelUp, -0.04f);
            Transform hub = Nibbler.Part(PrimitiveType.Cylinder, "Hub", wood, wheel, Vector3.zero, new Vector3(0.16f, 0.06f, 0.16f));
            hub.localRotation = Quaternion.Euler(90f, 0f, 0f);
            const int Rim = 16, Spokes = 8;
            for (int i = 0; i < Rim; i++)
            {
                float a = 360f * i / Rim;
                Transform p = Nibbler.Part(PrimitiveType.Cube, "Rim", wood, wheel, Quaternion.Euler(0f, 0f, a) * Vector3.up * WheelRadius,
                    new Vector3(2f * Mathf.PI * WheelRadius / Rim + 0.015f, 0.055f, 0.055f));
                p.localRotation = Quaternion.Euler(0f, 0f, a);
            }
            for (int i = 0; i < Spokes; i++)
            {
                Transform p = Nibbler.Part(PrimitiveType.Cube, "Spoke", i == 0 ? Load("Bung") : pale, wheel,
                    Quaternion.Euler(0f, 0f, 360f * i / Spokes) * Vector3.up * (WheelRadius * 0.65f), new Vector3(0.035f, WheelRadius * 1.3f, 0.035f));
                p.localRotation = Quaternion.Euler(0f, 0f, 360f * i / Spokes);
            }
            rig.Wheel = wheel;
        }

        // Hung from a beam by its top, with a warm light: the hold is lit by these and by the hatch.
        static void Lantern(Transform root, HoldRig rig, Vector3 beam)
        {
            const float Tall = 0.26f;   // up among the beams: a sailor is 1.7 m and the deck is 2.08 m overhead
            var hook = new GameObject("HoldLantern").transform;
            hook.SetParent(root, false);
            hook.localPosition = beam;
            Transform model = ArtLibrary.Attach("tavern_lantern", hook);
            if (model != null)
            {
                model.localScale *= Tall / 0.6f;   // the tavern's is 0.6 m, about its middle
                model.localPosition = Vector3.down * (Tall * 0.5f);
                foreach (var r in model.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            else Nibbler.Part(PrimitiveType.Cube, "Lamp", Load("Marker"), hook, Vector3.down * 0.2f, new Vector3(0.18f, 0.3f, 0.18f));
            var glow = new GameObject("Light").AddComponent<Light>();
            glow.transform.SetParent(hook, false);
            glow.transform.localPosition = Vector3.down * (Tall + 0.05f);
            glow.type = LightType.Point;
            glow.range = 7f;
            glow.intensity = SceneLook.Art ? 5f : 1.4f;
            glow.color = new Color(1f, 0.8f, 0.6f);
            glow.shadows = LightShadows.None;
            rig.Lanterns.Add(hook);
        }

        static void Dress(Transform root, string model, Vector3 at, float yaw)
        {
            if (!ArtLibrary.Has(model)) return;
            var g = new GameObject("Dressing_" + model).transform;
            g.SetParent(root, false);
            g.localPosition = at;
            g.localRotation = Quaternion.Euler(0f, yaw, 0f);
            ArtLibrary.Attach(model, g, ownMaterials: true);
            if (model != "tavern_barrel_a") return;
            var c = g.gameObject.AddComponent<BoxCollider>();
            c.size = new Vector3(0.62f, 0.9f, 0.62f);
            c.center = Vector3.up * 0.45f;
        }

        static Material Load(string name) => Resources.Load<Material>("Mats/" + name);

        static void Box(string name, Vector3 min, Vector3 max, Material mat, Transform parent, bool collider)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = (min + max) * 0.5f;
            g.transform.localScale = max - min;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.Destroy(g.GetComponent<Collider>());
        }
    }

    // What moves on the boat with a hold, in every window: the wheel turns (and spins with nobody at it), the sail is let out with
    // the speed, the lanterns hang the way the sea says down is.
    sealed class HoldRig : MonoBehaviour
    {
        internal Transform Wheel, Sail;
        internal readonly System.Collections.Generic.List<Transform> Lanterns = new System.Collections.Generic.List<Transform>();
        float turn, turnSpeed, let = 0.25f;

        void LateUpdate()
        {
            var sim = Net.SimSync.Instance;
            var helm = Helm.Instance;
            bool sailing = sim != null && sim.Sailing;
            bool held = helm != null && helm.Steering != -1, fast = held && helm.Fast;
            float dt = Time.deltaTime, t = Time.time;
            float want = !sailing ? 0f : held ? 50f * Mathf.Sin(t * 1.1f) + (fast ? 60f * Mathf.Sin(t * 5.3f) : 0f) : 210f * Mathf.Sin(t * 0.7f) + 120f * Mathf.Sin(t * 1.9f);
            turnSpeed = Mathf.Lerp(turnSpeed, want, 4f * dt);
            turn += turnSpeed * dt;
            if (Wheel != null) Wheel.localRotation = Quaternion.Euler(0f, 0f, turn);
            let = Mathf.MoveTowards(let, !sailing ? 0.18f : fast ? 1f : held ? 0.7f : 0.45f, 0.5f * dt);
            if (Sail != null)
            {
                float flap = sailing && !held ? 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(t * 6f)) : fast ? 1.25f : 1f;
                Sail.localScale = new Vector3(1f, let, let < 0.25f ? 0.2f : flap);
            }
            if (sim == null) return;
            Quaternion hang = Quaternion.FromToRotation(Vector3.up, sim.Pose.OceanUp);
            for (int i = 0; i < Lanterns.Count; i++)
                Lanterns[i].localRotation = Quaternion.Slerp(Lanterns[i].localRotation, Quaternion.SlerpUnclamped(Quaternion.identity, hang, 1.4f), 3f * dt);
        }
    }
}
