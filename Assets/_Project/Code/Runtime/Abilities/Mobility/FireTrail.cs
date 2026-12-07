using System.Collections.Generic;
using UnityEngine;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.UI;

namespace Overpower.Abilities
{
    /// <summary>
    /// One cast of Firebob's fire trail on this client: while it follows him it drops a piece of fire every Piece Spacing he runs
    /// (FireTrailRule.DropsPiece), each burning Piece Seconds where it fell; every Tick Seconds an enemy standing in any live piece takes
    /// the damage a second for that tick and, on first contact and then every Stack Every seconds, one burn stack. Victim-side like all
    /// damage. Lives on its own object so the fire on the floor outlasts Bob; it goes once he has stopped and the last piece is out.
    /// </summary>
    public sealed class FireTrail : MonoBehaviour
    {
        private const int MaxOverlapColliders = 16;
        private static readonly Collider[] OverlapBuffer = new Collider[MaxOverlapColliders];

        // Not a design number: a piece burns a standing body from its feet up.
        private const float BodyHeight = 2f;

        private struct Piece
        {
            public Vector3 Position;
            public float DroppedAt;
        }

        private readonly List<Piece> pieces = new List<Piece>();
        private readonly HashSet<IDamageable> near = new HashSet<IDamageable>();
        private readonly Dictionary<IDamageable, float> lastStackAt = new Dictionary<IDamageable, float>();

        private UiTheme theme;
        private Transform follow;
        private float followUntil;
        private int abilityId;
        private int ownerActor;
        private int ownerTeam;
        private float pieceSeconds;
        private float damagePerSecond;
        private float radius;
        private float spacing;
        private float stackEvery;
        private float tickSeconds;
        private int placedMs;
        private float nextTickAt;
        private bool droppedAny;
        private Vector3 lastDrop;

        public static FireTrail Begin(UiTheme theme, Transform follow, int abilityId, int ownerActor, int ownerTeam, float activeSeconds,
                                      float pieceSeconds, float damagePerSecond, float radius, float spacing, float stackEvery,
                                      float tickSeconds, int placedMs)
        {
            var go = new GameObject("Fire Trail");
            FireTrail trail = go.AddComponent<FireTrail>();
            trail.theme = theme;
            trail.follow = follow;
            trail.followUntil = Time.time + Mathf.Max(0f, activeSeconds);
            trail.abilityId = abilityId;
            trail.ownerActor = ownerActor;
            trail.ownerTeam = ownerTeam;
            trail.pieceSeconds = pieceSeconds;
            trail.damagePerSecond = damagePerSecond;
            trail.radius = radius;
            trail.spacing = spacing;
            trail.stackEvery = stackEvery;
            trail.tickSeconds = tickSeconds;
            trail.placedMs = placedMs;
            trail.nextTickAt = Time.time;
            return trail;
        }

        /// <summary>No more fire is dropped; what is on the floor burns on.</summary>
        public void StopFollowing() => follow = null;

        private void Update()
        {
            float now = Time.time;
            if (follow != null && now < followUntil)
                DropIfDue(now);
            else
                follow = null;

            for (int i = pieces.Count - 1; i >= 0; i--)
                if (!FireTrailRule.PieceBurns(pieces[i].DroppedAt, now, pieceSeconds))
                    pieces.RemoveAt(i);

            if (follow == null && pieces.Count == 0)
            {
                Destroy(gameObject);
                return;
            }

            if (now >= nextTickAt)
            {
                nextTickAt = now + tickSeconds;
                BurnStanding(now);
            }
        }

        private void DropIfDue(float now)
        {
            Vector3 here = follow.position;
            if (!FireTrailRule.DropsPiece(droppedAny, lastDrop, here, spacing))
                return;
            droppedAny = true;
            lastDrop = here;
            Vector3 floor = here;
            if (GroundSnap.TryFindGroundY(here + Vector3.up, out float y))
                floor.y = y;
            pieces.Add(new Piece { Position = floor, DroppedAt = now });
            ArenaLook look = theme != null ? theme.arenaLook : null;
            FirePatch.Take(theme, abilityId, ownerTeam, floor, follow.forward, radius, 0f, look != null ? look.fireTrailFlameDensity : 1f, pieceSeconds);
        }

        private void BurnStanding(float now)
        {
            near.Clear();
            foreach (Piece piece in pieces)
            {
                int count = Physics.OverlapCapsuleNonAlloc(piece.Position, piece.Position + Vector3.up * BodyHeight, radius, OverlapBuffer, ~0,
                                                           QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    IDamageable target = OverlapBuffer[i] != null ? OverlapBuffer[i].GetComponentInParent<IDamageable>() : null;
                    if (target != null && !(target is IStructure) && !FriendlyFire.IsSelfOrTeammate(ownerActor, target.ActorNumber, ownerTeam, target.TeamId))
                        near.Add(target);
                }
            }

            foreach (IDamageable target in near)
            {
                Component body = (Component)target;
                // A body is in the fire once its own edge touches it, like on the Rocket's burning ground.
                float reach = radius + (body.TryGetComponent(out CapsuleCollider capsule) ? capsule.radius * body.transform.lossyScale.x : 0f);
                if (!StandsInAnyPiece(body.transform.position, reach))
                    continue;
                Vector3 bodyAt = body.transform.position;
                target.ApplyDamage(PlacedEffects.TrailBurn(damagePerSecond * tickSeconds, ownerActor, ownerTeam, bodyAt, abilityId, placedMs));
                float last = lastStackAt.TryGetValue(target, out float at) ? at : float.NegativeInfinity;
                if (BurnStackRule.StackDue(last, now, stackEvery))
                {
                    lastStackAt[target] = now;
                    // A player's IDamageable (PlayerHealth) is not its IStatusReceiver: the statuses live on PlayerStatusEffects beside it.
                    IStatusReceiver receiver = ((Component)target).GetComponentInParent<IStatusReceiver>();
                    receiver?.ApplyStatus(BurnStackRule.OneStack(abilityId, placedMs), ownerActor);
                }
            }
        }

        private bool StandsInAnyPiece(Vector3 bodyAt, float reach)
        {
            foreach (Piece piece in pieces)
                if (FireTrailRule.StandsIn(piece.Position, bodyAt, reach))
                    return true;
            return false;
        }
    }
}
