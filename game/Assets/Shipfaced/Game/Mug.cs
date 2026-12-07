using Shipfaced.Net;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shipfaced.Game
{
    // The keg and the mugs (Joel, 2026-12-07): for a person playing (Keg.On, never under -autotest, as NibblerCrew.Biting is)
    // the three cargo barrels become one keg with a tap (cargo prop 0) and two plain crates, and there are Keg.Mugs mugs
    // aboard. E with an empty mug in hand at the keg fills it (Keg.FillSeconds, the holder staying by the keg); E with a
    // full mug in hand drinks it (Keg.MugHeal, and the wobble a swig gives). A full mug can be put down and left for later:
    // the mugs are the limit. The host decides (CrewVitals); automation keeps the old barrels and their swigs.
    // TODO(joel): the numbers are first guesses, to retune by play.
    public static class Keg
    {
        // -keg on the command line puts them in an automated run too (for a picture of the deck; the scenarios expect the barrels).
        public static readonly bool On = AutoTest.Arg("-autotest") == null || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-keg") >= 0;
        public const int Mugs = 3, MugHeal = 1, KegProp = 0;
        public const float FillSeconds = 2.5f;
        public const int MugFirstId = 700;
        public static bool IsMugId(int id) => id >= MugFirstId && id < MugFirstId + Mugs;
    }

    // One mug: whether it is full (the host says; every window shows it as an amber disc at its top).
    public sealed class Mug : MonoBehaviour
    {
        public bool Full;
        public float FillingUntil;   // this window's own: Time.time the fill it asked for should be done (the prompt)

        Transform disc;
        static Material amber;

        void Awake()
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            g.name = "Drink";
            Destroy(g.GetComponent<Collider>());
            if (amber == null)
            {
                amber = new Material(Resources.Load<Material>("Mats/BucketWater")) { hideFlags = HideFlags.HideAndDontSave };
                amber.color = new Color(0.95f, 0.6f, 0.1f, 1f);
            }
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = amber;
            r.shadowCastingMode = ShadowCastingMode.Off;
            disc = g.transform;
            disc.SetParent(transform, false);
            // The body is a cylinder primitive (2 tall, 1 across): the disc sits just under its top.
            disc.localPosition = new Vector3(0f, 0.86f, 0f);
            disc.localScale = new Vector3(0.72f, 0.03f, 0.72f);
            g.SetActive(false);
        }

        void LateUpdate()
        {
            if (disc.gameObject.activeSelf != Full) disc.gameObject.SetActive(Full);
        }
    }
}
