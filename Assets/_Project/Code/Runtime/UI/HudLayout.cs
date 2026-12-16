using System.Collections.Generic;
using UnityEngine;

namespace Overpower.UI
{
    /// <summary>The numbers the in-match HUD is laid out from, in canvas units (UiTheme.HudMetrics fills it from the asset).</summary>
    public struct HudMetrics
    {
        public float margin;
        public float shieldBarHeight, healthBarHeight, heatBarHeight, barGap;
        public float slotSize, weaponSlotSize, slotGap, pipGap, pipRowHeight;
        public float ultimateDiameter, ultimateLift;
        /// <summary>The X slot's size as a share of a normal slot.</summary>
        public float keySlotScale;
        public Vector2 chatSize;
        public float chatGap;
        public float mateCardWidth, mateCardHeight, mateCardGap;
        public int mateMaxCards;
        public float columnGap;
        public float shopTop, shopWidth, shopRightInset;
        public float minimapSize, minimapRightInset;
        public Vector2 scoreBlockSize;
        public float scoreGap;
        public Vector2 chipSize, warmupSize;
        public float maxShare;
    }

    /// <summary>
    /// The in-match HUD's geometry, pure: rectangles in canvas units, origin the screen's bottom-left, y up. Bottom left: the bars over one row of
    /// slots (LMB, RMB, Shift, X); bottom centre: the ultimate circle; bottom right, from the bottom up: the shop corner (gold and shop button),
    /// the teammates' cards, the minimap, Dominion's score bars. The chat sits above the bottom-left block. The kit button and the warm-up box
    /// stand left of the right column. PlayerHud and the other pieces place themselves with these functions; the tests check that none overlap
    /// and that everything but the minimap stays under the share of the screen the theme allows.
    /// </summary>
    public static class HudLayout
    {
        public static Vector2 CanvasSize(Vector2 referenceResolution, float match, float screenWidth, float screenHeight)
        {
            float factor = HudScreenLayout.CanvasScaleFactor(referenceResolution, match, screenWidth, screenHeight);
            return new Vector2(screenWidth / factor, screenHeight / factor);
        }

        public static float SlotRowWidth(HudMetrics m) => m.weaponSlotSize + 2f * m.slotSize + KeySlotSize(m) + 3f * m.slotGap;

        /// <summary>The X slot: a normal slot times its scale (0 or less = a normal slot, for metrics built without it).</summary>
        public static float KeySlotSize(HudMetrics m) => m.slotSize * (m.keySlotScale > 0f ? m.keySlotScale : 1f);

        public static float SlotRowHeight(HudMetrics m) => Mathf.Max(m.weaponSlotSize, m.slotSize + m.pipGap + m.pipRowHeight);

        public static Vector2 BlockSize(HudMetrics m) =>
            new Vector2(SlotRowWidth(m), m.shieldBarHeight + m.healthBarHeight + m.heatBarHeight + 3f * m.barGap + SlotRowHeight(m));

        public static Rect LeftBlock(HudMetrics m)
        {
            Vector2 size = BlockSize(m);
            return new Rect(m.margin, m.margin, size.x, size.y);
        }

        public static Rect Ultimate(HudMetrics m, Vector2 canvas) =>
            new Rect(canvas.x / 2f - m.ultimateDiameter / 2f, m.margin + m.ultimateLift, m.ultimateDiameter, m.ultimateDiameter);

        /// <summary>The chat while it is open, above the bottom-left block; closed it is only its input bar, the bottom strip of this rect.</summary>
        public static Rect ChatOpen(HudMetrics m) => new Rect(m.margin, LeftBlock(m).yMax + m.chatGap, m.chatSize.x, m.chatSize.y);

        public static float MateStackHeight(int cards, float cardHeight, float gap) =>
            cards <= 0 ? 0f : cards * cardHeight + (cards - 1) * gap;

        /// <summary>How far the minimap's box stands above the screen's bottom: the shop corner, then room for the most teammate cards a team has.</summary>
        public static float MinimapBottom(HudMetrics m) =>
            m.shopTop + m.columnGap + MateStackHeight(m.mateMaxCards, m.mateCardHeight, m.mateCardGap) + m.columnGap;

        public static Rect Minimap(HudMetrics m, Vector2 canvas) =>
            new Rect(canvas.x - m.minimapRightInset - m.minimapSize, MinimapBottom(m), m.minimapSize, m.minimapSize);

        /// <summary>Card i of the stack under the minimap, the first one right under it.</summary>
        public static Rect MateCard(HudMetrics m, Vector2 canvas, int index)
        {
            float top = MinimapBottom(m) - m.columnGap - index * (m.mateCardHeight + m.mateCardGap);
            return new Rect(canvas.x - m.minimapRightInset - m.mateCardWidth, top - m.mateCardHeight, m.mateCardWidth, m.mateCardHeight);
        }

