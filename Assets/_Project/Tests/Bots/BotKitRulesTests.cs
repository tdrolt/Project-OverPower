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
        public void AChargingGunIsHeldThenLetGo()
        {
            Assert.IsTrue(BotKitRules.HoldCharge(true, false, 0f, 1.2f), "starts holding");
            Assert.IsTrue(BotKitRules.HoldCharge(true, true, 1f, 1.2f), "keeps holding");
            Assert.IsFalse(BotKitRules.HoldCharge(true, true, 1.2f, 1.2f), "lets go at the strongest level");
            Assert.IsFalse(BotKitRules.HoldCharge(false, true, 0.3f, 1.2f), "lets go when it no longer wants to shoot");
            Assert.IsFalse(BotKitRules.HoldCharge(false, false, 0f, 1.2f));
        }

        [Test]
        public void AGuidedRocketIsClickedThenTurnedOnce()
        {
            Assert.IsTrue(BotKitRules.ClickRocket(true, false, false, 9f, 0.6f), "a click fires");
            Assert.IsFalse(BotKitRules.ClickRocket(true, true, false, 9f, 0.6f), "a click is one frame down");
            Assert.IsFalse(BotKitRules.ClickRocket(true, false, true, 0.3f, 0.6f), "the rocket flies a while first");
            Assert.IsTrue(BotKitRules.ClickRocket(false, false, true, 0.6f, 0.6f), "then a click turns it");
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
            Assert.IsTrue(BotKitAbilityRules.PortalHop(true, 8f, 12f, false, true, 0f, 30f));
            Assert.IsFalse(BotKitAbilityRules.PortalHop(false, 8f, 12f, true, true, 40f, 30f), "not in a fight");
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
        public void MarcelArmsHisSecondChanceAsAFightStartsWhileHealthy()
        {
            Assert.IsTrue(BotKitAbilityRules.SecondChance(true, 0.9f, 0.6f));
            Assert.IsFalse(BotKitAbilityRules.SecondChance(true, 0.4f, 0.6f), "too hurt: he would come back hurt");
            Assert.IsFalse(BotKitAbilityRules.SecondChance(false, 1f, 0.6f), "no fight");
        }

        [Test]
        public void MarcelsSecondLinkMarkerGoesToASecondEnemyElsePastTheFirst()
        {
            Vector3 second = new Vector3(5, 0, 5);
            Assert.AreEqual(second, BotKitAbilityRules.SecondLinkPoint(Vector3.zero, new Vector3(10, 0, 0), true, second, 6f));
            Assert.AreEqual(new Vector3(16, 0, 0), BotKitAbilityRules.SecondLinkPoint(Vector3.zero, new Vector3(10, 0, 0), false, second, 6f));
        }

        [Test]
        public void TommyPicksFireUpCloseEarthWhenPushedAndWaterFromTheBackLine()
        {
            Assert.AreEqual(BotTotemChoice.None, BotKitAbilityRules.Totem(true, false, 99f, 6f, 14f));
            Assert.AreEqual(BotTotemChoice.None, BotKitAbilityRules.Totem(false, true, 20f, 6f, 14f), "the fight is too far");
            Assert.AreEqual(BotTotemChoice.Earth, BotKitAbilityRules.Totem(true, true, 4f, 6f, 14f), "pushed or defending a zone: Earth, even up close");
            Assert.AreEqual(BotTotemChoice.Fire, BotKitAbilityRules.Totem(false, true, 5f, 6f, 14f), "close quarters: Fire");
            Assert.AreEqual(BotTotemChoice.Water, BotKitAbilityRules.Totem(false, true, 10f, 6f, 14f), "a ranged trade from the back line: Water");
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
    }
}
