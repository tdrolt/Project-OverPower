using NUnit.Framework;
using Overpower.Combat;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>The controlled drone (an attachment in no kit today): its flight, leash, dart and tag, and who shares its sight.</summary>
    public class ControlledDroneRuleTests
    {
        private const float Eps = 1e-4f;

        [Test]
        public void TheDroneFliesAlongTheSteerAtItsSpeedAndKeepsItsHeight()
        {
            Vector3 from = new Vector3(2f, 1f, 3f);
            Vector3 at = ControlledDroneRule.PositionAt(from, Vector3.forward, 12f, 0.5f, Vector3.zero, 30f);
            Assert.AreEqual(2f, at.x, Eps);
            Assert.AreEqual(9f, at.z, Eps, "12 m/s for half a second");
            Assert.AreEqual(1f, at.y, Eps);
            Assert.AreEqual(from, ControlledDroneRule.PositionAt(from, Vector3.zero, 12f, 3f, Vector3.zero, 30f), "no keys: it hovers");
            Assert.AreEqual(from, ControlledDroneRule.PositionAt(from, Vector3.right, 12f, -1f, Vector3.zero, 30f), "not before the steer");
            Vector3 fast = ControlledDroneRule.PositionAt(Vector3.zero, new Vector3(3f, 5f, 0f), 12f, 1f, Vector3.zero, 30f);
            Assert.AreEqual(12f, fast.x, Eps, "a steer longer than 1 is no faster; its height is ignored");
            Assert.AreEqual(0f, fast.y, Eps);
        }

        [Test]
        public void TheDroneStopsAtTheLeash()
        {
            Vector3 centre = new Vector3(10f, 0f, 10f);
            Vector3 at = ControlledDroneRule.PositionAt(centre, Vector3.right, 12f, 10f, centre, 30f);
            Assert.AreEqual(40f, at.x, Eps, "120 m of flying ends 30 m out");
            Assert.AreEqual(10f, at.z, Eps);
            Vector3 high = ControlledDroneRule.Leashed(centre, new Vector3(10f, 5f, 70f), 30f);
            Assert.AreEqual(40f, high.z, Eps);
            Assert.AreEqual(5f, high.y, Eps, "only the floor plan counts");
            Vector3 inside = new Vector3(20f, 2f, 15f);
            Assert.AreEqual(inside, ControlledDroneRule.Leashed(centre, inside, 30f));
        }

        [Test]
        public void TheDroneStopsAtTheArenaEdge()
        {
            Assert.AreEqual(Vector3.forward, ControlledDroneRule.SteerKept(Vector3.forward, true));
            Assert.AreEqual(Vector3.zero, ControlledDroneRule.SteerKept(Vector3.forward, false));
        }

        [Test]
        public void ControlEndsOnASecondPressTheTimeAStunOrDeath()
        {
            Assert.AreEqual(DroneEnd.None, ControlledDroneRule.Step(false, 4.99f, 5f, false, true));
            Assert.AreEqual(DroneEnd.TimeUp, ControlledDroneRule.Step(false, 5f, 5f, false, true));
            Assert.AreEqual(DroneEnd.PressedAgain, ControlledDroneRule.Step(true, 1f, 5f, false, true));
            Assert.AreEqual(DroneEnd.Stunned, ControlledDroneRule.Step(true, 1f, 5f, true, true), "a stun wins over the press");
            Assert.AreEqual(DroneEnd.Died, ControlledDroneRule.Step(true, 6f, 5f, true, false), "death wins over everything");
        }

        [Test]
        public void OneDartAFlightAndOnlyWhileFlying()
        {
            Assert.IsTrue(ControlledDroneRule.MayFireDart(true, false));
            Assert.IsFalse(ControlledDroneRule.MayFireDart(true, true));
            Assert.IsFalse(ControlledDroneRule.MayFireDart(false, false));
        }

        [Test]
        public void ASteerIsSentWhenTheKeysChangeAndNotTooOften()
        {
            Assert.IsTrue(ControlledDroneRule.SendsSteer(Vector3.zero, Vector3.forward, 0.2f, 0.1f));
            Assert.IsFalse(ControlledDroneRule.SendsSteer(Vector3.forward, Vector3.forward, 0.2f, 0.1f), "same keys: nothing to send");
            Assert.IsFalse(ControlledDroneRule.SendsSteer(Vector3.zero, Vector3.forward, 0.05f, 0.1f), "too soon after the last one");
            Assert.IsTrue(ControlledDroneRule.SendsSteer(Vector3.forward, Vector3.zero, 0.1f, 0.1f), "letting go is a change");
        }

        [Test]
        public void TheDartTagsTheFirstEnemyPassesFriendsAndStopsOnWalls()
        {
            Assert.AreEqual(DartContact.Tags, ControlledDroneRule.Contact(true, 1, 0, 2, 1, true));
            Assert.AreEqual(DartContact.PassesThrough, ControlledDroneRule.Contact(true, 1, 0, 3, 0, true), "a teammate");
            Assert.AreEqual(DartContact.PassesThrough, ControlledDroneRule.Contact(true, 1, 0, 1, 0, true), "Charlie himself");
            Assert.AreEqual(DartContact.PassesThrough, ControlledDroneRule.Contact(true, 1, 0, 2, 1, false), "a knocked-out enemy");
            Assert.AreEqual(DartContact.Stops, ControlledDroneRule.Contact(false, 1, 0, -1, -1, false), "a wall");
        }

        [Test]
        public void TheTagMarkShowsToTheTaggedAndToCharliesTeam()
        {
            Assert.IsTrue(ControlledDroneRule.ShowsTagMark(true, false));
            Assert.IsTrue(ControlledDroneRule.ShowsTagMark(false, true));
            Assert.IsFalse(ControlledDroneRule.ShowsTagMark(false, false), "a third team does not see it");
        }

        [Test]
        public void OnlyHisTeamSharesWhatTheDroneSees()
        {
            Assert.IsTrue(ControlledDroneRule.SharesSight(2, 2));
            Assert.IsFalse(ControlledDroneRule.SharesSight(1, 2));
            Assert.IsFalse(ControlledDroneRule.SharesSight(-1, -1), "no team known: nobody shares");
        }
    }
}
