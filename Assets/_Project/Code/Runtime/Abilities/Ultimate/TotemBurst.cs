using System.Collections.Generic;
using UnityEngine;
using Overpower.Combat;
using Overpower.UI;

namespace Overpower.Abilities
{
    /// <summary>The numbers of one cast of Tobias's ultimate, handed over from TotemBurstAbility (their one home).</summary>
    public struct TotemBurstNumbers
    {
        public int PillarCount;
        public float PillarLength;
        public float PillarHalfWidth;
        public float PillarDegreesPerSecond;
        public float FireSeconds;
        public float DamagePerTouch;
        public float TouchesPerSecond;
        public float EarthRadius;
        public float ThrowSeconds;
        public float IceRadius;
        public float IceReduction;
        public float IceSeconds;
    }

    /// <summary>
    /// What Tobias's ultimate does round his element totem on this client (card B8). Fire: the pillars spin for Fire Seconds and hurt each
    /// enemy they sweep at most Touches Per Second. Earth: enemies near it are thrown up (a stun of Throw Seconds) once. Ice: allies near
    /// it take Ice Reduction less damage while they stand in the ward, for Ice Seconds. Every client runs it from the cast round the same
    /// centre; damage and statuses act only on the victim's own client, the reduction only on the ally's own (owner-guarded). Like the
    /// totem's aura, walls do not stop it. Outlives his death; ends by its time.
    /// </summary>
    public sealed class TotemBurst : MonoBehaviour
    {
        // Not a design number: the aura looks this far above its floor for a body.
        private const float BodyHeight = 2f;
        // Not a design number: how often the ward looks for allies.
        private const float WardTickSeconds = 0.1f;

        private const int MaxOverlapColliders = 32;
        private static readonly Collider[] OverlapBuffer = new Collider[MaxOverlapColliders];

        private readonly HashSet<IDamageable> seen = new HashSet<IDamageable>();
        private readonly Dictionary<IDamageable, float> lastTouch = new Dictionary<IDamageable, float>();
        private readonly HashSet<PlayerStatusEffects> warded = new HashSet<PlayerStatusEffects>();
        private readonly List<PlayerStatusEffects> leaving = new List<PlayerStatusEffects>();

        private TotemElement element;
        private TotemBurstNumbers numbers;
        private int casterActor;
        private int casterTeam;
        private int abilityId;
        private int castMs;
        private float startedAt;
        private float endsAt;
        private float nextWardTick;
        private TotemBurstView view;

        public TotemElement Element => element;
        public Vector3 Centre => transform.position;
        public float Elapsed => Time.time - startedAt;
        public float SecondsLeft => Mathf.Max(0f, endsAt - Time.time);
        public TotemBurstNumbers Numbers => numbers;
        public int CasterTeam => casterTeam;

        /// <summary>Raised on this client for each ally the ward takes in (true) or lets go (false): the view's shell on them.</summary>
        public event System.Action<Transform, bool> WardChanged;

        /// <summary>Starts the ultimate of <paramref name="element"/> round <paramref name="centre"/>, <paramref name="secondsLate"/> after
        /// it was cast.</summary>
        public static TotemBurst Begin(UiTheme theme, TotemElement element, Vector3 centre, TotemBurstNumbers numbers, int casterActor,
                                       int casterTeam, int abilityId, int castMs, float secondsLate)
        {
            float length = TotemUltimateRule.HoldSeconds(element, numbers.FireSeconds, numbers.ThrowSeconds, numbers.IceSeconds);
            if (length <= 0f)
                return null;
            var go = new GameObject("Totem Burst (" + element + ")");
            go.transform.position = centre;
            TotemBurst burst = go.AddComponent<TotemBurst>();
            burst.element = element;
            burst.numbers = numbers;
            burst.casterActor = casterActor;
            burst.casterTeam = casterTeam;
            burst.abilityId = abilityId;
            burst.castMs = castMs;
            burst.startedAt = Time.time - secondsLate;
            burst.endsAt = burst.startedAt + length;
            burst.view = TotemBurstView.Build(burst, theme);
            if (element == TotemElement.Earth)
                burst.ThrowUp();
            return burst;
        }

        private void Update()
        {
            float now = Time.time;
            if (now >= endsAt)
            {
                End();
                return;
            }
            if (element == TotemElement.Fire)
                SweepPillars(now);
            else if (element == TotemElement.Ice && now >= nextWardTick)
            {
                nextWardTick = now + WardTickSeconds;
                HoldWard();
            }
        }

        private void End()
        {
            ReleaseWard();
            if (view != null)
                view.End();
            Destroy(gameObject);
        }

        private void OnDestroy() => ReleaseWard();

