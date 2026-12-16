using System.Collections.Generic;
using Overpower.Combat;
using UnityEngine;

namespace Overpower.Data
{
    /// <summary>
    /// Every item and every number around them (cards C1, C2): prices, the carry, level 3's permanent share, Dominion's item points, the OverPower
    /// key's window and cooldown with its four defaults, and how the window looks and sounds. Assigned on GameplayConfig; empty there = no items
    /// and no X key (the old game).
    /// </summary>
    [CreateAssetMenu(menuName = "OverPower/Item Catalogue")]
    public sealed class ItemCatalogue : ScriptableObject
    {
        [Header("Items")]
        [Tooltip("Every item the shop sells, in the order it shows them. An item left out is not sold and does nothing even if an old " +
                 "carry still names it; its asset stays in Design/Items so it can come back.")]
        [SerializeField] private List<ItemDefinition> items = new List<ItemDefinition>();
        public IReadOnlyList<ItemDefinition> Items => items;

        [Tooltip("How many different items one player can carry at once. Items cannot be sold, so the first three bought are the build.")]
        [SerializeField, Range(1, ItemLoadout.Slots)] private int maxCarried = 3;
        public int MaxCarried => maxCarried;

        [Tooltip("Gold for level 1, 2 and 3 of a light item (the cheaper band).")]
        [SerializeField] private int[] lightPrices = { 700, 900, 1100 };
        [Tooltip("Gold for level 1, 2 and 3 of a heavy item (the stronger band).")]
        [SerializeField] private int[] heavyPrices = { 900, 1100, 1400 };
        public IReadOnlyList<int> PricesFor(ItemBand band) => band == ItemBand.Heavy ? heavyPrices : lightPrices;

        [Tooltip("Level 3 also keeps this share of the level-1 number working all the time, outside the window: 1 = all of it " +
                 "(Shield Breaker: +30% damage to armour all match). In the window level 3 gives level 2's number. 0 = items only ever work in the window.")]
        [SerializeField, Range(0f, 1f)] private float permanentShare = 1f;
        public float PermanentShare => permanentShare;

        [Tooltip("The shield upgrades the kit version sells on the Durability page (Shield Capacity and Shield Recharge, three levels each, " +
                 "working all match like today's armour upgrades). Empty = the kit version sells the same armour upgrades as the old game.")]
        [SerializeField] private ArmorConfig kitArmor;
        public ArmorConfig KitArmor => kitArmor;

        /// <summary>The armour tiers a player uses: the kit version's own when its items are on and it has some, else the old game's.</summary>
        public static ArmorConfig ArmorFor(ItemCatalogue items, ArmorConfig fallback) =>
            items != null && items.kitArmor != null ? items.kitArmor : fallback;

        [Header("Dominion item points (no gold)")]
        [Tooltip("Item points every player gets before round 1, round 2 and round 3, in that order (1, 3, 4). A point buys a new item at level 1 " +
                 "or one more level of an item you carry. Points not spent are kept for later. A round past the list gets the last number.")]
        [SerializeField] private int[] pointsBeforeRound = { 1, 3, 4 };
        [Tooltip("The comeback: extra item points on top, by the place your team took in the round that just ended, for 1st, 2nd and 3rd place " +
                 "(0, 1, 2): the worse the team placed, the more each player gets. With two teams the loser is 2nd. A round both teams scored " +
                 "nothing in puts every team 2nd; a shared round puts every team that shared it 1st.")]
        [SerializeField] private int[] comebackByPlace = { 0, 1, 2 };
        [Tooltip("The most item points a player can ever have in total, spent or not (9 = a full build: 3 items at level 3). " +
                 "Points that would go past it are lost.")]
        [SerializeField, Min(0)] private int itemPointCap = 9;
        public IReadOnlyList<int> PointsBeforeRound => pointsBeforeRound;
        public IReadOnlyList<int> ComebackByPlace => comebackByPlace;
        public int ItemPointCap => itemPointCap;

        [Header("The OverPower key (X)")]
        [Tooltip("Window seconds: how long all carried items work after pressing X.")]
        [SerializeField, Min(0.5f)] private float windowSeconds = 10f;
        public float WindowSeconds => windowSeconds;
        [Tooltip("Cooldown seconds before X can be pressed again, counted from the press (so the window's own seconds are part of it).")]
        [SerializeField, Min(0f)] private float cooldownSeconds = 75f;
        public float CooldownSeconds => cooldownSeconds;
        [Tooltip("The last this-many seconds of the window warn the player it is about to end (the rim flashes and ticks).")]
        [SerializeField, Min(0f)] private float endWarningSeconds = 3f;
        public float EndWarningSeconds => endWarningSeconds;
        [Tooltip("On: X is ready when the match goes live and again at the start of every Dominion round. Off: the cooldown carries on " +
                 "through a round start.")]
        [SerializeField] private bool readyAtRoundStart = true;
        public bool ReadyAtRoundStart => readyAtRoundStart;
        [Tooltip("On: X does nothing until the player carries at least one item (no empty windows wasting the cooldown).")]
        [SerializeField] private bool needsAnItem = true;
        public bool NeedsAnItem => needsAnItem;
        [Tooltip("On: the cooldown keeps counting while dead. Off: it waits until the respawn.")]
        [SerializeField] private bool cooldownRunsWhileDead = true;
        public bool CooldownRunsWhileDead => cooldownRunsWhileDead;
        [Tooltip("On: dying ends the window at once. Off: a window still running carries on after the respawn.")]
        [SerializeField] private bool deathEndsWindow = true;
        public bool DeathEndsWindow => deathEndsWindow;
        [Tooltip("On: a stunned player cannot press X (it cannot be used to escape a stun).")]
        [SerializeField] private bool stunBlocksKey = true;
        public bool StunBlocksKey => stunBlocksKey;

