using System.Reflection;
using NUnit.Framework;
using Overpower.Abilities;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.Data;
using Overpower.UI;
using Overpower.Vision;
using UnityEditor;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>The controlled drone (an attachment in no kit today): the game asks its rules where it matters, it flies on its pilot's
    /// movement keys, and its assets hold together beside Charlie's minimap drone (structure, never tuning numbers).</summary>
    public class ControlledDroneWiringTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const string AssetPath = "Assets/_Project/Design/Abilities/49 Controlled Drone A.asset";

        private static MethodInfo Of(System.Type type, string name) => type.GetMethod(name, Any);
        private static MethodInfo Getter(System.Type type, string name) => type.GetProperty(name, Any).GetMethod;

        [Test]
        public void HisMovementKeysFlyTheDroneInsteadOfHimAndHisViewFollowsIt()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(ControlledDroneAbility), nameof(ControlledDroneAbility.TryBuildCast), Of(typeof(PlayerInputRouter), nameof(PlayerInputRouter.SetMoveTaken))));
            Assert.IsTrue(IlWiring.Uses(typeof(ControlledDroneAbility), "ReleaseControl", Of(typeof(PlayerInputRouter), nameof(PlayerInputRouter.SetMoveTaken))));
            Assert.IsTrue(IlWiring.Uses(typeof(ControlledDroneAbility), nameof(ControlledDroneAbility.OwnerTick), Of(typeof(PlayerMotor), nameof(PlayerMotor.SteerInput))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(ControlledDroneAbility), nameof(ControlledDroneAbility.OwnerTick), Of(typeof(ControlledDroneRule), nameof(ControlledDroneRule.SendsSteer))));
            Assert.IsTrue(IlWiring.Uses(typeof(ControlledDroneAbility), nameof(ControlledDroneAbility.OwnerTick), Of(typeof(ControlledDroneRule), nameof(ControlledDroneRule.SteerKept))));
            Assert.IsTrue(IlWiring.Uses(typeof(ControlledDroneAbility), nameof(ControlledDroneAbility.OwnerTick), Of(typeof(ArenaSymmetry), nameof(ArenaSymmetry.IsInsideArena))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(ControlledDroneAbility), nameof(ControlledDroneAbility.OwnerTick), Of(typeof(ControlledDroneRule), nameof(ControlledDroneRule.Step))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(ControlledDroneAbility), nameof(ControlledDroneAbility.TryBuildCast), Of(typeof(ControlledDroneRule), nameof(ControlledDroneRule.Step))));
            Assert.IsTrue(IlWiring.Uses(typeof(ControlledDroneAbility), nameof(ControlledDroneAbility.OwnerTick), Of(typeof(CameraTracking), nameof(CameraTracking.SetFocusPoint))));
            Assert.IsTrue(IlWiring.Uses(typeof(ControlledDroneAbility), "ReleaseControl", Of(typeof(CameraTracking), nameof(CameraTracking.SetFocusPoint))));
            Assert.IsTrue(IlWiring.Uses(typeof(CameraTracking), "LateUpdate", Of(typeof(CameraViewRules), nameof(CameraViewRules.FocusStep))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerMotor), nameof(PlayerMotor.SteerInput), Getter(typeof(PlayerInputRouter), nameof(PlayerInputRouter.SteerAxis))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerMotor), nameof(PlayerMotor.SteerInput), Getter(typeof(PlayerInputRouter), nameof(PlayerInputRouter.BotSteerMove))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerMotor), nameof(PlayerMotor.MovementInput), Getter(typeof(PlayerInputRouter), nameof(PlayerInputRouter.MoveAxis))));
        }

        [Test]
        public void EveryClientFliesTheDroneOnTheSameRuleAndTheCooldownStartsAtTheEnd()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(ControlledDroneAbility), "get_" + nameof(ControlledDroneAbility.DronePosition), Of(typeof(ControlledDroneRule), nameof(ControlledDroneRule.PositionAt))));
            Assert.IsTrue(IlWiring.Uses(typeof(ControlledDroneAbility), nameof(ControlledDroneAbility.ExecuteCast), Of(typeof(ControlledDroneRule), nameof(ControlledDroneRule.Leashed))));
            Assert.IsTrue(IlWiring.Uses(typeof(ControlledDroneAbility), "Update", Of(typeof(ControlledDroneView), nameof(ControlledDroneView.FlyTo))));
            Assert.IsTrue(IlWiring.Uses(typeof(ControlledDroneAbility), "Launch", Of(typeof(ControlledDroneView), nameof(ControlledDroneView.Begin))));
            Assert.IsTrue(IlWiring.Uses(typeof(ControlledDroneAbility), "Launch", Of(typeof(ControlledDroneSight), nameof(ControlledDroneSight.Track))));
            Assert.IsTrue(IlWiring.Uses(typeof(ControlledDroneAbility), "Land", Of(typeof(ControlledDroneSight), nameof(ControlledDroneSight.Stop))));
            Assert.IsTrue(IlWiring.Uses(typeof(ControlledDroneAbility), "Land", Of(typeof(ControlledDroneView), nameof(ControlledDroneView.Fall))));
            Assert.IsTrue(IlWiring.Uses(typeof(ControlledDroneAbility), "EndControl", Of(typeof(AbilityModule), "SpendCharge")));
            Assert.IsTrue(IlWiring.Uses(typeof(TeamSight), "Refresh", Of(typeof(ControlledDroneSight), nameof(ControlledDroneSight.AppendEyes))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(ControlledDroneSight), nameof(ControlledDroneSight.AppendEyes), Of(typeof(ControlledDroneRule), nameof(ControlledDroneRule.SharesSight))));
        }

        [Test]
        public void TheDartAsksTheRuleAndATagRevealsAndMarks()
        {
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(ControlledDroneAbility), "HandlePrimaryPressed", Of(typeof(ControlledDroneRule), nameof(ControlledDroneRule.MayFireDart))));
            Assert.IsTrue(IlWiring.Uses(typeof(ControlledDroneAbility), "StepDart", Of(typeof(ControlledDroneRule), nameof(ControlledDroneRule.Contact))));
            Assert.IsTrue(IlWiring.Uses(typeof(ControlledDroneAbility), "EndDart", Of(typeof(TeamSight), nameof(TeamSight.Reveal))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(ControlledDroneAbility), "EndDart", Of(typeof(ControlledDroneRule), nameof(ControlledDroneRule.ShowsTagMark))));
            Assert.IsTrue(IlWiring.Uses(typeof(ControlledDroneAbility), "EndDart", Of(typeof(DroneTagMarkView), nameof(DroneTagMarkView.Begin))));
            Assert.IsTrue(IlWiring.Uses(typeof(ControlledDroneAbility), "FireDartView", Of(typeof(DroneDartView), nameof(DroneDartView.Begin))));
        }

        [Test]
        public void ADroneEyeOnlyJoinsItsOwnTeamsSightWhileItFlies()
        {
            ControlledDroneSight.Clear();
            var floor = new GameObject("drone floor").transform;
            try
            {
                floor.position = new Vector3(10f, 1f, 5f);
                ControlledDroneSight.Track(floor, 2, 6f, 30f);
                var eyes = new System.Collections.Generic.List<Eye>();
                ControlledDroneSight.AppendEyes(1, eyes);
                Assert.IsEmpty(eyes, "the other team sees nothing through it");
                ControlledDroneSight.AppendEyes(2, eyes);
                Assert.AreEqual(1, eyes.Count);
                Assert.AreEqual(new Vector2(10f, 5f), eyes[0].Position);
                Assert.AreEqual(6f, eyes[0].Shape.CircleRadius);
                Assert.AreEqual(31f, eyes[0].EyeY, "it looks down from above");

                floor.position = new Vector3(-4f, 1f, 2f);
                eyes.Clear();
                ControlledDroneSight.AppendEyes(2, eyes);
                Assert.AreEqual(new Vector2(-4f, 2f), eyes[0].Position, "the eye moves with the drone");

                ControlledDroneSight.Stop(floor);
                eyes.Clear();
                ControlledDroneSight.AppendEyes(2, eyes);
                Assert.IsEmpty(eyes, "a landed drone sees nothing");
            }
            finally
            {
                ControlledDroneSight.Clear();
                Object.DestroyImmediate(floor.gameObject);
            }
        }

        [Test]
        public void ItIsItsOwnAbilityInNoKitAndNotInTheShop()
        {
            var drone = AssetDatabase.LoadAssetAtPath<AbilityDefinition>(AssetPath);
            Assert.NotNull(drone);
            Assert.AreEqual(AbilitySlot.Attachment, drone.Slot);
            Assert.IsFalse(drone.SoldInShop, "kit only, and in no kit today");
            Assert.NotNull(drone.Icon);
            Assert.IsNotEmpty(drone.Description);
            Assert.NotNull(drone.ModulePrefab.GetComponent<ControlledDroneAbility>());
            Assert.IsNull(drone.ModulePrefab.GetComponent<ScoutDroneAbility>());

            var abilities = AssetDatabase.LoadAssetAtPath<AbilityCatalogue>("Assets/_Project/Design/Abilities/AbilityCatalogue.asset");
            Assert.AreSame(drone, abilities.Resolve(drone.Id), "the cast RPC finds it by id");
            var scout = AssetDatabase.LoadAssetAtPath<AbilityDefinition>("Assets/_Project/Design/Abilities/39 Scout Drone A.asset");
            Assert.AreNotEqual(scout.Id, drone.Id);
            Assert.AreNotEqual(scout.Icon, drone.Icon);

            foreach (string guid in AssetDatabase.FindAssets("t:KitDefinition", new[] { "Assets/_Project/Design/Kits" }))
            {
                var kit = AssetDatabase.LoadAssetAtPath<KitDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.AreNotSame(drone, kit.Secondary, kit.name);
                Assert.AreNotSame(drone, kit.Shift, kit.name);
                Assert.AreNotSame(drone, kit.Ultimate, kit.name);
            }

            var look = AssetDatabase.LoadAssetAtPath<ArenaLook>("Assets/_Project/Design/Settings/ArenaLook.asset");
            Assert.IsTrue(look.TryGetLook(drone.Id, out AbilityLook row));
            Assert.AreNotEqual(LookShape.NoLook, row.Shape);
            Assert.NotNull(look.controlledDroneDeploySound);
            Assert.NotNull(look.droneFlightSound);
            Assert.NotNull(look.droneDartSound);
            Assert.NotNull(look.controlledDroneScanSound);
        }
    }
}
