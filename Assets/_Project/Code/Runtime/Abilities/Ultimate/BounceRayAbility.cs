using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.Match;
using Overpower.Net;
using Overpower.UI;
using Overpower.Vision;
using Overpower.Weapons;

namespace Overpower.Abilities
{
    /// <summary>
    /// Bruno Bounce's ultimate: the Raybeam's cast time (the shrinking hexagon at the gun), then a ray channelled from his gun along his
    /// aim for Channel Seconds that bounces off walls, blocks and Cover up to Max Bounces times (BounceRayRule.Trace) and passes through
    /// players. Every stretch of it that touches an enemy deals Damage Per Second to them, so an enemy two stretches cross takes it twice.
    /// RUNS ON EVERY CLIENT from the channel phase, re-tracing from the caster's gun and facing each frame like the Raybeam (he can turn
    /// the ray while it runs; PlayerNetSync replicates his facing); damage is victim-side. Only the owner slows the caster and locks the
    /// gun and the other abilities (LocksCaster). The meter is spent as the channel starts; a stun, a knockback or death ends it early.
    /// While the ray runs, Motion Sight's watch runs round Bruno too (MotionSightTracker): moving enemies near him are outlined for his team.
    /// </summary>
    public sealed class BounceRayAbility : AbilityModule
    {
        [Header("Ray")]
        [SerializeField, Min(0f), Tooltip("Damage a second to an enemy for EACH stretch of the ray (between two bounces) that touches them: crossed " +
                 "by two stretches, an enemy takes twice this. Armour and shields apply as for any damage.")]
        private float damagePerSecond = 10f;

        [SerializeField, Min(0f), Tooltip("How long the ray lasts once the cast time is over, in seconds. A stun, a knockback or death ends it sooner.")]
        private float channelSeconds = 3f;

        [SerializeField, Min(0), Tooltip("How many times the ray bounces off walls, blocks and Cover. After the last bounce it stops at the next wall.")]
        private int maxBounces = 5;

        [SerializeField, Min(0.1f), Tooltip("How far the ray reaches in all, in metres, counted along every stretch: each bounce spends what it has " +
                 "flown so far.")]
        private float rayLength = 60f;

        [SerializeField, Min(0.01f), Tooltip("Width of the ray, in metres - both what it touches and what you see.")]
        private float rayWidth = 0.6f;

        [SerializeField, Tooltip("Which layers the ray can touch and bounce off. Players pass through; walls, blocks and Cover bounce it. The short " +
                 "barriers never stop it, whatever is ticked here.")]
        private LayerMask hitMask = ~0;

        [Header("Cast time and channel")]
        [SerializeField, Min(0f), Tooltip("Seconds from the press to the ray starting (the cast time): a hexagon shrinks at his gun for everyone " +
                 "who can see him. Stunned or killed meanwhile, the ray is cancelled and the meter stays full.")]
        private float windupSeconds = 0.6f;

        [SerializeField, Range(0f, 1f), Tooltip("How fast he walks while the ray is on, as a share of his speed: 0.5 = half speed. He cannot shoot " +
                 "or use another ability meanwhile.")]
        private float channelMoveMultiplier = 0.5f;

        [Header("Motion Sight while the ray runs")]
        [SerializeField, Min(0f), Tooltip("While the ray runs, enemies this close to Bruno who move are outlined through walls for him and his " +
                 "team, in metres. The circle moves with him. 0 turns the outlines off.")]
        private float sightRadius = 20f;

        [SerializeField, Min(0f), Tooltip("How long an enemy's outline takes to fade after they stop moving, in seconds. Standing still hides " +
                 "you again after this.")]
        private float sightFadeSeconds = 0.5f;

        [SerializeField, Min(0.01f), Tooltip("How fast an enemy must move to be outlined, in metres a second. Walking speed or faster counts; a " +
                 "body settling after a stop or being turned in place does not.")]
        private float sightMovingSpeed = 1f;

        [SerializeField, Tooltip("On: Bruno's whole team sees the outlines. Off: only Bruno.")]
        private bool sightSharedWithTeam = true;

        [Header("Visuals")]
        [SerializeField, Tooltip("One stretch of the drawn ray (Bounce Ray Beam: the Raybeam's sheath, core and team outline in this ability's " +
                 "colour). One copy is laid along each stretch.")]
        private GameObject beamVfx;

