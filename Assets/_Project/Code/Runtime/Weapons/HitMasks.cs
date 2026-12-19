using UnityEngine;
using Overpower.Arena;

namespace Overpower.Weapons
{
    /// <summary>
    /// The layer-mask rule every hit-detecting shot shares, whether it travels as a swept projectile (ProjectileMotor) or lands instantly (Hitscan).
    /// One home so the two never carry their own copies of the invariant.
    /// </summary>
    public static class HitMasks
    {
        /// <summary>The designer's layer choices, minus five that are never negotiable: Bullet (bullets must not collide with each other),
        /// DeadPlayer (a corpse must not block shots), Barrier (GDD p.29: a jersey barrier blocks movement only, so every projectile passes it,
        /// including Stun Gun Bullet and Raybeam, whose own hitMask ticks every layer) and Dome (Heal Herbert's Dome slows shots instead of
        /// stopping them; only the Hook asks for it back, ProjectileMotor.BuildMask) and Missile (only a gun hits it, WithGunTargets; an ability's
        /// shot would read it as a wall). Correctness invariants rather than tuning, so they are
        /// stripped here instead of trusted to the Inspector dropdown.</summary>
        public static int StripNonNegotiableLayers(LayerMask designerMask)
        {
            return designerMask.value & ~LayerBit("Bullet") & ~LayerBit("DeadPlayer") & ~ArenaLayers.Barrier & ~ArenaLayers.Dome
                   & ~ArenaLayers.Missile;
        }

        /// <summary>A stripped mask plus the things only guns can shoot down (Charlie's missile), for a weapon's shot that hits bodies. An ability's
        /// shot, and a round that flies over everything (Tommy's boulder, mask 0), keep the mask as it is.</summary>
        public static int WithGunTargets(int stripped, bool weaponShot) =>
            weaponShot && (stripped & LayerBit("Default")) != 0 ? stripped | ArenaLayers.Missile : stripped;

        private static int LayerBit(string layerName)
        {
            int layer = LayerMask.NameToLayer(layerName);
            return layer >= 0 ? 1 << layer : 0;
        }
    }
}
