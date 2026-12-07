using System.Reflection;
using NUnit.Framework;
using Overpower.Abilities;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.Data;
using Overpower.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Overpower.Tests
{
    /// <summary>Heal Herbert (card B2): the game asks the Dome's rules where it matters, every projectile flies through the one slow
    /// rule, and the kit's assets hold together (structure only, never the tuning numbers).</summary>
    public class HerbertKitWiringTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const string ProjectilesFolder = "Assets/_Project/Design/Weapons/Projectiles";

        private static MethodInfo Of(System.Type type, string name) => type.GetMethod(name, Any);
        private static MethodInfo Getter(System.Type type, string name) => type.GetProperty(name, Any).GetMethod;

        // ---- every projectile obeys the slow ------------------------------------------------------------

        private Scene scene;
        private int zone;

        [SetUp]
        public void SetUp() => scene = EditorSceneManager.NewPreviewScene();

        [TearDown]
        public void TearDown()
        {
            ProjectileSlowZones.Remove(zone);
            zone = 0;
            EditorSceneManager.ClosePreviewScene(scene);
        }

        [Test]
        public void EveryProjectileStepAsksTheSlowZones() =>
            Assert.IsTrue(IlWiring.Uses(typeof(ProjectileMotor), nameof(ProjectileMotor.Step), Of(typeof(ProjectileSlowZones), nameof(ProjectileSlowZones.Travel))));

        [Test]
        public void ARealProjectileCrawlsInsideADomeAndRunsAtFullSpeedOutsideIt()
        {
            var go = EditorUtility.CreateGameObjectWithHideFlags("Bullet", HideFlags.HideAndDontSave);
            SceneManager.MoveGameObjectToScene(go, scene);
            Vector3 start = new Vector3(100f, 1f, 100f);
            go.transform.position = start;
            ProjectileMotor motor = go.AddComponent<ProjectileMotor>();
            typeof(ProjectileMotor).GetMethod("Awake", Any).Invoke(motor, null);
            motor.Initialize(new ProjectileContext(-1, 50f, 0.1f, 30f, 0f, 1, 0, Vector3.right, Vector3.zero));

            zone = ProjectileSlowZones.Add(new SlowZone(new Vector3(100f, 0f, 100f), 2f, 0.1f));
            motor.Step(0.02f, scene.GetPhysicsScene());
            Assert.AreEqual(0.1f, go.transform.position.x - start.x, 1e-4f, "a tenth of 1 m");
            Assert.IsTrue(motor.WasSlowed);

            ProjectileSlowZones.Remove(zone);
            zone = 0;
            motor.Step(0.02f, scene.GetPhysicsScene());
            Assert.AreEqual(1.1f, go.transform.position.x - start.x, 1e-4f, "full speed once the dome is gone");
        }

        [Test]
        public void ASlowedRocketEndsWhereItIsOnItsFlightTime() =>
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(ExplodeOnImpact), "Update", Of(typeof(ProjectileSlowRule), nameof(ProjectileSlowRule.FlightTimeOver))));

        [Test]
        public void OnlyTheHookStopsAtTheDomeWall()
        {
            int checkedPrefabs = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { ProjectilesFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var motor = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<ProjectileMotor>();
                if (motor == null)
                    continue;
                checkedPrefabs++;
                bool stops = new SerializedObject(motor).FindProperty("stopsAtDomeWall").boolValue;
                Assert.AreEqual(path.EndsWith("/Hook Bullet.prefab"), stops, path);
            }
            Assert.Greater(checkedPrefabs, 5);
            Assert.IsTrue(IlWiring.Uses(typeof(ProjectileMotor), "BuildMask", Getter(typeof(ArenaLayers), nameof(ArenaLayers.Dome))));
        }

        // ---- the wall and the shove ---------------------------------------------------------------------

        [Test]
        public void DashAndZipStopAtTheWallAndOtherScreensNeverSnagOnIt()
        {
            MethodInfo dome = Getter(typeof(ArenaLayers), nameof(ArenaLayers.Dome));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerDisplacement), "Awake", dome), "the voluntary move's mask");
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerDisplacement), "Start", dome), "a remote copy ignores the wall");
        }

        [Test]
        public void TheLandingShovesByTheRuleThroughTodaysKnockback()
        {
            MethodInfo displace = typeof(PlayerDisplacement).GetMethod(nameof(PlayerDisplacement.Displace),
                new[] { typeof(Vector3), typeof(float), typeof(float), typeof(System.Action<DisplaceEnd>), typeof(int) });
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(DomeShell), "ShoveBodiesThisClientRuns", Of(typeof(DomeRule), nameof(DomeRule.PushPlan))));
            Assert.IsTrue(IlWiring.Uses(typeof(DomeShell), "ShoveBodiesThisClientRuns", displace));
            Assert.IsTrue(IlWiring.Uses(typeof(DomeShell), "OnPlaced", Of(typeof(ProjectileSlowZones), nameof(ProjectileSlowZones.Add))));
        }

        // ---- assets -------------------------------------------------------------------------------------

        [Test]
        public void HerbertIsPlayableWithSmgDomeSprintAndHealZone()
        {
            var herbert = AssetDatabase.LoadAssetAtPath<KitDefinition>("Assets/_Project/Design/Kits/02 Heal Herbert.asset");
            Assert.NotNull(herbert);
            Assert.IsTrue(herbert.Playable);
            StringAssert.Contains("SMG", herbert.Weapon.DisplayName);

            Assert.AreEqual(AbilitySlot.Attachment, herbert.Secondary.Slot);
            Assert.NotNull(herbert.Secondary.ModulePrefab.GetComponent<DomeAbility>());
            Assert.IsFalse(herbert.Secondary.SoldInShop, "the Dome comes with the kit only");
            Assert.IsFalse(herbert.Secondary.MovesUser);
            Assert.NotNull(herbert.Secondary.Icon);
            Assert.IsNotEmpty(herbert.Secondary.Description);
            Assert.IsNotEmpty(herbert.SecondaryLine);

            Assert.NotNull(herbert.Shift.ModulePrefab.GetComponent<SprintAbility>());
            Assert.NotNull(herbert.Ultimate.ModulePrefab.GetComponent<AoeZoneAbility>());
        }

        [Test]
        public void TheDomeIsANetworkedDeployableThatPhotonCanFindAndThatEnds()
        {
            var herbert = AssetDatabase.LoadAssetAtPath<KitDefinition>("Assets/_Project/Design/Kits/02 Heal Herbert.asset");
            var module = herbert.Secondary.ModulePrefab.GetComponent<DomeAbility>();
            var prefab = (GameObject)new SerializedObject(module).FindProperty("domePrefab").objectReferenceValue;
            Assert.NotNull(prefab);
            Assert.AreSame(prefab, Resources.Load<GameObject>(prefab.name), "PhotonNetwork.Instantiate finds it by name in a Resources folder");
            DomeShell dome = prefab.GetComponent<DomeShell>();
            Assert.NotNull(dome);
            Assert.NotNull(prefab.GetComponent<Photon.Pun.PhotonView>());
            Assert.Greater(dome.LifetimeSeconds, 0f, "a dome must end on its own");
            Assert.NotNull(prefab.GetComponent<DomeView>());
            Assert.NotNull(new SerializedObject(prefab.GetComponent<DomeView>()).FindProperty("landingShell").objectReferenceValue);
            Assert.NotNull(new SerializedObject(prefab.GetComponent<DomeView>()).FindProperty("theme").objectReferenceValue);
        }

        [Test]
        public void TheDomeHasItsOwnLookAndSounds()
        {
            var look = AssetDatabase.LoadAssetAtPath<ArenaLook>("Assets/_Project/Design/Settings/ArenaLook.asset");
            Assert.IsTrue(look.TryGetLook(31, out AbilityLook row));
            Assert.AreEqual(LookShape.DomeBubble, row.Shape);
            Assert.NotNull(look.domeLandSound);
            Assert.NotNull(look.domePopSound);
        }
    }
}
