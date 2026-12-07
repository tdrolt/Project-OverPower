using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Overpower.Data;
using Overpower.Match;
using Overpower.UI;
using UnityEditor;

namespace Overpower.Tests
{
    /// <summary>The game calls the tested kit rules where it matters, and the kit assets hold together.</summary>
    public class KitWiringTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static MethodInfo Rule(string name) => typeof(KitRules).GetMethod(name, Any);
        private static MethodInfo Of(System.Type type, string name) => type.GetMethod(name, Any);

        [Test]
        public void APickIsSentOnlyWhenTheRuleAllowsIt() =>
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(KitClaims), "TryPick", Rule(nameof(KitRules.CanClaim))));

        [Test]
        public void TheDefaultPickTakesTheFirstFreeKitInBuildOrder() =>
            Assert.IsTrue(IlWiring.Uses(typeof(KitClaims), "TryAutoPick", Rule(nameof(KitRules.FirstFree))));

        [Test]
        public void TheMasterFreesOnlyStaleClaims() =>
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(KitClaims), "MasterSweep", Rule(nameof(KitRules.IsStale))));

        [Test]
        public void TheKitScreenRunsTheDefaultPickByTheRule() =>
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(KitScreen), "Update", Rule(nameof(KitRules.AutoPickDue))));

        [Test]
        public void TheHostStartCountdownIsThePickSeconds()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(MatchDirector), "StartCountdown", Of(typeof(MatchDirector), nameof(MatchDirector.CountdownSeconds))));
            Assert.IsTrue(IlWiring.Uses(typeof(MatchDirector), nameof(MatchDirector.CountdownSeconds), Rule(nameof(KitRules.CountdownSeconds))));
        }

        [Test]
        public void GoingLiveEquipsTheHeldKitAndAClaimEchoEquipsIt()
        {
            MethodInfo heldKit = Of(typeof(PlayerLoadout), "HeldKit");
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerLoadout), "HeldKit", Of(typeof(KitClaims), nameof(KitClaims.KitDefinitionOf))));
            MethodInfo equip = Of(typeof(PlayerLoadout), "EquipKitOrStarter");
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerLoadout), nameof(PlayerLoadout.ResetForMatchStart), heldKit));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerLoadout), nameof(PlayerLoadout.ResetForMatchStart), equip));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerLoadout), nameof(PlayerLoadout.OnRoomPropertiesUpdate), Rule(nameof(KitRules.TryParseClaimKey))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerLoadout), "FollowHeldKit", heldKit));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerLoadout), "FollowHeldKit", equip));
        }

        [Test]
        public void TheShopAsksTheRuleWhetherItSellsGunsAndAbilities()
        {
            MethodInfo getter = typeof(LoadoutScreen).GetProperty("SellsGunsAndAbilities", Any).GetMethod;
            Assert.IsTrue(IlWiring.Uses(typeof(LoadoutScreen), getter.Name, Rule(nameof(KitRules.ShopSellsGunsAndAbilities))));
            Assert.IsTrue(IlWiring.Uses(typeof(LoadoutScreen), nameof(LoadoutScreen.ShowPage), getter));
            Assert.IsTrue(IlWiring.Uses(typeof(LoadoutScreen), "BuildScreenCanvas", getter));
        }

        [Test]
        public void TheKitCatalogueIsOnTheGameplayConfigAndEveryKitIsSound()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameplayConfig>("Assets/_Project/Design/Settings/GameplayConfig.asset");
            Assert.IsNotNull(config.Kits, "the kit version has its catalogue on the GameplayConfig");
            CollectionAssert.IsEmpty(config.Kits.Validate());
            Assert.AreEqual(8, config.Kits.Kits.Count, "the eight kits of Part B");
            var problems = new List<string>();
            foreach (KitDefinition kit in config.Kits.Kits)
            {
                problems.AddRange(kit.Validate());
                foreach (AbilitySlot slot in new[] { AbilitySlot.Primary, AbilitySlot.Attachment, AbilitySlot.Mobility, AbilitySlot.Ultimate })
                    if (string.IsNullOrWhiteSpace(kit.LineFor(slot))) problems.Add($"{kit.name}: no line for {slot}");
                if (string.IsNullOrWhiteSpace(kit.DisplayName) || string.IsNullOrWhiteSpace(kit.Role)) problems.Add($"{kit.name}: no name or role");
                if (kit.Icon == null) problems.Add($"{kit.name}: no picture");
            }
            CollectionAssert.IsEmpty(problems);
        }
    }
}
