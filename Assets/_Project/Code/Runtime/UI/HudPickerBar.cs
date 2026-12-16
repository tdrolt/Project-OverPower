using System;
using Overpower.Abilities;
using Overpower.Combat;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Overpower.UI
{
    /// <summary>Where the picker bar sits on screen (PickerBarRules.Position): a share of the way from the ultimate circle to the screen centre,
    /// plus an offset, in canvas units. Fixed on screen: it never follows the character.</summary>
    public static class PickerBarRules
    {
        public static Vector2 Position(Vector2 ultimateCentre, Vector2 screenCentre, float between, Vector2 offset) =>
            Vector2.Lerp(ultimateCentre, screenCentre, Mathf.Clamp01(between)) + offset;

        /// <summary>The bar's four cells, left to right: left click, Space, Shift, right click.</summary>
        public static readonly PickerKey[] Order = { PickerKey.Shoot, PickerKey.Space, PickerKey.Shift, PickerKey.RightClick };
    }

    /// <summary>
    /// The bar an open picker shows (ISlotPicker: Tommy's element picker, Bruno's Cover placement): one cell per key in PickerBarRules.Order,
    /// each with the key's icon, the choice's picture and word in its colour, and a timer strip under them that runs out from the right.
    /// Screen space at a fixed place (UiTheme Hud Picker Bar Between / Offset); built by PlayerHud, owner only.
    /// </summary>
    internal sealed class HudPickerBar
    {
        private sealed class Cell
        {
            public Image Back;
            public Image Picture;
            public TextMeshProUGUI Word;
        }

        private RectTransform root;
        private Image timer;
        private readonly Cell[] cells = new Cell[4];
        private UiTheme theme;

        public RectTransform Root => root;

        public static HudPickerBar Build(Transform canvas, UiTheme theme, Func<Transform, string, float, FontStyles, TextMeshProUGUI> label)
        {
            var bar = new HudPickerBar { theme = theme };
            float cell = theme.hudPickerCellSize, gap = theme.hudPickerCellGap;
            float width = cell * 4f + gap * 3f;
            bar.root = NewRect(canvas, "Picker Bar");
            bar.root.anchorMin = bar.root.anchorMax = bar.root.pivot = new Vector2(0.5f, 0.5f);
            bar.root.sizeDelta = new Vector2(width, cell + theme.hudKeyIconHeight * 0.5f + gap + theme.hudPickerTimerHeight);

            for (int i = 0; i < 4; i++)
            {
                RectTransform rt = NewRect(bar.root, "Cell " + i);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.sizeDelta = new Vector2(cell, cell);
                rt.anchoredPosition = new Vector2(i * (cell + gap), -theme.hudKeyIconHeight * 0.5f);
                var c = new Cell { Back = rt.gameObject.AddComponent<Image>() };
                c.Back.sprite = theme.barSprite;
                c.Back.raycastTarget = false;

                RectTransform pic = NewRect(rt, "Picture");
                pic.anchorMin = new Vector2(0.2f, 0.3f);
                pic.anchorMax = new Vector2(0.8f, 0.9f);
                pic.offsetMin = pic.offsetMax = Vector2.zero;
                c.Picture = pic.gameObject.AddComponent<Image>();
                c.Picture.preserveAspect = true;
                c.Picture.raycastTarget = false;

                c.Word = label(rt, "", theme.hudPickerLabelSize, FontStyles.Bold);
                RectTransform word = c.Word.rectTransform;
                word.anchorMin = new Vector2(0f, 0f);
                word.anchorMax = new Vector2(1f, 0.32f);
                word.offsetMin = word.offsetMax = Vector2.zero;
                c.Word.alignment = TextAlignmentOptions.Center;

                // The key on top of the cell, half above its edge, as the slot row's key badges.
                KeyIconKind kind = KeyOf(PickerBarRules.Order[i]);
                RectTransform key = NewRect(rt, "Key");
                key.anchorMin = key.anchorMax = key.pivot = new Vector2(0.5f, 1f);
                key.anchoredPosition = new Vector2(0f, theme.hudKeyIconHeight * 0.5f);
                key.sizeDelta = new Vector2(theme.hudKeyIconHeight * KeyIconSprites.Aspect(kind), theme.hudKeyIconHeight);
                Image keyImage = key.gameObject.AddComponent<Image>();
                keyImage.sprite = KeyIconSprites.For(kind, theme);
                keyImage.preserveAspect = true;
                keyImage.raycastTarget = false;
                bar.cells[i] = c;
            }

            RectTransform strip = NewRect(bar.root, "Timer");
            strip.anchorMin = new Vector2(0f, 0f);
            strip.anchorMax = new Vector2(1f, 0f);
            strip.pivot = new Vector2(0f, 0f);
            strip.sizeDelta = new Vector2(0f, theme.hudPickerTimerHeight);
            bar.timer = strip.gameObject.AddComponent<Image>();
            bar.timer.sprite = theme.barSprite; // before the type, or fillAmount is ignored
            bar.timer.type = Image.Type.Filled;
            bar.timer.fillMethod = Image.FillMethod.Horizontal;
            bar.timer.fillOrigin = (int)Image.OriginHorizontal.Left;
            bar.timer.color = theme.slotActiveGlowColor;
            bar.timer.raycastTarget = false;

            bar.root.gameObject.SetActive(false);
            return bar;
        }

        public static KeyIconKind KeyOf(PickerKey key) =>
            key == PickerKey.Shoot ? KeyIconKind.MouseLeft : key == PickerKey.RightClick ? KeyIconKind.MouseRight
            : key == PickerKey.Shift ? KeyIconKind.Shift : KeyIconKind.Space;

        /// <summary>Fills the cells from the picker's squares and shows the bar.</summary>
        public void Show(ISlotPicker picker)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                PickerSquare square = picker.SquareFor(PickerBarRules.Order[i]);
                Cell c = cells[i];
                c.Back.color = new Color(square.Colour.r * 0.35f, square.Colour.g * 0.35f, square.Colour.b * 0.35f, theme.slotReadyColor.a);
                c.Picture.sprite = square.Icon;
                c.Picture.enabled = square.Icon != null;
                c.Picture.color = Color.white;
                c.Word.text = square.Label ?? "";
                c.Word.color = Color.Lerp(square.Colour, Color.white, 0.35f);
            }
            root.gameObject.SetActive(true);
        }

        public void Tick(float timeLeft01, Vector2 anchoredPosition)
        {
            timer.fillAmount = Mathf.Clamp01(timeLeft01);
            root.anchoredPosition = anchoredPosition;
        }

        public void Hide() => root.gameObject.SetActive(false);

        private static RectTransform NewRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }
    }
}