        [SerializeField, Tooltip("The flash where the ray bounces off a wall, shown where your team can see that spot.")]
        private GameObject bounceVfx;

        [SerializeField, Min(0.02f), Tooltip("How often the flash at each bounce shows again while the ray runs, in seconds.")]
        private float bounceFlashEverySeconds = 0.2f;

        // Not a tuning value, matching the Raybeam's: nine players with a couple of colliders each plus the walls along a stretch fit.
        private const int MaxContacts = 32;
        private const byte PhaseWindup = 0, PhaseChannel = 1, PhaseCancel = 2; // 0 is always the press (CastEvent.Phase)

        private readonly RaycastHit[] hitBuffer = new RaycastHit[MaxContacts];
        private readonly List<Vector3> corners = new List<Vector3>(8);
        private readonly Dictionary<IDamageable, int> stretchesOn = new Dictionary<IDamageable, int>();
        private readonly HashSet<IDamageable> inStretch = new HashSet<IDamageable>();
        private readonly List<GameObject> beams = new List<GameObject>(8);
        private readonly Vector3[] lineFrom = new Vector3[1], lineTo = new Vector3[1];
        private BounceRayRule.WallCast wallCast;
        private System.Func<Vector3, Vector3, bool> seenAlong;

        private bool windingUp; // owner only
        private float windupStartedAt;
        private bool channelling; // owner only: the lock and the slow
        private float channelStartedAt;
        private RaybeamChargeView charge;
        private bool chargeBuilt;

        // Every client: the ray being drawn.
        private Coroutine rayRoutine;
        private int casterActor, casterTeam;
        private float nextFlashAt;
        private readonly MotionSightTracker sight = new MotionSightTracker();

        private void Awake() => wallCast = FirstWall;

        protected override bool SpendsChargeOnCast => false;

        public override bool IsReady => RaybeamWindup.IsReady(Owner.UltimateCharge != null && Owner.UltimateCharge.IsFull, windingUp || channelling);

        public override bool IsActive => rayRoutine != null;

        public override bool LocksCaster => RaybeamChannel.LocksCaster(channelling);

        private void OnDestroy()
        {
            if (charge != null)
                Destroy(charge.gameObject);
            HideRay();
            if (channelling && Owner?.Motor != null)
                Owner.Motor.RemoveSpeedMultiplier(this);
        }

        // ---- owner only ---------------------------------------------------------------------------

        public override bool TryBuildCast(in CastContext ctx, out CastPayload payload)
        {
            payload = default;
            if (!IsReady)
                return false;
            windingUp = true;
            windupStartedAt = Time.time;
            payload = new CastPayload { Origin = ctx.Muzzle, Direction = ctx.AimDirection };
            return true;
        }

        public override void OwnerTick(float deltaTime, bool held, CastBlock actorBlock)
        {
            if (windingUp)
            {
                RaybeamWindupStep step = RaybeamWindup.Step(Time.time - windupStartedAt, windupSeconds, actorBlock);
                if (step != RaybeamWindupStep.Waiting)
                    EndWindup(step);
                return;
            }
            if (!channelling)
                return;
            bool knockedBack = Owner.Displacement is PlayerDisplacement displacement && displacement.IsKnockedBack;
            RaybeamChannelStep channel = RaybeamChannel.Step(Time.time - channelStartedAt, channelSeconds, actorBlock, knockedBack);
            if (channel == RaybeamChannelStep.Broken)
                EndChannel(sendCancel: true);
            else if (channel == RaybeamChannelStep.Finished)
                EndChannel(sendCancel: false); // every client ends its own ray after Channel Seconds
        }

        public override void Interrupt(InterruptReason reason)
        {
            if (!RaybeamWindup.InterruptCancels(reason))
                return;
            if (windingUp)
                EndWindup(RaybeamWindupStep.Cancel);
            if (channelling)
                EndChannel(sendCancel: true);
            HideRay();
            if (charge != null)
                charge.End();
        }

        private void EndWindup(RaybeamWindupStep end)
        {
            windingUp = false;
            if (RaybeamWindup.SpendsUltimate(end) && Owner.UltimateCharge != null && Owner.UltimateCharge.Spend())
            {
                // Set before the send: the caster's own ExecuteCast runs inside it.
                channelling = true;
                channelStartedAt = Time.time;
                Owner.Motor?.AddSpeedMultiplier(this, channelMoveMultiplier);
                CastContext ctx = CurrentContext();
                SendPhase(PhaseChannel, new CastPayload { Origin = ctx.Muzzle, Direction = ctx.AimDirection });
            }
            else
                SendPhase(PhaseCancel, default);
        }

