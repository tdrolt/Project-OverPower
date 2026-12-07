using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Overpower.Combat;
using Overpower.Data;
using Overpower.Match;

namespace Overpower.UI
{
    /// <summary>
    /// The kit version's items page (card C2): the three carried slots, then one card per item showing its level and next price, in the shop's
    /// card style. A click buys the next level through the usual gate (gold, territory, out of combat in Conquest; a pick left in Dominion);
    /// PlayerItems applies it and tells everyone. Built and refreshed here; the tabs and pages are on the other partials.
    /// </summary>
    public partial class LoadoutScreen
    {
        private PlayerItems items;
        private GameObject itemsPageRoot;
        private Image itemsTabImage;
        private TextMeshProUGUI itemPicksLabel;
        private int lastKnownItemsCode = int.MinValue;

        private sealed class ItemCardUi
        {
            public Image outer;
            public Image inner;
            public Image icon;
            public TextMeshProUGUI label;
            public Image[] stepRings;
            public Image[] stepFills;
        }

        private sealed class CarriedSlotUi
        {
            public Image inner;
            public Image icon;
            public TextMeshProUGUI label;
        }

        private readonly Dictionary<int, ItemCardUi> itemCards = new Dictionary<int, ItemCardUi>();
        private readonly List<CarriedSlotUi> carriedSlots = new List<CarriedSlotUi>();

        /// <summary>The kit version with an item catalogue: the shop has the items page.</summary>
        private bool SellsItems => items != null && items.ItemsOn;

        private ItemCatalogue ItemsCatalogue => items != null ? items.Catalogue : null;

        // ---- building ---------------------------------------------------------------------------------

        private void BuildItemsPage(Transform pages)
        {
            itemsPageRoot = BuildPage(pages, "Items Page");
            ItemCatalogue catalogue = ItemsCatalogue;
            if (catalogue == null)
                return;

            float rowWidth = theme.loadoutItemCardsPerRow * theme.loadoutItemCardWidth + (theme.loadoutItemCardsPerRow - 1) * theme.loadoutNodeSpacing;

            Transform block = BuildColumn(itemsPageRoot.transform, rowWidth).transform;
            block.name = "Items Block";

            GameObject headerRow = new GameObject("Carried Header", typeof(RectTransform));
            headerRow.transform.SetParent(block, false);
            HorizontalLayoutGroup headerLayout = headerRow.AddComponent<HorizontalLayoutGroup>();
            headerLayout.childControlWidth = headerLayout.childControlHeight = true;
            headerLayout.childForceExpandWidth = headerLayout.childForceExpandHeight = false;
            AddSectionHeader(headerRow.transform, theme.loadoutItemsCarriedHeadingText);
            itemPicksLabel = AddLabel(headerRow.transform, "", theme.smallTextSize, FontStyles.Bold);
            itemPicksLabel.alignment = TextAlignmentOptions.MidlineRight;
            itemPicksLabel.color = theme.goldTextColor;
            itemPicksLabel.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            GameObject carriedRow = new GameObject("Carried Slots", typeof(RectTransform));
            carriedRow.transform.SetParent(block, false);
            HorizontalLayoutGroup carriedLayout = carriedRow.AddComponent<HorizontalLayoutGroup>();
            carriedLayout.spacing = theme.loadoutNodeSpacing;
            carriedLayout.childAlignment = TextAnchor.MiddleLeft;
            carriedLayout.childControlWidth = carriedLayout.childControlHeight = true;
            carriedLayout.childForceExpandWidth = carriedLayout.childForceExpandHeight = false;
            carriedSlots.Clear();
            for (int i = 0; i < catalogue.MaxCarried; i++)
                carriedSlots.Add(BuildCarriedSlot(carriedRow.transform, i));

            GameObject gap = new GameObject("Items Gap", typeof(RectTransform));
            gap.transform.SetParent(block, false);
            LayoutElement gapLe = gap.AddComponent<LayoutElement>();
            gapLe.preferredHeight = gapLe.minHeight = theme.loadoutSectionGap * 0.5f;

            AddSectionHeader(block, theme.loadoutItemsHeadingText);

            GameObject grid = new GameObject("Item Grid", typeof(RectTransform));
            grid.transform.SetParent(block, false);
            LayoutElement gridLe = grid.AddComponent<LayoutElement>();
            gridLe.preferredWidth = rowWidth;
            GridLayoutGroup gridLayout = grid.AddComponent<GridLayoutGroup>();
            gridLayout.cellSize = new Vector2(theme.loadoutItemCardWidth, theme.loadoutItemCardHeight);
            gridLayout.spacing = new Vector2(theme.loadoutNodeSpacing, theme.loadoutNodeSpacing * 0.6f);
            gridLayout.childAlignment = TextAnchor.UpperLeft;
            gridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            gridLayout.constraintCount = theme.loadoutItemCardsPerRow;

            itemCards.Clear();
            foreach (ItemDefinition item in catalogue.Items)
                if (item != null)
                    itemCards[item.Id] = BuildItemCard(grid.transform, item);
        }

