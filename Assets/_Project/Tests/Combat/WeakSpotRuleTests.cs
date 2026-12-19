using NUnit.Framework;
using Overpower.Combat;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>The weak spot's angles, fixed in the world: which shots come in through the zone, and whose shots count.</summary>
    public class WeakSpotRuleTests
    {
        private const float Zone = 30f;
        private const int Charlie = 1, Ally = 2, Enemy = 5, Third = 8;

        private static Vector3 Flying(float x, float z) => new Vector3(x, 0f, z);
        private static Vector3 From(Vector3 shooter, Vector3 enemy) => (enemy - shooter).normalized;
        private static bool Counts(Vector3 shot, float side, int actor = Charlie, int team = 0, bool open = true, bool weapon = true) =>
            WeakSpotRule.Counts(open, weapon, shot, side, Zone, Charlie, 0, actor, team);

        [Test]
        public void ABearingIsAUnityYRotation()
        {
            Assert.AreEqual(0f, WeakSpotRule.Bearing(Vector3.forward), 1e-4f);
            Assert.AreEqual(90f, WeakSpotRule.Bearing(Vector3.right), 1e-4f);
            Assert.AreEqual(-90f, WeakSpotRule.Bearing(Vector3.left), 1e-4f);
            foreach (float b in new[] { -135f, -20f, 45f, 170f })
            {
                Assert.AreEqual(0f, (Quaternion.Euler(0f, b, 0f) * Vector3.forward - WeakSpotRule.Along(b)).magnitude, 1e-4f);
                Assert.AreEqual(b, WeakSpotRule.Bearing(WeakSpotRule.Along(b)), 1e-3f);
            }
        }

        [Test]
        public void TheSideIsWhereTheMissileCameFrom()
        {
            Assert.AreEqual(90f, WeakSpotRule.SideFrom(Flying(-1f, 0f)), 1e-3f, "flying toward -X it came from +X");
            Assert.AreEqual(-135f, WeakSpotRule.SideFrom(WeakSpotRule.Along(45f)), 1e-3f, "a curved flight counts by its last heading");
        }

        [Test]
        public void AShotFromTheMissilesSideCountsUpToFifteenDegreesOff()
        {
            float side = WeakSpotRule.SideFrom(Flying(-1f, 0f));
            Assert.IsTrue(Counts(From(new Vector3(10f, 0f, 0f), Vector3.zero), side), "down the missile's own line");
            Assert.IsTrue(Counts(From(new Vector3(10f, 0f, 2.5f), Vector3.zero), side), "14 degrees off");
            Assert.IsFalse(Counts(From(new Vector3(10f, 0f, 3f), Vector3.zero), side), "16.7 degrees off");
            Assert.IsFalse(Counts(From(new Vector3(-10f, 0f, 0f), Vector3.zero), side), "from behind");
            Assert.IsTrue(Counts(-WeakSpotRule.Along(side + 15f), side), "exactly on the edge");
            Assert.IsFalse(Counts(-WeakSpotRule.Along(side + 15.2f), side));
        }

        [Test]
        public void TheZoneMovesWithTheEnemyAndKeepsItsDirection()
        {
            float side = WeakSpotRule.SideFrom(Flying(-1f, 0f));
            Assert.IsFalse(Counts(From(new Vector3(10f, 0f, 0f), new Vector3(0f, 0f, 20f)), side), "he walked away, the shooter stayed");
            Assert.IsTrue(Counts(From(new Vector3(10f, 0f, 20f), new Vector3(0f, 0f, 20f)), side));
        }

        [Test]
        public void ABouncedRoundCountsByItsLastLegWhereverBrunoStands()
        {
            float side = WeakSpotRule.SideFrom(Flying(-1f, 0f));
            Assert.IsTrue(Counts(Flying(-1f, 0f), side, Ally));
        }

        [Test]
        public void TheZoneWorksAcrossTheBackOfTheCompass()
        {
            Assert.IsTrue(WeakSpotRule.Inside(-178f, 175f, Zone), "7 degrees apart, not 353");
            Assert.IsFalse(WeakSpotRule.Inside(-160f, 175f, Zone));
        }

        [Test]
        public void OnlyTheOpenersTeamsGunsCount()
        {
            float side = 90f;
            Vector3 shot = Flying(-1f, 0f);
            Assert.IsTrue(Counts(shot, side));
            Assert.IsTrue(Counts(shot, side, Ally, 0), "an ally");
            Assert.IsFalse(Counts(shot, side, Enemy, 1), "the marked enemy's own team");
            Assert.IsFalse(Counts(shot, side, Third, 2), "a third team");
            Assert.IsFalse(Counts(shot, side, weapon: false), "an ability or a burn");
            Assert.IsFalse(Counts(shot, side, open: false), "closed");
            Assert.IsFalse(Counts(Vector3.zero, side), "a blast that only splashes has no direction");
            Assert.IsFalse(Counts(Vector3.down, side));
        }

        [Test]
        public void TheBonusIsAShareOfTheHit() => Assert.AreEqual(38.5f, WeakSpotRule.Boosted(35f, 0.1f), 1e-4f);
    }
}
