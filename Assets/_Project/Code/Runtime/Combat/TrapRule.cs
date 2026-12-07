using System.Collections.Generic;
using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>
    /// Lazer Larry's Trap (card B3): who sees it and who it catches. While it arms everyone sees it land; once armed his own team
    /// sees a faded ghost and an enemy sees it only from close by. It holds one body: the one nearest the spot it snapped on.
    /// </summary>
    public static class TrapRule
    {
        /// <summary>What a trap looks like to one viewer right now. localTeam below 0 (no team yet) counts as an enemy.</summary>
        public static MineVisibility VisibilityFor(int localTeam, int ownerTeam, bool armed, float viewerDistance, float enemySeeRadius)
        {
            if (!armed)
                return MineVisibility.Visible;
            if (localTeam >= 0 && localTeam == ownerTeam)
                return MineVisibility.Ghost;
            return viewerDistance <= enemySeeRadius ? MineVisibility.Visible : MineVisibility.Hidden;
        }

        /// <summary>The index of the point nearest <paramref name="at"/> on the floor within <paramref name="radius"/>, or -1.</summary>
        public static int NearestWithin(IReadOnlyList<Vector3> points, Vector3 at, float radius)
        {
            int best = -1;
            float bestSqr = radius * radius;
            for (int i = 0; i < points.Count; i++)
            {
                float dx = points[i].x - at.x, dz = points[i].z - at.z;
                float sqr = dx * dx + dz * dz;
                if (sqr <= bestSqr)
                {
                    best = i;
                    bestSqr = sqr;
                }
            }
            return best;
        }
    }
}
