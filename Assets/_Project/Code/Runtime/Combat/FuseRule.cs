using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>Firebob's Fuse (card B4): when it goes off, how far its warning ring has grown and who the blast reaches.</summary>
    public static class FuseRule
    {
        public static bool Explodes(float elapsed, float fuseSeconds) => elapsed >= fuseSeconds;

        public static float RingRadius(float elapsed, float fuseSeconds, float radius) =>
            fuseSeconds <= 0f ? radius : radius * Mathf.Clamp01(elapsed / fuseSeconds);

        /// <summary>His overheat burst: once, the moment his heat locks him out while alive, when the burst has a reach.</summary>
        public static bool OverheatBursts(bool wasLockedOut, bool lockedOut, float radius, bool alive) =>
            lockedOut && !wasLockedOut && radius > 0f && alive;

        public static bool Catches(Vector3 centre, Vector3 target, float radius)
        {
            Vector3 offset = target - centre;
            offset.y = 0f;
            return offset.sqrMagnitude <= radius * radius;
        }
    }
}
