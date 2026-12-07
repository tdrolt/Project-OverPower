using UnityEngine;
using Overpower.Arena;
using Overpower.Match;

namespace Overpower.Abilities
{
    /// <summary>
    /// Heal Herbert's Dome: throws a dome to the cursor, at most Throw Range away; what it does once down lives on DomeShell.
    /// THE THROW LANDS ON THE FIRST CLEAR FLOOR BACK TOWARD HERBERT: a spot behind a wall, outside the arena or without floor
    /// is walked back in Search Step steps (Mines' rule), so a dome is never thrown through a wall. It lands at once (no flight):
    /// the dome growing out of its centre is the throw's read. One dome at a time comes from the cooldown being longer than
    /// the dome lasts, as Cover's; no pruning.
    /// </summary>
    public sealed class DomeAbility : AbilityModule
    {
        // Not a design number: how far back toward Herbert a refused landing spot is tried again.
        private const float SearchStep = 0.25f;

        // Not a design number: the floor probe looks this far above and below Herbert's own height.
        private const float FloorProbeUp = 1.5f;

        [SerializeField, Tooltip("The dome that lands - a networked object in Assets/_Project/Design/Resources (Dome.prefab: " +
                 "its size, the shot slow, the landing shove and how long it lasts are on that prefab).")]
        private GameObject domePrefab;

        [SerializeField, Tooltip("How far Herbert can throw the dome, in metres from him to its centre; the cursor further " +
                 "away throws it this far. Card B2 (estimate): 10.")]
        private float throwRange = 10f;

        private DomeShell domeTemplate;

        public float ThrowRange => throwRange;

        public override void OnEquip()
        {
            domeTemplate = domePrefab != null ? domePrefab.GetComponent<DomeShell>() : null;
            if (domePrefab == null)
                Debug.LogError($"[DomeAbility] {name}: Dome Prefab is not assigned - no dome can be thrown.");
            else if (domeTemplate == null)
                Debug.LogError($"[DomeAbility] {name}: Dome Prefab '{domePrefab.name}' has no DomeShell.");
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            throwRange = Mathf.Max(0f, throwRange);
        }

        // ---- owner only ---------------------------------------------------------------------------

        public override bool TryBuildCast(in CastContext ctx, out CastPayload payload)
        {
            payload = default;
            if (domeTemplate == null)
                return false; // OnEquip already logged why.

            Vector3 point = LandingPoint(ctx.Origin, ctx.TargetPoint);
            Vector3 facing = point - ctx.Origin;
            facing.y = 0f;
            payload = new CastPayload
            {
                Origin = ctx.Origin,
                Direction = facing.sqrMagnitude > 0.0001f ? facing.normalized : ctx.AimDirection,
                Point = point
            };
            return true;
        }

        /// <summary>The cursor's floor point clamped to Throw Range, then walked back toward Herbert to the first spot inside the
        /// arena, on floor, with nothing on the Building layer between him and it (PlayerSpaceProbe.IsPathClear, knee height).</summary>
        private Vector3 LandingPoint(Vector3 origin, Vector3 target)
        {
            Vector3 flat = target - origin;
            flat.y = 0f;
            float distance = Mathf.Min(flat.magnitude, throwRange);
            Vector3 direction = flat.sqrMagnitude > 0.0001f ? flat.normalized : Vector3.zero;
            Vector3 feet = origin;
            if (GroundSnap.TryFindGroundY(origin + Vector3.up * FloorProbeUp, out float originFloor))
                feet.y = originFloor;

            while (true)
            {
                Vector3 candidate = feet + direction * distance;
                if (ArenaSymmetry.IsInsideArena(candidate, 0f) &&
                    GroundSnap.TryFindGroundY(candidate + Vector3.up * FloorProbeUp, out float floor))
                {
                    candidate.y = floor;
                    if (PlayerSpaceProbe.IsPathClear(feet, candidate))
                        return candidate;
                }
                if (distance <= 0f)
                    return feet;
                distance = Mathf.Max(0f, distance - SearchStep);
            }
        }

        // ---- every client -------------------------------------------------------------------------

        public override void ExecuteCast(in CastEvent cast)
        {
            if (cast.Phase != 0 || !cast.IsCasterClient)
                return; // Only the caster's own machine places the real networked object.

            Quaternion facing = Quaternion.LookRotation(cast.Payload.Direction, Vector3.up);
            NetworkedDeployable.Spawn(domePrefab.name, cast.Payload.Point, facing, null, Owner.ActorNumber, Owner.TeamId);
        }

        public override string ShopStatsText()
        {
            DomeShell dome = domePrefab != null ? domePrefab.GetComponent<DomeShell>() : null;
            if (dome == null)
                return "";
            return ShopNumberFormat.Lines(
                $"Thrown up to {ShopNumberFormat.Compact(throwRange)}m · {ShopNumberFormat.Compact(dome.Radius * 2f)}m across",
                $"Shots inside {ShopNumberFormat.Compact((1f - dome.ProjectileSpeedMultiplier) * 100f)}% slower · lasts {ShopNumberFormat.Compact(dome.LifetimeSeconds)}s");
        }
    }
}
