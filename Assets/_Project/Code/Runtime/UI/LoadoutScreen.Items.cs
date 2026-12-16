using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Overpower.Combat;
using Overpower.Data;
using Overpower.Dominion;
using Overpower.Match;

namespace Overpower.UI
{
    /// <summary>
    /// The kit version's items page (card C2): the three carried slots, then three page tabs (damage, durability, mobility, each in its colour)
    /// and one card per item of the page shown, with its level and next price in the shop's card style; the durability page ends with the two
    /// armour upgrades as cards of the same style with Reset Armor (the kit version has no separate armour page).
    /// An item click buys the next level through the usual gate (gold, territory, out of combat in Conquest; a pick left in Dominion);
    /// PlayerItems applies it and tells everyone. An armour click is the armour page's own purchase (gold in Conquest; free within the round's
    /// allowance in Dominion, no pick spent). Built and refreshed here; the tabs and pages are on the other partials.
    /// </summary>
    public partial class LoadoutScreen
    {
        private PlayerItems items;
        private GameObject itemsPageRoot;
        private Image itemsTabImage;
        private TextMeshProUGUI itemPicksLabel;
        private int lastKnownItemsCode = int.MinValue;
        private bool armourOnItemsPage;
        private ItemCardUi absorbCard;
        private ItemCardUi rechargeCard;
        private TextMeshProUGUI armourLimitLabel;
        private static readonly ItemPageMemory itemPageMemory = new ItemPageMemory();
        private ItemCategory shownItemPage = ItemCategory.Damage;
        private readonly Dictionary<ItemCategory, Button> itemPageTabs = new Dictionary<ItemCategory, Button>();
        private readonly List<GameObject> itemsArmourParts = new List<GameObject>();

        /// <summary>The item page on screen (damage, durability or utility).</summary>
        public ItemCategory CurrentItemPage => shownItemPage;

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

            BuildItemPageTabs(block);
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

            if (!armourOnItemsPage)
                return;

            itemsArmourParts.Clear();
            GameObject armourGap = new GameObject("Armour Gap", typeof(RectTransform));
            armourGap.transform.SetParent(block, false);
            LayoutElement armourGapLe = armourGap.AddComponent<LayoutElement>();
            armourGapLe.preferredHeight = armourGapLe.minHeight = theme.loadoutSectionGap * 0.5f;

            GameObject armourHeader = new GameObject("Armour Header", typeof(RectTransform));
            armourHeader.transform.SetParent(block, false);
            HorizontalLayoutGroup armourHeaderLayout = armourHeader.AddComponent<HorizontalLayoutGroup>();
            armourHeaderLayout.childControlWidth = armourHeaderLayout.childControlHeight = true;
            armourHeaderLayout.childForceExpandWidth = armourHeaderLayout.childForceExpandHeight = false;
            AddSectionHeader(armourHeader.transform, theme.loadoutArmorHeadingText);
            armourLimitLabel = AddLabel(armourHeader.transform, "", theme.smallTextSize, FontStyles.Bold);
            armourLimitLabel.alignment = TextAlignmentOptions.MidlineRight;
            armourLimitLabel.color = theme.goldTextColor;
            armourLimitLabel.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            GameObject armourRow = new GameObject("Armour Cards", typeof(RectTransform));
            armourRow.transform.SetParent(block, false);
            HorizontalLayoutGroup armourLayout = armourRow.AddComponent<HorizontalLayoutGroup>();
            armourLayout.spacing = theme.loadoutNodeSpacing;
            armourLayout.childAlignment = TextAnchor.MiddleLeft;
            armourLayout.childControlWidth = armourLayout.childControlHeight = true;
            armourLayout.childForceExpandWidth = armourLayout.childForceExpandHeight = false;
            int absorbSteps = armorConfig != null ? Mathf.Max(0, armorConfig.AbsorbLevelCount - 1) : 0;
            int rechargeSteps = armorConfig != null ? Mathf.Max(0, armorConfig.RechargeLevelCount - 1) : 0;
            absorbCard = BuildCard(armourRow.transform, "Armour Card Absorb", theme.loadoutArmorAbsorbIcon, theme.loadoutArmorAbsorbTipName, absorbSteps,
                OnAbsorbClicked, "armor:absorb", () => ArmorPopUpText(true));
            rechargeCard = BuildCard(armourRow.transform, "Armour Card Recharge", theme.loadoutArmorRechargeIcon, theme.loadoutArmorRechargeTipName, rechargeSteps,
                OnRechargeClicked, "armor:recharge", () => ArmorPopUpText(false));
            foreach (ItemCardUi card in new[] { absorbCard, rechargeCard })
            {
                LayoutElement cardLe = card.outer.gameObject.AddComponent<LayoutElement>();
                cardLe.preferredWidth = cardLe.minWidth = theme.loadoutItemCardWidth;
                cardLe.preferredHeight = cardLe.minHeight = theme.loadoutItemCardHeight;
            }
            GameObject armourSpacer = new GameObject("Armour Spacer", typeof(RectTransform));
            armourSpacer.transform.SetParent(armourRow.transform, false);
            armourSpacer.AddComponent<LayoutElement>().flexibleWidth = 1f;
            Button resetArmorButton = AddButton(armourRow.transform, "Reset Armor", OnResetArmorClicked, theme.loadoutSmallButtonWidth, theme.loadoutSmallButtonHeight);
            resetArmorLabel = resetArmorButton.GetComponentInChildren<TextMeshProUGUI>();
            resetArmorImage = resetArmorButton.GetComponent<Image>();
            LayoutElement rowLe = armourRow.AddComponent<LayoutElement>();
            rowLe.preferredWidth = rowWidth;
            itemsArmourParts.Add(armourGap);
            itemsArmourParts.Add(armourHeader);
            itemsArmourParts.Add(armourRow);
        }

