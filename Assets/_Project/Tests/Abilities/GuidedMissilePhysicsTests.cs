using NUnit.Framework;
using Overpower.Abilities;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.Weapons;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Overpower.Tests
{
    /// <summary>The missile against real colliders in a scene of its own: what it touches, and what can touch it.</summary>
    public class GuidedMissilePhysicsTests
    {
        private sealed class Body : MonoBehaviour, IDamageable
        {
            public int Actor, Team;
            public bool Alive = true;
            public DamageResult ApplyDamage(in DamageInfo info) => default;
            public bool IsAlive => Alive;
            public int TeamId => Team;
            public int ActorNumber => Actor;
            public bool HasLocalAuthority => true;
        }

        private sealed class Cover : MonoBehaviour, IDamageable, IStructure
        {
            public DamageResult ApplyDamage(in DamageInfo info) => default;
            public bool IsAlive => true;
            public int TeamId => -1;
            public int ActorNumber => -1;
            public bool HasLocalAuthority => true;
        }

        private const int Charlie = 1, Ally = 2, Enemy = 5;
        private const float Wall = 0.15f, Stick = 0.5f;
        private static readonly Vector3 From = new Vector3(90f, 1.3f, 90f); // out where the arena's walls stand, not at the tidy origin
        private Scene scene;

        [SetUp]
        public void SetUp() => scene = EditorSceneManager.NewPreviewScene();

        [TearDown]
        public void TearDown() => EditorSceneManager.ClosePreviewScene(scene);

        private GameObject Put(string layer, Vector3 at)
        {
            var go = new GameObject(layer) { layer = LayerMask.NameToLayer(layer) };
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = at;
            return go;
        }

        private GameObject WallAt(Vector3 at, Vector3 size)
        {
            GameObject go = Put("Building", at);
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        private Body BodyAt(Vector3 at, int actor, int team)
        {
            GameObject go = Put("Default", at);
            CapsuleCollider capsule = go.AddComponent<CapsuleCollider>();
            capsule.radius = 0.7f;
            capsule.height = 2.6f;
            Body body = go.AddComponent<Body>();
            body.Actor = actor;
            body.Team = team;
            return body;
        }

        private bool Fly(Vector3 leg, out MissileContact contact, out Vector3 at, out IDamageable target, bool shielded = false)
        {
            Physics.SyncTransforms();
            return GuidedMissileAbility.Sweep(scene.GetPhysicsScene(), From, From + leg, Wall, Stick, Charlie, 0, _ => shielded, out contact, out at, out target);
        }

        [Test]
        public void ItSticksToAnEnemyWithinItsReachAndPassesAlliesCharlieAndTheDead()
        {
            BodyAt(From + new Vector3(0f, 0f, 2f), Ally, 0);
            BodyAt(From + new Vector3(0f, 0f, 3.5f), Charlie, 0);
            BodyAt(From + new Vector3(0f, 0f, 5f), 6, 1).Alive = false;
            Body enemy = BodyAt(From + new Vector3(1.1f, 0f, 8f), Enemy, 1);
            Assert.IsTrue(Fly(Vector3.forward * 12f, out MissileContact contact, out Vector3 at, out IDamageable target));
            Assert.AreEqual(MissileContact.Sticks, contact);
            Assert.AreSame(enemy, target);
            Assert.AreEqual(0f, at.x - From.x, 1e-3f, "where its middle was as it touched");
            Assert.That(at.z - From.z, Is.InRange(7f, 8f));
            Assert.IsTrue(Fly(Vector3.forward * 12f, out contact, out _, out _, true));
            Assert.AreEqual(MissileContact.Blocked, contact, "a shielded enemy");
        }

        [Test]
        public void AWallOrCoverEndsItAndHidesWhoStandsBehind()
        {
            WallAt(From + new Vector3(0f, 0f, 5f), new Vector3(6f, 4f, 0.2f)).AddComponent<Cover>();
            BodyAt(From + new Vector3(0f, 0f, 5.9f), Enemy, 1);
            Assert.IsTrue(Fly(Vector3.forward * 12f, out MissileContact contact, out Vector3 at, out IDamageable target));
            Assert.AreEqual(MissileContact.Wall, contact);
            Assert.IsNull(target);
            Assert.AreEqual(4.75f, at.z - From.z, 0.02f);
        }

        [Test]
        public void AnEnemyJustBehindAWallItFliesAlongIsNotCaught()
        {
            WallAt(From + new Vector3(0.3f, 0f, 5f), new Vector3(0.1f, 4f, 12f));
            BodyAt(From + new Vector3(1.1f, 0f, 5f), Enemy, 1);
            Assert.IsFalse(Fly(Vector3.forward * 9f, out _, out _, out _));
        }

        [Test]
        public void LaunchedTouchingAWallItMayFlyAlongItButNotIntoIt()
        {
            WallAt(From + new Vector3(0.18f, 0f, 0f), new Vector3(0.1f, 4f, 12f)); // its face 0.13 m away: already inside the missile's thin body
            Assert.IsFalse(Fly(Vector3.forward * 0.14f, out _, out _, out _), "along");
            Assert.IsFalse(Fly(Vector3.left * 0.14f, out _, out _, out _), "away");
            Assert.IsTrue(Fly(Vector3.right * 0.14f, out MissileContact contact, out _, out _));
            Assert.AreEqual(MissileContact.Wall, contact);
        }

        [Test]
        public void AGunsShotFindsItAndAnAbilitysDoesNot()
        {
            GuidedMissileBody missile = GuidedMissileBody.CreateShell(new MissileState(From + Vector3.forward * 5f, 0f), 0.6f, Enemy, 1);
            SceneManager.MoveGameObjectToScene(missile.gameObject, scene);
            Physics.SyncTransforms();
            PhysicsScene physics = scene.GetPhysicsScene();
            int ability = HitMasks.StripNonNegotiableLayers(~0), gun = HitMasks.WithGunTargets(HitMasks.StripNonNegotiableLayers(9), true);
            Assert.IsTrue(physics.Raycast(From, Vector3.forward, out RaycastHit hit, 20f, gun, QueryTriggerInteraction.Ignore));
            Assert.AreSame(missile, hit.collider.GetComponentInParent<IDamageable>());
            Assert.IsFalse(physics.Raycast(From, Vector3.forward, 20f, ability, QueryTriggerInteraction.Ignore));
            Assert.IsFalse(physics.Raycast(From, Vector3.forward, 20f, ArenaLayers.BodiesWallsAndBarriers, QueryTriggerInteraction.Ignore), "nor a dash");
            Assert.IsFalse(Hitscan.StopsBeam(missile), "a piercing beam goes on through it");
            Assert.IsTrue(Hitscan.StopsBeam(WallAt(Vector3.zero, Vector3.one).AddComponent<Cover>()));
        }

        [Test]
        public void ItPushesNobody()
        {
            Body enemy = BodyAt(From, Enemy, 1);
            Rigidbody rb = enemy.gameObject.AddComponent<Rigidbody>();
            rb.useGravity = false;
            GuidedMissileBody missile = GuidedMissileBody.CreateShell(new MissileState(From + Vector3.right * 0.4f, 0f), 0.6f, Charlie, 0);
            SceneManager.MoveGameObjectToScene(missile.gameObject, scene);
            Physics.SyncTransforms();
            for (int i = 0; i < 10; i++)
                scene.GetPhysicsScene().Simulate(0.02f);
            Assert.AreEqual(0f, (rb.position - From).magnitude, 1e-3f);

            // The same overlap with an ordinary collider does push, so the check above can fail.
            missile.GetComponent<SphereCollider>().excludeLayers = 0;
            for (int i = 0; i < 10; i++)
                scene.GetPhysicsScene().Simulate(0.02f);
            Assert.Greater((rb.position - From).magnitude, 0.05f);
        }
    }
}
