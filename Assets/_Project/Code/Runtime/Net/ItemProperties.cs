namespace Overpower.Net
{
    /// <summary>
    /// The two Player Properties the items live in: the carried items (ItemLoadout.Encode, written by the owner on every buy) and the end of
    /// the OverPower window as Photon server time (0 = closed). Every client reads them to show the aura and to apply an attacker's items on
    /// its own victim-side hits; no RPC.
    /// </summary>
    public static class ItemProperties
    {
        public const string ItemsKey = "itm";
        public const string WindowKey = "opw";

        public static int NoWindow() => 0;

        public static int EncodeWindow(int endServerMs) => endServerMs == 0 ? 1 : endServerMs; // 0 is "closed"

        /// <summary>Never throws: a missing key, 0 or a value of the wrong type reads as closed.</summary>
        public static bool TryDecodeWindow(object raw, out int endServerMs)
        {
            endServerMs = raw is int value ? value : 0;
            return endServerMs != 0;
        }

        /// <summary>True while the end is still ahead; server time wraps, so the gap is taken unchecked.</summary>
        public static bool WindowOpen(int endServerMs, int nowServerMs) => unchecked(endServerMs - nowServerMs) > 0;

        /// <summary>The carried-items code, 0 (nothing) for a missing key or a wrong type.</summary>
        public static int ReadItems(object raw) => raw is int code ? code : 0;
    }
}
