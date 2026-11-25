using System.Collections;
using UnityEngine;

namespace Shipfaced.Game
{
    // Reads the rendered frame (not game state) at the screen positions of some world points:
    // the mean colour of a 5x5 pixel block around each. Used by scenarios that must see what was drawn.
    sealed class PixelProbe
    {
        readonly Camera cam;
        readonly Vector3[] points;
        public readonly Color[] Colours;
        public readonly bool[] OnScreen;

        public PixelProbe(Camera cam, params Vector3[] points)
        {
            this.cam = cam;
            this.points = points;
            Colours = new Color[points.Length];
            OnScreen = new bool[points.Length];
        }

        public IEnumerator Read()
        {
            yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D frame = ScreenCapture.CaptureScreenshotAsTexture();
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 s = cam.WorldToScreenPoint(points[i]);
                int x = Mathf.RoundToInt(s.x * frame.width / Screen.width);
                int y = Mathf.RoundToInt(s.y * frame.height / Screen.height);
                OnScreen[i] = s.z > 0f && x >= 2 && y >= 2 && x < frame.width - 2 && y < frame.height - 2;
                if (!OnScreen[i]) continue;
                Color sum = Color.clear;
                for (int dy = -2; dy <= 2; dy++)
                    for (int dx = -2; dx <= 2; dx++)
                        sum += frame.GetPixel(x + dx, y + dy);
                Colours[i] = sum / 25f;
            }
            Object.Destroy(frame);
        }

        // True when every point was on screen in the last Read.
        public bool AllOnScreen
        {
            get
            {
                foreach (bool on in OnScreen) if (!on) return false;
                return true;
            }
        }

        // Mean brightness (0 to 1) over all the points of the last Read.
        public float MeanBrightness
        {
            get
            {
                float sum = 0f;
                foreach (Color c in Colours) sum += (c.r + c.g + c.b) / 3f;
                return Colours.Length > 0 ? sum / Colours.Length : 0f;
            }
        }

        public static float Distance(Color a, Color b) =>
            Mathf.Sqrt((a.r - b.r) * (a.r - b.r) + (a.g - b.g) * (a.g - b.g) + (a.b - b.b) * (a.b - b.b));
    }
}
