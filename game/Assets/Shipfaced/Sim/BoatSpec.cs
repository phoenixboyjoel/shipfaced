using System;
using UnityEngine;

namespace Shipfaced.Sim
{
    // What one kind of boat is, in ship space: static at the world origin, +z is the bow, +x is starboard, the floor's top
    // at y = 0. The hull is a box with one open deck. Everything that used to be fixed for the dinghy alone is read from
    // the boat in use (Boat.Current) through the Dinghy class, which keeps its old names so nothing else had to change.
    public sealed class BoatSpec
    {
        public string Name;
        public int MinCrew, MaxCrew;                               // the crew sizes it is meant for (nothing enforces them yet)
        public float HalfBeam, HalfLength, Gunwale;                // the box: half its width and length, the rim's height
        public float WallThickness;                                // the inner face of a side is this far in from HalfBeam / HalfLength
        public Vector3[] HoleSites;
        public Vector3 LadderOutside, LadderTop, Spawn;
        public SeaResponse SeaResponse;                            // how much it rides the swell
        public float PropSlosh;                                    // free props' slosh exaggeration, the same on every machine
        public float CruiseSpeed;                                  // m/s, how fast it leaves swimmers and floaters behind
        public float SwimmerDriftFactor, SwimmerRescueDistance;
        public float CapacityLitres = 400f;                        // the water the hull holds when full
        public int FeePercent = 100;                               // of RunFlow.DeliveryFee, for delivering this boat

        // Bilge surface height above the floor at the hull centre when full: just below the gunwale.
        public float BilgeFullHeight => Gunwale - 0.05f;

        // The M1 dinghy: a small open boat for one or two.
        public static readonly BoatSpec DinghySpec = new BoatSpec
        {
            Name = "Dinghy", MinCrew = 1, MaxCrew = 2,
            HalfBeam = 1.5f, HalfLength = 3f, Gunwale = 0.8f, WallThickness = 0.1f,
            HoleSites = new[] { new Vector3(-0.7f, 0, 1.2f), new Vector3(0.7f, 0, -1.2f), new Vector3(-1.5f, 0.1f, -0.5f), new Vector3(1.5f, 0.1f, 0.8f) },
            LadderOutside = new Vector3(-1.9f, 0, -2.4f), LadderTop = new Vector3(-0.9f, 0.1f, -2.4f), Spawn = new Vector3(0, 0.1f, -2f),
            SeaResponse = new SeaResponse { Roll = 0.6f, Pitch = 0.4f, Heave = 0.3f },
            PropSlosh = 2f, CruiseSpeed = 2.5f, SwimmerDriftFactor = 0.6f, SwimmerRescueDistance = 40f,
        };
    }

    // Every kind of boat, by its number (RunFlow.Ship; sent between windows).
    public static class Boats
    {
        // A sloop for three or four: half as long again and half as wide again as the dinghy, a little higher in the side
        // and steadier in a swell. Six hole sites (the first four lie as the dinghy's do, which the arm's places rely on;
        // two more in the floor), a hull that holds 700 litres, 160% of the fee, and more tools aboard (DinghyBuilder).
        public static readonly BoatSpec Sloop = new BoatSpec
        {
            Name = "Sloop", MinCrew = 3, MaxCrew = 4,
            HalfBeam = 2.2f, HalfLength = 4.5f, Gunwale = 0.9f, WallThickness = 0.1f,
            HoleSites = new[] { new Vector3(-1.05f, 0, 1.8f), new Vector3(1.05f, 0, -1.8f), new Vector3(-2.2f, 0.1f, -0.75f), new Vector3(2.2f, 0.1f, 1.2f),
                new Vector3(0.9f, 0, 0.6f), new Vector3(-1.0f, 0, -2.2f) },
            CapacityLitres = 700f, FeePercent = 160,
            LadderOutside = new Vector3(-2.6f, 0, -3.6f), LadderTop = new Vector3(-1.6f, 0.1f, -3.6f), Spawn = new Vector3(0, 0.1f, -3f),
            SeaResponse = new SeaResponse { Roll = 0.45f, Pitch = 0.3f, Heave = 0.25f },
            PropSlosh = 2f, CruiseSpeed = 2.5f, SwimmerDriftFactor = 0.6f, SwimmerRescueDistance = 40f,
        };
        public static readonly BoatSpec[] All = { BoatSpec.DinghySpec, Sloop };
        public static BoatSpec At(int index) => All[index < 0 ? 0 : index >= All.Length ? All.Length - 1 : index];
        public static int IndexOf(BoatSpec spec) { for (int i = 0; i < All.Length; i++) if (All[i] == spec) return i; return 0; }
    }

    // The boat in use. One at a time: the ship never moves and there is one hull in the world.
    public static class Boat
    {
        public static BoatSpec Current { get; private set; } = BoatSpec.DinghySpec;
        public static event Action Changed;

        // Changed tells the scene to rebuild the hull, the sea's cut-out and where the loose things lie (Boot, OceanRig).
        public static void Set(BoatSpec spec)
        {
            if (spec == null || spec == Current) return;
            Current = spec;
            Changed?.Invoke();
        }
    }
}
