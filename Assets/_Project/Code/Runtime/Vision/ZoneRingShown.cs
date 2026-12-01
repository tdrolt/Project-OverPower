using Overpower.Match;

namespace Overpower.Vision
{
    /// <summary>The capture ring this player's team believes a zone has: the floor's capture front asks this, as the ring on the ground
    /// and the minimap pick theirs, so a capture the team cannot see never shows on its floor.</summary>
    public static class ZoneRingShown
    {
        /// <summary>While the zone switch hides the live state (<paramref name="known"/>), the ring as the team last saw it;
        /// otherwise the live ring.</summary>
        public static CaptureRingState Pick(bool known, CaptureRingState knownRing, CaptureRingState live) => known ? knownRing : live;

        public static CaptureRingState Of(BuildingManager manager, int zone, bool outOfPlay, int nowMs)
        {
            bool known = ZoneKnowledge.TryGetDisplayed(zone, out ZoneView view);
            CaptureRingState live = default;
            if (!known)
            {
                int owner = manager.Current != null ? manager.Current.OwnerOf(zone) : TerritoryMap.Neutral;
                bool attacked = ZonePresenceTracker.Instance != null && ZonePresenceTracker.Instance.IsUnderAttack(zone);
                live = CaptureRingState.From(manager.CaptureProgressOf(zone), owner, attacked, nowMs, outOfPlay);
            }
            return Pick(known, view.Ring, live);
        }
    }
}