        private void EndChannel(bool sendCancel)
        {
            channelling = false;
            Owner.Motor?.RemoveSpeedMultiplier(this);
            if (sendCancel)
                SendPhase(PhaseCancel, default);
        }

        // ---- every client -------------------------------------------------------------------------

        public override void ExecuteCast(in CastEvent cast)
        {
            switch (cast.Phase)
            {
                case PhaseWindup:
                    ShowCharge(cast);
                    return;
                case PhaseChannel:
                    if (charge != null)
                        charge.End();
                    StartRay(cast);
                    return;
                case PhaseCancel:
                    if (charge != null)
                        charge.End();
                    HideRay();
                    return;
            }
        }

        private void ShowCharge(in CastEvent cast)
        {
            if (!chargeBuilt)
            {
                chargeBuilt = true; // one try: a theme without its look warns once, not on every press
                charge = RaybeamChargeView.TryCreate(Theme, Definition.Id, Owner?.PhotonView, Owner?.Weapon, Owner?.Root.transform);
            }
            if (charge != null)
                charge.Begin(Time.time - cast.SecondsLate, windupSeconds, cast.CasterTeam);
        }

        private UiTheme Theme => Owner != null && Owner.Health != null ? Owner.Health.Theme : null;

        private void StartRay(in CastEvent cast)
        {
            HideRay();
            casterActor = cast.CasterActor;
            casterTeam = cast.CasterTeam;
            nextFlashAt = 0f;
            ArenaLook look = Theme != null ? Theme.arenaLook : null;
            if (look != null && look.bounceRaySound != null && AudioManager.Instance != null && cast.SecondsLate < 0.5f)
                AudioManager.Instance.Play3D(look.bounceRaySound, Owner.Root.transform.position);
            if (sightRadius > 0f)
            {
                bool viewerIsCaster = cast.IsCasterClient && BodyRole.IsLocalHuman(Owner.PhotonView);
                Color outline = Theme != null ? LookColours.For(LookFamily.Team, casterTeam, Theme) : Color.white;
                sight.Begin(new MotionSightSettings(sightRadius, sightFadeSeconds, sightMovingSpeed, sightSharedWithTeam), casterTeam, viewerIsCaster,
                            outline, look);
            }
            rayRoutine = StartCoroutine(RayRoutine(cast.SecondsLate));
        }

        private IEnumerator RayRoutine(float secondsLate)
        {
            float elapsed = Mathf.Max(0f, secondsLate);
            while (elapsed < channelSeconds)
            {
                RayTick(Time.deltaTime);
                sight.Tick(Owner.Root.transform.position, Time.time, Time.deltaTime);
                yield return null;
                elapsed += Time.deltaTime;
            }
            rayRoutine = null;
            HideRay();
        }

        /// <summary>One frame of ray, on every client: traced from the caster's gun along his facing; each stretch offers its damage to the
        /// enemies it touches, and only each target's own client takes it.</summary>
        private void RayTick(float deltaTime)
        {
            Transform body = Owner.Root.transform;
            Vector3 origin = Owner.Weapon != null ? Owner.Weapon.SafeMuzzlePosition : body.position;
            Vector3 aim = body.forward;
            aim.y = 0f;
            aim = aim.sqrMagnitude > 1e-6f ? aim.normalized : Vector3.forward;

            BounceRayRule.Trace(origin, aim, rayLength, maxBounces, wallCast, corners);

            stretchesOn.Clear();
            int mask = HitMasks.StripNonNegotiableLayers(hitMask);
            for (int i = 1; i < corners.Count; i++)
            {
                Vector3 from = corners[i - 1], to = corners[i];
                float length = Vector3.Distance(from, to);
                if (length < 1e-4f)
                    continue;
                inStretch.Clear();
                int count = Physics.SphereCastNonAlloc(from, rayWidth * 0.5f, (to - from) / length, hitBuffer, length, mask, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < count; k++)
                {
                    IDamageable target = hitBuffer[k].collider != null ? hitBuffer[k].collider.GetComponentInParent<IDamageable>() : null;
                    if (target == null || target is IStructure || !target.IsAlive || !inStretch.Add(target)
                        || FriendlyFire.IsSelfOrTeammate(casterActor, target.ActorNumber, casterTeam, target.TeamId))
                        continue;
                    stretchesOn.TryGetValue(target, out int before);
                    stretchesOn[target] = before + 1;
                }
            }
            foreach (KeyValuePair<IDamageable, int> touched in stretchesOn)
            {
                Vector3 at = ((Component)touched.Key).transform.position;
                touched.Key.ApplyDamage(new DamageInfo(BounceRayRule.TickDamage(damagePerSecond, deltaTime, touched.Value), casterActor, casterTeam, -1,
                                                       DamageSource.Burn, false, at, Definition != null ? Definition.Id : -1));
            }

            DrawRay();
            FlashBounces();
        }

