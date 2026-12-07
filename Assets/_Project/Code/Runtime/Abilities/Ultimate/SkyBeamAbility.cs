using Photon.Pun;
using UnityEngine;
using Overpower.Combat;
using Overpower.Match;

namespace Overpower.Abilities
{
    /// <summary>
    /// Charge Charlie's Sky beam (card B6): at the cursor (at most Range away) a ring warns, then a beam from the sky burns the circle
    /// Tick Count times. While it burns, pressing the ultimate again steers it toward the cursor at Steer Speed (each press re-aims it);
    /// steering costs no meter. The Heal Zone's recast rule decides between a new beam and a steer (AoeZoneRecast.Choose) and its
    /// throw rule places the beam (AoeZoneRecast.LandingPoint). Every client runs the beam from the cast and each steer (phase 0
    /// with the steer marker), on the server clock, so every screen burns the same circle at the same moments; damage is victim-side.
    /// His death does not end a beam already burning.
    /// </summary>
    public sealed class SkyBeamAbility : AbilityModule
    {
        // FloatArg of a steer's payload: a new beam carries 0.
        private const float SteerMarker = 1f;

        [Header("Sky beam")]
        [SerializeField, Min(0f), Tooltip("How far from you the beam can land, in metres. A cursor further away puts it this far in that direction.")]
        private float range = 15f;

        [SerializeField, Min(0.5f), Tooltip("How far the beam burns from its middle, in metres. The ring on the floor shows it.")]
        private float radius = 4f;

        [SerializeField, Min(0f), Tooltip("Damage each burn deals to every enemy inside the circle (walls do not shield: it comes from above).")]
        private float damagePerTick = 30f;

        [SerializeField, Min(1), Tooltip("How many times the beam burns.")]
        private int tickCount = 3;

        [SerializeField, Min(0.05f), Tooltip("Seconds between burns.")]
        private float tickSeconds = 1f;

        [SerializeField, Min(0f), Tooltip("How long the ring warns on the floor before the first burn, in seconds: the enemies' moment to get out.")]
        private float warnSeconds = 0.5f;

        [SerializeField, Min(0f), Tooltip("How fast the circle moves toward the cursor after you press the ultimate again, in metres a second.")]
        private float steerSpeed = 3f;

        [SerializeField, Min(0f), Tooltip("How long the beam stays after its last burn, fading, in seconds (looks only).")]
        private float lingerSeconds = 0.4f;

        // Every client: this caster's beam while it burns.
        private SkyBeam beam;

        public float Range => range;
        public float Radius => radius;
        public float DamagePerTick => damagePerTick;
        public int TickCount => tickCount;
        public float TickSeconds => tickSeconds;
        public float WarnSeconds => warnSeconds;
        public float SteerSpeed => steerSpeed;
        public float LingerSeconds => lingerSeconds;

        private AoeZoneRecast.Choice CurrentChoice =>
            AoeZoneRecast.Choose(Owner.UltimateCharge != null && Owner.UltimateCharge.IsFull, beam != null && beam.Steerable,
                                 zoneFollowing: true, alreadyThrown: false);

        public override bool IsReady => Owner.UltimateCharge != null && CurrentChoice != AoeZoneRecast.Choice.Refuse;

        public override bool IsActive => beam != null && beam.Steerable;

        // The meter is the only gate; a steer spends nothing.
        protected override bool SpendsChargeOnCast => false;

        internal override bool IsFollowUpCast(in CastPayload payload) => payload.FloatArg == SteerMarker;

        public override bool TryBuildCast(in CastContext ctx, out CastPayload payload)
        {
            int nowMs = PhotonNetwork.InRoom ? PhotonNetwork.ServerTimestamp : SkyBeam.OfflineMs();
            switch (CurrentChoice)
            {
                case AoeZoneRecast.Choice.Throw:
                    payload = new CastPayload { Origin = beam.Centre, Point = ctx.TargetPoint, IntArg = nowMs, FloatArg = SteerMarker };
                    return true;
                case AoeZoneRecast.Choice.NewCast:
                    Vector3 at = AoeZoneRecast.LandingPoint(ctx.Origin, ctx.TargetPoint, range);
                    if (GroundSnap.TryFindGroundY(at + Vector3.up * 3f, out float y))
                        at.y = y;
                    payload = new CastPayload { Point = at, IntArg = nowMs };
                    return Owner.UltimateCharge.Spend();
                default:
                    payload = default;
                    return false;
            }
        }

        public override void ExecuteCast(in CastEvent cast)
        {
            if (cast.Phase != 0)
                return;

            if (cast.Payload.FloatArg == SteerMarker)
            {
                if (beam != null)
                    beam.Steer(cast.Payload.Origin, cast.Payload.Point, cast.Payload.IntArg);
                return;
            }

            beam = SkyBeam.Begin(this, cast.Payload.Point, cast.Payload.IntArg, cast.CasterActor, cast.CasterTeam, Definition.Id,
                                 Owner.Health != null ? Owner.Health.Theme : null);
        }

        public override string ShopStatsText() =>
            ShopNumberFormat.Lines($"Up to {ShopNumberFormat.Compact(range)}m away · {ShopNumberFormat.Compact(radius)}m circle",
                                   $"{tickCount} burns of {ShopNumberFormat.Compact(damagePerTick)}, {ShopNumberFormat.Compact(tickSeconds)}s apart",
                                   $"Press again to steer it ({ShopNumberFormat.Compact(steerSpeed)} m/s)");
    }
}
