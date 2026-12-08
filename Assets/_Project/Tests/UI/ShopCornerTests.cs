using NUnit.Framework;
using Overpower.UI;

namespace Overpower.Tests
{
    /// <summary>The bottom-right shop block: its panel is as tall as what is on it in the current mode, and LoadoutScreen sizes it with that rule.</summary>
    public class ShopCornerTests
    {
        [Test]
        public void WithGoldThePanelHoldsTheButtonTheGapTheReadoutAndThePaddingTwice()
        {
            Assert.AreEqual(48f + 8f + 58f + 2f * 10f, ShopCornerRules.PanelHeight(true, 48f, 8f, 58f, 10f), 1e-4f);
        }

        [Test]
        public void WithoutGoldThePanelHoldsOnlyTheButtonAndThePaddingTwice()
        {
            Assert.AreEqual(48f + 2f * 10f, ShopCornerRules.PanelHeight(false, 48f, 8f, 58f, 10f), 1e-4f);
        }

        [Test]
        public void TheShopScreenSizesThePanelWithTheRule()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(LoadoutScreen), "RefreshShopCornerPanel", typeof(ShopCornerRules).GetMethod(nameof(ShopCornerRules.PanelHeight))));
        }

        [Test]
        public void TheCornersTopIsItsMarginLessThePaddingPlusThePanelTimesItsScale()
        {
            Assert.AreEqual((24f - 12f + 138f) * 1.12f, ShopCornerRules.Top(138f, 24f, 12f, 1.12f), 1e-3f);
            Assert.AreEqual((190f + 2f * 12f) * 1.12f, ShopCornerRules.Width(190f, 12f, 1.12f), 1e-3f);
            Assert.AreEqual((24f - 12f) * 1.12f, ShopCornerRules.RightInset(24f, 12f, 1.12f), 1e-3f);
        }

        [Test]
        public void TheKitButtonSitsAboveTheCornerAndTheWarmupBoxAboveTheKitButton()
        {
            float top = 168f, gap = 10f, chip = 44f;
            float chipBottom = ShopCornerRules.StackBottom(top, gap, 0f, false);
            Assert.AreEqual(top + gap, chipBottom, 1e-4f);
            float boxBottom = ShopCornerRules.StackBottom(top, gap, chip, true);
            Assert.AreEqual(chipBottom + chip + gap, boxBottom, 1e-4f, "no overlap with the kit button");
            Assert.AreEqual(chipBottom, ShopCornerRules.StackBottom(top, gap, chip, false), 1e-4f, "no kit button: the box takes its place");
        }

        [Test]
        public void TheKitScreenLeavesTheRightColumnFree()
        {
            // 1920 wide, a 240 column 13 in from the edge with a 10 gap: the panel may be 2 x (960 - 263) wide, centred.
            Assert.AreEqual(1920f - 2f * (13f + 240f + 10f), ShopCornerRules.WidthBesideColumn(1920f, 13f, 240f, 10f), 1e-3f);
            Assert.AreEqual(0f, ShopCornerRules.WidthBesideColumn(400f, 13f, 240f, 10f), 1e-3f, "never negative");
        }

        [Test]
        public void TheKitButtonTheWarmupBoxAndTheKitScreenAskTheCornerRule()
        {
            var top = typeof(ShopCornerRules).GetMethod(nameof(ShopCornerRules.Top));
            var stack = typeof(ShopCornerRules).GetMethod(nameof(ShopCornerRules.StackBottom));
            var beside = typeof(ShopCornerRules).GetMethod(nameof(ShopCornerRules.WidthBesideColumn));
            Assert.IsTrue(IlWiring.Uses(typeof(KitScreen), "PlaceChip", stack));
            Assert.IsTrue(IlWiring.Uses(typeof(WarmupBar), "Place", stack));
            Assert.IsTrue(IlWiring.Uses(typeof(KitScreen), "FitToCanvas", beside));
            Assert.IsTrue(IlWiring.Uses(typeof(UiTheme), nameof(UiTheme.ShopCornerTop), top));
        }

        [Test]
        public void TheShopScreenRefreshesThePanelEveryFrameItRuns()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(LoadoutScreen), "Update", typeof(LoadoutScreen).GetMethod("RefreshShopCornerPanel", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)));
        }
    }
}
