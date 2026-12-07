using UnityEngine;
using Overpower.Combat;

namespace Overpower.Weapons
{
    /// <summary>
    /// Charge Charlie's bullet: a shot charged to the weapon's Pierces From Level flies on through every enemy it hits, damaging each
    /// once; a lower level stops on the first, like any bullet. Walls always stop it. The level comes from the shot's charge fraction,
    /// so every client simulates the same flight.
    /// </summary>
    [DisallowMultipleComponent]
    public class PierceAtChargeLevel : MonoBehaviour, IProjectileBehaviour
    {
        public void OnSpawned(ProjectileMotor motor, ProjectileContext context) { }

        public ProjectileHitResponse OnHit(ProjectileMotor motor, ProjectileContext context, RaycastHit hit, IDamageable victim)
        {
            if (victim == null || context.Weapon == null)
                return ProjectileHitResponse.Despawn;

            int level = WeaponFiring.ChargeLevelOf(context.Weapon, context.ChargeFraction);
            if (!ChargeLevelRule.Pierces(level, context.Weapon.PiercesFromLevel))
                return ProjectileHitResponse.Despawn;

            // Every collider of the body, not just the one struck, so the same enemy is never hit twice by one shot.
            if (victim is Component body)
                foreach (Collider part in body.GetComponentsInChildren<Collider>())
                    motor.Ignore(part);
            motor.Ignore(hit.collider);
            return ProjectileHitResponse.KeepFlying;
        }

        public void OnExpired(ProjectileMotor motor, ProjectileContext context) { }
    }
}
