using NUnit.Framework;
using Overpower.Combat;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>A laser whose shot follows the aim through its wind-up: what freezes it, how another screen turns the line, when a lost line goes.</summary>
    public class FollowBeamRuleTests
    {
        [Test]
        public void AStunOrADeathHoldsTheAimAndItStaysHeld()
        {
            Assert.IsFalse(FollowBeamRule.AimHeld(false, true, false), "alive and free: it follows him");
            Assert.IsTrue(FollowBeamRule.AimHeld(false, true, true), "stunned");
            Assert.IsTrue(FollowBeamRule.AimHeld(false, false, false), "dead");
            Assert.IsTrue(FollowBeamRule.AimHeld(true, true, false), "the stun ended first: still held");
        }

        [Test]
        public void OnlyADeathHoldsWhereTheBeamLeavesFrom()
        {
            Assert.IsFalse(FollowBeamRule.BodyHeld(false, true));
            Assert.IsTrue(FollowBeamRule.BodyHeld(false, false));
            Assert.IsTrue(FollowBeamRule.BodyHeld(true, true), "a respawn does not move it");
        }

        private static Vector3 TurnFor(float seconds, int fps)
        {
            Vector3 d = Vector3.forward;
            for (int i = 0; i < Mathf.RoundToInt(seconds * fps); i++)
                d = FollowBeamRule.Turned(d, Vector3.right, 20f, 1f / fps);
            return d;
        }

        [Test]
        public void TheLineTurnsTheSameAtAnyFrameRateAndNeverPastTheAim()
        {
            Assert.Less(Vector3.Angle(TurnFor(0.1f, 30), TurnFor(0.1f, 120)), 0.5f);
            float left = Vector3.Angle(TurnFor(0.1f, 60), Vector3.right);
            Assert.Greater(left, 1f, "smoothed, not snapped");
            Assert.Less(left, 20f, "and well on its way after a tenth of a second");
            Assert.Less(Vector3.Angle(FollowBeamRule.Turned(Vector3.forward, Vector3.right, 20f, 5f), Vector3.right), 0.1f, "a long frame ends on the aim");
        }

        [Test]
        public void TheLineIsFlatAndKeepsItsDirectionWithoutOneToTurnTo()
        {
            Assert.AreEqual(Vector3.forward, FollowBeamRule.Turned(Vector3.forward, Vector3.zero, 20f, 0.1f));
            Assert.AreEqual(Vector3.right, FollowBeamRule.Turned(Vector3.zero, Vector3.right, 20f, 0.1f));
            Assert.AreEqual(0f, FollowBeamRule.Turned(Vector3.forward, new Vector3(1f, 3f, 0f), 20f, 0.1f).y, 1e-5f);
        }

        [Test]
        public void ALineWhoseBeamNeverCameGoesAwayAfterTheGrace()
        {
            Assert.IsFalse(FollowBeamRule.LineLost(0.65f, 0.65f, 0.5f), "the beam is due");
            Assert.IsFalse(FollowBeamRule.LineLost(1.1f, 0.65f, 0.5f), "a late message");
            Assert.IsTrue(FollowBeamRule.LineLost(1.2f, 0.65f, 0.5f));
        }
    }
}
