using System.Collections.Generic;
using NUnit.Framework;
using Overpower.Combat;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>Bruno Bounce's ultimate ray: it reflects off walls on the floor plane up to its bounces, spends one length across all its
    /// stretches, stops at the wall after its last bounce, and each stretch touching an enemy deals its damage. Literal values.</summary>
    public class BrunoRayRuleTests
    {
        private const float Eps = 1e-3f;

        // A square room 20 m across round the origin: the walls at x = +-10 and z = +-10.
        private static bool Room(Vector3 from, Vector3 direction, float maxDistance, out float distance, out Vector3 normal)
        {
            distance = float.MaxValue;
            normal = Vector3.zero;
            if (direction.x > 1e-6f) Take((10f - from.x) / direction.x, Vector3.left, ref distance, ref normal);
            if (direction.x < -1e-6f) Take((-10f - from.x) / direction.x, Vector3.right, ref distance, ref normal);
            if (direction.z > 1e-6f) Take((10f - from.z) / direction.z, Vector3.back, ref distance, ref normal);
            if (direction.z < -1e-6f) Take((-10f - from.z) / direction.z, Vector3.forward, ref distance, ref normal);
            return distance <= maxDistance;
        }

        private static void Take(float t, Vector3 n, ref float distance, ref Vector3 normal)
        {
            if (t >= 0f && t < distance)
            {
                distance = t;
                normal = n;
            }
        }

        private static bool Nothing(Vector3 from, Vector3 direction, float maxDistance, out float distance, out Vector3 normal)
        {
            distance = 0f;
            normal = Vector3.zero;
            return false;
        }

        [Test]
        public void WithNoWallItRunsItsWholeLengthStraight()
        {
            var points = new List<Vector3>();
            BounceRayRule.Trace(new Vector3(1f, 1.2f, 0f), Vector3.forward, 30f, 5, Nothing, points);
            Assert.AreEqual(2, points.Count);
            Assert.AreEqual(new Vector3(1f, 1.2f, 30f), points[1]);
        }

        [Test]
        public void ItReflectsOffAWallLikeHisRoundsAndKeepsItsHeight()
        {
            var points = new List<Vector3>();
            Vector3 aim = new Vector3(1f, 0f, 1f).normalized;
            BounceRayRule.Trace(new Vector3(0f, 1.2f, 0f), aim, 20f, 5, Room, points);
            Assert.AreEqual(10f, points[1].x, Eps, "the first wall");
            Assert.AreEqual(10f, points[1].z, Eps, "a corner: the x wall is found first or with z");
            Assert.AreEqual(1.2f, points[1].y, Eps);

            points.Clear();
            BounceRayRule.Trace(new Vector3(0f, 1f, 0f), Vector3.right, 25f, 5, Room, points);
            Assert.AreEqual(3, points.Count, "start, one bounce, end");
            Assert.AreEqual(10f, points[1].x, Eps);
            Assert.AreEqual(10f - 15f, points[2].x, 0.05f, "back the way it came for what is left of 25 m");
        }

        [Test]
        public void ItSpendsOneLengthAcrossEveryStretch()
        {
            var points = new List<Vector3>();
            BounceRayRule.Trace(new Vector3(0f, 1f, 0f), Vector3.right, 45f, 5, Room, points);
            float total = 0f;
            for (int i = 1; i < points.Count; i++)
                total += Vector3.Distance(points[i - 1], points[i]);
            Assert.AreEqual(45f, total, 0.1f);
            Assert.AreEqual(4, points.Count, "10 + 20 + 15: two bounces, then the end in the open");
        }

        [Test]
        public void AfterItsLastBounceItStopsAtTheNextWall()
        {
            var points = new List<Vector3>();
            BounceRayRule.Trace(new Vector3(0f, 1f, 0f), Vector3.right, 500f, 5, Room, points);
            Assert.AreEqual(7, points.Count, "start, five bounces, and the wall it stops on");
            Assert.AreEqual(-10f, points[6].x, 0.05f);

            BounceRayRule.Trace(new Vector3(0f, 1f, 0f), Vector3.right, 500f, 0, Room, points);
            Assert.AreEqual(2, points.Count, "0 bounces: a straight ray to the wall");
        }

        [Test]
        public void EachStretchTouchingAnEnemyDealsItsDamage()
        {
            Assert.AreEqual(1f, BounceRayRule.TickDamage(10f, 0.1f, 1), 1e-5f);
            Assert.AreEqual(2f, BounceRayRule.TickDamage(10f, 0.1f, 2), 1e-5f, "crossed by two stretches: twice");
            Assert.AreEqual(0f, BounceRayRule.TickDamage(10f, 0.1f, 0), 1e-5f);
        }
    }
}
