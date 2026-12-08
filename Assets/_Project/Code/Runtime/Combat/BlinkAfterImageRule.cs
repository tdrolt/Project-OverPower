namespace Overpower.Combat
{
    /// <summary>
    /// Missile Marcel's Blink: the blink leaves an after-image where he stood for After-image Seconds; pressing Blink again while it stands
    /// sends him back to it for free. The cooldown starts when he goes back or the after-image fades, whichever comes first.
    /// </summary>
    public static class BlinkAfterImageRule
    {
        public enum Press { Blink, Return }

        /// <summary>A press while his after-image stands sends him back to it; any other press blinks.</summary>
        public static Press OnPress(bool afterImageStands) => afterImageStands ? Press.Return : Press.Blink;

        /// <summary>Whether the after-image still stands, <paramref name="secondsSinceBlink"/> after the blink.</summary>
        public static bool Stands(float secondsSinceBlink, float afterImageSeconds) => secondsSinceBlink < afterImageSeconds;
    }
}
