using System.Collections.Generic;
using Shipfaced.Sim;
using Shipfaced.Net;
using UnityEngine;

namespace Shipfaced.Game
{
    // How the voyage's build (Sim/Ramp.cs) looks and sounds, in every window, for a person playing (Pressure.On; otherwise it
    // does nothing at all). Worked out here from the synced clock and the voyages done, so nothing is sent:
    //   the sky, the sea, the sunlight, the clouds and the fill light darken with Ramp.Storm and clear once the boat is in;
    //   the wind rises with it, and from Ramp.BigSeaFrom thunder rolls now and then with one soft flash (no flash with the
    //   camera shake setting off);
    //   each new part of the voyage says a short line, and the sprint rings the harbor bell and brings the harbor light up over
    //   the horizon, near by the time the boat is in.
    [DefaultExecutionOrder(60)]
    public sealed class RampView : MonoBehaviour
    {
        const float LineSeconds = 4f, ClearSeconds = 6f, FlashSeconds = 0.5f;
        const float ThunderEveryMin = 11f, ThunderEveryMax = 19f, ThunderVolume = 0.9f, BellVolume = 0.8f, BellGapSeconds = 1.1f;
        const int BellRings = 4;
        const float WindLow = 0.24f, WindHigh = 0.5f;
        const float LightFarM = 620f, LightNearM = 40f, LightAsideM = 16f;

        // What everything is at Storm 1 (at 0 it is the scene's own).
        static readonly Color StormZenith = new Color(0.10f, 0.13f, 0.20f), StormHorizon = new Color(0.36f, 0.40f, 0.46f),
            StormDeep = new Color(0.02f, 0.10f, 0.18f), StormLit = new Color(0.08f, 0.25f, 0.33f);
        const float StormSun = 0.35f, StormFill = 0.6f, StormCloud = 0.38f;   // shares of the scene's own

        internal NetSession Session;
        internal RunFlow Run;
        internal OceanRig Ocean;

        public float Storm01 { get; private set; }
        // How far this window's player is into a hold, 0 to 1: the weather is muffled and the light is the lanterns'.
        public float Under01 { get; private set; }
        const float UnderFill = 0.45f, UnderWind = 0.35f;
        public string LineShown => Time.time < lineUntil ? line : "";

        static readonly int Base = Shader.PropertyToID("_BaseColor"), Horizon = Shader.PropertyToID("_HorizonColor"),
            Lit = Shader.PropertyToID("_LitColor"), Haze = Shader.PropertyToID("_HazeColor");

        Color zenith, horizon, deep, lit, haze;
        float sun;
        readonly List<Renderer> clouds = new List<Renderer>();
        readonly List<Color> cloudColours = new List<Color>();
        MaterialPropertyBlock block;
        Transform harborLight;
        AudioSource wind;
        string line = "";
        float lineUntil, nextBell, nextThunder, flashAt = float.NegativeInfinity;
        int bellsLeft;
        Beat beat;
        bool underWay, touched;

        void Start()
        {
            if (Ocean.SkyArt != null) { zenith = Ocean.SkyArt.GetColor(Base); horizon = Ocean.SkyArt.GetColor(Horizon); }
            if (Ocean.SeaArt != null) { deep = Ocean.SeaArt.GetColor(Base); lit = Ocean.SeaArt.GetColor(Lit); haze = Ocean.SeaArt.GetColor(Haze); }
            sun = Ocean.Sun.intensity;
            block = new MaterialPropertyBlock();
            foreach (Transform c in Ocean.Root)
            {
                if (c.name != "Cloud") continue;
                foreach (var r in c.GetComponentsInChildren<Renderer>())
                {
                    if (r.sharedMaterial == null || !r.sharedMaterial.HasProperty(Base)) continue;
                    clouds.Add(r);
                    cloudColours.Add(r.sharedMaterial.GetColor(Base));
                }
            }
        }

