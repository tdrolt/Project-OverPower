using System.Collections.Generic;
using NUnit.Framework;
using Overpower.Combat;
using Overpower.Data;
using Overpower.Match;
using Overpower.UI;
using UnityEditor;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>The items shop in three pages (damage, durability, mobility): which cards and whether the armour show on a page, the page the
    /// shop reopens on, and each page's colour on its tab, card rims and names. Structure of the real catalogue only, never its numbers.</summary>
    public class ItemPageTests
    {
        private readonly List<Object> made = new List<Object>();

        [TearDown]
        public void Clean()
        {
            foreach (Object o in made)
                Object.DestroyImmediate(o);
            made.Clear();
        }

        private ItemDefinition Item(ItemEffect effect, ItemCategory category)
        {
            var item = ScriptableObject.CreateInstance<ItemDefinition>();
            made.Add(item);
            var so = new SerializedObject(item);
            so.FindProperty("effect").intValue = (int)effect;
            so.FindProperty("category").intValue = (int)category;
            so.ApplyModifiedPropertiesWithoutUndo();
            return item;
        }

        private UiTheme Theme()
        {
            var theme = ScriptableObject.CreateInstance<UiTheme>();
            made.Add(theme);
            theme.loadoutItemDamageColor = new Color(0.9f, 0.3f, 0.3f, 1f);
            theme.loadoutItemDurabilityColor = new Color(0.4f, 0.8f, 0.25f, 1f);
            theme.loadoutItemMobilityColor = new Color(0.3f, 0.65f, 1f, 1f);
            theme.loadoutItemRimIdleAlpha = 0.4f;
            theme.loadoutItemTabActiveMix = 0.5f;
            theme.loadoutTabInactiveColor = new Color(0.1f, 0.1f, 0.1f, 1f);
            theme.loadoutIconUnavailableTint = new Color(1f, 1f, 1f, 0.25f);
            theme.textColor = Color.white;
            theme.mutedTextColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            theme.loadoutItemTitleBlockedMix = 0.5f;
            return theme;
        }

        [Test]
        public void ThePagesAreDamageDurabilityMobilityInThatOrder()
        {
            CollectionAssert.AreEqual(new[] { ItemCategory.Damage, ItemCategory.Durability, ItemCategory.Mobility }, ItemPages.Order);
        }

        [Test]
        public void APageShowsOnlyItsOwnItems()
        {
            ItemDefinition breaker = Item(ItemEffect.ArmourBreaker, ItemCategory.Damage);
            ItemDefinition plating = Item(ItemEffect.Plating, ItemCategory.Durability);
            ItemDefinition trackstar = Item(ItemEffect.Runner, ItemCategory.Mobility);
            Assert.IsTrue(ItemPages.OnPage(breaker, ItemCategory.Damage));
            Assert.IsFalse(ItemPages.OnPage(breaker, ItemCategory.Durability));
            Assert.IsTrue(ItemPages.OnPage(plating, ItemCategory.Durability));
            Assert.IsTrue(ItemPages.OnPage(trackstar, ItemCategory.Mobility));
            Assert.IsFalse(ItemPages.OnPage(trackstar, ItemCategory.Damage));
            Assert.IsFalse(ItemPages.OnPage(null, ItemCategory.Damage));
            var all = new List<ItemDefinition> { breaker, plating, trackstar, Item(ItemEffect.Momentum, ItemCategory.Mobility) };
            Assert.AreEqual(1, ItemPages.CountOn(all, ItemCategory.Damage));
            Assert.AreEqual(2, ItemPages.CountOn(all, ItemCategory.Mobility));
        }

        [Test]
        public void TheArmourUpgradesAreOnTheDurabilityPageOnly()
        {
            Assert.IsTrue(ItemPages.ShowsArmour(ItemCategory.Durability));
            Assert.IsFalse(ItemPages.ShowsArmour(ItemCategory.Damage));
            Assert.IsFalse(ItemPages.ShowsArmour(ItemCategory.Mobility));
        }

        [Test]
        public void TheShopReopensOnTheLastItemPageAndStartsOnDamage()
        {
            var memory = new ItemPageMemory();
            Assert.AreEqual(ItemCategory.Damage, memory.Last);
            memory.Remember(ItemCategory.Mobility);
            Assert.AreEqual(ItemCategory.Mobility, memory.Last);
            memory.Remember((ItemCategory)42);
            Assert.AreEqual(ItemCategory.Damage, memory.Last, "an impossible page falls back to the first");
        }

        [Test]
        public void EachPageHasItsOwnColour()
        {
            UiTheme theme = Theme();
            Assert.AreEqual(theme.loadoutItemDamageColor, ShopItemLook.CategoryColour(ItemCategory.Damage, theme));
            Assert.AreEqual(theme.loadoutItemDurabilityColor, ShopItemLook.CategoryColour(ItemCategory.Durability, theme));
            Assert.AreEqual(theme.loadoutItemMobilityColor, ShopItemLook.CategoryColour(ItemCategory.Mobility, theme));
        }

        [Test]
        public void ACardsRimIsItsColourFullWhenCarriedAndFaintOtherwise()
        {
            UiTheme theme = Theme();
            Assert.AreEqual(theme.loadoutItemMobilityColor, ShopItemLook.CardRim(ItemCategory.Mobility, true, theme));
            Color idle = ShopItemLook.CardRim(ItemCategory.Mobility, false, theme);
            Assert.AreEqual(0.4f, idle.a, 1e-5f);
            Assert.AreEqual(theme.loadoutItemMobilityColor.b, idle.b, 1e-5f);
        }

        [Test]
        public void ACardsNameIsItsColourAndGreysTowardTheMutedTextWhenItCannotBePicked()
        {
            UiTheme theme = Theme();
            Assert.AreEqual(theme.loadoutItemDamageColor, ShopItemLook.CardTitle(ItemCategory.Damage, false, theme));
            Color greyed = ShopItemLook.CardTitle(ItemCategory.Damage, true, theme);
            Assert.AreEqual(Color.Lerp(theme.loadoutItemDamageColor, theme.mutedTextColor, 0.5f), greyed);
            Assert.AreEqual(1f, greyed.a, 1e-5f, "still readable on the blocked card");
        }

        [Test]
        public void TheLitTabIsFilledWithItsColourAndTheOthersNameItInTheirText()
        {
            UiTheme theme = Theme();
            Color lit = ShopItemLook.TabFill(ItemCategory.Durability, true, theme);
            Assert.AreEqual(Color.Lerp(theme.loadoutTabInactiveColor, theme.loadoutItemDurabilityColor, 0.5f), lit);
            Assert.AreEqual(theme.loadoutTabInactiveColor, ShopItemLook.TabFill(ItemCategory.Durability, false, theme));
            Assert.AreEqual(theme.textColor, ShopItemLook.TabText(ItemCategory.Durability, true, theme));
            Assert.AreEqual(theme.loadoutItemDurabilityColor, ShopItemLook.TabText(ItemCategory.Durability, false, theme));
        }

        // ---- the real catalogue ------------------------------------------------------------------------------

        [Test]
        public void EveryPageOfTheRealCatalogueHasItemsAndFitsTwoRows()
        {
            ItemCatalogue catalogue = AssetDatabase.LoadAssetAtPath<GameplayConfig>("Assets/_Project/Design/Settings/GameplayConfig.asset").Items;
            var theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/_Project/Design/Settings/UiTheme.asset");
            int total = 0;
            foreach (ItemCategory page in ItemPages.Order)
            {
                int count = ItemPages.CountOn(catalogue.Items, page);
                Assert.Greater(count, 0, page + " page is empty");
                Assert.LessOrEqual(count, 2 * theme.loadoutItemCardsPerRow, page + " page needs a third row of cards");
                total += count;
            }
            Assert.AreEqual(catalogue.Items.Count, total, "every item is on exactly one page");
        }
    }
}
