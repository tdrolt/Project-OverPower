namespace Overpower.Combat
{
    /// <summary>
    /// The one place a status's length is decided as it lands (PlayerStatusEffects.Apply). Stuns, holds, grounding and slows (the
    /// items' slows too) take the victim's multiplier (Tenacity sets it below 1); burns, vulnerability, wounds and every protection keep
    /// their full length.
    /// </summary>
    public static class StatusDurationRule
    {
        public static bool Shortens(StatusKind kind) =>
            kind == StatusKind.Stun || kind == StatusKind.Held || kind == StatusKind.Grounded || kind == StatusKind.Silenced
            || kind == StatusKind.Slow || kind == StatusKind.ChillSlow || kind == StatusKind.StrikeSlow || kind == StatusKind.AuraSlow
            || kind == StatusKind.EmpowerSlow;

        public static float Effective(StatusKind kind, float duration, float harmfulMultiplier)
        {
            if (!Shortens(kind))
                return duration;
            float scaled = duration * harmfulMultiplier;
            return scaled > 0f ? scaled : 0f;
        }
    }
}
