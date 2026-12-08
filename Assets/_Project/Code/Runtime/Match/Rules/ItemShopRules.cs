using Overpower.Combat;

namespace Overpower.Match
{
    /// <summary>
    /// The items page's decisions (card C2), apart from the screen: whether a card can be bought at all, what a Dominion pick needs, the price a
    /// card shows, and the number a purchase is logged under. Gold, territory and combat are the shop's usual gate (ShopContext).
    /// </summary>
    public static class ItemShopRules
    {
        /// <summary>A new item or its next level is on offer; slots full, top level or no such item are not.</summary>
        public static bool Offered(ItemBuy buy) => buy == ItemBuy.NewItem || buy == ItemBuy.NextLevel;

        /// <summary>Dominion has no gold: a pick needs a pick left. Conquest and the warm-up are never blocked by this.</summary>
        public static PurchaseBlock PickBlock(bool dominion, int picksLeft) =>
            dominion && picksLeft <= 0 ? PurchaseBlock.NoPicksLeft : PurchaseBlock.None;

        /// <summary>Gold for the next level, or 0 when nothing is on offer (Dominion's picks are free; the shop's context says so).</summary>
        public static int NextPrice(ItemBuy buy, int levelOwned, System.Collections.Generic.IReadOnlyList<int> bandPrices) =>
            Offered(buy) ? ItemRules.Price(levelOwned + 1, bandPrices) : 0;

        /// <summary>The `purchase` line's item number for an item: 1000 plus its number times 10 plus the level reached, clear of the armour numbers (1133 = Extra Plating level 3).</summary>
        public static int TelemetryId(int itemId, int level) => 1000 + itemId * 10 + level;
    }
}
