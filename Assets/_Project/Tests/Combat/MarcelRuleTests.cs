using NUnit.Framework;
using Overpower.Combat;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>Missile Marcel (card B7): the guided rocket's bonus, press and turn, and the Link's pairs, window and stun. Literal values,
    /// never the asset's tuning.</summary>
    public class MarcelRuleTests
    {
        // ---- the guided rocket ----------------------------------------------------------------------------

        [Test]
        public void TheBonusGrowsEvenlyWithFlightToItsCap()
        {
            Assert.AreEqual(0f, GuidedRocketRule.Bonus(0f, 20f, 0.4f, false, 0.1f), 1e-5f);
            Assert.AreEqual(0.2f, GuidedRocketRule.Bonus(10f, 20f, 0.4f, false, 0.1f), 1e-5f);
            Assert.AreEqual(0.4f, GuidedRocketRule.Bonus(20f, 20f, 0.4f, false, 0.1f), 1e-5f);
            Assert.AreEqual(0.4f, GuidedRocketRule.Bonus(35f, 20f, 0.4f, false, 0.1f), 1e-5f, "a second leg flies on, the bonus does not");
        }

        [Test]
        public void TheRedirectAddsItsPointsAtOnceButNeverPastTheCap()
        {
            Assert.AreEqual(0.1f, GuidedRocketRule.Bonus(0f, 20f, 0.4f, true, 0.1f), 1e-5f);
            Assert.AreEqual(0.3f, GuidedRocketRule.Bonus(10f, 20f, 0.4f, true, 0.1f), 1e-5f);
            Assert.AreEqual(0.4f, GuidedRocketRule.Bonus(18f, 20f, 0.4f, true, 0.1f), 1e-5f);
            Assert.AreEqual(0f, GuidedRocketRule.Bonus(18f, 20f, 0f, true, 0.1f), 1e-5f, "no cap = not a guided rocket");
        }

        [Test]
        public void TheBonusScalesSpeedDamageAndRadiusAlike()
        {
            Assert.AreEqual(1f, GuidedRocketRule.Scale(0f), 1e-5f);
            Assert.AreEqual(1.3f, GuidedRocketRule.Scale(0.3f), 1e-5f);
            Assert.AreEqual(1f, GuidedRocketRule.Scale(-0.2f), 1e-5f);
        }

        [Test]
        public void APressTurnsAWaitingRocketElseFires()
        {
            Assert.AreEqual(GuidedRocketRule.Press.Redirect, GuidedRocketRule.OnPress(true, true));
            Assert.AreEqual(GuidedRocketRule.Press.Fire, GuidedRocketRule.OnPress(false, true));
        }

        [Test]
        public void ARocketOutOfReachCannotBeTurnedAndThePressDoesNothing()
        {
            Assert.AreEqual(GuidedRocketRule.Press.Redirect, GuidedRocketRule.OnPress(true, true));
            Assert.AreEqual(GuidedRocketRule.Press.Nothing, GuidedRocketRule.OnPress(true, false), "no turn, and no second rocket");
            Assert.AreEqual(GuidedRocketRule.Press.Fire, GuidedRocketRule.OnPress(false, false), "gone off or turned: fire again");
            Assert.AreEqual(GuidedRocketRule.Press.Fire, GuidedRocketRule.OnPress(false, true));
        }

        [Test]
        public void TheRedirectReachIsMeasuredFromHimOnTheFloorPlane()
        {
            Vector3 him = new Vector3(2f, 1f, 2f);
            Assert.IsTrue(GuidedRocketRule.InRedirectReach(new Vector3(17.9f, 3f, 2f), him, 16f));
            Assert.IsFalse(GuidedRocketRule.InRedirectReach(new Vector3(18.1f, 1f, 2f), him, 16f));
            Assert.IsTrue(GuidedRocketRule.InRedirectReach(new Vector3(500f, 1f, 2f), him, 0f), "0 = any distance");
        }

        [Test]
        public void TheFullBonusIsFiftyAndTheRedirectStillAddsTwentyUpToIt()
        {
            Assert.AreEqual(0.25f, GuidedRocketRule.Bonus(10f, 20f, 0.5f, false, 0.2f), 1e-5f);
            Assert.AreEqual(0.2f, GuidedRocketRule.Bonus(0f, 20f, 0.5f, true, 0.2f), 1e-5f, "20 points at once");
            Assert.AreEqual(0.325f, GuidedRocketRule.Bonus(5f, 20f, 0.5f, true, 0.2f), 1e-5f);
            Assert.AreEqual(0.5f, GuidedRocketRule.Bonus(14f, 20f, 0.5f, true, 0.2f), 1e-5f, "capped at 50");
            Assert.AreEqual(1.5f, GuidedRocketRule.Scale(0.5f), 1e-5f);
        }


        // ---- Blink's after-image ----------------------------------------------------------------------------

        [Test]
        public void APressWhileTheAfterImageStandsGoesBackToIt()
        {
            Assert.AreEqual(BlinkAfterImageRule.Press.Return, BlinkAfterImageRule.OnPress(true));
            Assert.AreEqual(BlinkAfterImageRule.Press.Blink, BlinkAfterImageRule.OnPress(false));
        }

        [Test]
        public void TheAfterImageStandsForItsSeconds()
        {
            Assert.IsTrue(BlinkAfterImageRule.Stands(0f, 3f));
            Assert.IsTrue(BlinkAfterImageRule.Stands(2.9f, 3f));
            Assert.IsFalse(BlinkAfterImageRule.Stands(3f, 3f));
            Assert.IsFalse(BlinkAfterImageRule.Stands(0f, 0f), "0 = no after-image (today's Blink)");
        }

        [Test]
        public void ARocketWaitsWhileItFliesUnturnedOrItsEchoIsStillDue()
        {
            Assert.IsTrue(GuidedRocketRule.Waiting(true, true, true, 3f, 1f), "flying, not turned");
            Assert.IsFalse(GuidedRocketRule.Waiting(true, true, false, 0.1f, 1f), "it went off");
            Assert.IsFalse(GuidedRocketRule.Waiting(false, true, true, 0.1f, 1f), "turned already");
            Assert.IsTrue(GuidedRocketRule.Waiting(true, false, false, 0.2f, 1f), "sent, its copy not back yet");
            Assert.IsFalse(GuidedRocketRule.Waiting(true, false, false, 1.5f, 1f), "the echo never came: the gun is free");
        }

        [Test]
        public void ARedirectTravelsAsANegativeChargeNoShotCanHave()
        {
            Assert.IsTrue(GuidedRocketRule.IsRedirect(GuidedRocketRule.RedirectMarker));
            Assert.IsFalse(GuidedRocketRule.IsRedirect(0f));
            Assert.IsFalse(GuidedRocketRule.IsRedirect(1f));
        }

        [Test]
        public void TheTurnedRocketFliesFlatToTheCursorAtMostAWholeFlight()
        {
            Vector3 from = new Vector3(0f, 1.2f, 0f);
            Assert.AreEqual(5f, GuidedRocketRule.LegMetres(from, new Vector3(3f, 0f, 4f), 20f), 1e-4f);
            Assert.AreEqual(20f, GuidedRocketRule.LegMetres(from, new Vector3(30f, 0f, 0f), 20f), 1e-4f);
            Assert.Greater(GuidedRocketRule.LegMetres(from, new Vector3(0f, 0f, 0f), 20f), 0f, "a cursor on the rocket still takes a step");

            Vector3 dir = GuidedRocketRule.LegDirection(from, new Vector3(0f, 0f, -6f), Vector3.right);
            Assert.AreEqual(0f, Vector3.Distance(Vector3.back, dir), 1e-4f, "backwards is fine, and flat");
            Assert.AreEqual(Vector3.right, GuidedRocketRule.LegDirection(from, new Vector3(0f, 0f, 0f), Vector3.right));
        }

        [Test]
        public void HisOwnBlastHurtsHimButNeverATeammate()
        {
            Assert.IsFalse(GuidedRocketRule.BlastSpares(3, 3, 1, 1, hurtsShooter: true), "himself");
            Assert.IsTrue(GuidedRocketRule.BlastSpares(3, 3, 1, 1, hurtsShooter: false));
            Assert.IsTrue(GuidedRocketRule.BlastSpares(3, 4, 1, 1, hurtsShooter: true), "a teammate");
            Assert.IsFalse(GuidedRocketRule.BlastSpares(3, 5, 1, 2, hurtsShooter: true), "an enemy");
        }

        [Test]
        public void ARocketPastHisReachFliesOnlyAFewMetresMore()
        {
            Assert.AreEqual(8f, GuidedRocketRule.MetresLeftOutsideReach(12f, 16f, 8f), 1e-5f);
            Assert.AreEqual(5f, GuidedRocketRule.MetresLeftOutsideReach(5f, 16f, 8f), 1e-5f, "never longer than it had left");
            Assert.AreEqual(-1f, GuidedRocketRule.MetresLeftOutsideReach(12f, 0f, 8f), 1e-5f, "no reach: no limit");
            Assert.AreEqual(-1f, GuidedRocketRule.MetresLeftOutsideReach(12f, 16f, 0f), 1e-5f, "no limit set");
        }

        [Test]
        public void ItsDamageGrowsToItsOwnTop()
        {
            Assert.AreEqual(1f, GuidedRocketRule.DamageScale(0f, 0.5f, 1.35f), 1e-5f, "point-blank: the launch damage");
            Assert.AreEqual(2.35f, GuidedRocketRule.DamageScale(0.5f, 0.5f, 1.35f), 1e-5f, "a full flight");
            Assert.AreEqual(1.675f, GuidedRocketRule.DamageScale(0.25f, 0.5f, 1.35f), 1e-5f, "halfway");
            Assert.AreEqual(1.25f, GuidedRocketRule.DamageScale(0.25f, 0.5f, -1f), 1e-5f, "-1: grows like speed and blast");
        }

        // ---- Link -----------------------------------------------------------------------------------------

        [Test]
        public void TwoPlayersMeetAPlayerGoesToAWallTwoWallsDoNothing()
        {
            Assert.AreEqual(LinkRule.Pair.TwoPlayers, LinkRule.Resolve(true, true, false));
            Assert.AreEqual(LinkRule.Pair.PlayerToWall, LinkRule.Resolve(true, false, false));
            Assert.AreEqual(LinkRule.Pair.PlayerToWall, LinkRule.Resolve(false, true, false));
            Assert.AreEqual(LinkRule.Pair.Nothing, LinkRule.Resolve(false, false, false));
            Assert.AreEqual(LinkRule.Pair.Nothing, LinkRule.Resolve(true, true, true), "one player marked twice");
        }

        [Test]
        public void AlliesAreNeverMarkedAndADeadPlayersMarkClears()
        {
            Assert.IsFalse(LinkRule.CanMark(true, true));
            Assert.IsTrue(LinkRule.CanMark(true, false));
            Assert.IsTrue(LinkRule.CanMark(false, false));
            Assert.IsTrue(LinkRule.MarkHolds(true, true));
            Assert.IsFalse(LinkRule.MarkHolds(true, false));
            Assert.IsTrue(LinkRule.MarkHolds(false, false), "a wall's mark holds");
        }

        [Test]
        public void MarksFartherApartThanTheReachDoNotLink()
        {
            Assert.IsTrue(LinkRule.InReach(Vector3.zero, new Vector3(6f, 3f, 8f), 10f), "flat distance 10");
            Assert.IsFalse(LinkRule.InReach(Vector3.zero, new Vector3(6f, 0f, 8.1f), 10f));
        }

        [Test]
        public void TheSecondShotHasItsWindowAndTheCooldownStartsAtItOrAtTheWindowsEnd()
        {
            Assert.IsTrue(LinkRule.SecondShotOpen(2f, 3f));
            Assert.IsFalse(LinkRule.SecondShotOpen(3f, 3f));
            Assert.IsTrue(LinkRule.CooldownStarts(true, 0.5f, 3f));
            Assert.IsFalse(LinkRule.CooldownStarts(false, 2.9f, 3f));
            Assert.IsTrue(LinkRule.CooldownStarts(false, 3f, 3f));
        }

        [Test]
        public void TheStunIsThePlayersOrTheWallsByThePair()
        {
            Assert.AreEqual(1.5f, LinkRule.StunSeconds(LinkRule.Pair.TwoPlayers, 1.5f, 0.5f), 1e-5f);
            Assert.AreEqual(0.5f, LinkRule.StunSeconds(LinkRule.Pair.PlayerToWall, 1.5f, 0.5f), 1e-5f);
            Assert.AreEqual(0f, LinkRule.StunSeconds(LinkRule.Pair.Nothing, 1.5f, 0.5f), 1e-5f);
        }

        [Test]
        public void TheCountdownShowsWholeSecondsLeftOnTheServerClock()
        {
            Assert.AreEqual(3, LinkRule.CountdownShown(10000, 7500));
            Assert.AreEqual(1, LinkRule.CountdownShown(10000, 9999));
            Assert.AreEqual(0, LinkRule.CountdownShown(10000, 10000));
            Assert.AreEqual(2, LinkRule.CountdownShown(int.MinValue + 500, int.MaxValue - 1000), "across the clock's wrap");
        }
    }
}