        void LateUpdate()
        {
            var sim = SimSync.Instance;
            if (!Pressure.On || sim == null || !Run.Active) return;
            bool sailing = Session.InSession && sim.Sailing;
            int voyage = Run.VoyagesDone + 1;
            float p = sim.Clock.Progress01;
            if (sailing)
            {
                Beat now = Ramp.At(voyage, p);
                if (!underWay) { beat = now; nextThunder = Time.time + 2f; }
                else if (now != beat) { beat = now; NewBeat(now); }
            }
            else bellsLeft = 0;
            underWay = sailing;

            bool sunk = Session.InSession && sim.Clock.Phase == VoyagePhase.Sunk;   // it goes down in the weather it was in
            if (sailing) Storm01 = Ramp.Storm(voyage, p);
            else if (!sunk) Storm01 = Session.InSession && sim.Clock.Phase == VoyagePhase.Arrived ? Mathf.MoveTowards(Storm01, 0f, Time.deltaTime / ClearSeconds) : 0f;

            Under01 = Mathf.MoveTowards(Under01, Session.InSession && Dinghy.Below(Ear + Vector3.down * 0.9f) ? 1f : 0f, Time.deltaTime * 3f);
            Ring();
            Thunder(sailing || sunk);
            Blow();
            Paint();
            ShowHarborLight(sailing && beat == Beat.Sprint, Mathf.InverseLerp(Ramp.StartOf(Beat.Sprint, voyage), 1f, p));
        }

        void NewBeat(Beat now)
        {
            line = now == Beat.Busy ? Copy.BusyLine : now == Beat.Bad ? Copy.BadLine : Copy.SprintLine;
            lineUntil = Time.time + LineSeconds;
            if (now != Beat.Sprint) return;
            bellsLeft = BellRings;
            nextBell = Time.time;
        }

        static Vector3 Ear => Camera.main != null ? Camera.main.transform.position : Vector3.zero;

        void Ring()
        {
            if (bellsLeft <= 0 || Time.time < nextBell) return;
            bellsLeft--;
            nextBell = Time.time + BellGapSeconds;
            CodeSounds.PlayLongAt(CodeSounds.Bell, Ear + Vector3.forward * 1.5f, BellVolume);
        }

        void Thunder(bool atSea)
        {
            if (!atSea || Storm01 < Ramp.BigSeaFrom || Time.time < nextThunder) return;
            nextThunder = Time.time + Random.Range(ThunderEveryMin, ThunderEveryMax);
            if (GameSettings.CameraShake) flashAt = Time.time;
            CodeSounds.PlayLongAt(CodeSounds.Thunder, Ear + Vector3.up * 1.5f, ThunderVolume);
        }

        // One looped breath of wind, under everything, only at sea.
        void Blow()
        {
            bool ashore = Tavern.Instance != null && Tavern.Instance.Ashore;
            float want = Session.InSession && !ashore ? Mathf.Lerp(WindLow, WindHigh, Storm01) * Mathf.Lerp(1f, UnderWind, Under01) : 0f;
            if (wind == null)
            {
                if (want <= 0f) return;
                wind = gameObject.AddComponent<AudioSource>();
                wind.clip = CodeSounds.Wind;
                wind.loop = true;
                wind.spatialBlend = 0f;
                wind.volume = 0f;
                wind.Play();
            }
            wind.volume = Mathf.MoveTowards(wind.volume, want, Time.deltaTime * 0.6f);
            wind.pitch = Mathf.Lerp(0.85f, 1.25f, Storm01);
        }

