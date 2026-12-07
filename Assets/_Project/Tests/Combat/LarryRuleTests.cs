using System.Collections.Generic;
using NUnit.Framework;
using Overpower.Combat;
using Overpower.UI;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>Lazer Larry (card B3): standing still turns the laser through walls, the trap's sight and catch, Held as a status,
    /// and Motion Sight's "outlined while moving, fading after it stops".</summary>
    public class LarryRuleTests
    {
        // ---- stand still ---------------------------------------------------------------------------------

        [Test]
        public void TheRingFillsOverTheStandTimeAndIsFullAfterIt()
        {
            Assert.AreEqual(0f, StandStillRule.Fraction(0f, 1.5f), 1e-5f);
            Assert.AreEqual(0.5f, StandStillRule.Fraction(0.75f, 1.5f), 1e-5f);
            Assert.AreEqual(1f, StandStillRule.Fraction(1.5f, 1.5f), 1e-5f);
            Assert.AreEqual(1f, StandStillRule.Fraction(9f, 1.5f), 1e-5f, "never past full");
            Assert.AreEqual(1f, StandStillRule.Fraction(0f, 0f), 1e-5f, "no stand time: always ready");
        }

        [Test]
        public void OnlyAFullRingOnAWeaponWithAThroughWallsFormGoesThroughWalls()
        {
            Assert.IsTrue(StandStillRule.FiresThroughWalls(true, 1f));
            Assert.IsFalse(StandStillRule.FiresThroughWalls(true, 0.99f), "not full yet");
            Assert.IsFalse(StandStillRule.FiresThroughWalls(false, 1f), "today's Mark has no through-walls form");
        }

        [Test]
        public void AStepPastTheToleranceCountsAsMovingAndTurningInPlaceDoesNot()
        {
            Assert.IsFalse(StandStillRule.Moved(new Vector2(3f, 4f), new Vector2(3.05f, 4f), 0.1f), "jitter");
            Assert.IsTrue(StandStillRule.Moved(new Vector2(3f, 4f), new Vector2(3.2f, 4f), 0.1f), "a step");
            Assert.IsTrue(StandStillRule.Moved(new Vector2(3f, 4f), new Vector2(3.08f, 4.08f), 0.1f), "diagonal past the tolerance");
        }

        [Test]
        public void TheTimerCountsWhileStillAndRestartsOnAStepOrAPush()
        {
            var t = new StandStillTimer();
            t.Observe(new Vector3(1f, 0f, 1f), 10f, 0.1f);
            t.Observe(new Vector3(1.02f, 0.5f, 1f), 11f, 0.1f); // a jump up or a tiny drift: still standing
            Assert.AreEqual(1f, t.StoodSeconds(11f), 1e-4f);

            t.Observe(new Vector3(2f, 0f, 1f), 11.5f, 0.1f); // pushed a metre
            Assert.AreEqual(0f, t.StoodSeconds(11.5f), 1e-4f, "a push empties the ring");
            Assert.AreEqual(0.5f, t.StoodSeconds(12f), 1e-4f, "and it counts again from the new spot");

            t.Restart(new Vector3(2f, 0f, 1f), 13f);
            Assert.AreEqual(0f, t.StoodSeconds(13f), 1e-4f);
        }

        [Test]
        public void ADriftThatAddsUpPastTheToleranceAlsoRestarts()
        {
            var t = new StandStillTimer();
            t.Observe(Vector3.zero, 0f, 0.1f);
            t.Observe(new Vector3(0.06f, 0f, 0f), 0.5f, 0.1f);
            t.Observe(new Vector3(0.12f, 0f, 0f), 1f, 0.1f); // two small slides, measured from where he started standing
            Assert.AreEqual(0f, t.StoodSeconds(1f), 1e-4f);
        }

        [Test]
        public void AThroughWallsLineShowsThroughTheFogAndAnyOtherOnlyWhenSeen()
        {
            Assert.IsTrue(StandStillRule.LineShown(true, false));
            Assert.IsTrue(StandStillRule.LineShown(false, true));
            Assert.IsFalse(StandStillRule.LineShown(false, false));
        }

        // ---- the trap ------------------------------------------------------------------------------------

        [Test]
        public void EveryoneSeesTheTrapWhileItArms()
        {
            Assert.AreEqual(MineVisibility.Visible, TrapRule.VisibilityFor(2, 1, armed: false, viewerDistance: 30f, enemySeeRadius: 3f));
            Assert.AreEqual(MineVisibility.Visible, TrapRule.VisibilityFor(1, 1, armed: false, viewerDistance: 30f, enemySeeRadius: 3f));
        }

        [Test]
        public void AnArmedTrapIsAGhostToItsTeamAndSeenByAnEnemyOnlyFromClose()
        {
            Assert.AreEqual(MineVisibility.Ghost, TrapRule.VisibilityFor(1, 1, true, 30f, 3f));
            Assert.AreEqual(MineVisibility.Hidden, TrapRule.VisibilityFor(2, 1, true, 3.5f, 3f));
            Assert.AreEqual(MineVisibility.Visible, TrapRule.VisibilityFor(2, 1, true, 3f, 3f), "at the edge counts");
            Assert.AreEqual(MineVisibility.Hidden, TrapRule.VisibilityFor(-1, -1, true, 30f, 3f), "no team yet is never the owner's team");
        }

        [Test]
        public void TheTrapHoldsTheBodyNearestWhereItSnapped()
        {
            var points = new List<Vector3> { new Vector3(5f, 0f, 0f), new Vector3(0.4f, 1f, 0f), new Vector3(0f, 0f, 0.2f) };
            Assert.AreEqual(2, TrapRule.NearestWithin(points, Vector3.zero, 1f), "height does not count");
            Assert.AreEqual(-1, TrapRule.NearestWithin(points, new Vector3(20f, 0f, 0f), 1f));
            Assert.AreEqual(-1, TrapRule.NearestWithin(new List<Vector3>(), Vector3.zero, 1f));
        }

        // ---- Held ----------------------------------------------------------------------------------------

        [Test]
        public void HeldKeepsTheLongestHoldAndEnds()
        {
            var s = new StatusEffectState(0.6f, 0.6f);
            s.Apply(new StatusEffectSpec { kind = StatusKind.Held, duration = 1.5f });
            s.Apply(new StatusEffectSpec { kind = StatusKind.Held, duration = 1f });
            Assert.AreEqual(1.5f, s.Remaining(StatusKind.Held), 1e-4f, "a second, shorter hold does not cut the first short");
            s.Tick(1.51f);
            Assert.IsFalse(s.IsActive(StatusKind.Held));
        }

        [Test]
        public void HeldIsHarmfulSoItsLengthGoesThroughTheDurationRule() =>
            Assert.AreEqual(0.75f, StatusDurationRule.Effective(StatusKind.Held, 1.5f, 0.5f), 1e-5f);

        [Test]
        public void HeldStopsMovementAbilitiesOnlyAndIsReportedBeforeGrounded()
        {
            Assert.AreEqual(CastBlock.Held, CastGate.ForMovement(CastBlock.None, grounded: false, movesUser: true, held: true));
            Assert.AreEqual(CastBlock.Held, CastGate.ForMovement(CastBlock.None, grounded: true, movesUser: true, held: true));
            Assert.AreEqual(CastBlock.Grounded, CastGate.ForMovement(CastBlock.None, grounded: true, movesUser: true, held: false));
            Assert.AreEqual(CastBlock.None, CastGate.ForMovement(CastBlock.None, grounded: true, movesUser: false, held: true), "the trap does not stop shooting or other abilities");
            Assert.AreEqual(CastBlock.Stunned, CastGate.ForMovement(CastBlock.Stunned, grounded: true, movesUser: true, held: true));
        }

        [Test]
        public void TheLabelReadsStunnedThenHeldThenSlowed()
        {
            Assert.AreEqual(StatusLabel.Stunned, StatusLabelRule.Choose(1f, 1f, 1f));
            Assert.AreEqual(StatusLabel.Held, StatusLabelRule.Choose(0f, 1f, 1f));
            Assert.AreEqual(StatusLabel.Slowed, StatusLabelRule.Choose(0f, 0f, 1f));
            Assert.AreEqual(StatusLabel.None, StatusLabelRule.Choose(0f, 0f, 0f));
            Assert.IsTrue(StatusLabelRule.Look(StatusLabel.Held, "S", Color.blue, "W", Color.yellow, out string text, out Color colour, "H", Color.red));
            Assert.AreEqual("H", text);
            Assert.AreEqual(Color.red, colour);
        }

        // ---- Motion Sight --------------------------------------------------------------------------------

        [Test]
        public void WalkingCountsAsMovingAndStandingDoesNot()
        {
            Assert.IsTrue(MotionSightRule.IsMoving(0.05f, 0.02f, 1f), "2.5 m/s");
            Assert.IsFalse(MotionSightRule.IsMoving(0.01f, 0.02f, 1f), "0.5 m/s: drifting, not walking");
            Assert.IsFalse(MotionSightRule.IsMoving(0.05f, 0f, 1f), "no time passed");
        }

        [Test]
        public void OnlyBodiesWithinTheRadiusOnTheFloorCount()
        {
            Assert.IsTrue(MotionSightRule.InRange(Vector3.zero, new Vector3(12f, 5f, 16f), 20f), "20 m away, height ignored");
            Assert.IsFalse(MotionSightRule.InRange(Vector3.zero, new Vector3(12f, 0f, 16.1f), 20f));
        }

        [Test]
        public void TheOutlineHoldsWhileMovingAndFadesOverHalfASecond()
        {
            Assert.AreEqual(1f, MotionSightRule.OutlineAlpha(0f, 0.5f), 1e-5f);
            Assert.AreEqual(0.5f, MotionSightRule.OutlineAlpha(0.25f, 0.5f), 1e-5f);
            Assert.AreEqual(0f, MotionSightRule.OutlineAlpha(0.5f, 0.5f), 1e-5f);
            Assert.AreEqual(0f, MotionSightRule.OutlineAlpha(3f, 0.5f), 1e-5f);
            Assert.AreEqual(0f, MotionSightRule.OutlineAlpha(-1f, 0.5f), 1e-5f, "never seen moving");
            Assert.AreEqual(0f, MotionSightRule.OutlineAlpha(0.01f, 0f), 1e-5f, "no fade: gone the moment it stops");
        }
    }
}
