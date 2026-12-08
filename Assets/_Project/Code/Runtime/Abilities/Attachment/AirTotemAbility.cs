using UnityEngine;
using Overpower.Combat;
using Overpower.Match;
using Overpower.Weapons;

namespace Overpower.Abilities
{
    /// <summary>
    /// Totem Tommy's right click: a floating totem toward the cursor, at most Place Range from him, that keeps that place
    /// beside him as he moves; whenever he fires, it fires the same shot (his element shot too) from itself toward the cursor. It
    /// cannot be hit and goes when he dies. It may be out with an element totem.
    /// WHO DECIDES: the cast carries the offset; every client draws the totem at his body plus that offset (AirTotemView). Only his own
    /// machine fires the copies, as fire messages of their own (WeaponFiring.FireEcho), so every client builds the same shot.
    /// </summary>
    public sealed class AirTotemAbility : AbilityModule
    {
        // Not a design number: the totem's place is kept clear of the wall between it and him by this much.
        private const float WallSkin = 0.05f;
        private const float WallProbeRadius = 0.15f;

        [Header("Air totem")]
        [SerializeField, Min(0.1f), Tooltip("How far from Tommy the totem floats at most, in metres; it goes toward the cursor, this far if the cursor is further.")]
        private float placeRange = 3.5f;

        [SerializeField, Min(0f), Tooltip("How close to Tommy it floats at least, in metres, so its shots never start inside him.")]
        private float placeMinimum = 1f;

        [SerializeField, Min(0.1f), Tooltip("How long the totem floats beside him, in seconds.")]
        private float lastsSeconds = 8f;

        [SerializeField, Range(0f, 1f), Tooltip("How hard the totem's copy of his shot hits, as a share of his own shot: 0.25 = a quarter of the damage.")]
        private float copyDamageShare = 0.25f;

        // Every client: the totem out now, if any.
        private AirTotemView view;
        private Vector3 offset;
        private float endsAt;

        private static int buildingMask = -1;

        public float PlaceRange => placeRange;
        public float LastsSeconds => lastsSeconds;

        /// <summary>True while the totem floats beside him on this client.</summary>
        public bool IsOut => view != null && Time.time < endsAt;

        public override bool IsActive => IsOut;

        public override void OnEquip()
        {
            if (Owner.IsMine && Owner.Weapon != null)
                Owner.Weapon.ShotSent += HandleShotSent;
        }

        private void OnDestroy()
        {
            if (Owner != null && Owner.Weapon != null)
                Owner.Weapon.ShotSent -= HandleShotSent;
            Clear();
        }

        // ---- owner only ---------------------------------------------------------------------------

        public override bool TryBuildCast(in CastContext ctx, out CastPayload payload)
        {
            payload = new CastPayload
            {
                Origin = ctx.Origin,
                Point = TotemPlacementRule.AirOffset(ctx.Origin, ctx.TargetPoint, ctx.AimDirection, placeMinimum, placeRange),
            };
            return true;
        }

        /// <summary>His shot just left: the totem fires its copy toward the same cursor point.</summary>
        private void HandleShotSent(SentShot shot)
        {
            if (!IsOut || Owner.Weapon == null)
                return;
            Vector3 from = ShotPoint(Owner.Root.transform, offset, shot.Origin.y);
            Owner.Weapon.FireEcho(shot, from, ElementShotRule.EchoDirection(from, shot.TargetPoint, shot.Direction),
                                  ElementShotRule.EchoDamageMultiplier(shot.DamageMultiplier, copyDamageShare));
        }

        // ---- every client -------------------------------------------------------------------------

        public override void ExecuteCast(in CastEvent cast)
        {
            if (cast.Phase != 0)
                return;
            Clear();
            offset = cast.Payload.Point;
            endsAt = Time.time + lastsSeconds - cast.SecondsLate;
            view = AirTotemView.Begin(this, Owner.Root.transform, Owner.Weapon, Owner.PhotonView,
                                      Owner.Health != null ? Owner.Health.Theme : null, cast.CasterTeam);
        }

        /// <summary>Where the totem floats on this client: his body plus the offset, at his muzzle's height, held on his side of any wall
        /// between them (so it never shoots from behind one).</summary>
        public Vector3 CurrentPoint(float muzzleHeight) => ShotPoint(Owner.Root.transform, offset, muzzleHeight);

        public float SecondsLeft => Mathf.Max(0f, endsAt - Time.time);

        private static Vector3 ShotPoint(Transform body, Vector3 offset, float height)
        {
            if (buildingMask < 0)
                buildingMask = LayerMask.GetMask("Building");
            Vector3 from = new Vector3(body.position.x, height, body.position.z);
            float distance = offset.magnitude;
            if (distance < 0.0001f)
                return from;
            Vector3 direction = offset / distance;
            if (Physics.SphereCast(from, WallProbeRadius, direction, out RaycastHit hit, distance, buildingMask, QueryTriggerInteraction.Ignore))
                return from + direction * Mathf.Max(0f, hit.distance - WallSkin);
            return from + offset;
        }

        private void Update()
        {
            if (view != null && Time.time >= endsAt)
                Clear();
        }

        public override void Interrupt(InterruptReason reason)
        {
            if (reason == InterruptReason.Died || reason == InterruptReason.Unequipped)
                Clear();
        }

        private void Clear()
        {
            if (view != null)
                view.End();
            view = null;
        }

        public override string ShopStatsText() =>
            ShopNumberFormat.Lines($"Floats up to {ShopNumberFormat.Compact(placeRange)}m beside you for {ShopNumberFormat.Compact(lastsSeconds)}s",
                                   $"Fires your shot toward the cursor whenever you fire, at {ShopNumberFormat.Compact(copyDamageShare * 100f)}% damage");
    }
}
