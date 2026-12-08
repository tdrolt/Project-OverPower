using NUnit.Framework;
using Overpower.Combat;
using Overpower.UI;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>Charge Charlie (card B6): the charge levels and what each pays (damage, hop, pierce), the drone's clock and who shares
    /// its sight, how a Sonic Pulse push ends, the Sky beam's ticks and steering, and a minimap click turned back into a world point.</summary>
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
        public void TheDroneWaitsThenSeesForItsTimeThenGoes()
        {
            Assert.AreEqual(DronePhase.Waiting, ScoutDroneRule.Phase(0f, 1.5f, 4f));
            Assert.AreEqual(DronePhase.Waiting, ScoutDroneRule.Phase(1.49f, 1.5f, 4f));
            Assert.AreEqual(DronePhase.Seeing, ScoutDroneRule.Phase(1.5f, 1.5f, 4f));
            Assert.AreEqual(DronePhase.Seeing, ScoutDroneRule.Phase(5.49f, 1.5f, 4f));
            Assert.AreEqual(DronePhase.Over, ScoutDroneRule.Phase(5.5f, 1.5f, 4f));
            Assert.AreEqual(DronePhase.Waiting, ScoutDroneRule.Phase(-0.2f, 1.5f, 4f), "a cast heard early still waits");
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

        // ---- the minimap click ----------------------------------------------------------------------------

        [Test]
        public void AMapPointTurnsBackIntoTheWorldPointItShows()
        {
            Vector2 centre = new Vector2(12f, -30f);
            Vector3 world = new Vector3(40f, 0f, -55f);
            Vector2 map = MinimapLayout.WorldToMap(world, centre, 200f, 300f);
            Vector3 back = MinimapLayout.MapToWorld(map, centre, 200f, 300f, 2f);
            Assert.AreEqual(40f, back.x, Eps);
            Assert.AreEqual(-55f, back.z, Eps);
            Assert.AreEqual(2f, back.y, Eps);
            Assert.AreEqual(new Vector3(12f, 0f, -30f), MinimapLayout.MapToWorld(Vector2.zero, centre, 200f, 300f, 0f));
        }
    }
}
