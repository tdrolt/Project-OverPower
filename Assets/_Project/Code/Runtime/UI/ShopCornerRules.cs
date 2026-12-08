namespace Overpower.UI
{
    /// <summary>The block in the bottom-right corner: the shop button, and above it the gold readout where the mode has gold, on one panel.</summary>
    public static class ShopCornerRules
    {
        /// <summary>The panel's height: the button, the gold readout and its gap when the mode shows gold, and the padding above and below.</summary>
        public static float PanelHeight(bool showsGold, float buttonHeight, float goldGap, float goldHeight, float padding) =>
            2f * padding + buttonHeight + (showsGold ? goldGap + goldHeight : 0f);


        /// <summary>How high the corner reaches above the screen's bottom, in canvas units: the panel sits (margin - padding) up and is scaled
        /// with its corner group.</summary>
        public static float Top(float panelHeight, float margin, float padding, float scale) => (margin - padding + panelHeight) * scale;

        /// <summary>The panel's width on screen, in canvas units: the button and the padding either side, scaled.</summary>
        public static float Width(float buttonWidth, float padding, float scale) => (buttonWidth + 2f * padding) * scale;

        /// <summary>The gap between the panel's right side and the screen's, in canvas units.</summary>
        public static float RightInset(float margin, float padding, float scale) => (margin - padding) * scale;

        /// <summary>The column above the corner, bottom up: the kit button a gap above the corner, the warm-up box a gap above the kit button
        /// (or in its place when there is none). Returns the bottom of the box asked about; belowHeight is the kit button's height.</summary>
        public static float StackBottom(float cornerTop, float gap, float belowHeight, bool belowShown) =>
            cornerTop + gap + (belowShown ? belowHeight + gap : 0f);

        /// <summary>The widest a centred panel may be and still leave the right-hand column (and its mirror on the left) free.</summary>
        public static float WidthBesideColumn(float canvasWidth, float rightInset, float columnWidth, float gap) =>
            System.Math.Max(0f, canvasWidth - 2f * (rightInset + columnWidth + gap));
    }
}
