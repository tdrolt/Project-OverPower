using NUnit.Framework;
using Overpower.UI;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>The key pictures: drawn in code, one per key, mouse buttons told apart by which one is filled.</summary>
    public class KeyIconSpritesTests
    {
        private static readonly Color Outline = Color.white;
        private static readonly Color Fill = new Color(1f, 0.85f, 0.25f, 1f);

        private static Color32 At(KeyIconKind kind, float x, float y) => KeyIconSprites.PixelAt(kind, x, y, Outline, Fill);

        [TestCase(KeyIconKind.MouseLeft)]
        [TestCase(KeyIconKind.MouseRight)]
        [TestCase(KeyIconKind.Shift)]
        [TestCase(KeyIconKind.Space)]
        [TestCase(KeyIconKind.X)]
        [TestCase(KeyIconKind.R)]
        public void EveryKeyHasAPictureOfItsOwnSize(KeyIconKind kind)
        {
            Sprite sprite = KeyIconSprites.For(kind, Outline, Fill);
            Assert.IsNotNull(sprite);
            Assert.AreEqual(KeyIconSprites.WidthOf(kind), sprite.rect.width, 1e-3f);
            Assert.AreEqual(KeyIconSprites.Height, sprite.rect.height, 1e-3f);
            Assert.AreSame(sprite, KeyIconSprites.For(kind, Outline, Fill), "drawn once");
        }

        [Test]
        public void TheSpaceBarIsWiderThanTheOtherKeys()
        {
            Assert.Greater(KeyIconSprites.Aspect(KeyIconKind.Space), KeyIconSprites.Aspect(KeyIconKind.X));
            Assert.Less(KeyIconSprites.Aspect(KeyIconKind.MouseLeft), 1f, "a mouse is taller than wide");
        }

        [Test]
        public void TheLeftMouseHasItsLeftButtonFilledAndTheRightOneNot()
        {
            float w = KeyIconSprites.WidthOf(KeyIconKind.MouseLeft);
            float y = KeyIconSprites.Height * 0.76f;
            Color32 left = At(KeyIconKind.MouseLeft, w * 0.28f, y);
            Color32 right = At(KeyIconKind.MouseLeft, w * 0.72f, y);
            Assert.Greater(left.a, 200);
            Assert.Greater(left.b, 0, "the fill colour");
            Assert.Less(left.b, 100, "amber, not white");
            Assert.Less(right.a, 200, "the right button is only the dark body, not filled");
        }

        [Test]
        public void TheRightMouseHasItsRightButtonFilled()
        {
            float w = KeyIconSprites.WidthOf(KeyIconKind.MouseRight);
            float y = KeyIconSprites.Height * 0.76f;
            Assert.Greater(At(KeyIconKind.MouseRight, w * 0.72f, y).a, 200);
            Assert.Less(At(KeyIconKind.MouseRight, w * 0.28f, y).a, 200);
        }

        [Test]
        public void TheCornersAreEmptyAndTheXKeyDrawsItsLetter()
        {
            Assert.AreEqual(0, At(KeyIconKind.X, 0.5f, 0.5f).a, "outside the cap");
            Assert.Greater(At(KeyIconKind.X, 32f, 32f).a, 200, "the crossing of the X");
            Assert.Less(At(KeyIconKind.X, 32f, 52f).a, 200, "the top of the cap's face, between the strokes");
        }

        [Test]
        public void TheShiftKeyDrawsAnUpArrow()
        {
            Assert.Greater(At(KeyIconKind.Shift, 32f, 50f).a, 200, "the arrow's tip");
            Assert.Greater(At(KeyIconKind.Shift, 38f, 24f).a, 200, "the stem's edge");
        }

        [Test]
        public void TheVentPromptAndTheSlotsShowThePictures()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(VentPromptView), "Build", typeof(KeyIconSprites).GetMethod(nameof(KeyIconSprites.For), new[] { typeof(KeyIconKind), typeof(Color), typeof(Color) })));
            Assert.IsTrue(IlWiring.Uses(typeof(HudSlotWidget), nameof(HudSlotWidget.SetKeyIcon), typeof(KeyIconSprites).GetMethod(nameof(KeyIconSprites.For), new[] { typeof(KeyIconKind), typeof(UiTheme) })));
        }
    }
}
