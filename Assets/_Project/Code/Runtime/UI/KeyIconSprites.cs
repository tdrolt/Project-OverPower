using System.Collections.Generic;
using UnityEngine;

namespace Overpower.UI
{
    /// <summary>The keys the HUD shows as pictures, never as words.</summary>
    public enum KeyIconKind
    {
        /// <summary>A mouse with its left button filled.</summary>
        MouseLeft,
        /// <summary>A mouse with its right button filled.</summary>
        MouseRight,
        /// <summary>A key cap with an up arrow (Shift).</summary>
        Shift,
        /// <summary>A wide key cap with a space-bar bracket.</summary>
        Space,
        /// <summary>A key cap with an X (the OverPower key).</summary>
        X,
        /// <summary>A key cap with an R (the vent key).</summary>
        R,
    }

    /// <summary>
    /// The key pictures, drawn in code into small textures (no image files, so the browser build has them too) and cached per kind and colours.
    /// A key cap is a dark rounded square with a light outline and its symbol; a mouse is its outline with one button filled in the fill colour.
    /// Textures are 64 px tall; the width follows the shape (Aspect).
    /// </summary>
    public static class KeyIconSprites
    {
        public const int Height = 64;

        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        public static int WidthOf(KeyIconKind kind) => kind == KeyIconKind.Space ? 128 : kind == KeyIconKind.MouseLeft || kind == KeyIconKind.MouseRight ? 44 : 64;

        /// <summary>Width over height of the picture.</summary>
        public static float Aspect(KeyIconKind kind) => WidthOf(kind) / (float)Height;

        public static Sprite For(KeyIconKind kind, Color outline, Color fill)
        {
            string key = kind + ColorUtility.ToHtmlStringRGBA(outline) + ColorUtility.ToHtmlStringRGBA(fill);
            if (cache.TryGetValue(key, out Sprite sprite) && sprite != null)
                return sprite;
            sprite = Build(kind, outline, fill);
            cache[key] = sprite;
            return sprite;
        }

        public static Sprite For(KeyIconKind kind, UiTheme theme) => For(kind, theme.hudKeyIconColor, theme.hudKeyIconFillColor);

        private static Sprite Build(KeyIconKind kind, Color outline, Color fill)
        {
            int width = WidthOf(kind);
            var texture = new Texture2D(width, Height, TextureFormat.RGBA32, true)
            {
                name = "Key " + kind,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var pixels = new Color32[width * Height];
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = PixelAt(kind, x + 0.5f, y + 0.5f, outline, fill);
            texture.SetPixels32(pixels);
            texture.Apply(true, false); // mips for the shrunk HUD; the pixels stay readable for the tests
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, Height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sprite.name = "Key " + kind;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        /// <summary>The picture's colour at pixel centre (x, y), y up from the bottom.</summary>
        public static Color32 PixelAt(KeyIconKind kind, float x, float y, Color outline, Color fill)
        {
            Color c = kind == KeyIconKind.MouseLeft || kind == KeyIconKind.MouseRight ? MousePixel(kind == KeyIconKind.MouseLeft, x, y, outline, fill) : CapPixel(kind, x, y, outline);
            return c;
        }

        private static Color Over(Color under, Color over)
        {
            float a = over.a + under.a * (1f - over.a);
            if (a <= 0f) return new Color(over.r, over.g, over.b, 0f);
            Color rgb = (over * over.a + under * under.a * (1f - over.a)) / a;
            return new Color(rgb.r, rgb.g, rgb.b, a);
        }

        private static float Cover(float signedDistance) => Mathf.Clamp01(0.5f - signedDistance);

        private static float RoundBox(float x, float y, float cx, float cy, float halfW, float halfH, float radius)
        {
            float qx = Mathf.Abs(x - cx) - (halfW - radius);
            float qy = Mathf.Abs(y - cy) - (halfH - radius);
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }

        private static float SegmentDistance(float px, float py, float ax, float ay, float bx, float by)
        {
            float abx = bx - ax, aby = by - ay;
            float t = Mathf.Clamp01(((px - ax) * abx + (py - ay) * aby) / (abx * abx + aby * aby));
            float dx = px - (ax + t * abx), dy = py - (ay + t * aby);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        private static float PolylineDistance(float x, float y, float[] points, bool closed)
        {
            float best = float.MaxValue;
            int count = points.Length / 2;
            int segments = closed ? count : count - 1;
            for (int i = 0; i < segments; i++)
            {
                int j = (i + 1) % count;
                best = Mathf.Min(best, SegmentDistance(x, y, points[2 * i], points[2 * i + 1], points[2 * j], points[2 * j + 1]));
            }
            return best;
        }

        private static Color Stroke(Color under, float distance, float width, Color colour)
        {
            colour.a *= Cover(distance - width / 2f);
            return Over(under, colour);
        }

        private static readonly float[] ShiftArrow = { 32, 50, 48, 32, 38, 32, 38, 16, 26, 16, 26, 32, 16, 32 };
        private static readonly float[] SpaceBracket = { 34, 36, 34, 26, 94, 26, 94, 36 };
        private static readonly float[] LetterR = { 24, 17, 24, 47, 36, 47, 42, 42, 42, 37, 36, 32, 24, 32, 33, 32, 42, 17 };

        private static Color CapPixel(KeyIconKind kind, float x, float y, Color outline)
        {
            float width = WidthOf(kind);
            float cx = width / 2f, cy = Height / 2f;
            float box = RoundBox(x, y, cx, cy, width / 2f - 3f, Height / 2f - 3f, 11f);
            Color c = new Color(0.03f, 0.03f, 0.05f, 0.62f * Cover(box));
            c = Stroke(c, Mathf.Abs(box), 3.2f, outline);
            switch (kind)
            {
                case KeyIconKind.Shift: c = Stroke(c, PolylineDistance(x, y, ShiftArrow, true), 3f, outline); break;
                case KeyIconKind.Space: c = Stroke(c, PolylineDistance(x, y, SpaceBracket, false), 3.4f, outline); break;
                case KeyIconKind.X:
                    c = Stroke(c, Mathf.Min(SegmentDistance(x, y, 20, 20, 44, 44), SegmentDistance(x, y, 20, 44, 44, 20)), 4.4f, outline);
                    break;
                case KeyIconKind.R: c = Stroke(c, PolylineDistance(x, y, LetterR, false), 4.4f, outline); break;
            }
            return c;
        }

        private static Color MousePixel(bool leftFilled, float x, float y, Color outline, Color fill)
        {
            float cx = WidthOf(KeyIconKind.MouseLeft) / 2f, cy = Height / 2f;
            float body = RoundBox(x, y, cx, cy, cx - 3f, cy - 3f, 18f);
            Color c = new Color(0.03f, 0.03f, 0.05f, 0.62f * Cover(body));
            float buttonsBottom = Height * 0.5f;
            if (body < -1.5f && y > buttonsBottom)
            {
                bool leftSide = x < cx;
                if (leftSide == leftFilled)
                    c = Over(c, new Color(fill.r, fill.g, fill.b, fill.a * Cover(body + 3.2f)));
            }
            c = Stroke(c, Mathf.Abs(body), 3.2f, outline);
            float divider = Mathf.Min(y > buttonsBottom ? Mathf.Abs(x - cx) : float.MaxValue, Mathf.Abs(y - buttonsBottom));
            if (body < -2f)
                c = Stroke(c, divider, 2.4f, outline);
            return c;
        }
    }
}
