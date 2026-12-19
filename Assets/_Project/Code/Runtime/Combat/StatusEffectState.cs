using System.Collections.Generic;
using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>Appended only: the byte value of each kind crosses the network (PlayerStatusEffects.RPC_ApplyStatusFromPeer).</summary>
    public enum StatusKind { Burn, Slow, Stun, Vulnerability, Invulnerability, Grounded, Held, BurnStack, ChillSlow, StrikeSlow, Wound, Barrier, AuraSlow, Silenced, EmpowerSlow }

    public enum StackRule { Refresh, StackToCap, LongestWins, StackToCapRefreshAll, CountToCapRefreshAll, StrongestRefresh, ChargesToCap }

    [System.Serializable]
    public struct StatusEffectSpec
    {
        public StatusKind kind;
        public float duration;
        public float magnitude;   // Slow: 0..1 speed loss. Vulnerability: 0..1 extra damage.
                                  // Burn: damage per second. Stun/Invulnerability: ignored.

        /// <summary>
        /// The ability that applied this status, or -1 for a weapon-based status (the stun gun's
        /// ApplyStatusOnHit) or a path that cannot carry one across the wire
        /// (PlayerStatusEffects.RPC_ApplyStatusFromPeer). Every call site sets it explicitly: relying on
        /// default(int) 0 could collide with a real ability id.
        /// </summary>
        public int abilityId;

        /// <summary>The server time in ms when the lasting thing behind this status (a mine, an electric fence) was set up. The attacker's own copy
        /// of the victim compares it with the attacker's respawn shield, so an old mine's slow does not end the new bubble (A26). 0 = a direct
        /// effect with nothing set up earlier.</summary>
        public int effectPlacedMs;

        /// <summary>The most charges of this kind one player holds (Tobias's Ice barrier); 0 = one.</summary>
        public int stackCap;
    }

    /// <summary>
    /// Tracks every timed status one actor is carrying and enforces each kind's stacking rule.
    /// Plain C# on purpose, same reason as DamageResolver: it is unit tested without touching
    /// the Unity engine.
    ///
    /// The attachment abilities do nothing but apply one of these kinds for a duration; without this
    /// shared machinery they would each become their own copy of a timer, the divergence the damage
    /// funnel was built to avoid.
    ///
    /// Stacking rule per kind (fixed, see the design table):
    ///   Burn            - Refresh: a fresh application replaces the remaining duration outright.
    ///   Slow            - StackToCap: magnitudes add, clamped to slowCap.
    ///   Stun            - LongestWins: only the longest remaining duration survives.
    ///   Vulnerability   - StackToCapRefreshAll: magnitudes add, clamped to vulnerabilityCap; every new stack sets every stack's
    ///                     time back to the new one's, so they all end together (the Raybeam's stacks, Tudor 31 Oct).
    ///   Invulnerability - LongestWins: only the longest remaining duration survives.
    ///   Grounded        - Refresh: each new hit starts the full time again (the grounding Fence, card B1).
    ///   Held            - LongestWins: a second trap never cuts the first hold short (Larry's trap, card B3).
    ///   BurnStack       - CountToCapRefreshAll: Firebob's burn; stacks add up to burnStackCap and every new one restarts them all (card B4).
    ///   ChillSlow, StrikeSlow, Wound - StrongestRefresh: the items' own effects (card C2); one each, a new one restarts the time and keeps the
    ///                     stronger number. The two slows count inside Slow (its magnitude up to slowCap, its time for the label).
    ///   AuraSlow        - StrongestRefresh: Tobias's Earth totem's slow, renewed while an enemy stands in it, so standing there is one slow,
    ///                     never a pile; it counts inside Slow like the items'.
    ///   EmpowerSlow     - StrongestRefresh: Silviu's empowered shot; one slow however many pellets land, and it counts inside Slow too.
    ///   Barrier         - ChargesToCap: Tobias's Ice barrier; each application adds a charge up to the spec's Stack Cap and sets every charge's
    ///                     time to the longer of its own and the new one's; a hit uses up one (TakeOne, PlayerHealth). Its magnitude is one charge's.
    /// </summary>
    public sealed class StatusEffectState
    {
        private struct Instance
        {
            public float magnitude;
            public float remaining;
        }

        private readonly float slowCap;
        private readonly float vulnerabilityCap;
        private readonly int burnStackCap;
        private readonly Dictionary<StatusKind, List<Instance>> stacksByKind =
            new Dictionary<StatusKind, List<Instance>>();

        /// <param name="burnStackCap">The most of Firebob's burn stacks one player carries (GameplayConfig). Left out, a stack is never refused.</param>
        public StatusEffectState(float slowCap, float vulnerabilityCap, int burnStackCap = int.MaxValue)
        {
            this.slowCap = slowCap;
            this.vulnerabilityCap = vulnerabilityCap;
            this.burnStackCap = burnStackCap;
        }

        public void Apply(in StatusEffectSpec spec)
        {
            var instance = new Instance { magnitude = spec.magnitude, remaining = spec.duration };

            switch (RuleFor(spec.kind))
            {
                case StackRule.Refresh:
                    // One stack only: a fresh application throws away whatever was left of the
                    // old one rather than adding to it.
                    stacksByKind[spec.kind] = new List<Instance> { instance };
                    break;

                case StackRule.StackToCap:
                    // Each application keeps its own duration so the total magnitude drops as
                    // individual stacks expire, but the reported total is capped.
                    if (!stacksByKind.TryGetValue(spec.kind, out var stacks))
                    {
                        stacks = new List<Instance>();
                        stacksByKind[spec.kind] = stacks;
                    }
                    stacks.Add(instance);
                    break;

                case StackRule.StackToCapRefreshAll:
                    if (!stacksByKind.TryGetValue(spec.kind, out var refreshed))
                    {
                        refreshed = new List<Instance>();
                        stacksByKind[spec.kind] = refreshed;
                    }
                    for (int i = 0; i < refreshed.Count; i++)
                        refreshed[i] = new Instance { magnitude = refreshed[i].magnitude, remaining = spec.duration };
                    refreshed.Add(instance);
                    break;

                case StackRule.CountToCapRefreshAll:
                    // Every stack's time goes back to the new one's, so they all end together; a stack past the cap only restarts them.
                    if (!stacksByKind.TryGetValue(spec.kind, out var counted))
                    {
                        counted = new List<Instance>();
                        stacksByKind[spec.kind] = counted;
                    }
                    for (int i = 0; i < counted.Count; i++)
                        counted[i] = new Instance { magnitude = counted[i].magnitude, remaining = spec.duration };
                    if (counted.Count < burnStackCap)
                        counted.Add(instance);
                    break;

                case StackRule.StrongestRefresh:
                    float kept = IsActive(spec.kind) ? Mathf.Max(MagnitudeOf(spec.kind), spec.magnitude) : spec.magnitude;
                    stacksByKind[spec.kind] = new List<Instance> { new Instance { magnitude = kept, remaining = spec.duration } };
                    break;

                case StackRule.ChargesToCap:
                    if (!stacksByKind.TryGetValue(spec.kind, out var charges))
                    {
                        charges = new List<Instance>();
                        stacksByKind[spec.kind] = charges;
                    }
                    for (int i = 0; i < charges.Count; i++)
                        charges[i] = new Instance { magnitude = charges[i].magnitude, remaining = Mathf.Max(charges[i].remaining, spec.duration) };
                    if (charges.Count < Mathf.Max(1, spec.stackCap))
                        charges.Add(new Instance { magnitude = spec.magnitude, remaining = Mathf.Max(spec.duration, RemainingOf(spec.kind)) });
                    break;

                case StackRule.LongestWins:
                    // Only ever one stack. A shorter application landing on top of a longer one
                    // is simply discarded.
                    if (Remaining(spec.kind) < spec.duration)
                        stacksByKind[spec.kind] = new List<Instance> { instance };
                    break;
            }
        }

        public void Tick(float deltaTime)
        {
            foreach (var stacks in stacksByKind.Values)
            {
                for (int i = stacks.Count - 1; i >= 0; i--)
                {
                    var instance = stacks[i];
                    instance.remaining -= deltaTime;

                    if (instance.remaining <= 0f)
                        stacks.RemoveAt(i);
                    else
                        stacks[i] = instance;
                }
            }
        }

        public void ClearAll()
        {
            stacksByKind.Clear();
        }

        /// <summary>Ends one kind at once, leaving the others running.</summary>
        public void Clear(StatusKind kind)
        {
            stacksByKind.Remove(kind);
        }

        public bool IsActive(StatusKind kind)
        {
            return stacksByKind.TryGetValue(kind, out var stacks) && stacks.Count > 0;
        }

        public float Magnitude(StatusKind kind)
        {
            if (kind == StatusKind.Slow)
                return Mathf.Min(MagnitudeOf(StatusKind.Slow) + MagnitudeOf(StatusKind.ChillSlow) + MagnitudeOf(StatusKind.StrikeSlow)
                                 + MagnitudeOf(StatusKind.AuraSlow) + MagnitudeOf(StatusKind.EmpowerSlow), slowCap);
            if (kind == StatusKind.Vulnerability)
                return Mathf.Min(MagnitudeOf(kind), vulnerabilityCap);
            if (RuleFor(kind) == StackRule.ChargesToCap)
                return StrongestOf(kind);
            return MagnitudeOf(kind);
        }

        private float MagnitudeOf(StatusKind kind)
        {
            if (!stacksByKind.TryGetValue(kind, out var stacks) || stacks.Count == 0)
                return 0f;

            float sum = 0f;
            foreach (var instance in stacks)
                sum += instance.magnitude;
            return sum;
        }

        private float StrongestOf(StatusKind kind)
        {
            if (!stacksByKind.TryGetValue(kind, out var stacks))
                return 0f;
            float strongest = 0f;
            foreach (var instance in stacks)
                strongest = Mathf.Max(strongest, instance.magnitude);
            return strongest;
        }

        public float Remaining(StatusKind kind)
        {
            if (kind == StatusKind.Slow)
                return Mathf.Max(Mathf.Max(RemainingOf(StatusKind.Slow), Mathf.Max(RemainingOf(StatusKind.AuraSlow), RemainingOf(StatusKind.EmpowerSlow))),
                                 Mathf.Max(RemainingOf(StatusKind.ChillSlow), RemainingOf(StatusKind.StrikeSlow)));
            return RemainingOf(kind);
        }

        private float RemainingOf(StatusKind kind)
        {
            if (!stacksByKind.TryGetValue(kind, out var stacks) || stacks.Count == 0)
                return 0f;

            // The status stays active until every stack has expired, so Remaining is however
            // long the longest-lived stack has left.
            float longest = 0f;
            foreach (var instance in stacks)
                longest = Mathf.Max(longest, instance.remaining);

            return longest;
        }

        /// <summary>Uses up one charge of a kind and returns its magnitude (0 with none).</summary>
        public float TakeOne(StatusKind kind)
        {
            if (!stacksByKind.TryGetValue(kind, out var stacks) || stacks.Count == 0)
                return 0f;
            int strongest = 0;
            for (int i = 1; i < stacks.Count; i++)
                if (stacks[i].magnitude > stacks[strongest].magnitude)
                    strongest = i;
            float magnitude = stacks[strongest].magnitude;
            stacks.RemoveAt(strongest);
            if (stacks.Count == 0)
                stacksByKind.Remove(kind);
            return magnitude;
        }

        public int StackCount(StatusKind kind)
        {
            return stacksByKind.TryGetValue(kind, out var stacks) ? stacks.Count : 0;
        }

        /// <summary>
        /// Returns the burn damage owed for a step of length deltaTime without applying it -
        /// the caller routes the result through DamageResolver so burn stays on the one damage
        /// path. Call this before Tick(deltaTime) in the same step: it reports damage for the
        /// burn as it stood at the start of the step, then Tick ages the timer (and every other
        /// status) by the same amount. Clamping to the time actually remaining means a burn that
        /// expires mid-step still pays out exactly what it owes, no more and no less.
        /// </summary>
        public float ConsumeBurnDamage(float deltaTime)
        {
            if (!IsActive(StatusKind.Burn))
                return 0f;

            float activeTime = Mathf.Min(deltaTime, Remaining(StatusKind.Burn));
            return Magnitude(StatusKind.Burn) * activeTime;
        }

        /// <summary>ConsumeBurnDamage for Firebob's stacked burn: every stack's damage per second for the part of the step it still runs.</summary>
        public float ConsumeStackedBurnDamage(float deltaTime)
        {
            if (!IsActive(StatusKind.BurnStack))
                return 0f;

            float activeTime = Mathf.Min(deltaTime, Remaining(StatusKind.BurnStack));
            return Magnitude(StatusKind.BurnStack) * activeTime;
        }

        private static StackRule RuleFor(StatusKind kind)
        {
            switch (kind)
            {
                case StatusKind.Burn: return StackRule.Refresh;
                case StatusKind.Slow: return StackRule.StackToCap;
                case StatusKind.Stun: return StackRule.LongestWins;
                case StatusKind.Vulnerability: return StackRule.StackToCapRefreshAll;
                case StatusKind.Invulnerability: return StackRule.LongestWins;
                case StatusKind.Grounded: return StackRule.Refresh;
                case StatusKind.Held: return StackRule.LongestWins;
                case StatusKind.BurnStack: return StackRule.CountToCapRefreshAll;
                case StatusKind.ChillSlow: return StackRule.StrongestRefresh;
                case StatusKind.StrikeSlow: return StackRule.StrongestRefresh;
                case StatusKind.Wound: return StackRule.StrongestRefresh;
                case StatusKind.Barrier: return StackRule.ChargesToCap;
                case StatusKind.AuraSlow: return StackRule.StrongestRefresh;
                case StatusKind.Silenced: return StackRule.LongestWins;
                case StatusKind.EmpowerSlow: return StackRule.StrongestRefresh;
                default: return StackRule.Refresh;
            }
        }
    }
}
