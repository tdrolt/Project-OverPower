using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Overpower.Data;

namespace Overpower.UI
{
    /// <summary>
    /// The OverPower key on the local HUD (card C1): a smaller X slot beside the ability slots (UiTheme > Over Power Key Slot Scale) that fills back up over the cooldown, glows and empties
    /// over the window, with a pip per carried item; and a rim round the whole screen while the window is open, breathing, then flashing in
    /// the end warning. Only in the kit version with items (PlayerItems.ItemsOn).
    /// </summary>
    public partial class PlayerHud
    {
        private PlayerItems items;
        private SlotUi keySlotUi;
        private GameObject rimRoot;
        private Image[] rimInner;
        private Image[] rimOuter;
        private int lastKeyItemCount = -1;
        private string lastKeyText;
        private string lastKeyReason;

        private void BuildOverPowerKey(Transform slotsRow, Transform canvas)
        {
            ItemCatalogue catalogue = items != null ? items.Catalogue : null;
            if (catalogue == null)
                return;

            // Beside the row, not in it: the row's width is the bars' width (its tooltips keep the two equal), so the X slot hangs off its right,
            // smaller than the ability slots and centred on the row.
            keySlotUi = BuildSlot(slotsRow, "X", withCooldown: true, isUltimate: true);
            RectTransform slotRt = keySlotUi.icon.transform.parent.parent.parent as RectTransform;
            LayoutElement le = slotRt.GetComponent<LayoutElement>();
            le.ignoreLayout = true;
            slotRt.anchorMin = slotRt.anchorMax = new Vector2(1f, 0.5f);
            slotRt.pivot = new Vector2(0f, 0.5f);
            slotRt.anchoredPosition = new Vector2(theme.hudSlotSpacing * 2f, 0f);
            slotRt.sizeDelta = new Vector2(theme.slotWidth, theme.slotIconBoxHeight + theme.slotCooldownAreaHeight);
            slotRt.localScale = new Vector3(theme.overPowerKeySlotScale, theme.overPowerKeySlotScale, 1f);
            ApplyIconOrFallback(keySlotUi, catalogue.KeyIcon, "OverPower");
            keySlotUi.ultimateChargeFill.color = catalogue.RimColour;

            rimRoot = new GameObject("OverPower Rim", typeof(RectTransform));
            rimRoot.transform.SetParent(canvas, false);
            rimRoot.transform.SetAsFirstSibling(); // under the HUD's own bars and slots
            RectTransform rimRt = (RectTransform)rimRoot.transform;
            rimRt.anchorMin = Vector2.zero;
            rimRt.anchorMax = Vector2.one;
            rimRt.offsetMin = rimRt.offsetMax = Vector2.zero;
            // Two bands per edge, a wide faint one and the bright edge itself, so the rim reads as a glow rather than a hard frame.
            rimOuter = BuildRimEdges(rimRoot.transform, "Glow", catalogue.RimWidth * 2.5f);
            rimInner = BuildRimEdges(rimRoot.transform, "Edge", catalogue.RimWidth);
            rimRoot.SetActive(false);
        }

        private Image[] BuildRimEdges(Transform parent, string name, float width)
        {
            return new[]
            {
                BuildFrameStrip(parent, name + " Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, width)),
                BuildFrameStrip(parent, name + " Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, width)),
                BuildFrameStrip(parent, name + " Left", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(width, -2f * width)),
                BuildFrameStrip(parent, name + " Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(width, -2f * width)),
            };
        }

        /// <summary>True while the rim is on screen, for checks.</summary>
        public bool OverPowerRimShown => rimRoot != null && rimRoot.activeSelf;

        private void UpdateOverPowerKey()
        {
            if (keySlotUi == null || items == null)
                return;
            ItemCatalogue catalogue = items.Catalogue;
            if (catalogue == null)
                return;

            bool open = items.WindowOpen;
            bool warning = items.InEndWarning;
            int carried = items.Carry.Count;

            if (carried != lastKeyItemCount)
            {
                SetPips(keySlotUi, carried, catalogue.MaxCarried, false);
                lastKeyItemCount = carried;
            }

            keySlotUi.cooldownCover.fillAmount = open ? 0f : items.CooldownFraction;
            keySlotUi.ultimateChargeFill.fillAmount = open ? items.WindowFraction : 0f;
            keySlotUi.ultimateChargeFill.color = warning ? catalogue.RimWarningColour : catalogue.RimColour;

            bool stunned = statusEffects != null && statusEffects.IsStunned && catalogue.StunBlocksKey;
            bool usable = items.KeyReady && (carried > 0 || !catalogue.NeedsAnItem) && !stunned;
            keySlotUi.background.color = open ? theme.slotActiveGlowColor : usable ? theme.slotReadyColor : theme.slotBlockedColor;

            string text = open ? $"{theme.overPowerKeyOnText} {Mathf.CeilToInt(items.WindowLeft).ToString(CultureInfo.InvariantCulture)}"
                : carried == 0 && catalogue.NeedsAnItem ? theme.overPowerKeyNoItemsText
                : items.KeyReady ? theme.ultimateReadyText : "";
            if (text != lastKeyText)
            {
                keySlotUi.readyLabel.gameObject.SetActive(text.Length > 0);
                keySlotUi.readyLabel.text = text;
                lastKeyText = text;
            }
            string reason = open || items.KeyReady ? (stunned && !open ? "stunned" : "")
                : $"{Mathf.CeilToInt(items.CooldownLeft).ToString(CultureInfo.InvariantCulture)}s";
            if (reason != lastKeyReason)
            {
                keySlotUi.blockReasonText.text = reason;
                lastKeyReason = reason;
            }
            keySlotUi.fallbackNameText.enabled = !keySlotUi.readyLabel.gameObject.activeSelf && !keySlotUi.icon.enabled;

            if (rimRoot.activeSelf != open)
                rimRoot.SetActive(open);
            if (!open)
                return;
            float hz = warning ? catalogue.WarningPulsesPerSecond : catalogue.RimPulsesPerSecond;
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * hz * Mathf.PI * 2f);
            Color colour = warning ? catalogue.RimWarningColour : catalogue.RimColour;
            Color edge = colour;
            edge.a = colour.a * (0.6f + 0.4f * wave);
            Color glow = colour;
            glow.a = colour.a * (0.15f + 0.2f * wave);
            foreach (Image strip in rimInner)
                strip.color = edge;
            foreach (Image strip in rimOuter)
                strip.color = glow;
        }
    }
}