        /// <summary>The bodies this client sees within <paramref name="reach"/> of the centre, once each, alive and not a structure.</summary>
        private int Bodies(float reach)
        {
            Vector3 centre = transform.position;
            int count = Physics.OverlapCapsuleNonAlloc(centre, centre + Vector3.up * BodyHeight, reach, OverlapBuffer, ~0, QueryTriggerInteraction.Ignore);
            seen.Clear();
            int kept = 0;
            for (int i = 0; i < count; i++)
            {
                IDamageable target = OverlapBuffer[i] != null ? OverlapBuffer[i].GetComponentInParent<IDamageable>() : null;
                if (target == null || target is IStructure || !target.IsAlive || !seen.Add(target))
                    continue;
                OverlapBuffer[kept++] = OverlapBuffer[i];
            }
            return kept;
        }

        private bool IsAlly(IDamageable target) => FriendlyFire.IsSelfOrTeammate(casterActor, target.ActorNumber, casterTeam, target.TeamId);

        // ---- Fire ----------------------------------------------------------------------------------------

        private void SweepPillars(float now)
        {
            Vector3 centre = transform.position;
            int count = Bodies(numbers.PillarLength + numbers.PillarHalfWidth);
            float elapsed = now - startedAt;
            for (int i = 0; i < count; i++)
            {
                IDamageable target = OverlapBuffer[i].GetComponentInParent<IDamageable>();
                if (IsAlly(target))
                    continue;
                Vector3 bodyAt = ((Component)target).transform.position;
                if (!Swept(centre, bodyAt, elapsed))
                    continue;
                float last = lastTouch.TryGetValue(target, out float at) ? at : float.NegativeInfinity;
                if (!TotemUltimateRule.TouchReady(last, now, numbers.TouchesPerSecond))
                    continue;
                lastTouch[target] = now;
                target.ApplyDamage(PlacedEffects.TotemPillar(numbers.DamagePerTouch, casterActor, casterTeam, bodyAt, abilityId, castMs));
            }
        }

        private bool Swept(Vector3 centre, Vector3 bodyAt, float elapsed)
        {
            for (int p = 0; p < numbers.PillarCount; p++)
            {
                float degrees = TotemUltimateRule.PillarDegrees(p, numbers.PillarCount, elapsed, numbers.PillarDegreesPerSecond);
                if (TotemUltimateRule.PillarTouches(centre, bodyAt, degrees, numbers.PillarLength, numbers.PillarHalfWidth))
                    return true;
            }
            return false;
        }

        // ---- Earth ---------------------------------------------------------------------------------------

        private void ThrowUp()
        {
            Vector3 centre = transform.position;
            int count = Bodies(numbers.EarthRadius);
            for (int i = 0; i < count; i++)
            {
                IDamageable target = OverlapBuffer[i].GetComponentInParent<IDamageable>();
                Transform body = ((Component)target).transform;
                if (!TotemAuraRule.Inside(centre, body.position, numbers.EarthRadius) || IsAlly(target))
                    continue;
                // A player's IDamageable (PlayerHealth) is not its IStatusReceiver: the statuses live on PlayerStatusEffects beside it.
                IStatusReceiver receiver = body.GetComponentInParent<IStatusReceiver>();
                receiver?.ApplyStatus(PlacedEffects.TotemThrow(numbers.ThrowSeconds, abilityId, castMs), casterActor);
                if (view != null)
                    view.Thrown(body, numbers.ThrowSeconds);
            }
        }

        // ---- Ice -----------------------------------------------------------------------------------------

        private void HoldWard()
        {
            Vector3 centre = transform.position;
            int count = Bodies(numbers.IceRadius);
            leaving.Clear();
            leaving.AddRange(warded);
            for (int i = 0; i < count; i++)
            {
                IDamageable target = OverlapBuffer[i].GetComponentInParent<IDamageable>();
                Transform body = ((Component)target).transform;
                if (!TotemAuraRule.Inside(centre, body.position, numbers.IceRadius) || !IsAlly(target))
                    continue;
                PlayerStatusEffects status = body.GetComponentInParent<PlayerStatusEffects>();
                if (status == null)
                    continue;
                leaving.Remove(status);
                if (!warded.Add(status))
                    continue;
                status.AddDamageReduction(this, numbers.IceReduction);
                WardChanged?.Invoke(status.transform, true);
            }
            foreach (PlayerStatusEffects gone in leaving)
                LetGo(gone);
        }

        private void LetGo(PlayerStatusEffects status)
        {
            warded.Remove(status);
            if (status == null)
                return;
            status.RemoveDamageReduction(this);
            WardChanged?.Invoke(status.transform, false);
        }

        private void ReleaseWard()
        {
            if (warded.Count == 0)
                return;
            leaving.Clear();
            leaving.AddRange(warded);
            foreach (PlayerStatusEffects status in leaving)
                LetGo(status);
        }
    }
}
