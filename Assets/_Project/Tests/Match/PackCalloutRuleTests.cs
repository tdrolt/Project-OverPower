using NUnit.Framework;
using Overpower.Data;
using Overpower.Match;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>An ultimate charge pack says what it is: a label when the local player is near (what it gives, that their meter is
    /// full, or when it returns) and words that pop up for the player who takes it. Health packs stay as they are.</summary>
    public class PackCalloutRuleTests
    {
        [Test]
        public void TheLabelSaysWhatThePackDoesForThisPlayer()
        {
            Assert.AreEqual(PackLabelState.Ready, PackCalloutRule.LabelFor(true, true, true, available: true, meterFull: false, 6f, 14f));
            Assert.AreEqual(PackLabelState.MeterFull, PackCalloutRule.LabelFor(true, true, true, available: true, meterFull: true, 6f, 14f),
                "a full meter cannot take it: say so instead of doing nothing");
            Assert.AreEqual(PackLabelState.Returning, PackCalloutRule.LabelFor(true, true, true, available: false, meterFull: false, 6f, 14f));
            Assert.AreEqual(PackLabelState.Returning, PackCalloutRule.LabelFor(true, true, true, available: false, meterFull: true, 6f, 14f),
                "gone is gone, whatever the meter");
            Assert.AreEqual(PackLabelState.Hidden, PackCalloutRule.LabelFor(true, true, true, true, false, 14.1f, 14f), "too far to matter");
            Assert.AreEqual(PackLabelState.Ready, PackCalloutRule.LabelFor(true, true, true, true, false, 14f, 14f), "at the edge it shows");
            Assert.AreEqual(PackLabelState.Hidden, PackCalloutRule.LabelFor(false, true, true, true, false, 1f, 14f), "a health pack has no label");
            Assert.AreEqual(PackLabelState.Hidden, PackCalloutRule.LabelFor(true, false, true, true, false, 1f, 14f), "labels switched off");
            Assert.AreEqual(PackLabelState.Hidden, PackCalloutRule.LabelFor(true, true, false, true, false, 1f, 14f), "a pack out of play");
        }

        [Test]
        public void TheWordsCarryTheNumbers()
        {
            Assert.AreEqual("ULTIMATE +30%", PackCalloutRule.LabelText(PackLabelState.Ready, 0.3f, 0, "ULTIMATE +{0}%", "FULL", "BACK IN {0}"));
            Assert.AreEqual("ULTIMATE +25%", PackCalloutRule.LabelText(PackLabelState.Ready, 0.25f, 0, "ULTIMATE +{0}%", "FULL", "BACK IN {0}"), "the share set on the config");
            Assert.AreEqual("FULL", PackCalloutRule.LabelText(PackLabelState.MeterFull, 0.3f, 0, "ULTIMATE +{0}%", "FULL", "BACK IN {0}"));
            Assert.AreEqual("BACK IN 12", PackCalloutRule.LabelText(PackLabelState.Returning, 0.3f, 12, "ULTIMATE +{0}%", "FULL", "BACK IN {0}"));
            Assert.AreEqual("", PackCalloutRule.LabelText(PackLabelState.Hidden, 0.3f, 12, "ULTIMATE +{0}%", "FULL", "BACK IN {0}"));
            Assert.AreEqual("+30% ULTIMATE", PackCalloutRule.PopText(0.3f, "+{0}% ULTIMATE"));
            Assert.IsTrue(PackCalloutRule.ShowsPop(true, true), "the player who took it sees the words");
            Assert.IsFalse(PackCalloutRule.ShowsPop(true, false), "a bot's take on the host pops nothing: the rings already show it to everyone");
            Assert.IsFalse(PackCalloutRule.ShowsPop(false, true), "switched off");

            Assert.AreEqual(12, PackCalloutRule.SecondsLeft(51500, 40000), "rounded up: 11.5 s left reads 12");
            Assert.AreEqual(1, PackCalloutRule.SecondsLeft(40001, 40000), "never 0 while it is still gone");
            Assert.AreEqual(0, PackCalloutRule.SecondsLeft(39000, 40000), "back already");
        }

        [Test]
        public void ThePopRisesAndFades()
        {
            Assert.AreEqual(0f, PackCalloutRule.PopHeight(0f, 1.2f, 2f), 1e-5f, "starts at the pack");
            Assert.AreEqual(2f, PackCalloutRule.PopHeight(1.2f, 1.2f, 2f), 1e-5f, "ends its rise above it");
            Assert.AreEqual(2f, PackCalloutRule.PopHeight(5f, 1.2f, 2f), 1e-5f);
            Assert.Greater(PackCalloutRule.PopHeight(0.3f, 1.2f, 2f), 0.5f, "fast at first, so it leaves the pack at once");
            Assert.AreEqual(1f, PackCalloutRule.PopAlpha(0f, 1.2f), 1e-5f);
            Assert.AreEqual(1f, PackCalloutRule.PopAlpha(0.5f, 1.2f), 1e-5f, "fully readable for the first half");
            Assert.AreEqual(0f, PackCalloutRule.PopAlpha(1.2f, 1.2f), 1e-5f, "gone at the end");
            Assert.AreEqual(0f, PackCalloutRule.PopAlpha(0.1f, 0f), "no time set: nothing shows");
        }

        [Test]
        public void TheManagerAsksTheRulesAndTheConfigCarriesTheTexts()
        {
            var missing = new System.Collections.Generic.List<string>();
            void Check(bool ok, string what) { if (!ok) missing.Add(what); }
            System.Type manager = typeof(HealthPackManager);
            Check(IlWiring.Uses(manager, "UpdateCallout", typeof(PackCalloutRule).GetMethod(nameof(PackCalloutRule.LabelFor))), "the label's state comes from the rule");
            Check(IlWiring.Uses(manager, "UpdateCallout", typeof(PackCalloutRule).GetMethod(nameof(PackCalloutRule.LabelText))), "and its words");
            Check(IlWiring.Uses(manager, "UpdateCallout", typeof(PackCalloutRule).GetMethod(nameof(PackCalloutRule.SecondsLeft))), "with the time left from the room's value");
            Check(IlWiring.Uses(manager, "Update", manager.GetMethod("UpdateCallout", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)),
                "every pack's label is kept up every frame");
            Check(IlWiring.Uses(manager, "ApplyPack", typeof(PackPopView).GetMethod(nameof(PackPopView.Play))), "taking an ultimate pack pops its words");
            Check(IlWiring.ResultDecidesABranch(manager, "ApplyPack", typeof(PackCalloutRule).GetMethod(nameof(PackCalloutRule.ShowsPop))), "only for the player who took it");
            Check(IlWiring.Uses(typeof(PackPopView), "Play", typeof(PackCalloutRule).GetMethod(nameof(PackCalloutRule.PopText))), "worded by the rule");
            Check(IlWiring.Uses(typeof(PackPopView), "Update", typeof(PackCalloutRule).GetMethod(nameof(PackCalloutRule.PopHeight))), "rising by the rule");
            Check(IlWiring.Uses(typeof(PackPopView), "Update", typeof(PackCalloutRule).GetMethod(nameof(PackCalloutRule.PopAlpha))), "and fading by it");
            Assert.IsEmpty(missing, string.Join("; ", missing));

            var config = UnityEditor.AssetDatabase.LoadAssetAtPath<HealthPackConfig>("Assets/_Project/Design/Settings/HealthPackConfig.asset");
            Assert.NotNull(config);
            StringAssert.Contains("{0}", config.UltimateLabelReadyFormat, "the ready label shows the share the pack gives");
            StringAssert.Contains("{0}", config.UltimateLabelReturningFormat, "the returning label shows the seconds left");
            StringAssert.Contains("{0}", config.UltimatePopFormat);
            Assert.IsNotEmpty(config.UltimateLabelFullText);
        }
    }
}
