using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>
    /// Heal Herbert's Dome landing: who is shoved where before its wall goes up. Everyone ends outside, enemies, teammates and
    /// Herbert alike (a body whose centre is inside, or whose body still touches the wall from outside), so nobody can be trapped
    /// inside it. Flat: height never counts.
    /// </summary>
    public static class DomeRule
    {
        // Closer than this, a shove has nothing to do. Not a design number.
        public const float MinUsefulMetres = 0.02f;

        // The widest body the wall waits for when working out how long the shove takes. Not a design number: a player's
        // capsule radius is 0.7 m.
        public const float WidestBodyRadius = 0.8f;

        // Below this flat distance from the centre "away from the centre" means nothing and the fallback direction is used.
        private const float CentreTolerance = 0.01f;

        /// <summary>
        /// Which way and how far a body at <paramref name="body"/> (capsule radius <paramref name="bodyRadius"/>) is shoved when a
        /// dome lands at <paramref name="centre"/>, its wall standing on <paramref name="domeRadius"/> and reaching
        /// <paramref name="wallHalfThickness"/> either side of it; the body ends <paramref name="clearance"/> metres clear of the wall.
        /// False when it stays where it is. <paramref name="fallback"/> is the way out for a body exactly on the centre.
        /// </summary>
        public static bool PushPlan(Vector3 centre, Vector3 body, float bodyRadius, float domeRadius, float wallHalfThickness, float clearance,
                                    Vector3 fallback, out Vector3 direction, out float distance)
        {
            direction = Vector3.zero;
            distance = 0f;

            Vector3 offset = body - centre;
            offset.y = 0f;
            float from = offset.magnitude;

            float reach = bodyRadius + wallHalfThickness; // centre distance at which a body touches the wall
            if (from >= domeRadius + reach)
                return false; // already clear of the wall

            float move = domeRadius + reach + clearance - from;
            if (move < MinUsefulMetres)
                return false;

            direction = from >= CentreTolerance ? offset / from : Flat(fallback);
            distance = move;
            return true;
        }

        /// <summary>Seconds the wall waits after landing, so the longest shove (a body on the centre) has finished first;
        /// <paramref name="margin"/> covers the physics step the last bit of the shove lands on.</summary>
        public static float WallUpDelay(float domeRadius, float wallHalfThickness, float clearance, float pushSpeed, float margin) =>
            (domeRadius + wallHalfThickness + WidestBodyRadius + clearance) / Mathf.Max(0.01f, pushSpeed) + Mathf.Max(0f, margin);

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
        }
    }
}
