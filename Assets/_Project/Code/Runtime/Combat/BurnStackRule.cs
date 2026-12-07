namespace Overpower.Combat
{
    /// <summary>
    /// Firebob's burn (card B4): every one of his abilities adds one stack, up to GameplayConfig's cap; any new stack restarts the
    /// timer of all of them; each stack burns for GameplayConfig's Burn Per Stack. A source sends OneStack; the victim's own client
    /// fills in the numbers as it lands (Landed), so the three numbers have one home and every source stays a one-liner.
    /// </summary>
    public static class BurnStackRule
    {
        /// <summary>One stack from <paramref name="abilityId"/> (-1 for his flamethrower, a weapon); no numbers until it lands.</summary>
        public static StatusEffectSpec OneStack(int abilityId, int placedMs = 0) =>
            new StatusEffectSpec { kind = StatusKind.BurnStack, abilityId = abilityId, effectPlacedMs = placedMs };

        /// <summary>A stack as it lands on the victim, with the victim's numbers; any other status passes unchanged.</summary>
        public static StatusEffectSpec Landed(in StatusEffectSpec spec, float perStackDamagePerSecond, float seconds)
        {
            StatusEffectSpec landed = spec;
            if (spec.kind != StatusKind.BurnStack)
                return landed;
            landed.magnitude = perStackDamagePerSecond;
            landed.duration = seconds;
            return landed;
        }

        /// <summary>A target in his flamethrower or trail gets a stack on first contact, then one every <paramref name="everySeconds"/>.</summary>
        public static bool StackDue(float lastStackAt, float now, float everySeconds) => now - lastStackAt >= everySeconds;
    }
}
