namespace Overpower.Net
{
    /// <summary>
    /// The Player Property that tells every client when a player's Ice barrier (Totem Tobias) ends, for the shell round them. The
    /// barrier lives on its wearer's own client like every status: that client publishes its end as Photon server time when one lands
    /// or is renewed, and 0 the moment a hit uses it up or a respawn clears it. A copy shows it while that time is still ahead.
    /// </summary>
    public static class BarrierProperty
    {
        public const string Key = "br";

        public static int None() => 0;

        public static int Encode(int endServerMs) => endServerMs == 0 ? 1 : endServerMs; // 0 is "none"

        /// <summary>Never throws: a missing key, 0 or a value of the wrong type reads as no barrier.</summary>
        public static bool TryDecode(object raw, out int endServerMs)
        {
            endServerMs = raw is int value ? value : 0;
            return endServerMs != 0;
        }

        /// <summary>True while the end is still ahead; server time wraps, so the gap is taken unchecked.</summary>
        public static bool Shows(int endServerMs, int nowServerMs) => unchecked(endServerMs - nowServerMs) > 0;
    }
}
