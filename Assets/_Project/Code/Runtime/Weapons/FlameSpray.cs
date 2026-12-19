using System.Collections.Generic;
using UnityEngine;
using Overpower.Abilities;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.Data;
using Overpower.Match;
using Overpower.Net;
using Overpower.UI;
using Overpower.Vision;

namespace Overpower.Weapons
{
    /// <summary>
    /// Firebob's flamethrower: a weapon whose every shot (WeaponDefinition.SprayConeDegrees above 0) is one pulse of fire over a cone from
    /// the holder, hitting every enemy in it for the shot's Damage and adding one of his burn stacks on first contact and then every Spray
    /// Stack Every seconds. Held fire sends a pulse each Fire Interval through the ordinary fire RPC, so heat, the overheat lock, stuns and
    /// OverPower's buff all work as for any gun.
    /// RUNS ON EVERY CLIENT for the holder's body, like the Flame ability it grew from: the cone is measured from the body's CURRENT root
    /// and facing (the spray follows the aim, never the press), walls and cover block it from the safe muzzle, and the victim's own client
    /// decides whether the hit lands (ApplyDamage and ApplyStatus are owner-guarded).
    /// The cone drawn is the Flame ability's (the weapon's Projectile Prefab, a FlameConeVisual), kept lit while pulses keep coming.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FlameSpray : MonoBehaviour
    {
        private const int MaxOverlapColliders = 16;
        private static readonly Collider[] OverlapBuffer = new Collider[MaxOverlapColliders];

        // How much longer than one Fire Interval the cone stays lit after a pulse, so a held trigger reads as one unbroken spray.
        private const float LitIntervals = 1.6f;

        private readonly HashSet<IDamageable> seenThisPulse = new HashSet<IDamageable>();
        private readonly HashSet<IDamageable> noneHit = new HashSet<IDamageable>();
        private readonly List<ConeCandidate> candidates = new List<ConeCandidate>();
        private readonly Dictionary<IDamageable, float> lastStackAt = new Dictionary<IDamageable, float>();

        private WeaponFiring firing;
        private Photon.Pun.PhotonView body;
        private UiTheme theme;
        private int buildingMask;
        private FlameConeVisual cone;
        private GameObject conePrefab;
        private float litUntil = float.NegativeInfinity;
        private float range;
        private float angle;

        /// <summary>One pulse of the holder's spray on this client. WeaponFiring.Spawn calls it for a spray weapon instead of spawning a
        /// projectile.</summary>
        public static void Pulse(WeaponFiring firing, UiTheme theme, WeaponDefinition weapon, ProjectileContext shot)
        {
            if (!firing.TryGetComponent(out FlameSpray spray))
            {
                spray = firing.gameObject.AddComponent<FlameSpray>();
                spray.firing = firing;
                spray.body = firing.GetComponent<Photon.Pun.PhotonView>();
                spray.buildingMask = LayerMask.GetMask("Building");
            }
            spray.theme = theme;
            spray.Fire(weapon, shot);
        }

        private void Fire(WeaponDefinition weapon, ProjectileContext shot)
        {
            range = shot.MaxRange;
            angle = weapon.SprayConeDegrees;
            Vector3 apex = transform.position;
            Vector3 forward = transform.forward;
            Vector3 muzzle = firing.SafeMuzzlePosition;

            ShowCone(weapon, shot.ShooterTeamId);

            int count = Physics.OverlapSphereNonAlloc(apex, range, OverlapBuffer, ~0, QueryTriggerInteraction.Ignore);
            seenThisPulse.Clear();
            candidates.Clear();
            for (int i = 0; i < count; i++)
            {
                Collider collider = OverlapBuffer[i];
                IDamageable candidate = collider != null ? collider.GetComponentInParent<IDamageable>() : null;
                if (candidate == null || !seenThisPulse.Add(candidate))
                    continue;
                candidates.Add(new ConeCandidate(candidate, collider.transform.position));
            }

            float now = Time.time;
            List<ConeCandidate> inCone = ConeFilter.SelectCandidates(candidates, apex, forward, range, angle,
                                                                       shot.ShooterActorNumber, shot.ShooterTeamId, noneHit);
            bool hurt = false, blocked = false;
            foreach (ConeCandidate target in inCone)
            {
                if (Blocked(muzzle, target.Position))
                {
                    blocked = true;
                    continue;
                }
                if (!(target.Target is IStructure)) hurt = true;

                Vector3 spray = target.Position - apex;
                spray.y = 0f;
                target.Target.ApplyDamage(new DamageInfo(shot.Damage, shot.ShooterActorNumber, shot.ShooterTeamId, weapon.Id,
                                                         DamageSource.Projectile, false, target.Position, shotDirection: spray.normalized));

                float last = lastStackAt.TryGetValue(target.Target, out float at) ? at : float.NegativeInfinity;
                if (BurnStackRule.StackDue(last, now, weapon.SprayStackEverySeconds))
                {
                    lastStackAt[target.Target] = now;
                    // A player's IDamageable (PlayerHealth) is not its IStatusReceiver: the statuses live on PlayerStatusEffects beside it.
                    IStatusReceiver receiver = (target.Target as Component)?.GetComponentInParent<IStatusReceiver>();
                    receiver?.ApplyStatus(BurnStackRule.OneStack(-1), shot.ShooterActorNumber);
                }
            }
            ShotOutcomes.Report(shot.ShooterActorNumber, ShotOutcomes.Of(hurt, blocked), false, 0f, shot.ShotNumber);
        }

        private bool Blocked(Vector3 muzzle, Vector3 target)
        {
            Vector3 delta = target - muzzle;
            float distance = delta.magnitude;
            return distance > 0.0001f && Physics.Raycast(muzzle, delta / distance, distance, buildingMask, QueryTriggerInteraction.Ignore);
        }

        private void ShowCone(WeaponDefinition weapon, int team)
        {
            litUntil = Time.time + weapon.FireInterval * LitIntervals;
            if (weapon.ProjectilePrefab != conePrefab)
            {
                if (cone != null)
                    Destroy(cone.gameObject);
                cone = null;
                conePrefab = weapon.ProjectilePrefab;
            }
            if (cone == null)
            {
                FlameConeVisual template = conePrefab != null ? conePrefab.GetComponent<FlameConeVisual>() : null;
                if (template == null)
                    return;
                // Unparented, as the Flame ability's: the body's hierarchy moves to the DeadPlayer layer on death.
                cone = Instantiate(template);
                cone.name = "Flamethrower Spray";
                cone.gameObject.SetActive(false);
            }
            if (cone.gameObject.activeSelf)
                return;

            Color fire = theme != null ? LookColours.For(LookFamily.Fire, team, theme) : new Color(1f, 0.45f, 0.1f);
            Color outline = theme != null ? LookColours.Accent(team, theme, fire) : fire;
            cone.Configure(range, angle, fire, outline, BodyRole.IsLocalHuman(body));
            cone.ConfigureFire(range, angle, theme, -1, team);
            cone.gameObject.SetActive(true);
            VisibleWhenSeen gate = VisibleWhenSeen.AttachToCaster(cone.gameObject, body);
            if (gate != null)
                gate.SetCone(range, angle);
            Place();
        }

        private void LateUpdate()
        {
            if (cone == null || !cone.gameObject.activeSelf)
                return;
            if (Time.time > litUntil)
            {
                cone.gameObject.SetActive(false);
                return;
            }
            Place();
        }

        private void Place() => cone.Place(transform.position, transform.forward, firing.MuzzlePosition);

        private void OnDisable()
        {
            if (cone != null)
                cone.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (cone != null)
                Destroy(cone.gameObject);
        }
    }
}
