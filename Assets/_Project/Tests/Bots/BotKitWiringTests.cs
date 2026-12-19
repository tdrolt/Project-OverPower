using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Overpower.Bots;
using Overpower.Data;
using Overpower.Match;
using UnityEditor;

namespace Overpower.Tests
{
    /// <summary>The kit version's bots are wired in: the host claims their kits through the kit rules once the humans have picked, their
    /// bodies equip the kit like a player's, the brain plays the kit and the role through the tested rules, and BotConfig has a line and a
    /// liking for every kit. Structure only: the numbers are tuning.</summary>
    public class BotKitWiringTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static MethodInfo M(System.Type t, string name) => t.GetMethod(name, Any);

        [Test]
        public void TheHostClaimsABotsKitByTheRulesAndTheSameCheckAndSet()
        {
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(BotDirector), "ClaimKits", M(typeof(BotKitRules), nameof(BotKitRules.MayClaim))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotDirector), "ClaimKits", M(typeof(BotKitRules), nameof(BotKitRules.PickKit))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotDirector), "ClaimKits", M(typeof(KitClaims), nameof(KitClaims.TryClaimForBot))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(KitClaims), nameof(KitClaims.TryClaimForBot), M(typeof(KitRules), nameof(KitRules.CanClaim))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotDirector), "Update", M(typeof(BotDirector), "ClaimKits")));
            Assert.IsTrue(IlWiring.Uses(typeof(BotDirector), "ClaimKits", M(typeof(BotKitRules), nameof(BotKitRules.ClaimOrder))), "teams claim in turn");
        }

        [Test]
        public void ABotsRoleComesFromTheRule()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(BotDirector), nameof(BotDirector.RoleOf), M(typeof(BotKitRules), nameof(BotKitRules.RoleFor))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotDirector), nameof(BotDirector.RoleOf), M(typeof(BotKitRules), nameof(BotKitRules.LaneFor))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "UpdateRole", M(typeof(BotDirector), nameof(BotDirector.RoleOf))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "Think", M(typeof(BotBrain), "UpdateRole")));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "Think", M(typeof(BotBrain), "ReadKit")));
        }

        [Test]
        public void ABotsBodyEquipsTheKitItsHostClaimed()
        {
            // TakesKits is "this machine controls the body", not "the local human's": with IsLocalHuman back, a bot would keep its old build.
            MethodInfo takesKits = typeof(PlayerLoadout).GetProperty("TakesKits", Any).GetMethod;
            Assert.IsFalse(IlWiring.Uses(typeof(PlayerLoadout), takesKits.Name, M(typeof(Overpower.Net.BodyRole), nameof(Overpower.Net.BodyRole.IsLocalHuman))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerLoadout), "HeldKit", takesKits));
        }

        [Test]
        public void TheBrainPlaysTheKitThroughTheRules()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "ChooseAbilities", M(typeof(BotBrain), "ChooseKitAbilities")));
            foreach (string rule in new[] { nameof(BotKitAbilityRules.Hook), nameof(BotKitAbilityRules.Dome), nameof(BotKitAbilityRules.Trap),
                         nameof(BotKitAbilityRules.Lance), nameof(BotKitAbilityRules.FlameWall), nameof(BotKitAbilityRules.FireTrail),
                         nameof(BotKitAbilityRules.Fuse), nameof(BotKitAbilityRules.PortalHop), nameof(BotKitAbilityRules.MotionSight),
                         nameof(BotKitAbilityRules.ScoutDrone), nameof(BotKitAbilityRules.Missile), nameof(BotKitAbilityRules.Pulse), nameof(BotKitAbilityRules.SkyBeam),
                         nameof(BotKitAbilityRules.Link), nameof(BotKitAbilityRules.Shield), nameof(BotKitAbilityRules.SecondChance), nameof(BotKitAbilityRules.AirTotem) })
                Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "Use", M(typeof(BotKitAbilityRules), rule)), rule);
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "PlaceTotem", M(typeof(BotKitAbilityRules), nameof(BotKitAbilityRules.Totem))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "KitTrigger", M(typeof(BotKitRules), nameof(BotKitRules.HoldCharge))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "KitTrigger", M(typeof(BotKitRules), nameof(BotKitRules.ClickRocket))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "AimAndFire", M(typeof(BotBrain), "KitTrigger")));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "AimAndFire", M(typeof(BotBrain), "TryBankShot")), "Bruno banks his rounds off walls");
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "TryBankShot", M(typeof(BotBrain), "BankRay")));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "BankRay", M(typeof(BotKitRules), nameof(BotKitRules.BankHits))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "AimAndFire", M(typeof(BotBrain), "BankAlong")), "a bank shot's bounce along the gun's own aim");
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "AimAndFire", M(typeof(BotBrain), "CurveAlong")), "a rocket past a corner along the gun's own aim");
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "AimAndFire", M(typeof(BotBrain), "SpreadOpen")), "a scattering gun's cone is open");
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "RocketTurnPoint", M(typeof(BotBrain), "RocketRescue")), "a rocket past a corner with no open turn");
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "StartQueuedPress", M(typeof(BotBrain), "LinkSecondAim")), "the second marker is aimed as it goes");
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "AimAndFire", M(typeof(BotAimRules), nameof(BotAimRules.LeadSeconds))), "the lead covers a wind-up");
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "FightPoint", M(typeof(BotBrain), "HoldsStillToShoot")));
        }

        [Test]
        public void ItSteersItsMissileShootsDownAnothersAndGoesForTheWeakSide()
        {
            MethodInfo steers = typeof(BotBrain).GetProperty("SteersMissile", Any).GetMethod;
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "AimAndFire", steers), "its aim stays on the target, which steers the missile");
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "AimAndFire", M(typeof(BotBrain), "IncomingMissile")));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(BotBrain), "IncomingMissile", M(typeof(BotKitAbilityRules), nameof(BotKitAbilityRules.ShootsMissile))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "FightPoint", M(typeof(BotBrain), "TowardWeakSide")));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "TowardWeakSide", M(typeof(BotKitAbilityRules), nameof(BotKitAbilityRules.WeakSideTurn))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "AimAndFire", M(typeof(BotAimRules), nameof(BotAimRules.AimReach))));
        }

        [Test]
        public void TheTriggerNeedsTheBotsOwnLineAndCountsWhatItWastes()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "AimAndFire", M(typeof(BotBrain), "TargetWalls")), "its own line from the muzzle");
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "AimAndFire", M(typeof(BotBrain), "AllowedWalls")), "Larry's one wall");
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "AimAndFire", M(typeof(BotFireRules), nameof(BotFireRules.WastedShot))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "AimAndFire", M(typeof(BotFireRules), nameof(BotFireRules.HeatAllows))), "the bank shot's heat");
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "AimAndFire", typeof(BotBrain).GetProperty("HoldGun", Any).GetMethod), "queued keys hold the gun");
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "AimAndFire", M(typeof(BotBrain), "RocketTurnPoint")));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "RocketTurnPoint", M(typeof(BotKitRules), nameof(BotKitRules.RocketTurnNow))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "Act", M(typeof(BotBrain), "NoteShotAndTrip")));
            Assert.IsTrue(IlWiring.HandsOver(typeof(BotBrain), "OnEnable", M(typeof(BotBrain), "OnCast")), "real casts are counted");
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "FightPoint", M(typeof(BotBrain), "LineAround")), "it steps round to a spot with a line");
        }

        [Test]
        public void EachKitsAbilitiesGoThroughTheirNewRules()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "Use", M(typeof(BotKitAbilityRules), nameof(BotKitAbilityRules.CoverUse))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "Use", M(typeof(BotKitAbilityRules), nameof(BotKitAbilityRules.BlinkEscape))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "Use", M(typeof(BotKitAbilityRules), nameof(BotKitAbilityRules.SilviuFence))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "BlinkSpot", M(typeof(BotKitAbilityRules), nameof(BotKitAbilityRules.BlinkPick))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "SecondLinkWallSpot", M(typeof(BotKitAbilityRules), nameof(BotKitAbilityRules.SecondLinkWall))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "TotemBurstWanted", M(typeof(BotKitAbilityRules), nameof(BotKitAbilityRules.TotemBurst))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "PickTarget", M(typeof(BotBrain), "ThirdPartyPick")));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "ThirdPartyPick", M(typeof(BotThirdPartyRules), nameof(BotThirdPartyRules.Choose))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotDirector), nameof(BotDirector.LanesOf), M(typeof(BotKitRules), nameof(BotKitRules.TierThreeLanes))),
                "Dominion 3v3v3 gets Conquest's lanes: two laners and a roamer");
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "UpdateRole", M(typeof(BotKitRules), nameof(BotKitRules.ComebackLane))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "DominionGoal", M(typeof(BuildingManager), nameof(BuildingManager.MayTeamCapture))),
                "a Dominion bot weighs only zones next to its own");
        }

        [Test]
        public void TheBotShopsItsKitsItemsThroughTheRules()
        {
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(BotBrain), "Shop", M(typeof(BotKitRules), nameof(BotKitRules.Shops))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "TryNextItem", M(typeof(BotKitRules), nameof(BotKitRules.NextItem))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "ShopConquest", M(typeof(BotBrain), "TryNextItem")));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "ShopDominion", M(typeof(BotBrain), "DominionItemPointsLeft")));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(BotBrain), "OpenOverPower", M(typeof(BotKitRules), nameof(BotKitRules.PressOverPower))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "OpenOverPower", M(typeof(PlayerInputRouter), nameof(PlayerInputRouter.PressBotOverPower))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "Think", M(typeof(BotBrain), "OpenOverPower")));
        }

        [Test]
        public void EachKitsPlaystyleComesFromItsLineThroughTheRules()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "ChooseGoal", M(typeof(BotBrain), "KitFightPoint")));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(BotBrain), "KitFightPoint", M(typeof(BotKitRules), nameof(BotKitRules.DuckBack))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "KitFightPoint", M(typeof(BotKitRules), nameof(BotKitRules.Anchor))));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "Think", M(typeof(BotBrain), "NoteCover")));
            MethodInfo holds = typeof(BotBrain).GetProperty("HoldsLane", Any).GetMethod;
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "ConquestGoal", holds));
            Assert.IsTrue(IlWiring.Uses(typeof(BotBrain), "DominionGoal", holds));
        }

        [Test]
        public void BotConfigHasALineAndALikingForEveryKit()
        {
            var bots = AssetDatabase.LoadAssetAtPath<BotConfig>("Assets/_Project/Design/Settings/BotConfig.asset");
            var gameplay = AssetDatabase.LoadAssetAtPath<GameplayConfig>("Assets/_Project/Design/Settings/GameplayConfig.asset");
            var problems = new List<string>();
            foreach (KitDefinition kit in gameplay.Kits.Kits)
            {
                if (bots.KitBotFor(kit.Id) == null) problems.Add($"{kit.name}: no kit bot line");
                if (System.Array.IndexOf(bots.LanerKits, kit) < 0) problems.Add($"{kit.name}: not in the laners' list");
                bool laneOnly = bots.KitBotFor(kit.Id) != null && bots.KitBotFor(kit.Id).HoldsLane;
                // A long-range kit may be a laner only (Missile Marcel), so a team's roamer is a brawler.
                bool longRange = bots.KitBotFor(kit.Id) != null && bots.KitBotFor(kit.Id).Range == BotConfig.Laser;
                if (!laneOnly && !longRange && System.Array.IndexOf(bots.RoamerKits, kit) < 0) problems.Add($"{kit.name}: not in the roamers' list");
                if (laneOnly && System.Array.IndexOf(bots.RoamerKits, kit) >= 0) problems.Add($"{kit.name}: holds a lane but is in the roamers' list");
            }
            if (bots.LanerItems.Length == 0 || System.Array.IndexOf(bots.LanerItems, null) >= 0) problems.Add("the laners' item list is empty or has a hole");
            if (bots.RoamerItems.Length == 0 || System.Array.IndexOf(bots.RoamerItems, null) >= 0) problems.Add("the roamers' item list is empty or has a hole");
            CollectionAssert.IsEmpty(problems);
        }
    }
}
