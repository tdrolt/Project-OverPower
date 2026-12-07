using UnityEngine;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.Match;
using Photon.Pun;

namespace Overpower.Abilities
{
    /// <summary>
    /// Firebob's flame wall (card B4): a wall of fire at the cursor, at most Place Range away, running across his aim. Every client lights
    /// its own wall from the cast (where and which way travel in the payload) and catches the crossings it sees; the victim's own client
    /// decides (ApplyStatus is owner-guarded). It blocks nothing; it slows and adds one burn stack to an enemy each time they step in, never
    /// Bob or his team. It burns its full time even if he dies. A player who joins while one burns does not see it (5 s).
    /// </summary>
    public sealed class FlameWallAbility : AbilityModule
    {
        // Not a design number: how far back toward Bob a spot outside the arena is tried again.
        private const float SearchStep = 0.25f;

        // Not a design number: the floor probe looks this far above the chosen spot.
        private const float FloorProbeUp = 1.5f;

        [Header("Flame wall")]
        [SerializeField, Min(0f), Tooltip("How far from Firebob the wall can be put, in metres to its middle; the cursor further away puts it this far.")]
        private float placeRange = 10f;

        [SerializeField, Min(0.1f), Tooltip("How long the wall is, in metres. It runs across the way he aims.")]
        private float length = 4f;

        [SerializeField, Min(0.1f), Tooltip("How thick the wall is, in metres: an enemy anywhere inside this strip of fire is crossing it.")]
        private float thickness = 1f;

        [SerializeField, Min(0f), Tooltip("How long the wall burns, in seconds.")]
        private float burnSeconds = 5f;

        [SerializeField, Range(0f, 1f), Tooltip("How much an enemy crossing the wall is slowed: 0.35 is 35% slower.")]
        private float slow = 0.35f;

        [SerializeField, Min(0f), Tooltip("How long that slow lasts after they step in, in seconds.")]
        private float slowSeconds = 1.5f;

        public float PlaceRange => placeRange;

        protected override void OnValidate()
        {
            base.OnValidate();
            placeRange = Mathf.Max(0f, placeRange);
        }

        // ---- owner only ---------------------------------------------------------------------------

        public override bool TryBuildCast(in CastContext ctx, out CastPayload payload)
        {
            payload = new CastPayload
            {
                Origin = ctx.Origin,
                Direction = FlameWallRule.Along(ctx.AimDirection),
                Point = WallCentre(ctx.Origin, ctx.TargetPoint),
                IntArg = PhotonNetwork.InRoom ? PhotonNetwork.ServerTimestamp : 0,
            };
            return true;
        }

        /// <summary>The cursor's point within Place Range, walked back toward Bob to the first spot inside the arena, on its floor.</summary>
        private Vector3 WallCentre(Vector3 origin, Vector3 target)
        {
            Vector3 centre = FlameWallRule.Centre(origin, target, placeRange);
            Vector3 toCentre = centre - origin;
            toCentre.y = 0f;
            float distance = toCentre.magnitude;
            Vector3 direction = distance > 0.0001f ? toCentre / distance : Vector3.zero;
            while (true)
            {
                Vector3 candidate = origin + direction * distance;
                if (ArenaSymmetry.IsInsideArena(candidate, 0f))
                {
                    candidate.y = GroundSnap.TryFindGroundY(candidate + Vector3.up * FloorProbeUp, out float floor) ? floor : origin.y;
                    return candidate;
                }
                if (distance <= 0f)
                    return origin;
                distance = Mathf.Max(0f, distance - SearchStep);
            }
        }

        // ---- every client -------------------------------------------------------------------------

        public override void ExecuteCast(in CastEvent cast)
        {
            if (cast.Phase != 0)
                return;

            FlameWall.Light(Owner.Health != null ? Owner.Health.Theme : null, Definition.Id, cast.CasterActor, cast.CasterTeam,
                            cast.Payload.Point, cast.Payload.Direction, length, thickness, burnSeconds - cast.SecondsLate,
                            slow, slowSeconds, cast.Payload.IntArg);
        }

        public override string ShopStatsText() =>
            ShopNumberFormat.Lines($"{ShopNumberFormat.Compact(length)}m wall up to {ShopNumberFormat.Compact(placeRange)}m away · burns {ShopNumberFormat.Compact(burnSeconds)}s",
                                   $"Crossing: {ShopNumberFormat.Compact(slow * 100f)}% slower for {ShopNumberFormat.Compact(slowSeconds)}s and a burn stack");
    }
}
