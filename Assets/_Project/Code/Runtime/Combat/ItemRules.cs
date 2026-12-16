using System.Collections.Generic;
using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>What an item does. Appended only: the number crosses the network inside the carried-items property (ItemLoadout.Encode).</summary>
    public enum ItemEffect
    {
        None = 0, ArmourBreaker = 1, ThirdStrike = 2, ChillRounds = 3, Wound = 4, Battery = 5, Coolant = 6, CleanVent = 7, Runner = 8,
        Momentum = 9, Scavenger = 10, Delay = 11, Tenacity = 12, Plating = 13, Overclock = 14, HollowPoints = 15, VampiricRounds = 16, Afterburner = 17, ExtraExhaust = 18,
    }

    public enum ItemBand { Light, Heavy }

    /// <summary>The shop page an item is sold on, in the page's colour.</summary>
    public enum ItemCategory { Damage, Durability, Utility }

    /// <summary>
    /// The items' numbers as pure rules (card C2): what a carried item gives in and out of the OverPower window, what the next level costs,
    /// how many Dominion picks a player has, and how each effect turns into the multiplier the game already computes with.
    /// </summary>
    public static class ItemRules
    {
        public const int MaxLevel = 3;

        /// <summary>The highest level with its own number in the window: level 3 is no stronger than level 2 there.</summary>
        public const int TopWindowLevel = 2;

        /// <summary>An item's number right now: its level's number while the window is open (level 3 = level 2's); outside it nothing, except
        /// that level 3 keeps permanentShare of the level-1 number all the time, or permanentValue when the item sets its own (0 or more).</summary>
        public static float Value(IReadOnlyList<float> levelValues, int level, bool windowOpen, float permanentShare, float permanentValue = -1f)
        {
            if (levelValues == null || levelValues.Count == 0 || level <= 0)
                return 0f;
            if (windowOpen)
                return levelValues[Mathf.Min(level, TopWindowLevel, levelValues.Count) - 1];
            if (level < MaxLevel)
                return 0f;
            return permanentValue >= 0f ? permanentValue : levelValues[0] * Mathf.Max(0f, permanentShare);
        }

        /// <summary>The price of buying level levelToBuy (1-based) from a band's three prices; 0 past the table.</summary>
        public static int Price(int levelToBuy, IReadOnlyList<int> bandPrices)
        {
            if (bandPrices == null || levelToBuy < 1 || levelToBuy > bandPrices.Count)
                return 0;
            return bandPrices[levelToBuy - 1];
        }

        /// <summary>Dominion: the picks a player has had by this round (the round being played, or the one a break leads into): firstPicks
        /// before round 1, then picksPerBreak at every later break. None before round 1 exists.</summary>
        public static int PicksEarned(int round, int firstPicks, int picksPerBreak)
        {
            if (round < 1)
                return 0;
            return Mathf.Max(0, firstPicks) + Mathf.Max(0, picksPerBreak) * (round - 1);
        }

        /// <summary>A pick is one level, so the levels owned are the picks spent.</summary>
        public static int PicksLeft(int earned, int levelsOwned) => Mathf.Max(0, earned - levelsOwned);

        public static float MoveSpeedMultiplier(float trackstar) => 1f + Mathf.Max(0f, trackstar);
        public static float DamageMultiplier(float hollowPoints) => 1f + Mathf.Max(0f, hollowPoints);
        /// <summary>Overclock and Afterburner's burst multiply each other.</summary>
        public static float FireRateMultiplier(float overclock, float afterburner) => (1f + Mathf.Max(0f, overclock)) * (1f + Mathf.Max(0f, afterburner));

        /// <summary>Third Strike: the extra share of damage a marked enemy takes from the player who marked them.</summary>
        public static float VulnerableMultiplier(float thirdStrike) => 1f + Mathf.Max(0f, thirdStrike);


        public static float HeatMultiplier(float coolant) => Mathf.Clamp01(1f - coolant);
        /// <summary>Extra Exhaust: the heat bar's size, its number when bigger than the game's own bar.</summary>
        public static float HeatMax(float baseMax, float extraExhaust) => Mathf.Max(baseMax, extraExhaust);
        public static float ChargeRateMultiplier(float battery) => 1f + Mathf.Max(0f, battery);
        public static float StatusLengthMultiplier(float tenacity) => Mathf.Clamp01(1f - tenacity);
        public static float ArmourDamageMultiplier(float armourBreaker) => 1f + Mathf.Max(0f, armourBreaker);
        public static float HealAfterWound(float amount, float wound) => amount * Mathf.Clamp01(1f - wound);
        public static float StoredShare(float delay) => Mathf.Clamp01(delay);
        public static float CooldownCut(float momentum) => Mathf.Clamp01(momentum);
        /// <summary>Afterburner: a fresh cast of the Shift ability while the item gives something.</summary>
        public static bool AfterburnerTriggers(bool shiftAbility, float afterburner) => shiftAbility && afterburner > 0f;

        /// <summary>Vampiric Rounds: the share of a weapon hit's damage that heals the shooter, never more than the enemy had left.</summary>
        public static float LifestealHeal(float hitAmount, float targetLeft, float share) =>
            Mathf.Max(0f, Mathf.Min(hitAmount, targetLeft)) * Mathf.Clamp01(share);

        /// <summary>Vampiric Rounds heals from a weapon hit on a live enemy that nothing (immunity, the respawn shield) stops.</summary>
        public static bool LifestealCounts(bool weaponHit, bool hostile, bool targetAlive, bool targetProtected) =>
            weaponHit && hostile && targetAlive && !targetProtected;

        /// <summary>Plating's extra health as the bonus changes: a rise adds the difference; a fall takes away only what is above the new top,
        /// so it never kills (health already lost came off the plating first).</summary>
        public static float HealthAfterPlatingChange(float health, float oldBonus, float newBonus, float baseMax)
        {
            if (newBonus > oldBonus)
                return health + (newBonus - oldBonus);
            return Mathf.Min(health, baseMax + newBonus);
        }

        /// <summary>A hit from a weapon's shot, spray or blast (not a burn or field left behind, not an ability or ultimate).</summary>
        public static bool IsWeaponHit(int weaponId, int abilityId, DamageSource source) =>
            weaponId >= 0 && abilityId < 0 && source != DamageSource.Burn && source != DamageSource.Zone && source != DamageSource.SuddenDeath;
    }
}
