using Overpower.Data;
using TMPro;
using UnityEngine;

namespace Overpower.Match
{
    /// <summary>World words for an ultimate charge pack: a label that stays above it, and the words that rise from it for the player
    /// who took it. Both face the camera; what they say and how they move is PackCalloutRule's.</summary>
    public sealed class PackPopView : MonoBehaviour
    {
        private TextMeshPro text;
        private Vector3 from;
        private float startedAt, seconds, rise;
        private bool pops;

        public string Text => text != null ? text.text : "";

        /// <summary>A label standing above a pack, hidden until SetLabel gives it words.</summary>
        public static PackPopView CreateLabel(Transform pack, HealthPackConfig config, TMP_FontAsset font)
        {
            PackPopView view = New("Pack Label", pack, config.UltimateLabelFontSize, config.UltimatePackColour, font);
            view.transform.localPosition = new Vector3(0f, config.UltimateLabelHeightMetres, 0f);
            view.gameObject.SetActive(false);
            return view;
        }

        public void SetLabel(string words)
        {
            bool shown = !string.IsNullOrEmpty(words);
            if (gameObject.activeSelf != shown)
                gameObject.SetActive(shown);
            if (shown && text.text != words)
                text.text = words;
        }

        /// <summary>Words that rise from <paramref name="at"/> and fade, then remove themselves.</summary>
        public static PackPopView Play(Vector3 at, HealthPackConfig config, TMP_FontAsset font)
        {
            PackPopView view = New("Pack Pop", null, config.UltimatePopFontSize, config.UltimatePackColour, font);
            view.text.text = PackCalloutRule.PopText(config.UltimateChargeFraction, config.UltimatePopFormat);
            view.from = at + Vector3.up * config.UltimateLabelHeightMetres;
            view.transform.position = view.from;
            view.startedAt = Time.time;
            view.seconds = config.UltimatePopSeconds;
            view.rise = config.UltimatePopRiseMetres;
            view.pops = true;
            return view;
        }

        private static PackPopView New(string name, Transform parent, float fontSize, Color colour, TMP_FontAsset font)
        {
            var go = new GameObject(name);
            if (parent != null)
                go.transform.SetParent(parent, false);
            PackPopView view = go.AddComponent<PackPopView>();
            view.text = go.AddComponent<TextMeshPro>();
            if (font != null)
                view.text.font = font;
            view.text.fontSize = fontSize;
            view.text.fontStyle = FontStyles.Bold;
            view.text.alignment = TextAlignmentOptions.Center;
            view.text.enableWordWrapping = false;
            view.text.color = colour;
            view.text.text = "";
            // A dark rim, so the words read over the lit floor and the dark walls alike.
            view.text.outlineColor = new Color32(0, 0, 0, 255);
            view.text.outlineWidth = 0.22f;
            return view;
        }

        private void Update()
        {
            if (!pops)
                return;
            float elapsed = Time.time - startedAt;
            transform.position = from + Vector3.up * PackCalloutRule.PopHeight(elapsed, seconds, rise);
            text.alpha = PackCalloutRule.PopAlpha(elapsed, seconds);
            if (elapsed >= seconds)
                Destroy(gameObject);
        }

        // After the camera has moved (CameraTracking's LateUpdate may run after this one: a frame late is not visible on a label).
        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam != null)
                transform.rotation = cam.transform.rotation;
        }
    }
}
