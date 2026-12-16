using UnityEngine;

namespace Overpower.Abilities
{
    /// <summary>Bruno's Cover placement (right click shows it, Space and Shift turn it, right click places it): where the wall goes and which
    /// way it faces.</summary>
    public static class CoverPlacementRule
    {
        /// <summary>The wall's centre: the aimed floor point, kept between minMetres and maxMetres from the caster (flat).</summary>
        public static Vector3 Point(Vector3 origin, Vector3 aimedPoint, Vector3 aimDirection, float minMetres, float maxMetres)
        {
            Vector3 flat = aimedPoint - origin;
            flat.y = 0f;
            float distance = flat.magnitude;
            Vector3 dir = distance > 1e-4f ? flat / distance : new Vector3(aimDirection.x, 0f, aimDirection.z).normalized;
            return origin + dir * Mathf.Clamp(distance, minMetres, Mathf.Max(minMetres, maxMetres));
        }

        /// <summary>The wall's facing: the aim, turned by steps x degrees (positive = to the right, seen from above).</summary>
        public static Vector3 Facing(Vector3 aimDirection, int steps, float degrees)
        {
            Vector3 flat = new Vector3(aimDirection.x, 0f, aimDirection.z);
            if (flat.sqrMagnitude < 1e-6f) flat = Vector3.forward;
            return Quaternion.Euler(0f, steps * degrees, 0f) * flat.normalized;
        }

        /// <summary>The farthest the wall may go: a share of the caster's gun range.</summary>
        public static float MaxMetres(float weaponRange, float share, float minMetres) => Mathf.Max(minMetres, weaponRange * share);
    }
}
