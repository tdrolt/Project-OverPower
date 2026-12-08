using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.Match;
using Overpower.UI;
using Overpower.Vision;
using Overpower.Weapons;

namespace Overpower.Abilities
{
    /// <summary>
    /// Lazer Larry's ultimate, the Lazer Lance (LazerLanceRule): the press spends the meter and starts a cast of Cast Seconds in which he cannot
    /// move, turn, shoot or use another ability, while a warning strip shows everyone (through the fog too) the path; then one beam Beam Length
    /// long and Beam Width wide passes through walls and hits every enemy on it once. A stun or death during the cast cancels it.
    /// The press carries the gun's position and the aim; the fire phase carries the same two back, so every client builds the same hit box
    /// from them. Damage is victim-side: each client offers it to every body it finds in the box, and only that body's own client takes it.
    /// </summary>
    public sealed class LazerLanceAbility : AbilityModule
    {
        [Header("Beam")]
        [SerializeField, Min(0f), Tooltip("Damage to every enemy the beam touches, once. Armour and shields apply as for any damage.")]
        private float damage = 69f;

        [SerializeField, Min(0.1f), Tooltip("How far the beam reaches from Larry's gun, in metres. It passes through walls, Cover and players.")]
        private float beamLength = 40f;

        [SerializeField, Min(0.05f), Tooltip("How wide the beam is, in metres: an enemy any part of whom is inside this strip is hit. The warning " +
                 "strip and the drawn beam are exactly this wide.")]
        private float beamWidth = 2f;

        [SerializeField, Tooltip("Which layers hold the bodies the beam can hit. Walls never stop it, whatever is ticked here.")]
        private LayerMask hitMask = ~0;

        [Header("Cast")]
        [SerializeField, Min(0f), Tooltip("Seconds from the press to the beam firing. Meanwhile Larry stands still and cannot turn, shoot or use " +
                 "another ability, and everyone sees the warning strip. A stun or his death cancels it, and the meter stays spent.")]
        private float castSeconds = 1.5f;

        [Header("Visuals")]
        [SerializeField, Tooltip("The drawn beam (Lazer Lance Beam: the Raybeam's sheath, white-hot core and team outline in this ability's " +
                 "colour), laid along the whole length as it fires.")]
        private GameObject beamVfx;

        [SerializeField, Tooltip("The flash on each enemy the beam hits, shown where your team can see them.")]
        private GameObject hitVfx;

        // Not a tuning value: nine players with a couple of colliders each, plus the walls and floor the box overlaps, fit.
        private const int MaxContacts = 64;
        private const byte PhaseCast = 0, PhaseFire = 1, PhaseCancel = 2; // 0 is always the press (CastEvent.Phase)

        private readonly Collider[] contacts = new Collider[MaxContacts];
        private readonly HashSet<IDamageable> struck = new HashSet<IDamageable>();
        private readonly List<IDamageable> targets = new List<IDamageable>(9);
        private readonly Vector3[] lineFrom = new Vector3[1], lineTo = new Vector3[1];

        private bool casting; // owner only
        private float castStartedAt;
        private CastPayload locked;

        // Every client: the warning, the charge at the gun, the drawn beam.
        private LanceWarningView warning;
        private bool warningBuilt;
        private RaybeamChargeView charge;
        private bool chargeBuilt;
        private GameObject beam;
        private Coroutine beamRoutine;

        protected override void OnValidate()
        {
            base.OnValidate();
            damage = Mathf.Max(0f, damage);
            beamLength = Mathf.Max(0.1f, beamLength);
            beamWidth = Mathf.Max(0.05f, beamWidth);
            castSeconds = Mathf.Max(0f, castSeconds);
        }

        // The meter alone gates the press (IsReady) and TryBuildCast spends it.
        protected override bool SpendsChargeOnCast => false;

        public override bool IsReady => LazerLanceRule.IsReady(Owner.UltimateCharge != null && Owner.UltimateCharge.IsFull, casting);

        public override bool LocksCaster => LazerLanceRule.LocksCaster(casting);

        public override bool IsActive => casting || (warning != null && warning.Running) || beamRoutine != null;

        private void OnDestroy()
        {
            ReleaseCaster();
            if (warning != null)
                Destroy(warning.gameObject);
            if (charge != null)
                Destroy(charge.gameObject);
            if (beam != null)
                Destroy(beam);
        }

        // ---- owner only ---------------------------------------------------------------------------

