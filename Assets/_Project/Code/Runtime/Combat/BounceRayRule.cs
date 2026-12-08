using System.Collections.Generic;
using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>
    /// Bruno Bounce's ultimate ray: from his gun along his aim it runs to the first wall, reflects off it on the floor plane (the bounce of
    /// his rounds) and runs on, Max Bounces times, until its whole length is used; after the last bounce it stops at the next wall. It
    /// passes through players; each stretch between two bounces that touches an enemy deals Damage Per Second to them, so an enemy crossed
    /// by two stretches takes it twice. Every client traces it the same way from the gun and the aim it sees.
    /// </summary>
    public static class BounceRayRule
    {
        /// <summary>The walls: the first one along <paramref name="direction"/> from <paramref name="from"/> within <paramref name="maxDistance"/>.</summary>
        public delegate bool WallCast(Vector3 from, Vector3 direction, float maxDistance, out float distance, out Vector3 normal);

        // Not a design number: a bounce starts this far off the wall, so the next cast never finds the wall it left.
        public const float Skin = 0.02f;

        /// <summary>Fills <paramref name="points"/> with the ray's corners: the start, every bounce, the end.</summary>
        public static void Trace(Vector3 origin, Vector3 direction, float length, int maxBounces, WallCast cast, List<Vector3> points)
        {
            points.Clear();
            Vector3 heading = new Vector3(direction.x, 0f, direction.z);
            heading = heading.sqrMagnitude > 1e-8f ? heading.normalized : Vector3.forward;
            Vector3 from = origin;
            float left = Mathf.Max(0f, length);
            points.Add(origin);
            for (int bounce = 0; left > 0f; bounce++)
            {
                if (!cast(from, heading, left, out float distance, out Vector3 normal))
                {
                    points.Add(from + heading * left);
                    return;
                }
                Vector3 corner = from + heading * distance;
                points.Add(corner);
                left -= distance;
                Vector3 flatNormal = new Vector3(normal.x, 0f, normal.z);
                if (bounce >= maxBounces || flatNormal.sqrMagnitude < 1e-8f)
                    return;
                flatNormal.Normalize();
                heading = Vector3.Reflect(heading, flatNormal);
                heading.y = 0f;
                heading.Normalize();
                from = corner + flatNormal * Skin;
            }
        }

        /// <summary>The damage one tick deals to an enemy that <paramref name="stretchesTouching"/> stretches of the ray touch.</summary>
        public static float TickDamage(float damagePerSecond, float deltaTime, int stretchesTouching) =>
            Mathf.Max(0f, damagePerSecond) * Mathf.Max(0f, deltaTime) * Mathf.Max(0, stretchesTouching);
    }
}
