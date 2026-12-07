using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>
    /// The meter behind the Space-bar ultimate: accrues from damage dealt, damage taken, kills and
    /// assists, clamps at a cap, and is spent only when full. Plain C#, unit tested without the Unity
    /// engine. UltimateCharge (Player) is the thin owner-only MonoBehaviour that feeds it from
    /// PlayerHealth.Damaged (taken) and its own CombatFeed (dealt, kill, assist) and exposes it to the three
    /// ultimate modules.
    ///
    /// Its own type, not a ChargePool: that counts discrete charges recharging on a timer; this is one
    /// continuous meter filled by amounts of very different sizes (a point of damage vs a whole kill)
    /// and spent all at once, never partially and never on a clock.
    /// </summary>
    public sealed class UltimateChargeState
    {
        // Not readonly: Retune lets a live Inspector edit reach the running meter, as
        // ChargePool.SetMaxCharges/SetRechargeSeconds do for cooldowns.
        private float maxCharge;
        private float perDamageDealt;
        private float perDamageTaken;
        private float perKill;
        private float perAssist;

        public float Current { get; private set; }

        /// <summary>Battery: every source the fight gives (damage dealt and taken, kills, assists) is multiplied by this; 1 = unchanged.
        /// A charge pack and F1's fill are not.</summary>
        public float RateMultiplier { get; set; } = 1f;
        public float Max => maxCharge;

        /// <summary>True only at the cap - the sole gate every ultimate's IsReady reads.</summary>
        public bool IsFull => Current >= maxCharge;

        /// <summary>0..1, for the HUD meter; 0 for a zero-or-negative cap rather than dividing by
        /// zero.</summary>
        public float Normalised => maxCharge > 0f ? Current / maxCharge : 0f;

        public UltimateChargeState(float maxCharge, float perDamageDealt, float perDamageTaken,
                                   float perKill, float perAssist)
        {
            this.maxCharge = Mathf.Max(0f, maxCharge);
            this.perDamageDealt = perDamageDealt;
            this.perDamageTaken = perDamageTaken;
            this.perKill = perKill;
            this.perAssist = perAssist;
        }

        /// <summary>CombatFeed.DamageDealt - armor + health actually removed from the victim.</summary>
        public void AddDamageDealt(float amount) => Add(amount * perDamageDealt * RateMultiplier);

        /// <summary>PlayerHealth.Damaged - armor + health actually removed from this player. Never
        /// called while invulnerable: the damage funnel already returns default() before Damaged
        /// fires, so there is nothing to add in that window.</summary>
        public void AddDamageTaken(float amount) => Add(amount * perDamageTaken * RateMultiplier);

        /// <summary>An ultimate charge pack: this share of the whole meter (0.3 = 30%).</summary>
        public void AddFraction(float fraction) => Add(maxCharge * fraction);

        /// <summary>CombatFeed.Takedown(true).</summary>
        public void AddKill() => Add(perKill * RateMultiplier);

        /// <summary>CombatFeed.Takedown(false).</summary>
        public void AddAssist() => Add(perAssist * RateMultiplier);

        /// <summary>
        /// Refused unless the meter is already full: a partial spend would leave an ultimate that
        /// neither fires nor keeps its charge. True and empties the meter only when it was full.
        /// </summary>
        public bool Spend()
        {
            if (!IsFull)
                return false;

            Current = 0f;
            return true;
        }

        /// <summary>F1's "Fill Ultimate" - instantly full, for testing without farming a dummy.</summary>
        public void Fill() => Current = maxCharge;

        /// <summary>Empties the meter, as if nothing had been earned this match; called once at
        /// match-live, never mid-match (Decision 6).</summary>
        public void Clear() => Current = 0f;

        /// <summary>
        /// Applies a live Inspector retune. Current is clamped to the new cap (down, never up) rather
        /// than reset - a designer lowering the cap mid-session should not hand out a free ultimate
        /// nor take away one that was already earned above the new cap; the rates apply to accrual
        /// from this point on only.
        /// </summary>
        public void Retune(float newMaxCharge, float newPerDamageDealt, float newPerDamageTaken,
                           float newPerKill, float newPerAssist)
        {
            maxCharge = Mathf.Max(0f, newMaxCharge);
            perDamageDealt = newPerDamageDealt;
            perDamageTaken = newPerDamageTaken;
            perKill = newPerKill;
            perAssist = newPerAssist;
            Current = Mathf.Min(Current, maxCharge);
        }

        private void Add(float amount)
        {
            if (amount <= 0f)
                return; // A zero or negative contribution (a misconfigured rate, say) never drains the meter.

            Current = Mathf.Min(maxCharge, Current + amount);
        }
    }
}
