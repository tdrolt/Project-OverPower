namespace Overpower.Abilities
{
    /// <summary>Missile Marcel's Second Chance: a death inside the window after the cast brings him back at his after-image, once.</summary>
    public static class SecondChanceRule
    {
        public static bool Armed(bool cast, bool used, float secondsSinceCast, float windowSeconds) =>
            cast && !used && secondsSinceCast >= 0f && secondsSinceCast <= windowSeconds;

        /// <summary>The health he comes back with: what he had at the cast, at least 1, at most his max.</summary>
        public static float ReviveHealth(float healthAtCast, float maxHealth) => System.Math.Max(1f, System.Math.Min(maxHealth, healthAtCast));
    }
}
