using System;
using System.Text;

namespace Shipfaced.Sim
{
    // The code a host shares and a friend types: five letters and digits. Look-alikes are left out (0 O, 1 I L, 2 Z, 5 S,
    // 6 G, 8 B), and so are the vowels, so no code reads as a word. 4,084,101 codes; SteamLobby checks one is free first.
    public static class JoinCode
    {
        public const string Alphabet = "3479CDFGHJKMNPQRTVWXY";
        public const int Length = 5;

        public static string New(Random random)
        {
            var c = new char[Length];
            for (int i = 0; i < Length; i++) c[i] = Alphabet[random.Next(Alphabet.Length)];
            return new string(c);
        }

        // What was typed or pasted, as a code: any case, and spaces and dashes anywhere. False when it cannot be one.
        public static bool TryRead(string typed, out string code)
        {
            code = "";
            if (typed == null) return false;
            var sb = new StringBuilder(Length);
            foreach (char raw in typed)
            {
                if (char.IsWhiteSpace(raw) || raw == '-') continue;
                char ch = char.ToUpperInvariant(raw);
                if (Alphabet.IndexOf(ch) < 0 || sb.Length == Length) return false;
                sb.Append(ch);
            }
            if (sb.Length != Length) return false;
            code = sb.ToString();
            return true;
        }

        // Whether it could be a person's Steam ID instead (17 digits), the fallback when Steam gives no code.
        public static bool IsSteamId(string typed)
        {
            string t = typed == null ? "" : typed.Trim();
            if (t.Length != 17 || !t.StartsWith("7656119", StringComparison.Ordinal)) return false;
            foreach (char ch in t) if (ch < '0' || ch > '9') return false;
            return true;
        }
    }
}
