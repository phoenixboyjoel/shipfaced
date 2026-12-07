using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Shipfaced.Game
{
    // What is behind the main menu: the tavern, with three puppet sailors and a Nibbler playing short gags in a shuffled
    // order. Only while the menu (or "Joining") is up and this window's player is not ashore; it switches the room on and
    // parks the camera at a fixed spot looking at the bar. Nothing here is networked or solid: the puppets are models moved
    // by this script alone. Off with -greybox, and off under -autotest unless -menustage is also given.
    //   the gags: a bottle flies overhead and smashes on the wall; one sailor punches another off a stool; a sailor takes a
    //   swig, sways and falls over; the Nibbler steals a hat and is chased; a wild swing misses and the puncher spins and falls.
    [DefaultExecutionOrder(200)]   // after CameraRig (100), so the menu's camera pose wins
    public sealed class MenuStage : MonoBehaviour
    {
        internal RunFlow Run;
        internal CameraRig Rig;

        // The camera, room frame: where it stands and what it looks at. The cast plays to the right of the picture's
        // middle so the menu's words on the left stay clear.
        static readonly Vector3 CameraAt = new Vector3(2.3f, 1.55f, -0.3f), CameraLooksAt = new Vector3(-4.5f, 1.05f, -0.3f);
        const float CameraFov = 50f, ParallaxDeg = 1.5f;

        // Homes, room frame. A sits on a stool of its own.
        static readonly Vector3 StoolAt = new Vector3(-4.2f, 0f, 1.2f);
        static readonly Vector3 HomeB = new Vector3(-3.0f, 0f, 1.9f), HomeC = new Vector3(-3.3f, 0f, 0.2f);
        const float SeatY = 0.22f;   // a seated sailor's feet above the floor (the stool's top is 0.48 m; a guess, to be looked at)

        public bool On { get; private set; }

        bool allowed;
        Transform cast;
        Puppet a, b, c;
        Transform nibbler;
        readonly List<Transform> junk = new List<Transform>();   // bottles and shards in flight
        static AudioClip smash;
        static Material shardMat;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        void Awake()
        {
            var args = new List<string>(Environment.GetCommandLineArgs());
            allowed = !ArtLibrary.Greybox && (!args.Contains("-autotest") || args.Contains("-menustage"));
        }

        void Update()
        {
            var tavern = Tavern.Instance;
            bool want = allowed && Run != null && Run.Active && tavern != null && !tavern.Ashore
                && (Run.Current == RunFlow.View.Menu || Run.Current == RunFlow.View.Joining);
            if (want != On) Switch(want);
            if (On) { a.Step(); b.Step(); c.Step(); }
        }

        void Switch(bool on)
        {
            On = on;
            StopAllCoroutines();
            if (cast != null) Destroy(cast.gameObject);
            cast = null;
            junk.Clear();
            var tavern = Tavern.Instance;
            if (!on)
            {
                // Leave the room as the tavern's own switch wants it.
                if (tavern != null && !tavern.Ashore)
                {
                    tavern.Root.gameObject.SetActive(false);
                    SceneLook.Ambient(false);
                }
                return;
            }
            tavern.SetPlace(TavernBuilder.TavernPlace);   // the menu plays in the tavern, wherever the last crew ended
            tavern.Root.gameObject.SetActive(true);
            SceneLook.Ambient(true);
            BuildCast();
            StartCoroutine(Reel());
        }

        void LateUpdate()
        {
            if (!On || Rig == null || Rig.Camera == null) return;
            Vector3 at = TavernBuilder.Origin + CameraAt, look = TavernBuilder.Origin + CameraLooksAt;
            float mx = Screen.width > 0 ? Mathf.Clamp01(Input.mousePosition.x / Screen.width) - 0.5f : 0f;
            float my = Screen.height > 0 ? Mathf.Clamp01(Input.mousePosition.y / Screen.height) - 0.5f : 0f;
            at += new Vector3(0f, 0.02f * Mathf.Sin(Time.unscaledTime * 0.7f), 0.03f * Mathf.Sin(Time.unscaledTime * 0.45f));
            Quaternion rot = Quaternion.LookRotation(look - at, Vector3.up) * Quaternion.Euler(-my * ParallaxDeg, mx * ParallaxDeg * 2f, 0f);
            Rig.transform.SetPositionAndRotation(at, rot);
            Rig.Camera.fieldOfView = CameraFov;
        }

        static Vector3 R(Vector3 room) => TavernBuilder.Origin + room;
        static Vector3 R(float x, float y, float z) => TavernBuilder.Origin + new Vector3(x, y, z);

        // ---- the cast ---------------------------------------------------------------------------------------------

        void BuildCast()
        {
            cast = new GameObject("MenuStage").transform;
            var stool = new GameObject("Stool").transform;
            stool.SetParent(cast, false);
            stool.position = R(StoolAt);
            ArtLibrary.Attach("tavern_stool_a", stool, ownMaterials: true);
            a = new Puppet(cast, 1, 2, 0.0f);   // colour, hat, a seat for the idle's timing
            b = new Puppet(cast, 4, 1, 1.7f);
            c = new Puppet(cast, 6, 3, 3.4f);
            a.Place(R(StoolAt) + Vector3.up * SeatY, 100f);
            b.Place(R(HomeB), 115f);
            c.Place(R(HomeC), 75f);
            nibbler = new GameObject("MenuNibbler").transform;
            nibbler.SetParent(cast, false);
            var looks = new GameObject("Looks").transform;
            looks.SetParent(nibbler, false);
            looks.localPosition = Vector3.up * 0.25f;   // the Nibbler's origin is its capsule's centre
            ArtLibrary.Attach(Nibbler.Model, looks, ownMaterials: true);
            nibbler.gameObject.SetActive(false);
        }

        IEnumerator Reel()
        {
            yield return new WaitForSeconds(1.2f);
            var order = new List<int> { 0, 1, 2, 3, 4 };
            int last = -1;
            while (true)
            {
                for (int i = order.Count - 1; i > 0; i--)
                {
                    int k = UnityEngine.Random.Range(0, i + 1);
                    (order[i], order[k]) = (order[k], order[i]);
                }
                if (order[0] == last) (order[0], order[order.Count - 1]) = (order[order.Count - 1], order[0]);
                foreach (int gag in order)
                {
                    switch (gag)
                    {
                        case 0: yield return BottleGag(); break;
                        case 1: yield return StoolGag(); break;
                        case 2: yield return SwigGag(); break;
                        case 3: yield return HatGag(); break;
                        default: yield return SwingGag(); break;
                    }
                    last = gag;
                    yield return new WaitForSeconds(UnityEngine.Random.Range(1.6f, 3.2f));
                }
            }
        }

        static IEnumerator Tween(float seconds, Action<float> step)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                step(t / seconds);
                yield return null;
            }
            step(1f);
        }

        static float Ease(float u) => u * u * (3f - 2f * u);

        static void Sound(AudioClip clip, Vector3 at, float volume) { if (clip != null) CodeSounds.PlayAt(clip, at, volume); }

        // Walks a puppet over the floor to a point, facing the way it goes.
        static IEnumerator Walk(Puppet p, Vector3 to, float speed)
        {
            Vector3 from = p.Pos;
            to.y = from.y;
            float d = Vector3.Distance(from, to);
            if (d < 0.02f) yield break;
            float yaw = Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;
            p.Walking = true;
            yield return Tween(d / speed, u => { p.Pos = Vector3.Lerp(from, to, u); p.Yaw = Mathf.LerpAngle(p.Yaw, yaw, 0.25f); });
            p.Walking = false;
        }

        static IEnumerator Turn(Puppet p, Vector3 toward, float seconds = 0.25f)
        {
            float from = p.Yaw, to = Mathf.Atan2(toward.x - p.Pos.x, toward.z - p.Pos.z) * Mathf.Rad2Deg;
            yield return Tween(seconds, u => p.Yaw = Mathf.LerpAngle(from, to, Ease(u)));
        }

        // Falls flat on its back over the time given, with the thud when it lands.
        static IEnumerator FallBack(Puppet p, float seconds)
        {
            yield return Tween(seconds, u => p.Pitch = -90f * u * u);
            Sound(CodeSounds.Thud, p.Pos, 0.7f);
        }

        static IEnumerator GetUp(Puppet p)
        {
            float pitch = p.Pitch, roll = p.Roll;
            yield return Tween(0.55f, u => { p.Pitch = Mathf.Lerp(pitch, 0f, Ease(u)); p.Roll = Mathf.Lerp(roll, 0f, Ease(u)); });
        }

        // A jab with the sailor's own right arm: out fast, back slower.
        static IEnumerator Jab(Puppet p)
        {
            yield return Tween(0.1f, u => p.Punch = u);
            yield return Tween(0.25f, u => p.Punch = 1f - u);
        }

        // ---- gag 1: a bottle flies overhead and smashes on the wall above the bar ------------------------------------

        IEnumerator BottleGag()
        {
            Vector3 from = R(2.0f, 1.7f, 2.4f), to = R(-6.9f, 2.65f, 0.7f);
            var bottle = new GameObject("FlyingBottle").transform;
            bottle.SetParent(cast, false);
            ArtLibrary.Attach("tavern_bottle_a", bottle, ownMaterials: true);
            junk.Add(bottle);
            Sound(CodeSounds.Whoosh, from, 0.6f);
            StartCoroutine(Duck(a, 0.25f));
            StartCoroutine(Duck(c, 0.35f));
            yield return Tween(0.75f, u =>
            {
                Vector3 p = Vector3.Lerp(from, to, u);
                p.y += 0.7f * Mathf.Sin(Mathf.PI * u);
                bottle.position = p;
                bottle.rotation = Quaternion.Euler(720f * u, 40f, 200f * u);
            });
            Destroy(bottle.gameObject);
            Sound(SmashClip, to, 0.8f);
            StartCoroutine(Shards(to));
            yield return Turn(b, to, 0.3f);
            yield return new WaitForSeconds(0.9f);
            yield return Turn(b, R(HomeC), 0.4f);
        }

        static IEnumerator Duck(Puppet p, float delay)
        {
            yield return new WaitForSeconds(delay);
            yield return Tween(0.15f, u => { p.Pitch = 28f * u; p.Squash = 1f - 0.18f * u; });
            yield return new WaitForSeconds(0.7f);
            yield return Tween(0.3f, u => { p.Pitch = 28f * (1f - u); p.Squash = 0.82f + 0.18f * u; });
        }

        IEnumerator Shards(Vector3 at)
        {
            if (shardMat == null) shardMat = Resources.Load<Material>("Mats/Cloud");
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColor, new Color(0.25f, 0.5f, 0.3f));
            var bits = new List<(Transform t, Vector3 v, Vector3 spin)>();
            for (int i = 0; i < 14; i++)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                DestroyImmediate(g.GetComponent<Collider>());
                g.transform.SetParent(cast, false);
                g.transform.position = at;
                g.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.03f, 0.07f);
                var r = g.GetComponent<Renderer>();
                if (shardMat != null) r.sharedMaterial = shardMat;
                r.SetPropertyBlock(block);
                Vector3 v = new Vector3(UnityEngine.Random.Range(0.6f, 2.6f), UnityEngine.Random.Range(-0.5f, 2.2f), UnityEngine.Random.Range(-2f, 2f));
                bits.Add((g.transform, v, UnityEngine.Random.insideUnitSphere * 600f));
                junk.Add(g.transform);
            }
            float floor = TavernBuilder.Origin.y + 0.03f;
            for (float t = 0f; t < 2.2f; t += Time.deltaTime)
            {
                for (int i = 0; i < bits.Count; i++)
                {
                    var (tr, v, spin) = bits[i];
                    if (tr == null) continue;
                    v.y -= 9.8f * Time.deltaTime;
                    Vector3 p = tr.position + v * Time.deltaTime;
                    if (p.y < floor) { p.y = floor; v = new Vector3(v.x * 0.4f, -v.y * 0.25f, v.z * 0.4f); spin *= 0.4f; }
                    tr.position = p;
                    tr.Rotate(spin * Time.deltaTime, Space.Self);
                    if (t > 1.6f) tr.localScale *= 1f - 4f * Time.deltaTime;
                    bits[i] = (tr, v, spin);
                }
                yield return null;
            }
            foreach (var (tr, _, _) in bits) if (tr != null) Destroy(tr.gameObject);
        }

        // ---- gag 2: B punches A off the stool ---------------------------------------------------------------------

        IEnumerator StoolGag()
        {
            Vector3 seat = R(StoolAt) + Vector3.up * SeatY;
            yield return Walk(b, R(-4.2f, 0f, 2.05f), 1.6f);
            yield return Turn(b, seat);
            yield return Turn(a, b.Pos, 0.2f);
            yield return new WaitForSeconds(0.35f);
            StartCoroutine(Jab(b));
            yield return new WaitForSeconds(0.1f);
            Sound(CodeSounds.Thump, seat, 0.8f);
            Sound(CodeSounds.Oof, seat, 0.7f);
            Vector3 land = R(-4.2f, 0f, -0.15f);
            yield return Tween(0.45f, u =>
            {
                Vector3 p = Vector3.Lerp(seat, land, u);
                p.y += 0.5f * Mathf.Sin(Mathf.PI * u);
                a.Pos = p;
                a.Pitch = -90f * u;
            });
            Sound(CodeSounds.Thud, land, 0.7f);
            StartCoroutine(Walk(b, R(HomeB), 1.3f));
            yield return new WaitForSeconds(1.4f);
            yield return GetUp(a);
            yield return Walk(a, R(-4.2f, 0f, 0.7f), 1.2f);
            Vector3 foot = a.Pos;
            yield return Tween(0.35f, u => { a.Pos = Vector3.Lerp(foot, seat, u) + Vector3.up * (0.25f * Mathf.Sin(Mathf.PI * u)); });
            yield return Turn(a, R(HomeC), 0.3f);
            yield return Turn(b, R(HomeC), 0.3f);
        }

        // ---- gag 3: C takes a swig, sways and falls over ------------------------------------------------------------

        IEnumerator SwigGag()
        {
            c.ShowTankard(true);
            for (int i = 0; i < 2; i++)
            {
                yield return Tween(0.3f, u => { c.Raise = Ease(u); c.Pitch = -12f * Ease(u); });
                Sound(CodeSounds.Gulp, c.Pos + Vector3.up, 0.7f);
                yield return new WaitForSeconds(0.45f);
                yield return Tween(0.25f, u => { c.Raise = 1f - Ease(u); c.Pitch = -12f * (1f - Ease(u)); });
                yield return new WaitForSeconds(0.2f);
            }
            c.ShowTankard(false);
            float t0 = Time.time;
            yield return Tween(2.0f, u => c.Roll = Mathf.Sin((Time.time - t0) * 5f) * 16f * u);
            Sound(CodeSounds.Hiccup, c.Pos + Vector3.up, 0.7f);
            yield return Tween(0.15f, u => c.Hop = 0.08f * Mathf.Sin(Mathf.PI * u));
            c.Hop = 0f;
            float roll = c.Roll;
            yield return Tween(0.5f, u => c.Roll = Mathf.Lerp(roll, 90f, u * u));
            Sound(CodeSounds.Thud, c.Pos, 0.7f);
            yield return new WaitForSeconds(1.8f);
            Sound(CodeSounds.Hiccup, c.Pos, 0.5f);
            yield return new WaitForSeconds(0.6f);
            yield return GetUp(c);
        }

        // ---- gag 4: the Nibbler steals B's hat and is chased ---------------------------------------------------------

        IEnumerator HatGag()
        {
            if (b.Hat == null) yield break;
            Vector3[] lap = { R(-2.0f, 0f, 0.9f), R(-2.4f, 0f, -0.9f), R(-3.9f, 0f, -1.0f), R(-2.2f, 0f, 0.3f) };
            Vector3 door = R(-0.8f, 0f, 4.4f);
            nibbler.gameObject.SetActive(true);
            nibbler.position = door;
            yield return Scurry(nibbler, b.Pos + new Vector3(0.45f, 0f, 0.3f), 4.2f);
            Vector3 foot = nibbler.position;
            Sound(CodeSounds.Chomp, b.Pos + Vector3.up, 0.6f);
            yield return Tween(0.3f, u =>
            {
                nibbler.position = foot + Vector3.up * (1.1f * Mathf.Sin(Mathf.PI * u));
                if (u > 0.5f && b.Hat.parent != nibbler) Carry(b.Hat, nibbler, new Vector3(0f, 0.48f, 0f));
            });
            nibbler.position = foot;
            b.Raise = 1f;
            b.RaiseBoth = true;
            var chase = StartCoroutine(Chase(b, lap));
            foreach (Vector3 p in lap) yield return Scurry(nibbler, p, 3.6f);
            yield return chase;
            // The hat is thrown back and lands on B's head; the Nibbler leaves by the door.
            Transform hat = b.Hat;
            hat.SetParent(cast, true);
            Vector3 from = hat.position;
            StartCoroutine(Scurry(nibbler, door, 4.5f));
            yield return Tween(0.5f, u =>
            {
                Vector3 to = b.HatSocket.position;
                hat.position = Vector3.Lerp(from, to, u) + Vector3.up * (0.9f * Mathf.Sin(Mathf.PI * u));
                hat.Rotate(0f, 900f * Time.deltaTime, 0f, Space.World);
            });
            b.PutHatBack();
            b.RaiseBoth = false;
            yield return Tween(0.3f, u => b.Raise = 1f - u);
            yield return new WaitForSeconds(0.5f);
            nibbler.gameObject.SetActive(false);
            yield return Walk(b, R(HomeB), 1.4f);
            yield return Turn(b, R(HomeC), 0.3f);
        }

        static void Carry(Transform thing, Transform by, Vector3 at)
        {
            thing.SetParent(by, true);
            thing.localPosition = at;
            thing.localRotation = Quaternion.identity;
        }

        static IEnumerator Chase(Puppet p, Vector3[] lap)
        {
            yield return new WaitForSeconds(0.35f);
            for (int i = 0; i < lap.Length - 1; i++) yield return Walk(p, lap[i], 2.9f);
        }

        static IEnumerator Scurry(Transform t, Vector3 to, float speed)
        {
            Vector3 from = t.position;
            float d = Vector3.Distance(from, to);
            if (d < 0.02f) yield break;
            t.rotation = Quaternion.LookRotation(new Vector3(to.x - from.x, 0f, to.z - from.z), Vector3.up);
            yield return Tween(d / speed, u => t.position = Vector3.Lerp(from, to, u) + Vector3.up * (0.06f * Mathf.Abs(Mathf.Sin(u * d * 9f))));
        }

        // ---- gag 5: C swings at A, misses, spins and falls -----------------------------------------------------------

        IEnumerator SwingGag()
        {
            Vector3 seat = R(StoolAt) + Vector3.up * SeatY;
            yield return Walk(c, R(-3.7f, 0f, 0.55f), 1.6f);
            yield return Turn(c, seat);
            yield return Turn(a, c.Pos, 0.2f);
            yield return Tween(0.35f, u => c.Pitch = -14f * Ease(u));   // the wind-up
            Sound(CodeSounds.Whoosh, c.Pos + Vector3.up, 0.8f);
            StartCoroutine(Tween(0.2f, u => a.Pitch = -24f * Ease(u)));   // A leans out of the way
            c.Punch = 1f;
            float yaw = c.Yaw;
            yield return Tween(0.8f, u => { c.Yaw = yaw + 540f * Ease(u); c.Pitch = Mathf.Lerp(-14f, 10f, u); c.Punch = 1f - u * u; });
            c.Punch = 0f;
            float t0 = Time.time;
            yield return Tween(0.6f, u => c.Roll = Mathf.Sin((Time.time - t0) * 14f) * 12f);
            c.Roll = 0f;
            float pitch = c.Pitch;
            yield return Tween(0.4f, u => c.Pitch = Mathf.Lerp(pitch, -90f, u * u));
            Sound(CodeSounds.Thud, c.Pos, 0.7f);
            yield return Tween(0.3f, u => a.Pitch = -24f * (1f - Ease(u)));
            yield return new WaitForSeconds(1.5f);
            yield return GetUp(c);
            yield return Walk(c, R(HomeC), 1.3f);
            yield return Turn(c, R(HomeB), 0.3f);
            yield return Turn(a, R(HomeC), 0.3f);
        }

        // ---- the smash, made in code like the game's other sounds -----------------------------------------------------

        static AudioClip SmashClip => smash != null ? smash : smash = MakeSmash();

        static AudioClip MakeSmash()
        {
            const int rate = 44100;
            int n = (int)(rate * 0.7f);
            var data = new float[n];
            var rng = new System.Random(7);
            float[] pings = { 2300f, 3100f, 4200f, 5600f, 7100f };
            float lastNoise = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float crack = (noise - lastNoise) * Mathf.Exp(-t * 18f);   // noise with its lows taken out
                lastNoise = noise;
                float ring = 0f;
                for (int k = 0; k < pings.Length; k++)
                    ring += Mathf.Sin(2f * Mathf.PI * pings[k] * t + k) * Mathf.Exp(-t * (7f + 3f * k)) * (t > 0.03f * k ? 1f : 0f);
                data[i] = Mathf.Clamp(0.55f * crack + 0.12f * ring, -1f, 1f);
            }
            var clip = AudioClip.Create("MenuSmash", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ---- a puppet sailor -----------------------------------------------------------------------------------------

        // The sailor model with nobody inside: stood at Pos facing Yaw, leaned by Pitch (forward is positive) and Roll about
        // its feet, with a bob while standing, a stride while Walking, the right arm raised by Raise (to drink, or both arms
        // with RaiseBoth) and the punching arm thrown forward by Punch.
        sealed class Puppet
        {
            const float CentreAboveFeet = 0.85f, BodyRadius = 0.28f;

            public Vector3 Pos;
            public float Yaw, Pitch, Roll, Hop, Raise, Punch, Squash = 1f;
            public bool Walking, RaiseBoth;
            public Transform Hat { get; private set; }
            public Transform HatSocket { get; private set; }

            readonly Transform root, lean, anchor;
            readonly Transform armL, armR, foreL, foreR, footL, footR, handR;
            readonly Quaternion armLRest, armRRest, foreLRest, foreRRest, footLRest, footRRest;
            readonly float seat;
            Vector3 hatScale;
            Transform tankard;
            float stride;

            public Puppet(Transform parent, int colour, int hat, float seat)
            {
                this.seat = seat;
                root = new GameObject("Puppet").transform;
                root.SetParent(parent, false);
                lean = new GameObject("Lean").transform;
                lean.SetParent(root, false);
                anchor = new GameObject("Anchor").transform;
                anchor.SetParent(lean, false);
                anchor.localPosition = Vector3.up * CentreAboveFeet;
                Transform m = ArtLibrary.Attach(Sailors.Model, anchor, ownMaterials: true);
                if (m == null) return;
                foreach (var r in m.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] imported = r.sharedMaterials, mats = new Material[imported.Length];
                    for (int k = 0; k < imported.Length; k++) mats[k] = Sailors.CrewMaterial(imported[k], colour);
                    r.sharedMaterials = mats;
                }
                armL = ArtLibrary.Part(m, "ArmL");
                armR = ArtLibrary.Part(m, "ArmR");
                foreL = ArtLibrary.Part(m, "ForearmL");
                foreR = ArtLibrary.Part(m, "ForearmR");
                footL = ArtLibrary.Part(m, "FootL");
                footR = ArtLibrary.Part(m, "FootR");
                handR = ArtLibrary.Part(m, "HandR");
                HatSocket = ArtLibrary.Part(m, "HatSocket");
                if (armL != null) armLRest = armL.localRotation;
                if (armR != null) armRRest = armR.localRotation;
                if (foreL != null) foreLRest = foreL.localRotation;
                if (foreR != null) foreRRest = foreR.localRotation;
                if (footL != null) footLRest = footL.localRotation;
                if (footR != null) footRRest = footR.localRotation;
                string hatModel = hat > 0 && hat < Sailors.HatModels.Length ? Sailors.HatModels[hat] : null;
                if (hatModel != null && HatSocket != null)
                {
                    Hat = ArtLibrary.Attach(hatModel, HatSocket);
                    if (Hat != null)
                    {
                        Hat.localScale *= Sailors.HatScale;
                        Hat.localScale = PaletteHat(Hat, colour);
                        hatScale = Hat.localScale;
                    }
                }
            }

            // The hat's palette meshes take the crew's colour, as a player's do.
            static Vector3 PaletteHat(Transform hat, int colour)
            {
                foreach (var f in hat.GetComponentsInChildren<MeshFilter>(true))
                    f.sharedMesh = PaletteSwap.Recoloured(f.sharedMesh, PaletteSwap.Crew0, PaletteSwap.Crew0 + colour);
                return hat.localScale;
            }

            public void Place(Vector3 at, float yaw) { Pos = at; Yaw = yaw; Step(); }

            public void PutHatBack()
            {
                if (Hat == null || HatSocket == null) return;
                Hat.SetParent(HatSocket, false);
                Hat.localPosition = Vector3.zero;
                Hat.localRotation = Quaternion.identity;
                Hat.localScale = hatScale;
            }

            public void ShowTankard(bool show)
            {
                if (show && tankard == null && handR != null)
                {
                    tankard = new GameObject("Tankard").transform;
                    tankard.SetParent(handR, false);
                    ArtLibrary.Attach("tavern_tankard_a", tankard, ownMaterials: true);
                }
                if (tankard != null) tankard.gameObject.SetActive(show);
            }

            public void Step()
            {
                float now = Time.time + seat;
                bool upright = Mathf.Abs(Pitch) < 40f && Mathf.Abs(Roll) < 40f;
                stride = Walking ? stride + Time.deltaTime * 9f : Mathf.MoveTowards(stride, Mathf.Round(stride / Mathf.PI) * Mathf.PI, Time.deltaTime * 9f);
                float bob = upright ? (Walking ? 0.04f * Mathf.Abs(Mathf.Sin(stride)) : 0.012f * Mathf.Sin(now * 1.9f)) : 0f;
                // Lying, the body rests on the floor, not half in it.
                float flat = Mathf.Max(Mathf.Abs(Mathf.Sin(Pitch * Mathf.Deg2Rad)), Mathf.Abs(Mathf.Sin(Roll * Mathf.Deg2Rad)));
                root.SetPositionAndRotation(Pos + Vector3.up * (Hop + bob + flat * BodyRadius), Quaternion.Euler(0f, Yaw + (upright && !Walking ? 4f * Mathf.Sin(now * 0.6f) : 0f), 0f));
                lean.localRotation = Quaternion.Euler(Pitch, 0f, Roll);
                lean.localScale = new Vector3(1f, Squash, 1f);
                if (armL == null || armR == null) return;
                Quaternion frame = anchor.rotation;
                float swing = Walking ? 28f * Mathf.Sin(stride) : 3f * Mathf.Sin(now * 1.3f);
                // The model's ArmL is the sailor's own right arm (the punching one); ArmR carries HandR (the drinking one).
                Pose(armL, armLRest, frame, Mathf.Lerp(swing, -95f, Punch) - (RaiseBoth ? 165f * Raise : 0f), 0f);
                Pose(armR, armRRest, frame, -swing - (RaiseBoth ? 165f : 125f) * Raise, 0f);
                if (foreL != null) foreL.localRotation = foreLRest;
                if (foreR != null) Pose(foreR, foreRRest, frame, RaiseBoth ? 0f : -45f * Raise, 0f);
                float step = Walking ? 24f * Mathf.Sin(stride) : 0f;
                if (footL != null) Pose(footL, footLRest, frame, step, 0f);
                if (footR != null) Pose(footR, footRRest, frame, -step, 0f);
            }

            // A part at its rest, then turned about the body's own axes (degrees: negative x swings it forward and up).
            static void Pose(Transform part, Quaternion rest, Quaternion frame, float xDeg, float zDeg)
            {
                part.localRotation = rest;
                part.rotation = frame * Quaternion.Euler(xDeg, 0f, zDeg) * Quaternion.Inverse(frame) * part.rotation;
            }
        }
    }
}
