using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using Overpower.Combat;
using Overpower.Vision;

namespace Overpower.Abilities
{
    /// <summary>
    /// Lazer Larry's Trap (card B3): a Mine that holds instead of blowing up. Tossed by MineAbility like a mine; arms after Arm
    /// Delay Seconds; the first enemy whose body comes within Trigger Radius is Held for Hold Seconds (cannot move or use movement
    /// abilities) and shown to Larry's team for Reveal Seconds. The snap is the mine's own RPC_Detonate, sent with the caught body's
    /// position: the victim's own client holds it (statuses are victim-side), and every client finds the same body nearest that
    /// spot for the reveal and the jaws (TrapView). The jaws stay closed through the hold, so Destroy Delay Seconds must outlast it.
    /// Damage, Slow and Explosion Radius on the Mine part are unused.
    /// </summary>
    public sealed class Trap : Mine
    {
        [Header("Hold (Lazer Larry)")]
        [SerializeField, Min(0f), Tooltip("How long the trap holds the enemy it catches, in seconds: they cannot walk or use a movement " +
                 "ability, but can still aim, shoot and use their other abilities. Tudor's number: 1.5. Shortened by anything that " +
                 "shortens statuses (Tenacity).")]
        private float holdSeconds = 1.5f;

        [SerializeField, Min(0f), Tooltip("How long the caught enemy stays shown to Larry's whole team, through walls and fog, in seconds.")]
        private float revealSeconds = 3f;

        [SerializeField, Min(0f), Tooltip("How close an enemy must be to see an armed trap, in metres. Further away it is invisible to " +
                 "them; Larry's own team always sees a faded ghost of it.")]
        private float enemySeeRadius = 3f;

        [SerializeField, Min(0.1f), Tooltip("How close to where the trap snapped a body must be to be the one it holds, in metres. " +
                 "Only the nearest body is held.")]
        private float catchRadius = 0.8f;

        public float HoldSeconds => holdSeconds;
        public float EnemySeeRadius => enemySeeRadius;

        /// <summary>Every client: the body the trap closed on (null before the snap, or when nobody was found).</summary>
        public PhotonView HeldBody { get; private set; }

        /// <summary>Every client: where and when (Time.time) the trap snapped; SnappedAt is negative before.</summary>
        public Vector3 SnapPoint { get; private set; }
        public float SnappedAt { get; private set; } = -1f;

        protected override Vector3 DetonationPoint(List<IDamageable> targets)
        {
            var points = new List<Vector3>(targets.Count);
            foreach (IDamageable target in targets)
                points.Add(((Component)target).transform.position);
            int nearest = TrapRule.NearestWithin(points, transform.position, float.MaxValue);
            return nearest >= 0 ? points[nearest] : transform.position;
        }

        protected override int ApplyBlast(Vector3 at)
        {
            List<IDamageable> around = OverlapDamageables(at, catchRadius);
            SnapPoint = at;
            SnappedAt = Time.time;
            HeldBody = CaughtBody(around, at);

            int held = HoldIfThisClientRunsIt(around, at);

            TeamSight sight = TeamSight.Local;
            if (HeldBody != null && sight != null && sight.IsFriendlyTeam(OwnerTeam))
                sight.Reveal(HeldBody, revealSeconds);
            return held;
        }

        /// <summary>The victim's own client (or the host for a bot) holds the one body nearest the snap.</summary>
        private int HoldIfThisClientRunsIt(List<IDamageable> around, Vector3 at)
        {
            List<IDamageable> mine = MineTargeting.SelectTargets(around, OwnerActor, OwnerTeam);
            var points = new List<Vector3>(mine.Count);
            foreach (IDamageable target in mine)
                points.Add(((Component)target).transform.position);
            int nearest = TrapRule.NearestWithin(points, at, catchRadius);
            if (nearest < 0)
                return 0;
            // A player's IDamageable (PlayerHealth) is not its IStatusReceiver: the statuses live on PlayerStatusEffects beside it.
            IStatusReceiver receiver = ((Component)mine[nearest]).GetComponentInParent<IStatusReceiver>();
            receiver?.ApplyStatus(PlacedEffects.PlacedHold(holdSeconds, AbilityId, PlacedServerTimestampMs), OwnerActor);
            return 1;
        }

        /// <summary>Every client: the enemy body nearest the snap, whichever client runs it.</summary>
        private PhotonView CaughtBody(List<IDamageable> around, Vector3 at)
        {
            var points = new List<Vector3>(around.Count);
            var views = new List<PhotonView>(around.Count);
            foreach (IDamageable candidate in around)
            {
                if (candidate is IStructure || FriendlyFire.IsSelfOrTeammate(OwnerActor, candidate.ActorNumber, OwnerTeam, candidate.TeamId))
                    continue;
                PhotonView view = ((Component)candidate).GetComponentInParent<PhotonView>();
                if (view == null || view.Owner == null)
                    continue; // a practice dummy: held, but nobody to reveal
                points.Add(view.transform.position);
                views.Add(view);
            }
            int nearest = TrapRule.NearestWithin(points, at, catchRadius);
            return nearest >= 0 ? views[nearest] : null;
        }

        /// <summary>The jaws stay on screen, closed on the body, until the hold is over (TrapView fades them).</summary>
        protected override void HideVisual() { }
    }
}
