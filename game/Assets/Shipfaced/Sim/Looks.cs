using System;
using System.Collections.Generic;

namespace Shipfaced.Sim
{
    public struct Look : IEquatable<Look>
    {
        public byte Colour, Hat;

        public bool Equals(Look other) => Colour == other.Colour && Hat == other.Hat;
        public override bool Equals(object obj) => obj is Look other && Equals(other);
        public override int GetHashCode() => (Hat << 8) | Colour;
        public static bool operator ==(Look a, Look b) => a.Equals(b);
        public static bool operator !=(Look a, Look b) => !a.Equals(b);
    }

    public static class Looks
    {
        public const int Colours = 8, Hats = 6;   // hat 0 is no hat

        public static byte FirstFreeColour(ICollection<byte> taken)
        {
            for (byte c = 0; c < Colours; c++)
                if (!taken.Contains(c)) return c;
            return 0;
        }

        public static Look Settle(Look wanted, ICollection<byte> takenByOthers)
        {
            if (wanted.Hat >= Hats) wanted.Hat = 0;
            if (wanted.Colour >= Colours || takenByOthers.Contains(wanted.Colour))
                wanted.Colour = FirstFreeColour(takenByOthers);
            return wanted;
        }
    }
}
