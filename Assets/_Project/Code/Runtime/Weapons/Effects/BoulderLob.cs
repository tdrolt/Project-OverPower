using Overpower.Combat;
using Overpower.Vision;
using UnityEngine;

namespace Overpower.Weapons
{
    /// <summary>
    /// Tobias's Earth shot (card B8): a boulder thrown in an arc over walls and bodies to the cursor (Max Range at most), where it lands
    /// with its blast (ExplodeOnImpact, through DetonateAtCursor's arrival), then hops Bounce Metres on in the same direction and lands
    /// again for Bounce Share of the blast. The prefab's motor hits nothing (an empty Hit Mask): the arc is only the look, the flight is
    /// the motor's flat one, so a Dome slows it like any shot. Every client throws its own copy and its own bounce from the fire message.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ExplodeOnImpact), typeof(DetonateAtCursor))]
    public sealed class BoulderLob : MonoBehaviour, IProjectileBehaviour
    {
        [SerializeField, Min(0f), Tooltip("How high the boulder arcs over the halfway point of its throw, in metres: high enough to clear a wall.")]
        private float arcPeak = 3.5f;

        [SerializeField, Min(0f), Tooltip("How far the boulder hops on after it lands, in metres. 0 = no bounce.")]
        private float bounceMetres = 3f;

        [SerializeField, Range(0f, 1f), Tooltip("How much of the landing's blast the bounce deals: 0.5 is half.")]
        private float bounceShare = 0.5f;

        [SerializeField, Min(0f), Tooltip("How high the hop arcs, in metres.")]
        private float bounceArcPeak = 1f;

        [SerializeField, Tooltip("Heard where the boulder lands, and again where it bounces down.")]
        private AudioClip landSound;

        private ProjectileMotor motor;
        private ProjectileContext context;
        private float distance;
        private float baseY;
        private bool isBounce;

        public void OnSpawned(ProjectileMotor projectileMotor, ProjectileContext shot)
        {
            motor = projectileMotor;
            context = shot;
            baseY = transform.position.y;
            distance = DetonateAtCursor.ClampedDistanceToTarget(transform.position, shot.TargetPoint, shot.MaxRange);
            if (isBounce)
                shot.SetDamageMultiplier(bounceShare);
        }

        private void LateUpdate()
        {
            if (motor == null || !motor.IsAlive)
                return;
            Vector3 at = transform.position;
            at.y = baseY + BoulderRule.ArcHeight(motor.Range.Travelled, distance, isBounce ? bounceArcPeak : arcPeak);
            transform.position = at;
        }

        public ProjectileHitResponse OnHit(ProjectileMotor projectileMotor, ProjectileContext shot, RaycastHit hit, IDamageable victim) =>
            ProjectileHitResponse.Despawn;

        public void OnExpired(ProjectileMotor projectileMotor, ProjectileContext shot)
        {
            Vector3 landed = new Vector3(transform.position.x, baseY, transform.position.z);
            if (landSound != null && AudioManager.Instance != null)
                AudioManager.Instance.Play3D(landSound, landed);
            if (!isBounce && bounceMetres > 0f && context != null && context.Weapon != null)
                Bounce(landed);
        }

        /// <summary>The hop: a fresh copy of this weapon's projectile from where it landed, aimed Bounce Metres on.</summary>
        private void Bounce(Vector3 landed)
        {
            Vector3 heading = new Vector3(context.Direction.x, 0f, context.Direction.z);
            if (heading.sqrMagnitude < 0.0001f || context.Weapon.ProjectilePrefab == null)
                return;
            heading.Normalize();
            GameObject hop = Instantiate(context.Weapon.ProjectilePrefab, landed, Quaternion.LookRotation(heading));
            BoulderLob lob = hop.GetComponent<BoulderLob>();
            ProjectileMotor hopMotor = hop.GetComponent<ProjectileMotor>();
            if (lob == null || hopMotor == null)
            {
                Destroy(hop);
                return;
            }
            lob.isBounce = true;
            hopMotor.Initialize(new ProjectileContext(context.Weapon, context.ShooterActorNumber, context.ShooterTeamId, heading,
                                                      BoulderRule.BouncePoint(landed, heading, bounceMetres), context.ChargeFraction,
                                                      context.Weapon.Damage, context.RangeMultiplier, context.FireTimeDamageMultiplier)
                                                      { ShotNumber = context.ShotNumber });
            VisibleWhenSeen.Attach(hop, context.ShooterTeamId);
        }
    }
}
