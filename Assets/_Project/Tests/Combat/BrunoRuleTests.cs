using NUnit.Framework;
using Overpower.Combat;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>Bouncey Bruno (card B5): pads go within reach of him and of each other, only bullets pass, a round passes at the middle
    /// of its chord over the pad and leaves the other pad at the same place, a trip reads as a jump between the pads, and Full Auto
    /// swaps the gun to its form only while it runs.</summary>
    public class BrunoRuleTests
    {
        private const float Eps = 1e-4f;

        // ---- placing the pads -----------------------------------------------------------------------------

        [Test]
        public void TheFirstPadGoesAtTheCursorWithinReach()
        {
            Assert.IsTrue(PortalPadRules.TryPlace(Vector3.zero, new Vector3(5f, 0f, 0f), false, Vector3.zero, 12f, 12f, 2f, out Vector3 near));
            Assert.AreEqual(5f, near.x, Eps);

            Assert.IsTrue(PortalPadRules.TryPlace(Vector3.zero, new Vector3(30f, 0f, 0f), false, Vector3.zero, 12f, 12f, 2f, out Vector3 far));
            Assert.AreEqual(12f, far.x, Eps, "pulled back to his reach");
            Assert.AreEqual(0f, far.z, Eps);
        }

        [Test]
        public void TheSecondPadStaysWithinReachOfTheFirst()
        {
            Vector3 first = new Vector3(-10f, 0f, 0f);
            Assert.IsTrue(PortalPadRules.TryPlace(Vector3.zero, new Vector3(10f, 0f, 0f), true, first, 12f, 12f, 2f, out Vector3 second));
            Assert.AreEqual(2f, second.x, Eps, "pulled toward the first pad until 12 m apart");
            Assert.LessOrEqual(Vector3.Distance(Vector3.zero, second), 12f + Eps);
        }

        [Test]
        public void NoSecondPadWhenTheFirstIsTooFarBehindHim()
        {
            Vector3 first = new Vector3(-30f, 0f, 0f);
            Assert.IsFalse(PortalPadRules.TryPlace(Vector3.zero, new Vector3(10f, 0f, 0f), true, first, 12f, 12f, 2f, out _));
        }

        [Test]
        public void TheSecondPadMayNotOverlapTheFirst()
        {
            Vector3 first = new Vector3(3f, 0f, 0f);
            Assert.IsFalse(PortalPadRules.TryPlace(Vector3.zero, new Vector3(4f, 0f, 0f), true, first, 12f, 12f, 2f, out _));
            Assert.IsTrue(PortalPadRules.TryPlace(Vector3.zero, new Vector3(5f, 0f, 0f), true, first, 12f, 12f, 2f, out _));
        }

        [Test]
        public void HeightIsLeftToTheFloor()
        {
            Assert.IsTrue(PortalPadRules.TryPlace(new Vector3(0f, 1f, 0f), new Vector3(30f, 0.2f, 0f), false, Vector3.zero, 12f, 12f, 2f, out Vector3 p));
            Assert.AreEqual(12f, p.x, Eps, "the reach is flat");
            Assert.AreEqual(0.2f, p.y, Eps);
        }

        // ---- which rounds pass ----------------------------------------------------------------------------

        [Test]
        public void OnlyBulletsPass()
        {
            Assert.IsTrue(PortalPadRules.RoundPasses(isWeaponShot: true, explodes: false));
            Assert.IsFalse(PortalPadRules.RoundPasses(isWeaponShot: true, explodes: true), "a rocket");
            Assert.IsFalse(PortalPadRules.RoundPasses(isWeaponShot: false, explodes: false), "the hook and every ability shot");
        }

        // ---- crossing ---------------------------------------------------------------------------------------

        [Test]
        public void ARoundCrossesAtTheMiddleOfItsChord()
        {
            Vector3 pad = new Vector3(5f, 0f, 0.5f);
            float d = PortalPadRules.CrossingDistance(new Vector3(0f, 1f, 0f), Vector3.right, 10f, pad, 1f, false);
            Assert.AreEqual(5f, d, Eps);
        }

        [Test]
        public void TheCrossingFallsInExactlyOneStepWhateverTheFrameRate()
        {
            Vector3 pad = new Vector3(5f, 0f, 0f);
            foreach (float step in new[] { 0.3f, 0.92f, 2.5f })
            {
                int found = 0;
                float at = -1f;
                for (float start = 0f; start < 10f; start += step)
                {
                    float d = PortalPadRules.CrossingDistance(new Vector3(start, 1f, 0f), Vector3.right, step, pad, 1f, start == 0f);
                    if (d >= 0f) { found++; at = start + d; }
                }
                Assert.AreEqual(1, found, "step " + step);
                Assert.AreEqual(5f, at, Eps, "step " + step);
            }
        }

        [Test]
        public void ARoundThatMissesThePadOrHasPassedItDoesNotCross()
        {
            Vector3 pad = new Vector3(5f, 0f, 0f);
            Assert.AreEqual(-1f, PortalPadRules.CrossingDistance(new Vector3(0f, 1f, 2f), Vector3.right, 10f, pad, 1f, false), "wide of it");
            Assert.AreEqual(-1f, PortalPadRules.CrossingDistance(new Vector3(6f, 1f, 0f), Vector3.right, 10f, pad, 1f, false), "already past");
            Assert.AreEqual(-1f, PortalPadRules.CrossingDistance(new Vector3(0f, 1f, 0f), Vector3.right, 3f, pad, 1f, false), "not there yet");
        }

        [Test]
        public void ARoundFiredFromInsideThePadPastItsMiddleCrossesAtOnce()
        {
            Vector3 pad = new Vector3(5f, 0f, 0f);
            Assert.AreEqual(0f, PortalPadRules.CrossingDistance(new Vector3(5.5f, 1f, 0f), Vector3.right, 1f, pad, 1f, true), Eps);
            Assert.AreEqual(-1f, PortalPadRules.CrossingDistance(new Vector3(5.5f, 1f, 0f), Vector3.right, 1f, pad, 1f, false));
        }

        [Test]
        public void ItLeavesTheOtherPadAtTheSamePlaceAndHeight()
        {
            Vector3 exit = PortalPadRules.ExitPoint(new Vector3(5f, 1.2f, 0.4f), new Vector3(5f, 0f, 0f), new Vector3(-3f, 0.5f, 8f));
            Assert.AreEqual(-3f, exit.x, Eps);
            Assert.AreEqual(8.4f, exit.z, Eps);
            Assert.AreEqual(1.7f, exit.y, Eps, "as high above the exit pad as it was above the entry pad");
        }

        // ---- trips and time ---------------------------------------------------------------------------------

        [Test]
        public void ATripIsAJumpFromOnePadToTheOther()
        {
            Vector3 a = new Vector3(0f, 0f, 0f), b = new Vector3(10f, 0f, 0f);
            Assert.IsTrue(PortalPadRules.IsTrip(new Vector3(0.5f, 1f, 0f), new Vector3(10f, 1f, 0f), a, b, 1.5f));
            Assert.IsTrue(PortalPadRules.IsTrip(new Vector3(10f, 1f, 0f), new Vector3(0.2f, 1f, 0f), a, b, 1.5f), "either way");
            Assert.IsFalse(PortalPadRules.IsTrip(new Vector3(0.5f, 1f, 0f), new Vector3(0.6f, 1f, 0f), a, b, 1.5f), "a step");
            Assert.IsFalse(PortalPadRules.IsTrip(new Vector3(5f, 1f, 0f), new Vector3(10f, 1f, 0f), a, b, 1.5f), "walked from elsewhere");
        }

        [Test]
        public void PadsStandTheirTime()
        {
            Assert.IsFalse(PortalPadRules.Expired(19.9f, 20f));
            Assert.IsTrue(PortalPadRules.Expired(20f, 20f));
        }

        // ---- Full Auto ---------------------------------------------------------------------------------------

        [Test]
        public void FullAutoFiresTheFormOnlyWhileRunningAndOnlyIfThereIsOne()
        {
            Assert.IsTrue(FullAutoRule.FiresForm(running: true, hasForm: true));
            Assert.IsFalse(FullAutoRule.FiresForm(running: false, hasForm: true));
            Assert.IsFalse(FullAutoRule.FiresForm(running: true, hasForm: false));
        }

        [Test]
        public void FullAutoRunsForItsSeconds()
        {
            Assert.IsTrue(FullAutoRule.Running(0f, 6f));
            Assert.IsTrue(FullAutoRule.Running(5.9f, 6f));
            Assert.IsFalse(FullAutoRule.Running(6f, 6f));
        }

        [Test]
        public void OnlyTheOwnersOwnRoundsGetABounceFromThePortals()
        {
            Assert.IsTrue(PortalPadRules.GainsBounce(4, 4));
            Assert.IsFalse(PortalPadRules.GainsBounce(5, 4), "another player's round just passes through");
            Assert.IsFalse(PortalPadRules.GainsBounce(4, -1), "pads with no known owner give nothing");
        }
    }
}
