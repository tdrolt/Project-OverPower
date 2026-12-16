using System.Reflection;
using NUnit.Framework;
using Overpower.Abilities;

namespace Overpower.Tests
{
    /// <summary>Marcel's ultimate (Tudor, round 7): for 12 s after the cast, dying brings him back at the after-image with the health he had
    /// when he cast it, once.</summary>
    public class SecondChanceRuleTests
    {
        [Test]
        public void ADeathInsideTheWindowRevivesOnce()
        {
            Assert.IsTrue(SecondChanceRule.Armed(true, false, 5f, 12f));
            Assert.IsTrue(SecondChanceRule.Armed(true, false, 12f, 12f), "the edge still counts");
            Assert.IsFalse(SecondChanceRule.Armed(true, false, 12.5f, 12f), "too late");
            Assert.IsFalse(SecondChanceRule.Armed(true, true, 5f, 12f), "already used");
            Assert.IsFalse(SecondChanceRule.Armed(false, false, 0f, 12f), "never cast");
        }

        [Test]
        public void ADeathAsksTheReviveFirstAndTheAbilityDecidesByTheRule()
        {
            const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerLifecycle), "PlayerDied", typeof(PlayerLifecycle).GetMethod("TryRevive", Any)));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerLifecycle), "TryRevive", typeof(IReviveOnDeath).GetMethod(nameof(IReviveOnDeath.TryTakeRevive))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(SecondChanceAbility), nameof(SecondChanceAbility.TryTakeRevive),
                typeof(SecondChanceRule).GetMethod(nameof(SecondChanceRule.Armed))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerLifecycle), "RevivePlayer", typeof(PlayerHealth).GetMethod(nameof(PlayerHealth.RestoreAfterRevive))) ||
                          IlWiring.Uses(typeof(PlayerLifecycle), typeof(PlayerHealth).GetMethod(nameof(PlayerHealth.RestoreAfterRevive))), "comes back with the cast's health");
        }

        [Test]
        public void HeComesBackWithTheHealthHeHadAtTheCast()
        {
            Assert.AreEqual(63f, SecondChanceRule.ReviveHealth(63f, 100f));
            Assert.AreEqual(1f, SecondChanceRule.ReviveHealth(0f, 100f), "never dead on arrival");
            Assert.AreEqual(100f, SecondChanceRule.ReviveHealth(140f, 100f));
        }
    }
}