        void Paint()
        {
            float since = Time.time - flashAt;
            float flash = since >= 0f && since < FlashSeconds ? Mathf.Sin(Mathf.PI * Mathf.Sqrt(since / FlashSeconds)) : 0f;
            if (Storm01 <= 0f && flash <= 0f && Under01 <= 0f && !touched) return;
            touched = Storm01 > 0f || flash > 0f || Under01 > 0f;   // one last pass at 0 puts everything back
            float s = Storm01, lift = 0.25f * flash;
            if (Ocean.SkyArt != null)
            {
                Ocean.SkyArt.SetColor(Base, Color.Lerp(Color.Lerp(zenith, StormZenith, s), Color.white, lift));
                Ocean.SkyArt.SetColor(Horizon, Color.Lerp(Color.Lerp(horizon, StormHorizon, s), Color.white, lift));
            }
            if (Ocean.SeaArt != null)
            {
                Ocean.SeaArt.SetColor(Base, Color.Lerp(deep, StormDeep, s));
                Ocean.SeaArt.SetColor(Lit, Color.Lerp(lit, StormLit, s));
                Ocean.SeaArt.SetColor(Haze, Color.Lerp(haze, StormHorizon, s));
            }
            Ocean.Sun.intensity = sun * (Mathf.Lerp(1f, StormSun, s) + 0.6f * flash);
            for (int i = 0; i < clouds.Count; i++)
            {
                if (clouds[i] == null) continue;
                Color c = cloudColours[i] * Mathf.Lerp(1f, StormCloud, s);
                c.a = cloudColours[i].a;
                block.SetColor(Base, c);
                clouds[i].SetPropertyBlock(block);
            }
            // The fill light is the room's while this window's player is ashore.
            if (SceneLook.Art && (Tavern.Instance == null || !Tavern.Instance.Ashore)) SceneLook.DimSea((Mathf.Lerp(1f, StormFill, s) + 0.5f * flash) * Mathf.Lerp(1f, UnderFill, Under01));
        }

        // A lighthouse off the bow, grown from the horizon to close by over the sprint.
        void ShowHarborLight(bool show, float near01)
        {
            if (!show && harborLight == null) return;
            if (harborLight == null) harborLight = BuildHarborLight();
            if (harborLight.gameObject.activeSelf != show) harborLight.gameObject.SetActive(show);
            if (!show) return;
            harborLight.localPosition = new Vector3(LightAsideM, 0f, Mathf.Lerp(LightFarM, LightNearM, near01));
            harborLight.GetChild(0).localScale = Vector3.one * (2.2f + 0.5f * Mathf.Sin(Time.time * 2.4f));
        }

        Transform BuildHarborLight()
        {
            var root = new GameObject("HarborLight").transform;
            root.SetParent(Ocean.Root, false);
            Material white = Resources.Load<Material>("Mats/Cloud"), red = Resources.Load<Material>("Mats/Bung"), rock = Resources.Load<Material>("Mats/Tool");
            var glow = new Material(Resources.Load<Material>("Mats/Progress")) { color = new Color(1f, 0.86f, 0.45f) };
            Nibbler.Part(PrimitiveType.Sphere, "Lamp", glow, root, new Vector3(0f, 19.5f, 0f), Vector3.one * 2.2f);
            for (int i = 0; i < 4; i++)
                Nibbler.Part(PrimitiveType.Cylinder, "Tower", i % 2 == 0 ? white : red, root, new Vector3(0f, 4f + 4f * i, 0f), new Vector3(4.6f - 0.6f * i, 2f, 4.6f - 0.6f * i));
            Nibbler.Part(PrimitiveType.Cylinder, "Cap", red, root, new Vector3(0f, 21.4f, 0f), new Vector3(3f, 0.4f, 3f));
            Nibbler.Part(PrimitiveType.Sphere, "Rock", rock, root, Vector3.zero, new Vector3(16f, 5f, 14f));
            return root;
        }

        void OnGUI()
        {
            string s = LineShown;
            if (s == "" || !Run.Active || !Session.InSession || Run.SettingsOpen || Run.Current != RunFlow.View.Sailing) return;
            Ui.Begin();
            Ui.Text(new Rect(0f, Ui.S(226f), Screen.width, Ui.S(48f)), s, Ui.HudBigCentre);
        }
    }
}
