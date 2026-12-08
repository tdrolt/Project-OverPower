using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>
    /// The one place that builds the damage and status of a lasting effect (a mine, a fence, a fire field, a burn), so each
    /// carries the server time it was set up (A26). The components call these instead of building the DamageInfo inline, so a test can
    /// say "a mine's hit carries when the mine was laid" and the game cannot quietly stop doing it.
    /// </summary>
    public static class PlacedEffects
    {
        public static DamageInfo MineBlast(float amount, int actor, int team, Vector3 at, int abilityId, int placedMs) =>
            new DamageInfo(amount, actor, team, -1, DamageSource.Splash, false, at, abilityId, effectPlacedMs: placedMs);

        public static DamageInfo FenceTick(float amount, int actor, int team, Vector3 at, int abilityId, int placedMs) =>
            new DamageInfo(amount, actor, team, -1, DamageSource.Zone, false, at, abilityId, effectPlacedMs: placedMs);

        public static DamageInfo FireFieldBurn(float amount, int actor, int team, int weaponId, Vector3 at, int placedMs) =>
            new DamageInfo(amount, actor, team, weaponId, DamageSource.Burn, false, at, -1, effectPlacedMs: placedMs);

        /// <summary>A tick of Firebob's trail on an enemy standing in it; it remembers when the trail was lit.</summary>
        public static DamageInfo TrailBurn(float amount, int actor, int team, Vector3 at, int abilityId, int placedMs) =>
            new DamageInfo(amount, actor, team, -1, DamageSource.Burn, false, at, abilityId, effectPlacedMs: placedMs);

        /// <summary>Firebob's Fuse going off on an enemy near him; it remembers when he lit it.</summary>
        public static DamageInfo FuseBlast(float amount, int actor, int team, Vector3 at, int abilityId, int placedMs) =>
            new DamageInfo(amount, actor, team, -1, DamageSource.Splash, false, at, abilityId, effectPlacedMs: placedMs);

        /// <summary>A burn of Charlie's Sky beam on an enemy inside its circle; it remembers when the beam was called.</summary>
        public static DamageInfo SkyBeamBurn(float amount, int actor, int team, Vector3 at, int abilityId, int placedMs) =>
            new DamageInfo(amount, actor, team, -1, DamageSource.Zone, false, at, abilityId, effectPlacedMs: placedMs);

        /// <summary>A tick of Tobias's Fire totem on an enemy near it; it remembers when the totem was placed.</summary>
        public static DamageInfo TotemBurn(float amount, int actor, int team, Vector3 at, int abilityId, int placedMs) =>
            new DamageInfo(amount, actor, team, -1, DamageSource.Burn, false, at, abilityId, effectPlacedMs: placedMs);

        /// <summary>The Earth totem's slow on an enemy standing near it, renewed while they stay.</summary>
        public static StatusEffectSpec TotemSlow(float duration, float magnitude, int abilityId, int placedMs) =>
            new StatusEffectSpec { kind = StatusKind.AuraSlow, duration = duration, magnitude = magnitude, abilityId = abilityId, effectPlacedMs = placedMs };

        /// <summary>The Ice totem's pulse on an ally near it: one more barrier charge, up to <paramref name="charges"/>, each taking
        /// <paramref name="share"/> off one hit.</summary>
        public static StatusEffectSpec TotemBarrier(float duration, float share, int charges, int abilityId, int placedMs) =>
            new StatusEffectSpec { kind = StatusKind.Barrier, duration = duration, magnitude = share, stackCap = charges, abilityId = abilityId, effectPlacedMs = placedMs };

        /// <summary>A flame pillar of Tobias's Fire ultimate sweeping an enemy: a touch (it uses up an Ice barrier like a hit); it remembers
        /// when the ultimate was cast.</summary>
        public static DamageInfo TotemPillar(float amount, int actor, int team, Vector3 at, int abilityId, int castMs) =>
            new DamageInfo(amount, actor, team, -1, DamageSource.Contact, false, at, abilityId, effectPlacedMs: castMs);

        /// <summary>Tobias's Earth ultimate throwing an enemy up: a stun they can still be hit through.</summary>
        public static StatusEffectSpec TotemThrow(float duration, int abilityId, int castMs) =>
            new StatusEffectSpec { kind = StatusKind.Stun, duration = duration, abilityId = abilityId, effectPlacedMs = castMs };

        public static DamageInfo StatusBurn(float amount, int actor, int team, Vector3 at, int abilityId, int appliedMs) =>
            new DamageInfo(amount, actor, team, -1, DamageSource.Burn, false, at, abilityId, effectPlacedMs: appliedMs);

        /// <summary>The slow a mine or a fence puts on an enemy; it remembers when the mine or fence was set up.</summary>
        public static StatusEffectSpec PlacedSlow(float duration, float magnitude, int abilityId, int placedMs) =>
            new StatusEffectSpec { kind = StatusKind.Slow, duration = duration, magnitude = magnitude, abilityId = abilityId, effectPlacedMs = placedMs };

        public static StatusEffectSpec PlacedGrounded(float duration, int abilityId, int placedMs) =>
            new StatusEffectSpec { kind = StatusKind.Grounded, duration = duration, abilityId = abilityId, effectPlacedMs = placedMs };

        /// <summary>The hold Larry's trap puts on the enemy it catches; it remembers when the trap was laid.</summary>
        public static StatusEffectSpec PlacedHold(float duration, int abilityId, int placedMs) =>
            new StatusEffectSpec { kind = StatusKind.Held, duration = duration, abilityId = abilityId, effectPlacedMs = placedMs };
    }
}
