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
    /// <summary>Lazer Larry (card B3): the game asks the stand-still, trap, Motion Sight and Lazer Lance rules where it matters, Held is wired
    /// like Grounded, and the kit's assets hold together (structure only, never the tuning numbers). Motion Sight left his kit but stays.</summary>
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
            MethodInfo withSilence = typeof(StatusLabelRule).GetMethod(nameof(StatusLabelRule.Choose), new[] { typeof(float), typeof(float), typeof(float), typeof(float) });
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerStatusEffects), nameof(PlayerStatusEffects.TryGetStatusLabel), withSilence));
            Assert.IsTrue(IlWiring.Uses(typeof(StatusLabelRule), nameof(StatusLabelRule.Choose), choose), "held still decided by the three-way rule");
            Assert.AreEqual(StatusLabel.Held, StatusLabelRule.Choose(0f, 1f, 1f, 1f), "held beats silenced and slowed");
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
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(MotionSightTracker), "TrackBody", Of(typeof(MotionSightRule), nameof(MotionSightRule.IsMoving))));
            Assert.IsTrue(IlWiring.Uses(typeof(MotionSightTracker), "TrackBody", Of(typeof(MotionSightRule), nameof(MotionSightRule.InRange))));
            Assert.IsTrue(IlWiring.Uses(typeof(MotionSightTracker), "TrackBody", Of(typeof(MotionSightRule), nameof(MotionSightRule.OutlineAlpha))));
            Assert.IsTrue(IlWiring.Uses(typeof(MotionSightTracker), "TrackBody", Of(typeof(TeamSight), nameof(TeamSight.Reveal))));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerHud), "UpdateSeenMark", Getter(typeof(MotionSightTracker), nameof(MotionSightTracker.LocalSeenAlpha))), "the enemy's own warning");
            Assert.IsTrue(IlWiring.Uses(typeof(MotionSightAbility), "Update", Of(typeof(MotionSightTracker), nameof(MotionSightTracker.Tick))), "Motion Sight runs the watch");
        }

        [Test]
        public void MotionSightsRangeCircleLiesFlatOnTheFloor()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(MotionSightTracker), "UpdateReachRing", Of(typeof(VisualTint), nameof(VisualTint.LayFlat))));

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

        // ---- Lazer Lance -----------------------------------------------------------------------------------

        [Test]
        public void TheLanceIsCastByItsRuleWithTheMeterSpentAtThePress()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(LazerLanceAbility), "get_IsReady", Of(typeof(LazerLanceRule), nameof(LazerLanceRule.IsReady))));
            Assert.IsTrue(IlWiring.Uses(typeof(LazerLanceAbility), nameof(LazerLanceAbility.TryBuildCast), Of(typeof(UltimateCharge), nameof(UltimateCharge.Spend))),
                "the meter goes at the press, so a cancelled cast keeps it spent");
            Assert.IsTrue(IlWiring.Uses(typeof(LazerLanceAbility), nameof(LazerLanceAbility.OwnerTick), Of(typeof(LazerLanceRule), nameof(LazerLanceRule.Step))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(LazerLanceAbility), nameof(LazerLanceAbility.Interrupt), Of(typeof(LazerLanceRule), nameof(LazerLanceRule.InterruptCancels))));
            Assert.IsTrue(IlWiring.Uses(typeof(LazerLanceAbility), "get_LocksCaster", Of(typeof(LazerLanceRule), nameof(LazerLanceRule.LocksCaster))), "no gun, no other ability");
        }

        [Test]
        public void HeStandsAndCannotTurnWhileCasting()
        {
            MethodInfo facing = typeof(PlayerAim).GetProperty(nameof(PlayerAim.FacingLocked)).SetMethod;
            Assert.IsTrue(IlWiring.CallsEndingWithBool(typeof(LazerLanceAbility), nameof(LazerLanceAbility.TryBuildCast), facing, true));
            Assert.IsTrue(IlWiring.CallsEndingWithBool(typeof(LazerLanceAbility), "ReleaseCaster", facing, false));
            Assert.IsTrue(IlWiring.Uses(typeof(LazerLanceAbility), nameof(LazerLanceAbility.TryBuildCast), Of(typeof(PlayerMotor), nameof(PlayerMotor.AddSpeedMultiplier))));
            Assert.IsTrue(IlWiring.Uses(typeof(LazerLanceAbility), "ReleaseCaster", Of(typeof(PlayerMotor), nameof(PlayerMotor.RemoveSpeedMultiplier))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(PlayerAim), "Update", Getter(typeof(PlayerAim), nameof(PlayerAim.FacingLocked))), "the body does not turn");
        }

        [Test]
        public void EveryClientFiresTheSameBoxAndOffersTheDamageToEachEnemyInIt()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(LazerLanceAbility), "Fire", Of(typeof(LazerLanceAbility), "FindTargets")));
            Assert.IsTrue(IlWiring.Uses(typeof(LazerLanceAbility), "Fire", Of(typeof(IDamageable), nameof(IDamageable.ApplyDamage))), "victim-side, like every hit");
            Assert.IsTrue(IlWiring.Uses(typeof(LazerLanceAbility), "FindTargets", Of(typeof(LazerLanceRule), nameof(LazerLanceRule.HitBox))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(LazerLanceAbility), "FindTargets", Of(typeof(LazerLanceRule), nameof(LazerLanceRule.IsTarget))));
            Assert.IsTrue(IlWiring.Uses(typeof(LazerLanceAbility), "Fire", Of(typeof(HitMasks), nameof(HitMasks.StripNonNegotiableLayers))));
            Assert.IsTrue(IlWiring.Uses(typeof(LazerLanceAbility), "ShowWarning", Of(typeof(LanceWarningView), nameof(LanceWarningView.Begin))), "everyone sees the path");
            Assert.IsTrue(IlWiring.Uses(typeof(LazerLanceAbility), "ShowWarning", Of(typeof(RaybeamChargeView), nameof(RaybeamChargeView.Begin))), "the charge at his gun");
            Assert.IsTrue(IlWiring.Uses(typeof(LazerLanceAbility), "DrawBeam", Of(typeof(LazerLanceRule), nameof(LazerLanceRule.BeamWidth))));
            Assert.IsTrue(IlWiring.Uses(typeof(LazerLanceAbility), "DrawBeam", Of(typeof(RaybeamBeamView), nameof(RaybeamBeamView.Draw))));
            Assert.IsTrue(IlWiring.Uses(typeof(LanceWarningView), "LateUpdate", Of(typeof(LazerLanceRule), nameof(LazerLanceRule.FillFraction))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(LanceWarningView), "LateUpdate", Of(typeof(LazerLanceRule), nameof(LazerLanceRule.WarningShown))));
        }

        private class FakeBody : MonoBehaviour, IDamageable
        {
            public int Team, Actor;
            public bool Alive = true;
            public DamageResult ApplyDamage(in DamageInfo info) => default;
            public bool IsAlive => Alive;
            public int TeamId => Team;
            public int ActorNumber => Actor;
            public bool HasLocalAuthority => true;
        }

        [Test]
        public void TheBeamHitsEveryEnemyOnTheLineThroughAWallAndNobodyBesideIt()
        {
            UnityEngine.SceneManagement.Scene scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            try
            {
                FakeBody Body(string name, Vector3 at, int team, int actor)
                {
                    GameObject go = EditorUtility.CreateGameObjectWithHideFlags(name, HideFlags.HideAndDontSave);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
                    go.transform.position = at;
                    var capsule = go.AddComponent<CapsuleCollider>();
                    capsule.height = 2f;
                    capsule.radius = 0.5f;
                    capsule.center = Vector3.up;
                    var body = go.AddComponent<FakeBody>();
                    body.Team = team;
                    body.Actor = actor;
                    return body;
                }

                GameObject wall = EditorUtility.CreateGameObjectWithHideFlags("Wall", HideFlags.HideAndDontSave);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(wall, scene);
                wall.transform.position = new Vector3(0f, 2f, 10f);
                wall.AddComponent<BoxCollider>().size = new Vector3(8f, 4f, 1f);

                FakeBody near = Body("Near", new Vector3(0.4f, 0f, 5f), 2, 7);
                FakeBody behindWall = Body("Behind the wall", new Vector3(-0.8f, 0f, 20f), 3, 8);
                Body("Beside", new Vector3(2.0f, 0f, 12f), 2, 9);                   // 1.5 m clear of the 2 m strip
                Body("Past the end", new Vector3(0f, 0f, 42f), 2, 10);
                Body("Behind him", new Vector3(0f, 0f, -3f), 2, 11);
                Body("Teammate", new Vector3(0f, 0f, 15f), 1, 12);
                FakeBody dead = Body("Corpse", new Vector3(0f, 0f, 25f), 2, 13);
                dead.Alive = false;
                Physics.SyncTransforms();

                var found = new System.Collections.Generic.List<IDamageable>();
                LazerLanceAbility.FindTargets(scene.GetPhysicsScene(), new Vector3(0f, 1.2f, 0.5f), Vector3.forward, 40f, 2f, ~0, 5, 1,
                                              new Collider[64], new System.Collections.Generic.HashSet<IDamageable>(), found);
                CollectionAssert.AreEquivalent(new IDamageable[] { near, behindWall }, found);
            }
            finally
            {
                UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        // ---- assets --------------------------------------------------------------------------------------

        [Test]
        public void LarryIsPlayableWithHisMarkScopeTrapAndLazerLance()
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
            Assert.NotNull(larry.Ultimate.ModulePrefab.GetComponent<LazerLanceAbility>());
            var abilities = AssetDatabase.LoadAssetAtPath<AbilityCatalogue>("Assets/_Project/Design/Abilities/AbilityCatalogue.asset");
            Assert.AreSame(larry.Ultimate, abilities.Resolve(larry.Ultimate.Id), "the cast RPC finds it by id");
            var motionSight = AssetDatabase.LoadAssetAtPath<AbilityDefinition>("Assets/_Project/Design/Abilities/33 Motion Sight U.asset");
            Assert.NotNull(motionSight.ModulePrefab.GetComponent<MotionSightAbility>(), "Motion Sight stays in the project");
            Assert.AreSame(motionSight, abilities.Resolve(motionSight.Id));

            var lance = larry.Ultimate.ModulePrefab.GetComponent<LazerLanceAbility>();
            var beam = (GameObject)new SerializedObject(lance).FindProperty("beamVfx").objectReferenceValue;
            Assert.NotNull(beam);
            Assert.AreEqual(larry.Ultimate.Id, new SerializedObject(beam.GetComponent<RaybeamBeamView>()).FindProperty("abilityId").intValue, "coloured by its own row");
            Assert.NotNull(new SerializedObject(lance).FindProperty("hitVfx").objectReferenceValue);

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
                Assert.Greater(w.Damage, 0f, w.name + ": damage from the 6 s kill table (Tudor 16 Dec)");
                Assert.AreEqual(todaysMark.MaxRange, w.MaxRange, w.name);
            }
            // Larry's trigger, mark and heat are tuned apart from today's Mark; the through-walls form is the same shot.
            Assert.AreEqual(kitMark.FireInterval, through.FireInterval);
            Assert.AreEqual(kitMark.WindupSeconds, through.WindupSeconds);
            Assert.AreEqual(kitMark.Damage, through.Damage);
            Assert.AreEqual(kitMark.MarkedBonusShareOfMax, through.MarkedBonusShareOfMax);
            Assert.AreEqual(kitMark.MarkCashRenews, through.MarkCashRenews);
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
            Assert.AreEqual(LookShape.Lance, sightRow.Shape);
            Assert.AreEqual(LookFamily.Danger, sightRow.Family, "it hurts: red, like the Raybeam");
            Assert.NotNull(look.lanceChargeSound);
            Assert.NotNull(look.lanceFireSound);
        }
    }
}
