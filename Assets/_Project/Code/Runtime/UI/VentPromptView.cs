using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Overpower.UI
{
    /// <summary>The vent prompt's drawing: a key box, a frame that closes onto it, and a line of words, built from plain rectangles
    /// under the HUD canvas. It only draws what VentPromptRule decided.</summary>
    public sealed class VentPromptView
    {
        private readonly RectTransform frame;
        private readonly Image[] frameLines;
        private readonly Image keyBox;
        private readonly Image key; // the key's picture (KeyIconSprites), tinted like the frame
        private string keyName = "";
        private readonly TextMeshProUGUI label;

        public GameObject Root { get; }
        /// <summary>Which key the picture shows (the theme's Vent Prompt Key Text).</summary>
        public string KeyText => keyName;
        public string LabelText => label.text;
        public float FrameScale => frame.localScale.x;
        public Color Colour => label.color;
        public Image KeyPicture => key;

        private VentPromptView(GameObject root, RectTransform frame, Image[] frameLines, Image keyBox, Image key, TextMeshProUGUI label)
        {
            Root = root;
            this.frame = frame;
            this.frameLines = frameLines;
            this.keyBox = keyBox;
            this.key = key;
            this.label = label;
        }

        public static VentPromptView Build(Transform canvas, UiTheme theme)
        {
            var root = new GameObject("Vent Prompt", typeof(RectTransform));
            root.transform.SetParent(canvas, false);
            var rootRt = (RectTransform)root.transform;
            rootRt.anchorMin = rootRt.anchorMax = rootRt.pivot = new Vector2(0.5f, 0.5f);
            rootRt.anchoredPosition = theme.ventPromptOffset;
            float size = theme.ventPromptKeySize;
            rootRt.sizeDelta = new Vector2(size, size);

            Image box = Rect(root.transform, "Key Box", Vector2.zero, new Vector2(size, size));
            box.color = new Color(0f, 0f, 0f, 0.6f);

            var frameGo = new GameObject("Closing Frame", typeof(RectTransform));
            frameGo.transform.SetParent(root.transform, false);
            var frameRt = (RectTransform)frameGo.transform;
            frameRt.sizeDelta = new Vector2(size, size);
            float w = theme.ventPromptFrameWidth, half = 0.5f * size;
            var lines = new[]
            {
                Rect(frameGo.transform, "Top", new Vector2(0f, half), new Vector2(size + w, w)),
                Rect(frameGo.transform, "Bottom", new Vector2(0f, -half), new Vector2(size + w, w)),
                Rect(frameGo.transform, "Left", new Vector2(-half, 0f), new Vector2(w, size + w)),
                Rect(frameGo.transform, "Right", new Vector2(half, 0f), new Vector2(w, size + w)),
            };

            Image keyText = Rect(root.transform, "Key", Vector2.zero, new Vector2(size, size));
            keyText.sprite = KeyIconSprites.For(KeyIconKind.R, Color.white, Color.white);
            keyText.preserveAspect = true;
            TextMeshProUGUI labelText = Text(root.transform, "Words", theme, theme.ventPromptTextSize, new Vector2(0f, -(half + theme.ventPromptTextSize)), new Vector2(600f, theme.ventPromptTextSize * 1.5f));

            root.SetActive(false);
            return new VentPromptView(root, frameRt, lines, box, keyText, labelText);
        }

        public void Apply(VentPrompt prompt, UiTheme theme)
        {
            bool shown = prompt.State != VentPromptState.Hidden;
            if (Root.activeSelf != shown)
                Root.SetActive(shown);
            if (!shown)
                return;

            Color colour;
            string words;
            switch (prompt.State)
            {
                case VentPromptState.Press: colour = theme.ventBandOpenColor; words = theme.ventPromptPressText; break;
                case VentPromptState.Vented: colour = theme.ventBandHitColor; words = theme.ventPromptHitText; break;
                case VentPromptState.Missed: colour = theme.ventPromptMissColor; words = theme.ventPromptMissText; break;
                default: colour = theme.ventPromptReadyColor; words = theme.ventPromptReadyText; break;
            }

            float scale = VentPromptRule.FrameScale(prompt.Approach01, theme.ventPromptFrameStartScale);
            frame.localScale = new Vector3(scale, scale, 1f);
            // Lines of the same thickness however far out the frame is.
            float lineScale = 1f / scale;
            frameLines[0].rectTransform.localScale = frameLines[1].rectTransform.localScale = new Vector3(1f, lineScale, 1f);
            frameLines[2].rectTransform.localScale = frameLines[3].rectTransform.localScale = new Vector3(lineScale, 1f, 1f);
            foreach (Image line in frameLines)
                line.color = colour;

            keyName = theme.ventPromptKeyText;
            if (label.text != words)
                label.text = words;
            key.color = colour;
            label.color = colour;
        }

        private static Image Rect(Transform parent, string name, Vector2 at, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = at;
            rt.sizeDelta = size;
            Image image = go.AddComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        private static TextMeshProUGUI Text(Transform parent, string name, UiTheme theme, float fontSize, Vector2 at, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = at;
            rt.sizeDelta = size;
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (theme.font != null)
                tmp.font = theme.font;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableWordWrapping = false;
            tmp.raycastTarget = false;
            tmp.text = "";
            // A dark rim, so the words read over a bright owned floor as well as a dark one.
            tmp.outlineColor = new Color32(0, 0, 0, 255);
            tmp.outlineWidth = 0.22f;
            return tmp;
        }
    }
}
