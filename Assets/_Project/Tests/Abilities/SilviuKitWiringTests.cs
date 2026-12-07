using System.Reflection;
using NUnit.Framework;
using Overpower.Abilities;
using Overpower.Combat;
using Overpower.Data;
using Overpower.Net;
using UnityEditor;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>Shotgun Silviu (card B1): the game calls the Grounded, duration and pull rules where it matters, and the kit's
    /// assets hold together (structure only, never the tuning numbers).</summary>
    public class SilviuKitWiringTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const string AbilitiesFolder = "Assets/_Project/Design/Abilities/";

        private static MethodInfo Of(System.Type type, string name) => type.GetMethod(name, Any);
        private static MethodInfo Getter(System.Type type, string name) => type.GetProperty(name, Any).GetMethod;

        // ---- wiring ------------------------------------------------------------------------------------

        [Test]
        public void TheRunnerGatesCastsAndTheHudOnGroundedForMovementAbilitiesOnly()
        {
            MethodInfo forMovement = Of(typeof(CastGate), nameof(CastGate.ForMovement));
            MethodInfo movesUser = Getter(typeof(AbilityDefinition), nameof(AbilityDefinition.MovesUser));
            Assert.IsTrue(IlWiring.Uses(typeof(AbilityRunner), "Update", forMovement), "casting and holding");
            Assert.IsTrue(IlWiring.Uses(typeof(AbilityRunner), "Update", movesUser));
            Assert.IsTrue(IlWiring.Uses(typeof(AbilityRunner), nameof(AbilityRunner.BlockFor), forMovement), "the HUD and the bots");
            Assert.IsTrue(IlWiring.Uses(typeof(AbilityRunner), "InterruptOnStunOrSilence", movesUser), "a running movement ability ends");
        }

        [Test]
        public void WalkingThroughATeammatesPortalAsksTheSameGate() =>
            Assert.IsTrue(IlWiring.Uses(typeof(AllyPortalTraveller), "Update", Of(typeof(CastGate), nameof(CastGate.ForMovement))));

        [Test]
        public void EveryStatusLengthPassesTheDurationRule() =>
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerStatusEffects), nameof(PlayerStatusEffects.Apply), Of(typeof(StatusDurationRule), nameof(StatusDurationRule.Effective))));

        [Test]
        public void DeathClearsGroundedAndEveryCopyReadsThePublishedEnd()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerStatusEffects), "HandleAliveChanged", Of(typeof(StatusEffectState), nameof(StatusEffectState.Clear))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerStatusEffects), "get_ShowsGrounded", Of(typeof(GroundedProperty), nameof(GroundedProperty.Shows))));
            Assert.IsTrue(MatchPropertyReset.Build().ContainsKey(GroundedProperty.Key), "a match left behind leaves no Grounded");
        }

        [Test]
        public void APullStartsOnlyWhenTheRuleAcceptsTheTarget()
        {
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(PlayerDisplacement), nameof(PlayerDisplacement.PullTo), Of(typeof(PullRule), nameof(PullRule.Accepts))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(PlayerDisplacement), nameof(PlayerDisplacement.PullTo), Of(typeof(PullRule), nameof(PullRule.Plan))));
        }

        [Test]
        public void TheHookPullsTheVictimInFrontOfTheCasterAndItsDeathEndsThePull()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(HookAbility), "Latch", Of(typeof(PullRule), nameof(PullRule.StopShortOf))));
            Assert.IsTrue(IlWiring.Uses(typeof(HookAbility), "Latch", Of(typeof(PlayerDisplacement), nameof(PlayerDisplacement.PullTo))));
            Assert.IsTrue(IlWiring.Uses(typeof(HookAbility), nameof(HookAbility.Interrupt), Of(typeof(PlayerDisplacement), nameof(PlayerDisplacement.EndPull))));
        }

        [Test]
        public void TheFenceGroundsWhatItHurts() =>
            Assert.IsTrue(IlWiring.Uses(typeof(ElectricFence), "EvaluateTrackedTargets", Of(typeof(PlacedEffects), nameof(PlacedEffects.PlacedGrounded))));

        // ---- assets -----------------------------------------------------------------------------------

        private static AbilityDefinition AbilityWithId(int id)
        {
            var catalogue = AssetDatabase.LoadAssetAtPath<AbilityCatalogue>(AbilitiesFolder + "AbilityCatalogue.asset");
            Assert.NotNull(catalogue);
            AbilityDefinition found = catalogue.Resolve(id);
            Assert.NotNull(found, "no ability " + id + " in the catalogue");
            return found;
        }

        [TestCase(14)] [TestCase(15)] [TestCase(16)] [TestCase(17)] [TestCase(18)]
        public void TheMovementAbilitiesAreMarkedAsMovingTheirUser(int id) => Assert.IsTrue(AbilityWithId(id).MovesUser);

        [TestCase(19)] [TestCase(20)] [TestCase(21)] [TestCase(22)] [TestCase(23)] [TestCase(26)] [TestCase(29)] [TestCase(30)]
        public void OtherAbilitiesAreNot(int id) => Assert.IsFalse(AbilityWithId(id).MovesUser);

        [Test]
        public void SilviuIsPlayableWithHookZipAndTheGroundingFence()
        {
            var silviu = AssetDatabase.LoadAssetAtPath<KitDefinition>("Assets/_Project/Design/Kits/01 Shotgun Silviu.asset");
            Assert.NotNull(silviu);
            Assert.IsTrue(silviu.Playable);
            StringAssert.Contains("Shotgun", silviu.Weapon.DisplayName);

            Assert.AreEqual(AbilitySlot.Attachment, silviu.Secondary.Slot);
            Assert.NotNull(silviu.Secondary.ModulePrefab.GetComponent<HookAbility>());
            Assert.IsFalse(silviu.Secondary.SoldInShop, "the Hook comes with the kit only");

            Assert.NotNull(silviu.Shift.ModulePrefab.GetComponent<ZipGunAbility>());

            Assert.AreEqual(AbilitySlot.Ultimate, silviu.Ultimate.Slot);
            Assert.IsFalse(silviu.Ultimate.SoldInShop);
            ElectricFence fence = FencePlacedBy(silviu.Ultimate);
            Assert.Greater(fence.GroundedSeconds, 0f, "Silviu's fence grounds");
        }

        [Test]
        public void TodaysFenceStaysAsItWas()
        {
            AbilityDefinition oldFence = AbilityWithId(26);
            Assert.IsTrue(oldFence.SoldInShop);
            Assert.AreEqual(0f, FencePlacedBy(oldFence).GroundedSeconds);
        }

        [Test]
        public void TheHookFliesWithItsOwnChainAndHeadMesh()
        {
            var hook = AbilityWithId(29).ModulePrefab.GetComponent<HookAbility>();
            var so = new SerializedObject(hook);
            var projectile = (GameObject)so.FindProperty("projectilePrefab").objectReferenceValue;
            Assert.NotNull(projectile);
            Assert.NotNull(projectile.GetComponent<HookChainView>());
            Assert.NotNull(so.FindProperty("headMesh").objectReferenceValue);
            Assert.NotNull(so.FindProperty("reelSound").objectReferenceValue);
        }

        private static ElectricFence FencePlacedBy(AbilityDefinition ultimate)
        {
            var module = ultimate.ModulePrefab.GetComponent<ElectricFenceAbility>();
            Assert.NotNull(module);
            var prefab = (GameObject)new SerializedObject(module).FindProperty("fencePrefab").objectReferenceValue;
            Assert.NotNull(prefab);
            ElectricFence fence = prefab.GetComponent<ElectricFence>();
            Assert.NotNull(fence);
            return fence;
        }
    }
}
