using System.Collections.Generic;
using Photon.Pun;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Overpower.UI
{
    /// <summary>
    /// The teammates' cards under the minimap: one small card per teammate (never you), in the team's colour, with the name, a thin shield bar and the
    /// health bar. Who gets one is TeammateCardRules; the bodies are looked up four times a second, the bars follow every frame. Owner only (PlayerHud builds it).
    /// </summary>
    public sealed class HudTeammateCards
    {
        private sealed class Card
        {
            public GameObject Root;
            public Image Stripe, HealthFill, ShieldFill;
            public CanvasGroup Group;
            public TextMeshProUGUI Name;
            public PlayerHealth Health;
            public string ShownName;
            public int ShownTeam = int.MinValue;
        }

        private const float ScanSeconds = 0.25f;

        private readonly UiTheme theme;
        private readonly HudLabelFactory label;
        private readonly PhotonView self;
        private readonly Card[] cards;
        private readonly List<PlayerTeam> found = new List<PlayerTeam>();
        private readonly List<int> teams = new List<int>();
        private readonly List<bool> isSelf = new List<bool>();
        private readonly List<int> picked = new List<int>();
        private float nextScanAt;

        /// <summary>How many cards show now.</summary>
        public int Shown { get; private set; }

        public HudTeammateCards(Transform canvas, UiTheme theme, HudLabelFactory label, PhotonView self)
        {
            this.theme = theme;
            this.label = label;
            this.self = self;
            cards = new Card[Mathf.Max(0, theme.hudMateMaxCards)];
            HudMetrics m = theme.HudNumbers();
            for (int i = 0; i < cards.Length; i++)
            {
                Rect fromBottomRight = HudLayout.MateCard(m, new Vector2(0f, 0f), i); // x is -(inset + width) from the right edge when the canvas width is 0
                cards[i] = Build(canvas, i, new Vector2(fromBottomRight.x + m.mateCardWidth, fromBottomRight.y));
            }
        }

        private Card Build(Transform canvas, int index, Vector2 at)
        {
            var card = new Card();
            var go = new GameObject("Teammate Card " + (index + 1), typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(canvas, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = at;
            rt.sizeDelta = new Vector2(theme.hudMateCardWidth, theme.hudMateCardHeight);
            card.Root = go;
            card.Group = go.GetComponent<CanvasGroup>();
            card.Group.blocksRaycasts = false;
            card.Group.interactable = false;

            Image back = go.AddComponent<Image>();
            back.color = theme.shopCornerPanelColor;
            back.raycastTarget = false;

            card.Stripe = Part(rt, "Team Stripe", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(6f, 0f), Vector2.zero);

            card.Name = label(rt, "", theme.hudMateNameSize, FontStyles.Bold);
            RectTransform nameRt = card.Name.rectTransform;
            nameRt.anchorMin = new Vector2(0f, 1f);
            nameRt.anchorMax = new Vector2(1f, 1f);
            nameRt.pivot = new Vector2(0f, 1f);
            nameRt.anchoredPosition = new Vector2(14f, -1f);
            nameRt.sizeDelta = new Vector2(-22f, theme.hudMateNameSize * 1.25f);
            card.Name.alignment = TextAlignmentOptions.MidlineLeft;
            card.Name.enableWordWrapping = false;
            card.Name.overflowMode = TextOverflowModes.Ellipsis;

            float left = 14f, right = -8f;
            Image healthTrack = Part(rt, "Health Track", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(right - left, 12f), new Vector2(left, 5f));
            healthTrack.color = theme.barTrackColor;
            card.HealthFill = Fill(healthTrack.rectTransform, theme.healthColor);
            Image shieldTrack = Part(rt, "Shield Track", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(right - left, 5f), new Vector2(left, 19f));
            shieldTrack.color = theme.barTrackColor;
            card.ShieldFill = Fill(shieldTrack.rectTransform, theme.shieldColor);
            go.SetActive(false);
            return card;
        }

        private Image Part(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 sizeDelta, Vector2 at)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.sizeDelta = sizeDelta;
            rt.anchoredPosition = at;
            Image image = go.AddComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        private Image Fill(RectTransform track, Color colour)
        {
            var go = new GameObject("Fill", typeof(RectTransform));
            go.transform.SetParent(track, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            Image image = go.AddComponent<Image>();
            image.color = colour;
            image.sprite = theme.barSprite; // before the type, or fillAmount is ignored
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Horizontal;
            image.fillOrigin = (int)Image.OriginHorizontal.Left;
            image.fillAmount = 1f;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Call every frame from the HUD's LateUpdate.</summary>
        public void Refresh(float now, int ownTeam)
        {
            if (now >= nextScanAt)
            {
                nextScanAt = now + ScanSeconds;
                Scan(ownTeam);
            }
            for (int i = 0; i < cards.Length; i++)
            {
                Card card = cards[i];
                if (!card.Root.activeSelf) continue;
                PlayerHealth health = card.Health;
                if (health == null) { card.Root.SetActive(false); continue; }
                HealthArmourBar.Lengths bar = HealthArmourBar.Compute(health.Health, health.MaxHealth, health.Armor, health.ArmorCapacity);
                if (!Mathf.Approximately(card.HealthFill.fillAmount, bar.health)) card.HealthFill.fillAmount = bar.health;
                float shield = bar.armourShown ? bar.armourOfCapacity : 0f;
                if (!Mathf.Approximately(card.ShieldFill.fillAmount, shield)) card.ShieldFill.fillAmount = shield;
                float alpha = health.IsAlive ? 1f : 0.45f;
                if (!Mathf.Approximately(card.Group.alpha, alpha)) card.Group.alpha = alpha;
            }
        }

        private void Scan(int ownTeam)
        {
            found.Clear();
            teams.Clear();
            isSelf.Clear();
            foreach (PlayerTeam candidate in Object.FindObjectsByType<PlayerTeam>(FindObjectsSortMode.None))
                found.Add(candidate);
            found.Sort(ByViewId);
            foreach (PlayerTeam candidate in found)
            {
                teams.Add(candidate.HasTeam ? candidate.teamID : -1);
                isSelf.Add(candidate.photonView == self);
            }
            TeammateCardRules.Pick(ownTeam, teams, isSelf, cards.Length, picked);

            Shown = picked.Count;
            for (int i = 0; i < cards.Length; i++)
            {
                Card card = cards[i];
                if (i >= picked.Count)
                {
                    card.Health = null;
                    if (card.Root.activeSelf) card.Root.SetActive(false);
                    continue;
                }
                PlayerTeam mate = found[picked[i]];
                card.Health = mate.GetComponent<PlayerHealth>();
                string playerName = mate.photonView != null && mate.photonView.Owner != null ? mate.photonView.Owner.NickName : "";
                if (playerName != card.ShownName)
                {
                    card.Name.text = playerName;
                    card.ShownName = playerName;
                }
                if (ownTeam != card.ShownTeam)
                {
                    card.Stripe.color = theme.ShotColorFor(ownTeam);
                    card.ShownTeam = ownTeam;
                }
                if (!card.Root.activeSelf && card.Health != null) card.Root.SetActive(true);
            }
        }

        private static int ByViewId(PlayerTeam a, PlayerTeam b) => a.photonView.ViewID.CompareTo(b.photonView.ViewID);

        /// <summary>Whether card i is drawn now, for checks.</summary>
        public bool IsShowing(int index) => index >= 0 && index < cards.Length && cards[index].Root.activeSelf;

        public string NameOf(int index) => index >= 0 && index < cards.Length && cards[index].Name != null ? cards[index].Name.text : "";
    }
}
