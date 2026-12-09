using UnityEngine;
using Overpower.Match;

namespace Overpower.UI
{
    /// <summary>
    /// The shop's "can this be picked right now" look, shared by every item and button: a refused one gets Loadout Shop Blocked Colour and muted
    /// text, and its picture is darkened (Loadout Icon Unavailable Tint). The colours are UiTheme's; this only says which one applies.
    /// </summary>
    public static class ShopItemLook
    {
        /// <summary>Fill of a labelled shop button (Reset Weapon, Reset Armor) under the gate's answer for it.</summary>
        public static Color ButtonFill(PurchaseBlock block, UiTheme theme) =>
            block != PurchaseBlock.None ? theme.loadoutShopBlockedColor : theme.barTrackColor;

        /// <summary>Text colour of a labelled shop button under the gate's answer for it.</summary>
        public static Color ButtonText(PurchaseBlock block, UiTheme theme) =>
            block != PurchaseBlock.None ? theme.mutedTextColor : theme.textColor;

        /// <summary>Tint on an item's picture: as drawn while it can be picked, darkened while it cannot.</summary>
        public static Color IconTint(bool unavailable, UiTheme theme) => unavailable ? theme.loadoutIconUnavailableTint : Color.white;

        /// <summary>An item page's colour: damage, durability or mobility.</summary>
        public static Color CategoryColour(Overpower.Combat.ItemCategory category, UiTheme theme) =>
            category == Overpower.Combat.ItemCategory.Durability ? theme.loadoutItemDurabilityColor
            : category == Overpower.Combat.ItemCategory.Mobility ? theme.loadoutItemMobilityColor
            : theme.loadoutItemDamageColor;

        /// <summary>An item card's rim: its page colour, full while carried, faint (Loadout Item Rim Idle Alpha) otherwise.</summary>
        public static Color CardRim(Overpower.Combat.ItemCategory category, bool carried, UiTheme theme)
        {
            Color colour = CategoryColour(category, theme);
            if (!carried)
                colour.a *= theme.loadoutItemRimIdleAlpha;
            return colour;
        }

        /// <summary>An item card's name: its page colour, greyed toward the muted text (Loadout Item Title Blocked Mix) while it cannot be picked.</summary>
        public static Color CardTitle(Overpower.Combat.ItemCategory category, bool unavailable, UiTheme theme) =>
            unavailable ? Color.Lerp(CategoryColour(category, theme), theme.mutedTextColor, theme.loadoutItemTitleBlockedMix) : CategoryColour(category, theme);

        /// <summary>An item page tab's fill: the lit one mixes in its page colour (Loadout Item Tab Active Mix), the others are the plain tab.</summary>
        public static Color TabFill(Overpower.Combat.ItemCategory category, bool active, UiTheme theme) =>
            active ? Color.Lerp(theme.loadoutTabInactiveColor, CategoryColour(category, theme), theme.loadoutItemTabActiveMix) : theme.loadoutTabInactiveColor;

        /// <summary>An item page tab's text: white on the lit tab, the page colour on the others.</summary>
        public static Color TabText(Overpower.Combat.ItemCategory category, bool active, UiTheme theme) =>
            active ? theme.textColor : CategoryColour(category, theme);
    }
}
