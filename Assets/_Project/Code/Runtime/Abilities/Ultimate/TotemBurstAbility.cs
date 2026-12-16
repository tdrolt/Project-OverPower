using Photon.Pun;
using UnityEngine;
using Overpower.Combat;
using Overpower.Match;

namespace Overpower.Abilities
{
    /// <summary>
    /// Totem Tobias's ultimate (card B8), cast by the element totem that is out: Fire spins flame pillars round it, Earth throws the
    /// enemies near it up (a stun they can still be hit through), Water wards the allies near it with less damage taken. With no element
    /// totem out it cannot be cast and the meter stays. The caster's client decides the element and sends it with the totem's spot, so
    /// every client runs the same one round its own copy of the totem (TotemBurst), which stays for the ultimate's length.
    /// </summary>
    public sealed class TotemBurstAbility : AbilityModule, ISlotIcon
    {
        [Header("Fire: flame pillars")]
        [SerializeField, Min(1), Tooltip("How many flame pillars spin round the Fire totem, evenly spread.")]
        private int pillarCount = 4;

        [SerializeField, Min(0.5f), Tooltip("How far each pillar reaches out from the totem, in metres.")]
        private float pillarLength = 6f;

        [SerializeField, Min(0.05f), Tooltip("How far either side of a pillar's line an enemy is still caught by it, in metres (half its width).")]
        private float pillarHalfWidth = 0.6f;

        [SerializeField, Tooltip("How fast the pillars turn round the totem, in degrees a second: 180 is half a turn a second.")]
        private float pillarDegreesPerSecond = 180f;

        [SerializeField, Min(0.1f), Tooltip("How long the pillars spin, in seconds. The totem stands at least this long.")]
        private float fireSeconds = 5f;

        [SerializeField, Min(0f), Tooltip("Damage a pillar deals each time it touches an enemy.")]
        private float damagePerTouch = 15f;

        [SerializeField, Min(0f), Tooltip("How often the pillars can hurt the same enemy, at most, in touches a second. 0 = every pass.")]
        private float touchesPerSecond = 2f;

        [Header("Earth: thrown up")]
        [SerializeField, Min(0.1f), Tooltip("How far from the Earth totem enemies are thrown up, in metres (radius).")]
        private float earthRadius = 5f;

        [SerializeField, Min(0.1f), Tooltip("How long they stay up, in seconds: they can neither move, shoot nor use abilities, and they can still be hit. " +
                 "The totem stands at least this long.")]
        private float throwSeconds = 1.25f;

        [Header("Water: ward")]
        [SerializeField, Min(0.1f), Tooltip("How far from the Water totem allies (Tommy too) are warded, in metres (radius). Stepping out ends it for them.")]
        private float iceRadius = 5f;

        [SerializeField, Range(0f, 1f), Tooltip("How much less damage warded allies take: 0.5 is half.")]
        private float iceReduction = 0.5f;

        [SerializeField, Min(0.1f), Tooltip("How long the ward lasts, in seconds. The totem stands at least this long.")]
        private float iceSeconds = 3f;

        [Header("HUD")]
        [SerializeField, Tooltip("The ultimate slot's icon while a Fire totem is out (the ultimate it will cast).")]
        private Sprite fireIcon;

        [SerializeField, Tooltip("The ultimate slot's icon while an Earth totem is out.")]
        private Sprite earthIcon;

        [SerializeField, Tooltip("The ultimate slot's icon while a Water totem is out.")]
        private Sprite iceIcon;

        [SerializeField, Tooltip("The ultimate slot's icon with no element totem out: nothing to cast.")]
        private Sprite noTotemIcon;

        public TotemBurstNumbers Numbers => new TotemBurstNumbers
        {
            PillarCount = pillarCount, PillarLength = pillarLength, PillarHalfWidth = pillarHalfWidth, PillarDegreesPerSecond = pillarDegreesPerSecond,
            FireSeconds = fireSeconds, DamagePerTouch = damagePerTouch, TouchesPerSecond = touchesPerSecond,
            EarthRadius = earthRadius, ThrowSeconds = throwSeconds,
            IceRadius = iceRadius, IceReduction = iceReduction, IceSeconds = iceSeconds,
        };

        /// <summary>The element of his totem that is out on this client, None without one.</summary>
        public TotemElement TotemOut
        {
            get
            {
                ElementTotem totem = Owner != null ? ElementTotem.LiveFor(Owner.ActorNumber) : null;
                return totem != null ? totem.Element : TotemElement.None;
            }
        }

        private bool MeterFull => Owner.UltimateCharge != null && Owner.UltimateCharge.IsFull;

        public override bool IsReady => TotemUltimateRule.CanCast(MeterFull, TotemOut);

        // The meter is the only gate.
        protected override bool SpendsChargeOnCast => false;

        public Sprite SlotIcon
        {
            get
            {
                switch (TotemOut)
                {
                    case TotemElement.Fire: return fireIcon;
                    case TotemElement.Earth: return earthIcon;
                    case TotemElement.Ice: return iceIcon;
                    default: return noTotemIcon;
                }
            }
        }

        public override bool TryBuildCast(in CastContext ctx, out CastPayload payload)
        {
            ElementTotem totem = ElementTotem.LiveFor(Owner.ActorNumber);
            TotemElement element = totem != null ? totem.Element : TotemElement.None;
            if (!TotemUltimateRule.CanCast(MeterFull, element))
            {
                payload = default;
                return false;
            }
            payload = new CastPayload
            {
                Point = totem.Position,
                Seed = (int)element,
                IntArg = PhotonNetwork.InRoom ? PhotonNetwork.ServerTimestamp : SkyBeam.OfflineMs(),
            };
            return Owner.UltimateCharge.Spend();
        }

        public override void ExecuteCast(in CastEvent cast)
        {
            if (cast.Phase != 0)
                return;
            var element = (TotemElement)cast.Payload.Seed;
            // This client's copy of his totem, if it still stands here; a totem gone a frame early still gets its ultimate at the sent spot.
            ElementTotem totem = ElementTotem.LiveFor(cast.CasterActor);
            Vector3 centre = totem != null ? totem.Position : cast.Payload.Point;
            float hold = TotemUltimateRule.HoldSeconds(element, fireSeconds, throwSeconds, iceSeconds) - cast.SecondsLate;
            if (totem != null)
                totem.KeepFor(hold);
            TotemBurst.Begin(Owner.Health != null ? Owner.Health.Theme : null, element, centre, Numbers, cast.CasterActor, cast.CasterTeam,
                             Definition.Id, cast.Payload.IntArg, cast.SecondsLate);
        }

        public override string ShopStatsText() =>
            ShopNumberFormat.Lines("Cast by the element totem that is out; none out, none cast",
                                   $"Fire: {pillarCount} pillars {ShopNumberFormat.Compact(pillarLength)}m long spin {ShopNumberFormat.Compact(fireSeconds)}s, {ShopNumberFormat.Compact(damagePerTouch)} a touch",
                                   $"Earth: enemies within {ShopNumberFormat.Compact(earthRadius)}m thrown up {ShopNumberFormat.Compact(throwSeconds)}s",
                                   $"Water: allies within {ShopNumberFormat.Compact(iceRadius)}m take {ShopNumberFormat.Compact(iceReduction * 100f)}% less for {ShopNumberFormat.Compact(iceSeconds)}s");
    }
}
