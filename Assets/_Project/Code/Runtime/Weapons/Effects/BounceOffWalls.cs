using UnityEngine;
using Overpower.Abilities;
using Overpower.Combat;

namespace Overpower.Weapons
{
    /// <summary>
    /// Turns a projectile into one that bounces off walls instead of stopping on them - the "Bounce" leaf of the burst path. Every bounce adds
    /// damage, so landing a shot after it has ricocheted round a corner is worth more than a straight hit.
    /// BOUNCES ARE GEOMETRY ONLY. Hitting a player still ends the shot like an unmodified projectile (see OnHit): letting a shot ricochet off a
    /// body would make standing behind a teammate a way to redirect fire instead of block it. The one thing that is not level geometry yet still
    /// bounces is the shooter's OWN Cover wall (BounceRules.BouncesOffCover); anyone else's wall, a teammate's included, stops the shot as before.
    /// The damage bonus is ADDITIVE, not multiplicative, on the designer's explicit instruction: three bounces must land at +60% (1.6x), not +20%
    /// compounded three times (1.73x). Setting ProjectileContext's multiplier directly from the bounce count - never reading it back and
    /// re-multiplying - is what keeps that true.
    /// RANGE: by default a bounce gives none back, and may FORFEIT part of what is left (rangeKeptAfterBounce). The one exception is a round that has
    /// been through its shooter's own portal pair: each later bounce gives it a fresh share of the full range (rangeAfterOwnPortal). OnHit only hands
    /// the number to the motor, which applies it after its step's refund so the reach is the same at any frame rate.
    /// OnHit calls the Redirect overload that lifts the projectile off the surface and remembers which collider to distrust on the next sweep -
    /// see Redirect for the wall-rattle trap that avoids.
    /// </summary>
    [DisallowMultipleComponent]
    public class BounceOffWalls : MonoBehaviour, IProjectileBehaviour
    {
        [SerializeField, Tooltip("How many times this projectile may bounce off a wall before the " +
                 "next wall it meets ends the shot instead. The designer's number is 3.")]
        private int maxBounces = 3;

        [SerializeField, Tooltip("Extra damage for every bounce so far, as a fraction of the " +
                 "weapon's base damage, ADDED together rather than compounded - 0.2 means a shot " +
                 "that has bounced three times deals 1 + 0.2*3 = 1.6x, not 1.2 cubed.")]
        private float damagePerBounce = 0.20f;

        [SerializeField, Tooltip("How much of the distance the shot still had left it keeps after each bounce, one number per bounce: " +
                 "the first number is for the first bounce. 0.75 means that after bouncing it flies only three quarters of the way it " +
                 "could still have flown; the next bounce then keeps its share of what is left after that. Past the end of " +
                 "the list a bounce costs nothing, and an empty list means bounces never shorten the shot.")]
        private float[] rangeKeptAfterBounce = new float[0];

        [SerializeField, Range(0f, 1f), Tooltip("Once a round has been through its owner's own portal pair, every later bounce gives it a fresh " +
                 "flight of this share of the gun's full range, however far it has already flown (0.75 = a fresh 75% of the gun's full range). " +
                 "0 = a portal changes nothing and Range Kept After Bounce always applies.")]
        private float rangeAfterOwnPortal = 0f;

        /// <summary>Max Bounces, read-only - the shop's pop-up shows it.</summary>
        public int MaxBounces => maxBounces;

        /// <summary>Damage Per Bounce (a fraction of base damage), read-only - the shop's pop-up shows it.</summary>
        public float DamagePerBounce => damagePerBounce;

        /// <summary>Range Kept After Bounce (per bounce, a fraction of the range left), read-only.</summary>
        public float[] RangeKeptAfterBounce => rangeKeptAfterBounce;

        /// <summary>Range After Own Portal (a fraction of the gun's full range, 0 = off), read-only.</summary>
        public float RangeAfterOwnPortal => rangeAfterOwnPortal;

        private int bounces;

        // Bounces a portal pad granted this flight on top of Max Bounces.
        private int extraBounces;

        /// <summary>One more bounce this flight (a portal pad grants it); the damage bonus counts it like any other.</summary>
        public void GrantExtraBounce() => extraBounces++;

        /// <summary>Bounces so far on this flight, read-only - the ricochet chevron shows one per bounce.</summary>
        public int Bounces => bounces;

        /// A pooled or otherwise reused GameObject must never carry a previous flight's bounce
        /// count into a new one.
        public void OnSpawned(ProjectileMotor motor, ProjectileContext shot)
        {
            bounces = 0;
            extraBounces = 0;
        }

        /// <summary>
        /// A player ends the shot exactly like a projectile with no behaviours at all - only a
        /// wall (victim == null) or the shooter's own Cover wall bounces. Damage for THIS hit was
        /// already dealt by the motor before OnHit runs, at whatever multiplier the earlier bounces
        /// left set, so a player hit needs no extra work here, and the owner's own wall takes none
        /// (CoverWall.ApplyDamage).
        /// </summary>
        public ProjectileHitResponse OnHit(ProjectileMotor motor, ProjectileContext shot,
                                            RaycastHit hit, IDamageable victim)
        {
            if (victim != null)
            {
                CoverWall cover = victim as CoverWall;
                if (cover == null)
                    return ProjectileHitResponse.Despawn;

                if (!BounceRules.BouncesOffCover(shot.ShooterActorNumber, cover.OwnerActor))
                    return ProjectileHitResponse.Despawn;
            }

            if (bounces >= maxBounces + extraBounces)
                return ProjectileHitResponse.Despawn;

            bounces++;
            shot.SetDamageMultiplier(1f + damagePerBounce * bounces);
            motor.ScheduleRangeKept(BounceRules.RangeKept(rangeKeptAfterBounce, bounces));
            motor.ScheduleFreshRange(BounceRules.FreshRange(motor.PassedOwnPair, rangeAfterOwnPortal, shot.MaxRange));
            motor.Redirect(Vector3.Reflect(motor.Direction, hit.normal), hit.normal, hit.collider);
            return ProjectileHitResponse.KeepFlying;
        }

        /// <summary>No opinion about a shot that simply runs out of range or lifetime.</summary>
        public void OnExpired(ProjectileMotor motor, ProjectileContext shot)
        {
        }
    }
}
