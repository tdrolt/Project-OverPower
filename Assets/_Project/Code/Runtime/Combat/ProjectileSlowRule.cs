using System.Collections.Generic;
using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>A flat circle on the floor (an upright cylinder) inside which projectiles fly at Speed Multiplier of their speed.</summary>
    public readonly struct SlowZone
    {
        public readonly Vector2 Centre; // world X, Z
        public readonly float Radius;
        public readonly float SpeedMultiplier;

        public SlowZone(Vector3 centre, float radius, float speedMultiplier)
        {
            Centre = new Vector2(centre.x, centre.z);
            Radius = radius;
            SpeedMultiplier = speedMultiplier;
        }
    }

    /// <summary>
    /// The one rule every projectile's movement asks: how fast may a shot fly at this point (Heal Herbert's Dome, and any later
    /// slowing zone). Overlapping zones never stack, the slowest wins. Travel splits a frame's flight at every zone edge it
    /// crosses, so a fast bullet does not skip the first metre of a dome nor keep crawling for a frame after leaving it.
    /// </summary>
    public static class ProjectileSlowRule
    {
        // A zone can slow a shot almost to a stop, never to a standstill: Travel divides by the multiplier.
        public const float MinMultiplier = 0.01f;

        // A point this close past a zone edge already counts as the far side, so a shot resting exactly on an edge is never stuck there.
        private const float EdgeStep = 0.0005f;

        // Edges one frame can cross: in and out of two overlapping zones. Past this the rest of the frame keeps the last speed.
        private const int MaxPieces = 8;

        public static float MultiplierAt(Vector3 point, IReadOnlyList<SlowZone> zones)
        {
            float slowest = 1f;
            if (zones == null)
                return slowest;
            var at = new Vector2(point.x, point.z);
            for (int i = 0; i < zones.Count; i++)
            {
                SlowZone zone = zones[i];
                if ((at - zone.Centre).sqrMagnitude < zone.Radius * zone.Radius)
                    slowest = Mathf.Min(slowest, Mathf.Max(MinMultiplier, zone.SpeedMultiplier));
            }
            return slowest;
        }

        /// <summary>How far a shot starting at <paramref name="from"/> along unit <paramref name="direction"/> flies in a frame in which,
        /// unslowed, it would fly <paramref name="fullDistance"/>. <paramref name="slowed"/> says whether any of it was inside a zone.</summary>
        public static float Travel(Vector3 from, Vector3 direction, float fullDistance, IReadOnlyList<SlowZone> zones, out bool slowed)
        {
            slowed = false;
            if (zones == null || zones.Count == 0 || fullDistance <= 0f)
                return fullDistance;

            float travelled = 0f;
            float frameLeft = 1f;
            for (int piece = 0; piece < MaxPieces && frameLeft > 0f; piece++)
            {
                Vector3 here = from + direction * travelled;
                float multiplier = MultiplierAt(here + direction * EdgeStep, zones);
                if (multiplier < 1f)
                    slowed = true;

                float reach = fullDistance * multiplier * frameLeft;
                float edge = NextEdge(here, direction, zones);
                if (edge >= reach || piece == MaxPieces - 1)
                    return travelled + reach;

                travelled += edge;
                frameLeft -= edge / (fullDistance * multiplier);
            }
            return travelled;
        }

        /// <summary>Distance along the shot to the nearest zone edge ahead of it (past EdgeStep), or infinity.</summary>
        private static float NextEdge(Vector3 here, Vector3 direction, IReadOnlyList<SlowZone> zones)
        {
            float nearest = float.PositiveInfinity;
            var d = new Vector2(direction.x, direction.z);
            float a = d.sqrMagnitude;
            if (a < 1e-8f)
                return nearest; // straight up or down: never crosses an upright edge

            for (int i = 0; i < zones.Count; i++)
            {
                Vector2 p = new Vector2(here.x, here.z) - zones[i].Centre;
                float b = 2f * Vector2.Dot(p, d);
                float c = p.sqrMagnitude - zones[i].Radius * zones[i].Radius;
                float disc = b * b - 4f * a * c;
                if (disc < 0f)
                    continue;
                float root = Mathf.Sqrt(disc);
                float near = (-b - root) / (2f * a);
                float far = (-b + root) / (2f * a);
                if (near > EdgeStep && near < nearest)
                    nearest = near;
                else if (far > EdgeStep && far < nearest)
                    nearest = far;
            }
            return nearest;
        }

        /// <summary>A rocket that was slowed ends where it is once it has flown as long as its whole range takes at full speed.</summary>
        public static bool FlightTimeOver(float secondsFlown, bool wasSlowed, float maxRange, float speed) =>
            wasSlowed && speed > 0f && secondsFlown >= maxRange / speed;
    }
}
