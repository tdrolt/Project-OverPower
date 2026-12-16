using UnityEngine;

namespace Overpower.Match
{
    /// <summary>Where a bounty label or pop is drawn on its canvas: kept fully on screen, and off the corner minimap and the player's HUD panel. Canvas units, origin at the canvas centre.</summary>
    public static class BountyLabelPlacement
    {
        public const float HeightPerFontSize = 0.6f;

        public static float LabelHeight(float fontSize) => fontSize * HeightPerFontSize;

        /// <summary>The corner minimap's rectangle in canvas coordinates, from its rectangle measured from the canvas's top right corner.</summary>
        public static Rect CornerRectInCanvas(Rect canvas, Rect fromCorner, bool left = false, bool bottom = false) =>
            new Rect((left ? canvas.xMin : canvas.xMax) + fromCorner.x, (bottom ? canvas.yMin : canvas.yMax) + fromCorner.y, fromCorner.width, fromCorner.height);

        /// <summary>The label's centre after keeping it inside the canvas by <paramref name="margin"/>; a label over the minimap rectangle is first pushed
        /// to just below it, one over the HUD panel just above it (then kept inside again). A label wider or taller than the room left is centred on that axis.</summary>
        public static Vector2 Place(Vector2 desired, Vector2 size, Rect canvas, float margin, bool hasAvoid, Rect avoid, bool hasPanel, Rect panel)
        {
            Vector2 centre = Clamp(desired, size, canvas, margin);
            if (hasAvoid && new Rect(centre - size / 2f, size).Overlaps(avoid))
            {
                // A map in the lower half of the screen (the bottom-right column) is cleared upward, one in the upper half downward.
                centre.y = avoid.center.y < canvas.center.y ? avoid.yMax + size.y / 2f : avoid.yMin - size.y / 2f;
                centre = Clamp(centre, size, canvas, margin);
            }
            if (hasPanel && new Rect(centre - size / 2f, size).Overlaps(panel))
            {
                centre.y = panel.yMax + size.y / 2f;
                centre = Clamp(centre, size, canvas, margin);
            }
            return centre;
        }

        /// <summary>Whether a tower's label (and its pop) is drawn at all: only while the point it hangs from is on this player's screen, in front
        /// of the camera. An off-screen tower gets no label pinned to the screen's edge.</summary>
        public static bool OnScreen(Vector3 screenPoint, Rect pixels) => screenPoint.z >= 0f && pixels.Contains(screenPoint);

        /// <summary>Whether the text and its cached size must be set again: the label is new, its amount changed, or the theme's font size changed.</summary>
        public static bool NeedsRedo(bool hasShown, int shownAmount, float shownFontSize, int amount, float fontSize) =>
            !hasShown || shownAmount != amount || !Mathf.Approximately(shownFontSize, fontSize);

        private static Vector2 Clamp(Vector2 centre, Vector2 size, Rect canvas, float margin)
        {
            return new Vector2(Clamp1(centre.x, size.x / 2f, canvas.xMin + margin, canvas.xMax - margin),
                               Clamp1(centre.y, size.y / 2f, canvas.yMin + margin, canvas.yMax - margin));
        }

        private static float Clamp1(float value, float half, float low, float high)
        {
            float min = low + half, max = high - half;
            return min > max ? (low + high) / 2f : Mathf.Clamp(value, min, max);
        }
    }
}
