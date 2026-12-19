using System.Collections.Generic;
using NUnit.Framework;
using Overpower.Bots;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>
    /// The kit version's bots: roles in a team, the kit each role takes (humans first), the guns that charge or turn, each kit ability's
    /// rule, and the roles' steps in Conquest and Dominion.
    /// </summary>
    public class BotKitRulesTests
    {
        // ---- roles ----

        [Test]
        public void TwoBotsHoldTheLanesAndTheThirdRoamsWhenThereIsACentre()
        {
            Assert.AreEqual(BotRole.Laner, BotKitRules.RoleFor(0, 2, true));
            Assert.AreEqual(BotRole.Laner, BotKitRules.RoleFor(1, 2, true));
            Assert.AreEqual(BotRole.Roamer, BotKitRules.RoleFor(2, 2, true));
            Assert.AreEqual(0, BotKitRules.LaneFor(0, 2, true));
            Assert.AreEqual(1, BotKitRules.LaneFor(1, 2, true));
            Assert.AreEqual(-1, BotKitRules.LaneFor(2, 2, true), "the roamer holds no lane");
        }

        [Test]
        public void WithoutACentreEveryBotHoldsALaneInTurn()
        {
            Assert.AreEqual(BotRole.Laner, BotKitRules.RoleFor(2, 2, false));
            Assert.AreEqual(0, BotKitRules.LaneFor(2, 2, false));
            Assert.AreEqual(BotRole.None, BotKitRules.RoleFor(-1, 2, true), "not a bot of the team");
        }

        // ---- the kit a role takes ----

        [Test]
        public void BotsClaimKitsOneTeamAtATimeWithTheFirstTeamRotating()
        {
            var bots = new[] { (1001, 0), (1002, 0), (1003, 0), (1004, 1), (1005, 1), (1006, 1) };
            CollectionAssert.AreEqual(new[] { 1001, 1004, 1005, 1002, 1003, 1006 }, BotKitRules.ClaimOrder(bots));
        }

        private static readonly int[] Catalogue = { 1, 2, 3, 4, 5, 6, 7, 8 };
        private static readonly bool[] AllPlayable = { true, true, true, true, true, true, true, true };

        [Test]
        public void ABotTakesOneOfTheFirstFreeKitsOfItsRolesList()
        {
            int[] liked = { 3, 1, 4, 5 };
            var taken = new HashSet<int> { 3 };
            Assert.AreEqual(1, BotKitRules.PickKit(liked, Catalogue, AllPlayable, taken, 2, 0f), "3 is taken: the first free is 1");
            Assert.AreEqual(4, BotKitRules.PickKit(liked, Catalogue, AllPlayable, taken, 2, 0.99f), "the roll picks within the first two free");
            Assert.AreEqual(1, BotKitRules.PickKit(liked, Catalogue, AllPlayable, taken, 1, 0.99f), "among 1 = always the first free");
        }

        [Test]
        public void WithItsListTakenABotTakesTheFirstFreePlayableKitOfTheCatalogue()
        {
            var playable = new[] { false, true, true, true, true, true, true, true };
            var taken = new HashSet<int> { 3, 4 };
            Assert.AreEqual(2, BotKitRules.PickKit(new[] { 3, 4 }, Catalogue, playable, taken, 3, 0f), "kit 1 is not playable");
            var all = new HashSet<int>(Catalogue);
            Assert.AreEqual(BotKitRules.NoKit, BotKitRules.PickKit(new[] { 3 }, Catalogue, AllPlayable, all, 3, 0f));
        }

        [Test]
        public void ABotClaimsOnlyOnceLiveAfterTheHumansHadTheirPick()
        {
            Assert.IsFalse(BotKitRules.MayClaim(true, false, false, 99f, 1.5f, true), "not live yet");
            Assert.IsFalse(BotKitRules.MayClaim(true, true, false, 0.5f, 1.5f, false), "a human of its team has not picked yet");
            Assert.IsTrue(BotKitRules.MayClaim(true, true, false, 0.5f, 1.5f, true), "every human holds a kit");
            Assert.IsTrue(BotKitRules.MayClaim(true, true, false, 1.5f, 1.5f, false), "the wait is over");
            Assert.IsFalse(BotKitRules.MayClaim(true, true, true, 9f, 1.5f, true), "it holds one");
            Assert.IsFalse(BotKitRules.MayClaim(false, true, false, 9f, 1.5f, true), "no kit version");
        }

        // ---- shop and items ----

        [Test]
        public void InTheKitVersionABotShopsOnlyOnceItPlaysItsKit()
        {
            Assert.IsFalse(BotKitRules.Shops(true, false), "its old build's plan would buy the kit away");
            Assert.IsTrue(BotKitRules.Shops(true, true));
            Assert.IsTrue(BotKitRules.Shops(false, false), "the old game: the build as before");
        }

        [Test]
        public void ABotBuysItsRolesItemsInOrderOneLevelPerLine()
        {
            var levels = new Dictionary<int, int>();
            int[] wanted = { 15, 13, 1, 15 };
            System.Func<int, int> level = id => levels.TryGetValue(id, out int l) ? l : 0;
            Assert.AreEqual(15, BotKitRules.NextItem(wanted, level, 0, 3, 3));
            levels[15] = 1;
            Assert.AreEqual(13, BotKitRules.NextItem(wanted, level, 1, 3, 3), "15 has its first level");
            levels[13] = 1; levels[1] = 1;
            Assert.AreEqual(15, BotKitRules.NextItem(wanted, level, 3, 3, 3), "the second line of 15 is its level 2");
            levels[15] = 2;
            Assert.AreEqual(-1, BotKitRules.NextItem(wanted, level, 3, 3, 3), "the list is done");
            Assert.AreEqual(-1, BotKitRules.NextItem(new[] { 8 }, level, 3, 3, 3), "a new item with every slot full");
        }

        [Test]
        public void ABotOpensTheOverPowerWindowInAFight()
        {
            Assert.IsTrue(BotKitRules.PressOverPower(true, true, true));
            Assert.IsFalse(BotKitRules.PressOverPower(false, true, true), "no item");
            Assert.IsFalse(BotKitRules.PressOverPower(true, false, true), "key not ready");
            Assert.IsFalse(BotKitRules.PressOverPower(true, true, false), "not fighting");
        }

        // ---- guns ----

        [Test]
        public void ABotLeadsByTheWindUpAndTheFlight()
        {
            Assert.AreEqual(0.25f, BotAimRules.LeadSeconds(28f, 45f, true, 0.25f), 0.001f, "a beam: the wind-up only");
            Assert.AreEqual(0.5f, BotAimRules.LeadSeconds(25f, 50f, false, 0f), 0.001f, "a bullet: its flight");
            Assert.AreEqual(0.75f, BotAimRules.LeadSeconds(25f, 50f, false, 0.25f), 0.001f, "both");
            Assert.AreEqual(new Vector3(1.5f, 0, 0), BotAimRules.LeadBy(Vector3.zero, new Vector3(6f, 0, 0), 0.5f, 0.5f));
        }

        [Test]
        public void ABotTracksWithAFollowingLaserInsteadOfLeading()
        {
            Assert.AreEqual(0f, BotAimRules.WindupToLead(true, 0.65f), "the line follows its aim: no wind-up to lead by");
            Assert.AreEqual(0.4f, BotAimRules.WindupToLead(false, 0.4f), "locked at the press: as before");
            Assert.AreEqual(-0.6f, BotAimRules.TrackedPoint(Vector3.zero, new Vector3(6f, 0, 0), 0.1f).x, 1e-4f, "it trails a moving target");

            Vector3 side = new Vector3(1f, 0, 0);
            Assert.AreEqual(0.4f, BotAimRules.ShownMiss(Vector3.zero, side, true, 4f, 0.1f).x, 1e-4f, "the miss slides");
            Assert.AreEqual(side, BotAimRules.ShownMiss(Vector3.zero, side, false, 4f, 0.1f), "every other gun as before");
        }

        [Test]
        public void AnAimedPressWaitsForTheBeamToLeave()
        {
            Assert.IsTrue(BotAimRules.PressWaits(true, 0, true));
            Assert.IsFalse(BotAimRules.PressWaits(false, 0, true), "no beam on its way");
            Assert.IsFalse(BotAimRules.PressWaits(true, 0, false), "a press that points nowhere goes ahead");
            Assert.IsFalse(BotAimRules.PressWaits(true, 2, true), "its key is already going down");
        }


        [Test]
        public void AChargingGunIsHeldThenLetGo()
        {
            Assert.IsTrue(BotKitRules.HoldCharge(true, false, 0f, 1.2f, true), "starts holding");
            Assert.IsTrue(BotKitRules.HoldCharge(true, true, 1f, 1.2f, true), "keeps holding");
            Assert.IsFalse(BotKitRules.HoldCharge(true, true, 1.2f, 1.2f, true), "lets go at the strongest level");
            Assert.IsTrue(BotKitRules.HoldCharge(false, true, 0.3f, 1.2f, true), "aim off for a moment: it keeps the charge");
            Assert.IsFalse(BotKitRules.HoldCharge(false, false, 0f, 1.2f, true));
        }

        [Test]
        public void ACharlieKeepsHisChargeWhileTheTargetIsBehindAWall()
        {
            Assert.IsTrue(BotKitRules.HoldCharge(true, true, 1.5f, 1.2f, false), "line shut: held past the strongest level, not fired into the wall");
            Assert.IsTrue(BotKitRules.HoldCharge(false, true, 9f, 1.2f, false), "never let go blind, however long");
            Assert.IsFalse(BotKitRules.HoldCharge(true, true, 1.2f, 1.2f, true), "line open and aimed, fully charged: released");
            Assert.IsTrue(BotKitRules.HoldCharge(true, true, 0.6f, 1.2f, true), "line open, still charging");
            Assert.IsFalse(BotKitRules.HoldCharge(false, false, 0f, 1.2f, false), "not holding: nothing starts");
        }

        [Test]
        public void AGuidedRocketIsClickedThenTurnedOnlyTowardARealTarget()
        {
            Assert.IsTrue(BotKitRules.ClickRocket(true, false, false, true, false), "a click fires");
            Assert.IsFalse(BotKitRules.ClickRocket(true, true, false, true, false), "a click is one frame down");
            Assert.IsFalse(BotKitRules.ClickRocket(true, false, true, true, false), "a rocket in flight is never clicked without a turn wanted");
            Assert.IsFalse(BotKitRules.ClickRocket(false, false, true, false, true), "out of his reach a click does nothing: no click");
            Assert.IsTrue(BotKitRules.ClickRocket(false, false, true, true, true), "in reach with a turn wanted: it turns");
        }

        [Test]
        public void TheRocketTurnsNearThePredictedPointOrJustBeforeItLeavesHisReach()
        {
            Assert.IsTrue(BotKitRules.RocketTurnNow(true, false, true, true, 2f, 8f, 2.5f, 14.5f), "near where the target will be");
            Assert.IsTrue(BotKitRules.RocketTurnNow(true, false, true, true, 9f, 14.6f, 2.5f, 14.5f), "about to leave his reach");
            Assert.IsFalse(BotKitRules.RocketTurnNow(true, false, true, true, 9f, 8f, 2.5f, 14.5f), "still on its way");
            Assert.IsFalse(BotKitRules.RocketTurnNow(false, false, true, true, 2f, 8f, 2.5f, 14.5f), "no target seen");
            Assert.IsFalse(BotKitRules.RocketTurnNow(true, true, true, true, 2f, 8f, 2.5f, 14.5f), "an ability is being aimed");
            Assert.IsFalse(BotKitRules.RocketTurnNow(true, false, false, true, 2f, 8f, 2.5f, 14.5f), "a wall between rocket and target");
            Assert.IsFalse(BotKitRules.RocketTurnNow(true, false, true, false, 2f, 8f, 2.5f, 14.5f), "never back past him");
        }

        [Test]
        public void ATeamThatLostARoundSwapsItsLanersLanes()
        {
            Assert.AreEqual(0, BotKitRules.ComebackLane(0, 2, 0));
            Assert.AreEqual(1, BotKitRules.ComebackLane(0, 2, 1));
            Assert.AreEqual(0, BotKitRules.ComebackLane(1, 2, 1));
            Assert.AreEqual(-1, BotKitRules.ComebackLane(-1, 2, 1), "the roamer holds no lane");
        }

        // ---- abilities ----

        [Test]
        public void EachKitAbilityWaitsForItsMoment()
        {
            Assert.IsTrue(BotKitAbilityRules.Hook(true, 8f, 5f, 14f, true, 0.8f, 0.4f));
            Assert.IsFalse(BotKitAbilityRules.Hook(true, 3f, 5f, 14f, true, 0.8f, 0.4f), "already in shotgun reach");
            Assert.IsFalse(BotKitAbilityRules.Hook(true, 8f, 5f, 14f, false, 0.8f, 0.4f), "a wall in the way");
            Assert.IsFalse(BotKitAbilityRules.Hook(true, 8f, 5f, 14f, true, 0.3f, 0.4f), "too hurt to pull a fight in");
            Assert.IsTrue(BotKitAbilityRules.Dome(true, 0.4f, 0.5f, 20f, 5f));
            Assert.IsTrue(BotKitAbilityRules.Dome(false, 1f, 0.5f, 4f, 5f), "an enemy on him");
            Assert.IsFalse(BotKitAbilityRules.Dome(true, 0.9f, 0.5f, 20f, 5f));
            Assert.IsTrue(BotKitAbilityRules.Lance(true, 20f, 26f, 1f, 1f));
            Assert.IsFalse(BotKitAbilityRules.Lance(true, 20f, 26f, 0.5f, 1f), "seen too briefly");
            Assert.IsTrue(BotKitAbilityRules.FireTrail(true, 10f, 4.5f, 18f, false, 99f, false, 0f), "to catch a target out of reach");
            Assert.IsTrue(BotKitAbilityRules.FireTrail(false, 99f, 4.5f, 18f, true, 10f, false, 0f), "to back off");
            Assert.IsTrue(BotKitAbilityRules.FireTrail(false, 99f, 4.5f, 18f, false, 99f, true, 30f), "a long quiet walk");
            Assert.IsFalse(BotKitAbilityRules.FireTrail(true, 3f, 4.5f, 18f, false, 3f, false, 0f), "in his own range");
            Assert.IsTrue(BotKitAbilityRules.PortalHop(true, 10f, 12f, 8f, false, true, 0f, 30f));
            Assert.IsFalse(BotKitAbilityRules.PortalHop(true, 6f, 12f, 8f, false, true, 0f, 30f), "too close to stand on a pad");
            Assert.IsFalse(BotKitAbilityRules.PortalHop(false, 8f, 12f, 8f, true, true, 40f, 30f), "not in a fight");
            Assert.IsTrue(BotKitAbilityRules.SkyBeam(true, 15f, 20f, true, false, 0f, 1f), "a fresh beam");
            Assert.IsTrue(BotKitAbilityRules.SkyBeam(true, 15f, 20f, false, true, 1f, 1f), "steering a burning one");
            Assert.IsFalse(BotKitAbilityRules.SkyBeam(true, 15f, 20f, false, true, 0.5f, 1f), "steered just now");
            Assert.IsFalse(BotKitAbilityRules.SkyBeam(true, 15f, 20f, false, false, 9f, 1f), "no meter, no beam");
            Assert.IsTrue(BotKitAbilityRules.ScoutDrone(true, false, 30f, 15f, 10f, 4f));
            Assert.IsFalse(BotKitAbilityRules.ScoutDrone(true, false, 30f, 15f, 1f, 4f), "an enemy was seen there");
            Assert.IsTrue(BotKitAbilityRules.Shield(true, 0.4f, 0.5f));
            Assert.IsFalse(BotKitAbilityRules.Shield(false, 0.4f, 0.5f));
        }

        [Test]
        public void MarcelArmsHisSecondChanceOnlyUnderRealThreat()
        {
            Assert.IsTrue(BotKitAbilityRules.SecondChance(0.9f, 0.6f, true, 2, 15f, 10f, 0f, 0.25f, false, 0.8f), "two enemies on him, hit just now");
            Assert.IsTrue(BotKitAbilityRules.SecondChance(0.7f, 0.6f, true, 1, 8f, 10f, 0f, 0.25f, false, 0.8f), "one enemy close");
            Assert.IsTrue(BotKitAbilityRules.SecondChance(0.7f, 0.6f, true, 1, 15f, 10f, 0.3f, 0.25f, true, 0.8f), "losing health fast, even exposed");
            Assert.IsFalse(BotKitAbilityRules.SecondChance(0.9f, 0.6f, false, 2, 8f, 10f, 0f, 0.25f, false, 0.8f), "not hit lately: someone far off is no threat");
            Assert.IsFalse(BotKitAbilityRules.SecondChance(0.9f, 0.6f, true, 1, 15f, 10f, 0.1f, 0.25f, false, 0.8f), "one far enemy, slow loss");
            Assert.IsFalse(BotKitAbilityRules.SecondChance(0.5f, 0.6f, true, 2, 8f, 10f, 0.3f, 0.25f, false, 0.8f), "too hurt: he would come back hurt");
            Assert.IsFalse(BotKitAbilityRules.SecondChance(0.9f, 0.6f, true, 1, 8f, 10f, 0f, 0.25f, true, 0.8f), "healthy in the open, one enemy: he steps out of line first");
            Assert.IsTrue(BotKitAbilityRules.SecondChance(0.9f, 0.6f, true, 2, 8f, 10f, 0f, 0.25f, true, 0.8f), "healthy in the open, two enemies: no time to step out");
        }

        [Test]
        public void MarcelBlinksAwayWhenHurtAndShotOrCrowded()
        {
            Assert.IsTrue(BotKitAbilityRules.BlinkEscape(0.4f, 0.45f, true, 20f, 8f), "shot by someone with a line to him");
            Assert.IsTrue(BotKitAbilityRules.BlinkEscape(0.4f, 0.45f, false, 6f, 8f), "an enemy close");
            Assert.IsFalse(BotKitAbilityRules.BlinkEscape(0.6f, 0.45f, true, 6f, 8f), "healthy enough");
            Assert.IsFalse(BotKitAbilityRules.BlinkEscape(0.4f, 0.45f, false, 20f, 8f), "nobody on him");
            var spots = new List<(Vector3, bool, bool)>
            {
                (new Vector3(9, 0, 0), true, false), (new Vector3(0, 0, 9), true, true), (new Vector3(0, 0, -9), false, true), (new Vector3(6, 0, 6), true, true),
            };
            Assert.AreEqual(3, BotKitAbilityRules.BlinkPick(spots, new Vector3(10, 0, 10)), "standable, out of the shooter's line, nearest his zone");
            Assert.AreEqual(-1, BotKitAbilityRules.BlinkPick(new List<(Vector3, bool, bool)> { (Vector3.zero, true, false) }, Vector3.zero), "none hidden: no Blink");
        }

        [Test]
        public void MarcelsLinkNeedsALineAndItsSecondMarkGoesOnAWallBesideTheTarget()
        {
            Assert.IsTrue(BotKitAbilityRules.Link(true, 12f, 18f, true));
            Assert.IsFalse(BotKitAbilityRules.Link(true, 12f, 18f, false), "a wall between him and the target");
            Vector3 target = new Vector3(0, 0, 12);
            var hits = new List<(Vector3, bool)>
            {
                (new Vector3(0, 0, 16), true),   // straight behind the target: on his line to it
                (new Vector3(5, 0, 12), false),  // he has no line to it
                (new Vector3(-4, 0, 13), true),  // beside the target, in line from him
                (new Vector3(-8, 0, 12), true),  // further from the target
            };
            Assert.IsTrue(BotKitAbilityRules.SecondLinkWall(Vector3.zero, target, hits, 15f, 18f, out Vector3 at));
            Assert.AreEqual(new Vector3(-4, 0, 13), at);
            Assert.IsFalse(BotKitAbilityRules.SecondLinkWall(Vector3.zero, target, new List<(Vector3, bool)> { (new Vector3(0, 0, 16), true) }, 15f, 18f, out _),
                "no wall beside the target: no Link");
        }

        [Test]
        public void BrunoUsesCoverAsABankWallAndMotionSightOnlyForEnemiesOutOfLine()
        {
            Assert.IsTrue(BotKitAbilityRules.CoverUse(true, false, 10f, 28f, 6f, 0.7f, false, 1f, 0.6f, 4f), "a target out of line in reach: a bank wall");
            Assert.IsFalse(BotKitAbilityRules.CoverUse(true, true, 10f, 28f, 6f, 0.7f, true, 1f, 0.6f, 4f), "in line and healthy: just shoot");
            Assert.IsFalse(BotKitAbilityRules.CoverUse(true, false, 22f, 28f, 6f, 0.7f, false, 1f, 0.6f, 4f), "beyond 70% of his range");
            Assert.IsTrue(BotKitAbilityRules.CoverUse(true, true, 5f, 28f, 6f, 0.7f, true, 0.4f, 0.6f, 4f), "hurt: blocks a chaser 5 m off");
            Assert.IsFalse(BotKitAbilityRules.CoverUse(true, true, 3f, 28f, 6f, 0.7f, true, 0.4f, 0.6f, 4f), "too close to help");
            Assert.IsTrue(BotKitAbilityRules.MotionSight(3f, 8f, false), "an enemy near lately, out of his line now");
            Assert.IsFalse(BotKitAbilityRules.MotionSight(3f, 8f, true), "it is in plain view: nothing to reveal");
        }

        [Test]
        public void OtherKitsWaitForAUsefulMoment()
        {
            Assert.IsTrue(BotKitAbilityRules.Fuse(2, 2, false, 0.8f, 0.35f), "two enemies around him");
            Assert.IsFalse(BotKitAbilityRules.Fuse(1, 2, false, 0.8f, 0.35f), "one free enemy walks out of it");
            Assert.IsTrue(BotKitAbilityRules.Fuse(1, 2, true, 0.8f, 0.35f), "one held or slowed right on him");
            Assert.IsFalse(BotKitAbilityRules.Fuse(3, 2, false, 0.3f, 0.35f), "too hurt: it would fizzle");
            Assert.IsTrue(BotKitAbilityRules.SilviuFence(true, 0, false), "right after his Hook landed");
            Assert.IsTrue(BotKitAbilityRules.SilviuFence(false, 1, true), "a hurt enemy close in his line");
            Assert.IsFalse(BotKitAbilityRules.SilviuFence(false, 1, false), "a healthy enemy close");
            Assert.IsTrue(BotKitAbilityRules.TotemBurst(true, BotTotemChoice.Fire, 4f, true, 0, 5f), "the target near the totem");
            Assert.IsFalse(BotKitAbilityRules.TotemBurst(true, BotTotemChoice.Earth, 8f, true, 2, 5f), "the target far from the totem");
            Assert.IsTrue(BotKitAbilityRules.TotemBurst(true, BotTotemChoice.Water, 20f, true, 1, 5f), "Water with a teammate at the totem");
            Assert.IsFalse(BotKitAbilityRules.TotemBurst(false, BotTotemChoice.Fire, 1f, true, 0, 5f), "no totem out");
        }

        [Test]
        public void TommyPicksFireUpCloseEarthWhenPushedAndWaterFromTheBackLine()
        {
            Assert.AreEqual(BotTotemChoice.None, BotKitAbilityRules.Totem(true, false, 99f, 6f, 14f, true, false, false));
            Assert.AreEqual(BotTotemChoice.None, BotKitAbilityRules.Totem(false, true, 20f, 6f, 14f, true, true, false), "the fight is too far");
            Assert.AreEqual(BotTotemChoice.None, BotKitAbilityRules.Totem(true, true, 4f, 6f, 14f, false, false, false), "no line to the target");
            Assert.AreEqual(BotTotemChoice.Earth, BotKitAbilityRules.Totem(true, true, 4f, 6f, 14f, true, false, false), "pushed or defending a zone: Earth, even up close");
            Assert.AreEqual(BotTotemChoice.Fire, BotKitAbilityRules.Totem(false, true, 5f, 6f, 14f, true, false, false), "close quarters: Fire");
            Assert.AreEqual(BotTotemChoice.Water, BotKitAbilityRules.Totem(false, true, 10f, 6f, 14f, true, true, false), "from behind a teammate: Water");
            Assert.AreEqual(BotTotemChoice.Water, BotKitAbilityRules.Totem(false, true, 10f, 6f, 14f, true, false, true), "against a ranged kit: Water");
            Assert.AreEqual(BotTotemChoice.None, BotKitAbilityRules.Totem(false, true, 10f, 6f, 14f, true, false, false), "in front, against a close kit: none");
        }

        // ---- the roles' steps ----

        private static ConquestZone Z(int id, float x, bool ours = false, bool may = true, int tier = 2) =>
            new ConquestZone { Id = id, Centre = new Vector3(x, 0, 0), Ours = ours, MayCapture = may, Tier = tier };

        private static ConquestGoalRules.Settings Role(BotRole role) =>
            new ConquestGoalRules.Settings { Role = role, PushCapitalTeammates = 2, DefendZoneMetres = 25f };

        [Test]
        public void ALanerTakesItsLaneThenHoldsIt()
        {
            ConquestZone lane = Z(3, 60f, tier: 3); lane.IsMyLane = true;
            var zones = new List<ConquestZone> { Z(1, 10f), lane };
            Assert.AreEqual(3, ConquestGoalRules.Choose(zones, Vector3.zero, false, Role(BotRole.Laner)), "its lane before a closer zone");
            lane.Ours = true; lane.MayCapture = false;
            zones[1] = lane;
            Assert.AreEqual(3, ConquestGoalRules.Choose(zones, Vector3.zero, false, Role(BotRole.Laner)), "it holds its lane");
            Assert.AreEqual(1, ConquestGoalRules.Choose(zones, Vector3.zero, false, Role(BotRole.None)), "without a role: the plain rules");
        }

        [Test]
        public void ALanerTakesTheEnemyTierTwoNextToItsLaneWhenThatTeamIsDown()
        {
            ConquestZone lane = Z(3, 60f, ours: true, may: false, tier: 3); lane.IsMyLane = true;
            ConquestZone theirs = Z(1, 90f); theirs.EnemyTierTwo = true; theirs.NextToMyLane = true; theirs.EnemiesNear = 2;
            var zones = new List<ConquestZone> { lane, theirs };
            Assert.AreEqual(3, ConquestGoalRules.Choose(zones, Vector3.zero, false, Role(BotRole.Laner)), "defended: it holds");
            theirs.OwnerTeamDown = true;
            zones[1] = theirs;
            Assert.AreEqual(1, ConquestGoalRules.Choose(zones, Vector3.zero, false, Role(BotRole.Laner)), "a player of theirs is down: push");
        }

        [Test]
        public void ALanerPushesTheCapitalItsLaneOpened()
        {
            ConquestZone lane = Z(3, 60f, ours: true, may: false, tier: 3); lane.IsMyLane = true;
            var capital = new ConquestZone { Id = 7, Centre = new Vector3(120, 0, 0), IsEnemyCapital = true, MayCapture = true, LanePush = true, TeammatesNear = 0 };
            var zones = new List<ConquestZone> { lane, capital };
            Assert.AreEqual(7, ConquestGoalRules.Choose(zones, Vector3.zero, false, Role(BotRole.Laner)));
        }

        [Test]
        public void EveryRoleJoinsAPushOnAnOpenedCapitalWhenThatTeamIsDownOrATeammateIsOnIt()
        {
            ConquestZone lane = Z(3, 60f, ours: true, may: false, tier: 3); lane.IsMyLane = true;
            ConquestZone centre = Z(9, 50f, ours: true, may: false, tier: 4); centre.IsCentre = true;
            var capital = new ConquestZone { Id = 7, Centre = new Vector3(120, 0, 0), IsEnemyCapital = true, MayCapture = true };
            var zones = new List<ConquestZone> { lane, centre, capital };
            Assert.AreEqual(3, ConquestGoalRules.Choose(zones, Vector3.zero, false, Role(BotRole.Laner)), "nobody on it, nobody down: it holds");
            Assert.AreEqual(9, ConquestGoalRules.Choose(zones, Vector3.zero, false, Role(BotRole.Roamer)));
            capital.TeammatesHeading = 1;
            zones[2] = capital;
            Assert.AreEqual(7, ConquestGoalRules.Choose(zones, Vector3.zero, false, Role(BotRole.Laner)), "a teammate pushes it: it joins");
            Assert.AreEqual(7, ConquestGoalRules.Choose(zones, Vector3.zero, false, Role(BotRole.Roamer)), "so does the roamer");
            capital.TeammatesHeading = 0; capital.OwnerTeamDown = true;
            zones[2] = capital;
            Assert.AreEqual(7, ConquestGoalRules.Choose(zones, Vector3.zero, false, Role(BotRole.Roamer)), "that team is down a player");
            capital.OwnerTeamDown = false; capital.TeammatesNear = 2;
            zones[2] = capital;
            Assert.AreEqual(7, ConquestGoalRules.Choose(zones, Vector3.zero, false, Role(BotRole.Laner)), "enough of its team is near it");
        }

        [Test]
        public void ALaneHoldingKitNeverLeavesItsLaneToPush()
        {
            ConquestZone lane = Z(3, 60f, ours: true, may: false, tier: 3); lane.IsMyLane = true;
            ConquestZone theirs = Z(1, 90f); theirs.EnemyTierTwo = true; theirs.NextToMyLane = true; theirs.OwnerTeamDown = true;
            var capital = new ConquestZone { Id = 7, Centre = new Vector3(120, 0, 0), IsEnemyCapital = true, MayCapture = true, TeammatesHeading = 2 };
            var zones = new List<ConquestZone> { lane, theirs, capital };
            var settings = Role(BotRole.Laner);
            Assert.AreEqual(7, ConquestGoalRules.Choose(zones, Vector3.zero, false, settings), "a plain laner joins the push");
            settings.HoldsLane = true;
            Assert.AreEqual(3, ConquestGoalRules.Choose(zones, Vector3.zero, false, settings), "a lane holder stays");
            var dom = new List<DominionZone> { D(0, 30f), D(1, 5f, ours: true, lane: true) };
            DominionZone down = dom[0]; down.OwnerTeamDown = true; down.TeammateFightsThere = true; dom[0] = down;
            Assert.AreEqual(0, DominionGoalRules.Choose(dom, Vector3.zero, false, 10f, 0f, 0f, BotRole.Laner, 0, true, false));
            Assert.AreEqual(1, DominionGoalRules.Choose(dom, Vector3.zero, false, 10f, 0f, 0f, BotRole.Laner, 0, true, true), "Dominion too");
        }

        [Test]
        public void BrunoTurnsHisCoverSoHisRoundsBounceTowardTheTarget()
        {
            Assert.AreEqual(0, BotKitRules.CoverTurns(Vector3.zero, new Vector3(0, 0, 5), new Vector3(0, 0, -5), 30f, 2), "facing him square: straight back");
            int turns = BotKitRules.CoverTurns(Vector3.zero, new Vector3(0, 0, 5), new Vector3(8, 0, 5), 30f, 2);
            Assert.AreNotEqual(0, turns, "a target off to the side: the wall is angled");
            Assert.LessOrEqual(Mathf.Abs(turns), 2);
        }

        [Test]
        public void ABankShotConnectsWhenTheBounceRunsPastTheTarget()
        {
            Vector3 wall = new Vector3(5, 0, 0);
            Vector3 bounce = new Vector3(0, 0, 1);
            Assert.IsTrue(BotKitRules.BankHits(wall, bounce, new Vector3(5.5f, 0, 6), 0.8f, 12f));
            Assert.IsFalse(BotKitRules.BankHits(wall, bounce, new Vector3(7f, 0, 6), 0.8f, 12f), "2 m to the side");
            Assert.IsFalse(BotKitRules.BankHits(wall, bounce, new Vector3(5f, 0, -6), 0.8f, 12f), "behind the wall's bounce");
            Assert.IsFalse(BotKitRules.BankHits(wall, bounce, new Vector3(5f, 0, 20), 0.8f, 12f), "out of reach after the bounce");
        }

        [Test]
        public void AnAnchoredKitFightsNearItsZoneAndAPeekerDucksBack()
        {
            Assert.AreEqual(new Vector3(5, 0, 0), BotKitRules.Anchor(new Vector3(20, 0, 0), Vector3.zero, 5f));
            Assert.AreEqual(new Vector3(3, 0, 0), BotKitRules.Anchor(new Vector3(3, 0, 0), Vector3.zero, 5f), "inside: unchanged");
            Assert.AreEqual(new Vector3(20, 0, 0), BotKitRules.Anchor(new Vector3(20, 0, 0), Vector3.zero, 0f), "not anchored");
            Assert.IsTrue(BotKitRules.DuckBack(true, true, true, 4f, 8f));
            Assert.IsFalse(BotKitRules.DuckBack(true, false, true, 4f, 8f), "not hiding: it peeks");
            Assert.IsFalse(BotKitRules.DuckBack(true, true, true, 12f, 8f), "cover too far");
            Assert.IsFalse(BotKitRules.DuckBack(false, true, true, 4f, 8f), "not a peeking kit");
        }

        [Test]
        public void EveryRoleDefendsTheZonesInItsCareAtAnyDistance()
        {
            ConquestZone lane = Z(3, 60f, ours: true, may: false, tier: 3); lane.IsMyLane = true;
            ConquestZone tierTwo = Z(0, 200f, ours: true, may: false); tierTwo.OursUnderAttack = true; tierTwo.InMyCare = true;
            var zones = new List<ConquestZone> { lane, tierTwo };
            Assert.AreEqual(0, ConquestGoalRules.Choose(zones, Vector3.zero, false, Role(BotRole.Laner)), "200 m off, still its care");
        }

        [Test]
        public void ARoamerTakesTheCentreThenPressuresAnEnemyTierTwo()
        {
            ConquestZone centre = Z(9, 50f, tier: 4); centre.IsCentre = true;
            ConquestZone bare = Z(1, 80f); bare.EnemyTierTwo = true; bare.EnemiesNear = 0;
            ConquestZone down = Z(2, 120f); down.EnemyTierTwo = true; down.EnemiesNear = 3; down.OwnerTeamDown = true;
            var zones = new List<ConquestZone> { centre, bare, down };
            var settings = Role(BotRole.Roamer);
            settings.RoamerPressureMaxDefenders = 1;
            Assert.AreEqual(9, ConquestGoalRules.Choose(zones, Vector3.zero, false, settings), "the centre first");
            centre.Ours = true; centre.MayCapture = false;
            zones[0] = centre;
            Assert.AreEqual(2, ConquestGoalRules.Choose(zones, Vector3.zero, false, settings), "a team down a player first");
            down.OwnerTeamDown = false;
            zones[2] = down;
            Assert.AreEqual(1, ConquestGoalRules.Choose(zones, Vector3.zero, false, settings), "then a bare Tier II");
            bare.EnemiesNear = 2;
            zones[1] = bare;
            Assert.AreEqual(9, ConquestGoalRules.Choose(zones, Vector3.zero, false, settings), "both defended: it holds the centre");
        }

        [Test]
        public void ARoamerCoversADeadLanersLaneOnlyWhenAlreadyInIt()
        {
            ConquestZone centre = Z(9, 50f, tier: 4); centre.IsCentre = true;
            ConquestZone lane = Z(3, 5f, ours: true, may: false, tier: 3); lane.CoverForDeadMate = true;
            var zones = new List<ConquestZone> { centre, lane };
            Assert.AreEqual(9, ConquestGoalRules.Choose(zones, Vector3.zero, false, Role(BotRole.Roamer)), "not in it: the centre");
            lane.Standing = true;
            zones[1] = lane;
            Assert.AreEqual(3, ConquestGoalRules.Choose(zones, Vector3.zero, false, Role(BotRole.Roamer)), "in it: it stays");
        }

        private static DominionZone D(int id, float x, bool ours = false, bool lane = false) =>
            new DominionZone { Id = id, Centre = new Vector3(x, 0, 0), Ours = ours, Capturable = true, IsMyLane = lane, PointsPerSecond = 1f };

        [Test]
        public void ADominionLanerHoldingAQuietLaneGoesToItsTeammatesFight()
        {
            DominionZone other = D(0, 30f); other.EnemiesNear = 2; other.TeammateFightsThere = true;
            var zones = new List<DominionZone> { other, D(1, 5f, ours: true, lane: true) };
            Assert.AreEqual(1, DominionGoalRules.Choose(zones, Vector3.zero, false, 10f, 0f, 0f, BotRole.Laner, 0, false), "not helping: it holds");
            Assert.AreEqual(0, DominionGoalRules.Choose(zones, Vector3.zero, false, 10f, 0f, 0f, BotRole.Laner, 0, true), "its lane is quiet: it helps");
            DominionZone lane = zones[1]; lane.EnemiesNear = 1; zones[1] = lane;
            Assert.AreEqual(1, DominionGoalRules.Choose(zones, Vector3.zero, false, 10f, 0f, 0f, BotRole.Laner, 0, true), "an enemy near its lane: it stays");
        }

        [Test]
        public void ADominionLanerTakesItsLaneHoldsItAndHelpsWhenTheOtherTeamIsDown()
        {
            var zones = new List<DominionZone> { D(0, 5f), D(1, 40f, lane: true) };
            Assert.AreEqual(1, DominionGoalRules.Choose(zones, Vector3.zero, false, 10f, 0f, 0f, BotRole.Laner, 0), "its lane, not the closer one");
            zones[1] = D(1, 40f, ours: true, lane: true);
            DominionZone other = zones[0]; other.EnemiesNear = 2; zones[0] = other;
            Assert.AreEqual(1, DominionGoalRules.Choose(zones, Vector3.zero, false, 10f, 0f, 0f, BotRole.Laner, 0), "the other lane is defended: it holds");
            other.OwnerTeamDown = true; zones[0] = other;
            Assert.AreEqual(0, DominionGoalRules.Choose(zones, Vector3.zero, false, 10f, 0f, 0f, BotRole.Laner, 0), "their team is down: it helps");
        }

        // ---- Dominion 3v3v3: Conquest's roles on the triangle map ----

        // The triangle map: capitals (spawns) 6/7/8 of teams 0/1/2, Tier II 0/1/2 next to them, Tier III 3 (teams 0-1), 4 (1-2), 5 (0-2), centre 9.
        private static readonly Dictionary<int, int[]> Triangle = new Dictionary<int, int[]>
        {
            { 0, new[] { 6, 3, 5, 9 } }, { 1, new[] { 7, 3, 4, 9 } }, { 2, new[] { 8, 4, 5, 9 } },
            { 3, new[] { 0, 1 } }, { 4, new[] { 1, 2 } }, { 5, new[] { 0, 2 } },
            { 6, new[] { 0 } }, { 7, new[] { 1 } }, { 8, new[] { 2 } }, { 9, new[] { 0, 1, 2 } },
        };

        private static int TriangleTier(int z) => z <= 2 ? 2 : z <= 5 ? 3 : z <= 8 ? 1 : 4;

        [Test]
        public void InDominion3v3v3EachTeamHasTwoTierThreeLanesSoItPlaysTwoLanersAndARoamer()
        {
            var lanes = new List<int>();
            int[][] expected = { new[] { 3, 5 }, new[] { 3, 4 }, new[] { 4, 5 } };
            for (int team = 0; team < 3; team++)
            {
                BotKitRules.TierThreeLanes(team, 10, z => z >= 6 && z <= 8 ? z - 6 : -1, z => Triangle[z], TriangleTier, lanes, out int tierTwo);
                Assert.AreEqual(team, tierTwo, "its own Tier II");
                CollectionAssert.AreEqual(expected[team], lanes, "the two Tier III zones beside it, never an enemy Tier II");
                Assert.AreEqual(BotRole.Laner, BotKitRules.RoleFor(0, lanes.Count, true));
                Assert.AreEqual(BotRole.Laner, BotKitRules.RoleFor(1, lanes.Count, true));
                Assert.AreEqual(BotRole.Roamer, BotKitRules.RoleFor(2, lanes.Count, true));
            }
            BotKitRules.TierThreeLanes(0, 3, z => z == 2 ? 0 : -1, z => new[] { 0, 1 }, z => 3, lanes, out int none);
            Assert.AreEqual(-1, none, "a map without a Tier II (2v2): no Tier III lanes, the shared list instead");
            Assert.IsEmpty(lanes);
        }

        private static DominionZone C(int id, float x, bool ours = false, bool enemyOn = false, bool capturable = true) =>
            new DominionZone { Id = id, Centre = new Vector3(x, 0, 0), IsCentre = true, Ours = ours, EnemyOnIt = enemyOn, Capturable = capturable };

        [Test]
        public void BeforeAPayoutOnlyTheRoamerAndAQuietLanerGoForTheCentre()
        {
            DominionZone lane = D(3, 5f, ours: true, lane: true);
            var zones = new List<DominionZone> { lane, C(9, 40f) };
            Assert.AreEqual(9, DominionGoalRules.Choose(zones, Vector3.zero, true, 10f, 0f, 0f, BotRole.Roamer, 0), "the roamer goes");
            Assert.AreEqual(9, DominionGoalRules.Choose(zones, Vector3.zero, true, 10f, 0f, 0f, BotRole.Laner, 0), "its lane is ours and quiet: the laner joins");
            lane.EnemiesNear = 1; zones[0] = lane;
            Assert.AreEqual(3, DominionGoalRules.Choose(zones, Vector3.zero, true, 10f, 0f, 0f, BotRole.Laner, 0), "an enemy near its lane: it stays");
            zones[1] = C(9, 40f, ours: true);
            Assert.AreEqual(3, DominionGoalRules.Choose(zones, Vector3.zero, true, 10f, 0f, 0f, BotRole.Laner, 0), "the centre is ours and nobody is on it: no rush");
            zones[1] = C(9, 40f, capturable: false);
            Assert.AreNotEqual(9, DominionGoalRules.Choose(zones, Vector3.zero, true, 10f, 0f, 0f, BotRole.Roamer, 0), "it cannot take the centre yet");
            Assert.AreEqual(9, DominionGoalRules.Choose(zones, Vector3.zero, true, 10f), "without a role: the old rush");
        }

        [Test]
        public void ARoleDefendsOnlyTheZonesInItsCareOrNearIt()
        {
            DominionZone far = D(5, 200f, ours: true); far.BeingTakenFromUs = true;
            DominionZone lane = D(3, 5f, ours: true, lane: true);
            var zones = new List<DominionZone> { lane, far };
            Assert.AreEqual(3, DominionGoalRules.Choose(zones, Vector3.zero, false, 10f, 0f, 0f, BotRole.Laner, 0, false, false, 25f), "200 m off and not its care");
            far.InMyCare = true; zones[1] = far;
            Assert.AreEqual(5, DominionGoalRules.Choose(zones, Vector3.zero, false, 10f, 0f, 0f, BotRole.Laner, 0, false, false, 25f), "its Tier II: at any distance");
        }

        [Test]
        public void TheRoamerPressesABusyTeamsTierTwoThenCoversADeadLanersLaneThenHoldsTheCentre()
        {
            DominionZone centre = C(9, 10f, ours: true);
            DominionZone tierTwo = D(1, 30f); tierTwo.EnemyTierTwo = true; tierTwo.EnemiesNear = 1;
            DominionZone deadLane = D(3, 20f, ours: true); deadLane.EnemiesNear = 1;
            var zones = new List<DominionZone> { centre, tierTwo, deadLane };
            Assert.AreEqual(9, DominionGoalRules.Choose(zones, Vector3.zero, false, 10f, 0f, 0f, BotRole.Roamer, 0), "nothing to press: it holds the centre");
            deadLane.CoverForDeadMate = true; zones[2] = deadLane;
            Assert.AreEqual(3, DominionGoalRules.Choose(zones, Vector3.zero, false, 10f, 0f, 0f, BotRole.Roamer, 0), "a dead laner's lane under threat");
            tierTwo.OwnerTeamPressed = true; zones[1] = tierTwo;
            Assert.AreEqual(1, DominionGoalRules.Choose(zones, Vector3.zero, false, 10f, 0f, 0f, BotRole.Roamer, 0), "that team is two down or busy");
        }

        [Test]
        public void ALanerDoesNotLeaveItsLaneToHelpWhileAThirdTeamIsComing()
        {
            DominionZone other = D(0, 30f); other.TeammateFightsThere = true; other.EnemiesNear = 2;
            DominionZone lane = D(1, 5f, ours: true, lane: true); lane.EnemiesApproaching = 1;
            var zones = new List<DominionZone> { other, lane };
            Assert.AreEqual(1, DominionGoalRules.Choose(zones, Vector3.zero, false, 10f, 0f, 0f, BotRole.Laner, 0, true));
        }

        // ---- three-team fights ----

        private static ThirdPartyEnemy E(int actor, int team, float x, float distance, float health = 1f, bool hitMe = false) =>
            new ThirdPartyEnemy { Actor = actor, Team = team, Position = new Vector3(x, 0, 20), Distance = distance, Health01 = health, HitMeLately = hitMe };

        [Test]
        public void ItWaitsWhileTwoEnemyTeamsFightThenTakesTheWeakest()
        {
            var fight = new List<ThirdPartyEnemy> { E(1, 1, 0f, 20f), E(2, 2, 5f, 22f) };
            ThirdPartyChoice wait = BotThirdPartyRules.Choose(fight, 15f, 0.5f, 3f, -1);
            Assert.IsTrue(wait.Hold, "both healthy: it stays out");
            fight[1] = E(2, 2, 5f, 22f, 0.4f);
            ThirdPartyChoice take = BotThirdPartyRules.Choose(fight, 15f, 0.5f, 3f, -1);
            Assert.IsFalse(take.Hold);
            Assert.AreEqual(2, take.Target, "one is below half: it takes that one");
            fight[0] = E(1, 1, 0f, 20f, 1f, hitMe: true);
            Assert.IsFalse(BotThirdPartyRules.Choose(fight, 15f, 0.5f, 3f, -1).Hold, "one of them shoots at it: it fights");
        }

        [Test]
        public void CharlieLaunchesHisMissileAtASeenEnemyWithAnOpenWayNotPointBlank()
        {
            Assert.IsTrue(BotKitAbilityRules.Missile(true, 12f, 5f, 18f, true));
            Assert.IsFalse(BotKitAbilityRules.Missile(false, 12f, 5f, 18f, true));
            Assert.IsFalse(BotKitAbilityRules.Missile(true, 12f, 5f, 18f, false), "a wall in its way");
            Assert.IsFalse(BotKitAbilityRules.Missile(true, 4f, 5f, 18f, true));
            Assert.IsFalse(BotKitAbilityRules.Missile(true, 19f, 5f, 18f, true));
        }

        [Test]
        public void ABotGoesRoundTowardTheWeakSideTheShortWayAndOnlySoFar()
        {
            Assert.AreEqual(20f, BotKitAbilityRules.WeakSideTurn(80f, 100f, 35f), 1e-3f, "right onto it");
            Assert.AreEqual(35f, BotKitAbilityRules.WeakSideTurn(0f, 100f, 35f), 1e-3f);
            Assert.AreEqual(-35f, BotKitAbilityRules.WeakSideTurn(-150f, 150f, 35f), 1e-3f, "through the back of the compass");
        }

        [Test]
        public void ABotShootsAMissileThatComesAtIt()
        {
            Assert.IsTrue(BotKitAbilityRules.ShootsMissile(true, true, 10f, 12f, 20f, 40f));
            Assert.IsFalse(BotKitAbilityRules.ShootsMissile(true, true, 10f, 12f, 90f, 40f), "it flies past");
            Assert.IsFalse(BotKitAbilityRules.ShootsMissile(true, true, 13f, 12f, 20f, 40f));
            Assert.IsFalse(BotKitAbilityRules.ShootsMissile(false, true, 10f, 12f, 20f, 40f));
            Assert.IsFalse(BotKitAbilityRules.ShootsMissile(true, false, 10f, 12f, 20f, 40f));
        }

        [Test]
        public void AShotThatHurtNobodyAndStoppedOnAWallCountsAsAWallShot()
        {
            Assert.AreEqual(Overpower.Weapons.ShotOutcome.Hurt, Overpower.Weapons.ShotOutcomes.Of(true, true), "its blast reached someone past the wall");
            Assert.AreEqual(Overpower.Weapons.ShotOutcome.Wall, Overpower.Weapons.ShotOutcomes.Of(false, true));
            Assert.AreEqual(Overpower.Weapons.ShotOutcome.Missed, Overpower.Weapons.ShotOutcomes.Of(false, false), "ran out of range in the open");
            Assert.IsTrue(Overpower.Weapons.ShotOutcomes.StoppedShort(Overpower.Weapons.ShotOutcome.Wall, false, 6f, 12f, 1f), "a wall in front of its target");
            Assert.IsFalse(Overpower.Weapons.ShotOutcomes.StoppedShort(Overpower.Weapons.ShotOutcome.Wall, false, 15f, 12f, 1f), "missed, into the wall behind");
            Assert.IsFalse(Overpower.Weapons.ShotOutcomes.StoppedShort(Overpower.Weapons.ShotOutcome.Wall, true, 6f, 12f, 1f), "a bank shot");
            int seenNumber = -1;
            System.Action<int, Overpower.Weapons.ShotOutcome, bool, float, int> listen = (actor, outcome, bounced, metres, number) => seenNumber = number;
            Overpower.Weapons.ShotOutcomes.Ended += listen;
            try { Overpower.Weapons.ShotOutcomes.Report(5, Overpower.Weapons.ShotOutcome.Wall, false, 3f, 42); }
            finally { Overpower.Weapons.ShotOutcomes.Ended -= listen; }
            Assert.AreEqual(42, seenNumber, "each end names its own trigger pull, so overlapping shots are judged by their own target");
        }

        [Test]
        public void MarcelCurvesHisRocketThroughTheShortestOpenSpotPastTheCorner()
        {
            var me = Vector3.zero;
            var target = new Vector3(0f, 0f, 12f);
            var spots = new List<(Vector3, bool, bool)>
            {
                (new Vector3(2f, 0f, 5f), true, false),   // open to reach, but the target is still behind the wall from there
                (new Vector3(-6f, 0f, 8f), true, true),   // open both legs, the long way round
                (new Vector3(3f, 0f, 6f), true, true),    // open both legs, shorter
                (new Vector3(1f, 0f, 9f), false, true),   // shorter still, but a wall on the way out
            };
            Assert.AreEqual(2, BotKitRules.CurvePick(spots, me, target));
            Assert.AreEqual(-1, BotKitRules.CurvePick(spots.GetRange(0, 1), me, target), "no spot open both ways: no curved shot");
        }

        [Test]
        public void ItDoesNotWaitWhenTheTwoTeamsShootItsTeammateOrItStandsOnItsZone()
        {
            var atMate = new List<ThirdPartyEnemy> { E(1, 1, 0f, 20f), E(2, 2, 5f, 22f) };
            atMate[1] = new ThirdPartyEnemy { Actor = 2, Team = 2, Position = new Vector3(5f, 0, 20), Distance = 22f, Health01 = 1f, HitMyTeamLately = true };
            Assert.IsFalse(BotThirdPartyRules.Choose(atMate, 15f, 0.5f, 3f, -1).Hold, "one of them hits its teammate: it helps");
            var plain = new List<ThirdPartyEnemy> { E(1, 1, 0f, 20f), E(2, 2, 5f, 22f) };
            Assert.IsTrue(BotThirdPartyRules.Choose(plain, 15f, 0.5f, 3f, -1).Hold);
            Assert.IsFalse(BotThirdPartyRules.Choose(plain, 15f, 0.5f, 3f, -1, onOwnZone: true).Hold, "on its own zone it never stands off");
        }

        [Test]
        public void WithNobodyToAimAtItsMissileFliesOnOutward()
        {
            Assert.AreEqual(12f, BotAimRules.AimReach(true, 12f, true, 20f), 1e-4f, "on a target the aim is at the target");
            Assert.AreEqual(3f, BotAimRules.AimReach(false, 12f, false, 0f), 1e-4f);
            Assert.Greater(BotAimRules.AimReach(false, 0f, true, 20f), 25f, "well beyond the missile, so it does not turn back");
        }

        [Test]
        public void OfCloseEnemiesItTakesTheWeakestTiesTowardTheRoundLeader()
        {
            var near = new List<ThirdPartyEnemy> { E(1, 1, 0f, 10f, 0.9f), E(2, 1, 1f, 12f, 0.5f), E(3, 1, 2f, 30f, 0.1f) };
            Assert.AreEqual(2, BotThirdPartyRules.Choose(near, 15f, 0.5f, 3f, -1).Target, "the weakest about as close as the closest");
            var tie = new List<ThirdPartyEnemy> { E(1, 1, 0f, 10f, 0.5f), E(2, 2, 40f, 11f, 0.5f) };
            Assert.AreEqual(2, BotThirdPartyRules.Choose(tie, 15f, 0.5f, 3f, 2).Target, "equal: the round leader's player");
            Assert.IsTrue(BotThirdPartyRules.SecondTeamArrived(tie, 1, 15f), "a player of a second team close to its duel");
            Assert.IsFalse(BotThirdPartyRules.SecondTeamArrived(tie, 1, 5f));
        }
    }
}
