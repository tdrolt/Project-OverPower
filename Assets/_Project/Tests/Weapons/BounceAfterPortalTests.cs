using System.Collections.Generic;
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
    /// <summary>A round that has been through its shooter's own portal pair gets a fresh share of the gun's full range from every later bounce, and one
    /// extra bounce in all. A real ProjectileMotor + BounceOffWalls against small box walls in a preview scene, with a pair in PortalPadField.</summary>
    public class BounceAfterPortalTests
    {
        private const int Shooter = 7;
        private const int SomeoneElse = 12;
        private const int PairKey = 99001;
        private const float Speed = 60f;
        private const float MaxRange = 28f;
        private const float Share = 0.75f;
        private const float Tolerance = 0.08f;
        private static readonly Vector3 PadA = new Vector3(90f, 0f, 90f);
        private static readonly Vector3 PadB = new Vector3(190f, 0f, 90f);

        private Scene scene;
        private WeaponDefinition weapon;

        [SetUp]
        public void SetUp()
        {
            scene = EditorSceneManager.NewPreviewScene();
            weapon = ScriptableObject.CreateInstance<WeaponDefinition>();
            var so = new SerializedObject(weapon);
            so.FindProperty("maxRange").floatValue = MaxRange;
            so.FindProperty("projectileSpeed").floatValue = Speed;
            so.FindProperty("projectileRadius").floatValue = 0.1f;
            so.FindProperty("damage").floatValue = 1f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            PortalPadField.Remove(PairKey);
            PortalPadField.Remove(PairKey + 1);
            Object.DestroyImmediate(weapon);
            EditorSceneManager.ClosePreviewScene(scene);
        }

        private void Wall(float x, float z)
        {
            GameObject go = EditorUtility.CreateGameObjectWithHideFlags("Wall", HideFlags.HideAndDontSave);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = new Vector3(x, 2f, z);
            go.AddComponent<BoxCollider>().size = new Vector3(10f, 6f, 1f);
            Physics.SyncTransforms();
        }

        private static void Pair(int owner, int key = PairKey) =>
            PortalPadField.Add(new PortalPadField.Pair(key, PadA, PadB, 1f, owner));

        private class HitRecorder : MonoBehaviour, IProjectileBehaviour
        {
            public readonly List<Vector3> Hits = new List<Vector3>();
            public Vector3 Final;
            public void OnSpawned(ProjectileMotor motor, ProjectileContext shot) => Hits.Clear();
            public ProjectileHitResponse OnHit(ProjectileMotor motor, ProjectileContext shot, RaycastHit hit, IDamageable victim)
            {
                Hits.Add(motor.transform.position);
                return ProjectileHitResponse.Despawn;
            }
            public void OnExpired(ProjectileMotor motor, ProjectileContext shot) => Final = motor.transform.position;
        }

        private HitRecorder Fly(Vector3 from, Vector3 direction, float dt)
        {
            GameObject go = EditorUtility.CreateGameObjectWithHideFlags("Bullet", HideFlags.HideAndDontSave);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = from;
            ProjectileMotor motor = go.AddComponent<ProjectileMotor>();
            HitRecorder recorder = go.AddComponent<HitRecorder>();
            BounceOffWalls bounce = go.AddComponent<BounceOffWalls>();
            var so = new SerializedObject(bounce);
            so.FindProperty("maxBounces").intValue = 1;
            so.FindProperty("rangeAfterOwnPortal").floatValue = Share;
            SerializedProperty kept = so.FindProperty("rangeKeptAfterBounce");
            kept.arraySize = 1;
            kept.GetArrayElementAtIndex(0).floatValue = Share;
            so.ApplyModifiedPropertiesWithoutUndo();
            typeof(ProjectileMotor).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(motor, null);
            motor.Initialize(new ProjectileContext(weapon, Shooter, 0, direction, Vector3.zero, 0f, 1f, 1f, 1f));

            PhysicsScene physics = scene.GetPhysicsScene();
            for (int i = 0; i < 20000 && motor.IsAlive; i++)
                motor.Step(dt, physics);
            Assert.IsFalse(motor.IsAlive, "the shot never ended");
            return recorder;
        }

        [TestCase(60f)]
        [TestCase(470f)]
        public void OwnPairThenABounceFliesAFreshShareOfTheFullRange(float fps)
        {
            Pair(Shooter);
            Wall(190f, 105f);
            HitRecorder r = Fly(new Vector3(90f, 2f, 85f), Vector3.forward, 1f / fps);

            Assert.AreEqual(1, r.Hits.Count);
            Assert.AreEqual(Share * MaxRange, Vector3.Distance(r.Hits[0], r.Final), Tolerance);
        }

        [TestCase(60f)]
        [TestCase(470f)]
        public void ABounceBeforeThePairKeepsItsShareOfTheRestAndTheOneAfterIsFresh(float fps)
        {
            Pair(Shooter);
            Wall(90f, 100f);  // in front of him; the round comes back over the pad
            Wall(190f, 84f);  // behind the exit pad
            Vector3 from = new Vector3(90f, 2f, 96f);
            HitRecorder r = Fly(from, Vector3.forward, 1f / fps);
            Assert.AreEqual(2, r.Hits.Count);
            Assert.AreEqual(Share * MaxRange, Vector3.Distance(r.Hits[1], r.Final), Tolerance, "the bounce after the pair");

            // The same first bounce with nothing behind the exit: the old share of what was left, portal or not.
            PortalPadField.Remove(PairKey);
            HitRecorder first = Fly(from, Vector3.forward, 1f / fps);
            Assert.AreEqual(Share * (MaxRange - Vector3.Distance(from, first.Hits[0])), Vector3.Distance(first.Hits[0], first.Final), Tolerance);
        }

        [TestCase(60f)]
        [TestCase(470f)]
        public void SomeoneElsesPairChangesNothingAboutTheBounce(float fps)
        {
            Pair(SomeoneElse);
            Wall(190f, 105f);
            Vector3 from = new Vector3(90f, 2f, 85f);
            HitRecorder r = Fly(from, Vector3.forward, 1f / fps);

            Assert.AreEqual(1, r.Hits.Count);
            float flown = (PadA.z - from.z) + (r.Hits[0].z - PadB.z);
            Assert.AreEqual(Share * (MaxRange - flown), Vector3.Distance(r.Hits[0], r.Final), Tolerance);
        }

        [Test]
        public void HisOwnPairGivesOneExtraBounceInAllNeverMore()
        {
            Pair(Shooter);
            Wall(190f, 95f);
            Wall(190f, 85f);
            HitRecorder one = Fly(new Vector3(90f, 2f, 85f), Vector3.forward, 1f / 60f);
            Assert.AreEqual(3, one.Hits.Count, "two bounces, and the third wall ends it");

            // Pads placed anew in its way: a second own pair right past the first one's exit.
            PortalPadField.Add(new PortalPadField.Pair(PairKey + 1, PadB + Vector3.forward * 2f, PadB + Vector3.forward * 2.5f, 1f, Shooter));
            HitRecorder two = Fly(new Vector3(90f, 2f, 85f), Vector3.forward, 1f / 60f);
            Assert.AreEqual(3, two.Hits.Count);
        }

        [Test]
        public void BothOfBrunosRoundsCarryTheFreshShare()
        {
            foreach (string name in new[] { "Bruno Bullet", "Bruno Bullet - Full Auto" })
            {
                var bounce = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Design/Weapons/Projectiles/{name}.prefab").GetComponent<BounceOffWalls>();
                Assert.Greater(bounce.RangeAfterOwnPortal, 0f, name);
            }
            MethodInfo onHitRule = typeof(BounceRules).GetMethod(nameof(BounceRules.FreshRange));
            Assert.IsTrue(IlWiring.Uses(typeof(BounceOffWalls), nameof(BounceOffWalls.OnHit), onHitRule));
        }
    }
}
