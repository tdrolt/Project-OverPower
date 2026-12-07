using NUnit.Framework;
using Overpower.UI;

namespace Overpower.Tests
{
    /// <summary>The kit cards' height sums: lines stack at their real text height, cards grow with their content, the grid follows the tallest.</summary>
    public class KitCardLayoutTests
    {
        [Test]
        public void TheTextWrapsBesideTheKeyColumnInsideThePadding() =>
            Assert.AreEqual(400f - 18f - 18f - 68f - 7.2f, KitCardLayout.TextWidth(400f, 18f, 18f, 68f, 7.2f), 0.001f);

        [Test]
        public void TheTextWidthIsNeverZeroOrNegative() =>
            Assert.Greater(KitCardLayout.TextWidth(50f, 18f, 18f, 68f, 7f), 0f);

        [Test]
        public void ALineIsAsTallAsTheTallerOfItsKeyAndItsText()
        {
            Assert.AreEqual(60f, KitCardLayout.RowHeight(20f, 60f));
            Assert.AreEqual(20f, KitCardLayout.RowHeight(20f, 12f));
        }

        [Test]
        public void ACardIsPaddingPlusItsChildrenPlusTheGapsBetweenThem() =>
            Assert.AreEqual(10f + 5f + (30f + 40f + 0f + 20f) + 3 * 4f, KitCardLayout.CardHeight(10f, 5f, 4f, new[] { 30f, 40f, 0f, 20f }), 0.001f);

        [Test]
        public void ACardWithNoChildrenIsJustItsPadding() =>
            Assert.AreEqual(15f, KitCardLayout.CardHeight(10f, 5f, 4f, new float[0]), 0.001f);

        [Test]
        public void TheGridFollowsTheTallestCard() =>
            Assert.AreEqual(380f, KitCardLayout.CellHeight(new[] { 290f, 380f, 310f }, 300f));

        [Test]
        public void TheGridNeverShrinksBelowTheThemesCardHeight() =>
            Assert.AreEqual(300f, KitCardLayout.CellHeight(new[] { 250f, 280f }, 300f));
    }
}
