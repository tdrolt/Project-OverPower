using System.Collections.Generic;

namespace Overpower.UI
{
    /// <summary>
    /// The sums behind a kit card's height: every ability line stacks under the previous one at the height its text really takes, the card is
    /// as tall as its content, and the grid's cells are as tall as the tallest card (so a long kit never runs into its own next line).
    /// </summary>
    public static class KitCardLayout
    {
        /// <summary>Width a line's text wraps at: the card minus its padding, the key column and the gap after the key.</summary>
        public static float TextWidth(float cardWidth, float padLeft, float padRight, float keyWidth, float gap) =>
            System.Math.Max(1f, cardWidth - padLeft - padRight - keyWidth - gap);

        /// <summary>A line is as tall as the taller of its key and its text.</summary>
        public static float RowHeight(float keyHeight, float textHeight) => System.Math.Max(keyHeight, textHeight);

        /// <summary>Top and bottom padding plus every child's height plus the gap between each two neighbours.</summary>
        public static float CardHeight(float padTop, float padBottom, float spacing, IReadOnlyList<float> childHeights)
        {
            float total = padTop + padBottom;
            for (int i = 0; i < childHeights.Count; i++)
                total += childHeights[i] + (i > 0 ? spacing : 0f);
            return total;
        }

        /// <summary>One cell height for the whole grid: the tallest card, never below the theme's card height.</summary>
        public static float CellHeight(IReadOnlyList<float> cardHeights, float minHeight)
        {
            float tallest = minHeight;
            for (int i = 0; i < cardHeights.Count; i++)
                if (cardHeights[i] > tallest) tallest = cardHeights[i];
            return tallest;
        }
    }
}
