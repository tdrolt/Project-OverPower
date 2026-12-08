using System.Linq;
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
    /// <summary>Lazer Larry (card B3): the game asks the stand-still, trap and Motion Sight rules where it matters, Held is wired like
    /// Grounded, and the kit's assets hold together (structure only, never the tuning numbers).</summary>
    public class LarryKitWiringTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const string LarryPath = "Assets/_Project/Design/Kits/03 Lazer Larry.asset";

        private static MethodInfo Of(System.Type type, string name) => type.GetMethod(name, Any);
        private static MethodInfo Getter(System.Type type, string name) => type.GetProperty(name, Any).GetMethod;

        // ---- the laser -----------------------------------------------------------------------------------

        [Test]
        public void TheNextShotIsTheThroughWallsFormExactlyWhenTheRuleSaysSo()
        {
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(WeaponFiring), "get_WeaponForNextShot", Of(typeof(StandStillRule), nameof(StandStillRule.FiresThroughWalls))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "TryFire", Getter(typeof(WeaponFiring), nameof(WeaponFiring.WeaponForNextShot))), "the trigger sends it");
            Assert.IsTrue(IlWiring.Uses(typeof(AimConeView), "LateUpdate", Getter(typeof(WeaponFiring), nameof(WeaponFiring.WeaponForNextShot))), "the aim lines show it");
        }

        [Test]
        public void EveryCopyCountsTheStandFromWhereTheBodyIs()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "Update", Of(typeof(StandStillTimer), nameof(StandStillTimer.Observe))));
            Assert.IsTrue(IlWiring.Uses(typeof(WeaponFiring), "Start", Of(typeof(StandRingView), nameof(StandRingView.TryCreate))), "the ring at his feet");
        }

        [Test]
        public void TheThroughWallsLineAndBeamAskTheRuleBeforeHidingInTheFog()
        {
            MethodInfo lineShown = Of(typeof(StandStillRule), nameof(StandStillRule.LineShown));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(WeaponFiring), "ShowWarnings", lineShown));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(Hitscan), "DrawBeam", lineShown));
        }

        // ---- Held ----------------------------------------------------------------------------------------

        [Test]
        public void HeldBlocksMovementAbilitiesAndFreezesTheWalk()
        {
            MethodInfo isHeld = Of(typeof(AbilityRunner), "IsTrapHeld");
            Assert.IsTrue(IlWiring.Uses(typeof(AbilityRunner), "Update", isHeld), "casting");
            Assert.IsTrue(IlWiring.Uses(typeof(AbilityRunner), nameof(AbilityRunner.BlockFor), isHeld), "the HUD's block");
            Assert.IsTrue(IlWiring.Uses(typeof(AbilityRunner), "InterruptOnStunOrSilence", isHeld), "a running Sprint stops");
            Assert.IsTrue(IlWiring.Uses(typeof(AbilityRunner), "IsTrapHeld", Getter(typeof(PlayerStatusEffects), nameof(PlayerStatusEffects.IsHeld))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerStatusEffects), "Update", Of(typeof(PlayerStatusEffects), "ApplyHeldToMotor")));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerStatusEffects), "ApplyHeldToMotor", Of(typeof(PlayerMotor), nameof(PlayerMotor.AddSpeedMultiplier))));
            Assert.IsTrue(IlWiring.Uses(typeof(Overpower.Abilities.AllyPortalTraveller), "Update", Getter(typeof(PlayerStatusEffects), nameof(PlayerStatusEffects.IsHeld))), "a portal");
        }

        [Test]
        public void TheHeldLabelAndClampShow()
        {
            MethodInfo choose = typeof(StatusLabelRule).GetMethod(nameof(StatusLabelRule.Choose), new[] { typeof(float), typeof(float), typeof(float) });
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerStatusEffects), nameof(PlayerStatusEffects.TryGetStatusLabel), choose));
            MethodInfo look = typeof(StatusLabelRule).GetMethod(nameof(StatusLabelRule.Look));
            Assert.IsTrue(IlWiring.Uses(typeof(StatusLabelOverhead), "Tick", look), "over the head");
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHud), "UpdateStatusLabel", look), "on your own screen");
            var theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/_Project/Design/Settings/UiTheme.asset");
            Assert.NotNull(theme.heldClampIcon, "the clamp over a held movement slot");
        }

        // ---- the trap ------------------------------------------------------------------------------------

        [Test]
        public void TheTrapHoldsTheBodyItSnappedOnAndShowsItToLarrysTeam()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(Trap), "HoldIfThisClientRunsIt", Of(typeof(PlacedEffects), nameof(PlacedEffects.PlacedHold))));
            Assert.IsTrue(IlWiring.Uses(typeof(Trap), "HoldIfThisClientRunsIt", Of(typeof(MineTargeting), nameof(MineTargeting.SelectTargets))), "only bodies this client runs");
            Assert.IsTrue(IlWiring.Uses(typeof(Trap), "CaughtBody", Of(typeof(TrapRule), nameof(TrapRule.NearestWithin))));
            Assert.IsTrue(IlWiring.Uses(typeof(Trap), "ApplyBlast", Of(typeof(TeamSight), nameof(TeamSight.Reveal))));
            Assert.IsTrue(IlWiring.Uses(typeof(TrapView), "LateUpdate", Of(typeof(TrapRule), nameof(TrapRule.VisibilityFor))));
        }

        [Test]
        public void PhotonFindsTheSnapOnATrap()
        {
            // PUN looks RPCs up with GetMethods(Instance | Public | NonPublic) on the component's own type: a private method of the
            // Mine base would be missed and the trap would never snap on other screens.
            MethodInfo rpc = typeof(Trap).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .SingleOrDefault(m => m.Name == "RPC_Detonate");
            Assert.NotNull(rpc);
            Assert.IsTrue(rpc.IsDefined(typeof(Photon.Pun.PunRPC), true));
        }

        [Test]
        public void TrapsCountOnlyTheirOwnAndGoWhenLarryDies()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(MineAbility), "OwnPlaced", Getter(typeof(Mine), nameof(Mine.AbilityId))));
            Assert.IsTrue(IlWiring.Uses(typeof(MineAbility), "PruneOldest", Of(typeof(MineAbility), "OwnPlaced")));
            Assert.IsTrue(IlWiring.Uses(typeof(MineAbility), nameof(MineAbility.Interrupt), Of(typeof(NetworkedDeployable), nameof(NetworkedDeployable.RequestDestroy))));
        }

        // ---- Motion Sight --------------------------------------------------------------------------------

        [Test]
        public void MotionSightOutlinesOnlyMovingEnemiesInRange()
        {
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(MotionSightAbility), "TrackBody", Of(typeof(MotionSightRule), nameof(MotionSightRule.IsMoving))));
            Assert.IsTrue(IlWiring.Uses(typeof(MotionSightAbility), "TrackBody", Of(typeof(MotionSightRule), nameof(MotionSightRule.InRange))));
            Assert.IsTrue(IlWiring.Uses(typeof(MotionSightAbility), "TrackBody", Of(typeof(MotionSightRule), nameof(MotionSightRule.OutlineAlpha))));
            Assert.IsTrue(IlWiring.Uses(typeof(MotionSightAbility), "TrackBody", Of(typeof(TeamSight), nameof(TeamSight.Reveal))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHud), "UpdateSeenMark", Getter(typeof(MotionSightAbility), nameof(MotionSightAbility.LocalSeenAlpha))), "the enemy's own warning");
        }

        [Test]
        public void MotionSightsRangeCircleLiesFlatOnTheFloor()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(MotionSightAbility), "UpdateReachRing", Of(typeof(VisualTint), nameof(VisualTint.LayFlat))));

            var go = new GameObject("Flat Ring Probe");
            try
            {
                var line = go.AddComponent<LineRenderer>();
                go.transform.position = new Vector3(3f, 0.05f, -2f);
                VisualTint.FillFlatCircle(line, 5f, 12);
                VisualTint.LayFlat(line);
                Assert.AreEqual(LineAlignment.TransformZ, line.alignment, "the band faces up, not the camera");
                float spanX = 0f, spanZ = 0f;
                for (int i = 0; i < line.positionCount; i++)
                {
                    Vector3 world = go.transform.TransformPoint(line.GetPosition(i));
                    Assert.AreEqual(0.05f, world.y, 1e-4f, $"point {i} is off the floor");
                    spanX = Mathf.Max(spanX, Mathf.Abs(world.x - 3f));
                    spanZ = Mathf.Max(spanZ, Mathf.Abs(world.z + 2f));
                }
                Assert.AreEqual(5f, spanX, 1e-3f, "the circle spreads across the floor");
                Assert.AreEqual(5f, spanZ, 1e-3f, "the circle spreads across the floor");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // ---- assets --------------------------------------------------------------------------------------

        [Test]
        public void LarryIsPlayableWithHisMarkScopeTrapAndMotionSight()
        {
            var larry = AssetDatabase.LoadAssetAtPath<KitDefinition>(LarryPath);
            Assert.NotNull(larry);
            Assert.IsTrue(larry.Playable);
            CollectionAssert.IsEmpty(larry.Validate());

            Assert.NotNull(larry.Secondary.ModulePrefab.GetComponent<ScopeAbility>());

            Assert.AreEqual(AbilitySlot.Mobility, larry.Shift.Slot);
            Assert.IsFalse(larry.Shift.MovesUser, "the trap is not a movement ability");
            Assert.IsFalse(larry.Shift.SoldInShop);
            Assert.NotNull(larry.Shift.ModulePrefab.GetComponent<MineAbility>());
            Assert.IsTrue(new SerializedObject(larry.Shift.ModulePrefab.GetComponent<MineAbility>()).FindProperty("removeWhenOwnerDies").boolValue);

            Assert.AreEqual(AbilitySlot.Ultimate, larry.Ultimate.Slot);
            Assert.IsFalse(larry.Ultimate.SoldInShop);
            Assert.NotNull(larry.Ultimate.ModulePrefab.GetComponent<MotionSightAbility>());

            foreach (AbilityDefinition own in new[] { larry.Shift, larry.Ultimate })
            {
                Assert.NotNull(own.Icon, own.name);
                Assert.IsNotEmpty(own.Description, own.name);
            }
            foreach (AbilitySlot slot in new[] { AbilitySlot.Primary, AbilitySlot.Attachment, AbilitySlot.Mobility, AbilitySlot.Ultimate })
                Assert.IsNotEmpty(larry.LineFor(slot), slot.ToString());
        }

        [Test]
        public void LarrysMarkIsTodaysMarkWithAThroughWallsFormThatWarnsEveryone()
        {
            var larry = AssetDatabase.LoadAssetAtPath<KitDefinition>(LarryPath);
            var todaysMark = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Design/Weapons/12 Laser - Mark.asset");
            WeaponDefinition kitMark = larry.Weapon;
            WeaponDefinition through = kitMark.ThroughWallsAfterStanding;

            Assert.AreNotSame(todaysMark, kitMark, "today's Mark stays as it is for the old version");
            Assert.IsNull(todaysMark.ThroughWallsAfterStanding);
            Assert.NotNull(through);
            Assert.IsFalse(kitMark.SoldInShop);
            Assert.IsFalse(through.SoldInShop);
            Assert.IsTrue(through.LineShownThroughFog);
            Assert.IsFalse(kitMark.LineShownThroughFog);
            Assert.NotNull(through.ProjectilePrefab.GetComponent<IgnoreWalls>());
            Assert.IsNull(kitMark.ProjectilePrefab.GetComponent<IgnoreWalls>());

            foreach (WeaponDefinition w in new[] { kitMark, through })
            {
                Assert.AreEqual(todaysMark.Damage, w.Damage, w.name + ": damage as today's Mark");
                Assert.AreEqual(todaysMark.FireInterval, w.FireInterval, w.name);
                Assert.AreEqual(todaysMark.MaxRange, w.MaxRange, w.name);
                Assert.AreEqual(todaysMark.WindupSeconds, w.WindupSeconds, w.name);
            }
            // Larry's mark and heat are tuned apart from today's Mark; the through-walls form is the same shot.
            Assert.AreEqual(kitMark.MarkWindowSeconds, through.MarkWindowSeconds);
            Assert.AreEqual(kitMark.MarkedDamageMultiplier, through.MarkedDamageMultiplier);
            Assert.AreEqual(kitMark.OverheatPerShot, through.OverheatPerShot);
            Assert.AreEqual(kitMark.OverheatRefundOnHit, through.OverheatRefundOnHit);

            var catalogue = AssetDatabase.LoadAssetAtPath<WeaponCatalogue>("Assets/_Project/Design/Weapons/WeaponCatalogue.asset");
            Assert.AreSame(kitMark, catalogue.Resolve(kitMark.Id), "the fire RPC finds it by id");
            Assert.AreSame(through, catalogue.Resolve(through.Id));
        }

        [Test]
        public void TheTrapIsANetworkedMineThatPhotonCanFindWithItsOwnLook()
        {
            var larry = AssetDatabase.LoadAssetAtPath<KitDefinition>(LarryPath);
            var module = larry.Shift.ModulePrefab.GetComponent<MineAbility>();
            var prefab = (GameObject)new SerializedObject(module).FindProperty("minePrefab").objectReferenceValue;
            Assert.NotNull(prefab);
            Assert.AreSame(prefab, Resources.Load<GameObject>(prefab.name), "PhotonNetwork.Instantiate finds it by name in a Resources folder");
            Trap trap = prefab.GetComponent<Trap>();
            Assert.NotNull(trap);
            Assert.IsNull(prefab.GetComponent<MineView>(), "the mine's own look would hide it from enemies by the mine's rule");
            Assert.NotNull(prefab.GetComponent<TrapView>());
            Assert.NotNull(new SerializedObject(prefab.GetComponent<TrapView>()).FindProperty("theme").objectReferenceValue);
            Assert.Greater(trap.LifetimeSeconds, 0f, "a trap ends on its own");
            float destroyDelay = new SerializedObject(trap).FindProperty("destroyDelaySeconds").floatValue;
            Assert.Greater(destroyDelay, trap.HoldSeconds, "the jaws stay shut through the hold");

            var look = AssetDatabase.LoadAssetAtPath<ArenaLook>("Assets/_Project/Design/Settings/ArenaLook.asset");
            Assert.IsTrue(look.TryGetLook(larry.Shift.Id, out AbilityLook trapRow));
            Assert.IsTrue(look.TryGetLook(larry.Ultimate.Id, out AbilityLook sightRow));
            Assert.AreNotEqual(LookShape.NoLook, trapRow.Shape);
            Assert.AreNotEqual(LookShape.NoLook, sightRow.Shape);
            Assert.NotNull(look.trapSnapSound);
            Assert.NotNull(look.trapLandSound);
            Assert.NotNull(look.standReadySound);
            Assert.NotNull(look.motionSightCastSound);
            Assert.NotNull(look.motionSeenSound);
        }
    }
}
