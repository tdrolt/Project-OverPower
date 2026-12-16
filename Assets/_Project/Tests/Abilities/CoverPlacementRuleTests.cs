using NUnit.Framework;
using Overpower.Abilities;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>Bruno's Cover (Tudor, round 7): placed at the aim, at most 70% of his gun's range away, turned 30 degrees a press.</summary>
    public class CoverPlacementRuleTests
    {
        [Test]
        public void TheWallGoesWhereHeAimsWithinItsReach()
        {
            Vector3 origin = new Vector3(0, 1, 0);
            Assert.AreEqual(new Vector3(0, 1, 8), CoverPlacementRule.Point(origin, new Vector3(0, 0, 8), Vector3.forward, 3f, 19.6f), "inside: at the aim, at his height");
            Assert.AreEqual(new Vector3(0, 1, 19.6f), CoverPlacementRule.Point(origin, new Vector3(0, 0, 40), Vector3.forward, 3f, 19.6f), "too far: pulled back");
            Assert.AreEqual(new Vector3(0, 1, 3), CoverPlacementRule.Point(origin, new Vector3(0, 0, 1), Vector3.forward, 3f, 19.6f), "too close: pushed out along the aim");
        }

        [Test]
        public void EachPressTurnsTheWall()
        {
            Vector3 right = CoverPlacementRule.Facing(Vector3.forward, 3, 30f);
            Assert.AreEqual(1f, right.x, 1e-4f, "three presses right = 90 degrees right");
            Assert.AreEqual(0f, right.z, 1e-4f);
            Vector3 left = CoverPlacementRule.Facing(Vector3.forward, -1, 30f);
            Assert.Less(left.x, 0f, "a press left turns it left");
        }

        [Test]
        public void TheReachIsAShareOfHisGunsRange()
        {
            Assert.AreEqual(19.6f, CoverPlacementRule.MaxMetres(28f, 0.7f, 3f), 1e-4f);
            Assert.AreEqual(3f, CoverPlacementRule.MaxMetres(2f, 0.7f, 3f), 1e-4f, "never closer than the nearest spot");
        }
    }
}
