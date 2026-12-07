using NUnit.Framework;
using Overpower.Combat;
using Overpower.Net;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>Grounded (a status that blocks movement abilities), the one place status durations pass through, and the pull
    /// (a player dragged to a point over a time) that the Hook uses now and the Link will use later.</summary>
    public class GroundedAndPullRuleTests
    {
        // ---- Grounded as a status ----------------------------------------------------------------------

        [Test]
        public void GroundedRestartsOnEachNewApplication()
        {
            var s = new StatusEffectState(0.6f, 0.6f);
            s.Apply(new StatusEffectSpec { kind = StatusKind.Grounded, duration = 3f });
            s.Tick(2f);
            s.Apply(new StatusEffectSpec { kind = StatusKind.Grounded, duration = 3f });

            Assert.AreEqual(3f, s.Remaining(StatusKind.Grounded), 0.001f, "a new hit starts the full time again");
            Assert.AreEqual(1, s.StackCount(StatusKind.Grounded), "never stacks");
        }

        [Test]
        public void GroundedEndsWhenItsTimeRunsOut()
        {
            var s = new StatusEffectState(0.6f, 0.6f);
            s.Apply(new StatusEffectSpec { kind = StatusKind.Grounded, duration = 3f });
            s.Tick(3.01f);
            Assert.IsFalse(s.IsActive(StatusKind.Grounded));
        }

        [Test]
        public void ClearingOneKindLeavesTheOthers()
        {
            var s = new StatusEffectState(0.6f, 0.6f);
            s.Apply(new StatusEffectSpec { kind = StatusKind.Grounded, duration = 3f });
            s.Apply(new StatusEffectSpec { kind = StatusKind.Slow, duration = 3f, magnitude = 0.5f });
            s.Clear(StatusKind.Grounded);

            Assert.IsFalse(s.IsActive(StatusKind.Grounded));
            Assert.IsTrue(s.IsActive(StatusKind.Slow));
        }

        [Test]
        public void HarmfulDurationsTakeTheMultiplierButInvulnerabilityDoesNot()
        {
            Assert.AreEqual(1.5f, StatusDurationRule.Effective(StatusKind.Grounded, 3f, 0.5f), 0.001f);
            Assert.AreEqual(1f, StatusDurationRule.Effective(StatusKind.Stun, 2f, 0.5f), 0.001f);
            Assert.AreEqual(2f, StatusDurationRule.Effective(StatusKind.Slow, 4f, 0.5f), 0.001f);
            Assert.AreEqual(4f, StatusDurationRule.Effective(StatusKind.Invulnerability, 4f, 0.5f), 0.001f, "a shield is not shortened");
            Assert.AreEqual(3f, StatusDurationRule.Effective(StatusKind.Grounded, 3f, 1f), 0.001f);
            Assert.AreEqual(0f, StatusDurationRule.Effective(StatusKind.Stun, 2f, -1f), 0.001f, "never negative");
        }

        // ---- the gate ----------------------------------------------------------------------------------

        [Test]
        public void GroundedBlocksOnlyAbilitiesThatMoveTheirUser()
        {
            Assert.AreEqual(CastBlock.Grounded, CastGate.ForMovement(CastBlock.None, grounded: true, movesUser: true));
            Assert.AreEqual(CastBlock.None, CastGate.ForMovement(CastBlock.None, grounded: true, movesUser: false));
            Assert.AreEqual(CastBlock.None, CastGate.ForMovement(CastBlock.None, grounded: false, movesUser: true));
        }

        [Test]
        public void ActorWideReasonsStillWinOverGrounded()
        {
            Assert.AreEqual(CastBlock.Dead, CastGate.ForMovement(CastBlock.Dead, true, true));
            Assert.AreEqual(CastBlock.Stunned, CastGate.ForMovement(CastBlock.Stunned, true, true));
        }

        [Test]
        public void GroundedWinsOverRechargingSoTheSlotSaysWhy()
        {
            CastBlock block = CastGate.ForAbility(CastGate.ForMovement(CastBlock.None, true, true), true, false, true);
            Assert.AreEqual(CastBlock.Grounded, block);
        }

        // ---- the published end time ----------------------------------------------------------------

        [Test]
        public void TheGroundedPropertyRoundTripsAndRefusesStrangeValues()
        {
            Assert.IsTrue(GroundedProperty.TryDecode(GroundedProperty.Encode(123456), out int end));
            Assert.AreEqual(123456, end);
            Assert.IsFalse(GroundedProperty.TryDecode(GroundedProperty.None(), out _), "none published");
            Assert.IsFalse(GroundedProperty.TryDecode(null, out _));
            Assert.IsFalse(GroundedProperty.TryDecode("x", out _));
        }

        [Test]
        public void GroundedShowsOnACopyOnlyBeforeItsEnd()
        {
            Assert.IsTrue(GroundedProperty.Shows(endServerMs: 5000, nowServerMs: 4000));
            Assert.IsFalse(GroundedProperty.Shows(5000, 5000));
            Assert.IsTrue(GroundedProperty.Shows(int.MinValue + 10, int.MaxValue - 10), "server time wraps");
        }

        // ---- the pull ------------------------------------------------------------------------------------

        [Test]
        public void APullCoversTheGroundDistanceInTheGivenTime()
        {
            Assert.IsTrue(PullRule.Plan(new Vector3(0f, 1f, 0f), new Vector3(0f, 0f, 7.5f), 0.3f,
                out Vector3 dir, out float distance, out float speed));
            Assert.AreEqual(7.5f, distance, 0.001f, "measured on the ground, height ignored");
            Assert.AreEqual(25f, speed, 0.001f);
            Assert.AreEqual(0f, dir.y, 0.0001f);
            Assert.AreEqual(1f, dir.z, 0.0001f);
        }

        [Test]
        public void NoPullWhenAlreadyThere()
        {
            Assert.IsFalse(PullRule.Plan(Vector3.zero, new Vector3(0.01f, 0f, 0f), 0.3f, out _, out _, out _));
        }

        [Test]
        public void AZeroTimePullIsStillAFastMoveNotADivideByZero()
        {
            Assert.IsTrue(PullRule.Plan(Vector3.zero, new Vector3(4f, 0f, 0f), 0f, out _, out float distance, out float speed));
            Assert.AreEqual(4f, distance, 0.001f);
            Assert.IsFalse(float.IsInfinity(speed) || float.IsNaN(speed));
            Assert.Greater(speed, 100f);
        }

        [Test]
        public void AHookPullEndsTheStandOffInFrontOfTheCasterOnTheVictimsSide()
        {
            Vector3 end = PullRule.StopShortOf(anchor: new Vector3(0f, 0f, 0f), victim: new Vector3(9f, 0.5f, 0f), standOff: 1.5f);
            Assert.AreEqual(1.5f, end.x, 0.001f);
            Assert.AreEqual(0f, end.z, 0.001f);
            Assert.AreEqual(0.5f, end.y, 0.001f, "kept at the victim's own height");
        }

        [Test]
        public void AVictimAlreadyInsideTheStandOffIsNotPulledAway()
        {
            Vector3 victim = new Vector3(1f, 0f, 0f);
            Vector3 end = PullRule.StopShortOf(Vector3.zero, victim, 1.5f);
            Assert.AreEqual(victim, end);
        }

        [Test]
        public void TwoPlayersPulledTogetherMeetAtTheirMidpointWithAGap()
        {
            PullRule.TowardEachOther(new Vector3(-5f, 0f, 0f), new Vector3(5f, 0f, 0f), gap: 1.5f, out Vector3 endA, out Vector3 endB);
            Assert.AreEqual(-0.75f, endA.x, 0.001f);
            Assert.AreEqual(0.75f, endB.x, 0.001f);
        }

        [Test]
        public void OnlyALivingVulnerableUnshieldedPlayerIsPulled()
        {
            Assert.IsTrue(PullRule.Accepts(alive: true, invulnerable: false, shielded: false));
            Assert.IsFalse(PullRule.Accepts(true, true, false), "invulnerable");
            Assert.IsFalse(PullRule.Accepts(true, false, true), "respawn bubble");
            Assert.IsFalse(PullRule.Accepts(false, false, false), "dead");
        }
    }
}
