using NUnit.Framework;
using Overpower.Combat;
using Overpower.UI;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>The big vent prompt by the player: it follows the vent band's look exactly (so the two can never disagree), its frame
    /// closes onto the key as the window opens, and the HUD draws it through these rules.</summary>
    public class VentPromptRuleTests
    {
        [Test]
        public void ThePromptFollowsTheBand()
        {
            Assert.AreEqual(VentPromptState.Hidden, VentPromptRule.For(true, VentBandLook.Hidden, 0f, 1f).State, "not silenced: nothing");
            Assert.AreEqual(VentPromptState.GetReady, VentPromptRule.For(true, VentBandLook.Dim, 1.5f, 1f).State, "silenced, the window still to come");
            Assert.AreEqual(VentPromptState.Press, VentPromptRule.For(true, VentBandLook.Bright, 0f, 1f).State, "the window is open");
            Assert.AreEqual(VentPromptState.Vented, VentPromptRule.For(true, VentBandLook.Hit, 0f, 1f).State);
            Assert.AreEqual(VentPromptState.Missed, VentPromptRule.For(true, VentBandLook.Miss, 0f, 1f).State);
            foreach (VentBandLook look in System.Enum.GetValues(typeof(VentBandLook)))
                Assert.AreEqual(VentPromptState.Hidden, VentPromptRule.For(false, look, 0.5f, 1f).State, $"switched off in the theme: hidden while the band is {look}");
        }

        [Test]
        public void TheFrameClosesOntoTheKeyAsTheWindowOpens()
        {
            Assert.AreEqual(0f, VentPromptRule.For(true, VentBandLook.Dim, 2f, 1.2f).Approach01, 1e-5f, "more than the lead time away: the frame waits wide");
            Assert.AreEqual(0.5f, VentPromptRule.For(true, VentBandLook.Dim, 0.6f, 1.2f).Approach01, 1e-5f, "half the lead time left: halfway in");
            Assert.AreEqual(1f, VentPromptRule.For(true, VentBandLook.Dim, 0f, 1.2f).Approach01, 1e-5f, "the instant the window opens: on the key");
            Assert.AreEqual(1f, VentPromptRule.For(true, VentBandLook.Bright, 0f, 1.2f).Approach01, 1e-5f, "and it stays there while open");
            Assert.AreEqual(1f, VentPromptRule.For(true, VentBandLook.Dim, 0.4f, 0f).Approach01, 1e-5f, "no lead time set: no closing, never a division by zero");

            Assert.AreEqual(2.5f, VentPromptRule.FrameScale(0f, 2.5f), 1e-5f, "starts wide");
            Assert.AreEqual(1f, VentPromptRule.FrameScale(1f, 2.5f), 1e-5f, "ends exactly on the key");
            Assert.AreEqual(1.75f, VentPromptRule.FrameScale(0.5f, 2.5f), 1e-5f);
            Assert.AreEqual(1f, VentPromptRule.FrameScale(0.3f, 0.4f), 1e-5f, "a start scale under 1 never puts the frame inside the key");
        }

        [Test]
        public void TheLockoutCountsDownToItsWindow()
        {
            var heat = new OverheatState(100f, 0.5f, 25f, 80f, 2f, 0.3f);
            Assert.AreEqual(0f, heat.SecondsToVentWindow, "not silenced: nothing to wait for");
            heat.Add(100f);
            Assert.IsTrue(heat.IsSilenced);
            Assert.AreEqual(2f, heat.SecondsToVentWindow, 1e-4f, "the whole vent delay ahead");
            heat.Tick(1.5f);
            Assert.AreEqual(0.5f, heat.SecondsToVentWindow, 1e-4f);
            heat.Tick(0.6f);
            Assert.IsTrue(heat.IsVentWindowOpen);
            Assert.AreEqual(0f, heat.SecondsToVentWindow, "open: no wait left, never negative");
        }

        [Test]
        public void TheViewShowsEachStateInWordsAndColour()
        {
            UiTheme theme = ScriptableObject.CreateInstance<UiTheme>();
            var canvas = new GameObject("VentPromptRuleTests canvas", typeof(RectTransform), typeof(Canvas)) { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                theme.ventPromptKeyText = "R";
                theme.ventPromptReadyText = "GET READY";
                theme.ventPromptPressText = "PRESS R";
                theme.ventPromptHitText = "VENTED";
                theme.ventPromptMissText = "MISSED";
                theme.ventPromptFrameStartScale = 3f;
                VentPromptView view = VentPromptView.Build(canvas.transform, theme);
                Assert.IsFalse(view.Root.activeSelf, "hidden until a lockout");

                view.Apply(new VentPrompt(VentPromptState.GetReady, 0.5f), theme);
                Assert.IsTrue(view.Root.activeSelf);
                Assert.AreEqual("R", view.KeyText, "the key to press, always");
                Assert.AreEqual("GET READY", view.LabelText);
                Assert.AreEqual(2f, view.FrameScale, 1e-5f, "the frame halfway in from 3x");

                view.Apply(new VentPrompt(VentPromptState.Press, 1f), theme);
                Assert.AreEqual("PRESS R", view.LabelText);
                Assert.AreEqual(theme.ventBandOpenColor, view.Colour, "the same 'act now' colour as the band on the overheat bar");
                Assert.AreEqual(1f, view.FrameScale, 1e-5f);

                view.Apply(new VentPrompt(VentPromptState.Vented, 1f), theme);
                Assert.AreEqual("VENTED", view.LabelText);
                Assert.AreEqual(theme.ventBandHitColor, view.Colour);

                view.Apply(new VentPrompt(VentPromptState.Missed, 1f), theme);
                Assert.AreEqual("MISSED", view.LabelText);
                Assert.AreEqual(theme.ventPromptMissColor, view.Colour, "its own readable miss colour, not the band's dark grey");

                view.Apply(new VentPrompt(VentPromptState.Hidden, 0f), theme);
                Assert.IsFalse(view.Root.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(canvas);
                Object.DestroyImmediate(theme);
            }
        }

        [Test]
        public void TheHudDrawsThePromptThroughTheRules()
        {
            var missing = new System.Collections.Generic.List<string>();
            void Check(bool ok, string what) { if (!ok) missing.Add(what); }
            Check(IlWiring.Uses(typeof(PlayerHud), "UpdateVentBand", typeof(VentPromptRule).GetMethod(nameof(VentPromptRule.For))), "the HUD asks VentPromptRule.For");
            Check(IlWiring.Uses(typeof(PlayerHud), "UpdateVentBand", typeof(VentPromptView).GetMethod(nameof(VentPromptView.Apply))), "and hands the answer to the prompt");
            Check(IlWiring.Uses(typeof(PlayerHud), "UpdateVentBand", typeof(PlayerOverheat).GetProperty(nameof(PlayerOverheat.SecondsToVentWindow)).GetGetMethod()),
                "with the lockout's own countdown");
            Check(IlWiring.Uses(typeof(VentPromptView), "Apply", typeof(VentPromptRule).GetMethod(nameof(VentPromptRule.FrameScale))), "the frame's size comes from the rule");
            Check(IlWiring.Uses(typeof(PlayerOverheat), "get_SecondsToVentWindow", typeof(OverheatState).GetProperty(nameof(OverheatState.SecondsToVentWindow)).GetGetMethod()),
                "the countdown is the lockout's, never a copy");
            Assert.IsEmpty(missing, string.Join("; ", missing));
        }
    }
}