        public override bool TryBuildCast(in CastContext ctx, out CastPayload payload)
        {
            payload = default;
            if (!IsReady || !Owner.UltimateCharge.Spend())
                return false;
            locked = new CastPayload { Origin = ctx.Muzzle, Direction = LazerLanceRule.FlatDirection(ctx.AimDirection) };
            payload = locked;
            casting = true;
            castStartedAt = Time.time;
            Owner.Motor?.AddSpeedMultiplier(this, 0f);
            if (Owner.Aim != null)
                Owner.Aim.FacingLocked = true;
            return true;
        }

        public override void OwnerTick(float deltaTime, bool held, CastBlock actorBlock)
        {
            if (!casting)
                return;
            LanceStep step = LazerLanceRule.Step(Time.time - castStartedAt, castSeconds, actorBlock);
            if (step == LanceStep.Fire)
            {
                ReleaseCaster();
                SendPhase(PhaseFire, locked);
            }
            else if (step == LanceStep.Cancel)
            {
                ReleaseCaster();
                SendPhase(PhaseCancel, default);
            }
        }

        /// <summary>Died and Unequipped reach every client, Stunned only the owner, whose cancel phase hides the warning everywhere else.</summary>
        public override void Interrupt(InterruptReason reason)
        {
            if (!LazerLanceRule.InterruptCancels(reason))
                return;
            if (casting)
            {
                ReleaseCaster();
                SendPhase(PhaseCancel, default);
            }
            HideWarning();
        }

        private void ReleaseCaster()
        {
            if (!casting)
                return;
            casting = false;
            Owner?.Motor?.RemoveSpeedMultiplier(this);
            if (Owner?.Aim != null)
                Owner.Aim.FacingLocked = false;
        }

        // ---- every client -------------------------------------------------------------------------

        public override void ExecuteCast(in CastEvent cast)
        {
            switch (cast.Phase)
            {
                case PhaseCast:
                    ShowWarning(cast);
                    return;
                case PhaseFire:
                    HideWarning();
                    Fire(cast);
                    return;
                case PhaseCancel:
                    HideWarning();
                    return;
            }
        }

        private void ShowWarning(in CastEvent cast)
        {
            UiTheme theme = Theme;
            float startedAt = Time.time - cast.SecondsLate;
            if (!warningBuilt)
            {
                warningBuilt = true; // one try: a theme without its look shows no strip rather than retrying every press
                warning = LanceWarningView.TryCreate(theme);
            }
            if (warning != null && theme != null)
            {
                Color danger = LookColours.ForAbility(theme, Definition.Id, cast.CasterTeam, LookFamily.Danger);
                warning.Begin(cast.Payload.Origin, cast.Payload.Direction, beamLength, beamWidth, castSeconds, startedAt, danger,
                              LookColours.Accent(cast.CasterTeam, theme, danger));
            }

            if (!chargeBuilt)
            {
                chargeBuilt = true;
                charge = RaybeamChargeView.TryCreate(theme, Definition.Id, Owner?.PhotonView, Owner?.Weapon, Owner?.Root.transform);
            }
            if (charge != null)
                charge.Begin(startedAt, castSeconds, cast.CasterTeam);

            ArenaLook look = Look;
            if (look != null && look.lanceChargeSound != null && AudioManager.Instance != null && cast.SecondsLate < 0.5f)
                AudioManager.Instance.Play3D(look.lanceChargeSound, cast.Payload.Origin);
        }

        private void HideWarning()
        {
            if (warning != null)
                warning.End();
            if (charge != null)
                charge.End();
        }

        /// <summary>The beam, on every client: the same box from the cast's origin and direction; every enemy in it is offered the damage.</summary>
        private void Fire(in CastEvent cast)
        {
            Vector3 origin = cast.Payload.Origin;
            Vector3 along = LazerLanceRule.FlatDirection(cast.Payload.Direction);
            targets.Clear();
            FindTargets(Physics.defaultPhysicsScene, origin, along, beamLength, beamWidth, HitMasks.StripNonNegotiableLayers(hitMask),
                        cast.CasterActor, cast.CasterTeam, contacts, struck, targets);
            int abilityId = Definition != null ? Definition.Id : -1;
            foreach (IDamageable target in targets)
            {
                Vector3 at = ((Component)target).transform.position;
                target.ApplyDamage(new DamageInfo(damage, cast.CasterActor, cast.CasterTeam, -1, DamageSource.Projectile, false, at, abilityId));
                if (hitVfx != null && VfxManager.Instance != null && TeamSight.ShotShownAt(cast.CasterTeam, at))
                    VfxManager.Instance.PlayVFX(hitVfx, at + Vector3.up, Quaternion.LookRotation(-along));
            }

            ArenaLook look = Look;
            if (look != null && look.lanceFireSound != null && AudioManager.Instance != null)
                AudioManager.Instance.Play3D(look.lanceFireSound, NearestOnBeam(origin, along));
            if (beamRoutine != null)
                StopCoroutine(beamRoutine);
            beamRoutine = StartCoroutine(BeamRoutine(origin, along, cast.CasterTeam, look != null ? look.lanceBeamSeconds : 0.5f));
        }

