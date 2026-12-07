using System.Collections.Generic;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.Match;
using Overpower.UI;
using UnityEngine;

namespace Overpower.Abilities
{
    /// <summary>
    /// Bouncey Bruno's Portals (card B5). The first press puts a pad at the cursor, the second its partner; the cooldown starts with the
    /// second. Every team's players (PortalPadTraveller) and every team's bullets (ProjectileMotor) use the pair. Placing a new first pad
    /// takes the old pair away; his death takes both. The cast's IntArg carries the pair number and the role, so the pads pair up on every
    /// client; placing happens on the caster's client (NetworkedDeployable), the place sound on every client.
    /// </summary>
    public sealed class PortalPadsAbility : AbilityModule
    {
        [Header("Placing")]
        [SerializeField, Min(0f), Tooltip("How far from Bruno each pad can be put, in metres. The cursor further away puts it this far.")]
        private float maxFromCaster = 12f;

        [SerializeField, Min(0f), Tooltip("How far apart the two pads can be, in metres. The second pad is pulled toward the first to this.")]
        private float maxApart = 12f;

        [SerializeField, Min(0f), Tooltip("How close the two pads can be, in metres between their middles: the second pad is refused nearer than " +
                 "this (nothing spent), so the two never overlap and a trip always reads as a jump.")]
        private float minApart = 4f;

        [SerializeField, Min(0.5f), Tooltip("How wide each pad is, in metres. A round crossing it goes through; a player touching it can travel.")]
        private float padDiameter = 2f;

        [SerializeField, Min(0.01f), Tooltip("How long a player stands on a pad before they travel to the other, in seconds. Leaving the pad, " +
                 "a stun, a silence, Grounded or a trap's hold stops the wait.")]
        private float channelSeconds = 1.5f;

        [SerializeField, Min(0.1f), Tooltip("How long the pads stand, in seconds, counted from the second pad. A first pad alone waits this long " +
                 "for its partner.")]
        private float padSeconds = 20f;

        [SerializeField, Tooltip("The pad that gets placed: a networked object in Assets/_Project/Design/Resources (placed by its name).")]
        private GameObject padPrefab;

        [Header("Placing - ground probe (same rule as the Portal)")]
        [SerializeField, Min(0f), Tooltip("How far below Bruno's own height the floor under a pad may be, in metres.")]
        private float groundProbeDistance = 2f;

        [SerializeField, Min(0f), Tooltip("How far above Bruno's own height the floor under a pad may be, in metres: a step, not a roof.")]
        private float maxStepUp = 0.6f;

        // Not design numbers: the band a pad's spot is checked over for walls (a player's height).
        private const float BlockCheckBottom = 0.1f;
        private const float BlockCheckTop = 1.8f;

        private int blockMask;
        private CapsuleCollider capsule;

        // Owner only: the first pad waiting for its partner (its pair number and spot), and the next pair number.
        private int loneNumber = -1;
        private Vector3 lonePoint;
        private float loneAt;
        private int nextNumber;
        private readonly List<PortalPad> owned = new List<PortalPad>();

        public override bool IsActive => loneNumber >= 0;

        protected override bool SpendsChargeOnCast => false;

        private void Awake() => blockMask = LayerMask.GetMask("Default", "Building");

        public override void OnEquip()
        {
            capsule = Owner.Root.GetComponent<CapsuleCollider>();
            if (padPrefab == null || padPrefab.GetComponent<PortalPad>() == null)
                Debug.LogError($"[PortalPadsAbility] {name}: Pad Prefab is missing or has no PortalPad - nothing can be placed.");
        }

        // ---- owner only ---------------------------------------------------------------------------

