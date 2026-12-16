using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using Overpower.Abilities;
using Overpower.Combat;
using Overpower.Data;
using Overpower.Match;
using Overpower.Net;
using Overpower.UI;
using Overpower.Weapons;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Overpower.Tests
{
    /// <summary>Items and the OverPower key (cards C1, C2): the game asks the tested item rules where damage, healing, heat, speed, fire rate,
    /// cooldowns and status lengths are already computed; the key, the shop page and the input are wired; the assets hold together (structure
    /// only, never the tuning numbers).</summary>
    public class ItemWiringTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private static MethodInfo Of(System.Type type, string name) => type.GetMethod(name, Any);
        private static MethodInfo Getter(System.Type type, string name) => type.GetProperty(name, Any).GetMethod;
        private static MethodInfo Setter(System.Type type, string name) => type.GetProperty(name, Any).SetMethod;

        // ---- the victim's own client ---------------------------------------------------------------------

        [Test]
        public void TheDamageFunnelAppliesDelayArmourBreakerAndTheAttackersStatuses()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHealth), nameof(PlayerHealth.ApplyDamage), Of(typeof(PlayerItems), nameof(PlayerItems.StoreDelayed))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHealth), nameof(PlayerHealth.ApplyDamage), Of(typeof(PlayerItems), nameof(PlayerItems.ArmourMultiplierFrom))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHealth), nameof(PlayerHealth.ApplyDamage), Of(typeof(PlayerItems), nameof(PlayerItems.AfterLandedHit))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), nameof(PlayerItems.ArmourMultiplierFrom), Of(typeof(ItemRules), nameof(ItemRules.ArmourDamageMultiplier))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), nameof(PlayerItems.StoreDelayed), Of(typeof(ItemRules), nameof(ItemRules.StoredShare))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), nameof(PlayerItems.AttackerValue), Of(typeof(ItemRules), nameof(ItemRules.Value))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), nameof(PlayerItems.AttackerValue), Of(typeof(ItemProperties), nameof(ItemProperties.WindowOpen))));
        }

        [Test]
        public void OnlyWeaponHitsChillAndEveryThirdOneStrikes()
        {
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(PlayerItems), nameof(PlayerItems.AfterLandedHit), Of(typeof(ItemRules), nameof(ItemRules.IsWeaponHit))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(PlayerItems), nameof(PlayerItems.AfterLandedHit), Of(typeof(HitStreakCounter), nameof(HitStreakCounter.Count))));
        }

        [Test]
        public void StoredDamageIsPaidThroughTheFunnelWithoutBeingStoredAgain()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "TickDelayed", Of(typeof(DelayedDamageLedger), nameof(DelayedDamageLedger.Tick))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "TickDelayed", Of(typeof(PlayerHealth), nameof(PlayerHealth.ApplyDelayedDamage))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHealth), nameof(PlayerHealth.ApplyDelayedDamage), Of(typeof(PlayerHealth), nameof(PlayerHealth.ApplyDamage))));
            FieldInfo paying = typeof(PlayerHealth).GetField("payingDelayed", Any);
            Assert.IsTrue(IlWiring.StoresBool(typeof(PlayerHealth), nameof(PlayerHealth.ApplyDelayedDamage), paying, true));
        }

        [Test]
        public void WoundCutsPacksZonesAndRegen()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHealth), nameof(PlayerHealth.Heal), Of(typeof(ItemRules), nameof(ItemRules.HealAfterWound))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHealth), "TickHealthRegen", Of(typeof(ItemRules), nameof(ItemRules.HealAfterWound))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHealth), nameof(PlayerHealth.Heal), Getter(typeof(PlayerStatusEffects), nameof(PlayerStatusEffects.Wound))));
        }

        [Test]
        public void PlatingChangesHealthByTheRuleAndTheTopOfHealthFollowsIt()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHealth), nameof(PlayerHealth.SetPlatingBonus), Of(typeof(ItemRules), nameof(ItemRules.HealthAfterPlatingChange))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "Update", Of(typeof(PlayerHealth), nameof(PlayerHealth.SetPlatingBonus))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHealth), nameof(PlayerHealth.ResetForRespawn), Getter(typeof(PlayerHealth), nameof(PlayerHealth.MaxHealth))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHud), "UpdateHealthAndArmor", Getter(typeof(PlayerHealth), nameof(PlayerHealth.MaxHealth))));
        }

        [Test]
        public void TenacityShortensThroughTheStatusLengthRule()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "PushEffects", Of(typeof(ItemRules), nameof(ItemRules.StatusLengthMultiplier))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "PushEffects", Setter(typeof(PlayerStatusEffects), nameof(PlayerStatusEffects.HarmfulDurationMultiplier))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerStatusEffects), nameof(PlayerStatusEffects.Apply), Of(typeof(StatusDurationRule), nameof(StatusDurationRule.Effective))));
        }

        // ---- the owner's own systems ---------------------------------------------------------------------

        [Test]
        public void EachOwnerSideItemReachesTheSystemThatComputesIt()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "PushEffects", Of(typeof(ItemRules), nameof(ItemRules.MoveSpeedMultiplier))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "PushEffects", Of(typeof(PlayerMotor), nameof(PlayerMotor.AddSpeedMultiplier))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "PushEffects", Of(typeof(ItemRules), nameof(ItemRules.DamageMultiplier))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "PushEffects", Of(typeof(ItemRules), nameof(ItemRules.FireRateMultiplier))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "PushEffects", Of(typeof(WeaponFiring), nameof(WeaponFiring.SetItemMultipliers))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "PushEffects", Of(typeof(ItemRules), nameof(ItemRules.HeatMultiplier))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "PushEffects", Setter(typeof(PlayerOverheat), nameof(PlayerOverheat.HeatGainMultiplier))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "PushEffects", Of(typeof(ItemRules), nameof(ItemRules.ChargeRateMultiplier))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "PushEffects", Setter(typeof(UltimateCharge), nameof(UltimateCharge.RateMultiplier))));
        }

        [Test]
        public void TheWeaponHeatAndMeterUseTheItemsNumbers()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "TryFire", Getter(typeof(WeaponFiring), nameof(WeaponFiring.ShotDamageMultiplier))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "TryFire", typeof(WeaponFiring).GetField("itemFireRateMultiplier", Any)));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerOverheat), nameof(PlayerOverheat.Add), Getter(typeof(PlayerOverheat), nameof(PlayerOverheat.HeatGainMultiplier))));
            Assert.IsTrue(IlWiring.Uses(typeof(UltimateChargeState), nameof(UltimateChargeState.AddKill), Getter(typeof(UltimateChargeState), nameof(UltimateChargeState.RateMultiplier))));
        }

        [Test]
        public void ATakedownRunsMomentumAndScavengerAndAHitVentRunsCleanVent()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "HandleTakedown", Of(typeof(AbilityRunner), nameof(AbilityRunner.CutRunningCooldowns))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "HandleTakedown", Of(typeof(ItemRules), nameof(ItemRules.CooldownCut))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "HandleTakedown", Of(typeof(PlayerHealth), nameof(PlayerHealth.RestoreArmourShare))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHealth), nameof(PlayerHealth.RestoreArmourShare), Of(typeof(ArmorState), nameof(ArmorState.Restore))));
            Assert.IsTrue(IlWiring.Uses(typeof(AbilityRunner), nameof(AbilityRunner.CutRunningCooldowns), Of(typeof(AbilityModule), "CutCooldown")));
            Assert.IsTrue(IlWiring.Uses(typeof(AbilityModule), "CutCooldown", Of(typeof(ChargePool), nameof(ChargePool.CutRemaining))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "HandleVented", Of(typeof(PlayerOverheat), nameof(PlayerOverheat.Clear))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerOverheat), nameof(PlayerOverheat.TryVent), typeof(PlayerOverheat).GetField("Vented", Any)));
        }

        // ---- the key ---------------------------------------------------------------------------------------

        [Test]
        public void XOpensTheWindowByTheKeyRuleAndPublishesItsEnd()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), nameof(PlayerItems.PressKey), Of(typeof(OverPowerKeyState), nameof(OverPowerKeyState.TryPress))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), nameof(PlayerItems.PressKey), Of(typeof(ItemProperties), nameof(ItemProperties.EncodeWindow))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "Update", Of(typeof(OverPowerKeyState), nameof(OverPowerKeyState.Tick))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "HandleAliveChanged", Of(typeof(OverPowerKeyState), nameof(OverPowerKeyState.EndWindow))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "ResetFight", Of(typeof(OverPowerKeyState), nameof(OverPowerKeyState.MakeReady))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "get_WindowShown", Of(typeof(ItemProperties), nameof(ItemProperties.WindowOpen))));
            Assert.IsTrue(IlWiring.HandsOver(typeof(PlayerItems), "Start", Of(typeof(PlayerItems), "HandleKeyPressed")));
        }

        [Test]
        public void AMatchStartClearsTheItemsAndEveryRoundStartReadiesTheKey()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerLifecycle), nameof(PlayerLifecycle.ResetForMatchStart), Of(typeof(PlayerItems), nameof(PlayerItems.ResetForMatchStart))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerLifecycle), nameof(PlayerLifecycle.ResetForRoundStart), Of(typeof(PlayerItems), nameof(PlayerItems.ResetForRoundStart))));
            Dictionary<string, object> reset = MatchPropertyReset.Build();
            Assert.IsTrue(reset.ContainsKey(ItemProperties.ItemsKey));
            Assert.IsTrue(reset.ContainsKey(ItemProperties.WindowKey));
        }

        [Test]
        public void EveryCopyDrawsTheAuraAndTheOwnerTheSlotAndRim()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "Start", Of(typeof(OverPowerAuraView), nameof(OverPowerAuraView.TryCreate))));
            Assert.IsTrue(IlWiring.Uses(typeof(OverPowerAuraView), "LateUpdate", Getter(typeof(PlayerItems), nameof(PlayerItems.WindowShown))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHud), "BuildUi", Of(typeof(PlayerHud), "BuildOverPowerKey")));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHud), "LateUpdate", Of(typeof(PlayerHud), "UpdateOverPowerKey")));
        }

        [Test]
        public void TheKeyPressAndWindowReachTheMatchLog()
        {
            Assert.IsTrue(IlWiring.HandsOver(typeof(Overpower.Telemetry.PlayerTelemetry), "Start", Of(typeof(Overpower.Telemetry.PlayerTelemetry), "HandleKeyWindowOpened")));
            Assert.IsTrue(IlWiring.HandsOver(typeof(Overpower.Telemetry.PlayerTelemetry), "Start", Of(typeof(Overpower.Telemetry.PlayerTelemetry), "HandleKeyWindowEnded")));
            Assert.IsTrue(IlWiring.HandsOver(typeof(Overpower.Telemetry.PlayerTelemetry), "Start", Of(typeof(Overpower.Telemetry.PlayerTelemetry), "HandleItemEffect")));
        }

        // ---- buying ----------------------------------------------------------------------------------------

        [Test]
        public void TheItemsPageBuysThroughThePickRuleAndTheItemsComponent()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(LoadoutScreen), "OnItemCardClicked", Of(typeof(ItemShopRules), nameof(ItemShopRules.PickBlock))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(LoadoutScreen), "OnItemCardClicked", Of(typeof(ItemShopRules), nameof(ItemShopRules.Offered))));
            Assert.IsTrue(IlWiring.Uses(typeof(LoadoutScreen), "OnItemCardClicked", Of(typeof(PlayerItems), nameof(PlayerItems.Buy))));
            Assert.IsTrue(IlWiring.Uses(typeof(LoadoutScreen), "OnItemCardClicked", Of(typeof(ItemShopRules), nameof(ItemShopRules.TelemetryId))));
            Assert.IsTrue(IlWiring.Uses(typeof(LoadoutScreen), "ItemPicksLeft", Of(typeof(Overpower.Dominion.DominionItemPoints), nameof(Overpower.Dominion.DominionItemPoints.Left))));
            Assert.IsTrue(IlWiring.Uses(typeof(LoadoutScreen), "ItemPicksLeft", Of(typeof(Overpower.Dominion.DominionDirector), nameof(Overpower.Dominion.DominionDirector.ItemPointsEarned))));
            Assert.IsTrue(IlWiring.Uses(typeof(LoadoutScreen), nameof(LoadoutScreen.ShowPage), Of(typeof(ShopPageChoice), nameof(ShopPageChoice.For))));
        }

        [Test]
        public void TheItemsPageSellsTheArmourThroughTheArmourButtons()
        {
            Assert.IsTrue(IlWiring.HandsOver(typeof(LoadoutScreen), "BuildItemsPage", Of(typeof(LoadoutScreen), "OnAbsorbClicked")));
            Assert.IsTrue(IlWiring.HandsOver(typeof(LoadoutScreen), "BuildItemsPage", Of(typeof(LoadoutScreen), "OnRechargeClicked")));
            Assert.IsTrue(IlWiring.HandsOver(typeof(LoadoutScreen), "BuildItemsPage", Of(typeof(LoadoutScreen), "OnResetArmorClicked")));
            Assert.IsTrue(IlWiring.Uses(typeof(LoadoutScreen), "RefreshItems", Of(typeof(LoadoutScreen), "ArmorCapFor")), "Dominion's round allowance as today");
            Assert.IsTrue(IlWiring.Uses(typeof(LoadoutScreen), "BuildScreenCanvas", Of(typeof(ShopPageChoice), nameof(ShopPageChoice.ArmourOnItemsPage))));
        }

        [Test]
        public void TheXSlotIsDrawnAtItsOwnSmallerSize()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHud), "BuildOverPowerKey", typeof(UiTheme).GetField(nameof(UiTheme.overPowerKeySlotScale))));
        }

        [Test]
        public void TheArmourMovesOntoTheItemsPageOnlyInTheKitVersionWithItems()
        {
            Assert.IsTrue(ShopPageChoice.ArmourOnItemsPage(false, true));
            Assert.IsFalse(ShopPageChoice.ArmourOnItemsPage(true, false), "the old game keeps Abilities & Armor");
            Assert.IsFalse(ShopPageChoice.ArmourOnItemsPage(false, false), "kits without items: the armour page alone");
        }

        [Test]
        public void ACarryFromAnOldRoomKeepsOnlyItemsTheCatalogueStillSells()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "RefreshCopyCarry", Of(typeof(ItemLoadout), nameof(ItemLoadout.DecodeKnown))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "Start", Of(typeof(ItemLoadout), nameof(ItemLoadout.DecodeKnown))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), nameof(PlayerItems.AttackerValue), Of(typeof(ItemLoadout), nameof(ItemLoadout.DecodeKnown))));
        }

        [Test]
        public void TheShopShowsTheRightPagesForEachVersion()
        {
            Assert.AreEqual(ShopPage.Items, ShopPageChoice.For(ShopPage.Weapons, false, true), "the kit version opens on items");
            Assert.AreEqual(ShopPage.Items, ShopPageChoice.For(ShopPage.AbilitiesAndArmor, false, true), "the armour is on the items page");
            Assert.AreEqual(ShopPage.Weapons, ShopPageChoice.For(ShopPage.Items, true, false), "the old game has no items page");
            Assert.AreEqual(ShopPage.AbilitiesAndArmor, ShopPageChoice.For(ShopPage.Items, false, false), "kits without items: armour only");
        }

        [Test]
        public void APickNeedsAPickLeftOnlyInDominion()
        {
            Assert.AreEqual(PurchaseBlock.NoPicksLeft, ItemShopRules.PickBlock(true, 0));
            Assert.AreEqual(PurchaseBlock.None, ItemShopRules.PickBlock(true, 1));
            Assert.AreEqual(PurchaseBlock.None, ItemShopRules.PickBlock(false, 0));
            Assert.IsTrue(ItemShopRules.Offered(ItemBuy.NewItem));
            Assert.IsTrue(ItemShopRules.Offered(ItemBuy.NextLevel));
            Assert.IsFalse(ItemShopRules.Offered(ItemBuy.SlotsFull));
            Assert.IsFalse(ItemShopRules.Offered(ItemBuy.TopLevel));
            int[] prices = { 700, 900, 1100 };
            Assert.AreEqual(900, ItemShopRules.NextPrice(ItemBuy.NextLevel, 1, prices));
            Assert.AreEqual(0, ItemShopRules.NextPrice(ItemBuy.TopLevel, 3, prices));
            Assert.AreEqual(1133, ItemShopRules.TelemetryId(13, 3));
        }

        [Test]
        public void ScavengerPutsArmourBackButNeverPastTheTop()
        {
            var armour = new ArmorState(50f, 6f, 2.5f);
            armour.Absorb(40f);
            Assert.AreEqual(25f, armour.Restore(25f), 1e-5f);
            Assert.AreEqual(35f, armour.Current, 1e-5f);
            Assert.AreEqual(15f, armour.Restore(100f), 1e-5f);
            Assert.AreEqual(50f, armour.Current, 1e-5f);
            Assert.AreEqual(0f, armour.Restore(-5f), 1e-5f);
        }

        // ---- input and assets ------------------------------------------------------------------------------

        [Test]
        public void XIsTheOverPowerKeyAndNothingElseBindsIt()
        {
            const string path = "Assets/_Project/Shared/Input/OverpowerControls.inputactions";
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(path);
            InputAction key = asset.FindActionMap("Gameplay", true).FindAction("OverPower");
            Assert.IsNotNull(key);
            bool boundToX = false;
            foreach (var binding in key.bindings)
                boundToX |= binding.path == "<Keyboard>/x";
            Assert.IsTrue(boundToX);
            foreach (InputActionMap map in asset.actionMaps)
                foreach (InputAction action in map.actions)
                    if (action.name != "OverPower")
                        foreach (var binding in action.bindings)
                            Assert.AreNotEqual("<Keyboard>/x", binding.path, $"{map.name}/{action.name} also binds x");
            StringAssert.Contains("\"name\": \"OverPower\"", File.ReadAllText(path));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerInputRouter), "Awake", typeof(PlayerInputRouter).GetField("overPowerAction", Any)));
        }

        [Test]
        public void TheCatalogueSellsTheSeventeenItemsEachWithThreeLevelsAndAPicture()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameplayConfig>("Assets/_Project/Design/Settings/GameplayConfig.asset");
            Assert.IsNotNull(config.Items, "the kit version has items");
            ItemCatalogue catalogue = config.Items;
            CollectionAssert.IsEmpty(catalogue.Validate());
            var effects = new List<ItemEffect>();
            foreach (ItemDefinition item in catalogue.Items)
            {
                CollectionAssert.IsEmpty(item.Validate());
                effects.Add(item.Effect);
                Assert.IsNotNull(item.Icon, item.name);
                Assert.IsFalse(string.IsNullOrEmpty(item.Description), item.name);
                for (int level = 1; level <= ItemRules.MaxLevel; level++)
                    Assert.IsFalse(string.IsNullOrEmpty(item.LevelLine(level)), item.name);
            }
            CollectionAssert.AreEquivalent(new[]
            {
                ItemEffect.ArmourBreaker, ItemEffect.ThirdStrike, ItemEffect.ChillRounds, ItemEffect.Wound, ItemEffect.Battery, ItemEffect.Coolant,
                ItemEffect.CleanVent, ItemEffect.Runner, ItemEffect.Momentum, ItemEffect.Scavenger, ItemEffect.Delay, ItemEffect.Tenacity,
                ItemEffect.Plating, ItemEffect.Overclock, ItemEffect.HollowPoints, ItemEffect.VampiricRounds, ItemEffect.Afterburner, ItemEffect.ExtraExhaust,
            }, effects);
            Assert.AreEqual(3, catalogue.PricesFor(ItemBand.Light).Count);
            Assert.AreEqual(3, catalogue.PricesFor(ItemBand.Heavy).Count);
            Assert.IsNotNull(catalogue.KeyIcon);
            Assert.IsNotNull(catalogue.StartSound);
            Assert.IsNotNull(catalogue.WarningSound);
            Assert.IsNotNull(catalogue.EndSound);
        }

        [Test]
        public void EveryItemAssetIsSoldAndSortedOntoAPage()
        {
            ItemCatalogue catalogue = AssetDatabase.LoadAssetAtPath<GameplayConfig>("Assets/_Project/Design/Settings/GameplayConfig.asset").Items;
            foreach (string guid in AssetDatabase.FindAssets("t:ItemDefinition", new[] { "Assets/_Project/Design/Items" }))
            {
                ItemDefinition item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.AreEqual(item, catalogue.Resolve(item.Effect), item.name + " is in the shop");
                Assert.IsTrue(System.Enum.IsDefined(typeof(ItemCategory), item.Category), item.name);
            }
        }

        [Test]
        public void EveryLevelThreeNumberIsLevelTwosInTheWindow()
        {
            ItemCatalogue catalogue = AssetDatabase.LoadAssetAtPath<GameplayConfig>("Assets/_Project/Design/Settings/GameplayConfig.asset").Items;
            foreach (ItemDefinition item in catalogue.Items)
                Assert.AreEqual(item.LevelValues[1], item.LevelValues[2], 1e-6f, item.name + ": the third number is unused, kept equal to the second");
        }

        // ---- round 3: Vampiric Rounds, Afterburner, the three pages ---------------------------------------

        [Test]
        public void AWeaponHitTheShooterSeesLandHealsThroughVampiricRounds()
        {
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(PlayerHealth), nameof(PlayerHealth.ApplyDamage), Of(typeof(ItemRules), nameof(ItemRules.LifestealCounts))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHealth), nameof(PlayerHealth.ApplyDamage), Of(typeof(CombatEvents), nameof(CombatEvents.RaiseWeaponHitSeen))));
            Assert.IsTrue(IlWiring.HandsOver(typeof(PlayerItems), "Start", Of(typeof(PlayerItems), "HandleWeaponHitSeen")));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "HandleWeaponHitSeen", Of(typeof(ItemRules), nameof(ItemRules.LifestealHeal))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "HandleWeaponHitSeen", Of(typeof(PlayerHealth), nameof(PlayerHealth.Heal))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHealth), nameof(PlayerHealth.Heal), Of(typeof(ItemRules), nameof(ItemRules.HealAfterWound))), "Deep Wounds cuts it");
        }

        [Test]
        public void TheShiftAbilityLightsTheAfterburnerAndItReachesTheFireRate()
        {
            Assert.IsTrue(IlWiring.HandsOver(typeof(PlayerItems), "Start", Of(typeof(PlayerItems), "HandleAbilityCast")));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(PlayerItems), "HandleAbilityCast", Of(typeof(ItemRules), nameof(ItemRules.AfterburnerTriggers))));
            Assert.IsTrue(IlWiring.Stores(typeof(PlayerItems), "HandleAbilityCast", typeof(PlayerItems).GetField("afterburnerLeft", Any)));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "PushEffects", typeof(PlayerItems).GetField("afterburnerLeft", Any)));
        }

        [Test]
        public void AThirdStrikeMarkReachesTheDamageTheVictimTakes()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), nameof(PlayerItems.StrikeMultiplierFrom), Of(typeof(ItemRules), nameof(ItemRules.VulnerableMultiplier))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), nameof(PlayerItems.AfterLandedHit), typeof(PlayerItems).GetField("strikeMarks", Any)));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHealth), "ApplyDamage", Of(typeof(PlayerItems), nameof(PlayerItems.StrikeMultiplierFrom))));
        }

        [Test]
        public void ExtraExhaustReachesTheHeatBar()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "PushEffects", Of(typeof(ItemRules), nameof(ItemRules.HeatMax))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerItems), "PushEffects", Of(typeof(PlayerOverheat), nameof(PlayerOverheat.SetMaxHeat))));
        }

        [Test]
        public void TheKitVersionUsesItsOwnShieldUpgrades()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHealth), "Awake", Of(typeof(ItemCatalogue), nameof(ItemCatalogue.ArmorFor))));
            Assert.IsTrue(IlWiring.Uses(typeof(LoadoutScreen), "Awake", Of(typeof(ItemCatalogue), nameof(ItemCatalogue.ArmorFor))));
        }

        [Test]
        public void TheItemsPageShowsOnePageAtATimeInItsColour()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(LoadoutScreen), nameof(LoadoutScreen.ShowItemPage), Of(typeof(ItemPages), nameof(ItemPages.OnPage))));
            Assert.IsTrue(IlWiring.Uses(typeof(LoadoutScreen), nameof(LoadoutScreen.ShowItemPage), Of(typeof(ItemPages), nameof(ItemPages.ShowsArmour))));
            Assert.IsTrue(IlWiring.Uses(typeof(LoadoutScreen), nameof(LoadoutScreen.ShowItemPage), Of(typeof(ItemPageMemory), nameof(ItemPageMemory.Remember))));
            Assert.IsTrue(IlWiring.Uses(typeof(LoadoutScreen), nameof(LoadoutScreen.ShowItemPage), Of(typeof(ShopItemLook), nameof(ShopItemLook.TabFill))));
            Assert.IsTrue(IlWiring.Uses(typeof(LoadoutScreen), "RefreshItems", Of(typeof(ShopItemLook), nameof(ShopItemLook.CardRim))));
            Assert.IsTrue(IlWiring.Uses(typeof(LoadoutScreen), "RefreshItems", Of(typeof(ShopItemLook), nameof(ShopItemLook.CardTitle))));
            Assert.IsTrue(IlWiring.Uses(typeof(LoadoutScreen), nameof(LoadoutScreen.ShowPage), Of(typeof(LoadoutScreen), nameof(LoadoutScreen.ShowItemPage))));
        }

        [Test]
        public void EveryLevelThreeLineSaysItIsLevelTwoInTheWindowPlusAPermanentPart()
        {
            ItemCatalogue catalogue = AssetDatabase.LoadAssetAtPath<GameplayConfig>("Assets/_Project/Design/Settings/GameplayConfig.asset").Items;
            foreach (ItemDefinition item in catalogue.Items)
            {
                StringAssert.StartsWith(item.LevelLine(2) + " in the window", item.LevelLine(3), item.name);
                StringAssert.Contains("outside it", item.LevelLine(3), item.name);
            }
        }

        [Test]
        public void ThePlayerCarriesItemsReadingTheSameConfig()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Design/Resources/Multiplayer Player.prefab");
            PlayerItems items = prefab.GetComponent<PlayerItems>();
            Assert.IsNotNull(items);
            var config = new SerializedObject(items).FindProperty("gameplayConfig").objectReferenceValue;
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<GameplayConfig>("Assets/_Project/Design/Settings/GameplayConfig.asset"), config);
        }
    }
}
