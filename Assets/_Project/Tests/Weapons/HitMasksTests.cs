using NUnit.Framework;
using UnityEngine;
using Overpower.Arena;
using Overpower.Weapons;

namespace Overpower.Tests
{
    /// <summary>Arena amendment 1, step 4a: pins the Barrier layer's existence and the shot-mask invariant that
    /// keeps a barrier out of every hit mask forever - GDD p.29, jersey barriers block movement only, every
    /// projectile passes - the same way Bullet and DeadPlayer are already kept out.</summary>
    public class HitMasksTests
    {
        [Test]
        public void TheBarrierLayerExistsPlayersCollideWithItAndArenaLayersNameIt()
        {
            int layer = LayerMask.NameToLayer(ArenaLayers.BarrierLayerName);
            Assert.GreaterOrEqual(layer, 0, "the Barrier layer must exist (arena step 4a's TagManager change, at layer 8)");

            int defaultLayer = LayerMask.NameToLayer("Default");
            Assert.IsFalse(Physics.GetIgnoreLayerCollision(defaultLayer, layer),
                "a player's body (Default) must collide with the Barrier layer - only a living player's body does");

            Assert.AreEqual(1 << layer, ArenaLayers.Barrier);
            Assert.AreEqual(LayerMask.GetMask("Building") | ArenaLayers.Barrier | ArenaLayers.Dome, ArenaLayers.WallsAndBarriers);
            Assert.AreEqual(LayerMask.GetMask("Default", "Building") | ArenaLayers.Barrier | ArenaLayers.Dome, ArenaLayers.BodiesWallsAndBarriers);
        }

        [Test]
        public void TheDomeLayerExistsBlocksBodiesAndStopsEveryShoveButNoShot()
        {
            int layer = LayerMask.NameToLayer(ArenaLayers.DomeLayerName);
            Assert.GreaterOrEqual(layer, 0, "Heal Herbert's Dome wall needs its own layer");
            Assert.AreEqual(1 << layer, ArenaLayers.Dome);
            Assert.IsFalse(Physics.GetIgnoreLayerCollision(LayerMask.NameToLayer("Default"), layer), "a walking body stops at the wall");
            Assert.AreNotEqual(0, ArenaLayers.WallsAndBarriers & ArenaLayers.Dome, "a knockback or a pull stops at the wall");
            Assert.AreEqual(0, HitMasks.StripNonNegotiableLayers(~0) & ArenaLayers.Dome, "shots and beams pass the wall (they are slowed inside instead)");
        }

        [Test]
        public void OnlyAGunsShotThatHitsBodiesReachesAMissile()
        {
            int layer = LayerMask.NameToLayer(ArenaLayers.MissileLayerName);
            Assert.GreaterOrEqual(layer, 0, "Charlie's missile needs its own layer");
            Assert.AreEqual(1 << layer, ArenaLayers.Missile);
            int ability = HitMasks.StripNonNegotiableLayers(~0);
            Assert.AreEqual(0, ability & ArenaLayers.Missile, "a Link marker would read it as a wall");
            Assert.AreEqual(ability, HitMasks.WithGunTargets(ability, false));
            Assert.AreEqual(9 | ArenaLayers.Missile, HitMasks.WithGunTargets(9, true));
            Assert.AreEqual(0, HitMasks.WithGunTargets(0, true), "Tommy's boulder flies over everything");
            Assert.AreEqual(0, (ArenaLayers.BodiesWallsAndBarriers | ArenaLayers.WallsAndBarriers) & ArenaLayers.Missile, "no dash, blink or shove stops at it");
        }

        [Test]
        public void NoShotMaskEverKeepsBarrierBulletOrDeadPlayer()
        {
            int stripped = HitMasks.StripNonNegotiableLayers(~0);
            Assert.AreEqual(0, stripped & ArenaLayers.Barrier, "a shot mask must never keep Barrier - a barrier never ticks into a shot");
            Assert.AreEqual(0, stripped & LayerMask.GetMask("Bullet"));
            Assert.AreEqual(0, stripped & LayerMask.GetMask("DeadPlayer"));

            // Default + Building (today's every projectile hitMask) is unaffected: none of the three stripped bits
            // were ever in it, so stripping something already clean must return exactly what went in.
            Assert.AreEqual(9, HitMasks.StripNonNegotiableLayers(9));
        }
    }
}
