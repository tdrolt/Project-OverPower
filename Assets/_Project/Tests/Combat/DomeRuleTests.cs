using System.Collections.Generic;
using NUnit.Framework;
using Overpower.Combat;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>Heal Herbert's Dome (card B2): who the landing shoves where, and the one rule every projectile asks for its
    /// speed inside a dome. Literal test numbers, never the asset's.</summary>
    public class DomeRuleTests
    {
        private const float Radius = 2f;
        private const float Body = 0.4f;
        private const float Clear = 0.1f;

        // The rule never asks whose body it is: teammates and Herbert are shoved out like enemies, so nobody is trapped inside.
        private static bool Plan(float x, out Vector3 dir, out float dist) =>
            DomeRule.PushPlan(Vector3.zero, new Vector3(x, 0f, 0f), Body, Radius, 0f, Clear, Vector3.forward, out dir, out dist);

        // ---- the landing shove --------------------------------------------------------------------------

        [Test]
        public void ABodyInsideIsShovedJustOutsideTheWall()
        {
            Assert.IsTrue(Plan(0.5f, out Vector3 dir, out float dist));
            Assert.AreEqual(Vector3.right, dir);
            Assert.AreEqual(2.5f - 0.5f, dist, 1e-4f);
        }

        [Test]
        public void ABodyOnTheCentreGoesOutTheFallbackWay()
        {
            Assert.IsTrue(DomeRule.PushPlan(Vector3.zero, Vector3.zero, Body, Radius, 0f, Clear, new Vector3(0f, 3f, -2f), out Vector3 dir, out float dist));
            Assert.AreEqual(Vector3.back, dir, "flattened and normalised");
            Assert.AreEqual(2.5f, dist, 1e-4f);
        }

        [Test]
        public void ABodyOnTheWallLineGoesOutEvenWhenItsCentreIsInside()
        {
            Assert.IsTrue(Plan(1.8f, out Vector3 dir, out float dist));
            Assert.AreEqual(Vector3.right, dir, "never pulled in: nobody ends up inside");
            Assert.AreEqual(0.7f, dist, 1e-4f);
        }

        [Test]
        public void ABodyClearOfTheWallStays()
        {
            Assert.IsFalse(Plan(2.45f, out _, out _));
            Assert.IsFalse(Plan(3f, out _, out _));
        }

        [Test]
        public void HeightDoesNotCount()
        {
            Assert.IsTrue(DomeRule.PushPlan(new Vector3(0f, 5f, 0f), new Vector3(0f, 0f, 1f), Body, Radius, 0f, Clear, Vector3.right,
                                            out Vector3 dir, out float dist));
            Assert.AreEqual(Vector3.forward, dir);
            Assert.AreEqual(1.5f, dist, 1e-4f);
        }

        [Test]
        public void AThickWallIsClearedFromItsOuterFace()
        {
            const float half = 0.15f;
            Assert.IsTrue(DomeRule.PushPlan(Vector3.zero, new Vector3(0.5f, 0f, 0f), Body, Radius, half, Clear, Vector3.forward, out _, out float outDist));
            Assert.AreEqual(2f + half + Body + Clear - 0.5f, outDist, 1e-4f, "ends clear of the wall's outer face");

            Assert.IsTrue(DomeRule.PushPlan(Vector3.zero, new Vector3(1.5f, 0f, 0f), Body, Radius, half, Clear, Vector3.forward, out Vector3 dir, out float dist),
                          "touching the wall's inner face");
            Assert.AreEqual(Vector3.right, dir);
            Assert.AreEqual(2f + half + Body + Clear - 1.5f, dist, 1e-4f);
            Assert.IsFalse(DomeRule.PushPlan(Vector3.zero, new Vector3(2.6f, 0f, 0f), Body, Radius, half, Clear, Vector3.forward, out _, out _),
                           "already clear of the outer face stays");
        }

        [Test]
        public void TheWallWaitsForTheLongestShove()
        {
            float delay = DomeRule.WallUpDelay(Radius, 0.15f, Clear, 20f, 0.05f);
            Assert.AreEqual((Radius + 0.15f + DomeRule.WidestBodyRadius + Clear) / 20f + 0.05f, delay, 1e-5f);
            Assert.Greater(delay * 20f, Radius + 0.15f + 0.7f + Clear, "an enemy on the centre is out before the wall is up");
        }

        // ---- projectiles in a dome ----------------------------------------------------------------------

        private static readonly List<SlowZone> OneDome = new List<SlowZone> { new SlowZone(Vector3.zero, Radius, 0.1f) };

        [Test]
        public void WithoutAZoneAShotFliesAtFullSpeed()
        {
            Assert.AreEqual(1f, ProjectileSlowRule.MultiplierAt(Vector3.zero, new List<SlowZone>()));
            Assert.AreEqual(3f, ProjectileSlowRule.Travel(Vector3.zero, Vector3.right, 3f, new List<SlowZone>(), out bool slowed));
            Assert.IsFalse(slowed);
        }

        [Test]
        public void InsideAZoneAShotFliesAtItsMultiplierWhateverItsHeight()
        {
            Assert.AreEqual(0.1f, ProjectileSlowRule.MultiplierAt(new Vector3(1f, 1.2f, 1f), OneDome), 1e-6f);
            Assert.AreEqual(1f, ProjectileSlowRule.MultiplierAt(new Vector3(2.1f, 1.2f, 0f), OneDome));
        }

        [Test]
        public void OverlappingZonesDoNotStackTheSlowestWins()
        {
            var two = new List<SlowZone> { new SlowZone(Vector3.zero, 2f, 0.1f), new SlowZone(new Vector3(1f, 0f, 0f), 2f, 0.05f) };
            Assert.AreEqual(0.05f, ProjectileSlowRule.MultiplierAt(new Vector3(0.5f, 0f, 0f), two), 1e-6f);
        }

        [Test]
        public void AShotInsideCrawls()
        {
            Assert.AreEqual(0.1f, ProjectileSlowRule.Travel(Vector3.zero, Vector3.right, 1f, OneDome, out bool slowed), 1e-4f);
            Assert.IsTrue(slowed);
        }

        [Test]
        public void AShotEnteringSlowsAtTheWallNotAFrameLater()
        {
            // 1 m to the wall at full speed (half the frame), then half a frame at a tenth: 0.1 m more.
            Assert.AreEqual(1.1f, ProjectileSlowRule.Travel(new Vector3(-3f, 1f, 0f), Vector3.right, 2f, OneDome, out bool slowed), 1e-4f);
            Assert.IsTrue(slowed);
        }

        [Test]
        public void AShotLeavingIsAtFullSpeedAgainOutside()
        {
            // 0.05 m to the wall at a tenth (half the frame), then half a frame at full speed: 0.5 m more.
            Assert.AreEqual(0.55f, ProjectileSlowRule.Travel(new Vector3(1.95f, 0f, 0f), Vector3.right, 1f, OneDome, out _), 1e-4f);
        }

        [Test]
        public void AVeryFastShotCannotJumpTheDome()
        {
            // 1 m to the wall is a tenth of the frame; the other nine tenths at a tenth of 10 m: 0.9 m in.
            Assert.AreEqual(1.9f, ProjectileSlowRule.Travel(new Vector3(-3f, 0f, 0f), Vector3.right, 10f, OneDome, out _), 1e-4f);
        }

        [Test]
        public void AShotPassingBesideTheDomeIsNotSlowed()
        {
            Assert.AreEqual(6f, ProjectileSlowRule.Travel(new Vector3(-3f, 0f, 2.5f), Vector3.right, 6f, OneDome, out bool slowed), 1e-4f);
            Assert.IsFalse(slowed);
        }

        [Test]
        public void ASlowedRocketEndsAtItsFullSpeedFlightTime()
        {
            Assert.IsTrue(ProjectileSlowRule.FlightTimeOver(1.5f, true, 27f, 18f));
            Assert.IsFalse(ProjectileSlowRule.FlightTimeOver(1.49f, true, 27f, 18f));
            Assert.IsFalse(ProjectileSlowRule.FlightTimeOver(9f, false, 27f, 18f), "an unslowed rocket keeps ending on its range");
        }

        [Test]
        public void TheDomeBlinksInItsLastQuarter()
        {
            Assert.AreEqual(1f, DomeRule.BlinkBrightness(5f, 8f, 0.25f, 0.4f, 3f, 0.3f), 1e-5f, "5 of 8 s left: steady");
            Assert.AreEqual(1f, DomeRule.BlinkBrightness(2f, 8f, 0.25f, 0f, 3f, 0.3f), 1e-5f, "the last 2 s: bright half of a blink");
            Assert.AreEqual(0.3f, DomeRule.BlinkBrightness(2f, 8f, 0.25f, 0.25f, 3f, 0.3f), 1e-5f, "and the dim half");
            Assert.AreEqual(1f, DomeRule.BlinkBrightness(1f, 0f, 0.25f, 0.25f, 3f, 0.3f), 1e-5f, "a dome with no end never blinks");
        }
    }
}
