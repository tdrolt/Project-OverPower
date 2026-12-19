using System.Reflection;
using NUnit.Framework;
using Overpower.Abilities;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.Data;
using Overpower.UI;
using Overpower.Vision;
using Overpower.Weapons;
using UnityEditor;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>Charge Charlie (card B6): the game asks the charge level, drone, pulse and Sky beam rules where it matters, the minimap
    /// click reaches the drone through the path a real click takes, and the kit's assets hold together (structure, never tuning numbers).</summary>
    public class CharlieKitWiringTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const string CharliePath = "Assets/_Project/Design/Kits/06 Charge Charlie.asset";

        private static MethodInfo Of(System.Type type, string name) => type.GetMethod(name, Any);
        private static MethodInfo Getter(System.Type type, string name) => type.GetProperty(name, Any).GetMethod;
        private static KitDefinition Charlie() => AssetDatabase.LoadAssetAtPath<KitDefinition>(CharliePath);

        // ---- the charged shot ------------------------------------------------------------------------------

        [Test]
        public void EveryClientReadsTheLevelFromTheShotsChargeAndDealsItsDamage()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), nameof(WeaponFiring.ChargeLevelOf), Of(typeof(ChargeLevelRule), nameof(ChargeLevelRule.Level))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), nameof(WeaponFiring.ChargeLevelOf), Of(typeof(ChargeLevelRule), nameof(ChargeLevelRule.HeldSeconds))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "ChargedDamage", Of(typeof(ChargeLevelRule), nameof(ChargeLevelRule.Damage))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "ChargedDamage", Of(typeof(WeaponFiring), nameof(WeaponFiring.ChargeLevelOf))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "BuildShots", Of(typeof(WeaponFiring), "ChargedDamage")));
        }

        [Test]
        public void TheReleaseHopsTheWayHeMovesThroughTheOneBodyMoverAndIgnoresGrounded()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "TryFire", Of(typeof(WeaponFiring), "HopOnRelease")));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "HopOnRelease", Of(typeof(ChargeLevelRule), nameof(ChargeLevelRule.HopMetres))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "HopOnRelease", Of(typeof(ChargeLevelRule), nameof(ChargeLevelRule.HopDirection))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "HopOnRelease", Of(typeof(PlayerMotor), nameof(PlayerMotor.MovementInput))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "HopOnRelease", Getter(typeof(PlayerStatusEffects), nameof(PlayerStatusEffects.IsHeld))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "HopOnRelease", Of(typeof(PlayerDisplacement), nameof(PlayerDisplacement.DisplaceVoluntary))));
            Assert.IsFalse(IlWiring.Uses(typeof(WeaponFiring), "HopOnRelease", Getter(typeof(PlayerStatusEffects), nameof(PlayerStatusEffects.IsGrounded))),
                "the hop is part of the gun, not a movement ability");

            // The shot leaves before the hop: the RPC is sent first, so a peek fires from the corner.
            MethodInfo tryFire = typeof(WeaponFiring).GetMethod("TryFire", Any, null, new[] { typeof(bool) }, null);
            var rpcAt = IlWiring.CallOffsets(tryFire, typeof(Photon.Pun.PhotonView).GetMethod(nameof(Photon.Pun.PhotonView.RPC),
                new[] { typeof(string), typeof(Photon.Pun.RpcTarget), typeof(object[]) }));
            var hopAt = IlWiring.CallOffsets(tryFire, Of(typeof(WeaponFiring), "HopOnRelease"));
            Assert.IsNotEmpty(rpcAt);
            Assert.IsNotEmpty(hopAt);
            Assert.Less(rpcAt[0], hopAt[0]);
        }

        [Test]
        public void TheTopLevelPiercesEnemiesOnHisBulletOnly()
        {
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(PierceAtChargeLevel), nameof(PierceAtChargeLevel.OnHit), Of(typeof(ChargeLevelRule), nameof(ChargeLevelRule.Pierces))));
            Assert.IsTrue(IlWiring.Uses(typeof(PierceAtChargeLevel), nameof(PierceAtChargeLevel.OnHit), Of(typeof(ProjectileMotor), nameof(ProjectileMotor.Ignore))));

            WeaponDefinition shot = Charlie().Weapon;
            Assert.NotNull(shot.ProjectilePrefab.GetComponent<PierceAtChargeLevel>());
            Assert.NotNull(shot.ProjectilePrefab.GetComponent<ProjectileMotor>(), "a bullet, so it obeys the Dome and passes Bruno's pads");
            Assert.IsNull(shot.ProjectilePrefab.GetComponent<Hitscan>());
            var baseline = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Design/Weapons/01 Baseline.asset");
            Assert.IsNull(baseline.ProjectilePrefab.GetComponent<PierceAtChargeLevel>(), "today's bullet stays as it is");
        }

        [Test]
        public void TheChargeRingMarksTheLevelsAndTheGunPlaysTheirTones()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(ChargeRingView), "LateUpdate", Of(typeof(ChargeLevelRule), nameof(ChargeLevelRule.StepFraction))));
            Assert.IsTrue(IlWiring.Uses(typeof(ChargeRingView), "LateUpdate", Of(typeof(WeaponFiring), nameof(WeaponFiring.ChargeLevelOf))));
            Assert.IsTrue(IlWiring.Uses(typeof(ChargeRingView), "LateUpdate", Of(typeof(ChargeRingView), "ShowLevel")));
            Assert.IsTrue(IlWiring.Uses(typeof(ChargeRingView), "ShowLevel", Getter(typeof(WeaponDefinition), nameof(WeaponDefinition.Level1Sfx))));
            Assert.IsTrue(IlWiring.Uses(typeof(ChargeRingView), "ShowLevel", Getter(typeof(WeaponDefinition), nameof(WeaponDefinition.Level2Sfx))));
        }

        // ---- the drone ------------------------------------------------------------------------------------

        [Test]
        public void AMinimapClickReachesTheDroneThroughTheSamePressARightClickMakes()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(MinimapClickCatcher), nameof(MinimapClickCatcher.OnPointerClick), Of(typeof(MinimapView), nameof(MinimapView.ClickAt))));
            Assert.IsTrue(IlWiring.Uses(typeof(MinimapView), nameof(MinimapView.ClickAt), Of(typeof(MinimapLayout), nameof(MinimapLayout.MapToWorld))));
            Assert.IsTrue(IlWiring.Uses(typeof(MinimapView), nameof(MinimapView.ClickAt), Of(typeof(MinimapTargeting), nameof(MinimapTargeting.Pick))));
            Assert.IsTrue(IlWiring.Uses(typeof(MinimapView), "UpdateAim", Getter(typeof(MinimapTargeting), nameof(MinimapTargeting.Current))));
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), nameof(ScoutDroneAbility.Pick), Of(typeof(AbilityRunner), nameof(AbilityRunner.PressSlot))));
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), nameof(ScoutDroneAbility.TryBuildCast), Of(typeof(AoeZoneRecast), nameof(AoeZoneRecast.LandingPoint))));
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), "StartAiming", Of(typeof(MinimapTargeting), nameof(MinimapTargeting.Begin))));
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), "StopAiming", Of(typeof(MinimapTargeting), nameof(MinimapTargeting.End))));
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), nameof(ScoutDroneAbility.Interrupt), Of(typeof(ScoutDroneAbility), "StopAiming")));
        }

        [Test]
        public void EveryClientShowsTheCircleAndHisTeamSeesThroughTheDrone()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), nameof(ScoutDroneAbility.ExecuteCast), Of(typeof(DroneSight), nameof(DroneSight.Add))));
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), nameof(ScoutDroneAbility.ExecuteCast), Of(typeof(ScoutDroneView), nameof(ScoutDroneView.Begin))));
            Assert.IsTrue(IlWiring.Uses(typeof(TeamSight), "Refresh", Of(typeof(DroneSight), nameof(DroneSight.AppendEyes))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(DroneSight), nameof(DroneSight.AppendEyes), Of(typeof(ScoutDroneRule), nameof(ScoutDroneRule.SharesSight))));
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneView), "LateUpdate", Of(typeof(ScoutDroneRule), nameof(ScoutDroneRule.Phase))));
        }

        [Test]
        public void ADroneEyeOnlyJoinsItsOwnTeamsSightWhileItShows()
        {
            DroneSight.Clear();
            try
            {
                float now = Time.time;
                DroneSight.Add(2, new Vector3(10f, 0f, 5f), 6f, 30f, now - 1f, now + 3f);
                DroneSight.Add(2, new Vector3(-10f, 0f, 5f), 6f, 30f, now + 1f, now + 5f);
                var eyes = new System.Collections.Generic.List<Eye>();
                DroneSight.AppendEyes(1, now, eyes);
                Assert.IsEmpty(eyes, "the other team sees nothing through it");
                DroneSight.AppendEyes(2, now, eyes);
                Assert.AreEqual(1, eyes.Count, "the one still waiting adds nothing yet");
                Assert.AreEqual(new Vector2(10f, 5f), eyes[0].Position);
                Assert.AreEqual(6f, eyes[0].Shape.CircleRadius);
                Assert.AreEqual(30f, eyes[0].EyeY, "it looks down from above");
            }
            finally
            {
                DroneSight.Clear();
            }
        }

        // ---- Sonic Pulse ----------------------------------------------------------------------------------

        [Test]
        public void APushEndsInTheRulesStunOrSlow()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(SonicPulseAbility), "HandlePushEnd", Of(typeof(SonicPulseRule), nameof(SonicPulseRule.Ending))));
        }

        [Test]
        public void HisPulseIsAShiftMoveThatGroundedBlocksAndTodaysPulseKeepsNoSlow()
        {
            AbilityDefinition pulse = Charlie().Shift;
            Assert.AreEqual(AbilitySlot.Mobility, pulse.Slot);
            Assert.IsTrue(pulse.MovesUser, "it throws him back too, so Grounded blocks it (card B1)");
            Assert.AreEqual(CastBlock.Grounded, CastGate.ForMovement(CastBlock.None, grounded: true, pulse.MovesUser));
            Assert.IsFalse(pulse.SoldInShop);

            var own = new SerializedObject(pulse.ModulePrefab.GetComponent<SonicPulseAbility>());
            Assert.Greater(own.FindProperty("openSlowFraction").floatValue, 0f);
            Assert.Greater(own.FindProperty("openSlowSeconds").floatValue, 0f);

            var today = AssetDatabase.LoadAssetAtPath<AbilityDefinition>("Assets/_Project/Design/Abilities/23 Sonic Pulse A.asset");
            Assert.AreNotSame(today.ModulePrefab, pulse.ModulePrefab, "today's Pulse keeps its own numbers");
            Assert.AreEqual(0f, new SerializedObject(today.ModulePrefab.GetComponent<SonicPulseAbility>()).FindProperty("openSlowFraction").floatValue);
            Assert.IsFalse(today.MovesUser);
        }

        // ---- Sky beam -------------------------------------------------------------------------------------

        [Test]
        public void TheBeamUsesTheHealZonesRecastToPlaceAndToSteer()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(SkyBeamAbility), "get_CurrentChoice", Of(typeof(AoeZoneRecast), nameof(AoeZoneRecast.Choose))));
            Assert.IsTrue(IlWiring.Uses(typeof(SkyBeamAbility), nameof(SkyBeamAbility.TryBuildCast), Getter(typeof(SkyBeamAbility), "CurrentChoice")));
            Assert.IsTrue(IlWiring.Uses(typeof(SkyBeamAbility), nameof(SkyBeamAbility.TryBuildCast), Of(typeof(AoeZoneRecast), nameof(AoeZoneRecast.LandingPoint))));
            Assert.IsTrue(IlWiring.Uses(typeof(SkyBeamAbility), "get_IsReady", Getter(typeof(SkyBeamAbility), "CurrentChoice")));
            Assert.IsTrue(IlWiring.Uses(typeof(SkyBeamAbility), nameof(SkyBeamAbility.ExecuteCast), Of(typeof(SkyBeam), nameof(SkyBeam.Steer))));
            Assert.IsTrue(IlWiring.Uses(typeof(SkyBeamAbility), nameof(SkyBeamAbility.ExecuteCast), Of(typeof(SkyBeam), nameof(SkyBeam.Begin))));
        }

        [Test]
        public void TheBeamBurnsOnTheServerClockWhereItsCircleIsNow()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(SkyBeam), "Update", Of(typeof(SkyBeamRule), nameof(SkyBeamRule.TicksDue))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(SkyBeam), "Update", Of(typeof(SkyBeamRule), nameof(SkyBeamRule.Over))));
            Assert.IsTrue(IlWiring.Uses(typeof(SkyBeam), "get_Centre", Of(typeof(SkyBeamRule), nameof(SkyBeamRule.CentreAt))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(SkyBeam), "Burn", Of(typeof(FuseRule), nameof(FuseRule.Catches))));
            Assert.IsTrue(IlWiring.Uses(typeof(SkyBeam), "Burn", Of(typeof(PlacedEffects), nameof(PlacedEffects.SkyBeamBurn))));
            Assert.IsTrue(IlWiring.Uses(typeof(SkyBeam), "Burn", Of(typeof(FriendlyFire), nameof(FriendlyFire.IsSelfOrTeammate))));
        }

        // ---- assets --------------------------------------------------------------------------------------

        [Test]
        public void CharlieIsPlayableWithHisShotMissilePulseAndSkyBeam()
        {
            KitDefinition charlie = Charlie();
            Assert.NotNull(charlie);
            Assert.IsTrue(charlie.Playable);
            CollectionAssert.IsEmpty(charlie.Validate());

            WeaponDefinition shot = charlie.Weapon;
            Assert.IsTrue(shot.HasChargeLevels);
            Assert.IsFalse(shot.SoldInShop, "kit only");
            Assert.NotNull(shot.Icon);
            Assert.Greater(shot.PiercesFromLevel, 0);
            Assert.AreEqual(shot.Level2Seconds, shot.MaxChargeSeconds, 1e-4f, "the full charge is level 2");
            Assert.NotNull(shot.Level1Sfx);
            Assert.NotNull(shot.Level2Sfx);
            var today = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Design/Weapons/06 Burst - Charge.asset");
            Assert.IsFalse(today.HasChargeLevels, "today's Charge stays as it is");
            var weapons = AssetDatabase.LoadAssetAtPath<WeaponCatalogue>("Assets/_Project/Design/Weapons/WeaponCatalogue.asset");
            Assert.AreSame(shot, weapons.Resolve(shot.Id), "the fire RPC finds it by id");

            Assert.AreEqual(AbilitySlot.Attachment, charlie.Secondary.Slot);
            Assert.NotNull(charlie.Secondary.ModulePrefab.GetComponent<GuidedMissileAbility>());
            Assert.IsFalse(charlie.Secondary.MovesUser);
            Assert.NotNull(charlie.Shift.ModulePrefab.GetComponent<SonicPulseAbility>());
            Assert.AreEqual(AbilitySlot.Ultimate, charlie.Ultimate.Slot);
            Assert.NotNull(charlie.Ultimate.ModulePrefab.GetComponent<SkyBeamAbility>());

            var look = AssetDatabase.LoadAssetAtPath<ArenaLook>("Assets/_Project/Design/Settings/ArenaLook.asset");
            // His old secondary stays whole, so putting it back in the kit's slot is all it takes.
            var drone = AssetDatabase.LoadAssetAtPath<AbilityDefinition>("Assets/_Project/Design/Abilities/39 Scout Drone A.asset");
            Assert.AreEqual(AbilitySlot.Attachment, drone.Slot);
            Assert.NotNull(drone.ModulePrefab.GetComponent<ScoutDroneAbility>());
            foreach (AbilityDefinition own in new[] { charlie.Secondary, charlie.Shift, charlie.Ultimate, drone })
            {
                Assert.IsFalse(own.SoldInShop, own.name);
                Assert.NotNull(own.Icon, own.name);
                Assert.IsNotEmpty(own.Description, own.name);
                Assert.IsTrue(look.TryGetLook(own.Id, out AbilityLook row), own.name);
                Assert.AreNotEqual(LookShape.NoLook, row.Shape, own.name);
            }
            foreach (AbilitySlot slot in new[] { AbilitySlot.Primary, AbilitySlot.Attachment, AbilitySlot.Mobility, AbilitySlot.Ultimate })
                Assert.IsNotEmpty(charlie.LineFor(slot), slot.ToString());
            Assert.NotNull(look.droneDeploySound);
            Assert.NotNull(look.droneScanSound);
            Assert.NotNull(look.skyBeamWarnSound);
            Assert.NotNull(look.skyBeamTickSound);
        }
    }
}
