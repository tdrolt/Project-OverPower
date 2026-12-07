using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>
    /// A pull: one player dragged along the ground to a point in a set time, stopped by walls on the way
    /// (PlayerDisplacement.PullTo moves the body). The points a pull goes to: StopShortOf for the Hook (in front of the
    /// caster), TowardEachOther for two players pulled together (the Link), and a wall point as it is.
    /// </summary>
    public static class PullRule
    {
        // Closer than this, a pull has nothing to do. Not a design number.
        public const float MinUsefulMetres = 0.05f;

        // A pull asked to take no time still has to travel through the sweep step by step.
        private const float MinSeconds = 0.01f;

        /// <summary>Direction, ground distance and speed of a pull from <paramref name="from"/> to <paramref name="to"/>
        /// that takes <paramref name="seconds"/>. False when the point is already reached.</summary>
        public static bool Plan(Vector3 from, Vector3 to, float seconds, out Vector3 direction, out float distance, out float speed)
        {
            Vector3 flat = to - from;
            flat.y = 0f;
            distance = flat.magnitude;
            if (distance < MinUsefulMetres)
            {
                direction = Vector3.zero;
                distance = 0f;
                speed = 0f;
                return false;
            }

            direction = flat / distance;
            speed = distance / Mathf.Max(MinSeconds, seconds);
            return true;
        }

        /// <summary>The point <paramref name="standOff"/> metres from <paramref name="anchor"/> toward the victim, at the
        /// victim's own height; the victim's own spot when it is already that close.</summary>
        public static Vector3 StopShortOf(Vector3 anchor, Vector3 victim, float standOff)
        {
            Vector3 flat = victim - anchor;
            flat.y = 0f;
            float distance = flat.magnitude;
            if (distance <= standOff || distance < MinUsefulMetres)
                return victim;
            Vector3 end = anchor + flat / distance * standOff;
            end.y = victim.y;
            return end;
        }

        /// <summary>Where two players pulled toward each other end: either side of their midpoint, <paramref name="gap"/>
        /// metres apart, each on its own side.</summary>
        public static void TowardEachOther(Vector3 a, Vector3 b, float gap, out Vector3 endA, out Vector3 endB)
        {
            Vector3 mid = (a + b) * 0.5f;
            endA = StopShortOf(mid, a, gap * 0.5f);
            endB = StopShortOf(mid, b, gap * 0.5f);
        }

        /// <summary>Whether a player can be pulled at all: alive, not invulnerable, not inside an enemy-proof respawn bubble.</summary>
        public static bool Accepts(bool alive, bool invulnerable, bool shielded) => alive && !invulnerable && !shielded;
    }
}
