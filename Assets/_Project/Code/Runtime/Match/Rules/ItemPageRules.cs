using System.Collections.Generic;
using Overpower.Combat;
using Overpower.Data;

namespace Overpower.Match
{
    /// <summary>The items shop's three pages, one per item category, each in its own colour; the shield upgrades sit on the durability page.
    /// The carried row stays above every page, and the carry (three, any mix) does not depend on the page.</summary>
    public static class ItemPages
    {
        public static readonly IReadOnlyList<ItemCategory> Order = new[] { ItemCategory.Damage, ItemCategory.Durability, ItemCategory.Mobility };

        public static bool OnPage(ItemDefinition item, ItemCategory page) => item != null && item.Category == page;

        public static bool ShowsArmour(ItemCategory page) => page == ItemCategory.Durability;

        public static int CountOn(IReadOnlyList<ItemDefinition> items, ItemCategory page)
        {
            int count = 0;
            if (items != null)
                foreach (ItemDefinition item in items)
                    if (OnPage(item, page))
                        count++;
            return count;
        }
    }

    /// <summary>Which item page the shop reopens on, kept for the session as ShopPageMemory keeps the tab.</summary>
    public sealed class ItemPageMemory
    {
        public ItemCategory Last { get; private set; } = ItemCategory.Damage;

        public void Remember(ItemCategory page)
        {
            Last = System.Enum.IsDefined(typeof(ItemCategory), page) ? page : ItemCategory.Damage;
        }
    }
}