        private CarriedSlotUi BuildCarriedSlot(Transform parent, int index)
        {
            GameObject go = new GameObject("Carried Slot " + index, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = theme.loadoutItemCardWidth;
            le.preferredHeight = le.minHeight = theme.loadoutItemCardHeight * 0.8f;
            Image inner = go.AddComponent<Image>();
            inner.raycastTarget = false;
            inner.color = theme.loadoutPanelColor;
            Image icon = AddCardIcon(go.transform, null, theme.loadoutCardIconSize * 0.8f);
            TextMeshProUGUI label = AddLabel(go.transform, theme.loadoutItemEmptySlotText, theme.bodyTextSize, FontStyles.Normal);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            PlaceCardLabel(label, icon, theme.loadoutCardIconSize * 0.8f);
            return new CarriedSlotUi { inner = inner, icon = icon, label = label };
        }

        /// <summary>One item card, the ability card's recipe (border, fill, picture, text) with the three level steps of the armour paths along
        /// its right edge.</summary>
        private ItemCardUi BuildItemCard(Transform parent, ItemDefinition item)
        {
            GameObject go = new GameObject($"Item Card {item.Id}", typeof(RectTransform));
            go.transform.SetParent(parent, false);

            Image outer = go.AddComponent<Image>();
            outer.color = Color.clear;
            outer.raycastTarget = true;

            Button button = go.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = outer;
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            GameObject innerGo = new GameObject("Fill", typeof(RectTransform));
            innerGo.transform.SetParent(go.transform, false);
            RectTransform innerRt = innerGo.GetComponent<RectTransform>();
            innerRt.anchorMin = Vector2.zero;
            innerRt.anchorMax = Vector2.one;
            float b = theme.loadoutEquippedBorderWidth;
            innerRt.offsetMin = new Vector2(b, b);
            innerRt.offsetMax = new Vector2(-b, -b);
            Image inner = innerGo.AddComponent<Image>();
            inner.raycastTarget = false;

            Image icon = AddCardIcon(innerGo.transform, item.Icon, theme.loadoutCardIconSize);
            TextMeshProUGUI label = AddLabel(innerGo.transform, item.DisplayName, theme.bodyTextSize, FontStyles.Normal);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            PlaceCardLabel(label, icon, theme.loadoutCardIconSize);
            // Room on the right for the steps.
            label.rectTransform.offsetMax = new Vector2(-(theme.loadoutArmorStepSize * 1.6f + theme.loadoutCardIconGap), 0f);

            var rings = new Image[ItemRules.MaxLevel];
            var fills = new Image[ItemRules.MaxLevel];
            float fillSide = Mathf.Max(0f, theme.loadoutArmorStepSize - 2f * theme.loadoutArmorStepLineWidth);
            float innerWidth = theme.loadoutItemCardWidth - 2f * b;
            float x = innerWidth - theme.loadoutCardIconGap - theme.loadoutArmorStepSize * 0.75f;
            float spacing = (theme.loadoutItemCardHeight - 2f * b) / (ItemRules.MaxLevel + 1);
            for (int i = 0; i < ItemRules.MaxLevel; i++)
            {
                // Level 1 at the bottom, level 3 at the top: the steps climb as the item does.
                float y = (i - (ItemRules.MaxLevel - 1) * 0.5f) * spacing;
                Image ring = AddPathImage(innerGo.transform, "Step " + (i + 1), x, y, Vector2.one * theme.loadoutArmorStepSize, 45f);
                Image fill = AddPathImage(ring.transform, "Fill", 0f, 0f, Vector2.one * fillSide, 0f);
                fill.rectTransform.anchorMin = fill.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                rings[i] = ring;
                fills[i] = fill;
            }

            int id = item.Id;
            button.onClick.AddListener(() => OnItemCardClicked(id));
            AddPopUp(go, "i:" + id, () => ItemPopUpText(id));

            return new ItemCardUi { outer = outer, inner = inner, icon = icon, label = label, stepRings = rings, stepFills = fills };
        }

        // ---- buying -----------------------------------------------------------------------------------

        /// <summary>Picks still to make this Dominion round; unlimited elsewhere (gold is the limit there).</summary>
        private int ItemPicksLeft(ShopContext ctx)
        {
            ItemCatalogue catalogue = ItemsCatalogue;
            if (!ctx.IsDominion || catalogue == null || items == null)
                return int.MaxValue;
            return ItemRules.PicksLeft(ItemRules.PicksEarned(ctx.Limits.Round, catalogue.FirstPicks, catalogue.PicksPerBreak), items.Carry.TotalLevels);
        }

        private void OnItemCardClicked(int id)
        {
            ItemCatalogue catalogue = ItemsCatalogue;
            ItemDefinition item = catalogue != null ? catalogue.Resolve(id) : null;
            if (item == null)
                return;
            ItemBuy buy = items.CheckBuy(id);
            if (!ItemShopRules.Offered(buy))
                return;

            int level = items.Carry.LevelOf(id);
            int telemetryId = ItemShopRules.TelemetryId(id, level + 1);
            ShopContext ctx = CurrentShopContext();
            if (RefuseIfClosed(ctx, telemetryId) || RefuseIf(ctx, ItemShopRules.PickBlock(ctx.IsDominion, ItemPicksLeft(ctx)), telemetryId))
                return;

            int price = ItemShopRules.NextPrice(buy, level, catalogue.PricesFor(item.Band));
            bool free = ctx.IsFree;
            int chargedPrice = 0;
            if (!free)
            {
                PurchaseBlock block = ctx.Check(price);
                if (block != PurchaseBlock.None)
                {
                    ShowBlockedReason(ctx, block, price, telemetryId);
                    return;
                }
                if (goldWallet == null || !goldWallet.TrySpend(price))
                    return;
                chargedPrice = price;
            }

            int reached = items.Buy(id);
            Purchased?.Invoke(PurchaseCategory.Item, ItemShopRules.TelemetryId(id, reached), chargedPrice, goldWallet != null ? goldWallet.Balance : 0, free);
            Refresh();
        }

        // ---- repainting -------------------------------------------------------------------------------

        private void RefreshItems(ShopContext ctx)
        {
            ItemCatalogue catalogue = ItemsCatalogue;
            if (catalogue == null || items == null)
                return;
            ItemLoadout carry = items.Carry;
            int picksLeft = ItemPicksLeft(ctx);

            if (itemPicksLabel != null)
                itemPicksLabel.text = ctx.IsDominion ? string.Format(CultureInfo.InvariantCulture, theme.loadoutItemPicksFormat, picksLeft) : "";

            for (int i = 0; i < carriedSlots.Count; i++)
            {
                CarriedSlotUi slot = carriedSlots[i];
                ItemDefinition item = catalogue.Resolve(carry.IdAt(i));
                slot.icon.sprite = item != null ? item.Icon : null;
                slot.icon.enabled = item != null && item.Icon != null;
                slot.label.text = item != null
                    ? $"{item.DisplayName}\n<size={theme.loadoutPriceLineSizePercent}%>{string.Format(CultureInfo.InvariantCulture, theme.loadoutItemLevelFormat, carry.LevelAt(i), ItemRules.MaxLevel)}</size>"
                    : theme.loadoutItemEmptySlotText;
                slot.label.color = item != null ? theme.textColor : theme.mutedTextColor;
                PlaceCardLabel(slot.label, slot.icon, theme.loadoutCardIconSize * 0.8f);
            }

            foreach (KeyValuePair<int, ItemCardUi> pair in itemCards)
            {
                ItemDefinition item = catalogue.Resolve(pair.Key);
                if (item == null)
                    continue;
                ItemCardUi ui = pair.Value;
                int level = carry.LevelOf(item.Id);
                ItemBuy buy = items.CheckBuy(item.Id);
                bool offered = ItemShopRules.Offered(buy);
                int price = ItemShopRules.NextPrice(buy, level, catalogue.PricesFor(item.Band));
                PurchaseBlock block = offered ? ctx.Check(price, ItemShopRules.PickBlock(ctx.IsDominion, picksLeft)) : PurchaseBlock.None;
                bool refused = offered && block != PurchaseBlock.None;

                string levelLine = level > 0
                    ? string.Format(CultureInfo.InvariantCulture, theme.loadoutItemLevelFormat, level, ItemRules.MaxLevel)
                    : theme.loadoutItemNotCarriedText;
                string priceLine = buy == ItemBuy.TopLevel ? theme.loadoutItemTopLevelText
                    : buy == ItemBuy.SlotsFull ? theme.loadoutItemSlotsFullText
                    : block == PurchaseBlock.NoPicksLeft ? ctx.ReasonText(block, price)
                    : ctx.PriceLine(price, block);
                ui.label.text = $"{item.DisplayName}\n<size={theme.loadoutPriceLineSizePercent}%>{levelLine} · {priceLine}</size>";
                ui.outer.color = level > 0 ? theme.highlightColor : Color.clear;
                ui.inner.color = refused || buy == ItemBuy.SlotsFull ? theme.loadoutShopBlockedColor : theme.loadoutSelectableColor;
                ui.label.color = refused || buy == ItemBuy.SlotsFull ? theme.mutedTextColor : theme.textColor;
                ui.icon.color = ShopItemLook.IconTint(refused || buy == ItemBuy.SlotsFull, theme);

                ArmorStep[] steps = ArmorPathSteps.For(level, ItemRules.MaxLevel, offered ? System.Math.Min(ItemRules.MaxLevel, picksLeft) : 0);
                for (int i = 0; i < ui.stepRings.Length; i++)
                {
                    ArmorStep step = steps[i + 1]; // step 0 is "not carried", which has no diamond
                    ui.stepRings[i].color = ArmorPathSteps.Border(step, theme);
                    ui.stepFills[i].color = ArmorPathSteps.Fill(step, theme);
                }
            }
            lastKnownItemsCode = carry.Encode();
        }

        /// <summary>The card's pop-up: what the item does, each level's number with the one carried marked, and the next price.</summary>
        private string ItemPopUpText(int id)
        {
            ItemCatalogue catalogue = ItemsCatalogue;
            ItemDefinition item = catalogue != null ? catalogue.Resolve(id) : null;
            if (item == null || items == null)
                return "";
            int level = items.Carry.LevelOf(id);
            ShopContext ctx = CurrentShopContext();
            ItemBuy buy = items.CheckBuy(id);
            int price = ItemShopRules.NextPrice(buy, level, catalogue.PricesFor(item.Band));
            var lines = new string[ItemRules.MaxLevel + 2];
            for (int i = 1; i <= ItemRules.MaxLevel; i++)
                lines[i - 1] = (i == level ? "▶ " : "") + $"Level {i}: {item.LevelLine(i)}";
            lines[ItemRules.MaxLevel] = item.Band == ItemBand.Heavy ? "Heavy item" : "Light item";
            lines[ItemRules.MaxLevel + 1] = buy == ItemBuy.TopLevel ? theme.loadoutItemTopLevelText
                : buy == ItemBuy.SlotsFull ? theme.loadoutItemSlotsFullText
                : "Next level: " + ctx.PriceLine(price, ctx.Check(price));
            return PopUpText(item.DisplayName, item.Description, ShopNumberFormat.Lines(lines));
        }
    }
}
