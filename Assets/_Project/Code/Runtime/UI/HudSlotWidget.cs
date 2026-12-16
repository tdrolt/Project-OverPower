using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Overpower.UI
{
    /// <summary>Makes one HUD text (the HUD's outlined, shadowed look). PlayerHud hands out its own through NewHudLabel.</summary>
    public delegate TextMeshProUGUI HudLabelFactory(Transform parent, string text, float size, FontStyles style);

    /// <summary>The tint target for one slot's border: four thin Image strips, one per edge (a translucent Image over the whole slot would read as a solid box).</summary>
    internal sealed class SlotFrame
    {
        private readonly Image top, bottom, left, right;

        public SlotFrame(Image top, Image bottom, Image left, Image right)
        {
            this.top = top;
            this.bottom = bottom;
            this.left = left;
            this.right = right;
        }

        public Color color
        {
            get => top.color;
            set
            {
                top.color = value;
                bottom.color = value;
                left.color = value;
                right.color = value;
            }
        }
    }

    /// <summary>How a slot reads at a glance: ready (dark rim), blocked (grey rim), active (glowing rim).</summary>
    public enum HudSlotState { Ready, Blocked, Active }

    /// <summary>
    /// One slot of the in-match HUD: a square (the weapon, RMB, Shift and X slots) or the round ultimate. Built by BuildSquare / BuildDial;
    /// PlayerHud drives the parts (cooldown cover, pips, charge ring, reason words). Anything else that wants a slot, for instance Tommy's
    /// element picker, only needs the simple API at the bottom: SetKeyIcon, SetIconOrName, SetState, SetReason, SetPickerOverlay.
    /// </summary>
    public sealed class HudSlotWidget
    {
        /// <summary>The slot's root; its size is the slot's size, so a layout group places it like any child.</summary>
        public RectTransform Root;

        internal SlotFrame background;
        internal Image icon;
        internal TextMeshProUGUI fallbackNameText;
        internal Image cooldownCover;
        internal Transform pipRow;
        internal readonly List<Image> pips = new List<Image>();
        internal readonly List<GameObject> pipRoots = new List<GameObject>();
        internal TextMeshProUGUI blockReasonText;
        internal Image ultimateChargeFill;
        internal TextMeshProUGUI readyLabel;
        internal Image groundedChain;
        internal Image heldClamp;
        internal Image keyIcon;
        internal Image pickerWash;
        internal TextMeshProUGUI pickerLabel;
        private UiTheme theme;

        // ---- the simple API ---------------------------------------------------------------------------------------

        /// <summary>Shows a key picture (mouse buttons, Shift, Space, X, R) in the slot's corner.</summary>
        public void SetKeyIcon(KeyIconKind kind)
        {
            keyIcon.sprite = KeyIconSprites.For(kind, theme);
            float height = keyIcon.rectTransform.sizeDelta.y;
            keyIcon.rectTransform.sizeDelta = new Vector2(height * KeyIconSprites.Aspect(kind), height);
            keyIcon.enabled = true;
        }

        /// <summary>Shows the picture, or the name in words when there is no picture.</summary>
        public void SetIconOrName(Sprite sprite, string displayName)
        {
            if (sprite != null)
            {
                icon.sprite = sprite;
                icon.enabled = true;
                fallbackNameText.enabled = false;
                fallbackNameText.text = "";
            }
            else
            {
                icon.enabled = false;
                fallbackNameText.enabled = true;
                fallbackNameText.text = string.IsNullOrEmpty(displayName) ? "" : displayName;
            }
        }

        public void SetState(HudSlotState state)
        {
            background.color = state == HudSlotState.Active ? theme.slotActiveGlowColor : state == HudSlotState.Blocked ? theme.slotBlockedColor : theme.slotReadyColor;
        }

        /// <summary>The short words on the slot ("not ready", "stunned"); empty hides them.</summary>
        public void SetReason(string words)
        {
            if (blockReasonText != null && blockReasonText.text != words) blockReasonText.text = words;
        }

        /// <summary>Lays a colour wash and a word over the slot (an alternative the slot offers right now), optionally with its own picture. Off removes both;
        /// the caller then puts the slot's usual picture back with SetIconOrName.</summary>
        public void SetPickerOverlay(bool on, string label, Sprite pictureOrNull, Color wash)
        {
            pickerWash.enabled = on;
            pickerLabel.gameObject.SetActive(on);
            // The slot's own "not ready" words would sit over the picker's choice.
            if (blockReasonText != null)
                blockReasonText.gameObject.SetActive(!on);
            if (!on) return;
            pickerWash.color = new Color(wash.r, wash.g, wash.b, 0.42f);
            pickerLabel.text = label ?? "";
            if (pictureOrNull != null)
            {
                icon.sprite = pictureOrNull;
                icon.enabled = true;
                fallbackNameText.enabled = false;
            }
        }

        // ---- building ---------------------------------------------------------------------------------------------

        internal static Image FrameStrip(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 sizeDelta)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = sizeDelta;
            Image image = go.AddComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        private static RectTransform Child(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Stretch(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = min;
            rt.offsetMax = max;
        }

        private static Image FilledImage(Transform parent, string name, Sprite sprite, Color colour, Image.FillMethod method)
        {
            RectTransform rt = Child(parent, name);
            Stretch(rt, Vector2.zero, Vector2.zero);
            Image image = rt.gameObject.AddComponent<Image>();
            image.color = colour;
            image.sprite = sprite; // before the type, or a filled Image ignores its fill amount
            image.type = Image.Type.Filled;
            image.fillMethod = method;
            image.fillAmount = 0f;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>A square slot: size x size, plus a pip row under it when it has charges. withCooldown adds the recharge sweep, the pips and the
        /// "not ready" words; chargeFill adds the vertical charge fill and the READY words (the X slot's window).</summary>
        public static HudSlotWidget BuildSquare(Transform parent, UiTheme theme, HudLabelFactory label, KeyIconKind key, float size, bool withCooldown, bool chargeFill)
        {
            var w = new HudSlotWidget { theme = theme };
            float pipsHeight = withCooldown ? 2f + theme.hudPipRowHeight : 0f;

            var go = new GameObject("Slot " + key, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            w.Root = (RectTransform)go.transform;
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredWidth = size;
            le.preferredHeight = size + pipsHeight;

            RectTransform box = Child(go.transform, "Icon Box");
            box.anchorMin = new Vector2(0f, 1f);
            box.anchorMax = new Vector2(1f, 1f);
            box.pivot = new Vector2(0.5f, 1f);
            box.anchoredPosition = Vector2.zero;
            box.sizeDelta = new Vector2(0f, size);

            float b = theme.slotBorderWidth;
            Image top = FrameStrip(box, "Frame Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, b));
            Image bottom = FrameStrip(box, "Frame Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, b));
            Image left = FrameStrip(box, "Frame Left", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(b, -2f * b));
            Image right = FrameStrip(box, "Frame Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(b, -2f * b));
            w.background = new SlotFrame(top, bottom, left, right) { color = theme.slotReadyColor };

            RectTransform fillRt = Child(box, "Slot Fill");
            Stretch(fillRt, new Vector2(b, b), new Vector2(-b, -b));
            Image fill = fillRt.gameObject.AddComponent<Image>();
            fill.color = theme.slotFillColor;
            fill.raycastTarget = false;

            RectTransform iconRt = Child(box, "Icon");
            Stretch(iconRt, new Vector2(6f, 6f), new Vector2(-6f, -6f));
            w.icon = iconRt.gameObject.AddComponent<Image>();
            w.icon.preserveAspect = true;
            w.icon.raycastTarget = false;
            w.icon.enabled = false;

            w.fallbackNameText = label(box, "", theme.hudSlotNameSize, FontStyles.Normal);
            Stretch(w.fallbackNameText.rectTransform, new Vector2(3f, 3f), new Vector2(-3f, -3f));
            w.fallbackNameText.enableWordWrapping = true;
            w.fallbackNameText.alignment = TextAlignmentOptions.Center;

            if (withCooldown)
            {
                w.cooldownCover = FilledImage(box, "Cooldown Cover", theme.barSprite, theme.cooldownCoverColor, Image.FillMethod.Vertical);
                Stretch(w.cooldownCover.rectTransform, new Vector2(b, b), new Vector2(-b, -b));
                w.cooldownCover.fillOrigin = (int)Image.OriginVertical.Bottom;

                RectTransform chainRt = Child(box, "Grounded Chain");
                Stretch(chainRt, new Vector2(b, b), new Vector2(-b, -b));
                w.groundedChain = chainRt.gameObject.AddComponent<Image>();
                w.groundedChain.sprite = theme.groundedChainIcon;
                w.groundedChain.color = theme.groundedChainColor;
                w.groundedChain.preserveAspect = true;
                w.groundedChain.raycastTarget = false;
                w.groundedChain.enabled = false;

                RectTransform clampRt = Child(box, "Held Clamp");
                Stretch(clampRt, new Vector2(b, b), new Vector2(-b, -b));
                w.heldClamp = clampRt.gameObject.AddComponent<Image>();
                w.heldClamp.sprite = theme.heldClampIcon;
                w.heldClamp.color = theme.heldClampColor;
                w.heldClamp.preserveAspect = true;
                w.heldClamp.raycastTarget = false;
                w.heldClamp.enabled = false;

                RectTransform pipsRt = Child(go.transform, "Pips");
                pipsRt.anchorMin = new Vector2(0f, 1f);
                pipsRt.anchorMax = new Vector2(1f, 1f);
                pipsRt.pivot = new Vector2(0.5f, 1f);
                pipsRt.anchoredPosition = new Vector2(0f, -(size + 2f));
                pipsRt.sizeDelta = new Vector2(0f, theme.hudPipRowHeight);
                HorizontalLayoutGroup pipLayout = pipsRt.gameObject.AddComponent<HorizontalLayoutGroup>();
                pipLayout.spacing = theme.pipSpacing;
                pipLayout.childAlignment = TextAnchor.MiddleCenter;
                pipLayout.childControlWidth = pipLayout.childControlHeight = true;
                pipLayout.childForceExpandWidth = pipLayout.childForceExpandHeight = false;
                w.pipRow = pipsRt;

                if (chargeFill)
                {
                    w.ultimateChargeFill = FilledImage(box, "Charge Fill", theme.barSprite, theme.ultimateChargeColor, Image.FillMethod.Vertical);
                    w.ultimateChargeFill.fillOrigin = (int)Image.OriginVertical.Bottom;
                    w.readyLabel = label(box, theme.ultimateReadyText, theme.hudSlotReasonSize, FontStyles.Bold);
                    Stretch(w.readyLabel.rectTransform, Vector2.zero, Vector2.zero);
                    w.readyLabel.color = theme.ultimateReadyTextColor;
                    w.readyLabel.gameObject.SetActive(false);
                }
            }

            // The short words along the bottom of the picture, over the sweep.
            w.blockReasonText = label(box, "", theme.hudSlotReasonSize, FontStyles.Italic);
            RectTransform reasonRt = w.blockReasonText.rectTransform;
            reasonRt.anchorMin = new Vector2(0f, 0f);
            reasonRt.anchorMax = new Vector2(1f, 0f);
            reasonRt.pivot = new Vector2(0.5f, 0f);
            reasonRt.anchoredPosition = new Vector2(0f, b + 1f);
            reasonRt.sizeDelta = new Vector2(0f, theme.hudSlotReasonSize * 1.4f);
            w.blockReasonText.alignment = TextAlignmentOptions.Center;
            w.blockReasonText.enableWordWrapping = false;
            w.blockReasonText.color = theme.overheatWarningColor;

            w.BuildPickerOverlay(box, label, b);
            w.BuildKeyBadge(box, new Vector2(0f, 1f), new Vector2(b + 1f, -(b + 1f)), key, theme.hudKeyIconHeight);
            return w;
        }

        /// <summary>The round ultimate: a ring that fills clockwise from the top as it charges, the ability's picture inside, the key picture on the rim.</summary>
        public static HudSlotWidget BuildDial(Transform parent, UiTheme theme, HudLabelFactory label, KeyIconKind key, float diameter, float ringWidth)
        {
            var w = new HudSlotWidget { theme = theme };
            var go = new GameObject("Ultimate Circle", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            w.Root = (RectTransform)go.transform;
            w.Root.sizeDelta = new Vector2(diameter, diameter);

            // The state rim: a disc a few units bigger than the dial, tinted ready / blocked / active.
            RectTransform rimRt = Child(go.transform, "Rim");
            Stretch(rimRt, new Vector2(-theme.slotBorderWidth, -theme.slotBorderWidth), new Vector2(theme.slotBorderWidth, theme.slotBorderWidth));
            Image rim = rimRt.gameObject.AddComponent<Image>();
            rim.sprite = GeneratedSprites.Disc;
            rim.raycastTarget = false;
            w.background = new SlotFrame(rim, rim, rim, rim) { color = theme.slotReadyColor };

            RectTransform bodyRt = Child(go.transform, "Body");
            Stretch(bodyRt, Vector2.zero, Vector2.zero);
            Image body = bodyRt.gameObject.AddComponent<Image>();
            body.sprite = GeneratedSprites.Disc;
            body.color = new Color(0.04f, 0.04f, 0.06f, 0.92f);
            body.raycastTarget = false;

            float fraction = Mathf.Clamp(ringWidth / Mathf.Max(1f, diameter), 0.01f, 0.4f);
            Sprite ring = GeneratedSprites.Ring(fraction);
            RectTransform trackRt = Child(go.transform, "Ring Track");
            Stretch(trackRt, Vector2.zero, Vector2.zero);
            Image track = trackRt.gameObject.AddComponent<Image>();
            track.sprite = ring;
            track.color = theme.barTrackColor;
            track.raycastTarget = false;

            w.ultimateChargeFill = FilledImage(go.transform, "Charge Ring", ring, theme.ultimateChargeColor, Image.FillMethod.Radial360);
            w.ultimateChargeFill.fillOrigin = (int)Image.Origin360.Top;
            w.ultimateChargeFill.fillClockwise = true;

            RectTransform insideRt = Child(go.transform, "Inside");
            Stretch(insideRt, new Vector2(ringWidth + 3f, ringWidth + 3f), new Vector2(-(ringWidth + 3f), -(ringWidth + 3f)));

            w.cooldownCover = FilledImage(insideRt, "Cooldown Cover", GeneratedSprites.Disc, theme.cooldownCoverColor, Image.FillMethod.Vertical);
            w.cooldownCover.fillOrigin = (int)Image.OriginVertical.Bottom;
            w.cooldownCover.transform.SetAsFirstSibling();

            RectTransform iconRt = Child(insideRt, "Icon");
            Stretch(iconRt, new Vector2(4f, 4f), new Vector2(-4f, -4f));
            w.icon = iconRt.gameObject.AddComponent<Image>();
            w.icon.preserveAspect = true;
            w.icon.raycastTarget = false;
            w.icon.enabled = false;

            w.fallbackNameText = label(insideRt, "", theme.hudSlotNameSize, FontStyles.Normal);
            Stretch(w.fallbackNameText.rectTransform, new Vector2(4f, 4f), new Vector2(-4f, -4f));
            w.fallbackNameText.alignment = TextAlignmentOptions.Center;
            w.fallbackNameText.enableWordWrapping = true;

            w.readyLabel = label(insideRt, theme.ultimateReadyText, theme.hudSlotReasonSize, FontStyles.Bold);
            Stretch(w.readyLabel.rectTransform, Vector2.zero, Vector2.zero);
            w.readyLabel.color = theme.ultimateReadyTextColor;
            w.readyLabel.gameObject.SetActive(false);

            w.blockReasonText = label(insideRt, "", theme.hudSlotReasonSize, FontStyles.Italic);
            RectTransform reasonRt = w.blockReasonText.rectTransform;
            reasonRt.anchorMin = new Vector2(0f, 0.18f);
            reasonRt.anchorMax = new Vector2(1f, 0.18f);
            reasonRt.pivot = new Vector2(0.5f, 0.5f);
            reasonRt.anchoredPosition = Vector2.zero;
            reasonRt.sizeDelta = new Vector2(0f, theme.hudSlotReasonSize * 1.4f);
            w.blockReasonText.enableWordWrapping = false;
            w.blockReasonText.color = theme.overheatWarningColor;

            w.BuildPickerOverlay(insideRt, label, 0f);
            w.BuildKeyBadge(go.transform, new Vector2(0.5f, 0f), new Vector2(0f, 2f), key, theme.hudKeyIconHeight * 0.8f, new Vector2(0.5f, 0.5f));
            return w;
        }

        private void BuildPickerOverlay(Transform parent, HudLabelFactory label, float inset)
        {
            RectTransform washRt = Child(parent, "Picker Wash");
            Stretch(washRt, new Vector2(inset, inset), new Vector2(-inset, -inset));
            pickerWash = washRt.gameObject.AddComponent<Image>();
            pickerWash.sprite = theme.barSprite;
            pickerWash.raycastTarget = false;
            pickerWash.enabled = false;

            pickerLabel = label(parent, "", theme.hudSlotReasonSize, FontStyles.Bold);
            RectTransform rt = pickerLabel.rectTransform;
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, theme.hudSlotReasonSize * 1.5f);
            pickerLabel.enableWordWrapping = false;
            pickerLabel.gameObject.SetActive(false);
        }

        private void BuildKeyBadge(Transform parent, Vector2 anchor, Vector2 at, KeyIconKind key, float height, Vector2? pivot = null)
        {
            RectTransform rt = Child(parent, "Key");
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? anchor;
            rt.anchoredPosition = at;
            rt.sizeDelta = new Vector2(height * KeyIconSprites.Aspect(key), height);
            keyIcon = rt.gameObject.AddComponent<Image>();
            keyIcon.raycastTarget = false;
            keyIcon.preserveAspect = true;
            SetKeyIcon(key);
        }
    }
}
