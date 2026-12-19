using NUnit.Framework;
using Overpower.Combat;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>The weak spot on a body: it faces a side of the world and not of the body, only guns through it count, and a new one replaces it.</summary>
    public class WeakSpotTests
    {
        private GameObject body;
        private WeakSpot spot;

        [SetUp]
        public void SetUp()
        {
            body = new GameObject("body");
            spot = WeakSpot.Ensure(body);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(body);

        private static DamageInfo Shot(Vector3 flying, int weapon = 3, int ability = -1, DamageSource source = DamageSource.Projectile, int actor = 1, int team = 0) =>
            new DamageInfo(20f, actor, team, weapon, source, false, Vector3.zero, ability, shotDirection: flying);

        private void Open(float side) => spot.Open(side, 30f, 0.1f, 6f, 1, 0, null, 51, null);

        [Test]
        public void TurningTheBodyChangesNothing()
        {
            Open(90f);
            for (int yaw = 0; yaw < 360; yaw += 45)
            {
                body.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                Assert.IsTrue(spot.Takes(Shot(Vector3.left)), "turned " + yaw);
                Assert.IsFalse(spot.Takes(Shot(Vector3.right)), "turned " + yaw);
            }
        }

        [Test]
        public void OnlyGunsCountAndTheBonusIsTheMissilesOwn()
        {
            Assert.IsFalse(spot.Takes(Shot(Vector3.left)), "closed");
            Open(90f);
            Assert.IsTrue(spot.Takes(Shot(Vector3.left)));
            Assert.IsTrue(spot.Takes(Shot(Vector3.left, source: DamageSource.Splash)), "a rocket's blast on the one it struck");
            Assert.IsFalse(spot.Takes(Shot(Vector3.left, weapon: -1, ability: 48)), "an ability");
            Assert.IsFalse(spot.Takes(Shot(Vector3.left, source: DamageSource.Burn)));
            Assert.IsFalse(spot.Takes(Shot(Vector3.zero)));
            Assert.IsFalse(spot.Takes(Shot(Vector3.left, actor: 5, team: 1)), "another team's gun");
            Assert.AreEqual(22f, spot.Boosted(20f), 1e-4f);
        }

        [Test]
        public void ANewOneReplacesTheOldAndClosingEndsIt()
        {
            Open(90f);
            Open(0f);
            Assert.IsFalse(spot.Takes(Shot(Vector3.left)));
            Assert.IsTrue(spot.Takes(Shot(Vector3.back)));
            spot.Close();
            Assert.IsFalse(spot.IsOpen);
            Assert.IsFalse(spot.Takes(Shot(Vector3.back)));
        }

        [Test]
        public void OneOpenedAfterItsTimeNeverOpens()
        {
            spot.Open(90f, 30f, 0.1f, 0f, 1, 0, null, 51, null);
            Assert.IsFalse(spot.IsOpen);
        }
    }
}
