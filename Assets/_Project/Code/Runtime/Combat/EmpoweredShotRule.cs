namespace Overpower.Combat
{
    /// <summary>
    /// Shotgun Silviu's empowered shot (Tudor, round 7): every Empower Every Seconds his next shot hits harder and slows the enemy it hits
    /// (Tudor 19 Dec; it used to silence). It travels in the fire message's charge argument as Marker (above the 0..1 a charge can be, and positive, so
    /// it is never Marcel's turn), so every client builds the same shot.
    /// </summary>
    public static class EmpoweredShotRule
    {
        public const float Marker = 2f;

        public static bool IsEmpowered(float chargeFraction) => chargeFraction > 1.5f;

        /// <summary>The next shot is empowered: the weapon has one and enough time has passed since the last.</summary>
        public static bool Ready(float everySeconds, float secondsSinceLast) => everySeconds > 0f && secondsSinceLast >= everySeconds;

        /// <summary>The shot's damage multiplier with the empowerment on top of what it already carries.</summary>
        public static float Damage(float carried, bool empowered, float empowerMultiplier) => empowered ? carried * empowerMultiplier : carried;
    }
}
