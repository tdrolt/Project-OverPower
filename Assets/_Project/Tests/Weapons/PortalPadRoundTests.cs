using System.Reflection;
using NUnit.Framework;
using Overpower.Combat;
using Overpower.Data;
using Overpower.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Overpower.Tests
{
    /// <summary>
    /// Bouncey Bruno's portal pads (card B5) on a real ProjectileMotor in a preview scene: a bullet crossing one pad leaves the other on the
    /// same heading, passes a pair once (no loops), gains one bounce off a wall, and rockets and ability shots fly on as if no pad were there.
    /// </summary>
    public class PortalPadRoundTests
    {
        private const int PairKey = 987654;
        private const float Frame = 1f / 60f;

        private Scene scene;
        private WeaponDefinition weapon;

        [SetUp]
        public void SetUp()
        {
            scene = EditorSceneManager.NewPreviewScene();
            weapon = ScriptableObject.CreateInstance<WeaponDefinition>(); // 55 m/s, 0.1 m, 30 m by default
        }

        [TearDown]
        public void TearDown()
        {
            PortalPadField.Remove(PairKey);
            Object.DestroyImmediate(weapon);
            EditorSceneManager.ClosePreviewScene(scene);
        }

        private void Wall(Vector3 centre, Vector3 size)
        {
            GameObject go = EditorUtility.CreateGameObjectWithHideFlags("Wall", HideFlags.HideAndDontSave);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = centre;
            go.AddComponent<BoxCollider>().size = size;
            Physics.SyncTransforms();
        }

        private class Recorder : MonoBehaviour, IProjectileBehaviour
        {
            public Vector3 FinalPosition;
            public Vector3 FinalDirection;
            public void OnSpawned(ProjectileMotor motor, ProjectileContext shot) { }
            public ProjectileHitResponse OnHit(ProjectileMotor motor, ProjectileContext shot, RaycastHit hit, IDamageable victim) =>
                ProjectileHitResponse.Despawn;
            public void OnExpired(ProjectileMotor motor, ProjectileContext shot)
            {
                FinalPosition = motor.transform.position;
                FinalDirection = motor.Direction;
            }
        }

        private (ProjectileMotor motor, Recorder recorder) Fire(Vector3 from, Vector3 direction, bool weaponShot = true,
                                                               System.Action<GameObject> add = null)
        {
            GameObject go = EditorUtility.CreateGameObjectWithHideFlags("Round", HideFlags.HideAndDontSave);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = from;
            ProjectileMotor motor = go.AddComponent<ProjectileMotor>();
            add?.Invoke(go);
            Recorder recorder = go.AddComponent<Recorder>();
            typeof(ProjectileMotor).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(motor, null);
            ProjectileContext shot = weaponShot
                ? new ProjectileContext(weapon, 1, 0, direction, Vector3.zero, 0f, 10f)
                : new ProjectileContext(-1, 55f, 0.1f, 30f, 10f, 1, 0, direction, Vector3.zero);
            motor.Initialize(shot);
            return (motor, recorder);
        }

        private void Fly(ProjectileMotor motor)
        {
            PhysicsScene physics = scene.GetPhysicsScene();
            for (int i = 0; i < 600 && motor != null && motor.IsAlive; i++)
                motor.Step(Frame, physics);
        }

        [Test]
        public void ABulletThroughOnePadLeavesTheOtherOnTheSameHeading()
        {
            PortalPadField.Add(new PortalPadField.Pair(PairKey, new Vector3(5f, 0f, 0f), new Vector3(0f, 0f, 40f), 1f));
            var (motor, recorder) = Fire(new Vector3(0f, 1f, 0.3f), Vector3.right);
            Fly(motor);

            // 5 m to the pad, then the 25 m left from the exit pad's same spot: x = 25, z = 40.3.
            Assert.AreEqual(25f, recorder.FinalPosition.x, 0.05f);
            Assert.AreEqual(40.3f, recorder.FinalPosition.z, 0.01f);
            Assert.AreEqual(1f, recorder.FinalPosition.y, 0.01f);
            Assert.AreEqual(1f, recorder.FinalDirection.x, 1e-4f);
        }

        [Test]
        public void ABulletPassesAPairOnceNeverLoopingRoundIt()
        {
            // Out of B heading back over A: a loop would send it round forever, a single pass carries on to the end of its range.
            PortalPadField.Add(new PortalPadField.Pair(PairKey, new Vector3(5f, 0f, 0f), new Vector3(-5f, 0f, 0f), 1f));
            var (motor, recorder) = Fire(new Vector3(0f, 1f, 0f), Vector3.right);
            Fly(motor);

            Assert.AreEqual(20f, recorder.FinalPosition.x, 0.05f, "5 m, out at -5, then 25 m more");
        }

        [Test]
        public void ABulletThatDoesNotBounceGetsOneBounceFromThePair()
        {
            PortalPadField.Add(new PortalPadField.Pair(PairKey, new Vector3(5f, 0f, 0f), new Vector3(5f, 0f, 20f), 1f, ownerActor: 1));
            Wall(new Vector3(12.5f, 1f, 20f), new Vector3(1f, 4f, 4f)); // face at x = 12
            Wall(new Vector3(1.5f, 1f, 20f), new Vector3(1f, 4f, 4f)); // behind the exit pad, face at x = 2: met on the way back
            var (motor, recorder) = Fire(new Vector3(0f, 1f, 0f), Vector3.right);
            Fly(motor);

            Assert.AreEqual(2f, recorder.FinalPosition.x, 0.15f, "bounced off the first wall, back over the pad it passed, stopped on the second");
            Assert.Less(recorder.FinalDirection.x, 0f);
        }

        [Test]
        public void AnotherPlayersBulletGetsNoBounceFromThePair()
        {
            PortalPadField.Add(new PortalPadField.Pair(PairKey, new Vector3(5f, 0f, 0f), new Vector3(5f, 0f, 20f), 1f, ownerActor: 2));
            Wall(new Vector3(12.5f, 1f, 20f), new Vector3(1f, 4f, 4f)); // face at x = 12
            var (motor, recorder) = Fire(new Vector3(0f, 1f, 0f), Vector3.right);
            Fly(motor);

            Assert.AreEqual(20f, recorder.FinalPosition.z, 0.5f, "it came out of the other pad");
            Assert.AreEqual(11.9f, recorder.FinalPosition.x, 0.15f, "and stopped on the wall: no bounce for a round that is not the pads' owner's");
        }

        [Test]
        public void AnAbilityShotFliesOnPastThePads()
        {
            PortalPadField.Add(new PortalPadField.Pair(PairKey, new Vector3(5f, 0f, 0f), new Vector3(0f, 0f, 40f), 1f));
            var (motor, recorder) = Fire(new Vector3(0f, 1f, 0f), Vector3.right, weaponShot: false);
            Fly(motor);

            Assert.AreEqual(30f, recorder.FinalPosition.x, 0.05f);
            Assert.AreEqual(0f, recorder.FinalPosition.z, 0.01f);
        }

        [Test]
        public void ARocketFliesOnPastThePads()
        {
            PortalPadField.Add(new PortalPadField.Pair(PairKey, new Vector3(5f, 0f, 0f), new Vector3(0f, 0f, 40f), 1f));
            Wall(new Vector3(10.5f, 1f, 0f), new Vector3(1f, 4f, 4f));
            var (motor, _) = Fire(new Vector3(0f, 1f, 0f), Vector3.right, add: go => go.AddComponent<ExplodeOnImpact>());
            Vector3? blast = null;
            motor.GetComponent<ExplodeOnImpact>().Detonated += (at, radius) => blast = at;
            Fly(motor);

            Assert.IsTrue(blast.HasValue);
            Assert.AreEqual(10f, blast.Value.x, 0.15f, "on the wall behind the pad, not out of the other pad");
        }
    }
}
