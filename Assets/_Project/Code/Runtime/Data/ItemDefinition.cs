using System.Collections.Generic;
using Overpower.Combat;
using UnityEngine;

namespace Overpower.Data
{
    /// <summary>
    /// One item (card C2): its name, band, picture, its number at each of the three levels and a line per level for the shop. What the number
    /// means is fixed by the effect (a share like 0.3 for "+30%", health for Extra Plating); it only works in the OverPower window, except
    /// level 3's permanent share (Item Catalogue).
    /// </summary>
    [CreateAssetMenu(menuName = "OverPower/Item")]
    public sealed class ItemDefinition : ScriptableObject
    {
        [Tooltip("What the item does. Also its number across the network, so two items never share one and it never changes once a build is out.")]
        [SerializeField] private ItemEffect effect;
        public ItemEffect Effect => effect;
        public int Id => (int)effect;

        [Tooltip("The item's name as players read it in the shop and on the HUD, e.g. Shield Breaker.")]
        [SerializeField] private string displayName = "";
        public string DisplayName => displayName;

        [Tooltip("Light items cost less (Item Catalogue > Light Prices), heavy ones more (Heavy Prices).")]
        [SerializeField] private ItemBand band;
        public ItemBand Band => band;

        [Tooltip("The shop page it is sold on: Damage (red), Durability (green) or Mobility (blue). Its card, name and page tab take that " +
                 "page's colour (UiTheme > Loadout Item Damage/Durability/Mobility Color); draw its picture in the same colour.")]
        [SerializeField] private ItemCategory category;
        public ItemCategory Category => category;

        [Tooltip("The picture on the item's shop card and its HUD pip.")]
        [SerializeField] private Sprite icon;
        public Sprite Icon => icon;

        [Tooltip("What the item gives at level 1 and 2 while the window is open. A share for every percent (0.3 = +30%, 30% slower, 30% " +
                 "shorter...), health points for Extra Plating. Level 3 gives level 2's number in the window (it is no stronger there) and adds " +
                 "a small part of level 1's number all the time (Item Catalogue > Permanent Share), so the third number is not used: keep it " +
                 "equal to the second.")]
        [SerializeField] private float[] levelValues = { 0f, 0f, 0f };
        public IReadOnlyList<float> LevelValues => levelValues;

        [Tooltip("What level 3 keeps all the time, outside the window, when this item sets its own number (Third Strike: 0.1 = +10%). " +
                 "-1 = the usual share of level 1's number (Item Catalogue > Permanent Share).")]
        [SerializeField] private float permanentValue = -1f;
        public float PermanentValue => permanentValue;

        [Tooltip("Seconds the item's effect lasts, for the items that have one: Third Strike's mark, Chill Rounds' slow, Deep Wounds' healing cut, " +
                 "Afterburner's faster firing, the seconds Pain Inhibitors spreads stored damage over. Ignored by the others.")]
        [SerializeField, Min(0f)] private float seconds;
        public float Seconds => seconds;

        [Tooltip("Third Strike only: which hit on one target strikes (3 = every third).")]
        [SerializeField, Min(1)] private int everyHits = 3;
        public int EveryHits => everyHits;

        [Tooltip("The shop's one line about the item in play terms, shown on its card's pop-up.")]
        [SerializeField, TextArea] private string description = "";
        public string Description => description;

        [Tooltip("One short line per level (1, 2, 3) saying what that level gives, e.g. +30% damage to armour. Level 3's line is level 2's " +
                 "followed by ' in the window; ' and the part it keeps outside it, e.g. +45% damage to armour in the window; +7.5% outside it.")]
        [SerializeField] private string[] levelLines = { "", "", "" };
        public string LevelLine(int level) => levelLines != null && level >= 1 && level <= levelLines.Length ? levelLines[level - 1] : "";

        public List<string> Validate()
        {
            var problems = new List<string>();
            if (effect == ItemEffect.None) problems.Add($"Item '{name}': no Effect, so it does nothing and has no number on the network.");
            if (levelValues == null || levelValues.Length != ItemRules.MaxLevel)
                problems.Add($"Item '{name}': Level Values needs exactly {ItemRules.MaxLevel} numbers (one per level).");
            if (levelLines == null || levelLines.Length != ItemRules.MaxLevel)
                problems.Add($"Item '{name}': Level Lines needs exactly {ItemRules.MaxLevel} lines (one per level).");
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
