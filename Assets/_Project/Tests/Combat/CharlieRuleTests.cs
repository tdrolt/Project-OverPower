using NUnit.Framework;
using Overpower.Combat;
using Overpower.UI;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>Charge Charlie (card B6): the charge levels and what each pays (damage, hop, pierce), the drone's flight, leash, dart and
    /// tag and who shares its sight, how a Sonic Pulse push ends, and the Sky beam's ticks and steering.</summary>
    public class CharlieRuleTests
    {
        private const float Eps = 1e-4f;

        // ---- the charge levels ----------------------------------------------------------------------------

        [Test]
        public void AHoldReachesLevelOneThenLevelTwoAtTheirTimes()
        {
            Assert.AreEqual(0, ChargeLevelRule.Level(0f, 0.5f, 1.2f), "a tap");
            Assert.AreEqual(0, ChargeLevelRule.Level(0.49f, 0.5f, 1.2f));
            Assert.AreEqual(1, ChargeLevelRule.Level(0.5f, 0.5f, 1.2f));
            Assert.AreEqual(1, ChargeLevelRule.Level(1.19f, 0.5f, 1.2f));
            Assert.AreEqual(2, ChargeLevelRule.Level(1.2f, 0.5f, 1.2f));
            Assert.AreEqual(2, ChargeLevelRule.Level(5f, 0.5f, 1.2f));
        }

        [Test]
        public void AFullChargeFractionIsLevelTwoDespiteRounding()
        {
            float held = ChargeLevelRule.HeldSeconds(1f, 1.2f);
            Assert.AreEqual(2, ChargeLevelRule.Level(held, 0.5f, 1.2f));
            float atStep = ChargeLevelRule.HeldSeconds(0.5f / 1.2f, 1.2f);
            Assert.AreEqual(1, ChargeLevelRule.Level(atStep, 0.5f, 1.2f), "the fraction of level 1's time is level 1");
        }

        [Test]
        public void HeldSecondsIsTheFractionOfTheFullChargeAndIgnoresNonsense()
        {
            Assert.AreEqual(0.6f, ChargeLevelRule.HeldSeconds(0.5f, 1.2f), Eps);
            Assert.AreEqual(1.2f, ChargeLevelRule.HeldSeconds(3f, 1.2f), Eps);
            Assert.AreEqual(0f, ChargeLevelRule.HeldSeconds(float.NaN, 1.2f));
            Assert.AreEqual(0f, ChargeLevelRule.HeldSeconds(-1f, 1.2f));
        }

        [Test]
        public void EachLevelDealsItsOwnDamage()
        {
            Assert.AreEqual(12f, ChargeLevelRule.Damage(0, 12f, 28f, 48f));
            Assert.AreEqual(28f, ChargeLevelRule.Damage(1, 12f, 28f, 48f));
            Assert.AreEqual(48f, ChargeLevelRule.Damage(2, 12f, 28f, 48f));
        }

        [Test]
        public void TheHopGrowsWithTheLevelOnlyWhileMoving()
        {
            Vector3 back = new Vector3(0f, 0f, -1f);
            Assert.AreEqual(0f, ChargeLevelRule.HopMetres(0, 1f, 1.5f, back, false), "a tap does not hop");
            Assert.AreEqual(1f, ChargeLevelRule.HopMetres(1, 1f, 1.5f, back, false));
            Assert.AreEqual(1.5f, ChargeLevelRule.HopMetres(2, 1f, 1.5f, back, false));
            Assert.AreEqual(0f, ChargeLevelRule.HopMetres(2, 1f, 1.5f, Vector3.zero, false), "standing still = no hop");
            Assert.AreEqual(0f, ChargeLevelRule.HopMetres(2, 1f, 1.5f, back * 0.05f, false), "a stick at rest is still");
            Assert.AreEqual(0f, ChargeLevelRule.HopMetres(2, 1f, 1.5f, back, true), "held by a trap: no hop");
        }

        [Test]
        public void TheHopGoesTheWayHeMovesFlat()
        {
            Vector3 dir = ChargeLevelRule.HopDirection(new Vector3(0.3f, 0.5f, -0.4f));
            Assert.AreEqual(0f, dir.y, Eps);
            Assert.AreEqual(1f, dir.magnitude, Eps);
            Assert.AreEqual(0.6f, dir.x, Eps);
            Assert.AreEqual(Vector3.zero, ChargeLevelRule.HopDirection(Vector3.zero));
        }

        [Test]
        public void OnlyTheTopLevelPierces()
        {
            Assert.IsFalse(ChargeLevelRule.Pierces(0, 2));
            Assert.IsFalse(ChargeLevelRule.Pierces(1, 2));
            Assert.IsTrue(ChargeLevelRule.Pierces(2, 2));
            Assert.IsFalse(ChargeLevelRule.Pierces(2, 0), "0 = never pierces");
        }

        [Test]
        public void TheRingTickSitsWhereLevelOneIsReached()
        {
            Assert.AreEqual(0.5f / 1.2f, ChargeLevelRule.StepFraction(0.5f, 1.2f), Eps);
            Assert.AreEqual(1f, ChargeLevelRule.StepFraction(1.2f, 1.2f), Eps);
            Assert.AreEqual(0f, ChargeLevelRule.StepFraction(0.5f, 0f));
        }

        // ---- the drone ------------------------------------------------------------------------------------

        [Test]
        public void TheDroneFliesAlongTheSteerAtItsSpeedAndKeepsItsHeight()
        {
            Vector3 from = new Vector3(2f, 1f, 3f);
            Vector3 at = ScoutDroneRule.PositionAt(from, Vector3.forward, 12f, 0.5f, Vector3.zero, 30f);
            Assert.AreEqual(2f, at.x, Eps);
            Assert.AreEqual(9f, at.z, Eps, "12 m/s for half a second");
            Assert.AreEqual(1f, at.y, Eps);
            Assert.AreEqual(from, ScoutDroneRule.PositionAt(from, Vector3.zero, 12f, 3f, Vector3.zero, 30f), "no keys: it hovers");
            Assert.AreEqual(from, ScoutDroneRule.PositionAt(from, Vector3.right, 12f, -1f, Vector3.zero, 30f), "not before the steer");
            Vector3 fast = ScoutDroneRule.PositionAt(Vector3.zero, new Vector3(3f, 5f, 0f), 12f, 1f, Vector3.zero, 30f);
            Assert.AreEqual(12f, fast.x, Eps, "a steer longer than 1 is no faster; its height is ignored");
            Assert.AreEqual(0f, fast.y, Eps);
        }

        [Test]
        public void TheDroneStopsAtTheLeash()
        {
            Vector3 centre = new Vector3(10f, 0f, 10f);
            Vector3 at = ScoutDroneRule.PositionAt(centre, Vector3.right, 12f, 10f, centre, 30f);
            Assert.AreEqual(40f, at.x, Eps, "120 m of flying ends 30 m out");
            Assert.AreEqual(10f, at.z, Eps);
            Vector3 high = ScoutDroneRule.Leashed(centre, new Vector3(10f, 5f, 70f), 30f);
            Assert.AreEqual(40f, high.z, Eps);
            Assert.AreEqual(5f, high.y, Eps, "only the floor plan counts");
            Vector3 inside = new Vector3(20f, 2f, 15f);
            Assert.AreEqual(inside, ScoutDroneRule.Leashed(centre, inside, 30f));
        }

        [Test]
        public void TheDroneStopsAtTheArenaEdge()
        {
            Assert.AreEqual(Vector3.forward, ScoutDroneRule.SteerKept(Vector3.forward, true));
            Assert.AreEqual(Vector3.zero, ScoutDroneRule.SteerKept(Vector3.forward, false));
        }

        [Test]
        public void ControlEndsOnASecondPressTheTimeAStunOrDeath()
        {
            Assert.AreEqual(DroneEnd.None, ScoutDroneRule.Step(false, 4.99f, 5f, false, true));
            Assert.AreEqual(DroneEnd.TimeUp, ScoutDroneRule.Step(false, 5f, 5f, false, true));
            Assert.AreEqual(DroneEnd.PressedAgain, ScoutDroneRule.Step(true, 1f, 5f, false, true));
            Assert.AreEqual(DroneEnd.Stunned, ScoutDroneRule.Step(true, 1f, 5f, true, true), "a stun wins over the press");
            Assert.AreEqual(DroneEnd.Died, ScoutDroneRule.Step(true, 6f, 5f, true, false), "death wins over everything");
        }

        [Test]
        public void OneDartAFlightAndOnlyWhileFlying()
        {
            Assert.IsTrue(ScoutDroneRule.MayFireDart(true, false));
            Assert.IsFalse(ScoutDroneRule.MayFireDart(true, true));
            Assert.IsFalse(ScoutDroneRule.MayFireDart(false, false));
        }

        [Test]
        public void ASteerIsSentWhenTheKeysChangeAndNotTooOften()
        {
            Assert.IsTrue(ScoutDroneRule.SendsSteer(Vector3.zero, Vector3.forward, 0.2f, 0.1f));
            Assert.IsFalse(ScoutDroneRule.SendsSteer(Vector3.forward, Vector3.forward, 0.2f, 0.1f), "same keys: nothing to send");
            Assert.IsFalse(ScoutDroneRule.SendsSteer(Vector3.zero, Vector3.forward, 0.05f, 0.1f), "too soon after the last one");
            Assert.IsTrue(ScoutDroneRule.SendsSteer(Vector3.forward, Vector3.zero, 0.1f, 0.1f), "letting go is a change");
        }

        [Test]
        public void TheDartTagsTheFirstEnemyPassesFriendsAndStopsOnWalls()
        {
            Assert.AreEqual(DartContact.Tags, ScoutDroneRule.Contact(true, 1, 0, 2, 1, true));
            Assert.AreEqual(DartContact.PassesThrough, ScoutDroneRule.Contact(true, 1, 0, 3, 0, true), "a teammate");
            Assert.AreEqual(DartContact.PassesThrough, ScoutDroneRule.Contact(true, 1, 0, 1, 0, true), "Charlie himself");
            Assert.AreEqual(DartContact.PassesThrough, ScoutDroneRule.Contact(true, 1, 0, 2, 1, false), "a knocked-out enemy");
            Assert.AreEqual(DartContact.Stops, ScoutDroneRule.Contact(false, 1, 0, -1, -1, false), "a wall");
        }

        [Test]
        public void TheTagMarkShowsToTheTaggedAndToCharliesTeam()
        {
            Assert.IsTrue(ScoutDroneRule.ShowsTagMark(true, false));
            Assert.IsTrue(ScoutDroneRule.ShowsTagMark(false, true));
            Assert.IsFalse(ScoutDroneRule.ShowsTagMark(false, false), "a third team does not see it");
        }

        [Test]
        public void OnlyHisTeamSharesWhatTheDroneSees()
        {
            Assert.IsTrue(ScoutDroneRule.SharesSight(2, 2));
            Assert.IsFalse(ScoutDroneRule.SharesSight(1, 2));
            Assert.IsFalse(ScoutDroneRule.SharesSight(-1, -1), "no team known: nobody shares");
        }

        // ---- Sonic Pulse ----------------------------------------------------------------------------------

        [Test]
        public void APushStoppedBySomethingStunsAndOneThatRunsItsWayslows()
        {
            Assert.AreEqual(PulseEnding.Stun, SonicPulseRule.Ending(true, false, 0.3f, 2f));
            Assert.AreEqual(PulseEnding.Slow, SonicPulseRule.Ending(false, true, 0.3f, 2f));
            Assert.AreEqual(PulseEnding.Nothing, SonicPulseRule.Ending(false, false, 0.3f, 2f), "replaced by a newer push");
            Assert.AreEqual(PulseEnding.Nothing, SonicPulseRule.Ending(false, true, 0f, 2f), "today's pulse has no slow");
            Assert.AreEqual(PulseEnding.Nothing, SonicPulseRule.Ending(false, true, 0.3f, 0f));
        }

        // ---- Sky beam -------------------------------------------------------------------------------------

        [Test]
        public void TheBeamTicksAfterTheWarningThenEverySecond()
        {
            Assert.AreEqual(0, SkyBeamRule.TicksDue(0f, 0.5f, 1f, 3));
            Assert.AreEqual(0, SkyBeamRule.TicksDue(0.49f, 0.5f, 1f, 3), "the ring warns first");
            Assert.AreEqual(1, SkyBeamRule.TicksDue(0.5f, 0.5f, 1f, 3));
            Assert.AreEqual(1, SkyBeamRule.TicksDue(1.49f, 0.5f, 1f, 3));
            Assert.AreEqual(2, SkyBeamRule.TicksDue(1.5f, 0.5f, 1f, 3));
            Assert.AreEqual(3, SkyBeamRule.TicksDue(2.5f, 0.5f, 1f, 3));
            Assert.AreEqual(3, SkyBeamRule.TicksDue(30f, 0.5f, 1f, 3), "never more than its ticks");
        }

        [Test]
        public void TheBeamIsOverAfterItsLastTickAndLinger()
        {
            Assert.IsFalse(SkyBeamRule.Over(2.6f, 0.5f, 1f, 3, 0.4f));
            Assert.IsTrue(SkyBeamRule.Over(2.9f, 0.5f, 1f, 3, 0.4f));
        }

        [Test]
        public void TwoMoreTicksMakeTheBeamBurnTwoSecondsLonger()
        {
            Assert.AreEqual(4, SkyBeamRule.TicksDue(4.49f, 0.5f, 1f, 5));
            Assert.AreEqual(5, SkyBeamRule.TicksDue(4.5f, 0.5f, 1f, 5), "the fifth lands 4 s after the first");
            Assert.IsFalse(SkyBeamRule.Over(4.6f, 0.5f, 1f, 5, 0.4f));
            Assert.IsTrue(SkyBeamRule.Over(4.9f, 0.5f, 1f, 5, 0.4f), "2 s after a 3-tick beam would end");
        }

        [Test]
        public void ASteeredBeamMovesTowardTheCursorAtItsSpeedAndStops()
        {
            Vector3 from = new Vector3(0f, 1f, 0f);
            Vector3 to = new Vector3(10f, 0f, 0f);
            Assert.AreEqual(3f, SkyBeamRule.CentreAt(from, to, 3f, 1f).x, Eps);
            Assert.AreEqual(1f, SkyBeamRule.CentreAt(from, to, 3f, 1f).y, Eps, "it stays on its own ground height");
            Assert.AreEqual(10f, SkyBeamRule.CentreAt(from, to, 3f, 60f).x, Eps, "it stops at the cursor");
            Assert.AreEqual(0f, SkyBeamRule.CentreAt(from, to, 3f, -1f).x, Eps, "not before the steer");
        }
    }
}