        /// <summary>The first wall, block or Cover along the way: players and the short barriers are passed through.</summary>
        private bool FirstWall(Vector3 from, Vector3 direction, float maxDistance, out float distance, out Vector3 normal)
        {
            distance = 0f;
            normal = Vector3.zero;
            int count = Physics.RaycastNonAlloc(from, direction, hitBuffer, maxDistance, HitMasks.StripNonNegotiableLayers(hitMask),
                                                QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hitBuffer[i];
                if (hit.collider == null || hit.distance >= nearest)
                    continue;
                IDamageable body = hit.collider.GetComponentInParent<IDamageable>();
                if (body != null && !(body is IStructure))
                    continue; // a player or a dummy: the ray passes through
                nearest = hit.distance;
                normal = hit.normal;
            }
            if (nearest == float.MaxValue)
                return false;
            distance = nearest;
            return true;
        }

        /// <summary>A local effect on each client: one beam per stretch, each hidden where the caster's team's enemies cannot see it.</summary>
        private void DrawRay()
        {
            if (beamVfx == null)
                return;
            if (seenAlong == null)
                seenAlong = (a, b) => TeamSight.ShotShownAlong(casterTeam, a, b); // made once, not every frame
            int stretches = corners.Count - 1;
            for (int i = 0; i < beams.Count || i < stretches; i++)
            {
                if (i >= stretches)
                {
                    if (beams[i] != null && beams[i].activeSelf)
                        beams[i].SetActive(false);
                    continue;
                }
                if (i >= beams.Count)
                    beams.Add(Instantiate(beamVfx, corners[i], Quaternion.identity));
                GameObject beam = beams[i];
                lineFrom[0] = corners[i];
                lineTo[0] = corners[i + 1];
                bool shown = RaybeamLook.BeamShown(lineFrom, lineTo, seenAlong);
                if (beam.activeSelf != shown)
                    beam.SetActive(shown);
                if (!shown)
                    continue;
                Vector3 along = lineTo[0] - lineFrom[0];
                along.y = 0f;
                if (beam.TryGetComponent(out RaybeamBeamView view) && along.sqrMagnitude > 1e-8f)
                    view.Draw(lineFrom[0], along.normalized, lineFrom, lineTo, rayWidth, casterTeam);
            }
        }

        private void FlashBounces()
        {
            if (bounceVfx == null || VfxManager.Instance == null || Time.time < nextFlashAt)
                return;
            nextFlashAt = Time.time + bounceFlashEverySeconds;
            // The corners between the first and the last are the bounces; the last is where the ray ends.
            for (int i = 1; i < corners.Count - 1; i++)
            {
                Vector3 inbound = corners[i] - corners[i - 1];
                inbound.y = 0f;
                if (TeamSight.ShotShownAt(casterTeam, corners[i]) && inbound.sqrMagnitude > 1e-8f)
                    VfxManager.Instance.PlayVFX(bounceVfx, corners[i], Quaternion.LookRotation(-inbound.normalized));
            }
        }

        private void HideRay()
        {
            sight.Stop();
            if (rayRoutine != null)
            {
                StopCoroutine(rayRoutine);
                rayRoutine = null;
            }
            foreach (GameObject beam in beams)
                if (beam != null)
                    Destroy(beam);
            beams.Clear();
        }

        public override string ShopStatsText() =>
            ShopNumberFormat.Lines($"A ray for {ShopNumberFormat.Compact(channelSeconds)}s that bounces {maxBounces} times off walls",
                                   $"{ShopNumberFormat.Compact(damagePerSecond)} damage a second for each stretch touching an enemy · passes through players",
                                   $"Meanwhile outlines moving enemies within {ShopNumberFormat.Compact(sightRadius)}m of you for your team");
    }
}
