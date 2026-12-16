using System.Collections.Generic;
using NUnit.Framework;
using Overpower.UI;
using UnityEditor;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>The in-match HUD to the wireframe: the bars and slots bottom left, the ultimate bottom centre, the minimap column bottom right, the chat above the bars.
    /// The numbers come from the shipped UiTheme asset; nothing may overlap and everything but the minimap stays within the share the theme allows.</summary>
    public class HudLayoutTests
    {
        private const string ThemePath = "Assets/_Project/Design/Settings/UiTheme.asset";

        private static UiTheme Theme()
        {
            var theme = AssetDatabase.LoadAssetAtPath<UiTheme>(ThemePath);
            Assert.IsNotNull(theme);
            return theme;
        }

        private static readonly (int w, int h)[] Screens = { (1920, 1080), (1280, 720), (1366, 768), (1280, 800), (1600, 1200), (2560, 1080) };

        private static IEnumerable<TestCaseData> ScreenCases()
        {
            foreach ((int w, int h) in Screens)
                foreach (bool prematch in new[] { false, true })
                    yield return new TestCaseData(w, h, prematch).SetName($"{w}x{h}_{(prematch ? "before the match" : "live")}");
        }

        [Test]
        public void TheShippedThemeHasTheMinimapInTheTopLeftCorner()
        {
            UiTheme theme = Theme();
            Assert.IsFalse(theme.minimapAtBottom, "Tudor 16 Dec: back up");
            Assert.IsTrue(theme.minimapOnLeft);
        }

        [Test]
        public void TheSlotRowIsTheWeaponTwoSlotsTheSmallerXAndTheirGaps()
        {
            HudMetrics m = Theme().HudNumbers();
            Assert.AreEqual(m.weaponSlotSize + 2f * m.slotSize + HudLayout.KeySlotSize(m) + 3f * m.slotGap, HudLayout.SlotRowWidth(m), 1e-3f);
            Assert.Greater(m.weaponSlotSize, m.slotSize, "LMB is a little bigger than the others");
            float threeSlots = m.weaponSlotSize + 2f * m.slotSize + 2f * m.slotGap;
            Assert.AreEqual(0.8f, threeSlots / HudLayout.SlotRowWidth(m), 0.03f, "LMB, RMB and Shift reach about 80% of the bars (Tudor 16 Dec)");
        }

        [Test]
        public void TheBlockStacksShieldHealthHeatAndTheSlotRowInTheBottomLeftCorner()
        {
            HudMetrics m = Theme().HudNumbers();
            Rect block = HudLayout.LeftBlock(m);
            Assert.AreEqual(m.margin, block.x, 1e-3f);
            Assert.AreEqual(m.margin, block.y, 1e-3f);
            float expected = m.shieldBarHeight + m.healthBarHeight + m.heatBarHeight + 3f * m.barGap + HudLayout.SlotRowHeight(m);
            Assert.AreEqual(expected, block.height, 1e-3f);
        }

        [Test]
        public void TheUltimateCircleIsCentredAtTheBottomAndRound()
        {
            HudMetrics m = Theme().HudNumbers();
            var canvas = new Vector2(1920f, 1080f);
            Rect circle = HudLayout.Ultimate(m, canvas);
            Assert.AreEqual(960f, circle.center.x, 1e-3f);
            Assert.AreEqual(circle.width, circle.height, 1e-3f);
            Assert.AreEqual(m.margin + m.ultimateLift, circle.y, 1e-3f);
        }

        [Test]
        public void TheMinimapKeepsItsSizeAndStandsInTheBottomRightColumn()
        {
            UiTheme theme = Theme();
            HudMetrics m = theme.HudNumbers();
            var canvas = new Vector2(1920f, 1080f);
            Rect map = HudLayout.Minimap(m, canvas);
            Assert.AreEqual(theme.minimapCornerSize, map.width, 1e-3f, "the map is as big as before");
            Assert.AreEqual(canvas.x - theme.minimapCornerMargin - theme.minimapFrameWidth, map.xMax, 1e-3f);
            Assert.Greater(map.y, HudLayout.ShopCorner(m, canvas).yMax, "the shop corner and the cards are under it");
            Assert.AreEqual(map.y, theme.MinimapBottomInset(), 1e-3f);
        }

        [Test]
        public void TheCardsStandBetweenTheMinimapAndTheShopCornerWithoutTouchingEither()
        {
            HudMetrics m = Theme().HudNumbers();
            var canvas = new Vector2(1920f, 1080f);
            Rect map = HudLayout.Minimap(m, canvas);
            Rect shop = HudLayout.ShopCorner(m, canvas);
            for (int i = 0; i < m.mateMaxCards; i++)
            {
                Rect card = HudLayout.MateCard(m, canvas, i);
                Assert.Less(card.yMax, map.yMin, "card " + i + " under the map");
                Assert.Greater(card.yMin, shop.yMax, "card " + i + " over the shop corner");
            }
        }

        [TestCaseSource(nameof(ScreenCases))]
        public void NothingOverlapsAndEverythingIsOnScreen(int width, int height, bool prematch)
        {
            UiTheme theme = Theme();
            HudMetrics m = theme.HudNumbers();
            Vector2 canvas = HudLayout.CanvasSize(theme.referenceResolution, theme.matchWidthOrHeight, width, height);
            List<Rect> rects = HudLayout.CoveredRects(m, canvas, m.scoreBlockSize, prematch);
            rects.Add(HudLayout.Minimap(m, canvas));
            Assert.IsFalse(HudLayout.TryFindOverlap(rects, out int a, out int b), $"rects {a} and {b} overlap at {width}x{height}: {(a >= 0 ? rects[a].ToString() : "")} / {(b >= 0 ? rects[b].ToString() : "")}");
            var screen = new Rect(0f, 0f, canvas.x, canvas.y);
            for (int i = 0; i < rects.Count; i++)
                Assert.IsTrue(screen.Contains(rects[i].min) && screen.Contains(rects[i].max - new Vector2(0.01f, 0.01f)), $"rect {i} {rects[i]} is on screen at {width}x{height}");
        }

        [TestCaseSource(nameof(ScreenCases))]
        public void EverythingButTheMinimapCoversAtMostTheThemesShareOfTheScreen(int width, int height, bool prematch)
        {
            UiTheme theme = Theme();
            HudMetrics m = theme.HudNumbers();
            Vector2 canvas = HudLayout.CanvasSize(theme.referenceResolution, theme.matchWidthOrHeight, width, height);
            float share = HudLayout.Coverage(HudLayout.CoveredRects(m, canvas, m.scoreBlockSize, prematch), canvas);
            Assert.LessOrEqual(share, theme.hudMaxScreenShare, $"covers {share:P1} at {width}x{height}");
            Assert.LessOrEqual(theme.hudMaxScreenShare, 0.35f, "Tudor's ceiling");
        }

        [Test]
        public void AOneToOneScaleHoldsAtBothReferenceSizes()
        {
            UiTheme theme = Theme();
            Vector2 a = HudLayout.CanvasSize(theme.referenceResolution, theme.matchWidthOrHeight, 1920f, 1080f);
            Vector2 b = HudLayout.CanvasSize(theme.referenceResolution, theme.matchWidthOrHeight, 1280f, 720f);
            Assert.AreEqual(a.x, b.x, 1e-2f, "1280x720 lays out exactly like 1920x1080");
            Assert.AreEqual(a.y, b.y, 1e-2f);
        }

        [Test]
        public void TheStackOverTheMapStandsAboveItAndItsLines()
        {
            HudMetrics m = Theme().HudNumbers();
            var canvas = new Vector2(1920f, 1080f);
            Rect map = HudLayout.Minimap(m, canvas);
            Assert.Greater(HudLayout.KitChip(m, canvas).yMin, map.yMax);
            Assert.Greater(HudLayout.WarmupBox(m, canvas).yMin, HudLayout.KitChip(m, canvas).yMax);
            Assert.Greater(HudLayout.ScoreBlock(m, canvas, m.scoreBlockSize).yMin, map.yMax);
        }

        // ---- who gets a teammate card

        private static List<int> Pick(int own, int[] teams, bool[] self, int max)
        {
            var into = new List<int>();
            TeammateCardRules.Pick(own, teams, self, max, into);
            return into;
        }

        [Test]
        public void ATeamOfThreeGivesTwoCardsAndNeverOneForYou()
        {
            List<int> picked = Pick(0, new[] { 0, 1, 0, 2, 0 }, new[] { true, false, false, false, false }, 2);
            CollectionAssert.AreEqual(new[] { 2, 4 }, picked);
        }

        [Test]
        public void ADominionTeamOfTwoGivesOneCard()
        {
            CollectionAssert.AreEqual(new[] { 1 }, Pick(1, new[] { 1, 1, 0, 0 }, new[] { true, false, false, false }, 2));
        }

        [Test]
        public void NobodyOnTheTeamAndAnUnknownTeamGiveNoCards()
        {
            Assert.IsEmpty(Pick(0, new[] { 0, 1, 2 }, new[] { true, false, false }, 2));
            Assert.IsEmpty(Pick(-1, new[] { -1, -1 }, new[] { true, false }, 2), "a team that has not arrived yet matches nobody");
        }

        [Test]
        public void NeverMoreCardsThanTheThemeAllows()
        {
            Assert.AreEqual(2, Pick(0, new[] { 0, 0, 0, 0 }, new[] { false, false, false, false }, 2).Count);
        }

        [Test]
        public void TheCardsAreBuiltFromTheRule()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(HudTeammateCards), "Scan", typeof(TeammateCardRules).GetMethod(nameof(TeammateCardRules.Pick))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHud), "UpdateTeammates", typeof(HudTeammateCards).GetMethod(nameof(HudTeammateCards.Refresh))));
        }

        // ---- the chat log's fade

        [Test]
        public void TheLinesShowFor20SecondsAfterTheLastMessageAndThenFade()
        {
            Assert.AreEqual(1f, ChatFadeRule.Target(10f, 5f, 20f));
            Assert.AreEqual(1f, ChatFadeRule.Target(24.9f, 5f, 20f));
            Assert.AreEqual(0f, ChatFadeRule.Target(25f, 5f, 20f));
            Assert.AreEqual(0f, ChatFadeRule.Target(100f, 5f, 20f));
        }

        [Test]
        public void NobodyHavingWrittenMeansNoLines()
        {
            Assert.AreEqual(0f, ChatFadeRule.Target(3f, -1f, 20f));
        }

        [Test]
        public void ANewMessageBringsTheLinesBackAfterTheyFaded()
        {
            Assert.AreEqual(0f, ChatFadeRule.Target(50f, 5f, 20f));
            Assert.AreEqual(1f, ChatFadeRule.Target(50.1f, 50f, 20f));
        }

        [Test]
        public void TheFadeMovesAtTheThemesSpeedAndNeverOvershoots()
        {
            Assert.AreEqual(0.5f, ChatFadeRule.Step(0f, 1f, 0.3f, 0.6f), 1e-4f);
            Assert.AreEqual(1f, ChatFadeRule.Step(0.9f, 1f, 1f, 0.6f), 1e-4f);
            Assert.AreEqual(0f, ChatFadeRule.Step(0.1f, 0f, 1f, 0.6f), 1e-4f);
        }

        [Test]
        public void TheLinesAreDrawnWhileTypingOrNotFadedOut()
        {
            Assert.IsTrue(ChatFadeRule.LogDrawn(true, 0f));
            Assert.IsTrue(ChatFadeRule.LogDrawn(false, 0.3f));
            Assert.IsFalse(ChatFadeRule.LogDrawn(false, 0f));
        }

        [Test]
        public void TheShippedHoldIsTwentySeconds()
        {
            Assert.AreEqual(20f, Theme().chatLogHoldSeconds);
        }

        [Test]
        public void TheChatPeekFollowsTheFadeRuleEveryFrame()
        {
            System.Type chat = typeof(PhotonChat);
            Assert.IsTrue(IlWiring.Uses(chat, "UpdatePeek", typeof(ChatFadeRule).GetMethod(nameof(ChatFadeRule.Target))));
            Assert.IsTrue(IlWiring.Uses(chat, "UpdatePeek", typeof(ChatFadeRule).GetMethod(nameof(ChatFadeRule.Step))));
            Assert.IsTrue(IlWiring.Uses(chat, "Update", chat.GetMethod("UpdatePeek", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)));
        }

        // ---- pieces the layout moved

        [Test]
        public void TheHudIsBuiltFromTheLayoutNumbers()
        {
            System.Type hud = typeof(PlayerHud);
            Assert.IsTrue(IlWiring.Uses(hud, "BuildUi", typeof(HudLayout).GetMethod(nameof(HudLayout.SlotRowWidth))));
            Assert.IsTrue(IlWiring.Uses(hud, "BuildUi", typeof(HudSlotWidget).GetMethod(nameof(HudSlotWidget.BuildDial))));
            Assert.IsTrue(IlWiring.Uses(hud, "BuildUi", typeof(HudSlotWidget).GetMethod(nameof(HudSlotWidget.BuildSquare))));
        }

        [Test]
        public void TheKitButtonAndWarmupBoxStandOverTheMapColumn()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(Overpower.UI.KitScreen), "PlaceChip", typeof(UiTheme).GetMethod(nameof(UiTheme.StackBase))));
            Assert.IsTrue(IlWiring.Uses(typeof(Overpower.UI.WarmupBar), "Place", typeof(UiTheme).GetMethod(nameof(UiTheme.StackBase))));
        }
    }
}