        public override bool TryBuildCast(in CastContext ctx, out CastPayload payload)
        {
            payload = default;
            if (padPrefab == null || capsule == null || Owner.Motor == null)
                return false;

            if (loneNumber >= 0 && Time.time - loneAt >= padSeconds)
                loneNumber = -1; // the lone pad went by itself
            bool second = loneNumber >= 0;

            if (!PortalPadRules.TryPlace(ctx.Origin, ctx.TargetPoint, second, lonePoint, maxFromCaster, maxApart, minApart, out Vector3 spot))
                return false;
            if (!GroundProbe.TryFindGround(ctx.Origin.y, spot, maxStepUp, groundProbeDistance, Owner.Motor.KillHeight, blockMask,
                                           Owner.Root.transform, out Vector3 ground))
                return false;
            if (!ArenaSymmetry.IsInsideArena(ground, capsule.radius) || IsBlocked(ground))
                return false;

            int number = second ? loneNumber : NextNumber();
            payload = new CastPayload { Origin = ctx.Origin, Point = ground, IntArg = number * 2 + (second ? 1 : 0) };
            if (second)
            {
                loneNumber = -1;
            }
            else
            {
                loneNumber = number;
                lonePoint = ground;
                loneAt = Time.time;
            }
            return true;
        }

        /// <summary>After a rejoin the pads PUN kept carry higher numbers than this fresh module's counter: continue above them.</summary>
        private int NextNumber()
        {
            PortalPad.CollectOwnedBy(Owner.ActorNumber, owned);
            foreach (PortalPad pad in owned)
                nextNumber = Mathf.Max(nextNumber, pad.PairNumber + 1);
            return nextNumber++;
        }

        public override void Interrupt(InterruptReason reason)
        {
            if (reason != InterruptReason.Died && reason != InterruptReason.Unequipped)
                return;
            loneNumber = -1;
            DestroyOwnPads(-1);
        }

        /// <summary>Owner only (RequestDestroy checks): every pad of his except the given pair number's.</summary>
        private void DestroyOwnPads(int keepNumber)
        {
            if (Owner == null || !Owner.IsMine)
                return;
            PortalPad.CollectOwnedBy(Owner.ActorNumber, owned);
            foreach (PortalPad pad in owned)
                if (pad != null && pad.PairNumber != keepNumber)
                    pad.RequestDestroy();
        }

        // ---- every client ---------------------------------------------------------------------------

        public override void ExecuteCast(in CastEvent cast)
        {
            if (cast.Phase != 0)
                return;

            UiTheme theme = Owner.Health != null ? Owner.Health.Theme : null;
            if (theme != null && theme.arenaLook != null && theme.arenaLook.padPlaceSound != null && AudioManager.Instance != null)
                AudioManager.Instance.Play3D(theme.arenaLook.padPlaceSound, cast.Payload.Point);

            if (!cast.IsCasterClient)
                return;

            int number = cast.Payload.IntArg >> 1;
            bool second = (cast.Payload.IntArg & 1) == 1;
            if (!second)
                DestroyOwnPads(number); // a new pair takes the old one away
            object[] data = { padDiameter, cast.Payload.IntArg, channelSeconds, padSeconds };
            if (NetworkedDeployable.Spawn(padPrefab.name, cast.Payload.Point, data, Owner.ActorNumber, Owner.TeamId) != null && second)
                SpendCharge();
        }

        /// <summary>True when a pad-sized space at this floor point overlaps a wall, a house or a body (not Bruno's own).</summary>
        private bool IsBlocked(Vector3 ground)
        {
            float radius = padDiameter * 0.5f;
            Vector3 centre = ground + Vector3.up * ((BlockCheckBottom + BlockCheckTop) * 0.5f);
            Vector3 halfExtents = new Vector3(radius, (BlockCheckTop - BlockCheckBottom) * 0.5f, radius);
            foreach (Collider overlap in Physics.OverlapBox(centre, halfExtents, Quaternion.identity, blockMask, QueryTriggerInteraction.Ignore))
            {
                if (!overlap.transform.IsChildOf(Owner.Root.transform))
                    return true;
            }
            return PlayerSpaceProbe.IsInsideBarrier(capsule, PlayerSpaceProbe.RootOnGround(capsule, ground), Owner.Root.transform);
        }

        public override string ShopStatsText() =>
            ShopNumberFormat.Lines($"Two pads up to {ShopNumberFormat.Compact(maxFromCaster)}m from you and {ShopNumberFormat.Compact(maxApart)}m apart · {ShopNumberFormat.Compact(padSeconds)}s",
                                   $"Rounds pass at once · players after {ShopNumberFormat.Compact(channelSeconds)}s on a pad");
    }
}
