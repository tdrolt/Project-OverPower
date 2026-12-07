namespace Overpower.Net
{
    /// <summary>
    /// The Player Property that tells every client how many of Firebob's burn stacks a player carries and when they end, for the
    /// flames on their body. Victim-side like every status: the burning player's own client publishes it when a stack lands and
    /// clears it on a respawn; a copy shows the stacks while the end is still ahead.
    /// </summary>
    public static class BurnStackProperty
    {
        public const string Key = "bs";

        public static object None() => null;

        public static object Encode(int stacks, int endServerMs) => new[] { stacks, endServerMs };

        /// <summary>Never throws: a missing key or a value of the wrong shape reads as no stacks.</summary>
        public static bool TryDecode(object raw, out int stacks, out int endServerMs)
        {
            stacks = 0;
            endServerMs = 0;
            if (!(raw is int[] pair) || pair.Length < 2 || pair[0] <= 0)
                return false;
            stacks = pair[0];
            endServerMs = pair[1];
            return true;
        }

        /// <summary>The stacks while their end is still ahead, else 0; server time wraps, so the gap is taken unchecked.</summary>
        public static int ShownStacks(int stacks, int endServerMs, int nowServerMs) =>
            unchecked(endServerMs - nowServerMs) > 0 ? stacks : 0;
    }
}