        [Header("How the window looks and sounds")]
        [Tooltip("The picture of the X key on the HUD slot.")]
        [SerializeField] private Sprite keyIcon;
        public Sprite KeyIcon => keyIcon;
        [Tooltip("The colour of the rim round the screen while your window is open, and of the X slot's glow.")]
        [SerializeField] private Color rimColour = new Color(1f, 0.78f, 0.2f, 0.55f);
        public Color RimColour => rimColour;
        [Tooltip("The rim's colour in the window's last seconds (the end warning).")]
        [SerializeField] private Color rimWarningColour = new Color(1f, 0.25f, 0.2f, 0.7f);
        public Color RimWarningColour => rimWarningColour;
        [Tooltip("How thick the rim round the screen is, in HUD units (1920 x 1080 reference).")]
        [SerializeField, Min(1f)] private float rimWidth = 18f;
        public float RimWidth => rimWidth;
        [Tooltip("How many times a second the rim breathes while the window is open.")]
        [SerializeField, Min(0f)] private float rimPulsesPerSecond = 0.8f;
        public float RimPulsesPerSecond => rimPulsesPerSecond;
        [Tooltip("How many times a second the rim flashes in the end warning: faster reads as 'about to end'.")]
        [SerializeField, Min(0f)] private float warningPulsesPerSecond = 3f;
        public float WarningPulsesPerSecond => warningPulsesPerSecond;
        [Tooltip("The aura every player sees round someone whose window is open: a bright colour, more than 1 blooms. It must read from across a zone.")]
        [SerializeField, ColorUsage(true, true)] private Color auraColour = new Color(3.2f, 2.1f, 0.35f, 1f);
        public Color AuraColour => auraColour;
        [Tooltip("How wide the aura's rings stand round the body, in metres.")]
        [SerializeField, Min(0.1f)] private float auraRadius = 0.95f;
        public float AuraRadius => auraRadius;
        [Tooltip("How tall the aura's column of light stands, in metres.")]
        [SerializeField, Min(0.1f)] private float auraHeight = 3.2f;
        public float AuraHeight => auraHeight;
        [Tooltip("How thick the aura's lines are, in metres.")]
        [SerializeField, Min(0.01f)] private float auraLineWidth = 0.12f;
        public float AuraLineWidth => auraLineWidth;
        [Tooltip("How many times a second the aura's rings rise and pulse.")]
        [SerializeField, Min(0f)] private float auraPulsesPerSecond = 1.2f;
        public float AuraPulsesPerSecond => auraPulsesPerSecond;
        [Tooltip("Heard by everyone near the player when X opens the window: a strong rising surge.")]
        [SerializeField] private AudioClip startSound;
        public AudioClip StartSound => startSound;
        [Tooltip("Heard by the player once a second in the end warning: a short tick.")]
        [SerializeField] private AudioClip warningSound;
        public AudioClip WarningSound => warningSound;
        [Tooltip("Heard by the player when the window ends.")]
        [SerializeField] private AudioClip endSound;
        public AudioClip EndSound => endSound;

        public ItemDefinition Resolve(int id)
        {
            foreach (ItemDefinition item in items)
                if (item != null && item.Id == id)
                    return item;
            return null;
        }

        public ItemDefinition Resolve(ItemEffect effect) => Resolve((int)effect);

        public int PriceOfLevel(ItemDefinition item, int levelToBuy) => item != null ? ItemRules.Price(levelToBuy, PricesFor(item.Band)) : 0;

        public List<string> Validate()
        {
            var problems = new List<string>();
            var seen = new HashSet<int>();
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] == null)
                {
                    problems.Add($"Item Catalogue slot {i} is empty. Drop an item in or remove the slot.");
                    continue;
                }
                if (!seen.Add(items[i].Id))
                    problems.Add($"Item Catalogue: two items have the effect {items[i].Effect}. Each effect is one item.");
            }
            if (lightPrices == null || lightPrices.Length != ItemRules.MaxLevel || heavyPrices == null || heavyPrices.Length != ItemRules.MaxLevel)
                problems.Add($"Item Catalogue: Light Prices and Heavy Prices need exactly {ItemRules.MaxLevel} prices each (one per level).");
            if (pointsBeforeRound == null || pointsBeforeRound.Length == 0)
                problems.Add("Item Catalogue: Points Before Round needs at least one number (the points before round 1).");
            if (comebackByPlace == null || comebackByPlace.Length == 0)
                problems.Add("Item Catalogue: Comeback By Place needs at least one number (the bonus for 1st place).");
            return problems;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            foreach (string problem in Validate())
                Debug.LogError(problem, this);
        }
#endif
    }
}
