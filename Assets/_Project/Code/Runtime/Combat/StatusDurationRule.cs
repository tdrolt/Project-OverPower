namespace Overpower.Combat
{
    /// <summary>
    /// The one place a status's length is decided as it lands (PlayerStatusEffects.Apply). Every harmful kind takes the
    /// victim's multiplier (1 today; an item that shortens statuses sets it below 1); Invulnerability is a protection
    /// and keeps its full length.
    /// </summary>
    public static class StatusDurationRule
    {
        public static bool IsHarmful(StatusKind kind) => kind != StatusKind.Invulnerability;

        public static float Effective(StatusKind kind, float duration, float harmfulMultiplier)
        {
            if (!IsHarmful(kind))
                return duration;
            float scaled = duration * harmfulMultiplier;
            return scaled > 0f ? scaled : 0f;
        }
    }
}