        private void BuildItemPageTabs(Transform parent)
        {
            GameObject row = new GameObject("Item Page Tabs", typeof(RectTransform));
            row.transform.SetParent(parent, false);
            HorizontalLayoutGroup layout = row.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = theme.loadoutNodeSpacing;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            row.AddComponent<LayoutElement>().flexibleWidth = 1f; // the full width of the block, so the tabs start at its left edge like the headings
            itemPageTabs.Clear();
            foreach (ItemCategory page in ItemPages.Order)
            {
                ItemCategory shown = page;
                itemPageTabs[page] = AddButton(row.transform, ItemPageTabText(page), () => ShowItemPage(shown), theme.loadoutTabWidth, theme.loadoutTabHeight);
            }
        }

        private string ItemPageTabText(ItemCategory page) =>
            page == ItemCategory.Durability ? theme.loadoutItemTabDurabilityText
            : page == ItemCategory.Utility ? theme.loadoutItemTabUtilityText
            : theme.loadoutItemTabDamageText;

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

        private ItemCardUi BuildItemCard(Transform parent, ItemDefinition item)
        {
            int id = item.Id;
            return BuildCard(parent, $"Item Card {id}", item.Icon, item.DisplayName, ItemRules.MaxLevel, () => OnItemCardClicked(id), "i:" + id,
                () => ItemPopUpText(id));
        }