        public static Rect ShopCorner(HudMetrics m, Vector2 canvas) =>
            new Rect(canvas.x - m.shopRightInset - m.shopWidth, 0f, m.shopWidth, m.shopTop);

        /// <summary>Dominion's score bars and round dots: right above the minimap, on its right edge.</summary>
        public static Rect ScoreBlock(HudMetrics m, Vector2 canvas, Vector2 size) =>
            new Rect(canvas.x - m.minimapRightInset - size.x, Minimap(m, canvas).yMax + m.scoreGap, size.x, size.y);

        /// <summary>Where the stack over the minimap (kit button, warm-up box) starts: above the map and the lines that hang over it.</summary>
        public static float StackFloor(HudMetrics m) => MinimapBottom(m) + m.minimapSize + m.scoreGap;

        public static Rect KitChip(HudMetrics m, Vector2 canvas) =>
            new Rect(canvas.x - m.minimapRightInset - m.chipSize.x, StackFloor(m), m.chipSize.x, m.chipSize.y);

        public static Rect WarmupBox(HudMetrics m, Vector2 canvas) =>
            new Rect(canvas.x - m.minimapRightInset - m.warmupSize.x, KitChip(m, canvas).yMax + m.columnGap, m.warmupSize.x, m.warmupSize.y);

        /// <summary>Everything the HUD covers at its fullest except the minimap: the bars and slots, the ultimate, the open chat, the shop corner, the
        /// teammate cards, and either the Dominion score block (3 rows, live) or the kit button and warm-up box (before the match): they take the
        /// same place and never show together, so each set is checked on its own.</summary>
        public static List<Rect> CoveredRects(HudMetrics m, Vector2 canvas, Vector2 scoreSize, bool prematch)
        {
            var rects = new List<Rect> { LeftBlock(m), Ultimate(m, canvas), ChatOpen(m), ShopCorner(m, canvas) };
            if (prematch) { rects.Add(KitChip(m, canvas)); rects.Add(WarmupBox(m, canvas)); }
            else rects.Add(ScoreBlock(m, canvas, scoreSize));
            for (int i = 0; i < m.mateMaxCards; i++)
                rects.Add(MateCard(m, canvas, i));
            return rects;
        }

        public static float Coverage(IReadOnlyList<Rect> rects, Vector2 canvas)
        {
            float area = 0f;
            foreach (Rect r in rects) area += r.width * r.height;
            return canvas.x * canvas.y <= 0f ? 1f : area / (canvas.x * canvas.y);
        }

        /// <summary>The first pair of rects that overlap, or false when none do. Rects that merely touch do not overlap.</summary>
        public static bool TryFindOverlap(IReadOnlyList<Rect> rects, out int a, out int b)
        {
            for (a = 0; a < rects.Count; a++)
                for (b = a + 1; b < rects.Count; b++)
                    if (rects[a].Overlaps(rects[b]))
                        return true;
            a = b = -1;
            return false;
        }
    }

    /// <summary>Who gets a teammate card: the players of your own team, never you, at most the theme's number (2 in a team of three, 1 in Dominion's 2v2).</summary>
    public static class TeammateCardRules
    {
        /// <summary>Indexes (into the candidates, in order) of the cards to draw. A team below 0 is not known yet and never gets a card.</summary>
        public static void Pick(int ownTeam, IReadOnlyList<int> candidateTeams, IReadOnlyList<bool> candidateIsSelf, int maxCards, List<int> into)
        {
            into.Clear();
            if (ownTeam < 0) return;
            for (int i = 0; i < candidateTeams.Count && into.Count < maxCards; i++)
                if (!candidateIsSelf[i] && candidateTeams[i] == ownTeam)
                    into.Add(i);
        }
    }

    /// <summary>The chat log in a match: its input bar is always there, the lines show for hold seconds after the last message and then fade out.</summary>
    public static class ChatFadeRule
    {
        /// <summary>1 while the newest message is younger than hold seconds, else 0. A negative lastMessageAt means nobody has written.</summary>
        public static float Target(float now, float lastMessageAt, float holdSeconds) =>
            lastMessageAt >= 0f && now - lastMessageAt < holdSeconds ? 1f : 0f;

        public static float Step(float current, float target, float deltaSeconds, float fadeSeconds) =>
            Mathf.MoveTowards(current, target, fadeSeconds <= 0f ? 1f : Mathf.Max(0f, deltaSeconds) / fadeSeconds);

        /// <summary>The lines are drawn while the chat is open for typing or they have not faded out.</summary>
        public static bool LogDrawn(bool typing, float alpha) => typing || alpha > 0.001f;
    }
}
