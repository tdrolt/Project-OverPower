using System.Collections.Generic;
using UnityEngine;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.UI;

namespace Overpower.Abilities
{
    /// <summary>
    /// One of Firebob's flame walls on this client: its fire (a FirePatch strip) and the crossings it catches. Each frame it looks for
    /// bodies over its strip; a body that steps in (FlameWallRule.Entered) gets the slow and one burn stack, standing in it adds nothing
    /// more, stepping out and back in is a new crossing. Bob and his team are never caught. Lives on its own object, so it outlasts Bob.
    /// </summary>
    public sealed class FlameWall : MonoBehaviour
    {
        // Not a design number: how many colliders one look over the wall considers (every player plus some).
        private const int MaxOverlapColliders = 24;
        private static readonly Collider[] OverlapBuffer = new Collider[MaxOverlapColliders];

        // Not a design number: the look covers a standing body from its feet up.
        private const float BodyHeight = 2f;

        private readonly HashSet<IDamageable> inside = new HashSet<IDamageable>();
        private readonly HashSet<IDamageable> insideNow = new HashSet<IDamageable>();
        private readonly HashSet<IDamageable> seen = new HashSet<IDamageable>();

        private int abilityId;
        private int ownerActor;
        private int ownerTeam;
        private Vector3 along;
        private float length;
        private float thickness;
        private float endsAt;
        private float slow;
        private float slowSeconds;
        private int placedMs;

        public static FlameWall Light(UiTheme theme, int abilityId, int ownerActor, int ownerTeam, Vector3 centre, Vector3 along,
                                      float length, float thickness, float seconds, float slow, float slowSeconds, int placedMs)
        {
            if (seconds <= 0f)
                return null;

            var go = new GameObject("Flame Wall");
            go.transform.position = centre;
            FlameWall wall = go.AddComponent<FlameWall>();
            wall.abilityId = abilityId;
            wall.ownerActor = ownerActor;
            wall.ownerTeam = ownerTeam;
            wall.along = new Vector3(along.x, 0f, along.z).normalized;
            wall.length = length;
            wall.thickness = thickness;
            wall.endsAt = Time.time + seconds;
            wall.slow = slow;
            wall.slowSeconds = slowSeconds;
            wall.placedMs = placedMs;

            ArenaLook look = theme != null ? theme.arenaLook : null;
            FirePatch.Take(theme, abilityId, ownerTeam, centre, wall.along, thickness * 0.5f, length,
                           look != null ? look.flameWallFlameDensity : 1f, seconds);
            if (look != null && look.flameWallSound != null && AudioManager.Instance != null)
                AudioManager.Instance.Play3D(look.flameWallSound, centre);
            return wall;
        }

        private void Update()
        {
            if (Time.time >= endsAt)
            {
                Destroy(gameObject);
                return;
            }
            CatchCrossings();
        }

        private void CatchCrossings()
        {
            Vector3 centre = transform.position;
            Quaternion facing = Quaternion.LookRotation(Vector3.Cross(along, Vector3.up), Vector3.up);
            var halfExtents = new Vector3(length * 0.5f, BodyHeight * 0.5f, thickness * 0.5f);
            int count = Physics.OverlapBoxNonAlloc(centre + Vector3.up * (BodyHeight * 0.5f), halfExtents, OverlapBuffer, facing, ~0,
                                                   QueryTriggerInteraction.Ignore);
            insideNow.Clear();
            seen.Clear();
            for (int i = 0; i < count; i++)
            {
                Collider collider = OverlapBuffer[i];
                IDamageable target = collider != null ? collider.GetComponentInParent<IDamageable>() : null;
                if (target == null || !seen.Add(target) || target is IStructure)
                    continue;
                if (FriendlyFire.IsSelfOrTeammate(ownerActor, target.ActorNumber, ownerTeam, target.TeamId))
                    continue;
                Vector3 bodyAt = ((Component)target).transform.position;
                bool isInside = FlameWallRule.Inside(centre, along, length, thickness, bodyAt);
                if (isInside)
                    insideNow.Add(target);
                if (FlameWallRule.Entered(inside.Contains(target), isInside))
                    Catch(target);
            }
            inside.Clear();
            inside.UnionWith(insideNow);
        }

        private void Catch(IDamageable target)
        {
            // A player's IDamageable (PlayerHealth) is not its IStatusReceiver: the statuses live on PlayerStatusEffects beside it.
            IStatusReceiver receiver = ((Component)target).GetComponentInParent<IStatusReceiver>();
            if (receiver == null)
                return;
            receiver.ApplyStatus(PlacedEffects.PlacedSlow(slowSeconds, slow, abilityId, placedMs), ownerActor);
            receiver.ApplyStatus(BurnStackRule.OneStack(abilityId, placedMs), ownerActor);
        }
    }
}
