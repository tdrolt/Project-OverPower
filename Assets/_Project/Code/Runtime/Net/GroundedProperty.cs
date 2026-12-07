namespace Overpower.Net
{
    /// <summary>
    /// The Player Property that tells every client when a player's Grounded ends, for the sparks at their feet. Grounded is
    /// victim-side like every status: the victim's own client publishes its end as Photon server time when it lands or
    /// restarts, and 0 when death or a respawn clears it. A copy shows it while that time is still ahead.
    /// </summary>
    public static class GroundedProperty
    {
        public const string Key = "gd";

        public static int None() => 0;

        public static int Encode(int endServerMs) => endServerMs == 0 ? 1 : endServerMs; // 0 is "none"

        /// <summary>Never throws: a missing key, 0 or a value of the wrong type reads as not grounded.</summary>
        public static bool TryDecode(object raw, out int endServerMs)
        {
            endServerMs = raw is int value ? value : 0;
            return endServerMs != 0;
        }

        /// <summary>True while the end is still ahead; server time wraps, so the gap is taken unchecked.</summary>
        public static bool Shows(int endServerMs, int nowServerMs) => unchecked(endServerMs - nowServerMs) > 0;
    }
}