        /// <summary>One card of the items page (an item or an armour path), the ability card's recipe (border, fill, picture, text) with one
        /// diamond per level along its right edge, level 1 at the bottom.</summary>
        private ItemCardUi BuildCard(Transform parent, string objectName, Sprite sprite, string title, int steps, UnityEngine.Events.UnityAction onClick,
            string popUpKey, System.Func<string> popUpText)
        {
            GameObject go = new GameObject(objectName, typeof(RectTransform));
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

            Image icon = AddCardIcon(innerGo.transform, sprite, theme.loadoutCardIconSize);
            TextMeshProUGUI label = AddLabel(innerGo.transform, title, theme.bodyTextSize, FontStyles.Normal);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            PlaceCardLabel(label, icon, theme.loadoutCardIconSize);
            // Room on the right for the steps.
            label.rectTransform.offsetMax = new Vector2(-(theme.loadoutArmorStepSize * 1.6f + theme.loadoutCardIconGap), 0f);

            var rings = new Image[steps];
            var fills = new Image[steps];
            float fillSide = Mathf.Max(0f, theme.loadoutArmorStepSize - 2f * theme.loadoutArmorStepLineWidth);
            float innerWidth = theme.loadoutItemCardWidth - 2f * b;
            float x = innerWidth - theme.loadoutCardIconGap - theme.loadoutArmorStepSize * 0.75f;
            float spacing = (theme.loadoutItemCardHeight - 2f * b) / (steps + 1);
            for (int i = 0; i < steps; i++)
            {
                // Level 1 at the bottom, the top level at the top: the steps climb as the card does.
                float y = (i - (steps - 1) * 0.5f) * spacing;
                Image ring = AddPathImage(innerGo.transform, "Step " + (i + 1), x, y, Vector2.one * theme.loadoutArmorStepSize, 45f);
                Image fill = AddPathImage(ring.transform, "Fill", 0f, 0f, Vector2.one * fillSide, 0f);
                fill.rectTransform.anchorMin = fill.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                rings[i] = ring;
                fills[i] = fill;
            }

            button.onClick.AddListener(onClick);
            AddPopUp(go, popUpKey, popUpText);

            return new ItemCardUi { outer = outer, inner = inner, icon = icon, label = label, stepRings = rings, stepFills = fills };
        }

        /// <summary>Shows one item page: its cards (and the armour on the durability page), its tab lit in its colour; remembered for the next open.
        /// The carried row and every price stay as they are: the carry does not depend on the page.</summary>
        public void ShowItemPage(ItemCategory page)
        {
            itemPageMemory.Remember(page);
            shownItemPage = itemPageMemory.Last;
            if (itemsPageRoot == null)
                return;
            ItemCatalogue catalogue = ItemsCatalogue;
            foreach (KeyValuePair<int, ItemCardUi> pair in itemCards)
                pair.Value.outer.gameObject.SetActive(ItemPages.OnPage(catalogue != null ? catalogue.Resolve(pair.Key) : null, shownItemPage));
            bool armour = armourOnItemsPage && ItemPages.ShowsArmour(shownItemPage);
            foreach (GameObject part in itemsArmourParts)
                part.SetActive(armour);
            foreach (KeyValuePair<ItemCategory, Button> pair in itemPageTabs)
            {
                bool lit = pair.Key == shownItemPage;
                pair.Value.GetComponent<Image>().color = ShopItemLook.TabFill(pair.Key, lit, theme);
                pair.Value.GetComponentInChildren<TextMeshProUGUI>().color = ShopItemLook.TabText(pair.Key, lit, theme);
            }
            HideTooltip();
        }

        // ---- buying -----------------------------------------------------------------------------------

