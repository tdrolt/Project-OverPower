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
    /// <summary>Charge Charlie (card B6): the game asks the charge level, drone, pulse and Sky beam rules where it matters, the drone flies
    /// on his movement keys, and the kit's assets hold together (structure, never tuning numbers).</summary>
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
        public void HisMovementKeysFlyTheDroneInsteadOfHimAndHisViewFollowsIt()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), nameof(ScoutDroneAbility.TryBuildCast), Of(typeof(PlayerInputRouter), nameof(PlayerInputRouter.SetMoveTaken))));
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), "ReleaseControl", Of(typeof(PlayerInputRouter), nameof(PlayerInputRouter.SetMoveTaken))));
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), nameof(ScoutDroneAbility.OwnerTick), Of(typeof(PlayerMotor), nameof(PlayerMotor.SteerInput))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(ScoutDroneAbility), nameof(ScoutDroneAbility.OwnerTick), Of(typeof(ScoutDroneRule), nameof(ScoutDroneRule.SendsSteer))));
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), nameof(ScoutDroneAbility.OwnerTick), Of(typeof(ScoutDroneRule), nameof(ScoutDroneRule.SteerKept))));
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), nameof(ScoutDroneAbility.OwnerTick), Of(typeof(ArenaSymmetry), nameof(ArenaSymmetry.IsInsideArena))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(ScoutDroneAbility), nameof(ScoutDroneAbility.OwnerTick), Of(typeof(ScoutDroneRule), nameof(ScoutDroneRule.Step))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(ScoutDroneAbility), nameof(ScoutDroneAbility.TryBuildCast), Of(typeof(ScoutDroneRule), nameof(ScoutDroneRule.Step))));
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), nameof(ScoutDroneAbility.OwnerTick), Of(typeof(CameraTracking), nameof(CameraTracking.SetFocusPoint))));
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), "ReleaseControl", Of(typeof(CameraTracking), nameof(CameraTracking.SetFocusPoint))));
            Assert.IsTrue(IlWiring.Uses(typeof(CameraTracking), "LateUpdate", Of(typeof(CameraViewRules), nameof(CameraViewRules.FocusStep))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerMotor), nameof(PlayerMotor.SteerInput), Getter(typeof(PlayerInputRouter), nameof(PlayerInputRouter.SteerAxis))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerMotor), nameof(PlayerMotor.SteerInput), Getter(typeof(PlayerInputRouter), nameof(PlayerInputRouter.BotSteerMove))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerMotor), nameof(PlayerMotor.MovementInput), Getter(typeof(PlayerInputRouter), nameof(PlayerInputRouter.MoveAxis))));
        }

        [Test]
        public void EveryClientFliesTheDroneOnTheSameRuleAndTheCooldownStartsAtTheEnd()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), "get_" + nameof(ScoutDroneAbility.DronePosition), Of(typeof(ScoutDroneRule), nameof(ScoutDroneRule.PositionAt))));
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), nameof(ScoutDroneAbility.ExecuteCast), Of(typeof(ScoutDroneRule), nameof(ScoutDroneRule.Leashed))));
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), "Update", Of(typeof(ScoutDroneView), nameof(ScoutDroneView.FlyTo))));
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), "Launch", Of(typeof(ScoutDroneView), nameof(ScoutDroneView.Begin))));
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), "Launch", Of(typeof(DroneSight), nameof(DroneSight.Track))));
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), "Land", Of(typeof(DroneSight), nameof(DroneSight.Stop))));
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), "Land", Of(typeof(ScoutDroneView), nameof(ScoutDroneView.Fall))));
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), "EndControl", Of(typeof(AbilityModule), "SpendCharge")));
            Assert.IsTrue(IlWiring.Uses(typeof(TeamSight), "Refresh", Of(typeof(DroneSight), nameof(DroneSight.AppendEyes))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(DroneSight), nameof(DroneSight.AppendEyes), Of(typeof(ScoutDroneRule), nameof(ScoutDroneRule.SharesSight))));
        }

        [Test]
        public void TheDartAsksTheRuleAndATagRevealsAndMarks()
        {
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(ScoutDroneAbility), "HandlePrimaryPressed", Of(typeof(ScoutDroneRule), nameof(ScoutDroneRule.MayFireDart))));
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), "StepDart", Of(typeof(ScoutDroneRule), nameof(ScoutDroneRule.Contact))));
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), "EndDart", Of(typeof(TeamSight), nameof(TeamSight.Reveal))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(ScoutDroneAbility), "EndDart", Of(typeof(ScoutDroneRule), nameof(ScoutDroneRule.ShowsTagMark))));
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), "EndDart", Of(typeof(DroneTagMarkView), nameof(DroneTagMarkView.Begin))));
            Assert.IsTrue(IlWiring.Uses(typeof(ScoutDroneAbility), "FireDartView", Of(typeof(DroneDartView), nameof(DroneDartView.Begin))));
        }

        [Test]
        public void ADroneEyeOnlyJoinsItsOwnTeamsSightWhileItFlies()
        {
            DroneSight.Clear();
            var floor = new GameObject("drone floor").transform;
            try
            {
                floor.position = new Vector3(10f, 1f, 5f);
                DroneSight.Track(floor, 2, 6f, 30f);
                var eyes = new System.Collections.Generic.List<Eye>();
                DroneSight.AppendEyes(1, eyes);
                Assert.IsEmpty(eyes, "the other team sees nothing through it");
                DroneSight.AppendEyes(2, eyes);
                Assert.AreEqual(1, eyes.Count);
                Assert.AreEqual(new Vector2(10f, 5f), eyes[0].Position);
                Assert.AreEqual(6f, eyes[0].Shape.CircleRadius);
                Assert.AreEqual(31f, eyes[0].EyeY, "it looks down from above");

                floor.position = new Vector3(-4f, 1f, 2f);
                eyes.Clear();
                DroneSight.AppendEyes(2, eyes);
                Assert.AreEqual(new Vector2(-4f, 2f), eyes[0].Position, "the eye moves with the drone");

                DroneSight.Stop(floor);
                eyes.Clear();
                DroneSight.AppendEyes(2, eyes);
                Assert.IsEmpty(eyes, "a landed drone sees nothing");
            }
            finally
            {
                DroneSight.Clear();
                Object.DestroyImmediate(floor.gameObject);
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
        public void CharlieIsPlayableWithHisShotDronePulseAndSkyBeam()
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
            Assert.NotNull(charlie.Secondary.ModulePrefab.GetComponent<ScoutDroneAbility>());
            Assert.IsFalse(charlie.Secondary.MovesUser);
            Assert.NotNull(charlie.Shift.ModulePrefab.GetComponent<SonicPulseAbility>());
            Assert.AreEqual(AbilitySlot.Ultimate, charlie.Ultimate.Slot);
            Assert.NotNull(charlie.Ultimate.ModulePrefab.GetComponent<SkyBeamAbility>());

            var look = AssetDatabase.LoadAssetAtPath<ArenaLook>("Assets/_Project/Design/Settings/ArenaLook.asset");
            foreach (AbilityDefinition own in new[] { charlie.Secondary, charlie.Shift, charlie.Ultimate })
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
            Assert.NotNull(look.droneFlightSound);
            Assert.NotNull(look.droneDartSound);
            Assert.NotNull(look.droneScanSound);
            Assert.NotNull(look.skyBeamWarnSound);
            Assert.NotNull(look.skyBeamTickSound);
        }
    }
}
