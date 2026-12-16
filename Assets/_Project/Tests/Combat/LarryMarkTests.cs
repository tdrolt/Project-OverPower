using System.Reflection;
using NUnit.Framework;
using Overpower.Combat;
using Overpower.Data;
using UnityEditor;

namespace Overpower.Tests
{
    /// <summary>
    /// Lazer Larry's mark (Tudor, 16 Dec): every hit after the first, inside the window, cashes and marks again, and the cash adds a share
    /// of the target's max health + max shield, so a tougher target takes one shot more. Literal numbers here are the rule's example
    /// (35 a hit, 8%, 1.5 s apart, 2 s window): 5 shots on 250, 6 on 300.
    /// </summary>
    public class LarryMarkTests
    {
        private const int Larry = 2;

        private static int ShotsToKill(float targetMax, float damage, float share, float gapSeconds, float window)
        {
            var marks = new MarkLedger();
            float dealt = 0f, now = 0f;
            for (int shot = 1; shot <= 20; shot++, now += gapSeconds)
            {
                MarkOutcome outcome = marks.OnLandedHit(Larry, now, window, renews: true);
                dealt += MarkLedger.MarkedAmount(damage, outcome, 1f, share, targetMax);
                if (dealt >= targetMax) return shot;
            }
            return -1;
        }

        [Test]
        public void ACashThatRenewsKeepsEveryLaterHitInsideTheWindowMarked()
        {
            var marks = new MarkLedger();
            Assert.AreEqual(MarkOutcome.Applied, marks.OnLandedHit(Larry, 0f, 2f, renews: true));
            Assert.AreEqual(MarkOutcome.Cashed, marks.OnLandedHit(Larry, 1.5f, 2f, renews: true));
            Assert.AreEqual(MarkOutcome.Cashed, marks.OnLandedHit(Larry, 3f, 2f, renews: true), "the cash marked again");
            Assert.AreEqual(MarkOutcome.Applied, marks.OnLandedHit(Larry, 6f, 2f, renews: true), "too late: a fresh mark");
        }

        [Test]
        public void WithoutRenewingAStreamStillAlternates()
        {
            var marks = new MarkLedger();
            marks.OnLandedHit(Larry, 0f, 2f);
            Assert.AreEqual(MarkOutcome.Cashed, marks.OnLandedHit(Larry, 1f, 2f));
            Assert.AreEqual(MarkOutcome.Applied, marks.OnLandedHit(Larry, 2f, 2f));
        }

        [Test]
        public void ACashAddsAShareOfTheTargetsMaxHealthAndShield()
        {
            Assert.AreEqual(55f, MarkLedger.MarkedAmount(35f, MarkOutcome.Cashed, 1f, 0.08f, 250f), 0.001f);
            Assert.AreEqual(35f, MarkLedger.MarkedAmount(35f, MarkOutcome.Applied, 1f, 0.08f, 250f), 0.001f);
            Assert.AreEqual(47.25f, MarkLedger.MarkedAmount(35f, MarkOutcome.Cashed, 1.35f, 0f, 250f), 0.001f, "the old multiplier still works");
        }

        [Test]
        public void TheVictimAppliesTheWeaponsShareAndRenewal()
        {
            const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHealth), nameof(PlayerHealth.ApplyDamage), typeof(MarkLedger).GetMethod(nameof(MarkLedger.MarkedAmount), Any)));
            Assert.IsTrue(IlWiring.Uses(typeof(Overpower.Weapons.Hitscan), "Fire",
                typeof(WeaponDefinition).GetProperty(nameof(WeaponDefinition.MarkCashRenews)).GetMethod) ||
                IlWiring.Uses(typeof(Overpower.Weapons.Hitscan), typeof(WeaponDefinition).GetProperty(nameof(WeaponDefinition.MarkCashRenews)).GetMethod));
        }

        [Test]
        public void LarrysTwoLasersRenewTheirMarkAndAddAShare()
        {
            var a = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Design/Weapons/14 Laser - Larry Mark.asset");
            var b = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Design/Weapons/15 Laser - Larry Mark Through Walls.asset");
            foreach (WeaponDefinition w in new[] { a, b })
            {
                Assert.IsTrue(w.MarkCashRenews, w.name);
                Assert.Greater(w.MarkedBonusShareOfMax, 0f, w.name);
            }
            Assert.AreEqual(a.MarkedBonusShareOfMax, b.MarkedBonusShareOfMax, "both lasers pay the same mark");
        }

        [Test]
        public void FiveShotsOnABaseTargetAndSixOnceItHasTheShieldUpgrade()
        {
            Assert.AreEqual(5, ShotsToKill(250f, 35f, 0.08f, 1.5f, 2f));
            Assert.AreEqual(6, ShotsToKill(300f, 35f, 0.08f, 1.5f, 2f));
        }
    }
}