        /// <summary>Every enemy body the beam touches in <paramref name="physics"/>, each once (into <paramref name="found"/>). Walls are never
        /// asked: the box takes in whatever lies inside it.</summary>
        internal static void FindTargets(PhysicsScene physics, Vector3 origin, Vector3 direction, float length, float width, int mask, int casterActor,
                                         int casterTeam, Collider[] buffer, HashSet<IDamageable> seen, List<IDamageable> found)
        {
            LazerLanceRule.HitBox(origin, direction, length, width, out Vector3 centre, out Vector3 half, out Quaternion rotation);
            int count = physics.OverlapBox(centre, half, buffer, rotation, mask, QueryTriggerInteraction.Ignore);
            seen.Clear();
            for (int i = 0; i < count; i++)
            {
                IDamageable target = buffer[i] != null ? buffer[i].GetComponentInParent<IDamageable>() : null;
                if (target == null || !seen.Add(target))
                    continue;
                if (LazerLanceRule.IsTarget(casterActor, casterTeam, target.ActorNumber, target.TeamId, target.IsAlive, target is IStructure))
                    found.Add(target);
            }
        }

        /// <summary>Where on the beam the local player stands nearest, so everyone along its length hears it go past.</summary>
        private Vector3 NearestOnBeam(Vector3 origin, Vector3 along)
        {
            PhotonView me = PhotonNetwork.LocalPlayer != null ? PlayerLookup.GetPhotonViewFor(PhotonNetwork.LocalPlayer.ActorNumber) : null;
            if (me == null)
                return origin;
            float t = Mathf.Clamp(Vector3.Dot(me.transform.position - origin, along), 0f, beamLength);
            return origin + along * t;
        }

        /// <summary>A local effect on each client, drawn for everyone (through the fog too): full width as it fires, then narrowing away.</summary>
        private IEnumerator BeamRoutine(Vector3 origin, Vector3 along, int casterTeam, float showSeconds)
        {
            if (beamVfx == null)
            {
                beamRoutine = null;
                yield break;
            }
            if (beam == null)
                beam = Instantiate(beamVfx, origin, Quaternion.identity);
            beam.SetActive(true);
            lineFrom[0] = origin;
            lineTo[0] = origin + along * beamLength;
            float firedAt = Time.time;
            while (DrawBeam(origin, along, casterTeam, Time.time - firedAt, showSeconds))
                yield return null;
            beam.SetActive(false);
            beamRoutine = null;
        }

        /// <summary>One frame of the drawn beam; false once it has narrowed to nothing.</summary>
        private bool DrawBeam(Vector3 origin, Vector3 along, int casterTeam, float sinceFired, float showSeconds)
        {
            float width = LazerLanceRule.BeamWidth(sinceFired, showSeconds, beamWidth);
            if (width <= 0f)
                return false;
            if (beam.TryGetComponent(out RaybeamBeamView view))
                view.Draw(origin, along, lineFrom, lineTo, width, casterTeam);
            return true;
        }

        private UiTheme Theme => Owner != null && Owner.Health != null ? Owner.Health.Theme : null;
        private ArenaLook Look => Theme != null ? Theme.arenaLook : null;

        public override string ShopStatsText() =>
            ShopNumberFormat.Lines($"{ShopNumberFormat.Compact(castSeconds)}s cast standing still, then a {ShopNumberFormat.Compact(beamLength)}m beam " +
                                   $"through walls",
                                   $"{ShopNumberFormat.Compact(damage)} damage to every enemy on the line · {ShopNumberFormat.Compact(beamWidth)}m wide",
                                   "Everyone sees the warning line; a stun or death cancels it");
    }
}
