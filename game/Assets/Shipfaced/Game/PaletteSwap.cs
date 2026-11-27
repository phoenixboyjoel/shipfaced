using System.Collections.Generic;
using UnityEngine;

namespace Shipfaced.Game
{
    // Recolouring a model by moving its UVs from one palette swatch to another (tools/blender/sf_kit/palette.py). The
    // palette is an 8 x 8 grid of swatches in one texture, row 0 at the top; a face is painted by putting all its UVs on
    // the centre of one swatch, so a recoloured mesh is a copy with every UV that sits on the old swatch's centre moved to
    // the new one's, and every other UV left where it was. The hats' player-coloured parts are painted crew_0 (Crew0) and
    // drawn as crew_<colour>; the sailor itself is painted and takes its crew's texture instead (Sailors.CrewMaterial). The
    // source mesh must be readable: glTFast's editor import leaves its meshes readable in the player. A mesh that is not is
    // drawn as it is, with a warning.
    public static class PaletteSwap
    {
        public const int Crew0 = 34;   // palette.INDEX["crew_0"]; `eightCrewSwatchesDiffer` fails if they drift apart
        internal const int Grid = 8;
        const float OnCentre = 0.25f / Grid;   // a UV this close to a swatch's centre is on that swatch

        static readonly Dictionary<(Mesh, int), Mesh> cache = new Dictionary<(Mesh, int), Mesh>();
        static readonly List<Vector2> uvs = new List<Vector2>();
        static readonly HashSet<Mesh> warned = new HashSet<Mesh>();

        // The centre of a swatch in UV space (v up).
        internal static Vector2 Centre(int index) => new Vector2((index % Grid + 0.5f) / Grid, 1f - (index / Grid + 0.5f) / Grid);

        // The swatch a UV sits on the centre of, or -1.
        internal static int SwatchAt(Vector2 uv)
        {
            int col = Mathf.FloorToInt(uv.x * Grid), row = Mathf.FloorToInt((1f - uv.y) * Grid);
            if (col < 0 || col >= Grid || row < 0 || row >= Grid) return -1;
            int index = row * Grid + col;
            return (uv - Centre(index)).sqrMagnitude <= OnCentre * OnCentre ? index : -1;
        }

        // The colour of a swatch, read from the palette texture (which BuildTools makes readable). Magenta if there is none.
        public static Color Swatch(int index)
        {
            var tex = ArtLibrary.Palette != null ? ArtLibrary.Palette.mainTexture as Texture2D : null;
            if (tex == null || !tex.isReadable || index < 0 || index >= Grid * Grid) return Color.magenta;
            int cell = tex.width / Grid;
            int x = (index % Grid) * cell + cell / 2;
            int y = tex.height - 1 - ((index / Grid) * cell + cell / 2);
            return tex.GetPixel(x, y);
        }

        // A copy of source with the UVs on fromSwatch moved to toSwatch, made once per (source, toSwatch); source itself
        // when they are the same swatch, or when source cannot be read.
        public static Mesh Recoloured(Mesh source, int fromSwatch, int toSwatch)
        {
            if (source == null || fromSwatch == toSwatch) return source;
            if (cache.TryGetValue((source, toSwatch), out Mesh done) && done != null) return done;
            if (!source.isReadable)
            {
                if (warned.Add(source)) Debug.LogWarning("PaletteSwap: mesh " + source.name + " is not readable; drawn uncoloured");
                return source;
            }
            Mesh copy = Object.Instantiate(source);
            copy.name = source.name + "_swatch" + toSwatch;
            copy.GetUVs(0, uvs);
            Vector2 to = Centre(toSwatch);
            for (int i = 0; i < uvs.Count; i++)
                if (SwatchAt(uvs[i]) == fromSwatch) uvs[i] = to;
            copy.SetUVs(0, uvs);
            cache[(source, toSwatch)] = copy;
            return copy;
        }
    }
}
