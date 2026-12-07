using System.Collections.Generic;
using NUnit.Framework;
using Overpower.Data;
using Overpower.UI;
using UnityEditor;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>
    /// Structure only: every item the shop and the HUD show has an icon to draw (without one the HUD falls back to the name and the shop card
    /// shows no picture), and no two of them share one. Which picture an item gets is a look, judged on a capture, not here.
    /// </summary>
    public class ItemIconAssetTests
    {
        [Test]
        public void EveryWeaponInTheCatalogueHasAnIcon()
        {
            var catalogue = AssetDatabase.LoadAssetAtPath<WeaponCatalogue>("Assets/_Project/Design/Weapons/WeaponCatalogue.asset");
            Assert.NotNull(catalogue, "WeaponCatalogue moved? Update the path.");
            var missing = new List<string>();
            foreach (WeaponDefinition weapon in catalogue.Weapons)
                if (weapon != null && weapon.Icon == null)
                    missing.Add(weapon.name);
            Assert.IsEmpty(missing, "Weapons with no icon: " + string.Join(", ", missing));
        }

        [Test]
        public void EveryShopAbilityInTheCatalogueHasAnIcon()
        {
            var catalogue = AssetDatabase.LoadAssetAtPath<AbilityCatalogue>("Assets/_Project/Design/Abilities/AbilityCatalogue.asset");
            Assert.NotNull(catalogue, "AbilityCatalogue moved? Update the path.");
            var missing = new List<string>();
            foreach (AbilityDefinition ability in catalogue.Abilities)
                if (ability != null && ability.Id < 900 && ability.Icon == null) // 9xx are the F1-only debug abilities, never in the shop
                    missing.Add(ability.name);
            Assert.IsEmpty(missing, "Abilities with no icon: " + string.Join(", ", missing));
        }

        [Test]
        public void NoTwoWeaponsOrShopAbilitiesShareAPicture()
        {
            var weapons = AssetDatabase.LoadAssetAtPath<WeaponCatalogue>("Assets/_Project/Design/Weapons/WeaponCatalogue.asset");
            var abilities = AssetDatabase.LoadAssetAtPath<AbilityCatalogue>("Assets/_Project/Design/Abilities/AbilityCatalogue.asset");
            Assert.NotNull(weapons, "WeaponCatalogue moved? Update the path.");
            Assert.NotNull(abilities, "AbilityCatalogue moved? Update the path.");
            var owners = new Dictionary<Sprite, (string Item, System.Type Kind)>();
            var shared = new List<string>();
            // kind: the same ability in another slot (Charlie's Shift Sonic Pulse is today's Pulse) wears its picture.
            void Add(string item, Sprite icon, System.Type kind)
            {
                if (icon == null) return; // a missing icon is the tests above
                if (owners.TryGetValue(icon, out var first)) { if (kind == null || first.Kind != kind) shared.Add($"{first.Item} and {item} ({icon.name})"); }
                else owners[icon] = (item, kind);
            }
            foreach (WeaponDefinition weapon in weapons.Weapons)
                if (weapon != null && weapon.SoldInShop) Add(weapon.name, weapon.Icon, null); // a kit-only weapon (Larry's Mark) is today's Mark and wears its picture
            foreach (AbilityDefinition ability in abilities.Abilities)
                if (ability != null && ability.Id < 900)
                    Add(ability.name, ability.Icon, ability.ModulePrefab != null ? ability.ModulePrefab.GetComponent<Overpower.Abilities.AbilityModule>()?.GetType() : null);
            Assert.IsEmpty(shared, "Items drawn with the same picture: " + string.Join(", ", shared));
        }

        [Test]
        public void BothArmourUpgradesHaveAnIconInTheTheme()
        {
            var theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/_Project/Design/Settings/UiTheme.asset");
            Assert.NotNull(theme, "UiTheme moved? Update the path.");
            Assert.NotNull(theme.loadoutArmorAbsorbIcon, "UiTheme: Loadout Armor Absorb Icon is empty.");
            Assert.NotNull(theme.loadoutArmorRechargeIcon, "UiTheme: Loadout Armor Recharge Icon is empty.");
        }
    }
}
