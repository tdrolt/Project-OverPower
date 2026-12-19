using System.Reflection;
using NUnit.Framework;
using Overpower.Combat;
using Overpower.UI;

namespace Overpower.Tests
{
    /// <summary>Silviu's empowered shot: every so many seconds the next shot does more and slows what it hits; it travels as a charge marker
    /// that is never a charge and never Marcel's turn.</summary>
    public class EmpoweredShotRuleTests
    {
        [Test]
        public void TheMarkerIsNeverAChargeNorATurn()
        {
            Assert.IsTrue(EmpoweredShotRule.IsEmpowered(EmpoweredShotRule.Marker));
            Assert.IsFalse(EmpoweredShotRule.IsEmpowered(1f), "a full charge is not the marker");
            Assert.IsFalse(EmpoweredShotRule.IsEmpowered(0f));
            Assert.IsFalse(GuidedRocketRule.IsRedirect(EmpoweredShotRule.Marker), "not Marcel's turn");
        }

        [Test]
        public void TheShotIsEmpoweredOnceTheWaitIsOver()
        {
            Assert.IsTrue(EmpoweredShotRule.Ready(10f, 10f));
            Assert.IsFalse(EmpoweredShotRule.Ready(10f, 9.9f));
            Assert.IsFalse(EmpoweredShotRule.Ready(0f, 99f), "a weapon without it");
        }

        [Test]
        public void AnEmpoweredShotDoesTwentyPercentMoreOnTopOfAnyBuff()
        {
            Assert.AreEqual(1.2f, EmpoweredShotRule.Damage(1f, true, 1.2f), 1e-5f);
            Assert.AreEqual(1.5f * 1.2f, EmpoweredShotRule.Damage(1.5f, true, 1.2f), 1e-5f, "OverPower's buff and the empowerment multiply");
            Assert.AreEqual(1.5f, EmpoweredShotRule.Damage(1.5f, false, 1.2f), 1e-5f);
        }
    

        [Test]
        public void ASilenceStopsAbilitiesShowsALabelAndTenacityShortensIt()
        {
            Assert.AreEqual(StatusLabel.Silenced, StatusLabelRule.Choose(0f, 0f, 1f, 2f), "silenced beats slowed");
            Assert.AreEqual(StatusLabel.Stunned, StatusLabelRule.Choose(1f, 0f, 1f, 0f), "stunned beats silenced");
            Assert.IsTrue(StatusLabelRule.Look(StatusLabel.Silenced, "S", default, "L", default, out string text, out _, null, default, "SILENCED", default));
            Assert.AreEqual("SILENCED", text);
            Assert.IsTrue(StatusDurationRule.Shortens(StatusKind.Silenced));
            Assert.IsTrue(IlWiring.Uses(typeof(AbilityRunner), "ActorBlock", typeof(PlayerStatusEffects).GetProperty(nameof(PlayerStatusEffects.IsSilenced)).GetMethod));
        }

        [Test]
        public void EightPelletsAreOneSlowOfSixtyPercentThatEnds()
        {
            var weapon = UnityEditor.AssetDatabase.LoadAssetAtPath<Overpower.Data.WeaponCatalogue>("Assets/_Project/Design/Weapons/WeaponCatalogue.asset").Resolve(10);
            Assert.AreEqual(0.6f, weapon.EmpowerSlow, 1e-5f);
            Assert.AreEqual(1.25f, weapon.EmpowerSlowSeconds, 1e-5f);
            var state = new StatusEffectState(0.9f, 1f, 3);
            for (int pellet = 0; pellet < 8; pellet++)
                state.Apply(new StatusEffectSpec { kind = StatusKind.EmpowerSlow, duration = 1.25f, magnitude = 0.6f, abilityId = -1 });
            Assert.AreEqual(0.6f, state.Magnitude(StatusKind.Slow), 1e-5f);
            Assert.AreEqual(1.25f, state.Remaining(StatusKind.Slow), 1e-5f, "the SLOWED label lasts as long");
            Assert.IsFalse(state.IsActive(StatusKind.Silenced), "his target may still use abilities");
            Assert.IsTrue(StatusDurationRule.Shortens(StatusKind.EmpowerSlow), "Tenacity shortens it");
            state.Tick(1.3f);
            Assert.AreEqual(0f, state.Magnitude(StatusKind.Slow), 1e-5f);
        }

        [Test]
        public void TheShotCarriesTheMarkerAndEveryClientSlowsWhatItHits()
        {
            const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            Assert.IsTrue(IlWiring.Uses(typeof(Overpower.Weapons.WeaponFiring), "RPC_FireWeapon", typeof(EmpoweredShotRule).GetMethod(nameof(EmpoweredShotRule.IsEmpowered))));
            Assert.IsTrue(IlWiring.Uses(typeof(Overpower.Weapons.WeaponFiring), typeof(EmpoweredShotRule).GetMethod(nameof(EmpoweredShotRule.Ready))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHealth), "ApplyDamage", typeof(PlayerStatusEffects).GetMethod("Apply", Any)), "the victim's own client slows");
        }
    }
}
