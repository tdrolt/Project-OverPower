using System.Collections.Generic;
using UnityEngine;
using Overpower.Combat;
using Overpower.Match;
using Photon.Pun;

namespace Overpower.Abilities
{
    /// <summary>
    /// Firebob's Fuse (card B4): Fuse Seconds after the cast he explodes, damaging, stunning and adding a burn stack to every enemy within
    /// Radius (walls and cover shield them, as from a rocket's splash). Everyone sees the ring grow and hears the tone (FuseRingView); he
    /// keeps moving, shooting and using the trail. The owner's clock decides the blast and sends it as phase 1 from where he stands; dying
    /// first cancels it on every client (Interrupt Died) and the meter, spent at the cast, stays spent. Never hurts him or his team.
    /// </summary>
    public sealed class FuseAbility : AbilityModule
    {
        public const byte BlastPhase = 1;

        // Not a design number: how many colliders the blast considers (every player plus some).
        private const int MaxOverlapColliders = 32;
        private static readonly Collider[] OverlapBuffer = new Collider[MaxOverlapColliders];

        // Not a design number: walls are looked for between the blast and a body at this height above the floor.
        private const float SightHeight = 1f;

        [Header("Fuse")]
        [SerializeField, Min(0f), Tooltip("How long after the cast he explodes, in seconds.")]
        private float fuseSeconds = 3f;

        [SerializeField, Min(0f), Tooltip("How far the blast reaches from him, in metres. The faint ring round him during the fuse shows it.")]
        private float radius = 5f;

        [SerializeField, Min(0f), Tooltip("Damage the blast deals to each enemy it reaches.")]
        private float damage = 30f;

        [SerializeField, Min(0f), Tooltip("How long the blast stuns each enemy it reaches, in seconds.")]
        private float stunSeconds = 1.5f;

        private readonly HashSet<IDamageable> caught = new HashSet<IDamageable>();
        private int buildingMask;

        // Owner only.
        private bool armed;
        private float armedAt;
        private int litMs;

        // Every client.
        private FuseRingView ring;

        public override bool IsReady => Owner.UltimateCharge != null && Owner.UltimateCharge.IsFull;

        public override bool IsActive => ring != null;

        private void Awake() => buildingMask = LayerMask.GetMask("Building");

        public override bool TryBuildCast(in CastContext ctx, out CastPayload payload)
        {
            payload = new CastPayload { IntArg = PhotonNetwork.InRoom ? PhotonNetwork.ServerTimestamp : 0 };
            return Owner.UltimateCharge != null && Owner.UltimateCharge.Spend();
        }

        public override void ExecuteCast(in CastEvent cast)
        {
            if (cast.Phase == BlastPhase)
            {
                Blow(cast.Payload.Origin, cast.CasterActor, cast.CasterTeam, cast.Payload.IntArg);
                return;
            }
            if (cast.Phase != 0)
                return;

            Cancel();
            var capsule = Owner.Root.GetComponent<CapsuleCollider>();
            float feetBelowRoot = capsule != null
                ? AbilityVisualGeometry.RootAboveFeet(capsule.center.y, capsule.height, Owner.Root.transform.lossyScale.y)
                : 0f;
            ring = FuseRingView.Begin(Owner.Root.transform, Owner.PhotonView, Owner.Health != null ? Owner.Health.Theme : null,
                                      cast.CasterTeam, radius, fuseSeconds, cast.SecondsLate, feetBelowRoot);
            if (cast.IsCasterClient)
            {
                armed = true;
                armedAt = Time.time;
                litMs = cast.Payload.IntArg;
            }
        }

        public override void OwnerTick(float deltaTime, bool held, bool canAct)
        {
            if (!armed)
                return;
            if (FuseRule.Explodes(Time.time - armedAt, fuseSeconds))
            {
                armed = false;
                SendPhase(BlastPhase, new CastPayload { Origin = Owner.Root.transform.position, IntArg = litMs });
            }
        }

        public override void Interrupt(InterruptReason reason)
        {
            if (reason == InterruptReason.Died || reason == InterruptReason.Unequipped)
                Cancel();
        }

        public override void OnRespawned() => Cancel();

        private void OnDestroy() => Cancel();

        private void Cancel()
        {
            armed = false;
            if (ring != null)
                ring.Fizzle();
            ring = null;
        }

        /// <summary>Every client: the blast's look, and its hit on every enemy body this client sees within reach (each victim's own client
        /// is the one that acts).</summary>
        private void Blow(Vector3 at, int casterActor, int casterTeam, int placedMs)
        {
            if (ring != null)
                ring.Blow(at, Owner.Health != null ? Owner.Health.Theme : null, Definition.Id, casterTeam);
            ring = null;

            int count = Physics.OverlapSphereNonAlloc(at, radius + 1f, OverlapBuffer, ~0, QueryTriggerInteraction.Ignore);
            caught.Clear();
            Vector3 from = at + Vector3.up * SightHeight;
            for (int i = 0; i < count; i++)
            {
                IDamageable target = OverlapBuffer[i] != null ? OverlapBuffer[i].GetComponentInParent<IDamageable>() : null;
                if (target == null || target is IStructure || !caught.Add(target))
                    continue;
                if (FriendlyFire.IsSelfOrTeammate(casterActor, target.ActorNumber, casterTeam, target.TeamId))
                    continue;
                Vector3 bodyAt = ((Component)target).transform.position;
                if (!FuseRule.Catches(at, bodyAt, radius))
                    continue;
                Vector3 to = new Vector3(bodyAt.x, from.y, bodyAt.z) - from;
                if (to.sqrMagnitude > 0.0001f && Physics.Raycast(from, to.normalized, to.magnitude, buildingMask, QueryTriggerInteraction.Ignore))
                    continue;

                target.ApplyDamage(PlacedEffects.FuseBlast(damage, casterActor, casterTeam, bodyAt, Definition.Id, placedMs));
                // A player's IDamageable (PlayerHealth) is not its IStatusReceiver: the statuses live on PlayerStatusEffects beside it.
                IStatusReceiver receiver = ((Component)target).GetComponentInParent<IStatusReceiver>();
                if (receiver == null)
                    continue;
                receiver.ApplyStatus(new StatusEffectSpec { kind = StatusKind.Stun, duration = stunSeconds, abilityId = Definition.Id, effectPlacedMs = placedMs }, casterActor);
                receiver.ApplyStatus(BurnStackRule.OneStack(Definition.Id, placedMs), casterActor);
            }
        }

        public override string ShopStatsText() =>
            ShopNumberFormat.Lines($"Explodes {ShopNumberFormat.Compact(fuseSeconds)}s after the cast · {ShopNumberFormat.Compact(radius)}m",
                                   $"{ShopNumberFormat.Compact(damage)} damage and a {ShopNumberFormat.Compact(stunSeconds)}s stun");
    }
}