        /// <summary>Item points still to spend this Dominion round (what the team's round-by-round placings gave, less the levels already bought);
        /// unlimited elsewhere (gold is the limit there).</summary>
        private int ItemPicksLeft(ShopContext ctx)
        {
            ItemCatalogue catalogue = ItemsCatalogue;
            DominionDirector director = DominionDirector.Instance;
            if (!ctx.IsDominion || catalogue == null || items == null || director == null)
                return int.MaxValue;
            return DominionItemPoints.Left(director.ItemPointsEarned(catalogue, ctx.Limits.Round), items.Carry.TotalLevels);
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
                    ? $"{Coloured(item.DisplayName, ShopItemLook.CategoryColour(item.Category, theme))}\n<size={theme.loadoutPriceLineSizePercent}%>{string.Format(CultureInfo.InvariantCulture, theme.loadoutItemLevelFormat, carry.LevelAt(i), ItemRules.MaxLevel)}</size>"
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
                bool unavailable = refused || buy == ItemBuy.SlotsFull;
                ui.label.text = $"{Coloured(item.DisplayName, ShopItemLook.CardTitle(item.Category, unavailable, theme))}\n<size={theme.loadoutPriceLineSizePercent}%>{levelLine} · {priceLine}</size>";
                ui.outer.color = ShopItemLook.CardRim(item.Category, level > 0, theme);
                ui.inner.color = unavailable ? theme.loadoutShopBlockedColor : theme.loadoutSelectableColor;
                ui.label.color = unavailable ? theme.mutedTextColor : theme.textColor;
                ui.icon.color = ShopItemLook.IconTint(unavailable, theme);

                ArmorStep[] steps = ArmorPathSteps.For(level, ItemRules.MaxLevel, offered ? System.Math.Min(ItemRules.MaxLevel, picksLeft) : 0);
                for (int i = 0; i < ui.stepRings.Length; i++)
                {
                    ArmorStep step = steps[i + 1]; // step 0 is "not carried", which has no diamond
                    ui.stepRings[i].color = ArmorPathSteps.Border(step, theme);
                    ui.stepFills[i].color = ArmorPathSteps.Fill(step, theme);
                }
            }
            lastKnownItemsCode = carry.Encode();
            RefreshItemsArmour(ctx, ArmorCapFor(ctx));
        }

        /// <summary>The armour cards: the same rule, price and Dominion allowance as the armour page (ArmorUpgradePath), drawn as item cards.</summary>
        private void RefreshItemsArmour(ShopContext ctx, int cap)
        {
            if (absorbCard == null || playerHealth == null || armorConfig == null)
                return;
            var path = new ArmorUpgradePath(armorConfig, playerHealth.AbsorbLevel, playerHealth.RechargeLevel, cap);
            int price = armorConfig.CostFor(playerHealth.AbsorbLevel + playerHealth.RechargeLevel);
            PurchaseBlock block = ctx.Check(price);
            string limit = ArmorLimitLabel.Text(path.TotalUpgrades, cap, theme.loadoutArmorUpgradeFormat,
                cap < armorConfig.MaxArmorUpgrades ? theme.loadoutArmorRoundMaxFormat : theme.loadoutArmorMaxFormat);
            armourLimitLabel.text = limit;
            int upgradesLeft = path.UpgradeLimit - path.TotalUpgrades;
            StyleArmourCard(absorbCard, theme.loadoutArmorAbsorbTipName, path.AbsorbLevel, armorConfig.AbsorbLevelCount - 1, path.CanUpgradeAbsorb,
                block, price, ctx, path.TotalUpgrades, cap, limit, upgradesLeft);
            StyleArmourCard(rechargeCard, theme.loadoutArmorRechargeTipName, path.RechargeLevel, armorConfig.RechargeLevelCount - 1, path.CanUpgradeRecharge,
                block, price, ctx, path.TotalUpgrades, cap, limit, upgradesLeft);
        }

        private void StyleArmourCard(ItemCardUi ui, string title, int level, int topLevel, bool canUpgrade, PurchaseBlock block, int price, ShopContext ctx,
            int bought, int cap, string limit, int upgradesLeft)
        {
            bool refused = canUpgrade && block != PurchaseBlock.None;
            string levelLine = string.Format(CultureInfo.InvariantCulture, theme.loadoutItemLevelFormat, level, topLevel);
            string status = canUpgrade ? ctx.PriceLine(price, block) : ArmorRowFull(bought, cap, limit);
            ui.label.text = $"{Coloured(title, ShopItemLook.CardTitle(ItemCategory.Durability, refused, theme))}\n<size={theme.loadoutPriceLineSizePercent}%>{levelLine} · {status}</size>";
            ui.outer.color = ShopItemLook.CardRim(ItemCategory.Durability, level > 0, theme);
            ui.inner.color = refused ? theme.loadoutShopBlockedColor : theme.loadoutSelectableColor;
            ui.label.color = refused ? theme.mutedTextColor : theme.textColor;
            ui.icon.color = ShopItemLook.IconTint(refused, theme);
            ArmorStep[] steps = ArmorPathSteps.For(level, topLevel, upgradesLeft);
            for (int i = 0; i < ui.stepRings.Length && i + 1 < steps.Length; i++)
            {
                ui.stepRings[i].color = ArmorPathSteps.Border(steps[i + 1], theme);
                ui.stepFills[i].color = ArmorPathSteps.Fill(steps[i + 1], theme);
            }
        }

        private static string Coloured(string text, Color colour) => $"<color=#{ColorUtility.ToHtmlStringRGBA(colour)}>{text}</color>";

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
