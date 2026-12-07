using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using Overpower.Combat;
using Overpower.UI;

namespace Overpower.Abilities
{
    /// <summary>
    /// One Sky beam on this client (SkyBeamAbility makes it on every client from the cast). Its clock is the server's, counted from
    /// the cast, so every screen burns at the same moments; its circle starts where it was placed and, after each steer, moves from
    /// where it was toward the cursor (SkyBeamRule.CentreAt). Each burn hurts every enemy body this client sees inside the circle;
    /// only each victim's own client acts on it. A plain object, not on Charlie: his death or a swap does not end it.
    /// </summary>
    public sealed class SkyBeam : MonoBehaviour
    {
        // Not a design number: how many colliders one burn considers (every player plus some).
        private const int MaxOverlapColliders = 32;
        private static readonly Collider[] OverlapBuffer = new Collider[MaxOverlapColliders];

        private readonly HashSet<IDamageable> caught = new HashSet<IDamageable>();

        private float radius, damagePerTick, tickSeconds, warnSeconds, steerSpeed, lingerSeconds;
        private int tickCount, casterActor, casterTeam, abilityId, castMs;
        private Vector3 steerFrom, steerTo;
        private int steerMs;
        private int ticksDone;
        private SkyBeamView view;

        /// <summary>Where the circle is now.</summary>
        public Vector3 Centre => SkyBeamRule.CentreAt(steerFrom, steerTo, steerSpeed, SecondsSince(steerMs));

        /// <summary>True until its last burn: it can still be steered.</summary>
        public bool Steerable => ticksDone < tickCount;

        public int TicksDone => ticksDone;

        public static SkyBeam Begin(SkyBeamAbility numbers, Vector3 point, int castMs, int casterActor, int casterTeam, int abilityId, UiTheme theme)
        {
            var go = new GameObject("Sky Beam");
            go.transform.position = point;
            SkyBeam beam = go.AddComponent<SkyBeam>();
            beam.radius = numbers.Radius;
            beam.damagePerTick = numbers.DamagePerTick;
            beam.tickCount = numbers.TickCount;
            beam.tickSeconds = numbers.TickSeconds;
            beam.warnSeconds = numbers.WarnSeconds;
            beam.steerSpeed = numbers.SteerSpeed;
            beam.lingerSeconds = numbers.LingerSeconds;
            beam.casterActor = casterActor;
            beam.casterTeam = casterTeam;
            beam.abilityId = abilityId;
            beam.castMs = castMs;
            beam.steerFrom = point;
            beam.steerTo = point;
            beam.steerMs = castMs;
            beam.view = SkyBeamView.Build(go, theme, abilityId, casterTeam, beam.radius, beam.warnSeconds);
            return beam;
        }

        /// <summary>A steer: from where the caster's own beam was, toward the cursor, from the server time it was sent.</summary>
        public void Steer(Vector3 from, Vector3 toward, int sentMs)
        {
            steerFrom = new Vector3(from.x, steerFrom.y, from.z);
            steerTo = toward;
            steerMs = sentMs;
        }

        /// <summary>The clock outside a room (the test range offline): real time, in ms.</summary>
        public static int OfflineMs() => Mathf.RoundToInt(Time.time * 1000f);

        private static int NowMs() => PhotonNetwork.InRoom ? PhotonNetwork.ServerTimestamp : OfflineMs();

        private static float SecondsSince(int ms) => unchecked(NowMs() - ms) / 1000f;

        private void Update()
        {
            float elapsed = SecondsSince(castMs);
            Vector3 centre = Centre;
            transform.position = centre;

            int due = SkyBeamRule.TicksDue(elapsed, warnSeconds, tickSeconds, tickCount);
            while (ticksDone < due)
            {
                ticksDone++;
                Burn(centre);
                if (view != null)
                    view.Tick(centre);
            }

            if (view != null)
                view.Show(elapsed, ticksDone, tickCount, tickSeconds, lingerSeconds);
            if (SkyBeamRule.Over(elapsed, warnSeconds, tickSeconds, tickCount, lingerSeconds))
                Destroy(gameObject);
        }

        private void Burn(Vector3 centre)
        {
            int count = Physics.OverlapSphereNonAlloc(centre, radius + 1.5f, OverlapBuffer, ~0, QueryTriggerInteraction.Ignore);
            caught.Clear();
            for (int i = 0; i < count; i++)
            {
                IDamageable target = OverlapBuffer[i] != null ? OverlapBuffer[i].GetComponentInParent<IDamageable>() : null;
                if (target == null || target is IStructure || !caught.Add(target))
                    continue;
                if (FriendlyFire.IsSelfOrTeammate(casterActor, target.ActorNumber, casterTeam, target.TeamId))
                    continue;
                Vector3 bodyAt = ((Component)target).transform.position;
                if (!FuseRule.Catches(centre, bodyAt, radius))
                    continue;
                target.ApplyDamage(PlacedEffects.SkyBeamBurn(damagePerTick, casterActor, casterTeam, bodyAt, abilityId, castMs));
            }
        }
    }
}
